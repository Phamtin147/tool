using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

// Local capture / header-injection proxy.
//
//   proxy.exe [--port=8877] [--log=path] [--mitm-all] [--trust] [--timeout=ms]
//
// Behaviour (1.2):
//   * DEFAULT = blind CONNECT tunnel. No TLS termination, no certificate substitution, so LMS /
//     SEB-Server / SSO traffic keeps its own certificate chain. This is what makes the proxy
//     invisible to pinning checks and removes the handshake failures that used to show up as
//     "connection lost" in the browser.
//   * MITM (terminate TLS + inject headers) only for hosts listed in inject.txt, i.e. only where a
//     header really has to be inserted. --mitm-all forces the old behaviour.
//   * Certificates are generated on demand, kept in memory (EphemeralKeySet) and capped, so the
//     profile is not polluted with hundreds of persisted key containers.
//   * inject.txt lines:  host|Header|value        or   host|Header|hash|<KEY>
public class Proxy
{
    static int _port = 8877;
    static string _log = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "proxy.log");
    static bool _mitmAll;
    static int _timeout = 20000;
    static readonly object _lock = new object();
    static readonly Dictionary<string, X509Certificate2> _certs = new Dictionary<string, X509Certificate2>();
    static List<string[]> _rules = new List<string[]>();

    static void Main(string[] args)
    {
        foreach (string a in args)
        {
            if (a.StartsWith("--port=")) _port = int.Parse(a.Substring(7));
            else if (a.StartsWith("--log=")) _log = a.Substring(6);
            else if (a.StartsWith("--timeout=")) _timeout = int.Parse(a.Substring(10));
            else if (a == "--mitm-all") _mitmAll = true;
            else if (a == "--trust") { Trust(); return; }
        }
        LoadRules();
        var l = new TcpListener(IPAddress.Loopback, _port);
        l.Start(256);
        L("proxy listening on 127.0.0.1:" + _port + " rules=" + _rules.Count + " mitmAll=" + _mitmAll);
        while (true)
        {
            TcpClient c = l.AcceptTcpClient();
            ThreadPool.QueueUserWorkItem(delegate(object o)
            {
                try { Handle((TcpClient)o); }
                catch (Exception e) { L("conn err " + e.Message); }
                finally { try { ((TcpClient)o).Close(); } catch { } }
            }, c);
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
            if (p.Length < 3) continue;
            // keep every field: field 4 is the KEY for "hash" rules. The old code truncated the
            // array to 3 entries, so hash rules silently sent the literal string "hash".
            var rule = new string[p.Length];
            for (int i = 0; i < p.Length; i++) rule[i] = p[i].Trim();
            rule[0] = rule[0].ToLowerInvariant();
            _rules.Add(rule);
        }
    }

    // suffix match on a dot boundary: "a.msqn.edu.vn" matches "msqn.edu.vn", "evilmsqn.edu.vn" does not
    static bool HostMatches(string host, string rule)
    {
        if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(rule)) return false;
        host = host.ToLowerInvariant();
        return host == rule || host.EndsWith("." + rule, StringComparison.Ordinal);
    }

    static bool NeedsMitm(string host)
    {
        if (_mitmAll) return true;
        for (int i = 0; i < _rules.Count; i++)
            if (HostMatches(host, _rules[i][0])) return true;
        return false;
    }

    static void Handle(TcpClient client)
    {
        client.ReceiveTimeout = _timeout;
        client.SendTimeout = _timeout;
        NetworkStream s = client.GetStream();
        string line = ReadLine(s);
        if (string.IsNullOrEmpty(line)) return;
        string[] parts = line.Split(' ');
        if (parts.Length < 2) return;

        if (parts[0].ToUpperInvariant() == "CONNECT")
        {
            string host = parts[1].Split(':')[0];
            int port = 443;
            string[] hp = parts[1].Split(':');
            if (hp.Length > 1) int.TryParse(hp[1], out port);

            // drain the CONNECT headers; whatever came after the blank line is already pipelined
            // data (first TLS record) and MUST be forwarded or the handshake dies with a partial
            // record - that is exactly the "connection lost" the old build produced.
            string extra;
            while ((extra = ReadLine(s)) != null && extra.Length > 0) { }

            if (!NeedsMitm(host))
            {
                Tunnel(s, host, port);
                return;
            }
            Mitm(s, host, port);
            return;
        }

        // plain HTTP (absolute-form request line)
        string full = line;
        string h;
        while ((h = ReadLine(s)) != null && h.Length != 0) full += "\r\n" + h;
        L("HTTP " + line);
        DumpHeaders(full);

        Uri u;
        try { u = new Uri(parts[1]); }
        catch { L("bad request line: " + line); return; }

        using (var up = Connect(u.Host, u.Port == -1 ? 80 : u.Port))
        {
            if (up == null) return;
            NetworkStream us = up.GetStream();
            string rewritten = Inject(full, u.Host, "http");
            byte[] hb = Encoding.ASCII.GetBytes(rewritten + "\r\n\r\n");
            us.Write(hb, 0, hb.Length);
            PumpBoth(s, us);
        }
    }

    // ---- blind tunnel (default) ------------------------------------------------------------

    static void Tunnel(NetworkStream client, string host, int port)
    {
        using (var up = Connect(host, port))
        {
            if (up == null)
            {
                byte[] bad = Encoding.ASCII.GetBytes("HTTP/1.1 502 Bad Gateway\r\n\r\n");
                try { client.Write(bad, 0, bad.Length); } catch { }
                return;
            }
            byte[] ok = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n");
            client.Write(ok, 0, ok.Length);
            L("TUNNEL " + host + ":" + port);
            PumpBoth(client, up.GetStream());
        }
    }

    static TcpClient Connect(string host, int port)
    {
        var t = new TcpClient();
        try
        {
            IAsyncResult ar = t.BeginConnect(host, port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(_timeout))
            {
                L("connect timeout " + host + ":" + port);
                try { t.Close(); } catch { }
                return null;
            }
            t.EndConnect(ar);
            t.ReceiveTimeout = _timeout;
            t.SendTimeout = _timeout;
            t.NoDelay = true;
            return t;
        }
        catch (Exception e)
        {
            L("connect failed " + host + ":" + port + " " + e.Message);
            try { t.Close(); } catch { }
            return null;
        }
    }

    // ---- MITM (only for hosts that need a header) ------------------------------------------

    static void Mitm(NetworkStream client, string host, int port)
    {
        byte[] ok = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n");
        client.Write(ok, 0, ok.Length);

        using (var tls = new SslStream(client, false))
        using (var up = Connect(host, port))
        {
            if (up == null) return;
            try
            {
                tls.AuthenticateAsServer(GetCert(host), false, ModernTls(), false);
            }
            catch (Exception e) { L("mitm handshake failed " + host + " " + e.Message); return; }

            using (var upTls = new SslStream(up.GetStream(), false, delegate { return true; }))
            {
                try { upTls.AuthenticateAsClient(host); }
                catch (Exception e) { L("upstream tls failed " + host + " " + e.Message); return; }

                string first = ReadHeaders(tls);
                if (first == null) return;
                L("MITM " + host + " : " + first.Split('\r')[0]);
                DumpHeaders(first);

                string rewritten = Inject(first, host, "https") + "\r\n\r\n";
                byte[] hb = Encoding.ASCII.GetBytes(rewritten);
                upTls.Write(hb, 0, hb.Length);
                upTls.Flush();
                PumpBoth(tls, upTls);
            }
        }
    }

    static SslProtocols ModernTls()
    {
        // Server side TLS 1.3 through SChannel only exists on Windows 11 / Server 2022 (build
        // 22000+). Advertising it on Windows 10 makes the handshake die half way, which the
        // browser reports as "connection lost".
        try
        {
            if (Environment.OSVersion.Version.Build >= 22000)
                return (SslProtocols)((int)SslProtocols.Tls12 | 12288);   // 12288 == Tls13
        }
        catch { }
        return SslProtocols.Tls12;
    }

    // ---- header injection ------------------------------------------------------------------

    static string Inject(string head, string host, string scheme)
    {
        string[] lines = head.Replace("\r\n", "\n").Split('\n');
        string firstLine = lines.Length > 0 ? lines[0] : "";
        string[] fp = firstLine.Split(' ');
        string path = fp.Length > 1 ? fp[1] : "/";
        string url = scheme + "://" + host + path;

        var keep = new List<string>();
        for (int i = 0; i < lines.Length; i++)
        {
            string l = lines[i];
            if (l.Length == 0) continue;
            if (i > 0)
            {
                int colon = l.IndexOf(':');
                if (colon > 0)
                {
                    string name = l.Substring(0, colon).Trim();
                    if (InjectedName(name)) { L("replace header " + name + " (" + url + ")"); continue; }
                }
            }
            keep.Add(l);
        }

        var sb = new StringBuilder();
        for (int i = 0; i < keep.Count; i++)
        {
            if (i > 0) sb.Append("\r\n");
            sb.Append(keep[i]);
        }

        for (int i = 0; i < _rules.Count; i++)
        {
            string[] r = _rules[i];
            if (!HostMatches(host, r[0])) continue;
            string value;
            if (r.Length >= 4 && r[2].Trim().Equals("hash", StringComparison.OrdinalIgnoreCase))
                value = Sha256(url.Split('#')[0] + r[3].Trim());
            else
                value = r[2];
            sb.Append("\r\n").Append(r[1]).Append(": ").Append(value);
            L("inject " + r[1] + " = " + value + "   (" + url + ")");
        }
        return sb.ToString();
    }

    static bool InjectedName(string name)
    {
        for (int i = 0; i < _rules.Count; i++)
            if (string.Equals(_rules[i][1], name, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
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
        string[] lines = head.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string t = lines[i].TrimEnd('\r');
            if (t.Length == 0) continue;
            L("   | " + t);
        }
    }

    // ---- framing helpers -------------------------------------------------------------------

    static string ReadLine(Stream s)
    {
        var sb = new StringBuilder(128);
        int b;
        while ((b = s.ReadByte()) != -1)
        {
            if (b == '\n') break;
            if (b != '\r') sb.Append((char)b);
            if (sb.Length > 16384) break;
        }
        return sb.Length == 0 ? null : sb.ToString();
    }

    static string ReadHeaders(Stream s)
    {
        var sb = new StringBuilder();
        string line;
        while ((line = ReadLine(s)) != null)
        {
            if (line.Length == 0) break;
            if (sb.Length > 0) sb.Append("\r\n");
            sb.Append(line);
            if (sb.Length > 256 * 1024) break;
        }
        return sb.Length == 0 ? null : sb.ToString();
    }

    // Both directions run on their own thread; the first one to finish shuts the pair down.
    static void PumpBoth(Stream a, Stream b)
    {
        var t = new Thread(delegate()
        {
            try { Pump(a, b); } catch { }
            try { b.Close(); } catch { }
        });
        t.IsBackground = true;
        t.Start();
        try { Pump(b, a); } catch { }
        try { a.Close(); } catch { }
    }

    static void Pump(Stream from, Stream to)
    {
        var buf = new byte[32768];
        int n;
        while ((n = from.Read(buf, 0, buf.Length)) > 0)
        {
            to.Write(buf, 0, n);
            to.Flush();
        }
    }

    // ---- certificates ----------------------------------------------------------------------

    static X509Certificate2 _ca;
    static string CaPfx { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ca.pfx"); } }
    static string CaCer { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ca.cer"); } }

    static X509Certificate2 CA()
    {
        if (_ca != null) return _ca;
        lock (_certs)
        {
            if (_ca != null) return _ca;
            if (File.Exists(CaPfx))
            {
                // ephemeral: no key container is written into the user profile
                _ca = new X509Certificate2(CaPfx, "seblab", X509KeyStorageFlags.Exportable | X509KeyStorageFlags.EphemeralKeySet);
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
                File.WriteAllBytes(CaPfx, ca.Export(X509ContentType.Pfx, "seblab"));
                File.WriteAllBytes(CaCer, ca.Export(X509ContentType.Cert));
                _ca = new X509Certificate2(File.ReadAllBytes(CaPfx), "seblab",
                    X509KeyStorageFlags.Exportable | X509KeyStorageFlags.EphemeralKeySet);
                L("created CA -> " + CaPfx + "  (run: Proxy.exe --trust)");
                return _ca;
            }
        }
    }

    static X509Certificate2 GetCert(string host)
    {
        lock (_certs)
        {
            X509Certificate2 hit;
            if (_certs.TryGetValue(host, out hit)) return hit;
            if (_certs.Count > 128) _certs.Clear();          // bounded: exam hosts are few

            X509Certificate2 ca = CA();
            // SChannel (server side of SslStream) needs a CAPI key container it can open, so an
            // EphemeralKeySet leaf cannot be used here. One *named* container per host instead of
            // the old anonymous per-connection container: reused across runs (no keygen cost) and
            // identifiable if it ever has to be cleaned up.
            var cp = new CspParameters(24);   // PROV_RSA_AES: SHA-256 capable, provider type 1 rejects SHA-256
            cp.KeyNumber = 1;                                 // AT_KEYEXCHANGE (required for TLS)
            cp.KeyContainerName = "sc_" + KeyNameFor(host);
            RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048, cp);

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
                X509Extension skiExt = ca.Extensions["2.5.29.14"];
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
            var serial = new byte[8];
            new RNGCryptoServiceProvider().GetBytes(serial);
            serial[0] &= 0x7F;                                   // positive serial
            X509Certificate2 leaf = req.Create(ca, DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(30), serial);
            if (!leaf.HasPrivateKey)
            {
                leaf = leaf.CopyWithPrivateKey(rsa);
            }
            _certs[host] = leaf;
            return leaf;
        }
    }

    // stable, filesystem friendly container name per host
    static string KeyNameFor(string host)
    {
        using (var sha = SHA1.Create())
        {
            byte[] h = sha.ComputeHash(Encoding.ASCII.GetBytes(host.ToLowerInvariant()));
            var sb = new StringBuilder();
            for (int i = 0; i < 8; i++) sb.Append(h[i].ToString("x2"));
            return sb.ToString();
        }
    }

    // Trust the local CA in the current user store - a real trust chain instead of the browser
    // switch --ignore-certificate-errors (which is itself a flag proctoring can look for).
    static void Trust()
    {
        X509Certificate2 ca = CA();
        var store = new X509Store(StoreName.Root, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadWrite);
        bool exists = false;
        foreach (X509Certificate2 c in store.Certificates)
            if (c.Thumbprint == ca.Thumbprint) exists = true;
        if (!exists) store.Add(new X509Certificate2(ca.Export(X509ContentType.Cert)));
        store.Close();
        Console.WriteLine(exists ? "CA already trusted: " + ca.Thumbprint : "CA trusted in CurrentUser\\Root: " + ca.Thumbprint);
    }
}

