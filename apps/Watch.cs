// Runs shortcuts, and waits quietly for the moments that start an automation. It lives only while an automation is switched on.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Step = System.Collections.Generic.Dictionary<string, object>;

class Cut { public string Id = Store.Id(), Name = "New Shortcut", Flags = "", Folder = ""; public int Sign = 0xE945; public uint Color = 0x0A84FF; public DateTime Last; public List<Step> Steps = new List<Step>(); public bool Has(char f) { return Flags.IndexOf(f) >= 0; } }
class Auto { public string Id = Store.Id(), Name = "", Cut = ""; public bool On = true; public Step When = new Step(); public List<Step> Steps = new List<Step>(); public DateTime Last; }

static class Cuts
{
    public static List<Cut> All = new List<Cut>(); public static List<Auto> Autos = new List<Auto>(); public static List<string> Folders = new List<string>(); const string F = "shortcuts.txt";
    public static List<Step> Steps(string json) { try { var o = Ai.Json.DeserializeObject(json == "" ? "[]" : json) as object[]; return o == null ? new List<Step>() : o.OfType<Step>().Where(s => Act.Of(s) != null).ToList(); } catch (ArgumentException) { return new List<Step>(); } }
    static Step One(string json) { try { return Ai.Json.DeserializeObject(json) as Step ?? new Step(); } catch (ArgumentException) { return new Step(); } }
    public static void Load()
    {
        All.Clear(); Autos.Clear(); Folders.Clear(); foreach (var r in Store.Read(F)) { int g; uint c; if (r[0] == "folder") Folders.Add(Store.At(r, 1)); else if (r[0] == "cut") { if (!int.TryParse(Store.At(r, 3), out g)) g = 0xE945; if (!uint.TryParse(Store.At(r, 4), System.Globalization.NumberStyles.HexNumber, null, out c)) c = U.Blue; All.Add(new Cut { Id = Store.At(r, 1), Name = Store.At(r, 2), Sign = g, Color = c, Flags = Store.At(r, 5), Steps = Steps(Store.At(r, 6)), Folder = Store.At(r, 7), Last = Store.D(Store.At(r, 8)) ?? DateTime.MinValue }); } else if (r[0] == "auto") Autos.Add(new Auto { Id = Store.At(r, 1), Name = Store.At(r, 2), On = Store.At(r, 3) == "1", When = One(Store.At(r, 4)), Steps = Steps(Store.At(r, 5)), Cut = Store.At(r, 6), Last = Store.D(Store.At(r, 7)) ?? DateTime.MinValue }); }
    }
    public static void Save()
    {
        Store.Write(F, Folders.Select(f => new[] { "folder", f }).Concat(All.Select(c => new[] { "cut", c.Id, c.Name, c.Sign.ToString(), c.Color.ToString("X6"), c.Flags, Ai.Json.Serialize(c.Steps), c.Folder, Store.D(c.Last) })).Concat(Autos.Select(a => new[] { "auto", a.Id, a.Name, a.On ? "1" : "", Ai.Json.Serialize(a.When), Ai.Json.Serialize(a.Steps), a.Cut, Store.D(a.Last) }))); Watch.Wake();
    }
    public static List<Step> Of(Auto a) { var c = a.Cut == "" ? null : All.FirstOrDefault(x => x.Id == a.Cut); return c == null ? a.Steps : c.Steps; }

    // What starts an automation: name, words, sign, color.
    public static readonly object[][] Kinds = { new object[] { "time", "Time of Day", 0xE823, U.Orange }, new object[] { "app", "App", 0xE8A7, U.Blue }, new object[] { "battery", "Battery Level", 0xE83F, U.Green }, new object[] { "power", "Charger", 0xE945, U.Green }, new object[] { "display", "External Display", 0xE7F4, U.Blue }, new object[] { "focus", "Do Not Disturb", 0xE708, U.Indigo }, new object[] { "screenshot", "Screenshot", 0xE722, U.Gray }, new object[] { "notification", "Notification", 0xEA8F, U.Red }, new object[] { "wifi", "Wi\u2011Fi", 0xE701, U.Blue }, new object[] { "login", "Login", 0xE77B, U.Gray } };
    public static object[] Kind(Step w) { return Kinds.FirstOrDefault(k => (string)k[0] == Ai.S(w, "when")) ?? Kinds[0]; }
    static readonly string[] DayNames = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
    public static string Say(Step w)
    {
        bool on = Ai.B(w, "on", true); switch (Ai.S(w, "when"))
        {
            case "time": { var d = Ai.S(w, "days", "1234567"); return "At " + Ai.S(w, "at", "08:00") + (d.Length == 7 ? ", every day" : d == "12345" ? ", on weekdays" : d == "67" ? ", at the weekend" : ", " + string.Join(", ", d.Where(char.IsDigit).Select(c => DayNames[Math.Max(0, Math.Min(6, c - '1'))]))); }
            case "app": return "When " + Ai.S(w, "app", "an app") + (on ? " is opened" : " is closed"); case "battery": return "When the battery " + (on ? "falls below " : "rises above ") + Ai.S(w, "level", "20") + "%"; case "power": return "When the charger is " + (on ? "connected" : "disconnected"); case "display": return "When an external display is " + (on ? "connected" : "disconnected");
            case "focus": return "When Do Not Disturb is turned " + (on ? "on" : "off"); case "screenshot": return "When a screenshot is taken"; case "notification": return "When a notification arrives" + (Ai.S(w, "app") == "" ? "" : " from " + Ai.S(w, "app")) + (Ai.S(w, "text") == "" ? "" : " with \u201C" + Ai.S(w, "text") + "\u201D"); case "wifi": return "When this PC joins " + (Ai.S(w, "name") == "" ? "any network" : Ai.S(w, "name")); case "login": return "When you log in";
        }
        return "Never";
    }
    public static bool Good(Step w) { return w != null && Kinds.Any(k => (string)k[0] == Ai.S(w, "when")); }
}

// Runs steps on a background thread and shows a small live activity at the top of the screen when it takes a moment.
static class Runner
{
    public static bool Busy;
    public static void Go(string name, uint color, IEnumerable<Step> steps, IList<string> files, Action<Exception, Act.Run_> done, bool quiet = false)
    {
        var all = steps.ToList(); bool stop = false; var pill = quiet || App.Testing ? null : new Pill(name, color, () => stop = true); if (pill != null) K_.After(500, () => { if (!pill.Over) pill.Show(); }); Busy = true; var last = new Act.Run_();
        U.Async(() => { foreach (var f in files == null || files.Count == 0 ? new[] { "" } : (IEnumerable<string>)files) { last = new Act.Run_ { File = f, Stop = () => stop }; int i = 0; foreach (var s in all) { if (stop) break; if (pill != null) { double at = (double)i++ / all.Count; var w = Act.Say(s); pill.Dispatcher.BeginInvoke((Action)(() => pill.At(at, w))); } Act.One(s, last); } } return 0; },
            r => { Busy = false; if (pill != null) pill.End(null); if (!stop && last.Result != "" && all.Count > 0 && new[] { "ask", "read" }.Contains(Ai.S(all.Last(), "do")) && !quiet) Act.Toast(name, last.Result); done(null, last); },
            e => { Busy = false; if (pill != null) pill.End(e.Message); else if (quiet) Act.Toast(name + " couldn\u2019t finish", e.Message); done(e, last); });
    }
}
static class K_ { public static void After(int ms, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); a(); }; t.Start(); } }

class Pill : Window
{
    public bool Over; readonly TextBlock head = new TextBlock { Foreground = Brushes.White, FontSize = 12.5, FontWeight = FontWeights.SemiBold }, sub = new TextBlock { Foreground = U.B(0xFFFFFF, 170), FontSize = 11, MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis }; readonly Border bar = new Border { Height = 3, CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
    [DllImport("user32")] static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32")] static extern int SetWindowLongW(IntPtr h, int i, int v);
    public Pill(string name, uint color, Action stop)
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; Title = "Shortcut"; head.Text = name; bar.Background = U.B(color); var p = new StackPanel { MinWidth = 170, Margin = new Thickness(11, 0, 11, 0) }; p.Children.Add(head); p.Children.Add(sub); p.Children.Add(new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Background = U.B(0xFFFFFF, 50), Margin = new Thickness(0, 5, 0, 0), Child = bar });
        var d = new DockPanel(); d.Children.Add(U.Badge(0xE945, color, 26)); var x = K.Bare(new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = U.B(0xFFFFFF, 46), Child = new TextBlock { Text = "\uE71A", FontFamily = U.Icons, FontSize = 9, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }, "Stop", () => { stop(); End("Stopped"); }); DockPanel.SetDock(x, System.Windows.Controls.Dock.Right); d.Children.Add(x); d.Children.Add(p);
        Content = new Border { CornerRadius = new CornerRadius(24), Background = U.B(0x0A0A0C, 244), BorderBrush = U.B(0xFFFFFF, 40), BorderThickness = new Thickness(1), Padding = new Thickness(11, 8, 11, 8), Child = d }; SizeChanged += (s, e) => { var a = SystemParameters.WorkArea; Left = a.Left + (a.Width - ActualWidth) / 2; Top = a.Top + 8; }; SourceInitialized += (s, e) => { var h = new WindowInteropHelper(this).Handle; SetWindowLongW(h, -20, GetWindowLongW(h, -20) | 0x80 | 0x8000000); };
    }
    public void At(double k, string what) { if (Over) return; sub.Text = what; bar.Width = 170 * k; }
    public void End(string error) { if (Over) return; Over = true; if (error == null && !IsVisible) { Close(); return; } bar.Width = 170; sub.Text = error ?? "Done"; if (error != null) { sub.TextTrimming = TextTrimming.None; sub.TextWrapping = TextWrapping.Wrap; bar.Background = U.B(0xFF453A); if (!IsVisible) Show(); } K_.After(error == null ? 900 : 5000, Close); }
}

static class Watch
{
    const string Run_ = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run", Name = "Macam Shortcuts", Title = "MacamShortcutsWatch";
    static string Me { get { return Path.Combine(App.Dir, "Shortcuts.exe"); } }
    // Starts with Windows only while an automation is on; without one nothing stays behind.
    public static void Wake()
    {
        if (App.Testing) return; bool want = Cuts.Autos.Any(a => a.On); U.Try(() => { if (want) Reg.Set(Run_, Name, "\"" + Me + "\" --watch --login"); else using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Run_.Substring(5), true)) if (k != null) k.DeleteValue(Name, false); });
        Mutex m; if (want && !Mutex.TryOpenExisting(Title, out m)) Process.Start(new ProcessStartInfo(Me, "--watch") { UseShellExecute = false });
    }

    delegate void Hook(IntPtr h, uint ev, IntPtr w, int o, int c, uint t, uint ms);
    [DllImport("user32")] static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, Hook p, uint pid, uint tid, uint f);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("psapi")] static extern bool EmptyWorkingSet(IntPtr p);
    static Hook keep; static readonly HashSet<uint> seen = new HashSet<uint>(); static readonly Dictionary<string, DateTime> fired = new Dictionary<string, DateTime>(); static readonly List<FileSystemWatcher> files = new List<FileSystemWatcher>(); static readonly HashSet<string> own = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static int battery = -1, screens = -1; static bool plugged, quiet; static string net; static DateTime since = DateTime.Now;

    public static int Run(bool login)
    {
        bool first; var one = new Mutex(true, Title, out first); if (!first) return 0; var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.DispatcherUnhandledException += (s, e) => { App.Log(e.Exception); e.Handled = true; };
        using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml")) U.Res = app.Resources = (ResourceDictionary)System.Windows.Markup.XamlReader.Load(s); SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher)); Cuts.Load(); if (!Cuts.Autos.Any(a => a.On)) return 0;
        // The menu bar tells this window about new notifications.
        var src = new HwndSource(new HwndSourceParameters(Title) { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80, Width = 0, Height = 0 }); src.AddHook(Said);
        var list = new FileSystemWatcher(Store.Dir, "shortcuts.txt") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName, EnableRaisingEvents = true }; Action again = () => app.Dispatcher.BeginInvoke((Action)(() => K_.After(300, () => { Cuts.Load(); if (!Cuts.Autos.Any(a => a.On)) app.Shutdown(); }))); list.Changed += (s, e) => again(); list.Renamed += (s, e) => again(); list.Created += (s, e) => again();
        foreach (var d in new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots") }.Where(Directory.Exists)) { var w = new FileSystemWatcher(d) { EnableRaisingEvents = true, NotifyFilter = NotifyFilters.FileName }; w.Created += (s, e) => { if (Shot(e.FullPath) && !Runner.Busy) app.Dispatcher.BeginInvoke((Action)(() => K_.After(700, () => { if (File.Exists(e.FullPath) && !own.Contains(e.FullPath)) { own.Add(e.FullPath); Fire("screenshot", x => true, e.FullPath); } }))); }; files.Add(w); }
        foreach (var p in Process.GetProcesses()) using (p) seen.Add((uint)p.Id); keep = (h, ev, w, o, c, t, ms) => { uint pid; GetWindowThreadProcessId(h, out pid); if (pid != 0 && seen.Add(pid)) Opened(pid); }; SetWinEventHook(3, 3, IntPtr.Zero, keep, 0, 0, 0);
        Look(true); if (login) K_.After(4000, () => Fire("login", x => true, null)); var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) }; int n = 0; tick.Tick += (s, e) => { Look(false); if (++n == 2 || n % 120 == 0) using (var me = Process.GetCurrentProcess()) EmptyWorkingSet(me.Handle); }; tick.Start(); app.Run(); GC.KeepAlive(one); return 0;
    }
    public static bool Shot(string f) { return Regex.IsMatch(Path.GetFileName(f), @"^(?:screen ?shot|tangkapan layar|cuplikan layar).*\.(?:png|jpe?g)$", RegexOptions.IgnoreCase) || Path.GetFileName(Path.GetDirectoryName(f)) == "Screenshots" && Regex.IsMatch(f, @"\.(?:png|jpe?g)$", RegexOptions.IgnoreCase); }
    static bool Uses(string kind) { return Cuts.Autos.Any(a => a.On && Ai.S(a.When, "when") == kind); }
    // Every five seconds: the clock, the battery, the charger, the screens. The rest is only looked at when something waits for it.
    static void Look(bool first)
    {
        var now = DateTime.Now; foreach (var a in Cuts.Autos.Where(a => a.On && Due(a.When, since, now)).ToList()) Start(a, null); since = now; var p = System.Windows.Forms.SystemInformation.PowerStatus; int b = (int)Math.Round(p.BatteryLifePercent * 100); bool on = p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online; int sc = System.Windows.Forms.Screen.AllScreens.Length;
        if (!first) { int was = battery; if (was != b) Fire("battery", w => { int l = (int)Ai.N(w, "level", 20); return Ai.B(w, "on", true) ? was >= l && b < l : was <= l && b > l; }, null); if (on != plugged) Fire("power", w => Ai.B(w, "on", true) == on, null); if (sc != screens) { bool more = sc > screens; Fire("display", w => Ai.B(w, "on", true) == more, null); } }
        battery = b; plugged = on; screens = sc; if (Uses("focus")) { bool q = quiet; try { q = Snd.Focus; } catch (COMException) { } if (!first && q != quiet) Fire("focus", w => Ai.B(w, "on", true) == q, null); quiet = q; } if (Uses("wifi")) { var c = Windows.Networking.Connectivity.NetworkInformation.GetInternetConnectionProfile(); var s = c != null && c.IsWlanConnectionProfile ? c.ProfileName : ""; if (!first && net != null && s != net && s != "") Fire("wifi", w => Ai.S(w, "name") == "" || Ai.S(w, "name").Equals(s, StringComparison.CurrentCultureIgnoreCase), null); net = s; }
    }
    // Did this time of day pass between two looks?
    public static bool Due(Step w, DateTime from, DateTime to)
    {
        TimeSpan t; if (Ai.S(w, "when") != "time" || !TimeSpan.TryParse(Ai.S(w, "at", "08:00"), out t)) return false; if ((to - from).TotalMinutes > 10) from = to.AddMinutes(-10); foreach (var d in new[] { from.Date, to.Date }.Distinct()) { var at = d + t; int n = ((int)d.DayOfWeek + 6) % 7 + 1; if (at > from && at <= to && Ai.S(w, "days", "1234567").Contains(n.ToString())) return true; } return false;
    }
    static string NameOf(Process p) { try { var v = p.MainModule.FileVersionInfo; return p.ProcessName + "|" + v.FileDescription + "|" + v.ProductName; } catch (System.ComponentModel.Win32Exception) { return p.ProcessName; } catch (InvalidOperationException) { return ""; } }
    static bool Fits(string app, string names) { return app != "" && names.Split('|').Any(n => n.Equals(app, StringComparison.CurrentCultureIgnoreCase) || n.Replace(" ", "").Equals(app.Replace(" ", ""), StringComparison.CurrentCultureIgnoreCase)); }
    static void Opened(uint pid)
    {
        if (!Uses("app")) return; Process p; try { p = Process.GetProcessById((int)pid); } catch (ArgumentException) { return; } var names = NameOf(p); if (Process.GetProcessesByName(p.ProcessName).Length < 2 || p.StartTime > DateTime.Now.AddSeconds(-30)) Fire("app", w => Ai.B(w, "on", true) && Fits(Ai.S(w, "app"), names), null);
        if (!Cuts.Autos.Any(a => a.On && Ai.S(a.When, "when") == "app" && !Ai.B(a.When, "on", true) && Fits(Ai.S(a.When, "app"), names))) { p.Dispose(); return; } try { p.EnableRaisingEvents = true; p.Exited += (s, e) => Application.Current.Dispatcher.BeginInvoke((Action)(() => Fire("app", w => !Ai.B(w, "on", true) && Fits(Ai.S(w, "app"), names), null))); } catch (System.ComponentModel.Win32Exception) { }
    }
    static IntPtr Said(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
    {
        if (m != 0x4A) return IntPtr.Zero; var c = (App.Copy)Marshal.PtrToStructure(l, typeof(App.Copy)); if (c.id != (IntPtr)0x4D44 || c.size <= 0 || c.size > 4000) return IntPtr.Zero; done = true; var p = Marshal.PtrToStringUni(c.data, c.size / 2).Split('\n'); var app = p[0]; var text = string.Join(" ", p.Skip(1));
        if (app.IndexOf("MacamMac.Shortcuts", StringComparison.OrdinalIgnoreCase) < 0) Application.Current.Dispatcher.BeginInvoke((Action)(() => Fire("notification", x => (Ai.S(x, "app") == "" || app.IndexOf(Ai.S(x, "app"), StringComparison.CurrentCultureIgnoreCase) >= 0) && (Ai.S(x, "text") == "" || text.IndexOf(Ai.S(x, "text"), StringComparison.CurrentCultureIgnoreCase) >= 0), null))); return (IntPtr)1;
    }
    static void Fire(string kind, Func<Step, bool> fits, string file) { foreach (var a in Cuts.Autos.Where(a => a.On && Ai.S(a.When, "when") == kind && fits(a.When)).ToList()) Start(a, file); }
    static void Start(Auto a, string file)
    {
        DateTime last; if (fired.TryGetValue(a.Id, out last) && (DateTime.Now - last).TotalSeconds < 8) return; fired[a.Id] = DateTime.Now;   // An automation can't set itself off again and again.
        Runner.Go(a.Name == "" ? Cuts.Say(a.When) : a.Name, U.Orange, Cuts.Of(a), file == null ? null : new[] { file }, (e, r) => { if (e != null) App.Log(e); if (r.File != "") own.Add(r.File); }, true);
    }
}
