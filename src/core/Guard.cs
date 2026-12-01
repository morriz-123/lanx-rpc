using System;
using System.Diagnostics;
using System.Text;

namespace Lanx
{
    static class Guard
    {
        public const int MaxText = 128, MaxLabel = 32, MaxUrl = 512, MaxName = 40, MaxId = 22;

        public static string Text(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder b = new StringBuilder(Math.Min(s.Length, max));
            foreach (char c in s)
            {
                if (b.Length >= max) break;
                if (c == '\r' || c == '\n' || c == '\t') { b.Append(' '); continue; }
                if (char.IsControl(c)) continue;
                if ((c >= '‪' && c <= '‮') || (c >= '⁦' && c <= '⁩') || c == '‎' || c == '‏') continue;
                b.Append(c);
            }
            return b.ToString();
        }

        public static string AppId(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder b = new StringBuilder();
            foreach (char c in s) if (c >= '0' && c <= '9' && b.Length < MaxId) b.Append(c);
            return b.ToString();
        }

        public static bool IsWebUrl(string url, bool httpsOnly)
        {
            if (string.IsNullOrEmpty(url) || url.Length > MaxUrl) return false;
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return false;
            if (u.Scheme != Uri.UriSchemeHttps && (httpsOnly || u.Scheme != Uri.UriSchemeHttp)) return false;
            if (string.IsNullOrEmpty(u.Host) || u.HostNameType == UriHostNameType.Unknown) return false;
            if (!string.IsNullOrEmpty(u.UserInfo)) return false;
            foreach (char c in url) if (char.IsWhiteSpace(c) || char.IsControl(c)) return false;
            return true;
        }

        public static string ButtonUrl(string s) { s = Text(s, MaxUrl).Trim(); return IsWebUrl(s, false) ? s : ""; }

        public static string ImageKey(string s)
        {
            s = Text(s, 300).Trim();
            if (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return IsWebUrl(s, true) ? s : "";
            StringBuilder b = new StringBuilder();
            foreach (char c in s) if (char.IsLetterOrDigit(c) || c == '_' || c == '-') b.Append(c);
            return b.ToString().Length > 0 && b.Length == s.Length ? s : "";
        }

        public static Preset Clean(Preset p)
        {
            Preset c = p.Clone();
            c.Name = Text(p.Name, MaxName).Trim(); if (c.Name == "") c.Name = "config";
            c.Id = AppId(p.Id);
            c.Type = Math.Max(0, Math.Min(Preset.TypeNames.Length - 1, p.Type));
            c.Details = Text(p.Details, MaxText); c.State = Text(p.State, MaxText);
            c.Large = ImageKey(p.Large); c.Small = ImageKey(p.Small);
            c.LargeText = Text(p.LargeText, MaxText); c.SmallText = Text(p.SmallText, MaxText);
            c.B1 = Text(p.B1, MaxLabel); c.B2 = Text(p.B2, MaxLabel);
            c.U1 = ButtonUrl(p.U1); c.U2 = ButtonUrl(p.U2);
            return c;
        }

        public static void OpenWeb(string url)
        {
            if (!IsWebUrl(url, false)) return;
            try { Process.Start(new ProcessStartInfo(new Uri(url).AbsoluteUri) { UseShellExecute = true }); } catch { }
        }

        public static void OpenOwnFolder(string dir)
        {
            if (!string.Equals(dir, Store.Dir, StringComparison.OrdinalIgnoreCase) && !dir.StartsWith(Store.Dir + "\\", StringComparison.OrdinalIgnoreCase)) return;
            try { System.IO.Directory.CreateDirectory(dir); Process.Start("explorer.exe", "\"" + dir + "\""); } catch { }
        }
    }
}
