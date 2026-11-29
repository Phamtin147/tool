using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

// Local capture/injection proxy.
//   * logs every request header (works for HTTPS by terminating TLS with a throw-away cert;
//     browsers must be started with --ignore-certificate-errors)
//   * injects headers listed in inject.txt, one per line:  host|header|value
class Proxy
{
    static int _port = 8877;
    static string _log = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "proxy.log");
    static readonly object _lock = new object();
    static readonly Dictionary<string, X509Certificate2> _certs = new Dictionary<string, X509Certificate2>();
    static List<string[]> _rules = new List<string[]>();

    static void Main(string[] args)
    {
        foreach (string a in args)
        {
            if (a.StartsWith("--port=")) _port = int.Parse(a.Substring(7));
            if (a.StartsWith("--log=")) _log = a.Substring(6);
        }
        LoadRules();
        var l = new TcpListener(IPAddress.Loopback, _port);
        l.Start();
        L("proxy listening on 127.0.0.1:" + _port + " rules=" + _rules.Count);
        while (true)
        {
            TcpClient c = l.AcceptTcpClient();
            ThreadPool.QueueUserWorkItem(delegate(object o) { try { Handle((TcpClient)o); } catch (Exception e) { L("conn err " + e.Message); } }, c);
        }
    }

    static void L(string s)
    {
        lock (_lock) { try { File.AppendAllText(_log, DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine); } catch { } }
    }

    static void LoadRules()
    {
        string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "inject.txt");
        if (!File.Exists(f)) return;
        foreach (string line in File.ReadAllLines(f))
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#")) continue;
            string[] p = line.Split('|');
            if (p.Length >= 3) _rules.Add(new string[] { p[0].Trim(), p[1].Trim(), p[2] });
        }
    }

    static void Handle(TcpClient client)
    {
        using (client)
        {
            client.ReceiveTimeout = 30000;
            NetworkStream s = client.GetStream();
            string line = ReadLine(s);
            if (string.IsNullOrEmpty(line)) return;
            string[] parts = line.Split(' ');
            if (parts.Length < 2) return;

            if (parts[0].ToUpperInvariant() == "CONNECT")
            {
                string host = parts[1].Split(':')[0];
                // drain the rest of the CONNECT headers, otherwise those bytes are parsed as TLS
                string extra;
                while ((extra = ReadLine(s)) != null && extra.Length > 0) { }
                byte[] ok = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n");
                s.Write(ok, 0, ok.Length);

                using (var tls = new SslStream(s, false))
                {
                    tls.AuthenticateAsServer(GetCert(host), false, System.Security.Authentication.SslProtocols.Tls12, false);
                    byte[] buf;
                    string first = ReadHeaders(tls, out buf);
                    if (first == null) return;
                    L("HTTPS " + host + " : " + first.Split('\r')[0]);
                    DumpHeaders(first);

                    using (var up = new TcpClient(host, 443))
                    using (var upTls = new SslStream(up.GetStream(), false, delegate { return true; }))
                    {
                        upTls.AuthenticateAsClient(host);
                        L("upstream tls ok " + host);
                        string rewritten = Inject(first, host) + "\r\n\r\n";
                        byte[] hb = Encoding.ASCII.GetBytes(rewritten);
                        upTls.Write(hb, 0, hb.Length);
                        upTls.Flush();
                        var c1 = new Thread(delegate() { Pump(tls, upTls, "c->s"); }); c1.IsBackground = true; c1.Start();
                        Pump(upTls, tls, "s->c");
                    }
                }
                return;
            }

            // plain HTTP
            string full = line;
            while (true)
            {
                string h = ReadLine(s);
                if (h == null || h == "") break;
                full += "\r\n" + h;
            }
            L("HTTP " + line);
            DumpHeaders(full);
            Uri u = new Uri(line.Split(' ')[1]);
            using (var up = new TcpClient(u.Host, u.Port))
            {
                NetworkStream us = up.GetStream();
                string rewritten = Inject(full, u.Host);
                byte[] hb = Encoding.ASCII.GetBytes(rewritten + "\r\n\r\n");
                us.Write(hb, 0, hb.Length);
                Pump(s, us, "c->s");
                Pump(us, s, "s->c");
            }
        }
    }

    static string Inject(string head, string host)
    {
        var sb = new StringBuilder(head);
        string firstLine = head.Split('\r')[0];
        string[] fp = firstLine.Split(' ');
        string path = fp.Length > 1 ? fp[1] : "/";
        string url = "https://" + host + path;

        foreach (string[] r in _rules)
        {
            if (!host.EndsWith(r[0].Trim(), StringComparison.OrdinalIgnoreCase)) continue;
            string header = r[1].Trim();
            string value;
            if (r.Length >= 4 && r[2].Trim().Equals("hash", StringComparison.OrdinalIgnoreCase))
                value = Sha256(url.Split('#')[0] + r[3].Trim());
            else
                value = r[2];
            sb.Append("\r\n").Append(header).Append(": ").Append(value);
            L("inject " + header + " = " + value + "   (" + url + ")");
        }
        return sb.ToString();
    }

    static string Sha256(string s)
    {
        using (var sha = SHA256.Create())
        {
            byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
            var sb = new StringBuilder();
            foreach (byte b in h) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
    static void DumpHeaders(string head)
    {
        foreach (string l in head.Split('\n'))
        {
            string t = l.TrimEnd('\r');
            if (t.Length == 0) continue;
            L("   | " + t);
        }
    }

    static string ReadLine(Stream s)
    {
        var sb = new StringBuilder();
        int b;
        while ((b = s.ReadByte()) != -1)
        {
            if (b == '\n') break;
            if (b != '\r') sb.Append((char)b);
        }
        return sb.Length == 0 ? null : sb.ToString();
    }

    static string ReadHeaders(Stream s, out byte[] leftover)
    {
        leftover = null;
        var sb = new StringBuilder();
        string line;
        while ((line = ReadLine(s)) != null)
        {
            if (line.Length == 0) break;
            if (sb.Length > 0) sb.Append("\r\n");
            sb.Append(line);
        }
        return sb.Length == 0 ? null : sb.ToString();
    }

    static void Pump(Stream from, Stream to, string tag)
    {
        try
        {
            var buf = new byte[16384];
            int n;
            while ((n = from.Read(buf, 0, buf.Length)) > 0) { to.Write(buf, 0, n); to.Flush(); }
        }
        catch { }
        try { to.Close(); } catch { }
    }

    static X509Certificate2 _ca;
    static string _caPath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ca.pfx"); } }

    static X509Certificate2 CA()
    {
        if (_ca != null) return _ca;
        lock (_certs)
        {
            if (_ca != null) return _ca;
            string cerPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ca.cer");
            if (File.Exists(_caPath))
            {
                _ca = new X509Certificate2(_caPath, "seblab", X509KeyStorageFlags.Exportable | X509KeyStorageFlags.PersistKeySet);
                return _ca;
            }
            using (var rsa = new RSACryptoServiceProvider(2048))
            {
                var req = new CertificateRequest("CN=SebLab Local CA", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
                req.CertificateExtensions.Add(new X509KeyUsageExtension(
                    X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign | X509KeyUsageFlags.DigitalSignature, true));
                req.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(req.PublicKey, false));
                var ca = req.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddYears(5));
                byte[] pfx = ca.Export(X509ContentType.Pfx, "seblab");
                File.WriteAllBytes(_caPath, pfx);
                File.WriteAllBytes(cerPath, ca.Export(X509ContentType.Cert));
                _ca = new X509Certificate2(pfx, "seblab", X509KeyStorageFlags.Exportable | X509KeyStorageFlags.PersistKeySet);
                L("created CA -> " + _caPath + "  (import ca.cer into Trusted Root)");
                return _ca;
            }
        }
    }

    static X509Certificate2 GetCert(string host)
    {
        lock (_certs)
        {
            if (_certs.ContainsKey(host)) return _certs[host];
            var ca = CA();
            using (var rsa = new RSACryptoServiceProvider(2048))
            {
                var req = new CertificateRequest("CN=" + host, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                var san = new SubjectAlternativeNameBuilder();
                san.AddDnsName(host);
                req.CertificateExtensions.Add(san.Build());
                req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
                var eku = new OidCollection(); eku.Add(new Oid("1.3.6.1.5.5.7.3.1"));
                req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(eku, false));
                req.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(req.PublicKey, false));
                try
                {
                    var skiExt = ca.Extensions["2.5.29.14"];
                    if (skiExt != null)
                    {
                        byte[] raw = skiExt.RawData;                 // 04 14 <20 bytes>
                        int off = (raw.Length > 2 && raw[0] == 0x04) ? 2 : 0;
                        int len = raw.Length - off;
                        var aki = new byte[4 + len];
                        aki[0] = 0x30; aki[1] = (byte)(2 + len);
                        aki[2] = 0x80; aki[3] = (byte)len;
                        Array.Copy(raw, off, aki, 4, len);
                        req.CertificateExtensions.Add(new X509Extension("2.5.29.35", aki, false));
                    }
                }
                catch { }
                var serial = new byte[8]; new RNGCryptoServiceProvider().GetBytes(serial);
                var leaf = req.Create(ca, DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(30), serial);
                var withKey = leaf.CopyWithPrivateKey(rsa);
                var pfx = withKey.Export(X509ContentType.Pfx);
                var final = new X509Certificate2(pfx, "", X509KeyStorageFlags.Exportable | X509KeyStorageFlags.PersistKeySet);
                _certs[host] = final;
                return final;
            }
        }
    }
}


