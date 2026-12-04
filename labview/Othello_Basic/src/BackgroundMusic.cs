using System;
using System.Globalization;
using System.IO;
using System.Security;
using System.Threading;

namespace Othello.Basic {
    public sealed class BackgroundMusic : IDisposable {
        private readonly object gate = new object();
        private readonly string settingsFile;
        private readonly Func<short[], IDisposable> playLoop;
        private IDisposable output;
        private int trackIndex, revision;
        private bool enabled, active, disposed, preferencesSaved = true;
        private string status = "已关闭";

        public static string[] TrackNames { get { return (string[])MusicScore.Names.Clone(); } }
        public int TrackIndex { get { lock (gate) return trackIndex; } }
        public bool Enabled { get { lock (gate) return enabled; } }
        public string Status {
            get { lock (gate) return preferencesSaved ? status : status + " · 设置未保存"; }
        }
        public event EventHandler StateChanged;

        public BackgroundMusic(string settingsDirectory) : this(settingsDirectory, WaveLoop.Play) { }
        internal BackgroundMusic(string settingsDirectory, Func<short[], IDisposable> playLoop) {
            this.playLoop = playLoop;
            settingsFile = Path.Combine(settingsDirectory, "music.settings");
            try {
                if (File.Exists(settingsFile)) {
                    foreach (string line in File.ReadAllLines(settingsFile)) {
                        if (line == "enabled=1") enabled = true;
                        if (line == "enabled=0") enabled = false;
                        int number;
                        if (line.StartsWith("track=", StringComparison.Ordinal) &&
                            int.TryParse(line.Substring(6), NumberStyles.None, CultureInfo.InvariantCulture, out number) &&
                            number >= 0 && number < MusicScore.Names.Length) trackIndex = number;
                    }
                }
            } catch (IOException) { preferencesSaved = false; }
            catch (UnauthorizedAccessException) { preferencesSaved = false; }
            catch (SecurityException) { preferencesSaved = false; }
            status = enabled ? "等待运行" : "已关闭";
        }

        public void Activate() { Update(true, null, null, false); }
        public void Deactivate() { Update(false, null, null, false); }
        public void SetEnabled(bool value) { Update(null, value, null, false); }
        public void SelectTrack(int index) {
            if (index < 0 || index >= MusicScore.Names.Length) throw new ArgumentOutOfRangeException("index");
            Update(null, null, index, false);
        }
        public void Dispose() { Update(false, null, null, true); }

        private void Update(bool? run, bool? enable, int? select, bool disposing) {
            IDisposable previous;
            int request, track;
            bool start;
            lock (gate) {
                if (disposed || (!disposing && (run ?? active) == active &&
                    (enable ?? enabled) == enabled && (select ?? trackIndex) == trackIndex)) return;
                disposed = disposing;
                active = run ?? active;
                enabled = enable ?? enabled;
                trackIndex = select ?? trackIndex;
                if (enable.HasValue || select.HasValue) SavePreferences();
                previous = output;
                output = null;
                request = ++revision;
                track = trackIndex;
                start = active && enabled;
                status = !enabled ? "已关闭" : start ? "正在准备" : "等待运行";
            }
            if (previous != null) previous.Dispose();
            if (!disposing) NotifyChanged();
            if (start) ThreadPool.QueueUserWorkItem(delegate { Start(request, track); });
        }

        private void Start(int request, int track) {
            IDisposable candidate = null;
            try {
                lock (gate) { if (revision != request) return; }
                short[] samples = MusicScore.Render(track);
                lock (gate) { if (revision != request) return; }
                candidate = playLoop(samples);
                lock (gate) {
                    if (revision != request) return;
                    output = candidate;
                    candidate = null;
                    status = "正在播放";
                }
            } catch (Exception error) {
                lock (gate) {
                    if (revision != request) return;
                    enabled = false;
                    status = "无法播放 · " + error.Message;
                    SavePreferences();
                }
            } finally {
                // A slow device can finish opening after a later track/stop request.
                if (candidate != null) candidate.Dispose();
            }
            NotifyChanged();
        }

        private void NotifyChanged() {
            EventHandler handler = StateChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        // The small file is replaced atomically to survive interruption during a save.
        private void SavePreferences() {
            string temporary = settingsFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
                File.WriteAllText(temporary, (enabled ? "enabled=1" : "enabled=0") +
                    Environment.NewLine + "track=" + trackIndex.ToString(CultureInfo.InvariantCulture));
                if (File.Exists(settingsFile)) File.Replace(temporary, settingsFile, null);
                else {
                    try { File.Move(temporary, settingsFile); }
                    catch (IOException) {
                        if (!File.Exists(settingsFile)) throw;
                        File.Replace(temporary, settingsFile, null);
                    }
                }
                preferencesSaved = true;
            } catch (IOException) { preferencesSaved = false; }
            catch (UnauthorizedAccessException) { preferencesSaved = false; }
            catch (SecurityException) { preferencesSaved = false; }
            finally {
                try { if (File.Exists(temporary)) File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (SecurityException) { }
            }
        }
    }
}
