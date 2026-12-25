using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace LeftoverCleaner
{
    /// <summary>Main window. Categories stay on the left and results on the right. Scan runs in the background, and deletion requires a checked selection plus confirmation.</summary>
    internal sealed class MainForm : Form
    {
        private static readonly Color NavBack = Color.FromArgb(27, 54, 82);
        private static readonly Color NavHover = Color.FromArgb(38, 74, 110);
        private static readonly Color NavSelected = Color.FromArgb(46, 98, 145);
        private static readonly Color Accent = Color.FromArgb(41, 128, 185);
        private static readonly Color PageBack = Color.FromArgb(244, 246, 248);
        private static readonly Color Line = Color.FromArgb(220, 226, 232);

        private readonly SettingsStore _settings = new SettingsStore();
        private readonly List<Finding> _all = new List<Finding>();
        private readonly List<NavButton> _navButtons = new List<NavButton>();
        private List<string> _protectedPaths;
        private string _category = "all";
        private bool _updating;
        private int _scanPercent;

        private readonly Button _scanButton = new Button();
        private readonly Button _deleteButton = new Button();
        private readonly Button _protectButton = new Button();
        private readonly Button _selectLeftoverButton = new Button();
        private readonly Button _keepButton = new Button();
        private readonly CheckBox _showInstalledBox = new CheckBox();
        private readonly DataGridView _grid = new DataGridView();
        private readonly CheckBox _headerCheck = new CheckBox();
        private readonly Label _pageTitle = new Label();
        private readonly Label _status = new Label();
        private readonly ProgressBar _progress = new ProgressBar();
        private readonly BackgroundWorker _worker = new BackgroundWorker();
        private readonly ContextMenuStrip _pathMenu = new ContextMenuStrip();
        private int _menuRow = -1;

        public MainForm()
        {
            _protectedPaths = _settings.LoadProtectedPaths();
            Text = Lang.AppTitle;
            Width = 1280;
            Height = 760;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1080, 620);
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = PageBack;
            LoadAppIcon();

            Panel header = BuildHeader();
            Panel bottom = BuildBottom();
            Panel nav = BuildNav();
            Panel content = BuildContent();

            Controls.Add(content);
            Controls.Add(nav);
            Controls.Add(bottom);
            Controls.Add(header);

            _worker.WorkerReportsProgress = true;
            _worker.DoWork += WorkerDoWork;
            _worker.ProgressChanged += WorkerProgressChanged;
            _worker.RunWorkerCompleted += WorkerCompleted;
            SelectCategory("all");
        }

        /// <summary>Top title bar.</summary>
        private Panel BuildHeader()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 52;
            header.BackColor = Color.White;
            header.Paint += HeaderPaint;

            Label title = new Label();
            title.Text = Lang.AppTitle;
            title.Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(27, 54, 82);
            title.SetBounds(18, 12, 200, 28);

            Label sub = new Label();
            sub.Text = Lang.HeaderHint;
            sub.ForeColor = Color.FromArgb(110, 122, 134);
            sub.SetBounds(220, 18, 520, 22);

            header.Controls.Add(title);
            header.Controls.Add(sub);
            return header;
        }

        private void HeaderPaint(object sender, PaintEventArgs e)
        {
            Panel header = sender as Panel;
            using (Pen pen = new Pen(Line))
            {
                e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            }
        }

        /// <summary>Left vertical categories. Clicking one refreshes the list on the right.</summary>
        private Panel BuildNav()
        {
            Panel nav = new Panel();
            nav.Dock = DockStyle.Left;
            nav.Width = 210;
            nav.BackColor = NavBack;
            nav.Padding = new Padding(0, 12, 0, 12);

            string[] keys = new string[] { "all", "file", "registry", "startup", "menu" };
            for (int i = 0; i < keys.Length; i++)
            {
                NavButton item = new NavButton(keys[i], Lang.CategoryTitle(keys[i]));
                item.Top = 12 + i * 46;
                item.Left = 0;
                item.Width = 210;
                item.Height = 44;
                item.Click += NavClick;
                nav.Controls.Add(item);
                _navButtons.Add(item);
            }
            return nav;
        }

        private Panel BuildContent()
        {
            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = PageBack;
            content.Padding = new Padding(16, 12, 16, 12);

            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 78;
            toolbar.BackColor = PageBack;

            _pageTitle.Text = Lang.CategoryAll;
            _pageTitle.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            _pageTitle.ForeColor = Color.FromArgb(27, 54, 82);
            _pageTitle.SetBounds(0, 4, 240, 26);

            StyleFlatButton(_selectLeftoverButton, Lang.SelectLeftovers, false);
            _selectLeftoverButton.SetBounds(0, 40, 130, 30);
            _selectLeftoverButton.Click += SelectLeftoverClick;

            StyleFlatButton(_keepButton, Lang.AddProtection, false);
            _keepButton.SetBounds(140, 40, 130, 30);
            _keepButton.Click += KeepClick;

            StyleFlatButton(_protectButton, Lang.ProtectedList, false);
            _protectButton.SetBounds(280, 40, 130, 30);
            _protectButton.Click += ProtectClick;

            _showInstalledBox.Text = Lang.ShowInstalled;
            _showInstalledBox.Checked = false;
            _showInstalledBox.AutoSize = true;
            _showInstalledBox.SetBounds(422, 44, 360, 24);
            _showInstalledBox.CheckedChanged += FilterChanged;

            toolbar.Controls.Add(_pageTitle);
            toolbar.Controls.Add(_selectLeftoverButton);
            toolbar.Controls.Add(_keepButton);
            toolbar.Controls.Add(_protectButton);
            toolbar.Controls.Add(_showInstalledBox);

            BuildGrid();

            content.Controls.Add(_grid);
            content.Controls.Add(toolbar);
            return content;
        }

        /// <summary>Result grid. The first column is the checkbox, the header selects all, and the path column can be copied from the context menu.</summary>
        private void BuildGrid()
        {
            _grid.Dock = DockStyle.Fill;
            _grid.BackgroundColor = Color.White;
            _grid.BorderStyle = BorderStyle.None;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.AllowUserToResizeRows = false;
            _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.MultiSelect = false;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.ColumnHeadersHeight = 34;
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _grid.EnableHeadersVisualStyles = false;
            _grid.RowTemplate.Height = 28;
            _grid.GridColor = Line;
            _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;

            DataGridViewCellStyle headerStyle = new DataGridViewCellStyle();
            headerStyle.BackColor = Color.FromArgb(236, 241, 245);
            headerStyle.ForeColor = Color.FromArgb(50, 64, 78);
            headerStyle.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            headerStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            headerStyle.Padding = new Padding(6, 0, 0, 0);
            _grid.ColumnHeadersDefaultCellStyle = headerStyle;

            DataGridViewCellStyle cellStyle = new DataGridViewCellStyle();
            cellStyle.BackColor = Color.White;
            cellStyle.ForeColor = Color.FromArgb(40, 48, 56);
            cellStyle.SelectionBackColor = Color.FromArgb(220, 234, 246);
            cellStyle.SelectionForeColor = Color.FromArgb(27, 54, 82);
            cellStyle.Padding = new Padding(6, 0, 0, 0);
            _grid.DefaultCellStyle = cellStyle;

            DataGridViewCellStyle altStyle = new DataGridViewCellStyle();
            altStyle.BackColor = Color.FromArgb(248, 250, 252);
            _grid.AlternatingRowsDefaultCellStyle = altStyle;

            DataGridViewCheckBoxColumn checkCol = new DataGridViewCheckBoxColumn();
            checkCol.Name = "check";
            checkCol.HeaderText = Lang.SelectAll;
            checkCol.Width = 78;
            checkCol.MinimumWidth = 78;
            checkCol.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            checkCol.FillWeight = 1;
            checkCol.SortMode = DataGridViewColumnSortMode.NotSortable;
            checkCol.HeaderCell.Style.Padding = new Padding(26, 0, 0, 0);
            _grid.Columns.Add(checkCol);

            AddTextColumn("category", Lang.ColCategory, 90);
            AddTextColumn("status", Lang.ColStatus, 100);
            AddTextColumn("software", Lang.ColSoftware, 140);
            AddTextColumn("path", Lang.ColPath, 280);
            AddTextColumn("reason", Lang.ColReason, 200);
            AddTextColumn("extra", Lang.ColExtra, 160);

            _grid.Columns["path"].DefaultCellStyle.Padding = new Padding(6, 0, 0, 0);
            _grid.CurrentCellDirtyStateChanged += GridDirtyChanged;
            _grid.CellValueChanged += GridCellValueChanged;
            _grid.CellMouseDown += GridCellMouseDown;
            _grid.ColumnWidthChanged += GridLayoutChanged;
            _grid.Scroll += GridScroll;
            _grid.SizeChanged += GridLayoutChanged;
            _grid.Layout += GridLayoutChanged;

            _headerCheck.Size = new Size(15, 15);
            _headerCheck.BackColor = Color.FromArgb(236, 241, 245);
            _headerCheck.ThreeState = true;
            _headerCheck.AutoCheck = false;
            _headerCheck.Click += HeaderCheckClick;
            _grid.Controls.Add(_headerCheck);

            ToolStripMenuItem copyItem = new ToolStripMenuItem(Lang.CopyPath);
            copyItem.Click += CopyPathClick;
            _pathMenu.Items.Add(copyItem);
        }

        private void AddTextColumn(string name, string title, int fillWeight)
        {
            DataGridViewTextBoxColumn col = new DataGridViewTextBoxColumn();
            col.Name = name;
            col.HeaderText = title;
            col.ReadOnly = true;
            col.FillWeight = fillWeight;
            col.SortMode = DataGridViewColumnSortMode.Automatic;
            _grid.Columns.Add(col);
        }

        private Panel BuildBottom()
        {
            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 78;
            bottom.BackColor = Color.White;
            bottom.Paint += BottomPaint;

            _progress.SetBounds(16, 8, 1100, 10);
            _progress.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _progress.Minimum = 0;
            _progress.Maximum = 100;
            _progress.Value = 0;
            _progress.Style = ProgressBarStyle.Continuous;

            _status.SetBounds(16, 30, 760, 24);
            _status.ForeColor = Color.FromArgb(80, 92, 104);
            _status.Text = Lang.IdleStatus;

            StyleFlatButton(_scanButton, Lang.StartScan, true);
            _scanButton.SetBounds(900, 26, 110, 32);
            _scanButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _scanButton.Click += ScanClick;

            StyleFlatButton(_deleteButton, Lang.DeleteChecked, true);
            _deleteButton.BackColor = Color.FromArgb(192, 57, 43);
            _deleteButton.FlatAppearance.BorderColor = Color.FromArgb(192, 57, 43);
            _deleteButton.SetBounds(1022, 26, 120, 32);
            _deleteButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _deleteButton.Click += DeleteClick;

            bottom.Controls.Add(_progress);
            bottom.Controls.Add(_status);
            bottom.Controls.Add(_scanButton);
            bottom.Controls.Add(_deleteButton);
            bottom.Resize += BottomResize;
            return bottom;
        }

        private void BottomPaint(object sender, PaintEventArgs e)
        {
            using (Pen pen = new Pen(Line))
            {
                e.Graphics.DrawLine(pen, 0, 0, ((Panel)sender).Width, 0);
            }
        }

        private void BottomResize(object sender, EventArgs e)
        {
            Panel bottom = sender as Panel;
            _deleteButton.Left = bottom.Width - 136;
            _scanButton.Left = _deleteButton.Left - 122;
            _status.Width = Math.Max(200, _scanButton.Left - 28);
            _progress.Width = Math.Max(200, bottom.Width - 32);
        }

        /// <summary>Loads the window icon from the embedded resource, or from app.ico next to the executable.</summary>
        private void LoadAppIcon()
        {
            try
            {
                string besideExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
                if (File.Exists(besideExe))
                {
                    Icon = new Icon(besideExe);
                    return;
                }
                Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("LeftoverCleaner.app.ico");
                if (stream != null)
                {
                    Icon = new Icon(stream);
                    stream.Close();
                }
            }
            catch
            {
            }
        }

        private static void StyleFlatButton(Button button, string text, bool primary)
        {
            button.Text = text;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.Cursor = Cursors.Hand;
            if (primary)
            {
                button.BackColor = Accent;
                button.ForeColor = Color.White;
                button.FlatAppearance.BorderColor = Accent;
            }
            else
            {
                button.BackColor = Color.White;
                button.ForeColor = Color.FromArgb(40, 48, 56);
                button.FlatAppearance.BorderColor = Color.FromArgb(190, 198, 206);
            }
        }

        private void NavClick(object sender, EventArgs e)
        {
            NavButton item = sender as NavButton;
            if (item != null)
            {
                SelectCategory(item.Category);
            }
        }

        private void SelectCategory(string category)
        {
            _category = category;
            _pageTitle.Text = Lang.CategoryTitle(category);
            for (int i = 0; i < _navButtons.Count; i++)
            {
                _navButtons[i].Selected = _navButtons[i].Category == category;
            }
            _grid.Columns["category"].Visible = category == "all";
            RefreshList();
        }

        private void ScanClick(object sender, EventArgs e)
        {
            if (_worker.IsBusy)
            {
                return;
            }
            _scanButton.Enabled = false;
            _deleteButton.Enabled = false;
            _status.Text = Lang.Scanning;
            _progress.Value = 0;
            _scanPercent = 0;
            _grid.Rows.Clear();
            _worker.RunWorkerAsync();
        }

        private void WorkerDoWork(object sender, DoWorkEventArgs e)
        {
            Scanner scanner = new Scanner(_protectedPaths);
            e.Result = scanner.Scan(
                delegate(string text)
                {
                    _worker.ReportProgress(_scanPercent, text);
                },
                delegate(int value)
                {
                    _scanPercent = value;
                    _worker.ReportProgress(value, null);
                });
        }

        private void WorkerProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            if (e.ProgressPercentage >= _progress.Minimum && e.ProgressPercentage <= _progress.Maximum)
            {
                _progress.Value = e.ProgressPercentage;
            }
            string text = e.UserState as string;
            if (!string.IsNullOrEmpty(text))
            {
                _status.Text = text;
            }
        }

        private void WorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            _scanButton.Enabled = true;
            _deleteButton.Enabled = true;
            if (e.Error != null)
            {
                _progress.Value = 0;
                _status.Text = Lang.ScanFailed(e.Error.Message);
                return;
            }
            _progress.Value = 100;
            _all.Clear();
            List<Finding> findings = e.Result as List<Finding>;
            if (findings != null)
            {
                _all.AddRange(findings);
            }
            RefreshList();
        }

        private void FilterChanged(object sender, EventArgs e)
        {
            RefreshList();
        }

        private void RefreshList()
        {
            _updating = true;
            _grid.Rows.Clear();
            int shown = 0;
            int leftover = 0;
            for (int i = 0; i < _all.Count; i++)
            {
                Finding f = _all[i];
                if (!MatchesCategory(_category, f))
                {
                    continue;
                }
                if (!_showInstalledBox.Checked && f.Status == FindingStatus.Installed)
                {
                    continue;
                }
                int rowIndex = _grid.Rows.Add(f.Selected, f.CategoryText, f.StatusText, f.Software, f.Path, f.Reason, f.Extra);
                DataGridViewRow row = _grid.Rows[rowIndex];
                row.Tag = f;
                if (f.Status == FindingStatus.Leftover || f.Status == FindingStatus.Orphan)
                {
                    leftover++;
                    row.DefaultCellStyle.ForeColor = Color.FromArgb(153, 45, 34);
                }
                else if (f.Status == FindingStatus.Installed)
                {
                    row.DefaultCellStyle.ForeColor = Color.DimGray;
                }
                shown++;
            }
            _updating = false;
            UpdateHeaderCheck();
            UpdateNavCounts();
            PlaceHeaderCheck();
            _status.Text = Lang.Summary(_all.Count, shown, leftover, _protectedPaths.Count);
        }

        private static bool MatchesCategory(string category, Finding finding)
        {
            if (category == "all")
            {
                return true;
            }
            if (category == "file") return finding.Category == FindingCategory.File;
            if (category == "registry") return finding.Category == FindingCategory.Registry;
            if (category == "startup") return finding.Category == FindingCategory.Startup;
            if (category == "menu") return finding.Category == FindingCategory.ContextMenu;
            return false;
        }

        private void UpdateNavCounts()
        {
            for (int i = 0; i < _navButtons.Count; i++)
            {
                string category = _navButtons[i].Category;
                int count = 0;
                for (int j = 0; j < _all.Count; j++)
                {
                    Finding f = _all[j];
                    if (!MatchesCategory(category, f))
                    {
                        continue;
                    }
                    if (!_showInstalledBox.Checked && f.Status == FindingStatus.Installed)
                    {
                        continue;
                    }
                    count++;
                }
                _navButtons[i].SetCount(_all.Count == 0 ? -1 : count);
            }
        }

        private void GridDirtyChanged(object sender, EventArgs e)
        {
            if (_grid.IsCurrentCellDirty)
            {
                _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        }

        private void GridCellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_updating || e.RowIndex < 0 || e.ColumnIndex != 0)
            {
                return;
            }
            Finding f = _grid.Rows[e.RowIndex].Tag as Finding;
            if (f != null)
            {
                f.Selected = Convert.ToBoolean(_grid.Rows[e.RowIndex].Cells[0].Value);
            }
            UpdateHeaderCheck();
        }

        /// <summary>The header checkbox only affects rows currently shown in this category.</summary>
        private void HeaderCheckClick(object sender, EventArgs e)
        {
            bool allChecked = _grid.Rows.Count > 0;
            for (int i = 0; i < _grid.Rows.Count; i++)
            {
                if (!Convert.ToBoolean(_grid.Rows[i].Cells[0].Value))
                {
                    allChecked = false;
                    break;
                }
            }
            SetCurrentListChecked(!allChecked);
        }

        private void SetCurrentListChecked(bool check)
        {
            _updating = true;
            // End the current edit so the focused checkbox does not keep its old visual state.
            _grid.EndEdit();
            _grid.CurrentCell = null;
            for (int i = 0; i < _grid.Rows.Count; i++)
            {
                Finding f = _grid.Rows[i].Tag as Finding;
                _grid.Rows[i].Cells[0].Value = check;
                if (f != null)
                {
                    f.Selected = check;
                }
            }
            _grid.Refresh();
            _updating = false;
            UpdateHeaderCheck();
        }

        private void UpdateHeaderCheck()
        {
            _updating = true;
            int total = _grid.Rows.Count;
            int selected = 0;
            for (int i = 0; i < total; i++)
            {
                if (Convert.ToBoolean(_grid.Rows[i].Cells[0].Value))
                {
                    selected++;
                }
            }
            if (total == 0 || selected == 0)
            {
                _headerCheck.CheckState = CheckState.Unchecked;
            }
            else if (selected == total)
            {
                _headerCheck.CheckState = CheckState.Checked;
            }
            else
            {
                _headerCheck.CheckState = CheckState.Indeterminate;
            }
            _updating = false;
        }

        private void GridCellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0)
            {
                return;
            }
            if (_grid.Columns[e.ColumnIndex].Name != "path")
            {
                return;
            }
            _grid.ClearSelection();
            _grid.Rows[e.RowIndex].Selected = true;
            _menuRow = e.RowIndex;
            _pathMenu.Show(Cursor.Position);
        }

        private void CopyPathClick(object sender, EventArgs e)
        {
            if (_menuRow < 0 || _menuRow >= _grid.Rows.Count)
            {
                return;
            }
            object value = _grid.Rows[_menuRow].Cells["path"].Value;
            string path = value == null ? "" : Convert.ToString(value);
            if (path.Length == 0)
            {
                return;
            }
            try
            {
                Clipboard.SetText(path);
                _status.Text = Lang.Copied(path);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, Lang.CopyFailed(ex.Message), Lang.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void GridLayoutChanged(object sender, EventArgs e)
        {
            PlaceHeaderCheck();
        }

        private void GridScroll(object sender, ScrollEventArgs e)
        {
            PlaceHeaderCheck();
        }

        /// <summary>Places the select-all checkbox in the first header cell.</summary>
        private void PlaceHeaderCheck()
        {
            if (_grid.Columns.Count == 0 || !_grid.IsHandleCreated)
            {
                return;
            }
            Rectangle rect = _grid.GetCellDisplayRectangle(0, -1, true);
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                _headerCheck.Visible = false;
                return;
            }
            _headerCheck.Visible = true;
            _headerCheck.Left = rect.X + 8;
            _headerCheck.Top = rect.Y + (rect.Height - _headerCheck.Height) / 2;
        }

        private void SelectLeftoverClick(object sender, EventArgs e)
        {
            _updating = true;
            _grid.EndEdit();
            _grid.CurrentCell = null;
            for (int i = 0; i < _grid.Rows.Count; i++)
            {
                Finding f = _grid.Rows[i].Tag as Finding;
                if (f == null)
                {
                    continue;
                }
                bool check = f.Status == FindingStatus.Leftover || f.Status == FindingStatus.Orphan;
                _grid.Rows[i].Cells[0].Value = check;
                f.Selected = check;
            }
            _grid.Refresh();
            _updating = false;
            UpdateHeaderCheck();
        }

        /// <summary>Adds checked items to the protection list. Later scans and deletes skip those paths.</summary>
        private void KeepClick(object sender, EventArgs e)
        {
            int added = 0;
            for (int i = 0; i < _all.Count; i++)
            {
                if (!_all[i].Selected)
                {
                    continue;
                }
                string path = KeepPath(_all[i]);
                if (string.IsNullOrEmpty(path) || ContainsProtected(path))
                {
                    continue;
                }
                _protectedPaths.Add(path);
                added++;
            }
            if (added == 0)
            {
                MessageBox.Show(this, Lang.NeedProtectSelection, Lang.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _settings.SaveProtectedPaths(_protectedPaths);
            _status.Text = Lang.ProtectedAdded(added);
        }

        private static string KeepPath(Finding finding)
        {
            if (finding.Category == FindingCategory.Startup && finding.Path.IndexOf(" :: ") < 0 &&
                finding.Path.StartsWith("TASK ", StringComparison.OrdinalIgnoreCase) == false &&
                finding.Path.IndexOf(@"CurrentControlSet\Services\", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return finding.Path;
            }
            if (finding.Category == FindingCategory.File || finding.Category == FindingCategory.Startup)
            {
                if (!string.IsNullOrEmpty(finding.Extra) && finding.Extra.Length >= 2 && finding.Extra[1] == ':')
                {
                    try
                    {
                        string extra = PathUtil.NormalizePath(finding.Extra);
                        if (Directory.Exists(extra))
                        {
                            return extra;
                        }
                        string dir = Path.GetDirectoryName(extra);
                        if (!string.IsNullOrEmpty(dir))
                        {
                            return dir;
                        }
                    }
                    catch
                    {
                    }
                }
            }
            return finding.Path;
        }

        private bool ContainsProtected(string path)
        {
            for (int i = 0; i < _protectedPaths.Count; i++)
            {
                if (string.Equals(_protectedPaths[i], path, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private void DeleteClick(object sender, EventArgs e)
        {
            List<Finding> selected = new List<Finding>();
            for (int i = 0; i < _all.Count; i++)
            {
                if (_all[i].Selected)
                {
                    selected.Add(_all[i]);
                }
            }
            if (selected.Count == 0)
            {
                MessageBox.Show(this, Lang.NeedDeleteSelection, Lang.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string preview = Lang.DeletePreview(selected.Count);
            int max = selected.Count < 12 ? selected.Count : 12;
            for (int i = 0; i < max; i++)
            {
                preview += selected[i].Software + "  |  " + selected[i].Path + "\n";
            }
            if (selected.Count > max)
            {
                preview += "...\n";
            }
            DialogResult confirm = MessageBox.Show(this, preview, Lang.ConfirmDeleteTitle, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
            if (confirm != DialogResult.OK)
            {
                return;
            }

            Cleaner cleaner = new Cleaner(_protectedPaths);
            List<CleanResult> results = cleaner.Delete(selected);
            int ok = 0;
            int fail = 0;
            string failText = "";
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].Ok) ok++;
                else
                {
                    fail++;
                    if (fail <= 8)
                    {
                        failText += results[i].Path + "  " + results[i].Message + "\n";
                    }
                }
            }
            MessageBox.Show(this, Lang.DeleteResult(ok, fail) + failText, Lang.DeleteResultTitle,
                MessageBoxButtons.OK, fail == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            ScanClick(sender, e);
        }

        private void ProtectClick(object sender, EventArgs e)
        {
            using (ProtectForm form = new ProtectForm(_protectedPaths))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    _protectedPaths = form.Paths;
                    _settings.SaveProtectedPaths(_protectedPaths);
                    _status.Text = Lang.ProtectSaved(_protectedPaths.Count);
                }
            }
        }

        /// <summary>Left category button. The selected category controls the list on the right.</summary>
        private sealed class NavButton : Panel
        {
            private readonly Label _title = new Label();
            private readonly Label _count = new Label();
            private readonly Panel _accent = new Panel();
            private bool _selected;

            public string Category;

            public NavButton(string category, string title)
            {
                Category = category;
                BackColor = NavBack;
                Cursor = Cursors.Hand;

                _accent.SetBounds(0, 0, 4, 44);
                _accent.BackColor = NavBack;

                _title.Text = title;
                _title.ForeColor = Color.White;
                _title.BackColor = Color.Transparent;
                _title.SetBounds(18, 12, 130, 22);
                _title.Click += ForwardClick;

                _count.Text = "";
                _count.ForeColor = Color.FromArgb(186, 204, 220);
                _count.BackColor = Color.Transparent;
                _count.TextAlign = ContentAlignment.MiddleRight;
                _count.SetBounds(148, 12, 50, 22);
                _count.Click += ForwardClick;

                Controls.Add(_accent);
                Controls.Add(_title);
                Controls.Add(_count);
                MouseEnter += HoverEnter;
                MouseLeave += HoverLeave;
                _title.MouseEnter += HoverEnter;
                _title.MouseLeave += HoverLeave;
                _count.MouseEnter += HoverEnter;
                _count.MouseLeave += HoverLeave;
            }

            /// <summary>Forwards a child click to the category button once.</summary>
            private void ForwardClick(object sender, EventArgs e)
            {
                OnClick(e);
            }

            public bool Selected
            {
                get { return _selected; }
                set
                {
                    _selected = value;
                    ApplyColor();
                }
            }

            public void SetCount(int count)
            {
                _count.Text = count < 0 ? "" : count.ToString();
            }

            private void HoverEnter(object sender, EventArgs e)
            {
                if (!_selected)
                {
                    BackColor = NavHover;
                    _title.BackColor = NavHover;
                    _count.BackColor = NavHover;
                }
            }

            private void HoverLeave(object sender, EventArgs e)
            {
                ApplyColor();
            }

            private void ApplyColor()
            {
                Color back = _selected ? NavSelected : NavBack;
                BackColor = back;
                _title.BackColor = back;
                _count.BackColor = back;
                _accent.BackColor = _selected ? Color.FromArgb(93, 173, 226) : back;
            }
        }
    }

    /// <summary>Edits the protection list. Paths added here are stored in the current user's settings file, not in source code.</summary>
    internal sealed class ProtectForm : Form
    {
        private readonly ListBox _list = new ListBox();
        public List<string> Paths = new List<string>();

        public ProtectForm(List<string> current)
        {
            Text = Lang.ProtectedList;
            Width = 640;
            Height = 420;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 9F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            Label hint = new Label();
            hint.Text = Lang.ProtectHint;
            hint.SetBounds(12, 12, 600, 36);

            _list.SetBounds(12, 52, 600, 260);
            for (int i = 0; i < current.Count; i++)
            {
                _list.Items.Add(current[i]);
            }

            Button add = new Button();
            add.Text = Lang.AddFolder;
            add.SetBounds(12, 326, 110, 30);
            add.Click += AddClick;

            Button remove = new Button();
            remove.Text = Lang.RemoveSelected;
            remove.SetBounds(132, 326, 110, 30);
            remove.Click += RemoveClick;

            Button ok = new Button();
            ok.Text = Lang.Save;
            ok.SetBounds(392, 326, 100, 30);
            ok.DialogResult = DialogResult.OK;
            ok.Click += OkClick;

            Button cancel = new Button();
            cancel.Text = Lang.Cancel;
            cancel.SetBounds(512, 326, 100, 30);
            cancel.DialogResult = DialogResult.Cancel;

            Controls.Add(hint);
            Controls.Add(_list);
            Controls.Add(add);
            Controls.Add(remove);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void AddClick(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = Lang.PickProtectedFolder;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    bool exists = false;
                    for (int i = 0; i < _list.Items.Count; i++)
                    {
                        if (string.Equals(Convert.ToString(_list.Items[i]), dlg.SelectedPath, StringComparison.OrdinalIgnoreCase))
                        {
                            exists = true;
                            break;
                        }
                    }
                    if (!exists)
                    {
                        _list.Items.Add(dlg.SelectedPath);
                    }
                }
            }
        }

        private void RemoveClick(object sender, EventArgs e)
        {
            if (_list.SelectedIndex >= 0)
            {
                _list.Items.RemoveAt(_list.SelectedIndex);
            }
        }

        private void OkClick(object sender, EventArgs e)
        {
            Paths = new List<string>();
            for (int i = 0; i < _list.Items.Count; i++)
            {
                Paths.Add(Convert.ToString(_list.Items[i]));
            }
        }
    }
}
