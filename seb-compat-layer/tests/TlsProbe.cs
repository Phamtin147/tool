using System;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

// Isolates the TLS server side: which certificate construction actually completes a handshake
// with SChannel clients on this Windows build?
class TlsProbe
{
    static X509Certificate2 Named(string cn, string container, bool keyExchange)
    {
        var cp = new CspParameters(24);
        cp.KeyNumber = keyExchange ? 1 : 2;
        cp.KeyContainerName = container;
        var rsa = new RSACryptoServiceProvider(2048, cp);
        var req = new CertificateRequest("CN=" + cn, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        var eku = new OidCollection(); eku.Add(new Oid("1.3.6.1.5.5.7.3.1"));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(eku, false));
        var cert = req.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(30));
        Console.WriteLine("  created: HasPrivateKey=" + cert.HasPrivateKey + " keyAlg=" + cert.PublicKey.Oid.FriendlyName);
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
                    s.AuthenticateAsServer(cert, false, System.Security.Authentication.SslProtocols.Tls12, false);
                    Console.WriteLine(tag + ": handshake OK proto=" + s.SslProtocol + " cipher=" + s.CipherAlgorithm);
                    byte[] b = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nhi");
                    s.Write(b, 0, b.Length);
                    s.Flush();
                }
            }
            catch (Exception e) { Console.WriteLine(tag + ": handshake FAILED " + e.GetType().Name + " " + e.Message); }
        });
        t.IsBackground = true; t.Start();
    }

    static void Main()
    {
        Console.WriteLine("1) named container, AT_KEYEXCHANGE, self-signed");
        Serve(Named("probe1.local", "sc_probe1", true), 19441, "probe1");
        Thread.Sleep(300);
        Console.WriteLine("   curl -> " + Curl(19441));

        Console.WriteLine("2) named container, AT_SIGNATURE, self-signed");
        Serve(Named("probe2.local", "sc_probe2", false), 19442, "probe2");
        Thread.Sleep(300);
        Console.WriteLine("   curl -> " + Curl(19442));

        Console.WriteLine("3) persisted PFX import (old style), self-signed");
        X509Certificate2 p;
        using (var rsa = new RSACryptoServiceProvider(2048))
        {
            var req = new CertificateRequest("CN=probe3.local", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
            var eku = new OidCollection(); eku.Add(new Oid("1.3.6.1.5.5.7.3.1"));
            req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(eku, false));
            var c0 = req.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(30));
            p = new X509Certificate2(c0.Export(X509ContentType.Pfx), "", X509KeyStorageFlags.Exportable | X509KeyStorageFlags.PersistKeySet);
        }
        Serve(p, 19443, "probe3");
        Thread.Sleep(300);
        Console.WriteLine("   curl -> " + Curl(19443));
        Thread.Sleep(500);
    }

    static string Curl(int port)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("curl.exe", "-sk -o NUL -w \"code=%{http_code}\" https://127.0.0.1:" + port + "/");
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.UseShellExecute = false;
        var pr = System.Diagnostics.Process.Start(psi);
        string o = pr.StandardOutput.ReadToEnd();
        pr.WaitForExit(8000);
        return o;
    }
}
