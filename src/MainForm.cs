using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace TorrentSearch
{
    public class MainForm : Form
    {
        private Config _cfg;
        private List<TorrentSource> _sources;

        private ComboBox _cboKeyword;
        private ComboBox _cboSource;
        private List<TorrentSource> _comboSources = new List<TorrentSource>();  // 下拉框里的源(仅已启用)
        private Button _btnSearch;
        private Button _btnSettings;

        private Panel _topPanel;
        private FlowLayoutPanel _hotPanel;
        private Label _lblStatus;
        private ProgressBar _progress;
        private Panel _progressPanel;
        private ListView _list;
        private StatusStrip _status;
        private ToolStripStatusLabel _lblCount;
        private ToolStripStatusLabel _lblInfo;
        private ToolStripStatusLabel _lblDonate;

        private List<TorrentItem> _results = new List<TorrentItem>();
        private HashSet<string> _seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int _searchId;
        private int _pending;
        private int _done;
        private int _errors;
        private int _rawTotal;   // 各源返回的原始条目数（过滤前）
        private string _lastKeyword = "";
        private int _sortColumn = -1;
        private int _sortDir = -1;   // -1=降序 1=升序
        private static readonly string[] ColNames = { "大小", "更新时间", "热度", "速度", "标题" };

        private static readonly Color[] HotColors =
        {
            Color.FromArgb(0,102,204), Color.FromArgb(204,51,153), Color.FromArgb(0,153,51),
            Color.FromArgb(204,102,0), Color.FromArgb(102,51,204), Color.FromArgb(0,153,153),
            Color.FromArgb(204,0,0), Color.FromArgb(51,102,204)
        };

        public MainForm()
        {
            _cfg = ConfigStore.Load();
            _sources = SourceRegistry.CreateAll();
            SourceRegistry.ApplyConfig(_sources, _cfg);

            BuildUi();
            ApplyConfigToUi();
            UpdateSourceCombo();
            UpdateStatusInfo();
        }

        // =============================================================
        // 界面构建
        // =============================================================
        private Font UiFont { get { return new Font("Microsoft YaHei UI", 9f); } }

        private void BuildUi()
        {
            this.Text = "种子搜索器  Torrent Search  v1.0";
            try { this.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            this.ClientSize = new Size(1024, 680);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.MinimumSize = new Size(760, 480);
            this.Font = UiFont;

            // ---- 顶部搜索区 ----
            _topPanel = new Panel();
            _topPanel.Dock = DockStyle.Top;
            _topPanel.Height = 46;
            _topPanel.BackColor = Color.WhiteSmoke;

            _cboKeyword = new ComboBox();
            _cboKeyword.DropDownStyle = ComboBoxStyle.DropDown;
            _cboKeyword.Font = new Font("Microsoft YaHei UI", 10f);
            _cboKeyword.FlatStyle = FlatStyle.System;
            _cboKeyword.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoSearch(); }
            };

            _cboSource = new ComboBox();
            _cboSource.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboSource.Font = UiFont;

            _btnSearch = new Button();
            _btnSearch.Text = "搜索 [Enter]";
            _btnSearch.FlatStyle = FlatStyle.System;
            _btnSearch.Click += delegate { DoSearch(); };

            _btnSettings = new Button();
            _btnSettings.Text = "设置";
            _btnSettings.FlatStyle = FlatStyle.System;
            _btnSettings.Click += delegate { OpenSettings(); };

            _topPanel.Controls.Add(_cboKeyword);
            _topPanel.Controls.Add(_cboSource);
            _topPanel.Controls.Add(_btnSearch);
            _topPanel.Controls.Add(_btnSettings);
            _topPanel.Resize += delegate { LayoutTop(); };

            // ---- 热搜区 ----
            _hotPanel = new FlowLayoutPanel();
            _hotPanel.Dock = DockStyle.Top;
            _hotPanel.AutoSize = true;
            _hotPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _hotPanel.WrapContents = true;
            _hotPanel.Padding = new Padding(8, 4, 8, 0);
            _hotPanel.BackColor = Color.White;

            // ---- 进度/状态条(放到窗口底部) ----
            _progressPanel = new Panel();
            _progressPanel.Dock = DockStyle.Bottom;
            _progressPanel.Height = 18;
            _progressPanel.BackColor = Color.White;

            _lblStatus = new Label();
            _lblStatus.Text = "就绪";
            _lblStatus.Dock = DockStyle.Left;
            _lblStatus.Width = 96;
            _lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            _lblStatus.ForeColor = Color.FromArgb(0, 80, 0);

            _progress = new ProgressBar();
            _progress.Dock = DockStyle.Fill;
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Maximum = 100;

            _progressPanel.Controls.Add(_progress);
            _progressPanel.Controls.Add(_lblStatus);

            // ---- 结果列表 ----
            _list = new ListView();
            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.GridLines = false;
            _list.HideSelection = false;
            _list.MultiSelect = true;
            _list.Font = UiFont;
            _list.Columns.Add("大小", 100, HorizontalAlignment.Left);
            _list.Columns.Add("更新时间", 150, HorizontalAlignment.Left);
            _list.Columns.Add("热度", 80, HorizontalAlignment.Left);
            _list.Columns.Add("速度", 60, HorizontalAlignment.Left);
            _list.Columns.Add("标题", 700, HorizontalAlignment.Left);
            _list.ColumnClick += delegate(object s, ColumnClickEventArgs e) { OnColumnClick(e.Column); };
            _list.DoubleClick += delegate { OpenSelected(true); };
            _list.Resize += delegate { LayoutColumns(); };
            _list.ContextMenuStrip = BuildMenu();

            // ---- 状态栏 ----
            _status = new StatusStrip();
            _status.SizingGrip = false;
            _lblDonate = new ToolStripStatusLabel();
            _lblDonate.Text = "赞助作者";
            _lblDonate.IsLink = true;
            _lblDonate.LinkColor = Color.FromArgb(0, 102, 204);
            _lblDonate.BorderSides = ToolStripStatusLabelBorderSides.Right;
            _lblDonate.Click += delegate { OpenSponsor(); };
            _lblCount = new ToolStripStatusLabel();
            _lblCount.Text = "结果: 0";
            _lblCount.BorderSides = ToolStripStatusLabelBorderSides.Right;
            _lblInfo = new ToolStripStatusLabel();
            _lblInfo.Text = "";
            ToolStripStatusLabel hint = new ToolStripStatusLabel();
            hint.Spring = true;
            hint.Text = "双击复制磁力链接 · 右键更多操作";
            hint.TextAlign = ContentAlignment.MiddleRight;
            _status.Items.Add(_lblDonate);
            _status.Items.Add(_lblCount);
            _status.Items.Add(_lblInfo);
            _status.Items.Add(hint);

            // 添加顺序(后加的先 Dock)
            this.Controls.Add(_list);
            this.Controls.Add(_progressPanel);
            this.Controls.Add(_hotPanel);
            this.Controls.Add(_topPanel);
            this.Controls.Add(_status);

            LayoutTop();
            RebuildHot();
            LayoutColumns();
            SyncSortFromConfig();
        }

        private void LayoutTop()
        {
            int pad = 8, h = 26;
            int y = (_topPanel.ClientSize.Height - h) / 2;
            int right = _topPanel.ClientSize.Width - pad;

            _btnSettings.Bounds = new Rectangle(right - 60, y, 60, h);
            right -= 60 + 6;
            _btnSearch.Bounds = new Rectangle(right - 104, y, 104, h);
            right -= 104 + 6;
            _cboSource.Bounds = new Rectangle(right - 168, y, 168, h);
            right -= 168 + 8;
            int kwX = pad + 2;
            int kwW = right - kwX;
            if (kwW < 120) kwW = 120;
            _cboKeyword.Bounds = new Rectangle(kwX, y, kwW, h);
        }

        private void LayoutColumns()
        {
            if (_list.Columns.Count < 5) return;
            int w = _list.ClientSize.Width;
            _list.Columns[0].Width = 100;
            _list.Columns[1].Width = 150;
            _list.Columns[2].Width = 80;
            _list.Columns[3].Width = 60;
            int title = w - 100 - 150 - 80 - 60 - 4;
            if (title < 200) title = 200;
            _list.Columns[4].Width = title;
        }

        private ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Font = UiFont;
            m.Items.Add("复制磁力链接", null, delegate { OpenSelected(false); });
            m.Items.Add("复制磁力链接并打开下载器", null, delegate { OpenSelected(true); });
            m.Items.Add("复制标题", null, delegate { CopyTitle(); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("全选", null, delegate { if (_list.Items.Count > 0) foreach (ListViewItem i in _list.Items) i.Selected = true; });
            return m;
        }

        // =============================================================
        // 热搜 / 历史
        // =============================================================
        private void RebuildHot()
        {
            _hotPanel.Controls.Clear();
            Label lbl = new Label();
            lbl.Text = "热搜：";
            lbl.AutoSize = true;
            lbl.ForeColor = Color.DimGray;
            lbl.Margin = new Padding(0, 6, 4, 0);
            _hotPanel.Controls.Add(lbl);

            int ci = 0;
            foreach (string kw in _cfg.HotKeywords)
            {
                LinkLabel l = new LinkLabel();
                l.Text = kw;
                l.AutoSize = true;
                l.LinkColor = HotColors[ci % HotColors.Length];
                l.Margin = new Padding(4, 5, 4, 0);
                string capture = kw;
                l.LinkClicked += delegate { _cboKeyword.Text = capture; DoSearch(); };
                _hotPanel.Controls.Add(l);
                ci++;
            }
        }

        private void UpdateSourceCombo()
        {
            _comboSources.Clear();
            _cboSource.Items.Clear();
            _cboSource.Items.Add("★ 全部资源库 (Search All)");
            foreach (TorrentSource s in _sources)
            {
                if (!s.Enabled) continue;   // 已取消的源不出现在下拉框
                _comboSources.Add(s);
                _cboSource.Items.Add(s.Display);
            }
            _cboSource.SelectedIndex = 0;
        }

        private void UpdateKeywordHistory()
        {
            _cboKeyword.BeginUpdate();
            _cboKeyword.Items.Clear();
            if (_cfg.SmartSearch)
                foreach (string kw in _cfg.History)
                    _cboKeyword.Items.Add(kw);
            // 只用 Suggest 弹出历史建议下拉；SuggestAppend 会把建议词追加进输入框并整段选中，
            // 导致粘贴被覆盖、光标异常、复制内容不对（IME 中文输入下尤其明显）
            _cboKeyword.AutoCompleteMode = _cfg.SmartSearch ? AutoCompleteMode.Suggest : AutoCompleteMode.None;
            _cboKeyword.AutoCompleteSource = AutoCompleteSource.ListItems;
            _cboKeyword.EndUpdate();
        }

        private void ApplyConfigToUi()
        {
            UpdateKeywordHistory();
            _progress.Style = ProgressBarStyle.Continuous;
        }

        private void UpdateStatusInfo()
        {
            int en = 0;
            foreach (TorrentSource s in _sources) if (s.Enabled) en++;
            _lblInfo.Text = string.Format("资源库: {0}/{1} 已启用", en, _sources.Count);
        }

        // =============================================================
        // 搜索
        // =============================================================
        private void DoSearch()
        {
            string keyword = (_cboKeyword.Text ?? "").Trim();
            if (keyword.Length == 0) { _cboKeyword.Focus(); return; }

            // 记入历史
            _cfg.History.Remove(keyword);
            _cfg.History.Insert(0, keyword);
            while (_cfg.History.Count > 30) _cfg.History.RemoveAt(_cfg.History.Count - 1);
            UpdateKeywordHistory();
            _cboKeyword.Text = keyword;
            // 光标归位到末尾，避免整段选中/悬在开头
            _cboKeyword.SelectionStart = _cboKeyword.Text.Length;
            _cboKeyword.SelectionLength = 0;

            // 选择目标资源库
            List<TorrentSource> targets = new List<TorrentSource>();
            int idx = _cboSource.SelectedIndex;
            if (idx <= 0)
            {
                foreach (TorrentSource s in _sources) if (s.Enabled) targets.Add(s);
            }
            else if (idx - 1 < _comboSources.Count)
            {
                targets.Add(_comboSources[idx - 1]);
            }

            if (targets.Count == 0)
            {
                MessageBox.Show("没有启用的资源库，请在“设置”中启用至少一个。", "种子搜索器",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // 重置
            _searchId++;
            int myId = _searchId;
            _results.Clear();
            _seen.Clear();
            _list.Items.Clear();
            _done = 0;
            _errors = 0;
            _rawTotal = 0;
            _lastKeyword = keyword;
            _pending = targets.Count;

            _progress.Style = ProgressBarStyle.Marquee;
            _lblStatus.Text = "正在加载...";
            _lblStatus.ForeColor = Color.FromArgb(180, 80, 0);
            _lblCount.Text = "结果: 0";

            int max = _cfg.LimitPerSource ? _cfg.MaxPerSource : 100;
            int timeout = Math.Max(3, _cfg.TimeoutSec) * 1000;
            System.Net.IWebProxy proxy = Http.BuildProxy(_cfg.Proxy);
            Config cfg = _cfg;
            string kw = keyword;

            // 并发闸门：同时只跑 4 个源。全部并发会把带宽占满，导致所有源集体超时（0 结果）
            Semaphore gate = new Semaphore(4, 4);

            foreach (TorrentSource src in targets)
            {
                TorrentSource capture = src;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    gate.WaitOne();
                    List<TorrentItem> got = null;
                    string err = null;
                    try
                    {
                        SearchContext ctx = new SearchContext();
                        ctx.TimeoutMs = timeout;
                        ctx.Proxy = proxy;
                        ctx.Settings = cfg;
                        got = capture.Search(kw, max, ctx);
                    }
                    catch (Exception ex) { err = ex.Message; }
                    finally { gate.Release(); }

                    try
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            if (myId != _searchId) return; // 过期结果，丢弃
                            MergeResult(capture, got, err, kw);
                        });
                    }
                    catch { }
                });
            }
        }

        private void MergeResult(TorrentSource src, List<TorrentItem> items, string err, string keyword)
        {
            if (err != null) _errors++;
            if (items != null)
            {
                foreach (TorrentItem it in items)
                {
                    if (it == null) continue;
                    _rawTotal++;
                    if (string.IsNullOrEmpty(it.Title)) it.Title = "(无标题)";
                    if (QueryFilter.IsAd(it.Title, _cfg)) continue;
                    if (!QueryFilter.Matches(it.Title, keyword, _cfg)) continue;
                    if (_cfg.FilterSmall && it.SizeBytes > 0 && it.SizeBytes < _cfg.FilterSmallMB * 1024L * 1024L) continue;
                    if (_cfg.MagnetDedup)
                    {
                        string key = string.IsNullOrEmpty(it.InfoHash) ? (it.Link ?? it.Title) : it.InfoHash;
                        if (!_seen.Add(key)) continue;
                    }
                    _results.Add(it);
                    AddRow(it);
                }
            }

            _done++;
            _lblStatus.Text = string.Format("正在加载... {0}/{1}", _done, _pending);
            _lblCount.Text = "结果: " + _results.Count;

            if (_done >= _pending) FinishSearch();
        }

        private void AddRow(TorrentItem it)
        {
            ListViewItem li = new ListViewItem(it.SizeText);
            li.SubItems.Add(it.AddedText);
            li.SubItems.Add(it.HeatText);
            li.SubItems.Add(it.SpeedText);
            li.SubItems.Add(it.Title);
            li.Tag = it;
            li.ToolTipText = string.Format("{0}\n来源: {1}   种子: {2}   下载: {3}\n{4}",
                it.Title, it.Source, it.Seeders, it.Leechers, it.Link);
            _list.Items.Add(li);
        }

        private void FinishSearch()
        {
            QueryFilter.Sort(_results, _cfg);
            if (_cfg.SortResults)
                PopulateList();
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Value = 0;
            _lblStatus.Text = _errors > 0 ? string.Format("完成，共 {0} 条 ({1} 个源失败)", _results.Count, _errors)
                                          : string.Format("完成，共 {0} 条", _results.Count);
            if (_results.Count == 0 && _rawTotal > 0)
                _lblStatus.Text = string.Format("完成，0 条（各源共返回 {0} 条，但与关键词「{1}」无关已过滤）", _rawTotal, _lastKeyword);
            else if (_results.Count == 0 && _rawTotal == 0 && _errors > 0)
                _lblStatus.Text = string.Format("完成，0 条（{0} 个资源库连接失败，可在“设置”填写代理后重试）", _errors);
            _lblStatus.ForeColor = _errors > 0 ? Color.FromArgb(160, 0, 0) : Color.FromArgb(0, 100, 0);
            _lblCount.Text = "结果: " + _results.Count;
        }

        private void PopulateList()
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (TorrentItem it in _results) AddRow(it);
            _list.EndUpdate();
        }

        private void OnColumnClick(int col)
        {
            // 点击表头：大小 / 更新时间 / 热度 / 速度 / 标题 均可排序，重复点击切换升/降序
            if (col < 0 || col > 4) return;
            if (_sortColumn == col) _sortDir = -_sortDir;
            else { _sortColumn = col; _sortDir = (col == 4) ? 1 : -1; } // 标题默认升序，其余默认降序

            _cfg.SortResults = true;
            if (col == 0) _cfg.SortMode = (_sortDir < 0) ? 0 : 1;       // 大小
            else if (col == 1) _cfg.SortMode = (_sortDir < 0) ? 2 : 3;  // 更新时间
            else if (col == 2) _cfg.SortMode = (_sortDir < 0) ? 5 : 6;  // 热度(做种数)
            else if (col == 3) _cfg.SortMode = (_sortDir < 0) ? 7 : 8;  // 速度(预估)
            else _cfg.SortMode = 4;                                     // 标题

            UpdateHeader();
            QueryFilter.Sort(_results, _cfg);
            PopulateList();
        }

        private void UpdateHeader()
        {
            for (int i = 0; i < _list.Columns.Count && i < ColNames.Length; i++)
            {
                string arrow = (i == _sortColumn) ? (_sortDir < 0 ? " ▼" : " ▲") : "";
                _list.Columns[i].Text = ColNames[i] + arrow;
            }
        }

        // 依据当前配置的排序方式，同步表头箭头与点击状态
        private void SyncSortFromConfig()
        {
            switch (_cfg.SortMode)
            {
                case 0: _sortColumn = 0; _sortDir = -1; break;
                case 1: _sortColumn = 0; _sortDir = 1; break;
                case 2: _sortColumn = 1; _sortDir = -1; break;
                case 3: _sortColumn = 1; _sortDir = 1; break;
                case 4: _sortColumn = 4; _sortDir = 1; break;
                case 5: _sortColumn = 2; _sortDir = -1; break;
                case 6: _sortColumn = 2; _sortDir = 1; break;
                case 7: _sortColumn = 3; _sortDir = -1; break;
                case 8: _sortColumn = 3; _sortDir = 1; break;
            }
            UpdateHeader();
        }

        // =============================================================
        // 结果操作
        // =============================================================
        private void OpenSelected(bool tryDownloader)
        {
            if (_list.SelectedItems.Count == 0) return;
            TorrentItem it = _list.SelectedItems[0].Tag as TorrentItem;
            if (it == null) return;
            string link = it.Link;
            if (string.IsNullOrEmpty(link)) return;
            CopyText(link, string.IsNullOrEmpty(it.Magnet) ? "已复制种子下载链接" : "已复制磁力链接");
            if (tryDownloader && !string.IsNullOrEmpty(_cfg.DownloaderPath))
                LaunchDownloader(link);
        }

        private void CopyTitle()
        {
            if (_list.SelectedItems.Count == 0) return;
            TorrentItem it = _list.SelectedItems[0].Tag as TorrentItem;
            if (it != null) CopyText(it.Title, "已复制标题");
        }

        private void CopyText(string text, string msg)
        {
            try { Clipboard.SetDataObject(text, true); }
            catch { try { Clipboard.SetText(text); } catch { } }
            _lblStatus.Text = msg;
            _lblStatus.ForeColor = Color.FromArgb(0, 100, 0);
        }

        private void LaunchDownloader(string magnet)
        {
            try
            {
                Process.Start(_cfg.DownloaderPath, "\"" + magnet + "\"");
                _lblStatus.Text = "已调用下载器";
            }
            catch (Exception ex)
            {
                MessageBox.Show("无法启动下载器:\r\n" + ex.Message, "种子搜索器",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // =============================================================
        // 设置
        // =============================================================
        private void OpenSponsor()
        {
            using (SponsorForm f = new SponsorForm())
            {
                f.ShowDialog(this);
            }
        }

        private void OpenSettings()
        {
            using (SettingsForm f = new SettingsForm(_sources, _cfg))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    ConfigStore.Save(_cfg);
                    SourceRegistry.ApplyConfig(_sources, _cfg);
                    UpdateSourceCombo();
                    UpdateStatusInfo();
                    RebuildHot();
                    UpdateKeywordHistory();
                    SyncSortFromConfig();                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            ConfigStore.Save(_cfg);
            base.OnFormClosing(e);
        }
    }
}
