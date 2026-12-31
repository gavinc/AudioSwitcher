using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace FortyOne.AudioSwitcher
{
    internal sealed class ApplicationRoutingPanel : UserControl
    {
        private readonly DataGridView grid = new DataGridView();
        private readonly Label status = new Label { AutoSize = true };
        private readonly Action<List<ApplicationRoutingRule>> save;
        private List<ApplicationRoutingRule> saved;
        private List<string> playback = new List<string>();
        private List<string> microphones = new List<string>();
        private bool loading, dirty;

        public ApplicationRoutingPanel(List<ApplicationRoutingRule> rules, Action<List<ApplicationRoutingRule>> saveRules)
        {
            save = saveRules;
            Dock = DockStyle.Fill; Padding = new Padding(12);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            layout.Controls.Add(new Label { AutoSize = false, Dock = DockStyle.Fill, Padding = new Padding(0, 0, 0, 12),
                Text = "Per-application preferences. First matching rule wins for each application and direction. Use an executable filename, such as Example.exe. On release, owned preferences return to Windows default. Apps can ignore Windows preferences or need a restart. External processors must already supply working audio. Routes apply on changes. Keep enforcing repeats app preferences every check and may override manual choices. Automatic routing controls both tabs." }, 0, 0);
            grid.Dock = DockStyle.Fill; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false;
            grid.RowHeadersVisible = false; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.RowTemplate.Height = 64; grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = false;
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Enabled", HeaderText = "On", FillWeight = 30 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Rule", FillWeight = 85 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Application", HeaderText = "Application (.exe)", FillWeight = 90 });
            grid.Columns.Add(new DataGridViewComboBoxColumn { Name = "Condition", HeaderText = "When", DataSource = new[] { "Devices available", "VD connected" }, FillWeight = 85 });
            grid.Columns.Add(new DataGridViewComboBoxColumn { Name = "Direction", HeaderText = "Direction", DataSource = new[] { "Capture", "Render" }, FillWeight = 65 });
            grid.Columns.Add(new DataGridViewComboBoxColumn { Name = "Device", HeaderText = "Device", FillWeight = 180, DropDownWidth = 500 });
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "DuringSteam", HeaderText = "Keep during Steam", FillWeight = 65 });
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "EnforceRepeatedly", HeaderText = "Keep enforcing", FillWeight = 65 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Result", HeaderText = "Live result", ReadOnly = true, FillWeight = 100 });
            foreach (DataGridViewColumn column in grid.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
            DeviceArtwork.DeviceGrid(grid);
            grid.CurrentCellDirtyStateChanged += (s,e) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += (s,e) => { if (!loading) { dirty = true; status.Text = "Unsaved changes"; } };
            grid.DataError += (s,e) => { e.ThrowException = false; status.Text = "Choose a listed device"; };
            layout.Controls.Add(grid, 0, 1);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 8, 0, 0) };
            AddButton(buttons, "Add rule", () => { grid.Rows.Add(false, "New application rule", "Example.exe", "Devices available", "Capture", null, true, false, "Choose device"); });
            AddButton(buttons, "Remove rule", () => { if (grid.CurrentRow != null) grid.Rows.Remove(grid.CurrentRow); dirty = true; status.Text = "Unsaved changes"; });
            AddButton(buttons, "Move up", () => MoveRule(-1)); AddButton(buttons, "Move down", () => MoveRule(1));
            AddButton(buttons, "Save rules", Save); AddButton(buttons, "Discard edits", () => LoadRules(saved));
            buttons.Controls.Add(status); layout.Controls.Add(buttons, 0, 2); Controls.Add(layout); LoadRules(rules);
        }

        private static void AddButton(Control parent, string title, Action action)
        { var button = new Button { Text = title, AutoSize = true }; DeviceArtwork.ButtonIcon(button, DeviceArtwork.ActionKind(title)); button.Click += (s,e) => action(); parent.Controls.Add(button); }
        private static List<ApplicationRoutingRule> Clone(List<ApplicationRoutingRule> rules)
        { var json = new JavaScriptSerializer(); return json.Deserialize<List<ApplicationRoutingRule>>(json.Serialize(rules)); }
        private void Choices(IEnumerable<string> devices)
        {
            var column = (DataGridViewComboBoxColumn)grid.Columns["Device"];
            foreach (var device in devices.Where(d => !string.IsNullOrEmpty(d)).Distinct()) if (!column.Items.Contains(device)) column.Items.Add(device);
        }
        private void LoadRules(List<ApplicationRoutingRule> rules)
        {
            saved = Clone(rules ?? new List<ApplicationRoutingRule>()); loading = true; grid.Rows.Clear();
            Choices(saved.Select(r => r.Device));
            foreach (var r in saved) grid.Rows.Add(r.Enabled, r.Name, r.Application, r.Condition, r.Direction, r.Device, r.DuringSteam, r.EnforceRepeatedly, "Checking…");
            loading = false; dirty = false; status.Text = "Rules saved";
        }
        private void MoveRule(int offset)
        {
            if (grid.CurrentRow == null) return;
            grid.EndEdit(); var from = grid.CurrentRow.Index; var to = from + offset;
            if (to < 0 || to >= grid.Rows.Count) return;
            var values = grid.Rows[from].Cells.Cast<DataGridViewCell>().Select(c => c.Value).ToArray();
            grid.Rows.RemoveAt(from); grid.Rows.Insert(to, values); grid.CurrentCell = grid.Rows[to].Cells[1]; dirty = true; status.Text = "Unsaved changes";
        }
        private void Save()
        {
            grid.EndEdit();
            var rules = grid.Rows.Cast<DataGridViewRow>().Select(r => new ApplicationRoutingRule {
                Enabled = Convert.ToBoolean(r.Cells[0].Value), Name = Convert.ToString(r.Cells[1].Value), Application = Convert.ToString(r.Cells[2].Value),
                Condition = Convert.ToString(r.Cells[3].Value), Direction = Convert.ToString(r.Cells[4].Value), Device = Convert.ToString(r.Cells[5].Value), DuringSteam = Convert.ToBoolean(r.Cells[6].Value), EnforceRepeatedly = Convert.ToBoolean(r.Cells[7].Value)
            }).ToList();
            if (rules.Any(r => string.IsNullOrWhiteSpace(r.Name) || !ApplicationRouting.ValidApplication(r.Application) || string.IsNullOrEmpty(r.Device)))
            { MessageBox.Show(this, "Name each rule, enter an executable filename without a path, and choose a device."); return; }
            try { save(rules); LoadRules(rules); } catch (Exception error) { MessageBox.Show(this, error.Message, "Could not save app rules"); }
        }
        public void UpdateRouting(RoutingView view)
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)(() => {
                if (IsDisposed) return; loading = true;
                playback = view.PlaybackDevices; microphones = view.MicrophoneDevices;
                Choices(playback.Concat(microphones));
                for (int i = 0; i < grid.Rows.Count; i++) grid.Rows[i].Cells[8].Value = dirty ? "Save to evaluate" : (i < view.ApplicationResults.Count ? view.ApplicationResults[i] : "Paused");
                loading = false;
            }));
        }
    }
}
