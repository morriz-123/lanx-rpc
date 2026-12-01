using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Lanx
{
    static class Legal
    {
        public enum Kind { Title, Heading, Para, Bullet }
        public sealed class Block { public Kind Kind; public string Text; }
        static readonly Dictionary<string, List<Block>> cache = new Dictionary<string, List<Block>>();

        public static List<Block> Get(string doc)
        {
            List<Block> list;
            if (cache.TryGetValue(doc, out list)) return list;
            list = new List<Block>();
            string text = "";
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(doc == "terms" ? "TERMS.md" : "PRIVACY.md"))
                if (s != null) using (StreamReader r = new StreamReader(s, Encoding.UTF8)) text = r.ReadToEnd();
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string l = raw.Trim();
                if (l == "") continue;
                Block b = new Block();
                if (l.StartsWith("# ")) { b.Kind = Kind.Title; l = l.Substring(2); }
                else if (l.StartsWith("## ")) { b.Kind = Kind.Heading; l = l.Substring(3); }
                else if (l.StartsWith("- ")) { b.Kind = Kind.Bullet; l = l.Substring(2); }
                else b.Kind = Kind.Para;
                l = Regex.Replace(l, @"\[([^\]]+)\]\([^)]+\)", "$1");
                b.Text = l.Replace("**", "").Replace("`", "");
                list.Add(b);
            }
            cache[doc] = list;
            return list;
        }
    }
}
