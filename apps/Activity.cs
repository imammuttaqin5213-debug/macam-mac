// Activity Monitor: what every process uses, and a way to quit it.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("Activity Monitor")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Activity Monitor", x => { var w = new ActWin(); App.Win = w; return w; }, dir => ((ActWin)App.Win).Check(dir)); }
}

class Proc { public int Id, Threads, Handles, Session; public string Name; public long Cpu, Mem, Own, Read, Written, Born; public double Use, ReadS, WriteS, Avg; public More Know; }
class More { public string Kind = "", User = ""; public bool Nap; public ImageSource Icon; }   // What only changes with the process itself.

static class Sysinfo
{
    [DllImport("ntdll")] static extern int NtQuerySystemInformation(int what, IntPtr buf, int size, out int need);
    [StructLayout(LayoutKind.Sequential)] public struct Mem { public int size, load; public long total, free, pageTotal, pageFree, vTotal, vFree, ext; }
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref Mem m);
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    public static Mem Memory() { var m = new Mem { size = Marshal.SizeOf(typeof(Mem)) }; GlobalMemoryStatusEx(ref m); return m; }
    public static void Times(out long idle, out long kernel, out long user) { GetSystemTimes(out idle, out kernel, out user); }
    [DllImport("kernel32")] static extern IntPtr OpenProcess(int access, bool inherit, int id); [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32")] static extern bool IsWow64Process(IntPtr h, out bool wow); [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, int flags, System.Text.StringBuilder path, ref int size);
    [StructLayout(LayoutKind.Sequential)] struct Throttle { public int version, control, state; } [DllImport("kernel32")] static extern bool GetProcessInformation(IntPtr h, int what, ref Throttle t, int size);
    [StructLayout(LayoutKind.Sequential)] public struct Perf { public int size; public IntPtr commit, limit, peak, total, free, cache, kernel, paged, nonpaged, page; public int handles, processes, threads; } [DllImport("psapi")] static extern bool GetPerformanceInfo(out Perf p, int size);
    public static Perf Counts() { Perf p; GetPerformanceInfo(out p, Marshal.SizeOf(typeof(Perf))); return p; }
    static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
    // Runs away from the window; the pictures are frozen, so the window may use them.
    public static More About(Proc p, int mine)
    {
        var m = new More { User = p.Session == mine && mine != 0 ? Environment.UserName : "system" }; var h = OpenProcess(0x1000, false, p.Id); if (h == IntPtr.Zero) return m; try
        {
            bool w; m.Kind = IsWow64Process(h, out w) && w ? "x86" : "x64"; var t = new Throttle { version = 1 }; m.Nap = GetProcessInformation(h, 4, ref t, 12) && (t.state & 1) != 0; var b = new System.Text.StringBuilder(1024); int n = 1024; if (p.Session != mine || !QueryFullProcessImageNameW(h, 0, b, ref n)) return m;
            var f = b.ToString(); ImageSource i; if (!icons.TryGetValue(f, out i)) { try { using (var x = System.Drawing.Icon.ExtractAssociatedIcon(f)) { var s = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(x.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); i = s; } } catch (Exception) { } icons[f] = i; } m.Icon = i;
        }
        finally { CloseHandle(h); }
        return m;
    }
    static int size = 1 << 20;
    // SYSTEM_PROCESS_INFORMATION of 64-bit Windows.
    public static Dictionary<int, Proc> All()
    {
        for (int k = 0; k < 6; k++)
        {
            var b = Marshal.AllocHGlobal(size);
            try
            {
                int need, r = NtQuerySystemInformation(5, b, size, out need); if (r == unchecked((int)0xC0000004)) { size = need + (1 << 18); continue; } if (r != 0) throw new Win32Exception("Windows didn't list the processes (0x" + r.ToString("X8") + ")");
                var all = new Dictionary<int, Proc>(); long at = 0; for (; ; )
                {
                    var p = new IntPtr(b.ToInt64() + at); int len = Marshal.ReadInt16(p, 56); var n = Marshal.ReadIntPtr(p, 64); int id = Marshal.ReadInt32(p, 80);
                    if (id != 0) all[id] = new Proc { Id = id, Name = n == IntPtr.Zero ? "System" : Trim(Marshal.PtrToStringUni(n, len / 2)), Threads = Marshal.ReadInt32(p, 4), Own = Marshal.ReadInt64(p, 8), Born = Marshal.ReadInt64(p, 32), Cpu = Marshal.ReadInt64(p, 40) + Marshal.ReadInt64(p, 48), Handles = Marshal.ReadInt32(p, 96), Session = Marshal.ReadInt32(p, 100), Mem = Marshal.ReadInt64(p, 144), Read = Marshal.ReadInt64(p, 232), Written = Marshal.ReadInt64(p, 240) };
                    int next = Marshal.ReadInt32(p); if (next == 0) return all; at += next;
                }
            }
            finally { Marshal.FreeHGlobal(b); }
        }
        throw new Win32Exception("The list of processes keeps growing.");
    }
    static string Trim(string s) { return s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s.Substring(0, s.Length - 4) : s; }
}

// Windows keeps the computer awake for every program that is playing sound. Its full list of such requests is for administrators only.
static class Playing
{
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMgr { void A(IntPtr g, int f, out IntPtr o); void B(IntPtr g, int f, out IntPtr o); void All(out IList l); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IList { void GetCount(out int n); void Get(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISes { void State(out int s); void A(out IntPtr p); void B(IntPtr p, IntPtr g); void C(out IntPtr p); void D(IntPtr p, IntPtr g); void E(out Guid g); void F(ref Guid g, IntPtr c); void G(IntPtr n); void H(IntPtr n); void I(out IntPtr p); void J(out IntPtr p); [PreserveSig] int Id(out int id); }
    public static HashSet<int> Now()
    {
        var r = new HashSet<int>(); var d = Snd.Def(0); if (d == null) return r; object o; var g = typeof(IMgr).GUID; d.Activate(ref g, 23, IntPtr.Zero, out o); IList l; ((IMgr)o).All(out l); int n; l.GetCount(out n);
        for (int i = 0; i < n; i++) { object s; l.Get(i, out s); int st, id; var x = (ISes)s; x.State(out st); if (st == 1 && x.Id(out id) >= 0 && id != 0) r.Add(id); } return r;
    }
}

class ActWin : MacWin
{
    // Tab, then its columns.
    static readonly string[] Tabs = { "CPU", "Memory", "Energy", "Disk", "Network" }, Scopes = { "All Processes", "My Processes", "System Processes", "Active Processes" };
    static readonly string[][] Cols = { new[] { "Process Name:*", "% CPU:-74", "CPU Time:-96", "Threads:-74", "Handles:-74", "Kind:-60", "PID:-68", "User:-110" }, new[] { "Process Name:*", "Memory:-90", "Private Memory:-110", "Threads:-74", "Handles:-74", "PID:-68", "User:-110" }, new[] { "Process Name:*", "Energy Impact:-110", "12 hr Power:-96", "App Nap:=84", "Preventing Sleep:=124", "PID:-68", "User:-110" }, new[] { "Process Name:*", "Bytes Written:-100", "Bytes Read:-100", "Written/s:-90", "Read/s:-90", "Kind:-60", "PID:-68", "User:-110" }, new[] { "Connection:*", "Sent Bytes:-110", "Rcvd Bytes:-110", "Sent/s:-100", "Rcvd/s:-100" } };
    readonly Table[] tables = new Table[5]; readonly Border hold = new Border(), tabs = new Border(), foot = new Border { Height = 124 }; readonly TextBox find = new TextBox(); readonly TextBlock sub = U.T("All Processes", 11, false, "Text2");
    Dictionary<int, Proc> now = new Dictionary<int, Proc>(); DateTime last; long idle, kernel, user; double sys, usr; int tab, sort = 1, scope; bool up; readonly Queue<double[]>[] graph = Enumerable.Range(0, 6).Select(i => new Queue<double[]>()).ToArray(); Dictionary<string, long[]> nets = new Dictionary<string, long[]>(); readonly Button stop; bool reading; string pick;

    public ActWin() : base("Activity Monitor", "activity.png", 960, 640, 0)
    {
        App.Win = this; Plain(); MinWidth = 900; MinHeight = 440; var bar = new DockPanel { Margin = new Thickness(10, 9, 14, 7), Height = 36, LastChildFill = false }; var tt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) }; tt.Children.Add(U.T("Activity Monitor", 14, true)); tt.Children.Add(sub); bar.Children.Add(tt);
        stop = Tool("M5.6,1.8H10.4L14.2,5.6V10.4L10.4,14.2H5.6L1.8,10.4V5.6ZM5.8,5.8L10.2,10.2M10.2,5.8L5.8,10.2", "Quit the selected process", Quit); Button who = null; who = Tool(0xE712, "Which processes", () => K.Drop(who, K.Menu(Scopes.Select((t, i) => (object)K.Item(t, () => { scope = i; sub.Text = t; Draw(); }, null, scope == i)).Concat(new object[] { new Separator(), K.Item("Sample and Reports (Console)", () => U.Open(System.IO.Path.Combine(App.Dir, "Console.exe"))), K.Item("System Information", () => U.Open(System.IO.Path.Combine(App.Dir, "System Information.exe"))) }).ToArray()))); var fb = SearchBox(find, true); fb.Width = 150; DockPanel.SetDock(fb, Side.Right); bar.Children.Add(fb); tabs.Margin = new Thickness(0, 0, 10, 0); DockPanel.SetDock(tabs, Side.Right); bar.Children.Add(tabs); var c = Caps(stop, Tool("M8,1.8A6.2,6.2,0,1,0,8,14.2A6.2,6.2,0,1,0,8,1.8ZM8,7.2V11.2M8,4.9V5", "Details", Info), who); c.Margin = new Thickness(0, 0, 10, 0); DockPanel.SetDock(c, Side.Right); bar.Children.Add(c); TopBar.Children.Add(bar);
        find.TextChanged += (s, e) => Draw(); DockPanel.SetDock(foot, Side.Bottom); LeftSide.Children.Add(foot); LeftSide.Children.Add(hold); for (int i = 0; i < 5; i++) { var t = tables[i] = new Table(false, "icon", Cols[i]); int k = i; t.Sort = n => { if (sort == n) up = !up; else { sort = n; up = n == 0; } Draw(); }; t.Pick = r => pick = ((Line)r.Tag).Id; t.List.MouseDoubleClick += (s, e) => Info(); }
        PreviewKeyDown += (s, e) => { bool ct = Keyboard.Modifiers == ModifierKeys.Control; if (ct && e.Key >= Key.D1 && e.Key <= Key.D5) See(e.Key - Key.D1); else if (ct && e.Key == Key.F) find.Focus(); else if (ct && e.Key == Key.I) Info(); else if (e.Key == Key.Delete && !find.IsKeyboardFocused) Quit(); else return; e.Handled = true; };
        Take(); See(0); K.Every(2000, () => { if (WindowState != WindowState.Minimized) Take(); });
    }
    void See(int t) { tab = t; sort = 1; up = false; tabs.Child = K.Tabs(Tabs, t, See); hold.Child = tables[t]; Draw(); }

    class Got { public HashSet<int> A; public List<KeyValuePair<DateTime, double>> B; public DateTime Off; public Dictionary<int, Proc> P; public long I, K, U; public Dictionary<string, long[]> N; public DateTime T; }
    static readonly Dictionary<long, More> known = new Dictionary<long, More>();   // Only one Look runs at a time.
    static Got Look()
    {
        var g = new Got { P = Sysinfo.All(), T = DateTime.UtcNow, N = new Dictionary<string, long[]>() }; Sysinfo.Times(out g.I, out g.K, out g.U); int mine; using (var me = Process.GetCurrentProcess()) mine = me.SessionId;
        foreach (var p in g.P.Values) { long key = p.Born ^ (long)p.Id << 40; More m; if (!known.TryGetValue(key, out m)) known[key] = m = Sysinfo.About(p, mine); p.Know = m; } if (known.Count > 4000) known.Clear();
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)) try { var s = n.GetIPStatistics(); g.N[n.Name] = new[] { s.BytesReceived, s.BytesSent, 0, 0 }; } catch (NetworkInformationException) { }
        try { g.A = Playing.Now(); } catch (Exception) { g.A = new HashSet<int>(); }   // No sound device.
        if (DateTime.UtcNow - told > TimeSpan.FromMinutes(10)) { told = DateTime.UtcNow; try { g.B = History(out g.Off); } catch (Exception) { } }   // Without a report the curve only has today's points.
        return g;
    }
    static DateTime told, off; static HashSet<int> awake = new HashSet<int>(); static List<KeyValuePair<DateTime, double>> past = new List<KeyValuePair<DateTime, double>>();
    // Windows' own battery record: when the charge changed, and how full it was.
    static List<KeyValuePair<DateTime, double>> History(out DateTime since)
    {
        var f = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "macam-battery-" + Guid.NewGuid().ToString("N") + ".xml"); var r = new List<KeyValuePair<DateTime, double>>(); since = default(DateTime);
        try
        {
            using (var p = Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "powercfg.exe"), "/batteryreport /xml /duration 1 /output \"" + f + "\"") { UseShellExecute = false, CreateNoWindow = true })) if (!p.WaitForExit(8000)) { p.Kill(); return r; }
            if (!System.IO.File.Exists(f)) return r; var x = new System.Xml.XmlDocument(); x.Load(f); foreach (System.Xml.XmlElement e in x.GetElementsByTagName("UsageEntry"))
            {
                double full; if (!double.TryParse(e.GetAttribute("FullChargeCapacity"), out full) || full <= 0) continue; var t = System.Xml.XmlConvert.ToDateTime(e.GetAttribute("Timestamp"), System.Xml.XmlDateTimeSerializationMode.Utc); r.Add(new KeyValuePair<DateTime, double>(t, Math.Min(100, double.Parse(e.GetAttribute("ChargeCapacity")) / full * 100))); if (e.GetAttribute("Ac") != "0") since = default(DateTime); else if (since == default(DateTime)) since = t;
            }
        }
        finally { System.IO.File.Delete(f); }
        return r.OrderBy(k => k.Key).ToList();
    }
    // The last 12 hours in steps of five minutes; between two notes of Windows the charge goes evenly.
    static List<double[]> Half()
    {
        var now = DateTime.UtcNow; var a = past.Where(k => k.Key < now).ToList(); a.Add(new KeyValuePair<DateTime, double>(now, Math.Min(100, System.Windows.Forms.SystemInformation.PowerStatus.BatteryLifePercent * 100.0))); var r = new List<double[]>();
        for (int i = 144; i >= 0; i--) { var t = now.AddMinutes(-5 * i); int n = a.FindIndex(k => k.Key >= t); if (n < 0) n = a.Count - 1; if (n == 0) { if (a[0].Key == now || t < a[0].Key) { if (i == 0) r.Add(new[] { a[0].Value, 0 }); continue; } r.Add(new[] { a[0].Value, 0 }); continue; } double w = (t - a[n - 1].Key).TotalSeconds / Math.Max(1, (a[n].Key - a[n - 1].Key).TotalSeconds); r.Add(new[] { a[n - 1].Value + (a[n].Value - a[n - 1].Value) * w, 0 }); }
        return r;
    }
    void Take() { if (reading) return; reading = true; U.Async(Look, g => { reading = false; Use(g); Draw(); }, e => reading = false); }
    // Windows doesn't publish an energy number per process; this one weighs its processor and disk work.
    static double Energy(Proc p) { return p.Use * Environment.ProcessorCount * .6 + (p.ReadS + p.WriteS) / 2e6; }
    void Use(Got g)
    {
        if (g.T <= last) return;   // An older look that came in late.
        double sec = last == default(DateTime) ? 0 : (g.T - last).TotalSeconds; long all = g.K - kernel + g.U - user; bool first = sec < .05; if (!first && all > 0) { usr = 100.0 * (g.U - user) / all; sys = 100.0 * (g.K - kernel - (g.I - idle)) / all; }
        foreach (var p in g.P.Values) { Proc o; if (first || !now.TryGetValue(p.Id, out o) || o.Born != p.Born) continue; p.Use = (p.Cpu - o.Cpu) / 1e7 / sec * 100 / Environment.ProcessorCount; p.ReadS = (p.Read - o.Read) / sec; p.WriteS = (p.Written - o.Written) / sec; }
        // Since the process started, at most all its life: Windows keeps no 12 hour figure that an app may read.
        foreach (var p in g.P.Values) { double life = Math.Max(1, (g.T.ToFileTimeUtc() - p.Born) / 1e7); p.Avg = p.Born <= 0 ? 0 : p.Cpu / 1e7 / life * 60 + (p.Read + p.Written) / life / 2e6; }
        double rx = 0, wr = 0; foreach (var n in g.N) { long[] o; if (first || !nets.TryGetValue(n.Key, out o)) continue; n.Value[2] = Math.Max(0, (long)((n.Value[0] - o[0]) / sec)); n.Value[3] = Math.Max(0, (long)((n.Value[1] - o[1]) / sec)); rx += n.Value[2]; wr += n.Value[3]; }
        awake = g.A; if (g.B != null) { past = g.B; off = g.Off; } now = g.P; nets = g.N; last = g.T; idle = g.I; kernel = g.K; user = g.U; if (first) return; var m = Sysinfo.Memory(); double[][] v = { new[] { usr, sys }, new double[] { m.load, 0 }, new[] { now.Values.Sum(p => Energy(p)), 0 }, new[] { now.Values.Sum(p => p.ReadS), now.Values.Sum(p => p.WriteS) }, new[] { rx, wr }, new[] { System.Windows.Forms.SystemInformation.PowerStatus.BatteryLifePercent * 100.0, 0 } }; for (int i = 0; i < 6; i++) { graph[i].Enqueue(v[i]); if (graph[i].Count > (i == 5 ? 900 : 90)) graph[i].Dequeue(); }
    }
    static string Rate(double b) { return b < 1 ? "0 bytes" : Win.Size(b); }
    static string Cpu(long t) { var s = TimeSpan.FromTicks(t); return (s.TotalHours >= 1 ? (int)s.TotalHours + ":" + s.Minutes.ToString("00") : s.Minutes.ToString()) + ":" + s.Seconds.ToString("00") + K.Loc.NumberFormat.NumberDecimalSeparator + (s.Milliseconds / 10).ToString("00"); }

    class Line { public object Key; public string[] Text; public IComparable[] By; public string Id; public ImageSource Icon; }
    static readonly ImageSource plain = Plain_();   // What has no picture of its own shows none, as on a Mac.
    static ImageSource Plain_() { var d = new DrawingImage(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 16, 16)))); d.Freeze(); return d; }
    IEnumerable<Line> Lines()
    {
        if (tab == 4) return nets.Select(n => new Line { Key = n.Key, Id = n.Key, Icon = plain, Text = new[] { n.Key, Win.Size(n.Value[1]), Win.Size(n.Value[0]), Rate(n.Value[3]), Rate(n.Value[2]) }, By = new IComparable[] { n.Key, n.Value[1], n.Value[0], n.Value[3], n.Value[2] } });
        int mine; using (var me = Process.GetCurrentProcess()) mine = me.SessionId; var ps = now.Values.Where(p => scope == 0 || scope == 1 && p.Session == mine || scope == 2 && p.Session != mine || scope == 3 && p.Use > .05); return ps.Select(p =>
        {
            var k = p.Know ?? new More(); var low = p.Name.ToLowerInvariant(); var id = p.Id.ToString(); var l = new Line { Key = p, Id = id, Icon = k.Icon ?? plain };
            if (tab == 0) { l.Text = new[] { p.Name, p.Use.ToString("0.0", K.Loc), Cpu(p.Cpu), p.Threads.ToString(), p.Handles.ToString("#,0", K.Loc), k.Kind, id, k.User }; l.By = new IComparable[] { low, p.Use, p.Cpu, p.Threads, p.Handles, k.Kind, p.Id, k.User }; }
            else if (tab == 1) { l.Text = new[] { p.Name, Win.Size(p.Mem), Win.Size(p.Own), p.Threads.ToString(), p.Handles.ToString("#,0", K.Loc), id, k.User }; l.By = new IComparable[] { low, p.Mem, p.Own, p.Threads, p.Handles, p.Id, k.User }; }
            else if (tab == 2) { double e = Energy(p); l.Text = new[] { p.Name, e.ToString("#,0.0", K.Loc), p.Avg < .005 ? "-" : p.Avg.ToString("#,0.00", K.Loc), k.Nap ? "Yes" : "No", awake.Contains(p.Id) ? "Yes" : "No", id, k.User }; l.By = new IComparable[] { low, e, p.Avg, k.Nap, awake.Contains(p.Id), p.Id, k.User }; }
            else { l.Text = new[] { p.Name, Win.Size(p.Written), Win.Size(p.Read), Rate(p.WriteS), Rate(p.ReadS), k.Kind, id, k.User }; l.By = new IComparable[] { low, p.Written, p.Read, p.WriteS, p.ReadS, k.Kind, p.Id, k.User }; }
            return l;
        });
    }
    void Draw()
    {
        var t = tables[tab]; t.Mark(sort, up); var q = find.Text.Trim(); var some = Lines().Where(l => q == "" || l.Text[0].IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 || l.Id == q); some = up ? some.OrderBy(l => l.By[sort]) : some.OrderByDescending(l => l.By[sort]); var rows = some.ToList(); var keep = pick; t.Change(rows.Select(l => new Row { Tag = l, C = l.Text, Icon = l.Icon }).ToList(), keep == null ? -1 : rows.FindIndex(l => l.Id == keep)); pick = keep; stop.IsEnabled = tab != 4; stop.Opacity = tab == 4 ? .35 : 1; Foot();
    }
    object Picked { get { var r = tables[tab].List.SelectedItem as Row; return r == null ? null : ((Line)r.Tag).Key; } }

    const uint Blue = 0x0FA0F0, Red = 0xF0453A;
    // First value filled in blue; the second, red, lies on top of it for the processor and beside it for the rest.
    static FrameworkElement Curve(string name, List<double[]> q, double top, uint a, uint b, bool stack, int room, bool bare = false)
    {
        var d = new DockPanel(); d.Children.Add(Cap(name)); DockPanel.SetDock(d.Children[0], Side.Top); const double W = 260, H = 62; var cv = new Canvas { Width = W, Height = H, ClipToBounds = true }; if (top <= 0) top = Math.Max(1024, q.Count == 0 ? 0 : q.Max(v => Math.Max(v[0], v[1]))) * 1.1; Func<Func<double[], double>, PointCollection> pts = f => new PointCollection(q.Select((v, i) => new Point(W - (q.Count - 1 - i) * W / (room - 1), H - (H - 4) * Math.Min(1, f(v) / top))));
        Action<Func<double[], double>, uint> draw = (f, c) => { var p = pts(f); if (p.Count < 2) return; var fill = new PointCollection(p); fill.Add(new Point(W, H)); fill.Add(new Point(p[0].X, H)); if (!bare) cv.Children.Add(new Polygon { Points = fill, Fill = U.B(c, 85) }); cv.Children.Add(new Polyline { Points = p, Stroke = U.B(c), StrokeThickness = 1.2 }); }; if (stack) { draw(v => v[0] + v[1], a); draw(v => v[1], b); } else { draw(v => v[0], a); if (b != 0) draw(v => v[1], b); }
        cv.Children.Add(new Line_ { X2 = W, Y1 = H - .5, Y2 = H - .5, Stroke = U.B(a), StrokeThickness = 1 }.Line); d.Children.Add(new Viewbox { Stretch = Stretch.Fill, Child = cv }); return d;
    }
    class Line_ { public double X2, Y1, Y2, StrokeThickness; public Brush Stroke; public UIElement Line { get { return new System.Windows.Shapes.Line { X2 = X2, Y1 = Y1, Y2 = Y2, Stroke = Stroke, StrokeThickness = StrokeThickness }; } } }
    static FrameworkElement Cap(string s) { var p = new StackPanel { Margin = new Thickness(12, 6, 12, 4) }; var t = U.T(s.Contains("(") ? s.Substring(0, s.IndexOf('(')).ToUpperInvariant() + s.Substring(s.IndexOf('(')) : s.ToUpperInvariant(), 10, true, "Text2"); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 0, 0, 5); p.Children.Add(t); p.Children.Add(U.Dyn(new Border { Height = 1 }, Border.BackgroundProperty, "Line")); return p; }
    static FrameworkElement Facts(params object[] a) { var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 14, 0) }; for (int i = 0; i + 2 < a.Length; i += 3) { if (i > 0) p.Children.Add(U.Dyn(new Border { Height = 1 }, Border.BackgroundProperty, "Line")); var d = new DockPanel { Height = 21 }; var v = U.T((string)a[i + 1], 11.5); uint c = Convert.ToUInt32(a[i + 2]); if (c != 0) v.Foreground = U.B(c); DockPanel.SetDock(v, Side.Right); d.Children.Add(v); d.Children.Add(U.T((string)a[i] + ":", 11.5)); p.Children.Add(d); } return p; }
    void Foot()
    {
        var g = new Grid(); var ps = now.Values; var m = Sysinfo.Memory(); FrameworkElement a, b, c; if (tab == 0) { a = Facts("System", sys.ToString("0.00", K.Loc) + "%", Red, "User", usr.ToString("0.00", K.Loc) + "%", Blue, "Idle", Math.Max(0, 100 - sys - usr).ToString("0.00", K.Loc) + "%", 0); b = Curve("CPU Load", graph[0].ToList(), 100, Blue, Red, true, 90); c = Facts("Threads", ps.Sum(p => p.Threads).ToString("#,0", K.Loc), 0, "Processes", ps.Count.ToString("#,0", K.Loc), 0, "Cores", Environment.ProcessorCount.ToString(), 0); }
        else if (tab == 1) { var k = Sysinfo.Counts(); double pg = k.page.ToInt64(); var z = ps.FirstOrDefault(p => p.Name == "Memory Compression"); uint col = m.load < 75 ? 0x34C759u : m.load < 90 ? 0xFFCC00u : 0xFF3B30u; a = Curve("Memory Pressure", graph[1].ToList(), 100, col, 0, false, 90); b = Facts("Physical Memory", Win.Size(m.total), 0, "Memory Used", Win.Size(m.total - m.free), 0, "Cached Files", Win.Size(k.cache.ToInt64() * pg), 0, "Swap Used", Win.Size(Math.Max(0, k.commit.ToInt64() * pg - (m.total - m.free))), 0); c = Facts("App Memory", Win.Size(ps.Sum(p => (double)p.Own)), 0, "Wired Memory", Win.Size(k.nonpaged.ToInt64() * pg), 0, "Compressed", Win.Size(z == null ? 0 : z.Mem), 0); }
        else if (tab == 2) { var w = System.Windows.Forms.SystemInformation.PowerStatus; bool none = w.BatteryChargeStatus == System.Windows.Forms.BatteryChargeStatus.NoSystemBattery, on = w.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online; a = Curve("Energy Impact", graph[2].ToList(), 0.001 + Math.Max(20, graph[2].Count == 0 ? 0 : graph[2].Max(v => v[0]) * 1.1), Blue, 0, false, 90); b = none ? Facts("Power Source", "Power Adapter", 0) : Facts("Remaining charge", (w.BatteryLifePercent * 100).ToString("0") + "%", 0, "Time remaining", on ? "On power" : w.BatteryLifeRemaining < 0 ? "Estimating" : TimeSpan.FromSeconds(w.BatteryLifeRemaining).ToString(@"h\:mm"), 0, on ? "Power Source" : "Time on battery", on ? "Power Adapter" : off == default(DateTime) ? "\u2013" : (DateTime.UtcNow - off).ToString(@"h\:mm"), 0); var half = Half(); c = Curve("Battery (Last 12 hours)", half, 100, Blue, 0, false, Math.Max(2, half.Count), true); }
        else if (tab == 3) { a = Facts("Reads in/sec", Rate(ps.Sum(p => p.ReadS)), Blue, "Writes out/sec", Rate(ps.Sum(p => p.WriteS)), Red); b = Curve("Data", graph[3].ToList(), 0, Blue, Red, false, 90); c = Facts("Data read", Win.Size(ps.Sum(p => (double)p.Read)), 0, "Data written", Win.Size(ps.Sum(p => (double)p.Written)), 0); }
        else { a = Facts("Data received/sec", Rate(nets.Values.Sum(n => n[2])), Blue, "Data sent/sec", Rate(nets.Values.Sum(n => n[3])), Red); b = Curve("Data", graph[4].ToList(), 0, Blue, Red, false, 90); c = Facts("Data received", Win.Size(nets.Values.Sum(n => (double)n[0])), 0, "Data sent", Win.Size(nets.Values.Sum(n => (double)n[1])), 0); }
        var parts = new[] { a, b, c }; for (int i = 0; i < 3; i++) { g.ColumnDefinitions.Add(new ColumnDefinition()); var x = U.Dyn(new Border { BorderThickness = new Thickness(i == 0 ? 0 : 1, 0, 0, 0), Child = parts[i] }, Border.BorderBrushProperty, "Track"); Grid.SetColumn(x, i); g.Children.Add(x); }
        var box = U.Dyn(new Border { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Margin = new Thickness(20, 12, 20, 14), Child = g }, Border.BorderBrushProperty, "Track"); U.Dyn(box, Border.BackgroundProperty, "Win"); foot.Child = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 0), CornerRadius = new CornerRadius(0, 0, 14, 14), Child = box }, Border.BorderBrushProperty, "Track"); U.Dyn((Border)foot.Child, Border.BackgroundProperty, "Card");
    }

    // Windows itself stops when one of these ends.
    static readonly string[] Vital = { "System", "Registry", "csrss", "wininit", "winlogon", "services", "lsass", "smss", "dwm", "Memory Compression", "Secure System", "svchost", "fontdrvhost", "LsaIso" };
    void Quit()
    {
        var p = Picked as Proc; if (p == null) return; if (Vital.Contains(p.Name, StringComparer.OrdinalIgnoreCase)) { Tell("\"" + p.Name + "\" is part of Windows", "The computer stops working without it, so it can't be quit here."); return; }
        Ask("Quit \"" + p.Name + "\"?", "Quit asks the app to close. Force Quit ends it at once, and what isn't saved is lost.", "Quit", () => End(p, false), Force(p), "Cancel", null, 330);
    }
    FrameworkElement Force(Proc p) { var b = U.Btn("Force Quit", () => { Dismiss(); End(p, true); }); b.HorizontalAlignment = HorizontalAlignment.Center; return b; }
    void End(Proc p, bool force)
    {
        try { using (var x = Process.GetProcessById(p.Id)) { if (x.StartTime.ToFileTime() != p.Born) return; if (force) x.Kill(); else if (!x.CloseMainWindow()) { Ask("\"" + p.Name + "\" has no window to close", "It can only be ended at once.", "Force Quit", () => End(p, true)); return; } } }
        catch (ArgumentException) { } catch (InvalidOperationException) { } catch (Win32Exception e) { Tell("\"" + p.Name + "\" can't be quit", e.Message); return; }
        var t = K.Every(600, () => { }); t.Tick += (s, e) => { t.Stop(); Take(); };
    }
    void Info()
    {
        var p = Picked as Proc; if (p == null) return; string path = "Not shown by Windows"; try { using (var x = Process.GetProcessById(p.Id)) path = x.MainModule.FileName; } catch (Win32Exception) { } catch (ArgumentException) { return; } catch (InvalidOperationException) { return; }
        var f = U.T(path, 11, false, "Text2", true); f.Margin = new Thickness(4, 0, 4, 10); f.TextAlignment = TextAlignment.Center; var g = U.Group(U.Val("Process ID", p.Id.ToString()), U.Val("% CPU", p.Use.ToString("0.0", K.Loc)), U.Val("CPU Time", Cpu(p.Cpu)), U.Val("Memory", Win.Size(p.Mem)), U.Val("Own Memory", Win.Size(p.Own)), U.Val("Threads", p.Threads.ToString()), U.Val("Started", p.Born > 0 ? DateTime.FromFileTime(p.Born).ToString("g", K.Loc) : "\u2013")); g.Margin = new Thickness(0); Ask(p.Name, "", "OK", null, K.Form(f, g), null, null, 380);
    }

    public void Check(string dir)
    {
        var a = Look(); System.Threading.Thread.Sleep(700); var end = DateTime.Now.AddMilliseconds(300); while (DateTime.Now < end) { } var b = Look(); last = default(DateTime); Use(a); Use(b); int me = Process.GetCurrentProcess().Id; K.Must(now.ContainsKey(me) && now[me].Name == "Activity Monitor", "finds itself"); K.Must(now[me].Use > 0 && now[me].Use < 100 && now[me].Mem > 10000000, "own use " + now[me].Use + " " + now[me].Mem); using (var p = Process.GetCurrentProcess()) K.Must(Math.Abs(p.WorkingSet64 - now[me].Mem) < 60000000 && p.StartTime.ToFileTime() == now[me].Born, "same as Windows says"); K.Must(sys + usr > 0 && sys + usr <= 100.5, "load " + sys + " " + usr); past = History(out off); K.Must(System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus == System.Windows.Forms.BatteryChargeStatus.NoSystemBattery || past.Count > 0 && past.All(k => k.Value > 0 && k.Value <= 100) && Half().Count > 1, "battery record"); K.Must(now[me].Avg > 0, "own power"); K.Must(now[me].Know.Kind == "x64" && now[me].Know.Icon != null, "kind and picture");
        reading = true; for (int i = 0; i < 60; i++) { graph[0].Enqueue(new[] { 15 + 10 * Math.Sin(i / 5.0) + i % 7, 6.0 + i % 4 }); graph[1].Enqueue(new[] { 55.0 + i % 3, 0 }); graph[2].Enqueue(new[] { 40.0 + i % 9 * 6, 0 }); graph[3].Enqueue(new[] { i % 8 * 90000.0, i % 5 * 60000.0 }); } See(0); tables[0].List.SelectedIndex = 1; App.Shot(dir + "/act-cpu.png"); var keep = pick; up = true; Draw(); K.Must(pick == keep && ((Line)((Row)tables[0].List.SelectedItem).Tag).Id == keep, "the choice stays with its process"); See(1); App.Shot(dir + "/act-mem.png"); See(2); App.Shot(dir + "/act-energy.png"); See(3); App.Shot(dir + "/act-disk.png"); See(4); App.Shot(dir + "/act-net.png"); See(0); find.Text = "explorer"; K.Must(tables[0].List.Items.Count >= 1, "search"); find.Text = "";
        using (var x = Process.Start(new ProcessStartInfo("ping.exe", "-n 30 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true })) { Use(Look()); K.Must(now.ContainsKey(x.Id), "new process"); End(now[x.Id], true); K.Must(x.WaitForExit(3000), "force quit"); } var sw = Stopwatch.StartNew(); for (int i = 0; i < 10; i++) Draw(); K.Must(sw.ElapsedMilliseconds < 1000, "ten draws took " + sw.ElapsedMilliseconds + " ms");
    }
}
