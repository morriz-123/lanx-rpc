using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Lanx
{
    sealed partial class MainForm
    {
        void DrawAll()
        {
            DrawTitleBar();

            float t = (float)(now - pageSwitch);
            revealT = t;
            DrawPage(page);
            if (t < RevealEnd) timeBusy = true;

            DrawTooltip();
            DrawToast();
        }

        float revealT = 10;
        const float RevealEnd = 5 * 0.055f + 0.72f;
        bool revealAll;
        void Grp(int i, Action draw)
        {
            if (revealAll) { draw(); return; }
            float p = Anim.EaseOutExpo((revealT - i * 0.055f) / 0.7f);
            if (p <= 0) return;
            float baseA = G.Alpha;
            float dx = pageDir * 18 * (1 - p), dy = 20 * (1 - p);
            G.Alpha = baseA * Math.Min(1f, p * 1.15f);
            G.Push(dx, dy);
            draw();
            G.Pop(dx, dy);
            G.Alpha = baseA;
        }

        void DrawPage(string p)
        {
            switch (p)
            {
                case "presence": DrawPresence(); break;
                case "configs": DrawConfigs(); break;
                case "preview": DrawPreviewPage(); break;
                case "changelog": DrawChangelog(); break;
                default: DrawSettingsPage(); break;
            }
        }

        static readonly string[][] Tabs = {
            new[] { "presence", "", "presence" },
            new[] { "configs", "", "configs" },
            new[] { "preview", "", "preview" },
            new[] { "changelog", "", "changelog" },
            new[] { "settings", "", "settings" },
        };
        double glintAt = -10;
        const float NY = 9, NH = 40;

        void DrawTitleBar()
        {
            DrawMark(18, 15, 46, Theme.WhiteHi);
            float end = Wordmark("LANX", 76, 29);
            G.ClearOk = false; G.Text(Program.Version, Fonts.Ver, Theme.Dim, end + 8, 23, 60, 14, Align.L); G.ClearOk = true;
            Hit(new RectangleF(14, 10, end + 50, 38), "brand", null, Fps > 1 ? "running at " + Math.Round(Fps) + " fps" : "lanx rpc " + Program.Version);

            float wx = W - 16 - 84;
            G.Card(wx, NY, 84, NH, NH / 2, Color.FromArgb(255, 36, 37, 41), Color.FromArgb(255, 20, 21, 24), Theme.A(30, Color.White), Theme.A(8, Color.White));
            float hm = anim.Get("h:win:min", Hot("win:min")), hc = anim.Get("h:win:close", Hot("win:close"));
            float pm = anim.Get("p:win:min", pressId == "win:min", 26), pc = anim.Get("p:win:close", pressId == "win:close", 26);
            G.Fill(wx + 4 + 2 * pm, NY + 4 + 2 * pm, 37 - 4 * pm, 32 - 4 * pm, 16, Theme.A((int)(22 * hm), Color.White));
            G.Fill(wx + 43 + 2 * pc, NY + 4 + 2 * pc, 37 - 4 * pc, 32 - 4 * pc, 16, Theme.Mix(Theme.A(0, Theme.CloseRed), Theme.CloseRed, hc));
            G.Text("", Fonts.IconSm, Theme.Mix(Theme.NavText, Theme.Text, hm), wx + 4, NY + 4 + 2 * hm, 37, 32, Align.C);
            G.Text("", Fonts.IconSm, Theme.Mix(Theme.NavText, Theme.Text, hc), wx + 43, NY + 4, 37, 32, Align.C);
            Hit(new RectangleF(wx + 4, NY + 4, 37, 32), "win:min", () => { SetFocus(null); WindowState = System.Windows.Forms.FormWindowState.Minimized; });
            Hit(new RectangleF(wx + 43, NY + 4, 37, 32), "win:close", () => Close());

            RpcInfo ri = rpc.Info;
            string lbl; Color dot;
            StatusLabel(ri, out lbl, out dot);
            lbl = lbl.ToLowerInvariant();
            float bwTarget = (float)Math.Ceiling(G.Width(lbl, Fonts.NavOn)) + 54;
            float bw = anim.Val("pillw", bwTarget, 14);
            float bx = wx - 8 - bw;
            float hp = anim.Get("h:pill", Hot("pill"));
            G.Card(bx, NY, bw, NH, NH / 2, Theme.Mix(Color.FromArgb(255, 36, 37, 41), Color.FromArgb(255, 46, 47, 52), hp), Color.FromArgb(255, 20, 21, 24), Theme.A((int)(30 + 30 * hp), Color.White), Theme.A(8, Color.White));

            float liveA = anim.Get("st:live", ri.Status == "live", 10);
            Color dc = Theme.Mix(anim.Get("st:det", ri.Pipes > 0, 10) > 0.5f ? Theme.Muted : Theme.Dim, dot, 1f);
            dc = Theme.Mix(dc, Theme.Good, liveA);
            G.Ellipse(bx + 20 - 4, NY + NH / 2 - 4, 8, 8, dc);
            GraphicsState st = G.g.Save();
            G.g.SetClip(new RectangleF(bx, NY, bw - 8, NH));
            G.TextSilver(lbl, Fonts.NavOn, bx + 38, NY, bwTarget, NH, Align.L);
            G.g.Restore(st);
            Hit(new RectangleF(bx, NY, bw, NH), "pill", () => SwitchPage("settings"), PillTip(ri));
            pulseOn = ri.Status == "live" && G.Alpha > 0;
            pulseAt = new PointF(bx + 20, NY + NH / 2);

            const float TY = NY + 4, TH = NH - 8;
            float[] widths = new float[Tabs.Length];
            float total = 8 + 2 * (Tabs.Length - 1);
            for (int i = 0; i < Tabs.Length; i++)
            {
                widths[i] = (float)Math.Ceiling(14 + 16 + 8 + G.Width(Tabs[i][2], Fonts.NavOn) + 16);
                if (Tabs[i][0] == "configs" && presets.Count > 0) widths[i] += 26;
                total += widths[i];
            }
            float x0 = (float)Math.Round(Math.Min((W - total) / 2, bx - 14 - total));
            G.Card(x0, NY, total, NH, NH / 2, Color.FromArgb(255, 36, 37, 41), Color.FromArgb(255, 20, 21, 24), Theme.A(30, Color.White), Theme.A(8, Color.White));

            float x = x0 + 4, tx = 0, tw = 0;
            for (int i = 0; i < Tabs.Length; i++)
            {
                if (page == Tabs[i][0]) { tx = x; tw = widths[i]; }
                x += widths[i] + 2;
            }
            float gx = anim.Val("tabx", tx, 17), gw = anim.Val("tabw", tw, 17);
            x = x0 + 4;
            for (int i = 0; i < Tabs.Length; i++)
            {
                string id = "tab:" + Tabs[i][0];
                float h = anim.Get("h:" + id, Hot(id) && page != Tabs[i][0]), pr = anim.Get("p:" + id, pressId == id, 26);
                if (h > 0.01f || pr > 0.01f) G.Fill(x + 1.5f * pr, TY + 1.5f * pr, widths[i] - 3 * pr, TH - 3 * pr, TH / 2, Theme.A((int)(13 * h + 10 * pr), Color.White));
                x += widths[i] + 2;
            }
            G.Fill(gx - 2, TY - 2, gw + 4, TH + 4, TH / 2 + 2, Theme.A(9, Color.White));
            G.Gloss(gx, TY, gw, TH, TH / 2, Color.FromArgb(255, 58, 59, 64), Color.FromArgb(255, 33, 34, 38), Theme.A(175, Color.White), Theme.A(46, Color.White), 70);
            float gt = (float)((now - glintAt) / 0.9);
            if (gt > 0 && gt < 1) { G.Glint(gx, TY, gw, TH, TH / 2, Anim.EaseInOut(gt), 70); timeBusy = true; }
            x = x0 + 4;
            for (int i = 0; i < Tabs.Length; i++)
            {
                string id = "tab:" + Tabs[i][0];
                bool on = page == Tabs[i][0];
                float a = anim.Get("act:" + id, on, 14), h = anim.Get("h:" + id, Hot(id) && !on);
                Color fg = Theme.Mix(Theme.Mix(Theme.Hex(0x9A9AA0), Theme.Hex(0xD4D4D8), h), Theme.WhiteHi, a);
                G.Text(Tabs[i][1], Fonts.IconSm, fg, x + 14, TY - 1.5f * h, 16, TH, Align.C);
                float lx = x + 14 + 16 + 8;
                if (a > 0.5f) G.TextSilver(Tabs[i][2], Fonts.NavOn, lx, TY, widths[i] - 38, TH, Align.L);
                else G.Text(Tabs[i][2], Fonts.Nav, fg, lx, TY, widths[i] - 38, TH, Align.L);
                if (Tabs[i][0] == "configs" && presets.Count > 0)
                {
                    float bxx = lx + G.Width(Tabs[i][2], Fonts.NavOn) + 8;
                    G.Fill(bxx, TY + 7, 18, 18, 5, Theme.A((int)(24 + 16 * a), Color.White));
                    G.Text(presets.Count.ToString(), Fonts.Xs, fg, bxx, TY + 7, 18, 18, Align.C);
                }
                string key = Tabs[i][0];
                Hit(new RectangleF(x, TY, widths[i], TH), id, () => SwitchPage(key));
                x += widths[i] + 2;
            }
        }

        void StatusLabel(RpcInfo ri, out string lbl, out Color dot)
        {
            switch (ri.Status)
            {
                case "live": lbl = "Live on Discord"; dot = Theme.Good; return;
                case "connecting": lbl = "Connecting..."; dot = Theme.Idle; return;
                case "waiting": lbl = "Waiting for Discord"; dot = Theme.Idle; return;
                case "error": lbl = "Discord error"; dot = Theme.Bad; return;
            }
            if (ri.Pipes > 0) { lbl = ri.Running.Length == 1 ? ri.Running[0] + " ready" : "Discord ready"; dot = Theme.Muted; }
            else if (ri.Running.Length > 0) { lbl = "Discord starting"; dot = Theme.Idle; }
            else if (ri.Installed.Length > 0) { lbl = "Discord closed"; dot = Theme.Dim; }
            else { lbl = "Discord not found"; dot = Theme.Bad; }
        }

        string PillTip(RpcInfo ri)
        {
            List<string> parts = new List<string>();
            if (ri.User != null) parts.Add("signed in as " + ri.User.Display);
            if (ri.Client != "") parts.Add("Connected to " + ri.Client);
            else if (ri.Running.Length > 0) parts.Add(string.Join(", ", ri.Running) + " running");
            return parts.Count > 0 ? string.Join(" · ", parts) : "open settings for discord options";
        }

        int layer;
        readonly System.Text.StringBuilder sig = new System.Text.StringBuilder();
        bool StaticBegin(string key)
        {
            if (layer == 0) return true;
            sig.Append(key).Append(G.Ox).Append(G.Oy).Append(G.Alpha).Append('|');
            if (layer == 2) return false;
            G.Mute = false; return true;
        }
        void StaticEnd() { if (layer == 1) G.Mute = true; }

        void Sep(float x1, float y, float x2)
        {
            if (!StaticBegin("S" + x1 + "," + y + "," + x2)) return;
            G.g.DrawLine(G.Pn(Theme.Line, 1), x1, y, x2, y);
            StaticEnd();
        }

        void Panel(RectangleF r, string title, string note)
        {
            if (!StaticBegin("P" + r + title + note)) return;
            G.Card(r.X, r.Y, r.Width, r.Height, 18, Color.FromArgb(255, 40, 41, 45), Color.FromArgb(255, 21, 22, 25), Theme.A(34, Color.White), Theme.A(8, Color.White));
            if (title != null) G.BrandText(title.ToLowerInvariant(), 14.5f, Theme.WhiteHi, r.X + 20, r.Y + 13, 24, false);
            if (note != null) G.Text(note, Fonts.Sm, Theme.Dim, r.X + 18, r.Y + 13, r.Width - 36, 22, Align.R);
            StaticEnd();
        }

        void Label(string s, float x, float y) { if (!StaticBegin("L" + s + x + "," + y)) return; G.Text(s.ToLowerInvariant(), Fonts.Ui, Theme.Muted, x + 2, y, 110, 34, Align.L); StaticEnd(); }

        void Field(TextField f, float x, float y, float w)
        {
            string id = "field:" + f.Key;
            float sx = ShakeX(id);
            RectangleF r = new RectangleF(x + sx, y, w, 34);
            float h = anim.Get("h:" + id, Hot(id)), fo = anim.Get("f:" + id, focus == f, 18);
            f.Draw(r, h, fo, focus == f);
            HitField(new RectangleF(x, y, w, 34), f);
        }

        void Button(RectangleF r, string label, string style, string id, Action click) { Button(r, label, style, id, click, true, null); }
        void Button(RectangleF r, string label, string style, string id, Action click, bool enabled, string icon)
        {
            label = label.ToLowerInvariant();
            float h = anim.Get("h:" + id, Hot(id) && enabled), p = anim.Get("p:" + id, pressId == id && enabled, 26);
            float en = anim.Get("en:" + id, enabled, 12);
            float baseA = G.Alpha; G.Alpha = baseA * (0.42f + 0.58f * en);
            float k = 1 - 0.03f * p;
            float sw = r.Width * k, sh = r.Height * k, sx = r.X + (r.Width - sw) / 2, sy = r.Y + (r.Height - sh) / 2 - 1 * h * (1 - p);
            float rad = sh / 2;
            Color fg;
            switch (style)
            {
                case "primary":
                    if (h > 0.01f) for (int i = 3; i >= 1; i--) G.Fill(sx - 2 * i, sy - 2 * i, sw + 4 * i, sh + 4 * i, rad + 2 * i, Theme.A((int)(8 * h), Color.White));
                    G.Fill(sx, sy + 2, sw, sh, rad, Theme.A(60, Color.Black));
                    G.Gloss(sx, sy, sw, sh, rad, Theme.WhiteHi, Theme.Mix(Theme.Hex(0xDCDCE0), Theme.Hex(0xEDEDF0), h), Theme.WhiteHi, Theme.Hex(0xC4C4CA), 0);
                    fg = Theme.Ink;
                    break;
                case "danger":
                    G.Gloss(sx, sy, sw, sh, rad, Theme.Mix(Theme.Hex(0xD9434A), Theme.Hex(0xEC555B), h), Theme.Hex(0xA8262B), Theme.A(150, Color.White), Theme.A(30, Color.White), 50);
                    fg = Color.White;
                    break;
                case "ghost":
                    G.Fill(sx, sy, sw, sh, rad, Theme.A((int)(16 * h), Color.White));
                    fg = Theme.Mix(Theme.Muted, Theme.Text, h);
                    break;
                default:
                    G.Gloss(sx, sy, sw, sh, rad,
                        Theme.Mix(Color.FromArgb(255, 44, 45, 49), Color.FromArgb(255, 58, 59, 64), h),
                        Theme.Mix(Color.FromArgb(255, 27, 28, 31), Color.FromArgb(255, 34, 35, 39), h),
                        Theme.A((int)(95 + 70 * h), Color.White), Theme.A((int)(22 + 20 * h), Color.White), 45);
                    fg = Theme.Text;
                    break;
            }
            float age = HoverAge(id);
            if (enabled && age < 0.8f && style != "ghost")
            {
                timeBusy = true;
                G.Glint(sx, sy, sw, sh, rad, Anim.EaseOutCubic(age / 0.8f), style == "primary" ? 0 : 60);
            }
            Font f = r.Height < 36 ? Fonts.BtnSm : Fonts.Btn;
            if (icon != null)
            {
                float lw = G.Width(label, f), iw = 16, gap = 7, totalW = iw + gap + lw;
                float ix = sx + (sw - totalW) / 2;
                G.Text(icon, Fonts.IconSm, fg, ix, sy, iw, sh, Align.C);
                if (style == "secondary") G.TextAtSilver(label, f, ix + iw + gap, sy + (sh - G.LineHeight(f)) / 2);
                else G.TextAt(label, f, fg, ix + iw + gap, sy + (sh - G.LineHeight(f)) / 2);
            }
            else if (style == "secondary") G.TextAtSilver(label, f, sx + (sw - G.Width(label, f)) / 2, sy + (sh - G.LineHeight(f)) / 2);
            else G.TextAt(label, f, fg, sx + (sw - G.Width(label, f)) / 2, sy + (sh - G.LineHeight(f)) / 2);
            G.Alpha = baseA;
            if (enabled) Hit(r, id, click);
        }

        void Toggle(float x, float y, bool on, string id, Action click)
        {
            float v = anim.Get("tg:" + id, on, 17), h = anim.Get("h:" + id, Hot(id)), p = anim.Get("p:" + id, pressId == id, 26);
            const float TW = 42, TH = 22;

            G.Fill(x, y, TW, TH, 5, Theme.Mix(Theme.Mix(Theme.TrackOff, Color.FromArgb(255, 54, 55, 60), h), Theme.White, v));
            G.Stroke(x, y, TW, TH, 5, Theme.A((int)(34 * (1 - v)), Color.White), 1);
            float kw = 16 + 6 * p;
            float kx = x + 3 + (TW - 6 - kw) * v;
            G.Fill(kx, y + 3, kw, 16, 3, Theme.Mix(Theme.Muted, Theme.Ink, v));

            Hit(new RectangleF(x, y, TW, TH), id, click);
        }

        void Segmented(float x, float y, float w, string[] labels, int chosen, string id, Action<int> pick)
        {
            G.Fill(x, y, w, 34, 17, Theme.Input);
            G.Stroke(x, y, w, 34, 17, Theme.InputLine, 1);
            float segW = (w - 8) / labels.Length;
            float sx = anim.Val("seg:" + id, x + 4 + chosen * segW, 18);
            for (int i = 0; i < labels.Length; i++)
            {
                string sid = id + ":" + i;
                float px = x + 4 + i * segW;
                float h = anim.Get("h:" + sid, Hot(sid) && i != chosen);
                if (h > 0.01f) G.Fill(px, y + 4, segW, 26, 13, Theme.A((int)(13 * h), Color.White));
            }
            G.Gloss(sx, y + 4, segW, 26, 13, Color.FromArgb(255, 58, 59, 64), Color.FromArgb(255, 33, 34, 38), Theme.A(160, Color.White), Theme.A(40, Color.White), 60);
            for (int i = 0; i < labels.Length; i++)
            {
                string sid = id + ":" + i;
                float px = x + 4 + i * segW;
                float h = anim.Get("h:" + sid, Hot(sid));
                float cover = Math.Max(0, 1 - Math.Abs(sx - px) / segW);
                if (cover > 0.5f) G.TextSilver(labels[i].ToLowerInvariant(), Fonts.BtnSm, px, y + 4, segW, 26, Align.C);
                else G.Text(labels[i].ToLowerInvariant(), Fonts.Sm, Theme.Mix(Theme.Hex(0x9A9AA0), Theme.Hex(0xD4D4D8), h), px, y + 4, segW, 26, Align.C);
                int idx = i;
                Hit(new RectangleF(px, y + 4, segW, 26), sid, () => pick(idx));
            }
        }

        void Section(string s, float x, float y) { if (!StaticBegin("T" + s + x + "," + y)) return; G.BrandText(s.ToLowerInvariant(), 14.5f, Theme.WhiteHi, x, y - 2, 24, false); StaticEnd(); }
        void Caps(string s, float x, float y) { if (!StaticBegin("C" + s + x + "," + y)) return; G.Text(s, Fonts.Caps, Theme.Dim, x, y, 300, 20, Align.L); StaticEnd(); }

        GraphicsPath wordPath; string wordKey;
        float Wordmark(string s, float x, float cy)
        {
            string key = s + x + "," + cy;
            if (wordKey != key)
            {
                if (wordPath != null) wordPath.Dispose();
                wordPath = new GraphicsPath();
                float cx = x;
                FontStyle st = Fonts.BrandFamily.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular;
                foreach (char ch in s)
                {
                    using (GraphicsPath cp = new GraphicsPath())
                    {
                        cp.AddString(ch.ToString(), Fonts.BrandFamily, (int)st, 24f, new PointF(0, 0), G.Typo);
                        RectangleF b = cp.GetBounds();
                        using (Matrix m = new Matrix())
                        {
                            m.Translate(cx - b.X * 1.18f, cy - b.Y - b.Height / 2);
                            m.Scale(1.18f, 1);
                            cp.Transform(m);
                        }
                        wordPath.AddPath(cp, false);
                        cx += b.Width * 1.18f + 3f;
                    }
                }
                wordKey = key;
                wordEnd = cx;
            }
            if (!G.Mute && G.Alpha > 0)
            {
                G.g.FillPath(G.Br(Theme.WhiteHi), wordPath);
                using (Pen pn = new Pen(G.Ca(Theme.WhiteHi), 1.9f)) { pn.LineJoin = LineJoin.Round; G.g.DrawPath(pn, wordPath); }
            }
            return wordEnd;
        }
        float wordEnd;

        void DrawMark(float x, float y, float w, Color c)
        {
            float s = w / 100f;
            Func<float, float, bool, PointF> P = (px, py, m) => new PointF(x + (m ? 100 - px : px) * s, y + py * s);
            using (GraphicsPath eye = new GraphicsPath(FillMode.Alternate))
            {
                foreach (bool m in new[] { false, true })
                {
                    eye.StartFigure();
                    eye.AddBezier(P(2, 3, m), P(6, 30, m), P(20, 52, m), P(44, 53, m));
                    eye.AddBezier(P(44, 53, m), P(49, 53, m), P(50, 46, m), P(47, 38, m));
                    eye.AddBezier(P(47, 38, m), P(40, 20, m), P(22, 9, m), P(2, 3, m));
                    eye.CloseFigure();
                    eye.StartFigure();
                    eye.AddBezier(P(19, 22, m), P(27, 26, m), P(36, 33, m), P(38, 45, m));
                    eye.AddBezier(P(38, 45, m), P(29, 44, m), P(20, 36, m), P(19, 22, m));
                    eye.CloseFigure();
                }
                if (!G.Mute) G.g.FillPath(G.Br(c), eye);
            }
        }

        void DrawPresence()
        {
            RectangleF app = new RectangleF(CX1, Top, CW, 140), text = new RectangleF(CX1, 220, CW, 212);
            RectangleF img = new RectangleF(CX2, Top, CW, 216), btn = new RectangleF(CX2, 296, CW, 136);
            RectangleF bar = new RectangleF(CX1, 444, CW * 2 + 12, 64);

            Grp(0, () =>
            {
                Panel(app, "Application", null);
                Label("App ID", app.X + 16, app.Y + 44);
                float lh = anim.Get("h:link:portal", Hot("link:portal"));
                G.Fill(app.X + 66, app.Y + 52, 18, 18, 9, Theme.A((int)(16 + 30 * lh), Color.White));
                G.Text("?", Fonts.Xs, Theme.Mix(Theme.Muted, Theme.WhiteHi, lh), app.X + 66, app.Y + 52, 18, 18, Align.C);
                Hit(new RectangleF(app.X + 64, app.Y + 50, 22, 22), "link:portal", () => OpenUrl("https://discord.com/developers/applications"), "get ur id in the discord developer portal");
                float eh = anim.Get("h:eye", Hot("eye")), ep = anim.Get("p:eye", pressId == "eye", 26);
                G.Fill(app.X + 88 + ep, app.Y + 52 + ep, 18 - 2 * ep, 18 - 2 * ep, 9, Theme.A((int)(16 + 30 * eh), Color.White));
                G.Text(cfg.HideId ? "\uED1A" : "\uE890", Fonts.IconXs, Theme.Mix(Theme.Muted, Theme.WhiteHi, eh), app.X + 88, app.Y + 52, 18, 18, Align.C);
                Hit(new RectangleF(app.X + 86, app.Y + 50, 22, 22), "eye", () => { cfg.HideId = !cfg.HideId; tfId.Blur = cfg.HideId; Store.SaveSettings(cfg); Toast(cfg.HideId ? "app id hidden" : "app id visible", Theme.Idle); overlayDirty = true; }, cfg.HideId ? "show app id" : "hide app id");
                Field(tfId, app.X + 128, app.Y + 44, CW - 144);
                Segmented(app.X + 16, app.Y + 92, app.Width - 32, Preset.TypeNames, draft.Type, "type", i => { draft.Type = i; overlayDirty = true; });
            });
            Grp(1, () =>
            {
                Panel(img, "Images", null);
                Label("Large image", img.X + 16, img.Y + 44); Field(tfLarge, img.X + 128, img.Y + 44, CW - 144);
                Label("Large hover", img.X + 16, img.Y + 86); Field(tfLargeText, img.X + 128, img.Y + 86, CW - 144);
                Label("Small image", img.X + 16, img.Y + 128); Field(tfSmall, img.X + 128, img.Y + 128, CW - 144);
                Label("Small hover", img.X + 16, img.Y + 170); Field(tfSmallText, img.X + 128, img.Y + 170, CW - 144);
            });
            Grp(2, () => DrawProfile(CX3 + (CW - 340) / 2, Top, PreviewDraft(), true, "pv"));
            Grp(3, () =>
            {
                Panel(text, "Text", null);
                Label("Details", text.X + 16, text.Y + 44); Field(tfDetails, text.X + 128, text.Y + 44, CW - 144);
                Label("State", text.X + 16, text.Y + 86); Field(tfState, text.X + 128, text.Y + 86, CW - 144);
                Action flip = () => { draft.Timer = !draft.Timer; overlayDirty = true; };
                Toggle(text.X + 18, text.Y + 148, draft.Timer, "timer", flip);
                float th = anim.Get("h:timerlbl", Hot("timerlbl"));
                G.Text("show elapsed time", Fonts.Ui, Theme.Mix(Theme.Muted, Theme.Text, 0.6f + 0.4f * th), text.X + 72, text.Y + 144, 200, 30, Align.L);
                Hit(new RectangleF(text.X + 68, text.Y + 148, 130, 22), "timerlbl", flip);
            });
            Grp(4, () =>
            {
                Panel(btn, "Buttons", null);
                Label("Button 1", btn.X + 16, btn.Y + 44); Field(tfB1, btn.X + 96, btn.Y + 44, 92); Field(tfU1, btn.X + 194, btn.Y + 44, CW - 210);
                Label("Button 2", btn.X + 16, btn.Y + 86); Field(tfB2, btn.X + 96, btn.Y + 86, 92); Field(tfU2, btn.X + 194, btn.Y + 86, CW - 210);
            });
            Grp(5, () =>
            {
                Panel(bar, null, null);
                string name = active != null ? active.Name : "No config yet";
                float nw = (float)Math.Ceiling(G.Width(name, Fonts.Semi));
                float cw = Math.Min(200, 46 + nw + 14 + 18);
                float ch = anim.Get("h:chip", Hot("chip")), cp = anim.Get("p:chip", pressId == "chip", 26);
                float cy = bar.Y + 15;
                G.Fill(bar.X + 14 + cp, cy + cp, cw - 2 * cp, 34 - 2 * cp, 17, Theme.A((int)(10 + 12 * ch), Color.White));
                float chipLive = anim.Get("chip:live", IsLive, 10);
                G.Stroke(bar.X + 14, cy, cw, 34, 17, Theme.Mix(Theme.A((int)(24 + 40 * ch), Color.White), Theme.Good, chipLive), 1f + 0.5f * chipLive);
                G.Text("", Fonts.IconSm, Theme.Muted, bar.X + 24, cy, 16, 34, Align.C);
                G.Text(name, Fonts.Semi, Theme.Text, bar.X + 46, cy, cw - 46 - 18, 34, Align.L);
                float dirtyA = anim.Get("dirty", Dirty, 12);
                G.Ellipse(bar.X + 14 + cw - 15 - 2.5f * dirtyA + 2.5f, cy + 17 - 2.5f * dirtyA, 5 * dirtyA, 5 * dirtyA, Theme.White);
                Hit(new RectangleF(bar.X + 14, cy, cw, 34), "chip", () => SwitchPage("configs"), Dirty ? "unsaved changes" : "open configs");

                float sx = bar.X + 14 + cw + 16, sw = bar.Width - (sx - bar.X) - 14 - 176 - 10 - 104 - 14;
                float st = (float)(now - statusAt);
                float sp = st < 0.4f ? Anim.EaseOutCubic(st / 0.4f) : 1f;
                if (sp < 1) timeBusy = true;
                if (sp < 1 && prevStatus != "")
                {
                    float ba = G.Alpha; G.Alpha = ba * (1 - sp);
                    G.TextWrap(prevStatus.ToLowerInvariant(), Fonts.Sm, prevStatusColor == Theme.Bad ? Theme.Hex(0xFF8A8D) : Theme.Muted, sx, bar.Y + 8 - 8 * sp, sw, 48);
                    G.Alpha = ba;
                }
                {
                    float ba = G.Alpha; G.Alpha = ba * sp;
                    float lines = G.Width(statusText, Fonts.Sm) > sw ? 2 : 1;
                    float ty = bar.Y + (64 - lines * 16) / 2 - 1 + 8 * (1 - sp);
                    G.TextWrap(statusText.ToLowerInvariant(), Fonts.Sm, statusColor == Theme.Bad ? Theme.Hex(0xFF8A8D) : Theme.Muted, sx, ty, sw, 40);
                    G.Alpha = ba;
                }
                bool on = rpc.Info.Status != "off";
                Button(new RectangleF(bar.Right - 14 - 176 - 10 - 104, bar.Y + 13, 104, 38), "Clear", "secondary", "btn:clear", ClearPresence, on, null);
                Button(new RectangleF(bar.Right - 14 - 176, bar.Y + 13, 176, 38), IsLive && !Dirty ? "Update presence" : "Update presence", "primary", "btn:update", ApplyPresence, true, null);
            });
        }

        void DrawConfigs()
        {
            const float statH = 112, btnY = Top + statH + 10, listY = btnY + 48;
            RectangleF stat = new RectangleF(CX1, Top, CW, statH);
            RectangleF list = new RectangleF(CX1, listY, CW, H - 16 - listY), det = new RectangleF(CX2, Top, CW, H - Top - 16);
            Grp(0, () =>
            {
                DrawConfigStat(stat);
                float bw = (CW - 10) / 2;
                Button(new RectangleF(CX1, btnY, bw, 38), "New", "secondary", "btn:new", NewPreset, true, "");
                Button(new RectangleF(CX1 + bw + 10, btnY, bw, 38), importMode ? "Close" : "Import", "secondary", "btn:import", () =>
                {
                    importMode = !importMode; importError = null;
                    if (importMode) { SetFocus(tfImport); tfImport.SelectAll(); } else SetFocus(null);
                }, true, importMode ? "" : "");
            });
            Grp(1, () => DrawConfigList(list));
            Grp(2, () =>
            {
                float m = anim.Get("impmode", importMode, 15);
                float ba = G.Alpha;
                if (m < 0.999f) { G.Alpha = ba * (1 - m); bool nr = noRegions; noRegions = nr || importMode; G.Push(-14 * m, 0); DrawConfigDetail(det); G.Pop(-14 * m, 0); noRegions = nr; }
                if (m > 0.001f) { G.Alpha = ba * m; bool nr = noRegions; noRegions = nr || !importMode; G.Push(14 * (1 - m), 0); DrawImport(det); G.Pop(14 * (1 - m), 0); noRegions = nr; }
                G.Alpha = ba;
            });
            Grp(3, () =>
            {
                Preset p = sel ?? PreviewDraft();
                if (sel == active && sel != null) p = PreviewDraft();
                DrawProfile(CX3 + (CW - 340) / 2, Top, p, true, "cv");
            });
        }

        void DrawConfigStat(RectangleF r)
        {
            Panel(r, null, null);
            G.Text("saved configs", Fonts.Sm, Theme.Hex(0x9A9AA0), r.X + 22, r.Y + 14, 200, 20, Align.L);
            G.BrandText(presets.Count.ToString(), 40f, Theme.WhiteHi, r.X + 20, r.Y + 36, 44, true);
            string sub = active == null ? "none in use yet" : (IsLive ? "live with " : "using ") + active.Name;
            G.Text(sub, Fonts.Ui, Theme.Hex(0x9A9AA0), r.X + 22, r.Y + 80, r.Width - 44, 22, Align.L);
            bool live = IsLive;
            string chip = live ? "live" : "off";
            float cw = G.Width(chip, Fonts.BtnSm) + 34;
            float cx = r.Right - 20 - cw, cy = r.Y + 16;
            G.Card(cx, cy, cw, 26, 13, Color.FromArgb(255, 44, 45, 49), Color.FromArgb(255, 30, 31, 34), Theme.A(40, Color.White), Theme.A(10, Color.White));
            G.Ellipse(cx + 12, cy + 9, 8, 8, live ? Theme.Good : Theme.Dim);
            G.Text(chip, Fonts.BtnSm, live ? Theme.WhiteHi : Theme.Muted, cx + 26, cy, cw - 26, 26, Align.L);
        }

        void DrawConfigList(RectangleF r)
        {
            Panel(r, "your configs", null);
            float ly = r.Y + 48, lh = r.Bottom - 10 - ly;
            listRect = new RectangleF(r.X + 8 + G.Ox, ly + G.Oy, r.Width - 16, lh);
            if (presets.Count == 0)
            {
                G.Text("", Fonts.IconLg, Theme.Dim, r.X, ly + 40, r.Width, 30, Align.C);
                G.TextWrap("no configs yet. press new to save whats on the presence tab.", Fonts.Sm, Theme.Dim, r.X + 40, ly + 78, r.Width - 80, 60);
                return;
            }
            const float rowH = 54, step = 60;
            float contentH = presets.Count * step - 6;
            scrollMax = Math.Max(0, contentH - lh);
            scrollTarget = Math.Max(0, Math.Min(scrollMax, scrollTarget));
            float scroll = anim.Val("cfgscroll", scrollTarget, 16);

            GraphicsState st = G.g.Save();
            G.g.SetClip(new RectangleF(r.X + 1, ly, r.Width - 2, lh));
            for (int i = 0; i < presets.Count; i++)
            {
                Preset p = presets[i];
                string key = p.GetHashCode().ToString();
                float y = anim.Val("row:" + key, i * step, 15);
                float ra = anim.From("rowa:" + key, 0, 1, 11);
                float ry = ly + y - scroll + (1 - ra) * 10;
                if (ry > ly + lh || ry + rowH < ly) continue;
                string id = "cfg:" + key;
                bool isSel = p == sel, isAct = p == active;
                float h = anim.Get("h:" + id, Hot(id)), s = anim.Get("sel:" + id, isSel, 16), a = anim.Get("act:" + id, isAct, 12), pr = anim.Get("p:" + id, pressId == id, 26);
                float ba = G.Alpha; G.Alpha = ba * ra;
                RectangleF row = new RectangleF(r.X + 12 + pr, ry + pr, r.Width - 24 - 2 * pr, rowH - 2 * pr);
                if (s > 0.5f) G.Gloss(row.X, row.Y, row.Width, row.Height, 20, Color.FromArgb(255, 52, 53, 58), Color.FromArgb(255, 31, 32, 36), Theme.A((int)(150 * s), Color.White), Theme.A(36, Color.White), 50);
                else G.Card(row.X, row.Y, row.Width, row.Height, 20, Theme.Mix(Color.FromArgb(255, 37, 38, 42), Color.FromArgb(255, 48, 49, 54), h), Color.FromArgb(255, 27, 28, 31), Theme.A((int)(22 + 22 * h), Color.White), Theme.A(6, Color.White));
                float ix = row.X + 12, iy = row.Y + (row.Height - 30) / 2;
                G.Card(ix, iy, 30, 30, 15, Color.FromArgb(255, 58, 59, 64), Color.FromArgb(255, 36, 37, 41), Theme.A(50, Color.White), Theme.A(12, Color.White));
                G.Text("", Fonts.IconSm, isAct ? Theme.WhiteHi : Theme.Muted, ix, iy, 30, 30, Align.C);
                float runA = anim.Get("run:" + id, IsLive && isAct, 10);
                if (runA > 0.01f) G.Stroke(row.X, row.Y, row.Width, row.Height, 20, Theme.A((int)(230 * runA), Theme.Good), 1.6f);
                float tx = ix + 42 + 3 * h;
                if (s > 0.5f) G.TextSilver(p.Name, Fonts.Semi, tx, row.Y + 8, row.Width - 130, 20, Align.L);
                else G.Text(p.Name, Fonts.Semi, Theme.Text, tx, row.Y + 8, row.Width - 130, 20, Align.L);
                G.Text(p.Summary().ToLowerInvariant(), Fonts.Sm, Theme.Hex(0x9A9AA0), tx, row.Y + 27, row.Width - (tx - row.X) - 14, 18, Align.L);
                if (a > 0.01f)
                {
                    string tag = IsLive && isAct ? "live" : "active";
                    float tw = G.Width(tag, Fonts.Xs) + 16;
                    float tba = G.Alpha; G.Alpha = tba * a;
                    G.Fill(row.Right - tw - 12, row.Y + 10, tw, 20, 10, IsLive && isAct ? Theme.A(40, Theme.Good) : Theme.A(26, Color.White));
                    G.Text(tag, Fonts.Xs, IsLive && isAct ? Theme.Good : Theme.Text, row.Right - tw - 12, row.Y + 10, tw, 20, Align.C);
                    G.Alpha = tba;
                }
                G.Alpha = ba;
                Preset pp = p;
                RectangleF hit = RectangleF.Intersect(new RectangleF(r.X + 12, ry, r.Width - 24, rowH), new RectangleF(r.X, ly, r.Width, lh));
                if (hit.Height > 4) Hit(hit, id, () => { Select(pp); if (importMode) { importMode = false; SetFocus(null); } }, null);
            }
            G.g.Restore(st);
            if (scrollMax > 0)
            {
                float vis = lh / contentH, th = Math.Max(30, lh * vis), ty = ly + (lh - th) * (scroll / scrollMax);
                float sh = anim.Get("h:scroll", listRect.Contains(mouse));
                G.Fill(r.Right - 8, ty, 3, th, 1.5f, Theme.A((int)(40 + 70 * sh), Color.White));
            }
        }

        void KvRow(float x, float w, ref float y, string label, string value)
        {
            G.Card(x, y, w, 38, 19, Color.FromArgb(255, 37, 38, 42), Color.FromArgb(255, 27, 28, 31), Theme.A(22, Color.White), Theme.A(6, Color.White));
            G.Text(label, Fonts.Sm, Theme.Hex(0x9A9AA0), x + 14, y, 100, 38, Align.L);
            G.Text(value, Fonts.Semi, Theme.WhiteHi, x + 100, y, w - 114, 38, Align.R);
            y += 44;
        }

        void DrawConfigDetail(RectangleF r)
        {
            if (sel == null)
            {
                Panel(r, "Config", null);
                G.TextWrap("Select a config on the left, or press New to save your current presence as one.", Fonts.Ui, Theme.Muted, r.X + 20, r.Y + 52, r.Width - 40, 60);
                return;
            }
            bool isAct = sel == active;
            Panel(r, "Config", null);
            Label("Name", r.X + 16, r.Y + 44);
            Field(tfName, r.X + 80, r.Y + 44, r.Width - 96);

            AppInfo info = web.App(sel.Id);
            string appName = sel.Id == "" ? "No Application ID" : info != null && !string.IsNullOrEmpty(info.Name) ? info.Name : sel.Id;
            if (cfg.HideId && appName == sel.Id) appName = "hidden";
            string[][] rows = {
                new[] { "App", appName },
                new[] { "Activity", Preset.TypeVerbs[sel.Type].ToLowerInvariant() + (sel.Timer ? " · timer" : "") },
                new[] { "Details", sel.Details == "" ? "—" : sel.Details },
                new[] { "State", sel.State == "" ? "—" : sel.State },
                new[] { "Buttons", ((sel.B1 != "" ? 1 : 0) + (sel.B2 != "" ? 1 : 0)).ToString() },
            };
            float y = r.Y + 90;
            foreach (string[] row in rows) { if (row[0] != "State") KvRow(r.X + 16, r.Width - 32, ref y, row[0].ToLowerInvariant(), row[1]); }
            bool inUse = isAct && !Dirty;
            Button(new RectangleF(r.X + 16, r.Y + 270, r.Width - 32, 38), inUse ? (IsLive ? "On your profile" : "In the editor") : "Use this config", "primary", "btn:use", () => UsePreset(sel), !inUse, inUse ? "" : "");
            bool armedO = now - armedOverwriteAt < 3;
            if (armedO) timeBusy = true;
            Button(new RectangleF(r.X + 16, r.Y + 316, r.Width - 32, 36), armedO ? "Click again to replace it" : (isAct ? "Save editor changes" : "Save the editor into this"), armedO ? "danger" : "secondary", "btn:over", () => OverwritePreset(sel), !isAct || Dirty, "");
            float hw = (r.Width - 32 - 8) / 2;
            bool armedD = now - armedDeleteAt < 3;
            if (armedD) timeBusy = true;
            Button(new RectangleF(r.X + 16, r.Y + 360, hw, 36), "Duplicate", "secondary", "btn:dup", () => DuplicatePreset(sel), true, "");
            Button(new RectangleF(r.X + 16 + hw + 8, r.Y + 360, hw, 36), armedD ? "Sure? Click" : "Delete", armedD ? "danger" : "secondary", "btn:del", () => DeletePreset(sel), true, "");

            Button(new RectangleF(r.X + 16, r.Y + 404, hw, 36), "Copy code", "secondary", "btn:code", () => CopyShareCode(sel), true, "");
            Button(new RectangleF(r.X + 16 + hw + 8, r.Y + 404, hw, 36), "Export file", "secondary", "btn:export", () => ExportPreset(sel), true, "");
        }

        void DrawImport(RectangleF r)
        {
            Panel(r, "Import a config", null);
            G.Text("Paste a share code or a GitHub link.", Fonts.Ui, Theme.Hex(0x9A9AA0), r.X + 18, r.Y + 44, r.Width - 36, 22, Align.L);
            Field(tfImport, r.X + 16, r.Y + 76, r.Width - 32);
            Button(new RectangleF(r.X + 16, r.Y + 124, r.Width - 32, 36), importBusy ? "Downloading..." : "Import", "primary", "btn:doimport", ImportFromField, !importBusy, "");
            Button(new RectangleF(r.X + 16, r.Y + 168, r.Width - 32, 34), "Choose a file...", "secondary", "btn:importfile", ImportFromFile, !importBusy, "");
            Button(new RectangleF(r.X + 16, r.Y + 210, r.Width - 32, 34), "Cancel", "ghost", "btn:cancelimport", () => { importMode = false; importError = null; SetFocus(null); });
            if (importBusy) { timeBusy = true; Spinner(r.X + r.Width / 2, r.Y + 272); }
            if (importError != null)
            {
                float e = anim.From("imperr:" + importError.GetHashCode(), 0, 1, 14);
                float ba = G.Alpha; G.Alpha = ba * e;
                G.Fill(r.X + 16, r.Y + 258 + 6 * (1 - e), r.Width - 32, 54, 7, Theme.A(26, Theme.Bad));
                G.Stroke(r.X + 16, r.Y + 258 + 6 * (1 - e), r.Width - 32, 54, 7, Theme.A(70, Theme.Bad), 1);
                G.TextWrap(importError, Fonts.Sm, Theme.Hex(0xFF8A8D), r.X + 28, r.Y + 267 + 6 * (1 - e), r.Width - 56, 40);
                G.Alpha = ba;
            }
        }

        void Spinner(float cx, float cy)
        {
            if (G.Mute) return;
            float a = (float)(now * 360 % 360);
            using (Pen p = new Pen(G.Ca(Theme.Text), 2f)) { p.StartCap = p.EndCap = LineCap.Round; G.g.DrawArc(p, cx - 9, cy - 9, 18, 18, a, 100); }
            using (Pen p = new Pen(G.Ca(Theme.A(40, Color.White)), 2f)) G.g.DrawEllipse(p, cx - 9, cy - 9, 18, 18);
        }

        void Heading(string title, string sub, float x, float y)
        {
            if (!StaticBegin("H" + title + sub + x + "," + y)) return;
            G.BrandText(title.ToLowerInvariant(), 27f, Theme.WhiteHi, x, y, 32, true);
            G.Text(sub.ToLowerInvariant(), Fonts.Ui, Theme.Hex(0x9A9AA0), x, y + 38, 700, 20, Align.L);
            StaticEnd();
        }

        void DrawPreviewPage()
        {
            RectangleF r = new RectangleF(16, Top, 400, H - Top - 16);
            Grp(0, () =>
            {
                Panel(r, null, null);
                Heading("Preview", "How others see your profile on Discord.", r.X + 22, r.Y + 20);
                float bw = (r.Width - 44 - 10) / 2;
                Button(new RectangleF(r.X + 22, r.Y + 96, bw, 40), "Save screenshot", "primary", "btn:save", () => ExportPreview(false), true, "");
                Button(new RectangleF(r.X + 32 + bw, r.Y + 96, bw, 40), "Copy image", "secondary", "btn:copy", () => ExportPreview(true), true, "");
                Sep(r.X + 22, r.Y + 156, r.Right - 22);
                Section("Status", r.X + 22, r.Y + 176);

                RpcInfo ri = rpc.Info;
                string lbl; Color dot; StatusLabel(ri, out lbl, out dot);
                float y = r.Y + 204;
                Preset pv = PreviewDraft();
                AppInfo pinfo = web.App(pv.Id);
                string appName = pinfo != null && !string.IsNullOrEmpty(pinfo.Name) ? pinfo.Name : "your app";
                StatRow(r, ref y, "activity", Preset.TypeVerbs[pv.Type].ToLowerInvariant() + " " + appName, Color.Empty);
                DiscordUser u = ri.User;
                RectangleF ar = new RectangleF(r.X + 14, y, r.Width - 28, 42);
                G.Card(ar.X, ar.Y, ar.Width, ar.Height, 21, Color.FromArgb(255, 37, 38, 42), Color.FromArgb(255, 27, 28, 31), Theme.A(22, Color.White), Theme.A(6, Color.White));
                G.Text("account", Fonts.Sm, Theme.Hex(0x9A9AA0), ar.X + 14, ar.Y, 120, ar.Height, Align.L);
                if (u != null)
                {
                    float nw = Math.Min(170, G.Width(u.Display, Fonts.Semi));
                    float nx = ar.Right - 14 - nw;
                    G.Text(u.Display, Fonts.Semi, Theme.WhiteHi, nx, ar.Y, nw + 4, ar.Height, Align.L);
                    ShapedImage(u.AvatarUrl, nx - 32, ar.Y + 10, 22, 22, 0, true, Theme.DPh);
                }
                else G.Text("not loaded yet", Fonts.Ui, Theme.Muted, ar.X, ar.Y, ar.Width - 14, ar.Height, Align.R);
                y += 50;
                StatRow(r, ref y, "config", active != null ? active.Name : "none yet", Color.Empty);
                StatRow(r, ref y, "details", pv.Details.Trim() != "" ? pv.Details.Trim() : "none", Color.Empty);
                string since = IsLive && startTime != 0 ? Elapsed(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - startTime) : "not live";
                StatRow(r, ref y, "live for", since, Color.Empty);

            });
            Grp(1, () =>
            {
                Preset p = PreviewDraft();
                float phh = ProfileHeight(p);
                float areaX = r.Right, areaW = W - areaX;
                DrawProfile(areaX + (areaW - 340) / 2, Top + ((H - Top - 16) - phh) / 2, p, true, "pp");
            });
        }

        void StatRow(RectangleF r, ref float y, string label, string value, Color dot)
        {
            RectangleF rr = new RectangleF(r.X + 14, y, r.Width - 28, 42);
            G.Card(rr.X, rr.Y, rr.Width, rr.Height, 21, Color.FromArgb(255, 37, 38, 42), Color.FromArgb(255, 27, 28, 31), Theme.A(22, Color.White), Theme.A(6, Color.White));
            G.Text(label, Fonts.Sm, Theme.Hex(0x9A9AA0), rr.X + 14, rr.Y, 120, rr.Height, Align.L);
            float vw = Math.Min(rr.Width - 150, G.Width(value, Fonts.Semi));
            float vx = rr.Right - 14 - vw;
            G.Text(value, Fonts.Semi, Theme.WhiteHi, vx, rr.Y, vw + 4, rr.Height, Align.L);
            if (!dot.IsEmpty) G.Ellipse(vx - 16, rr.Y + rr.Height / 2 - 4, 8, 8, dot);
            y += 50;
        }
        static readonly string[][] Changes = {
            new[] { "v1.3.1", "share safe",
                "shared configs dont include ur app id anymore",
                "imports use ur own app id automaticly",
                "eye button to blur ur app id (for streams)" },
            new[] { "v1.3.0", "safe n sound",
                "split into a backend n a frontend",
                "every link n config gets checked first",
                "terms + privacy policy in settings",
                "rounder buttons everywhere" },
            new[] { "v1.2.4", "last touches",
                "running config gets a green outline now",
                "preview shows ur activity n details",
                "fixed open folder not opening lol",
                "all the small text is lowercase now" },
            new[] { "v1.2.3", "configs glow up",
                "configs tab looks like lynx now",
                "big silver number for ur saved configs",
                "text is way crisper, no more pixel mess" },
            new[] { "v1.2.2", "rounder + silver",
                "input boxes r rounded now",
                "silver fade on everything, g's too lol",
                "preview tab shows ur status n account",
                "new app icon, no backround" },
            new[] { "v1.2.1", "polish pass",
                "titles r in the lanx font now",
                "cards are rounder + fade light to dark",
                "live dot finaly lines up w its radar",
                "removed the ctrl+1-5 shortcuts" },
        };
        float ChangeCardHeight(string[] c)
        {
            float y = 64;
            for (int k = 2; k < c.Length; k++) y += G.Width(c[k], Fonts.Ui) > CW - 56 ? 44 : 28;
            return y + 10;
        }

        void ChangeCard(RectangleF r, string[] c, bool latest)
        {
            Panel(r, null, null);
            float vw = G.Width(c[0], Fonts.Semi) + 26;
            G.Gloss(r.X + 18, r.Y + 18, vw, 28, 14, Color.FromArgb(255, 58, 59, 64), Color.FromArgb(255, 33, 34, 38), Theme.A(160, Color.White), Theme.A(40, Color.White), 60);
            G.Text(c[0], Fonts.Semi, Theme.WhiteHi, r.X + 18, r.Y + 18, vw, 28, Align.C);
            float tw = G.BrandText(c[1], 15f, Theme.WhiteHi, r.X + 30 + vw, r.Y + 18, 28, false);
            if (latest)
            {
                float lw = G.Width("latest", Fonts.Xs) + 18;
                G.Fill(r.X + 40 + vw + tw, r.Y + 23, lw, 18, 9, Theme.A(40, Theme.Good));
                G.Text("latest", Fonts.Xs, Theme.Good, r.X + 40 + vw + tw, r.Y + 23, lw, 18, Align.C);
            }
            float y = r.Y + 62;
            for (int k = 2; k < c.Length; k++)
            {
                G.Ellipse(r.X + 22, y + 8, 5, 5, latest ? Theme.WhiteHi : Theme.Dim);
                G.TextWrap(c[k], Fonts.Ui, Theme.Hex(0xB4B4BA), r.X + 36, y, r.Width - 56, 40);
                y += G.Width(c[k], Fonts.Ui) > r.Width - 56 ? 44 : 28;
            }
        }

        void DrawChangelog()
        {
            Grp(0, () => { G.ClearOk = false; Heading("changelog", "whats new in lanx rpc", CX1 + 4, Top + 2); G.ClearOk = true; });
            float cy = Top + 70, ch = H - 16 - cy;
            for (int col = 0; col < 3; col++)
            {
                int a = col * 2, b = a + 1;
                if (a >= Changes.Length) break;
                float cx = col == 0 ? CX1 : col == 1 ? CX2 : CX3;
                Grp(1 + col, () =>
                {
                    if (b >= Changes.Length) { ChangeCard(new RectangleF(cx, cy, CW, ch), Changes[a], a == 0); return; }
                    float h1 = ChangeCardHeight(Changes[a]);
                    ChangeCard(new RectangleF(cx, cy, CW, h1), Changes[a], a == 0);
                    ChangeCard(new RectangleF(cx, cy + h1 + 10, CW, ch - h1 - 10), Changes[b], false);
                });
            }
        }
        string legalDoc; float legalScrollTarget, legalScrollMax;
        RectangleF legalRect;

        void OpenLegal(string doc) { legalDoc = doc; legalScrollTarget = 0; anim.Set("legalscroll", 0); overlayDirty = true; }
        void CloseLegal() { legalDoc = null; overlayDirty = true; }

        void DrawSettingsPage()
        {
            float m = anim.Get("legal", legalDoc != null, 14);
            bool nr = noRegions;
            noRegions = nr || legalDoc != null;
            DrawSettings();
            noRegions = nr;
            if (m > 0.01f && (legalDoc != null || lastLegal != null)) DrawLegal(m, legalDoc ?? lastLegal);
            if (legalDoc != null) lastLegal = legalDoc;
            else if (m <= 0.01f) lastLegal = null;
        }
        string lastLegal;

        void DrawLegal(float m, string doc)
        {
            float ba = G.Alpha; G.Alpha = ba * m;
            float dy = 14 * (1 - m);
            RectangleF r = new RectangleF(16, Top + dy, W - 32, H - Top - 16);
            G.Card(r.X, r.Y, r.Width, r.Height, 18, Color.FromArgb(255, 40, 41, 45), Color.FromArgb(255, 21, 22, 25), Theme.A(34, Color.White), Theme.A(8, Color.White));
            List<Legal.Block> blocks = Legal.Get(doc);
            string title = blocks.Count > 0 && blocks[0].Kind == Legal.Kind.Title ? blocks[0].Text : doc;
            G.BrandText(title.ToLowerInvariant(), 24f, Theme.WhiteHi, r.X + 28, r.Y + 20, 32, true);
            Button(new RectangleF(r.Right - 28 - 110, r.Y + 20, 110, 34), "back", "secondary", "btn:legalback", CloseLegal, true, "");
            Button(new RectangleF(r.Right - 28 - 110 - 10 - 120, r.Y + 20, 120, 34), doc == "terms" ? "privacy" : "terms", "ghost", "btn:legalswap", () => OpenLegal(doc == "terms" ? "privacy" : "terms"));

            float top = r.Y + 70, viewH = r.Bottom - 16 - top, tw = r.Width - 80;
            legalRect = new RectangleF(r.X + G.Ox, top + G.Oy, r.Width, viewH);
            float scroll = anim.Val("legalscroll", legalScrollTarget, 16);
            GraphicsState st = G.g.Save();
            G.g.SetClip(new RectangleF(r.X + 2, top, r.Width - 4, viewH));
            float y = top - scroll;
            for (int i = 0; i < blocks.Count; i++)
            {
                Legal.Block b = blocks[i];
                if (b.Kind == Legal.Kind.Title) continue;
                if (b.Kind == Legal.Kind.Heading)
                {
                    y += 10;
                    G.BrandText(b.Text.ToLowerInvariant(), 14.5f, Theme.WhiteHi, r.X + 30, y, 24, true);
                    y += 30;
                    continue;
                }
                float x = r.X + 30, w = tw;
                if (b.Kind == Legal.Kind.Bullet) { G.Ellipse(x + 2, y + 8, 5, 5, Theme.Hex(0x9A9AA0)); x += 16; w -= 16; }
                float h = G.WrapHeight(b.Text, Fonts.Ui, w);
                G.TextWrap(b.Text, Fonts.Ui, Theme.Hex(0xB4B4BA), x, y, w, h + 4);
                y += h + (b.Kind == Legal.Kind.Bullet ? 6 : 12);
            }
            G.g.Restore(st);
            float content = y + scroll - top;
            legalScrollMax = Math.Max(0, content - viewH);
            if (legalScrollMax > 0)
            {
                float th = Math.Max(30, viewH * viewH / content), ty = top + (viewH - th) * (scroll / legalScrollMax);
                G.Fill(r.Right - 12, ty, 3, th, 1.5f, Theme.A(80, Color.White));
            }
            G.Alpha = ba;
        }
        void DrawSettings()
        {
            float colW = (W - 32 - 12) / 2f;
            RectangleF left = new RectangleF(16, Top, colW, H - Top - 16), right = new RectangleF(16 + colW + 12, Top, colW, H - Top - 16);
            Grp(0, () =>
            {
                Panel(left, null, null);
                float y = left.Y + 14;
                Section("General", left.X + 22, y + 3); y += 34;
                Row(left, ref y, "", "start with windows", "Opens quietly in the tray when you sign in, presence on.", "startup", StartupOn, ToggleStartup);
                Row(left, ref y, "", "keep running when closed", "Closing hides Lanx in the tray. Your presence stays on.", "tray", cfg.CloseToTray, () => { cfg.CloseToTray = !cfg.CloseToTray; Store.SaveSettings(cfg); overlayDirty = true; });
                Row(left, ref y, "", "start menu shortcut", "Find Lanx RPC by searching in the Start menu.", "startmenu", System.IO.File.Exists(StartMenuLnk), () => ToggleShortcut(StartMenuLnk, "the Start menu"));
                Row(left, ref y, "", "desktop shortcut", "A Lanx RPC icon on your desktop.", "desktop", System.IO.File.Exists(DesktopLnk), () => ToggleShortcut(DesktopLnk, "the desktop"));
                y += 4;
                Section("Look", left.X + 22, y + 3); y += 34;
                Row(left, ref y, "", "animated background", "Flowing smoke. Pauses when Lanx isn't in front.", "anim", cfg.Animate, () => { cfg.Animate = !cfg.Animate; Store.SaveSettings(cfg); overlayDirty = true; });
            });
            Grp(1, () =>
            {
                Panel(right, null, null);
                float y = right.Y + 14;
                RpcInfo ri = rpc.Info;
                Section("Discord", right.X + 22, y + 3); y += 34;
                string title, sub, btnLabel = null; Action btnAct = null;
                if (ri.Pipes > 0 || ri.Running.Length > 0)
                {
                    title = ri.Client != "" ? "Connected to " + ri.Client : ri.Running.Length > 0 ? string.Join(" + ", ri.Running) + (ri.Running.Length > 1 ? " are" : " is") + " running" : "Discord is running";
                    sub = ri.User != null ? "signed in as " + ri.User.Display + (ri.User.Username != ri.User.Display ? " (@" + ri.User.Username + ")" : "") : ri.Pipes > 0 ? "ready. add ur app id on the presence tab." : "starting up...";
                    btnLabel = "Reconnect"; btnAct = () => { rpc.Poke(); if (rpc.Info.Status != "off") ApplyPresence(true); Toast("Reconnecting to Discord", Theme.Idle); };
                }
                else if (ri.Installed.Length > 0)
                {
                    title = ri.Installed[0] + " is closed";
                    sub = "lanx connects by itself as soon as discord opens.";
                    btnLabel = "Open Discord"; btnAct = () => { if (Rpc.Launch(null)) Toast("Opening Discord...", Theme.Idle); };
                }
                else
                {
                    title = "Discord desktop app not found";
                    sub = "rich presence needs the discord desktop app (not the browser).";
                    btnLabel = "Get Discord"; btnAct = () => OpenUrl("https://discord.com/download");
                }
                RectangleF rr = new RectangleF(right.X + 12, y, right.Width - 24, 62);
                RowBase(rr, "", title, sub, "disc");
                Color dc = ri.Status == "live" ? Theme.Good : ri.Pipes > 0 ? Theme.Muted : ri.Installed.Length > 0 ? Theme.Dim : Theme.Bad;
                G.Ellipse(rr.X + 30, rr.Y + 36, 7, 7, dc);
                if (btnLabel != null) Button(new RectangleF(rr.Right - 138, rr.Y + 14, 124, 34), btnLabel, "secondary", "btn:disc", btnAct);
                y += 70;
                rr = new RectangleF(right.X + 12, y, right.Width - 24, 62);
                RowBase(rr, "", "which discord", "Auto uses whichever is open.", "client", 262);
                Segmented(rr.Right - 14 - 236, rr.Y + 15, 236, Rpc.ClientLabels, Math.Max(0, Array.IndexOf(Rpc.ClientKeys, cfg.Client)), "client", SetClient);
                y += 70 + 4;
                Section("About", right.X + 22, y + 3); y += 34;
                rr = new RectangleF(right.X + 12, y, right.Width - 24, 62);
                RowBase(rr, "", "lanx rpc " + Program.Version, "source available. ur configs r in this folder.", "about");
                Button(new RectangleF(rr.Right - 138, rr.Y + 14, 124, 34), "Open folder", "secondary", "btn:folder", () =>
                {
                    Guard.OpenOwnFolder(Store.Dir);
                });
                y += 70;
                rr = new RectangleF(right.X + 12, y, right.Width - 24, 62);
                RowBase(rr, "", "terms + privacy", "how lanx works with ur stuff.", "legal", 232);
                Button(new RectangleF(rr.Right - 220, rr.Y + 14, 100, 34), "terms", "secondary", "btn:terms", () => OpenLegal("terms"));
                Button(new RectangleF(rr.Right - 112, rr.Y + 14, 98, 34), "privacy", "secondary", "btn:privacy", () => OpenLegal("privacy"));
            });
        }

        void RowBase(RectangleF rr, string icon, string title, string sub, string id) { RowBase(rr, icon, title, sub, id, 150); }
        void RowBase(RectangleF rr, string icon, string title, string sub, string id, float reserve)
        {
            string rid = "row:" + id;
            float h = anim.Get("h:" + rid, Hot(rid) || (hoverId != null && hoverId.EndsWith(":" + id) ));
            G.Card(rr.X, rr.Y, rr.Width, rr.Height, 20, Theme.Mix(Color.FromArgb(255, 37, 38, 42), Color.FromArgb(255, 46, 47, 52), h), Color.FromArgb(255, 27, 28, 31), Theme.A((int)(22 + 22 * h), Color.White), Theme.A(6, Color.White));
            Hit(rr, rid, null);
            G.Text(icon, Fonts.Icon, Theme.Mix(Theme.Muted, Theme.Text, h), rr.X + 16, rr.Y - 1.5f * h, 24, rr.Height, Align.C);
            G.BrandText(title.ToLowerInvariant(), 13.5f, Theme.WhiteHi, rr.X + 52, rr.Y + 10, 20, false);
            G.Text(sub.ToLowerInvariant(), Fonts.Sm, Theme.Muted, rr.X + 52, rr.Y + 31, rr.Width - 52 - reserve, 20, Align.L);
        }

        void Row(RectangleF panel, ref float y, string icon, string title, string sub, string id, bool on, Action click)
        {
            RectangleF rr = new RectangleF(panel.X + 12, y, panel.Width - 24, 62);
            RowBase(rr, icon, title, sub, id, 76);
            Toggle(rr.Right - 60, rr.Y + 20, on, "sw:" + id, click);
            y += 70;
        }

        void DrawTooltip()
        {
            Region rg = tipRegion;
            float a = anim.Get("tip", rg != null && hoverId == rg.Id && HoverAge(rg.Id) > 0.12f, 20);
            if (rg != null && hoverId == rg.Id && HoverAge(rg.Id) <= 0.12f) timeBusy = true;
            if (rg == null) { lastTip = null; return; }
            if (a <= 0.01f) return;
            string tip = rg.Tip;
            float tw = G.Width(tip, Fonts.DTip) + 20, th = 30;
            float tx = Math.Max(8, Math.Min(W - tw - 8, rg.R.X + rg.R.Width / 2 - tw / 2));
            bool below = rg.R.Y < 70;
            float ty = below ? rg.R.Bottom + 8 + 4 * (1 - a) : rg.R.Y - th - 8 + 4 * (1 - a);
            G.Alpha = a;
            G.Fill(tx, ty, tw, th, 5, Theme.DTip);
            float mx = rg.R.X + rg.R.Width / 2;
            PointF[] tri = below
                ? new[] { new PointF(mx - 5, ty), new PointF(mx + 5, ty), new PointF(mx, ty - 5) }
                : new[] { new PointF(mx - 5, ty + th), new PointF(mx + 5, ty + th), new PointF(mx, ty + th + 5) };
            if (!G.Mute) G.g.FillPolygon(G.Br(Theme.DTip), tri);
            G.Text(tip, Fonts.DTip, Theme.DTitle, tx, ty, tw, th, Align.C);
            G.Alpha = 1;
            lastTip = tip;
        }
        string lastTip;

        void DrawToast()
        {
            if (toastText == null) return;
            float t = (float)(now - toastAt);
            const float life = 2.6f;
            if (t > life) { toastText = null; return; }
            timeBusy = true;
            float a = t < 0.3f ? Anim.EaseOutExpo(t / 0.3f) : t > life - 0.3f ? 1 - Anim.EaseOutCubic((t - (life - 0.3f)) / 0.3f) : 1;
            float tw = G.Width(toastText, Fonts.Ui) + 50, th = 38;
            float tx = (W - tw) / 2, ty = H - 22 - th + 16 * (1 - a);
            G.Alpha = a;
            for (int i = 3; i >= 1; i--) G.Fill(tx - i * 2, ty - i + 4, tw + i * 4, th + i * 2, 10 + i * 2, Theme.A(26, Color.Black));
            G.Fill(tx, ty, tw, th, 10, Color.FromArgb(255, 26, 27, 30));
            G.Stroke(tx, ty, tw, th, 10, Theme.A(40, Color.White), 1);
            G.Ellipse(tx + 16, ty + th / 2 - 4, 8, 8, toastColor);
            G.Fill(tx + 10, ty + th - 2, (tw - 20) * Math.Max(0, 1 - t / life), 1.5f, 0, Theme.A(70, toastColor));
            G.Text(toastText.ToLowerInvariant(), Fonts.Ui, Theme.Text, tx + 32, ty, tw - 40, th, Align.L);
            G.Alpha = 1;
        }

        static int ButtonCount(Preset p) { return (p.B1.Trim() != "" ? 1 : 0) + (p.B2.Trim() != "" ? 1 : 0); }
        static float ProfileHeight(Preset p)
        {
            int nb = ButtonCount(p);
            float card = 12 + 18 + 10 + 64 + 12;
            if (nb > 0) card += nb * 32 + (nb - 1) * 8 + 12;
            return 216 + card + 16;
        }

        static string Elapsed(long sec)
        {
            TimeSpan t = TimeSpan.FromSeconds(Math.Max(0, sec));
            return t.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds) : string.Format("{0}:{1:00}", t.Minutes, t.Seconds);
        }

        void ShapedImage(string url, float x, float y, float w, float h, float radius, bool circle, Color placeholder)
        {
            Image img = web.Image(url);
            float f = img != null ? web.Fade(url) : 0;
            if (f < 1)
            {
                if (circle) G.Ellipse(x, y, w, h, placeholder); else G.Fill(x, y, w, h, radius, placeholder);
                if (url != null && img == null)
                {
                    timeBusy = true;
                    float sp = (float)((now * 0.9) % 1.0);
                    float ba = G.Alpha; G.Alpha = ba * 0.5f * (float)Math.Sin(sp * Math.PI);
                    if (circle) G.Ellipse(x, y, w, h, Theme.A(40, Color.White)); else G.Fill(x, y, w, h, radius, Theme.A(40, Color.White));
                    G.Alpha = ba;
                }
            }
            if (img != null && f > 0)
            {
                Bitmap b = web.Shaped(img, (int)Math.Round(w * scale), (int)Math.Round(h * scale), radius * scale, circle);
                float ba = G.Alpha; G.Alpha = ba * f;
                G.Image(b, new RectangleF(x, y, w, h));
                G.Alpha = ba;
            }
        }

        sealed class CardCache { public Bitmap Bmp; public Graphics Gr; public string Sig; public float PH; public List<Region> Hits = new List<Region>(); }
        readonly Dictionary<string, CardCache> cards = new Dictionary<string, CardCache>();
        const float CardPad = 12, CardMaxH = 470;

        string CardSig(Preset p, bool live, string idp, float x, float y)
        {
            System.Text.StringBuilder s = new System.Text.StringBuilder();
            s.Append(x).Append(',').Append(y).Append('|').Append(live).Append('|').Append(p.Id).Append('|').Append(p.Type).Append('|').Append(p.Details).Append('|').Append(p.State)
             .Append('|').Append(p.Large).Append('|').Append(p.LargeText).Append('|').Append(p.Small).Append('|').Append(p.SmallText).Append('|').Append(p.Timer)
             .Append('|').Append(p.B1).Append('|').Append(p.U1).Append('|').Append(p.B2).Append('|').Append(p.U2);
            DiscordUser u = rpc.Info.User;
            if (u != null) s.Append('|').Append(u.Display).Append('|').Append(u.Username).Append('|').Append(u.AvatarUrl);
            s.Append('|').Append(rpc.Info.Pipes > 0);
            AppInfo info = web.App(p.Id);
            if (info != null) s.Append('|').Append(info.Name).Append('|').Append(info.Icon).Append('|').Append(info.Assets == null ? -1 : info.Assets.Count);
            if (p.Timer) s.Append('|').Append(Elapsed(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (startTime != 0 && IsLive ? startTime : previewStart)));
            s.Append('|').Append(anim.Get(idp + ":live", IsLive, 10)).Append('|').Append(anim.Val(idp + ":ph", ProfileHeight(p), 14));
            for (int k = 0; k < 2; k++)
            {
                string id = idp + ":btn" + k;
                s.Append('|').Append(live ? anim.Get("h:" + id, Hot(id)) : 0).Append(',').Append(live ? anim.Get("p:" + id, pressId == id, 26) : 0).Append(',').Append(anim.Peek("pvb:" + idp + k));
            }
            string largeUrl = web.Resolve(p.Id, p.Large);
            if (largeUrl == null && p.Large == "" && info != null) largeUrl = info.Icon;
            foreach (string url in new[] { u != null ? u.AvatarUrl : null, largeUrl, p.Small != "" ? web.Resolve(p.Id, p.Small) : null })
            {
                if (url == null) { s.Append("|-"); continue; }
                Image img = web.Image(url);
                float f = img == null ? 0 : web.Fade(url);
                if (img == null || f < 1) s.Append('|').Append(now);
                else s.Append("|ok");
            }
            return s.ToString();
        }

        float DrawProfile(float x, float y, Preset p, bool live, string idp)
        {
            bool cacheable = layer != 1 && !G.Mute && G.Alpha >= 0.999f && G.Ox == 0 && G.Oy == 0 && building != null && !noRegions;
            if (!cacheable) return DrawProfileLive(x, y, p, live, idp);
            string sig = CardSig(p, live, idp, x, y);
            CardCache cc;
            if (!cards.TryGetValue(idp, out cc))
            {
                cc = new CardCache();
                cc.Bmp = new Bitmap((int)Math.Ceiling((340 + 2 * CardPad) * scale), (int)Math.Ceiling((CardMaxH + 2 * CardPad) * scale), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                cc.Gr = Graphics.FromImage(cc.Bmp);
                cards[idp] = cc;
            }
            if (cc.Sig != sig)
            {
                Graphics keep = G.g;
                cc.Gr.ResetTransform(); cc.Gr.Clear(Color.Transparent); G.Setup(cc.Gr);
                cc.Gr.ScaleTransform(scale, scale); cc.Gr.TranslateTransform(-(x - CardPad), -(y - CardPad));
                G.g = cc.Gr;
                int start = building.Count;
                cc.PH = DrawProfileLive(x, y, p, live, idp);
                cc.Hits = building.GetRange(start, building.Count - start);
                building.RemoveRange(start, building.Count - start);
                G.g = keep;
                cc.Sig = sig;
            }
            InterpolationMode im = G.g.InterpolationMode;
            G.g.InterpolationMode = InterpolationMode.NearestNeighbor;
            G.g.DrawImage(cc.Bmp, new RectangleF(x - CardPad, y - CardPad, cc.Bmp.Width / scale, cc.Bmp.Height / scale));
            G.g.InterpolationMode = im;
            building.AddRange(cc.Hits);
            return cc.PH;
        }

        float DrawProfileLive(float x, float y, Preset p, bool live, string idp)
        {
            AppInfo info = web.App(p.Id);
            string appName = info != null && !string.IsNullOrEmpty(info.Name) ? info.Name : "your app";
            const float PW = 340;
            float PH = anim.Val(idp + ":ph", ProfileHeight(p), 14);
            DiscordUser u = rpc.Info.User;
            string avUrl = u != null ? u.AvatarUrl : null;

            for (int i = 2; i >= 1; i--) G.Fill(x - i * 3, y - i + 5, PW + i * 6, PH + i * 2, 8 + i * 3, Theme.A(30, Color.Black));
            G.Fill(x, y, PW, PH, 8, Theme.DPop);
            Color avg = web.Avg(avUrl);
            Color banner = avg.IsEmpty ? Theme.Hex(0x1E1F22) : Theme.Mix(Theme.Hex(0x1E1F22), avg, web.Fade(avUrl));
            GraphicsState st = G.g.Save();
            G.g.SetClip(new RectangleF(x, y, PW, 106), CombineMode.Intersect);
            G.Fill(x, y, PW, 120, 8, banner);
            G.g.Restore(st);
            G.Ellipse(x + 10, y + 58, 92, 92, Theme.DPop);
            ShapedImage(avUrl, x + 16, y + 64, 80, 80, 0, true, Theme.DPh);
            float scx = x + 84, scy = y + 132;
            float la = anim.Get(idp + ":live", IsLive, 10);
            G.Ellipse(scx - 14, scy - 14, 28, 28, Theme.DPop);
            G.Ellipse(scx - 8, scy - 8, 16, 16, Theme.Mix(Theme.Idle, Theme.Good, la));
            float hole = 3.5f * (1 - la);
            if (hole > 0.1f) G.Ellipse(scx - hole, scy - hole, hole * 2, hole * 2, Theme.DPop);

            string name = "You", handle = "open Discord to load your profile";
            if (u != null) { name = u.Display; handle = u.Username; }
            else if (rpc.Info.Pipes > 0) handle = p.Id.Length >= 15 ? "loading your profile..." : "add your Application ID to load your profile";
            G.Text(name, Fonts.DName, Theme.DTitle, x + 16, y + 150, PW - 32, 30, Align.L);
            G.Text(handle, Fonts.DUser, Theme.DText, x + 16, y + 180, PW - 32, 20, Align.L);

            float ax = x + 16, ay = y + 216, aw = PW - 32, ah = PH - 216 - 16;
            G.Fill(ax, ay, aw, ah, 8, Theme.DCard);
            st = G.g.Save();
            G.g.SetClip(new RectangleF(ax, ay, aw, ah), CombineMode.Intersect);
            G.Text(Preset.TypeVerbs[p.Type] + " " + appName, Fonts.DHead, Theme.DTitle, ax + 12, ay + 10, aw - 24, 20, Align.L);
            float ix = ax + 12, iy = ay + 40;
            string largeUrl = web.Resolve(p.Id, p.Large);
            if (largeUrl == null && p.Large == "" && info != null) largeUrl = info.Icon;
            ShapedImage(largeUrl, ix, iy, 64, 64, 8, false, Theme.DPh);
            if (live && p.LargeText.Trim() != "") Hit(new RectangleF(ix, iy, 64, 64), idp + ":tipL", null, p.LargeText.Trim());
            if (p.Small != "")
            {
                float sx = ix + 44, sy = iy + 44;
                G.Ellipse(sx - 3, sy - 3, 30, 30, Theme.DCard);
                ShapedImage(web.Resolve(p.Id, p.Small), sx, sy, 24, 24, 0, true, Theme.DPh);
                if (live && p.SmallText.Trim() != "") Hit(new RectangleF(sx, sy, 24, 24), idp + ":tipS", null, p.SmallText.Trim());
            }
            List<object[]> lines = new List<object[]>();
            lines.Add(new object[] { p.Details.Trim() != "" ? p.Details.Trim() : appName, Fonts.DDet, Theme.DTitle });
            if (p.State.Trim() != "") lines.Add(new object[] { p.State.Trim(), Fonts.DText, Theme.DText });
            int n = lines.Count + (p.Timer ? 1 : 0);
            float tx = ix + 76, tw = aw - 88, ty = iy + (float)Math.Round((64 - n * 19) / 2.0);
            foreach (object[] ln in lines) { G.Text((string)ln[0], (Font)ln[1], (Color)ln[2], tx, ty, tw, 19, Align.L); ty += 19; }
            if (p.Timer)
            {
                long start = startTime != 0 && IsLive ? startTime : previewStart;
                G.Fill(tx + 0.5f, ty + 4, 13, 9, 2, Theme.Good);
                G.Fill(tx + 2, ty + 5.5f, 10, 6, 1, Theme.DCard);
                G.Fill(tx + 6, ty + 13, 2, 2, 0, Theme.Good);
                G.Fill(tx + 3.5f, ty + 14.6f, 7, 1.8f, 0.9f, Theme.Good);
                G.Text(Elapsed(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - start), Fonts.DHead, Theme.Good, tx + 18, ty, tw - 18, 19, Align.L);
            }
            float by = iy + 64 + 12;
            string[][] btns = { new[] { p.B1.Trim(), p.U1.Trim() }, new[] { p.B2.Trim(), p.U2.Trim() } };
            int k = 0;
            foreach (string[] b in btns)
            {
                if (b[0] == "") continue;
                string id = idp + ":btn" + k;
                float hv = live ? anim.Get("h:" + id, Hot(id)) : 0, pv = live ? anim.Get("p:" + id, pressId == id, 26) : 0;
                float ba = G.Alpha; G.Alpha = ba * anim.From("pvb:" + idp + k, 0, 1, 12);
                G.Fill(ax + 12 + pv, by + pv, aw - 24 - 2 * pv, 32 - 2 * pv, 8, Theme.Mix(Theme.DBtn, Theme.DBtnHi, hv));
                G.Text(b[0], Fonts.DBtn, Theme.DTitle, ax + 12, by, aw - 24, 32, Align.C);
                G.Alpha = ba;
                string url = b[1];
                if (live && (url.StartsWith("https://") || url.StartsWith("http://"))) Hit(new RectangleF(ax + 12, by, aw - 24, 32), id, () => OpenUrl(url), url.Length > 60 ? url.Substring(0, 57) + "..." : url);
                by += 40; k++;
            }
            for (; k < 2; k++) anim.Set("pvb:" + idp + k, 0);
            G.g.Restore(st);
            return PH;
        }
    }
}
