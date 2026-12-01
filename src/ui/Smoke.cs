using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Lanx
{
    sealed class Smoke
    {
        public readonly int W, H;
        public volatile bool Active;
        public float Strength = 1f;
        public Color Base = Color.FromArgb(17, 18, 20);

        int[] front, back, backdrop;
        readonly object swap = new object();
        volatile bool fresh, alive = true;
        readonly AutoResetEvent taken = new AutoResetEvent(false);
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        public readonly AutoResetEvent Ready = new AutoResetEvent(false);
        const double FrameStep = 1 / 60.0;
        readonly byte[] perm = new byte[512];
        readonly int lw, lh;
        readonly float[] low, lowA, lowB;
        double t = 8, ta, tb;
        const double KeyStep = 1 / 30.0;
        readonly ParallelOptions par = new ParallelOptions();

        public Smoke(int w, int h, float uiScale, int seed)
        {
            W = w; H = h;
            Random rnd = new Random(seed);
            for (int i = 0; i < 256; i++) perm[i] = (byte)i;
            for (int i = 255; i > 0; i--) { int j = rnd.Next(i + 1); byte tmp = perm[i]; perm[i] = perm[j]; perm[j] = tmp; }
            for (int i = 0; i < 256; i++) perm[256 + i] = perm[i];
            int div = Math.Max(3, (int)Math.Round(4 * uiScale));
            lw = w / div + 2; lh = h / div + 2;
            low = new float[lw * lh]; lowA = new float[lw * lh]; lowB = new float[lw * lh];
            par.MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2);
            front = new int[w * h]; back = new int[w * h];
            backdrop = MakeBackdrop(w, h, uiScale);
            Render(front, t);
            ta = t; tb = t + KeyStep; Field(lowA, ta); Field(lowB, tb);
        }

        public void Start()
        {
            Thread th = new Thread(Work);
            th.IsBackground = true; th.Priority = ThreadPriority.BelowNormal; th.Name = "Lanx smoke";
            th.Start();
        }

        public void Stop() { alive = false; wake.Set(); taken.Set(); }
        public void Wake() { wake.Set(); }

        public bool CopyTo(IntPtr dst)
        {
            bool was;
            lock (swap) { Marshal.Copy(front, 0, dst, front.Length); was = fresh; fresh = false; }
            if (was) taken.Set();
            return was;
        }

        public bool HasFresh { get { return fresh; } }

        public void RenderAt(double time) { lock (swap) { Render(front, time); } }

        void Work()
        {
            Stopwatch clock = Stopwatch.StartNew();
            double last = 0;
            while (alive)
            {
                if (!Active) { wake.WaitOne(250); last = clock.Elapsed.TotalSeconds; continue; }
                double now = clock.Elapsed.TotalSeconds;
                t += Math.Min(now - last, 0.1); last = now;
                if (t >= tb + KeyStep) { ta = t; tb = t + KeyStep; Field(lowA, ta); Field(lowB, tb); }
                while (t >= tb) { Array.Copy(lowB, lowA, lowA.Length); ta = tb; tb = ta + KeyStep; Field(lowB, tb); }
                float k = (float)((t - ta) / KeyStep);
                for (int i = 0; i < low.Length; i++) low[i] = lowA[i] + (lowB[i] - lowA[i]) * k;
                Upscale(back);
                lock (swap) { int[] x = front; front = back; back = x; fresh = true; }
                Ready.Set();
                taken.WaitOne(100);
                double spent = clock.Elapsed.TotalSeconds - now;
                if (spent < FrameStep) Thread.Sleep((int)((FrameStep - spent) * 1000));
            }
        }

        float Noise(float x, float y)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float xf = x - xi, yf = y - yi;
            xi &= 255; yi &= 255;
            float a = perm[perm[xi] + yi], b = perm[perm[xi + 1] + yi];
            float c = perm[perm[xi] + yi + 1], d = perm[perm[xi + 1] + yi + 1];
            float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
            return (a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v) / 255f;
        }

        float Fbm(float x, float y)
        {
            float s = 0, amp = 0.5f;
            for (int i = 0; i < 4; i++) { s += amp * Noise(x, y); x = x * 2.02f + 17.3f; y = y * 2.02f + 5.1f; amp *= 0.5f; }
            return s / 0.9375f;
        }

        void Render(int[] dst, double time) { Field(low, time); Upscale(dst); }

        void Field(float[] dst, double time)
        {
            float tt = (float)time;
            float strength = Strength;
            Parallel.For(0, lh, par, y =>
            {
                float v = (float)y / (lh - 2);
                for (int x = 0; x < lw; x++)
                {
                    float u = (float)x / (lw - 2);
                    float nx = u * 2.3f, ny = v * 1.35f;
                    float qx = Fbm(nx + tt * 0.028f, ny - tt * 0.016f);
                    float qy = Fbm(nx + 5.2f - tt * 0.020f, ny + 1.3f + tt * 0.024f);
                    float r = Fbm(nx * 1.7f + 3.0f * qx + tt * 0.012f, ny * 1.7f + 3.0f * qy - tt * 0.008f);
                    float ridge = 1f - Math.Abs(r - 0.5f) * 2f;
                    float r2 = ridge * ridge, r4 = r2 * r2, r8 = r4 * r4, r16 = r8 * r8;
                    float val = r16 * 0.9f + r8 * 0.35f + r4 * 0.08f;
                    val = 1f - (float)Math.Exp(-val * 1.5f);
                    float dx = (u - 0.52f) / 0.60f, dy = (v - 0.36f) / 0.72f;
                    float m = 1f - (dx * dx + dy * dy);
                    if (m < 0) m = 0;
                    m = m * m * (3 - 2 * m);
                    float a = val * m * 190f * strength;
                    dst[y * lw + x] = a > 255 ? 255 : a;
                }
            });
        }

        int[] xi, xt; byte[] tabR, tabG, tabB;

        void Upscale(int[] dst)
        {
            if (xi == null)
            {
                xi = new int[W]; xt = new int[W];
                float sx0 = (float)(lw - 2) / W;
                for (int x = 0; x < W; x++) { float fx = x * sx0; xi[x] = (int)fx; xt[x] = (int)((fx - xi[x]) * 256); }
                tabR = new byte[256]; tabG = new byte[256]; tabB = new byte[256];
                for (int a = 0; a < 256; a++) { tabR[a] = (byte)(Base.R + (255 - Base.R) * a / 255); tabG[a] = (byte)(Base.G + (255 - Base.G) * a / 255); tabB[a] = (byte)(Base.B + (255 - Base.B) * a / 255); }
            }
            float sy = (float)(lh - 2) / H;
            int[] bd = backdrop;
            int chunks = par.MaxDegreeOfParallelism * 2, per = (H + chunks - 1) / chunks;
            Parallel.For(0, chunks, par, c =>
            {
                int[] row = new int[lw];
                int yEnd = Math.Min(H, (c + 1) * per);
                for (int y = c * per; y < yEnd; y++)
                {
                    float fy = y * sy; int y0 = (int)fy; float ty = fy - y0;
                    int r0 = y0 * lw, r1 = r0 + lw;
                    for (int i = 0; i < lw; i++) row[i] = (int)((low[r0 + i] + (low[r1 + i] - low[r0 + i]) * ty) * 256);
                    int o = y * W;
                    for (int x = 0; x < W; x++)
                    {
                        int j = xi[x], t = xt[x];
                        int a = (row[j] * (256 - t) + row[j + 1] * t) >> 16;
                        if (a > 255) a = 255;
                        int p = bd[o + x];
                        int ia = 255 - (int)((uint)p >> 24);
                        int r = ((p >> 16) & 255) + ((tabR[a] * ia * 257 + 32896) >> 16);
                        int g = ((p >> 8) & 255) + ((tabG[a] * ia * 257 + 32896) >> 16);
                        int b = (p & 255) + ((tabB[a] * ia * 257 + 32896) >> 16);
                        dst[o + x] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
                    }
                }
            });
        }

        static int[] MakeBackdrop(int w, int h, float s)
        {
            using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float cx = w * 0.5f, rx = w * 0.52f * 0.72f, ry = h * 0.62f * 0.72f;
                    int steps = 24;
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(Math.Max(2, (int)(26f / steps * 1.7f)), 255, 255, 255)))
                        for (int i = 0; i < steps; i++) { float k = 1f - (float)i / steps; g.FillEllipse(b, cx - rx * k, -ry * k, 2 * rx * k, 2 * ry * k); }
                    Fade(g, 0, 0, 150 * s, h, new PointF(0, 0), new PointF(150 * s, 0));
                    Fade(g, w - 150 * s, 0, 150 * s, h, new PointF(w, 0), new PointF(w - 150 * s, 0));
                    Fade(g, 0, h - 110 * s, w, 110 * s, new PointF(0, h), new PointF(0, h - 110 * s));
                    using (Bitmap grain = MakeGrain(160, 5, 5))
                    using (TextureBrush tb = new TextureBrush(grain)) g.FillRectangle(tb, 0, 0, w, h);
                }
                int[] px = new int[w * h];
                BitmapData d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                bmp.UnlockBits(d);
                return px;
            }
        }

        static void Fade(Graphics g, float x, float y, float w, float h, PointF a, PointF b)
        {
            using (LinearGradientBrush lg = new LinearGradientBrush(a, b, Color.FromArgb(150, 0, 0, 0), Color.FromArgb(0, 0, 0, 0)))
            {
                lg.WrapMode = WrapMode.TileFlipX;
                g.FillRectangle(lg, x, y, w, h);
            }
        }

        public static Bitmap MakeGrain(int size, int seed, int maxAlpha)
        {
            Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            Random rnd = new Random(seed);
            int[] px = new int[size * size];
            for (int i = 0; i < px.Length; i++) { int a = rnd.Next(maxAlpha + 1); px[i] = (a << 24) | 0xFFFFFF; }
            BitmapData bd = b.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(px, 0, bd.Scan0, px.Length);
            b.UnlockBits(bd);
            return b;
        }
    }
}
