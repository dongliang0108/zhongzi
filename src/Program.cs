using System;
using System.Windows.Forms;

namespace TorrentSearch
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try
            {
                // 关键：.NET 4.x 默认只用 TLS 1.0，会导致多数站点的 HTTPS 连接直接失败
                // Tls12=3072, Tls11=768, Tls=192 —— 一并开启，避免“SSL/TLS 安全通道”错误
                try
                {
                    System.Net.ServicePointManager.SecurityProtocol =
                        (System.Net.SecurityProtocolType)(3072 | 768 | 192);
                }
                catch { }

                // 资源库较多，提升线程池最小线程数，保证多源并发搜索（否则会被限流串行化）
                int min, io;
                System.Threading.ThreadPool.GetMinThreads(out min, out io);
                if (min < 64) System.Threading.ThreadPool.SetMinThreads(64, io);

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                MessageBox.Show("程序发生错误:\r\n" + ex.Message, "种子搜索器",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
