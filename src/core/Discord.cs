using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Lanx
{
    sealed class DiscordUser
    {
        public string Id = "", Username = "", GlobalName = "", Avatar = "";
        public string Display { get { return GlobalName != "" ? GlobalName : Username; } }
        public string AvatarUrl
        {
            get
            {
                if (Avatar != "") return "https://cdn.discordapp.com/avatars/" + Id + "/" + Avatar + ".png?size=128";
                ulong n; ulong.TryParse(Id, out n);
                return "https://cdn.discordapp.com/embed/avatars/" + ((n >> 22) % 6) + ".png";
            }
        }
    }

    sealed class RpcInfo
    {
        public string Status = "off";
        public string Message = "";
        public DiscordUser User;
        public string Client = "";
        public string[] Running = new string[0];
        public string[] Installed = new string[0];
        public int Pipes;
        public RpcInfo Copy() { return (RpcInfo)MemberwiseClone(); }
    }

    sealed class Rpc
    {
        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        static extern bool PeekNamedPipe(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, IntPtr buf, uint size, IntPtr read, out uint avail, IntPtr left);

        public static readonly string[] ClientKeys = { "auto", "stable", "ptb", "canary" };
        public static readonly string[] ClientLabels = { "Auto", "Stable", "PTB", "Canary" };
        static readonly string[][] Apps = {
            new[] { "stable", "Discord", "Discord", "Discord.exe" },
            new[] { "ptb", "DiscordPTB", "Discord PTB", "DiscordPTB.exe" },
            new[] { "canary", "DiscordCanary", "Discord Canary", "DiscordCanary.exe" },
            new[] { "dev", "DiscordDevelopment", "Discord Development", "DiscordDevelopment.exe" },
        };

        public Action Changed;
        public volatile RpcInfo Info = new RpcInfo();

        readonly object lk = new object();
        string wantId = "", activityJson = "null", identifyId = "", pref = "auto";
        bool wantLive;
        int version;
        volatile bool alive = true;
        readonly AutoResetEvent wake = new AutoResetEvent(false);

        NamedPipeClientStream pipe;
        string connId, connPref;
        DiscordUser user;
        string client = "";

        public void Start()
        {
            Thread t = new Thread(Loop);
            t.IsBackground = true; t.Name = "Lanx Discord";
            t.Start();
        }

        public void SetPresence(string appId, string activity) { lock (lk) { wantId = appId; activityJson = activity; wantLive = true; version++; } wake.Set(); }
        public void Clear() { lock (lk) { wantLive = false; version++; } wake.Set(); }
        public void Identify(string appId) { lock (lk) { if (identifyId != appId) { identifyId = appId; } } wake.Set(); }
        public void SetClient(string p) { lock (lk) { pref = p; version++; } wake.Set(); }
        public void Poke() { wake.Set(); }

        public void Shutdown()
        {
            alive = false;
            try { if (pipe != null && pipe.IsConnected) SendActivity("null"); } catch { }
            Disconnect();
        }

        void Loop()
        {
            int sent = -1, tried = -1;
            DateTime lastSend = DateTime.MinValue, lastDetect = DateTime.MinValue, nextTry = DateTime.MinValue, nextIdent = DateTime.MinValue;
            while (alive)
            {
                DateTime now = DateTime.UtcNow;
                if ((now - lastDetect).TotalSeconds >= 2) { Detect(); lastDetect = now; }
                string id, json, ident, cp; bool live; int ver;
                lock (lk) { id = wantId; json = activityJson; live = wantLive; ver = version; ident = identifyId; cp = pref; }
                try
                {
                    Drain();
                    if (live)
                    {
                        bool needConnect = pipe == null || !pipe.IsConnected || connId != id || connPref != cp;
                        if (needConnect)
                        {
                            if (tried == ver && now < nextTry) goto Wait;
                            if (tried != ver) Publish("connecting", "Connecting to Discord...");
                            tried = ver;
                            Connect(id, cp);
                            sent = -1;
                        }
                        if (sent != ver || (now - lastSend).TotalSeconds >= 15)
                        {
                            try { SendActivity(json); Publish("live", ""); }
                            catch (RpcError e) { Publish("error", e.Message); }
                            sent = ver; lastSend = now;
                        }
                    }
                    else
                    {
                        if (sent != ver)
                        {
                            if (pipe != null && pipe.IsConnected) { try { SendActivity("null"); } catch (RpcError) { } }
                            sent = ver; Publish("off", "");
                        }
                        bool idOk = ident.Length >= 15;
                        if (idOk && (user == null || connId != ident) && Info.Pipes > 0 && now >= nextIdent && (pipe == null || connId != ident))
                        {
                            nextIdent = now.AddSeconds(15);
                            Connect(ident, cp);
                            Publish("off", "");
                        }
                    }
                }
                catch (Exception e)
                {
                    Disconnect();
                    nextTry = now.AddSeconds(3);
                    if (live) Publish("waiting", e.Message);
                }
            Wait:
                wake.WaitOne(live ? 1000 : 700);
            }
        }

        void Publish(string status, string msg)
        {
            RpcInfo i = Info.Copy();
            i.Status = status; i.Message = msg; i.User = user; i.Client = pipe != null ? client : "";
            Info = i;
            Action a = Changed; if (a != null) a();
        }

        void Detect()
        {
            List<string> running = new List<string>(), installed = new List<string>();
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (string[] app in Apps)
            {
                try { Process[] ps = Process.GetProcessesByName(app[1]); if (ps.Length > 0) running.Add(app[2]); foreach (Process p in ps) p.Dispose(); } catch { }
                if (File.Exists(Path.Combine(local, app[1], "Update.exe"))) installed.Add(app[2]);
            }
            int pipes = 0;
            try { foreach (string f in Directory.GetFiles(@"\\.\pipe\")) if (f.IndexOf("discord-ipc-", StringComparison.OrdinalIgnoreCase) >= 0) pipes++; }
            catch { for (int i = 0; i < 10; i++) if (File.Exists(@"\\.\pipe\discord-ipc-" + i)) pipes++; }
            RpcInfo cur = Info;
            bool changed = pipes != cur.Pipes || string.Join("|", running) != string.Join("|", cur.Running) || string.Join("|", installed) != string.Join("|", cur.Installed);
            if (pipes == 0 && user != null && pipe == null) { user = null; changed = true; }
            if (!changed) return;
            RpcInfo n = cur.Copy();
            n.Running = running.ToArray(); n.Installed = installed.ToArray(); n.Pipes = pipes; n.User = user;
            Info = n;
            Action a = Changed; if (a != null) a();
        }

        public static bool Launch(string name)
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (string[] app in Apps)
            {
                if (name != null && app[2] != name) continue;
                string upd = Path.Combine(local, app[1], "Update.exe");
                if (!File.Exists(upd)) continue;
                try { Process.Start(upd, "--processStart " + app[3]); return true; } catch { }
            }
            return false;
        }

        void Disconnect()
        {
            if (pipe != null) { try { pipe.Dispose(); } catch { } }
            pipe = null; connId = null; connPref = null;
        }

        void Connect(string appId, string cp)
        {
            Disconnect();
            if (appId.Length < 15) throw new Exception("Add your Application ID first.");
            string lastErr = null;
            for (int i = 0; i < 10; i++)
            {
                NamedPipeClientStream p = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous);
                try { p.Connect(120); } catch { p.Dispose(); continue; }
                pipe = p;
                try
                {
                    Write(0, "{\"v\":1,\"client_id\":\"" + appId + "\"}");
                    Frame f = Read(5000);
                    IDictionary<string, object> d = f.Data;
                    if (f.Op != 1 || Json.Str(d, "evt") != "READY")
                    {
                        string why = Json.Str(d, "message");
                        throw new Exception(why == "" ? "Discord refused the connection." : "Discord said: " + why);
                    }
                    IDictionary<string, object> data = Json.Obj(d, "data");
                    IDictionary<string, object> u = Json.Obj(data, "user");
                    string endpoint = Json.Str(Json.Obj(data, "config"), "api_endpoint");
                    string c = endpoint.Contains("canary") ? "canary" : endpoint.Contains("ptb") ? "ptb" : "stable";
                    if (cp != "auto" && cp != c) { Disconnect(); lastErr = "Discord " + Rpc.ClientLabels[Array.IndexOf(ClientKeys, cp)] + " isn't running."; continue; }
                    client = c == "canary" ? "Discord Canary" : c == "ptb" ? "Discord PTB" : "Discord";
                    if (u != null)
                    {
                        DiscordUser du = new DiscordUser();
                        du.Id = Json.Str(u, "id"); du.Username = Json.Str(u, "username"); du.GlobalName = Json.Str(u, "global_name"); du.Avatar = Json.Str(u, "avatar");
                        user = du;
                    }
                    connId = appId; connPref = cp;
                    return;
                }
                catch (Exception e) { Disconnect(); lastErr = e.Message; if (e.Message.StartsWith("Discord said")) break; }
            }
            throw new Exception(lastErr ?? "Discord isn't open.");
        }

        sealed class Frame { public int Op; public IDictionary<string, object> Data; }
        sealed class RpcError : Exception { public RpcError(string m) : base(m) { } }

        void Write(int op, string json)
        {
            byte[] payload = Encoding.UTF8.GetBytes(json);
            byte[] buf = new byte[8 + payload.Length];
            BitConverter.GetBytes(op).CopyTo(buf, 0);
            BitConverter.GetBytes(payload.Length).CopyTo(buf, 4);
            payload.CopyTo(buf, 8);
            pipe.Write(buf, 0, buf.Length);
            pipe.Flush();
        }

        byte[] ReadExact(int n, int timeout)
        {
            byte[] buf = new byte[n]; int got = 0;
            while (got < n)
            {
                Task<int> t = pipe.ReadAsync(buf, got, n - got);
                if (!t.Wait(timeout)) throw new Exception("Discord didn't respond.");
                if (t.Result <= 0) throw new Exception("Discord closed the connection.");
                got += t.Result;
            }
            return buf;
        }

        Frame Read(int timeout)
        {
            byte[] h = ReadExact(8, timeout);
            Frame f = new Frame();
            f.Op = BitConverter.ToInt32(h, 0);
            int len = BitConverter.ToInt32(h, 4);
            if (len < 0 || len > 1 << 20) throw new Exception("Discord sent something unexpected.");
            if (len > 0) { try { f.Data = Json.Read(Encoding.UTF8.GetString(ReadExact(len, timeout))); } catch (InvalidOperationException) { } catch (ArgumentException) { } }
            if (f.Op == 3) { Write(4, f.Data != null ? Json.Write(f.Data) : "{}"); }
            if (f.Op == 2) { string m = Json.Str(f.Data, "message"); Disconnect(); throw new Exception(m == "" ? "Discord closed the connection." : "Discord said: " + m); }
            return f;
        }

        void Drain()
        {
            if (pipe == null) return;
            if (!pipe.IsConnected) { Disconnect(); throw new Exception("Discord closed the connection."); }
            uint avail;
            while (pipe != null && PeekNamedPipe(pipe.SafePipeHandle, IntPtr.Zero, 0, IntPtr.Zero, out avail, IntPtr.Zero) && avail >= 8) Read(2000);
        }

        void SendActivity(string activity)
        {
            string nonce = Guid.NewGuid().ToString();
            Write(1, "{\"cmd\":\"SET_ACTIVITY\",\"args\":{\"pid\":" + Process.GetCurrentProcess().Id + ",\"activity\":" + activity + "},\"nonce\":\"" + nonce + "\"}");
            for (int n = 0; n < 12; n++)
            {
                Frame f = Read(5000);
                if (f.Op == 3 || f.Data == null) continue;
                if (Json.Str(f.Data, "nonce") != nonce) continue;
                if (Json.Str(f.Data, "evt") == "ERROR") throw new RpcError("Discord said: " + Json.Str(Json.Obj(f.Data, "data"), "message"));
                return;
            }
        }
    }
}
