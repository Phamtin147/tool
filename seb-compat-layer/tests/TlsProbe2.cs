using System;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

// Narrows down which part of the leaf construction breaks SChannel:
//   4) ephemeral CA + hand crafted AKI   (what Proxy.cs does now)
//   5) persisted CA  + hand crafted AKI  (what Proxy.cs 1.1 did)
//   6) persisted CA  + no AKI
//   7) ephemeral CA  + no AKI
class TlsProbe2
{
    static X509Certificate2 MakeCa(bool ephemeral)
    {
        string pfx = Path.Combine(Path.GetTempPath(), ephemeral ? "probe_ca_eph.pfx" : "probe_ca_pers.pfx");
        if (File.Exists(pfx))
            return new X509Certificate2(pfx, "x", X509KeyStorageFlags.Exportable |
                (ephemeral ? X509KeyStorageFlags.EphemeralKeySet : X509KeyStorageFlags.PersistKeySet));
        using (var rsa = new RSACryptoServiceProvider(2048))
        {
            var req = new CertificateRequest("CN=Probe CA", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
            req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
            req.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(req.PublicKey, false));
            var ca = req.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddYears(2));
            File.WriteAllBytes(pfx, ca.Export(X509ContentType.Pfx, "x"));
            return new X509Certificate2(File.ReadAllBytes(pfx), "x", X509KeyStorageFlags.Exportable |
                (ephemeral ? X509KeyStorageFlags.EphemeralKeySet : X509KeyStorageFlags.PersistKeySet));
        }
    }

    static X509Certificate2 Leaf(X509Certificate2 ca, string host, bool withAki)
    {
        var cp = new CspParameters(24);
        cp.KeyNumber = 1;
        cp.KeyContainerName = "sc_probe_" + Math.Abs(host.GetHashCode()).ToString("X");
        var rsa = new RSACryptoServiceProvider(2048, cp);
        var req = new CertificateRequest("CN=" + host, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName(host);
        req.CertificateExtensions.Add(san.Build());
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        var eku = new OidCollection(); eku.Add(new Oid("1.3.6.1.5.5.7.3.1"));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(eku, false));
        req.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(req.PublicKey, false));
        if (withAki)
        {
            X509Extension ski = ca.Extensions["2.5.29.14"];
            byte[] raw = ski.RawData;
            int off = (raw.Length > 2 && raw[0] == 0x04) ? 2 : 0;
            int len = raw.Length - off;
            var aki = new byte[4 + len];
            aki[0] = 0x30; aki[1] = (byte)(2 + len); aki[2] = 0x80; aki[3] = (byte)len;
            Array.Copy(raw, off, aki, 4, len);
            req.CertificateExtensions.Add(new X509Extension("2.5.29.35", aki, false));
        }
        var serial = new byte[8];
        new RNGCryptoServiceProvider().GetBytes(serial);
        serial[0] &= 0x7F;
        var cert = req.Create(ca, DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(30), serial);
        if (!cert.HasPrivateKey) cert = cert.CopyWithPrivateKey(rsa);
        return cert;
    }

    static void Serve(X509Certificate2 cert, int port, string tag)
    {
        var l = new TcpListener(IPAddress.Loopback, port);
        l.Start();
        var t = new Thread(delegate()
        {
            try
            {
                using (TcpClient c = l.AcceptTcpClient())
                using (var s = new SslStream(c.GetStream(), false))
                {
                    s.AuthenticateAsServer(cert, false, SslProtocols.Tls12, false);
                    Console.WriteLine(tag + ": handshake OK, HasPrivateKey=" + cert.HasPrivateKey + " proto=" + s.SslProtocol);
                    byte[] b = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nhi");
                    s.Write(b, 0, b.Length);
                    s.Flush();
                    Thread.Sleep(300);
                }
            }
            catch (Exception e) { Console.WriteLine(tag + ": handshake FAILED " + e.GetType().Name + " : " + e.Message); }
        });
        t.IsBackground = true; t.Start();
    }

    static string Curl(int port)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("curl.exe", "-sk -o NUL -w code=%{http_code} https://localhost:" + port + "/");
        psi.RedirectStandardOutput = true; psi.RedirectStandardError = true; psi.UseShellExecute = false;
        var pr = System.Diagnostics.Process.Start(psi);
        string o = pr.StandardOutput.ReadToEnd();
        pr.WaitForExit(8000);
        return o;
    }

    static void Main()
    {
        var cases = new object[][]
        {
            new object[] { true,  true,  19501, "4) ephemeral CA + AKI" },
            new object[] { false, true,  19502, "5) persisted CA + AKI" },
            new object[] { false, false, 19503, "6) persisted CA, no AKI" },
            new object[] { true,  false, 19504, "7) ephemeral CA, no AKI" },
        };
        foreach (object[] c in cases)
        {
            bool eph = (bool)c[0], aki = (bool)c[1];
            int port = (int)c[2];
            string tag = (string)c[3];
            Console.WriteLine(tag);
            try
            {
                var ca = MakeCa(eph);
                var leaf = Leaf(ca, "localhost", aki);
                Serve(leaf, port, "   ->");
                Thread.Sleep(400);
                Console.WriteLine("   curl " + Curl(port));
            }
            catch (Exception e) { Console.WriteLine("   build FAILED: " + e.Message); }
        }
    }
}
