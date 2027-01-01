using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Velopack;
using Velopack.Sources;

namespace FortyOne.AudioSwitcher
{
    public static class ReleaseUpdates
    {
        public const string Repository = "https://github.com/gavinc/AudioSwitcher";
        public const string Releases = Repository + "/releases";
        public const string Issues = Repository + "/issues";
        public const string PackageId = "Gavinc.AudioSwitcher";

        private static UpdateManager Manager()
        { return new UpdateManager(new GithubSource(Repository, null, false)); }

        public static bool IsInstalled
        { get { try { return Manager().IsInstalled; } catch { return false; } } }

        public static string CurrentVersion
        {
            get
            {
                try
                {
                    var manager = Manager();
                    if (manager.IsInstalled && manager.CurrentVersion != null)
                        return manager.CurrentVersion.ToString();
                }
                catch { }
                var entry = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
                var v = entry.GetName().Version;
                return v != null ? v.ToString(3) : "3.0.0";
            }
        }

        public static string StableExecutable
        {
            get
            {
                var entry = Assembly.GetEntryAssembly();
                var executable = entry != null && !string.IsNullOrEmpty(entry.Location)
                    ? entry.Location
                    : Path.Combine(AppContext.BaseDirectory, "AudioSwitcher.exe");
                var exeDir = Path.GetDirectoryName(executable);
                var parent = string.IsNullOrEmpty(exeDir) ? null : Directory.GetParent(exeDir);
                var launcher = parent == null ? null : Path.Combine(parent.FullName, "AudioSwitcher.exe");
                return launcher != null && File.Exists(Path.Combine(parent.FullName, "Update.exe")) && File.Exists(launcher)
                    ? launcher
                    : executable;
            }
        }

        public static async Task<UpdateInfo> CheckAsync()
        {
            var manager = Manager();
            if (!manager.IsInstalled)
                throw new InvalidOperationException("Install the AudioSwitcher release to enable automatic updates.");
            return await manager.CheckForUpdatesAsync().ConfigureAwait(false);
        }

        public static async Task DownloadAsync(UpdateInfo update, Action<int> progress)
        {
            if (update == null) throw new ArgumentNullException(nameof(update));
            await Manager().DownloadUpdatesAsync(update, progress).ConfigureAwait(false);
        }

        public static void ApplyAndRestart(UpdateInfo update, string[] arguments = null)
        { Manager().ApplyUpdatesAndRestart(update.TargetFullRelease, arguments); }

        public static void Log(string message, string appDataDirectory = null)
        {
            try
            {
                var folder = string.IsNullOrWhiteSpace(appDataDirectory)
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioSwitcher")
                    : appDataDirectory;
                Directory.CreateDirectory(folder);
                File.AppendAllText(Path.Combine(folder, "Updates.log"), DateTime.Now.ToString("s") + " " + message + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // Headless diagnostics run before normal startup, so release smoke tests do
        // not initialize routing, touch microphone settings or acquire the UI mutex.
        public static bool RunDiagnostics(string[] args)
        {
            if (args == null) return false;
            if (Array.IndexOf(args, "--update-check") < 0 &&
                Array.IndexOf(args, "--update-install") < 0 &&
                Array.IndexOf(args, "--installation-info") < 0)
                return false;

            var index = Array.IndexOf(args, "--output");
            if (index < 0 || index + 1 >= args.Length)
                throw new ArgumentException("Update diagnostics require --output <file>.");

            var path = Path.GetFullPath(args[index + 1]);
            var update = Array.IndexOf(args, "--installation-info") >= 0
                ? null
                : CheckAsync().GetAwaiter().GetResult();

            var result = new
            {
                Installed = IsInstalled,
                Current = CurrentVersion,
                Available = update == null ? null : update.TargetFullRelease.Version.ToString(),
                Repository = Repository
            };
            File.WriteAllText(path, JsonConvert.SerializeObject(result));

            if (update != null && Array.IndexOf(args, "--update-install") >= 0)
            {
                DownloadAsync(update, null).GetAwaiter().GetResult();
                ApplyAndRestart(update, new[] { "--update-check", "--output", path });
            }
            return true;
        }
    }
}
