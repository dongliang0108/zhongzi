using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Xml;
using System.Xml.Serialization;

namespace TorrentSearch
{
    // ------------------------------------------------------------------
    // 数据模型
    // ------------------------------------------------------------------
    public class TorrentItem
    {
        public string Title { get; set; }
        public long SizeBytes { get; set; }
        public DateTime Added { get; set; }
        public string Magnet { get; set; }
        public string TorrentUrl { get; set; }   // 无磁力时的 .torrent 直链（如蜜柑/动漫站 RSS）
        public string Link { get { return !string.IsNullOrEmpty(Magnet) ? Magnet : TorrentUrl; } }
        public string Source { get; set; }
        public int Seeders { get; set; }
        public int Leechers { get; set; }
        public string InfoHash { get; set; }

        public string SizeText { get { return Format.Bytes(SizeBytes); } }
        public string AddedText
        {
            get { return Added == DateTime.MinValue ? "" : Added.ToString("yyyy-MM-dd HH:mm"); }
        }
        public string HeatText
        {
            get { return (Seeders <= 0 && Leechers <= 0) ? "" : Seeders + "/" + Leechers; }
        }
        // 依据做种/下载数预估的下载速度等级（无法预知真实速率，仅作参考）
        public string SpeedText
        {
            get
            {
                if (Seeders <= 0 && Leechers <= 0) return "";
                if (Seeders >= 100) return "极快";
                if (Seeders >= 20) return "很快";
                if (Seeders >= 5) return "快";
                if (Seeders >= 1) return "一般";
                return "慢";
            }
        }
    }

    // ------------------------------------------------------------------
    // 单位换算 / 大小解析
    // ------------------------------------------------------------------
    public static class Format
    {
        private static readonly string[] Units = { "B", "KB", "MB", "GB", "TB", "PB" };

        public static string Bytes(long bytes)
        {
            if (bytes <= 0) return "0 B";
            double v = bytes;
            int i = 0;
            while (v >= 1024 && i < Units.Length - 1) { v /= 1024; i++; }
            return v.ToString(v >= 100 ? "0" : v >= 10 ? "0.0" : "0.00", CultureInfo.InvariantCulture) + " " + Units[i];
        }

        public static long ParseSize(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            Match m = Regex.Match(text, @"([0-9]+(?:\.[0-9]+)?)\s*([KMGTPE]?i?B|[KMGTPE]?b)?", RegexOptions.IgnoreCase);
            if (!m.Success) return 0;
            double num;
            if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out num)) return 0;
            string u = m.Groups[2].Value.ToUpperInvariant();
            double mul = 1;
            if (u.StartsWith("K")) mul = 1024d;
            else if (u.StartsWith("M")) mul = 1024d * 1024;
            else if (u.StartsWith("G")) mul = 1024d * 1024 * 1024;
            else if (u.StartsWith("T")) mul = 1024d * 1024 * 1024 * 1024;
            else if (u.StartsWith("P")) mul = 1024d * 1024 * 1024 * 1024 * 1024;
            return (long)(num * mul);
        }

        public static DateTime FromUnix(long seconds)
        {
            if (seconds <= 0) return DateTime.MinValue;
            try { return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(seconds).ToLocalTime(); }
            catch { return DateTime.MinValue; }
        }

        public static DateTime ParseDate(string s)
        {
            if (string.IsNullOrEmpty(s)) return DateTime.MinValue;
            DateTime d;
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
            if (DateTime.TryParse(s, out d)) return d;
            return DateTime.MinValue;
        }
    }

    // ------------------------------------------------------------------
    // HTTP 工具
    // ------------------------------------------------------------------
    public static class Http
    {
        public static string Get(string url, int timeoutMs, IWebProxy proxy, string referer)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36";
            req.Accept = "*/*";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.AllowAutoRedirect = true;
            if (!string.IsNullOrEmpty(referer)) req.Referer = referer;
            if (proxy != null) req.Proxy = proxy;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                return sr.ReadToEnd();
        }

        public static IWebProxy BuildProxy(string spec)
        {
            if (string.IsNullOrWhiteSpace(spec)) return null;
            try
            {
                string s = spec.Trim();
                if (s.IndexOf("://") < 0) s = "http://" + s;
                Uri u = new Uri(s);
                return new WebProxy(u);
            }
            catch { return null; }
        }
    }

    // ------------------------------------------------------------------
    // JSON 帮助 (基于 JavaScriptSerializer，避免第三方依赖)
    // ------------------------------------------------------------------
    public static class Json
    {
        private static readonly JavaScriptSerializer Ser = Create();

        private static JavaScriptSerializer Create()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            s.RecursionLimit = 100;
            return s;
        }

        public static object Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            return Ser.DeserializeObject(json);
        }

        public static string Str(Dictionary<string, object> d, string key)
        {
            object o;
            if (d != null && d.TryGetValue(key, out o) && o != null) return Convert.ToString(o, CultureInfo.InvariantCulture);
            return null;
        }

        public static long Long(Dictionary<string, object> d, string key)
        {
            string s = Str(d, key);
            long v;
            if (!string.IsNullOrEmpty(s) && long.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out v)) return v;
            return 0;
        }
    }

    // ------------------------------------------------------------------
    // 查询上下文
    // ------------------------------------------------------------------
    public class SearchContext
    {
        public int TimeoutMs = 10000;
        public IWebProxy Proxy;
        public Config Settings;
    }

    // ------------------------------------------------------------------
    // 结果过滤 / 去重 / 排序
    // ------------------------------------------------------------------
    public static class QueryFilter
    {
        private static readonly string[] AdWords =
        {
            "澳门", "彩票", "博彩", "加群", "广告", "开户", "赌场", "百家乐", "太阳城", "菠菜",
            "优惠", "免费领取", "高清无码", "扫码", "ww.", "www.", "http//", "妹子"
        };

        public static bool IsAd(string title, Config cfg)
        {
            if (!cfg.BlockAds || string.IsNullOrEmpty(title)) return false;
            string t = title.ToLowerInvariant();
            foreach (string w in AdWords)
                if (t.Contains(w.ToLowerInvariant())) return true;
            return false;
        }

        public static bool Matches(string title, string keyword, Config cfg)
        {
            if (string.IsNullOrEmpty(title)) return false;
            if (string.IsNullOrEmpty(keyword)) return true;
            if (cfg.RegexMatch && !string.IsNullOrEmpty(cfg.RegexPattern))
            {
                try { return Regex.IsMatch(title, cfg.RegexPattern, RegexOptions.IgnoreCase); }
                catch { return true; }
            }

            string t = title.ToLowerInvariant();
            string kw = keyword.Trim().ToLowerInvariant();
            if (kw.Length == 0) return true;

            // 标题必须命中关键词，否则一律丢弃（避免资源库返回其“最新/热门”等无关结果）
            string[] tokens = keyword.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);

            // 精准匹配：关键词的每个分词都必须出现
            if (cfg.PreciseMatch)
            {
                foreach (string tok in tokens)
                    if (t.IndexOf(tok.ToLowerInvariant(), StringComparison.Ordinal) < 0) return false;
                return true;
            }

            // 默认：整体匹配，或多个分词全部命中
            if (t.IndexOf(kw, StringComparison.Ordinal) >= 0) return true;
            if (tokens.Length > 1)
            {
                foreach (string tok in tokens)
                    if (t.IndexOf(tok.ToLowerInvariant(), StringComparison.Ordinal) < 0) return false;
                return true;
            }
            return false;
        }

        public static void Sort(List<TorrentItem> list, Config cfg)
        {
            if (!cfg.SortResults) return;
            Comparison<TorrentItem> cmp;
            switch (cfg.SortMode)
            {
                case 1: cmp = delegate(TorrentItem a, TorrentItem b) { return a.SizeBytes.CompareTo(b.SizeBytes); }; break;
                case 2: cmp = delegate(TorrentItem a, TorrentItem b) { return b.Added.CompareTo(a.Added); }; break;
                case 3: cmp = delegate(TorrentItem a, TorrentItem b) { return a.Added.CompareTo(b.Added); }; break;
                case 4: cmp = delegate(TorrentItem a, TorrentItem b) { return string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase); }; break;
                case 5: cmp = delegate(TorrentItem a, TorrentItem b) { return b.Seeders.CompareTo(a.Seeders); }; break;
                case 6: cmp = delegate(TorrentItem a, TorrentItem b) { return a.Seeders.CompareTo(b.Seeders); }; break;
                case 7: cmp = delegate(TorrentItem a, TorrentItem b) { int r = b.Seeders.CompareTo(a.Seeders); if (r == 0) r = a.Leechers.CompareTo(b.Leechers); return r; }; break;
                case 8: cmp = delegate(TorrentItem a, TorrentItem b) { int r = a.Seeders.CompareTo(b.Seeders); if (r == 0) r = b.Leechers.CompareTo(a.Leechers); return r; }; break;
                default: cmp = delegate(TorrentItem a, TorrentItem b) { return b.SizeBytes.CompareTo(a.SizeBytes); }; break;
            }
            list.Sort(cmp);
        }
    }

    // ------------------------------------------------------------------
    // 配置持久化
    // ------------------------------------------------------------------
    [XmlType("source")]
    public class SourceState
    {
        [XmlAttribute("name")] public string Name;
        [XmlAttribute("enabled")] public bool Enabled = true;
        [XmlAttribute("url")] public string Url;

        public SourceState() { }
        public SourceState(string name, bool enabled, string url) { Name = name; Enabled = enabled; Url = url; }
    }

    [XmlRoot("config")]
    public class Config
    {
        public bool RoamingService = false;
        public bool BlockAds = true;
        public bool PreciseMatch = false;
        public bool SmartSearch = true;
        public bool MagnetDedup = true;
        public bool RegexMatch = false;
        public string RegexPattern = "";

        public bool LimitPerSource = false;
        public int MaxPerSource = 20;

        public bool FilterSmall = false;
        public long FilterSmallMB = 0;

        public bool SortResults = true;
        public int SortMode = 0;     // 0=大小↓ 1=大小↑ 2=时间↓ 3=时间↑ 4=名称 5=热度↓ 6=热度↑ 7=速度↓ 8=速度↑

        public string DownloaderPath = "";
        public string Proxy = "";
        public int TimeoutSec = 15;

        [XmlArray("sources"), XmlArrayItem("source")]
        public List<SourceState> Sources = new List<SourceState>();

        [XmlArray("history"), XmlArrayItem("kw")]
        public List<string> History = new List<string>();

        [XmlArray("hot"), XmlArrayItem("kw")]
        public List<string> HotKeywords = new List<string>();

        public static Config Default()
        {
            Config c = new Config();
            c.HotKeywords = new List<string>(new[]
            {
                "电影", "美剧", "动漫", "纪录片", "4K", "1080P", "周杰伦", "Ubuntu",
                "命运石之门", "老友记", "权力的游戏", "软件"
            });
            return c;
        }
    }

    public static class ConfigStore
    {
        private static string Dir
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TorrentSearch");
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                return d;
            }
        }

        public static string FilePath { get { return Path.Combine(Dir, "config.xml"); } }

        public static Config Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    using (FileStream fs = File.OpenRead(FilePath))
                    {
                        XmlSerializer xs = new XmlSerializer(typeof(Config));
                        Config c = (Config)xs.Deserialize(fs);
                        if (c != null) return c;
                    }
                }
            }
            catch { }
            return Config.Default();
        }

        public static void Save(Config c)
        {
            try
            {
                XmlSerializer xs = new XmlSerializer(typeof(Config));
                using (FileStream fs = File.Create(FilePath))
                    xs.Serialize(fs, c);
            }
            catch { }
        }
    }
}
