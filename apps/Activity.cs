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

class Proc { public int Id, Threads, Handles, Session; public string Name; public long Cpu, Mem, Own, Read, Written, Born; public double Use, ReadS, WriteS; }

static class Sysinfo
{
    [DllImport("ntdll")] static extern int NtQuerySystemInformation(int what, IntPtr buf, int size, out int need);
    [StructLayout(LayoutKind.Sequential)] public struct Mem { public int size, load; public long total, free, pageTotal, pageFree, vTotal, vFree, ext; }
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref Mem m);
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    public static Mem Memory() { var m = new Mem { size = Marshal.SizeOf(typeof(Mem)) }; GlobalMemoryStatusEx(ref m); return m; }
    public static void Times(out long idle, out long kernel, out long user) { GetSystemTimes(out idle, out kernel, out user); }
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

class ActWin : MacWin
{
    // Tab, then its columns.
    static readonly string[] Tabs = { "CPU", "Memory", "Disk", "Network" };
    static readonly string[][] Cols = { new[] { "Process Name", "% CPU", "CPU Time", "Threads", "PID" }, new[] { "Process Name", "Memory", "Own Memory", "Threads", "Handles", "PID" }, new[] { "Process Name", "Read/s", "Written/s", "Bytes Read", "Bytes Written", "PID" }, new[] { "Connection", "Received/s", "Sent/s", "Received", "Sent" } };
    readonly ListBox list = new ListBox { Style = (Style)U.Res["Side"] }; readonly Border tabs = new Border { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(-40, 0, 0, 0) }, foot = new Border { Height = 104 }; readonly Grid heads = new Grid { Margin = new Thickness(20, 0, 20, 4) }; readonly TextBox find = new TextBox();
    Dictionary<int, Proc> now = new Dictionary<int, Proc>(); DateTime last; long idle, kernel, user; double sys, usr; int tab, sort = 1, scope; bool up; readonly Queue<double>[] graph = { new Queue<double>(), new Queue<double>(), new Queue<double>(), new Queue<double>() }; Dictionary<string, long[]> nets = new Dictionary<string, long[]>(); readonly Button stop; bool reading;

    public ActWin() : base("Activity Monitor", "activity.png", 860, 600, 0)
    {
        App.Win = this; Plain(); var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(8, 6, 0, 0) }; stop = Tool(0xEB90, "Quit the selected process", Quit, 16); tools.Children.Add(stop); tools.Children.Add(Tool(0xE946, "Details", Info, 15)); Button who = null; who = Tool(0xE712, "Which processes", () => K.Drop(who, K.Menu(new[] { "All Processes", "My Processes", "System Processes", "Active Processes" }.Select((t, i) => (object)K.Item(t, () => { scope = i; Draw(); }, null, scope == i)).ToArray()))); tools.Children.Add(who); TopBar.Children.Add(tools); tabs.VerticalAlignment = VerticalAlignment.Center; TopBar.Children.Add(tabs);
        var fb = SearchBox(find); fb.Width = 160; fb.HorizontalAlignment = HorizontalAlignment.Right; fb.Margin = new Thickness(0, 0, 12, 0); TopBar.Children.Add(fb); list.SizeChanged += (s, e) => { foreach (ListBoxItem i in list.Items) ((Grid)i.Content).Width = RowWidth; }; find.TextChanged += (s, e) => Draw(); DockPanel.SetDock(heads, Side.Top); LeftSide.Children.Add(heads); DockPanel.SetDock(foot, Side.Bottom); LeftSide.Children.Add(foot); LeftSide.Children.Add(list); VirtualizingPanel.SetIsVirtualizing(list, true); list.MouseDoubleClick += (s, e) => Info();
        PreviewKeyDown += (s, e) => { bool c = Keyboard.Modifiers == ModifierKeys.Control; if (c && e.Key >= Key.D1 && e.Key <= Key.D4) See(e.Key - Key.D1); else if (c && e.Key == Key.F) find.Focus(); else if (c && e.Key == Key.I) Info(); else if (e.Key == Key.Delete && !find.IsKeyboardFocused) Quit(); else return; e.Handled = true; };
        Take(); See(0); K.Every(2000, () => { if (WindowState != WindowState.Minimized) Take(); });
    }
    void See(int t) { tab = t; sort = 1; up = false; tabs.Child = K.Tabs(Tabs, t, See); Draw(); }

    class Got { public Dictionary<int, Proc> P; public long I, K, U; public Dictionary<string, long[]> N; public DateTime T; }
    static Got Look()
    {
        var g = new Got { P = Sysinfo.All(), T = DateTime.UtcNow, N = new Dictionary<string, long[]>() }; Sysinfo.Times(out g.I, out g.K, out g.U);
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)) try { var s = n.GetIPStatistics(); g.N[n.Name] = new[] { s.BytesReceived, s.BytesSent, 0, 0 }; } catch (NetworkInformationException) { } return g;
    }
    void Take() { if (reading) return; reading = true; U.Async(Look, g => { reading = false; Use(g); Draw(); }, e => reading = false); }
    void Use(Got g)
    {
        double sec = last == default(DateTime) ? 0 : (g.T - last).TotalSeconds; long all = g.K - kernel + g.U - user; bool first = sec < .05; if (!first && all > 0) { usr = 100.0 * (g.U - user) / all; sys = 100.0 * (g.K - kernel - (g.I - idle)) / all; }
        foreach (var p in g.P.Values) { Proc o; if (first || !now.TryGetValue(p.Id, out o) || o.Born != p.Born) continue; p.Use = (p.Cpu - o.Cpu) / 1e7 / sec * 100 / Environment.ProcessorCount; p.ReadS = (p.Read - o.Read) / sec; p.WriteS = (p.Written - o.Written) / sec; }
        double rx = 0, wr = 0; foreach (var n in g.N) { long[] o; if (first || !nets.TryGetValue(n.Key, out o)) continue; n.Value[2] = Math.Max(0, (long)((n.Value[0] - o[0]) / sec)); n.Value[3] = Math.Max(0, (long)((n.Value[1] - o[1]) / sec)); rx += n.Value[2]; wr += n.Value[3]; }
        now = g.P; nets = g.N; last = g.T; idle = g.I; kernel = g.K; user = g.U; if (first) return; var m = Sysinfo.Memory(); double[] v = { usr + sys, m.load, now.Values.Sum(p => p.ReadS + p.WriteS), rx + wr }; for (int i = 0; i < 4; i++) { graph[i].Enqueue(v[i]); if (graph[i].Count > 90) graph[i].Dequeue(); }
    }
    static string Rate(double b) { return b < 1 ? "0" : Win.Size(b) + "/s"; }
    static string Cpu(long t) { var s = TimeSpan.FromTicks(t); return (s.TotalHours >= 1 ? (int)s.TotalHours + ":" + s.Minutes.ToString("00") : s.Minutes.ToString()) + ":" + s.Seconds.ToString("00") + K.Loc.NumberFormat.NumberDecimalSeparator + (s.Milliseconds / 10).ToString("00"); }

    class Line { public object Key; public string[] Text; public IComparable[] By; public string Id; }
    IEnumerable<Line> Lines()
    {
        if (tab == 3) return nets.Select(n => new Line { Key = n.Key, Id = n.Key, Text = new[] { n.Key, Rate(n.Value[2]), Rate(n.Value[3]), Win.Size(n.Value[0]), Win.Size(n.Value[1]) }, By = new IComparable[] { n.Key, n.Value[2], n.Value[3], n.Value[0], n.Value[1] } });
        int mine = Process.GetCurrentProcess().SessionId; var ps = now.Values.Where(p => scope == 0 || scope == 1 && p.Session == mine || scope == 2 && p.Session != mine || scope == 3 && p.Use > .05); return ps.Select(p => new Line { Key = p, Id = p.Id.ToString(), Text = tab == 0 ? new[] { p.Name, p.Use.ToString("0.0", K.Loc), Cpu(p.Cpu), p.Threads.ToString(), p.Id.ToString() } : tab == 1 ? new[] { p.Name, Win.Size(p.Mem), Win.Size(p.Own), p.Threads.ToString(), p.Handles.ToString(), p.Id.ToString() } : new[] { p.Name, Rate(p.ReadS), Rate(p.WriteS), Win.Size(p.Read), Win.Size(p.Written), p.Id.ToString() }, By = tab == 0 ? new IComparable[] { p.Name.ToLowerInvariant(), p.Use, p.Cpu, p.Threads, p.Id } : tab == 1 ? new IComparable[] { p.Name.ToLowerInvariant(), p.Mem, p.Own, p.Threads, p.Handles, p.Id } : new IComparable[] { p.Name.ToLowerInvariant(), p.ReadS, p.WriteS, p.Read, p.Written, p.Id } });
    }
    double RowWidth { get { return Math.Max(200, (list.ActualWidth > 0 ? list.ActualWidth : 860) - 40); } }
    static void Cells(Grid g, int n) { g.ColumnDefinitions.Clear(); for (int i = 0; i < n; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(i == n - 1 && n > 4 ? 76 : 104) }); }
    void Draw()
    {
        var c = Cols[tab]; if (sort >= c.Length) sort = 1; Cells(heads, c.Length); heads.Children.Clear(); for (int i = 0; i < c.Length; i++) { int k = i; var t = U.T(c[i] + (i == sort ? up ? "  \u25B4" : "  \u25BE" : ""), 11.5, i == sort, "Text2"); t.HorizontalAlignment = i == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right; t.Margin = new Thickness(0, 4, 0, 4); var b = K.Bare(new Border { Background = Brushes.Transparent, Child = t }, "Sort by " + c[i], () => { if (sort == k) up = !up; else { sort = k; up = k == 0; } Draw(); }); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; Grid.SetColumn(b, i); heads.Children.Add(b); }
        var q = find.Text.Trim(); var some = Lines().Where(l => q == "" || l.Text[0].IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 || l.Id == q); some = up ? some.OrderBy(l => l.By[sort]) : some.OrderByDescending(l => l.By[sort]); var rows = some.ToList(); var pick = Picked == null ? null : list.SelectedItem is ListBoxItem ? ((Line)((ListBoxItem)list.SelectedItem).Tag).Id : null;
        // The rows stay and only their words change, so the list doesn't jump.
        while (list.Items.Count > rows.Count) list.Items.RemoveAt(list.Items.Count - 1); int sel = -1; for (int i = 0; i < rows.Count; i++)
        {
            ListBoxItem it; if (i < list.Items.Count) it = (ListBoxItem)list.Items[i]; else { it = new ListBoxItem { Height = 24, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = new Grid { Margin = new Thickness(3, 0, 3, 0) } }; list.Items.Add(it); } var g = (Grid)it.Content; g.Width = RowWidth; if (g.Children.Count != c.Length) { g.Children.Clear(); Cells(g, c.Length); for (int k = 0; k < c.Length; k++) { var t = new TextBlock { FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = k == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right }; Grid.SetColumn(t, k); g.Children.Add(t); } } for (int k = 0; k < c.Length; k++) { var t = (TextBlock)g.Children[k]; if (t.Text != rows[i].Text[k]) t.Text = rows[i].Text[k]; } it.Tag = rows[i]; AutomationProperties.SetName(it, string.Join(", ", rows[i].Text)); if (rows[i].Id == pick) sel = i;
        }
        if (list.SelectedIndex != sel) list.SelectedIndex = sel; stop.Visibility = tab == 3 ? Visibility.Hidden : Visibility.Visible; Foot();
    }
    object Picked { get { var i = list.SelectedItem as ListBoxItem; return i == null || i.Tag == null ? null : ((Line)i.Tag).Key; } }

    void Foot()
    {
        var g = new Grid { Margin = new Thickness(16, 10, 16, 14) }; for (int i = 0; i < 3; i++) g.ColumnDefinitions.Add(new ColumnDefinition()); var m = Sysinfo.Memory(); Func<string, string, uint, FrameworkElement> f = (a, b, c) => { var d = new DockPanel { Height = 22, Margin = new Thickness(6, 0, 6, 0) }; var v = U.T(b, 12); if (c != 0) v.Foreground = U.B(c); DockPanel.SetDock(v, Side.Right); d.Children.Add(v); d.Children.Add(U.T(a, 12, false, "Text2")); return d; }; Action<int, UIElement[]> put = (i, x) => { var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; foreach (var y in x) p.Children.Add(y); Grid.SetColumn(p, i); g.Children.Add(p); }; var ps = now.Values;
        if (tab == 0) { put(0, new UIElement[] { f("System:", sys.ToString("0.00", K.Loc) + "%", 0xFF453A), f("User:", usr.ToString("0.00", K.Loc) + "%", 0x0A84FF), f("Idle:", Math.Max(0, 100 - sys - usr).ToString("0.00", K.Loc) + "%", 0) }); put(2, new UIElement[] { f("Threads:", ps.Sum(p => p.Threads).ToString("#,0", K.Loc), 0), f("Processes:", ps.Count.ToString("#,0", K.Loc), 0), f("Cores:", Environment.ProcessorCount.ToString(), 0) }); }
        else if (tab == 1) { put(0, new UIElement[] { f("Physical Memory:", Win.Size(m.total), 0), f("Memory Used:", Win.Size(m.total - m.free), 0), f("Available:", Win.Size(m.free), 0) }); put(2, new UIElement[] { f("Committed:", Win.Size(m.pageTotal - m.pageFree), 0), f("Commit Limit:", Win.Size(m.pageTotal), 0), f("Pressure:", m.load + "%", m.load < 75 ? 0x30D158u : m.load < 90 ? 0xFFD60Au : 0xFF453Au) }); }
        else if (tab == 2) put(0, new UIElement[] { f("Read/s:", Rate(ps.Sum(p => p.ReadS)), 0x0A84FF), f("Written/s:", Rate(ps.Sum(p => p.WriteS)), 0xFF453A) }); else put(0, new UIElement[] { f("Received/s:", Rate(nets.Values.Sum(n => n[2])), 0x0A84FF), f("Sent/s:", Rate(nets.Values.Sum(n => n[3])), 0xFF453A) });
        var c2 = new DockPanel { Margin = new Thickness(10, 0, 10, 0) }; var h = U.T(new[] { "CPU Load", "Memory Pressure", "Data", "Data" }[tab], 11, false, "Text2"); h.HorizontalAlignment = HorizontalAlignment.Center; DockPanel.SetDock(h, Side.Top); c2.Children.Add(h); var cv = new Canvas { Width = 240, Height = 54, ClipToBounds = true }; var q = graph[tab].ToList(); double top = tab < 2 ? 100 : Math.Max(1024, q.Count == 0 ? 0 : q.Max()); var pts = new PointCollection(q.Select((v, i) => new Point(240 - (q.Count - 1 - i) * 240.0 / 89, 54 - 52 * Math.Min(1, v / top)))); uint col = tab == 1 ? m.load < 75 ? 0x30D158u : m.load < 90 ? 0xFFD60Au : 0xFF453Au : 0x0A84FFu; if (pts.Count > 1) { var fill = new PointCollection(pts); fill.Add(new Point(240, 54)); fill.Add(new Point(pts[0].X, 54)); cv.Children.Add(new Polygon { Points = fill, Fill = U.B(col, 70) }); cv.Children.Add(new Polyline { Points = pts, Stroke = U.B(col), StrokeThickness = 1.4 }); } c2.Children.Add(U.Dyn(new Border { Child = cv, Width = 240, Height = 54, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 4, 0, 0) }, Border.BackgroundProperty, "Ctl")); Grid.SetColumn(c2, 1); g.Children.Add(c2); foot.Child = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = g }, Border.BorderBrushProperty, "Line");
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
        var a = Look(); System.Threading.Thread.Sleep(700); var end = DateTime.Now.AddMilliseconds(300); while (DateTime.Now < end) { } var b = Look(); last = default(DateTime); Use(a); Use(b); int me = Process.GetCurrentProcess().Id; K.Must(now.ContainsKey(me) && now[me].Name == "Activity Monitor", "finds itself"); K.Must(now[me].Use > 0 && now[me].Use < 100 && now[me].Mem > 10000000, "own use " + now[me].Use + " " + now[me].Mem); using (var p = Process.GetCurrentProcess()) K.Must(Math.Abs(p.WorkingSet64 - now[me].Mem) < 60000000 && p.StartTime.ToFileTime() == now[me].Born, "same as Windows says"); K.Must(sys + usr > 0 && sys + usr <= 100.5, "load " + sys + " " + usr);
        reading = true; for (int i = 0; i < 60; i++) { graph[0].Enqueue(15 + 10 * Math.Sin(i / 5.0) + i % 7); graph[1].Enqueue(55 + i % 3); } See(0); list.SelectedIndex = 1; App.Shot(dir + "/act-cpu.png"); See(1); App.Shot(dir + "/act-mem.png"); See(2); App.Shot(dir + "/act-disk.png"); See(3); App.Shot(dir + "/act-net.png"); See(0); find.Text = "explorer"; K.Must(list.Items.Count >= 1, "search"); find.Text = "";
        using (var x = Process.Start(new ProcessStartInfo("ping.exe", "-n 30 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true })) { Use(Look()); K.Must(now.ContainsKey(x.Id), "new process"); End(now[x.Id], true); K.Must(x.WaitForExit(3000), "force quit"); } Theme(true); See(0); App.Shot(dir + "/act-light.png");
    }
}
