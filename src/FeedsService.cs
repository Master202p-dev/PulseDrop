using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace PulseDrop
{
    public static class FeedsService
    {
        public static string ResolveRssUrl(string rawUrl)
        {
            string url = (rawUrl ?? "").Trim();
            if (url.IndexOf("youtube.com/feeds/videos.xml", StringComparison.OrdinalIgnoreCase) >= 0)
                return url;

            Match chMatch = Regex.Match(url, @"youtube\.com/channel/(UC[\w-]+)", RegexOptions.IgnoreCase);
            if (chMatch.Success)
                return "https://www.youtube.com/feeds/videos.xml?channel_id=" + chMatch.Groups[1].Value;

            Match plMatch = Regex.Match(url, @"[?&]list=([\w-]+)", RegexOptions.IgnoreCase);
            if (plMatch.Success)
                return "https://www.youtube.com/feeds/videos.xml?playlist_id=" + plMatch.Groups[1].Value;

            Uri uri;
            if (Uri.TryCreate(url, UriKind.Absolute, out uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
                uri.Host.IndexOf("youtube.com", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                try
                {
                    string html = DownloadText(url, 300000);
                    Match rssM = Regex.Match(html, "href=\"(https://www\\.youtube\\.com/feeds/videos\\.xml\\?[^\"]+)\"", RegexOptions.IgnoreCase);
                    if (rssM.Success)
                        return rssM.Groups[1].Value.Replace("&amp;", "&");
                    Match extM = Regex.Match(html, "\"externalId\":\"(UC[\\w-]+)\"");
                    if (extM.Success)
                        return "https://www.youtube.com/feeds/videos.xml?channel_id=" + extM.Groups[1].Value;
                }
                catch { }
            }
            return url;
        }

        public static FeedItem FetchFeed(string rawUrl)
        {
            string rssUrl = ResolveRssUrl(rawUrl);
            Uri uri;
            if (!Uri.TryCreate(rssUrl, UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException(Loc.T("Некорректная ссылка на канал или плейлист", "Invalid channel or playlist URL"));
            }

            string xml = DownloadText(rssUrl, 1200000);
            XmlDocument doc = new XmlDocument();
            doc.XmlResolver = null;
            doc.LoadXml(xml);

            XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("atom", "http://www.w3.org/2005/Atom");
            ns.AddNamespace("yt", "http://www.youtube.com/xml/schemas/2015");
            ns.AddNamespace("media", "http://search.yahoo.com/mrss/");

            XmlNode titleNode = doc.SelectSingleNode("/atom:feed/atom:title", ns);
            FeedItem item = new FeedItem();
            item.Id = Math.Abs(rssUrl.GetHashCode()).ToString();
            item.SourceUrl = (rawUrl ?? "").Trim();
            item.RssUrl = rssUrl;
            item.Title = titleNode != null ? titleNode.InnerText.Trim() : rssUrl;
            item.UpdatedAt = DateTime.UtcNow.ToString("o");

            XmlNodeList entries = doc.SelectNodes("/atom:feed/atom:entry", ns);
            if (entries != null)
            {
                int max = Math.Min(entries.Count, 12);
                for (int i = 0; i < max; i++)
                {
                    XmlNode n = entries[i];
                    XmlNode et = n.SelectSingleNode("atom:title", ns);
                    XmlNode el = n.SelectSingleNode("atom:link", ns);
                    XmlNode ev = n.SelectSingleNode("yt:videoId", ns);
                    XmlNode ea = n.SelectSingleNode("atom:author/atom:name", ns);
                    XmlNode ep = n.SelectSingleNode("atom:published", ns);
                    XmlNode thumb = n.SelectSingleNode("media:group/media:thumbnail", ns);

                    string vid = ev != null ? ev.InnerText.Trim() : "";
                    string thumbUrl = "";
                    if (thumb != null && thumb.Attributes != null && thumb.Attributes["url"] != null)
                        thumbUrl = thumb.Attributes["url"].Value;
                    else if (!string.IsNullOrEmpty(vid))
                        thumbUrl = "https://i.ytimg.com/vi/" + vid + "/hqdefault.jpg";

                    FeedEntry entry = new FeedEntry();
                    entry.Id = vid;
                    entry.Title = et != null ? et.InnerText.Trim() : Loc.T("Без названия", "Untitled");
                    entry.Url = (el != null && el.Attributes != null && el.Attributes["href"] != null) ? el.Attributes["href"].Value : "";
                    entry.Author = ea != null ? ea.InnerText.Trim() : item.Title;
                    entry.Published = ep != null ? ep.InnerText.Trim() : "";
                    entry.Thumbnail = thumbUrl;
                    item.Entries.Add(entry);
                }
            }
            return item;
        }

        private static string DownloadText(string url, int maxBytes)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 PulseDrop/" + AppInfo.Version;
            req.Timeout = 12000;
            req.AllowAutoRedirect = true;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream st = resp.GetResponseStream())
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] buf = new byte[16384];
                int read;
                int total = 0;
                while ((read = st.Read(buf, 0, buf.Length)) > 0 && total < maxBytes)
                {
                    int toWrite = Math.Min(read, maxBytes - total);
                    ms.Write(buf, 0, toWrite);
                    total += toWrite;
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}
