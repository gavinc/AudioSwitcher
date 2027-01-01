using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using FortyOne.AudioSwitcher;

namespace AudioSwitcher.Presentation
{
    public sealed class AppRoutingRuleItemViewModel : ObservableObject
    {
        private bool enabled = true;
        private string name = "";
        private string application = "";
        private string condition = "Devices available";
        private string direction = "Capture";
        private string device = "";
        private bool duringSteam = true;
        private bool enforceRepeatedly;
        private string liveStatus = "Pending check";
        private int priorityNumber;
        private readonly Action onDirty;

        public AppRoutingRuleItemViewModel(ApplicationRoutingRule rule, int priorityNumber, Action onDirty)
        {
            this.onDirty = onDirty;
            this.priorityNumber = priorityNumber;
            enabled = rule.Enabled;
            name = rule.Name ?? "";
            application = rule.Application ?? "";
            condition = string.IsNullOrWhiteSpace(rule.Condition) ? "Devices available" : rule.Condition;
            direction = string.IsNullOrWhiteSpace(rule.Direction) ? "Capture" : rule.Direction;
            device = rule.Device ?? "";
            duringSteam = rule.DuringSteam;
            enforceRepeatedly = rule.EnforceRepeatedly;
        }

        public int PriorityNumber { get => priorityNumber; set => SetProperty(ref priorityNumber, value); }
        public bool Enabled { get => enabled; set { if (SetProperty(ref enabled, value)) onDirty(); } }
        public string Name { get => name; set { if (SetProperty(ref name, value)) onDirty(); } }
        public string Application { get => application; set { if (SetProperty(ref application, value)) onDirty(); } }
        public string Condition { get => condition; set { if (SetProperty(ref condition, value)) onDirty(); } }
        public string Direction { get => direction; set { if (SetProperty(ref direction, value)) { OnPropertyChanged(nameof(IsCapture)); onDirty(); } } }
        public bool IsCapture => string.Equals(direction, "Capture", StringComparison.OrdinalIgnoreCase);
        public string Device { get => device; set { if (SetProperty(ref device, value)) onDirty(); } }
        public bool DuringSteam { get => duringSteam; set { if (SetProperty(ref duringSteam, value)) onDirty(); } }
        public bool EnforceRepeatedly { get => enforceRepeatedly; set { if (SetProperty(ref enforceRepeatedly, value)) onDirty(); } }
        public string LiveStatus { get => liveStatus; set => SetProperty(ref liveStatus, value); }

        public ApplicationRoutingRule ToModel() => new ApplicationRoutingRule
        {
            Enabled = enabled,
            Name = name,
            Application = (application ?? "").Trim(),
            Condition = condition,
            Direction = direction,
            Device = device,
            DuringSteam = duringSteam,
            EnforceRepeatedly = enforceRepeatedly
        };
    }

    public sealed class OwnedAppRouteItemViewModel : ObservableObject
    {
        public OwnedAppRouteItemViewModel(ApplicationRoute route)
        {
            Key = route.Key;
            Application = route.Application ?? "";
            Direction = route.Direction ?? "";
            Target = route.Target ?? "";
        }

        public string Key { get; }
        public string Application { get; }
        public string Direction { get; }
        public string Target { get; }
    }

    public sealed class ApplicationRoutingViewModel : ObservableObject
    {
        public static readonly string[] SupportedConditions = { "Devices available", "VD connected" };
        public static readonly string[] SupportedDirections = { "Capture", "Render" };

        private readonly Action<List<ApplicationRoutingRule>> saveRules;
        private readonly Func<List<ApplicationRoutingRule>> reloadRules;
        private readonly Func<string, string, bool> releaseOwned;

        private AppRoutingRuleItemViewModel? selectedRule;
        private bool hasUnsavedChanges;
        private string editStatus = "Application rules saved";
        private string applicationNotice = "";
        private bool suppressDirty;

        public ApplicationRoutingViewModel(
            List<ApplicationRoutingRule> initial,
            Action<List<ApplicationRoutingRule>> saveRules,
            Func<List<ApplicationRoutingRule>> reloadRules,
            Func<string, string, bool> releaseOwned)
        {
            this.saveRules = saveRules;
            this.reloadRules = reloadRules;
            this.releaseOwned = releaseOwned;

            AddRuleCommand = new RelayCommand(AddRule);
            MoveRuleUpCommand = new RelayCommand(MoveUp, () => SelectedRule != null && Rules.IndexOf(SelectedRule) > 0);
            MoveRuleDownCommand = new RelayCommand(MoveDown, () => SelectedRule != null && Rules.IndexOf(SelectedRule) >= 0 && Rules.IndexOf(SelectedRule) < Rules.Count - 1);
            DeleteRuleCommand = new RelayCommand(DeleteSelected, () => SelectedRule != null);
            SaveRulesCommand = new RelayCommand(Save, () => HasUnsavedChanges);
            RevertRulesCommand = new RelayCommand(Revert, () => HasUnsavedChanges);
            ReleaseOwnedRouteCommand = new RelayCommand(p => ReleaseRoute(p as OwnedAppRouteItemViewModel));

            LoadFromModel(initial);
        }

        public ObservableCollection<AppRoutingRuleItemViewModel> Rules { get; } = new ObservableCollection<AppRoutingRuleItemViewModel>();
        public ObservableCollection<OwnedAppRouteItemViewModel> OwnedRoutes { get; } = new ObservableCollection<OwnedAppRouteItemViewModel>();
        public ObservableCollection<string> AvailablePlaybackDevices { get; } = new ObservableCollection<string>();
        public ObservableCollection<string> AvailableMicrophoneDevices { get; } = new ObservableCollection<string>();

        public RelayCommand AddRuleCommand { get; }
        public RelayCommand MoveRuleUpCommand { get; }
        public RelayCommand MoveRuleDownCommand { get; }
        public RelayCommand DeleteRuleCommand { get; }
        public RelayCommand SaveRulesCommand { get; }
        public RelayCommand RevertRulesCommand { get; }
        public RelayCommand ReleaseOwnedRouteCommand { get; }

        public AppRoutingRuleItemViewModel? SelectedRule
        {
            get => selectedRule;
            set
            {
                if (SetProperty(ref selectedRule, value))
                {
                    MoveRuleUpCommand.RaiseCanExecuteChanged();
                    MoveRuleDownCommand.RaiseCanExecuteChanged();
                    DeleteRuleCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool HasUnsavedChanges
        {
            get => hasUnsavedChanges;
            private set
            {
                if (SetProperty(ref hasUnsavedChanges, value))
                {
                    SaveRulesCommand.RaiseCanExecuteChanged();
                    RevertRulesCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public string EditStatus { get => editStatus; private set => SetProperty(ref editStatus, value); }
        public string ApplicationNotice { get => applicationNotice; private set => SetProperty(ref applicationNotice, value); }

        public void LoadFromModel(List<ApplicationRoutingRule> model)
        {
            suppressDirty = true;
            try
            {
                Rules.Clear();
                var list = model ?? new List<ApplicationRoutingRule>();
                for (int i = 0; i < list.Count; i++)
                    Rules.Add(new AppRoutingRuleItemViewModel(list[i], i + 1, MarkDirty));
                HasUnsavedChanges = false;
                EditStatus = "Application rules saved";
            }
            finally { suppressDirty = false; }
        }

        public void ApplyLiveStatus(RoutingView view)
        {
            CollectionSync.SyncStrings(AvailablePlaybackDevices, view.PlaybackDevices);
            CollectionSync.SyncStrings(AvailableMicrophoneDevices, view.MicrophoneDevices);
            ApplicationNotice = view.ApplicationNotice ?? "";

            if (!HasUnsavedChanges && view.ApplicationResults != null)
            {
                for (int i = 0; i < Rules.Count && i < view.ApplicationResults.Count; i++)
                    Rules[i].LiveStatus = view.ApplicationResults[i];
            }

            var incoming = view.OwnedApplicationRoutes ?? new List<ApplicationRoute>();
            var incomingKeys = new HashSet<string>(incoming.Select(r => r.Key), StringComparer.OrdinalIgnoreCase);
            for (int i = OwnedRoutes.Count - 1; i >= 0; i--)
                if (!incomingKeys.Contains(OwnedRoutes[i].Key)) OwnedRoutes.RemoveAt(i);
            foreach (var r in incoming)
            {
                if (!OwnedRoutes.Any(x => string.Equals(x.Key, r.Key, StringComparison.OrdinalIgnoreCase)))
                    OwnedRoutes.Add(new OwnedAppRouteItemViewModel(r));
            }
        }

        private void MarkDirty()
        {
            if (suppressDirty) return;
            HasUnsavedChanges = true;
            EditStatus = "Unsaved application rule edits";
        }

        private void AddRule()
        {
            var item = new AppRoutingRuleItemViewModel(new ApplicationRoutingRule
            {
                Enabled = true,
                Name = "New app rule",
                Application = "",
                Condition = "Devices available",
                Direction = "Capture",
                Device = AvailableMicrophoneDevices.FirstOrDefault() ?? "",
                DuringSteam = true,
                EnforceRepeatedly = false
            }, Rules.Count + 1, MarkDirty);
            Rules.Add(item);
            SelectedRule = item;
            MarkDirty();
        }

        private void MoveUp()
        {
            if (SelectedRule == null) return;
            var idx = Rules.IndexOf(SelectedRule);
            if (idx <= 0) return;
            Rules.Move(idx, idx - 1);
            Renumber();
            MarkDirty();
        }

        private void MoveDown()
        {
            if (SelectedRule == null) return;
            var idx = Rules.IndexOf(SelectedRule);
            if (idx < 0 || idx >= Rules.Count - 1) return;
            Rules.Move(idx, idx + 1);
            Renumber();
            MarkDirty();
        }

        private void DeleteSelected()
        {
            if (SelectedRule == null) return;
            var idx = Rules.IndexOf(SelectedRule);
            if (idx < 0) return;
            Rules.RemoveAt(idx);
            Renumber();
            SelectedRule = Rules.Count > 0 ? Rules[Math.Min(idx, Rules.Count - 1)] : null;
            MarkDirty();
        }

        private void Renumber()
        {
            for (int i = 0; i < Rules.Count; i++) Rules[i].PriorityNumber = i + 1;
        }

        public void Save()
        {
            saveRules(Rules.Select(r => r.ToModel()).ToList());
            HasUnsavedChanges = false;
            EditStatus = "Saved at " + DateTime.Now.ToString("HH:mm:ss");
        }

        public void Revert()
        {
            LoadFromModel(reloadRules());
        }

        private void ReleaseRoute(OwnedAppRouteItemViewModel? item)
        {
            if (item == null) return;
            if (releaseOwned(item.Application, item.Direction))
            {
                OwnedRoutes.Remove(item);
                EditStatus = $"Released {item.Application} ({item.Direction}) to Windows default";
            }
            else
            {
                EditStatus = $"Could not release {item.Application} now (application must be running with an audio identity)";
            }
        }
    }
}
