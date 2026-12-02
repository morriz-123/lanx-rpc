using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Lanx RPC")]
[assembly: AssemblyProduct("Lanx RPC")]
[assembly: AssemblyDescription("Lanx RPC - custom Discord Rich Presence")]
[assembly: AssemblyVersion("1.3.1.0")]
[assembly: AssemblyFileVersion("1.3.1.0")]

namespace Lanx
{
    static class Program
    {
        public const string Version = "v1.3.1";
        static Mutex mutex;

        [STAThread]
        static int Main(string[] args)
        {
            bool minimized = false; string snapshot = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].Equals("-Minimized", StringComparison.OrdinalIgnoreCase)) minimized = true;
                else if (args[i].Equals("-Snapshot", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) snapshot = args[++i];
            }

            try { Native.SetDefaultDllDirectories(0x00000800); Native.SetDllDirectory(""); } catch { }
            Native.SetProcessDPIAware();
            Native.timeBeginPeriod(1);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            EventWaitHandle showSignal = null;
            if (snapshot == null)
            {
                bool created;
                mutex = new Mutex(true, @"Local\LanxRPC_SingleInstance", out created);
                showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\LanxRPC_Show");
                if (!created) { if (!minimized) showSignal.Set(); return 0; }
            }

            Application.ThreadException += (s, e) => Log(e.Exception.ToString());
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log(e.ExceptionObject.ToString());

            try
            {
                Fonts.Load();
                MainForm form = new MainForm(snapshot != null);
                if (snapshot != null) { form.RunSnapshot(snapshot); return 0; }
                Thread waiter = new Thread(() =>
                {
                    while (true) { showSignal.WaitOne(); try { form.BeginInvoke(new Action(form.ShowFromTray)); } catch { return; } }
                });
                waiter.IsBackground = true; waiter.Start();
                form.Start(!minimized);
                Application.Run(new ApplicationContext());
            }
            catch (Exception ex)
            {
                Log(ex.ToString());
                MessageBox.Show("Lanx RPC couldn't start:\n\n" + ex.Message, "Lanx RPC", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            return 0;
        }

        public static void Log(string text)
        {
            try
            {
                Directory.CreateDirectory(Store.Dir);
                File.WriteAllText(Path.Combine(Store.Dir, "last-error.txt"), DateTime.Now + Environment.NewLine + text);
            }
            catch { }
        }
    }
}
