using System;
using System.Collections.Generic;

namespace Lanx
{
    static class Presence
    {
        public static string Build(Preset raw, ref long startTime)
        {
            string[][] lengths = { new[] { "details", raw.Details }, new[] { "state", raw.State }, new[] { "large hover text", raw.LargeText }, new[] { "small hover text", raw.SmallText } };
            foreach (string[] c in lengths)
            {
                string v = (c[1] ?? "").Trim();
                if (v.Length == 1) throw new Exception(c[0] + " must be at least 2 characters (or empty).");
                if (v.Length > Guard.MaxText) throw new Exception(c[0] + " can be at most " + Guard.MaxText + " characters.");
            }
            if ((raw.Large ?? "").Trim() != "" && Guard.ImageKey(raw.Large) == "") throw new Exception("large image must be an https:// link or an asset name.");
            if ((raw.Small ?? "").Trim() != "" && Guard.ImageKey(raw.Small) == "") throw new Exception("small image must be an https:// link or an asset name.");
            string[][] rows = { new[] { raw.B1 ?? "", raw.U1 ?? "" }, new[] { raw.B2 ?? "", raw.U2 ?? "" } };
            foreach (string[] r in rows)
            {
                if (r[0].Trim() == "" && r[1].Trim() == "") continue;
                if (r[0].Trim() == "" || r[1].Trim() == "") throw new Exception("each button needs both a label and a link.");
                if (r[0].Trim().Length > Guard.MaxLabel) throw new Exception("button labels can be at most " + Guard.MaxLabel + " characters.");
                if (Guard.ButtonUrl(r[1]) == "") throw new Exception("button links must be normal https:// web links.");
            }

            Preset p = Guard.Clean(raw);
            Dictionary<string, object> a = new Dictionary<string, object>();
            a["type"] = Preset.TypeCodes[p.Type];
            if (p.Details.Trim() != "") a["details"] = p.Details.Trim();
            if (p.State.Trim() != "") a["state"] = p.State.Trim();
            Dictionary<string, object> assets = new Dictionary<string, object>();
            if (p.Large != "") assets["large_image"] = p.Large;
            if (p.LargeText.Trim() != "") assets["large_text"] = p.LargeText.Trim();
            if (p.Small != "") assets["small_image"] = p.Small;
            if (p.SmallText.Trim() != "") assets["small_text"] = p.SmallText.Trim();
            if (assets.Count > 0) a["assets"] = assets;
            if (p.Timer)
            {
                if (startTime == 0) startTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                Dictionary<string, object> ts = new Dictionary<string, object>(); ts["start"] = startTime; a["timestamps"] = ts;
            }
            List<object> buttons = new List<object>();
            if (p.B1.Trim() != "" && p.U1 != "") { Dictionary<string, object> b = new Dictionary<string, object>(); b["label"] = p.B1.Trim(); b["url"] = p.U1; buttons.Add(b); }
            if (p.B2.Trim() != "" && p.U2 != "") { Dictionary<string, object> b = new Dictionary<string, object>(); b["label"] = p.B2.Trim(); b["url"] = p.U2; buttons.Add(b); }
            if (buttons.Count > 0) a["buttons"] = buttons;
            return Json.Write(a);
        }
    }
}
