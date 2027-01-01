using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using FortyOne.AudioSwitcher;

namespace AudioSwitcher.Presentation
{
    public sealed class RoutingRuleItemViewModel : ObservableObject
    {
        private bool enabled = true;
        private string name = "";
        private string condition = "Devices available";
        private string activityApplication = "";
        private string playback = "";
        private string microphone = "";
        private string liveStatus = "Pending check";
        private bool isActiveRule;
        private int priorityNumber;

        private readonly Action onDirty;

        public RoutingRuleItemViewModel(RoutingRule rule, int priorityNumber, Action onDirty)
        {
            this.onDirty = onDirty;
            this.priorityNumber = priorityNumber;
            enabled = rule.Enabled;
            name = rule.Name ?? "";
            condition = string.IsNullOrWhiteSpace(rule.Condition) ? "Devices available" : rule.Condition;
            activityApplication = rule.ActivityApplication ?? "";
            playback = rule.Playback ?? "";
            microphone = rule.Microphone ?? "";
        }

        public int PriorityNumber { get => priorityNumber; set { if (SetProperty(ref priorityNumber, value)) OnPropertyChanged(nameof(RoleLabel)); } }
        private bool isStandardPair;
        public bool IsStandardPair { get => isStandardPair; set { if (SetProperty(ref isStandardPair, value)) OnPropertyChanged(nameof(RoleLabel)); } }
        public string RoleLabel => isStandardPair ? "Standard pair" : $"Override #{priorityNumber}";
        public bool Enabled { get => enabled; set { if (SetProperty(ref enabled, value)) onDirty(); } }
        public string Name { get => name; set { if (SetProperty(ref name, value)) onDirty(); } }
        public string Condition
        {
            get => condition;
            set
            {
                if (SetProperty(ref condition, value))
                {
                    OnPropertyChanged(nameof(RequiresActivityApplication));
                    onDirty();
                }
            }
        }
        public string ActivityApplication { get => activityApplication; set { if (SetProperty(ref activityApplication, value)) onDirty(); } }
        public string Playback { get => playback; set { if (SetProperty(ref playback, value)) onDirty(); } }
        public string Microphone { get => microphone; set { if (SetProperty(ref microphone, value)) onDirty(); } }
        public string LiveStatus { get => liveStatus; set => SetProperty(ref liveStatus, value); }
        public bool IsActiveRule { get => isActiveRule; set => SetProperty(ref isActiveRule, value); }
        public bool RequiresActivityApplication => string.Equals(condition, "Application microphone active", StringComparison.Ordinal);

        public RoutingRule ToModel() => new RoutingRule
        {
            Enabled = enabled,
            Name = name,
            Condition = condition,
            ActivityApplication = RequiresActivityApplication ? (activityApplication ?? "").Trim() : "",
            Playback = playback,
            Microphone = microphone
        };
    }

    public sealed class GeneralRoutingViewModel : ObservableObject
    {
        public static readonly string[] SupportedConditions =
        {
            "Devices available",
            "VD connected",
            "Application microphone active"
        };

        private bool automaticRoutingEnabled;
        private bool pauseForSteam = true;
        private bool useBroadcast;
        private bool keepDefaultsOnRule;
        private bool hasUnsavedChanges;
        private string editStatus = "Rules saved";
        private RoutingRuleItemViewModel? selectedRule;
        private bool suppressDirty;

        private readonly Action<RoutingSettings> saveSettings;
        private readonly Func<RoutingSettings> reloadSettings;

        public GeneralRoutingViewModel(
            RoutingSettings initial,
            Action<RoutingSettings> saveSettings,
            Func<RoutingSettings> reloadSettings)
        {
            this.saveSettings = saveSettings;
            this.reloadSettings = reloadSettings;

            AddRuleCommand = new RelayCommand(AddRule);
            MoveRuleUpCommand = new RelayCommand(MoveSelectedUp, () => SelectedRule != null && Rules.IndexOf(SelectedRule) > 0);
            MoveRuleDownCommand = new RelayCommand(MoveSelectedDown, () => SelectedRule != null && Rules.IndexOf(SelectedRule) >= 0 && Rules.IndexOf(SelectedRule) < Rules.Count - 1);
            DeleteRuleCommand = new RelayCommand(DeleteSelected, () => SelectedRule != null);
            SaveRulesCommand = new RelayCommand(Save, () => HasUnsavedChanges);
            RevertRulesCommand = new RelayCommand(Revert, () => HasUnsavedChanges);

            LoadFromModel(initial);
        }

        public ObservableCollection<RoutingRuleItemViewModel> Rules { get; } = new ObservableCollection<RoutingRuleItemViewModel>();
        public ObservableCollection<string> AvailablePlaybackDevices { get; } = new ObservableCollection<string>();
        public ObservableCollection<string> AvailableMicrophoneDevices { get; } = new ObservableCollection<string>();

        public RelayCommand AddRuleCommand { get; }
        public RelayCommand MoveRuleUpCommand { get; }
        public RelayCommand MoveRuleDownCommand { get; }
        public RelayCommand DeleteRuleCommand { get; }
        public RelayCommand SaveRulesCommand { get; }
        public RelayCommand RevertRulesCommand { get; }

        public RoutingRuleItemViewModel? SelectedRule
        {
            get => selectedRule;
            set
            {
                if (SetProperty(ref selectedRule, value))
                    NotifyStandardPairChanged();
                RaiseSelectionCommands();
            }
        }

        public bool AutomaticRoutingEnabled
        {
            get => automaticRoutingEnabled;
            set { if (SetProperty(ref automaticRoutingEnabled, value) && !suppressDirty) SaveImmediately(); }
        }

        public bool PauseForSteam
        {
            get => pauseForSteam;
            set { if (SetProperty(ref pauseForSteam, value) && !suppressDirty) SaveImmediately(); }
        }

        public bool UseBroadcast
        {
            get => useBroadcast;
            set { if (SetProperty(ref useBroadcast, value) && !suppressDirty) SaveImmediately(); }
        }

        public bool KeepDefaultsOnRule
        {
            get => keepDefaultsOnRule;
            set { if (SetProperty(ref keepDefaultsOnRule, value) && !suppressDirty) SaveImmediately(); }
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
        public RoutingRuleItemViewModel? StandardPairRule => Rules.LastOrDefault(r => string.Equals(r.Condition, "Devices available", StringComparison.Ordinal));
        public string StandardPairPlayback
        {
            get => StandardPairRule?.Playback ?? "";
            set
            {
                if (value == null) return;
                var r = EnsureStandardPairRule();
                if (r.Playback != value) { r.Playback = value; OnPropertyChanged(); }
            }
        }
        public string StandardPairMicrophone
        {
            get => StandardPairRule?.Microphone ?? "";
            set
            {
                if (value == null) return;
                var r = EnsureStandardPairRule();
                if (r.Microphone != value) { r.Microphone = value; OnPropertyChanged(); }
            }
        }
        public string StandardPairSummary => StandardPairRule == null
            ? "Not configured yet — choose a standard playback and microphone pair below."
            : $"{StandardPairRule.Name}: Out {StandardPairRule.Playback} · In {StandardPairRule.Microphone}";

        private RoutingRuleItemViewModel EnsureStandardPairRule()
        {
            var existing = StandardPairRule;
            if (existing != null) return existing;
            var created = new RoutingRuleItemViewModel(new RoutingRule
            {
                Enabled = true,
                Name = "Standard pair",
                Condition = "Devices available",
                Playback = AvailablePlaybackDevices.FirstOrDefault() ?? "",
                Microphone = AvailableMicrophoneDevices.FirstOrDefault() ?? ""
            }, Rules.Count + 1, MarkDirty);
            Rules.Add(created);
            Renumber();
            MarkDirty();
            return created;
        }

        private void NotifyStandardPairChanged()
        {
            var std = StandardPairRule;
            for (int i = 0; i < Rules.Count; i++) Rules[i].IsStandardPair = ReferenceEquals(Rules[i], std);
            OnPropertyChanged(nameof(StandardPairRule));
            OnPropertyChanged(nameof(StandardPairPlayback));
            OnPropertyChanged(nameof(StandardPairMicrophone));
            OnPropertyChanged(nameof(StandardPairSummary));
        }

        public void LoadFromModel(RoutingSettings model)
        {
            suppressDirty = true;
            try
            {
                AutomaticRoutingEnabled = model.Enabled;
                PauseForSteam = model.PauseForSteam;
                UseBroadcast = model.UseBroadcast;
                KeepDefaultsOnRule = model.KeepDefaultsOnRule;

                Rules.Clear();
                var list = model.Rules ?? new List<RoutingRule>();
                for (int i = 0; i < list.Count; i++)
                {
                    Rules.Add(new RoutingRuleItemViewModel(list[i], i + 1, MarkDirty));
                }
                HasUnsavedChanges = false;
                EditStatus = "Rules saved";
                NotifyStandardPairChanged();
                RaiseSelectionCommands();
            }
            finally { suppressDirty = false; }
        }

        // Incremental update on each background poll: never clears or rebuilds Rules collection!
        public void ApplyLiveStatus(RoutingView view)
        {
            CollectionSync.SyncStrings(AvailablePlaybackDevices, view.PlaybackDevices);
            CollectionSync.SyncStrings(AvailableMicrophoneDevices, view.MicrophoneDevices);

            if (!HasUnsavedChanges && view.RuleResults != null)
            {
                for (int i = 0; i < Rules.Count && i < view.RuleResults.Count; i++)
                {
                    Rules[i].LiveStatus = view.RuleResults[i];
                    Rules[i].IsActiveRule = view.SelectedRuleIndex == i;
                }
            }
        }

        public void SetAutomaticRoutingFromOutside(bool enabled)
        {
            suppressDirty = true;
            try { AutomaticRoutingEnabled = enabled; }
            finally { suppressDirty = false; }
        }

        public void SetUseBroadcastFromOutside(bool enabled)
        {
            suppressDirty = true;
            try { UseBroadcast = enabled; }
            finally { suppressDirty = false; }
        }

        private void MarkDirty()
        {
            if (suppressDirty) return;
            HasUnsavedChanges = true;
            EditStatus = "Unsaved rule edits";
        }

        private void AddRule()
        {
            var item = new RoutingRuleItemViewModel(new RoutingRule
            {
                Enabled = true,
                Name = "New rule",
                Condition = "Devices available",
                Playback = AvailablePlaybackDevices.FirstOrDefault() ?? "",
                Microphone = AvailableMicrophoneDevices.FirstOrDefault() ?? ""
            }, Rules.Count + 1, MarkDirty);
            var insertAt = StandardPairRule != null ? Rules.IndexOf(StandardPairRule) : Rules.Count; Rules.Insert(Math.Max(0, insertAt), item); Renumber(); SelectedRule = item;
            MarkDirty();
        }

        private void MoveSelectedUp()
        {
            if (SelectedRule == null) return;
            var idx = Rules.IndexOf(SelectedRule);
            if (idx <= 0) return;
            Rules.Move(idx, idx - 1);
            Renumber();
            MarkDirty();
            RaiseSelectionCommands();
        }

        private void MoveSelectedDown()
        {
            if (SelectedRule == null) return;
            var idx = Rules.IndexOf(SelectedRule);
            if (idx < 0 || idx >= Rules.Count - 1) return;
            Rules.Move(idx, idx + 1);
            Renumber();
            MarkDirty();
            RaiseSelectionCommands();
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
            RaiseSelectionCommands();
        }

        private void Renumber() { for (int i = 0; i < Rules.Count; i++) Rules[i].PriorityNumber = i + 1; NotifyStandardPairChanged(); } private void RenumberUnused()
        {
            for (int i = 0; i < Rules.Count; i++) Rules[i].PriorityNumber = i + 1;
        }

        private void RaiseSelectionCommands()
        {
            MoveRuleUpCommand.RaiseCanExecuteChanged();
            MoveRuleDownCommand.RaiseCanExecuteChanged();
            DeleteRuleCommand.RaiseCanExecuteChanged();
        }

        private void SaveImmediately()
        {
            Save();
        }

        public void Save()
        {
            var model = new RoutingSettings
            {
                SchemaVersion = 1,
                Enabled = AutomaticRoutingEnabled,
                PauseForSteam = PauseForSteam,
                UseBroadcast = UseBroadcast,
                KeepDefaultsOnRule = KeepDefaultsOnRule,
                Rules = Rules.Select(r => r.ToModel()).ToList()
            };
            saveSettings(model);
            HasUnsavedChanges = false;
            EditStatus = "Saved at " + DateTime.Now.ToString("HH:mm:ss");
        }

        public void Revert()
        {
            LoadFromModel(reloadSettings());
        }
    }
}
