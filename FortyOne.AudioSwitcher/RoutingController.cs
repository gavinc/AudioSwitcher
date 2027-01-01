using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

namespace FortyOne.AudioSwitcher
{
    internal sealed class RoutingController
    {
        private readonly RoutingEngine engine;
        private readonly RoutingPanel panel;
        private readonly ApplicationRoutingPanel applicationPanel;
        private readonly TabPage page;
        private readonly TabPage applicationPage;
        private readonly System.Threading.Timer timer;

        public RoutingController(TabControl tabs)
        {
            engine = new RoutingEngine(Program.AppDataDirectory);
            var settings = engine.GetSettingsSnapshot();

            page = new TabPage("General routing") { AutoScroll = true };
            panel = new RoutingPanel(settings, next => engine.SaveGeneralSettings(next));

            applicationPage = new TabPage("Application routing");
            applicationPanel = new ApplicationRoutingPanel(settings.ApplicationRules, rules => engine.SaveApplicationRules(rules));
            applicationPage.Controls.Add(applicationPanel);

            var tabHandle = tabs.Handle; // TabPages.Insert needs the native tab to exist, including tray startup.
            tabs.TabPages.Add(applicationPage);
            page.Controls.Add(panel);
            tabs.TabPages.Insert(0, page);
            DeviceArtwork.Navigation(tabs);
            tabs.SelectedTab = page;

            engine.RoutingUpdated += view =>
            {
                panel.UpdateRouting(view);
                applicationPanel.UpdateRouting(view);
            };

            timer = new System.Threading.Timer(state => { try { engine.EvaluateOnce(); } catch { } }, null, 1000, 5000);
            tabs.Disposed += (sender, args) => { timer.Dispose(); engine.Dispose(); };
        }

        public void ShowEditor(TabControl tabs)
        {
            // Reinsert both dynamic pages after any window-handle recreation.
            tabs.SuspendLayout();
            try
            {
                tabs.TabPages.Remove(page);
                tabs.TabPages.Remove(applicationPage);
                tabs.TabPages.Insert(0, page);
                tabs.TabPages.Insert(1, applicationPage);
                tabs.SelectedTab = page;
            }
            finally { tabs.ResumeLayout(true); }
        }

        // Static helpers delegated to RoutingEngine for backward compatibility with existing tests.
        internal static bool ShouldYieldToSteam(bool enabled, bool streaming) => RoutingEngine.ShouldYieldToSteam(enabled, streaming);
        internal static int ChooseRule(List<RoutingRule> rules, List<Dictionary<string, string>> activeDevices, bool vd, List<string> results) => RoutingEngine.ChooseRule(rules, activeDevices, vd, results);
        internal static int ChooseRuleWithActivity(List<RoutingRule> rules, List<Dictionary<string, string>> activeDevices, bool vd, List<string> microphoneApps, List<string> results) => RoutingEngine.ChooseRuleWithActivity(rules, activeDevices, vd, microphoneApps, results);
        internal static string DeviceLabel(Dictionary<string, string> row) => RoutingEngine.DeviceLabel(row);
        internal static bool ShouldApplyDefaults(bool transition, bool keepOnRule, bool matches) => RoutingEngine.ShouldApplyDefaults(transition, keepOnRule, matches);
        internal static bool DefaultRolesMatch(Dictionary<string, string> endpoint) => RoutingEngine.DefaultRolesMatch(endpoint);
        internal static string Value(Dictionary<string, string> row, string key) => RoutingEngine.Value(row, key);
        internal static bool HasVirtualDesktopStream(string connections, string[] ids) => RoutingEngine.HasVirtualDesktopStream(connections, ids);
        internal static bool HasSteamStream(string text, DateTime steamStarted) => RoutingEngine.HasSteamStream(text, steamStarted);
    }
}
