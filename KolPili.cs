// Kol Pili - Oyun kollarının ve diğer cihazların pil durumunu sistem tepsisinde gösterir.
// Desteklenenler: DualShock 4, DualSense, DualSense Edge (USB + Bluetooth), Xbox kolları (XInput),
// pil bildiren Bluetooth cihazlar (fare, klavye, kulaklık...), HID pil alanı olan kablosuz alıcılı cihazlar
// ve dizüstü bilgisayarın kendi pili.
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
    enum ChargeState { Unknown, Discharging, Charging, Full, Wired, PluggedIn }

    enum DeviceKind { Gamepad, Mouse, Keyboard, Headset, Computer, Other }

    class ControllerInfo
    {
        public string Id;               // kalıcı anahtar (ayarlarda gizleme için)
        public string Name;
        public string Connection;
        public DeviceKind Kind = DeviceKind.Gamepad;
        public string OsEstimate;       // Windows'un verdiği kalan süre (dizüstü pili)

        public string KindText
        {
            get
            {
                switch (Kind)
                {
                    case DeviceKind.Gamepad: return "Oyun kolu";
                    case DeviceKind.Mouse: return "Fare";
                    case DeviceKind.Keyboard: return "Klavye";
                    case DeviceKind.Headset: return "Kulaklık";
                    case DeviceKind.Computer: return "Bilgisayar";
                    default: return "Cihaz";
                }
            }
        }

        public static DeviceKind GuessKind(string name, DeviceKind fallback)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (n.Contains("mouse") || n.Contains("fare") || n.Contains("trackball") || n.Contains("mx master") || n.Contains("mx anywhere")) return DeviceKind.Mouse;
            if (n.Contains("keyboard") || n.Contains("klavye") || n.Contains("keys") || n.Contains("keychron")) return DeviceKind.Keyboard;
            if (n.Contains("controller") || n.Contains("gamepad") || n.Contains("joy-con") || n.Contains("dualsense") || n.Contains("xbox")) return DeviceKind.Gamepad;
            if (n.Contains("buds") || n.Contains("airpods") || n.Contains("headphone") || n.Contains("headset") || n.Contains("earbud") ||
                n.Contains("kulaklık") || n.Contains("hands-free") || n.Contains("wh-") || n.Contains("wf-") || n.Contains("jbl") ||
                n.Contains("speaker") || n.Contains("hoparlör") || n.Contains("beats")) return DeviceKind.Headset;
            return fallback;
        }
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
                    case ChargeState.PluggedIn: return "Prize takılı";
                    default: return Percent >= 0 ? "Pil seviyesi" : "Pil bilgisi alınamadı";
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

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVINFO_DATA { public int cbSize; public Guid ClassGuid; public int DevInst; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        public struct DEVPROPKEY
        {
            public Guid fmtid; public int pid;
            public DEVPROPKEY(string g, int p) { fmtid = new Guid(g); pid = p; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_VALUE_CAPS
        {
            public ushort UsagePage; public byte ReportID; public byte IsAlias;
            public ushort BitField, LinkCollection, LinkUsage, LinkUsagePage;
            public byte IsRange, IsStringRange, IsDesignatorRange, IsAbsolute, HasNull, Reserved;
            public ushort BitSize, ReportCount, R1, R2, R3, R4, R5;
            public uint UnitsExp, Units;
            public int LogicalMin, LogicalMax, PhysicalMin, PhysicalMax;
            public ushort UsageMin, UsageMax, StringMin, StringMax, DesignatorMin, DesignatorMax, DataIndexMin, DataIndexMax;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetClassDevsW")]
        public static extern IntPtr SetupDiGetClassDevsEnum(IntPtr classGuid, string enumerator, IntPtr hwnd, int flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInfo(IntPtr set, int idx, ref SP_DEVINFO_DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref SP_DEVINFO_DATA d, ref DEVPROPKEY key, out int type, byte[] buf, int size, out int required, int flags);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref SP_DEVINFO_DATA d, System.Text.StringBuilder sb, int size, out int required);

        [DllImport("hid.dll")] public static extern int HidP_GetValueCaps(int reportType, [Out] HIDP_VALUE_CAPS[] caps, ref ushort len, IntPtr pd);
        [DllImport("hid.dll")] public static extern int HidP_GetUsageValue(int reportType, ushort usagePage, ushort link, ushort usage, out uint value, IntPtr pd, byte[] report, int len);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetInputReport(SafeFileHandle h, byte[] buf, int len);
        [DllImport("hid.dll", CharSet = CharSet.Unicode)] public static extern bool HidD_GetProductString(SafeFileHandle h, byte[] buf, int len);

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
            List<string> hidPaths = null;
            try { hidPaths = EnumHidPaths(); } catch { hidPaths = new List<string>(); }
            try { list.AddRange(ReadSonyHid(hidPaths)); } catch { }
            try { list.AddRange(ReadXInput()); } catch { }
            try { list.AddRange(ReadBluetooth()); } catch { }
            try { list.AddRange(ReadHidBattery(hidPaths)); } catch { }
            try { list.AddRange(ReadMsi(hidPaths)); } catch { }
            try { var pc = ReadComputer(); if (pc != null) list.Add(pc); } catch { }

            // Aynı isimde birden fazla cihaz varsa numaralandır
            var counts = new Dictionary<string, int>();
            foreach (var c in list) { int n; counts.TryGetValue(c.Name, out n); counts[c.Name] = n + 1; }
            var seen = new Dictionary<string, int>();
            foreach (var c in list)
            {
                if (counts[c.Name] > 1) { int n; seen.TryGetValue(c.Name, out n); seen[c.Name] = ++n; c.Name = c.Name + " #" + n; }
            }
            return list;
        }

        static List<string> EnumHidPaths()
        {
            var res = new List<string>();
            Guid g; Native.HidD_GetHidGuid(out g);
            IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            if (set == new IntPtr(-1) || set == IntPtr.Zero) return res;
            try
            {
                for (int i = 0; i < 1024; i++)
                {
                    var d = new Native.SP_DEVICE_INTERFACE_DATA();
                    d.cbSize = Marshal.SizeOf(d);
                    if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                    string path = GetPath(set, ref d);
                    if (path != null) res.Add(path);
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return res;
        }

        static bool IsSonyPath(string lowerPath) { return lowerPath.Contains("vid_054c") || lowerPath.Contains("vid&0002054c"); }

        static IEnumerable<ControllerInfo> ReadSonyHid(List<string> paths)
        {
            var res = new List<ControllerInfo>();
            foreach (var path in paths)
            {
                if (!IsSonyPath(path.ToLowerInvariant())) continue;
                try
                {
                    var info = ReadSony(path);
                    if (info != null) res.Add(info);
                }
                catch { }
            }
            return res;
        }

        // ---------------------------------------------------------- Bluetooth cihazlar (fare, klavye, kulaklık...)
        // Windows'un Ayarlar > Bluetooth sayfasında gösterdiği pil yüzdesi bu özellikte tutulur.
        static Native.DEVPROPKEY KeyBattery = new Native.DEVPROPKEY("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2);
        static Native.DEVPROPKEY KeyConnected = new Native.DEVPROPKEY("83DA6326-97A6-4088-9453-A1923F573B29", 15);
        static Native.DEVPROPKEY KeyFriendlyName = new Native.DEVPROPKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
        static Native.DEVPROPKEY KeyDeviceDesc = new Native.DEVPROPKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 2);
        static Native.DEVPROPKEY KeyClassOfDevice = new Native.DEVPROPKEY("2BD67D8B-8BEB-48D5-87E0-6CDA3428040A", 10);
        static readonly System.Text.RegularExpressions.Regex AddrRx = new System.Text.RegularExpressions.Regex("[0-9A-F]{12}");

        static IEnumerable<ControllerInfo> ReadBluetooth()
        {
            var names = new Dictionary<string, string>();
            var cods = new Dictionary<string, uint>();
            var found = new Dictionary<string, ControllerInfo>();
            var buf = new byte[1024];

            foreach (var en in new[] { "BTHLE", "BTHENUM", "BTHLEDEVICE" })
            {
                IntPtr set = Native.SetupDiGetClassDevsEnum(IntPtr.Zero, en, IntPtr.Zero, 0x4 | Native.DIGCF_PRESENT); // DIGCF_ALLCLASSES
                if (set == new IntPtr(-1) || set == IntPtr.Zero) continue;
                try
                {
                    for (int i = 0; i < 2048; i++)
                    {
                        var d = new Native.SP_DEVINFO_DATA();
                        d.cbSize = Marshal.SizeOf(d);
                        if (!Native.SetupDiEnumDeviceInfo(set, i, ref d)) break;
                        var sb = new System.Text.StringBuilder(512);
                        int req, type;
                        if (!Native.SetupDiGetDeviceInstanceIdW(set, ref d, sb, sb.Capacity, out req)) continue;
                        string id = sb.ToString().ToUpperInvariant();
                        var ms = AddrRx.Matches(id);
                        if (ms.Count == 0) continue;
                        string addr = ms[ms.Count - 1].Value;

                        string nm = GetStringProp(set, ref d, KeyFriendlyName, buf) ?? GetStringProp(set, ref d, KeyDeviceDesc, buf);
                        if (id.Contains("\\DEV_") && nm != null) names[addr] = nm;
                        if (Native.SetupDiGetDevicePropertyW(set, ref d, ref KeyClassOfDevice, out type, buf, buf.Length, out req, 0) && req >= 4)
                            cods[addr] = BitConverter.ToUInt32(buf, 0);

                        if (!Native.SetupDiGetDevicePropertyW(set, ref d, ref KeyBattery, out type, buf, buf.Length, out req, 0) || req < 1) continue;
                        int pct = buf[0];
                        if (pct > 100) continue;
                        // Eşleşmiş ama şu an bağlı olmayan cihazın eski değerini gösterme
                        if (Native.SetupDiGetDevicePropertyW(set, ref d, ref KeyConnected, out type, buf, buf.Length, out req, 0) && req >= 1 && buf[0] == 0) continue;
                        if (found.ContainsKey(addr)) continue;

                        var info = new ControllerInfo();
                        info.Id = "bt:" + addr;
                        info.Name = nm;
                        info.Connection = "Bluetooth";
                        info.Percent = pct;
                        info.State = ChargeState.Unknown;
                        found[addr] = info;
                    }
                }
                finally { Native.SetupDiDestroyDeviceInfoList(set); }
            }

            foreach (var kv in found)
            {
                var c = kv.Value;
                string n;
                if (names.TryGetValue(kv.Key, out n)) c.Name = n;
                if (string.IsNullOrEmpty(c.Name)) c.Name = "Bluetooth cihazı";
                DeviceKind byCod = DeviceKind.Other;
                uint cod;
                if (cods.TryGetValue(kv.Key, out cod))
                {
                    uint major = (cod >> 8) & 0x1F, minor = (cod >> 2) & 0x3F;
                    if (major == 4) byCod = DeviceKind.Headset;
                    else if (major == 5)
                    {
                        uint kb = (minor >> 4) & 3, sub = minor & 0xF;
                        if (sub == 1 || sub == 2) byCod = DeviceKind.Gamepad;
                        else if (kb == 2) byCod = DeviceKind.Mouse;
                        else if (kb == 1 || kb == 3) byCod = DeviceKind.Keyboard;
                    }
                }
                c.Kind = ControllerInfo.GuessKind(c.Name, byCod);
            }
            return found.Values;
        }

        static string GetStringProp(IntPtr set, ref Native.SP_DEVINFO_DATA d, Native.DEVPROPKEY key, byte[] buf)
        {
            int type, req;
            if (!Native.SetupDiGetDevicePropertyW(set, ref d, ref key, out type, buf, buf.Length, out req, 0) || type != 0x12 || req < 2) return null; // DEVPROP_TYPE_STRING
            string s = System.Text.Encoding.Unicode.GetString(buf, 0, req).TrimEnd('\0').Trim();
            return s.Length == 0 ? null : s;
        }

        // ---------------------------------------------------------- Kablosuz alıcılı HID cihazlar
        // Pil seviyesini standart HID "Battery Strength" alanında (Usage Page 0x06, Usage 0x20) bildiren cihazlar.
        class HidBatteryTarget
        {
            public string Path, Name;
            public int ReportType;      // 0 = input, 2 = feature
            public byte ReportId;
            public ushort Link;
            public int Min, Max, ReportLen;
            public DeviceKind Kind;
        }

        static List<HidBatteryTarget> hidTargets;
        static volatile bool hidRescan = true;

        // Cihaz takılınca/çıkarılınca çağrılır: bir sonraki okumada HID cihazları yeniden taranır
        public static void Invalidate() { hidRescan = true; }

        static IEnumerable<ControllerInfo> ReadHidBattery(List<string> paths)
        {
            if (hidRescan || hidTargets == null)
            {
                hidRescan = false;
                hidTargets = DiscoverHidBattery(paths);
            }
            var res = new List<ControllerInfo>();
            foreach (var t in hidTargets)
            {
                try
                {
                    int pct = ReadHidBatteryValue(t);
                    if (pct < 0) continue;
                    var info = new ControllerInfo();
                    info.Id = "hid:" + t.Path.ToLowerInvariant();
                    info.Name = t.Name;
                    info.Connection = "Kablosuz alıcı / USB";
                    info.Kind = t.Kind;
                    info.Percent = pct;
                    info.State = ChargeState.Unknown;
                    res.Add(info);
                }
                catch { }
            }
            return res;
        }

        static List<HidBatteryTarget> DiscoverHidBattery(List<string> paths)
        {
            var res = new List<HidBatteryTarget>();
            var seen = new HashSet<string>();
            foreach (var path in paths)
            {
                string lp = path.ToLowerInvariant();
                // Sony kolları ayrıca okunuyor; BLE (HOGP) cihazların pilini Windows zaten Bluetooth özelliğinde veriyor
                if (IsSonyPath(lp) || lp.Contains("{00001812-")) continue;
                try
                {
                    using (var h = Native.CreateFile(path, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero))
                    {
                        if (h.IsInvalid) continue;
                        IntPtr pd;
                        if (!Native.HidD_GetPreparsedData(h, out pd)) continue;
                        try
                        {
                            Native.HIDP_CAPS caps;
                            Native.HidP_GetCaps(pd, out caps);
                            foreach (int rt in new[] { 2, 0 })
                            {
                                ushort n = rt == 0 ? caps.NumberInputValueCaps : caps.NumberFeatureValueCaps;
                                if (n == 0) continue;
                                var vcs = new Native.HIDP_VALUE_CAPS[n];
                                if (Native.HidP_GetValueCaps(rt, vcs, ref n, pd) != 0x00110000) continue; // HIDP_STATUS_SUCCESS
                                for (int k = 0; k < n; k++)
                                {
                                    var vc = vcs[k];
                                    bool match = vc.UsagePage == 0x06 && (vc.IsRange == 0 ? vc.UsageMin == 0x20 : (vc.UsageMin <= 0x20 && vc.UsageMax >= 0x20));
                                    if (!match) continue;

                                    var t = new HidBatteryTarget();
                                    t.Path = path; t.ReportType = rt; t.ReportId = vc.ReportID; t.Link = vc.LinkCollection;
                                    t.Min = vc.LogicalMin; t.Max = vc.LogicalMax;
                                    t.ReportLen = rt == 0 ? caps.InputReportByteLength : caps.FeatureReportByteLength;
                                    t.Name = ProductName(h) ?? "HID cihazı";
                                    DeviceKind byUsage = DeviceKind.Other;
                                    if (caps.UsagePage == 1 && caps.Usage == 2) byUsage = DeviceKind.Mouse;
                                    else if (caps.UsagePage == 1 && caps.Usage == 6) byUsage = DeviceKind.Keyboard;
                                    else if (caps.UsagePage == 1 && (caps.Usage == 4 || caps.Usage == 5)) byUsage = DeviceKind.Gamepad;
                                    t.Kind = ControllerInfo.GuessKind(t.Name, byUsage);

                                    // Aynı cihazın birden çok koleksiyonu varsa yalnızca birini al
                                    string vidpid = ExtractVidPid(lp);
                                    if (!seen.Add(vidpid + "|" + t.Name)) break;
                                    if (ReadHidBatteryValue(t) >= 0) res.Add(t);
                                    break;
                                }
                            }
                        }
                        finally { Native.HidD_FreePreparsedData(pd); }
                    }
                }
                catch { }
            }
            return res;
        }

        static string ExtractVidPid(string lp)
        {
            var m = System.Text.RegularExpressions.Regex.Match(lp, "vid[_&]([0-9a-f]+)[_&]pid[_&]([0-9a-f]{4})");
            return m.Success ? m.Value : lp;
        }

        static string ProductName(SafeFileHandle h)
        {
            var b = new byte[256];
            if (!Native.HidD_GetProductString(h, b, b.Length)) return null;
            string s = System.Text.Encoding.Unicode.GetString(b).TrimEnd('\0').Trim();
            int z = s.IndexOf('\0'); if (z >= 0) s = s.Substring(0, z);
            return s.Length == 0 ? null : s;
        }

        static int ReadHidBatteryValue(HidBatteryTarget t)
        {
            if (t.ReportLen <= 0) return -1;
            uint share = Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE;
            var h = Native.CreateFile(t.Path, Native.GENERIC_READ | Native.GENERIC_WRITE, share, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
            if (h.IsInvalid) { h.Dispose(); h = Native.CreateFile(t.Path, 0, share, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero); }
            using (h)
            {
                if (h.IsInvalid) return -1;
                var rep = new byte[t.ReportLen];
                rep[0] = t.ReportId;
                bool ok = t.ReportType == 2 ? Native.HidD_GetFeature(h, rep, rep.Length) : Native.HidD_GetInputReport(h, rep, rep.Length);
                if (!ok) return -1;
                IntPtr pd;
                if (!Native.HidD_GetPreparsedData(h, out pd)) return -1;
                try
                {
                    uint v;
                    if (Native.HidP_GetUsageValue(t.ReportType, 0x06, t.Link, 0x20, out v, pd, rep, rep.Length) != 0x00110000) return -1;
                    int val = (int)v;
                    int pct = t.Max > t.Min ? (val - t.Min) * 100 / (t.Max - t.Min) : val;
                    if (pct < 0 || pct > 100) return -1;
                    return pct;
                }
                finally { Native.HidD_FreePreparsedData(pd); }
            }
        }

        // ---------------------------------------------------------- MSI kablosuz fareler (Clutch GM51/GM31, Versa...)
        // MSI'ın kendi veri kanalında (usage page 0xFF0D / 0xFF00) 65 baytlık sorgu-cevap:
        //   Kablosuz alıcı: [00 52 97 ...] -> cevap [00 52 97 .. .. PİL ...]   (5. bayt)
        //   Kablo / eski:   [00 0F 20 ...] -> cevap [00 0F 20 ... PİL ...]     (15. bayt)
        //   PİL: bit 7 = şarj oluyor, bit 0-6 = yüzde. Bilinmeyen komuta cevap "FF AA" olur.
        // Bu sorgular yalnızca durum okur, faredeki hiçbir ayarı değiştirmez.
        class MsiCache { public DateTime At; public int Percent; public bool Charging; public bool Asleep; }
        static readonly Dictionary<string, MsiCache> msiCache = new Dictionary<string, MsiCache>();
        static readonly TimeSpan MsiInterval = TimeSpan.FromSeconds(60);

        static IEnumerable<ControllerInfo> ReadMsi(List<string> paths)
        {
            var res = new List<ControllerInfo>();
            var done = new HashSet<string>();
            foreach (var path in paths)
            {
                string lp = path.ToLowerInvariant();
                if (!lp.Contains("vid_0db0")) continue;
                string vidpid = ExtractVidPid(lp);
                if (done.Contains(vidpid)) continue;
                try
                {
                    // Yalnızca MSI'ın 64 baytlık özel veri kanalı
                    using (var h0 = Native.CreateFile(path, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero))
                    {
                        if (h0.IsInvalid) continue;
                        IntPtr pd; Native.HIDP_CAPS caps;
                        if (!Native.HidD_GetPreparsedData(h0, out pd)) continue;
                        try { Native.HidP_GetCaps(pd, out caps); } finally { Native.HidD_FreePreparsedData(pd); }
                        if ((caps.UsagePage != 0xFF0D && caps.UsagePage != 0xFF00) || caps.InputReportByteLength < 65 || caps.OutputReportByteLength < 65) continue;
                    }
                    done.Add(vidpid);

                    MsiCache c;
                    if (!msiCache.TryGetValue(lp, out c) || DateTime.Now - c.At > MsiInterval)
                    {
                        var fresh = QueryMsi(path);
                        if (fresh != null) { fresh.At = DateTime.Now; msiCache[lp] = c = fresh; }
                        else if (c == null) continue; // cevap yok ve önceki değer de yok
                    }

                    var info = new ControllerInfo();
                    info.Id = "msi:" + vidpid;
                    info.Name = MsiName(paths, vidpid);
                    info.Connection = "Kablosuz alıcı";
                    info.Kind = DeviceKind.Mouse;
                    if (c.Asleep) { info.Percent = -1; info.State = ChargeState.Unknown; info.Connection = "Kablosuz alıcı (fare uykuda)"; }
                    else { info.Percent = c.Percent; info.State = c.Charging ? ChargeState.Charging : ChargeState.Discharging; }
                    res.Add(info);
                }
                catch { }
            }
            return res;
        }

        static MsiCache QueryMsi(string path)
        {
            var h = Native.CreateFile(path, Native.GENERIC_READ | Native.GENERIC_WRITE, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (h.IsInvalid) { h.Dispose(); return null; }
            using (var fs = new System.IO.FileStream(h, System.IO.FileAccess.ReadWrite, 65, true))
            {
                foreach (var cmd in new[] { new byte[] { 0x52, 0x97, 5 }, new byte[] { 0x0F, 0x20, 15 } })
                {
                    var req = new byte[65];
                    req[1] = cmd[0]; req[2] = cmd[1];
                    try { fs.Write(req, 0, 65); } catch { return null; }
                    var deadline = DateTime.Now.AddMilliseconds(800);
                    bool rejected = false;
                    while (DateTime.Now < deadline)
                    {
                        var buf = new byte[65];
                        var ar = fs.BeginRead(buf, 0, 65, null, null);
                        int wait = Math.Max(1, (int)(deadline - DateTime.Now).TotalMilliseconds);
                        if (!ar.AsyncWaitHandle.WaitOne(wait)) { return null; } // kapanınca bekleyen okuma iptal olur
                        int n = fs.EndRead(ar);
                        if (n < 16) continue;
                        if (buf[1] == 0xFF && buf[2] == 0xAA && buf[5] == cmd[0] && buf[6] == cmd[1]) { rejected = true; break; }
                        if (buf[1] == cmd[0] && buf[2] == cmd[1])
                        {
                            int v = buf[cmd[2]];
                            var r = new MsiCache();
                            r.Charging = (v & 0x80) != 0;
                            r.Percent = Math.Min(100, v & 0x7F);
                            r.Asleep = r.Percent == 0 && !r.Charging; // MSI: uykudaki fare 0 bildirir
                            return r;
                        }
                    }
                    if (!rejected) return null;
                }
            }
            return null;
        }

        static string MsiName(List<string> paths, string vidpid)
        {
            if (vidpid.EndsWith("0d5b") || vidpid.EndsWith("0d5c")) return "MSI Clutch GM51 Wireless";
            if (vidpid.EndsWith("0d3c") || vidpid.EndsWith("0d3b")) return "MSI Clutch GM31 Wireless";
            if (vidpid.EndsWith("9e22")) return "MSI Versa 300 Elite Wireless";
            // Diğerleri: farenin kendi adını (seri numarası olmayan) ürün adından al
            foreach (var p in paths)
            {
                if (ExtractVidPid(p.ToLowerInvariant()) != vidpid) continue;
                using (var h = Native.CreateFile(p, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero))
                {
                    if (h.IsInvalid) continue;
                    string n = ProductName(h);
                    if (n != null && n.IndexOf(' ') > 0) return n;
                }
            }
            return "MSI fare";
        }

        // ---------------------------------------------------------- Bu bilgisayarın pili (dizüstü)
        static ControllerInfo ReadComputer()
        {
            var ps = SystemInformation.PowerStatus;
            if ((ps.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0 || ps.BatteryChargeStatus == BatteryChargeStatus.Unknown) return null;
            if (ps.BatteryLifePercent < 0 || ps.BatteryLifePercent > 1) return null;
            var c = new ControllerInfo();
            c.Id = "pc";
            c.Name = "Bu bilgisayar";
            c.Connection = "Dahili pil";
            c.Kind = DeviceKind.Computer;
            c.Percent = (int)Math.Round(ps.BatteryLifePercent * 100);
            if (ps.PowerLineStatus == PowerLineStatus.Online)
                c.State = (ps.BatteryChargeStatus & BatteryChargeStatus.Charging) != 0 ? ChargeState.Charging : (c.Percent >= 100 ? ChargeState.Full : ChargeState.PluggedIn);
            else
            {
                c.State = ChargeState.Discharging;
                int s = ps.BatteryLifeRemaining;
                if (s > 0) { int h = s / 3600, m = (s % 3600) / 60; c.OsEstimate = h > 0 ? "~" + h + " sa " + m + " dk" : "~" + m + " dk"; }
            }
            return c;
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
        public string TrayDevice = "";                                           // "" = otomatik (pili en düşük cihaz)
        public Dictionary<string, string> HiddenDevices = new Dictionary<string, string>(); // anahtar -> ad

        public bool IsShown(string key) { return !HiddenDevices.ContainsKey(key); }

        public void SetShown(string key, string name, bool shown)
        {
            if (shown) HiddenDevices.Remove(key);
            else HiddenDevices[key] = name;
        }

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
                        s.TrayDevice = (k.GetValue("TrayDevice") as string) ?? "";
                        var hidden = k.GetValue("HiddenDevices") as string[];
                        if (hidden != null)
                            foreach (var line in hidden)
                            {
                                int tab = line.IndexOf('\t');
                                if (tab > 0) s.HiddenDevices[line.Substring(0, tab)] = line.Substring(tab + 1);
                            }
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
                    k.SetValue("TrayDevice", TrayDevice ?? "", RegistryValueKind.String);
                    var lines = new List<string>();
                    foreach (var kv in HiddenDevices) lines.Add(kv.Key + "\t" + kv.Value);
                    k.SetValue("HiddenDevices", lines.ToArray(), RegistryValueKind.MultiString);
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
                    g.DrawString("Pil bilgisi veren cihaz bulunamadı", f1, wb, r.X + S(24), r.Y + S(36));
                    g.DrawString("Oyun kolu, Bluetooth fare/klavye/kulaklık ya da kablosuz alıcılı\nbir cihaz bağlayın. Birkaç saniye içinde burada görünür.", f2, gb, r.X + S(24), r.Y + S(80));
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
                string badgeText = c.KindText + "  ·  " + c.Connection;
                var bsz = g.MeasureString(badgeText, badgeF);
                var badge = new RectangleF(tx, r.Y + S(52), bsz.Width + S(14), S(22));
                using (var p = Ui.Round(badge, S(11))) using (var bb = new SolidBrush(Color.FromArgb(62, 62, 62))) g.FillPath(bb, p);
                g.DrawString(badgeText, badgeF, white, badge.X + S(7), badge.Y + (badge.Height - bsz.Height) / 2);
                g.DrawString(c.StateText, subF, gray, badge.Right + S(10), badge.Y + S(1));

                string est = c.OsEstimate ?? (hist != null ? hist.Estimate(c) : null);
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

            exit = new Button();
            exit.Text = "Programdan çık";
            exit.FlatStyle = FlatStyle.Flat;
            exit.FlatAppearance.BorderColor = Color.FromArgb(232, 72, 72);
            exit.ForeColor = Color.FromArgb(240, 110, 110);
            exit.BackColor = Color.FromArgb(32, 32, 32);
            exit.Font = new Font("Segoe UI Semibold", 9.5f);
            exit.Size = new Size(S(150), S(34));
            exit.Cursor = Cursors.Hand;
            exit.Click += delegate { if (ExitRequested != null) ExitRequested(this, EventArgs.Empty); };
            Controls.Add(exit);

            settings = s;
            devicesTop = y;
            RebuildDevices();
        }

        // ---------------------------------------------------------- Cihaz seçimi (dinamik bölüm)
        readonly Settings settings;
        readonly Button exit;
        readonly List<Control> dynamicControls = new List<Control>();
        List<ControllerInfo> devices = new List<ControllerInfo>();
        int devicesTop;
        string signature = "";
        bool rebuildQueued;

        // Ana pencere her okumada çağırır; cihaz listesi değiştiyse bölüm yeniden kurulur
        public void SetDevices(List<ControllerInfo> all)
        {
            devices = all;
            string sig = Signature();
            if (sig == signature || rebuildQueued) return;
            rebuildQueued = true;
            // Bir anahtarın kendi tıklama olayı içinden kontrolleri silmemek için ertele
            if (IsHandleCreated) BeginInvoke(new Action(RebuildDevices)); else RebuildDevices();
        }

        string Signature()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in devices) sb.Append(c.Id).Append('|').Append(c.Name).Append(';');
            sb.Append('#');
            foreach (var kv in settings.HiddenDevices) sb.Append(kv.Key).Append(';');
            return sb.ToString();
        }

        void RebuildDevices()
        {
            rebuildQueued = false;
            signature = Signature();
            int scroll = AutoScrollPosition.Y;
            SuspendLayout();
            foreach (var c in dynamicControls) { Controls.Remove(c); c.Dispose(); }
            dynamicControls.Clear();
            y = devicesTop;

            // Tepsi simgesi seçimi
            var combo = new ComboBox();
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.FlatStyle = FlatStyle.Flat;
            combo.BackColor = Color.FromArgb(55, 55, 55);
            combo.ForeColor = Color.White;
            combo.Font = new Font("Segoe UI", 9.5f);
            combo.Width = S(190);
            var keys = new List<string>();
            combo.Items.Add("Otomatik (pili en düşük)");
            keys.Add("");
            foreach (var c in devices)
            {
                if (!settings.IsShown(c.Id)) continue;
                combo.Items.Add(c.Name);
                keys.Add(c.Id);
            }
            int sel = keys.IndexOf(settings.TrayDevice ?? "");
            if (sel < 0 && !string.IsNullOrEmpty(settings.TrayDevice)) { combo.Items.Add("(bağlı değil) seçili cihaz"); keys.Add(settings.TrayDevice); sel = keys.Count - 1; }
            combo.SelectedIndex = Math.Max(0, sel);
            combo.SelectedIndexChanged += delegate
            {
                if (combo.SelectedIndex >= 0) { settings.TrayDevice = keys[combo.SelectedIndex]; Fire(); }
            };
            dynamicControls.Add(AddRow("Tepsi simgesi", "Görev çubuğundaki simgede hangi cihazın pili görünsün.", combo));

            // Bölüm başlığı
            var head = new Label();
            head.Text = "Gösterilecek cihazlar";
            head.AutoSize = true;
            head.ForeColor = Color.White;
            head.Font = new Font("Segoe UI Semibold", 12f);
            head.Location = new Point(S(20), y + S(6) + scroll);
            Controls.Add(head); dynamicControls.Add(head);
            var sub = new Label();
            sub.Text = "Kapattığınız cihazlar listelerde, tepside ve bildirimlerde görünmez.";
            sub.AutoSize = true;
            sub.ForeColor = Color.FromArgb(160, 160, 160);
            sub.Font = new Font("Segoe UI", 9f);
            sub.Location = new Point(S(21), y + S(34) + scroll);
            Controls.Add(sub); dynamicControls.Add(sub);
            y += S(64);

            var listed = new HashSet<string>();
            foreach (var c in devices)
            {
                if (!listed.Add(c.Id)) continue;
                var dev = c;
                var tg = MakeToggle(settings.IsShown(dev.Id));
                tg.CheckedChanged += delegate { settings.SetShown(dev.Id, dev.Name, tg.Checked); Fire(); };
                string desc = dev.KindText + "  ·  " + dev.Connection;
                dynamicControls.Add(AddRow(dev.Name, desc, tg));
            }
            // Gizlenmiş ama şu an bağlı olmayan cihazlar (yeniden açılabilsin diye)
            foreach (var kv in settings.HiddenDevices)
            {
                if (listed.Contains(kv.Key)) continue;
                string key = kv.Key, name = kv.Value;
                var tg = MakeToggle(false);
                tg.CheckedChanged += delegate { settings.SetShown(key, name, tg.Checked); Fire(); };
                dynamicControls.Add(AddRow(name, "Şu an bağlı değil  ·  gizli", tg));
            }
            if (devices.Count == 0 && settings.HiddenDevices.Count == 0)
            {
                var none = new Label();
                none.Text = "Henüz pil bilgisi veren bir cihaz bulunamadı.";
                none.AutoSize = true;
                none.ForeColor = Color.FromArgb(160, 160, 160);
                none.Font = new Font("Segoe UI", 9.5f);
                none.Location = new Point(S(21), y + scroll);
                Controls.Add(none); dynamicControls.Add(none);
                y += S(34);
            }

            exit.Location = new Point(S(20), y + S(10) + scroll);
            var spacer = new Panel();
            spacer.Bounds = new Rectangle(0, y + S(60) + scroll, 1, 1);
            Controls.Add(spacer); dynamicControls.Add(spacer);
            ResumeLayout();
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

        Panel AddRow(string title, string desc, Control ctl)
        {
            var card = new Panel();
            card.BackColor = Color.FromArgb(42, 42, 42);
            card.Bounds = new Rectangle(S(20), y + AutoScrollPosition.Y, ClientSize.Width - S(40), S(68));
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
            // Uzun cihaz adları sağdaki kontrolün altına taşmasın
            t.AutoSize = false; t.AutoEllipsis = true;
            t.Size = new Size(Math.Max(S(80), card.Width - S(40) - ctl.Width), S(24));
            t.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            card.Controls.Add(t); card.Controls.Add(d); card.Controls.Add(ctl);
            Controls.Add(card);
            y += S(78);
            return card;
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
                    g.DrawString("Oyun kollarınızın ve cihazlarınızın pil durumu", sf, gb, S(22), S(48));
                    g.DrawLine(lp, 0, header.Height - 1, header.Width, header.Height - 1);
                }
            };
            navC = new NavButton(); navC.Text = "Cihazlar"; navC.Bounds = new Rectangle(S(10), S(72), S(90), S(36));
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

        public void SetData(List<ControllerInfo> shown, List<ControllerInfo> all, History h)
        {
            cview.SetData(shown, h);
            sview.SetDevices(all);
        }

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
                g.DrawString("Cihazlar", title, white, pad - S(2), S(14));
                int y = S(52);
                int w = Width - pad * 2;

                if (items.Count == 0)
                {
                    using (var p = Ui.Round(new RectangleF(pad, y, w, S(74)), S(8))) g.FillPath(card, p);
                    g.DrawString("Pil bilgisi veren cihaz yok", nameF, white, pad + S(12), y + S(14));
                    g.DrawString("Kol ya da kablosuz bir cihaz bağlayın.", subF, gray, pad + S(12), y + S(40));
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
    // Cihaz takılana kadar program hiçbir şey okumaz; Windows bir cihazın (USB, Bluetooth, kablosuz alıcı)
    // takıldığını ya da çıkarıldığını bildirince uyanır. Dizüstü pili değişince de güç bildirimi gelir.
    class DeviceWatcher : NativeWindow, IDisposable
    {
        public event EventHandler DeviceChanged;
        public event EventHandler PowerChanged;
        readonly List<IntPtr> regs = new List<IntPtr>();

        public DeviceWatcher()
        {
            CreateHandle(new CreateParams());
            Register(Guid.Empty, 4); // DEVICE_NOTIFY_ALL_INTERFACE_CLASSES: kulaklık gibi HID olmayan cihazlar da
        }

        void Register(Guid g) { Register(g, 0); }

        void Register(Guid g, int flags)
        {
            // DEV_BROADCAST_DEVICEINTERFACE: size, devicetype, reserved, classguid, name[1]
            IntPtr buf = Marshal.AllocHGlobal(32);
            try
            {
                for (int i = 0; i < 32; i++) Marshal.WriteByte(buf, i, 0);
                Marshal.WriteInt32(buf, 0, 32);
                Marshal.WriteInt32(buf, 4, 5); // DBT_DEVTYP_DEVICEINTERFACE
                Marshal.StructureToPtr(g, new IntPtr(buf.ToInt64() + 12), false);
                IntPtr h = Native.RegisterDeviceNotification(Handle, buf, flags);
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
            else if (m.Msg == 0x218 && m.WParam.ToInt64() == 0xA && PowerChanged != null) // WM_POWERBROADCAST / PBT_APMPOWERSTATUSCHANGE
                PowerChanged(this, EventArgs.Empty);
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
            watcher.DeviceChanged += delegate { BatteryReader.Invalidate(); scansLeft = 3; scanTimer.Stop(); scanTimer.Start(); };
            watcher.PowerChanged += delegate { Poll(); };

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
            var shown = new List<ControllerInfo>();
            foreach (var c in last) if (settings.IsShown(c.Id)) shown.Add(c);
            details.SetData(shown);
            details.ShowNearTray();
        }

        void ShowMain()
        {
            if (main == null)
            {
                main = new MainForm(settings, delegate { OnSettingsChanged(); }, delegate { ExitThread(); });
                var shown = new List<ControllerInfo>();
                foreach (var c in last) if (settings.IsShown(c.Id)) shown.Add(c);
                main.SetData(shown, last, history);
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
            ApplyView(); // gizlenen/gösterilen cihazlar ve tepsi seçimi hemen yansısın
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

        void Apply(List<ControllerInfo> all)
        {
            last = all;
            var now = DateTime.Now;
            foreach (var c in all) history.Add(c, now);
            ApplyView();

            // Dış cihaz (kol, fare...) varsa düzenli oku, yoksa uykuya geç.
            // Yeni cihaz takılınca DeviceWatcher, dizüstü pili değişince Windows'un güç bildirimi uyandırır.
            bool external = false;
            foreach (var c in all) if (c.Kind != DeviceKind.Computer) { external = true; break; }
            if (external)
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

        // Kullanıcının seçtiği cihazlara göre simgeyi, listeleri ve uyarıları günceller
        void ApplyView()
        {
            var all = last;
            var list = new List<ControllerInfo>();
            foreach (var c in all) if (settings.IsShown(c.Id)) list.Add(c);

            ControllerInfo pick = null;
            if (!string.IsNullOrEmpty(settings.TrayDevice))
                foreach (var c in list) if (c.Id == settings.TrayDevice) { pick = c; break; }
            if (pick == null)
            {
                // Otomatik: pili en düşük dış cihaz; yoksa bilgisayarın kendisi
                foreach (var c in list)
                    if (c.HasBattery && c.Kind != DeviceKind.Computer && (pick == null || c.Percent < pick.Percent)) pick = c;
                if (pick == null) foreach (var c in list) if (c.Kind != DeviceKind.Computer) { pick = c; break; }
                if (pick == null && list.Count > 0) pick = list[0];
            }
            SetIcon(pick);

            string tip;
            if (list.Count == 0) tip = "Kol Pili - cihaz yok";
            else
            {
                var parts = new List<string>();
                foreach (var c in list) parts.Add(c.Name + ": " + c.ValueText);
                tip = string.Join("\n", parts.ToArray());
            }
            if (tip.Length > 63) tip = tip.Substring(0, 60) + "...";
            if (tray.Text != tip) tray.Text = tip;

            if (details != null) details.SetData(list);
            if (main != null) main.SetData(list, all, history);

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
                        tray.ShowBalloonTip(5000, "Pil azaldı", c.Name + ": " + c.ValueText + " kaldı. Şarja takmayı unutmayın.", ToolTipIcon.Warning);
                }
                else if (!low && (c.Percent > th + 5 || c.State != ChargeState.Discharging)) warned.Remove(c.Id);
            }
            warned.RemoveWhere(id => !present.Contains(id));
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
