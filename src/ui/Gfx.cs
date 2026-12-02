using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Lanx
{
    enum Align { L, C, R }

    static class Theme
    {
        public static readonly Color Panel = Color.FromArgb(196, 22, 22, 24);
        public static readonly Color PanelLine = Color.FromArgb(22, 255, 255, 255);
        public static readonly Color Line = Color.FromArgb(14, 255, 255, 255);
        public static readonly Color Sheen = Color.FromArgb(13, 255, 255, 255);
        public static readonly Color Input = Hex(0x0E0F11);
        public static readonly Color InputLine = Color.FromArgb(255, 38, 39, 43);
        public static readonly Color InputHover = Color.FromArgb(255, 58, 59, 64);
        public static readonly Color InputFocus = Color.FromArgb(255, 120, 121, 128);
        public static readonly Color Text = Hex(0xF5F5F7);
        public static readonly Color Muted = Hex(0xA1A1A6);
        public static readonly Color Dim = Hex(0x6E6E73);
        public static readonly Color White = Hex(0xF5F5F7);
        public static readonly Color WhiteHi = Hex(0xFFFFFF);
        public static readonly Color Ink = Hex(0x000000);
        public static readonly Color NavText = Color.FromArgb(255, 178, 178, 184);
        public static readonly Color Box = Color.FromArgb(175, 17, 17, 19);
        public static readonly Color BoxLine = Color.FromArgb(30, 255, 255, 255);
        public static readonly Color Good = Hex(0x23A55A);
        public static readonly Color Idle = Hex(0x80848E);
        public static readonly Color Bad = Hex(0xF23F43);
        public static readonly Color CloseRed = Hex(0xE5484D);
        public static readonly Color TrackOff = Hex(0x2B2C30);
        public static readonly Color DPop = Hex(0x232428), DCard = Hex(0x2E2F34), DTitle = Hex(0xF2F3F5), DText = Hex(0xDBDEE1);
        public static readonly Color DSub = Hex(0xB5BAC1), DBtn = Hex(0x43444B), DBtnHi = Hex(0x4E5058), DPh = Hex(0x3F4147), DTip = Hex(0x111214);

        public static Color Hex(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
        public static Color A(int a, Color c) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c.R, c.G, c.B); }
        public static Color Mix(Color a, Color b, float t)
        {
            if (t <= 0) return a; if (t >= 1) return b;
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
    }

    static class Fonts
    {
        static PrivateFontCollection pfc = new PrivateFontCollection();
        static List<IntPtr> pinned = new List<IntPtr>();
        public static bool HasInter;
        public static Font Ui, Sm, Xs, Semi, Title, Btn, BtnSm, Nav, NavOn, H1, H2, Caps, Ver, Brand, Icon, IconSm, IconXs, IconLg, Mono;
        public static FontFamily BrandFamily;
        public static Font DName, DUser, DHead, DDet, DText, DBtn, DTip;

        public static void Load()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            foreach (string n in new[] { "Inter-Regular.ttf", "Inter-Medium.ttf", "Inter-SemiBold.ttf", "Inter-Bold.ttf" })
            {
                using (Stream s = asm.GetManifestResourceStream(n))
                {
                    if (s == null) continue;
                    byte[] data = new byte[s.Length]; s.Read(data, 0, data.Length);
                    IntPtr p = Marshal.AllocCoTaskMem(data.Length);
                    Marshal.Copy(data, 0, p, data.Length);
                    pfc.AddMemoryFont(p, data.Length);
                    pinned.Add(p);
                }
            }
            HasInter = Family("Inter") != null;
            Ui = UI("regular", 14f); Sm = UI("regular", 13f); Xs = UI("semibold", 11.5f); Semi = UI("semibold", 14f);
            Title = UI("semibold", 15f); Btn = UI("semibold", 14.5f); BtnSm = UI("semibold", 13.5f);
            Nav = UI("medium", 14f); NavOn = UI("bold", 14f);
            H1 = UI("bold", 24f); H2 = UI("bold", 17f); Caps = UI("semibold", 12f); Ver = UI("semibold", 12.5f);
            Brand = UI("bold", 22f);
            BrandFamily = HasInter ? Family("Inter") : new FontFamily("Segoe UI");
            Icon = new Font("Segoe Fluent Icons", 10.5f); IconSm = new Font("Segoe Fluent Icons", 9.5f); IconXs = new Font("Segoe Fluent Icons", 7.5f); IconLg = new Font("Segoe Fluent Icons", 14f);
            if (Icon.Name != "Segoe Fluent Icons") { Icon = new Font("Segoe MDL2 Assets", 10.5f); IconSm = new Font("Segoe MDL2 Assets", 9.5f); IconXs = new Font("Segoe MDL2 Assets", 7.5f); IconLg = new Font("Segoe MDL2 Assets", 14f); }
            Mono = new Font("Consolas", 9f);
            DName = new Font("Segoe UI", 15f, FontStyle.Bold); DUser = new Font("Segoe UI", 10.5f);
            DHead = new Font("Segoe UI Semibold", 9.75f); DDet = new Font("Segoe UI Semibold", 10.5f);
            DText = new Font("Segoe UI", 9.75f); DBtn = new Font("Segoe UI Semibold", 10.5f); DTip = new Font("Segoe UI Semibold", 9.75f);
        }

        static FontFamily Family(string name)
        {
            foreach (FontFamily f in pfc.Families) if (f.Name == name) return f;
            return null;
        }

        static Font UI(string weight, float size)
        {
            if (HasInter)
            {
                string fam = weight == "medium" ? "Inter Medium" : weight == "semibold" ? "Inter SemiBold" : "Inter";
                FontFamily ff = Family(fam) ?? Family("Inter");
                FontStyle st = weight == "bold" ? FontStyle.Bold : FontStyle.Regular;
                if (!ff.IsStyleAvailable(st)) st = FontStyle.Regular;
                return new Font(ff, size, st, GraphicsUnit.Pixel);
            }
            if (weight == "regular") return new Font("Segoe UI", size, GraphicsUnit.Pixel);
            if (weight == "bold") return new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel);
            return new Font("Segoe UI Semibold", size, GraphicsUnit.Pixel);
        }
    }

    static class G
    {
        public static Graphics g;
        public static float Alpha = 1f;
        public static float Ox, Oy;
        public static bool Mute;
        public static bool ClearOk = true;
        static void Hint() { g.TextRenderingHint = ClearOk && Alpha >= 0.999f ? TextRenderingHint.ClearTypeGridFit : TextRenderingHint.AntiAlias; }
        static readonly SolidBrush brush = new SolidBrush(Color.White);
        static readonly Pen pen = new Pen(Color.White, 1f);
        static readonly Dictionary<string, float> widths = new Dictionary<string, float>();
        static readonly StringFormat[] sf = new StringFormat[3];
        public static readonly StringFormat Typo;
        public static readonly StringFormat Wrap;
        static Graphics measure;

        static G()
        {
            for (int i = 0; i < 3; i++)
            {
                sf[i] = (StringFormat)StringFormat.GenericTypographic.Clone();
                sf[i].Alignment = i == 0 ? StringAlignment.Near : i == 1 ? StringAlignment.Center : StringAlignment.Far;
                sf[i].LineAlignment = StringAlignment.Center;
                sf[i].FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
                sf[i].Trimming = StringTrimming.EllipsisCharacter;
            }
            Typo = (StringFormat)StringFormat.GenericTypographic.Clone();
            Typo.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
            Wrap = (StringFormat)StringFormat.GenericTypographic.Clone();
            Wrap.Trimming = StringTrimming.Word;
            Bitmap b = new Bitmap(4, 4);
            measure = Graphics.FromImage(b);
            measure.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static void Setup(Graphics gr)
        {
            gr.SmoothingMode = SmoothingMode.AntiAlias;
            gr.TextRenderingHint = TextRenderingHint.AntiAlias;
            gr.PixelOffsetMode = PixelOffsetMode.HighQuality;
            gr.InterpolationMode = InterpolationMode.HighQualityBilinear;
            gr.CompositingQuality = CompositingQuality.HighSpeed;
        }

        public static Color Ca(Color c)
        {
            if (Alpha >= 0.999f) return c;
            return Color.FromArgb((int)(c.A * Math.Max(0f, Alpha)), c.R, c.G, c.B);
        }
        public static SolidBrush Br(Color c) { brush.Color = Ca(c); return brush; }
        public static Pen Pn(Color c, float w) { pen.Color = Ca(c); pen.Width = w; return pen; }

        public static void Push(float dx, float dy) { g.TranslateTransform(dx, dy); Ox += dx; Oy += dy; }
        public static void Pop(float dx, float dy) { g.TranslateTransform(-dx, -dy); Ox -= dx; Oy -= dy; }

        public static GraphicsPath Round(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(r * 2, Math.Min(w, h));
            if (d <= 0.5f) { p.AddRectangle(new RectangleF(x, y, w, h)); return p; }
            p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(float x, float y, float w, float h, float r, Color c)
        {
            if (Mute || c.A == 0 || Alpha <= 0 || w <= 0 || h <= 0) return;
            if (r <= 0.5f) { g.FillRectangle(Br(c), x, y, w, h); return; }
            using (GraphicsPath p = Round(x, y, w, h, r)) g.FillPath(Br(c), p);
        }
        public static void Fill(RectangleF rc, float r, Color c) { Fill(rc.X, rc.Y, rc.Width, rc.Height, r, c); }

        public static void Stroke(float x, float y, float w, float h, float r, Color c, float pw)
        {
            if (Mute || c.A == 0 || Alpha <= 0) return;
            using (GraphicsPath p = Round(x + pw / 2, y + pw / 2, w - pw, h - pw, Math.Max(0, r - pw / 2))) g.DrawPath(Pn(c, pw), p);
        }
        public static void Stroke(RectangleF rc, float r, Color c) { Stroke(rc.X, rc.Y, rc.Width, rc.Height, r, c, 1f); }

        public static void Gloss(float x, float y, float w, float h, float r, Color top, Color bottom, Color edgeTop, Color edgeBottom, int highlight)
        {
            if (Mute || Alpha <= 0 || w <= 1 || h <= 1) return;
            RectangleF rc = new RectangleF(x, y - 0.5f, w, h + 1);
            using (GraphicsPath p = Round(x, y, w, h, r))
            using (LinearGradientBrush lg = new LinearGradientBrush(rc, Ca(top), Ca(bottom), 90f))
                g.FillPath(lg, p);
            if (highlight > 0)
                using (GraphicsPath p = Round(x + 1.5f, y + 1.5f, w - 3, h - 3, Math.Max(0, r - 1.5f)))
                using (LinearGradientBrush lg = new LinearGradientBrush(rc, Color.White, Color.White, 90f))
                {
                    ColorBlend cb = new ColorBlend(3);
                    cb.Colors = new[] { Ca(Theme.A(highlight, Color.White)), Ca(Theme.A(0, Color.White)), Ca(Theme.A(0, Color.White)) };
                    cb.Positions = new[] { 0f, 0.45f, 1f };
                    lg.InterpolationColors = cb;
                    using (Pen pn = new Pen(lg, 1f)) g.DrawPath(pn, p);
                }
            using (GraphicsPath p = Round(x + 0.5f, y + 0.5f, w - 1, h - 1, Math.Max(0, r - 0.5f)))
            using (LinearGradientBrush lg = new LinearGradientBrush(rc, Ca(edgeTop), Ca(edgeBottom), 90f))
            using (Pen pn = new Pen(lg, 1f)) g.DrawPath(pn, p);
        }

        public static void Card(float x, float y, float w, float h, float r, Color light, Color dark, Color edgeTop, Color edgeBottom)
        {
            if (Mute || Alpha <= 0 || w <= 1 || h <= 1) return;
            RectangleF rc = new RectangleF(x - 1, y - 1, w + 2, h + 2);
            using (GraphicsPath p = Round(x, y, w, h, r))
            using (LinearGradientBrush lg = new LinearGradientBrush(rc, Ca(light), Ca(dark), 62f))
                g.FillPath(lg, p);
            using (GraphicsPath p = Round(x + 0.5f, y + 0.5f, w - 1, h - 1, Math.Max(0, r - 0.5f)))
            using (LinearGradientBrush lg = new LinearGradientBrush(rc, Ca(edgeTop), Ca(edgeBottom), 75f))
            using (Pen pn = new Pen(lg, 1f)) g.DrawPath(pn, p);
        }

        sealed class BrandRun { public GraphicsPath Path; public float Width, CapTop, CapH; }
        static readonly Dictionary<string, BrandRun> brandRuns = new Dictionary<string, BrandRun>();

        static BrandRun Brand(string s, float size, float stretch, float track)
        {
            string key = s + "\u0001" + size + "\u0001" + stretch + "\u0001" + track;
            BrandRun run;
            if (brandRuns.TryGetValue(key, out run)) return run;
            if (brandRuns.Count > 400) { foreach (BrandRun b in brandRuns.Values) b.Path.Dispose(); brandRuns.Clear(); }
            FontFamily fam = Fonts.BrandFamily;
            FontStyle st = fam.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular;
            run = new BrandRun(); run.Path = new GraphicsPath();
            using (Font f = new Font(fam, size, st, GraphicsUnit.Pixel))
            {
                float cx = 0;
                foreach (char ch in s)
                {
                    if (ch != ' ')
                        using (GraphicsPath cp = new GraphicsPath())
                        {
                            cp.AddString(ch.ToString(), fam, (int)st, size, PointF.Empty, Typo);
                            using (Matrix m = new Matrix()) { m.Translate(cx, 0); m.Scale(stretch, 1); cp.Transform(m); }
                            run.Path.AddPath(cp, false);
                        }
                    cx += measure.MeasureString(ch.ToString(), f, PointF.Empty, Typo).Width * stretch + track;
                }
                run.Width = Math.Max(0, cx - track);
            }
            using (GraphicsPath hp = new GraphicsPath())
            {
                hp.AddString("H", fam, (int)st, size, PointF.Empty, Typo);
                RectangleF hb = hp.GetBounds(); run.CapTop = hb.Y; run.CapH = hb.Height;
            }
            brandRuns[key] = run;
            return run;
        }

        public static float BrandWidth(string s, float size) { return Brand(s, size, 1.1f, 0.6f).Width; }

        public static float BrandText(string s, float size, Color c, float x, float y, float h, bool silver)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            BrandRun r = Brand(s, size, 1.1f, 0.6f);
            if (Mute || Alpha <= 0) return r.Width;
            silver = true;
            float ty = (float)Math.Round(y + (h - r.CapH) / 2 - r.CapTop);
            float sc;
            using (Matrix tm = g.Transform) sc = tm.Elements[0];
            string key = s + "\u0001" + size + "\u0001" + c.ToArgb() + "\u0001" + silver + "\u0001" + sc;
            Bitmap bmp;
            RectangleF b = r.Path.GetBounds();
            const float pad = 2;
            if (!brandBmps.TryGetValue(key, out bmp))
            {
                if (brandBmps.Count > 300) { foreach (Bitmap x0 in brandBmps.Values) x0.Dispose(); brandBmps.Clear(); }
                bmp = new Bitmap((int)Math.Ceiling((b.Width + 2 * pad) * sc), (int)Math.Ceiling((b.Height + 2 * pad) * sc), PixelFormat.Format32bppPArgb);
                using (Graphics bg = Graphics.FromImage(bmp))
                {
                    Setup(bg);
                    bg.ScaleTransform(sc, sc);
                    bg.TranslateTransform(pad - b.X, pad - b.Y);
                    Graphics keepG = g; float keepA = Alpha; bool keepM = Mute;
                    g = bg; Alpha = 1; Mute = false;
                    DrawBrandPath(r, c, silver, size);
                    g = keepG; Alpha = keepA; Mute = keepM;
                }
                brandBmps[key] = bmp;
            }
            InterpolationMode im = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            Image(bmp, new RectangleF(x + b.X - pad, ty + b.Y - pad, bmp.Width / sc, bmp.Height / sc));
            g.InterpolationMode = im;
            return r.Width;
        }
        static readonly Dictionary<string, Bitmap> brandBmps = new Dictionary<string, Bitmap>();

        static void DrawBrandPath(BrandRun r, Color c, bool silver, float size)
        {
            GraphicsState st = g.Save();
            float heavy = size * 0.035f;
            if (silver)
            {
                RectangleF pb = r.Path.GetBounds();
                using (LinearGradientBrush lg = new LinearGradientBrush(new RectangleF(pb.X, pb.Y - 1, Math.Max(1, pb.Width), pb.Height + 2), Color.White, Color.Gray, 90f))
                {
                    ColorBlend cb = new ColorBlend(3);
                    cb.Colors = new[] { Ca(Color.White), Ca(Theme.Hex(0xECECF1)), Ca(Theme.Hex(0x8E8E93)) };
                    cb.Positions = new[] { 0f, 0.4f, 1f };
                    lg.InterpolationColors = cb;
                    g.FillPath(lg, r.Path);
                    using (Pen pn = new Pen(lg, heavy)) { pn.LineJoin = LineJoin.Round; g.DrawPath(pn, r.Path); }
                }
            }
            else
            {
                g.FillPath(Br(c), r.Path);
                using (Pen pn = new Pen(Ca(c), heavy)) { pn.LineJoin = LineJoin.Round; g.DrawPath(pn, r.Path); }
            }
            g.Restore(st);
        }

        static LinearGradientBrush SilverBrush(float top, float height)
        {
            LinearGradientBrush lg = new LinearGradientBrush(new RectangleF(0, top - 0.5f, 10, height + 1), Color.White, Color.Gray, 90f);
            ColorBlend cb = new ColorBlend(3);
            cb.Colors = new[] { Ca(Color.White), Ca(Theme.Hex(0xEDEDF1)), Ca(Theme.Hex(0x96969C)) };
            cb.Positions = new[] { 0f, 0.45f, 1f };
            lg.InterpolationColors = cb;
            return lg;
        }
        public static void TextSilver(string s, Font f, float x, float y, float w, float h, Align a)
        {
            if (Mute || string.IsNullOrEmpty(s) || Alpha <= 0) return;
            float lh = LineHeight(f);
            using (LinearGradientBrush lg = SilverBrush(y + (h - lh) / 2 + lh * 0.12f, lh * 0.8f)) { Hint(); g.DrawString(s, f, lg, new RectangleF(x, y, w, h), sf[(int)a]); }
        }
        public static void TextAtSilver(string s, Font f, float x, float y)
        {
            if (Mute || string.IsNullOrEmpty(s) || Alpha <= 0) return;
            float lh = LineHeight(f);
            using (LinearGradientBrush lg = SilverBrush(y + lh * 0.12f, lh * 0.8f)) { Hint(); g.DrawString(s, f, lg, x, y, Typo); }
        }

        public static void Glint(float x, float y, float w, float h, float r, float t, int peak)
        {
            if (Mute || Alpha <= 0 || t <= 0 || t >= 1) return;
            float bx = x - 50 + (w + 100) * t;
            using (GraphicsPath clip = Round(x, y, w, h, r))
            using (LinearGradientBrush lg = new LinearGradientBrush(new PointF(bx - 34, y), new PointF(bx + 34, y + h * 0.6f), Color.White, Color.White))
            {
                int a = (int)(peak * Alpha * (float)Math.Sin(t * Math.PI));
                ColorBlend cb = new ColorBlend(3);
                cb.Colors = new[] { Color.FromArgb(0, 255, 255, 255), Color.FromArgb(Math.Max(0, Math.Min(255, a)), 255, 255, 255), Color.FromArgb(0, 255, 255, 255) };
                cb.Positions = new[] { 0f, 0.5f, 1f };
                lg.InterpolationColors = cb;
                GraphicsState st = g.Save();
                g.SetClip(clip, CombineMode.Intersect);
                g.FillRectangle(lg, bx - 40, y, 80, h);
                g.Restore(st);
            }
        }

        public static void Ellipse(float x, float y, float w, float h, Color c) { if (!Mute && c.A > 0 && Alpha > 0) g.FillEllipse(Br(c), x, y, w, h); }

        public static void Text(string s, Font f, Color c, float x, float y, float w, float h, Align a)
        {
            if (Mute || string.IsNullOrEmpty(s) || Alpha <= 0 || c.A == 0) return;
            Hint(); g.DrawString(s, f, Br(c), new RectangleF(x, y, w, h), sf[(int)a]);
        }
        public static void Text(string s, Font f, Color c, RectangleF r, Align a) { Text(s, f, c, r.X, r.Y, r.Width, r.Height, a); }

        public static void TextWrap(string s, Font f, Color c, float x, float y, float w, float h)
        {
            if (Mute || string.IsNullOrEmpty(s) || Alpha <= 0) return;
            Hint(); g.DrawString(s, f, Br(c), new RectangleF(x, y, w, h), Wrap);
        }

        public static void TextAt(string s, Font f, Color c, float x, float y)
        {
            if (Mute || string.IsNullOrEmpty(s) || Alpha <= 0) return;
            Hint(); g.DrawString(s, f, Br(c), x, y, Typo);
        }

        public static float Width(string s, Font f)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string k = f.GetHashCode() + "\u0001" + s;
            float w;
            if (widths.TryGetValue(k, out w)) return w;
            if (widths.Count > 4000) widths.Clear();
            w = measure.MeasureString(s, f, 4000, Typo).Width;
            widths[k] = w;
            return w;
        }

        static readonly Dictionary<string, float> wrapH = new Dictionary<string, float>();
        public static float WrapHeight(string s, Font f, float w)
        {
            string k = f.GetHashCode() + "\u0001" + w + "\u0001" + s;
            float h;
            if (wrapH.TryGetValue(k, out h)) return h;
            if (wrapH.Count > 2000) wrapH.Clear();
            h = measure.MeasureString(s, f, (int)w, Wrap).Height;
            wrapH[k] = h;
            return h;
        }

        public static float LineHeight(Font f) { return f.GetHeight(measure); }

        public static void Image(Image img, RectangleF dst)
        {
            if (Mute || img == null || Alpha <= 0) return;
            if (Alpha >= 0.999f) { g.DrawImage(img, dst); return; }
            using (ImageAttributes ia = new ImageAttributes())
            {
                ColorMatrix cm = new ColorMatrix(); cm.Matrix33 = Alpha;
                ia.SetColorMatrix(cm);
                g.DrawImage(img, new Rectangle((int)Math.Round(dst.X), (int)Math.Round(dst.Y), (int)Math.Round(dst.Width), (int)Math.Round(dst.Height)), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
            }
        }

        public static void Silver(string s, Font f, float x, float y, float w, float h)
        {
            if (Mute || Alpha <= 0) return;
            RectangleF r = new RectangleF(x, y, w, h);
            using (LinearGradientBrush lg = new LinearGradientBrush(r, Color.White, Theme.Hex(0x8E8E93), LinearGradientMode.Vertical))
            {
                ColorBlend cb = new ColorBlend(3);
                cb.Colors = new[] { Ca(Color.White), Ca(Theme.Hex(0xECECF1)), Ca(Theme.Hex(0x8E8E93)) };
                cb.Positions = new[] { 0f, 0.38f, 1f };
                lg.InterpolationColors = cb;
                Hint(); g.DrawString(s, f, lg, r, sf[0]);
            }
        }
    }

    sealed class Anim
    {
        sealed class V { public float Cur, Target, Speed; }
        readonly Dictionary<string, V> vals = new Dictionary<string, V>();
        public bool Busy;

        public float Get(string id, bool on) { return Val(id, on ? 1f : 0f, 16f); }
        public float Get(string id, bool on, float speed) { return Val(id, on ? 1f : 0f, speed); }

        public float Val(string id, float target, float speed)
        {
            V v;
            if (!vals.TryGetValue(id, out v)) { v = new V(); v.Cur = target; vals[id] = v; }
            v.Target = target; v.Speed = speed;
            if (v.Cur != target) Busy = true;
            return v.Cur;
        }

        public float From(string id, float from, float target, float speed)
        {
            if (!vals.ContainsKey(id)) { V v = new V(); v.Cur = from; vals[id] = v; }
            return Val(id, target, speed);
        }

        public void Set(string id, float value)
        {
            V v;
            if (!vals.TryGetValue(id, out v)) { v = new V(); vals[id] = v; }
            v.Cur = value; v.Target = value;
        }

        public void Forget(string prefix)
        {
            List<string> dead = new List<string>();
            foreach (string k in vals.Keys) if (k.StartsWith(prefix)) dead.Add(k);
            foreach (string k in dead) vals.Remove(k);
        }

        public void Step(float dt)
        {
            Busy = false;
            foreach (V v in vals.Values)
            {
                if (v.Cur == v.Target) continue;
                float k = 1f - (float)Math.Exp(-v.Speed * dt);
                v.Cur += (v.Target - v.Cur) * k;
                float span = Math.Max(1f, Math.Abs(v.Target));
                if (Math.Abs(v.Target - v.Cur) < 0.0015f * span) v.Cur = v.Target;
                else Busy = true;
            }
        }

        public float Peek(string id) { V v; return vals.TryGetValue(id, out v) ? v.Cur : -1f; }

        public void SettleAll() { foreach (V v in vals.Values) v.Cur = v.Target; Busy = false; }

        public static float EaseOutExpo(float t) { if (t <= 0) return 0; if (t >= 1) return 1; return (1f - (float)Math.Pow(2, -10 * t)) / (1f - (float)Math.Pow(2, -10)); }
        public static float EaseOutCubic(float t) { if (t <= 0) return 0; if (t >= 1) return 1; float u = 1 - t; return 1 - u * u * u; }
        public static float EaseInOut(float t) { if (t <= 0) return 0; if (t >= 1) return 1; return t < 0.5f ? 4 * t * t * t : 1 - (float)Math.Pow(-2 * t + 2, 3) / 2; }
    }
}
