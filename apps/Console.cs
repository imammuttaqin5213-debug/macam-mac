// Console: the latest messages Windows and apps wrote to the event logs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

[assembly: System.Reflection.AssemblyTitle("Console")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { U.SideMark = 3; return App.Run(a, "Console", x => { var w = new ConsoleWin(); App.Win = w; return w; }, dir => ((ConsoleWin)App.Win).Check(dir)); }
}

class Msg { public DateTime At; public string Kind, Source, Text, Log; public long Id; }
class Want { public int Field, How; public string Text; }   // One part of a search: where to look, how to compare, and for what.

class ConsoleWin : MacWin
{
    static readonly string[] Logs = { "Application", "System", "Windows PowerShell" }, Fields = { "Any", "Process", "Message", "Message Type", "Message ID", "Subsystem" }, Hows = { "Contains", "Does Not Contain", "Equals", "Does Not Equal" }; const int Max = 1500;
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly Table table = new Table(true, "dot", "Type:70", "Time:170", "Process:190", "Message:*"); readonly TextBox find = new TextBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, MinWidth = 90, VerticalContentAlignment = VerticalAlignment.Center }, detail = K.Plain("", "Message", 12.5); readonly StackPanel chips = new StackPanel { Orientation = Orientation.Horizontal }, favs = new StackPanel { Orientation = Orientation.Horizontal }; readonly Grid lead = new Grid { Margin = new Thickness(14, 9, 14, 4), Height = 52 }; readonly TextBlock dName = U.T("", 13.5, true), dSub = U.T("", 12), dAt = U.T("", 12), title = U.T("", 14, true), count = U.T("", 11, false, "Text2");
    readonly Dictionary<string, List<Msg>> got = new Dictionary<string, List<Msg>>(); readonly List<Want> wants = new List<Want>(); readonly List<string[]> saved = new List<string[]>(); string view = "Application"; int level; bool live, acts; EventLog watch; DateTime cleared; readonly System.Windows.Threading.DispatcherTimer soon; Button play;

    public ConsoleWin() : base("Console", "console.png", 1080, 700, 212)
    {
        App.Win = this; MinWidth = 960; MinHeight = 460; soon = X.Later(() => { got.Remove(Log_); Fill(); }, 700); var tg = Caps(Tool(SideSign, "Show or hide the sidebar", () => ToggleSide(lead))); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg); LeftSide.Children.Add(side);
        side.Items.Add(SideHead("Devices")); side.Items.Add(SideRow(0xE7F8, "This Computer", "Application")); side.Items.Add(SideHead("Reports")); foreach (var x in new[] { "Crash Reports=Crash=59322", "Spin Reports=Spin=59541", "System Log=System=59557", "Script Log=Windows PowerShell=59715" }) { var q = x.Split('='); side.Items.Add(SideRow(int.Parse(q[2]), q[0], q[1])); } side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (i != null && i.Tag != null) { view = (string)i.Tag; title.Text = AutomationProperties.GetName(i); if (title.Text == "") title.Text = "This Computer"; cleared = DateTime.MinValue; Watch(); Fill(); } };
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; Action<Button, string> put = (b, n) => bar.Children.Add(Named(Caps(b), n)); play = Tool(0xE768, "Start streaming", () => { live = !live; Watch(); }, 13); Button act = null; act = Tool("M3.4,1.9A1.5,1.5,0,1,0,3.4,4.9A1.5,1.5,0,1,0,3.4,1.9ZM12.6,11.1A1.5,1.5,0,1,0,12.6,14.1A1.5,1.5,0,1,0,12.6,11.1ZM4.9,3.4H8A2,2,0,0,1,9.6,6.4L7.4,9.6A2,2,0,0,0,9,12.6H11.1", "Activities: show the messages by process", () => { acts = !acts; act.Opacity = acts ? 1 : .6; Show_(); }); act.Opacity = .6;
        put(play, "Start"); put(Tool("M8,1.8A6.2,6.2,0,1,0,8,14.2A6.2,6.2,0,1,0,8,1.8ZM10,10L6,6M6,9.4V6H9.4", "Now: go to the newest message", () => { if (table.List.Items.Count > 0) { table.List.SelectedIndex = 0; table.List.ScrollIntoView(table.List.Items[0]); } }), "Now"); put(act, "Activities"); put(Tool("M8,1.8A6.2,6.2,0,1,0,8,14.2A6.2,6.2,0,1,0,8,1.8ZM5.8,5.8L10.2,10.2M10.2,5.8L5.8,10.2", "Clear the list", () => { cleared = DateTime.Now; Show_(); }), "Clear"); put(Tool(0xE72C, "Reload (Ctrl+R)", Again, 13), "Reload"); put(Tool("M8,1.8A6.2,6.2,0,1,0,8,14.2A6.2,6.2,0,1,0,8,1.8ZM8,7.2V11.2M8,4.9V5", "Show or hide the details", () => { det.Visibility = det.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; }), "Info"); put(Tool(ShareSign, "Copy the message", () => { if (detail.Text != "") U.Try(() => Clipboard.SetText(dAt.Text + "\t" + dName.Text + "\r\n" + detail.Text)); }), "Share");
        var mag = U.Icon(0xE721, 12, "Text2"); mag.Margin = new Thickness(10, 0, 6, 0); var fp = new DockPanel(); fp.Children.Add(mag); fp.Children.Add(chips); fp.Children.Add(find); U.Dyn(find, Control.ForegroundProperty, "Text"); AutomationProperties.SetName(find, "Search. Enter turns the text into a filter."); var fb = new Glass { Height = 32, CornerRadius = new CornerRadius(16), Child = fp, MinWidth = 190, MaxWidth = 430, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top }; bar.Children.Add(fb); title.HorizontalAlignment = HorizontalAlignment.Left; count.HorizontalAlignment = HorizontalAlignment.Left; var tp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; tp.Children.Add(title); tp.Children.Add(count); lead.Children.Add(tp); lead.Children.Add(bar);
        var second = new DockPanel { Height = 30, Margin = new Thickness(14, 0, 14, 2) }; var sv = U.Btn("Save", SaveSearch); DockPanel.SetDock(sv, System.Windows.Controls.Dock.Right); second.Children.Add(sv); second.Children.Add(favs); var rows = new StackPanel(); rows.Children.Add(lead); rows.Children.Add(second); DockPanel.SetDock(rows, System.Windows.Controls.Dock.Top); RightSide.Children.Insert(0, rows);
        find.TextChanged += (s, e) => Show_(); find.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter && find.Text.Trim() != "") { wants.Add(new Want { Text = find.Text.Trim() }); find.Text = ""; Chips(); Show_(); e.Handled = true; } else if (e.Key == Key.Back && find.Text == "" && wants.Count > 0) { wants.RemoveAt(wants.Count - 1); Chips(); Show_(); e.Handled = true; } };
        var g = new Grid(); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.Children.Add(table); var dp = new DockPanel { Margin = new Thickness(18, 12, 18, 12) }; var dh = new DockPanel(); DockPanel.SetDock(dAt, System.Windows.Controls.Dock.Right); dAt.VerticalAlignment = VerticalAlignment.Bottom; var dl = new StackPanel(); dl.Children.Add(dName); dSub.Margin = new Thickness(0, 4, 0, 0); dl.Children.Add(dSub); dh.Children.Add(dAt); dh.Children.Add(dl); DockPanel.SetDock(dh, System.Windows.Controls.Dock.Top); dp.Children.Add(dh); var ln = U.Dyn(new Border { Height = 1, Margin = new Thickness(0, 11, 0, 11) }, Border.BackgroundProperty, "Line"); DockPanel.SetDock(ln, System.Windows.Controls.Dock.Top); dp.Children.Add(ln); detail.IsReadOnly = true; detail.TextWrapping = TextWrapping.Wrap; detail.FontFamily = new FontFamily("Cascadia Mono, Consolas"); detail.VerticalAlignment = VerticalAlignment.Top; dp.Children.Add(new ScrollViewer { Style = (Style)U.Res["Over"], Content = detail }); det = U.Dyn(new Border { Height = 210, BorderThickness = new Thickness(0, 1, 0, 0), Child = dp }, Border.BorderBrushProperty, "Line"); Grid.SetRow(det, 1); g.Children.Add(det); RightSide.Children.Add(g);
        table.Pick = r => { var m = (Msg)r.Tag; dName.Text = m.Source; dSub.Text = "Subsystem: " + m.Log + "    Category: " + m.Kind + "    Event: " + m.Id; dAt.Text = m.At.ToString("yyyy-MM-dd HH:mm:ss"); detail.Text = m.Text; };
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { find.Focus(); e.Handled = true; } else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.R) { Again(); e.Handled = true; } }; Closed += (s, e) => { live = false; Watch(); }; if (!App.Testing) saved.AddRange(Store.Read("console.txt").Where(r => r.Length >= 2)); Favs(); side.SelectedIndex = 1;
    }
    readonly Border det;
    string Log_ { get { return view == "Crash" || view == "Spin" ? "Application" : view; } }
    void Again() { got.Remove(Log_); cleared = DateTime.MinValue; Fill(); }
    // While streaming, new messages show within a second.
    void Watch() { if (watch != null) { watch.EnableRaisingEvents = false; watch.Dispose(); watch = null; } var i = (TextBlock)play.Content; i.Text = ((char)(live ? 0xE769 : 0xE768)).ToString(); play.ToolTip = live ? "Pause streaming" : "Start streaming"; var cap = ((System.Windows.Controls.Panel)((FrameworkElement)((FrameworkElement)play.Parent).Parent).Parent).Children[1] as TextBlock; cap.Text = live ? "Pause" : "Start"; AutomationProperties.SetName(play, (string)play.ToolTip); if (!live) return; try { watch = new EventLog(Log_); watch.EntryWritten += (s, e) => Dispatcher.BeginInvoke((Action)(() => { if (!soon.IsEnabled) soon.Start(); })); watch.EnableRaisingEvents = true; } catch (Exception e) { live = false; App.Log(e); } }
    public static List<Msg> Read(string name)
    {
        var o = new List<Msg>(); using (var l = new EventLog(name))
        {
            int n = l.Entries.Count; for (int i = n - 1; i >= 0 && o.Count < Max; i--)
            {
                EventLogEntry e; try { e = l.Entries[i]; } catch (ArgumentException) { continue; }   // The log wrapped while reading.
                o.Add(new Msg { At = e.TimeGenerated, Kind = e.EntryType == EventLogEntryType.Error ? "Error" : e.EntryType == EventLogEntryType.Warning ? "Fault" : "Default", Source = e.Source, Text = (e.Message ?? "").Trim(), Log = name, Id = e.InstanceId & 0xFFFF });
            }
        }
        return o;
    }
    void Fill()
    {
        var l = Log_; if (got.ContainsKey(l)) { Show_(); return; } if (App.Testing) return;   // The check brings its own messages. count.Text = "Reading…"; U.Async(() => Read(l), r => { got[l] = r; if (Log_ == l) Show_(); }, e => { table.Show(new Row[0]); count.Text = "This log can't be read: " + e.Message; });
    }
    static bool Fits(Msg m, Want w)
    {
        var parts = w.Field == 1 ? new[] { m.Source } : w.Field == 2 ? new[] { m.Text } : w.Field == 3 ? new[] { m.Kind } : w.Field == 4 ? new[] { m.Id.ToString() } : w.Field == 5 ? new[] { m.Log } : new[] { m.Source, m.Text, m.Kind, m.Id.ToString() }; bool hit = parts.Any(p => w.How < 2 ? (p ?? "").IndexOf(w.Text, StringComparison.CurrentCultureIgnoreCase) >= 0 : string.Equals(p, w.Text, StringComparison.CurrentCultureIgnoreCase)); return w.How % 2 == 0 ? hit : !hit;
    }
    void Show_()
    {
        List<Msg> all; if (!got.TryGetValue(Log_, out all)) return; var q = find.Text.Trim(); var now = q == "" ? wants : wants.Concat(new[] { new Want { Text = q } }).ToList(); var ms = all.Where(m => m.At > cleared && (level == 0 || (level == 1 ? m.Kind != "Default" : m.Kind == "Error")) && (view != "Crash" || m.Source == "Application Error" || m.Source == "Windows Error Reporting" || m.Source == ".NET Runtime") && (view != "Spin" || m.Source == "Application Hang") && now.All(w => Fits(m, w))).ToList(); if (acts) ms = ms.GroupBy(m => m.Source + m.Id).Select(g => g.First()).ToList();
        table.Show(ms.Select(m => new Row { Tag = m, Dot = m.Kind == "Error" ? U.B(0xFF3B30) : m.Kind == "Fault" ? U.B(0xFFCC00) : Brushes.Transparent, C = new[] { m.Kind == "Default" ? "" : m.Kind, m.At.ToString("HH:mm:ss  dd MMM", K.En), m.Source, m.Text.Split('\n')[0].Trim() } }).ToList()); count.Text = ms.Count == 0 ? "No messages" : ms.Count + (ms.Count == 1 ? " message" : " messages"); if (ms.Count == 0) { dName.Text = dSub.Text = dAt.Text = detail.Text = ""; } else table.List.SelectedIndex = 0;
    }
    // The parts of the search as gray tokens; the first half opens the choices.
    void Chips()
    {
        chips.Children.Clear(); foreach (var w in wants) { var x = w; Button b = null; var t = U.T(Fields[w.Field].ToUpperInvariant() + "  \u2304", 10, true); t.Foreground = Brushes.White; var v = U.T((w.How % 2 == 1 ? "not " : "") + w.Text, 12); v.Foreground = Brushes.White; v.MaxWidth = 130; b = K.Bare(new Border { Background = U.B(0x8D9390), CornerRadius = new CornerRadius(4, 0, 0, 4), Padding = new Thickness(6, 2, 5, 3), Height = 21, Child = t }, "Where to look: " + Fields[w.Field], () => { var m = new ContextMenu(); for (int i = 0; i < Fields.Length; i++) { int k = i; m.Items.Add(K.Item(Fields[i], () => { x.Field = k; Chips(); Show_(); }, null, x.Field == k)); } m.Items.Add(new Separator()); for (int i = 0; i < Hows.Length; i++) { int k = i; m.Items.Add(K.Item(Hows[i], () => { x.How = k; Chips(); Show_(); }, null, x.How == k)); } m.Items.Add(new Separator()); m.Items.Add(K.Item("Remove", () => { wants.Remove(x); Chips(); Show_(); })); K.Drop(b, m); }); b.Margin = new Thickness(0, 0, 1, 0); chips.Children.Add(b); chips.Children.Add(new Border { Background = U.B(0x8D9390), CornerRadius = new CornerRadius(0, 4, 4, 0), Padding = new Thickness(6, 1, 7, 2), Height = 21, Margin = new Thickness(0, 0, 5, 0), Child = v }); }
    }
    void Favs()
    {
        favs.Children.Clear(); Action<string, bool, Action, ContextMenu> add = (n, on, a, m) => { var t = U.T(n, 12, on, "Text"); var b = K.Bare(U.Dyn(new Border { CornerRadius = new CornerRadius(11), Height = 22, Padding = new Thickness(10, 0, 10, 1), Child = t }, Border.BackgroundProperty, "Sel"), n, a); if (!on) ((Border)b.Content).Background = Brushes.Transparent; b.ContextMenu = m; favs.Children.Add(b); }; var names = new[] { "All Messages", "Errors and Faults", "Errors Only" }; for (int i = 0; i < 3; i++) { int k = i; add(names[i], level == i && wants.Count == 0, () => { level = k; wants.Clear(); find.Text = ""; Chips(); Favs(); Show_(); }, null); }
        foreach (var r in saved) { var x = r; add(r[0], false, () => { level = 0; wants.Clear(); for (int i = 1; i + 2 < x.Length; i += 3) wants.Add(new Want { Field = (int)X.Num(x[i]) % Fields.Length, How = (int)X.Num(x[i + 1]) % 4, Text = x[i + 2] }); find.Text = ""; Chips(); Show_(); }, K.Menu(K.Item("Remove", () => { saved.Remove(x); if (!App.Testing) Store.Write("console.txt", saved); Favs(); }))); }
    }
    void SaveSearch() { if (find.Text.Trim() != "") { wants.Add(new Want { Text = find.Text.Trim() }); find.Text = ""; Chips(); } if (wants.Count == 0) { Tell("Nothing to save", "Type a search first."); return; } var n = K.Field(wants[0].Text, "Name"); Ask("Save the search as", "", "Save", () => { saved.Add(new[] { n.Text.Trim() == "" ? wants[0].Text : n.Text.Trim() }.Concat(wants.SelectMany(w => new[] { w.Field.ToString(), w.How.ToString(), w.Text })).ToArray()); if (!App.Testing) Store.Write("console.txt", saved); Favs(); }, n); }

    public void Check(string dir)
    {
        var a = Read("Application"); K.Must(a.Count > 0 && a[0].At >= a[a.Count - 1].At, "newest first"); var fake = new[] { "Default|Search Service|The index is up to date.", "Error|Sample App|The sample stopped: file not found.", "Default|Installer|Beginning the installation of Sample.", "Fault|Sample Service|The service took 32 seconds to answer.", "Default|Search Service|Indexing started." }; var list = new List<Msg>(); for (int i = 0; i < 60; i++) { var f = fake[i % 5].Split('|'); list.Add(new Msg { At = new DateTime(2026, 12, 24, 15, 38, 55).AddSeconds(-i * 7), Kind = f[0], Source = f[1], Text = f[2], Id = 1000 + i % 5, Log = "Application" }); }
        got["Application"] = list; view = "Application"; title.Text = "This Computer"; Show_(); table.List.SelectedIndex = 1; App.Shot(dir + "/console.png"); wants.Add(new Want { Field = 1, Text = "sample" }); Chips(); Show_(); K.Must(table.List.Items.Count == 24, "filter: " + table.List.Items.Count); wants[0].How = 1; Show_(); K.Must(table.List.Items.Count == 36, "does not contain"); level = 2; Show_(); K.Must(table.List.Items.Count == 0, "errors"); level = 0; wants[0].How = 0; Show_(); App.Shot(dir + "/console-filter.png");
    }
}
