using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Threading;

namespace Lanx
{
    sealed class AppInfo
    {
        public string Name, Icon;
        public Dictionary<string, string> Assets;
        public bool NameDone, AssetsDone;
    }

    sealed class Web
    {
        sealed class Entry { public Image Img; public bool Loading; public int Tries; public DateTime RetryAt; public DateTime LoadedAt; public Color Avg; }

        public Action<Action> Post;
        public Action Updated;
        readonly Dictionary<string, Entry> imgs = new Dictionary<string, Entry>();
        readonly Dictionary<string, AppInfo> apps = new Dictionary<string, AppInfo>();
        readonly Dictionary<string, Bitmap> scaled = new Dictionary<string, Bitmap>();
        IWebProxy proxy;

        public Web()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit = 8;
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                {
                    object en = k == null ? null : k.GetValue("ProxyEnable"), srv = k == null ? null : k.GetValue("ProxyServer");
                    if (en is int && (int)en == 1 && srv is string && ((string)srv).Length > 0)
                    {
                        string s = (string)srv;
                        foreach (string part in s.Split(';')) { if (part.StartsWith("https=")) { s = part.Substring(6); break; } if (!part.Contains("=")) { s = part; break; } }
                        WebProxy wp = new WebProxy("http://" + s, true); wp.Credentials = CredentialCache.DefaultCredentials; proxy = wp;
                    }
                }
            }
            catch { }
        }

        HttpWebRequest Req(string url)
        {
            HttpWebRequest r = (HttpWebRequest)WebRequest.Create(url);
            r.Proxy = proxy; r.Timeout = 20000; r.ReadWriteTimeout = 20000;
            r.UserAgent = "LanxRPC/1.1"; r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            return r;
        }

        byte[] Fetch(string url, int max)
        {
            using (WebResponse resp = Req(url).GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] buf = new byte[16384]; int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) { ms.Write(buf, 0, n); if (ms.Length > max) throw new Exception("File is too big."); }
                return ms.ToArray();
            }
        }

        public void GetText(string url, Action<string, string> done)
        {
            if (!Guard.IsWebUrl(url, true)) { Post(() => done(null, "only https:// links are allowed.")); return; }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string text = null, err = null;
                try { text = System.Text.Encoding.UTF8.GetString(Fetch(url, 512 * 1024)); }
                catch (WebException we) { HttpWebResponse hr = we.Response as HttpWebResponse; err = hr != null ? "The link answered " + (int)hr.StatusCode + " " + hr.StatusDescription + "." : we.Message; }
                catch (Exception e) { err = e.Message; }
                Post(() => done(text, err));
            });
        }

        public Image Image(string url)
        {
            if (!Guard.IsWebUrl(url, true)) return null;
            Entry e;
            if (!imgs.TryGetValue(url, out e)) { e = new Entry(); imgs[url] = e; Start(url, e); }
            else if (e.Img == null && !e.Loading && e.Tries < 8 && DateTime.Now > e.RetryAt) Start(url, e);
            return e.Img;
        }

        public float Fade(string url)
        {
            Entry e;
            if (url == null || !imgs.TryGetValue(url, out e) || e.Img == null) return 0;
            return (float)Math.Min(1.0, (DateTime.Now - e.LoadedAt).TotalSeconds / 0.35);
        }

        public bool Fading
        {
            get { foreach (Entry e in imgs.Values) if (e.Img != null && (DateTime.Now - e.LoadedAt).TotalSeconds < 0.4) return true; return false; }
        }

        void Start(string url, Entry e)
        {
            e.Loading = true; e.Tries++;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Image img = null;
                try { byte[] data = Fetch(url, 8 * 1024 * 1024); using (MemoryStream ms = new MemoryStream(data)) using (Image tmp = System.Drawing.Image.FromStream(ms)) img = new Bitmap(tmp); }
                catch { }
                Post(() =>
                {
                    e.Loading = false;
                    if (img != null) { e.Img = img; e.LoadedAt = DateTime.Now; e.Avg = AverageColor(img); }
                    else e.RetryAt = DateTime.Now.AddSeconds(Math.Min(20, 3 * e.Tries));
                    if (Updated != null) Updated();
                });
            });
        }

        public Color Avg(string url) { Entry e; return url != null && imgs.TryGetValue(url, out e) && e.Img != null ? e.Avg : Color.Empty; }

        static Color AverageColor(Image img)
        {
            using (Bitmap b = new Bitmap(8, 8))
            {
                using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(img, 0, 0, 8, 8); }
                int r = 0, gr = 0, bl = 0, n = 0;
                for (int i = 0; i < 8; i++) for (int j = 0; j < 8; j++) { Color p = b.GetPixel(i, j); if (p.A > 40) { r += p.R; gr += p.G; bl += p.B; n++; } }
                return n > 0 ? Color.FromArgb(255, r / n, gr / n, bl / n) : Color.FromArgb(255, 30, 31, 34);
            }
        }

        public AppInfo App(string id)
        {
            if (id == null || id.Length < 15 || id.Length > 22) return null;
            AppInfo a;
            if (apps.TryGetValue(id, out a)) return a;
            a = new AppInfo(); apps[id] = a;
            GetText("https://discord.com/api/v10/applications/" + id + "/rpc", (t, err) =>
            {
                a.NameDone = true;
                if (t != null) { try { Dictionary<string, object> d = Json.Read(t); a.Name = Json.Str(d, "name"); string ic = Json.Str(d, "icon"); if (ic != "") a.Icon = "https://cdn.discordapp.com/app-icons/" + id + "/" + ic + ".png?size=160"; } catch { } }
                if (Updated != null) Updated();
            });
            GetText("https://discord.com/api/v10/oauth2/applications/" + id + "/assets", (t, err) =>
            {
                a.AssetsDone = true;
                if (t != null)
                {
                    try
                    {
                        a.Assets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        object o = Json.ReadAny(t);
                        System.Collections.IEnumerable list = o as System.Collections.IEnumerable;
                        if (list != null) foreach (object it in list) { IDictionary<string, object> d = it as IDictionary<string, object>; if (d != null) a.Assets[Json.Str(d, "name")] = Json.Str(d, "id"); }
                    }
                    catch { }
                }
                if (Updated != null) Updated();
            });
            return a;
        }

        public string Resolve(string appId, string key)
        {
            key = Guard.ImageKey(key);
            if (key == "") return null;
            if (key.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return key;
            if (key.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return null;
            AppInfo a = App(appId);
            string aid;
            if (a != null && a.Assets != null && a.Assets.TryGetValue(key, out aid)) return "https://cdn.discordapp.com/app-assets/" + appId + "/" + aid + ".png";
            return null;
        }

        static GraphicsPath RoundRect(int w, int h, float r)
        {
            GraphicsPath p = new GraphicsPath(); float d = Math.Min(r * 2, Math.Min(w, h));
            if (d < 1) { p.AddRectangle(new Rectangle(0, 0, w, h)); return p; }
            p.AddArc(0, 0, d, d, 180, 90); p.AddArc(w - d, 0, d, d, 270, 90); p.AddArc(w - d, h - d, d, d, 0, 90); p.AddArc(0, h - d, d, d, 90, 90); p.CloseFigure();
            return p;
        }

        public Bitmap Shaped(Image img, int w, int h, float radius, bool circle)
        {
            string key = img.GetHashCode() + "/" + w + "x" + h + "/" + radius + "/" + circle;
            Bitmap b;
            if (scaled.TryGetValue(key, out b)) return b;
            using (Bitmap s = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(s)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(img, 0, 0, w, h); }
                b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(b))
                using (TextureBrush tb = new TextureBrush(s))
                using (GraphicsPath p = circle ? new GraphicsPath() : RoundRect(w, h, radius))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    if (circle) p.AddEllipse(0, 0, w, h);
                    g.FillPath(tb, p);
                }
            }
            if (scaled.Count > 200) { foreach (Bitmap x in scaled.Values) x.Dispose(); scaled.Clear(); }
            scaled[key] = b;
            return b;
        }
    }
}
