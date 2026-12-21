// Calendar: day, week, month and year, with events that can repeat and alert.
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

[assembly: System.Reflection.AssemblyTitle("Calendar")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Calendar", x => { var w = new CalWin(); App.Win = w; return w; }, dir => ((CalWin)App.Win).Check(dir)); }
}

class Ev { public string Id = Store.Id(), Title = "New Event", Place = "", Notes = "", Cal = ""; public DateTime From, To; public bool Whole; public int Repeat, Alert = -1; public HashSet<DateTime> Skip = new HashSet<DateTime>(); }
class Occ { public Ev E; public DateTime From, To; }
class Cal { public string Id = Store.Id(), Name; public uint Color; public bool On = true; }

class CalWin : MacWin
{
    static readonly uint[] Colors = { 0x0A84FF, 0x32D74B, 0xFF453A, 0xFF9F0A, 0xBF5AF2, 0xFFD60A, 0x64D2FF, 0xAC8E68 };
    static readonly string[] AlertNames = { "None", "At time of event", "5 minutes before", "15 minutes before", "30 minutes before", "1 hour before", "1 day before" }; static readonly int[] AlertMin = { -1, 0, 5, 15, 30, 60, 1440 };
    readonly List<Ev> evs = new List<Ev>(); readonly List<Cal> cals = new List<Cal>(); readonly StackPanel calList = new StackPanel { Margin = new Thickness(16, 4, 10, 0) }; readonly Border miniBox = new Border { Margin = new Thickness(12, 0, 8, 12) }, tabs = new Border(), body = new Border(); readonly TextBlock head = U.T("", 22, true); readonly TextBox find = new TextBox();
    int view = 2; DateTime at = DateTime.Today, today = DateTime.Today; const double Hour = 46;

    public CalWin() : base("Calendar", "calendar.png", 1040, 700, 216)
    {
        App.Win = this; Load(); view = App.Testing ? 2 : Math.Max(0, Math.Min(3, Reg.Int(@"HKCU\Software\MacamMac", "calView", 2))); var h = U.T("Calendars", 11, true, "Text2"); h.Margin = new Thickness(16, 6, 0, 6); DockPanel.SetDock(h, Side.Top); LeftSide.Children.Add(h); var add = K.Bare(U.T("+  Add Calendar", 13, false, "Text2"), "Add calendar", () => EditCal(null)); add.Margin = new Thickness(16, 0, 0, 14);
        DockPanel.SetDock(add, Side.Bottom); LeftSide.Children.Add(add); DockPanel.SetDock(miniBox, Side.Bottom); LeftSide.Children.Add(miniBox); LeftSide.Children.Add(new ScrollViewer { Style = (Style)U.Res["Over"], Content = calList });
        var bar = new Grid { Margin = new Thickness(16, 11, 12, 6), Height = 32 }; bar.Children.Add(Tool(0xE710, "New event (Ctrl+N)", () => Create(at.Date.AddHours(Math.Min(22, DateTime.Now.Hour + 1)), false), 15)); ((FrameworkElement)bar.Children[0]).HorizontalAlignment = HorizontalAlignment.Left; tabs.HorizontalAlignment = HorizontalAlignment.Center; bar.Children.Add(tabs); var fb = SearchBox(find); fb.Width = 170; fb.HorizontalAlignment = HorizontalAlignment.Right; bar.Children.Add(fb); find.TextChanged += (s, e) => Draw(); DockPanel.SetDock(bar, Side.Top); RightSide.Children.Add(bar);
        var line = new DockPanel { Margin = new Thickness(18, 4, 12, 8) }; var nav = new StackPanel { Orientation = Orientation.Horizontal }; nav.Children.Add(Tool(0xE76B, "Previous", () => Step(-1))); nav.Children.Add(U.Btn("Today", () => { at = DateTime.Today; Draw(); })); nav.Children.Add(Tool(0xE76C, "Next", () => Step(1))); DockPanel.SetDock(nav, Side.Right); line.Children.Add(nav); line.Children.Add(head); DockPanel.SetDock(line, Side.Top); RightSide.Children.Add(line); RightSide.Children.Add(body);
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; e.Handled = true; if (e.Key == Key.N) Create(at.Date.AddHours(Math.Min(22, DateTime.Now.Hour + 1)), false); else if (e.Key == Key.T) { at = DateTime.Today; Draw(); } else if (e.Key == Key.F) find.Focus(); else if (e.Key == Key.Left || e.Key == Key.Right) Step(e.Key == Key.Left ? -1 : 1); else if (e.Key >= Key.D1 && e.Key <= Key.D4) See(e.Key - Key.D1); else e.Handled = false; };
        body.PreviewMouseWheel += (s, e) => { if (view < 2 || find.Text != "") return; e.Handled = true; if ((DateTime.Now - turned).TotalMilliseconds < 260) return; turned = DateTime.Now; Step(e.Delta > 0 ? -1 : 1); };
        K.Every(60000, () => { if (sheetOpen) return; if (today != DateTime.Today) { if (at == today) at = DateTime.Today; today = DateTime.Today; Draw(); } else if (view < 2) Draw(true); }); Draw(); Plan();
    }
    DateTime turned; bool sheetOpen { get { return Keyboard.FocusedElement is TextBox; } }

    void Load()
    {
        foreach (var r in Store.Read("calendar.txt"))
            if (r[0] == "cal") cals.Add(new Cal { Id = Store.At(r, 1), Name = Store.At(r, 2), Color = Convert.ToUInt32(Store.At(r, 3), 16), On = Store.At(r, 4) != "0" });
            else if (r[0] == "event" && Store.D(Store.At(r, 4)) != null && Store.D(Store.At(r, 5)) != null) { int a, b; if (!int.TryParse(Store.At(r, 7), out a)) a = 0; if (!int.TryParse(Store.At(r, 8), out b)) b = -1; var e = new Ev { Id = Store.At(r, 1), Cal = Store.At(r, 2), Title = Store.At(r, 3), From = Store.D(Store.At(r, 4)).Value, To = Store.D(Store.At(r, 5)).Value, Whole = Store.At(r, 6) == "1", Repeat = Math.Max(0, Math.Min(5, a)), Alert = b, Place = Store.At(r, 9), Notes = Store.At(r, 10) }; foreach (var d in Store.At(r, 11).Split(',')) { var x = Store.D(d); if (x != null) e.Skip.Add(x.Value); } evs.Add(e); }
        if (cals.Count == 0) { cals.Add(new Cal { Name = "Home", Color = Colors[0] }); cals.Add(new Cal { Name = "Work", Color = Colors[1] }); } foreach (var e in evs) if (!cals.Any(c => c.Id == e.Cal)) e.Cal = cals[0].Id;
    }
    void Changed() { Store.Write("calendar.txt", cals.Select(c => new[] { "cal", c.Id, c.Name, c.Color.ToString("X6"), c.On ? "1" : "0" }).Concat(evs.Select(e => new[] { "event", e.Id, e.Cal, e.Title, Store.D(e.From), Store.D(e.To), e.Whole ? "1" : "", e.Repeat.ToString(), e.Alert.ToString(), e.Place, e.Notes, string.Join(",", e.Skip.Select(d => Store.D(d))) }))); Plan(); Draw(); }
    // shortcut: alerts of repeating events are planned a year ahead; open Calendar once in that time to plan further.
    void Plan() { var a = DateTime.Today; Alerts.Plan("Calendar", evs.Where(e => e.Alert >= 0).SelectMany(e => Of(e, a, a.AddDays(e.Repeat == 0 ? 3650 : 366))).Select(o => new Alerts.One { Title = o.E.Title, Text = (o.E.Whole ? K.Day(o.From) : K.Day(o.From) + ", " + K.Time(o.From)) + (o.E.Place == "" ? "" : " \u2022 " + o.E.Place), At = (o.E.Whole ? o.From.Date.AddHours(9) : o.From).AddMinutes(-o.E.Alert) })); }

    // ---- Which events fall between two days ----
    static IEnumerable<Occ> Of(Ev e, DateTime a, DateTime b)
    {
        var len = e.To - e.From; int i = 0; if (e.Repeat != 0) { double d = (a - e.To).TotalDays; i = d <= 0 ? 0 : (int)(d / new[] { 1, 1, 7.0 / 5, 7, 31, 366 }[e.Repeat]) - 1; if (i < 0) i = 0; }
        for (var f = e.Repeat == 0 ? e.From : K.Next(e.From, e.Repeat, i); f < b; f = K.Next(e.From, e.Repeat, ++i)) { if ((f + len > a || f >= a) && !e.Skip.Contains(f.Date)) yield return new Occ { E = e, From = f, To = f + len }; if (e.Repeat == 0) yield break; }
    }
    List<Occ> Between(DateTime a, DateTime b) { var on = new HashSet<string>(cals.Where(c => c.On).Select(c => c.Id)); return evs.Where(e => on.Contains(e.Cal)).SelectMany(e => Of(e, a, b)).OrderByDescending(o => o.E.Whole).ThenBy(o => o.From).ToList(); }
    static bool OnDay(Occ o, DateTime d) { return o.From < d.AddDays(1) && (o.To > d || o.From.Date == d); }
    uint ColorOf(Ev e) { return (cals.FirstOrDefault(c => c.Id == e.Cal) ?? cals[0]).Color; }

    void See(int v) { view = v; if (!App.Testing) Reg.Set(@"HKCU\Software\MacamMac", "calView", v); Draw(); }
    void Step(int n) { at = view == 0 ? at.AddDays(n) : view == 1 ? at.AddDays(7 * n) : view == 2 ? at.AddMonths(n) : at.AddYears(n); Draw(); }
    void Draw(bool keep = false)
    {
        double y = -1; var old = body.Child as DockPanel; if (keep && old != null) { var sv = old.Children.OfType<ScrollViewer>().FirstOrDefault(); if (sv != null) y = sv.VerticalOffset; }
        tabs.Child = K.Tabs(new[] { "Day", "Week", "Month", "Year" }, view, See); head.Inlines.Clear(); if (view == 0) head.Inlines.Add(new System.Windows.Documents.Run(at.ToString("d MMMM ", K.En))); else if (view != 3) head.Inlines.Add(new System.Windows.Documents.Run(at.ToString("MMMM ", K.En))); head.Inlines.Add(new System.Windows.Documents.Run(at.ToString("yyyy", K.En)) { FontWeight = FontWeights.Normal }); if (view == 0) head.Inlines.Add(new System.Windows.Documents.Run("   " + at.ToString("dddd", K.En)) { FontWeight = FontWeights.Normal, FontSize = 14 });
        calList.Children.Clear();
        foreach (var c in cals)
        {
            var x = c; var d = new DockPanel { Height = 26, Background = Brushes.Transparent }; d.Children.Add(new Border { Width = 15, Height = 15, CornerRadius = new CornerRadius(4), Background = c.On ? U.B(c.Color) : Brushes.Transparent, BorderBrush = U.B(c.Color), BorderThickness = new Thickness(1.3), Margin = new Thickness(0, 0, 8, 0), Child = c.On ? new TextBlock { Text = "\uE73E", FontFamily = U.Icons, FontSize = 9, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } : null }); d.Children.Add(U.T(c.Name)); var b = K.Bare(d, c.Name + (c.On ? ", shown" : ", hidden"), () => { x.On = !x.On; Changed(); });
            b.ContextMenu = K.Menu(K.Item("Get Info...", () => EditCal(x)), K.Item("Delete...", () => { int n = evs.Count(e => e.Cal == x.Id); Ask("Delete \"" + x.Name + "\"?", n == 0 ? "The calendar is empty." : "This also deletes its " + n + " events. You can't undo this.", "Delete", () => { evs.RemoveAll(e => e.Cal == x.Id); cals.Remove(x); Changed(); }); }, null, false, cals.Count > 1)); calList.Children.Add(b);
        }
        var m = new DateTime(at.Year, at.Month, 1); var few = Between(m.AddDays(-7), m.AddDays(45)); miniBox.Child = new Mini(at, d => { at = d; Draw(); }, d => few.Any(o => OnDay(o, d))); if (find.Text.Trim() != "") Found(); else if (view == 2) MonthView(); else if (view == 3) YearView(); else Hours(view == 0 ? 1 : 7, y);
    }

    FrameworkElement Chip(Occ o, bool time)
    {
        var c = ColorOf(o.E); FrameworkElement r; var name = o.E.Title;
        if (o.E.Whole || o.To.Date > o.From.Date && o.To - o.From >= TimeSpan.FromDays(1)) r = new Border { Background = U.B(c, 210), CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 0, 4, 1), Margin = new Thickness(3, 1, 3, 0), Height = 18, Child = new TextBlock { Text = name, FontSize = 11.5, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis } };
        else { var d = new DockPanel { Height = 18, Margin = new Thickness(5, 1, 4, 0), Background = Brushes.Transparent }; d.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = U.B(c), Margin = new Thickness(0, 0, 5, 0) }); if (time) { var t = U.T(K.Time(o.From), 10.5, false, "Text2"); DockPanel.SetDock(t, Side.Right); d.Children.Add(t); } d.Children.Add(U.T(name, 11.5)); r = d; }
        Wire(r, o); return r;
    }
    void Wire(FrameworkElement r, Occ o)
    {
        r.ToolTip = o.E.Title + "\n" + Span(o) + (o.E.Place == "" ? "" : "\n" + o.E.Place); AutomationProperties.SetName(r, o.E.Title); r.Cursor = Cursors.Hand; Point p = new Point(); r.MouseLeftButtonDown += (s, e) => { p = e.GetPosition(this); e.Handled = true; }; r.MouseLeftButtonUp += (s, e) => { e.Handled = true; Edit(o, false); };
        r.MouseMove += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed && (e.GetPosition(this) - p).Length > 6 && p.X > 0) { DragDrop.DoDragDrop(r, new DataObject("MacEvent", o), DragDropEffects.Move); p = new Point(); } }; r.ContextMenu = K.Menu(K.Item("Get Info...", () => Edit(o, false)), K.Item("Duplicate", () => { var c = Copy(o.E); c.Id = Store.Id(); evs.Add(c); Changed(); }), K.Item("Delete", () => Remove(o)));
    }
    static Ev Copy(Ev e) { return new Ev { Id = e.Id, Title = e.Title, Place = e.Place, Notes = e.Notes, Cal = e.Cal, From = e.From, To = e.To, Whole = e.Whole, Repeat = e.Repeat, Alert = e.Alert, Skip = new HashSet<DateTime>(e.Skip) }; }
    static string Span(Occ o) { return o.E.Whole ? K.Day(o.From) + (o.To.AddDays(-1) > o.From ? " \u2013 " + K.Day(o.To.AddDays(-1)) : "") : K.Day(o.From) + ", " + K.Time(o.From) + " \u2013 " + (o.To.Date > o.From.Date ? K.Day(o.To) + ", " : "") + K.Time(o.To); }
    // Moving one day of a repeating event moves all of them.
    void MoveTo(Occ o, DateTime to) { var d = to - o.From; if (d == TimeSpan.Zero) return; o.E.From += d; o.E.To += d; if (d.Days != 0) o.E.Skip = new HashSet<DateTime>(o.E.Skip.Select(x => x.AddDays(d.Days))); Changed(); }

    void MonthView()
    {
        var p = new DockPanel(); var names = new UniformGrid { Rows = 1 }; var d0 = Mini.First(new DateTime(at.Year, at.Month, 1)); for (int i = 0; i < 7; i++) { var t = U.T(d0.AddDays(i).ToString("ddd", K.En), 12, false, "Text2"); t.HorizontalAlignment = HorizontalAlignment.Right; t.Margin = new Thickness(0, 0, 8, 5); names.Children.Add(t); } DockPanel.SetDock(names, Side.Top); p.Children.Add(names);
        int weeks = d0.AddDays(35).Month == at.Month ? 6 : 5; var g = new UniformGrid { Columns = 7, Rows = weeks, ClipToBounds = true }; var some = Between(d0, d0.AddDays(7 * weeks)); double high = Math.Max(60, (ActualHeight - 2 * Edge - 130) / weeks); int room = Math.Max(1, (int)((high - 32) / 19));
        for (int i = 0; i < weeks * 7; i++)
        {
            var d = d0.AddDays(i); bool now = d == DateTime.Today, inside = d.Month == at.Month; var c = new StackPanel(); var n = U.T((d.Day == 1 ? d.ToString("d MMM", K.En) : d.Day.ToString()), 13, now, inside ? "Text" : "Text2"); var nb = new Border { CornerRadius = new CornerRadius(11), MinWidth = 22, Height = 22, Padding = new Thickness(5, 0, 5, 0), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 3, 3, 1), Child = n }; n.HorizontalAlignment = HorizontalAlignment.Center; if (now) { nb.Background = U.B(0xFF3B30); n.Foreground = Brushes.White; } c.Children.Add(nb); var of = some.Where(o => OnDay(o, d)).ToList(); foreach (var o in of.Take(of.Count > room ? room - 1 : room)) c.Children.Add(Chip(o, true)); if (of.Count > room) { var t = U.T((of.Count - room + 1) + " more...", 11, false, "Text2"); t.Margin = new Thickness(6, 1, 0, 0); c.Children.Add(K.Bare(t, "More on " + K.Day(d), () => { at = d; See(0); })); }
            var b = U.Dyn(new Border { BorderThickness = new Thickness(i % 7 == 0 ? 0 : 1, 1, 0, 0), Child = c, Opacity = inside ? 1 : .6, AllowDrop = true }, Border.BorderBrushProperty, "Line"); if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) U.Dyn(b, Border.BackgroundProperty, "Card"); else b.Background = Brushes.Transparent; b.ClipToBounds = true;
            b.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) Create(d.AddHours(Math.Min(22, DateTime.Now.Hour + 1)), false); else at = d; }; b.Drop += (s, e) => { var o = e.Data.GetData("MacEvent") as Occ; if (o != null) MoveTo(o, d + o.From.TimeOfDay); }; b.ContextMenu = K.Menu(K.Item("New Event", () => Create(d.AddHours(9), false)), K.Item("Show Day", () => { at = d; See(0); })); g.Children.Add(b);
        }
        p.Children.Add(g); body.Child = p;
    }
    void YearView() { var g = new UniformGrid { Columns = 4, Margin = new Thickness(16, 6, 8, 8) }; for (int i = 1; i <= 12; i++) { var m = new DateTime(at.Year, i, 1); var mm = new Mini(m, d => { at = d; See(0); }, null, false, 24) { HorizontalAlignment = HorizontalAlignment.Center }; int k = i; mm.MouseLeftButtonDown += (s, e) => { at = new DateTime(at.Year, k, 1); See(2); }; g.Children.Add(mm); } body.Child = new ScrollViewer { Style = (Style)U.Res["Over"], Content = g }; }

    // Day and week: one column a day, an hour is 46 high.
    void Hours(int days, double y)
    {
        var d0 = days == 1 ? at.Date : Mini.First(at.Date).Date; if (days == 7) d0 = at.Date.AddDays(-(((int)at.DayOfWeek - (int)K.Loc.DateTimeFormat.FirstDayOfWeek + 7) % 7)); var some = Between(d0, d0.AddDays(days)); var p = new DockPanel(); var top = new UniformGrid { Rows = 1, Margin = new Thickness(52, 0, 0, 0) }; DockPanel.SetDock(top, Side.Top); p.Children.Add(top); Func<Occ, bool> whole = o => o.E.Whole || o.To - o.From >= TimeSpan.FromDays(1);
        for (int i = 0; i < days; i++)
        {
            var d = d0.AddDays(i); var c = new StackPanel { AllowDrop = true, Background = Brushes.Transparent }; var h = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; h.Children.Add(U.T(d.ToString("ddd", K.En), 12, false, "Text2")); var n = U.T(d.Day.ToString(), 14, true); var nb = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(3, 0, 0, 0), Child = n }; if (d == DateTime.Today) { nb.Background = U.B(0xFF3B30); n.Foreground = Brushes.White; } h.Children.Add(nb); if (days == 7) c.Children.Add(h); foreach (var o in some.Where(o => whole(o) && OnDay(o, d)).Take(4)) c.Children.Add(Chip(o, false)); c.Children.Add(new Border { Height = 5 }); c.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) Create(d, true); }; top.Children.Add(c);
        }
        var g = new Grid { Height = 24 * Hour, Background = Brushes.Transparent }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) }); for (int i = 0; i < days; i++) g.ColumnDefinitions.Add(new ColumnDefinition());
        for (int h = 0; h < 24; h++) { if (h > 0) { var t = U.T(K.Time(DateTime.Today.AddHours(h)), 10.5, false, "Text2"); t.HorizontalAlignment = HorizontalAlignment.Right; t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new Thickness(0, h * Hour - 8, 7, 0); g.Children.Add(t); } var l = U.Dyn(new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, h * Hour, 0, 0) }, Border.BackgroundProperty, "Line"); Grid.SetColumn(l, 1); Grid.SetColumnSpan(l, days); g.Children.Add(l); }
        for (int i = 0; i < days; i++)
        {
            var d = d0.AddDays(i); var c = U.Dyn(new Border { BorderThickness = new Thickness(1, 0, 0, 0), Background = Brushes.Transparent, AllowDrop = true }, Border.BorderBrushProperty, "Line"); Grid.SetColumn(c, i + 1); g.Children.Add(c); Func<double, DateTime> t = z => d.AddMinutes(Math.Max(0, Math.Min(1425, Math.Floor(z / Hour * 4) * 15))); c.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) Create(t(e.GetPosition(c).Y), false); }; c.Drop += (s, e) => { var o = e.Data.GetData("MacEvent") as Occ; if (o != null) MoveTo(o, whole(o) ? d + o.From.TimeOfDay : t(e.GetPosition(c).Y - 8)); };
            // Events at the same time stand side by side.
            var day = some.Where(o => !whole(o) && OnDay(o, d)).ToList(); var ends = new List<DateTime>(); var run = new List<KeyValuePair<Occ, int>>(); DateTime till = DateTime.MinValue; Action put = () =>
            {
                foreach (var r in run)
                {
                    var o = r.Key; double a = Math.Max(0, (o.From - d).TotalHours), b = Math.Min(24, (o.To - d).TotalHours); var col = ColorOf(o.E); var box = new Grid(); for (int q = 0; q < ends.Count; q++) box.ColumnDefinitions.Add(new ColumnDefinition()); var tx = new StackPanel { Margin = new Thickness(6, 2, 3, 0) }; tx.Children.Add(new TextBlock { Text = o.E.Title, FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }); if (b - a >= .7) tx.Children.Add(new TextBlock { Text = K.Time(o.From) + (o.E.Place == "" ? "" : "  " + o.E.Place), FontSize = 11, Opacity = .8, TextTrimming = TextTrimming.CharacterEllipsis }); U.Dyn(tx, System.Windows.Documents.TextElement.ForegroundProperty, "Text");
                    var e1 = new Border { Background = U.B(col, 85), BorderBrush = U.B(col), BorderThickness = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(4), Height = Math.Max(20, (b - a) * Hour - 2), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(2, a * Hour + 1, 3, 0), Child = tx, ClipToBounds = true }; Wire(e1, o); Grid.SetColumn(e1, r.Value); box.Children.Add(e1); Grid.SetColumn(box, Grid.GetColumn(c)); g.Children.Add(box);
                }
                run.Clear(); ends.Clear();
            };
            foreach (var o in day) { if (o.From >= till) put(); int k = ends.FindIndex(z => z <= o.From); if (k < 0) { ends.Add(o.To); k = ends.Count - 1; } else ends[k] = o.To; run.Add(new KeyValuePair<Occ, int>(o, k)); if (o.To > till) till = o.To; } put();
            if (d == DateTime.Today) { double z = DateTime.Now.TimeOfDay.TotalHours * Hour; var l = new Grid { Height = 8, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-4, z - 4, 0, 0), IsHitTestVisible = false }; l.Children.Add(new Border { Height = 1.5, Background = U.B(0xFF3B30) }); l.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = U.B(0xFF3B30), HorizontalAlignment = HorizontalAlignment.Left }); Grid.SetColumn(l, i + 1); g.Children.Add(l); }
        }
        var sv = new ScrollViewer { Style = (Style)U.Res["Over"], Content = g }; p.Children.Add(sv); body.Child = p; sv.ScrollToVerticalOffset(y >= 0 ? y : Math.Max(0, (Math.Min(14, DateTime.Now.Hour) - 2) * Hour));
    }
    void Found()
    {
        var q = find.Text.Trim(); var p = new StackPanel { Margin = new Thickness(18, 0, 18, 18) }; var some = evs.Where(e => (e.Title + "\n" + e.Place + "\n" + e.Notes).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderBy(e => e.From).ToList(); head.Text = "Results";
        foreach (var e in some) { var o = new Occ { E = e, From = e.From, To = e.To }; p.Children.Add(U.Click(U.Row(e.Title, new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = U.B(ColorOf(e)) }, Span(o) + (e.Repeat > 0 ? ", " + K.Repeats[e.Repeat].ToLowerInvariant() : "")), () => { at = e.From.Date; Edit(o, false); }, e.Title)); } if (some.Count == 0) p.Children.Add(U.T("No Results", 15, false, "Text2")); body.Child = new ScrollViewer { Style = (Style)U.Res["Over"], Content = p };
    }

    // ---- Changing events ----
    void Create(DateTime t, bool whole) { var e = new Ev { From = whole ? t.Date : t, To = whole ? t.Date.AddDays(1) : t.AddHours(1), Whole = whole, Cal = (cals.FirstOrDefault(c => c.On) ?? cals[0]).Id }; at = t.Date; Edit(new Occ { E = e, From = e.From, To = e.To }, true); }
    void Edit(Occ o, bool made)
    {
        var e = Copy(o.E); var t = K.Field(made ? "" : e.Title, "Title"); if (made) t.ToolTip = "Title"; var pl = K.Field(e.Place, "Location"); var no = K.Field(e.Notes, "Notes", double.NaN, true); pl.Margin = new Thickness(0, 0, 0, 8); When a = null, b = null; bool whole = e.Whole;
        a = new When(o.From, "Starts"); b = new When(whole ? o.To.AddDays(-1) : o.To, "Ends"); a.Timed(!whole); b.Timed(!whole); var was = a.Value; a.Changed = () => { b.Set(b.Value + (a.Value - was)); was = a.Value; }; int ai = Math.Max(0, Array.IndexOf(AlertMin, e.Alert));
        var g = U.Group(U.Toggle("All-day", whole, v => { whole = v; a.Timed(!v); b.Timed(!v); if (!v && b.Value <= a.Value) b.Set(a.Value.AddHours(1)); }), U.Row("Starts", a), U.Row("Ends", b), U.Popup("Repeat", K.Repeats, e.Repeat, i => e.Repeat = i), U.Popup("Alert", AlertNames, ai, i => e.Alert = AlertMin[i]), U.Popup("Calendar", cals.Select(c => c.Name), cals.FindIndex(c => c.Id == e.Cal), i => e.Cal = cals[i].Id)); g.Margin = new Thickness(0, 10, 0, 10);
        var lt = U.T("Title", 11, false, "Text2"); var lp = U.T("Location", 11, false, "Text2"); var ln = U.T("Notes", 11, false, "Text2"); foreach (var l in new[] { lt, lp, ln }) l.Margin = new Thickness(4, 0, 0, 3); var f = K.Form(lt, t, g, lp, pl, ln, no); if (!made) { var del = U.Btn("Delete Event", () => { Dismiss(); Remove(o); }); del.Foreground = U.B(0xFF453A); del.Margin = new Thickness(0, 10, 0, 0); del.HorizontalAlignment = HorizontalAlignment.Center; f.Children.Add(del); }
        Ask(made ? "New Event" : "Event", made ? "" : Span(o), made ? "Add" : "OK", () =>
        {
            DateTime x = whole ? a.Value.Date : a.Value, y = whole ? b.Value.Date.AddDays(1) : b.Value; if (y <= x) y = whole ? x.AddDays(1) : x.AddHours(1); var len = y - x; if (!made && x == o.From) x = o.E.From; else if (!made) x = o.E.From + (x - o.From); e.From = x; e.To = x + len; e.Whole = whole; e.Title = t.Text.Trim() == "" ? "New Event" : t.Text.Trim(); e.Place = pl.Text.Trim(); e.Notes = no.Text.Trim(); if (made) evs.Add(e); else evs[evs.FindIndex(z => z.Id == e.Id)] = e; Changed();
        }, f, "Cancel", null, 440);
    }
    void Remove(Occ o)
    {
        if (o.E.Repeat == 0) { evs.RemoveAll(e => e.Id == o.E.Id); Changed(); return; }
        Ask("Delete a repeating event", "Delete only the event on " + K.Day(o.From) + ", or all of them?", "Only This Event", () => { o.E.Skip.Add(o.From.Date); Changed(); }, null, "Delete All", () => { evs.RemoveAll(e => e.Id == o.E.Id); Changed(); }, 330);
    }
    void EditCal(Cal c)
    {
        var t = K.Field(c == null ? "" : c.Name, "Calendar name"); uint col = c == null ? Colors[cals.Count % Colors.Length] : c.Color; var p = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Center }; Action draw = null; draw = () => { p.Children.Clear(); foreach (var x in Colors) { var k = x; var g = new Grid { Width = 30, Height = 30, Background = Brushes.Transparent }; g.Children.Add(new Ellipse { Width = 20, Height = 20, Fill = U.B(k) }); if (k == col) g.Children.Add(new Ellipse { Width = 27, Height = 27, Stroke = U.B(k), StrokeThickness = 2 }); p.Children.Add(K.Bare(g, "Color " + k.ToString("X6"), () => { col = k; draw(); })); } }; draw();
        Ask(c == null ? "New Calendar" : "Calendar Info", "Name and color", "OK", () => { var n = t.Text.Trim(); if (n == "") return; if (c == null) { c = new Cal(); cals.Add(c); } c.Name = n; c.Color = col; Changed(); }, K.Form(t, p), "Cancel", null, 320);
    }

    public void Check(string dir)
    {
        var d = DateTime.Today; Action<string, double, double, int, int, string> add = (n, h, len, rep, cal, place) => evs.Add(new Ev { Title = n, From = d.AddHours(h), To = d.AddHours(h + len), Repeat = rep, Cal = cals[cal].Id, Place = place, Alert = 15 }); add("Rapat guru", 9, 1.5, 0, 1, "Ruang 2"); add("Telepon wali murid", 9.5, 1, 0, 0, ""); add("Olahraga", 6, 1, 3, 0, ""); add("Susun laporan", 13, 2, 2, 1, ""); evs.Add(new Ev { Title = "Liburan", From = d.AddDays(3), To = d.AddDays(5), Whole = true, Cal = cals[0].Id }); Changed();
        var x = new Ev { From = new DateTime(2026, 1, 5, 8, 0, 0), To = new DateTime(2026, 1, 5, 9, 0, 0), Repeat = 3 }; K.Must(Of(x, new DateTime(2026, 12, 21), new DateTime(2026, 12, 28)).Single().From == new DateTime(2026, 12, 21, 8, 0, 0), "weekly"); x.Skip.Add(new DateTime(2026, 12, 21)); K.Must(!Of(x, new DateTime(2026, 12, 21), new DateTime(2026, 12, 28)).Any(), "one left out"); x.Repeat = 2; K.Must(Of(x, new DateTime(2026, 12, 26), new DateTime(2026, 12, 28)).Count() == 0 && Of(x, new DateTime(2026, 12, 28), new DateTime(2027, 1, 2)).Count() == 5, "weekdays"); x.Repeat = 5; K.Must(Of(x, new DateTime(2030, 1, 1), new DateTime(2031, 1, 1)).Count() == 1, "yearly"); x.Repeat = 1; K.Must(Of(x, new DateTime(2026, 12, 1), new DateTime(2027, 1, 1)).Count() == 30, "daily");
        var l = evs.Last(); K.Must(OnDay(Of(l, d, d.AddDays(9)).Single(), d.AddDays(4)) && !OnDay(Of(l, d, d.AddDays(9)).Single(), d.AddDays(5)), "two days"); UpdateLayout(); See(2); App.Shot(dir + "/cal-month.png"); See(1); App.Shot(dir + "/cal-week.png"); See(0); App.Shot(dir + "/cal-day.png"); See(3); App.Shot(dir + "/cal-year.png"); See(2); Edit(Of(evs[0], d, d.AddDays(1)).First(), false); App.Shot(dir + "/cal-edit.png"); Dismiss();
        var o = Of(evs[0], d, d.AddDays(1)).First(); MoveTo(o, o.From.AddDays(1)); K.Must(evs[0].From == d.AddDays(1).AddHours(9), "move"); var r = Store.Read("calendar.txt"); K.Must(r.Count(z => z[0] == "event") == 5, "file"); int n0 = evs.Count; evs.Clear(); cals.Clear(); Load(); K.Must(evs.Count == n0 && evs[0].Place == "Ruang 2" && evs[0].Alert == 15, "read again"); find.Text = "rapat"; App.Shot(dir + "/cal-find.png"); find.Text = ""; Theme(true); App.Shot(dir + "/cal-light.png"); Directory.Delete(Store.Dir, true);
    }
}
