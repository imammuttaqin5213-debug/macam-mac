// Reminders: Today, Scheduled, All, Flagged, Completed and lists of one's own.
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

[assembly: System.Reflection.AssemblyTitle("Reminders")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Reminders", x => { var w = new RemWin(); App.Win = w; return w; }, dir => ((RemWin)App.Win).Check(dir)); }
}

class Rem { public string Id = Store.Id(), List, Title = "", Notes = ""; public DateTime? Due, Done; public bool Timed, Flag; public int Repeat, Pri; }
class RList { public string Id = Store.Id(), Name; public uint Color; }

class RemWin : MacWin
{
    static readonly uint[] Colors = { 0x0A84FF, 0xFF453A, 0xFF9F0A, 0xFFD60A, 0x32D74B, 0xBF5AF2, 0x64D2FF, 0xAC8E68 };
    static readonly string[] Smart = { "Today", "Scheduled", "All", "Flagged", "Completed" };
    readonly List<Rem> all = new List<Rem>(); readonly List<RList> lists = new List<RList>();
    readonly StackPanel smart = new StackPanel(), rows = new StackPanel { Margin = new Thickness(22, 0, 22, 20) }; readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly TextBlock head = U.T("", 26, true), count = U.T("", 26, true);
    readonly TextBox find = new TextBox(); string view = "Today"; bool quiet, showDone; DateTime day = DateTime.Today;

    public RemWin() : base("Reminders", "reminders.png", 860, 620, 250)
    {
        App.Win = this; Load(); var fb = SearchBox(find); fb.Margin = new Thickness(10, 0, 10, 10); DockPanel.SetDock(fb, Side.Top); LeftSide.Children.Add(fb); find.TextChanged += (s, e) => Rows(); smart.Margin = new Thickness(8, 0, 8, 8); DockPanel.SetDock(smart, Side.Top); LeftSide.Children.Add(smart);
        var add = K.Bare(U.T("+  Add List", 13, false, "Text2"), "Add list", () => EditList(null)); add.Margin = new Thickness(18, 6, 10, 14); DockPanel.SetDock(add, Side.Bottom); LeftSide.Children.Add(add); LeftSide.Children.Add(side); side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (!quiet && i != null && i.Tag != null) Go((string)i.Tag); };
        var top = new DockPanel { Margin = new Thickness(24, 12, 12, 10) }; var plus = Tool(0xE710, "New reminder (Ctrl+N)", New, 15); Button more = null; more = Tool(0xE712, "More", () => K.Drop(more, K.Menu(K.Item("Show Completed", () => { showDone = !showDone; Rows(); }, null, showDone), K.Item("Delete Completed...", () => { var d = Shown(true).Where(r => r.Done != null).ToList(); if (d.Count > 0) Ask("Delete " + d.Count + " completed reminders?", "You can't undo this.", "Delete", () => { all.RemoveAll(d.Contains); Changed(); }); })))); DockPanel.SetDock(more, Side.Right); DockPanel.SetDock(plus, Side.Right); top.Children.Add(more); top.Children.Add(plus); DockPanel.SetDock(count, Side.Right); count.Margin = new Thickness(0, 0, 10, 0); top.Children.Add(count); top.Children.Add(head); DockPanel.SetDock(top, Side.Top); RightSide.Children.Add(top);
        var sv = new ScrollViewer { Style = (Style)U.Res["Over"], Content = rows }; RightSide.Children.Add(sv); sv.Background = Brushes.Transparent; sv.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == sv || e.OriginalSource is ScrollViewer) New(); };
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; if (e.Key == Key.N) { New(); e.Handled = true; } else if (e.Key == Key.F) { find.Focus(); e.Handled = true; } };
        Activated += (s, e) => { if (day != DateTime.Today) { day = DateTime.Today; Draw(); } }; Closing += (s, e) => { Keyboard.ClearFocus(); all.RemoveAll(r => r.Title.Trim() == ""); Write(); }; Draw(); Plan();
    }

    void Load()
    {
        foreach (var r in Store.Read("reminders.txt"))
            if (r[0] == "list") lists.Add(new RList { Id = Store.At(r, 1), Name = Store.At(r, 2), Color = Convert.ToUInt32(Store.At(r, 3), 16) });
            else if (r[0] == "item") { int p, q; int.TryParse(Store.At(r, 9), out p); int.TryParse(Store.At(r, 10), out q); all.Add(new Rem { Id = Store.At(r, 1), List = Store.At(r, 2), Title = Store.At(r, 3), Notes = Store.At(r, 4), Due = Store.D(Store.At(r, 5)), Timed = Store.At(r, 6) == "1", Done = Store.D(Store.At(r, 7)), Flag = Store.At(r, 8) == "1", Repeat = Math.Max(0, Math.Min(5, p)), Pri = Math.Max(0, Math.Min(3, q)) }); }
        if (lists.Count == 0) lists.Add(new RList { Name = "Reminders", Color = Colors[0] }); foreach (var x in all) if (!lists.Any(l => l.Id == x.List)) x.List = lists[0].Id;
    }
    void Write() { Store.Write("reminders.txt", lists.Select(l => new[] { "list", l.Id, l.Name, l.Color.ToString("X6") }).Concat(all.Where(r => r.Title.Trim() != "").Select(r => new[] { "item", r.Id, r.List, r.Title, r.Notes, Store.D(r.Due), r.Timed ? "1" : "", Store.D(r.Done), r.Flag ? "1" : "", r.Repeat.ToString(), r.Pri.ToString() }))); }
    // Without a time the alert comes at 9 in the morning, as on a Mac. Repeating ones are planned 30 times ahead.
    static IEnumerable<DateTime> Times(Rem r) { var d = r.Timed ? r.Due.Value : r.Due.Value.Date.AddHours(9); return r.Repeat == 0 ? new[] { d } : Enumerable.Range(0, 30).Select(i => K.Next(d, r.Repeat, i)); }
    void Plan() { Alerts.Plan("Reminders", all.Where(r => r.Done == null && r.Due != null && r.Title != "").SelectMany(r => Times(r).Select(t => new Alerts.One { Title = r.Title, Text = r.Notes == "" ? Of(r).Name : r.Notes, At = t }))); }
    void Changed() { Write(); Plan(); Draw(); }
    RList Of(Rem r) { return lists.FirstOrDefault(l => l.Id == r.List) ?? lists[0]; }
    static bool Late(Rem r) { return r.Due != null && r.Done == null && (r.Timed ? r.Due < DateTime.Now : r.Due.Value.Date < DateTime.Today); }
    bool Match(Rem r, string v) { return v == "Today" ? r.Due != null && r.Due.Value.Date <= DateTime.Today : v == "Scheduled" ? r.Due != null : v == "Flagged" ? r.Flag : v == "Completed" ? r.Done != null : v == "All" || r.List == v; }
    IEnumerable<Rem> Shown(bool done) { var q = find.Text.Trim(); return all.Where(r => q != "" ? (r.Title + "\n" + r.Notes).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 : Match(r, view) && (done || view == "Completed" || r.Done == null)); }
    int Count(string v) { return all.Count(r => Match(r, v) && (v == "Completed" || r.Done == null)); }

    public override void Go(string v) { view = v; find.Text = ""; Draw(); }
    void Draw()
    {
        smart.Children.Clear(); var g = new UniformGrid { Columns = 2 }; smart.Children.Add(g); int[] gl = { 0xE787, 0xE163, 0xE7B8, 0xE7C1, 0xE73E }; uint[] co = { 0x0A84FF, 0xFF453A, 0x5B626A, 0xFF9F0A, 0x7D8590 };
        for (int i = 0; i < 5; i++)
        {
            var v = Smart[i]; var d = new DockPanel { Margin = new Thickness(9, 8, 10, 7) }; var n = U.T(i == 4 ? "" : Count(v).ToString(), 20, true); DockPanel.SetDock(n, Side.Right); n.VerticalAlignment = VerticalAlignment.Top; var t = U.T(v, 12.5, true, "Text2"); DockPanel.SetDock(t, Side.Bottom); t.Margin = new Thickness(0, 6, 0, 0); d.Children.Add(t); d.Children.Add(n);
            var ic = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = U.B(co[i]), HorizontalAlignment = HorizontalAlignment.Left, Child = new TextBlock { Text = ((char)gl[i]).ToString(), FontFamily = U.Icons, FontSize = 13, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }; d.Children.Add(ic); var b = new Border { CornerRadius = new CornerRadius(10), Margin = new Thickness(3), Child = d };
            if (v == view && find.Text == "") { b.Background = U.B(co[i]); n.Foreground = t.Foreground = Brushes.White; ic.Background = U.B(0xFFFFFF, 60); } else U.Dyn(b, Border.BackgroundProperty, "Ctl"); g.Children.Add(K.Bare(b, v + " " + n.Text, () => Go(v)));
        }
        quiet = true; side.Items.Clear(); side.Items.Add(new ListBoxItem { Content = U.T("My Lists", 11, true, "Text2"), IsEnabled = false, Height = 24 });
        foreach (var l in lists)
        {
            var x = l; var d = new DockPanel { Width = 212 }; var n = new TextBlock { Text = Count(l.Id).ToString(), Opacity = .6, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(n, Side.Right); d.Children.Add(n); d.Children.Add(new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = U.B(l.Color), Margin = new Thickness(0, 0, 9, 0), Child = new TextBlock { Text = "\uE8FD", FontFamily = U.Icons, FontSize = 11, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }); d.Children.Add(new TextBlock { Text = l.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var i = new ListBoxItem { Content = d, Tag = l.Id, Height = 32, ContextMenu = K.Menu(K.Item("Show List Info...", () => EditList(x)), K.Item("Delete List...", () => DropList(x), null, false, lists.Count > 1)) }; side.Items.Add(i); if (view == l.Id) side.SelectedItem = i;
        }
        quiet = false; Rows();
    }
    void Rows()
    {
        var l = lists.FirstOrDefault(x => x.Id == view); bool q = find.Text.Trim() != ""; head.Text = q ? "Results" : l == null ? view : l.Name; int si = Array.IndexOf(Smart, view); head.Foreground = count.Foreground = q ? U.B(0x8E8E93) : U.B(l != null ? l.Color : new[] { 0x0A84FFu, 0xFF453Au, 0x9AA0A6u, 0xFF9F0Au, 0x9AA0A6u }[si]);
        var some = Shown(showDone).ToList(); count.Text = q ? some.Count.ToString() : Count(view).ToString(); rows.Children.Clear();
        some = view == "Completed" && !q ? some.OrderByDescending(r => r.Done).ToList() : some.OrderBy(r => r.Done != null).ThenBy(r => view == "Scheduled" || view == "Today" ? r.Due ?? DateTime.MaxValue : DateTime.MinValue).ToList(); string g = null; bool byDay = view == "Scheduled" && !q, byList = (view == "All" || view == "Flagged") && !q; if (byList) some = some.OrderBy(r => lists.IndexOf(Of(r))).ToList();
        foreach (var r in some)
        {
            var h = byDay ? Late(r) && r.Due.Value.Date < DateTime.Today ? "Overdue" : K.Day(r.Due.Value) : byList ? Of(r).Name : null; if (h != g) { var t = U.T(h, byList ? 18 : 14, true); if (byList) t.Foreground = U.B(Of(r).Color); t.Margin = new Thickness(2, 12, 0, 4); rows.Children.Add(t); g = h; }
            rows.Children.Add(Row(r));
        }
        if (some.Count == 0) { var t = U.T(view == "Completed" ? "No Completed Reminders" : "No Reminders", 17, false, "Text2"); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 130, 0, 0); rows.Children.Add(t); }
    }
    FrameworkElement Row(Rem r)
    {
        var c = Of(r).Color; var d = new DockPanel { MinHeight = 34, Background = Brushes.Transparent, Tag = r }; var ring = new Grid { Width = 18, Height = 18, Background = Brushes.Transparent }; ring.Children.Add(U.Dyn(new Ellipse { StrokeThickness = 1.4 }, Shape.StrokeProperty, "Text2")); var dot = new Ellipse { Margin = new Thickness(3.5), Fill = U.B(c), Visibility = r.Done != null ? Visibility.Visible : Visibility.Hidden }; ring.Children.Add(dot); if (r.Done != null) ((Ellipse)ring.Children[0]).Stroke = U.B(c);
        var tick = K.Bare(ring, "Mark as " + (r.Done == null ? "completed" : "not completed"), () => { dot.Visibility = r.Done == null ? Visibility.Visible : Visibility.Hidden; ring.IsEnabled = false; var t = K.Every(r.Done == null && !App.Testing ? 450 : 1, () => { }); t.Tick += (s, e) => { t.Stop(); Complete(r); }; }); tick.Margin = new Thickness(0, 7, 11, 0); tick.VerticalAlignment = VerticalAlignment.Top; d.Children.Add(tick);
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(right, Side.Right); if (r.Flag) { var f = U.Icon(0xE7C1, 13); ((TextBlock)f).Foreground = U.B(0xFF9F0A); f.Margin = new Thickness(6, 0, 4, 0); right.Children.Add(f); } var info = Tool(0xE946, "Details", () => Edit(r), 14); info.Opacity = 0; right.Children.Add(info); d.Children.Add(right); d.MouseEnter += (s, e) => info.Opacity = 1; d.MouseLeave += (s, e) => info.Opacity = info.IsKeyboardFocused ? 1 : 0; info.GotKeyboardFocus += (s, e) => info.Opacity = 1; info.LostKeyboardFocus += (s, e) => info.Opacity = 0;
        var mid = new StackPanel { Margin = new Thickness(0, 6, 0, 6) }; var line = new DockPanel(); if (r.Pri > 0) { var pr = U.T(new string('!', r.Pri), 13, true); pr.Foreground = U.B(c); pr.Margin = new Thickness(0, 0, 5, 0); line.Children.Add(pr); }
        var t2 = K.Plain(r.Title, "Reminder", 13.5); if (r.Done != null) t2.Opacity = .5; line.Children.Add(t2); mid.Children.Add(line); t2.TextChanged += (s, e) => r.Title = t2.Text; bool gone = false;
        t2.LostKeyboardFocus += (s, e) => { if (gone || !all.Contains(r)) return; if (r.Title.Trim() == "") { all.Remove(r); gone = true; Dispatcher.BeginInvoke((Action)Changed); } else { Write(); Plan(); } }; t2.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; if (r.Title.Trim() == "") Keyboard.ClearFocus(); else { Write(); New(); } } else if (e.Key == Key.Back && t2.Text == "") { e.Handled = true; gone = true; all.Remove(r); Changed(); } };
        var sub = new List<string>(); if (r.Due != null) sub.Add(K.Day(r.Due.Value) + (r.Timed ? ", " + K.Time(r.Due.Value) : "")); if (r.Repeat > 0) sub.Add("\u21BB " + K.Repeats[r.Repeat]); if (r.Notes != "") { var n = U.T(r.Notes, 12, false, "Text2", true); n.Margin = new Thickness(2, 1, 0, 0); mid.Children.Add(n); } if (sub.Count > 0) { var n = U.T(string.Join("   ", sub), 12, false, "Text2"); if (Late(r)) n.Foreground = U.B(0xFF453A); n.Margin = new Thickness(2, 1, 0, 0); mid.Children.Add(n); } d.Children.Add(mid);
        var m = K.Menu(K.Item(r.Done == null ? "Mark as Completed" : "Mark as Not Completed", () => Complete(r)), K.Item(r.Flag ? "Remove Flag" : "Flag", () => { r.Flag = !r.Flag; Changed(); }), new Separator(), K.Item("Due Today", () => Due(r, 0)), K.Item("Due Tomorrow", () => Due(r, 1)), K.Item("Due Next Week", () => Due(r, 7)), K.Item("No Due Date", () => { r.Due = null; r.Repeat = 0; r.Timed = false; Changed(); }), new Separator()); foreach (var l in lists.Where(l => l.Id != r.List)) { var x = l; m.Items.Add(K.Item("Move to " + x.Name, () => { r.List = x.Id; Changed(); })); } m.Items.Add(K.Item("Show Info...", () => Edit(r))); m.Items.Add(K.Item("Delete", () => { all.Remove(r); Changed(); })); d.ContextMenu = m; t2.ContextMenu = null; t2.ContextMenuOpening += (s, e) => { e.Handled = true; m.PlacementTarget = t2; m.IsOpen = true; };
        var box = new StackPanel(); box.Children.Add(d); box.Children.Add(U.Dyn(new Border { Height = 1, Margin = new Thickness(29, 0, 0, 0) }, Border.BackgroundProperty, "Line")); return box;
    }

    void Due(Rem r, int n) { r.Due = DateTime.Today.AddDays(n) + (r.Timed ? r.Due.Value.TimeOfDay : TimeSpan.Zero); Changed(); }
    void Complete(Rem r)
    {
        if (r.Done != null) r.Done = null;
        else if (r.Repeat > 0 && r.Due != null) // The next one takes its place.
        {
            all.Add(new Rem { List = r.List, Title = r.Title, Notes = r.Notes, Due = r.Due, Timed = r.Timed, Done = DateTime.Now, Pri = r.Pri }); var first = r.Due.Value; int i = 1; while (K.Next(first, r.Repeat, i).Date < DateTime.Today) i++; r.Due = K.Next(first, r.Repeat, i);
        }
        else r.Done = DateTime.Now; Changed();
    }
    void New()
    {
        find.Text = ""; if (view == "Completed") view = "All"; var r = new Rem { List = lists.Any(l => l.Id == view) ? view : lists[0].Id, Flag = view == "Flagged", Due = view == "Today" || view == "Scheduled" ? DateTime.Today : (DateTime?)null }; all.Add(r); Draw();
        foreach (StackPanel b in rows.Children.OfType<StackPanel>()) { var d = b.Children[0] as DockPanel; if (d != null && d.Tag == r) { b.BringIntoView(); var t = ((DockPanel)((StackPanel)d.Children[2]).Children[0]).Children.OfType<TextBox>().First(); Dispatcher.BeginInvoke((Action)(() => t.Focus()), System.Windows.Threading.DispatcherPriority.Input); } }
    }
    void Edit(Rem r)
    {
        var t = K.Field(r.Title, "Title"); var n = K.Field(r.Notes, "Notes", double.NaN, true); n.Margin = new Thickness(0, 8, 0, 10); bool on = r.Due != null, timed = r.Timed, flag = r.Flag; int rep = r.Repeat, pri = r.Pri; string list = r.List; var w = new When(r.Due == null ? DateTime.Today.AddHours(DateTime.Now.Hour + 1) : r.Timed ? r.Due.Value : r.Due.Value.Date.AddHours(9), "Due"); w.Timed(timed); w.IsEnabled = on;
        var time = U.Switch(timed, v => { timed = v; if (v && !on) { on = true; w.IsEnabled = true; } w.Timed(v); }); var wr = U.Row("When", w); var g = U.Group(U.Row("Date", U.Switch(on, v => { on = v; w.IsEnabled = v; })), U.Row("Time", time), wr, U.Popup("Repeat", K.Repeats, rep, i => rep = i)); var h = U.Group(U.Toggle("Flag", flag, v => flag = v), U.Popup("Priority", new[] { "None", "Low", "Medium", "High" }, pri, i => pri = i), U.Popup("List", lists.Select(l => l.Name), lists.FindIndex(l => l.Id == list), i => list = lists[i].Id)); h.Margin = new Thickness(0);
        Ask("Details", "", "OK", () => { if (t.Text.Trim() != "") r.Title = t.Text.Trim(); r.Notes = n.Text.Trim(); r.Due = on ? timed ? w.Value : w.Value.Date : (DateTime?)null; r.Timed = on && timed; r.Repeat = on ? rep : 0; r.Flag = flag; r.Pri = pri; r.List = list; Changed(); }, K.Form(t, n, g, h), "Cancel", null, 380);
    }
    void EditList(RList l)
    {
        var t = K.Field(l == null ? "" : l.Name, "List name"); uint c = l == null ? Colors[lists.Count % Colors.Length] : l.Color; var p = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Center }; Action draw = null; draw = () => { p.Children.Clear(); foreach (var x in Colors) { var k = x; var g = new Grid { Width = 30, Height = 30, Background = Brushes.Transparent }; g.Children.Add(new Ellipse { Width = 20, Height = 20, Fill = U.B(k) }); if (k == c) g.Children.Add(new Ellipse { Width = 27, Height = 27, Stroke = U.B(k), StrokeThickness = 2 }); p.Children.Add(K.Bare(g, "Color " + k.ToString("X6"), () => { c = k; draw(); })); } }; draw();
        Ask(l == null ? "New List" : "List Info", "Name and color", "OK", () => { var n = t.Text.Trim(); if (n == "") return; if (l == null) { l = new RList(); lists.Add(l); view = l.Id; } l.Name = n; l.Color = c; Changed(); }, K.Form(t, p), "Cancel", null, 320);
    }
    void DropList(RList l) { int n = all.Count(r => r.List == l.Id); Ask("Delete \"" + l.Name + "\"?", n == 0 ? "The list is empty." : "This also deletes its " + n + " reminders. You can't undo this.", "Delete", () => { all.RemoveAll(r => r.List == l.Id); lists.Remove(l); view = "Today"; Changed(); }); }

    public void Check(string dir)
    {
        var s = new RList { Name = "Sekolah", Color = Colors[2] }; lists.Add(s); var a = new Rem { List = lists[0].Id, Title = "Bayar listrik", Due = DateTime.Today, Flag = true, Pri = 2, Notes = "Lewat aplikasi" }; all.Add(a); all.Add(new Rem { List = s.Id, Title = "Rapat wali murid", Due = DateTime.Today.AddDays(1).AddHours(9), Timed = true }); var w = new Rem { List = s.Id, Title = "Isi absensi", Due = DateTime.Today.AddDays(-1), Repeat = 1 }; all.Add(w); all.Add(new Rem { List = lists[0].Id, Title = "Beli tinta printer" }); Changed();
        K.Must(Count("Today") == 2 && Count("Scheduled") == 3 && Count("All") == 4 && Count("Flagged") == 1, "counts"); App.Shot(dir + "/rem-today.png"); Complete(w); K.Must(w.Done == null && w.Due == DateTime.Today && Count("Completed") == 1, "repeating"); Complete(a); K.Must(a.Done != null && Count("Today") == 1, "complete"); Complete(a); Go("Scheduled"); App.Shot(dir + "/rem-sched.png"); Go("All"); App.Shot(dir + "/rem-all.png"); Edit(a); App.Shot(dir + "/rem-edit.png"); Dismiss();
        K.Must(K.Next(new DateTime(2026, 12, 18), 2, 1) == new DateTime(2026, 12, 21) && K.Next(new DateTime(2026, 1, 31), 4, 1) == new DateTime(2026, 2, 28), "next"); var r = Store.Read("reminders.txt"); K.Must(r.Count(x => x[0] == "item") == 5 && r.Any(x => Store.At(x, 4) == "Lewat aplikasi"), "file"); find.Text = "tinta"; K.Must(Shown(false).Count() == 1, "search"); find.Text = ""; Theme(true); Go(s.Id); App.Shot(dir + "/rem-light.png"); all.Clear(); Directory.Delete(Store.Dir, true); Directory.CreateDirectory(Store.Dir);
    }
}
