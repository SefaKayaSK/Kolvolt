using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Kolvolt
{
    enum UpdateStep { None, Found, Loading, Ready, Failed, Locked }

    /// <summary>
    /// Asks the project's own GitHub page whether there is a newer Kolvolt, and puts it in place of this one when the user
    /// says so. This is the only part of Kolvolt that uses the internet, and it sends nothing about the user or the controllers.
    /// </summary>
    sealed class Updater : IDisposable
    {
        public const string Page = "https://github.com/SefaKayaSK/Kolvolt/releases";
        const string FileName = "Kolvolt.exe", SumsName = "SHA256SUMS.txt";
        const int LargestFile = 20 * 1024 * 1024, LargestSums = 4096, PatienceMs = 15000;
        const int FirstLookMs = 5000, LookAgainMs = 24 * 60 * 60 * 1000, OfflineMs = 30 * 60 * 1000;

        readonly string page, exe;
        readonly Version mine;
        readonly object files = new object(); // held while the step or the two files change
        volatile UpdateStep step;
        volatile string version;              // "1.2", as in the tag without its v
        volatile int percent;
        bool closed;
        Timer clock;

        public UpdateStep Step { get { return step; } }
        public string NewVersion { get { return version; } }
        public int Percent { get { return percent; } }
        string Old { get { return exe + ".eski"; } }
        string Draft { get { return exe + ".yeni"; } }

        public Updater() : this(Page, Assembly.GetExecutingAssembly().Location, Assembly.GetExecutingAssembly().GetName().Version) { }
        internal Updater(string page, string exe, Version mine) { this.page = page; this.exe = exe; this.mine = mine; }

        /// <summary>Looks shortly after the start and then once a day; sooner again if the computer was offline.</summary>
        public void Begin()
        {
            clock = new Timer(delegate
            {
                RemoveOld();
                bool reached = Look();
                lock (files) if (!closed) clock.Change(reached ? LookAgainMs : OfflineMs, Timeout.Infinite);
            }, null, Timeout.Infinite, Timeout.Infinite);
            clock.Change(FirstLookMs, Timeout.Infinite);
        }

        /// <summary>True if the page answered. Being offline is normal and stays silent.</summary>
        internal bool Look()
        {
            if (step == UpdateStep.Loading || step == UpdateStep.Ready) return true;
            try
            {
                var ask = Request(page + "/latest");
                ask.Method = "HEAD";
                ask.AllowAutoRedirect = false; // the address it points to is the answer
                using (var answer = (HttpWebResponse)ask.GetResponse())
                {
                    string found = NewerIn(answer.Headers["Location"]);
                    lock (files) if (found != null && step != UpdateStep.Loading) { version = found; step = UpdateStep.Found; }
                }
                return true;
            }
            catch (Exception) { return false; } // whatever happens on the way, the controllers must keep working
        }

        /// <summary>The version in the address of a release of this project, if it is newer than this one.</summary>
        string NewerIn(string address)
        {
            var m = Regex.Match(address ?? "", "^" + Regex.Escape(page) + @"/tag/v([0-9]{1,4}(\.[0-9]{1,4}){1,3})\z");
            return m.Success && Full(Version.Parse(m.Groups[1].Value)) > Full(mine) ? m.Groups[1].Value : null;
        }

        // 1.2 and 1.2.0.0 are the same version, but .NET sees them as different.
        static Version Full(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision)); }

        public void LoadInBackground()
        {
            lock (files)
            {
                if (step != UpdateStep.Found && step != UpdateStep.Failed) return;
                percent = 0;
                step = UpdateStep.Loading;
            }
            ThreadPool.QueueUserWorkItem(delegate { Load(); });
        }

        /// <summary>Downloads the new version, checks it, and puts it in place. The running one keeps running from its new name.</summary>
        internal void Load()
        {
            try
            {
                string from = page + "/download/v" + version + "/";
                string want = DigestIn(Encoding.ASCII.GetString(Get(from + SumsName, LargestSums, false)));
                byte[] file = Get(from + FileName, LargestFile, true);
                if (want == null || Digest(file) != want) throw new InvalidDataException("Not the published file");
                File.WriteAllBytes(Draft, file);
                if (!IsExpected(Draft)) throw new InvalidDataException("Not the expected version");
                lock (files)
                {
                    if (closed) return;
                    File.Delete(Old);
                    File.Move(exe, Old);
                    try { File.Move(Draft, exe); }
                    catch { File.Move(Old, exe); throw; }
                    step = UpdateStep.Ready;
                }
            }
            catch (UnauthorizedAccessException) { step = UpdateStep.Locked; }
            catch (Exception) { step = UpdateStep.Failed; } // the user sees it and can try again
            finally { if (step != UpdateStep.Ready) Remove(Draft); }
        }

        /// <summary>The published fingerprint of Kolvolt.exe.</summary>
        static string DigestIn(string sums)
        {
            var m = Regex.Match(sums, "^([0-9a-f]{64}) [ *]" + Regex.Escape(FileName) + "\r?$", RegexOptions.Multiline);
            return m.Success ? m.Groups[1].Value : null;
        }

        static string Digest(byte[] file)
        {
            using (var sha = SHA256.Create()) return string.Concat(sha.ComputeHash(file).Select(b => b.ToString("x2")));
        }

        /// <summary>A file that says it is another version would offer the same update again and again.</summary>
        bool IsExpected(string path)
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            Version v;
            return info.FileDescription == "Kolvolt" && Version.TryParse(info.FileVersion, out v) && Full(v) == Full(Version.Parse(version));
        }

        HttpWebRequest Request(string address)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var r = (HttpWebRequest)WebRequest.Create(address);
            r.UserAgent = "Kolvolt";
            r.Timeout = r.ReadWriteTimeout = PatienceMs;
            return r;
        }

        byte[] Get(string address, int largest, bool count)
        {
            using (var answer = (HttpWebResponse)Request(address).GetResponse())
            using (var from = answer.GetResponseStream())
            using (var to = new MemoryStream())
            {
                // GitHub passes downloads on to another server of its own; that one has to be secure as well.
                if (answer.ResponseUri.Scheme != new Uri(page).Scheme) throw new InvalidDataException("Left the secure connection");
                var part = new byte[16384];
                int n;
                while ((n = from.Read(part, 0, part.Length)) > 0)
                {
                    to.Write(part, 0, n);
                    if (to.Length > largest) throw new InvalidDataException("Too large");
                    if (count && answer.ContentLength > 0) percent = (int)Math.Min(100, to.Length * 100 / answer.ContentLength);
                }
                return to.ToArray();
            }
        }

        /// <summary>Starts the new version. Only after this one has let go of the controllers. If Windows refuses it, the old one comes back.</summary>
        public void StartNew()
        {
            try { Start(); }
            catch (Win32Exception)
            {
                try { File.Delete(exe); File.Move(Old, exe); Start(); }
                catch (Win32Exception) { }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        void Start() { using (Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) })) { } }

        /// <summary>The version before this one stays until this one has run for a few seconds.</summary>
        internal void RemoveOld() { if (step != UpdateStep.Ready) Remove(Old); }

        static void Remove(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>Kolvolt is closing: files that are changing places finish first, and no new change begins.</summary>
        public void Dispose()
        {
            lock (files) closed = true;
            if (clock != null) clock.Dispose();
        }
    }
}
