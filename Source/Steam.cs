// Reads Steam's local files: library folders, app manifests and the content log.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace NightShift
{
    sealed class SteamApp
    {
        public string Id;
        public string Name;
        public bool Installed;
        public bool Pending;
        public bool Started;
        public long Total;
        public long Done;
        public DateTime Written;
    }

    sealed class Progress
    {
        public string Id;
        public string Name;
        public double Ratio;
        public long Total;
        public double? Seconds;
        public bool Paused;
        public string Phase;
    }

    sealed class SteamData
    {
        public List<SteamApp> Apps;
        public List<SteamApp> Pending;
        public Progress Progress;
    }

    static class Steam
    {
        // Overridable so tests can point at a fake Steam folder.
        public static string PathOverride = null;

        static string SteamPath()
        {
            if (PathOverride != null) return PathOverride;
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
            {
                string path = key == null ? null : key.GetValue("SteamPath") as string;
                if (path == null) throw new InvalidOperationException("Steam not found");
                return path.Replace('/', '\\');
            }
        }

        // Steam keeps these files open, so they are opened with shared access.
        static string ReadShared(string file)
        {
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        static string Value(string text, string key)
        {
            return Regex.Match(text, "\"" + key + "\"\\s+\"([^\"]*)\"").Groups[1].Value;
        }

        static long Number(string text, string key)
        {
            string value = Value(text, key);
            return value.Length == 0 ? 0 : long.Parse(value, CultureInfo.InvariantCulture);
        }

        public static List<SteamApp> ReadApps()
        {
            var apps = new List<SteamApp>();
            string vdf = ReadShared(Path.Combine(SteamPath(), @"steamapps\libraryfolders.vdf"));
            foreach (Match match in Regex.Matches(vdf, "\"path\"\\s+\"([^\"]+)\""))
            {
                string folder = Path.Combine(match.Groups[1].Value.Replace(@"\\", @"\"), "steamapps");
                if (!Directory.Exists(folder)) continue;
                foreach (string file in Directory.GetFiles(folder, "appmanifest_*.acf"))
                {
                    string text = ReadShared(file);
                    long flags = Number(text, "StateFlags");
                    apps.Add(new SteamApp
                    {
                        Id = Value(text, "appid"),
                        Name = Value(text, "name"),
                        Installed = flags == 4,
                        // 2 = update required, 1024 = update started
                        Pending = (flags & 1026) != 0 && ((flags & 1024) != 0 || Number(text, "ScheduledAutoUpdate") == 0),
                        Started = (flags & 1024) != 0,
                        Total = Number(text, "BytesToDownload"),
                        Done = Number(text, "BytesDownloaded"),
                        Written = File.GetLastWriteTime(file)
                    });
                }
            }
            return apps;
        }

        sealed class LogState
        {
            public readonly List<KeyValuePair<DateTime, double>> Samples = new List<KeyValuePair<DateTime, double>>();
            public readonly Dictionary<string, bool> Running = new Dictionary<string, bool>();
            public readonly Dictionary<string, string> Stage = new Dictionary<string, string>();
            public readonly Dictionary<string, bool> Suspended = new Dictionary<string, bool>();
        }

        static readonly object LogLock = new object();
        static string logPath;
        static long logLength;
        static LogState logState;

        // The log is parsed again only when its size has changed since the last read.
        static LogState ReadLog(string file)
        {
            lock (LogLock)
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long length = stream.Length;
                if (logState != null && file == logPath && length == logLength) return logState;

                // last 3000 lines
                stream.Seek(Math.Max(0, length - 3000 * 300L), SeekOrigin.Begin);
                string[] lines;
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    lines = reader.ReadToEnd().Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);

                var state = new LogState();
                foreach (string raw in lines.Skip(Math.Max(0, lines.Length - 3000)))
                {
                    string line = raw.TrimEnd('\r');
                    Match m = Regex.Match(line, @"AppID (\d+) App update changed : (.*)$", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        state.Running[m.Groups[1].Value] = m.Groups[2].Value.Contains("Running");
                        state.Stage[m.Groups[1].Value] = m.Groups[2].Value;
                        continue;
                    }
                    m = Regex.Match(line, @"AppID (\d+) state changed :", RegexOptions.IgnoreCase);
                    if (m.Success) { state.Suspended[m.Groups[1].Value] = line.TrimEnd().EndsWith("(Suspended)"); continue; }
                    m = Regex.Match(line, @"^\[([\d-]+ [\d:]+)\] Current download rate: ([\d.]+) Mbps");
                    DateTime time;
                    double rate;
                    if (m.Success
                        && DateTime.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out time)
                        && double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out rate))
                        state.Samples.Add(new KeyValuePair<DateTime, double>(time, rate * 1000000 / 8));
                }

                logPath = file;
                logLength = length;
                logState = state;
                return state;
            }
        }

        // Steam does not update the manifest while downloading; the amount since the last
        // write is estimated from the per-minute rate lines in the log.
        public static Progress ReadProgress(List<SteamApp> pending)
        {
            List<SteamApp> started = pending.Where(a => a.Started && a.Total > 0).ToList();
            if (started.Count == 0) return null;

            LogState log;
            try { log = ReadLog(Path.Combine(SteamPath(), @"logs\content_log.txt")); }
            catch (IOException) { log = new LogState(); }

            var samples = log.Samples;
            var running = log.Running;
            var suspended = log.Suspended;

            Func<Dictionary<string, bool>, string, bool> flag = (map, id) => { bool value; return map.TryGetValue(id, out value) && value; };

            // Active download: the one the log reports as running; otherwise the latest
            // written manifest that is not suspended.
            SteamApp active = started.FirstOrDefault(a => flag(running, a.Id))
                ?? started.OrderBy(a => flag(suspended, a.Id)).ThenByDescending(a => a.Written).First();
            bool paused = flag(suspended, active.Id) && !flag(running, active.Id);

            double done = active.Done;
            foreach (var sample in samples)
                if (sample.Key > active.Written) done += sample.Value * 61;
            // The estimate is capped at 99%; only the manifest can say the download is complete.
            done = active.Done >= active.Total ? active.Total : Math.Min(done, active.Total * 0.99);

            double remaining = active.Total - done;
            foreach (SteamApp app in pending)
                if (app.Id != active.Id) remaining += Math.Max(0, app.Total - app.Done);

            // Average speed of the last few minutes; old samples do not count.
            DateTime limit = DateTime.Now.AddMinutes(-6);
            var recent = samples.Where(s => s.Key > limit).ToList();
            recent = recent.Skip(Math.Max(0, recent.Count - 5)).ToList();
            double speed = recent.Count > 0 ? recent.Average(s => s.Value) : 0;

            double? seconds = null;
            if (speed > 100000 && !paused) seconds = remaining / speed;

            // Working without downloading: Steam is checking or moving files on disk.
            string phase = null, stage;
            if (!paused && flag(running, active.Id) && log.Stage.TryGetValue(active.Id, out stage) && !stage.Contains("Downloading"))
            {
                if (stage.Contains("Verifying") || stage.Contains("Validating")) phase = "Dosyalar doğrulanıyor";
                else if (stage.Contains("Staging") || stage.Contains("Committing")) phase = "Dosyalar yerleştiriliyor";
            }
            if (phase != null) seconds = null;

            return new Progress { Phase = phase, Id = active.Id, Name = active.Name, Ratio = done / active.Total, Total = active.Total, Seconds = seconds, Paused = paused };
        }

        public static SteamData Read()
        {
            List<SteamApp> apps = ReadApps();
            List<SteamApp> pending = apps.Where(a => a.Pending).ToList();
            return new SteamData { Apps = apps, Pending = pending, Progress = ReadProgress(pending) };
        }
    }
}
