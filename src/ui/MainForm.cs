using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Lanx
{
    sealed class Region
    {
        public RectangleF R;
        public string Id, Tip;
        public Action Click;
        public TextField Field;
    }

    sealed partial class MainForm : Form
    {
        public const int W = 1136, H = 540;
        public new const int Top = 68;
        const float CX1 = 16, CX2 = 388, CX3 = 760, CW = 360;

        readonly bool snapshot;
        float scale = 1f;
        int pw, ph;
        Surface surf;
        Bitmap overlay;
        Graphics og;
        Smoke smoke;
        readonly Anim anim = new Anim();
        readonly Rpc rpc = new Rpc();
        readonly Web web = new Web();
        AppSettings cfg;
        List<Preset> presets;
        Preset active;
        Preset draft = new Preset();
        Preset stable;
        Preset sel;
        long startTime;
        long previewStart = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        DateTime lastEdit = DateTime.MinValue;

        string page = "presence", prevPage;
        int pageDir;
        double pageSwitch = -10;
        string hoverId, pressId;
        Region tipRegion;
        PointF mouse = new PointF(-100, -100);
        List<Region> regions = new List<Region>(), building;
        bool noRegions;
        TextField focus, dragField;
        readonly Dictionary<string, double> hoverStart = new Dictionary<string, double>();
        int clickCount; DateTime lastClick; PointF lastClickPos;
        string statusText = "", prevStatus = ""; Color statusColor = Theme.Dim, prevStatusColor = Theme.Dim; double statusAt = -10;
        string toastText; Color toastColor; double toastAt = -10;
        bool overlayDirty = true, timeBusy;
        PointF pulseAt; bool pulseOn;
        float caretDrawX = -1;
        double now;
        readonly Stopwatch clock = Stopwatch.StartNew();
        double lastFrame, opacityTarget = 1;
        bool hiding, started;
        int frames, redraws; double fpsAt; public float Fps;
        readonly string fpsLog = Environment.GetEnvironmentVariable("LANX_FPS_LOG");
        readonly System.Windows.Forms.Timer slow = new System.Windows.Forms.Timer();
        bool slowDue, dwmOk = true;
        NotifyIcon tray;
        Icon icoApp, icoLive, icoIdle;

        TextField tfId, tfDetails, tfState, tfLarge, tfLargeText, tfSmall, tfSmallText, tfB1, tfU1, tfB2, tfU2, tfName, tfImport;
        TextField[] presenceFields;

        public MainForm(bool snapshotMode)
        {
            snapshot = snapshotMode;
            Text = "Lanx RPC";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, false);
            KeyPreview = true;

            icoApp = LoadIcon("lanx-app.ico"); icoLive = LoadIcon("lanx.ico"); icoIdle = LoadIcon("lanx-idle.ico");
            Icon = icoApp;

            using (Graphics sg = Graphics.FromHwnd(IntPtr.Zero)) scale = sg.DpiX / 96f;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            scale = Math.Max(1f, Math.Min(scale, Math.Min((wa.Width - 40f) / W, (wa.Height - 40f) / H)));
            pw = (int)Math.Round(W * scale); ph = (int)Math.Round(H * scale);
            ClientSize = new Size(pw, ph);

            surf = new Surface(pw, ph);
            overlay = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb);
            og = Graphics.FromImage(overlay);
            smoke = new Smoke(pw, ph, scale, 11);

            BuildFields();
            LoadState();

            rpc.Changed = () => { try { if (IsHandleCreated) BeginInvoke(new Action(OnRpcChanged)); } catch { } };
            web.Post = a => { try { if (IsHandleCreated) BeginInvoke(a); else a(); } catch { } };
            web.Updated = () => { overlayDirty = true; };
        }

        static Icon LoadIcon(string name)
        {
            Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            return s != null ? new Icon(s) : SystemIcons.Application;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;
                cp.Style |= 0x20000;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = 2; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4);
            int border = 0x002E2B2A; Native.DwmSetWindowAttribute(Handle, 34, ref border, 4);
        }

        void BuildFields()
        {
            tfId = new TextField("id", "long number from the developer portal", 22); tfId.Digits = true;
            tfDetails = new TextField("details", "first line", 128);
            tfState = new TextField("state", "second line", 128);
            tfLarge = new TextField("large", "https://... or asset name", 300);
            tfLargeText = new TextField("largeText", "text when hovering", 128);
            tfSmall = new TextField("small", "https://... or asset name", 300);
            tfSmallText = new TextField("smallText", "text when hovering", 128);
            tfB1 = new TextField("b1", "label", 32); tfU1 = new TextField("u1", "https://", 512);
            tfB2 = new TextField("b2", "label", 32); tfU2 = new TextField("u2", "https://", 512);
            presenceFields = new[] { tfId, tfDetails, tfState, tfLarge, tfLargeText, tfSmall, tfSmallText, tfB1, tfU1, tfB2, tfU2 };
            foreach (TextField f in presenceFields) { f.Changed = OnDraftEdited; f.Submit = ApplyPresence; }
            tfName = new TextField("name", "config name", 40);
            tfName.Submit = () => { CommitRename(); SetFocus(null); };
            tfImport = new TextField("import", "LANX:...  or  https://github.com/...", 4000);
            tfImport.Submit = ImportFromField;
            tfImport.Changed = () => { importError = null; overlayDirty = true; };
        }

        void LoadState()
        {
            bool brought = !snapshot && Store.ImportFromPackagedCopy();
            cfg = Store.LoadSettings();
            tfId.Blur = cfg.HideId;
            if (brought && !StartupOn)
            {
                try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue("Lanx RPC", "\"" + ExePath + "\" -Minimized"); } catch { }
            }
            Preset migrated = Store.MigrateOld(cfg);
            presets = Store.LoadAll();
            if (migrated != null && presets.Count == 0) { try { Store.Save(migrated); presets.Add(migrated); cfg.Active = migrated.Name; Store.SaveSettings(cfg); } catch { } }
            MigrateStartup();
            active = presets.Find(p => p.Name == cfg.Active);
            if (active == null && presets.Count > 0) active = presets[0];
            if (active != null) LoadIntoEditor(active.Clone());
            stable = draft.Clone();
            sel = active;
            if (sel != null) tfName.Text = sel.Name;
            smoke.Strength = 1f;
            rpc.SetClient(cfg.Client);
            if (stable.Id.Length >= 15) rpc.Identify(stable.Id);
            if (active == null) SetStatus("Paste your Application ID, fill in the text, then press Update presence.", Theme.Dim, false);
            else SetStatus("Press Update presence to show this on your profile.", Theme.Dim, false);
        }

        void LoadIntoEditor(Preset p)
        {
            draft = p.Clone();
            tfId.Text = p.Id; tfDetails.Text = p.Details; tfState.Text = p.State;
            tfLarge.Text = p.Large; tfLargeText.Text = p.LargeText; tfSmall.Text = p.Small; tfSmallText.Text = p.SmallText;
            tfB1.Text = p.B1; tfU1.Text = p.U1; tfB2.Text = p.B2; tfU2.Text = p.U2;
            stable = draft.Clone();
            if (stable.Id.Length >= 15) rpc.Identify(stable.Id);
        }

        void OnDraftEdited()
        {
            draft.Id = tfId.Text; draft.Details = tfDetails.Text; draft.State = tfState.Text;
            draft.Large = tfLarge.Text.Trim(); draft.LargeText = tfLargeText.Text; draft.Small = tfSmall.Text.Trim(); draft.SmallText = tfSmallText.Text;
            draft.B1 = tfB1.Text; draft.U1 = tfU1.Text.Trim(); draft.B2 = tfB2.Text; draft.U2 = tfU2.Text.Trim();
            lastEdit = DateTime.Now;
            overlayDirty = true;
        }

        bool Dirty { get { return active == null ? (draft.Id != "" || draft.Details != "" || draft.State != "") : !draft.SameAs(active); } }

        Preset PreviewDraft()
        {
            Preset p = draft.Clone();
            p.Id = stable.Id; p.Large = stable.Large; p.Small = stable.Small;
            return p;
        }

        public void Start(bool show)
        {
            CreateHandle();
            rpc.Start();
            smoke.Start();
            slow.Interval = 33;
            slow.Tick += OnSlowTick;
            slow.Start();
            Application.Idle += OnIdle;
            BuildTray();
            started = true;
            if (cfg.Live && active != null && active.Id.Length >= 15) ApplyPresence(true);
            if (show) ShowFromTray();
        }

        public void ShowFromTray()
        {
            if (!Visible || hiding)
            {
                hiding = false;
                Opacity = 0; opacityTarget = 1;
                StartReveal(null, 0);
                Show();
            }
            WindowState = FormWindowState.Normal;
            Native.ShowWindow(Handle, 9);
            Native.SetForegroundWindow(Handle);
            Activate();
            overlayDirty = true;
        }

        void HideToTray()
        {
            SetFocus(null);
            hiding = true; opacityTarget = 0;
            overlayDirty = true;
        }

        bool trayTipShown;
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.None) && cfg.CloseToTray)
            {
                e.Cancel = true;
                HideToTray();
                if (!trayTipShown && tray != null)
                {
                    tray.ShowBalloonTip(3000, "Lanx RPC is still running", "Your presence stays on. Right-click the tray icon to exit.", ToolTipIcon.Info);
                    trayTipShown = true;
                }
                return;
            }
            if (!exiting) { e.Cancel = true; ExitApp(); }
            base.OnFormClosing(e);
        }

        bool exiting;
        void ExitApp()
        {
            if (exiting) return;
            exiting = true;
            if (fpsLog != null) try { File.AppendAllText(fpsLog, "EXIT " + Environment.StackTrace + "\r\n"); } catch { }
            slow.Stop();
            Application.Idle -= OnIdle;
            smoke.Stop();
            rpc.Shutdown();
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            Close();
            Application.ExitThread();
        }

        void OnSlowTick(object s, EventArgs e)
        {
            slowDue = true;
            if ((DateTime.Now - lastEdit).TotalMilliseconds > 650 && (stable.Id != draft.Id || stable.Large != draft.Large || stable.Small != draft.Small))
            {
                bool idChanged = stable.Id != draft.Id;
                stable.Id = draft.Id; stable.Large = draft.Large; stable.Small = draft.Small;
                if (idChanged && stable.Id.Length >= 15) rpc.Identify(stable.Id);
                overlayDirty = true;
            }
            long sec = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (sec != lastSecond) { lastSecond = sec; if (page != "settings") overlayDirty = true; }
            if (toastText != null && now - toastAt < 3) overlayDirty = true;
            if (Visible && Foreground && clock.Elapsed.TotalSeconds - glintAt > 7) { glintAt = clock.Elapsed.TotalSeconds; overlayDirty = true; }
        }
        long lastSecond;

        bool CanDraw { get { return started && Visible && WindowState != FormWindowState.Minimized && !exiting; } }
        bool Foreground { get { return Form.ActiveForm == this; } }

        void OnIdle(object s, EventArgs e)
        {
            IntPtr[] wait = { smoke.Ready.SafeWaitHandle.DangerousGetHandle() };
            while (CanDraw && Native.AppIdle())
            {
                bool fg = Foreground;
                smoke.Active = cfg.Animate && fg && !hiding;
                bool fast = overlayDirty || anim.Busy || timeBusy || hiding || Opacity < 1 || web.Fading || (focus != null && fg) || (pulseOn && fg);
                if (fast || smoke.HasFresh)
                {
                    double t0 = clock.Elapsed.TotalSeconds;
                    Frame();
                    if (fast)
                    {
                        if (dwmOk && Native.DwmFlush() != 0) dwmOk = false;
                        if (clock.Elapsed.TotalSeconds - t0 < 0.002) Thread.Sleep(1);
                    }
                    continue;
                }
                if (smoke.Active) { Native.MsgWaitForMultipleObjects(1, wait, false, 100, 0x04FF); continue; }
                if ((pulseOn || focus != null) && slowDue) { slowDue = false; Frame(); }
                return;
            }
        }

        void Frame()
        {
            now = clock.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(0.05, Math.Max(0.0001, now - lastFrame));
            lastFrame = now;

            if (Opacity != opacityTarget)
            {
                double o = Opacity + (opacityTarget > Opacity ? dt / 0.18 : -dt / 0.13);
                o = Math.Max(0, Math.Min(1, o));
                Opacity = o;
                if (hiding && o <= 0) { hiding = false; Hide(); Opacity = 1; return; }
            }

            anim.Step(dt);
            if (overlayDirty || anim.Busy || timeBusy || web.Fading)
            {
                overlayDirty = false;
                DrawOverlay(); redraws++;
            }
            Compose(dt);
            surf.Present(Handle);

            frames++;
            if (now - fpsAt >= 1)
            {
                Fps = (float)(frames / (now - fpsAt)); frames = 0; fpsAt = now;
                if (fpsLog != null) try { File.AppendAllText(fpsLog, DateTime.Now.ToString("HH:mm:ss") + " " + Fps.ToString("0") + " fps, " + redraws + " UI redraws, busy=" + anim.Busy + " time=" + timeBusy + " fading=" + web.Fading + " dirty=" + overlayDirty + "\r\n");
                redraws = 0; } catch { }
            }
        }

        Bitmap staticLayer; Graphics sg; string staticSig;

        void DrawOverlay()
        {
            float m = anim.Peek("impmode");
            bool moving = now - pageSwitch < RevealEnd || hiding || (m > 0 && m < 1);
            if (moving) { DrawPass(0); return; }
            if (staticSig == null) BuildStatic();
            DrawPass(2);
            if (sig.ToString() != staticSig) { BuildStatic(); DrawPass(2); }
        }

        void DrawPass(int mode)
        {
            og.ResetTransform();
            if (mode == 2)
            {
                og.CompositingMode = CompositingMode.SourceCopy;
                og.DrawImage(staticLayer, new Rectangle(0, 0, pw, ph), 0, 0, pw, ph, GraphicsUnit.Pixel);
                og.CompositingMode = CompositingMode.SourceOver;
            }
            else og.Clear(Color.Transparent);
            G.Setup(og);
            og.ScaleTransform(scale, scale);
            G.g = og; G.Alpha = 1; G.Ox = 0; G.Oy = 0; G.Mute = false;
            layer = mode; sig.Clear();
            building = new List<Region>();
            timeBusy = false;
            DrawAll();
            layer = 0;
            regions = building; building = null;
            UpdateHover();
        }

        void BuildStatic()
        {
            if (staticLayer == null) { staticLayer = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb); sg = Graphics.FromImage(staticLayer); }
            sg.ResetTransform();
            sg.Clear(Color.Transparent);
            G.Setup(sg);
            sg.ScaleTransform(scale, scale);
            G.g = sg; G.Alpha = 1; G.Ox = 0; G.Oy = 0;
            List<Region> keep = building; building = null; noRegions = true;
            layer = 1; G.Mute = true; sig.Clear();
            DrawAll();
            staticSig = sig.ToString();
            layer = 0; G.Mute = false; noRegions = false; building = keep;
            G.g = og;
        }

        void Compose(float dt)
        {
            smoke.CopyTo(surf.Bits);
            Graphics g = surf.G;
            g.ResetTransform();
            g.CompositingMode = CompositingMode.SourceOver;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.None;
            g.DrawImage(overlay, new Rectangle(0, 0, pw, ph), 0, 0, pw, ph, GraphicsUnit.Pixel);

            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            G.Alpha = 1;
            if (pulseOn)
            {
                float ph2 = (float)((now % 2.0) / 2.0), k = 1f - (float)Math.Pow(1 - ph2, 3);
                float r = 4f * (1f + 1.5f * k);
                using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(140 * (1 - k)), Theme.Good)))
                    g.FillEllipse(b, pulseAt.X - r, pulseAt.Y - r, 2 * r, 2 * r);
            }
            if (focus != null && focus.CaretVisible && !focus.HasSel)
            {
                if (caretDrawX < 0 || Math.Abs(caretDrawX - focus.CaretX) > 80) caretDrawX = focus.CaretX;
                caretDrawX += (focus.CaretX - caretDrawX) * (1f - (float)Math.Exp(-38 * dt));
                double since = (DateTime.Now - focus.LastType).TotalSeconds;
                float a = since < 0.5 ? 1f : (float)(0.5 + 0.5 * Math.Cos((since - 0.5) * Math.PI * 2 / 1.1));
                using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(235 * Math.Max(0, Math.Min(1, a * 1.4f))), 245, 245, 247)))
                    g.FillRectangle(b, caretDrawX - 0.5f, focus.CaretY + 1, 1.5f, focus.CaretH - 2);
            }
            else caretDrawX = -1;
            g.ResetTransform();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (!started && !snapshot) return;
            overlayDirty = true;
            Frame();
        }

        protected override void OnActivated(EventArgs e) { base.OnActivated(e); smoke.Wake(); overlayDirty = true; }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); overlayDirty = true; }

        void Hit(RectangleF r, string id, Action click) { Hit(r, id, click, null); }
        void Hit(RectangleF r, string id, Action click, string tip)
        {
            if (noRegions || building == null) return;
            Region g = new Region();
            g.R = new RectangleF(r.X + G.Ox, r.Y + G.Oy, r.Width, r.Height);
            g.Id = id; g.Click = click; g.Tip = tip;
            building.Add(g);
        }
        void HitField(RectangleF r, TextField f)
        {
            if (noRegions || building == null) return;
            Region g = new Region();
            g.R = new RectangleF(r.X + G.Ox, r.Y + G.Oy, r.Width, r.Height);
            g.Id = "field:" + f.Key; g.Field = f;
            building.Add(g);
        }
        bool Hot(string id) { return hoverId == id; }
        float HoverAge(string id) { double t; return hoverId == id && hoverStart.TryGetValue(id, out t) ? (float)(now - t) : 99f; }

        Region RegionAt(PointF p)
        {
            for (int i = regions.Count - 1; i >= 0; i--) if (regions[i].R.Contains(p)) return regions[i];
            return null;
        }

        void UpdateHover()
        {
            Region r = RegionAt(mouse);
            string id = r == null ? null : r.Id;
            if (id != hoverId)
            {
                hoverId = id;
                if (id != null) hoverStart[id] = clock.Elapsed.TotalSeconds;
                tipRegion = r != null && r.Tip != null ? r : null;
                overlayDirty = true;
            }
            Cursor c = r == null ? Cursors.Default : r.Field != null ? Cursors.IBeam : r.Click != null ? Cursors.Hand : Cursors.Default;
            if (Cursor != c) Cursor = c;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            mouse = new PointF(e.X / scale, e.Y / scale);
            if (dragField != null)
            {
                int c = dragField.HitTest(mouse.X);
                if (c != dragField.Caret) { dragField.Caret = c; dragField.LastType = DateTime.Now; overlayDirty = true; }
                return;
            }
            UpdateHover();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            mouse = new PointF(-100, -100);
            if (hoverId != null) { hoverId = null; tipRegion = null; overlayDirty = true; }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            mouse = new PointF(e.X / scale, e.Y / scale);
            if (e.Button != MouseButtons.Left) return;
            bool near = Math.Abs(mouse.X - lastClickPos.X) < 4 && Math.Abs(mouse.Y - lastClickPos.Y) < 4;
            clickCount = near && (DateTime.Now - lastClick).TotalMilliseconds < SystemInformation.DoubleClickTime ? clickCount + 1 : 1;
            lastClick = DateTime.Now; lastClickPos = mouse;

            Region r = RegionAt(mouse);
            if (r != null && r.Field != null)
            {
                TextField f = r.Field;
                SetFocus(f);
                int at = f.HitTest(mouse.X);
                if (clickCount == 2) f.SelectWord(at);
                else if (clickCount >= 3) f.SelectAll();
                else { f.Caret = at; if ((ModifierKeys & Keys.Shift) == 0) f.Anchor = at; dragField = f; }
                f.LastType = DateTime.Now;
                Capture = true;
                overlayDirty = true;
                return;
            }
            if (r != null && r.Click != null) { pressId = r.Id; Capture = true; overlayDirty = true; if (focus != null && !r.Id.StartsWith("keepfocus")) SetFocus(null); return; }
            SetFocus(null);
            if (mouse.Y < 56) Native.Drag(Handle);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            mouse = new PointF(e.X / scale, e.Y / scale);
            dragField = null;
            Capture = false;
            if (pressId == null) return;
            string id = pressId; pressId = null; overlayDirty = true;
            Region r = RegionAt(mouse);
            if (r != null && r.Id == id && r.Click != null)
            {
                r.Click();
                if (clickCount >= 2 && id.StartsWith("cfg:") && sel != null) UsePreset(sel);
            }
            UpdateHover();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (page == "settings" && legalDoc != null)
            {
                legalScrollTarget = Math.Max(0, Math.Min(legalScrollMax, legalScrollTarget - e.Delta / 120f * 60f));
                overlayDirty = true;
                return;
            }
            if (page == "configs" && listRect.Contains(mouse))
            {
                scrollTarget = Math.Max(0, Math.Min(scrollMax, scrollTarget - e.Delta / 120f * 62f));
                overlayDirty = true;
            }
        }

        void SetFocus(TextField f)
        {
            if (focus == f) return;
            if (focus == tfName && f != tfName) CommitRename();
            focus = f;
            if (f != null) { f.LastType = DateTime.Now; caretDrawX = -1; }
            overlayDirty = true;
        }

        TextField[] TabOrder()
        {
            if (page == "presence") return presenceFields;
            if (page == "configs") return importMode ? new[] { tfImport } : new[] { tfName };
            return new TextField[0];
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            bool ctrl = (keyData & Keys.Control) != 0, shift = (keyData & Keys.Shift) != 0;
            if (ctrl && k == Keys.S) { SaveDraftToActive(true); return true; }
            if (k == Keys.Tab)
            {
                TextField[] order = TabOrder();
                if (order.Length > 0)
                {
                    int i = Array.IndexOf(order, focus);
                    i = i < 0 ? (shift ? order.Length - 1 : 0) : (i + (shift ? order.Length - 1 : 1)) % order.Length;
                    SetFocus(order[i]); order[i].SelectAll();
                }
                return true;
            }
            if (focus == null && k == Keys.Escape && legalDoc != null) { CloseLegal(); return true; }
            if (focus != null)
            {
                if (k == Keys.Escape) { SetFocus(null); return true; }
                if (focus.KeyDown(k, ctrl, shift)) { overlayDirty = true; return true; }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (focus != null && e.KeyChar >= ' ' && e.KeyChar != (char)127) { focus.Type(e.KeyChar.ToString()); overlayDirty = true; e.Handled = true; }
        }

        static readonly string[] Pages = { "presence", "configs", "preview", "changelog", "settings" };

        void SwitchPage(string p)
        {
            if (p == page) return;
            int a = Array.IndexOf(Pages, page), b = Array.IndexOf(Pages, p);
            SetFocus(null);
            legalDoc = null;
            StartReveal(page, Math.Sign(b - a));
            glintAt = clock.Elapsed.TotalSeconds + 0.12;
            page = p;
            if (p == "configs" && sel == null) Select(active ?? (presets.Count > 0 ? presets[0] : null));
            overlayDirty = true;
        }

        void StartReveal(string from, int dir)
        {
            prevPage = from; pageDir = dir;
            pageSwitch = clock.Elapsed.TotalSeconds;
            overlayDirty = true;
        }

        void SetStatus(string text, Color c) { SetStatus(text, c, true); }
        void SetStatus(string text, Color c, bool animate)
        {
            if (text == statusText && c == statusColor) return;
            prevStatus = statusText; prevStatusColor = statusColor;
            statusText = text; statusColor = c;
            statusAt = animate ? clock.Elapsed.TotalSeconds : -10;
            overlayDirty = true;
        }

        void Toast(string text, Color c)
        {
            toastText = text; toastColor = c; toastAt = clock.Elapsed.TotalSeconds;
            overlayDirty = true;
        }

        void OnRpcChanged()
        {
            RpcInfo i = rpc.Info;
            switch (i.Status)
            {
                case "live": SetStatus("Live on " + (i.Client != "" ? i.Client : "Discord") + ". Closing keeps it on in the tray.", Theme.Good); break;
                case "connecting": SetStatus("Connecting to Discord...", Theme.Idle); break;
                case "waiting": SetStatus("Waiting for Discord (" + i.Message.TrimEnd('.') + "). Retrying automatically.", Theme.Idle); break;
                case "error": SetStatus(i.Message, Theme.Bad); break;
            }
            if (tray != null)
            {
                bool live = i.Status == "live";
                tray.Icon = live ? icoLive : icoIdle;
                string t = live ? "Lanx RPC - live" : i.Status == "waiting" ? "Lanx RPC - waiting for Discord" : "Lanx RPC - off";
                if (live && active != null) t += " (" + active.Name + ")";
                tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
            }
            overlayDirty = true;
        }

        void ApplyPresence() { ApplyPresence(false); }
        void ApplyPresence(bool quiet)
        {
            string id = draft.Id.Trim();
            if (id.Length < 15) { SetStatus("Paste your Application ID first: Discord Developer Portal, your app, Application ID.", Theme.Bad); if (!quiet) Shake("field:id"); return; }
            string json;
            try { json = Presence.Build(draft, ref startTime); }
            catch (Exception e) { SetStatus(e.Message, Theme.Bad); return; }
            SaveDraftToActive(false);
            cfg.Live = true; Store.SaveSettings(cfg);
            rpc.SetPresence(id, json);
            if (!quiet) { pressFlash = clock.Elapsed.TotalSeconds; }
            overlayDirty = true;
        }
        double pressFlash = -10;

        void ClearPresence()
        {
            rpc.Clear();
            startTime = 0;
            cfg.Live = false; Store.SaveSettings(cfg);
            SetStatus("Presence cleared. Press Update presence to turn it back on.", Theme.Dim);
        }

        bool IsLive { get { return rpc.Info.Status == "live"; } }

        string shakeId; double shakeAt = -10;
        void Shake(string id) { shakeId = id; shakeAt = clock.Elapsed.TotalSeconds; overlayDirty = true; }
        float ShakeX(string id)
        {
            if (id != shakeId) return 0;
            float t = (float)(now - shakeAt);
            if (t > 0.45f) return 0;
            timeBusy = true;
            return (float)(Math.Sin(t * 50) * 6 * (1 - t / 0.45f));
        }

        string importError; bool importBusy, importMode;
        double armedDeleteAt = -10, armedOverwriteAt = -10;
        float scrollTarget, scrollMax;
        RectangleF listRect;

        void Select(Preset p)
        {
            if (focus == tfName) CommitRename();
            sel = p;
            tfName.Text = p != null ? p.Name : "";
            armedDeleteAt = armedOverwriteAt = -10;
            overlayDirty = true;
        }

        void SaveDraftToActive(bool toast)
        {
            try
            {
                if (active == null)
                {
                    Preset p = draft.Clone(); p.Name = Store.UniqueName(presets, "My presence", null); p.File = null; p.Created = 0;
                    Store.Save(p); presets.Add(p); active = p;
                    if (sel == null) Select(p);
                }
                else
                {
                    string name = active.Name, file = active.File; long created = active.Created;
                    CopyContent(draft, active); active.Name = name; active.File = file; active.Created = created;
                    Store.Save(active);
                }
                cfg.Active = active.Name; Store.SaveSettings(cfg);
                if (toast) Toast("Saved to " + active.Name, Theme.Good);
                overlayDirty = true;
            }
            catch (Exception e) { SetStatus("Couldn't save: " + e.Message, Theme.Bad); }
        }

        static void CopyContent(Preset from, Preset to)
        {
            to.Id = from.Id; to.Type = from.Type; to.Details = from.Details; to.State = from.State;
            to.Large = from.Large; to.LargeText = from.LargeText; to.Small = from.Small; to.SmallText = from.SmallText;
            to.Timer = from.Timer; to.B1 = from.B1; to.U1 = from.U1; to.B2 = from.B2; to.U2 = from.U2;
        }

        void UsePreset(Preset p)
        {
            if (p == null) return;
            active = p;
            cfg.Active = p.Name; Store.SaveSettings(cfg);
            LoadIntoEditor(p.Clone());
            Toast("Using " + p.Name, Theme.Good);
            if (IsLive || rpc.Info.Status == "waiting" || rpc.Info.Status == "connecting") ApplyPresence(true);
            overlayDirty = true;
        }

        void NewPreset()
        {
            Preset p = draft.Clone();
            p.Name = Store.UniqueName(presets, "New config", null); p.File = null; p.Created = 0;
            try { Store.Save(p); } catch (Exception e) { Toast("Couldn't save: " + e.Message, Theme.Bad); return; }
            presets.Add(p);
            active = p; cfg.Active = p.Name; Store.SaveSettings(cfg);
            importMode = false;
            Select(p);
            SetFocus(tfName); tfName.SelectAll();
            Toast("Saved your current presence as a new config. Name it!", Theme.Good);
            ScrollToSel();
        }

        void DuplicatePreset(Preset p)
        {
            if (p == null) return;
            Preset c = p.Clone(); c.Name = Store.UniqueName(presets, p.Name + " copy", null); c.File = null; c.Created = 0;
            try { Store.Save(c); } catch (Exception e) { Toast("Couldn't save: " + e.Message, Theme.Bad); return; }
            presets.Add(c); Select(c); ScrollToSel();
            Toast("Duplicated " + p.Name, Theme.Good);
        }

        void DeletePreset(Preset p)
        {
            if (p == null) return;
            if (now - armedDeleteAt > 3) { armedDeleteAt = clock.Elapsed.TotalSeconds; overlayDirty = true; return; }
            armedDeleteAt = -10;
            try { Store.Delete(p); } catch (Exception e) { Toast("Couldn't delete: " + e.Message, Theme.Bad); return; }
            int i = presets.IndexOf(p);
            presets.Remove(p);
            anim.Forget("row:" + p.GetHashCode()); anim.Forget("rowa:" + p.GetHashCode());
            if (active == p) { active = null; cfg.Active = ""; Store.SaveSettings(cfg); }
            Select(presets.Count > 0 ? presets[Math.Max(0, Math.Min(i, presets.Count - 1))] : null);
            Toast("Deleted " + p.Name, Theme.Idle);
        }

        void OverwritePreset(Preset p)
        {
            if (p == null) return;
            if (p != active && now - armedOverwriteAt > 3) { armedOverwriteAt = clock.Elapsed.TotalSeconds; overlayDirty = true; return; }
            armedOverwriteAt = -10;
            string name = p.Name, file = p.File; long created = p.Created;
            CopyContent(draft, p); p.Name = name; p.File = file; p.Created = created;
            try { Store.Save(p); } catch (Exception e) { Toast("Couldn't save: " + e.Message, Theme.Bad); return; }
            Toast("Saved your current presence into " + p.Name, Theme.Good);
        }

        void CommitRename()
        {
            if (sel == null) return;
            string n = tfName.Text.Trim();
            if (n == "" || n == sel.Name) { tfName.Text = sel.Name; return; }
            n = Store.UniqueName(presets, n, sel);
            string old = sel.Name;
            sel.Name = n;
            try { Store.Save(sel); } catch (Exception e) { sel.Name = old; Toast("Couldn't rename: " + e.Message, Theme.Bad); }
            if (sel == active) { cfg.Active = sel.Name; Store.SaveSettings(cfg); }
            tfName.Text = sel.Name;
            Toast("Renamed to " + sel.Name, Theme.Good);
        }

        void ScrollToSel()
        {
            int i = presets.IndexOf(sel);
            if (i < 0) return;
            float y = i * 62, view = listRect.Height > 0 ? listRect.Height : 360;
            if (y < scrollTarget) scrollTarget = y;
            if (y + 56 > scrollTarget + view) scrollTarget = y + 56 - view;
        }

        void CopyShareCode(Preset p)
        {
            if (p == null) return;
            try { Clipboard.SetText(Store.ShareCode(p)); Toast("share code copied. ur app id isnt in it", Theme.Good); }
            catch (Exception e) { Toast("Couldn't copy: " + e.Message, Theme.Bad); }
        }

        void ExportPreset(Preset p)
        {
            if (p == null) return;
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = "Export config";
                d.Filter = "Lanx RPC config (*.lanx.json)|*.lanx.json|JSON (*.json)|*.json";
                d.FileName = System.Text.RegularExpressions.Regex.Replace(p.Name, "[\\\\/:*?\"<>|]", "") + ".lanx.json";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Dictionary<string, object> dict = Store.ShareDict(p);
                    File.WriteAllText(d.FileName, Json.Pretty(dict), new UTF8Encoding(false));
                    Toast("exported " + Path.GetFileName(d.FileName) + " (ur app id isnt in it)", Theme.Good);
                }
                catch (Exception e) { Toast("Couldn't export: " + e.Message, Theme.Bad); }
            }
        }

        void ImportFromField()
        {
            string t = tfImport.Text.Trim();
            if (t == "") { importError = "Paste a share code or a link first."; Shake("field:import"); overlayDirty = true; return; }
            if (t.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) { importError = "Links must start with https://"; overlayDirty = true; return; }
            if (t.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                if (!Guard.IsWebUrl(t, true)) { importError = "that link doesnt look right."; overlayDirty = true; return; }
                importBusy = true; importError = null; overlayDirty = true;
                string gist = Store.GistId(t);
                string url = gist != null ? "https://api.github.com/gists/" + gist : Store.RawGitHubUrl(t);
                web.GetText(url, (text, err) =>
                {
                    importBusy = false; overlayDirty = true;
                    if (text == null) { importError = "Couldn't download that link. " + err; return; }
                    if (gist != null)
                    {
                        try
                        {
                            IDictionary<string, object> files = Json.Obj(Json.Read(text), "files");
                            string found = null;
                            if (files != null) foreach (object f in files.Values) { string c = Json.Str(f as IDictionary<string, object>, "content"); if (c.TrimStart().StartsWith("{") || c.TrimStart().StartsWith("LANX:")) { found = c; break; } }
                            if (found == null) { importError = "That gist has no Lanx config in it."; return; }
                            text = found;
                        }
                        catch { importError = "Couldn't read that gist."; return; }
                    }
                    FinishImport(text);
                });
                return;
            }
            FinishImport(t);
        }

        void ImportFromFile()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Import config";
                d.Filter = "Lanx RPC config (*.json)|*.json|All files|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (new FileInfo(d.FileName).Length > 512 * 1024) { importError = "That file is too big to be a config."; return; }
                    FinishImport(File.ReadAllText(d.FileName));
                }
                catch (Exception e) { importError = e.Message; overlayDirty = true; }
            }
        }

        void FinishImport(string text)
        {
            Preset p;
            try { p = Store.Parse(text); }
            catch (Exception e) { importError = e.Message; Shake("field:import"); overlayDirty = true; return; }
            p.Name = Store.UniqueName(presets, p.Name, null);
            if (p.Id == "") p.Id = draft.Id != "" ? draft.Id : active != null ? active.Id : "";
            try { Store.Save(p); } catch (Exception e) { importError = "Couldn't save: " + e.Message; overlayDirty = true; return; }
            presets.Add(p);
            importMode = false; tfImport.Text = ""; importError = null;
            SetFocus(null);
            Select(p); ScrollToSel();
            Toast("Imported " + p.Name + ". Press Use to put it on your profile.", Theme.Good);
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static string ExePath { get { return Application.ExecutablePath; } }

        bool StartupOn
        {
            get
            {
                try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Lanx RPC") != null; }
                catch { return false; }
            }
        }

        void ToggleStartup()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (k.GetValue("Lanx RPC") != null) { k.DeleteValue("Lanx RPC"); Toast("Lanx won't start with Windows", Theme.Idle); }
                    else { k.SetValue("Lanx RPC", "\"" + ExePath + "\" -Minimized"); Toast("Lanx will start quietly with Windows", Theme.Good); }
                }
            }
            catch (Exception e) { Toast("Couldn't change startup: " + e.Message, Theme.Bad); }
            overlayDirty = true;
        }

        void MigrateStartup()
        {
            try
            {
                string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Lanx RPC.lnk");
                if (!File.Exists(lnk) || snapshot) return;
                File.Delete(lnk);
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue("Lanx RPC", "\"" + ExePath + "\" -Minimized");
            }
            catch { }
        }

        static string StartMenuLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Lanx RPC.lnk"); } }
        static string DesktopLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Lanx RPC.lnk"); } }

        void ToggleShortcut(string lnk, string where)
        {
            try
            {
                if (File.Exists(lnk)) { File.Delete(lnk); Toast("Removed from " + where, Theme.Idle); }
                else { MakeShortcut(lnk); Toast("Added to " + where, Theme.Good); }
            }
            catch (Exception e) { Toast("Couldn't change the shortcut: " + e.Message, Theme.Bad); }
            overlayDirty = true;
        }

        static void MakeShortcut(string lnk)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            try
            {
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                Type st = sc.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { ExePath });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(ExePath) });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { ExePath + ",0" });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "Lanx RPC - custom Discord Rich Presence" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                Marshal.FinalReleaseComObject(sc);
            }
            finally { Marshal.FinalReleaseComObject(sh); }
        }

        void SetClient(int i)
        {
            cfg.Client = Rpc.ClientKeys[i]; Store.SaveSettings(cfg);
            rpc.SetClient(cfg.Client);
            overlayDirty = true;
        }

        static void OpenUrl(string url)
        {
            Guard.OpenWeb(url);
        }

        Bitmap PreviewImage()
        {
            Preset p = PreviewDraft();
            float phh = ProfileHeight(p);
            int EW = 720, EH = (int)Math.Max(520, phh + 120), k = 2;
            Bitmap bmp = new Bitmap(EW * k, EH * k, PixelFormat.Format32bppPArgb);
            using (Bitmap sm = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                BitmapData bd = sm.LockBits(new Rectangle(0, 0, pw, ph), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                smoke.CopyTo(bd.Scan0); sm.UnlockBits(bd);
                G.Setup(g);
                g.ScaleTransform(k, k);
                g.Clear(smoke.Base);
                g.DrawImage(sm, new RectangleF(-178, -10, W, H));
                Graphics keep = G.g; float ka = G.Alpha, kx = G.Ox, ky = G.Oy; bool kr = noRegions; string kh = hoverId;
                G.g = g; G.Alpha = 1; G.Ox = 0; G.Oy = 0; noRegions = true; hoverId = null;
                DrawProfile((EW - 340) / 2f, (EH - phh) / 2f - 8, p, false, "x");
                DrawMark(20, EH - 32, 26, Theme.A(150, Color.White));
                G.Text("Lanx RPC", Fonts.Semi, Theme.A(150, Color.White), 54, EH - 36, 200, 24, Align.L);
                G.g = keep; G.Alpha = ka; G.Ox = kx; G.Oy = ky; noRegions = kr; hoverId = kh;
            }
            return bmp;
        }

        void ExportPreview(bool clipboardOnly)
        {
            using (Bitmap bmp = PreviewImage())
            {
                try
                {
                    Clipboard.SetImage(bmp);
                    if (clipboardOnly) { Toast("Preview copied to the clipboard", Theme.Good); return; }
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Lanx RPC");
                    Directory.CreateDirectory(dir);
                    string file = Path.Combine(dir, "lanx-preview-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png");
                    bmp.Save(file, ImageFormat.Png);
                    Toast("Saved to Pictures\\Lanx RPC (also copied)", Theme.Good);
                    Process.Start("explorer.exe", "/select,\"" + file + "\"");
                }
                catch (Exception e) { Toast("Couldn't save the screenshot: " + e.Message, Theme.Bad); }
            }
        }

        void BuildTray()
        {
            tray = new NotifyIcon();
            tray.Icon = icoIdle; tray.Text = "Lanx RPC - off"; tray.Visible = true;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new DarkMenuRenderer();
            menu.ShowImageMargin = false;
            menu.Opening += (s, e) =>
            {
                menu.Items.Clear();
                menu.Items.Add("Open Lanx RPC", null, (a, b) => ShowFromTray()).Font = new Font(menu.Font, FontStyle.Bold);
                menu.Items.Add(new ToolStripSeparator());
                if (presets.Count > 0)
                {
                    ToolStripMenuItem cm = new ToolStripMenuItem("Configs");
                    ToolStripDropDownMenu dd = (ToolStripDropDownMenu)cm.DropDown; dd.ShowImageMargin = false; dd.ShowCheckMargin = true; dd.Renderer = menu.Renderer;
                    foreach (Preset p in presets)
                    {
                        Preset pp = p;
                        ToolStripMenuItem it = new ToolStripMenuItem(p.Name, null, (a, b) => UsePreset(pp));
                        it.Checked = p == active;
                        cm.DropDownItems.Add(it);
                    }
                    menu.Items.Add(cm);
                }
                if (IsLive || rpc.Info.Status == "waiting" || rpc.Info.Status == "connecting") menu.Items.Add("Turn presence off", null, (a, b) => ClearPresence());
                else menu.Items.Add("Turn presence on", null, (a, b) => ApplyPresence());
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Exit (turns presence off)", null, (a, b) => ExitApp());
                e.Cancel = false;
            };
            menu.Items.Add("Open Lanx RPC");
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (s, e) => ShowFromTray();
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };
        }

        public void RunSnapshot(string path)
        {
            CreateHandle();
            started = true;
            rpc.Start();
            DateTime until = DateTime.Now.AddSeconds(9);
            while (DateTime.Now < until) { page = "presence"; DrawOverlay(); Application.DoEvents(); Thread.Sleep(100); }
            smoke.RenderAt(14);
            StringBuilder bench = new StringBuilder();
            Stopwatch sw = Stopwatch.StartNew();
            foreach (string p in Pages)
            {
                page = p; prevPage = null; pageSwitch = -10;
                if (p == "configs" && sel == null) Select(active ?? (presets.Count > 0 ? presets[0] : null));
                for (int i = 0; i < 3; i++) { DrawOverlay(); anim.SettleAll(); }
                sw.Restart(); int n = 60;
                for (int i = 0; i < n; i++) DrawOverlay();
                double ui = sw.Elapsed.TotalMilliseconds / n;
                sw.Restart();
                for (int i = 0; i < n; i++) Compose(0.004f);
                double comp = sw.Elapsed.TotalMilliseconds / n;
                bench.AppendLine(p + ": UI redraw " + ui.ToString("0.00") + " ms, frame compose " + comp.ToString("0.00") + " ms");
                surf.G.Flush(FlushIntention.Sync);
                surf.Bmp.Save(path + "-" + p + ".png", ImageFormat.Png);
            }
            G.g = og; building = new List<Region>(); page = "presence";
            Action<string, Action> part = (name, a) => { sw.Restart(); for (int i = 0; i < 60; i++) a(); bench.AppendLine("  " + name + ": " + (sw.Elapsed.TotalMilliseconds / 60).ToString("0.00") + " ms"); };
            part("clear", () => { og.ResetTransform(); og.Clear(Color.Transparent); og.ScaleTransform(scale, scale); });
            part("title bar", () => DrawTitleBar());
            part("profile", () => DrawProfile(CX3, Top + 24, PreviewDraft(), true, "pv"));
            part("6 panels", () => { for (int i = 0; i < 6; i++) Panel(new RectangleF(16, 68, 340, 152), "Application", "note"); });
            part("11 fields", () => { foreach (TextField f in presenceFields) Field(f, 100, 100, 196); });
            part("2 buttons", () => { Button(new RectangleF(10, 10, 176, 38), "Update presence", "primary", "b1", null); Button(new RectangleF(10, 10, 104, 38), "Clear", "secondary", "b2", null); });
            part("20 texts", () => { for (int i = 0; i < 20; i++) G.Text("Application ID", Fonts.Ui, Theme.Muted, 10, 10, 110, 34, Align.L); });
            part("20 round fills", () => { for (int i = 0; i < 20; i++) G.Fill(10, 10, 196, 34, 6, Theme.Input); });
            building = null;
            sw.Restart();
            for (int i = 0; i < 20; i++) smoke.RenderAt(14 + i * 0.016);
            bench.AppendLine("smoke frame (background threads): " + (sw.Elapsed.TotalMilliseconds / 20).ToString("0.00") + " ms");
            bench.AppendLine("scale " + scale + ", " + pw + "x" + ph);
            using (Bitmap b = PreviewImage()) b.Save(path + "-export.png", ImageFormat.Png);
            page = "configs"; importMode = true; for (int i = 0; i < 3; i++) { DrawOverlay(); anim.SettleAll(); }
            DrawOverlay(); Compose(0.004f); surf.G.Flush(FlushIntention.Sync); surf.Bmp.Save(path + "-import.png", ImageFormat.Png);
            page = "settings"; importMode = false; OpenLegal("privacy"); pageSwitch = -10; for (int i = 0; i < 3; i++) { DrawOverlay(); anim.SettleAll(); }
            DrawOverlay(); Compose(0.004f); surf.G.Flush(FlushIntention.Sync); surf.Bmp.Save(path + "-legal.png", ImageFormat.Png);
            File.WriteAllText(path + "-bench.txt", bench.ToString());
            rpc.Shutdown();
        }
    }

    sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColors()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? Color.FromArgb(240, 240, 244) : Color.FromArgb(120, 120, 126); base.OnRenderItemText(e); }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Color.FromArgb(200, 200, 206); base.OnRenderArrow(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Theme.Good)) e.Graphics.FillEllipse(b, r.X + r.Width / 2 - 4, r.Y + r.Height / 2 - 4, 8, 8);
        }
    }

    sealed class DarkColors : ProfessionalColorTable
    {
        static readonly Color bg = Color.FromArgb(24, 24, 27), sel = Color.FromArgb(46, 47, 52), line = Color.FromArgb(52, 53, 58);
        public override Color ToolStripDropDownBackground { get { return bg; } }
        public override Color MenuBorder { get { return line; } }
        public override Color MenuItemBorder { get { return sel; } }
        public override Color MenuItemSelected { get { return sel; } }
        public override Color MenuItemSelectedGradientBegin { get { return sel; } }
        public override Color MenuItemSelectedGradientEnd { get { return sel; } }
        public override Color MenuItemPressedGradientBegin { get { return sel; } }
        public override Color MenuItemPressedGradientEnd { get { return sel; } }
        public override Color ImageMarginGradientBegin { get { return bg; } }
        public override Color ImageMarginGradientMiddle { get { return bg; } }
        public override Color ImageMarginGradientEnd { get { return bg; } }
        public override Color SeparatorDark { get { return line; } }
        public override Color SeparatorLight { get { return bg; } }
        public override Color CheckBackground { get { return bg; } }
        public override Color CheckSelectedBackground { get { return sel; } }
        public override Color CheckPressedBackground { get { return sel; } }
    }
}
