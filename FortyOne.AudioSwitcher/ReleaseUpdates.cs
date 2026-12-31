using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Velopack;
using Velopack.Sources;

namespace FortyOne.AudioSwitcher
{
    internal static class ReleaseUpdates
    {
        internal const string Repository = "https://github.com/gavinc/AudioSwitcher";
        internal const string Releases = Repository + "/releases";
        internal const string Issues = Repository + "/issues";
        internal const string PackageId = "Gavinc.AudioSwitcher";
        private static UpdateManager Manager()
        { return new UpdateManager(new GithubSource(Repository, null, false)); }
        internal static bool IsInstalled
        { get { try { return Manager().IsInstalled; } catch { return false; } } }
        internal static string CurrentVersion
        { get { try { var manager=Manager(); if(manager.IsInstalled)return manager.CurrentVersion.ToString(); } catch { } return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }
        internal static string StableExecutable
        {
            get {
                var executable = Assembly.GetEntryAssembly().Location;
                var parent = Directory.GetParent(Path.GetDirectoryName(executable));
                var launcher = parent == null ? null : Path.Combine(parent.FullName, "AudioSwitcher.exe");
                return launcher != null && File.Exists(Path.Combine(parent.FullName,"Update.exe")) && File.Exists(launcher) ? launcher : executable;
            }
        }
        internal static async Task<UpdateInfo> CheckAsync()
        {
            var manager=Manager();
            if(!manager.IsInstalled)throw new InvalidOperationException("Install the AudioSwitcher release to enable automatic updates.");
            return await manager.CheckForUpdatesAsync().ConfigureAwait(false);
        }
        internal static async Task DownloadAsync(UpdateInfo update, Action<int> progress)
        {
            if(update==null)throw new ArgumentNullException("update");
            await Manager().DownloadUpdatesAsync(update, progress).ConfigureAwait(false);
        }
        internal static void ApplyAndRestart(UpdateInfo update, string[] arguments = null)
        { Manager().ApplyUpdatesAndRestart(update.TargetFullRelease, arguments); }
        internal static void Log(string message)
        {
            try {
                var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AudioSwitcher");
                Directory.CreateDirectory(folder);File.AppendAllText(Path.Combine(folder,"Updates.log"),DateTime.Now.ToString("s")+" "+message+Environment.NewLine);
            } catch(IOException) { } catch(UnauthorizedAccessException) { }
        }
        // Headless diagnostics run before normal startup, so release smoke tests do
        // not initialize routing, touch microphone settings or acquire the UI mutex.
        internal static bool RunDiagnostics(string[] args)
        {
            if(Array.IndexOf(args,"--update-check")<0 && Array.IndexOf(args,"--update-install")<0 && Array.IndexOf(args,"--installation-info")<0)return false;
            var index=Array.IndexOf(args,"--output");
            if(index<0 || index+1>=args.Length)throw new ArgumentException("Update diagnostics require --output <file>.");
            var path=Path.GetFullPath(args[index+1]);
            var update=Array.IndexOf(args,"--installation-info")>=0 ? null : CheckAsync().GetAwaiter().GetResult();
            var result=new { Installed=IsInstalled, Current=CurrentVersion, Available=update==null?null:update.TargetFullRelease.Version.ToString(), Repository=Repository };
            File.WriteAllText(path,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(result));
            if(update!=null && Array.IndexOf(args,"--update-install")>=0) {
                DownloadAsync(update,null).GetAwaiter().GetResult();
                ApplyAndRestart(update,new[]{"--update-check","--output",path});
            }
            return true;
        }
    }
}
