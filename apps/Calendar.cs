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
    static int Main(string[] a) { U.SideTone = 0xEDEDED; return App.Run(a, "Calendar", x => { var w = new CalWin(); App.Win = w; if (!string.IsNullOrEmpty(x)) w.Loaded += (s, e) => w.TakeFile(x); return w; }, dir => ((CalWin)App.Win).Check(dir)); }
}

class Ev { public string Id = Store.Id(), Title = "New Event", Place = "", Notes = "", Cal = "", Url = ""; public DateTime From, To; public bool Whole; public int Repeat, Alert = -1, Travel; public HashSet<DateTime> Skip = new HashSet<DateTime>(); }
class Occ { public Ev E; public DateTime From, To; }
class Cal { public string Id = Store.Id(), Name; public uint Color; public bool On = true; }

class CalWin : MacWin
{
    static readonly uint[] Colors = { 0x0A84FF, 0x32D74B, 0xFF453A, 0xFF9F0A, 0xBF5AF2, 0xFFD60A, 0x64D2FF, 0xAC8E68 };
    static readonly string[] AlertNames = { "None", "At time of event", "5 minutes before", "15 minutes before", "30 minutes before", "1 hour before", "1 day before" }; static readonly string[] Travels = { "None", "5 minutes", "15 minutes", "30 minutes", "1 hour", "1 hour, 30 minutes", "2 hours" }; static readonly int[] TravelMin = { 0, 5, 15, 30, 60, 90, 120 }; static readonly int[] AlertMin = { -1, 0, 5, 15, 30, 60, 1440 };
    readonly List<Ev> evs = new List<Ev>(); readonly List<Cal> cals = new List<Cal>(); readonly StackPanel calList = new StackPanel { Margin = new Thickness(16, 4, 10, 0) }; readonly Border miniBox = new Border { Margin = new Thickness(12, 0, 8, 12) }, tabs = new Border(), body = new Border(); readonly TextBlock head = U.T("", 27, true); readonly TextBox find = new TextBox();
    int view = 2; DateTime at = DateTime.Today, today = DateTime.Today; const double Hour = 46;

    public CalWin() : base("Calendar", "calendar.png", 1040, 700, 216)
    {
        App.Win = this; Load(); view = App.Testing ? 2 : Math.Max(0, Math.Min(3, Reg.Int(@"HKCU\Software\MacamMac", "calView", 2))); var add = K.Bare(U.T("+  Add Calendar", 13, false, "Text2"), "Add calendar", () => EditCal(null)); add.Margin = new Thickness(16, 0, 0, 14);
        DockPanel.SetDock(add, Side.Bottom); LeftSide.Children.Add(add); DockPanel.SetDock(miniBox, Side.Bottom); LeftSide.Children.Add(miniBox); LeftSide.Children.Add(new ScrollViewer { Style = (Style)U.Res["Over"], Content = calList });
        var bar = new Grid { Margin = new Thickness(16, 10, 12, 6), Height = 34 }; Button tray = null, air = null; tray = Tool(TraySign, "Inbox", () => Inbox(tray)); air = Tool(AirSign, "Share", () => K.Drop(air, K.Menu(K.Item("Export Calendar\u2026", Export), K.Item("Copy This Day", CopyDay), new Separator(), K.Item("Print\u2026", Print, "Ctrl+P")))); plusCaps = Caps(Tool(0xE710, "New event (Ctrl+N)", () => Create(at.Date.AddHours(Math.Min(22, DateTime.Now.Hour + 1)), false), 15)); plusCaps.HorizontalAlignment = HorizontalAlignment.Left; bar.Children.Add(plusCaps); tabs.HorizontalAlignment = HorizontalAlignment.Center; bar.Children.Add(tabs);
        var ends = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; var fb = CapsSearch(find); fb.Margin = new Thickness(8, 0, 0, 0); ends.Children.Add(Caps(air)); ends.Children.Add(fb); bar.Children.Add(ends); find.TextChanged += (s, e) => Draw(); DockPanel.SetDock(bar, Side.Top); RightSide.Children.Add(bar);
        var two = Caps(Tool(0xE787, "Calendars", () => { SideShown(); }, 15), tray); two.HorizontalAlignment = HorizontalAlignment.Right; two.VerticalAlignment = VerticalAlignment.Top; two.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(two);
        var line = new DockPanel { Margin = new Thickness(18, 4, 12, 8) }; var nav = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) }; var pv = Caps(Tool(0xE76B, "Previous", () => Step(-1), 11)); var tw = U.T("Today", 13, true); tw.Margin = new Thickness(10, 0, 10, 1); var td = K.Bare(tw, "Today", () => { at = DateTime.Today; Draw(); }); var tb = Caps(td); tb.Margin = new Thickness(6, 0, 6, 0); nav.Children.Add(pv); nav.Children.Add(tb); nav.Children.Add(Caps(Tool(0xE76C, "Next", () => Step(1), 11))); DockPanel.SetDock(nav, Side.Right); line.Children.Add(nav); line.Children.Add(head); DockPanel.SetDock(line, Side.Top); RightSide.Children.Add(line); RightSide.Children.Add(body);
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; e.Handled = true; if (e.Key == Key.N) Create(at.Date.AddHours(Math.Min(22, DateTime.Now.Hour + 1)), false); else if (e.Key == Key.P) Print(); else if (e.Key == Key.T) { at = DateTime.Today; Draw(); } else if (e.Key == Key.F) ((Action)fb.Tag)(); else if (e.Key == Key.Left || e.Key == Key.Right) Step(e.Key == Key.Left ? -1 : 1); else if (e.Key >= Key.D1 && e.Key <= Key.D4) See(e.Key - Key.D1); else e.Handled = false; };
        body.PreviewMouseWheel += (s, e) => { if (view < 2 || find.Text != "") return; e.Handled = true; if ((DateTime.Now - turned).TotalMilliseconds < 260) return; turned = DateTime.Now; Step(e.Delta > 0 ? -1 : 1); };
        if (!App.Testing) FreshHolidays(); K.Every(60000, () => { if (!App.Testing) FreshHolidays(); if (sheetOpen) return; if (today != DateTime.Today) { if (at == today) at = DateTime.Today; today = DateTime.Today; Draw(); } else if (view < 2) Draw(true); }); Draw(); Plan();
    }
    readonly List<Cal> other = new List<Cal> { new Cal { Id = "!rem", Name = "Scheduled Reminders", Color = 0x0A84FF }, new Cal { Id = "!bday", Name = "Birthdays", Color = 0x8E9BB3 }, new Cal { Id = "!hol", Name = "Indonesia Holidays", Color = 0xBF5AF2 } }; string selCal = ""; Occ sel;
    DateTime turned; bool sheetOpen { get { return Keyboard.FocusedElement is TextBox; } }

    void Load()
    {
        foreach (var r in Store.Read("calendar.txt"))
            if (r[0] == "cal") cals.Add(new Cal { Id = Store.At(r, 1), Name = Store.At(r, 2), Color = Convert.ToUInt32(Store.At(r, 3), 16), On = Store.At(r, 4) != "0" });
            else if (r[0] == "other") { var x = other.FirstOrDefault(c => c.Id == Store.At(r, 1)); if (x != null) x.On = Store.At(r, 2) != "0"; }
            else if (r[0] == "event" && Store.D(Store.At(r, 4)) != null && Store.D(Store.At(r, 5)) != null) { int a, b; if (!int.TryParse(Store.At(r, 7), out a)) a = 0; if (!int.TryParse(Store.At(r, 8), out b)) b = -1; var e = new Ev { Id = Store.At(r, 1), Cal = Store.At(r, 2), Title = Store.At(r, 3), From = Store.D(Store.At(r, 4)).Value, To = Store.D(Store.At(r, 5)).Value, Whole = Store.At(r, 6) == "1", Repeat = Math.Max(0, Math.Min(5, a)), Alert = b, Place = Store.At(r, 9), Notes = Store.At(r, 10), Url = Store.At(r, 12) }; if (int.TryParse(Store.At(r, 13), out a)) e.Travel = Math.Max(0, a); foreach (var d in Store.At(r, 11).Split(',')) { var x = Store.D(d); if (x != null) e.Skip.Add(x.Value); } evs.Add(e); }
        if (cals.Count == 0) { cals.Add(new Cal { Name = "Home", Color = Colors[0] }); cals.Add(new Cal { Name = "Work", Color = Colors[1] }); } foreach (var e in evs) if (!cals.Any(c => c.Id == e.Cal)) e.Cal = cals[0].Id;
    }
    void Changed() { Store.Write("calendar.txt", cals.Select(c => new[] { "cal", c.Id, c.Name, c.Color.ToString("X6"), c.On ? "1" : "0" }).Concat(other.Select(c => new[] { "other", c.Id, c.On ? "1" : "0" })).Concat(evs.Select(e => new[] { "event", e.Id, e.Cal, e.Title, Store.D(e.From), Store.D(e.To), e.Whole ? "1" : "", e.Repeat.ToString(), e.Alert.ToString(), e.Place, e.Notes, string.Join(",", e.Skip.Select(d => Store.D(d))), e.Url, e.Travel.ToString() }))); Plan(); Draw(); }
    // shortcut: alerts of repeating events are planned a year ahead; open Calendar once in that time to plan further.
    void Plan() { var a = DateTime.Today; Alerts.Plan("Calendar", evs.Where(e => e.Alert >= 0).SelectMany(e => Of(e, a, a.AddDays(e.Repeat == 0 ? 3650 : 366))).Select(o => new Alerts.One { Title = o.E.Title, Text = (o.E.Whole ? K.Day(o.From) : K.Day(o.From) + ", " + K.Time(o.From)) + (o.E.Place == "" ? "" : " \u2022 " + o.E.Place), At = (o.E.Whole ? o.From.Date.AddHours(9) : o.From).AddMinutes(-o.E.Alert - o.E.Travel) })); }

    // ---- Which events fall between two days ----
    static IEnumerable<Occ> Of(Ev e, DateTime a, DateTime b)
    {
        var len = e.To - e.From; int i = 0; if (e.Repeat != 0) { double d = (a - e.To).TotalDays; i = d <= 0 ? 0 : (int)(d / new[] { 1, 1, 7.0 / 5, 7, 31, 366 }[e.Repeat]) - 1; if (i < 0) i = 0; }
        for (var f = e.Repeat == 0 ? e.From : K.Next(e.From, e.Repeat, i); f < b; f = K.Next(e.From, e.Repeat, ++i)) { if ((f + len > a || f >= a) && !e.Skip.Contains(f.Date)) yield return new Occ { E = e, From = f, To = f + len }; if (e.Repeat == 0) yield break; }
    }
    List<Occ> Between(DateTime a, DateTime b) { var on = new HashSet<string>(cals.Where(c => c.On).Select(c => c.Id)); return evs.Where(e => on.Contains(e.Cal)).Concat(Others(a, b)).SelectMany(e => Of(e, a, b)).OrderByDescending(o => o.E.Whole).ThenBy(o => o.From).ToList(); }
    static bool OnDay(Occ o, DateTime d) { return o.From < d.AddDays(1) && (o.To > d || o.From.Date == d); }
    uint ColorOf(Ev e) { return (cals.Concat(other).FirstOrDefault(c => c.Id == e.Cal) ?? cals[0]).Color; }

    void See(int v) { view = v; sel = null; if (!App.Testing) Reg.Set(@"HKCU\Software\MacamMac", "calView", v); Draw(); }
    FrameworkElement plusCaps; void SideShown() { ToggleSide(plusCaps); Draw(true); }
    void Step(int n) { at = view == 0 ? at.AddDays(n) : view == 1 ? at.AddDays(7 * n) : view == 2 ? at.AddMonths(n) : at.AddYears(n); Draw(); }
    void Draw(bool keep = false)
    {
        double y = -1; var old = body.Child as DockPanel; if (keep && old != null) { var sv = old.Children.OfType<ScrollViewer>().FirstOrDefault(); if (sv != null) y = sv.VerticalOffset; }
        tabs.Child = K.Tabs(new[] { "Day", "Week", "Month", "Year" }, view, See); head.Inlines.Clear(); if (view == 0) head.Inlines.Add(new System.Windows.Documents.Run(at.ToString("d MMMM ", K.En))); else if (view != 3) head.Inlines.Add(new System.Windows.Documents.Run(at.ToString("MMMM ", K.En))); head.Inlines.Add(new System.Windows.Documents.Run(at.ToString("yyyy", K.En)) { FontWeight = FontWeights.Normal }); if (view == 0) head.Inlines.Add(new System.Windows.Documents.Run("\n" + at.ToString("dddd", K.En)) { FontWeight = FontWeights.Normal, FontSize = 17 });
        calList.Children.Clear();
        calList.Children.Add(Sec("On This PC")); foreach (var c in cals) CalRow(c, true); calList.Children.Add(Sec("Other")); foreach (var c in other) CalRow(c, false);
        var m = new DateTime(at.Year, at.Month, 1); miniBox.Child = new Mini(at, d => { at = d; Draw(); }); if (find.Text.Trim() != "") Found(); else if (view == 2) MonthView(); else if (view == 3) YearView(); else Hours(view == 0 ? 1 : 7, y);
    }

    static TextBlock Sec(string t) { var h = U.T(t, 11, true, "Text2"); h.Margin = new Thickness(2, 10, 0, 5); return h; }
    void CalRow(Cal c, bool mine)
    {
        var box = K.Bare(new Border { Width = 15, Height = 15, CornerRadius = new CornerRadius(4), Background = c.On ? U.B(c.Color) : Brushes.Transparent, BorderBrush = U.B(c.Color), BorderThickness = new Thickness(1.3), Child = c.On ? new TextBlock { Text = "\uE73E", FontFamily = U.Icons, FontSize = 9, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } : null }, c.Name + (c.On ? ", shown" : ", hidden"), () => { c.On = !c.On; Changed(); });
        var d = new DockPanel(); box.Margin = new Thickness(6, 0, 9, 0); d.Children.Add(box); d.Children.Add(U.T(c.Name, 13, mine && c.Id == selCal)); var r = new Border { Height = 28, CornerRadius = new CornerRadius(8), Child = d, Background = Brushes.Transparent }; if (mine && c.Id == selCal) U.Dyn(r, Border.BackgroundProperty, "Track"); calList.Children.Add(r); if (!mine) return;
        // New events go to the calendar chosen here.
        r.MouseLeftButtonUp += (s, e) => { if (selCal == c.Id) return; selCal = c.Id; Draw(true); };
        r.ContextMenu = K.Menu(K.Item("Get Info...", () => EditCal(c)), K.Item("New Event", () => { selCal = c.Id; Create(at.Date.AddHours(Math.Min(22, DateTime.Now.Hour + 1)), false); }), K.Item("Delete...", () => { int n = evs.Count(e => e.Cal == c.Id); Ask("Delete \"" + c.Name + "\"?", n == 0 ? "The calendar is empty." : "This also deletes its " + n + " events. You can't undo this.", "Delete", () => { evs.RemoveAll(e => e.Cal == c.Id); cals.Remove(c); Changed(); }); }, null, false, cals.Count > 1));
    }

    // ---- The calendars under Other: only shown here, changed in their own app ----
    static bool Fixed_(Ev e) { return e.Id[0] == '!'; }
    static readonly System.Globalization.UmAlQuraCalendar Hijri = new System.Globalization.UmAlQuraCalendar(); static readonly System.Globalization.ChineseLunisolarCalendar Lunar = new System.Globalization.ChineseLunisolarCalendar();
    static Dictionary<int, List<Ev>> years = new Dictionary<int, List<Ev>>();
    static DateTime Easter(int y) { int a = y % 19, b = y / 100, c = y % 100, h = (19 * a + b - b / 4 - (b - (b + 8) / 25 + 1) / 3 + 15) % 30, l = (32 + 2 * (b % 4) + 2 * (c / 4) - h - c % 4) % 7, m = (a + 11 * h + 22 * l) / 451, n = h + l - 7 * m + 114; return new DateTime(y, n / 31, n % 31 + 1); }
    // The public list of holidays in Indonesia, with the dates the government has set; read again every day and kept for when there is no internet.
    const string Source = "https://calendar.google.com/calendar/ical/en.indonesian%23holiday%40group.v.calendar.google.com/public/basic.ics";
    static List<Ev> live = new List<Ev>(); static string HolFile { get { return System.IO.Path.Combine(Store.Dir, "holidays.ics"); } }
    static List<Ev> ReadIcs(string t)
    {
        var o = new List<Ev>(); t = t.Replace("\r", "").Replace("\n ", ""); foreach (var x in t.Split(new[] { "BEGIN:VEVENT" }, StringSplitOptions.None).Skip(1))
        {
            Func<string, string> of = k => { var l = x.Split('\n').FirstOrDefault(z => z.StartsWith(k)); return l == null ? "" : l.Substring(l.IndexOf(':') + 1).Replace("\\n", "\n").Replace("\\,", ",").Replace("\\;", ";").Trim(); };
            DateTime d; if (!DateTime.TryParseExact(of("DTSTART"), "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) || of("SUMMARY") == "") continue; var note = of("DESCRIPTION"); int cut = note.IndexOf("To hide observances"); if (cut >= 0) note = note.Substring(0, cut).Trim();
            o.Add(new Ev { Id = "!h" + d.ToString("yyyyMMdd") + o.Count, Title = of("SUMMARY"), Notes = note, From = d, To = d.AddDays(1), Whole = true, Cal = "!hol" });
        }
        return o;
    }
    static string FetchHolidays() { System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12; using (var w = new System.Net.WebClient { Encoding = System.Text.Encoding.UTF8 }) return w.DownloadString(Source); }
    bool asking; DateTime tried;
    void FreshHolidays()
    {
        try { if (live.Count == 0 && File.Exists(HolFile)) { live = ReadIcs(File.ReadAllText(HolFile)); years.Clear(); } } catch (IOException e) { App.Log(e); }
        if (asking || live.Count > 0 && File.GetLastWriteTime(HolFile) > DateTime.Now.AddDays(-1) || tried > DateTime.Now.AddMinutes(-15)) return; asking = true; tried = DateTime.Now;
        U.Async(() => { var t = FetchHolidays(); var l = ReadIcs(t); if (l.Count > 0) File.WriteAllText(HolFile, t); return l; }, l => { asking = false; if (l.Count == 0) return; live = l; years.Clear(); if (!sheetOpen) Draw(); }, e => asking = false);   // Without internet the calculated dates stay.
    }
    static List<Ev> Holidays(int y)
    {
        List<Ev> o; if (years.TryGetValue(y, out o)) return o; o = live.Where(x => x.From.Year == y).ToList(); if (o.Count > 5) return years[y] = o; o = new List<Ev>(); Action<DateTime, string, string> add = (d, n, w) => { if (d.Year == y) o.Add(new Ev { Id = "!h" + d.ToString("yyyyMMdd"), Title = n, Notes = w, From = d, To = d.AddDays(1), Whole = true, Cal = "!hol" }); };
        add(new DateTime(y, 1, 1), "New Year's Day", ""); add(new DateTime(y, 5, 1), "Labour Day", ""); add(new DateTime(y, 6, 1), "Pancasila Day", ""); add(new DateTime(y, 8, 17), "Independence Day", ""); add(new DateTime(y, 12, 25), "Christmas Day", ""); var e = Easter(y); add(e.AddDays(-2), "Good Friday", ""); add(e, "Easter Sunday", ""); add(e.AddDays(39), "Ascension Day", "");
        const string About = "Calculated date. The government may set it a day earlier or later."; if (y >= 1950 && y <= 2070) foreach (int h in new[] { Hijri.GetYear(new DateTime(y, 1, 1)), Hijri.GetYear(new DateTime(y, 12, 31)) }.Distinct()) { add(Hijri.ToDateTime(h, 1, 1, 0, 0, 0, 0), "Islamic New Year", About); add(Hijri.ToDateTime(h, 3, 12, 0, 0, 0, 0), "Maulid Nabi", About); add(Hijri.ToDateTime(h, 7, 27, 0, 0, 0, 0), "Isra Mi'raj", About); add(Hijri.ToDateTime(h, 9, 1, 0, 0, 0, 0), "First Day of Ramadan", About); add(Hijri.ToDateTime(h, 10, 1, 0, 0, 0, 0), "Eid al-Fitr", About); add(Hijri.ToDateTime(h, 10, 2, 0, 0, 0, 0), "Eid al-Fitr", About); add(Hijri.ToDateTime(h, 12, 10, 0, 0, 0, 0), "Eid al-Adha", About); }
        if (y >= 1950 && y <= 2099) add(Lunar.ToDateTime(y, 1, 1, 0, 0, 0, 0), "Lunar New Year", About); return years[y] = o;
    }
    static DateTime? Born(string s) { DateTime d; if (string.IsNullOrWhiteSpace(s)) return null; return DateTime.TryParse(s, K.Loc, System.Globalization.DateTimeStyles.None, out d) || DateTime.TryParse(s, K.En, System.Globalization.DateTimeStyles.None, out d) ? d : (DateTime?)null; }
    IEnumerable<Ev> Others(DateTime a, DateTime b)
    {
        if (other[0].On) foreach (var r in Store.Read("reminders.txt")) { var d = r[0] == "item" ? Store.D(Store.At(r, 5)) : null; if (d == null || Store.At(r, 7) != "") continue; bool timed = Store.At(r, 6) == "1"; int n; if (!int.TryParse(Store.At(r, 9), out n)) n = 0; yield return new Ev { Id = "!r" + Store.At(r, 1), Title = Store.At(r, 3), Notes = Store.At(r, 4), From = timed ? d.Value : d.Value.Date, To = timed ? d.Value.AddMinutes(30) : d.Value.Date.AddDays(1), Whole = !timed, Repeat = Math.Max(0, Math.Min(5, n)), Cal = "!rem" }; }
        if (other[1].On) foreach (var r in Store.Read("contacts.txt")) { var d = Born(Store.At(r, 7)); if (d == null) continue; var name = (Store.At(r, 1) + " " + Store.At(r, 2)).Trim(); if (name == "") name = Store.At(r, 3); for (int y = a.Year; y <= b.Year; y++) { var x = new DateTime(y, d.Value.Month, Math.Min(d.Value.Day, DateTime.DaysInMonth(y, d.Value.Month))); yield return new Ev { Id = "!b" + Store.At(r, 0), Title = name + "'s Birthday", From = x, To = x.AddDays(1), Whole = true, Cal = "!bday" }; } }
        if (other[2].On) for (int y = a.Year; y <= b.Year; y++) foreach (var e in Holidays(y)) yield return e;
    }

    // The event's color, made dark or light enough to read on its own pale tint.
    Brush Ink(uint c) { var x = U.C(c); Func<byte, byte> f = v => (byte)(IsLight ? v * .52 : v + (255 - v) * .5); return new SolidColorBrush(Color.FromRgb(f(x.R), f(x.G), f(x.B))); }
    // What stands before the name: a ring for a reminder, a sign for a birthday or a holiday.
    FrameworkElement Sign(Ev e, uint c, double size)
    {
        if (e.Cal == "!rem") return new Ellipse { Width = size, Height = size, Stroke = U.B(c), StrokeThickness = 1.4, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center }; if (!Fixed_(e)) return null;
        return new Border { Width = size + 1, Height = size + 1, CornerRadius = new CornerRadius(size), Background = U.B(c), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = e.Cal == "!bday" ? "\uE77B" : "\uE735", FontFamily = U.Icons, FontSize = size - 5, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
    }
    FrameworkElement Again(Ev e, Brush ink) { var t = new TextBlock { Text = "\uE8EE", FontFamily = U.Icons, FontSize = 10, Foreground = ink, Margin = new Thickness(3, 1, 4, 0), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(t, Side.Right); return t; }
    FrameworkElement Chip(Occ o, bool time)
    {
        var c = ColorOf(o.E); var ink = Ink(c); FrameworkElement r; var name = new TextBlock { Text = o.E.Title, FontSize = 11.5, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }; var d = new DockPanel { Height = 18 }; var sign = Sign(o.E, c, 11);
        if (o.E.Whole || o.To.Date > o.From.Date && o.To - o.From >= TimeSpan.FromDays(1)) { if (o.E.Cal == "!rem") U.Dyn(name, TextBlock.ForegroundProperty, "Text"); else name.Foreground = ink; if (o.E.Repeat > 0) d.Children.Add(Again(o.E, ink)); if (sign != null) d.Children.Add(sign); d.Children.Add(name); r = new Border { Background = o.E.Cal == "!rem" ? U.B(0x8E8E93, 36) : U.B(c, 56), CornerRadius = new CornerRadius(9), Padding = new Thickness(sign == null ? 7 : 3, 0, 4, 0), Margin = new Thickness(3, 1, 3, 1), Child = d }; }
        else { U.Dyn(name, TextBlock.ForegroundProperty, "Text"); d.Margin = new Thickness(5, 1, 4, 1); d.Background = Brushes.Transparent; d.Children.Add(sign ?? new Border { Width = 3, Height = 13, CornerRadius = new CornerRadius(1.5), Background = U.B(c), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center }); if (time) { var t = U.T(K.Time(o.From), 10.5, false, "Text2"); DockPanel.SetDock(t, Side.Right); d.Children.Add(t); } d.Children.Add(name); r = d; }
        if (Same(o, sel)) r.Opacity = .6; Wire(r, o); return r;
    }
    static bool Same(Occ a, Occ b) { return a != null && b != null && a.E.Id == b.E.Id && a.From == b.From; }
    void Show_(Occ o) { if (view == 0) { sel = o; at = o.From.Date; Draw(true); } else if (Fixed_(o.E)) Ask(o.E.Title, Span(o) + (o.E.Notes == "" ? "" : "\n" + o.E.Notes), "OK", null, null, null); else Edit(o, false); }
    static string AppOf(Ev e) { return e.Cal == "!rem" ? "Reminders" : e.Cal == "!bday" ? "Contacts" : null; }
    void Wire(FrameworkElement r, Occ o)
    {
        r.ToolTip = o.E.Title + "\n" + Span(o) + (o.E.Place == "" ? "" : "\n" + o.E.Place); AutomationProperties.SetName(r, o.E.Title); r.Cursor = Cursors.Hand; Point p = new Point(); r.MouseLeftButtonDown += (s, e) => { p = e.GetPosition(this); e.Handled = true; if (e.ClickCount == 2 && view == 0 && !Fixed_(o.E)) { p = new Point(); Edit(o, false); } }; r.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (p.X > 0) Show_(o); };
        if (Fixed_(o.E)) { var app = AppOf(o.E); r.ContextMenu = K.Menu(K.Item("Get Info...", () => Show_(o)), app == null ? null : K.Item("Open in " + app, () => U.Open(System.IO.Path.Combine(App.Dir, app + ".exe"))), AskSiri(o)); return; }
        r.MouseMove += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed && (e.GetPosition(this) - p).Length > 6 && p.X > 0) { DragDrop.DoDragDrop(r, new DataObject("MacEvent", o), DragDropEffects.Move); p = new Point(); } }; r.ContextMenu = K.Menu(K.Item("Get Info...", () => Edit(o, false)), K.Item("Duplicate", () => { var c = Copy(o.E); c.Id = Store.Id(); evs.Add(c); Changed(); }), K.Item("Delete", () => Remove(o)), AskSiri(o));
    }
    static MenuItem AskSiri(Occ o)
    {
        var exe = System.IO.Path.Combine(App.Dir, "Siri.exe"); if (!File.Exists(exe)) return null;
        return K.Item("Ask Siri", () => U.Open(exe, "\"panel:" + ("Help me get ready for this event: " + o.E.Title + ", " + K.Day(o.From) + (o.E.Whole ? "" : ", " + Span(o)) + (o.E.Place == "" ? "" : ", " + o.E.Place)).Replace('"', '\'').Replace('\\', '/').Replace('\n', ' ') + "\""));
    }

    // ---- The pane beside a day: a small month and the chosen event ----
    FrameworkElement Info()
    {
        var p = new StackPanel { Margin = new Thickness(16, 0, 14, 14) }; var mm = new Mini(at, d => { at = d; sel = null; Draw(); }) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 18) }; p.Children.Add(mm);
        if (sel != null && !Fixed_(sel.E)) { var now = evs.FirstOrDefault(e => e.Id == sel.E.Id); if (now == null) sel = null; else sel.E = now; }
        if (sel == null) { var t = U.T("No Event Selected", 15, false, "Text2"); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 60, 0, 0); p.Children.Add(t); }
        else
        {
            var o = sel; var e = o.E; var c = ColorOf(e); var h = new DockPanel { Margin = new Thickness(4, 0, 4, 2) }; h.Children.Add(Sign(e, c, 14) ?? new Border { Width = 4, CornerRadius = new CornerRadius(2), Background = U.B(c), Margin = new Thickness(0, 2, 9, 2) }); h.Children.Add(U.T(e.Title, 17, true, "Text", true)); p.Children.Add(h); if (e.Place != "") { var pl = U.T(e.Place, 13, false, "Text2", true); pl.Margin = new Thickness(17, 0, 4, 0); p.Children.Add(pl); }
            var rows = new List<UIElement> { U.Row("Date", U.T(K.Day(o.From), 13, false, "Text2")), U.Row("Time", U.T(e.Whole ? "All day" : K.Time(o.From) + " \u2013 " + K.Time(o.To), 13, false, "Text2")), U.Row("Repeat", U.T(K.Repeats[e.Repeat], 13, false, "Text2")) }; if (!Fixed_(e)) rows.Add(U.Row("Alert", U.T(AlertNames[Math.Max(0, Array.IndexOf(AlertMin, e.Alert))], 13, false, "Text2"))); rows.Add(U.Row("Calendar", U.T(cals.Concat(other).First(x => x.Id == e.Cal).Name, 13, false, "Text2"))); var g = U.Group(rows); g.Margin = new Thickness(0, 12, 0, 10); p.Children.Add(g);
            if (e.Notes != "") { var n = U.T(e.Notes, 13, false, "Text", true); n.Margin = new Thickness(4, 0, 4, 12); p.Children.Add(n); } var app = AppOf(e); var bs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; if (app != null) bs.Children.Add(U.Btn("Open in " + app, () => U.Open(System.IO.Path.Combine(App.Dir, app + ".exe")))); else if (!Fixed_(e)) { var del = U.Btn("Delete", () => Remove(o)); del.Foreground = U.B(0xFF453A); del.Margin = new Thickness(0, 0, 8, 0); bs.Children.Add(del); bs.Children.Add(U.Btn("Edit", () => Edit(o, false))); } p.Children.Add(bs);
        }
        return U.Dyn(new Border { Width = 300, BorderThickness = new Thickness(1, 0, 0, 0), Child = new ScrollViewer { Style = (Style)U.Res["Over"], Content = p } }, Border.BorderBrushProperty, "Line");
    }

    // ---- Inbox and sharing: invitations come and go as .ics files ----
    void Inbox(FrameworkElement by)
    {
        var soon = Between(DateTime.Today, DateTime.Today.AddDays(7)).Where(o => !Fixed_(o.E) && o.To > DateTime.Now).Take(6).ToList(); var m = K.Menu(K.Item(soon.Count == 0 ? "No Upcoming Events" : "Next 7 Days", () => { }, null, false, false)); foreach (var o in soon) { var x = o; m.Items.Add(K.Item(x.E.Title + "  " + (x.E.Whole ? K.Day(x.From) : K.Day(x.From) + ", " + K.Time(x.From)), () => { at = x.From.Date; Draw(); Show_(x); })); }
        m.Items.Add(new Separator()); m.Items.Add(K.Item("Open Invitation\u2026", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Calendar file (*.ics)|*.ics" }; if (d.ShowDialog(this) != true) return; int n = Take(File.ReadAllText(d.FileName)); if (n == 0) Tell("No events found", "This file has no events that Calendar can read."); })); K.Drop(by, m);
    }
    protected override void Sync(bool before) { if (before) return; evs.Clear(); cals.Clear(); Load(); Draw(); Plan(); }
    protected override void Asked(string arg) { if (!string.IsNullOrEmpty(arg)) TakeFile(arg); }
    public void TakeFile(string f)
    {
        if (!f.EndsWith(".ics", StringComparison.OrdinalIgnoreCase) || !File.Exists(f)) return; int n = 0; string text = null; U.Try(() => { text = File.ReadAllText(f); n = ReadIcs(text).Count; }); if (text == null) return;
        if (n == 0) { Tell("No events found", "This file has no events that Calendar can read."); return; } Ask("Add " + n + (n == 1 ? " event" : " events") + " to your calendar?", System.IO.Path.GetFileName(f), "Add", () => Take(text), null, "Cancel");
    }
    // Prints the days on show as a list, on white paper.
    void Print()
    {
        var d = new PrintDialog(); if (d.ShowDialog() != true) return; DateTime a = at.Date, b = a.AddDays(1); if (view == 1) { a = a.AddDays(-(((int)a.DayOfWeek - (int)K.Loc.DateTimeFormat.FirstDayOfWeek + 7) % 7)); b = a.AddDays(7); } else if (view == 2) { a = new DateTime(at.Year, at.Month, 1); b = a.AddMonths(1); } else if (view == 3) { a = new DateTime(at.Year, 1, 1); b = a.AddYears(1); }
        U.Try(() => d.PrintDocument(((System.Windows.Documents.IDocumentPaginatorSource)Sheet(a, b, d.PrintableAreaWidth, d.PrintableAreaHeight)).DocumentPaginator, "Calendar"));
    }
    System.Windows.Documents.FlowDocument Sheet(DateTime a, DateTime b, double wide, double high)
    {
        var f = new System.Windows.Documents.FlowDocument { PagePadding = new Thickness(56), ColumnWidth = 9999, PageWidth = wide, PageHeight = high, FontFamily = FontFamily, FontSize = 12, Foreground = Brushes.Black }; Action<string, double, bool> say = (t, z, bold) => f.Blocks.Add(new System.Windows.Documents.Paragraph(new System.Windows.Documents.Run(t)) { FontSize = z, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, Margin = new Thickness(0, bold ? 10 : 2, 0, 2) });
        say(a.ToString(b - a > TimeSpan.FromDays(300) ? "yyyy" : "MMMM yyyy", K.En), 24, true); var all = Between(a, b); for (var d = a; d < b; d = d.AddDays(1)) { var day = all.Where(o => OnDay(o, d)).ToList(); if (day.Count == 0) continue; say(d.ToString("dddd, d MMMM", K.En), 14, true); foreach (var o in day) say((o.E.Whole ? "all-day" : K.Time(o.From) + " \u2013 " + K.Time(o.To)) + "   " + o.E.Title + (o.E.Place == "" ? "" : "  (" + o.E.Place + ")"), 12, false); } if (all.Count == 0) say("No Events", 12, false); return f;
    }
    void Export() { var d = new Microsoft.Win32.SaveFileDialog { FileName = "Calendar.ics", Filter = "Calendar file (*.ics)|*.ics" }; if (d.ShowDialog(this) == true) File.WriteAllText(d.FileName, Ics(evs), new System.Text.UTF8Encoding(false)); }
    void CopyDay() { var t = string.Join("\r\n", Between(at.Date, at.Date.AddDays(1)).Select(o => (o.E.Whole ? "All day" : K.Time(o.From) + " \u2013 " + K.Time(o.To)) + "  " + o.E.Title + (o.E.Place == "" ? "" : ", " + o.E.Place))); if (t == "") Tell("Nothing to copy", "There are no events on this day."); else U.Try(() => Clipboard.SetText(at.ToString("D", K.En) + "\r\n" + t)); }
    static string Quote(string s) { return s.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n"); }
    static string Unquote(string s) { return System.Text.RegularExpressions.Regex.Replace(s, @"\\(.)", x => x.Groups[1].Value == "n" || x.Groups[1].Value == "N" ? "\n" : x.Groups[1].Value); }
    static string Ics(IEnumerable<Ev> some)
    {
        var b = new System.Text.StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Macam Mac//Calendar//EN\r\n"); var rule = new[] { "", "DAILY", "WEEKLY;BYDAY=MO,TU,WE,TH,FR", "WEEKLY", "MONTHLY", "YEARLY" }; Func<DateTime, bool, string> t = (d, w) => w ? ";VALUE=DATE:" + d.ToString("yyyyMMdd") : ":" + d.ToString("yyyyMMdd'T'HHmmss");
        foreach (var e in some) { b.Append("BEGIN:VEVENT\r\nUID:" + e.Id + "@macam-mac\r\nDTSTAMP:" + DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'") + "\r\nDTSTART" + t(e.From, e.Whole) + "\r\nDTEND" + t(e.To, e.Whole) + "\r\nSUMMARY:" + Quote(e.Title) + "\r\n"); if (e.Place != "") b.Append("LOCATION:" + Quote(e.Place) + "\r\n"); if (e.Notes != "") b.Append("DESCRIPTION:" + Quote(e.Notes) + "\r\n"); if (e.Url != "") b.Append("URL:" + e.Url + "\r\n"); if (e.Repeat > 0) b.Append("RRULE:FREQ=" + rule[e.Repeat] + "\r\n"); foreach (var x in e.Skip) b.Append("EXDATE" + t(e.Whole ? x : x + e.From.TimeOfDay, e.Whole) + "\r\n"); b.Append("END:VEVENT\r\n"); }
        return b.Append("END:VCALENDAR\r\n").ToString();
    }
    static DateTime? When_(string v) { DateTime d; var u = v.EndsWith("Z"); v = v.TrimEnd('Z'); if (!DateTime.TryParseExact(v, new[] { "yyyyMMdd'T'HHmmss", "yyyyMMdd" }, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d)) return null; return u ? DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime() : d; }
    // shortcut: times in a named time zone are read as local time and unusual repeat rules as no repeat; add a zone table if invitations from abroad come in.
    int Take(string text)
    {
        Ev e = null; int n = 0; bool ended = false; foreach (var l in System.Text.RegularExpressions.Regex.Replace(text, "\r?\n[ \t]", "").Split('\n').Select(x => x.TrimEnd('\r')))
        {
            int i = l.IndexOf(':'); if (i < 0) continue; var k = l.Substring(0, i).Split(';')[0].ToUpperInvariant(); var v = l.Substring(i + 1); if (k == "BEGIN" && v == "VEVENT") { e = new Ev { Cal = (cals.FirstOrDefault(c => c.Id == selCal) ?? cals[0]).Id }; ended = false; continue; } if (e == null) continue;
            if (k == "END" && v == "VEVENT") { if (e.From != default(DateTime)) { if (!ended || e.To <= e.From) e.To = e.Whole ? e.From.AddDays(1) : e.From.AddHours(1); evs.Add(e); n++; at = e.From.Date; } e = null; }
            else if (k == "SUMMARY") e.Title = Unquote(v); else if (k == "LOCATION") e.Place = Unquote(v); else if (k == "URL") e.Url = v.Trim(); else if (k == "DESCRIPTION") e.Notes = Unquote(v); else if (k == "DTSTART") { var d = When_(v); if (d != null) { e.From = d.Value; e.Whole = v.Length == 8; } } else if (k == "DTEND") { var d = When_(v); if (d != null) { e.To = d.Value; ended = true; } }
            else if (k == "EXDATE") { var d = When_(v); if (d != null) e.Skip.Add(d.Value.Date); } else if (k == "RRULE" && v.IndexOf("INTERVAL", StringComparison.Ordinal) < 0 && v.IndexOf("COUNT", StringComparison.Ordinal) < 0 && v.IndexOf("UNTIL", StringComparison.Ordinal) < 0) e.Repeat = v.Contains("DAILY") ? 1 : v.Contains("BYDAY=MO,TU,WE,TH,FR") ? 2 : v.Contains("WEEKLY") ? v.Contains(",") ? 0 : 3 : v.Contains("MONTHLY") ? 4 : v.Contains("YEARLY") ? 5 : 0;
        }
        if (n > 0) Changed(); return n;
    }
    static Ev Copy(Ev e) { return new Ev { Id = e.Id, Title = e.Title, Place = e.Place, Notes = e.Notes, Cal = e.Cal, From = e.From, To = e.To, Whole = e.Whole, Repeat = e.Repeat, Alert = e.Alert, Url = e.Url, Travel = e.Travel, Skip = new HashSet<DateTime>(e.Skip) }; }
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
        var d0 = days == 1 ? at.Date : Mini.First(at.Date).Date; if (days == 7) d0 = at.Date.AddDays(-(((int)at.DayOfWeek - (int)K.Loc.DateTimeFormat.FirstDayOfWeek + 7) % 7)); var some = Between(d0, d0.AddDays(days)); var p = new DockPanel(); if (days == 1) { var side = U.Dyn(new Border { Child = Info() }, Border.BackgroundProperty, "SideBg"); DockPanel.SetDock(side, Side.Right); p.Children.Add(side); } var top = new UniformGrid { Rows = 1 }; var tl = U.T("all-day", 10.5, false, "Text2"); tl.Width = 45; tl.TextAlignment = TextAlignment.Right; tl.VerticalAlignment = VerticalAlignment.Top; tl.Margin = new Thickness(0, days == 7 ? 33 : 3, 7, 0); var topRow = new DockPanel(); topRow.Children.Add(tl); topRow.Children.Add(top); var tr = U.Dyn(new Border { Child = topRow, BorderThickness = new Thickness(0, days == 1 ? 1 : 0, 0, 1) }, Border.BorderBrushProperty, "Edge"); DockPanel.SetDock(tr, Side.Top); p.Children.Add(tr); Func<Occ, bool> whole = o => o.E.Whole || o.To - o.From >= TimeSpan.FromDays(1);
        for (int i = 0; i < days; i++)
        {
            var d = d0.AddDays(i); var c = new StackPanel { AllowDrop = true, Background = Brushes.Transparent }; var h = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; bool rest = d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday; h.Height = 30; h.Children.Add(U.T(d.ToString("ddd", K.En), 14, false, rest ? "Text2" : "Text")); var n = U.T(d.Day.ToString(), 14, d == DateTime.Today, rest ? "Text2" : "Text"); if (days == 7) c.SetResourceReference(Panel.BackgroundProperty, rest ? "Card" : "Win"); var nb = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(3, 0, 0, 0), Child = n }; if (d == DateTime.Today) { nb.Background = U.B(0xFF3B30); n.Foreground = Brushes.White; } h.Children.Add(nb); if (days == 7) c.Children.Add(h); foreach (var o in some.Where(o => whole(o) && OnDay(o, d)).Take(4)) c.Children.Add(Chip(o, false)); c.Children.Add(new Border { Height = 5 }); c.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) Create(d, true); }; top.Children.Add(c);
        }
        var g = new Grid { Height = 24 * Hour, Background = Brushes.Transparent }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) }); for (int i = 0; i < days; i++) g.ColumnDefinitions.Add(new ColumnDefinition());
        for (int h = 0; h < 24; h++) { if (h > 0) { var t = U.T(K.Time(DateTime.Today.AddHours(h)), 10.5, false, "Text2"); t.HorizontalAlignment = HorizontalAlignment.Right; t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new Thickness(0, h * Hour - 8, 7, 0); g.Children.Add(t); } var l = U.Dyn(new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, h * Hour, 0, 0) }, Border.BackgroundProperty, "Line"); Grid.SetColumn(l, 1); Grid.SetColumnSpan(l, days); g.Children.Add(l); }
        for (int i = 0; i < days; i++)
        {
            var d = d0.AddDays(i); var c = U.Dyn(new Border { BorderThickness = new Thickness(1, 0, 0, 0), Background = Brushes.Transparent, AllowDrop = true }, Border.BorderBrushProperty, "Line"); if (days == 7 && (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday)) U.Dyn(c, Border.BackgroundProperty, "Card"); Grid.SetColumn(c, i + 1); g.Children.Insert(0, c); Func<double, DateTime> t = z => d.AddMinutes(Math.Max(0, Math.Min(1425, Math.Floor(z / Hour * 4) * 15))); c.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) Create(t(e.GetPosition(c).Y), false); }; c.Drop += (s, e) => { var o = e.Data.GetData("MacEvent") as Occ; if (o != null) MoveTo(o, whole(o) ? d + o.From.TimeOfDay : t(e.GetPosition(c).Y - 8)); };
            // Events at the same time stand side by side.
            var day = some.Where(o => !whole(o) && OnDay(o, d)).ToList(); var ends = new List<DateTime>(); var run = new List<KeyValuePair<Occ, int>>(); DateTime till = DateTime.MinValue; Action put = () =>
            {
                foreach (var r in run)
                {
                    var o = r.Key; double a = Math.Max(0, (o.From - d).TotalHours), b = Math.Min(24, (o.To - d).TotalHours); var col = ColorOf(o.E); var box = new Grid(); for (int q = 0; q < ends.Count; q++) box.ColumnDefinitions.Add(new ColumnDefinition()); var tx = new StackPanel { Margin = new Thickness(6, 2, 2, 0) }; var ink = Ink(col); bool rem = o.E.Cal == "!rem"; Action<string, string, double> add = (ic, w, fs) => { var q = new DockPanel(); if (ic != null) q.Children.Add(new TextBlock { Text = ic, FontFamily = U.Icons, FontSize = 10, Margin = new Thickness(0, 1, 4, 0), VerticalAlignment = VerticalAlignment.Center }); q.Children.Add(new TextBlock { Text = w, FontSize = fs, TextTrimming = TextTrimming.CharacterEllipsis }); tx.Children.Add(q); };
                    var t1 = new DockPanel(); if (o.E.Repeat > 0) t1.Children.Add(Again(o.E, ink)); var sg = Sign(o.E, col, 12); if (sg != null) t1.Children.Add(sg); t1.Children.Add(new TextBlock { Text = o.E.Title, FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }); tx.Children.Add(t1); if (b - a >= .9 && o.E.Place != "") add("\uE707", o.E.Place, 11); if (b - a >= (o.E.Place == "" ? .9 : 1.3)) add("\uE823", K.Time(o.From) + " \u2013 " + K.Time(o.To), 11); if (rem) U.Dyn(tx, System.Windows.Documents.TextElement.ForegroundProperty, "Text"); else System.Windows.Documents.TextElement.SetForeground(tx, ink);
                    // An opaque sheet under the tint, so the hour lines don't cross the text.
                    var bar = new Border { Width = 3, CornerRadius = new CornerRadius(1.5), Background = U.B(col), Margin = new Thickness(2, 2, 0, 2), Visibility = rem ? Visibility.Collapsed : Visibility.Visible }; var inn = new DockPanel(); inn.Children.Add(bar); inn.Children.Add(tx); var e1 = U.Dyn(new Border { CornerRadius = new CornerRadius(5), Height = Math.Max(20, (b - a) * Hour - 2), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(2, a * Hour + 1, 3, 0), ClipToBounds = true, Child = new Border { CornerRadius = new CornerRadius(5), Background = Same(o, sel) ? U.B(col, 110) : rem ? U.B(0x8E8E93, 40) : U.B(col, 56), Child = inn } }, Border.BackgroundProperty, "Win"); Wire(e1, o); Grid.SetColumn(e1, r.Value); box.Children.Add(e1); Grid.SetColumn(box, Grid.GetColumn(c)); g.Children.Add(box);
                }
                run.Clear(); ends.Clear();
            };
            foreach (var o in day) { if (o.From >= till) put(); int k = ends.FindIndex(z => z <= o.From); if (k < 0) { ends.Add(o.To); k = ends.Count - 1; } else ends[k] = o.To; run.Add(new KeyValuePair<Occ, int>(o, k)); if (o.To > till) till = o.To; } put();
            if (d == DateTime.Today) { double z = DateTime.Now.TimeOfDay.TotalHours * Hour; var l = new Grid { Height = 8, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-4, z - 4, 0, 0), IsHitTestVisible = false }; l.Children.Add(new Border { Height = 1.5, Background = U.B(0xFF3B30) }); l.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = U.B(0xFF3B30), HorizontalAlignment = HorizontalAlignment.Left }); Grid.SetColumn(l, i + 1); g.Children.Add(l); var all = new Border { Height = 1, Background = U.B(0xFF3B30, 90), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, z, 0, 0), IsHitTestVisible = false }; Grid.SetColumn(all, 1); Grid.SetColumnSpan(all, days); g.Children.Add(all); g.Children.Add(new Border { Background = U.B(0xFF3B30), CornerRadius = new CornerRadius(9), Height = 18, Padding = new Thickness(6, 0, 6, 1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, z - 9, 3, 0), IsHitTestVisible = false, Child = new TextBlock { Text = K.Time(DateTime.Now), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center } }); }
        }
        var sv = new ScrollViewer { Style = (Style)U.Res["Over"], Content = g }; p.Children.Add(sv); body.Child = p; sv.ScrollToVerticalOffset(y >= 0 ? y : Math.Max(0, (Math.Min(14, DateTime.Now.Hour) - 2) * Hour));
    }
    void Found()
    {
        var q = find.Text.Trim(); var p = new StackPanel { Margin = new Thickness(18, 0, 18, 18) }; var some = evs.Concat(Others(at.AddYears(-1), at.AddYears(1))).Where(e => (e.Title + "\n" + e.Place + "\n" + e.Notes).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderBy(e => e.From).ToList(); head.Text = "Results";
        foreach (var e in some) { var o = new Occ { E = e, From = e.From, To = e.To }; p.Children.Add(U.Click(U.Row(e.Title, new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = U.B(ColorOf(e)) }, Span(o) + (e.Repeat > 0 ? ", " + K.Repeats[e.Repeat].ToLowerInvariant() : "")), () => { at = e.From.Date; Show_(o); }, e.Title)); } if (some.Count == 0) p.Children.Add(U.T("No Results", 15, false, "Text2")); body.Child = new ScrollViewer { Style = (Style)U.Res["Over"], Content = p };
    }

    // ---- Changing events ----
    void Create(DateTime t, bool whole) { var e = new Ev { From = whole ? t.Date : t, To = whole ? t.Date.AddDays(1) : t.AddHours(1), Whole = whole, Cal = (cals.FirstOrDefault(c => c.Id == selCal) ?? cals.FirstOrDefault(c => c.On) ?? cals[0]).Id }; at = t.Date; Edit(new Occ { E = e, From = e.From, To = e.To }, true); }
    TextBox saying; static IEnumerable<DependencyObject> Inside_(DependencyObject o) { foreach (var c in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) { yield return c; foreach (var x in Inside_(c)) yield return x; } }
    void Edit(Occ o, bool made)
    {
        var e = Copy(o.E); var t = K.Field(made ? "" : e.Title, "Title"); if (made) t.ToolTip = "Title"; var pl = K.Field(e.Place, "Location"); var no = K.Field(e.Notes, "Notes", double.NaN, true); no.Height = 44; pl.Margin = new Thickness(0, 0, 0, 8); When a = null, b = null; bool whole = e.Whole;
        a = new When(o.From, "Starts"); b = new When(whole ? o.To.AddDays(-1) : o.To, "Ends"); a.Timed(!whole); b.Timed(!whole); var was = a.Value; a.Changed = () => { b.Set(b.Value + (a.Value - was)); was = a.Value; }; int ai = Math.Max(0, Array.IndexOf(AlertMin, e.Alert));
        var g = U.Group(U.Toggle("All-day", whole, v => { whole = v; a.Timed(!v); b.Timed(!v); if (!v && b.Value <= a.Value) b.Set(a.Value.AddHours(1)); }), U.Row("Starts", a), U.Row("Ends", b), U.Popup("Repeat", K.Repeats, e.Repeat, i => e.Repeat = i), U.Popup("Alert", AlertNames, ai, i => e.Alert = AlertMin[i]), U.Popup("Travel time", Travels, Math.Max(0, Array.IndexOf(TravelMin, e.Travel)), i => e.Travel = TravelMin[i]), U.Popup("Calendar", cals.Select(c => c.Name), cals.FindIndex(c => c.Id == e.Cal), i => e.Cal = cals[i].Id)); g.Margin = new Thickness(0, 10, 0, 10);
        // A sentence fills in the rest: only what it names changes.
        TextBox tell; FrameworkElement said = null; bool named = !made; t.TextChanged += (s, z) => { if (t.IsKeyboardFocused) named = true; }; var pops = Inside_(g).OfType<ComboBox>().ToList(); var from0 = o.From; var to0 = o.To; var place0 = e.Place;
        said = Phrase.Field(made ? "Describe event: Lunch with Sari tomorrow at 12:30" : "Describe a change: move to Friday at 3 pm", p =>
        {
            if (made && !named) t.Text = p.Title; if (p.Place != "" || made) pl.Text = p.Place == "" ? place0 : p.Place; if (p.From == null) { a.Set(from0); b.Set(e.Whole ? to0.AddDays(-1) : to0); was = a.Value; return; }
            bool all = !p.Timed && made || !p.Timed && whole; var f0 = p.Timed || all ? p.From.Value : p.From.Value.Date + from0.TimeOfDay; var t0 = p.Timed || all ? p.To.Value : f0 + (to0 - from0); if (p.Timed && !made && p.To - p.From == TimeSpan.FromHours(1) && !e.Whole) t0 = f0 + (to0 - from0); var sw = Inside_(g).OfType<System.Windows.Controls.Primitives.ToggleButton>().FirstOrDefault(x => !(x.TemplatedParent is ComboBox)); if (sw != null && sw.IsChecked != all) sw.IsChecked = all; whole = all; a.Timed(!all); b.Timed(!all); a.Set(f0); b.Set(all ? t0.AddDays(-1) : t0); was = a.Value;
            if (pops.Count >= 6) { var plain = pops.Where(x => x.Items.Count == K.Repeats.Length || x.Items.Count == AlertNames.Length).ToList(); if (p.Repeat > 0) foreach (var c in plain.Where(c => c.Items.Count == K.Repeats.Length).Take(1)) c.SelectedIndex = p.Repeat; if (p.Alert >= 0) foreach (var c in plain.Where(c => c.Items.Count == AlertNames.Length).Take(1)) c.SelectedIndex = Array.IndexOf(AlertMin, AlertMin.OrderBy(m => Math.Abs(m - p.Alert)).First()); }
        }, out tell); saying = tell;
        var lt = U.T("Title", 11, false, "Text2"); var lp = U.T("Location", 11, false, "Text2"); var ln = U.T("Notes", 11, false, "Text2"); var lu = U.T("URL", 11, false, "Text2"); var ur = K.Field(e.Url, "URL"); ur.Margin = new Thickness(0, 0, 0, 8); foreach (var l in new[] { lt, lp, ln, lu }) l.Margin = new Thickness(4, 0, 0, 3); var f = K.Form(said, lt, t, g, lp, pl, lu, ur, ln, no); var see = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) }; var mp = U.Btn("Show in Maps", () => { if (pl.Text.Trim() != "") U.Open("https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(pl.Text.Trim())); }); var go = U.Btn("Open URL", () => { Uri x; if (Uri.TryCreate(ur.Text.Contains("://") ? ur.Text.Trim() : "https://" + ur.Text.Trim(), UriKind.Absolute, out x) && (x.Scheme == "https" || x.Scheme == "http")) U.Open(x.AbsoluteUri); }); go.Margin = new Thickness(8, 0, 0, 0); Action lit = () => { mp.IsEnabled = pl.Text.Trim() != ""; go.IsEnabled = ur.Text.Trim() != ""; }; pl.TextChanged += (s, z) => lit(); ur.TextChanged += (s, z) => lit(); lit(); see.Children.Add(mp); see.Children.Add(go); f.Children.Add(see); if (!made) { var del = U.Btn("Delete Event", () => { Dismiss(); Remove(o); }); del.Foreground = U.B(0xFF453A); del.Margin = new Thickness(8, 0, 0, 0); see.Children.Add(del); }
        Ask(made ? "New Event" : "Event", made ? "" : Span(o), made ? "Add" : "OK", () =>
        {
            DateTime x = whole ? a.Value.Date : a.Value, y = whole ? b.Value.Date.AddDays(1) : b.Value; if (y <= x) y = whole ? x.AddDays(1) : x.AddHours(1); var len = y - x; if (!made && x == o.From) x = o.E.From; else if (!made) x = o.E.From + (x - o.From); e.From = x; e.To = x + len; e.Whole = whole; e.Title = t.Text.Trim() == "" ? "New Event" : t.Text.Trim(); e.Place = pl.Text.Trim(); e.Notes = no.Text.Trim(); e.Url = ur.Text.Trim(); if (made) evs.Add(e); else evs[evs.FindIndex(z => z.Id == e.Id)] = e; Changed();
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
        var l = evs.Last(); K.Must(OnDay(Of(l, d, d.AddDays(9)).Single(), d.AddDays(4)) && !OnDay(Of(l, d, d.AddDays(9)).Single(), d.AddDays(5)), "two days"); UpdateLayout(); See(2); App.Shot(dir + "/cal-month.png"); See(1); App.Shot(dir + "/cal-week.png"); See(0); App.Shot(dir + "/cal-day.png"); See(3); App.Shot(dir + "/cal-year.png"); See(2); Edit(Of(evs[0], d, d.AddDays(1)).First(), false); App.Shot(dir + "/cal-edit.png"); Dismiss(); Phrase.Check(); { int n9 = evs.Count; Create(d.AddHours(9), false); saying.Text = "Makan siang dengan Sari besok jam 12:30 di Kantin"; App.Shot(dir + "/cal-say.png"); Inside_(this).OfType<Button>().First(bb => bb.IsDefault).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); var z = evs.Last(); K.Must(evs.Count == n9 + 1 && z.Title == "Makan siang dengan Sari" && z.Place == "Kantin" && z.From == d.AddDays(1).AddHours(12.5) && !z.Whole, "event from a sentence"); evs.Remove(z); Changed(); }
        var o = Of(evs[0], d, d.AddDays(1)).First(); MoveTo(o, o.From.AddDays(1)); K.Must(evs[0].From == d.AddDays(1).AddHours(9), "move"); var r = Store.Read("calendar.txt"); K.Must(r.Count(z => z[0] == "event") == 5, "file"); K.Must(Sheet(d, d.AddDays(2), 700, 900).Blocks.Count > 3, "print"); evs[0].Url = "https://x.id"; evs[0].Travel = 30; Changed(); int n0 = evs.Count; evs.Clear(); cals.Clear(); Load(); K.Must(evs.Count == n0 && evs[0].Place == "Ruang 2" && evs[0].Alert == 15 && evs[0].Url == "https://x.id" && evs[0].Travel == 30, "read again"); var ics = Ics(evs); int n1 = evs.Count; var was = evs.Select(z => z.Title + z.From.ToString("s") + z.To.ToString("s") + z.Repeat).ToList(); evs.Clear(); K.Must(Take(ics) == n1 && evs.Select(z => z.Title + z.From.ToString("s") + z.To.ToString("s") + z.Repeat).SequenceEqual(was) && evs[0].Place == "Ruang 2", "ics"); K.Must(Unquote(Quote("a,b;c\\n\nd")) == "a,b;c\\n\nd", "ics text");
        var hl = ReadIcs("BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nDTSTART;VALUE=DATE:20270310\r\nDESCRIPTION:Public holiday\\nDate is tentative\r\nSUMMARY:Idul Fitri\\, first\r\n  day\r\nEND:VEVENT\r\nEND:VCALENDAR"); K.Must(hl.Count == 1 && hl[0].Title == "Idul Fitri, first day" && hl[0].From == new DateTime(2027, 3, 10), "holiday list");
        if (Environment.GetEnvironmentVariable("MACAM_LIVE") == "1") { hl = ReadIcs(FetchHolidays()); Console.WriteLine("live holidays " + hl.Count + ", 2027: " + hl.Count(zz => zz.From.Year == 2027)); K.Must(hl.Any(zz => zz.From == new DateTime(2027, 8, 17)), "live holidays"); }
        K.Must(Easter(2026) == new DateTime(2026, 4, 5) && Holidays(2026).Any(z => z.Title == "Independence Day"), "holidays"); Store.Write("reminders.txt", new[] { new[] { "list", "l", "Reminders", "0A84FF" }, new[] { "item", "r1", "l", "Kirim paket", "", Store.D(d.AddHours(11)), "1", "", "", "0", "0" }, new[] { "item", "r2", "l", "Sudah", "", Store.D(d), "", Store.D(d), "", "0", "0" } }); Store.Write("contacts.txt", new[] { new[] { "p1", "Sari", "Dewi", "", "", "", "", "12 March 1990", "" } });
        K.Must(Others(d, d.AddDays(1)).Count(z => z.Cal == "!rem") == 1 && Others(new DateTime(2027, 3, 1), new DateTime(2027, 4, 1)).Any(z => z.Cal == "!bday" && z.From == new DateTime(2027, 3, 12)), "others"); at = d; See(0); Show_(Between(d, d.AddDays(1)).First(z => !Fixed_(z.E))); App.Shot(dir + "/cal-day-info.png"); See(1); App.Shot(dir + "/cal-week-full.png"); See(2); find.Text = "rapat"; App.Shot(dir + "/cal-find.png"); find.Text = ""; Theme(true); App.Shot(dir + "/cal-light.png"); See(1); App.Shot(dir + "/cal-light-week.png"); SideShown(); App.Shot(dir + "/cal-noside.png"); SideShown(); Directory.Delete(Store.Dir, true);
    }
}
