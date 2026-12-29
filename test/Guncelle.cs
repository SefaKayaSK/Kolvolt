using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Kolvolt
{
    /// <summary>Tests for the update button against a pretend GitHub on this computer. Nothing goes to the internet.</summary>
    static class Guncelle
    {
        static string place, exe, latest, sums;
        static byte[] file;
        static int promised; // bytes the server announces but does not send

        public static void Run(Action<string, bool, string> check)
        {
            string built = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\Kolvolt.exe");
            byte[] real = File.ReadAllBytes(built);
            string version = System.Diagnostics.FileVersionInfo.GetVersionInfo(built).FileVersion;

            var find = new TcpListener(IPAddress.Loopback, 0);
            find.Start(); int port = ((IPEndPoint)find.LocalEndpoint).Port; find.Stop();
            string site = "http://localhost:" + port + "/Kolvolt/releases";
            place = Path.Combine(Path.GetTempPath(), "kolvolt-guncelle-" + port);
            Directory.CreateDirectory(place);
            exe = Path.Combine(place, "Kolvolt (1).exe"); // people keep the name their browser gave it

            var server = new HttpListener();
            server.Prefixes.Add("http://localhost:" + port + "/");
            var away = new Updater(site, exe, new Version(1, 0));
            check("guncelleme: internet yokken sessiz", !away.Look() && away.Step == UpdateStep.None, "");
            server.Start();
            new Thread(() => { try { while (true) Answer(server.GetContext()); } catch (HttpListenerException) { } catch (ObjectDisposedException) { } }) { IsBackground = true }.Start();
            try
            {
                var wrong = new[] { "/tag/v1.1.1", "/tag/v1.1", "/tag/v1.0.9", "/tag/v0.9", "/tag/v2.0-beta", "/tag/2.0", "/tag/v2", "/tag/v2.0/../../x", "/tag/v2.0?x", "/tag/v99999.0", "/tag/v2.0\n", "" }
                    .Select(t => site + t).Concat(new[] { null, "https://example.com/Kolvolt/releases/tag/v2.0", "/Kolvolt/releases/tag/v2.0", "javascript:x/tag/v2.0" })
                    .Where(t => { latest = t; var u = new Updater(site, exe, new Version(1, 1, 1, 0)); return !u.Look() || u.Step != UpdateStep.None; }).ToArray();
                check("guncelleme: eski, ayni ve yabanci surumler onerilmiyor", wrong.Length == 0, string.Join(" ", wrong));
                var same = Seen(site, "1.2", new Version(1, 2, 0, 0));
                check("guncelleme: 1.2 ile 1.2.0.0 ayni sayiliyor", same.Step == UpdateStep.None, "");
                var newer = Seen(site, "1.10", new Version(1, 9, 0, 0));
                check("guncelleme: 1.10, 1.9'dan yeni", newer.Step == UpdateStep.Found && newer.NewVersion == "1.10", newer.NewVersion ?? "yok");

                check("guncelleme: dogru dosya kuruluyor, eskisi yanda duruyor", Try(site, version, real, Sum(real)) == UpdateStep.Ready && File.ReadAllBytes(exe).SequenceEqual(real) && File.ReadAllText(exe + ".eski") == "eski surum" && Files() == 2, Files() + " dosya");
                new Updater(site, exe, new Version(version)).RemoveOld();
                check("guncelleme: eski dosya sonraki acilista siliniyor", Files() == 1, Files() + " dosya");

                var changed = (byte[])real.Clone(); changed[changed.Length / 2] ^= 1;
                Refused(check, "bir biti degismis dosya", Try(site, version, changed, Sum(real)));
                Refused(check, "parmak izi olmayan surum", Try(site, version, real, null));
                Refused(check, "bozuk parmak izi listesi", Try(site, version, real, "Kolvolt.exe"));
                Refused(check, "baska dosyanin parmak izi", Try(site, version, real, Sum(real).Replace("Kolvolt.exe", "Baska.exe")));
                Refused(check, "surumu tutmayan dosya", Try(site, "9.9", real, Sum(real)));
                var junk = Encoding.ASCII.GetBytes("bu bir program degil");
                Refused(check, "program olmayan dosya", Try(site, version, junk, Sum(junk)));
                Refused(check, "olmayan dosya", Try(site, version, null, Sum(real)));
                var huge = new byte[21 * 1024 * 1024];
                Refused(check, "asiri buyuk dosya", Try(site, version, huge, Sum(huge)));
                promised = 5000;
                Refused(check, "yarida kesilen indirme", Try(site, version, real, Sum(real)));
                promised = 0;

                Directory.CreateDirectory(exe + ".yeni"); // Windows answers as it does for a folder without permission
                var step = Try(site, version, real, Sum(real));
                Directory.Delete(exe + ".yeni");
                check("guncelleme: yazilamayan klasor soyleniyor", step == UpdateStep.Locked && File.ReadAllText(exe) == "eski surum", step.ToString());

                Fresh(version, real, Sum(real));
                var closing = Seen(site, version, new Version(1, 0));
                closing.Dispose(); closing.Load();
                check("guncelleme: Kolvolt kapanirken dosyaya dokunulmuyor", File.ReadAllText(exe) == "eski surum" && Files() == 1, "");
            }
            finally { server.Close(); Directory.Delete(place, true); }
        }

        static void Refused(Action<string, bool, string> check, string what, UpdateStep step)
        {
            check("guncelleme: " + what + " kurulmuyor", step == UpdateStep.Failed && File.ReadAllText(exe) == "eski surum" && Files() == 1, "");
        }

        static int Files() { return Directory.GetFileSystemEntries(place).Length; }
        static string Sum(byte[] b) { using (var s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLower() + "  Kolvolt.exe\r\n"; }

        static void Fresh(string version, byte[] program, string list)
        {
            foreach (string f in Directory.GetFiles(place)) File.Delete(f);
            File.WriteAllText(exe, "eski surum");
            file = program; sums = list;
        }
        static Updater Seen(string site, string version, Version mine)
        {
            latest = site + "/tag/v" + version;
            var u = new Updater(site, exe, mine);
            u.Look();
            return u;
        }
        static UpdateStep Try(string site, string version, byte[] program, string list)
        {
            Fresh(version, program, list);
            var u = Seen(site, version, new Version(1, 0));
            if (u.Step == UpdateStep.Found) u.Load();
            return u.Step;
        }

        static void Answer(HttpListenerContext c)
        {
            string path = c.Request.Url.AbsolutePath;
            try
            {
                if (path.EndsWith("/latest")) { c.Response.StatusCode = 302; if (latest != null) c.Response.Headers["Location"] = latest.Replace("\n", "%0A"); c.Response.Close(); return; }
                byte[] b = path.EndsWith("/SHA256SUMS.txt") ? (sums == null ? null : Encoding.ASCII.GetBytes(sums)) : path.EndsWith("/Kolvolt.exe") ? file : null;
                if (b == null) { c.Response.StatusCode = 404; c.Response.Close(); return; }
                bool cut = promised > 0 && b == file;
                c.Response.ContentLength64 = b.Length + (cut ? promised : 0);
                c.Response.OutputStream.Write(b, 0, b.Length);
                if (cut) c.Response.Abort(); else c.Response.Close();
            }
            catch (HttpListenerException) { } // the other side hung up, as it should for a file that is too large
        }
    }
}
