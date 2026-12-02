using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Lanx
{
    sealed class TextField
    {
        public readonly string Key;
        public string Hint = "";
        public int Max = 128;
        public bool Digits;
        public Font Font;
        public Action Changed, Submit;
        public int Caret, Anchor;
        public float Scroll;
        public RectangleF R;
        public float CaretX, CaretY, CaretH;
        public bool CaretVisible;
        public DateTime LastType = DateTime.Now;

        string text = "";
        readonly List<string> undo = new List<string>();
        readonly List<int> undoCaret = new List<int>();

        public TextField(string key, string hint, int max) { Key = key; Hint = hint; Max = max; Font = Fonts.Ui; }

        public bool Blur;
        Bitmap blurBmp; string blurKey; float blurW, blurH;

        void DrawBlurred(float x, float y, float lh)
        {
            float sc;
            using (System.Drawing.Drawing2D.Matrix m = G.g.Transform) sc = m.Elements[0];
            string key = text + "\u0001" + sc;
            if (blurKey != key)
            {
                blurW = G.Width(text, Font) + 16; blurH = lh + 10;
                int bw = Math.Max(2, (int)Math.Ceiling(blurW * sc)), bh = Math.Max(2, (int)Math.Ceiling(blurH * sc));
                using (Bitmap full = new Bitmap(bw, bh, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                {
                    using (Graphics g = Graphics.FromImage(full))
                    using (SolidBrush b = new SolidBrush(Theme.Text))
                    {
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                        g.ScaleTransform(sc, sc);
                        g.DrawString(text, Font, b, 8, 5, G.Typo);
                    }
                    int sw = Math.Max(1, bw / 5), sh = Math.Max(1, bh / 5);
                    using (Bitmap small = new Bitmap(sw, sh, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                    {
                        using (Graphics g = Graphics.FromImage(small))
                        {
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                            g.DrawImage(full, new Rectangle(0, 0, sw, sh));
                        }
                        if (blurBmp != null) blurBmp.Dispose();
                        blurBmp = new Bitmap(bw, bh, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (Graphics g = Graphics.FromImage(blurBmp))
                        {
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                            g.DrawImage(small, new Rectangle(0, 0, bw, bh));
                        }
                    }
                }
                blurKey = key;
            }
            G.Image(blurBmp, new RectangleF(x - 8, y - 5, blurW, blurH));
        }

        public string Text
        {
            get { return text; }
            set { text = Clean(value ?? ""); Caret = Anchor = Math.Min(Caret, text.Length); undo.Clear(); undoCaret.Clear(); Scroll = 0; }
        }

        public bool HasSel { get { return Caret != Anchor; } }
        public int SelMin { get { return Math.Min(Caret, Anchor); } }
        public int SelMax { get { return Math.Max(Caret, Anchor); } }

        string Clean(string s)
        {
            s = s.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');
            if (Digits) { System.Text.StringBuilder b = new System.Text.StringBuilder(); foreach (char c in s) if (c >= '0' && c <= '9') b.Append(c); s = b.ToString(); }
            return s;
        }

        void Edit(string nt, int caret)
        {
            if (nt == text) { Caret = Anchor = caret; return; }
            undo.Add(text); undoCaret.Add(Caret);
            if (undo.Count > 100) { undo.RemoveAt(0); undoCaret.RemoveAt(0); }
            text = nt; Caret = Anchor = Math.Max(0, Math.Min(caret, text.Length));
            LastType = DateTime.Now;
            if (Changed != null) Changed();
        }

        public void Type(string s)
        {
            s = Clean(s);
            string nt = text.Substring(0, SelMin) + text.Substring(SelMax);
            int room = Max - nt.Length;
            if (room <= 0 && s.Length > 0) { LastType = DateTime.Now; return; }
            if (s.Length > room) s = s.Substring(0, room);
            Edit(nt.Insert(SelMin, s), SelMin + s.Length);
        }

        static bool IsWord(char c) { return char.IsLetterOrDigit(c) || c == '_'; }
        int WordLeft(int i) { while (i > 0 && !IsWord(text[i - 1])) i--; while (i > 0 && IsWord(text[i - 1])) i--; return i; }
        int WordRight(int i) { while (i < text.Length && !IsWord(text[i])) i++; while (i < text.Length && IsWord(text[i])) i++; return i; }

        void MoveTo(int i, bool shift) { Caret = Math.Max(0, Math.Min(text.Length, i)); if (!shift) Anchor = Caret; LastType = DateTime.Now; }

        public void SelectAll() { Anchor = 0; Caret = text.Length; LastType = DateTime.Now; }
        public void SelectWord(int at)
        {
            int a = at, b = at;
            while (a > 0 && IsWord(text[a - 1])) a--;
            while (b < text.Length && IsWord(text[b])) b++;
            Anchor = a; Caret = b;
        }

        public bool KeyDown(Keys k, bool ctrl, bool shift)
        {
            switch (k)
            {
                case Keys.Left: if (HasSel && !shift) MoveTo(SelMin, false); else MoveTo(ctrl ? WordLeft(Caret) : Caret - 1, shift); return true;
                case Keys.Right: if (HasSel && !shift) MoveTo(SelMax, false); else MoveTo(ctrl ? WordRight(Caret) : Caret + 1, shift); return true;
                case Keys.Home: MoveTo(0, shift); return true;
                case Keys.End: MoveTo(text.Length, shift); return true;
                case Keys.Back:
                    if (HasSel) Type("");
                    else if (Caret > 0) { int from = ctrl ? WordLeft(Caret) : Caret - 1; Edit(text.Remove(from, Caret - from), from); }
                    return true;
                case Keys.Delete:
                    if (HasSel) Type("");
                    else if (Caret < text.Length) { int to = ctrl ? WordRight(Caret) : Caret + 1; Edit(text.Remove(Caret, to - Caret), Caret); }
                    return true;
                case Keys.Enter: if (Submit != null) Submit(); return true;
            }
            if (ctrl)
            {
                switch (k)
                {
                    case Keys.A: SelectAll(); return true;
                    case Keys.C: if (HasSel) Clip(text.Substring(SelMin, SelMax - SelMin)); return true;
                    case Keys.X: if (HasSel) { Clip(text.Substring(SelMin, SelMax - SelMin)); Type(""); } return true;
                    case Keys.V: try { if (Clipboard.ContainsText()) Type(Clipboard.GetText()); } catch { } return true;
                    case Keys.Z:
                        if (undo.Count > 0)
                        {
                            int n = undo.Count - 1;
                            text = undo[n]; Caret = Anchor = Math.Min(undoCaret[n], text.Length);
                            undo.RemoveAt(n); undoCaret.RemoveAt(n);
                            if (Changed != null) Changed();
                        }
                        return true;
                }
            }
            return false;
        }

        static void Clip(string s) { try { Clipboard.SetText(s); } catch { } }

        float Prefix(int i) { return i <= 0 ? 0 : G.Width(text.Substring(0, Math.Min(i, text.Length)), Font); }

        public int HitTest(float x)
        {
            float local = x - (R.X + 12) + Scroll;
            if (local <= 0) return 0;
            float prev = 0;
            for (int i = 1; i <= text.Length; i++)
            {
                float w = Prefix(i);
                if (local < (prev + w) / 2) return i - 1;
                prev = w;
            }
            return text.Length;
        }

        public void Draw(RectangleF r, float hover, float focus, bool focused)
        {
            R = new RectangleF(r.X + G.Ox, r.Y + G.Oy, r.Width, r.Height);

            G.Fill(r, 10, Theme.Input);
            G.Stroke(r.X, r.Y, r.Width, r.Height, 10, Theme.Mix(Theme.Mix(Theme.InputLine, Theme.InputHover, hover), Theme.InputFocus, focus), 1f);

            float inner = r.Width - 24, lh = G.LineHeight(Font), ty = r.Y + (r.Height - lh) / 2;
            float cx = Prefix(Caret);
            if (focused)
            {
                if (cx - Scroll > inner) Scroll = cx - inner;
                if (cx - Scroll < 0) Scroll = cx;
                float full = Prefix(text.Length);
                if (full - Scroll < inner) Scroll = Math.Max(0, full - inner);
            }
            else Scroll = 0;

            System.Drawing.Drawing2D.GraphicsState st = G.g.Save();
            G.g.SetClip(new RectangleF(r.X + 8, r.Y + 2, r.Width - 16, r.Height - 4));
            float tx = r.X + 12 - Scroll;
            if (text.Length == 0)
            {
                G.TextAt(Hint, Font, Theme.A((int)(255 - 90 * focus), Theme.Dim), r.X + 12 + 4 * focus, ty);
            }
            else
            {
                if (focused && HasSel)
                {
                    float a = Prefix(SelMin), b = Prefix(SelMax);
                    G.Fill(tx + a, ty - 1, b - a, lh + 2, 2, Theme.A(70, Color.White));
                }
                if (Blur) DrawBlurred(tx, ty, lh);
                else G.TextAt(text, Font, Theme.Text, tx, ty);
            }
            G.g.Restore(st);

            CaretVisible = focused;
            CaretX = tx + cx + G.Ox; CaretY = ty + G.Oy; CaretH = lh;
        }
    }
}
