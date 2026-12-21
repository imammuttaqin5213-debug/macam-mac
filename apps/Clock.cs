// Clock: world clock, alarms, stopwatch and timers.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("Clock")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Clock", x => { var w = new ClockWin(); App.Win = w; return w; }, dir => ((ClockWin)App.Win).Check(dir)); }
}

class Alarm { public int H, M; public string Label = "Alarm"; public int Days; public bool On = true; public DateTime? Once; }   // Days: bit 0 is Sunday.
class Timer1 { public string Label = "Timer"; public double Total, Left; public DateTime? End; }

class ClockWin : MacWin
{
    // City=time zone of Windows.
    const string Cities = "Jakarta=SE Asia Standard Time|Surabaya=SE Asia Standard Time|Makassar=Singapore Standard Time|Denpasar=Singapore Standard Time|Jayapura=Tokyo Standard Time|Mecca=Arab Standard Time|Medina=Arab Standard Time|Singapore=Singapore Standard Time|Kuala Lumpur=Singapore Standard Time|Bangkok=SE Asia Standard Time|Hanoi=SE Asia Standard Time|Manila=Singapore Standard Time|Hong Kong=China Standard Time|Beijing=China Standard Time|Shanghai=China Standard Time|Taipei=Taipei Standard Time|Seoul=Korea Standard Time|Tokyo=Tokyo Standard Time|Osaka=Tokyo Standard Time|Sydney=AUS Eastern Standard Time|Melbourne=AUS Eastern Standard Time|Perth=W. Australia Standard Time|Auckland=New Zealand Standard Time|Delhi=India Standard Time|Mumbai=India Standard Time|Dhaka=Bangladesh Standard Time|Karachi=Pakistan Standard Time|Tashkent=West Asia Standard Time|Dubai=Arabian Standard Time|Riyadh=Arab Standard Time|Doha=Arab Standard Time|Tehran=Iran Standard Time|Jerusalem=Israel Standard Time|Istanbul=Turkey Standard Time|Cairo=Egypt Standard Time|Nairobi=E. Africa Standard Time|Johannesburg=South Africa Standard Time|Lagos=W. Central Africa Standard Time|Casablanca=Morocco Standard Time|Moscow=Russian Standard Time|Athens=GTB Standard Time|Kyiv=FLE Standard Time|Helsinki=FLE Standard Time|Berlin=W. Europe Standard Time|Amsterdam=W. Europe Standard Time|Rome=W. Europe Standard Time|Paris=Romance Standard Time|Madrid=Romance Standard Time|Lisbon=GMT Standard Time|London=GMT Standard Time|Reykjavik=Greenwich Standard Time|Sao Paulo=E. South America Standard Time|Buenos Aires=Argentina Standard Time|Santiago=Pacific SA Standard Time|Lima=SA Pacific Standard Time|Bogota=SA Pacific Standard Time|Mexico City=Central Standard Time (Mexico)|New York=Eastern Standard Time|Toronto=Eastern Standard Time|Washington=Eastern Standard Time|Chicago=Central Standard Time|Denver=Mountain Standard Time|Los Angeles=Pacific Standard Time|San Francisco=Pacific Standard Time|Cupertino=Pacific Standard Time|Vancouver=Pacific Standard Time|Anchorage=Alaskan Standard Time|Honolulu=Hawaiian Standard Time";
    static readonly KeyValuePair<string, string>[] Zones = Cities.Split('|').Select(x => new KeyValuePair<string, string>(x.Split('=')[0], x.Split('=')[1])).ToArray();
    readonly List<string> world = new List<string>(); readonly List<Alarm> alarms = new List<Alarm>(); readonly List<Timer1> timers = new List<Timer1>(); readonly Border tabs = new Border { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(-60, 0, 0, 0) }, body = new Border(); readonly List<Action> live = new List<Action>(); readonly Button plus;
    int tab; DateTime? started; TimeSpan kept; readonly List<TimeSpan> laps = new List<TimeSpan>();

    public ClockWin() : base("Clock", "clock.png", 700, 560, 0)
    {
        App.Win = this; Plain(); MinWidth = 560; Load(); tab = App.Testing ? 0 : Math.Max(0, Math.Min(3, Reg.Int(@"HKCU\Software\MacamMac", "clockTab", 0))); plus = Tool(0xE710, "Add", Add, 15); plus.HorizontalAlignment = HorizontalAlignment.Right; plus.Margin = new Thickness(0, 6, 10, 0); TopBar.Children.Add(tabs); TopBar.Children.Add(plus); LeftSide.Children.Add(body);
        PreviewKeyDown += (s, e) => { bool c = Keyboard.Modifiers == ModifierKeys.Control; if (c && e.Key >= Key.D1 && e.Key <= Key.D4) { See(e.Key - Key.D1); e.Handled = true; } else if (c && e.Key == Key.N && tab != 2) { Add(); e.Handled = true; } else if (e.Key == Key.Space && tab == 2 && !(Keyboard.FocusedElement is Button)) { StartStop(); e.Handled = true; } };
        K.Every(50, () => { Rang(); if (WindowState != WindowState.Minimized) foreach (var a in live.ToArray()) a(); }); See(tab); Plan();
    }
    void Load()
    {
        var all = Store.Read("clock.txt"); foreach (var r in all)
        {
            if (r[0] == "city" && Zones.Any(z => z.Key == Store.At(r, 1))) world.Add(r[1]); else if (r[0] == "alarm") { int h, m, d; if (int.TryParse(Store.At(r, 1), out h) && int.TryParse(Store.At(r, 2), out m) && int.TryParse(Store.At(r, 4), out d) && h >= 0 && h < 24 && m >= 0 && m < 60) alarms.Add(new Alarm { H = h, M = m, Label = Store.At(r, 3), Days = d & 127, On = Store.At(r, 5) == "1", Once = Store.D(Store.At(r, 6)) }); }
            else if (r[0] == "timer") { double t, l; if (double.TryParse(Store.At(r, 2), System.Globalization.NumberStyles.Any, K.En, out t) && double.TryParse(Store.At(r, 3), System.Globalization.NumberStyles.Any, K.En, out l)) timers.Add(new Timer1 { Label = Store.At(r, 1), Total = t, Left = l, End = Store.D(Store.At(r, 4)) }); }
        }
        if (all.Count == 0) world.AddRange(new[] { "Jakarta", "Mecca", "London", "New York" });
    }
    void Write() { Store.Write("clock.txt", world.Select(c => new[] { "city", c }).Concat(alarms.Select(a => new[] { "alarm", a.H.ToString(), a.M.ToString(), a.Label, a.Days.ToString(), a.On ? "1" : "", Store.D(a.Once) })).Concat(timers.Select(t => new[] { "timer", t.Label, t.Total.ToString(K.En), t.Left.ToString(K.En), Store.D(t.End) })).Concat(new[] { new[] { "end" } })); }
    static DateTime NextOf(int h, int m, DateTime now) { var d = now.Date.AddHours(h).AddMinutes(m); return d > now ? d : d.AddDays(1); }
    // shortcut: repeating alarms are planned 60 days ahead; opening Clock once in that time plans further.
    static IEnumerable<DateTime> Times(Alarm a, DateTime now) { if (a.Days == 0) return a.Once == null ? new DateTime[0] : new[] { a.Once.Value }; return Enumerable.Range(0, 60).Select(i => now.Date.AddDays(i).AddHours(a.H).AddMinutes(a.M)).Where(d => d > now && (a.Days >> (int)d.DayOfWeek & 1) != 0); }
    void Plan() { Alerts.Plan("Clock", alarms.Where(a => a.On).SelectMany(a => Times(a, DateTime.Now).Select(t => new Alerts.One { Title = a.Label, Text = K.Time(t), At = t, Ring = true })).Concat(timers.Where(t => t.End != null).Select(t => new Alerts.One { Title = t.Label, Text = "Time is up: " + Span(t.Total), At = t.End.Value, Ring = true }))); }
    void Changed() { Write(); Plan(); See(tab); }
    void See(int t) { tab = t; if (!App.Testing) Reg.Set(@"HKCU\Software\MacamMac", "clockTab", t); live.Clear(); tabs.Child = K.Tabs(new[] { "World Clock", "Alarms", "Stopwatch", "Timers" }, t, See); plus.Visibility = t == 2 ? Visibility.Hidden : Visibility.Visible; body.Child = t == 0 ? World() : t == 1 ? Alarms() : t == 2 ? Watch() : Timers(); }
    void Add() { if (tab == 0) AddCity(); else if (tab == 1) EditAlarm(null); else if (tab == 3) AddTimer(); }
    static ScrollViewer Scroll(FrameworkElement c) { c.VerticalAlignment = VerticalAlignment.Top; return new ScrollViewer { Style = (Style)U.Res["Over"], Content = c }; }
    static FrameworkElement Nothing(string s) { var t = U.T(s, 17, false, "Text2"); t.HorizontalAlignment = HorizontalAlignment.Center; return t; }

    // ---- World clock ----
    static FrameworkElement Face(double size, Func<DateTime> now, List<Action> live, bool seconds)
    {
        var c = new Canvas { Width = size, Height = size }; double r = size / 2; bool day = now().Hour >= 6 && now().Hour < 18; var ink = day ? U.B(0x1C1C1E) : U.B(0xFFFFFF); c.Children.Add(new Ellipse { Width = size, Height = size, Fill = day ? U.B(0xFAFAFA) : U.B(0x3A3A3C), Stroke = U.B(0, 45), StrokeThickness = day ? 1 : 0 }); for (int i = 1; i <= 12; i++) { double a = i * Math.PI / 6, q = r * .78; if (size < 80) { c.Children.Add(new Line { X1 = r + Math.Sin(a) * r * .8, Y1 = r - Math.Cos(a) * r * .8, X2 = r + Math.Sin(a) * r * .92, Y2 = r - Math.Cos(a) * r * .92, Stroke = ink, StrokeThickness = i % 3 == 0 ? 1.6 : .8 }); continue; } var t = new TextBlock { Text = i.ToString(), FontSize = size * .1, FontWeight = FontWeights.SemiBold, Foreground = ink, Width = 30, TextAlignment = TextAlignment.Center }; t.Measure(new Size(30, 60)); Canvas.SetLeft(t, r + Math.Sin(a) * q - 15); Canvas.SetTop(t, r - Math.Cos(a) * q - t.DesiredSize.Height / 2); c.Children.Add(t); }
        Func<double, double, Brush, RotateTransform> hand = (len, w, b) => { var l = new Line { X1 = r, Y1 = r + (w < 1.5 ? r * .15 : 0), X2 = r, Y2 = r - r * len, Stroke = b, StrokeThickness = w, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }; var t = new RotateTransform(0, r, r); l.RenderTransform = t; c.Children.Add(l); return t; }; var hh = hand(.48, Math.Max(2, size * .035), ink); var mm = hand(.74, Math.Max(2, size * .025), ink); var ss = seconds ? hand(.82, 1.2, U.B(0xFF9F0A)) : null; c.Children.Add(new Ellipse { Width = 5, Height = 5, Fill = seconds ? U.B(0xFF9F0A) : ink, Margin = new Thickness(r - 2.5, r - 2.5, 0, 0) }); Action go = () => { var t = now(); hh.Angle = (t.Hour % 12 + t.Minute / 60.0) * 30; mm.Angle = (t.Minute + t.Second / 60.0) * 6; if (ss != null) ss.Angle = (t.Second + t.Millisecond / 1000.0) * 6; }; go(); live.Add(go); return c;
    }
    static TimeZoneInfo Zone(string city) { try { return TimeZoneInfo.FindSystemTimeZoneById(Zones.First(z => z.Key == city).Value); } catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; } }
    UIElement World()
    {
        var p = new DockPanel { Margin = new Thickness(26, 4, 26, 0) }; var f = Face(150, () => DateTime.Now, live, true); f.Margin = new Thickness(0, 4, 0, 6); DockPanel.SetDock(f, Side.Top); p.Children.Add(f); var big = U.T("", 20, true); big.HorizontalAlignment = HorizontalAlignment.Center; big.Margin = new Thickness(0, 0, 0, 12); Action b = () => big.Text = DateTime.Now.ToString(K.Loc.DateTimeFormat.LongTimePattern, K.Loc) + "   " + DateTime.Now.ToString("dddd, d MMMM", K.En); b(); live.Add(b); DockPanel.SetDock(big, Side.Top); p.Children.Add(big);
        var rows = new StackPanel(); foreach (var c in world)
        {
            var x = c; var z = Zone(c); Func<DateTime> now = () => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, z); var t = now(); var off = (z.GetUtcOffset(DateTime.UtcNow) - TimeZoneInfo.Local.GetUtcOffset(DateTime.Now)).TotalHours; int d = (t.Date - DateTime.Today).Days; var time = U.T("", 26); Action go = () => time.Text = K.Time(now()); go(); live.Add(go); var row = U.Row(c, time, (d == 0 ? "Today" : d > 0 ? "Tomorrow" : "Yesterday") + ", " + (off == 0 ? "same time" : (off > 0 ? "+" : "\u2212") + Math.Abs(off).ToString("0.##", K.Loc) + (Math.Abs(off) == 1 ? " HR" : " HRS")), Face(38, now, live, false));
            row.MinHeight = 56; ((Grid)row).Background = Brushes.Transparent; int i = world.IndexOf(c); row.ContextMenu = K.Menu(K.Item("Move Up", () => { world.RemoveAt(i); world.Insert(i - 1, x); Changed(); }, null, false, i > 0), K.Item("Move Down", () => { world.RemoveAt(i); world.Insert(i + 1, x); Changed(); }, null, false, i < world.Count - 1), K.Item("Remove", () => { world.Remove(x); Changed(); })); rows.Children.Add(row);
        }
        p.Children.Add(world.Count == 0 ? Nothing("No World Clocks") : Scroll(U.Group(rows.Children.Cast<UIElement>().ToList().Select(r => { rows.Children.Remove(r); return r; }).ToList()))); return p;
    }
    void AddCity()
    {
        var q = K.Field("", "Search city"); var l = new ListBox { Style = (Style)U.Res["Side"], Height = 230, Margin = new Thickness(0, 8, 0, 0) }; Action fill = () => { l.Items.Clear(); foreach (var z in Zones.Where(z => !world.Contains(z.Key) && z.Key.IndexOf(q.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0).OrderBy(z => z.Key)) l.Items.Add(new ListBoxItem { Content = z.Key, Tag = z.Key, Height = 28 }); if (l.Items.Count > 0) l.SelectedIndex = 0; }; fill(); q.TextChanged += (s, e) => fill(); Action add = () => { var i = l.SelectedItem as ListBoxItem; if (i != null) { world.Add((string)i.Tag); Changed(); } }; l.MouseDoubleClick += (s, e) => { Dismiss(); add(); }; Ask("Choose a City", "", "Add", add, K.Form(q, l), "Cancel", null, 320);
    }

    // ---- Alarms ----
    static string DaysOf(int d) { if (d == 0) return "Once"; if (d == 127) return "Every day"; if (d == 62) return "Weekdays"; if (d == 65) return "Weekends"; return string.Join(" ", Enumerable.Range(0, 7).Select(i => (i + 1) % 7).Where(i => (d >> i & 1) != 0).Select(i => K.En.DateTimeFormat.AbbreviatedDayNames[i])); }
    UIElement Alarms()
    {
        if (alarms.Count == 0) return Nothing("No Alarms"); var rows = new List<UIElement>();
        foreach (var a in alarms.OrderBy(a => a.H * 60 + a.M))
        {
            var x = a; var d = new DockPanel { Margin = new Thickness(14, 8, 14, 9), Background = Brushes.Transparent, Opacity = a.On ? 1 : .5 }; var sw = U.Switch(a.On, v => { x.On = v; x.Once = v && x.Days == 0 ? NextOf(x.H, x.M, DateTime.Now) : (DateTime?)null; Dispatcher.BeginInvoke((Action)Changed); }); AutomationProperties.SetName(sw, a.Label + " " + K.Time(DateTime.Today.AddHours(a.H).AddMinutes(a.M))); DockPanel.SetDock(sw, Side.Right); d.Children.Add(sw); var t = new StackPanel(); t.Children.Add(U.T(K.Time(DateTime.Today.AddHours(a.H).AddMinutes(a.M)), 32)); t.Children.Add(U.T(a.Label + ", " + DaysOf(a.Days).ToLowerInvariant(), 12.5, false, "Text2")); d.Children.Add(K.Bare(t, "Edit " + a.Label, () => EditAlarm(x))); d.ContextMenu = K.Menu(K.Item("Edit...", () => EditAlarm(x)), K.Item("Delete", () => { alarms.Remove(x); Changed(); })); rows.Add(d);
        }
        return Scroll(new Border { Padding = new Thickness(26, 8, 26, 10), Child = U.Page(U.Group(rows), U.Note("Alarms also ring while Clock is closed. The computer has to be on, not asleep.")) });
    }
    void EditAlarm(Alarm a)
    {
        bool made = a == null; if (made) a = new Alarm { H = DateTime.Now.AddHours(1).Hour }; var w = new When(DateTime.Today.AddHours(a.H).AddMinutes(a.M), "Alarm"); w.Children[0].Visibility = Visibility.Collapsed; var t = K.Field(a.Label, "Label", 170); int days = a.Days; var dp = new StackPanel { Orientation = Orientation.Horizontal }; Action draw = null; draw = () => { dp.Children.Clear(); for (int k = 1; k <= 7; k++) { int i = k % 7; bool on = (days >> i & 1) != 0; var tx = U.T(K.En.DateTimeFormat.AbbreviatedDayNames[i].Substring(0, 2), 11, true); tx.HorizontalAlignment = HorizontalAlignment.Center; var b = U.Dyn(new Border { Width = 27, Height = 27, CornerRadius = new CornerRadius(14), Margin = new Thickness(2, 0, 2, 0), Child = tx }, Border.BackgroundProperty, on ? "Accent" : "Ctl"); if (on) tx.Foreground = Brushes.White; dp.Children.Add(K.Bare(b, K.En.DateTimeFormat.DayNames[i] + (on ? ", on" : ", off"), () => { days ^= 1 << i; draw(); })); } }; draw(); var g = U.Group(U.Row("Time", w), U.Row("Repeat", dp), U.Row("Label", t)); g.Margin = new Thickness(0);
        Ask(made ? "Add Alarm" : "Edit Alarm", "", "Save", () => { a.H = w.Value.Hour; a.M = w.Value.Minute; a.Label = t.Text.Trim() == "" ? "Alarm" : t.Text.Trim(); a.Days = days; a.On = true; a.Once = days == 0 ? NextOf(a.H, a.M, DateTime.Now) : (DateTime?)null; if (made) alarms.Add(a); Changed(); }, g, "Cancel", null, 380);
    }

    // ---- Stopwatch ----
    TimeSpan Run { get { return kept + (started == null ? TimeSpan.Zero : DateTime.UtcNow - started.Value); } }
    static string Fine(TimeSpan t) { return (t.TotalHours >= 1 ? (int)t.TotalHours + ":" + t.Minutes.ToString("00") : t.Minutes.ToString("00")) + ":" + t.Seconds.ToString("00") + K.Loc.NumberFormat.NumberDecimalSeparator + (t.Milliseconds / 10).ToString("00"); }
    void StartStop() { if (started == null) { started = DateTime.UtcNow; if (laps.Count == 0) laps.Add(TimeSpan.Zero); } else { kept = Run; started = null; } See(2); }
    static Button Round(string text, uint color, Action a, double size = 74) { var t = U.T(text, 14); t.Foreground = U.B(color); t.HorizontalAlignment = HorizontalAlignment.Center; return K.Bare(new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = U.B(color, 50), Child = t }, text, a); }
    UIElement Watch()
    {
        var p = new DockPanel { Margin = new Thickness(40, 14, 40, 16) }; var big = U.T("", 66); big.FontWeight = FontWeights.Light; big.HorizontalAlignment = HorizontalAlignment.Center; System.Windows.Documents.Typography.SetNumeralAlignment(big, FontNumeralAlignment.Tabular); Action go = () => big.Text = Fine(Run); go(); live.Add(go); DockPanel.SetDock(big, Side.Top); p.Children.Add(big);
        var b = new DockPanel { Margin = new Thickness(40, 10, 40, 14), LastChildFill = false }; var l = started != null ? Round("Lap", 0xA0A0A5, () => { laps.Add(Run); See(2); }) : Round("Reset", 0xA0A0A5, () => { kept = TimeSpan.Zero; laps.Clear(); See(2); }); l.IsEnabled = laps.Count > 0; b.Children.Add(l); var s = started == null ? Round("Start", 0x30D158, StartStop) : Round("Stop", 0xFF453A, StartStop); DockPanel.SetDock(s, Side.Right); b.Children.Add(s); DockPanel.SetDock(b, Side.Top); p.Children.Add(b);
        var rows = new List<UIElement>(); var len = Enumerable.Range(1, Math.Max(0, laps.Count - 1)).Select(i => laps[i] - laps[i - 1]).ToList(); if (laps.Count > 0) { var r = U.Val("Lap " + laps.Count, ""); var v = ((Grid)r).Children.OfType<TextBlock>().First(); var from = laps.Last(); Action g2 = () => v.Text = Fine(Run - from); g2(); live.Add(g2); rows.Add(r); }
        for (int i = len.Count - 1; i >= 0; i--) { var r = U.Val("Lap " + (i + 1), Fine(len[i])); if (len.Count > 1 && (len[i] == len.Min() || len[i] == len.Max())) foreach (var t in ((Grid)r).Children.OfType<TextBlock>()) t.Foreground = U.B(len[i] == len.Min() ? 0x30D158u : 0xFF453Au); rows.Add(r); } p.Children.Add(rows.Count == 0 ? new Border() : (FrameworkElement)Scroll(U.Group(rows))); return p;
    }

    // ---- Timers ----
    static string Span(double s) { var t = TimeSpan.FromSeconds(Math.Ceiling(Math.Max(0, s))); return t.TotalHours >= 1 ? (int)t.TotalHours + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00") : t.Minutes + ":" + t.Seconds.ToString("00"); }
    static double LeftOf(Timer1 t) { return t.End == null ? t.Left : Math.Max(0, (t.End.Value - DateTime.Now).TotalSeconds); }
    void Begin(string label, double sec) { timers.Insert(0, new Timer1 { Label = label, Total = sec, Left = sec, End = DateTime.Now.AddSeconds(sec) }); Changed(); }
    void Rang() { bool any = false; foreach (var t in timers.Where(t => t.End != null && t.End <= DateTime.Now)) { t.End = null; t.Left = t.Total; any = true; } foreach (var a in alarms.Where(a => a.On && a.Days == 0 && a.Once != null && a.Once <= DateTime.Now)) { a.On = false; a.Once = null; any = true; } if (any) { Write(); if (tab == 1 || tab == 3) See(tab); } }
    UIElement Timers()
    {
        var p = new StackPanel { Margin = new Thickness(26, 6, 26, 10) }; if (timers.Count > 0) { p.Children.Add(U.Head("Timers")); var w = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) }; foreach (var t in timers) w.Children.Add(Ring(t)); p.Children.Add(w); }
        p.Children.Add(U.Head("Presets")); var pre = new WrapPanel(); foreach (var m in new[] { 1, 3, 5, 10, 15, 20, 30, 45, 60, 90, 120 }) { int x = m; var n = m < 60 ? m + " min" : m % 60 == 0 ? m / 60 + " hr" : m / 60 + " hr " + m % 60; var t = U.T(n, 14); t.HorizontalAlignment = HorizontalAlignment.Center; pre.Children.Add(K.Bare(U.Dyn(new Border { Width = 84, Height = 84, CornerRadius = new CornerRadius(42), Margin = new Thickness(5), Child = t }, Border.BackgroundProperty, "Ctl"), "Start " + n, () => Begin(n + " timer", x * 60))); } p.Children.Add(pre); return Scroll(p);
    }
    FrameworkElement Ring(Timer1 t)
    {
        const double S = 150, R = 68; var g = new Grid { Width = S, Height = S, Margin = new Thickness(6) }; g.Children.Add(U.Dyn(new Ellipse { Width = 2 * R + 6, Height = 2 * R + 6, StrokeThickness = 6 }, Shape.StrokeProperty, "Ctl")); var fig = new PathFigure { StartPoint = new Point(S / 2, S / 2 - R) }; var arc = new ArcSegment { Size = new Size(R, R), SweepDirection = SweepDirection.Clockwise }; fig.Segments.Add(arc); g.Children.Add(new System.Windows.Shapes.Path { Data = new PathGeometry(new[] { fig }), Stroke = U.B(0xFF9F0A), StrokeThickness = 6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }); var c = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var time = U.T("", 27); time.HorizontalAlignment = HorizontalAlignment.Center; var name = U.T(t.Label, 11, false, "Text2"); name.HorizontalAlignment = HorizontalAlignment.Center; name.MaxWidth = 100;
        var b = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 0) }; b.Children.Add(Tool(0xE711, "Cancel timer", () => { timers.Remove(t); Changed(); }, 11)); b.Children.Add(Tool(t.End == null ? 0xE768 : 0xE769, t.End == null ? "Start timer" : "Pause timer", () => { if (t.End == null) t.End = DateTime.Now.AddSeconds(t.Left); else { t.Left = LeftOf(t); t.End = null; } Changed(); }, 13)); c.Children.Add(name); c.Children.Add(time); c.Children.Add(b); g.Children.Add(c);
        Action go = () => { double l = LeftOf(t), f = Math.Min(.9999, Math.Max(.0001, l / t.Total)), a = f * 2 * Math.PI; arc.IsLargeArc = f > .5; arc.Point = new Point(S / 2 + Math.Sin(a) * R, S / 2 - Math.Cos(a) * R); time.Text = Span(l); }; go(); live.Add(go); return g;
    }
    void AddTimer()
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; int[] v = { 0, 10, 0 }; var n = new[] { "hr", "min", "sec" }; for (int i = 0; i < 3; i++) { int k = i; var c = U.Pop(Enumerable.Range(0, k == 0 ? 24 : 60).Select(x => x.ToString()), v[k], x => v[k] = x); AutomationProperties.SetName(c, n[k]); p.Children.Add(c); var t = U.T(n[k], 13, false, "Text2"); t.Margin = new Thickness(4, 0, 12, 0); p.Children.Add(t); } var l = K.Field("Timer", "Label"); l.Margin = new Thickness(0, 12, 0, 0);
        Ask("New Timer", "", "Start", () => { int s = v[0] * 3600 + v[1] * 60 + v[2]; if (s > 0) Begin(l.Text.Trim() == "" ? "Timer" : l.Text.Trim(), s); }, K.Form(p, l), "Cancel", null, 330);
    }

    public void Check(string dir)
    {
        foreach (var z in Zones) K.Must(Zone(z.Key).Id == z.Value, "time zone " + z.Key); var m = new DateTime(2026, 12, 21, 10, 0, 0); K.Must(NextOf(9, 0, m) == m.AddDays(1).AddHours(-1) && NextOf(11, 0, m) == m.AddHours(1), "next"); var a = new Alarm { H = 5, M = 0, Days = 62, Label = "Bangun" }; K.Must(Times(a, m).First() == new DateTime(2026, 12, 22, 5, 0, 0) && Times(a, m).All(d => d.DayOfWeek != DayOfWeek.Sunday && d.DayOfWeek != DayOfWeek.Saturday), "weekdays"); App.Shot(dir + "/clock-world.png");
        alarms.Add(a); alarms.Add(new Alarm { H = 12, M = 0, Label = "Makan siang", Days = 0, On = false }); See(1); App.Shot(dir + "/clock-alarms.png"); EditAlarm(a); App.Shot(dir + "/clock-edit.png"); Dismiss(); See(2); StartStop(); System.Threading.Thread.Sleep(120); laps.Add(Run); System.Threading.Thread.Sleep(200); laps.Add(Run); StartStop(); K.Must(kept.TotalMilliseconds >= 300 && kept.TotalMilliseconds < 2000, "stopwatch " + kept); App.Shot(dir + "/clock-watch.png"); K.Must(Span(3661) == "1:01:01" && Span(59.2) == "1:00", "span");
        See(3); Begin("Teh", 180); Begin("Cucian", 2700); timers[1].End = DateTime.Now.AddSeconds(60); See(3); App.Shot(dir + "/clock-timers.png"); timers[0].End = DateTime.Now.AddSeconds(-1); Rang(); K.Must(timers[0].End == null && timers[0].Left == 2700, "rang"); Write(); world.Clear(); alarms.Clear(); timers.Clear(); Load(); K.Must(world.Count == 4 && alarms.Count == 2 && timers.Count == 2 && alarms[0].Days == 62, "file"); AddCity(); App.Shot(dir + "/clock-city.png"); Dismiss(); Theme(true); See(0); App.Shot(dir + "/clock-light.png"); Directory.Delete(Store.Dir, true);
    }
}
