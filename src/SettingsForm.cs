using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TorrentSearch
{
    public class SettingsForm : Form
    {
        private readonly List<TorrentSource> _sources;
        private readonly Config _cfg;

        private ListView _lvSources;
        private TextBox _txtUrl;
        private CheckBox _chkRoam, _chkAds, _chkPrecise, _chkSmart, _chkDedup, _chkRegex;
        private TextBox _txtRegex;
        private CheckBox _chkLimit;
        private NumericUpDown _numLimit;
        private CheckBox _chkFilter;
        private NumericUpDown _numFilter;
        private CheckBox _chkSort;
        private ComboBox _cboSort;
        private CheckBox _chkDownloader;
        private TextBox _txtDownloader;
        private Button _btnBrowse;
        private Label _lblTimeout;
        private NumericUpDown _numTimeout;
        private Label _lblProxy;
        private TextBox _txtProxy;
        private Label _lblProxyResult;

        private Font UiFont { get { return new Font("Microsoft YaHei UI", 9f); } }

        public SettingsForm(List<TorrentSource> sources, Config cfg)
        {
            _sources = sources;
            _cfg = cfg;
            BuildUi();
            LoadValues();
        }

        private void BuildUi()
        {
            this.Text = "设置";
            this.ClientSize = new Size(770, 560);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.Font = UiFont;

            // ---------------- 左：资源库 ----------------
            GroupBox gbLeft = new GroupBox();
            gbLeft.Text = "资源库";
            gbLeft.Bounds = new Rectangle(12, 10, 372, 500);

            _lvSources = new ListView();
            _lvSources.View = View.Details;
            _lvSources.CheckBoxes = true;
            _lvSources.FullRowSelect = true;
            _lvSources.GridLines = true;
            _lvSources.HideSelection = false;
            _lvSources.MultiSelect = false;
            _lvSources.Font = UiFont;
            _lvSources.Columns.Add("资源库", 150);
            _lvSources.Columns.Add("启用", 40);
            _lvSources.Bounds = new Rectangle(12, 24, 348, 400);
            _lvSources.ItemChecked += delegate(object s, ItemCheckedEventArgs e)
            {
                // 句柄创建期间可能触发且子项尚未就绪，需做空值保护
                if (e.Item == null || e.Item.SubItems.Count < 2) return;
                e.Item.SubItems[1].Text = e.Item.Checked ? "✔" : "";
            };
            _lvSources.SelectedIndexChanged += delegate { SyncUrlBox(); };

            LinkLabel lnkRefresh = MakeLink("刷新资源库", 12, 434);
            lnkRefresh.Click += delegate { ReloadFromDisk(); };
            LinkLabel lnkInvert = MakeLink("反选", 250, 434);
            lnkInvert.Click += delegate
            {
                foreach (ListViewItem it in _lvSources.Items) it.Checked = !it.Checked;
                RefreshEnabledColumn();
            };
            LinkLabel lnkAll = MakeLink("全选", 300, 434);
            lnkAll.Click += delegate
            {
                foreach (ListViewItem it in _lvSources.Items) it.Checked = true;
                RefreshEnabledColumn();
            };

            Label lblUrl = new Label();
            lblUrl.Text = "选中库搜索地址(可含 {q}，留空用默认)：";
            lblUrl.AutoSize = true;
            lblUrl.Location = new Point(12, 458);
            _txtUrl = new TextBox();
            _txtUrl.Font = UiFont;
            _txtUrl.Bounds = new Rectangle(12, 478, 348, 24);

            gbLeft.Controls.Add(_lvSources);
            gbLeft.Controls.Add(lnkRefresh);
            gbLeft.Controls.Add(lnkInvert);
            gbLeft.Controls.Add(lnkAll);
            gbLeft.Controls.Add(lblUrl);
            gbLeft.Controls.Add(_txtUrl);

            // ---------------- 右：高级设置 ----------------
            GroupBox gbRight = new GroupBox();
            gbRight.Text = "高级设置";
            gbRight.Bounds = new Rectangle(396, 10, 362, 500);

            int x = 16, y = 28, dy = 30;

            _chkRoam = MakeCheck(gbRight, "漫游服务", x, y); y += dy;
            _chkAds = MakeCheck(gbRight, "屏蔽广告", x, y); y += dy;
            _chkPrecise = MakeCheck(gbRight, "精准匹配", x, y); y += dy;
            _chkSmart = MakeCheck(gbRight, "智能搜索(关键词提示)", x, y); y += dy;
            _chkDedup = MakeCheck(gbRight, "磁链去重", x, y); y += dy;

            _chkRegex = MakeCheck(gbRight, "正则匹配", x, y);
            _txtRegex = new TextBox();
            _txtRegex.Font = UiFont;
            _txtRegex.Bounds = new Rectangle(x + 96, y - 2, 240, 24);
            gbRight.Controls.Add(_txtRegex);
            y += dy + 6;

            _chkLimit = MakeCheck(gbRight, "最少加载", x, y);
            _numLimit = MakeNum(gbRight, x + 84, y - 2, 70, 1, 500);
            Label l1 = MakeLabel(gbRight, "条/次", x + 160, y + 2);
            y += dy + 4;

            _chkFilter = MakeCheck(gbRight, "过滤小于", x, y);
            _numFilter = MakeNum(gbRight, x + 84, y - 2, 70, 0, 1000000);
            Label l2 = MakeLabel(gbRight, "MB", x + 160, y + 2);
            y += dy + 4;

            _chkSort = MakeCheck(gbRight, "结果排列", x, y);
            _cboSort = new ComboBox();
            _cboSort.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboSort.Font = UiFont;
            _cboSort.Bounds = new Rectangle(x + 84, y - 2, 150, 24);
            _cboSort.Items.AddRange(new object[] { "大小 ↓", "大小 ↑", "更新时间 ↓", "更新时间 ↑", "标题", "热度 ↓", "热度 ↑", "速度 ↓", "速度 ↑" });
            gbRight.Controls.Add(_cboSort);
            y += dy + 4;

            _chkDownloader = MakeCheck(gbRight, "指定下载器", x, y);
            _txtDownloader = new TextBox();
            _txtDownloader.Font = UiFont;
            _txtDownloader.Bounds = new Rectangle(x + 84, y - 2, 168, 24);
            gbRight.Controls.Add(_txtDownloader);
            _btnBrowse = new Button();
            _btnBrowse.Text = "...";
            _btnBrowse.FlatStyle = FlatStyle.System;
            _btnBrowse.Bounds = new Rectangle(x + 258, y - 2, 32, 24);
            _btnBrowse.Click += delegate { Browse(); };
            gbRight.Controls.Add(_btnBrowse);
            y += dy + 8;

            _lblTimeout = MakeLabel(gbRight, "请求超时(秒)：", x, y + 3);
            _numTimeout = MakeNum(gbRight, x + 110, y, 70, 3, 120);
            y += dy + 4;

            _lblProxy = MakeLabel(gbRight, "HTTP 代理：", x, y + 3);
            _txtProxy = new TextBox();
            _txtProxy.Font = UiFont;
            _txtProxy.Bounds = new Rectangle(x + 110, y, 140, 24);
            gbRight.Controls.Add(_txtProxy);

            Button btnTestProxy = new Button();
            btnTestProxy.Text = "测试代理";
            btnTestProxy.FlatStyle = FlatStyle.System;
            btnTestProxy.Bounds = new Rectangle(x + 258, y - 1, 78, 26);
            btnTestProxy.Click += delegate { TestProxy(); };
            gbRight.Controls.Add(btnTestProxy);
            y += dy;

            _lblProxyResult = MakeLabel(gbRight, "", x + 110, y + 3);
            _lblProxyResult.ForeColor = Color.DimGray;
            gbRight.Controls.Add(_lblProxyResult);
            y += dy + 8;

            Label tip = MakeLabel(gbRight, "提示：部分资源库在境内网络下无法直连，\n可填 HTTP 代理，如 127.0.0.1:10808 或 127.0.0.1:7890，\n填好后点“测试代理”验证，再点“确定”保存。", x, y);
            tip.ForeColor = Color.DimGray;
            gbRight.Controls.Add(tip);

            // ---------------- 底部按钮 ----------------
            Button btnOk = new Button();
            btnOk.Text = "确定";
            btnOk.DialogResult = DialogResult.OK;
            btnOk.Bounds = new Rectangle(566, 518, 88, 30);
            btnOk.FlatStyle = FlatStyle.System;
            btnOk.Click += delegate { Commit(); };

            Button btnCancel = new Button();
            btnCancel.Text = "取消";
            btnCancel.DialogResult = DialogResult.Cancel;
            btnCancel.Bounds = new Rectangle(662, 518, 88, 30);
            btnCancel.FlatStyle = FlatStyle.System;

            this.Controls.Add(gbLeft);
            this.Controls.Add(gbRight);
            this.Controls.Add(btnOk);
            this.Controls.Add(btnCancel);
            this.AcceptButton = btnOk;
            this.CancelButton = btnCancel;
        }

        private CheckBox MakeCheck(Control parent, string text, int x, int y)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.AutoSize = true;
            c.Location = new Point(x, y);
            c.CheckedChanged += delegate { ToggleFields(); };
            parent.Controls.Add(c);
            return c;
        }

        private Label MakeLabel(Control parent, string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Location = new Point(x, y);
            parent.Controls.Add(l);
            return l;
        }

        private NumericUpDown MakeNum(Control parent, int x, int y, int w, int min, int max)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min;
            n.Maximum = max;
            n.Bounds = new Rectangle(x, y, w, 24);
            parent.Controls.Add(n);
            return n;
        }

        private LinkLabel MakeLink(string text, int x, int y)
        {
            LinkLabel l = new LinkLabel();
            l.Text = text;
            l.AutoSize = true;
            l.Location = new Point(x, y);
            l.LinkColor = Color.FromArgb(0, 102, 204);
            return l;
        }

        // =============================================================
        private void LoadValues()
        {
            _lvSources.BeginUpdate();
            _lvSources.Items.Clear();
            foreach (TorrentSource s in _sources)
            {
                ListViewItem it = new ListViewItem(s.Display);
                it.SubItems.Add("");
                it.SubItems.Add(s.Url ?? "");
                it.Checked = s.Enabled;
                it.Tag = s;
                _lvSources.Items.Add(it);
            }
            _lvSources.EndUpdate();
            RefreshEnabledColumn();

            _chkRoam.Checked = _cfg.RoamingService;
            _chkAds.Checked = _cfg.BlockAds;
            _chkPrecise.Checked = _cfg.PreciseMatch;
            _chkSmart.Checked = _cfg.SmartSearch;
            _chkDedup.Checked = _cfg.MagnetDedup;
            _chkRegex.Checked = _cfg.RegexMatch;
            _txtRegex.Text = _cfg.RegexPattern;
            _chkLimit.Checked = _cfg.LimitPerSource;
            _numLimit.Value = Clamp(_cfg.MaxPerSource, 1, 500);
            _chkFilter.Checked = _cfg.FilterSmall;
            _numFilter.Value = Clamp((int)_cfg.FilterSmallMB, 0, 1000000);
            _chkSort.Checked = _cfg.SortResults;
            _cboSort.SelectedIndex = (int)Clamp(_cfg.SortMode, 0, 8);
            _chkDownloader.Checked = !string.IsNullOrEmpty(_cfg.DownloaderPath);
            _txtDownloader.Text = _cfg.DownloaderPath;
            _numTimeout.Value = Clamp(_cfg.TimeoutSec, 3, 120);
            _txtProxy.Text = _cfg.Proxy;

            ToggleFields();
            if (_lvSources.Items.Count > 0) _lvSources.Items[0].Selected = true;
            SyncUrlBox();
        }

        private static decimal Clamp(decimal v, decimal min, decimal max)
        {
            if (v < min) return min; if (v > max) return max; return v;
        }

        private void RefreshEnabledColumn()
        {
            if (_lvSources == null) return;
            foreach (ListViewItem it in _lvSources.Items)
            {
                if (it == null || it.SubItems.Count < 2) continue;
                it.SubItems[1].Text = it.Checked ? "✔" : "";
            }
        }

        private void SyncUrlBox()
        {
            if (_lvSources == null || _txtUrl == null) return;
            if (_lvSources.SelectedItems.Count == 0) { _txtUrl.Text = ""; _txtUrl.Enabled = false; return; }
            ListViewItem it = _lvSources.SelectedItems[0];
            _txtUrl.Enabled = true;
            _txtUrl.Text = it.SubItems.Count > 2 ? it.SubItems[2].Text : "";
        }

        private void ToggleFields()
        {
            _txtRegex.Enabled = _chkRegex.Checked;
            _numLimit.Enabled = _chkLimit.Checked;
            _numFilter.Enabled = _chkFilter.Checked;
            _cboSort.Enabled = _chkSort.Checked;
            _txtDownloader.Enabled = _chkDownloader.Checked;
            _btnBrowse.Enabled = _chkDownloader.Checked;
        }

        private void ReloadFromDisk()
        {
            Config disk = ConfigStore.Load();
            SourceRegistry.ApplyConfig(_sources, disk);
            foreach (ListViewItem it in _lvSources.Items)
            {
                TorrentSource s = it.Tag as TorrentSource;
                if (s == null) continue;
                it.Checked = s.Enabled;
                if (it.SubItems.Count > 2) it.SubItems[2].Text = s.Url ?? "";
            }
            RefreshEnabledColumn();
            SyncUrlBox();
            MessageBox.Show("资源库已刷新。", "设置", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void Browse()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*";
                d.Title = "选择下载器";
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    _txtDownloader.Text = d.FileName;
                    _chkDownloader.Checked = true;
                }
            }
        }

        private void Commit()
        {
            // 写回资源库
            foreach (ListViewItem it in _lvSources.Items)
            {
                TorrentSource s = it.Tag as TorrentSource;
                if (s == null) continue;
                s.Enabled = it.Checked;
                string url = it.SubItems.Count > 2 ? it.SubItems[2].Text : null;
                s.Url = string.IsNullOrEmpty(url) ? null : url;
            }
            SourceRegistry.SyncToConfig(_sources, _cfg);

            // 写回高级设置
            _cfg.RoamingService = _chkRoam.Checked;
            _cfg.BlockAds = _chkAds.Checked;
            _cfg.PreciseMatch = _chkPrecise.Checked;
            _cfg.SmartSearch = _chkSmart.Checked;
            _cfg.MagnetDedup = _chkDedup.Checked;
            _cfg.RegexMatch = _chkRegex.Checked;
            _cfg.RegexPattern = _txtRegex.Text;
            _cfg.LimitPerSource = _chkLimit.Checked;
            _cfg.MaxPerSource = (int)_numLimit.Value;
            _cfg.FilterSmall = _chkFilter.Checked;
            _cfg.FilterSmallMB = (long)_numFilter.Value;
            _cfg.SortResults = _chkSort.Checked;
            _cfg.SortMode = _cboSort.SelectedIndex;
            _cfg.DownloaderPath = _chkDownloader.Checked ? _txtDownloader.Text : "";
            _cfg.TimeoutSec = (int)_numTimeout.Value;
            _cfg.Proxy = _txtProxy.Text.Trim();
        }

        // 测试代理连通性：先试走代理访问测试地址，成功显示耗时，失败显示原因
        private void TestProxy()
        {
            string spec = _txtProxy.Text.Trim();
            _lblProxyResult.ForeColor = Color.DimGray;
            _lblProxyResult.Text = "测试中，请稍候…";
            _lblProxyResult.Refresh();

            System.Net.IWebProxy proxy = Http.BuildProxy(spec);
            string[] testUrls;
            if (string.IsNullOrEmpty(spec))
            {
                _lblProxyResult.ForeColor = Color.Firebrick;
                _lblProxyResult.Text = "请先填写代理地址，如 127.0.0.1:10808";
                return;
            }
            // generate_204 轻量快速；apibay 是实际搜索会用到的资源站，一并验证
            testUrls = new[]
            {
                "https://www.google.com/generate_204",
                "https://apibay.org/q.php?q=test&cat=0"
            };

            System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();
            foreach (string url in testUrls)
            {
                try
                {
                    sw.Reset(); sw.Start();
                    string body = Http.Get(url, 10000, proxy, null);
                    sw.Stop();
                    _lblProxyResult.ForeColor = Color.FromArgb(0, 128, 0);
                    _lblProxyResult.Text = "√ 代理可用  " + (sw.ElapsedMilliseconds) + "ms  (" + HostOf(url) + ")";
                    return;
                }
                catch (Exception ex)
                {
                    string msg = ex.Message;
                    if (msg != null && msg.Length > 60) msg = msg.Substring(0, 60);
                    _lblProxyResult.ForeColor = Color.Firebrick;
                    _lblProxyResult.Text = "× " + HostOf(url) + " 失败：" + msg;
                }
            }
            _lblProxyResult.Text = _lblProxyResult.Text + "   （代理不通或站点被拦）";
        }

        private static string HostOf(string url)
        {
            try { return new Uri(url).Host; } catch { return url; }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // 允许通过右上角关闭=取消
            base.OnFormClosing(e);
        }
    }
}
