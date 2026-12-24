// What the pages read from Windows and change in it.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Windows.Devices.Radios;

static class Reg
{
    static void Split(string path, out RegistryKey root, out string sub)
    {
        root = path.StartsWith("HKLM\\") ? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64) : Registry.CurrentUser; sub = path.Substring(5);
    }
    public static object Get(string path, string name, object def = null)
    {
        RegistryKey r; string s; Split(path, out r, out s);
        try { using (var k = r.OpenSubKey(s)) return k == null ? def : k.GetValue(name, def); }
        catch (SecurityException) { return def; } catch (UnauthorizedAccessException) { return def; }
    }
    public static int Int(string path, string name, int def) { var v = Get(path, name); int i; return v is int ? (int)v : v is string && int.TryParse((string)v, out i) ? i : def; }
    public static string Str(string path, string name, string def = "") { var v = Get(path, name); return v == null ? def : v.ToString(); }
    public static void Set(string path, string name, object value)
    {
        RegistryKey r; string s; Split(path, out r, out s);
        using (var k = r.CreateSubKey(s)) k.SetValue(name, value, value is int ? RegistryValueKind.DWord : value is byte[] ? RegistryValueKind.Binary : RegistryValueKind.String);
    }
    public static string[] Keys(string path)
    {
        RegistryKey r; string s; Split(path, out r, out s);
        try { using (var k = r.OpenSubKey(s)) return k == null ? new string[0] : k.GetSubKeyNames(); } catch (SecurityException) { return new string[0]; }
    }
    public static string[] Names(string path)
    {
        RegistryKey r; string s; Split(path, out r, out s);
        using (var k = r.OpenSubKey(s)) return k == null ? new string[0] : k.GetValueNames();
    }
}

// The dock's own settings. Changes are kept for this user; the dock watches the key.
static class Dock
{
    const string Mine = @"HKCU\Software\MacamMac", Hawk = @"HKLM\SOFTWARE\Windhawk\Engine\Mods\local@macos-tahoe-dock\Settings";
    public static int Get(string name, int def) { return Reg.Int(Mine, name, Reg.Int(Hawk, name, def)); }
    public static bool On(string name, bool def = true) { return Get(name, def ? 1 : 0) != 0; }
    public static void Set(string name, int v) { Reg.Set(Mine, name, v); }
}

class Net { public string Ssid; public byte[] Raw; public int Signal, Auth, Cipher; public bool Secure, Connected; public string Profile; }

static class Wifi
{
    [DllImport("wlanapi")] static extern int WlanOpenHandle(int ver, IntPtr r, out int neg, out IntPtr h);
    [DllImport("wlanapi")] static extern int WlanCloseHandle(IntPtr h, IntPtr r);
    [DllImport("wlanapi")] static extern int WlanEnumInterfaces(IntPtr h, IntPtr r, out IntPtr list);
    [DllImport("wlanapi")] static extern void WlanFreeMemory(IntPtr p);
    [DllImport("wlanapi")] static extern int WlanScan(IntPtr h, ref Guid i, IntPtr s, IntPtr d, IntPtr r);
    [DllImport("wlanapi")] static extern int WlanGetAvailableNetworkList(IntPtr h, ref Guid i, int f, IntPtr r, out IntPtr list);
    [DllImport("wlanapi")] static extern int WlanDisconnect(IntPtr h, ref Guid i, IntPtr r);
    [DllImport("wlanapi", CharSet = CharSet.Unicode)] static extern int WlanDeleteProfile(IntPtr h, ref Guid i, string name, IntPtr r);
    [DllImport("wlanapi", CharSet = CharSet.Unicode)] static extern int WlanSetProfile(IntPtr h, ref Guid i, int f, string xml, string sec, bool over, IntPtr r, out int why);
    [DllImport("wlanapi")] static extern int WlanGetProfileList(IntPtr h, ref Guid i, IntPtr r, out IntPtr list);
    [DllImport("wlanapi")] static extern int WlanConnect(IntPtr h, ref Guid i, ref Conn c, IntPtr r);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Conn { public int mode; [MarshalAs(UnmanagedType.LPWStr)] public string profile; public IntPtr ssid, bss; public int type, flags; }

    static R With<R>(Func<IntPtr, Guid, R> f)
    {
        int n; IntPtr h, l; Chk(WlanOpenHandle(2, IntPtr.Zero, out n, out h));
        try
        {
            Chk(WlanEnumInterfaces(h, IntPtr.Zero, out l));
            try
            {
                if (Marshal.ReadInt32(l) == 0) throw new Exception("No Wi-Fi adapter was found.");
                return f(h, (Guid)Marshal.PtrToStructure(l + 8, typeof(Guid)));
            }
            finally { WlanFreeMemory(l); }
        }
        finally { WlanCloseHandle(h, IntPtr.Zero); }
    }
    static void Chk(int e) { if (e == 5) throw new Exception("Windows hides Wi-Fi networks while Location is off for apps."); if (e != 0) throw new Win32Exception(e); }

    public static void Scan() { With((h, g) => WlanScan(h, ref g, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero)); }
    public static List<Net> List()
    {
        return With((h, g) =>
        {
            IntPtr l; Chk(WlanGetAvailableNetworkList(h, ref g, 0, IntPtr.Zero, out l)); var r = new Dictionary<string, Net>();
            try
            {
                int n = Marshal.ReadInt32(l);
                for (int i = 0; i < n; i++)   // WLAN_AVAILABLE_NETWORK is 628 bytes.
                {
                    var p = l + 8 + 628 * i; int len = Math.Min(32, Marshal.ReadInt32(p, 512)); if (len == 0) continue;
                    var raw = new byte[len]; Marshal.Copy(p + 516, raw, 0, len); var id = Encoding.UTF8.GetString(raw);
                    Net x; if (!r.TryGetValue(id, out x)) r[id] = x = new Net { Ssid = id, Raw = raw };
                    x.Signal = Math.Max(x.Signal, Marshal.ReadInt32(p, 604)); x.Secure = Marshal.ReadInt32(p, 608) != 0;
                    x.Auth = Marshal.ReadInt32(p, 612); x.Cipher = Marshal.ReadInt32(p, 616); x.Connected |= (Marshal.ReadInt32(p, 620) & 1) != 0;
                    var prof = Marshal.PtrToStringUni(p); if (prof != "") x.Profile = prof;
                }
            }
            finally { WlanFreeMemory(l); }
            return r.Values.OrderByDescending(x => x.Connected).ThenByDescending(x => x.Signal).ToList();
        });
    }
    public static List<string> Known()
    {
        return With((h, g) =>
        {
            IntPtr l; Chk(WlanGetProfileList(h, ref g, IntPtr.Zero, out l)); var r = new List<string>();
            try { int n = Marshal.ReadInt32(l); for (int i = 0; i < n; i++) r.Add(Marshal.PtrToStringUni(l + 8 + 516 * i)); } finally { WlanFreeMemory(l); }
            return r;
        });
    }
    public static void Disconnect() { With((h, g) => { Chk(WlanDisconnect(h, ref g, IntPtr.Zero)); return 0; }); }
    public static void Forget(string name) { With((h, g) => { Chk(WlanDeleteProfile(h, ref g, name, IntPtr.Zero)); return 0; }); }
    public static void Join(Net n, string pass)
    {
        With((h, g) =>
        {
            var prof = n.Profile;
            if (prof == null)
            {
                string auth = !n.Secure ? "open" : n.Auth == 9 ? "WPA3SAE" : n.Auth == 4 ? "WPAPSK" : n.Auth == 7 ? "WPA2PSK" : null;
                if (auth == null) throw new Exception("This kind of network can only be joined from Windows Settings.");
                var e = SecurityElement.Escape(n.Ssid); int why;
                var xml = "<?xml version=\"1.0\"?><WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\"><name>" + e + "</name><SSIDConfig><SSID><hex>" +
                    BitConverter.ToString(n.Raw).Replace("-", "") + "</hex><name>" + e + "</name></SSID></SSIDConfig><connectionType>ESS</connectionType><connectionMode>auto</connectionMode><MSM><security><authEncryption><authentication>" +
                    auth + "</authentication><encryption>" + (!n.Secure ? "none" : n.Cipher == 2 ? "TKIP" : "AES") + "</encryption><useOneX>false</useOneX></authEncryption>" +
                    (n.Secure ? "<sharedKey><keyType>passPhrase</keyType><protected>false</protected><keyMaterial>" + SecurityElement.Escape(pass) + "</keyMaterial></sharedKey>" : "") + "</security></MSM></WLANProfile>";
                Chk(WlanSetProfile(h, ref g, 0, xml, null, true, IntPtr.Zero, out why)); prof = n.Ssid;
            }
            var c = new Conn { mode = 0, profile = prof, type = 1 }; Chk(WlanConnect(h, ref g, ref c, IntPtr.Zero)); return 0;
        });
    }
}

static class RadioSwitch
{
    static T Wait<T>(global::Windows.Foundation.IAsyncOperation<T> op) { while (op.Status == global::Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(5); return op.GetResults(); }
    static Radio Find(RadioKind k) { return Wait(Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == k); }
    public static bool? State(RadioKind k) { var r = Find(k); return r == null ? (bool?)null : r.State == RadioState.On; }
    public static void Set(RadioKind k, bool on)
    {
        Wait(Radio.RequestAccessAsync()); var s = Wait(Find(k).SetStateAsync(on ? RadioState.On : RadioState.Off));
        if (s != RadioAccessStatus.Allowed) throw new Exception("Windows doesn't let apps switch this on or off (" + s + ").");
    }
}

class BtDev { public string Name; public bool Connected; public long Addr; public int Cls; }
static class Bt
{
    [StructLayout(LayoutKind.Sequential)] struct Params { public int size, auth, rem, unk, conn, inq; public byte timeout; public IntPtr radio; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Info { public int size; public long addr; public int cls, connected, remembered, auth; public long a, b, c, d; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string name; }
    [DllImport("bluetoothapis")] static extern IntPtr BluetoothFindFirstDevice(ref Params p, ref Info i);
    [DllImport("bluetoothapis")] static extern bool BluetoothFindNextDevice(IntPtr h, ref Info i);
    [DllImport("bluetoothapis")] static extern bool BluetoothFindDeviceClose(IntPtr h);
    [DllImport("bluetoothapis")] static extern int BluetoothRemoveDevice(ref long addr);
    public static List<BtDev> List()
    {
        var r = new List<BtDev>(); var p = new Params { auth = 1, rem = 1, conn = 1 }; p.size = Marshal.SizeOf(p);
        var i = new Info(); i.size = Marshal.SizeOf(i); var h = BluetoothFindFirstDevice(ref p, ref i);
        if (h == IntPtr.Zero) return r;
        do r.Add(new BtDev { Name = i.name, Connected = i.connected != 0, Addr = i.addr, Cls = i.cls }); while (BluetoothFindNextDevice(h, ref i));
        BluetoothFindDeviceClose(h); return r.OrderByDescending(d => d.Connected).ToList();
    }
    public static void Remove(long a) { int e = BluetoothRemoveDevice(ref a); if (e != 0) throw new Win32Exception(e); }
}

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMEnum { void EnumAudioEndpoints(int flow, int state, out IMMCol c); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDev d); }
[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMCol { void GetCount(out int n); void Item(int i, out IMMDev d); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDev { void Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); void OpenPropertyStore(int mode, out IProps p); void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
[StructLayout(LayoutKind.Sequential)] struct PKey { public Guid g; public int pid; }
[StructLayout(LayoutKind.Explicit, Size = 24)] struct PVar { [FieldOffset(0)] public short vt; [FieldOffset(8)] public IntPtr p; }
[ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IProps { void GetCount(out int n); void GetAt(int i, out PKey k); void GetValue(ref PKey k, out PVar v); }
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IVol
{
    void A(IntPtr p); void B(IntPtr p); void C(out int n); void D(float f, IntPtr g); void SetScalar(float f, IntPtr g); void E(out float f); void GetScalar(out float f);
    void F(int c, float f, IntPtr g); void G(int c, float f, IntPtr g); void H(int c, out float f); void I(int c, out float f); void SetMute(int m, IntPtr g); void GetMute(out int m);
}
[ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPolicy { void U0(); void U1(); void U2(); void U3(); void U4(); void U5(); void U6(); void U7(); void U8(); void U9(); [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role); }
[ComImport, Guid("6bff4732-81ec-4ffb-ae67-b6c1bc29631f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IQuiet { void GetProfile([MarshalAs(UnmanagedType.LPWStr)] out string id); void SetProfile([MarshalAs(UnmanagedType.LPWStr)] string id); }

class SndDev { public string Id, Name; public bool Current; }
static class Snd   // flow: 0 output, 1 input.
{
    static object New(string clsid) { return Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(clsid))); }
    static IMMEnum En() { return (IMMEnum)New("BCDE0395-E52F-467C-8E3D-C4579291692E"); }
    public static IMMDev Def(int flow) { IMMDev d; return En().GetDefaultAudioEndpoint(flow, 1, out d) == 0 ? d : null; }
    static IVol Vol(int flow) { var d = Def(flow); if (d == null) return null; object o; var g = typeof(IVol).GUID; d.Activate(ref g, 23, IntPtr.Zero, out o); return (IVol)o; }
    public static List<SndDev> List(int flow)
    {
        var r = new List<SndDev>(); IMMCol c; En().EnumAudioEndpoints(flow, 1, out c); int n; c.GetCount(out n); string cur = "", id; var def = Def(flow); if (def != null) def.GetId(out cur);
        for (int i = 0; i < n; i++)
        {
            IMMDev d; c.Item(i, out d); d.GetId(out id); IProps p; d.OpenPropertyStore(0, out p); PVar v;
            var k = new PKey { g = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 }; p.GetValue(ref k, out v);
            r.Add(new SndDev { Id = id, Name = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : "Device", Current = id == cur }); if (v.vt == 31) Marshal.FreeCoTaskMem(v.p);
        }
        return r;
    }
    public static void Use(string id) { var p = (IPolicy)New("870af99c-171d-4f9e-af0d-e63df40c2bc9"); for (int r = 0; r < 3; r++) Marshal.ThrowExceptionForHR(p.SetDefaultEndpoint(id, r)); }
    public static double Get(int flow) { var v = Vol(flow); if (v == null) return -1; float f; v.GetScalar(out f); return f; }
    public static void Set(int flow, double x) { Vol(flow).SetScalar((float)x, IntPtr.Zero); }
    public static bool Muted(int flow) { var v = Vol(flow); if (v == null) return false; int m; v.GetMute(out m); return m != 0; }
    public static void Mute(int flow, bool m) { Vol(flow).SetMute(m ? 1 : 0, IntPtr.Zero); }
    static IQuiet Q() { return (IQuiet)New("f53321fa-34f8-4b7f-b9a3-361877cb94cf"); }
    public static bool Focus { get { string s; Q().GetProfile(out s); return s != "Microsoft.QuietHoursProfile.Unrestricted"; } set { Q().SetProfile("Microsoft.QuietHoursProfile." + (value ? "PriorityOnly" : "Unrestricted")); } }
}

static class Power
{
    [DllImport("powrprof")] static extern int PowerEnumerate(IntPtr r, IntPtr s, IntPtr g, int what, int i, byte[] buf, ref int size);
    [DllImport("powrprof")] static extern int PowerGetActiveScheme(IntPtr r, out IntPtr g);
    [DllImport("powrprof")] static extern int PowerSetActiveScheme(IntPtr r, ref Guid g);
    [DllImport("powrprof")] static extern int PowerReadFriendlyName(IntPtr r, ref Guid s, IntPtr g, IntPtr x, byte[] buf, ref int size);
    [DllImport("powrprof")] static extern int PowerReadACValueIndex(IntPtr r, ref Guid s, ref Guid sub, ref Guid x, out int v);
    [DllImport("powrprof")] static extern int PowerReadDCValueIndex(IntPtr r, ref Guid s, ref Guid sub, ref Guid x, out int v);
    [DllImport("powrprof")] static extern int PowerWriteACValueIndex(IntPtr r, ref Guid s, ref Guid sub, ref Guid x, int v);
    [DllImport("powrprof")] static extern int PowerWriteDCValueIndex(IntPtr r, ref Guid s, ref Guid sub, ref Guid x, int v);
    [DllImport("kernel32")] static extern IntPtr LocalFree(IntPtr p);
    static readonly Guid Video = new Guid("7516b95f-f776-4464-8c53-06167f40cc99"), Sleep = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20");
    public static readonly Guid Bright = new Guid("aded5e82-b909-4619-9949-f5d71dac0bcb"), ScreenOff = new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e"), SleepAfter = new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da");
    static Guid Sub(Guid x) { return x == SleepAfter ? Sleep : Video; }
    static void Do(int e) { if (e != 0) throw new Win32Exception(e); }
    public static Guid Active
    {
        get { IntPtr p; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return Guid.Empty; var g = (Guid)Marshal.PtrToStructure(p, typeof(Guid)); LocalFree(p); return g; }
        set { Do(PowerSetActiveScheme(IntPtr.Zero, ref value)); }
    }
    public static List<KeyValuePair<Guid, string>> Plans()
    {
        var r = new List<KeyValuePair<Guid, string>>(); var b = new byte[16];
        for (int i = 0; ; i++)
        {
            int n = 16; if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, b, ref n) != 0) return r;
            var g = new Guid(b); var nm = new byte[1024]; n = 1024; PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, nm, ref n);
            r.Add(new KeyValuePair<Guid, string>(g, Encoding.Unicode.GetString(nm, 0, Math.Max(0, n - 2)).TrimEnd('\0')));
        }
    }
    public static bool OnAc { get { return System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Offline; } }
    public static int Read(Guid x, bool ac)
    {
        var s = Active; var u = Sub(x); int v;
        return (ac ? PowerReadACValueIndex(IntPtr.Zero, ref s, ref u, ref x, out v) : PowerReadDCValueIndex(IntPtr.Zero, ref s, ref u, ref x, out v)) == 0 ? v : -1;
    }
    public static void Write(Guid x, bool ac, int v)
    {
        var s = Active; var u = Sub(x);
        Do(ac ? PowerWriteACValueIndex(IntPtr.Zero, ref s, ref u, ref x, v) : PowerWriteDCValueIndex(IntPtr.Zero, ref s, ref u, ref x, v)); Active = s;
    }
}

static class Scr
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct Mode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dev; public short a, b, size, extra; public int fields, x, y, orient, fixedOut; public short c, d, e, f, g;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string form; public short h; public int bpp, w, ht, flags, hz, i, j, k, l, m, n, o, p;
    }
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string dev, int i, ref Mode m);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string dev, ref Mode m, IntPtr h, int flags, IntPtr p);
    static Mode New() { var m = new Mode(); m.size = (short)Marshal.SizeOf(m); return m; }
    public static Mode Now { get { var m = New(); EnumDisplaySettingsW(null, -1, ref m); return m; } }
    public static List<Mode> All() { var r = new List<Mode>(); var m = New(); for (int i = 0; EnumDisplaySettingsW(null, i, ref m); i++) if (m.bpp == 32) r.Add(m); return r; }
    // keep: also after the next start. Otherwise only until then, so a bad mode never sticks.
    public static void Set(Mode m, bool keep) { m.fields = 0x580000; int e = ChangeDisplaySettingsExW(null, ref m, IntPtr.Zero, keep ? 1 : 0, IntPtr.Zero); if (e != 0) throw new Exception("The display doesn't accept this size (" + e + ")."); }
}

static class Win
{
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool SystemParametersInfoW(int a, int u, string p, int f);
    [DllImport("user32", SetLastError = true)] public static extern bool SystemParametersInfoW(int a, int u, IntPtr p, int f);
    [DllImport("user32", SetLastError = true)] public static extern bool SystemParametersInfoW(int a, int u, ref int p, int f);
    [DllImport("user32", SetLastError = true)] public static extern bool SystemParametersInfoW(int a, int u, int[] p, int f);
    [DllImport("user32", SetLastError = true)] static extern bool SystemParametersInfoW(int a, int u, ref Touch p, int f);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr h, int m, IntPtr w, string l, int f, int t, out IntPtr r);
    [DllImport("user32")] public static extern bool SetDoubleClickTime(int ms);
    [DllImport("user32")] public static extern bool SwapMouseButton(bool swap);
    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool SetDefaultPrinterW(string n);
    [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBinW(IntPtr h, string root, int f);
    [DllImport("shell32", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string p, IntPtr b, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IFactory f);
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFactory { void GetImage(long size, int flags, out IntPtr bmp); }
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr h);

    public static int Get(int spi) { int v = 0; SystemParametersInfoW(spi, 0, ref v, 0); return v; }
    public static void Ok(bool b) { if (!b) throw new Win32Exception(Marshal.GetLastWin32Error()); }
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowExW(IntPtr p, IntPtr after, string c, string t);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool PostMessageW(IntPtr h, int m, IntPtr w, IntPtr l);
    // Shows or hides the desktop icons now, with the desktop's own "Show desktop icons" command.
    public static void DesktopIcons(bool show)
    {
        IntPtr view = IntPtr.Zero;
        for (IntPtr w = IntPtr.Zero; view == IntPtr.Zero && (w = FindWindowExW(IntPtr.Zero, w, null, null)) != IntPtr.Zero;) view = FindWindowExW(w, IntPtr.Zero, "SHELLDLL_DefView", null);
        var list = FindWindowExW(view, IntPtr.Zero, "SysListView32", null);
        if (list != IntPtr.Zero && IsWindowVisible(list) != show) PostMessageW(view, 0x111, (IntPtr)0x7402, IntPtr.Zero);
    }
    public static void Changed(string what) { IntPtr r; SendMessageTimeoutW((IntPtr)0xFFFF, 0x1A, IntPtr.Zero, what, 2, 1500, out r); }

    // TOUCHPAD_PARAMETERS version 1. on: bit 2 tap, 3 tap and drag, 4 two-finger tap, 5 corner click, 9 reversed scrolling.
    [StructLayout(LayoutKind.Sequential)] public struct Touch { public int ver, contacts, legacy, state, on, sens, speed, feedback, force, zoneW, zoneH; }
    public static bool GetTouch(out Touch t) { t = new Touch { ver = 1 }; return SystemParametersInfoW(0xAE, Marshal.SizeOf(t), ref t, 0); }
    public static void SetTouch(Touch t) { Ok(SystemParametersInfoW(0xAF, Marshal.SizeOf(t), ref t, 3)); }

    // Names of the installed apps, by app id.
    static Dictionary<string, string> apps;
    static readonly object appsLock = new object();   // Two pages may ask at the same time.
    static object GetProp(object o, string name) { return o.GetType().InvokeMember(name, System.Reflection.BindingFlags.GetProperty, null, o, null); }
    static object CallIt(object o, string name, params object[] args) { return o.GetType().InvokeMember(name, System.Reflection.BindingFlags.InvokeMethod, null, o, args); }
    public static Dictionary<string, string> Apps()
    {
        lock (appsLock)
        {
            if (apps != null) return apps;
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); Exception ex = null;
            var t = new System.Threading.Thread(() =>
            {
                object sh = null, ns = null, items = null;   // Keep them all alive while the list is read.
                try
                {
                    sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                    ns = CallIt(sh, "NameSpace", "shell:AppsFolder"); items = CallIt(ns, "Items"); int n = (int)GetProp(items, "Count");
                    for (int i = 0; i < n; i++)
                    {
                        object it = null;
                        try { it = CallIt(items, "Item", i); r[(string)GetProp(it, "Path")] = (string)GetProp(it, "Name"); }
                        finally { if (it != null) Marshal.FinalReleaseComObject(it); }
                    }
                }
                catch (Exception e) { ex = e; }
                finally
                {
                    if (items != null) Marshal.FinalReleaseComObject(items); if (ns != null) Marshal.FinalReleaseComObject(ns); if (sh != null) Marshal.FinalReleaseComObject(sh);
                }
            });
            t.SetApartmentState(System.Threading.ApartmentState.STA); t.Start(); t.Join(); if (ex != null) App.Log(ex); return apps = r;
        }
    }
    static System.Windows.Threading.Dispatcher sta;
    // The icon of an app or file; "look" also allows a small picture of what is in the file.
    public static BitmapSource AppIcon(string path, int px, bool look = false)
    {
        if (System.Threading.Thread.CurrentThread.GetApartmentState() == System.Threading.ApartmentState.STA) return IconNow(path, px, look);
        lock (typeof(Win))   // The shell gives icons only to a thread of its own kind.
            if (sta == null)
            {
                var up = new System.Threading.ManualResetEvent(false);
                var t = new System.Threading.Thread(() => { sta = System.Windows.Threading.Dispatcher.CurrentDispatcher; up.Set(); System.Windows.Threading.Dispatcher.Run(); }) { IsBackground = true };
                t.SetApartmentState(System.Threading.ApartmentState.STA); t.Start(); up.WaitOne();
            }
        return (BitmapSource)sta.Invoke(new Func<BitmapSource>(() => IconNow(path, px, look)));
    }
    static BitmapSource IconNow(string path, int px, bool look)
    {
        IntPtr h = IntPtr.Zero;
        try
        {
            IFactory f; var g = typeof(IFactory).GUID; SHCreateItemFromParsingName(path, IntPtr.Zero, ref g, out f); f.GetImage(((long)px << 32) | (uint)px, look ? 0 : 4, out h);
            // The pixels as they are: WPF's own conversion drops the transparency.
            using (var b = System.Drawing.Image.FromHbitmap(h))
            {
                var d = b.LockBits(new System.Drawing.Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                int w = b.Width * 4; var px4 = new byte[w * b.Height]; for (int y = 0; y < b.Height; y++) Marshal.Copy(IntPtr.Add(d.Scan0, y * d.Stride), px4, y * w, w); b.UnlockBits(d);   // The rows may be stored from the bottom up.
                bool clear = true; for (int i = 3; i < px4.Length && clear; i += 4) clear = px4[i] == 0; if (clear) for (int i = 3; i < px4.Length; i += 4) px4[i] = 255;   // Pictures without transparency leave it empty.
                var r = BitmapSource.Create(b.Width, b.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32, null, px4, w); r.Freeze(); return r;
            }
        }
        catch (Exception e) { if (App.Testing) Console.WriteLine("icon " + path + ": " + e.Message); return null; }
        finally { if (h != IntPtr.Zero) DeleteObject(h); }
    }
    // The picture on the desktop, even when its own file is gone.
    public static string WallFile
    {
        get
        {
            var f = Reg.Str(@"HKCU\Control Panel\Desktop", "WallPaper"); if (System.IO.File.Exists(f)) return f;
            return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
        }
    }
    public static BitmapSource Thumb(string file, int w)
    {
        try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = w; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.UriSource = new Uri(file); b.EndInit(); b.Freeze(); return b; }
        catch (Exception) { return null; }
    }
    public static string Wmi(string q, string prop)
    {
        using (var s = new ManagementObjectSearcher(q)) foreach (ManagementObject o in s.Get()) return Convert.ToString(o[prop]).Trim();
        return "";
    }
    public static string Size(double b) { string[] u = { "bytes", "KB", "MB", "GB", "TB" }; int i = 0; while (b >= 1000 && i < 4) { b /= 1000; i++; } return b.ToString(i > 2 ? "0.##" : "0") + " " + u[i]; }
    public static long FolderSize(string dir)
    {
        long n = 0; var todo = new Stack<string>(); todo.Push(dir);
        while (todo.Count > 0)
        {
            var d = new DirectoryInfo(todo.Pop());
            try { foreach (var e in d.EnumerateFileSystemInfos()) { if ((e.Attributes & FileAttributes.ReparsePoint) != 0) continue; var f = e as FileInfo; if (f != null) n += f.Length; else todo.Push(e.FullName); } }
            catch (UnauthorizedAccessException) { } catch (IOException) { }
        }
        return n;
    }
}
