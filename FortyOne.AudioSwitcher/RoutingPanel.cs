using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace FortyOne.AudioSwitcher
{
    internal sealed class RoutingRule
    {
        public bool Enabled = true;
        public string Name;
        public string Condition;
        public string ActivityApplication;
        public string Playback;
        public string Microphone;

        public static List<RoutingRule> Defaults()
        { return new List<RoutingRule>(); }

    }

    internal sealed class RoutingView
    {
        public string Summary;
        public string Devices;
        public string Detection;
        public string ApplicationNotice;
        public List<string> ApplicationResults = new List<string>();
        public List<string> RuleResults = new List<string>();
        public List<string> PlaybackDevices = new List<string>();
        public List<string> MicrophoneDevices = new List<string>();
    }

    internal sealed class RoutingPanel : UserControl
    {
        private readonly DataGridView grid;
        private readonly Label summary;
        private readonly Label devices;
        private readonly Label detection;
        private readonly Label editStatus;
        private readonly Action<RoutingSettings> save;
        private RoutingSettings saved;
        private bool loading;
        private bool dirty;
        private bool restoringSwitch;

        public RoutingPanel(RoutingSettings settings, Action<RoutingSettings> saveSettings)
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(12);
            saved = Clone(settings);
            save = saveSettings;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 116));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            Controls.Add(layout);

            var switches = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            AddSwitch(switches, "Automatic routing", saved.Enabled, value => saved.Enabled = value);
            AddSwitch(switches, "Yield during detected Steam Remote Play", saved.PauseForSteam, value => saved.PauseForSteam = value);
            AddSwitch(switches, "Optional source sync: NVIDIA Broadcast 1.4", saved.UseBroadcast, value => saved.UseBroadcast = value);
            AddSwitch(switches, "Keep Windows defaults on matched rule", saved.KeepDefaultsOnRule, value => saved.KeepDefaultsOnRule = value);
            layout.Controls.Add(switches, 0, 0);

            var live = new GroupBox { Text = "Current routing", Dock = DockStyle.Fill, Padding = new Padding(10) };
            var liveLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            liveLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            summary = new Label { Dock = DockStyle.Fill, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Text = "Checking devices…" };
            devices = new Label { Dock = DockStyle.Fill, AutoSize = true };
            detection = new Label { Dock = DockStyle.Fill, AutoSize = true, ForeColor = SystemColors.GrayText };
            liveLayout.Controls.Add(summary, 0, 0);
            liveLayout.Controls.Add(devices, 0, 1);
            liveLayout.Controls.Add(detection, 0, 2);
            live.Controls.Add(liveLayout);
            layout.Controls.Add(live, 0, 1);

            layout.Controls.Add(new Label { AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 6),
                Text = "Rules are checked from top to bottom. The first enabled rule with its condition met and both devices available wins." }, 0, 2);
            grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false, BackgroundColor = SystemColors.Window, BorderStyle = BorderStyle.FixedSingle };
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.RowTemplate.Height = 48;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Enabled", HeaderText = "On", FillWeight = 30 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Rule", HeaderText = "Rule", FillWeight = 75, SortMode = DataGridViewColumnSortMode.NotSortable });
            grid.Columns.Add(new DataGridViewComboBoxColumn { Name = "Condition", HeaderText = "When", DataSource = new[] { "VD connected", "Devices available", "Application microphone active" }, FillWeight = 95 });
            grid.Columns.Add(new DataGridViewComboBoxColumn { Name = "Playback", HeaderText = "Playback device", FillWeight = 180 });
            grid.Columns.Add(new DataGridViewComboBoxColumn { Name = "Microphone", HeaderText = "Microphone source", FillWeight = 180 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ActivityApplication", HeaderText = "Application (.exe), if needed", FillWeight = 90, SortMode = DataGridViewColumnSortMode.NotSortable });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Result", HeaderText = "Live result", ReadOnly = true, FillWeight = 100, SortMode = DataGridViewColumnSortMode.NotSortable });
            DeviceArtwork.DeviceGrid(grid);
            grid.CurrentCellDirtyStateChanged += (sender, args) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += (sender, args) => { if (!loading) MarkDirty(); };
            grid.DataError += (sender, args) => { args.ThrowException = false; editStatus.Text = "Choose a listed device before saving."; };
            layout.Controls.Add(grid, 0, 3);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 7, 0, 0) };
            AddButton(actions, "Add rule", AddRule);
            AddButton(actions, "Remove rule", RemoveRule);
            AddButton(actions, "Move up", () => MoveRule(-1));
            AddButton(actions, "Move down", () => MoveRule(1));
            AddButton(actions, "Save rules", SaveRules);
            AddButton(actions, "Discard edits", () => LoadRules(saved.Rules));
            editStatus = new Label { AutoSize = true, Margin = new Padding(12, 7, 0, 0) };
            actions.Controls.Add(editStatus);
            layout.Controls.Add(actions, 0, 4);
            LoadRules(saved.Rules);
        }

        private static RoutingSettings Clone(RoutingSettings settings)
        { var json = new JavaScriptSerializer(); return json.Deserialize<RoutingSettings>(json.Serialize(settings)); }

        private void AddSwitch(Control parent, string text, bool value, Action<bool> update)
        {
            var check = new CheckBox { Text = text, Checked = value, AutoSize = true, Margin = new Padding(0, 3, 16, 5) };
            check.CheckedChanged += (sender, args) => {
                if (restoringSwitch) return;
                var before = Clone(saved);
                update(check.Checked);
                try { save(Clone(saved)); }
                catch (Exception error) {
                    saved = before;
                    restoringSwitch = true;
                    check.Checked = !check.Checked;
                    restoringSwitch = false;
                    MessageBox.Show(this, error.Message, "Could not save routing settings");
                }
            };
            parent.Controls.Add(check);
        }

        private static void AddButton(Control parent, string text, Action action)
        { var button = new Button { Text = text, AutoSize = true }; DeviceArtwork.ButtonIcon(button, DeviceArtwork.ActionKind(text)); button.Click += (sender, args) => action(); parent.Controls.Add(button); }

        private void LoadRules(List<RoutingRule> rules)
        {
            loading = true;
            grid.Rows.Clear();
            AddDeviceChoices("Playback", rules.Select(rule => rule.Playback));
            AddDeviceChoices("Microphone", rules.Select(rule => rule.Microphone));
            foreach (var rule in rules) grid.Rows.Add(rule.Enabled, rule.Name, rule.Condition, rule.Playback, rule.Microphone, rule.ActivityApplication, "Checking…");
            loading = false;
            dirty = false;
            editStatus.Text = "Rules saved";
        }

        private void AddDeviceChoices(string columnName, IEnumerable<string> choices)
        {
            var column = (DataGridViewComboBoxColumn)grid.Columns[columnName];
            column.DropDownWidth = 500;
            var existing = column.Items.Cast<string>().ToList();
            foreach (var choice in choices.Where(choice => !string.IsNullOrEmpty(choice)).Distinct().OrderBy(choice => choice))
                if (!existing.Contains(choice)) { column.Items.Add(choice); existing.Add(choice); }
        }

        private void MarkDirty()
        { dirty = true; editStatus.Text = "Unsaved rule changes"; }

        private void AddRule()
        {
            grid.Rows.Add(false, "New rule", "Devices available", null, null, null, "Choose devices");
            grid.CurrentCell = grid.Rows[grid.Rows.Count - 1].Cells[1];
            MarkDirty();
        }

        private void RemoveRule()
        {
            if (grid.CurrentCell == null) return;
            grid.Rows.RemoveAt(grid.CurrentCell.RowIndex);
            MarkDirty();
        }

        private void MoveRule(int offset)
        {
            if (grid.CurrentCell == null) return;
            var index = grid.CurrentCell.RowIndex;
            var destination = index + offset;
            if (destination < 0 || destination >= grid.Rows.Count) return;
            grid.EndEdit();
            var values = grid.Rows[index].Cells.Cast<DataGridViewCell>().Select(cell => cell.Value).ToArray();
            grid.Rows.RemoveAt(index);
            grid.Rows.Insert(destination, values);
            grid.CurrentCell = grid.Rows[destination].Cells[1];
            MarkDirty();
        }

        private void SaveRules()
        {
            grid.EndEdit();
            var next = Clone(saved);
            next.Rules = grid.Rows.Cast<DataGridViewRow>().Select(row => new RoutingRule {
                Enabled = Convert.ToBoolean(row.Cells[0].Value), Name = Convert.ToString(row.Cells[1].Value),
                Condition = Convert.ToString(row.Cells[2].Value), Playback = Convert.ToString(row.Cells[3].Value),
                Microphone = Convert.ToString(row.Cells[4].Value), ActivityApplication = Convert.ToString(row.Cells[5].Value)
            }).ToList();
            if (next.Rules.Any(rule => string.IsNullOrWhiteSpace(rule.Name) || string.IsNullOrEmpty(rule.Playback) || string.IsNullOrEmpty(rule.Microphone)))
            { MessageBox.Show(this, "Name every rule and choose its playback device and microphone."); return; }
            if (next.Rules.Any(rule => rule.Condition == "Application microphone active" && !ApplicationRouting.ValidApplication(rule.ActivityApplication)))
            { MessageBox.Show(this, "Enter an executable filename for microphone-activity rules, such as Example.exe."); return; }
            try {
                save(next); saved = Clone(next); dirty = false; editStatus.Text = "Rules saved";
                loading = true;
                foreach (DataGridViewRow row in grid.Rows) row.Cells[6].Value = "Checking…";
                loading = false;
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Could not save rules"); }
        }

        public void UpdateRouting(RoutingView view)
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)(() => {
                if (IsDisposed) return;
                summary.Text = view.Summary;
                devices.Text = view.Devices;
                detection.Text = view.Detection;
                loading = true;
                AddDeviceChoices("Playback", view.PlaybackDevices);
                AddDeviceChoices("Microphone", view.MicrophoneDevices);
                for (var i = 0; i < grid.Rows.Count; i++)
                    grid.Rows[i].Cells[6].Value = dirty ? "Save edits to evaluate" : (i < view.RuleResults.Count ? view.RuleResults[i] : "Paused");
                loading = false;
            }));
        }
    }
}

