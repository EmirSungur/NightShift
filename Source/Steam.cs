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
        public string Store = "steam";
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
        public bool Paused;
        public string Phase;
    }

    sealed class SteamData
    {
        public List<SteamApp> Apps = new List<SteamApp>();
        public List<SteamApp> Pending = new List<SteamApp>();
        // The active download of each store, if any
        public Progress SteamProgress;
        public Progress EpicProgress;
        // Which launchers are installed
        public bool HasSteam;
        public bool HasEpic;
    }

    static class Steam
    {
        // Overridable so tests can point at a fake Steam folder.
        public static string PathOverride = null;

        public static bool Installed()
        {
            if (PathOverride != null) return true;
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                return key != null && key.GetValue("SteamPath") is string;
        }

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
        internal static string ReadShared(string file)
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
            // Steam's own state lines tell whether an update is queued or merely available.
            LogState log = null;
            try { log = ReadLog(Path.Combine(SteamPath(), @"logs\content_log.txt")); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            string vdf = ReadShared(Path.Combine(SteamPath(), @"steamapps\libraryfolders.vdf"));
            foreach (Match match in Regex.Matches(vdf, "\"path\"\\s+\"([^\"]+)\""))
            {
                string folder = Path.Combine(match.Groups[1].Value.Replace(@"\\", @"\"), "steamapps");
                if (!Directory.Exists(folder)) continue;
                foreach (string file in Directory.GetFiles(folder, "appmanifest_*.acf"))
                {
                    string text = ReadShared(file);
                    long flags = Number(text, "StateFlags");
                    string id = Value(text, "appid");
                    bool queued = false;
                    if (log != null) log.Queued.TryGetValue(id, out queued);
                    apps.Add(new SteamApp
                    {
                        Id = id,
                        Name = Value(text, "name"),
                        Installed = flags == 4,
                        // 2 = update required, 1024 = update started. An update that is only
                        // available (not started, not queued, or scheduled for later) is not pending.
                        Pending = (flags & 1026) != 0 && ((flags & 1024) != 0 || (queued && Number(text, "ScheduledAutoUpdate") == 0)),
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
            // The app that was running when each sample was logged (null when the log does not say).
            public readonly List<string> SampleApp = new List<string>();
            public readonly Dictionary<string, bool> Running = new Dictionary<string, bool>();
            public readonly Dictionary<string, string> Stage = new Dictionary<string, string>();
            public readonly Dictionary<string, bool> Suspended = new Dictionary<string, bool>();
            public readonly Dictionary<string, bool> Queued = new Dictionary<string, bool>();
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

                // The last 2 MB: state lines are rare, so they must reach back far enough.
                stream.Seek(Math.Max(0, length - 2 * 1024 * 1024L), SeekOrigin.Begin);
                string[] lines;
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    lines = reader.ReadToEnd().Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);

                var state = new LogState();
                string current = null;
                foreach (string raw in lines)
                {
                    string line = raw.TrimEnd('\r');
                    Match m = Regex.Match(line, @"AppID (\d+) App update changed : (.*)$", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        state.Running[m.Groups[1].Value] = m.Groups[2].Value.Contains("Running");
                        state.Stage[m.Groups[1].Value] = m.Groups[2].Value;
                        if (state.Running[m.Groups[1].Value]) current = m.Groups[1].Value;
                        else if (current == m.Groups[1].Value) current = null;
                        continue;
                    }
                    m = Regex.Match(line, @"AppID (\d+) state changed :", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        state.Suspended[m.Groups[1].Value] = line.TrimEnd().EndsWith("(Suspended)");
                        // Real states seen in the log: "Update Required," (not queued) versus
                        // "...Update Queued,", "...Update Running," or "...Update Started,".
                        state.Queued[m.Groups[1].Value] = line.Contains("Update Queued") || line.Contains("Update Running")
                            || line.Contains("Update Started") || line.Contains("Update Paused");
                        continue;
                    }
                    m = Regex.Match(line, @"^\[([\d-]+ [\d:]+)\] Current download rate: ([\d.]+) Mbps");
                    DateTime time;
                    double rate;
                    if (m.Success
                        && DateTime.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out time)
                        && double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out rate))
                    {
                        state.Samples.Add(new KeyValuePair<DateTime, double>(time, rate * 1000000 / 8));
                        state.SampleApp.Add(current);
                    }
                }

                logPath = file;
                logLength = length;
                logState = state;
                return state;
            }
        }

        // Steam does not update the manifest while downloading; the amount since the last
        // write is estimated from the per-minute rate lines in the log. (No remaining-time
        // estimate is made: it was not reliable.)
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
            // Only samples logged while this app was running (or while the log names no app) count:
            // another game's download in between must not be added to this one.
            for (int i = 0; i < samples.Count; i++)
                if (samples[i].Key > active.Written && (log.SampleApp[i] == null || log.SampleApp[i] == active.Id))
                    done += samples[i].Value * 61;
            // The estimate is capped at 99%; only the manifest can say the download is complete.
            done = active.Done >= active.Total ? active.Total : Math.Min(done, active.Total * 0.99);

            // Working without downloading: Steam is checking or moving files on disk.
            string phase = null, stage;
            if (!paused && flag(running, active.Id) && log.Stage.TryGetValue(active.Id, out stage) && !stage.Contains("Downloading"))
            {
                if (stage.Contains("Verifying") || stage.Contains("Validating")) phase = "verifying";
                else if (stage.Contains("Staging") || stage.Contains("Committing")) phase = "installing";
            }

            return new Progress { Phase = phase, Id = active.Id, Name = active.Name, Ratio = done / active.Total, Total = active.Total, Paused = paused };
        }

        // Reads every supported launcher. A launcher that is installed but cannot be read makes
        // the whole read fail: a failed read must never look like "nothing left to download".
        public static SteamData Read()
        {
            var data = new SteamData();

            if (Installed())
            {
                data.HasSteam = true;
                List<SteamApp> steamApps = ReadApps();
                List<SteamApp> steamPending = steamApps.Where(a => a.Pending).ToList();
                data.Apps.AddRange(steamApps);
                data.Pending.AddRange(steamPending);
                data.SteamProgress = ReadProgress(steamPending);
            }
            if (Epic.Present())
            {
                data.HasEpic = true;
                Progress epicProgress;
                List<SteamApp> epicApps = Epic.Read(out epicProgress);
                data.Apps.AddRange(epicApps);
                data.Pending.AddRange(epicApps.Where(a => a.Pending));
                data.EpicProgress = epicProgress;
            }
            if (!data.HasSteam && !data.HasEpic) throw new InvalidOperationException("No supported launcher found");
            return data;
        }
    }
}
