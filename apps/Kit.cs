// What Calculator, Notes, Reminders, Calendar, Clock and Activity Monitor share: files, alerts, dates.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Side = System.Windows.Controls.Dock;

// Lines of tab-separated values in %APPDATA%\Macam Mac. The version before the last change is kept as .bak.
static class Store
{
    static string dir;
    public static string Dir
    {
        get
        {
            if (dir == null) { bool test = App.Testing || Environment.GetCommandLineArgs().Any(x => x.StartsWith("--shots="));   /* Main may read files before App.Run says that this is a check. */ dir = test ? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MacamMacCheck" + System.Diagnostics.Process.GetCurrentProcess().Id) : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Macam Mac"); if (test && Directory.Exists(dir)) Directory.Delete(dir, true);   /* Left by an older check with the same process number. */ Directory.CreateDirectory(dir); }
            return dir;
        }
    }
    public static string File(string name) { return System.IO.Path.Combine(Dir, name); }
    public static List<string[]> Read(string name)
    {
        var f = File(name); if (Lost(f) && !Lost(f + ".bak")) f += ".bak"; if (!System.IO.File.Exists(f)) return new List<string[]>();
        return System.IO.File.ReadAllLines(f, Encoding.UTF8).Where(l => l != "").Select(l => l.Split('\t').Select(Un).ToArray()).ToList();
    }
    // A power cut can leave a file that is empty or full of zeros; the copy from before that is still good.
    static bool Lost(string f) { if (!System.IO.File.Exists(f)) return true; using (var s = System.IO.File.OpenRead(f)) return s.ReadByte() <= 0; }
    public static void Write(string name, IEnumerable<string[]> rows) { Bytes(name, new UTF8Encoding(false).GetBytes(string.Join("\r\n", rows.Select(r => string.Join("\t", r.Select(Esc)))) + "\r\n")); }
    public static void Bytes(string name, byte[] b)
    {
        var f = File(name); var t = f + ".tmp"; using (var s = new FileStream(t, FileMode.Create)) { s.Write(b, 0, b.Length); s.Flush(true); }
        if (Lost(f)) System.IO.File.Delete(f);   // A damaged file must not replace the good copy.
        if (System.IO.File.Exists(f)) System.IO.File.Replace(t, f, f + ".bak"); else System.IO.File.Move(t, f);
    }
    static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n"); }
    static string Un(string s)
    {
        if (s.IndexOf('\\') < 0) return s; var b = new StringBuilder();
        for (int i = 0; i < s.Length; i++) { if (s[i] != '\\' || i + 1 == s.Length) { b.Append(s[i]); continue; } i++; b.Append(s[i] == 't' ? '\t' : s[i] == 'n' ? '\n' : s[i]); }
        return b.ToString();
    }
    public static string At(string[] r, int i) { return i < r.Length ? r[i] : ""; }
    public static string D(DateTime? d) { return d == null ? "" : d.Value.ToString("s", CultureInfo.InvariantCulture); }
    public static DateTime? D(string s) { DateTime d; return DateTime.TryParseExact(s, "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : (DateTime?)null; }
    public static string Id() { return Guid.NewGuid().ToString("N").Substring(0, 12); }
}

// Notifications that Windows shows at their time, also while the app is closed.
static class Alerts
{
    public class One { public string Id, Title, Text; public DateTime At; public bool Ring; }
    // Replaces everything this app has planned. Windows keeps at most 4096 of them.
    public static void Plan(string app, IEnumerable<One> all)
    {
        if (App.Testing) return; var list = all.Where(x => x.At > DateTime.Now.AddSeconds(2)).OrderBy(x => x.At).Take(1000).ToList();
        U.Async(() =>
        {
            var n = Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier("MacamMac." + app);
            foreach (var o in n.GetScheduledToastNotifications().ToList()) n.RemoveFromSchedule(o);
            foreach (var a in list)
            {
                var x = new Windows.Data.Xml.Dom.XmlDocument(); Func<string, string> e = s => System.Security.SecurityElement.Escape(s ?? "");
                x.LoadXml("<toast" + (a.Ring ? " scenario=\"alarm\"" : "") + "><visual><binding template=\"ToastGeneric\"><text>" + e(a.Title) + "</text><text>" + e(a.Text) + "</text></binding></visual>" +
                    (a.Ring ? "<actions><action activationType=\"system\" arguments=\"snooze\" content=\"Snooze\"/><action activationType=\"system\" arguments=\"dismiss\" content=\"Stop\"/></actions><audio src=\"ms-winsoundevent:Notification.Looping.Alarm2\" loop=\"true\"/>" : "") + "</toast>");
                n.AddToSchedule(new Windows.UI.Notifications.ScheduledToastNotification(x, new DateTimeOffset(a.At)));
            }
            return 0;
        }, r => { }, ex => { if (!told) { told = true; App.Win.Tell("Alerts can't be planned", "Windows refused: " + ex.Message); } });
    }
    // One more, for an app that isn't open: it plans all of its own again when it starts.
    public static void Add(string app, One a)
    {
        if (App.Testing || a.At <= DateTime.Now.AddSeconds(2)) return; Func<string, string> e = s => System.Security.SecurityElement.Escape(s ?? ""); var x = new Windows.Data.Xml.Dom.XmlDocument();
        x.LoadXml("<toast" + (a.Ring ? " scenario=\"alarm\"" : "") + "><visual><binding template=\"ToastGeneric\"><text>" + e(a.Title) + "</text><text>" + e(a.Text) + "</text></binding></visual>" + (a.Ring ? "<actions><action activationType=\"system\" arguments=\"dismiss\" content=\"Stop\"/></actions><audio src=\"ms-winsoundevent:Notification.Looping.Alarm2\" loop=\"true\"/>" : "") + "</toast>");
        Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier("MacamMac." + app).AddToSchedule(new Windows.UI.Notifications.ScheduledToastNotification(x, new DateTimeOffset(a.At)));
    }
    static bool told;
}

static class K
{
    public static readonly CultureInfo Loc = CultureInfo.CurrentCulture, En = CultureInfo.GetCultureInfo("en-US");
    public static TextBox Field(string text, string name, double width = double.NaN, bool tall = false)
    {
        var t = new TextBox { Text = text ?? "", Template = (ControlTemplate)U.Res["FieldT"], FontSize = 13, Width = width, MinHeight = 28 }; if (tall) { t.AcceptsReturn = true; t.TextWrapping = TextWrapping.Wrap; t.Height = 70; }
        U.Dyn(t, Control.ForegroundProperty, "Text"); U.Dyn(t, TextBoxBase.CaretBrushProperty, "Text"); AutomationProperties.SetName(t, name); return t;
    }
    // The gray words in a field that is still empty.
    public static Grid Hint(TextBox t, string words) { var h = U.T(words, t.FontSize, false, "Text2"); h.IsHitTestVisible = false; h.VerticalAlignment = t.AcceptsReturn ? VerticalAlignment.Top : VerticalAlignment.Center; h.Margin = new Thickness(9, t.AcceptsReturn ? 6 : 0, 8, 0); h.Visibility = t.Text == "" ? Visibility.Visible : Visibility.Hidden; t.TextChanged += (s, e) => h.Visibility = t.Text == "" ? Visibility.Visible : Visibility.Hidden; var g = new Grid(); g.Children.Add(t); g.Children.Add(h); return g; }
    public static TextBox Plain(string text, string name, double size = 13, bool bold = false)
    {
        var t = new TextBox { Text = text ?? "", Template = (ControlTemplate)U.Res["PlainT"], FontSize = size, Background = Brushes.Transparent, BorderThickness = new Thickness(0) }; if (bold) t.FontWeight = FontWeights.SemiBold;
        U.Dyn(t, Control.ForegroundProperty, "Text"); U.Dyn(t, TextBoxBase.CaretBrushProperty, "Text"); AutomationProperties.SetName(t, name); return t;
    }
    public static Button Bare(FrameworkElement c, string name, Action a) { var b = new Button { Style = (Style)U.Res["Bare"], Content = c }; AutomationProperties.SetName(b, name); b.Click += (s, e) => a(); return b; }
    public static MenuItem Item(string text, Action a, string key = null, bool check = false, bool on = true) { var m = new MenuItem { Header = text, InputGestureText = key ?? "", IsChecked = check, IsEnabled = on }; m.Click += (s, e) => a(); return m; }
    public static ContextMenu Menu(params object[] items) { var m = new ContextMenu(); foreach (var i in items) if (i != null) m.Items.Add(i); return m; }
    public static void Drop(FrameworkElement at, ContextMenu m) { m.PlacementTarget = at; m.Placement = PlacementMode.Bottom; m.IsOpen = true; }
    // Tabs that belong together, one lit.
    public static FrameworkElement Tabs(string[] names, int sel, Action<int> go)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < names.Length; i++)
        {
            int j = i; var t = U.T(names[i], 12.5, i == sel); var b = new Border { CornerRadius = new CornerRadius(13), Padding = new Thickness(14, 4, 14, 5), Child = t }; if (i == sel) U.Dyn(b, Border.BackgroundProperty, "Track");
            else b.Background = Brushes.Transparent; var x = Bare(b, names[i], () => go(j)); AutomationProperties.SetItemStatus(x, i == sel ? "selected" : ""); p.Children.Add(x);
        }
        return new Glass { CornerRadius = new CornerRadius(16), Padding = new Thickness(2), Child = p, VerticalAlignment = VerticalAlignment.Center };
    }
    public static StackPanel Form(params UIElement[] rows) { var p = new StackPanel(); foreach (var r in rows) p.Children.Add(r); return p; }
    public static DispatcherTimer Every(double ms, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => a(); t.Start(); return t; }
    public static string Day(DateTime d)
    {
        int n = (d.Date - DateTime.Today).Days; return n == 0 ? "Today" : n == 1 ? "Tomorrow" : n == -1 ? "Yesterday" : d.ToString(d.Year == DateTime.Today.Year ? "ddd, d MMM" : "d MMM yyyy", En);
    }
    public static string Time(DateTime d) { return d.ToString(Loc.DateTimeFormat.ShortTimePattern, Loc); }
    // The next time after `d` for something that repeats.
    public static readonly string[] Repeats = { "Never", "Every Day", "Every Weekday", "Every Week", "Every Month", "Every Year" };
    public static DateTime Next(DateTime first, int repeat, int n)
    {
        if (repeat == 1) return first.AddDays(n); if (repeat == 3) return first.AddDays(7 * n); if (repeat == 4) return first.AddMonths(n); if (repeat == 5) return first.AddYears(n);
        var d = first; for (int i = 0; i < n; i++) do d = d.AddDays(1); while (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday); return d;
    }
    public static void Must(bool ok, string what) { if (!ok) App.Log(new Exception("check failed: " + what)); }
}

// A small month to choose a day from.
class Mini : StackPanel
{
    public DateTime Month, Sel; readonly Action<DateTime> pick; readonly Func<DateTime, bool> dot; readonly bool move; readonly double cell;
    public Mini(DateTime sel, Action<DateTime> p, Func<DateTime, bool> marked = null, bool canMove = true, double size = 27) { Sel = sel.Date; Month = new DateTime(sel.Year, sel.Month, 1); pick = p; dot = marked; move = canMove; cell = size; Build(); }
    public static DateTime First(DateTime month) { int d = ((int)month.DayOfWeek - (int)K.Loc.DateTimeFormat.FirstDayOfWeek + 7) % 7; return month.AddDays(-d); }
    public void Build()
    {
        Children.Clear(); var top = new DockPanel { Margin = new Thickness(4, 0, 0, 5), Width = cell * 7 - 4 };
        if (move) foreach (var x in new[] { 1, -1 }) { int n = x; var i = U.Icon(n > 0 ? 0xE76C : 0xE76B, 10); var b = K.Bare(new Border { Width = 22, Height = 20, Background = Brushes.Transparent, Child = i }, n > 0 ? "Next month" : "Previous month", () => { Month = Month.AddMonths(n); Build(); }); i.HorizontalAlignment = HorizontalAlignment.Center; DockPanel.SetDock(b, n > 0 ? Side.Right : Side.Left); top.Children.Add(b); }
        var tt = U.T(Month.ToString(move ? "MMMM yyyy" : "MMMM", K.En), 13, true); if (move) { tt.HorizontalAlignment = HorizontalAlignment.Center; tt.SetResourceReference(TextBlock.ForegroundProperty, "Text2"); } top.Children.Add(tt); Children.Add(top);
        var g = new UniformGrid { Columns = 7, Width = cell * 7, HorizontalAlignment = HorizontalAlignment.Left }; var d = First(Month);
        for (int i = 0; i < 7; i++) { var t = U.T(d.AddDays(i).ToString("ddd", K.En).Substring(0, 1), 10, true, "Text2"); t.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(t); }
        for (int i = 0; i < 42; i++)
        {
            var x = d.AddDays(i); bool now = x == DateTime.Today, sel = x == Sel && move; var t = U.T(x.Day.ToString(), 11.5, now || sel || x.Month == Month.Month && x.DayOfWeek != DayOfWeek.Saturday && x.DayOfWeek != DayOfWeek.Sunday, x.Month == Month.Month ? "Text" : "Text2"); if (x.Month != Month.Month) t.Opacity = .5; t.HorizontalAlignment = HorizontalAlignment.Center;
            var c = new Grid { Width = cell - 2, Height = cell - 3, Background = Brushes.Transparent }; if (now || sel) { { var dt = new Ellipse { Width = cell - 5, Height = cell - 5 }; if (now) dt.Fill = U.B(0xFF3B30); else U.Dyn(dt, Shape.FillProperty, "Track"); c.Children.Add(dt); } if (now) t.Foreground = Brushes.White; }
            c.Children.Add(t); if (dot != null && dot(x) && x.Month == Month.Month) c.Children.Add(U.Dyn(new Ellipse { Width = 3, Height = 3, VerticalAlignment = VerticalAlignment.Bottom }, Shape.FillProperty, now ? "Text" : "Accent"));
            g.Children.Add(K.Bare(c, x.ToString("D", K.En), () => { Sel = x; if (move) { Month = new DateTime(x.Year, x.Month, 1); Build(); } pick(x); }));
        }
        Children.Add(g);
    }
}

// A long list whose rows are made only when they come on screen. Items are plain data; Make fills a row.
class Rows : ListBox
{
    readonly Action<ListBoxItem, object> make;
    public Rows(Action<ListBoxItem, object> m) { make = m; Style = (Style)U.Res["Long"]; Padding = new Thickness(10, 0, 10, 0); }
    protected override void PrepareContainerForItemOverride(DependencyObject c, object item) { base.PrepareContainerForItemOverride(c, item); var i = (ListBoxItem)c; i.Tag = item; make(i, item); }
}

// A day and a time to change.
class When : StackPanel
{
    public DateTime Value; readonly Button day; readonly ComboBox h, m; public Action Changed; readonly List<int> mins; bool quiet;
    public When(DateTime v, string name, bool time = true)
    {
        Value = v; Orientation = Orientation.Horizontal; var pop = new Popup { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Bottom };
        day = U.Btn("", () => { var box = U.Dyn(new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(12), Margin = new Thickness(0, 4, 0, 0), Child = new Mini(Value, d => { pop.IsOpen = false; Value = d.Date + Value.TimeOfDay; Show(); if (Changed != null) Changed(); }) }, Border.BackgroundProperty, "Menu"); U.Dyn(box, Border.BorderBrushProperty, "Edge"); pop.Child = box; pop.PlacementTarget = day; pop.IsOpen = true; });
        AutomationProperties.SetName(day, name + " date"); Children.Add(day); Children.Add(pop);
        mins = Enumerable.Range(0, 60).ToList(); Action set = () => { if (quiet) return; Value = Value.Date.AddHours(h.SelectedIndex).AddMinutes(mins[m.SelectedIndex]); if (Changed != null) Changed(); };
        h = U.Pop(Enumerable.Range(0, 24).Select(x => x.ToString("00")), v.Hour, x => set()); m = U.Pop(mins.Select(x => x.ToString("00")), v.Minute, x => set());
        h.Margin = new Thickness(6, 0, 0, 0); AutomationProperties.SetName(h, name + " hour"); AutomationProperties.SetName(m, name + " minute"); if (time) { Children.Add(h); Children.Add(m); } Show();
    }
    public void Set(DateTime v) { quiet = true; Value = v; h.SelectedIndex = v.Hour; m.SelectedIndex = v.Minute; quiet = false; Show(); }
    public void Timed(bool on) { h.Visibility = m.Visibility = on ? Visibility.Visible : Visibility.Collapsed; }
    void Show() { day.Content = Value.ToString("ddd, d MMM yyyy", K.En); }
}
