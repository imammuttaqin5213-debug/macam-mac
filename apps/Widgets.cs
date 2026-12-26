// The Widgets pages of System Settings: make widgets for the desktop and change every one of them on its own.
// Each widget is one text value of the key below; the dock mod watches the key and draws them, also the pictures shown here.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using DS = Dock;
using Path = System.IO.Path;

// What one widget is: "kind=weather;size=m;x=60;..." with ; = % and line ends as %XX.
class Rec
{
    public const string Key = @"HKCU\Software\MacamMac\Widgets";
    public string Id; public readonly SortedDictionary<string, string> F = new SortedDictionary<string, string>(StringComparer.Ordinal);
    public string this[string k] { get { string v; return F.TryGetValue(k, out v) ? v : ""; } set { if (string.IsNullOrEmpty(value)) F.Remove(k); else F[k] = value; } }
    public int Int(string k, int def) { int v; return int.TryParse(this[k], out v) ? v : def; }
    public bool Built { get { return Id != null && Id.StartsWith("b"); } }
    public static Rec Parse(string id, string t)
    {
        var r = new Rec { Id = id };
        foreach (var p in (t ?? "").Split(';')) { int e = p.IndexOf('='); if (e > 0) r[p.Substring(0, e)] = Plain(p.Substring(e + 1)); }
        return r;
    }
    static string Plain(string s)
    {
        var o = new System.Text.StringBuilder(); int n;
        for (int i = 0; i < s.Length; i++) if (s[i] == '%' && i + 2 < s.Length && int.TryParse(s.Substring(i + 1, 2), System.Globalization.NumberStyles.HexNumber, null, out n)) { o.Append((char)n); i += 2; } else o.Append(s[i]);
        return o.ToString();
    }
    public override string ToString() { return string.Join(";", F.Select(p => p.Key + "=" + string.Concat(p.Value.Select(c => c == ';' || c == '=' || c == '%' || c < 32 ? "%" + ((int)c).ToString("X2") : c.ToString())))); }
    public static Rec Load(string id) { return Parse(id, Widgets.Fake != null ? Widgets.Fake.ContainsKey(id) ? Widgets.Fake[id] : "" : Reg.Str(Key, id)); }
    public static List<Rec> Mine() { return (Widgets.Fake != null ? Widgets.Fake.Keys.ToArray() : Reg.Names(Key)).Where(n => n.StartsWith("w")).OrderBy(n => n, StringComparer.Ordinal).Select(Load).ToList(); }
    // Only what was changed here is written: the widget may have been moved on the desktop meanwhile.
    public void Set(string k, object v)
    {
        this[k] = Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture); Later[k] = this[k]; if (tick == null) { tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) }; tick.Tick += (s, e) => { tick.Stop(); U.Try(Write); }; } if (!tick.IsEnabled) tick.Start();
        Widgets.Changed(this);
    }
    readonly Dictionary<string, string> Later = new Dictionary<string, string>(); DispatcherTimer tick;
    public void Write()
    {
        if (Later.Count == 0) return; var now = Load(Id); foreach (var p in Later) now[p.Key] = p.Value; Later.Clear(); now.Save();
    }
    public void Save()
    {
        var t = ToString(); if (Widgets.Fake != null) { if (t == "") Widgets.Fake.Remove(Id); else Widgets.Fake[Id] = t; return; }
        if (t == "") Delete(); else Reg.Set(Key, Id, t);
    }
    public void Delete() { Later.Clear(); if (Widgets.Fake != null) { Widgets.Fake.Remove(Id); return; } using (var k = Registry.CurrentUser.CreateSubKey(Key.Substring(5))) k.DeleteValue(Id, false); }
    static long last;
    public static string NewId() { long n = (DateTime.UtcNow.Ticks - 621355968000000000L) / 10000; last = Math.Max(last + 1, n); return "w" + last; }
}

static class Widgets
{
    public static Dictionary<string, string> Fake;   // For the self-check: nothing of the person is read or written.
    class Kind { public string Id, Name, Sizes, Text, Cat; public int Glyph; public uint Color; }
    static Kind K(string id, string name, string sizes, int glyph, uint color, string cat, string text) { return new Kind { Id = id, Name = name, Sizes = sizes, Glyph = glyph, Color = color, Cat = cat, Text = text }; }
    // The ids and sizes are those of kMine in the dock mod.
    static readonly Kind[] Kinds = {
        K("clock", "Clock", "smlxvc", 0xE823, U.Dark, "Time", "The time on a dial, alone or with cities of the world."), K("digital", "Digital Clock", "smlcpt", 0xEC92, U.Orange, "Time", "The time in large digits with the date."),
        K("world", "World Clock", "smlp", 0xE774, U.Blue, "Time", "What time it is in the cities you choose."), K("timer", "Timer", "smcp", 0xE916, U.Orange, "Time", "Start, pause and set a timer right on the desktop."),
        K("countdown", "Countdown", "smcp", 0xE787, U.Pink, "Time", "How many days are left until your big day."), K("year", "Year Progress", "smlp", 0xE9D2, U.Orange, "Time", "A dot for every day of the year."),
        K("date", "Date", "scp", 0xE787, U.Red, "Calendar", "Today's date and what comes next."), K("month", "Month", "smlxvt", 0xE787, U.Red, "Calendar", "The month at a glance."), K("events", "Up Next", "smlxvt", 0xE8BF, U.Red, "Calendar", "Your coming events from Calendar."),
        K("reminders", "Reminders", "smlxvt", 0xE8FD, U.Orange, "Calendar", "Your list. Click a circle to complete a reminder."),
        K("weather", "Weather", "smlxvtcp", 0xE9CA, U.Cyan, "Weather", "Real weather now, by the hour and for the coming days."), K("moon", "Moon", "smc", 0xE708, U.Indigo, "Weather", "The moon as it is tonight."),
        K("music", "Music", "smltcp", 0xE8D6, U.Pink, "Media", "What is playing, with its cover and buttons."), K("photo", "Photo", "smlxvtcp", 0xE91B, U.Teal, "Media", "One photo, or a folder that changes by itself."),
        K("note", "Note", "smlxvtp", 0xE70B, 0xE3AE00, "Words", "Your own words, always in sight."), K("quote", "Quote", "smlp", 0xE8BD, U.Purple, "Words", "A new thought every day."),
        K("battery", "Battery", "smcp", 0xE83F, U.Green, "System", "The charge of this computer."), K("system", "System", "smltp", 0xE950, U.Gray, "System", "Processor, memory and disk, live."), K("storage", "Storage", "smp", 0xEDA2, U.Gray, "System", "How much room your disks have."),
        K("network", "Network Speed", "smlp", 0xE774, U.Blue, "System", "Download and upload of the last minute."), K("uptime", "Up Time", "scp", 0xE823, U.Green, "System", "How long this computer has been on."), K("status", "Status", "sm", 0xE9E9, U.Gray, "System", "Wi‑Fi, Bluetooth, Dark Mode and Low Power."),
        K("controls", "Quick Controls", "smtp", 0xE9E9, U.Gray, "Controls", "Buttons and sliders of Control Center."), K("sliders", "Sound & Display", "smtp", 0xE767, U.Pink, "Controls", "Large sliders for volume and brightness."), K("apps", "Apps", "smlxvtp", 0xE80A, U.Blue, "Controls", "Open your favorite apps."),
        K("stack", "Smart Stack", "smlt", 0xE81E, U.Purple, "Suggestions", "Several widgets in one. Scroll over it to turn the page.") };
    static readonly string[] Cats = { "All Widgets", "Suggestions", "Time", "Calendar", "Weather", "Media", "Words", "System", "Controls" }, Picks = { "stack", "weather", "clock", "month", "photo", "system" };
    const string SizeIds = "smlxvtcp"; static readonly string[] SizeNames = { "Small", "Medium", "Large", "Extra Large", "Extra Large Portrait", "Tall", "Circle", "Capsule" };
    static readonly int[,] SizeOf = { { 164, 164 }, { 344, 164 }, { 344, 344 }, { 704, 344 }, { 344, 704 }, { 164, 344 }, { 164, 164 }, { 344, 76 } };
    static readonly string[] Shapes = { "Rounded", "Squircle", "Flower", "Hexagon", "Leaf", "Ticket", "Heart", "Arch" }, Fonts = { "System", "Rounded", "Serif", "Monospaced", "Narrow", "Handwritten", "Heavy" };
    // Whole looks at one click. What is not named goes back to how it was.
    static readonly string[] LookKeys = { "color", "color2", "bright", "clear", "blur", "corner", "shine", "shadow", "ink", "accent", "font", "shape", "alpha", "mono", "sky" };
    static readonly string[,] Looks = { { "Automatic", "" }, { "Clear", "clear=97;shine=150;shadow=60" }, { "Frost", "clear=62;blur=70;bright=18;shine=120" }, { "Midnight", "color=0B1026;color2=1C2A5A;clear=12;accent=7FB2FF" }, { "Ocean", "color=0F4C75;color2=3AA6B9;clear=18;accent=B8F2FF" }, { "Sunset", "color=E8505B;color2=F9A15A;clear=14;accent=FFF1C9" },
        { "Forest", "color=14342B;color2=3E7C59;clear=14;accent=CDEB8B" }, { "Rose", "color=B5476B;color2=E79AB0;clear=16;accent=FFE3EC" }, { "Lavender", "color=5B4B9A;color2=A695E0;clear=18;accent=FFE08A" }, { "Mono", "mono=1;clear=30;sky=0" }, { "Paper", "color=F7F1E3;clear=4;ink=3B3227;accent=C0563B;font=2;shine=40" }, { "Neon", "color=0A0A12;clear=10;accent=39FFB6;ink=F4F4FF;shine=170;font=3" } };
    class Own_ { public string Id, Name, Sub; public int Glyph; public uint Color; }
    static Own_ O(string id, string name, int glyph, uint color, string sub) { return new Own_ { Id = id, Name = name, Glyph = glyph, Color = color, Sub = sub }; }
    static readonly Own_[] Built = { O("b0", "Widget Group", 0xE80A, U.Blue, "Quick controls, battery, up time, calendar, system and status"), O("b1", "Control Center", 0xE9E9, U.Gray, "The controls on the right"), O("b4", "Clock Face", 0xE823, U.Dark, "The round dial"), O("b3", "Search Field", 0xE721, U.Gray, "Spotlight on the desktop"), O("b9", "Large Clock", 0xEC92, U.Orange, "The glass digits at the top") };

    static string at = "", find = ""; static int cat; static Rec cur;
    public static string Title { get { return at == "" ? "Widget" : Name(Rec.Load(at)); } }
    static Kind Of(Rec r) { return Kinds.FirstOrDefault(k => k.Id == r["kind"]) ?? Kinds[0]; }
    static string Name(Rec r) { if (r.Built) return Built.First(b => b.Id == r.Id).Name; var t = r["text"].Split('\n')[0].Trim(); return Of(r).Name + (t == "" ? "" : ": " + (t.Length > 26 ? t.Substring(0, 25) + "…" : t)); }

    // "widgets:add" and "widgets:w17..." come from the desktop. Returns the page to show.
    public static string Target(string page)
    {
        if (page == null || !page.StartsWith("widgets:")) return page; var id = page.Substring(8); if (id == "add") return "widgets.add";
        if (Built.Any(b => b.Id == id) || Rec.Mine().Any(r => r.Id == id)) { at = id; return "widgets.edit"; } return "widgets";
    }
    // While one of these pages is open the widgets on the desktop show their minus.
    static Mutex edit;
    public static void Editing(bool on)
    {
        if (App.Testing) return; if (on && edit == null) edit = new Mutex(false, @"Local\MacamWidgetEdit"); if (!on && edit != null) { edit.Dispose(); edit = null; }
    }
    static void Edit(string id) { at = id; App.Win.Go("widgets.edit"); if (App.Win.Current == "widgets.edit") App.Win.Refresh(); }

    // ---- Pictures, drawn by the dock itself ----
    [StructLayout(LayoutKind.Sequential)] struct Copy { public IntPtr id; public int size; public IntPtr data; }
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string c, string t);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr h, int m, IntPtr w, ref Copy c, int how, int ms, out IntPtr r);
    static readonly object one = new object(); static readonly Dictionary<string, BitmapSource> kept = new Dictionary<string, BitmapSource>(); static int seq;
    static BitmapSource Draw(string rec, double scale)
    {
        lock (one)
        {
            var host = FindWindowW(Environment.GetEnvironmentVariable("MACAM_WIDGET_HOST") ?? "WindhawkMacTahoeDesktopWidget", null); if (host == IntPtr.Zero) return null;
            var name = @"Local\MacamWidgetPic" + System.Diagnostics.Process.GetCurrentProcess().Id + "x" + ++seq; int room = 8 + 4 * (int)(900 * scale) * (int)(900 * scale);
            using (var map = MemoryMappedFile.CreateNew(name, room)) using (var v = map.CreateViewAccessor())
            {
                var s = name + "\n" + scale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "\n" + rec; var p = Marshal.StringToHGlobalUni(s); IntPtr r;
                try { var c = new Copy { id = (IntPtr)0x57504D, size = s.Length * 2, data = p }; if (SendMessageTimeoutW(host, 0x4A, IntPtr.Zero, ref c, 2, 4000, out r) == IntPtr.Zero || r == IntPtr.Zero) return null; } finally { Marshal.FreeHGlobal(p); }
                int w = v.ReadInt32(0), h = v.ReadInt32(4); if (w < 1 || h < 1 || 8L + 4L * w * h > room) return null; var px = new byte[w * h * 4]; v.ReadArray(8, px, 0, px.Length);
                var b = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null, px, w * 4); b.Freeze(); return b;
            }
        }
    }
    static double Dpi { get { var s = PresentationSource.FromVisual(App.Win); return s == null ? 1.25 : s.CompositionTarget.TransformToDevice.M11; } }
    static ImageBrush wall; static DateTime wallAt;
    static Brush Wall()
    {
        var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper"); if (!File.Exists(f)) return U.B(0x3A4660);
        if (wall == null || wallAt != File.GetLastWriteTime(f)) { wallAt = File.GetLastWriteTime(f); wall = new ImageBrush(Win.Thumb(f, 900)) { Stretch = Stretch.UniformToFill }; wall.Freeze(); } return wall;
    }
    // k: how large the picture is shown, 1 as on the desktop.
    static void Show(Image i, string rec, double k, Action<bool> done = null)
    {
        double scale = Math.Max(.4, Math.Min(3, k * Dpi)); var key = rec + "|" + scale + "|" + App.Win.IsLight; BitmapSource b; Action<BitmapSource> put = x => { i.Source = x; if (x != null) { i.Width = x.PixelWidth / scale * k; i.Height = x.PixelHeight / scale * k; } if (done != null) done(x != null); };
        if (kept.TryGetValue(key, out b)) { put(b); return; } U.Async(() => Draw(rec, scale), x => { if (x != null) { if (kept.Count > 150) kept.Clear(); kept[key] = x; } put(x); }, e => put(null));
    }
    static string Look(Rec r) { var c = Rec.Parse(r.Id, r.ToString()); foreach (var k in new[] { "x", "y", "on", "when", "lock", "top", "scale" }) c[k] = ""; if (r.Built) c["built"] = r.Id.Substring(1); return c.ToString(); }

    static Rec live; static Image pic; static double picK; static bool busy, again;
    public static void Changed(Rec r) { if (r == live) Repaint(); }
    static void Repaint()
    {
        if (busy) { again = true; return; } busy = true; var p = pic; Show(p, Look(live), picK, ok => { busy = false; if (again) { again = false; Repaint(); } });
    }

    // ---- Small parts ----
    static Button Bare(UIElement c, string name, Action a) { var b = new Button { Style = (Style)U.Res["Bare"], Content = c, ToolTip = name }; System.Windows.Automation.AutomationProperties.SetName(b, name); b.Click += (s, e) => U.Try(a); return b; }
    static FrameworkElement Choice(FrameworkElement c, string name, bool on, Action a, double round = 9)
    {
        var p = new StackPanel { Margin = new Thickness(0, 0, 4, 2) }; var b = new Border { Padding = new Thickness(3), CornerRadius = new CornerRadius(round), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Child = c, HorizontalAlignment = HorizontalAlignment.Center, Tag = "ring" }; if (on) U.Dyn(b, Border.BorderBrushProperty, "Accent"); p.Children.Add(b);
        var t = U.T(name, 10.5, on, on ? "Text" : "Text2"); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(2, 2, 2, 0); p.Children.Add(t); return Bare(p, name, a);
    }
    static Border Card(params UIElement[] c) { var p = new StackPanel(); foreach (var x in c) p.Children.Add(x); return U.Dyn(new Border { CornerRadius = new CornerRadius(12), Child = p, Margin = new Thickness(0, 0, 0, 16), Padding = new Thickness(12, 10, 12, 10) }, Border.BackgroundProperty, "Card"); }
    static FrameworkElement Wrap(string head, IEnumerable<FrameworkElement> all) { var p = new StackPanel { Margin = new Thickness(12, 9, 8, 7) }; p.Children.Add(U.T(head)); var w = new WrapPanel { Margin = new Thickness(-5, 7, 0, 0) }; foreach (var x in all) w.Children.Add(x); p.Children.Add(w); return p; }
    static TextBox Field(string v, string name, Action<string> set, bool lines = false)
    {
        var t = new TextBox { Text = v, FontSize = 13, Padding = lines ? new Thickness(7, 5, 7, 5) : new Thickness(7, 0, 7, 0), Template = (ControlTemplate)U.Res["FieldT"], AcceptsReturn = lines, TextWrapping = lines ? TextWrapping.Wrap : TextWrapping.NoWrap, MinHeight = lines ? 92 : 26, Width = lines ? double.NaN : 220, VerticalContentAlignment = lines ? VerticalAlignment.Top : VerticalAlignment.Center };
        U.Dyn(t, Control.ForegroundProperty, "Text"); U.Dyn(t, TextBox.CaretBrushProperty, "Text"); System.Windows.Automation.AutomationProperties.SetName(t, name); t.TextChanged += (s, e) => U.Try(() => set(t.Text.Replace("\r", ""))); return t;
    }
    static readonly uint[] Dots = { 0xFFFFFF, 0x8E8E93, 0x1C1C1E, 0xFF3B30, 0xFF9500, 0xFFCC00, 0x34C759, 0x30B0C7, 0x0A84FF, 0x5E5CE6, 0xBF5AF2, 0xFF2D55 };
    static FrameworkElement Colors(Rec r, string label, string key, string sub = null)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal }; var now = r[key]; Action<string> set = v => { r.Set(key, v); App.Win.Refresh(); };
        Action<FrameworkElement, string, bool, Action> dot = (c, name, on, a) => { var b = new Border { Padding = new Thickness(2), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Child = c }; if (on) U.Dyn(b, Border.BorderBrushProperty, "Accent"); p.Children.Add(Bare(b, label + ": " + name, a)); };
        Func<Brush, Ellipse> disc = f => U.Dyn(new Ellipse { Width = 16, Height = 16, Fill = f, StrokeThickness = 1 }, Shape.StrokeProperty, "Edge");
        var none = new Grid(); none.Children.Add(disc(Brushes.Transparent)); none.Children.Add(new Line { X1 = 3.5, Y1 = 12.5, X2 = 12.5, Y2 = 3.5, Stroke = U.B(U.Red), StrokeThickness = 1.6 }); dot(none, "Automatic", now == "", () => set(""));
        foreach (var c in Dots) { var h = c.ToString("X6"); dot(disc(U.B(c)), h, now == h, () => set(h)); }
        bool other = now != "" && !Dots.Any(c => c.ToString("X6") == now); uint v0; uint.TryParse(now, System.Globalization.NumberStyles.HexNumber, null, out v0);
        var ring = new LinearGradientBrush(new GradientStopCollection { new GradientStop(U.C(0xFF3B30), 0), new GradientStop(U.C(0xFFCC00), .3), new GradientStop(U.C(0x34C759), .5), new GradientStop(U.C(0x0A84FF), .75), new GradientStop(U.C(0xBF5AF2), 1) }, 45);
        dot(disc(other ? (Brush)U.B(v0) : ring), "Any color…", other, () => { using (var d = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb((int)(v0 >> 16 & 255), (int)(v0 >> 8 & 255), (int)(v0 & 255)) }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) set(((uint)d.Color.ToArgb() & 0xFFFFFF).ToString("X6")); });
        // Below its name: a dozen colors don't fit beside it.
        var o = new StackPanel { Margin = new Thickness(12, 8, 12, 7) }; o.Children.Add(U.T(label)); if (sub != null) o.Children.Add(U.T(sub, 11, false, "Text2", true)); p.Margin = new Thickness(-4, 5, 0, 0); o.Children.Add(p); return o;
    }
    static FrameworkElement Slide(Rec r, string label, string key, double lo, double hi, int def, string a, string b, int shown = int.MinValue) { return U.SliderRow(label, lo, hi, r.Int(key, shown == int.MinValue ? def : shown), v => r.Set(key, (int)Math.Round(v) == def && shown == int.MinValue ? "" : ((int)Math.Round(v)).ToString()), true, a, b); }
    static FrameworkElement Check(Rec r, string label, string key, bool def = false, string sub = null, bool redo = false) { return U.Toggle(label, r.Int(key, def ? 1 : 0) != 0, v => { r.Set(key, v == def ? "" : v ? "1" : "0"); if (redo) App.Win.Refresh(); }, sub); }
    static FrameworkElement List(Rec r, string label, string key, string[] names, string sub = null) { return U.Popup(label, names, Math.Max(0, Math.Min(names.Length - 1, r.Int(key, 0))), i => r.Set(key, i == 0 ? "" : i.ToString()), sub); }
    static FrameworkElement Outline(char size)
    {
        int i = SizeIds.IndexOf(size); double k = Math.Min(.085, 40.0 / Math.Max(SizeOf[i, 0], SizeOf[i, 1])), w = SizeOf[i, 0] * k, h = Math.Max(8, SizeOf[i, 1] * k), q = size == 'c' || size == 'p' ? h / 2 : 2.5; var g = new Grid { Width = 42, Height = 40 }; g.Children.Add(U.Dyn(new Rectangle { Width = w, Height = h, RadiusX = q, RadiusY = q }, Shape.FillProperty, "Text2")); return g;
    }

    // ---- The first page ----
    public static UIElement Home()
    {
        live = null; var all = Rec.Load("all"); var mine = Rec.Mine(); bool shown = DS.Get("hideDesktopWidgets", 0) == 0;
        var top = new DockPanel { Margin = new Thickness(4, 2, 4, 14) }; var add = U.Btn("Add Widget…", () => App.Win.Go("widgets.add"), true); DockPanel.SetDock(add, System.Windows.Controls.Dock.Right); top.Children.Add(add);
        top.Children.Add(U.T("Drag widgets anywhere on the desktop. Right-click one for its menu.", 12, false, "Text2", true));
        var rows = mine.Select(r => Line(r, U.Badge(Of(r).Glyph, Of(r).Color, 26), Name(r), SizeNames[Math.Max(0, SizeIds.IndexOf(r["size"] == "" ? 's' : r["size"][0]))] + (r.Int("lock", 0) != 0 ? ", locked" : "") + (r.Int("top", 0) != 0 ? ", on top" : ""))).Cast<UIElement>().ToList();
        if (rows.Count == 0) rows.Add(U.Row("No widgets of your own yet", U.Btn("Add…", () => App.Win.Go("widgets.add")), "What you add is listed here."));
        bool touched = Built.Any(b => Rec.Load(b.Id).F.Count > 0);
        return U.Page(top, U.Group(U.Toggle("Show widgets on the desktop", shown, v => DS.Set("hideDesktopWidgets", v ? 0 : 1)), U.Popup("Dim widgets on desktop", new[] { "Never", "While an app is in use", "Always" }, all.Int("dim", 0), i => all.Set("dim", i == 0 ? "" : i.ToString()), "Dimmed widgets lose their colors."), U.Toggle("Snap to each other", all.Int("snap", 1) != 0, v => all.Set("snap", v ? "" : "0"), "Hold Alt while dragging for any place.")), U.Group(Films()),
            U.Head("Your Widgets"), U.Group(rows), U.Head("On the Desktop"), U.Group(Built.Select(b => (UIElement)Line(Rec.Load(b.Id), U.Badge(b.Glyph, b.Color, 26), b.Name, b.Sub))),
            touched ? U.Buttons(U.Btn("Restore Original Widgets…", () => App.Win.Ask("Restore the original widgets?", "The widgets under “On the Desktop” look as they did at first. Your own widgets stay.", "Restore", () => { foreach (var b in Built) new Rec { Id = b.Id }.Delete(); App.Win.Refresh(); }))) : null);
    }
    // How see-through all widgets, or Spotlight, are: 50 is as the chosen style has it.
    public static UIElement[] Films()
    {
        var all = Rec.Load("all"); Func<string, string, FrameworkElement> f = (label, key) => U.SliderRow(label, 0, 100, all.Int(key, 50), v => { int n = (int)Math.Round(v); if (Math.Abs(n - 50) < 3) n = 50; all.Set(key, n == 50 ? "" : n.ToString()); }, true, "Solid", "Clear", 0, 0, 50);
        return new UIElement[] { f("Widget transparency", "film"), f("Spotlight transparency", "spotFilm") };
    }
    static bool On(Rec r) { return r.Int("on", 1) != 0 && (r.Id != "b9" || DS.On("desktopClock")) && (r.Id != "b3" || DS.On("spotlight")); }
    static void On(Rec r, bool v) { if (v && r.Id == "b9" && !DS.On("desktopClock")) DS.Set("desktopClock", 1); if (v && r.Id == "b3" && !DS.On("spotlight")) DS.Set("spotlight", 1); r.Set("on", v ? "" : "0"); }
    static FrameworkElement Line(Rec r, FrameworkElement icon, string name, string sub)
    {
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.Children.Add(U.Click(U.Row(name, null, sub, icon), () => Edit(r.Id), name));
        var sw = U.Switch(On(r), v => On(r, v)); System.Windows.Automation.AutomationProperties.SetName(sw, "Show " + name); var go = Bare(U.Icon(0xE76C, 10), "Settings of " + name, () => Edit(r.Id)); go.Padding = new Thickness(6); var p = U.Right(sw, go); p.VerticalAlignment = VerticalAlignment.Center; p.Margin = new Thickness(0, 0, 10, 0); Grid.SetColumn(p, 1); g.Children.Add(p); return g;
    }

    // ---- The gallery ----
    static void Add(Kind k, char size, string look = "") { var r = Rec.Parse(Rec.NewId(), look); r["kind"] = k.Id; r["size"] = size.ToString(); r.Save(); if (DS.Get("hideDesktopWidgets", 0) != 0) DS.Set("hideDesktopWidgets", 0); Edit(r.Id); }
    public static UIElement Gallery()
    {
        live = null; var page = new StackPanel(); var list = new StackPanel(); Action fill = null;
        var bar = new DockPanel { Margin = new Thickness(0, 2, 0, 12) }; var c = U.Pop(Cats, cat, i => { cat = i; find = ""; App.Win.Refresh(); }); c.MinWidth = 140; System.Windows.Automation.AutomationProperties.SetName(c, "Category"); DockPanel.SetDock(c, System.Windows.Controls.Dock.Right); bar.Children.Add(c);
        var f = Field(find, "Search Widgets", s => { find = s; fill(); }); f.HorizontalAlignment = HorizontalAlignment.Left; var fg = new Grid(); fg.Children.Add(f); var hint = U.T("Search Widgets", 13, false, "Text2"); hint.Margin = new Thickness(10, 0, 0, 1); hint.IsHitTestVisible = false; hint.HorizontalAlignment = HorizontalAlignment.Left; hint.Visibility = find == "" ? Visibility.Visible : Visibility.Hidden; f.TextChanged += (s, e) => hint.Visibility = f.Text == "" ? Visibility.Visible : Visibility.Hidden; fg.Children.Add(hint); bar.Children.Add(fg);
        fill = () =>
        {
            list.Children.Clear(); var q = find.Trim().ToLowerInvariant();
            var show = q != "" ? Kinds.Where(k => (k.Name + " " + k.Text + " " + k.Cat).ToLowerInvariant().Contains(q)) : cat == 0 ? Kinds : cat == 1 ? Picks.Select(p => Kinds.First(k => k.Id == p)) : Kinds.Where(k => k.Cat == Cats[cat]);
            foreach (var k in show) list.Children.Add(Shelf(k)); if (list.Children.Count == 0) list.Children.Add(U.Group(U.Row("No Results", null, "Try another word.")));
        };
        fill(); page.Children.Add(bar); page.Children.Add(list); return page;
    }
    // One kind in all its sizes, on your wallpaper. Side by side; the wheel goes on down the page.
    static FrameworkElement Shelf(Kind k)
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) }; head.Children.Add(U.Badge(k.Glyph, k.Color, 26)); var tx = new StackPanel { Margin = new Thickness(9, 0, 0, 0) }; tx.Children.Add(U.T(k.Name, 14, true)); tx.Children.Add(U.T(k.Text, 11, false, "Text2")); head.Children.Add(tx);
        var row = new WrapPanel(); const double z = .5;
        foreach (var ch in k.Sizes.OrderBy(x => "scptmlvx".IndexOf(x)))
        {
            char size = ch; int i = SizeIds.IndexOf(size); double w = (SizeOf[i, 0] + 24) * z, h = (SizeOf[i, 1] + 24) * z; var im = new Image { Stretch = Stretch.Uniform }; var g = new Grid { Width = w, Height = h }; var wait = U.Icon(k.Glyph, 22, "Text2"); wait.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(wait); g.Children.Add(im);
            var plus = new Grid { Width = 20, Height = 20, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-5, -5, 0, 0) }; plus.Children.Add(new Ellipse { Fill = U.B(0x34C759) }); plus.Children.Add(new Path_ { Data = Geometry.Parse("M10,5.5V14.5M5.5,10H14.5"), Stroke = Brushes.White, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }); g.Children.Add(plus);
            var p = new StackPanel { Margin = new Thickness(0, 0, 8, 8) }; p.Children.Add(g); var t = U.T(SizeNames[i], 11, false, "OnWall"); t.Foreground = Brushes.White; t.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(t);
            row.Children.Add(Bare(p, "Add " + k.Name + ", " + SizeNames[i], () => Add(k, size))); Show(im, "kind=" + k.Id + ";size=" + size, z, ok => { if (ok) wait.Visibility = Visibility.Collapsed; });
        }
        var box = new Border { CornerRadius = new CornerRadius(10), Background = Wall(), Padding = new Thickness(10, 10, 2, 4), Child = row }; return Card(head, box);
    }

    // ---- One widget ----
    public static UIElement Editor()
    {
        cur = Rec.Load(at); var r = cur; if (at == "" || (!r.Built && r["kind"] == "")) { live = null; return U.Page(U.Group(U.Row("This widget was removed", U.Btn("All Widgets", () => App.Win.Go("widgets"))))); }
        bool big = r.Id == "b9"; var k = r.Built ? null : Of(r); char size = k == null ? 's' : r["size"] == "" || k.Sizes.IndexOf(r["size"][0]) < 0 ? k.Sizes[0] : r["size"][0]; var parts = new List<UIElement>();
        if (!big)
        {
            pic = new Image { Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MaxHeight = 330, MaxWidth = 450 }; picK = size == 'x' || size == 'v' ? .6 : r.Id == "b1" || r.Id == "b0" ? .8 : 1; live = r; busy = again = false; Repaint();
            parts.Add(new Border { CornerRadius = new CornerRadius(14), Background = Wall(), MinHeight = 210, Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 14), Child = pic });
        }
        else live = null;
        parts.Add(U.Group(U.Toggle("Show “" + Name(r) + "”", On(r), v => On(r, v)), k == null ? null : Wrap("Size and direction", k.Sizes.Select(c => Choice(Outline(c), SizeNames[SizeIds.IndexOf(c)].Replace("Extra Large Portrait", "XL Portrait").Replace("Extra Large", "XL"), c == size, () => { r.Set("size", c.ToString()); App.Win.Refresh(); }))), Slide(r, "Scale", "scale", 50, 200, 100, "50%", "200%")));
        if (r.Id == "b0") parts.AddRange(Tiles(r)); if (k != null) { var c = Contents(r, k).Where(x => x != null).ToList(); if (c.Count > 0) { parts.Add(U.Head(k.Name)); parts.Add(U.Group(c)); } }
        parts.Add(U.Head("Look"));
        if (!big) parts.Add(U.Group(Wrap("Ready-made looks", Enumerable.Range(0, Looks.GetLength(0)).Select(i => Choice(Swatch(Looks[i, 1]), Looks[i, 0], Same(r, Looks[i, 1]), () => { var n = Rec.Parse("", Looks[i, 1]); foreach (var key in LookKeys) if (n[key] != r[key] && !(key == "sky" && n[key] == "")) r.Set(key, n[key]); App.Win.Refresh(); }))), !(size == 'c' || size == 'p') && r.Id != "b1" && r.Id != "b3" ? Wrap("Shape", Shapes.Select((s, i) => Choice(Form(i), s, r.Int("shape", 0) == i, () => { r.Set("shape", i == 0 ? "" : i.ToString()); App.Win.Refresh(); }))) : null));
        parts.Add(U.Group(Colors(r, "Color", "color"), !big && r["color"] != "" ? Colors(r, "Second color", "color2", "Makes a gradient from top to bottom.") : null, big ? null : Colors(r, "Text", "ink"), big ? null : Colors(r, "Accent", "accent")));
        parts.Add(U.Group(Slide(r, "Brightness", "bright", -100, 100, 0, "Darker", "Brighter"), Slide(r, "Transparency", "clear", 0, 100, -1, "Solid", "Clear", 45), big ? null : Slide(r, "Blur", "blur", 0, 100, 0, "None", "Strong"), big ? null : Slide(r, "Corners", "corner", 0, 100, -1, "Square", "Round", 36), big ? null : Slide(r, "Shine", "shine", 0, 200, 100, "Matte", "Glossy"), big ? null : Slide(r, "Shadow", "shadow", 0, 200, 100, "None", "Deep"), Slide(r, "Opacity", "alpha", 15, 100, 100, "Faint", "Full")));
        if (!big) parts.Add(U.Group(List(r, "Font", "font", Fonts), Check(r, "Black and white", "mono")));
        parts.Add(U.Head("Behavior"));
        parts.Add(U.Group(U.Popup("Show it", new[] { "Always", "By day (6 – 18)", "At night (18 – 6)" }, r.Int("when", 0), i => r.Set("when", i == 0 ? "" : i.ToString())), big ? null : Check(r, "Lock position", "lock", false, "It can't be dragged by accident."), big ? null : Check(r, "Keep above windows", "top"), big ? U.SliderRow("Left or right", -900, 900, r.Int("x", 0), v => r.Set("x", (int)v == 0 ? "" : ((int)v).ToString()), true, "Left", "Right") : null, big ? U.SliderRow("Up or down", -60, 800, r.Int("y", 0), v => r.Set("y", (int)v == 0 ? "" : ((int)v).ToString()), true, "Up", "Down") : null));
        var plain = U.Btn(r.Built ? "Restore Original" : "Reset Look", () => { if (r.Built) r.Delete(); else foreach (var key in LookKeys) if (r[key] != "") r.Set(key, ""); r.Write(); App.Win.Refresh(); });
        if (r.Built) parts.Add(U.Buttons(plain)); else parts.Add(U.Buttons(plain, U.Btn("Use Look for All…", () => Spread(r)), U.Btn("Duplicate", () => { r.Write(); var n = Rec.Parse(Rec.NewId(), Rec.Load(r.Id).ToString()); n["x"] = n["y"] = ""; n.Save(); Edit(n.Id); }), U.Btn("Remove…", () => App.Win.Ask("Remove “" + Name(r) + "”?", "It disappears from the desktop with its settings.", "Remove", () => { r.Delete(); App.Win.Go("widgets"); }))));
        return U.Page(parts.ToArray());
    }
    static bool Same(Rec r, string look) { var n = Rec.Parse("", look); return LookKeys.Where(k => k != "sky").All(k => n[k] == r[k]); }
    static void Spread(Rec r)
    {
        var others = Rec.Mine().Where(x => x.Id != r.Id).ToList(); if (others.Count == 0) { App.Win.Tell("There are no other widgets yet", "Add one more, then its look can follow this one."); return; }
        App.Win.Ask("Give all your widgets this look?", others.Count + " other widget" + (others.Count == 1 ? "" : "s") + " of yours will change. Those that belong to the desktop stay as they are.", "Change", () => { foreach (var o in others) { foreach (var k in LookKeys) o[k] = r[k]; o.Save(); } });
    }
    static FrameworkElement Swatch(string look)
    {
        var n = Rec.Parse("", look); Func<string, uint, Color> c = (k, d) => { uint v; return U.C(uint.TryParse(n[k], System.Globalization.NumberStyles.HexNumber, null, out v) ? v : d); }; bool own = n["color"] != ""; byte a = (byte)(255 * (100 - n.Int("clear", 45)) / 100); Color x = c("color", n.Int("bright", 0) > 0 ? 0xC8CCD8u : 0x15151Bu), y = n["color2"] == "" ? x : c("color2", 0); if (!own) x.A = y.A = a;
        var g = new Grid { Width = 40, Height = 40 }; g.Children.Add(new Border { CornerRadius = new CornerRadius(9), Background = Wall() }); g.Children.Add(new Border { CornerRadius = new CornerRadius(9), Background = new LinearGradientBrush(x, y, 90), BorderThickness = new Thickness(1), BorderBrush = U.B(0xFFFFFF, 90) });
        g.Children.Add(new TextBlock { Text = "Aa", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(n["ink"] != "" ? c("ink", 0) : Color.FromRgb(255, 255, 255)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }); g.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(n.Int("mono", 0) != 0 ? U.C(0xB0B0B4) : c("accent", 0xFF9F0A)), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 6, 6) }); return g;
    }
    static readonly string[] Forms = { "M7,2H25A5,5,0,0,1,30,7V25A5,5,0,0,1,25,30H7A5,5,0,0,1,2,25V7A5,5,0,0,1,7,2Z", "M16,2C28,2,30,4,30,16S28,30,16,30S2,28,2,16S4,2,16,2Z", "M16,2C19,2,20,6,24,6S26,8,26,11S30,13,30,16S26,18,26,21S24,26,21,26S19,30,16,30S13,26,10,26S6,24,6,21S2,19,2,16S6,14,6,11S8,6,11,6S13,2,16,2Z", "M16,2L28,8.5V23.5L16,30L4,23.5V8.5Z",
        "M20,2H28A2,2,0,0,1,30,4V14A16,16,0,0,1,14,30H4A2,2,0,0,1,2,28V20A18,18,0,0,1,20,2Z", "M6,3H26A4,4,0,0,1,30,7V12.5A3.5,3.5,0,0,0,30,19.5V25A4,4,0,0,1,26,29H6A4,4,0,0,1,2,25V19.5A3.5,3.5,0,0,0,2,12.5V7A4,4,0,0,1,6,3Z", "M16,29C6,21,2,16,2,10.5C2,6,5,3,9,3C12,3,14.5,4.5,16,7.5C17.5,4.5,20,3,23,3C27,3,30,6,30,10.5C30,16,26,21,16,29Z", "M2,16A14,14,0,0,1,30,16V27A3,3,0,0,1,27,30H5A3,3,0,0,1,2,27Z" };
    static FrameworkElement Form(int i) { return U.Dyn(new Path_ { Data = Geometry.Parse(Forms[i]), Width = 32, Height = 32, Margin = new Thickness(4) }, Shape.FillProperty, "Text2"); }

    static readonly string[] TileNames = { "Quick Controls", "Battery", "Up Time", "Calendar", "System", "Status" }, TileKinds = { "controls", "battery", "uptime", "month", "system", "status" };
    static IEnumerable<UIElement> Tiles(Rec r)
    {
        yield return U.Head("Widgets in This Group"); yield return U.Group(TileNames.Select((n, i) => (UIElement)U.Toggle(n, (r.Int("hide", 0) >> i & 1) == 0, v => { int h = r.Int("hide", 0); h = v ? h & ~(1 << i) : h | 1 << i; r.Set("hide", h == 0 ? "" : h.ToString()); })));
        yield return U.Group(U.Row("Separate widgets", U.Btn("Split…", () => App.Win.Ask("Split the group into separate widgets?", "Each part becomes a small widget of its own that you can move and change. The group itself is hidden, not deleted.", "Split", () =>
        {
            int h = r.Int("hide", 0); for (int i = 0; i < 6; i++) if ((h >> i & 1) == 0) { var n = new Rec { Id = Rec.NewId() }; n["kind"] = TileKinds[i]; n["size"] = "s"; n.Save(); } r.Set("on", "0"); r.Write(); App.Win.Go("widgets");
        })), "Give every part its own place, size and look."));
    }

    // ---- What a kind shows ----
    static readonly string[,] Cities = { { "Jakarta", "SE Asia Standard Time" }, { "Makassar", "Singapore Standard Time" }, { "Jayapura", "Tokyo Standard Time" }, { "Singapore", "Singapore Standard Time" }, { "Tokyo", "Tokyo Standard Time" }, { "Seoul", "Korea Standard Time" }, { "Beijing", "China Standard Time" }, { "Sydney", "AUS Eastern Standard Time" }, { "Auckland", "New Zealand Standard Time" }, { "Mumbai", "India Standard Time" }, { "Dubai", "Arabian Standard Time" }, { "Mecca", "Arab Standard Time" }, { "Istanbul", "Turkey Standard Time" }, { "Cairo", "Egypt Standard Time" }, { "Moscow", "Russian Standard Time" }, { "Paris", "Romance Standard Time" }, { "Berlin", "W. Europe Standard Time" }, { "London", "GMT Standard Time" }, { "São Paulo", "E. South America Standard Time" }, { "New York", "Eastern Standard Time" }, { "Chicago", "Central Standard Time" }, { "Denver", "Mountain Standard Time" }, { "Cupertino", "Pacific Standard Time" }, { "Honolulu", "Hawaiian Standard Time" } };
    static IEnumerable<UIElement> Contents(Rec r, Kind k)
    {
        switch (k.Id)
        {
            case "clock": yield return List(r, "Dial", "style", new[] { "White", "Clear", "Hour marks" }); yield return Check(r, "Second hand", "sec", true); break;
            case "digital": yield return List(r, "Style", "style", new[] { "Time and date", "Hours above minutes", "Blinking colon" }); yield return Check(r, "Show seconds", "sec"); break;
            case "world":
                yield return List(r, "Dials", "style", new[] { "White", "Clear" }); var now = (r["cities"] == "" ? "Cupertino|Pacific Standard Time|Tokyo|Tokyo Standard Time|Mecca|Arab Standard Time|Paris|Romance Standard Time" : r["cities"]).Split('|').Where((x, i) => i % 2 == 0).ToList(); var names = Enumerable.Range(0, Cities.GetLength(0)).Select(i => Cities[i, 0]).ToList();
                for (int i = 0; i < 4; i++) { int j = i; yield return U.Popup("City " + (i + 1), names, i < now.Count ? names.IndexOf(now[i]) : -1, n => { while (now.Count <= j) now.Add(names[n]); now[j] = names[n]; r.Set("cities", string.Join("|", now.Select(c => c + "|" + Cities[Math.Max(0, names.IndexOf(c)), 1]))); }); }
                break;
            case "weather":
                var towns = Towns(); if (towns.Count > 1) yield return U.Popup("City", towns, Math.Max(0, towns.IndexOf(r["city"])), i => r.Set("city", i == 0 ? "" : towns[i]), "Add more cities in the Weather app.");
                yield return Check(r, "Color of the sky", "sky", true, "Blue by day, dark at night, gray when it rains."); break;
            case "photo":
                yield return U.Row("Photo", U.Right(U.Btn("Choose Photo…", () => { using (var d = new System.Windows.Forms.OpenFileDialog { Title = "Choose a photo", Filter = "Photos|*.jpg;*.jpeg;*.png;*.bmp;*.gif" }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { r.Set("file", d.FileName); App.Win.Refresh(); } }), U.Btn("Choose Folder…", () => { using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Choose a folder with photos" }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { r.Set("file", d.SelectedPath); App.Win.Refresh(); } })), r["file"] == "" ? "Nothing chosen yet" : Path.GetFileName(r["file"]));
                if (Directory.Exists(r["file"])) { int[] m = { 5, 30, 60, 360, 1440 }; yield return U.Popup("Next photo", new[] { "Every 5 minutes", "Every 30 minutes", "Every hour", "Every 6 hours", "Every day" }, Math.Max(0, Array.IndexOf(m, r.Int("every", 30))), i => r.Set("every", m[i])); }
                break;
            case "note": case "quote":
                var box = new StackPanel { Margin = new Thickness(12, 9, 12, 10) }; var h = U.T(k.Id == "note" ? "Text" : "Your own quote"); h.Margin = new Thickness(0, 0, 0, 6); box.Children.Add(h); box.Children.Add(Field(r["text"], h.Text, s => r.Set("text", s), true)); if (k.Id == "quote") box.Children.Add(U.T("Empty: a different one every day.", 11, false, "Text2")); yield return box;
                if (k.Id == "note") { yield return Slide(r, "Text size", "textsize", 9, 60, 15, "Small", "Huge"); yield return List(r, "Alignment", "align", new[] { "Left", "Center", "Right" }); }
                break;
            case "countdown":
                yield return U.Row("Name", Field(r["text"], "Name", s => r.Set("text", s)), "New Year when empty."); DateTime d0; if (!DateTime.TryParseExact(r["date"], "yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d0)) d0 = new DateTime(DateTime.Today.Year + 1, 1, 1); int y = d0.Year, mo = d0.Month, da = d0.Day;
                Action keep = () => r.Set("date", new DateTime(y, mo, Math.Min(da, DateTime.DaysInMonth(y, mo))).ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)); int y0 = Math.Min(y, DateTime.Today.Year);
                yield return U.Row("Day", U.Right(U.Pop(Enumerable.Range(1, 31).Select(i => i.ToString()), da - 1, i => { da = i + 1; keep(); }), U.Pop(System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.MonthNames.Take(12), mo - 1, i => { mo = i + 1; keep(); }), U.Pop(Enumerable.Range(y0, 40).Select(i => i.ToString()), y - y0, i => { y = y0 + i; keep(); }))); break;
            case "apps":
                var chosen = r["apps"].Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList(); var all = Directory.GetFiles(App.Dir, "*.exe").Concat(chosen).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                yield return Wrap(chosen.Count == 0 ? "Apps: chosen for you. Click to choose your own" : "Apps, in the order you click them", all.Select(f => Choice(U.Pic(Win.AppIcon(f, 64), 34), Short(Path.GetFileNameWithoutExtension(f)), chosen.Contains(f, StringComparer.OrdinalIgnoreCase), () => { if (chosen.RemoveAll(c => c.Equals(f, StringComparison.OrdinalIgnoreCase)) == 0) chosen.Add(f); r.Set("apps", string.Join("|", chosen)); App.Win.Refresh(); })));
                yield return U.Row("Other apps", U.Btn("Add App…", () => { using (var d = new System.Windows.Forms.OpenFileDialog { Title = "Choose an app", Filter = "Apps|*.exe;*.lnk", DereferenceLinks = true }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { chosen.Add(d.FileName); r.Set("apps", string.Join("|", chosen)); App.Win.Refresh(); } })); break;
            case "stack":
                var sz = r["size"] == "" ? "s" : r["size"]; var fit = Kinds.Where(x => x.Id != "stack" && x.Sizes.Contains(sz)).ToList(); var st = (r["stack"] == "" ? "weather|month|battery|music" : r["stack"]).Split('|').ToList();
                yield return Wrap("In the stack", fit.Select(x => Choice(U.Badge(x.Glyph, x.Color, 34), Short(x.Name), st.Contains(x.Id), () => { if (st.Contains(x.Id)) { if (st.Count(q => fit.Any(o => o.Id == q)) < 2) return; st.Remove(x.Id); } else st.Add(x.Id); r.Set("stack", string.Join("|", st)); App.Win.Refresh(); }, 12)));
                int[] sec = { 0, 10, 30, 60, 300 }; yield return U.Popup("Turn by itself", new[] { "Never", "Every 10 seconds", "Every 30 seconds", "Every minute", "Every 5 minutes" }, Math.Max(0, Array.IndexOf(sec, r.Int("turn", 0))), i => r.Set("turn", i == 0 ? "" : sec[i].ToString())); break;
        }
    }
    static string Short(string s) { return s.Length > 12 ? s.Substring(0, 11) + "…" : s; }
    static List<string> Towns()
    {
        var o = new List<string>(); try { var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Macam Mac\weather.txt"); if (!App.Testing && File.Exists(f)) o = File.ReadAllLines(f).Select(l => l.Split('\t')[0]).Where(x => x != "").Distinct().ToList(); } catch (IOException e) { App.Log(e); } return o;
    }

    // ---- For the self-check ----
    public static void Check()
    {
        var r = Rec.Parse("w1", "kind=note;text=a%3Bb%3D50%25%0Ac;size=m"); if (r["text"] != "a;b=50%\nc" || Rec.Parse("", r.ToString()).ToString() != r.ToString()) throw new Exception("widget text"); if (Target("widgets:add") != "widgets.add" || Target("widgets:w0") != "widgets" || Target("sound") != "sound") throw new Exception("widget address");
        for (int i = 0; i < Looks.GetLength(0); i++) if (Rec.Parse("", Looks[i, 1]).F.Keys.Any(k => !LookKeys.Contains(k))) throw new Exception("look " + Looks[i, 0]); foreach (var f in Forms) Geometry.Parse(f); for (int i = 0; i < Cities.GetLength(0); i++) TimeZoneInfo.FindSystemTimeZoneById(Cities[i, 1]);
        const string id = "selfCheck"; Fake = null; var w = Rec.Parse(id, "kind=clock"); w.Save(); w.Set("size", "m"); w.Write(); var back = Rec.Load(id).ToString(); w.Delete(); if (back != "kind=clock;size=m" || Rec.Load(id).F.Count != 0) throw new Exception("widget not kept: " + back);
    }
    // Every editor and every shelf once, with widgets that exist only here.
    public static void Shots(Action<string> shot)
    {
        Fake = new Dictionary<string, string> { { "w1", "kind=weather;size=m" }, { "w2", "kind=clock;size=s;lock=1" }, { "w3", "kind=note;size=s;text=Buy flowers%0AWhite ones;color=FFCC00;ink=1C1C1E" } };
        App.Win.Go("widgets"); shot("widgets"); var mw = App.Win.Height; for (int i = 0; i < Cats.Length; i++) { cat = i; find = ""; App.Win.Height = i == 0 ? mw : 1500; App.Win.Go("widgets"); App.Win.Go("widgets.add"); shot("widgets-add-" + i); }
        cat = 0; App.Win.Height = 2300; foreach (var k in Kinds) { Fake["w9"] = "kind=" + k.Id + ";size=" + k.Sizes[0] + (k.Id == "photo" ? ";file=C:\\Windows\\Web\\Wallpaper\\Windows\\img0.jpg" : ""); Edit("w9"); shot("widgets-edit-" + k.Id); if (k.Id == "note" || k.Id == "apps" || k.Id == "stack") for (int s = 1; s < 4; s++) { ((SettingsWin)App.Win).Scroll(s * 620); shot("widgets-edit-" + k.Id + s); } } foreach (var b in Built) { Edit(b.Id); shot("widgets-edit-" + b.Id); }
        Fake["w9"] = "kind=system;size=m"; for (int i = 1; i < Looks.GetLength(0); i++) { Fake["w9"] = "kind=system;size=m;" + Looks[i, 1]; App.Win.Height = 760; Edit("w9"); shot("widgets-look-" + Looks[i, 0]); } App.Win.Height = mw; Fake = null; at = ""; App.Win.Go("general");
    }
}
class Path_ : Shape { public Geometry Data; protected override Geometry DefiningGeometry { get { return Data; } } }
