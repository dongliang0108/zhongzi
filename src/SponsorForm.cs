using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace TorrentSearch
{
    public class SponsorForm : Form
    {
        private PictureBox _picWechat;
        private PictureBox _picAlipay;

        public SponsorForm()
        {
            this.Text = "赞助";
            this.ClientSize = new Size(470, 288);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.Font = new Font("Microsoft YaHei UI", 9f);
            try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            Label lbl1 = new Label();
            lbl1.Text = "软件是免费的，欢迎自愿赞助： 1.微信支付   2.支付宝付款";
            lbl1.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            lbl1.ForeColor = Color.FromArgb(200, 60, 0);
            lbl1.Bounds = new Rectangle(10, 10, 450, 24);
            lbl1.TextAlign = ContentAlignment.MiddleCenter;
            this.Controls.Add(lbl1);

            Label lbl2 = new Label();
            lbl2.Text = "您的支持是我最大的动力。赞助是自愿的，仅表示对本软件的支持，并不会提供额外的功能。";
            lbl2.ForeColor = Color.DimGray;
            lbl2.Bounds = new Rectangle(10, 36, 450, 20);
            lbl2.TextAlign = ContentAlignment.MiddleCenter;
            this.Controls.Add(lbl2);

            _picWechat = MakeQrBox(20, 64);
            _picAlipay = MakeQrBox(250, 64);
            this.Controls.Add(_picWechat);
            this.Controls.Add(_picAlipay);

            _picWechat.Image = LoadOrPlaceholder("wxpay.png", "TorrentSearch.wxpay.png", 1);
            _picAlipay.Image = LoadOrPlaceholder("alipay.png", "TorrentSearch.alipay.png", 2);
        }

        private PictureBox MakeQrBox(int x, int y)
        {
            PictureBox pb = new PictureBox();
            pb.Bounds = new Rectangle(x, y, 200, 200);
            pb.SizeMode = PictureBoxSizeMode.Zoom;
            pb.BorderStyle = BorderStyle.FixedSingle;
            pb.BackColor = Color.White;
            pb.Padding = new Padding(8);
            return pb;
        }

        // 优先读外部文件（exe 目录 / %APPDATA%\TorrentSearch），其次读内嵌资源，都没有则生成占位图案
        private static Image LoadOrPlaceholder(string fileName, string embeddedName, int seed)
        {
            try
            {
                string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
                string[] candidates =
                {
                    Path.Combine(exeDir, fileName),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                 "TorrentSearch", fileName)
                };
                foreach (string p in candidates)
                {
                    if (!File.Exists(p)) continue;
                    byte[] bytes = File.ReadAllBytes(p);
                    using (MemoryStream ms = new MemoryStream(bytes))
                        return NormalizeSquare(Image.FromStream(ms));
                }
            }
            catch { }
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream(embeddedName))
                {
                    if (s != null)
                    {
                        using (MemoryStream ms = new MemoryStream())
                        {
                            s.CopyTo(ms);
                            return NormalizeSquare(Image.FromStream(ms));
                        }
                    }
                }
            }
            catch { }
            return MakePlaceholder(seed);
        }

        // 将任意比例的图片居中贴到白底正方形画布上，保证两张收款码视觉尺寸一致
        private static Image NormalizeSquare(Image src)
        {
            if (src == null) return null;
            if (src.Width == src.Height) return src;
            int side = Math.Max(src.Width, src.Height);
            Bitmap bmp = new Bitmap(side, side);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, (side - src.Width) / 2, (side - src.Height) / 2, src.Width, src.Height);
            }
            return bmp;
        }

        // 伪二维码占位图（仅示意，请替换为真实收款码）
        private static Image MakePlaceholder(int seed)
        {
            int n = 25, mod = 8, margin = 2;
            int size = (n + margin * 2) * mod;
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.None;
                g.Clear(Color.White);
                SolidBrush black = new SolidBrush(Color.FromArgb(230, 20, 20, 20));
                SolidBrush white = new SolidBrush(Color.White);
                Random rng = new Random(seed);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        bool inFinder = (x < 8 && y < 8) || (x >= n - 8 && y < 8) || (x < 8 && y >= n - 8);
                        if (inFinder) continue;
                        if (rng.Next(100) < 42)
                            g.FillRectangle(black, (margin + x) * mod, (margin + y) * mod, mod, mod);
                    }
                DrawFinder(g, black, white, margin * mod, margin * mod, mod);
                DrawFinder(g, black, white, (margin + n - 7) * mod, margin * mod, mod);
                DrawFinder(g, black, white, margin * mod, (margin + n - 7) * mod, mod);
            }
            return bmp;
        }

        private static void DrawFinder(Graphics g, Brush black, Brush white, int px, int py, int mod)
        {
            g.FillRectangle(black, px, py, 7 * mod, 7 * mod);
            g.FillRectangle(white, px + mod, py + mod, 5 * mod, 5 * mod);
            g.FillRectangle(black, px + 2 * mod, py + 2 * mod, 3 * mod, 3 * mod);
        }
    }
}
