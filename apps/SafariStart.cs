// Safari's start page: favorites, what was viewed lately, the privacy report, its background, and the Edit panel that arranges all of it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Side = System.Windows.Controls.Dock;

// Known trackers that pages talk to. They are only counted, never stopped: that is what the web view's own protection does.
static class Track
{
    public static readonly string[] Known = "google-analytics.com googletagmanager.com doubleclick.net googlesyndication.com googleadservices.com connect.facebook.net facebook.com scorecardresearch.com quantserve.com criteo.com criteo.net taboola.com outbrain.com adnxs.com rubiconproject.com pubmatic.com amazon-adsystem.com hotjar.com clarity.ms bat.bing.com segment.io mixpanel.com amplitude.com branch.io analytics.tiktok.com ads-twitter.com snapchat.com chartbeat.com newrelic.com nr-data.net optimizely.com yandex.ru".Split(' ');
    static readonly string[] Paths = { "facebook.com|/tr" };   // Only this part of the site is a tracker.
    // Null when it is none, or belongs to the page itself.
    public static string Of(string url, string site)
    {
        Uri u; if (site == "" || !Uri.TryCreate(url, UriKind.Absolute, out u)) return null; var h = u.Host; string k; if (!kinds.TryGetValue(h, out k)) kinds[h] = k = Known.FirstOrDefault(x => h == x || h.EndsWith("." + x)); if (k == null || Base(site) == Base(k)) return null; foreach (var p in Paths) { var q = p.Split('|'); if (k == q[0] && !u.AbsolutePath.StartsWith(q[1])) return null; } return k;
    }
    static readonly Dictionary<string, string> kinds = new Dictionary<string, string>();   // Host, and the entry of Known it is or null.
    static string Base(string h) { var p = h.Split('.'); return p.Length < 2 ? h : p[p.Length - 2]; }
    public static List<string[]> All { get { return all ?? (all = Store.Read("safari-trackers.txt").Where(r => r.Length > 2 && (Store.D(r[0]) ?? DateTime.MinValue) > DateTime.Now.AddDays(-30)).ToList()); } } static List<string[]> all;
    static readonly HashSet<string> today = new HashSet<string>();
    public static bool Add(string tracker, string site) { var d = Store.D(DateTime.Today); if (!today.Add(d + tracker + "\t" + site) || All.Any(r => r[0] == d && r[1] == tracker && r[2] == site)) return false; All.Add(new[] { d, tracker, site }); return true; }
    public static void Save() { if (all != null) Store.Write("safari-trackers.txt", all); }
    public static List<string[]> Rows() { return all == null ? null : all.ToList(); }
    public static void Clear() { all = new List<string[]>(); today.Clear(); Save(); }
}

partial class SafariWin
{
    const double Pitch = 94; int startCols; Button edit_;
    static readonly string[][] Parts = { new[] { "fav", "Favorites" }, new[] { "recent", "Recently Viewed" }, new[] { "often", "Frequently Visited" }, new[] { "closed", "Recently Closed Tabs" }, new[] { "privacy", "Privacy Report" }, new[] { "read", "Reading List" }, new[] { "notify", "Notify Me" } };
    // Each part with whether it shows, in the order the person chose.
    static List<KeyValuePair<string, bool>> Order()
    {
        var l = (App.Testing ? orderTest : Reg.Str(Key_, "safariStart", "")).Split(',').Where(x => x != "").Select(x => new KeyValuePair<string, bool>(x.TrimStart('-'), x[0] != '-')).Where(x => Parts.Any(p => p[0] == x.Key)).ToList(); foreach (var p in Parts) if (l.All(x => x.Key != p[0])) l.Add(new KeyValuePair<string, bool>(p[0], true)); return l;
    }
    static string orderTest = ""; static void Order(IEnumerable<KeyValuePair<string, bool>> l) { var s = string.Join(",", l.Select(x => (x.Value ? "" : "-") + x.Key)); if (App.Testing) orderTest = s; else Reg.Set(Key_, "safariStart", s); }
    int Cols() { double w = hole.ActualWidth < 40 ? 900 : hole.ActualWidth; return Math.Max(4, Math.Min(8, (int)((w - 60 + 22) / Pitch))); }

    // ---- What is in the hole when no page is ----
    void Home_()
    {
        bool page = cur != null && !cur.Home && cur.Fail == "" && !over; still.Visibility = page ? Visibility.Visible : Visibility.Collapsed; if (cur == null || page) { home.Child = null; return; } if (over) return; home.Resources = new ResourceDictionary(); U.Dyn(home, Border.BackgroundProperty, "Start"); if (cur.Fail != "") { home.Child = Failed(cur); return; }
        startCols = Cols(); double wide = startCols * Pitch - 22; Back(); var p = new StackPanel { Width = wide, Margin = new Thickness(0, 62, 0, 70), HorizontalAlignment = HorizontalAlignment.Center }; var full = new Grid(); full.Children.Add(p);
        if (secret) { p.Children.Add(Card(PrivateNote(), new Thickness(26, 22, 26, 24))); }
        else if (U.Look == 1 && Opt("safariTip", 0) == 0) { var d = new DockPanel(); var x = Tool(0xE711, "Close", () => { Opt_("safariTip", 1); Home_(); }, 9); x.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(x, Side.Right); d.Children.Add(x); var i = SignOf(StartSign, 34, "Accent", 1); i.Margin = new Thickness(4, 0, 18, 0); d.Children.Add(i); var s = new StackPanel(); s.Children.Add(U.T("Start Page", 15, true)); var t = U.T("Choose what this page shows, put it in order and give it a background.", 13, false, "Text2", true); t.Margin = new Thickness(0, 3, 0, 9); s.Children.Add(t); var b = Capsule("Customize Start Page", true, () => Edit()); b.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(b); d.Children.Add(s); p.Children.Add(Card(d, new Thickness(18, 16, 12, 16))); }
        foreach (var o in Order().Where(x => x.Value)) { var c = Part_(o.Key, wide); if (c == null) continue; var h = U.T(Parts.First(x => x[0] == o.Key)[1], 21, true, "StartInk"); h.Margin = new Thickness(0, p.Children.Count == 0 ? 0 : 26, 0, 14); p.Children.Add(h); p.Children.Add(c); }
        var g = new Grid(); g.Children.Add(X.Scroll(full)); if (!secret) { edit_ = Capsule("Edit", false, () => Edit()); edit_.HorizontalAlignment = HorizontalAlignment.Right; edit_.VerticalAlignment = VerticalAlignment.Bottom; edit_.Margin = new Thickness(0, 0, 20, 17); g.Children.Add(edit_); } g.Background = Brushes.Transparent; g.ContextMenu = K.Menu(K.Item("Add Favorite\u2026", AddFav), K.Item("Edit Start Page\u2026", Edit, null, false, !secret), K.Item("Settings\u2026", () => Settings("General"), "Ctrl+,")); home.Child = g;
    }
    const string StartSign = "M3.5,2.5H12.5A2,2,0,0,1,14.5,4.5V11.5A2,2,0,0,1,12.5,13.5H3.5A2,2,0,0,1,1.5,11.5V4.5A2,2,0,0,1,3.5,2.5ZM4.2,5.2H6.4V7.4H4.2ZM8.4,5.2H11.8M8.4,7.2H11.8M4.2,10.4H11.8";
    static FrameworkElement PrivateNote() { var s = new StackPanel(); s.Children.Add(U.T("Private Browsing Enabled", 17, true)); var t = U.T("Safari will keep your browsing history private for all tabs of this window. After you close this window, Safari won\u2019t remember the pages you visited, your search history or your AutoFill information.", 13, false, "Text2", true); t.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(t); return s; }
    static Border Card(FrameworkElement c, Thickness pad) { return U.Dyn(new Border { CornerRadius = new CornerRadius(20), Child = c, Padding = pad, Margin = new Thickness(0, 0, 0, 12) }, Border.BackgroundProperty, "SafCard"); }
    // The gray and the blue pill.
    static Button Capsule(string s, bool blue, Action a) { var t = U.T(s, 13); t.Foreground = Brushes.White; t.Margin = new Thickness(15, 0, 15, 1); var b = new Border { Height = 28, CornerRadius = new CornerRadius(14), Child = t, Background = U.B(0x8E8E93) }; if (blue) U.Dyn(b, Border.BackgroundProperty, "Accent"); return K.Bare(b, s, a); }
    // Every tile in its column; words under it may be a little wider than the tile.
    FrameworkElement Cell(FrameworkElement tile, string title, Action a, ContextMenu m)
    {
        var s = new StackPanel { Width = Pitch - 2 }; tile.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(tile); var t = U.T(title, 12, false, "StartInk"); t.HorizontalAlignment = HorizontalAlignment.Center; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, 8, 0, 0); s.Children.Add(t); var b = K.Bare(s, title, a); b.Margin = new Thickness(-10, 0, 12, 35); b.ContextMenu = m; b.ToolTip = title; return b;
    }
    WrapPanel Rows(IEnumerable<FrameworkElement> l, int cols) { var w = new WrapPanel { Width = cols * Pitch, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, -22, 0) }; foreach (var e in l) w.Children.Add(e); return w; }
    FrameworkElement Big(string title, string url, ContextMenu m, Mark drag = null)
    {
        var b = Cell(Face(title, url), title, () => { Unbubble(); if (Keyboard.Modifiers == ModifierKeys.Control) Open(new Tab { Url = url }, null, false); else Go_(url); }, m); if (drag == null) return b;
        Point p = new Point(-1, 0); b.PreviewMouseLeftButtonDown += (s, e) => p = e.GetPosition(this); b.PreviewMouseMove += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed && p.X >= 0 && (e.GetPosition(this) - p).Length > 8) { p.X = -1; DragDrop.DoDragDrop(b, new DataObject("MacMark", drag), DragDropEffects.Move); } }; b.AllowDrop = true; b.Drop += (s, e) => { var o = e.Data.GetData("MacMark") as Mark; if (o == null || o == drag) return; e.Handled = true; int to = marks.IndexOf(drag); marks.Remove(o); marks.Insert(Math.Min(to, marks.Count), o); o.Folder = drag.Folder; Later(); Home_(); }; return b;
    }
    // A folder shows what is in it, small.
    FrameworkElement FolderTile(string name, List<Mark> l)
    {
        var g = new Grid { Width = 58, Height = 58 }; for (int i = 0; i < 3; i++) { g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition()); } for (int i = 0; i < Math.Min(9, l.Count); i++) { var f = Face(l[i].Title, l[i].Url, 18, 4); Grid.SetColumn(f, i % 3); Grid.SetRow(f, i / 3); g.Children.Add(f); } var tile = U.Dyn(new Border { Width = 72, Height = 72, CornerRadius = new CornerRadius(19), Child = Mid(g) }, Border.BackgroundProperty, "Tile"); FrameworkElement c = null; c = Cell(tile, name, () => { var p = Rows(l.Select(m => Big(m.Title, m.Url, MarkMenu(m), m)), Math.Min(4, l.Count)); p.Margin = new Thickness(22, 20, 0, -16); Bubble(tile, p, Math.Min(4, l.Count) * Pitch + 22); }, K.Menu(K.Item("Open in New Tabs", () => { foreach (var m in l) Open(new Tab { Url = m.Url }, null, false); }), K.Item("Rename\u2026", () => { var f = K.Field(name, "Name"); Ask("Rename Folder", "", "Rename", () => { foreach (var m in l) m.Folder = f.Text.Trim(); Later(); Home_(); }, f); }), K.Item("Ungroup", () => { foreach (var m in l) m.Folder = ""; Later(); Home_(); }))); return c;
    }
    FrameworkElement Part_(string part, double wide)
    {
        switch (part)
        {
            case "fav": { var folder = Reg.Str(Key_, "safariFavs", ""); var l = marks.Where(m => m.Kind == "fav" || folder != "" && m.Kind != "read" && m.Folder == folder).ToList(); if (l.Count == 0) return null; var done = new HashSet<string>(); var e = new List<FrameworkElement>(); foreach (var m in l) if (m.Kind != "fav" || m.Folder == "") e.Add(Big(m.Title, m.Url, MarkMenu(m), m)); else if (done.Add(m.Folder)) e.Add(FolderTile(m.Folder, l.Where(x => x.Folder == m.Folder).ToList())); return Rows(e, startCols); }
            case "recent":
                {
                    if (secret) return null; int how = Opt("safariRecent", 0); if (how == 1) return null; var seen = new HashSet<string>(); var l = past.AsEnumerable().Reverse().Where(x => seen.Add(Tab.HostOf(x[2]) + x[1])).Take(6).ToList(); if (how == 0)
                    {
                        var s = new StackPanel(); Action<FrameworkElement, double> add = (e, m) => { e.HorizontalAlignment = HorizontalAlignment.Center; e.Margin = new Thickness(0, m, 0, 0); s.Children.Add(e); }; add(U.T("Show pages you viewed recently", 17, true), 0); var t = U.T("Safari can list the last pages you viewed here. The list never leaves this PC.", 13, false, "Text2", true); t.TextAlignment = TextAlignment.Center; add(t, 11); var r = new StackPanel { Orientation = Orientation.Horizontal }; var no = Capsule("Not Now", false, () => { Opt_("safariRecent", 1); Home_(); }); no.Margin = new Thickness(0, 0, 10, 0); r.Children.Add(no); r.Children.Add(Capsule("Turn On", true, () => { Opt_("safariRecent", 2); Home_(); })); add(r, 15); return Card(s, new Thickness(20, 15, 20, 16));
                    }
                    if (l.Count == 0) return null; var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) }); g.ColumnDefinitions.Add(new ColumnDefinition()); for (int i = 0; i < l.Count; i++) { if (i % 2 == 0) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); var c = PageCard(l[i][1], l[i][2], Ago(Store.D(l[i][0])), null); Grid.SetRow(c, i / 2); Grid.SetColumn(c, i % 2 * 2); g.Children.Add(c); } return g;
                }
            case "often": { if (secret || Opt("safariOften", 1) == 0) return null; var favs = new HashSet<string>(marks.Where(m => m.Kind == "fav").Select(m => Tab.HostOf(m.Url))); var often = past.Where(x => { var d = Store.D(x[0]); return d != null && d.Value > DateTime.Now.AddDays(-30); }).GroupBy(x => Tab.HostOf(x[2])).Where(g => g.Count() > 2 && !favs.Contains(g.Key)).OrderByDescending(g => g.Count()).Take(startCols).ToList(); return often.Count == 0 ? null : Rows(often.Where(g => { Uri u; return Uri.TryCreate(g.Last()[2], UriKind.Absolute, out u) && !string.IsNullOrEmpty(u.Host); }).Select(g => { Uri u; Uri.TryCreate(g.Last()[2], UriKind.Absolute, out u); var url = "https://" + u.Host; var n = SiteName(g.Key); return Big(n, url, K.Menu(K.Item("Open in New Tab", () => Open(new Tab { Url = url })), K.Item("Add to Favorites", () => { marks.Add(new Mark { Kind = "fav", Title = n, Url = url }); Later(); Home_(); }), K.Item("Remove", () => { past.RemoveAll(x => Tab.HostOf(x[2]) == g.Key); Later(); Home_(); }))); }), startCols); }
            case "closed": { if (closed.Count == 0) return null; return Rows(closed.Take(startCols).Select(t => Cell(Face(t.Title, t.Url), t.Title, () => { var l = closed.ToList(); l.Remove(t); closed.Clear(); l.Reverse(); foreach (var x in l) closed.Push(x); Open(t); }, null)), startCols); }
            case "privacy": return secret ? null : PrivacyCard();
            case "read": { var l = marks.Where(m => m.Kind == "read").OrderByDescending(m => m.When).Take(4).ToList(); if (l.Count == 0) return null; var s = new StackPanel(); foreach (var m in l) s.Children.Add(PageCard(m.Title, m.Url, Ago(m.When), MarkMenu(m))); return s; }
            default: { var l = secret ? new List<Watching>() : Notify.Load(); if (l.Count == 0) return null; var s = new StackPanel(); foreach (var n in l) { var x = n; s.Children.Add(PageCard(x.What, x.Url, x.Title, K.Menu(K.Item("Edit\u2026", () => NotifyMe(x)), K.Item("Delete", () => { Notify.Drop(x); Home_(); })))); } return s; }
        }
    }
    static string SiteName(string host) { var p = host.Split('.'); var s = p.Length == 1 ? host : p.Length > 2 && p[p.Length - 2].Length <= 3 ? p[p.Length - 3] : p[p.Length - 2]; return s == "" ? host : char.ToUpper(s[0]) + s.Substring(1); }
    static string Ago(DateTime? w) { if (w == null) return ""; var d = DateTime.Now - w.Value; return d.TotalMinutes < 2 ? "Just now" : d.TotalMinutes < 60 ? (int)d.TotalMinutes + " minutes ago" : w.Value.Date == DateTime.Today ? "Today, " + K.Time(w.Value) : K.Day(w.Value); }
    FrameworkElement PageCard(string title, string url, string low, ContextMenu m)
    {
        var d = new DockPanel(); var f = Face(title, url, 46, 11); f.Margin = new Thickness(0, 0, 13, 0); d.Children.Add(f); var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var t = U.T(title == "" ? Nice(url) : title, 13.5, true); t.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(t); var u = U.T(Nice(url) + (low == "" ? "" : "  \u00b7  " + low), 12, false, "Text2"); u.TextTrimming = TextTrimming.CharacterEllipsis; u.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(u); d.Children.Add(s);
        var b = K.Bare(Card(d, new Thickness(12)), title, () => { if (Keyboard.Modifiers == ModifierKeys.Control) Open(new Tab { Url = url }, null, false); else Go_(url); }); b.ContextMenu = m; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; return b;
    }

    // ---- Privacy Report: real numbers of this PC ----
    FrameworkElement PrivacyCard()
    {
        var l = Track.All; int n = l.Select(r => r[1]).Distinct().Count(), sites_ = l.Select(r => r[2]).Distinct().Count(); var seen = new HashSet<string>(past.Where(p => (Store.D(p[0]) ?? DateTime.MinValue) > DateTime.Now.AddDays(-30)).Select(p => Tab.HostOf(p[2]))); seen.UnionWith(l.Select(r => r[2])); var d = new DockPanel(); var i = SignOf(ShieldSign, 46, "Text2", 1); i.Margin = new Thickness(10, 0, 24, 0); d.Children.Add(i); var s = new StackPanel(); var h = U.T("Last 30 days", 12, false, "Text2"); h.HorizontalAlignment = HorizontalAlignment.Center; h.Margin = new Thickness(0, 0, 0, 10); s.Children.Add(h); var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
        Action<string, string, double> box = (big, small, right) => { var q = new StackPanel { Margin = new Thickness(14, 9, 14, 11) }; q.Children.Add(U.T(big, 22, true)); var w = U.T(small, 12, false, "Text2", true); w.Margin = new Thickness(0, 2, 0, 0); q.Children.Add(w); g.Children.Add(U.Dyn(new Border { CornerRadius = new CornerRadius(12), Child = q, Margin = new Thickness(0, 0, right, 0) }, Border.BackgroundProperty, "Ctl")); }; box(n.ToString(), n == 1 ? "known tracker on the pages you opened" : "known trackers on the pages you opened", 10); box(seen.Count == 0 ? "0%" : Math.Round(100.0 * sites_ / seen.Count) + "%", "of the websites you visited contacted trackers", 0); s.Children.Add(g); d.Children.Add(s); return K.Bare(Card(d, new Thickness(18, 13, 18, 18)), "Privacy Report", () => Report(0));
    }
    public void Report(int tab)
    {
        var l = Track.All; var box = new StackPanel(); int by = tab == 0 ? 2 : 1, of = tab == 0 ? 1 : 2; foreach (var g in l.GroupBy(r => r[by]).Select(g => new { g.Key, Of = g.Select(r => r[of]).Distinct().OrderBy(x => x).ToList() }).OrderByDescending(g => g.Of.Count).Take(60)) { var d = new DockPanel { Margin = new Thickness(6, 6, 6, 6), ToolTip = string.Join("\n", g.Of) }; if (tab == 0) { var f = Face(g.Key, "https://" + g.Key, 24, 6); f.Margin = new Thickness(0, 0, 10, 0); d.Children.Add(f); } var n = U.T(g.Of.Count + (tab == 0 ? g.Of.Count == 1 ? " tracker" : " trackers" : g.Of.Count == 1 ? " website" : " websites"), 12, false, "Text2"); DockPanel.SetDock(n, Side.Right); d.Children.Add(n); d.Children.Add(U.T(g.Key, 13)); box.Children.Add(d); }
        if (l.Count == 0) box.Children.Add(X.Empty("No known trackers yet")); var top = K.Tabs(new[] { "Websites", "Trackers" }, tab, i => { Dismiss(); Report(i); }); top.HorizontalAlignment = HorizontalAlignment.Center; top.Margin = new Thickness(0, 0, 0, 10); var low = U.T("Safari counts connections to " + Track.Known.Length + " well\u2011known trackers. The counts stay on this PC. Whether they are held back is decided by \u201CPrevent cross\u2011site tracking\u201D in Settings > Privacy.", 11, false, "Text2", true); low.Margin = new Thickness(6, 10, 6, 0);
        Ask("Privacy Report", "The last 30 days", "Done", null, K.Form(top, new ScrollViewer { Style = (Style)U.Res["Over"], MaxHeight = 280, MinHeight = 120, Content = box }, low), "Clear", () => { Track.Clear(); Home_(); }, 460);
    }

    // ---- Its background ----
    static readonly uint[][] Skies = { new[] { 0x9CC9F5u, 0xE8D9F4u, 0xF9D7C6u }, new[] { 0x1B2A5Cu, 0x5B3F8Cu, 0xC76B8Fu }, new[] { 0xBFE3C6u, 0x7FC3B0u, 0x3F8FA6u }, new[] { 0xF7C978u, 0xEE8A5Bu, 0xC2506Au }, new[] { 0x20242Bu, 0x343B47u, 0x59626Fu } };
    static Brush Sky(int i) { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(.55, 1) }; for (int k = 0; k < 3; k++) g.GradientStops.Add(new GradientStop(U.C(Skies[i][k]), k / 2.0)); g.Freeze(); return g; }
    static string BackFile { get { return Path.Combine(Store.Dir, "safari-back.jpg"); } } static string backTest = ""; static string Back_ { get { return App.Testing ? backTest : Reg.Str(Key_, "safariBack", ""); } set { if (App.Testing) backTest = value; else Reg.Set(Key_, "safariBack", value); } }
    void Back()
    {
        var b = Back_; bool dark; if (b.Length == 2 && b[0] == 'g' && b[1] >= '0' && b[1] < '0' + Skies.Length) { int i = b[1] - '0'; home.Background = Sky(i); dark = Bright(Skies[i][0]) < .55; }
        else if (b.StartsWith("p") && File.Exists(BackFile)) { var i = Big_(BackFile); if (i == null) return; home.Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill }; dark = b == "pd"; } else return; uint ink = dark ? 0xFFFFFFu : 0x1D1D1Fu; home.Resources["StartInk"] = U.B(ink); home.Resources["Tile"] = U.B(0xFFFFFF, dark ? (byte)64 : (byte)150); if (dark == !IsLight) home.Resources["SafCard"] = U.B(dark ? 0x242428u : 0xFFFFFFu, 200);
    }
    static BitmapSource Big_(string f) { try { var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.CreateOptions = BitmapCreateOptions.IgnoreImageCache; i.UriSource = new Uri(f); i.EndInit(); i.Freeze(); return i; } catch (NotSupportedException) { return null; } catch (FileFormatException) { return null; } catch (IOException) { return null; } }
    void OwnBack()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "Pictures|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.webp" }; if (d.ShowDialog() != true) return; var s = Big_(d.FileName); if (s == null) { Tell("The picture can\u2019t be opened", ""); return; }
        U.Try(() => { double k = Math.Min(1, 1920.0 / s.PixelWidth); BitmapSource t = new FormatConvertedBitmap(k < 1 ? new TransformedBitmap(s, new ScaleTransform(k, k)) : s, PixelFormats.Bgr32, null, 0); var one = new FormatConvertedBitmap(new TransformedBitmap(t, new ScaleTransform(8.0 / t.PixelWidth, 8.0 / t.PixelHeight)), PixelFormats.Gray8, null, 0); var px = new byte[one.PixelWidth * one.PixelHeight]; one.CopyPixels(px, one.PixelWidth, 0); Directory.CreateDirectory(Store.Dir); var e = new JpegBitmapEncoder { QualityLevel = 90 }; e.Frames.Add(BitmapFrame.Create(t)); using (var f = File.Create(BackFile)) e.Save(f); Back_ = px.Average(x => (double)x) < 140 ? "pd" : "pl"; }); Home_(); Edit();
    }

    // ---- Edit ----
    void Edit()
    {
        if (edit_ == null) return; UpdateLayout(); var p = new StackPanel { Margin = new Thickness(16, 13, 16, 15) }; var rows = new StackPanel(); Action draw = null; draw = () =>
        {
            rows.Children.Clear(); var l = Order(); for (int i = 0; i < l.Count; i++)
            {
                int n = i; var o = l[i]; var d = new DockPanel { Height = 27, Background = Brushes.Transparent, AllowDrop = true }; var grip = U.Icon(0xE76F, 11); grip.Cursor = Cursors.SizeNS; grip.ToolTip = "Drag to move"; grip.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(grip, Side.Right); d.Children.Add(grip); var c = new CheckBox { Content = U.T(Parts.First(x => x[0] == o.Key)[1], 13), IsChecked = o.Value, VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(c, Parts.First(x => x[0] == o.Key)[1]); c.Click += (s, e) => { l[n] = new KeyValuePair<string, bool>(o.Key, c.IsChecked == true); if (o.Key == "recent" && c.IsChecked == true && Opt("safariRecent", 0) == 1) Opt_("safariRecent", 2); if (o.Key == "often" && c.IsChecked == true) Opt_("safariOften", 1); Order(l); Home_(); }; d.Children.Add(c);
                Action<int> move = to => { if (to < 0 || to >= l.Count || to == n) return; l.RemoveAt(n); l.Insert(to, o); Order(l); draw(); Home_(); }; c.PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers == ModifierKeys.Alt && (e.SystemKey == Key.Up || e.SystemKey == Key.Down)) { e.Handled = true; move(n + (e.SystemKey == Key.Up ? -1 : 1)); } }; grip.MouseLeftButtonDown += (s, e) => { e.Handled = true; DragDrop.DoDragDrop(grip, new DataObject("MacPart", o.Key), DragDropEffects.Move); }; d.Drop += (s, e) => { var k = e.Data.GetData("MacPart") as string; int from = l.FindIndex(x => x.Key == k); if (from < 0 || from == n) return; e.Handled = true; var x_ = l[from]; l.RemoveAt(from); l.Insert(n, x_); Order(l); draw(); Home_(); }; rows.Children.Add(d);
            }
        }; draw(); p.Children.Add(rows); p.Children.Add(Rule(0)); var af = K.Bare(U.T("Add Favorite\u2026", 13, false, "Accent"), "Add Favorite", () => { Unbubble(); AddFav(); }); af.HorizontalAlignment = HorizontalAlignment.Left; af.Margin = new Thickness(0, 3, 0, 3); p.Children.Add(af); p.Children.Add(Rule(0)); var bh = U.T("Background Image", 13, true); bh.Margin = new Thickness(0, 5, 0, 9); p.Children.Add(bh); var w = new WrapPanel(); Action<string, Brush, string, Action, int> one = (key, br, name, a, glyph) => { var sw = new Border { Width = 58, Height = 40, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(Back_ == key ? 3 : 1), Background = br }; U.Dyn(sw, Border.BorderBrushProperty, Back_ == key ? "Accent" : "Edge"); if (br == null) U.Dyn(sw, Border.BackgroundProperty, "Start"); if (glyph != 0) sw.Child = Mid(U.Icon(glyph, 14)); var b = K.Bare(sw, name, a); b.ToolTip = name; b.Margin = new Thickness(0, 0, 8, 8); w.Children.Add(b); };
        Action<string> pick = k => { Back_ = k; Home_(); Edit(); }; one("", null, "None", () => pick(""), 0); for (int i = 0; i < Skies.Length; i++) { var k = "g" + i; one(k, Sky(i), new[] { "Morning", "Night", "Coast", "Sunset", "Graphite" }[i], () => pick(k), 0); } bool mine = File.Exists(BackFile); if (mine) { var im = Big_(BackFile); if (im != null) one(Back_.StartsWith("p") ? Back_ : "pl", new ImageBrush(im) { Stretch = Stretch.UniformToFill }, "Your picture", () => pick(Back_.StartsWith("p") ? Back_ : "pl"), 0); } one("+", null, "Choose a picture\u2026", () => { Unbubble(); OwnBack(); }, 0xE710); p.Children.Add(w); Bubble(edit_, p, 296, true);
    }
}
