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
    static readonly KeyValuePair<string, string>[] Zones = global::World.Places.Select(x => new KeyValuePair<string, string>(x.Name, x.Zone)).ToArray();
    readonly List<string> world = new List<string>(); readonly List<Alarm> alarms = new List<Alarm>(); readonly List<Timer1> timers = new List<Timer1>(); readonly Border tabs = new Border { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 10, 0, 12) }, body = new Border(); readonly List<Action> live = new List<Action>(); readonly Button plus; readonly FrameworkElement add;
    int tab, shown; DateTime? started; TimeSpan kept; readonly List<TimeSpan> laps = new List<TimeSpan>();

    public ClockWin() : base("Clock", "clock.png", 860, 640, 0)
    {
        App.Win = this; Plain(); MinWidth = 600; MinHeight = 420; Load(); tab = App.Testing ? 0 : Math.Max(0, Math.Min(3, Reg.Int(@"HKCU\Software\MacamMac", "clockTab", 0))); plus = Tool(0xE710, "Add", Add, 15); var pc = Caps(plus); pc.HorizontalAlignment = HorizontalAlignment.Right; pc.VerticalAlignment = VerticalAlignment.Top; pc.Margin = new Thickness(0, 9, 11, 0); add = pc; TopBar.Children.Add(tabs); TopBar.Children.Add(pc); LeftSide.Children.Add(body);
        PreviewKeyDown += (s, e) => { bool c = Keyboard.Modifiers == ModifierKeys.Control; if (c && e.Key >= Key.D1 && e.Key <= Key.D4) { See(e.Key - Key.D1); e.Handled = true; } else if (c && e.Key == Key.N && tab != 2) { Add(); e.Handled = true; } else if (e.Key == Key.Space && tab == 2 && !(Keyboard.FocusedElement is Button)) { StartStop(); e.Handled = true; } };
        K.Every(100, () => { Rang(); int sec = DateTime.Now.Second; if (WindowState == WindowState.Minimized || !IsActive && tab != 2 && sec == shown) return; shown = sec; foreach (var a in live.ToArray()) a(); }); See(tab); Plan();   // Behind other windows the hands move once a second. In a tenth of one the second hand goes less than a pixel.
    }
    void Load()
    {
        var all = Store.Read("clock.txt"); foreach (var r in all)
        {
            if (r[0] == "city" && Zones.Any(z => z.Key == Store.At(r, 1))) world.Add(r[1]); else if (r[0] == "alarm") { int h, m, d; if (int.TryParse(Store.At(r, 1), out h) && int.TryParse(Store.At(r, 2), out m) && int.TryParse(Store.At(r, 4), out d) && h >= 0 && h < 24 && m >= 0 && m < 60) alarms.Add(new Alarm { H = h, M = m, Label = Store.At(r, 3), Days = d & 127, On = Store.At(r, 5) == "1", Once = Store.D(Store.At(r, 6)) }); }
            else if (r[0] == "timer") { double t, l; if (double.TryParse(Store.At(r, 2), System.Globalization.NumberStyles.Any, K.En, out t) && double.TryParse(Store.At(r, 3), System.Globalization.NumberStyles.Any, K.En, out l)) timers.Add(new Timer1 { Label = Store.At(r, 1), Total = t, Left = l, End = Store.D(Store.At(r, 4)) }); }
        }
        if (all.Count == 0) world.AddRange(new[] { global::World.Home().Name, "Mecca", "London", "New York" }.Distinct());
    }
    void Write() { Store.Write("clock.txt", world.Select(c => new[] { "city", c }).Concat(alarms.Select(a => new[] { "alarm", a.H.ToString(), a.M.ToString(), a.Label, a.Days.ToString(), a.On ? "1" : "", Store.D(a.Once) })).Concat(timers.Select(t => new[] { "timer", t.Label, t.Total.ToString(K.En), t.Left.ToString(K.En), Store.D(t.End) })).Concat(new[] { new[] { "end" } }));
        // For the menu bar: when the next timer ends, in seconds since 1970.
        if (!App.Testing) { var next = timers.Where(t => t.End != null && t.End > DateTime.Now).Select(t => t.End.Value).DefaultIfEmpty().Min(); Reg.Set(@"HKCU\Software\MacamMac", "clockTimerEnd", next == default(DateTime) ? 0 : (int)(uint)(next.ToUniversalTime() - new DateTime(1970, 1, 1)).TotalSeconds); } }
    protected override void Sync(bool before) { if (before) { Write(); return; } world.Clear(); alarms.Clear(); timers.Clear(); Load(); Changed(); }
    static DateTime NextOf(int h, int m, DateTime now) { var d = now.Date.AddHours(h).AddMinutes(m); return d > now ? d : d.AddDays(1); }
    // shortcut: repeating alarms are planned 60 days ahead; opening Clock once in that time plans further.
    static IEnumerable<DateTime> Times(Alarm a, DateTime now) { if (a.Days == 0) return a.Once == null ? new DateTime[0] : new[] { a.Once.Value }; return Enumerable.Range(0, 60).Select(i => now.Date.AddDays(i).AddHours(a.H).AddMinutes(a.M)).Where(d => d > now && (a.Days >> (int)d.DayOfWeek & 1) != 0); }
    void Plan() { Alerts.Plan("Clock", alarms.Where(a => a.On).SelectMany(a => Times(a, DateTime.Now).Select(t => new Alerts.One { Title = a.Label, Text = K.Time(t), At = t, Ring = true })).Concat(timers.Where(t => t.End != null).Select(t => new Alerts.One { Title = t.Label, Text = "Time is up: " + Span(t.Total), At = t.End.Value, Ring = true }))); }
    void Changed() { Write(); Plan(); See(tab); }
    void See(int t) { tab = t; if (!App.Testing) Reg.Set(@"HKCU\Software\MacamMac", "clockTab", t); live.Clear(); tabs.Child = K.Tabs(new[] { "World Clock", "Alarms", "Stopwatch", "Timers" }, t, See); add.Visibility = t == 2 ? Visibility.Hidden : Visibility.Visible; body.Child = t == 0 ? World() : t == 1 ? Alarms() : t == 2 ? Watch() : Timers(); }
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
    static string Off(TimeZoneInfo z) { var t = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, z); var off = (z.GetUtcOffset(DateTime.UtcNow) - TimeZoneInfo.Local.GetUtcOffset(DateTime.Now)).TotalHours; int d = (t.Date - DateTime.Today).Days; return (d == 0 ? "Today" : d > 0 ? "Tomorrow" : "Yesterday") + ", " + (off < 0 ? "\u2212" : "+") + Math.Abs(off).ToString("0.##", K.Loc) + (Math.Abs(off) == 1 ? "HR" : "HRS"); }
    // The map of the world with the night over it and every chosen city, and a clock for each city below.
    UIElement World()
    {
        var p = new DockPanel { Margin = new Thickness(16, 0, 16, 0) }; var hold = new Border { Height = 300, CornerRadius = new CornerRadius(12) }; U.Dyn(hold, Border.BackgroundProperty, "Track"); DockPanel.SetDock(hold, Side.Top); p.Children.Add(hold); int drawn = -1; Action map = () =>
        {
            double w = hold.ActualWidth, h = hold.ActualHeight; if (w < 50) return; drawn = DateTime.Now.Minute; double k = Math.Max(w / 360, h / 146), ox = (w - 360 * k) / 2, oy = h / 2 - 78 * k; var at = new MatrixTransform(k, 0, 0, k, ox, oy); var c = new Canvas { Width = w, Height = h, Clip = new RectangleGeometry(new Rect(0, 0, w, h), 12, 12) }; c.Children.Add(U.Dyn(new System.Windows.Shapes.Path { Data = global::World.Land, RenderTransform = at }, Shape.FillProperty, "Land")); c.Children.Add(U.Dyn(new System.Windows.Shapes.Path { Data = global::World.Night(DateTime.UtcNow), RenderTransform = at }, Shape.FillProperty, "Night")); var used = new List<Rect>();
            foreach (var n in world) { var q = global::World.Places.First(x => x.Name == n); var u = global::World.At(q.Lat, q.Lon); double x0 = ox + u.X * k, y0 = oy + u.Y * k; c.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = U.B(0xFF9500), Stroke = Brushes.White, StrokeThickness = 1.2, Margin = new Thickness(x0 - 4, y0 - 4, 0, 0) }); var t = U.T(n + "  " + K.Time(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone(n))), 11, true); var l = U.Dyn(new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 2, 6, 3), Child = t }, Border.BackgroundProperty, "Menu"); l.Measure(new Size(400, 60)); var z = l.DesiredSize; Rect r = Rect.Empty; foreach (var o in new[] { new Point(-z.Width / 2, -z.Height - 7), new Point(-z.Width / 2, 7), new Point(8, -z.Height / 2), new Point(-z.Width - 8, -z.Height / 2), new Point(6, -z.Height - 8), new Point(6, 8) }) { r = new Rect(Math.Max(4, Math.Min(w - z.Width - 4, x0 + o.X)), Math.Max(4, Math.Min(h - z.Height - 4, y0 + o.Y)), z.Width, z.Height); if (!used.Any(v => v.IntersectsWith(r))) break; } if (used.Any(v => v.IntersectsWith(r))) continue; used.Add(r); Canvas.SetLeft(l, r.X); Canvas.SetTop(l, r.Y); c.Children.Add(l); } hold.Child = c;
        }; hold.SizeChanged += (s, e) => map(); live.Add(() => { if (drawn >= 0 && drawn != DateTime.Now.Minute) map(); });
        var rows = new WrapPanel { Margin = new Thickness(0, 14, 0, 10), HorizontalAlignment = HorizontalAlignment.Center }; for (int j = 0; j < world.Count; j++)
        {
            int i = j; var x = world[j]; var z = Zone(x); Func<DateTime> now = () => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, z); var tile = new StackPanel { Width = 152, Margin = new Thickness(6, 4, 6, 10), Background = Brushes.Transparent }; var f = Face(124, now, live, true); f.HorizontalAlignment = HorizontalAlignment.Center; tile.Children.Add(f); var n = U.T(x, 13, true); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(0, 8, 0, 1); tile.Children.Add(n); var o = U.T(Off(z), 11.5, false, "Text2"); o.HorizontalAlignment = HorizontalAlignment.Center; tile.Children.Add(o); var g = U.T("", 11.5, false, "Text2"); g.HorizontalAlignment = HorizontalAlignment.Center; Action go = () => { var v = K.Time(now()); if (g.Text != v) g.Text = v; }; go(); live.Add(go); tile.Children.Add(g); AutomationProperties.SetName(tile, x);
            tile.ContextMenu = K.Menu(K.Item("Move Left", () => { world.RemoveAt(i); world.Insert(i - 1, x); Changed(); }, null, false, i > 0), K.Item("Move Right", () => { world.RemoveAt(i); world.Insert(i + 1, x); Changed(); }, null, false, i < world.Count - 1), new Separator(), K.Item("Delete", () => { world.Remove(x); Changed(); })); rows.Children.Add(tile);
        }
        p.Children.Add(world.Count == 0 ? Nothing("No World Clocks") : Scroll(rows)); return p;
    }
    void AddCity()
    {
        var q = K.Field("", "Search city"); var l = new ListBox { Style = (Style)U.Res["Side"], Height = 230, Margin = new Thickness(0, 8, 0, 0) }; Action fill = () => { l.Items.Clear(); foreach (var z in Zones.Where(z => !world.Contains(z.Key) && z.Key.IndexOf(q.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0).OrderBy(z => z.Key)) l.Items.Add(new ListBoxItem { Content = z.Key, Tag = z.Key, Height = 28 }); if (l.Items.Count > 0) l.SelectedIndex = 0; }; fill(); q.TextChanged += (s, e) => fill(); Action add = () => { var i = l.SelectedItem as ListBoxItem; if (i != null) { world.Add((string)i.Tag); Changed(); } }; l.MouseDoubleClick += (s, e) => { Dismiss(); add(); }; Ask("Choose a City", "", "Add", add, K.Form(q, l), "Cancel", null, 320);
    }

    // ---- Alarms ----
    static string DaysOf(int d) { if (d == 0) return "Once"; if (d == 127) return "Every day"; if (d == 62) return "Weekdays"; if (d == 65) return "Weekends"; return string.Join(" ", Enumerable.Range(0, 7).Select(i => (i + 1) % 7).Where(i => (d >> i & 1) != 0).Select(i => K.En.DateTimeFormat.AbbreviatedDayNames[i])); }
    UIElement Alarms()
    {
        if (alarms.Count == 0) return Nothing("No Alarms"); var rows = new WrapPanel { Margin = new Thickness(10, 0, 10, 4) };
        foreach (var a in alarms.OrderBy(a => a.H * 60 + a.M))
        {
            var x = a; var at = K.Time(DateTime.Today.AddHours(a.H).AddMinutes(a.M)); var d = new Grid(); var sw = U.Switch(a.On, v => { x.On = v; x.Once = v && x.Days == 0 ? NextOf(x.H, x.M, DateTime.Now) : (DateTime?)null; Dispatcher.BeginInvoke((Action)Changed); }); AutomationProperties.SetName(sw, a.Label + " " + at); sw.HorizontalAlignment = HorizontalAlignment.Right; sw.VerticalAlignment = VerticalAlignment.Top; sw.Margin = new Thickness(0, 16, 14, 0); var t = new StackPanel { Opacity = a.On ? 1 : .45, Margin = new Thickness(16, 8, 14, 13) }; var tm = U.T(at, 42); tm.FontWeight = FontWeights.Light; t.Children.Add(tm); t.Children.Add(U.T(a.Label, 13.5, true)); var wk = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 9, 0, 0) }; for (int k = 0; k < 7; k++) { bool on = (a.Days >> k & 1) != 0; var l = U.T("SMTWTFS"[k] + "", 12, true, on ? "Text" : "Text2"); l.Opacity = on ? 1 : .55; l.Width = 21; if (on) l.Foreground = U.B(0xFF9500); wk.Children.Add(l); } if (a.Days == 0) wk.Children.Add(U.T(a.On ? "Once" : "", 11.5, false, "Text2")); t.Children.Add(wk);
            var b = K.Bare(t, "Edit " + a.Label + ", " + at + ", " + DaysOf(a.Days), () => EditAlarm(x)); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; d.Children.Add(b); d.Children.Add(sw); var card = U.Dyn(new Border { Width = 262, CornerRadius = new CornerRadius(14), Margin = new Thickness(6), Child = d }, Border.BackgroundProperty, "Ctl"); card.ContextMenu = K.Menu(K.Item("Edit…", () => EditAlarm(x)), K.Item("Delete", () => { alarms.Remove(x); Changed(); })); rows.Children.Add(card);
        }
        var all = new StackPanel(); all.Children.Add(rows); var nt = U.Note("Alarms also ring while Clock is closed. The computer has to be on, not asleep."); nt.Margin = new Thickness(18, 4, 18, 10); all.Children.Add(nt); return Scroll(all);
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
        K.Must(body.Child != null && tabs.Child != null, "empty at the start");
        foreach (var z in Zones) K.Must(Zone(z.Key).Id == z.Value, "time zone " + z.Key); var m = new DateTime(2026, 12, 21, 10, 0, 0); K.Must(NextOf(9, 0, m) == m.AddDays(1).AddHours(-1) && NextOf(11, 0, m) == m.AddHours(1), "next"); var a = new Alarm { H = 5, M = 0, Days = 62, Label = "Bangun" }; K.Must(Times(a, m).First() == new DateTime(2026, 12, 22, 5, 0, 0) && Times(a, m).All(d => d.DayOfWeek != DayOfWeek.Sunday && d.DayOfWeek != DayOfWeek.Saturday), "weekdays"); App.Shot(dir + "/clock-world.png");
        alarms.Add(a); alarms.Add(new Alarm { H = 12, M = 0, Label = "Makan siang", Days = 0, On = false }); See(1); App.Shot(dir + "/clock-alarms.png"); EditAlarm(a); App.Shot(dir + "/clock-edit.png"); Dismiss(); See(2); StartStop(); System.Threading.Thread.Sleep(120); laps.Add(Run); System.Threading.Thread.Sleep(200); laps.Add(Run); StartStop(); K.Must(kept.TotalMilliseconds >= 300 && kept.TotalMilliseconds < 2000, "stopwatch " + kept); App.Shot(dir + "/clock-watch.png"); K.Must(Span(3661) == "1:01:01" && Span(59.2) == "1:00", "span");
        See(3); Begin("Teh", 180); Begin("Cucian", 2700); timers[1].End = DateTime.Now.AddSeconds(60); See(3); App.Shot(dir + "/clock-timers.png"); timers[0].End = DateTime.Now.AddSeconds(-1); Rang(); K.Must(timers[0].End == null && timers[0].Left == 2700, "rang"); Write(); world.Clear(); alarms.Clear(); timers.Clear(); Load(); K.Must(world.Count == 4 && alarms.Count == 2 && timers.Count == 2 && alarms[0].Days == 62, "file"); AddCity(); App.Shot(dir + "/clock-city.png"); Dismiss(); Theme(true); See(0); App.Shot(dir + "/clock-light.png"); Directory.Delete(Store.Dir, true);
    }
}
