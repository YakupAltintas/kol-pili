// Kol Pili - Oyun kollarının pil durumunu sistem tepsisinde gösterir.
// Desteklenenler: DualShock 4, DualSense, DualSense Edge (USB + Bluetooth), Xbox kolları (XInput).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: System.Reflection.AssemblyTitle("Kol Pili")]
[assembly: System.Reflection.AssemblyProduct("Kol Pili")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

namespace KolPili
{
    enum ChargeState { Unknown, Discharging, Charging, Full, Wired }

    class ControllerInfo
    {
        public string Id;
        public string Name;
        public string Connection;
        public int Percent = -1;        // -1 = bilinmiyor
        public bool Approximate;        // Xbox: yalnızca seviye bilgisi var
        public string LevelText;        // Xbox için "Düşük/Orta/Dolu"
        public ChargeState State;
        public bool Hidden;             // HidHide tarafından gizlendi

        public bool HasBattery { get { return Percent >= 0 && State != ChargeState.Wired; } }

        public string ValueText
        {
            get
            {
                if (State == ChargeState.Wired) return "USB";
                if (Percent < 0) return "?";
                if (Approximate) return LevelText;
                return Percent + "%";
            }
        }

        public string StateText
        {
            get
            {
                if (Hidden) return "HidHide gizliyor";
                switch (State)
                {
                    case ChargeState.Charging: return "Şarj oluyor";
                    case ChargeState.Full: return "Tam dolu";
                    case ChargeState.Discharging: return "Pille çalışıyor";
                    case ChargeState.Wired: return "Kablolu (pil yok)";
                    default: return "Pil bilgisi alınamadı";
                }
            }
        }
    }

    // ------------------------------------------------------------------ Native
    static class Native
    {
        public const int DIGCF_PRESENT = 0x2, DIGCF_DEVICEINTERFACE = 0x10;
        public const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3, FILE_FLAG_OVERLAPPED = 0x40000000;

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDD_ATTRIBUTES { public int Size; public ushort VendorID; public ushort ProductID; public ushort VersionNumber; }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
                NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices,
                NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct XINPUT_BATTERY_INFORMATION { public byte BatteryType; public byte BatteryLevel; }

        [DllImport("hid.dll")] public static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr pd);
        [DllImport("hid.dll")] public static extern bool HidD_FreePreparsedData(IntPtr pd);
        [DllImport("hid.dll")] public static extern int HidP_GetCaps(IntPtr pd, out HIDP_CAPS caps);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetFeature(SafeFileHandle h, byte[] buf, int len);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr enumerator, IntPtr hwnd, int flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr devInfo, ref Guid g, int idx, ref SP_DEVICE_INTERFACE_DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int size, out int required, IntPtr devInfo);
        [DllImport("setupapi.dll")] public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(SafeFileHandle h, IntPtr buf, int n, IntPtr read, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr ov, out int n, bool wait);
        [DllImport("kernel32.dll")] public static extern bool CancelIoEx(SafeFileHandle h, IntPtr ov);

        [DllImport("xinput1_4.dll")] public static extern int XInputGetState(int user, IntPtr state);
        [DllImport("xinput1_4.dll")] public static extern int XInputGetBatteryInformation(int user, byte devType, out XINPUT_BATTERY_INFORMATION info);

        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr RegisterDeviceNotification(IntPtr hRecipient, IntPtr filter, int flags);
        [DllImport("user32.dll")] public static extern bool UnregisterDeviceNotification(IntPtr h);
        [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
    }

    // ------------------------------------------------------------------ Pil okuma
    static class BatteryReader
    {
        public static List<ControllerInfo> ReadAll()
        {
            var list = new List<ControllerInfo>();
            try { list.AddRange(ReadSonyHid()); } catch { }
            try { list.AddRange(ReadXInput()); } catch { }

            // Aynı isimde birden fazla kol varsa numaralandır
            var counts = new Dictionary<string, int>();
            foreach (var c in list) { int n; counts.TryGetValue(c.Name, out n); counts[c.Name] = n + 1; }
            var seen = new Dictionary<string, int>();
            foreach (var c in list)
            {
                if (counts[c.Name] > 1) { int n; seen.TryGetValue(c.Name, out n); seen[c.Name] = ++n; c.Name = c.Name + " #" + n; }
            }
            return list;
        }

        static IEnumerable<ControllerInfo> ReadSonyHid()
        {
            var res = new List<ControllerInfo>();
            Guid g; Native.HidD_GetHidGuid(out g);
            IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            if (set == new IntPtr(-1) || set == IntPtr.Zero) return res;
            try
            {
                for (int i = 0; i < 512; i++)
                {
                    var d = new Native.SP_DEVICE_INTERFACE_DATA();
                    d.cbSize = Marshal.SizeOf(d);
                    if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                    string path = GetPath(set, ref d);
                    if (path == null || path.ToLowerInvariant().IndexOf("054c") < 0) continue;
                    try
                    {
                        var info = ReadSony(path);
                        if (info != null) res.Add(info);
                    }
                    catch { }
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return res;
        }

        static string GetPath(IntPtr set, ref Native.SP_DEVICE_INTERFACE_DATA d)
        {
            int req;
            Native.SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
            if (req <= 0) return null;
            IntPtr buf = Marshal.AllocHGlobal(req);
            try
            {
                Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref d, buf, req, out req, IntPtr.Zero)) return null;
                return Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        static SafeFileHandle Open(string path)
        {
            uint share = Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE;
            var h = Native.CreateFile(path, Native.GENERIC_READ | Native.GENERIC_WRITE, share, IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (h.IsInvalid)
            {
                h.Dispose();
                h = Native.CreateFile(path, Native.GENERIC_READ, share, IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            }
            return h;
        }

        static ControllerInfo ReadSony(string path)
        {
            using (var h = Open(path))
            {
                if (h.IsInvalid)
                {
                    // Erişim reddedildi: büyük olasılıkla HidHide kolu gizliyor
                    if (Marshal.GetLastWin32Error() != 5) return null;
                    string lp = path.ToLowerInvariant();
                    string hn = null;
                    if (lp.Contains("pid_05c4") || lp.Contains("pid&05c4") || lp.Contains("pid_09cc") || lp.Contains("pid&09cc") || lp.Contains("pid_0ba0")) hn = "DualShock 4";
                    else if (lp.Contains("pid_0ce6") || lp.Contains("pid&0ce6")) hn = "DualSense";
                    else if (lp.Contains("pid_0df2") || lp.Contains("pid&0df2")) hn = "DualSense Edge";
                    if (hn == null || lp.Contains("&col")) return null;
                    var hi = new ControllerInfo();
                    hi.Id = path; hi.Name = hn; hi.Hidden = true;
                    hi.Connection = lp.Contains("00001124-0000-1000-8000-00805f9b34fb") ? "Bluetooth" : "USB";
                    return hi;
                }
                var a = new Native.HIDD_ATTRIBUTES(); a.Size = Marshal.SizeOf(a);
                if (!Native.HidD_GetAttributes(h, ref a) || a.VendorID != 0x054C) return null;

                bool ds4; string name;
                switch (a.ProductID)
                {
                    case 0x05C4: case 0x09CC: ds4 = true; name = "DualShock 4"; break;
                    case 0x0BA0: ds4 = true; name = "DualShock 4"; break;
                    case 0x0CE6: ds4 = false; name = "DualSense"; break;
                    case 0x0DF2: ds4 = false; name = "DualSense Edge"; break;
                    default: return null;
                }

                IntPtr pd; Native.HIDP_CAPS caps;
                if (!Native.HidD_GetPreparsedData(h, out pd)) return null;
                try { Native.HidP_GetCaps(pd, out caps); } finally { Native.HidD_FreePreparsedData(pd); }
                if (caps.UsagePage != 1 || (caps.Usage != 4 && caps.Usage != 5)) return null;

                bool bt = path.ToLowerInvariant().Contains("00001124-0000-1000-8000-00805f9b34fb") || caps.InputReportByteLength > 64;
                var info = new ControllerInfo();
                info.Id = path;
                info.Name = name;
                info.Connection = a.ProductID == 0x0BA0 ? "Kablosuz adaptör" : (bt ? "Bluetooth" : "USB");

                // Bluetooth'ta kol, bir özellik (feature) raporu okunana kadar pil bilgisi içermeyen kısa rapor gönderir.
                if (bt && caps.FeatureReportByteLength > 0)
                {
                    var f = new byte[caps.FeatureReportByteLength];
                    f[0] = (byte)(ds4 ? 0x02 : 0x05);
                    Native.HidD_GetFeature(h, f, f.Length);
                }

                byte wantId = (byte)(bt ? (ds4 ? 0x11 : 0x31) : 0x01);
                int idx = ds4 ? (bt ? 32 : 30) : (bt ? 54 : 53);
                byte[] rep = ReadReport(h, caps.InputReportByteLength, wantId, idx + 1);
                if (rep == null) return info; // bağlı ama okunamadı

                byte st = rep[idx];
                int level = st & 0x0F;
                if (ds4)
                {
                    bool cable = (st & 0x10) != 0;
                    if (cable)
                    {
                        if (level >= 11) { info.Percent = 100; info.State = ChargeState.Full; }
                        else { info.Percent = level >= 10 ? 100 : level * 10 + 5; info.State = ChargeState.Charging; }
                    }
                    else
                    {
                        info.Percent = level >= 10 ? 100 : level * 10 + 5;
                        info.State = ChargeState.Discharging;
                    }
                }
                else
                {
                    int status = (st & 0xF0) >> 4;
                    int pct = Math.Min(level * 10 + 5, 100);
                    switch (status)
                    {
                        case 0: info.Percent = pct; info.State = ChargeState.Discharging; break;
                        case 1: info.Percent = pct; info.State = ChargeState.Charging; break;
                        case 2: info.Percent = 100; info.State = ChargeState.Full; break;
                        default: info.Percent = -1; info.State = ChargeState.Unknown; break;
                    }
                }
                return info;
            }
        }

        static byte[] ReadReport(SafeFileHandle h, int len, byte wantId, int minLen)
        {
            if (len <= 0) return null;
            IntPtr buf = Marshal.AllocHGlobal(len);
            IntPtr ov = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
            var ev = new ManualResetEvent(false);
            try
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    ev.Reset();
                    var o = new NativeOverlapped();
                    o.EventHandle = ev.SafeWaitHandle.DangerousGetHandle();
                    Marshal.StructureToPtr(o, ov, false);
                    int n;
                    if (!Native.ReadFile(h, buf, len, IntPtr.Zero, ov))
                    {
                        if (Marshal.GetLastWin32Error() != 997) return null; // ERROR_IO_PENDING değilse
                        if (!ev.WaitOne(500))
                        {
                            Native.CancelIoEx(h, ov);
                            Native.GetOverlappedResult(h, ov, out n, true);
                            return null;
                        }
                    }
                    if (!Native.GetOverlappedResult(h, ov, out n, true)) return null;
                    if (n >= minLen)
                    {
                        var r = new byte[n];
                        Marshal.Copy(buf, r, 0, n);
                        if (r[0] == wantId) return r;
                    }
                }
                return null;
            }
            finally
            {
                ev.Close();
                Marshal.FreeHGlobal(ov);
                Marshal.FreeHGlobal(buf);
            }
        }

        static IEnumerable<ControllerInfo> ReadXInput()
        {
            var res = new List<ControllerInfo>();
            IntPtr state = Marshal.AllocHGlobal(16);
            try
            {
                for (int i = 0; i < 4; i++)
                {
                    if (Native.XInputGetState(i, state) != 0) continue;
                    Native.XINPUT_BATTERY_INFORMATION b;
                    var info = new ControllerInfo();
                    info.Id = "xinput" + i;
                    info.Name = "Xbox kolu (" + (i + 1) + ". oyuncu)";
                    info.Connection = "Xbox / XInput";
                    if (Native.XInputGetBatteryInformation(i, 0, out b) == 0)
                    {
                        if (b.BatteryType == 1) info.State = ChargeState.Wired;
                        else if (b.BatteryType == 2 || b.BatteryType == 3)
                        {
                            info.State = ChargeState.Discharging;
                            info.Approximate = true;
                            switch (b.BatteryLevel)
                            {
                                case 0: info.Percent = 5; info.LevelText = "Boş"; break;
                                case 1: info.Percent = 20; info.LevelText = "Düşük"; break;
                                case 2: info.Percent = 60; info.LevelText = "Orta"; break;
                                default: info.Percent = 100; info.LevelText = "Dolu"; break;
                            }
                        }
                    }
                    res.Add(info);
                }
            }
            finally { Marshal.FreeHGlobal(state); }
            return res;
        }
    }

    // ------------------------------------------------------------------ Yardımcılar
    static class Ui
    {
        public static Color LevelColor(ControllerInfo c)
        {
            if (!c.HasBattery) return Color.FromArgb(130, 130, 130);
            if (c.Percent > 50) return Color.FromArgb(76, 194, 108);
            if (c.Percent > 20) return Color.FromArgb(240, 176, 48);
            return Color.FromArgb(232, 72, 72);
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            if (d > r.Height) d = r.Height;
            if (d > r.Width) d = r.Width;
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Icon MakeTrayIcon(ControllerInfo c)
        {
            int s = Math.Max(16, SystemInformation.SmallIconSize.Width);
            using (var bmp = new Bitmap(s, s, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);

                    Color bg; string txt;
                    if (c == null) { bg = Color.FromArgb(110, 110, 110); txt = "-"; }
                    else if (c.State == ChargeState.Wired) { bg = Color.FromArgb(110, 110, 110); txt = "U"; }
                    else if (c.Percent < 0) { bg = Color.FromArgb(110, 110, 110); txt = "?"; }
                    else { bg = LevelColor(c); txt = c.Percent.ToString(); }

                    using (var path = Round(new RectangleF(0, 0, s - 0.5f, s - 0.5f), s * 0.22f))
                    using (var br = new SolidBrush(bg)) g.FillPath(br, path);

                    // Şarj oluyorsa alt kenarda beyaz şerit
                    if (c != null && (c.State == ChargeState.Charging))
                    {
                        using (var br = new SolidBrush(Color.FromArgb(230, 255, 255, 255)))
                            g.FillRectangle(br, s * 0.2f, s - s * 0.16f, s * 0.6f, Math.Max(1f, s * 0.08f));
                    }

                    float size = s * 0.78f;
                    var fmt = StringFormat.GenericTypographic;
                    Font f = null;
                    SizeF m = SizeF.Empty;
                    while (size > 4)
                    {
                        if (f != null) f.Dispose();
                        f = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel);
                        m = g.MeasureString(txt, f, 1000, fmt);
                        if (m.Width <= s - 1) break;
                        size -= 0.5f;
                    }
                    using (f)
                    using (var tb = new SolidBrush(Color.White))
                    {
                        float x = (s - m.Width) / 2f;
                        float y = (s - f.GetHeight(g)) / 2f - (c != null && c.State == ChargeState.Charging ? s * 0.05f : 0f);
                        g.DrawString(txt, f, tb, x, y, fmt);
                    }
                }
                IntPtr hi = bmp.GetHicon();
                try { using (var tmp = Icon.FromHandle(hi)) return (Icon)tmp.Clone(); }
                finally { Native.DestroyIcon(hi); }
            }
        }
    }

    static class Startup
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "KolPili";

        public static bool IsEnabled()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key))
                return k != null && k.GetValue(Name) != null;
        }

        public static void Set(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
            {
                if (on) k.SetValue(Name, "\"" + Application.ExecutablePath + "\" --tray");
                else k.DeleteValue(Name, false);
            }
        }
    }

    // ------------------------------------------------------------------ Ayarlar
    class Settings
    {
        const string Key = @"Software\KolPili";
        public int RefreshSeconds = 5;
        public int LowThreshold = 20;
        public bool Notifications = true;
        public bool CloseToTray = true;

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Key))
                {
                    if (k != null)
                    {
                        s.RefreshSeconds = Clamp(ToInt(k.GetValue("RefreshSeconds"), 5), 2, 60);
                        s.LowThreshold = Clamp(ToInt(k.GetValue("LowThreshold"), 20), 5, 50);
                        s.Notifications = ToInt(k.GetValue("Notifications"), 1) != 0;
                        s.CloseToTray = ToInt(k.GetValue("CloseToTray"), 1) != 0;
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Key))
                {
                    k.SetValue("RefreshSeconds", RefreshSeconds, RegistryValueKind.DWord);
                    k.SetValue("LowThreshold", LowThreshold, RegistryValueKind.DWord);
                    k.SetValue("Notifications", Notifications ? 1 : 0, RegistryValueKind.DWord);
                    k.SetValue("CloseToTray", CloseToTray ? 1 : 0, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        static int ToInt(object o, int d) { try { return o == null ? d : Convert.ToInt32(o); } catch { return d; } }
        static int Clamp(int v, int a, int b) { return v < a ? a : (v > b ? b : v); }
    }

    // ------------------------------------------------------------------ Pil geçmişi
    struct Sample { public DateTime T; public int P; public bool Discharging; }

    class History
    {
        public static readonly TimeSpan Window = TimeSpan.FromHours(2);
        readonly Dictionary<string, List<Sample>> data = new Dictionary<string, List<Sample>>();

        public void Add(ControllerInfo c, DateTime now)
        {
            if (!c.HasBattery) return;
            List<Sample> l;
            if (!data.TryGetValue(c.Id, out l)) { l = new List<Sample>(); data[c.Id] = l; }
            var s = new Sample();
            s.T = now; s.P = c.Percent; s.Discharging = c.State == ChargeState.Discharging;
            // Bellek için: değer değişmediyse en fazla dakikada bir kayıt tut
            if (l.Count > 0)
            {
                var p = l[l.Count - 1];
                if (p.P == s.P && p.Discharging == s.Discharging && (now - p.T).TotalSeconds < 60) return;
            }
            l.Add(s);
            int cut = 0;
            while (cut < l.Count && now - l[cut].T > Window) cut++;
            if (cut > 0) l.RemoveRange(0, cut);
        }

        public List<Sample> Get(string id)
        {
            List<Sample> l;
            return data.TryGetValue(id, out l) ? l : null;
        }

        // Deşarj hızından tahmini kalan süre
        public string Estimate(ControllerInfo c)
        {
            if (c.State != ChargeState.Discharging || c.Approximate) return null;
            var l = Get(c.Id);
            if (l == null || l.Count < 2) return null;
            int i = l.Count - 1;
            while (i > 0 && l[i - 1].Discharging) i--;
            var first = l[i]; var last = l[l.Count - 1];
            double mins = (last.T - first.T).TotalMinutes;
            int drop = first.P - last.P;
            if (mins < 10 || drop < 5) return null;
            double rem = last.P / (drop / mins);
            if (rem > 60 * 48) return null;
            int h = (int)(rem / 60), m = (int)(rem % 60);
            return h > 0 ? "~" + h + " sa " + m + " dk" : "~" + m + " dk";
        }
    }

    // ------------------------------------------------------------------ Küçük kontroller
    class ToggleSwitch : Control
    {
        bool on;
        public event EventHandler CheckedChanged;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        public bool Checked
        {
            get { return on; }
            set { if (on == value) return; on = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
        }

        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : BackColor);
            var r = new RectangleF(1, 1, Width - 3, Height - 3);
            using (var p = Ui.Round(r, r.Height / 2))
            {
                if (on) { using (var b = new SolidBrush(Color.FromArgb(76, 194, 108))) g.FillPath(b, p); }
                else { using (var pen = new Pen(Color.FromArgb(150, 150, 150), 1.5f)) g.DrawPath(pen, p); }
            }
            float d = r.Height - 8;
            float x = on ? r.Right - d - 4 : r.X + 4;
            using (var b = new SolidBrush(on ? Color.White : Color.FromArgb(200, 200, 200)))
                g.FillEllipse(b, x, r.Y + 4, d, d);
        }
    }

    class NavButton : Control
    {
        bool sel, hover;
        public bool Selected { get { return sel; } set { sel = value; Invalidate(); } }

        public NavButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI Semibold", 10.5f);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : BackColor);
            var col = sel ? Color.White : (hover ? Color.FromArgb(220, 220, 220) : Color.FromArgb(150, 150, 150));
            var tr = new Rectangle(0, 0, Width, Height - 4);
            TextRenderer.DrawText(g, Text, Font, tr, col, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (sel)
            {
                float bw = Width * 0.5f;
                using (var p = Ui.Round(new RectangleF((Width - bw) / 2, Height - 4, bw, 3), 1.5f))
                using (var b = new SolidBrush(Color.FromArgb(96, 165, 250))) g.FillPath(b, p);
            }
        }
    }

    // ------------------------------------------------------------------ Ana pencere: Kollar sayfası
    class ControllersView : Panel
    {
        List<ControllerInfo> items = new List<ControllerInfo>();
        History hist;
        readonly float sc;

        public ControllersView(float sc)
        {
            this.sc = sc;
            DoubleBuffered = true;
            AutoScroll = true;
            BackColor = Color.FromArgb(32, 32, 32);
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        int S(float v) { return (int)Math.Round(v * sc); }

        public void SetData(List<ControllerInfo> list, History h)
        {
            items = list;
            hist = h;
            AutoScrollMinSize = new Size(0, S(16) + Math.Max(1, list.Count) * S(186) + S(4));
            Invalidate();
        }

        protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
            int pad = S(20);
            int w = ClientSize.Width - pad * 2;
            int y = S(16);

            if (items.Count == 0)
            {
                var r = new Rectangle(pad, y, w, S(170));
                using (var p = Ui.Round(r, S(10))) using (var b = new SolidBrush(Color.FromArgb(42, 42, 42))) g.FillPath(b, p);
                using (var f1 = new Font("Segoe UI Semibold", 14f))
                using (var f2 = new Font("Segoe UI", 10f))
                using (var wb = new SolidBrush(Color.FromArgb(240, 240, 240)))
                using (var gb = new SolidBrush(Color.FromArgb(165, 165, 165)))
                {
                    g.DrawString("Bağlı oyun kolu bulunamadı", f1, wb, r.X + S(24), r.Y + S(36));
                    g.DrawString("PS4, PS5 veya Xbox kolunuzu USB kablosuyla ya da\nBluetooth ile bağlayın. Birkaç saniye içinde burada görünür.", f2, gb, r.X + S(24), r.Y + S(80));
                }
                return;
            }

            foreach (var c in items)
            {
                DrawCard(g, c, new Rectangle(pad, y, w, S(170)));
                y += S(186);
            }
        }

        void DrawCard(Graphics g, ControllerInfo c, Rectangle r)
        {
            using (var p = Ui.Round(r, S(10))) using (var b = new SolidBrush(Color.FromArgb(42, 42, 42))) g.FillPath(b, p);
            var col = Ui.LevelColor(c);

            DrawBattery(g, new RectangleF(r.X + S(22), r.Y + S(30), S(46), S(84)), c, col);

            int tx = r.X + S(92);
            using (var nameF = new Font("Segoe UI Semibold", 14f))
            using (var badgeF = new Font("Segoe UI Semibold", 8.5f))
            using (var subF = new Font("Segoe UI", 9.5f))
            using (var bigF = new Font("Segoe UI Semibold", 26f))
            using (var smallF = new Font("Segoe UI", 8.5f))
            using (var white = new SolidBrush(Color.FromArgb(240, 240, 240)))
            using (var gray = new SolidBrush(Color.FromArgb(165, 165, 165)))
            using (var colB = new SolidBrush(col))
            {
                string val = c.ValueText;
                var vs = g.MeasureString(val, bigF);
                g.DrawString(val, bigF, colB, r.Right - S(18) - vs.Width, r.Y + S(10));

                var nameRect = new RectangleF(tx, r.Y + S(16), r.Right - S(24) - vs.Width - tx, S(30));
                using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(c.Name, nameF, white, nameRect, sf);

                // Bağlantı rozeti + durum
                var bsz = g.MeasureString(c.Connection, badgeF);
                var badge = new RectangleF(tx, r.Y + S(52), bsz.Width + S(14), S(22));
                using (var p = Ui.Round(badge, S(11))) using (var bb = new SolidBrush(Color.FromArgb(62, 62, 62))) g.FillPath(bb, p);
                g.DrawString(c.Connection, badgeF, white, badge.X + S(7), badge.Y + (badge.Height - bsz.Height) / 2);
                g.DrawString(c.StateText, subF, gray, badge.Right + S(10), badge.Y + S(1));

                string est = hist != null ? hist.Estimate(c) : null;
                if (est != null)
                {
                    string et = "Tahmini kalan: " + est;
                    var es = g.MeasureString(et, smallF);
                    g.DrawString(et, smallF, gray, r.Right - S(18) - es.Width, r.Y + S(60));
                }

                if (c.Hidden)
                {
                    using (var hb = new SolidBrush(Color.FromArgb(240, 176, 48)))
                        g.DrawString("HidHide bu kolu gizliyor. HidHide Configuration Client'ta\nApplications bölümüne KolPili.exe'yi ekleyin.", subF, hb, tx, r.Y + S(92));
                    return;
                }
                if (c.State == ChargeState.Wired)
                {
                    g.DrawString("Bu kol kabloyla çalışıyor, pili yok.", subF, gray, tx, r.Y + S(96));
                    return;
                }

                var chart = new RectangleF(tx, r.Y + S(104), r.Right - S(18) - tx, S(48));
                DrawChart(g, chart, hist != null ? hist.Get(c.Id) : null, col, smallF, gray);
            }
        }

        void DrawBattery(Graphics g, RectangleF b, ControllerInfo c, Color col)
        {
            float capW = b.Width * 0.4f, capH = S(6);
            var body = new RectangleF(b.X, b.Y + capH, b.Width, b.Height - capH);
            using (var cb = new SolidBrush(Color.FromArgb(190, 190, 190)))
            using (var p = Ui.Round(new RectangleF(b.X + (b.Width - capW) / 2, b.Y, capW, capH + S(2)), S(2))) g.FillPath(cb, p);
            using (var p = Ui.Round(body, S(7))) using (var bb = new SolidBrush(Color.FromArgb(42, 42, 42))) g.FillPath(bb, p);
            using (var p = Ui.Round(body, S(7))) using (var pen = new Pen(Color.FromArgb(190, 190, 190), S(2.5f))) g.DrawPath(pen, p);

            var inner = RectangleF.Inflate(body, -S(5), -S(5));
            if (c.HasBattery)
            {
                float h = inner.Height * Math.Max(4, c.Percent) / 100f;
                using (var p = Ui.Round(new RectangleF(inner.X, inner.Bottom - h, inner.Width, h), S(3)))
                using (var fb = new SolidBrush(col)) g.FillPath(fb, p);
            }
            else
            {
                using (var f = new Font("Segoe UI Semibold", 16f))
                using (var gb = new SolidBrush(Color.FromArgb(150, 150, 150)))
                {
                    string t = c.State == ChargeState.Wired ? "~" : "?";
                    var s = g.MeasureString(t, f);
                    g.DrawString(t, f, gb, body.X + (body.Width - s.Width) / 2, body.Y + (body.Height - s.Height) / 2);
                }
            }

            if (c.State == ChargeState.Charging || c.State == ChargeState.Full)
            {
                float bw = body.Width * 0.55f, bh = body.Height * 0.55f;
                float ox = body.X + (body.Width - bw) / 2, oy = body.Y + (body.Height - bh) / 2;
                float[,] n = { { 0.62f, 0f }, { 0.1f, 0.56f }, { 0.45f, 0.56f }, { 0.35f, 1f }, { 0.9f, 0.4f }, { 0.55f, 0.4f }, { 0.7f, 0f } };
                var pts = new PointF[7];
                for (int i = 0; i < 7; i++) pts[i] = new PointF(ox + n[i, 0] * bw, oy + n[i, 1] * bh);
                using (var wb = new SolidBrush(Color.White)) g.FillPolygon(wb, pts);
                using (var pen = new Pen(Color.FromArgb(60, 0, 0, 0), S(1))) g.DrawPolygon(pen, pts);
            }
        }

        void DrawChart(Graphics g, RectangleF r, List<Sample> l, Color col, Font smallF, Brush gray)
        {
            using (var gp = new Pen(Color.FromArgb(58, 58, 58), 1))
            {
                g.DrawLine(gp, r.X, r.Y, r.Right, r.Y);
                g.DrawLine(gp, r.X, r.Y + r.Height / 2, r.Right, r.Y + r.Height / 2);
                g.DrawLine(gp, r.X, r.Bottom, r.Right, r.Bottom);
            }
            if (l == null || l.Count < 2)
            {
                g.DrawString("Pil geçmişi toplanıyor…", smallF, gray, r.X, r.Y + r.Height / 2 - S(8));
                return;
            }
            DateTime now = DateTime.Now;
            DateTime start = l[0].T;
            if (now - start < TimeSpan.FromMinutes(10)) start = now - TimeSpan.FromMinutes(10);
            double span = (now - start).TotalSeconds;

            var pts = new List<PointF>();
            foreach (var s in l)
            {
                float x = r.X + (float)((s.T - start).TotalSeconds / span) * r.Width;
                float y = r.Bottom - s.P / 100f * r.Height;
                pts.Add(new PointF(x, y));
            }
            var area = new List<PointF>(pts);
            area.Add(new PointF(pts[pts.Count - 1].X, r.Bottom));
            area.Add(new PointF(pts[0].X, r.Bottom));
            using (var fb = new SolidBrush(Color.FromArgb(45, col))) g.FillPolygon(fb, area.ToArray());
            using (var pen = new Pen(col, S(2))) { pen.LineJoin = LineJoin.Round; g.DrawLines(pen, pts.ToArray()); }

            int mins = (int)Math.Round(span / 60);
            string lbl = mins >= 60 ? "Son " + (mins / 60) + " sa " + (mins % 60 > 0 ? (mins % 60) + " dk" : "") : "Son " + mins + " dk";
            var ls = g.MeasureString(lbl, smallF);
            g.DrawString(lbl.Trim(), smallF, gray, r.Right - ls.Width, r.Y - ls.Height - S(1));
        }
    }

    // ------------------------------------------------------------------ Ana pencere: Ayarlar sayfası
    class SettingsView : Panel
    {
        public event EventHandler Changed;
        public event EventHandler ExitRequested;
        readonly float sc;
        int y;

        int S(float v) { return (int)Math.Round(v * sc); }

        public SettingsView(Settings s, float sc, int width)
        {
            this.sc = sc;
            BackColor = Color.FromArgb(32, 32, 32);
            AutoScroll = true;
            Size = new Size(width, S(400));
            y = S(16);

            var refresh = MakeNum(2, 60, s.RefreshSeconds);
            refresh.ValueChanged += delegate { s.RefreshSeconds = (int)refresh.Value; Fire(); };
            AddRow("Yenileme aralığı (saniye)", "Pil durumunun kaç saniyede bir okunacağı.", refresh);

            var low = MakeNum(5, 50, s.LowThreshold);
            low.ValueChanged += delegate { s.LowThreshold = (int)low.Value; Fire(); };
            AddRow("Düşük pil eşiği (%)", "Pil bu seviyeye inince uyarı verilir.", low);

            var notif = MakeToggle(s.Notifications);
            notif.CheckedChanged += delegate { s.Notifications = notif.Checked; Fire(); };
            AddRow("Düşük pil bildirimleri", "Pil azalınca Windows bildirimi göster.", notif);

            var startup = MakeToggle(SafeStartup());
            startup.CheckedChanged += delegate
            {
                try { Startup.Set(startup.Checked); }
                catch (Exception ex) { MessageBox.Show("Ayar değiştirilemedi: " + ex.Message, "Kol Pili"); }
            };
            AddRow("Windows ile başlat", "Bilgisayar açılınca program tepside sessizce başlar.", startup);

            var tray = MakeToggle(s.CloseToTray);
            tray.CheckedChanged += delegate { s.CloseToTray = tray.Checked; Fire(); };
            AddRow("Kapatınca tepside kalsın", "Pencereyi kapatınca program arka planda çalışmaya devam eder.", tray);

            var exit = new Button();
            exit.Text = "Programdan çık";
            exit.FlatStyle = FlatStyle.Flat;
            exit.FlatAppearance.BorderColor = Color.FromArgb(232, 72, 72);
            exit.ForeColor = Color.FromArgb(240, 110, 110);
            exit.BackColor = Color.FromArgb(32, 32, 32);
            exit.Font = new Font("Segoe UI Semibold", 9.5f);
            exit.Size = new Size(S(150), S(34));
            exit.Location = new Point(S(20), y + S(6));
            exit.Cursor = Cursors.Hand;
            exit.Click += delegate { if (ExitRequested != null) ExitRequested(this, EventArgs.Empty); };
            Controls.Add(exit);
        }

        static bool SafeStartup() { try { return Startup.IsEnabled(); } catch { return false; } }

        void Fire() { if (Changed != null) Changed(this, EventArgs.Empty); }

        NumericUpDown MakeNum(int min, int max, int val)
        {
            var n = new NumericUpDown();
            n.Minimum = min; n.Maximum = max; n.Value = Math.Max(min, Math.Min(max, val));
            n.BackColor = Color.FromArgb(55, 55, 55);
            n.ForeColor = Color.White;
            n.BorderStyle = BorderStyle.FixedSingle;
            n.Font = new Font("Segoe UI", 10.5f);
            n.Width = S(72);
            n.TextAlign = HorizontalAlignment.Center;
            return n;
        }

        ToggleSwitch MakeToggle(bool val)
        {
            var t = new ToggleSwitch();
            t.Size = new Size(S(46), S(24));
            t.Checked = val;
            return t;
        }

        void AddRow(string title, string desc, Control ctl)
        {
            var card = new Panel();
            card.BackColor = Color.FromArgb(42, 42, 42);
            card.Bounds = new Rectangle(S(20), y, ClientSize.Width - S(40), S(68));
            card.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;

            var t = new Label();
            t.Text = title; t.AutoSize = true; t.ForeColor = Color.FromArgb(240, 240, 240);
            t.Font = new Font("Segoe UI Semibold", 10.5f);
            t.Location = new Point(S(16), S(11));
            var d = new Label();
            d.Text = desc; d.AutoSize = true; d.ForeColor = Color.FromArgb(160, 160, 160);
            d.Font = new Font("Segoe UI", 9f);
            d.Location = new Point(S(16), S(37));

            ctl.Location = new Point(card.Width - S(16) - ctl.Width, (card.Height - ctl.Height) / 2);
            ctl.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            card.Controls.Add(t); card.Controls.Add(d); card.Controls.Add(ctl);
            Controls.Add(card);
            y += S(78);
        }
    }

    // ------------------------------------------------------------------ Ana pencere
    class MainForm : Form
    {
        readonly float sc;
        readonly NavButton navC, navS;
        readonly ControllersView cview;
        readonly SettingsView sview;

        int S(float v) { return (int)Math.Round(v * sc); }

        public MainForm(Settings s, EventHandler settingsChanged, EventHandler exitRequested)
        {
            Text = "Kol Pili";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(32, 32, 32);
            ForeColor = Color.White;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            using (var g = CreateGraphics()) sc = g.DpiX / 96f;
            ClientSize = new Size(S(600), S(580));
            MinimumSize = new Size(S(480), S(400));

            var header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = S(108);
            header.BackColor = BackColor;
            header.Paint += (o, e) =>
            {
                var g = e.Graphics;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                using (var tf = new Font("Segoe UI Semibold", 18f))
                using (var sf = new Font("Segoe UI", 9.5f))
                using (var wb = new SolidBrush(Color.White))
                using (var gb = new SolidBrush(Color.FromArgb(160, 160, 160)))
                using (var lp = new Pen(Color.FromArgb(55, 55, 55)))
                {
                    g.DrawString("Kol Pili", tf, wb, S(18), S(12));
                    g.DrawString("Oyun kollarınızın pil durumu", sf, gb, S(22), S(48));
                    g.DrawLine(lp, 0, header.Height - 1, header.Width, header.Height - 1);
                }
            };
            navC = new NavButton(); navC.Text = "Kollar"; navC.Bounds = new Rectangle(S(10), S(72), S(90), S(36));
            navS = new NavButton(); navS.Text = "Ayarlar"; navS.Bounds = new Rectangle(S(102), S(72), S(90), S(36));
            header.Controls.Add(navC); header.Controls.Add(navS);
            header.Resize += delegate { header.Invalidate(); };

            cview = new ControllersView(sc);
            cview.Dock = DockStyle.Fill;
            sview = new SettingsView(s, sc, ClientSize.Width);
            sview.Dock = DockStyle.Fill;
            sview.Visible = false;
            sview.Changed += settingsChanged;
            sview.ExitRequested += exitRequested;

            Controls.Add(header);
            Controls.Add(cview);
            Controls.Add(sview);
            cview.BringToFront();
            sview.BringToFront();

            navC.Click += delegate { ShowPage(0); };
            navS.Click += delegate { ShowPage(1); };
            ShowPage(0);
        }

        void ShowPage(int i)
        {
            navC.Selected = i == 0;
            navS.Selected = i == 1;
            cview.Visible = i == 0;
            sview.Visible = i == 1;
        }

        public void SetData(List<ControllerInfo> list, History h) { cview.SetData(list, h); }

        public void ShowMain()
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int on = 1; if (Native.DwmSetWindowAttribute(Handle, 20, ref on, 4) != 0) Native.DwmSetWindowAttribute(Handle, 19, ref on, 4); } catch { }
        }

    }

    // ------------------------------------------------------------------ Detay penceresi
    class DetailsForm : Form
    {
        List<ControllerInfo> items = new List<ControllerInfo>();
        DateTime updated = DateTime.MinValue;
        float sc = 1f;
        Rectangle refreshRect, mainRect;
        public event EventHandler OpenMainRequested;
        public event EventHandler RefreshRequested;

        public DetailsForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            KeyPreview = true;
            BackColor = Color.FromArgb(32, 32, 32);
            Text = "Kol Pili";
            using (var g = CreateGraphics()) sc = g.DpiX / 96f;
            Width = S(340);
            Height = CalcHeight(0);
        }

        int S(float v) { return (int)Math.Round(v * sc); }
        int CalcHeight(int n) { return S(56) + Math.Max(1, n) * S(84) + S(36); }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;  // CS_DROPSHADOW
                cp.ExStyle |= 0x80;        // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int pref = 2; Native.DwmSetWindowAttribute(Handle, 33, ref pref, 4); } catch { }
        }

        public void SetData(List<ControllerInfo> list)
        {
            items = list;
            updated = DateTime.Now;
            int h = CalcHeight(list.Count);
            if (Height != h) { Height = h; if (Visible) PlaceNearTray(); }
            Invalidate();
        }

        public void ShowNearTray()
        {
            PlaceNearTray();
            Show();
            Activate();
        }

        void PlaceNearTray()
        {
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Left = wa.Right - Width - S(12);
            Top = wa.Bottom - Height - S(12);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            // Kapat ve bellekten at; bir sonraki tıklamada yeniden oluşturulur
            if (IsHandleCreated) BeginInvoke(new Action(Close));
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            base.OnKeyDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = refreshRect.Contains(e.Location) || mainRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (refreshRect.Contains(e.Location) && RefreshRequested != null) RefreshRequested(this, EventArgs.Empty);
            if (mainRect.Contains(e.Location) && OpenMainRequested != null) OpenMainRequested(this, EventArgs.Empty);
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            int pad = S(16);

            using (var title = new Font("Segoe UI Semibold", 12f))
            using (var nameF = new Font("Segoe UI Semibold", 10.5f))
            using (var subF = new Font("Segoe UI", 9f))
            using (var bigF = new Font("Segoe UI Semibold", 16f))
            using (var smallF = new Font("Segoe UI", 8.5f))
            using (var white = new SolidBrush(Color.FromArgb(240, 240, 240)))
            using (var gray = new SolidBrush(Color.FromArgb(165, 165, 165)))
            using (var card = new SolidBrush(Color.FromArgb(44, 44, 44)))
            using (var track = new SolidBrush(Color.FromArgb(70, 70, 70)))
            {
                g.DrawString("Oyun Kolları", title, white, pad - S(2), S(14));
                int y = S(52);
                int w = Width - pad * 2;

                if (items.Count == 0)
                {
                    using (var p = Ui.Round(new RectangleF(pad, y, w, S(74)), S(8))) g.FillPath(card, p);
                    g.DrawString("Bağlı oyun kolu bulunamadı", nameF, white, pad + S(12), y + S(14));
                    g.DrawString("Kolu USB ya da Bluetooth ile bağlayın.", subF, gray, pad + S(12), y + S(40));
                }

                foreach (var c in items)
                {
                    using (var p = Ui.Round(new RectangleF(pad, y, w, S(74)), S(8))) g.FillPath(card, p);
                    var col = Ui.LevelColor(c);

                    string val = c.ValueText;
                    var vs = g.MeasureString(val, bigF);
                    using (var vb = new SolidBrush(col))
                        g.DrawString(val, bigF, vb, pad + w - S(10) - vs.Width, y + S(6));

                    float maxName = w - S(24) - vs.Width;
                    g.DrawString(c.Name, nameF, white, new RectangleF(pad + S(12), y + S(10), maxName, S(22)),
                        new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                    g.DrawString(c.Connection + "  ·  " + c.StateText, subF, gray, pad + S(12), y + S(32));

                    if (c.Hidden)
                    {
                        using (var hb = new SolidBrush(Color.FromArgb(240, 176, 48)))
                            g.DrawString("HidHide'da KolPili.exe'ye izin verin.", smallF, hb, pad + S(12), y + S(52));
                        y += S(84);
                        continue;
                    }
                    var bar = new RectangleF(pad + S(12), y + S(56), w - S(24), S(6));
                    using (var p = Ui.Round(bar, S(3))) g.FillPath(track, p);
                    if (c.HasBattery && c.Percent > 0)
                    {
                        var fill = new RectangleF(bar.X, bar.Y, Math.Max(bar.Height, bar.Width * c.Percent / 100f), bar.Height);
                        using (var p = Ui.Round(fill, S(3)))
                        using (var fb = new SolidBrush(col)) g.FillPath(fb, p);
                    }
                    y += S(84);
                }

                string upd = updated == DateTime.MinValue ? "Okunuyor..." : "Son güncelleme: " + updated.ToString("HH:mm:ss");
                int fy = Height - S(30);
                g.DrawString(upd, smallF, gray, pad, fy);
                const string rl = "Yenile";
                var rs = g.MeasureString(rl, smallF);
                refreshRect = new Rectangle((int)(Width - pad - rs.Width), fy - S(2), (int)rs.Width + S(2), (int)rs.Height + S(4));
                using (var lb = new SolidBrush(Color.FromArgb(96, 165, 250)))
                {
                    g.DrawString(rl, smallF, lb, refreshRect.X, fy);
                    const string ml = "Ana pencere";
                    var ms = g.MeasureString(ml, smallF);
                    mainRect = new Rectangle((int)(refreshRect.X - S(14) - ms.Width), fy - S(2), (int)ms.Width + S(2), (int)ms.Height + S(4));
                    g.DrawString(ml, smallF, lb, mainRect.X, fy);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Cihaz takılma/çıkarılma bildirimleri
    // Kol takılana kadar program hiçbir şey okumaz; Windows bir HID/Xbox cihazı takıldığını
    // ya da çıkarıldığını bildirince uyanır.
    class DeviceWatcher : NativeWindow, IDisposable
    {
        public event EventHandler DeviceChanged;
        readonly List<IntPtr> regs = new List<IntPtr>();
        static readonly Guid XusbGuid = new Guid("EC87F1E3-C13B-4100-B5F7-8B84D54260CB");

        public DeviceWatcher()
        {
            CreateHandle(new CreateParams());
            Guid hid; Native.HidD_GetHidGuid(out hid);
            Register(hid);
            Register(XusbGuid);
        }

        void Register(Guid g)
        {
            // DEV_BROADCAST_DEVICEINTERFACE: size, devicetype, reserved, classguid, name[1]
            IntPtr buf = Marshal.AllocHGlobal(32);
            try
            {
                for (int i = 0; i < 32; i++) Marshal.WriteByte(buf, i, 0);
                Marshal.WriteInt32(buf, 0, 32);
                Marshal.WriteInt32(buf, 4, 5); // DBT_DEVTYP_DEVICEINTERFACE
                Marshal.StructureToPtr(g, new IntPtr(buf.ToInt64() + 12), false);
                IntPtr h = Native.RegisterDeviceNotification(Handle, buf, 0);
                if (h != IntPtr.Zero) regs.Add(h);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x219) // WM_DEVICECHANGE
            {
                long ev = m.WParam.ToInt64();
                if ((ev == 0x8000 || ev == 0x8004) && DeviceChanged != null) DeviceChanged(this, EventArgs.Empty);
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            foreach (var h in regs) Native.UnregisterDeviceNotification(h);
            regs.Clear();
            DestroyHandle();
        }
    }

    // ------------------------------------------------------------------ Tepsi uygulaması
    class TrayApp : ApplicationContext
    {
        readonly NotifyIcon tray;
        readonly System.Windows.Forms.Timer pollTimer, scanTimer, trimTimer;
        readonly Settings settings;
        readonly History history = new History();
        readonly HashSet<string> warned = new HashSet<string>();
        readonly SynchronizationContext ui;
        readonly DeviceWatcher watcher;
        DetailsForm details;
        MainForm main;
        List<ControllerInfo> last = new List<ControllerInfo>();
        Icon currentIcon;
        string iconKey;
        int busy, scansLeft, lastPopupClose, pollsSinceTrim = 1000;
        bool exiting, trayHintShown;

        public TrayApp(bool announce)
        {
            settings = Settings.Load();

            var menu = new ContextMenuStrip();
            var openMain = new ToolStripMenuItem("Ana pencereyi aç", null, delegate { ShowMain(); });
            openMain.Font = new Font(openMain.Font, FontStyle.Bold);
            menu.Items.Add(openMain);
            menu.Items.Add("Hızlı bakış", null, delegate { ShowDetails(); });
            menu.Items.Add("Şimdi yenile", null, delegate { Poll(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Çıkış", null, delegate { ExitThread(); });

            ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            tray = new NotifyIcon();
            tray.ContextMenuStrip = menu;
            tray.Text = "Kol Pili";
            SetIcon(null);
            tray.Visible = true;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowDetails(); };
            tray.MouseDoubleClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowMain(); };
            tray.BalloonTipClicked += delegate { ShowMain(); };

            // Kol bağlıyken çalışan düzenli okuma (kol yokken durur)
            pollTimer = new System.Windows.Forms.Timer();
            pollTimer.Interval = settings.RefreshSeconds * 1000;
            pollTimer.Tick += delegate { Poll(); };

            // Cihaz takılınca/çıkarılınca birkaç kez kısa aralıklarla tara (Bluetooth kolun hazır olması zaman alır)
            scanTimer = new System.Windows.Forms.Timer();
            scanTimer.Interval = 2000;
            scanTimer.Tick += delegate { if (--scansLeft <= 0) scanTimer.Stop(); Poll(); };

            trimTimer = new System.Windows.Forms.Timer();
            trimTimer.Interval = 1500;
            trimTimer.Tick += delegate { trimTimer.Stop(); Trim(); };

            watcher = new DeviceWatcher();
            watcher.DeviceChanged += delegate { scansLeft = 3; scanTimer.Stop(); scanTimer.Start(); };

            Poll();
            if (announce)
                tray.ShowBalloonTip(4000, "Kol Pili arka planda çalışıyor",
                    "Pil durumu görev çubuğundaki simgede. Ana pencere için simgeye çift tıklayın.", ToolTipIcon.Info);
        }

        // ---------------------------------------------------------- Pencereler (yalnızca istenince oluşturulur)
        void ShowDetails()
        {
            if (details != null) { details.Close(); return; }
            if (unchecked(Environment.TickCount - lastPopupClose) < 300) return; // simgeye tıklayınca kapanan pencere hemen yeniden açılmasın
            details = new DetailsForm();
            details.RefreshRequested += delegate { Poll(); };
            details.OpenMainRequested += delegate { ShowMain(); };
            details.FormClosed += delegate { details = null; lastPopupClose = Environment.TickCount; TrimSoon(); };
            details.SetData(last);
            details.ShowNearTray();
        }

        void ShowMain()
        {
            if (main == null)
            {
                main = new MainForm(settings, delegate { OnSettingsChanged(); }, delegate { ExitThread(); });
                main.SetData(last, history);
                main.FormClosed += delegate
                {
                    main = null;
                    if (exiting) return;
                    if (!settings.CloseToTray) { ExitThread(); return; }
                    if (!trayHintShown)
                    {
                        trayHintShown = true;
                        tray.ShowBalloonTip(4000, "Kol Pili tepside çalışıyor",
                            "Pil durumunu izlemeye devam ediyorum. Tamamen kapatmak için simgeye sağ tıklayıp Çıkış'ı seçin.", ToolTipIcon.Info);
                    }
                    TrimSoon();
                };
            }
            main.ShowMain();
        }

        // Program zaten açıkken EXE'ye tekrar tıklanınca çağrılır
        public void NotifyAlreadyRunning()
        {
            ui.Post(delegate
            {
                if (exiting) return;
                tray.ShowBalloonTip(3000, "Kol Pili zaten çalışıyor",
                    "Ana pencere için görev çubuğundaki simgeye çift tıklayın.", ToolTipIcon.Info);
            }, null);
        }

        void OnSettingsChanged()
        {
            settings.Save();
            pollTimer.Interval = settings.RefreshSeconds * 1000;
        }

        // ---------------------------------------------------------- Okuma
        void Poll()
        {
            if (exiting || Interlocked.Exchange(ref busy, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<ControllerInfo> list;
                try { list = BatteryReader.ReadAll(); } catch { list = new List<ControllerInfo>(); }
                ui.Post(delegate
                {
                    try { if (!exiting) Apply(list); }
                    finally { Interlocked.Exchange(ref busy, 0); }
                }, null);
            });
        }

        void Apply(List<ControllerInfo> list)
        {
            last = list;

            ControllerInfo pick = null;
            foreach (var c in list)
                if (c.HasBattery && (pick == null || c.Percent < pick.Percent)) pick = c;
            if (pick == null && list.Count > 0) pick = list[0];
            SetIcon(pick);

            string tip;
            if (list.Count == 0) tip = "Kol Pili - bağlı kol yok";
            else
            {
                var parts = new List<string>();
                foreach (var c in list) parts.Add(c.Name + ": " + c.ValueText);
                tip = string.Join("\n", parts.ToArray());
            }
            if (tip.Length > 63) tip = tip.Substring(0, 60) + "...";
            if (tray.Text != tip) tray.Text = tip;

            var now = DateTime.Now;
            foreach (var c in list) history.Add(c, now);
            if (details != null) details.SetData(list);
            if (main != null) main.SetData(list, history);

            // Düşük pil uyarısı
            int th = settings.LowThreshold;
            var present = new HashSet<string>();
            foreach (var c in list)
            {
                present.Add(c.Id);
                bool low = c.HasBattery && c.Percent <= th && c.State == ChargeState.Discharging;
                if (low && !warned.Contains(c.Id))
                {
                    warned.Add(c.Id);
                    if (settings.Notifications)
                        tray.ShowBalloonTip(5000, "Kol pili azaldı", c.Name + ": " + c.ValueText + " kaldı. Şarja takmayı unutmayın.", ToolTipIcon.Warning);
                }
                else if (!low && (c.Percent > th + 5 || c.State != ChargeState.Discharging)) warned.Remove(c.Id);
            }
            warned.RemoveWhere(id => !present.Contains(id));

            // Kol varsa düzenli oku, yoksa uykuya geç (yeni kol takılınca DeviceWatcher uyandırır)
            if (list.Count > 0)
            {
                if (!pollTimer.Enabled) pollTimer.Start();
            }
            else if (pollTimer.Enabled)
            {
                pollTimer.Stop();
                pollsSinceTrim = 1000;
            }

            // Pencere açık değilken arada bir belleği boşalt (yaklaşık 5 dakikada bir, uykuya geçerken hemen)
            if (++pollsSinceTrim >= 300 / Math.Max(1, settings.RefreshSeconds) && details == null && main == null)
            {
                pollsSinceTrim = 0;
                TrimSoon();
            }
        }

        void SetIcon(ControllerInfo pick)
        {
            string key = pick == null ? "yok" : pick.Percent + "|" + pick.State + "|" + pick.HasBattery;
            if (key == iconKey) return; // değişmediyse yeniden çizme
            iconKey = key;
            var ic = Ui.MakeTrayIcon(pick);
            var old = currentIcon;
            currentIcon = ic;
            tray.Icon = ic;
            if (old != null) old.Dispose();
        }

        // ---------------------------------------------------------- Bellek
        void TrimSoon() { trimTimer.Stop(); trimTimer.Start(); }

        static void Trim()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            try { Native.SetProcessWorkingSetSize(Native.GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1)); } catch { }
        }

        protected override void ExitThreadCore()
        {
            if (exiting) return;
            exiting = true;
            pollTimer.Stop(); scanTimer.Stop(); trimTimer.Stop();
            try { watcher.Dispose(); } catch { }
            tray.Visible = false;
            tray.Dispose();
            if (main != null) main.Close();
            if (details != null) details.Close();
            base.ExitThreadCore();
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // Test modu: KolPili.exe --dump <dosya>  -> okunan kolları dosyaya yazar ve çıkar
            if (args.Length >= 2 && args[0] == "--dump")
            {
                var lines = new List<string>();
                foreach (var c in BatteryReader.ReadAll())
                    lines.Add(c.Name + " | " + c.Connection + " | " + c.ValueText + " | " + c.StateText);
                lines.Add("toplam: " + lines.Count);
                System.IO.File.WriteAllLines(args[1], lines.ToArray());
                return;
            }
            const string showEventName = "KolPili_Goster_3f9a1c";
            bool trayOnly = args.Length > 0 && args[0] == "--tray";
            bool created;
            using (var m = new Mutex(true, "KolPili_TekKopya_3f9a1c", out created))
            {
                if (!created)
                {
                    // Program zaten açık: çalışan kopyaya haber ver (o da bildirim gösterir)
                    try { using (var ev = EventWaitHandle.OpenExisting(showEventName)) ev.Set(); } catch { }
                    return;
                }
                try { Native.SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var ev = new EventWaitHandle(false, EventResetMode.AutoReset, showEventName))
                {
                    // Program her zaman yalnızca tepside başlar; ana pencere istenince açılır.
                    // --tray (Windows ile başlarken) verilirse "arka planda çalışıyor" bildirimi de gösterilmez.
                    var app = new TrayApp(!trayOnly);
                    ThreadPool.RegisterWaitForSingleObject(ev, delegate { app.NotifyAlreadyRunning(); }, null, -1, false);
                    Application.Run(app);
                }
                GC.KeepAlive(m);
            }
        }
    }
}
