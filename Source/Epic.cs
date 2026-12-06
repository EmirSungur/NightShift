// Reads the Epic Games Launcher's local files: its download queue, the records of games
// being installed, and its log (which is the only place a pause shows up).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace NightShift
{
    static class Epic
    {
        // Overridable so tests can point at fake folders.
        public static string DataOverride = null;
        public static string LogOverride = null;

        static string DataDir()
        {
            return DataOverride ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data");
        }

        static string LogFile()
        {
            return LogOverride ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"EpicGamesLauncher\Saved\Logs\EpicGamesLauncher.log");
        }

        public static bool Present()
        {
            return Directory.Exists(Path.Combine(DataDir(), "DownloadManager"));
        }

        static string Field(string text, string key)
        {
            return Regex.Match(text, "\"" + key + "\":\\s*\"((?:[^\"\\\\]|\\\\.)*)\"").Groups[1].Value.Replace(@"\\", @"\");
        }

        sealed class Record
        {
            public string ItemId, Name, Location;
            public long Size;
            public bool Incomplete;
            public DateTime Written;
        }

        static Record ReadRecord(string file)
        {
            string text = Steam.ReadShared(file);
            long size;
            long.TryParse(Regex.Match(text, "\"InstallSize\":\\s*(\\d+)").Groups[1].Value, out size);
            return new Record
            {
                ItemId = Field(text, "CatalogItemId"),
                Name = Field(text, "DisplayName"),
                Location = Field(text, "InstallLocation"),
                Size = size,
                Incomplete = Regex.Match(text, "\"bIsIncompleteInstall\":\\s*(true|false)").Groups[1].Value == "true",
                Written = File.GetLastWriteTime(file)
            };
        }

        static long FolderBytes(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return 0;
            long total = 0;
            try
            {
                foreach (FileInfo file in new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories))
                    total += file.Length;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return total;
        }

        // The log is parsed again only when its size has changed.
        static readonly object LogLock = new object();
        static string logPath;
        static long logLength;
        // Per game: when the last pause/resume/cancel event was logged (UTC) and whether it was a pause.
        static Dictionary<string, KeyValuePair<DateTime, bool>> logPaused = new Dictionary<string, KeyValuePair<DateTime, bool>>();

        // When the running Epic launcher started (UTC), or null if unknown.
        static DateTime? LauncherStart()
        {
            DateTime? start = null;
            try
            {
                foreach (Process p in Process.GetProcessesByName("EpicGamesLauncher"))
                    using (p)
                    {
                        DateTime t = p.StartTime.ToUniversalTime();
                        if (start == null || t < start.Value) start = t;
                    }
            }
            catch (Exception) { }
            return start;
        }

        // True for a game whose last log event is "pause requested", false after "resume".
        // A pause logged before the launcher was last started no longer holds: the launcher
        // resumes its queue on its own when it starts.
        static Dictionary<string, bool> ReadPauses()
        {
            Dictionary<string, KeyValuePair<DateTime, bool>> events = ReadPauseEvents();
            DateTime? start = LauncherStart();
            var result = new Dictionary<string, bool>();
            foreach (var e in events)
                result[e.Key] = e.Value.Value && (start == null || e.Value.Key >= start.Value);
            return result;
        }

        static Dictionary<string, KeyValuePair<DateTime, bool>> ReadPauseEvents()
        {
            lock (LogLock)
            {
                string file = LogFile();
                if (!File.Exists(file)) return new Dictionary<string, KeyValuePair<DateTime, bool>>();
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (file == logPath && stream.Length == logLength) return logPaused;
                    stream.Seek(Math.Max(0, stream.Length - 2 * 1024 * 1024L), SeekOrigin.Begin);
                    string text;
                    using (var reader = new StreamReader(stream, Encoding.UTF8)) text = reader.ReadToEnd();

                    var result = new Dictionary<string, KeyValuePair<DateTime, bool>>();
                    foreach (Match m in Regex.Matches(text,
                        @"\[(\d{4})\.(\d\d)\.(\d\d)-(\d\d)\.(\d\d)\.(\d\d):\d+\]\[[^\]]*\]LogDownloadManager: (Pause is requested|Resume of active installation is requested|Cancel[^\r\n]*?) for the [0-9a-f]{32}:([0-9a-f]{32}):"))
                    {
                        var time = new DateTime(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value),
                            int.Parse(m.Groups[4].Value), int.Parse(m.Groups[5].Value), int.Parse(m.Groups[6].Value), DateTimeKind.Utc);
                        result[m.Groups[8].Value] = new KeyValuePair<DateTime, bool>(time, m.Groups[7].Value.StartsWith("Pause"));
                    }

                    logPath = file;
                    logLength = new FileInfo(file).Length;
                    logPaused = result;
                    return result;
                }
            }
        }

        // Returns the games Epic is installing or has queued (pending) and the installed ones.
        // Anything unexpected throws, so a failed read can never look like "nothing left".
        public static List<SteamApp> Read(out Progress progress)
        {
            progress = null;
            string data = DataDir();
            var apps = new List<SteamApp>();

            // The queue, in the order Epic works through it: the first entry is the active one.
            var queue = new List<string[]>();
            foreach (string file in Directory.GetFiles(Path.Combine(data, "DownloadManager"), "DownloadState_*.json"))
            {
                string text = Steam.ReadShared(file).Trim();
                if (!text.StartsWith("[")) throw new InvalidDataException("Unexpected Epic download state");
                MatchCollection ids = Regex.Matches(text,
                    "\"AppId\":\\s*\\{\\s*\"NamespaceId\":\\s*\"([^\"]*)\",\\s*\"ItemId\":\\s*\"([^\"]*)\",\\s*\"AppName\":\\s*\"([^\"]*)\"");
                MatchCollection dests = Regex.Matches(text, "\"DestinationPath\":\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
                if (ids.Count != dests.Count) throw new InvalidDataException("Unexpected Epic download state");
                for (int i = 0; i < ids.Count; i++)
                    queue.Add(new[] { ids[i].Groups[2].Value, ids[i].Groups[3].Value, dests[i].Groups[1].Value.Replace(@"\\", @"\") });
            }

            // Records of games being installed (pending) and finished installs.
            var pending = new Dictionary<string, Record>();
            string pendingDir = Path.Combine(data, "Manifests", "Pending");
            if (Directory.Exists(pendingDir))
                foreach (string file in Directory.GetFiles(pendingDir, "*.item"))
                {
                    Record r = ReadRecord(file);
                    if (r.ItemId.Length > 0) pending[r.ItemId] = r;
                }
            string manifests = Path.Combine(data, "Manifests");
            if (Directory.Exists(manifests))
                foreach (string file in Directory.GetFiles(manifests, "*.item"))
                {
                    Record r = ReadRecord(file);
                    if (r.ItemId.Length > 0 && !r.Incomplete)
                        apps.Add(new SteamApp { Id = "epic:" + r.ItemId, Store = "epic", Name = r.Name, Installed = true, Written = r.Written });
                }

            Dictionary<string, bool> paused = queue.Count > 0 ? ReadPauses() : new Dictionary<string, bool>();
            for (int i = 0; i < queue.Count; i++)
            {
                string itemId = queue[i][0];
                Record r;
                pending.TryGetValue(itemId, out r);
                string name = r != null && r.Name.Length > 0 ? r.Name
                    : Path.GetFileName(queue[i][2].TrimEnd('\\')).Length > 0 ? Path.GetFileName(queue[i][2].TrimEnd('\\')) : queue[i][1];
                long total = r != null ? r.Size : 0;
                long done = r != null ? FolderBytes(r.Location) : 0;
                apps.Add(new SteamApp
                {
                    Id = "epic:" + itemId, Store = "epic", Name = name, Pending = true, Started = i == 0,
                    Total = total, Done = done, Written = r != null ? r.Written : DateTime.Now
                });

                if (i == 0 && total > 0)
                {
                    bool isPaused;
                    paused.TryGetValue(itemId, out isPaused);
                    // Until Epic removes the game from its queue, the download is not finished.
                    progress = new Progress { Id = "epic:" + itemId, Name = name, Total = total, Ratio = Math.Min(0.99, (double)done / total), Paused = isPaused };
                }
            }
            return apps;
        }
    }
}
