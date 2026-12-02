using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Lanx
{
    static class Json
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer();
        public static string Write(object o) { return js.Serialize(o); }
        public static Dictionary<string, object> Read(string s) { return js.Deserialize<Dictionary<string, object>>(s); }
        public static object ReadAny(string s) { return js.DeserializeObject(s); }

        public static string Pretty(object o)
        {
            string s = Write(o);
            StringBuilder sb = new StringBuilder();
            int ind = 0; bool str = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (str) { sb.Append(c); if (c == '\\') { sb.Append(s[++i]); } else if (c == '"') str = false; continue; }
                switch (c)
                {
                    case '"': str = true; sb.Append(c); break;
                    case '{': case '[': sb.Append(c).Append("\r\n").Append(' ', ++ind * 2); break;
                    case '}': case ']': sb.Append("\r\n").Append(' ', --ind * 2).Append(c); break;
                    case ',': sb.Append(c).Append("\r\n").Append(' ', ind * 2); break;
                    case ':': sb.Append(": "); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        public static string Str(IDictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v) : ""; }
        public static int Int(IDictionary<string, object> d, string k, int def) { object v; if (d != null && d.TryGetValue(k, out v) && v != null) { try { return Convert.ToInt32(v); } catch { } } return def; }
        public static bool Bool(IDictionary<string, object> d, string k, bool def) { object v; if (d != null && d.TryGetValue(k, out v) && v is bool) return (bool)v; return def; }
        public static IDictionary<string, object> Obj(IDictionary<string, object> d, string k) { object v; if (d != null && d.TryGetValue(k, out v)) return v as IDictionary<string, object>; return null; }
    }

    sealed class Preset
    {
        public string Name = "My presence";
        public string Id = "", Details = "", State = "", Large = "", LargeText = "", Small = "", SmallText = "";
        public string B1 = "", U1 = "", B2 = "", U2 = "";
        public int Type;
        public bool Timer = true;
        public long Created;
        public string File;

        public static readonly string[] TypeNames = { "Playing", "Listening", "Watching", "Competing" };
        public static readonly string[] TypeVerbs = { "Playing", "Listening to", "Watching", "Competing in" };
        public static readonly int[] TypeCodes = { 0, 2, 3, 5 };

        public Preset Clone()
        {
            Preset p = (Preset)MemberwiseClone();
            return p;
        }

        public bool SameAs(Preset o)
        {
            return o != null && Id == o.Id && Details == o.Details && State == o.State && Large == o.Large && LargeText == o.LargeText
                && Small == o.Small && SmallText == o.SmallText && B1 == o.B1 && U1 == o.U1 && B2 == o.B2 && U2 == o.U2 && Type == o.Type && Timer == o.Timer;
        }

        public Dictionary<string, object> ToDict()
        {
            Dictionary<string, object> pr = new Dictionary<string, object>();
            pr["applicationId"] = Id; pr["type"] = TypeNames[Type].ToLowerInvariant();
            pr["details"] = Details; pr["state"] = State;
            pr["largeImage"] = Large; pr["largeText"] = LargeText; pr["smallImage"] = Small; pr["smallText"] = SmallText;
            pr["timer"] = Timer;
            List<object> btns = new List<object>();
            if (B1 != "" || U1 != "") { Dictionary<string, object> b = new Dictionary<string, object>(); b["label"] = B1; b["url"] = U1; btns.Add(b); }
            if (B2 != "" || U2 != "") { Dictionary<string, object> b = new Dictionary<string, object>(); b["label"] = B2; b["url"] = U2; btns.Add(b); }
            pr["buttons"] = btns;
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["lanx"] = 1; d["name"] = Name; d["created"] = Created; d["presence"] = pr;
            return d;
        }

        static string Clip(string s, int max) { s = (s ?? "").Replace("\r", "").Replace("\n", " "); return s.Length > max ? s.Substring(0, max) : s; }

        public static Preset FromDict(IDictionary<string, object> d)
        {
            IDictionary<string, object> pr = Json.Obj(d, "presence");
            if (pr == null) throw new FormatException("This isn't a Lanx RPC config.");
            Preset p = new Preset();
            p.Name = Clip(Json.Str(d, "name"), 40).Trim(); if (p.Name == "") p.Name = "Imported config";
            object cr; if (d.TryGetValue("created", out cr) && cr != null) { try { p.Created = Convert.ToInt64(cr); } catch { } }
            p.Id = Regex.Replace(Json.Str(pr, "applicationId"), "[^0-9]", "");
            if (p.Id.Length > 22) p.Id = p.Id.Substring(0, 22);
            string t = Json.Str(pr, "type").ToLowerInvariant();
            p.Type = Math.Max(0, Array.FindIndex(TypeNames, n => n.ToLowerInvariant() == t));
            p.Details = Clip(Json.Str(pr, "details"), 128); p.State = Clip(Json.Str(pr, "state"), 128);
            p.Large = Clip(Json.Str(pr, "largeImage"), 300); p.LargeText = Clip(Json.Str(pr, "largeText"), 128);
            p.Small = Clip(Json.Str(pr, "smallImage"), 300); p.SmallText = Clip(Json.Str(pr, "smallText"), 128);
            p.Timer = Json.Bool(pr, "timer", true);
            object bo; IList btns = pr.TryGetValue("buttons", out bo) ? bo as IList : null;
            if (btns != null)
            {
                if (btns.Count > 0) { IDictionary<string, object> b = btns[0] as IDictionary<string, object>; p.B1 = Clip(Json.Str(b, "label"), 32); p.U1 = Clip(Json.Str(b, "url"), 512); }
                if (btns.Count > 1) { IDictionary<string, object> b = btns[1] as IDictionary<string, object>; p.B2 = Clip(Json.Str(b, "label"), 32); p.U2 = Clip(Json.Str(b, "url"), 512); }
            }
            return Guard.Clean(p);
        }

        public string Summary()
        {
            string s = TypeNames[Type];
            if (Details != "") s += " · " + Details;
            else if (State != "") s += " · " + State;
            return s;
        }
    }

    sealed class AppSettings
    {
        public string Active = "";
        public bool CloseToTray = true, Animate = true, Live = true;
        public bool HideId;
        public string Client = "auto";
    }

    static class Store
    {
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LanxRPC");
        public static readonly string ConfigDir = Path.Combine(Dir, "configs");
        static readonly string settingsFile = Path.Combine(Dir, "settings.json");

        public static AppSettings LoadSettings()
        {
            AppSettings s = new AppSettings();
            try
            {
                if (!System.IO.File.Exists(settingsFile)) return s;
                Dictionary<string, object> d = Json.Read(System.IO.File.ReadAllText(settingsFile));
                s.Active = Json.Str(d, "active"); s.CloseToTray = Json.Bool(d, "closeToTray", true);
                s.Animate = Json.Bool(d, "animate", true); s.Live = Json.Bool(d, "live", true);
                s.Client = Json.Str(d, "client"); if (s.Client == "") s.Client = "auto";
                s.HideId = Json.Bool(d, "hideId", false);
            }
            catch { }
            return s;
        }

        public static void SaveSettings(AppSettings s)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["active"] = s.Active; d["closeToTray"] = s.CloseToTray; d["animate"] = s.Animate; d["live"] = s.Live; d["client"] = s.Client; d["hideId"] = s.HideId;
                System.IO.File.WriteAllText(settingsFile, Json.Pretty(d), new UTF8Encoding(false));
            }
            catch { }
        }

        public static List<Preset> LoadAll()
        {
            List<Preset> list = new List<Preset>();
            try
            {
                if (!Directory.Exists(ConfigDir)) return list;
                foreach (string f in Directory.GetFiles(ConfigDir, "*.json"))
                {
                    try { Preset p = Preset.FromDict(Json.Read(System.IO.File.ReadAllText(f))); p.File = f; list.Add(p); } catch { }
                }
            }
            catch { }
            list.Sort((a, b) => a.Created != b.Created ? a.Created.CompareTo(b.Created) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        static string Slug(string name)
        {
            string s = Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (s == "") s = "config";
            return s.Length > 40 ? s.Substring(0, 40) : s;
        }

        public static void Save(Preset p)
        {
            Directory.CreateDirectory(ConfigDir);
            if (p.Created == 0) p.Created = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string want = Path.Combine(ConfigDir, Slug(p.Name) + ".json");
            if (p.File == null || !string.Equals(Path.GetFileName(p.File), Path.GetFileName(want), StringComparison.OrdinalIgnoreCase))
            {
                string f = want; int n = 2;
                while (System.IO.File.Exists(f) && !string.Equals(f, p.File, StringComparison.OrdinalIgnoreCase)) f = Path.Combine(ConfigDir, Slug(p.Name) + "-" + (n++) + ".json");
                if (p.File != null && System.IO.File.Exists(p.File)) System.IO.File.Delete(p.File);
                p.File = f;
            }
            System.IO.File.WriteAllText(p.File, Json.Pretty(p.ToDict()), new UTF8Encoding(false));
        }

        public static void Delete(Preset p)
        {
            if (p.File != null && System.IO.File.Exists(p.File)) System.IO.File.Delete(p.File);
            p.File = null;
        }

        public static string UniqueName(List<Preset> all, string name, Preset except)
        {
            string n = name; int i = 2;
            while (all.Exists(x => x != except && string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase))) n = name + " (" + (i++) + ")";
            return n;
        }

        public static Dictionary<string, object> ShareDict(Preset p)
        {
            Dictionary<string, object> d = p.ToDict(); d.Remove("created");
            IDictionary<string, object> pr = d["presence"] as IDictionary<string, object>;
            if (pr != null) pr.Remove("applicationId");
            return d;
        }

        public static string ShareCode(Preset p)
        {
            Dictionary<string, object> d = ShareDict(p);
            byte[] raw = Encoding.UTF8.GetBytes(Json.Write(d));
            using (MemoryStream ms = new MemoryStream())
            {
                using (GZipStream gz = new GZipStream(ms, CompressionMode.Compress, true)) gz.Write(raw, 0, raw.Length);
                return "LANX:" + Convert.ToBase64String(ms.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            }
        }

        public static Preset Parse(string text)
        {
            text = (text ?? "").Trim();
            if (text.StartsWith("LANX:", StringComparison.OrdinalIgnoreCase))
            {
                string b = Regex.Replace(text.Substring(5), "\\s", "").Replace('-', '+').Replace('_', '/');
                while (b.Length % 4 != 0) b += "=";
                byte[] data;
                try { data = Convert.FromBase64String(b); } catch { throw new FormatException("That share code is damaged. Copy it again."); }
                if (data.Length > 64 * 1024) throw new FormatException("That share code is too big.");
                using (MemoryStream ms = new MemoryStream(data))
                using (GZipStream gz = new GZipStream(ms, CompressionMode.Decompress))
                using (StreamReader sr = new StreamReader(gz, Encoding.UTF8))
                {
                    char[] buf = new char[256 * 1024]; int n = sr.ReadBlock(buf, 0, buf.Length);
                    text = new string(buf, 0, n);
                }
            }
            if (!text.StartsWith("{")) throw new FormatException("Paste a share code (starts with LANX:), a GitHub link, or choose a file.");
            Dictionary<string, object> d;
            try { d = Json.Read(text); } catch { throw new FormatException("That file isn't valid JSON."); }
            Preset p = Preset.FromDict(d);
            p.Created = 0; p.File = null;
            return p;
        }

        public static string RawGitHubUrl(string url)
        {
            Match m = Regex.Match(url, @"^https://github\.com/([^/]+)/([^/]+)/blob/(.+)$");
            if (m.Success) return "https://raw.githubusercontent.com/" + m.Groups[1].Value + "/" + m.Groups[2].Value + "/" + m.Groups[3].Value;
            return url;
        }
        public static string GistId(string url)
        {
            Match m = Regex.Match(url, @"^https://gist\.github\.com/(?:[^/]+/)?([0-9a-f]{20,40})/?$");
            return m.Success ? m.Groups[1].Value : null;
        }

        public static bool ImportFromPackagedCopy()
        {
            try
            {
                if (System.IO.File.Exists(settingsFile)) return false;
                string pkgs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
                if (!Directory.Exists(pkgs)) return false;
                foreach (string pkg in Directory.GetDirectories(pkgs))
                {
                    string src = Path.Combine(pkg, "LocalCache", "Roaming", "LanxRPC");
                    if (!System.IO.File.Exists(Path.Combine(src, "settings.json"))) continue;
                    if (string.Equals(Path.GetFullPath(src), Path.GetFullPath(Dir), StringComparison.OrdinalIgnoreCase)) return false;
                    Directory.CreateDirectory(ConfigDir);
                    System.IO.File.Copy(Path.Combine(src, "settings.json"), settingsFile, false);
                    string cfgs = Path.Combine(src, "configs");
                    if (Directory.Exists(cfgs))
                        foreach (string f in Directory.GetFiles(cfgs, "*.json"))
                        {
                            string t = Path.Combine(ConfigDir, Path.GetFileName(f));
                            if (!System.IO.File.Exists(t)) System.IO.File.Copy(f, t);
                        }
                    return true;
                }
            }
            catch { }
            return false;
        }

        public static Preset MigrateOld(AppSettings s)
        {
            try
            {
                string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CustomRPC", "settings.json");
                if (!System.IO.File.Exists(old) || System.IO.File.Exists(settingsFile)) return null;
                Dictionary<string, object> d = Json.Read(System.IO.File.ReadAllText(old));
                Preset p = new Preset();
                p.Name = "My presence";
                p.Id = Json.Str(d, "id"); p.Type = Math.Max(0, Math.Min(3, Json.Int(d, "type", 0)));
                p.Details = Json.Str(d, "details"); p.State = Json.Str(d, "state");
                p.Large = Json.Str(d, "large"); p.LargeText = Json.Str(d, "largeText");
                p.Small = Json.Str(d, "small"); p.SmallText = Json.Str(d, "smallText");
                p.Timer = Json.Bool(d, "timer", true);
                p.B1 = Json.Str(d, "b1"); p.U1 = Json.Str(d, "u1"); p.B2 = Json.Str(d, "b2"); p.U2 = Json.Str(d, "u2");
                s.Animate = Json.Bool(d, "animate", true); s.CloseToTray = Json.Bool(d, "closeToTray", true);
                return p;
            }
            catch { return null; }
        }
    }
}
