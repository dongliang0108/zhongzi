using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;

namespace TorrentSearch
{
    // ------------------------------------------------------------------
    // 资源库基类
    // ------------------------------------------------------------------
    public abstract class TorrentSource
    {
        public string Name;          // 唯一标识(短)
        public string Display;       // 显示名
        public bool Enabled = true;
        public string Url;           // 可配置的地址模板(可含 {q})
        public string Referer;       // 部分站点需要

        // 公共 tracker，附加到磁力链接后能更快找到节点
        private const string Trackers =
            "&tr=udp%3A%2F%2Ftracker.opentrackr.org%3A1337%2Fannounce" +
            "&tr=udp%3A%2F%2Fopen.tracker.cl%3A1337%2Fannounce" +
            "&tr=udp%3A%2F%2F9.rarbg.com%3A2810%2Fannounce" +
            "&tr=udp%3A%2F%2Ftracker.openbittorrent.com%3A6969%2Fannounce" +
            "&tr=udp%3A%2F%2Fexodus.desync.com%3A6969%2Fannounce" +
            "&tr=udp%3A%2F%2Ftracker.torrent.eu.org%3A451%2Fannounce";

        public abstract List<TorrentItem> Search(string keyword, int max, SearchContext ctx);

        protected string BuildUrl(string keyword)
        {
            string u = Url ?? "";
            if (u.IndexOf("{q}", StringComparison.Ordinal) >= 0)
                return u.Replace("{q}", Uri.EscapeDataString(keyword));
            return u;
        }

        protected static string Magnet(string hash, string name)
        {
            if (string.IsNullOrEmpty(hash)) return null;
            string m = "magnet:?xt=urn:btih:" + hash;
            if (!string.IsNullOrEmpty(name)) m += "&dn=" + Uri.EscapeDataString(name);
            return m + Trackers;
        }

        protected static string ExtractHash(string magnet)
        {
            if (string.IsNullOrEmpty(magnet)) return null;
            Match m = Regex.Match(magnet, "btih:([a-zA-Z0-9]+)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
        }

        protected static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            s = Regex.Replace(s, "<[^>]+>", "");
            s = System.Net.WebUtility.HtmlDecode(s);
            return s.Trim();
        }

        protected static string TitleFromDn(string magnet)
        {
            Match dn = Regex.Match(magnet, "[?&]dn=([^&]+)");
            if (dn.Success) return Uri.UnescapeDataString(dn.Groups[1].Value.Replace("+", " "));
            return null;
        }
    }

    // ==================================================================
    // 一、apibay 协议 (The Pirate Bay 镜像的 JSON 接口)
    // ==================================================================
    public class ApiBaySource : TorrentSource
    {
        public ApiBaySource()
        {
            Name = "ApiBay";
            Display = "ApiBay (TPB)";
            Url = "https://apibay.org/q.php?q={q}&cat=0";
        }

        public override List<TorrentItem> Search(string keyword, int max, SearchContext ctx)
        {
            List<TorrentItem> list = new List<TorrentItem>();
            string json = Http.Get(BuildUrl(keyword), ctx.TimeoutMs, ctx.Proxy, Referer);
            object[] arr = Json.Parse(json) as object[];
            if (arr == null) return list;
            foreach (object o in arr)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null) continue;
                string ih = Json.Str(d, "info_hash");
                string id = Json.Str(d, "id");
                if (string.IsNullOrEmpty(ih) || id == "0" || ih == "0000000000000000000000000000000000000000") continue;
                string nm = Json.Str(d, "name");
                TorrentItem it = new TorrentItem();
                it.Title = nm;
                it.InfoHash = ih.ToUpperInvariant();
                it.SizeBytes = Json.Long(d, "size");
                it.Seeders = (int)Json.Long(d, "seeders");
                it.Leechers = (int)Json.Long(d, "leechers");
                it.Added = Format.FromUnix(Json.Long(d, "added"));
                it.Source = Name;
                it.Magnet = Magnet(ih, nm);
                list.Add(it);
                if (max > 0 && list.Count >= max) break;
            }
            return list;
        }
    }

    // ==================================================================
    // 二、通用 JSON 资源库 (bitsearch / solidtorrents / acg.rip / TGX ...)
    // ==================================================================
    public class JsonTorrentSource : TorrentSource
    {
        public JsonTorrentSource(string name, string display, string url, bool enabled)
        {
            Name = name; Display = display; Url = url; Enabled = enabled;
        }

        public override List<TorrentItem> Search(string keyword, int max, SearchContext ctx)
        {
            List<TorrentItem> list = new List<TorrentItem>();
            string json = Http.Get(BuildUrl(keyword), ctx.TimeoutMs, ctx.Proxy, Referer);
            object root = Json.Parse(json);
            object[] arr = ExtractArray(root);
            if (arr == null) return list;
            foreach (object o in arr)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null) continue;
                string title = First(d, "title", "name");
                string magnet = First(d, "magnet", "magnetUrl", "link");
                string hash = First(d, "infohash", "info_hash", "hash");
                if (string.IsNullOrEmpty(magnet) && !string.IsNullOrEmpty(hash)) magnet = Magnet(hash, title);
                if (string.IsNullOrEmpty(magnet)) continue;
                TorrentItem it = new TorrentItem();
                it.Title = title;
                it.Magnet = magnet;
                it.InfoHash = ExtractHash(magnet);
                it.SizeBytes = SizeOf(d);
                it.Seeders = (int)Num(d, "seeders", "seeds");
                it.Leechers = (int)Num(d, "leechers", "leeches");
                it.Added = DateOf(d);
                it.Source = Name;
                list.Add(it);
                if (max > 0 && list.Count >= max) break;
            }
            return list;
        }

        private static object[] ExtractArray(object root)
        {
            object[] arr = root as object[];
            if (arr != null) return arr;
            Dictionary<string, object> d = root as Dictionary<string, object>;
            if (d == null) return null;
            foreach (string key in new[] { "results", "data", "torrents", "items", "list" })
            {
                object v;
                if (d.TryGetValue(key, out v))
                {
                    object[] a = v as object[];
                    if (a != null) return a;
                }
            }
            return null;
        }

        private static string First(Dictionary<string, object> d, params string[] keys)
        {
            foreach (string k in keys)
            {
                string v = Json.Str(d, k);
                if (!string.IsNullOrEmpty(v)) return v;
            }
            return null;
        }

        private static long Num(Dictionary<string, object> d, params string[] keys)
        {
            foreach (string k in keys)
            {
                string v = Json.Str(d, k);
                long n;
                if (!string.IsNullOrEmpty(v) && long.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out n)) return n;
            }
            return 0;
        }

        private static long SizeOf(Dictionary<string, object> d)
        {
            long n = Num(d, "size", "length", "bytes");
            if (n > 0) return n;
            string s = First(d, "sizeText", "sizePretty");
            return Format.ParseSize(s);
        }

        private static DateTime DateOf(Dictionary<string, object> d)
        {
            string s = First(d, "pubDate", "date", "added", "time", "published");
            if (string.IsNullOrEmpty(s)) return DateTime.MinValue;
            long n;
            if (long.TryParse(s, out n) && n > 1000000000) return Format.FromUnix(n);
            return Format.ParseDate(s);
        }
    }

    // ==================================================================
    // 三、RSS 资源库 (含 nyaa 命名空间)
    // ==================================================================
    public class NyaaRssSource : TorrentSource
    {
        public NyaaRssSource(string name, string display, string url)
        {
            Name = name; Display = display; Url = url;
        }

        public override List<TorrentItem> Search(string keyword, int max, SearchContext ctx)
        {
            List<TorrentItem> list = new List<TorrentItem>();
            string xml = Http.Get(BuildUrl(keyword), ctx.TimeoutMs, ctx.Proxy, Referer);
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(xml);
            XmlNodeList items = doc.SelectNodes("//*[local-name()='item']");
            if (items == null) return list;
            foreach (XmlNode n in items)
            {
                List<TorrentItem> one = RssItem.Parse(n, Name, max);
                foreach (TorrentItem it in one)
                {
                    list.Add(it);
                    if (max > 0 && list.Count >= max) break;
                }
                if (max > 0 && list.Count >= max) break;
            }
            return list;
        }
    }

    // RSS: 磁力在 enclosure/link，大小有时缺省
    internal static class RssItem
    {
        public static List<TorrentItem> Parse(XmlNode n, string source, int max)
        {
            List<TorrentItem> list = new List<TorrentItem>();
            string title = Txt(n, "title");
            string hash = Txt(n, "infoHash");
            string enclosure = Attr(n, "enclosure", "url");
            string link = Txt(n, "link");

            // 磁力优先；否则回退到 .torrent 直链（蜜柑等 RSS 只给种子文件，没有磁力）
            string magnet = null, torrentUrl = null;
            if (!string.IsNullOrEmpty(enclosure))
            {
                if (enclosure.StartsWith("magnet:")) magnet = enclosure;
                else if (enclosure.StartsWith("http")) torrentUrl = enclosure;
            }
            if (magnet == null && !string.IsNullOrEmpty(link))
            {
                if (link.StartsWith("magnet:")) magnet = link;
                else if (torrentUrl == null && link.StartsWith("http") && link.EndsWith(".torrent")) torrentUrl = link;
            }
            if (string.IsNullOrEmpty(magnet) && string.IsNullOrEmpty(hash) && string.IsNullOrEmpty(torrentUrl)) return list;

            TorrentItem it = new TorrentItem();
            it.Title = System.Net.WebUtility.HtmlDecode(title ?? "");
            if (string.IsNullOrEmpty(hash) && magnet != null) hash = ExtractHashStatic(magnet);
            it.InfoHash = hash == null ? null : hash.ToUpperInvariant();
            it.TorrentUrl = torrentUrl;
            if (magnet != null) it.Magnet = AppendTrackers(magnet);
            else if (!string.IsNullOrEmpty(hash)) it.Magnet = MagnetStatic(hash, it.Title);
            if (it.Magnet == null && it.TorrentUrl == null) return list;
            it.SizeBytes = Format.ParseSize(Txt(n, "size"));
            it.Seeders = (int)LongVal(Txt(n, "seeders"));
            it.Added = Format.ParseDate(Txt(n, "pubDate"));
            it.Source = source;
            list.Add(it);
            return list;
        }

        private static string Txt(XmlNode n, string name)
        {
            XmlNode c = n.SelectSingleNode("*[local-name()='" + name + "']");
            return c == null ? null : c.InnerText;
        }
        private static string Attr(XmlNode n, string elem, string att)
        {
            XmlNode c = n.SelectSingleNode("*[local-name()='" + elem + "']");
            if (c == null || c.Attributes == null || c.Attributes[att] == null) return null;
            return c.Attributes[att].Value;
        }
        private static long LongVal(string s) { long v; return s != null && long.TryParse(s, out v) ? v : 0; }
        private static string ExtractHashStatic(string m)
        {
            if (string.IsNullOrEmpty(m)) return null;
            Match x = Regex.Match(m, "btih:([a-zA-Z0-9]+)", RegexOptions.IgnoreCase);
            return x.Success ? x.Groups[1].Value : null;
        }
        private static string MagnetStatic(string hash, string name)
        {
            if (string.IsNullOrEmpty(hash)) return null;
            return "magnet:?xt=urn:btih:" + hash + "&dn=" + Uri.EscapeDataString(name ?? "") + TrackersStatic;
        }
        private static string AppendTrackers(string magnet)
        {
            if (magnet.IndexOf("&tr=", StringComparison.OrdinalIgnoreCase) >= 0) return magnet;
            return magnet + TrackersStatic;
        }
        private const string TrackersStatic =
            "&tr=udp%3A%2F%2Ftracker.opentrackr.org%3A1337%2Fannounce" +
            "&tr=udp%3A%2F%2Fopen.tracker.cl%3A1337%2Fannounce" +
            "&tr=udp%3A%2F%2F9.rarbg.com%3A2810%2Fannounce" +
            "&tr=udp%3A%2F%2Ftracker.openbittorrent.com%3A6969%2Fannounce" +
            "&tr=udp%3A%2F%2Fexodus.desync.com%3A6969%2Fannounce" +
            "&tr=udp%3A%2F%2Ftracker.torrent.eu.org%3A451%2Fannounce";
    }

    // ==================================================================
    // 四、通用 HTML 磁力抓取 (很多磁力站没有 API，直接抓页面里的 magnet)
    // ==================================================================
    public class HtmlMagnetSource : TorrentSource
    {
        public HtmlMagnetSource(string name, string display, string url, string referer, bool enabled)
        {
            Name = name; Display = display; Url = url; Referer = referer; Enabled = enabled;
        }

        public override List<TorrentItem> Search(string keyword, int max, SearchContext ctx)
        {
            if (string.IsNullOrEmpty(Url)) throw new Exception("未配置搜索地址(需包含 {q})");
            List<TorrentItem> list = new List<TorrentItem>();
            string html = Http.Get(BuildUrl(keyword), ctx.TimeoutMs, ctx.Proxy, Referer);
            MatchCollection ms = Regex.Matches(html, "magnet:\\?xt=urn:btih:[a-zA-Z0-9]+[^\"'\\s<>\\\\]*", RegexOptions.IgnoreCase);
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in ms)
            {
                string magnet = System.Net.WebUtility.HtmlDecode(m.Value);
                string hash = ExtractHash(magnet);
                if (string.IsNullOrEmpty(hash) || !seen.Add(hash)) continue;
                TorrentItem it = new TorrentItem();
                it.Magnet = magnet.IndexOf("&tr=", StringComparison.OrdinalIgnoreCase) >= 0 ? magnet : magnet + TrackersPublic;
                it.InfoHash = hash;
                it.Source = Name;
                it.Title = NearestText(html, m.Index) ?? TitleFromDn(magnet) ?? hash;
                list.Add(it);
                if (max > 0 && list.Count >= max) break;
            }
            return list;
        }

        // 取磁力链接附近的链接文字作为标题
        private static string NearestText(string html, int idx)
        {
            int s = Math.Max(0, idx - 300);
            string win = html.Substring(s, Math.Min(700, html.Length - s));
            MatchCollection texts = Regex.Matches(win, ">([^<>]{3,150})<");
            string best = null;
            foreach (Match t in texts)
            {
                string cand = System.Net.WebUtility.HtmlDecode(t.Groups[1].Value).Trim();
                if (cand.Length < 3) continue;
                if (Regex.IsMatch(cand, "^(磁力|复制|下载|详情|点击|magnet|Magnet|下載)")) continue;
                if (best == null || cand.Length > best.Length) best = cand;
            }
            return best;
        }

        private const string TrackersPublic =
            "&tr=udp%3A%2F%2Ftracker.opentrackr.org%3A1337%2Fannounce" +
            "&tr=udp%3A%2F%2Fopen.tracker.cl%3A1337%2Fannounce" +
            "&tr=udp%3A%2F%2F9.rarbg.com%3A2810%2Fannounce" +
            "&tr=udp%3A%2F%2Ftracker.openbittorrent.com%3A6969%2Fannounce";
    }

    // ==================================================================
    // 资源库注册表 —— 内置 26 个资源库
    // ==================================================================
    public static class SourceRegistry
    {
        public static List<TorrentSource> CreateAll()
        {
            List<TorrentSource> l = new List<TorrentSource>();

            // 1) 海盗湾 (The Pirate Bay)
            l.Add(new ApiBaySource());

            // 2) 公开 JSON 接口
            l.Add(new JsonTorrentSource("Bitsearch", "Bitsearch", "https://bitsearch.to/api/search?q={q}", true));
            l.Add(new JsonTorrentSource("Solid", "SolidTorrents", "https://solidtorrents.to/api/v1/search?q={q}", true));
            l.Add(new JsonTorrentSource("TGX", "TorrentGalaxy", "https://torrentgalaxy.to/apibay/q.php?q={q}", true));
            l.Add(new JsonTorrentSource("AcgRip", "ACG.RIP", "https://acg.rip/.json?term={q}", true));

            // 3) RSS 订阅
            l.Add(new NyaaRssSource("Nyaa", "Nyaa (动漫)", "https://nyaa.si/?page=rss&q={q}&c=0_0&f=0"));
            l.Add(new NyaaRssSource("Sukebei", "Sukebei", "https://sukebei.nyaa.si/?page=rss&q={q}&c=0_0&f=0"));
            l.Add(new NyaaRssSource("DMHY", "动漫花园 (DMHY)", "https://share.dmhy.org/topics/rss/rss.xml?keyword={q}"));
            l.Add(new NyaaRssSource("Mikan", "蜜柑计划 (Mikan)", "https://mikanani.me/RSS/Search?searchstr={q}"));
            l.Add(new NyaaRssSource("Mikanime", "蜜柑镜像 (Mikanime)", "https://mikanime.tv/RSS/Search?searchstr={q}"));

            // 4) 中文磁力站
            l.Add(new HtmlMagnetSource("BTSOU", "BT搜 (BTSOU)", "https://www.btsou.cc/", "https://www.btsou.cc/", true));
            l.Add(new HtmlMagnetSource("BTFOX", "磁力狐 (BTFOX)", "https://www.btfox.pics/?word={q}", "https://www.btfox.pics/", true));
            l.Add(new HtmlMagnetSource("U9A9", "U9A9", "https://u9a9.com/", "https://u9a9.com/", false));
            l.Add(new HtmlMagnetSource("U3C3", "U3C3", "https://u3c3.com/", "https://u3c3.com/", false));
            l.Add(new HtmlMagnetSource("CLM", "磁力猫 (CLM)", "http://www.cilimao.me/", "http://www.cilimao.me/", false));
            l.Add(new HtmlMagnetSource("CLG", "磁力狗 (CLG)", "http://ciligou.app/", "http://ciligou.app/", false));
            l.Add(new HtmlMagnetSource("CLB", "磁力巴巴 (CLB)", "http://www.cilibaba.com/", "http://www.cilibaba.com/", false));
            l.Add(new HtmlMagnetSource("CLSQL", "磁力社区 (CLSQL)", "https://www.cilisql.com/", "https://www.cilisql.com/", false));
            l.Add(new HtmlMagnetSource("CLTT", "磁力天堂 (CLTT)", "https://clttone.top/", "https://clttone.top/", false));
            l.Add(new HtmlMagnetSource("CLYUN", "磁力云搜 (CLYUN)", "https://ciliyunso.com/", "https://ciliyunso.com/", false));
            l.Add(new HtmlMagnetSource("KEYU", "科鱼社 (KEYU)", "https://keyushe.com/", "https://keyushe.com/", false));
            l.Add(new HtmlMagnetSource("BTBTT", "BT之家 (btbtt)", "https://www.btbtt12.com/forum-1-1.html", "https://www.btbtt12.com/", true));
            l.Add(new HtmlMagnetSource("BTBA", "BT吧 (btbtla)", "https://www.btbtla.com/", "https://www.btbtla.com/", true));

            // 5) 国际磁力站 (HTML 抓取)
            l.Add(new HtmlMagnetSource("BT4G", "BT4G", "https://bt4g.org/search/{q}", null, true));
            l.Add(new HtmlMagnetSource("BTDig", "BTDig", "https://btdig.com/search?q={q}", null, true));
            l.Add(new HtmlMagnetSource("BTSOW", "BTSOW", "https://btsow.com/search/{q}", "https://btsow.com/", true));
            l.Add(new HtmlMagnetSource("BTSOUW", "BTSOUW", "https://btsow.pics/search/{q}", "https://btsow.pics/", true));
            l.Add(new HtmlMagnetSource("1337x", "1337X", "https://1337x.to/search/{q}/1/", "https://1337x.to/", true));
            l.Add(new HtmlMagnetSource("TorrentProject", "TorrentProject", "https://torrentproject2.com/?t={q}", "https://torrentproject2.com/", true));
            l.Add(new HtmlMagnetSource("Zooqle", "Zooqle", "https://zooqle.com/search?q={q}", "https://zooqle.com/", true));
            l.Add(new HtmlMagnetSource("BTDB", "BTDB", "https://btdb.eu/search/{q}/", "https://btdb.eu/", true));
            l.Add(new HtmlMagnetSource("MagnetDL", "MagnetDL", "https://www.magnetdl.com/search?q={q}", "https://www.magnetdl.com/", true));
            l.Add(new HtmlMagnetSource("IDope", "IDope", "https://idope.se/search/{q}/", "https://idope.se/", true));
            l.Add(new HtmlMagnetSource("TorrentFunk", "TorrentFunk", "https://www.torrentfunk.com/all/torrents/{q}.html", "https://www.torrentfunk.com/", true));
            l.Add(new HtmlMagnetSource("YourBT", "YourBittorrent", "https://yourbittorrent.com/?q={q}", "https://yourbittorrent.com/", true));
            l.Add(new HtmlMagnetSource("Lime", "LimeTorrents", "https://www.limetorrents.lol/search/all/{q}/", "https://www.limetorrents.lol/", true));
            l.Add(new HtmlMagnetSource("Torlock", "Torlock", "https://www.torlock.com/all/torrents/{q}.html", "https://www.torlock.com/", true));
            l.Add(new HtmlMagnetSource("TDl", "TorrentDownloads", "https://www.torrentdownloads.pro/search/?search={q}", "https://www.torrentdownloads.pro/", true));
            l.Add(new HtmlMagnetSource("GloDLS", "GloDLS", "https://glodls.to/search_results.php?search={q}", "https://glodls.to/", true));
            l.Add(new HtmlMagnetSource("Torrentz2", "Torrentz2", "https://torrentz2.nz/search?q={q}", "https://torrentz2.nz/", true));
            l.Add(new HtmlMagnetSource("ExtTo", "Ext.to", "https://ext.to/search/?q={q}", "https://ext.to/", true));

            // 6) 自定义站点
            l.Add(new HtmlMagnetSource("Custom", "自定义站点(HTML磁力)", "", null, false));

            return l;
        }

        public static void ApplyConfig(List<TorrentSource> sources, Config cfg)
        {
            foreach (TorrentSource s in sources)
            {
                SourceState st = cfg.Sources.Find(delegate(SourceState x) { return x.Name == s.Name; });
                if (st == null) continue;
                s.Enabled = st.Enabled;
                if (!string.IsNullOrEmpty(st.Url)) s.Url = st.Url;
            }
        }

        public static void SyncToConfig(List<TorrentSource> sources, Config cfg)
        {
            List<SourceState> list = new List<SourceState>();
            foreach (TorrentSource s in sources)
                list.Add(new SourceState(s.Name, s.Enabled, s.Url));
            cfg.Sources = list;
        }
    }
}
