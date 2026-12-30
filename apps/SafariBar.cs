// Safari's toolbar and what hangs on it: the color it takes from the page, the row of topics, the tab overview, and the bubbles with an arrow.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Side = System.Windows.Controls.Dock;
using Step = System.Collections.Generic.Dictionary<string, object>;

partial class SafariWin
{
    static int Opt(string k, int d) { return Reg.Int(Key_, k, d); }
    static void Opt_(string k, int v) { Reg.Set(Key_, k, v); }
    readonly DockPanel barBox = new DockPanel(); readonly Border barLine = new Border { Height = 1 }; readonly Grid right_ = new Grid();

    // The address field stays in the middle of the window, whatever stands beside it; in a narrow window it takes what is left.
    void Place_()
    {
        double w = RightSide.ActualWidth, l = lead.Margin.Left, r = lead.Margin.Right, a = first.ActualWidth + 12, b = right_.ActualWidth + 12; if (w < 10) return; double room = Math.Max(60, w - l - r - a - b), half = 2 * Math.Min(w / 2 - l - a, w / 2 - r - b), want = Math.Max(300, Math.Min(640, w * .412));
        bool mid = layout != 1 && !webApp && half >= Math.Min(want, 280); double width = mid ? Math.Min(want, half) : room, left = mid ? w / 2 - width / 2 - l : a; if (Math.Abs(bar_.Width - width) < .5 && Math.Abs(bar_.Margin.Left - left) < .5) return; bar_.Width = width; bar_.Margin = new Thickness(left, 0, 0, 0);
    }

    // The bar takes the color at the top of the page, and its signs turn white on a dark one.
    static double Bright(uint c) { return (.299 * (c >> 16 & 255) + .587 * (c >> 8 & 255) + .114 * (c & 255)) / 255; }
    static ResourceDictionary Over_(uint c)
    {
        bool light = Bright(c) > .55; var r = new ResourceDictionary(); uint ink = light ? 0x000000u : 0xFFFFFFu; r["Text"] = U.B(light ? 0x1D1D1Fu : 0xFFFFFFu); r["Text2"] = U.B(ink, light ? (byte)150 : (byte)185); r["Caps"] = U.B(0xFFFFFF, light ? (byte)130 : (byte)36); r["Rim"] = U.B(ink, light ? (byte)22 : (byte)40); r["Ctl"] = U.B(ink, light ? (byte)16 : (byte)34); r["Track"] = U.B(light ? 0xFFFFFFu : 0xFFFFFFu, light ? (byte)190 : (byte)66); r["Press"] = U.B(ink, 30); r["Line"] = U.B(ink, 26); return r;
    }
    void Tint_()
    {
        bool start = cur == null || cur.Home || cur.Fail != "" || over; uint tone = start ? 0 : cur.Tone; bool own = tone != 0 && U.Look < 2 && Opt("safariColor", 1) != 0; if (secret && start) { own = true; tone = 0xFF232326; }
        var r = own ? Over_(tone & 0xFFFFFF) : new ResourceDictionary(); barBox.Resources = r; if (SideOff) topRow.Resources = r; else topRow.Resources = new ResourceDictionary();
        if (own) barBox.Background = U.B(tone & 0xFFFFFF); else if (start && !over && U.Look != 3) U.Dyn(barBox, Panel.BackgroundProperty, "StartBar"); else barBox.Background = null; barLine.Visibility = over || start && U.Look != 1 || own ? Visibility.Visible : Visibility.Collapsed; U.Dyn(barLine, Border.BackgroundProperty, "Line");
    }
    async void Tone(Tab t)
    {
        var a = Ai.Json.DeserializeObject(await Run(Js.Tone, t)) as object[]; if (a == null || a.Length != 3 || !a.All(x => x is int && (int)x >= 0 && (int)x < 256)) return; uint c = 0xFF000000 | (uint)(int)a[0] << 16 | (uint)(int)a[1] << 8 | (uint)(int)a[2]; if (c == t.Tone) return; t.Tone = c; if (t == cur) Tint_();
    }

    // ---- A bubble with an arrow to what was pressed ----
    Popup bubble; FrameworkElement shown_;
    static FrameworkElement Balloon(FrameworkElement c, double wide, double ax, bool up)
    {
        var g = new Grid { Width = wide }; const double A = 11; var p = new System.Windows.Shapes.Path { StrokeThickness = 1, StrokeLineJoin = PenLineJoin.Round }; U.Dyn(p, System.Windows.Shapes.Shape.FillProperty, "Menu"); U.Dyn(p, System.Windows.Shapes.Shape.StrokeProperty, "Edge"); g.Children.Add(p); g.Children.Add(new Border { Child = c, Margin = new Thickness(0, up ? 0 : A, 0, up ? A : 0) });
        g.SizeChanged += (s, e) => { double w = g.ActualWidth - .5, h = g.ActualHeight - .5, t = up ? .5 : A, b = up ? h - A : h, r = 18; ax = Math.Max(r + 14, Math.Min(w - r - 14, ax)); var q = System.Globalization.CultureInfo.InvariantCulture; Func<double, string> n = v => v.ToString("0.##", q);
            var top = up ? "" : "L" + n(ax - 13) + "," + n(t) + " C" + n(ax - 6) + "," + n(t) + " " + n(ax - 4) + ",.8 " + n(ax) + ",.8 C" + n(ax + 4) + ",.8 " + n(ax + 6) + "," + n(t) + " " + n(ax + 13) + "," + n(t); var low = !up ? "" : "L" + n(ax + 13) + "," + n(b) + " C" + n(ax + 6) + "," + n(b) + " " + n(ax + 4) + "," + n(h - .3) + " " + n(ax) + "," + n(h - .3) + " C" + n(ax - 4) + "," + n(h - .3) + " " + n(ax - 6) + "," + n(b) + " " + n(ax - 13) + "," + n(b); Func<string, string, string> arc = (x, y) => "A" + r + "," + r + ",0,0,1," + x + "," + y;
            p.Data = Geometry.Parse("M" + n(r + .5) + "," + n(t) + top + "L" + n(w - r) + "," + n(t) + arc(n(w), n(t + r)) + "L" + n(w) + "," + n(b - r) + arc(n(w - r), n(b)) + low + "L" + n(r + .5) + "," + n(b) + arc(".5", n(b - r)) + "L.5," + n(t + r) + arc(n(r + .5), n(t)) + "Z"); }; return g;
    }
    void Bubble(FrameworkElement at, FrameworkElement c, double wide, bool up = false)
    {
        Unbubble(); var p = at.TranslatePoint(new Point(at.ActualWidth / 2, up ? 0 : at.ActualHeight), Frame); double left = Math.Max(8, Math.Min(Frame.ActualWidth - wide - 8, p.X - wide / 2)); var b = Balloon(c, wide, p.X - left, up); b.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Unbubble(); } }; KeyboardNavigation.SetTabNavigation(b, KeyboardNavigationMode.Cycle);
        if (App.Testing) { shown_ = b; b.HorizontalAlignment = HorizontalAlignment.Left; b.VerticalAlignment = up ? VerticalAlignment.Bottom : VerticalAlignment.Top; var o = hole.TranslatePoint(new Point(), Frame); b.Margin = new Thickness(Math.Max(0, left - o.X), Math.Max(0, up ? 0 : p.Y + 2 - o.Y), 0, up ? 60 : 0); hole.Children.Add(b); return; }
        bubble = new Popup { AllowsTransparency = true, StaysOpen = false, Placement = PlacementMode.Relative, PlacementTarget = Frame, HorizontalOffset = left, Child = b, PopupAnimation = PopupAnimation.Fade }; if (up) { b.Measure(new Size(wide, 2000)); bubble.VerticalOffset = p.Y - b.DesiredSize.Height - 2; } else bubble.VerticalOffset = p.Y + 2; bubble.IsOpen = true;
    }
    void Unbubble() { if (bubble != null) { bubble.IsOpen = false; bubble = null; } if (shown_ != null) { hole.Children.Remove(shown_); shown_ = null; } }
    static readonly Dictionary<string, ImageSource> appIcons = new Dictionary<string, ImageSource>();
    public static ImageSource AppIcon(string n) { ImageSource i; if (appIcons.TryGetValue(n, out i)) return i; var f = Path.Combine(App.Dir, "icons", n + ".png"); return appIcons[n] = File.Exists(f) ? Pic_(File.ReadAllBytes(f)) : null; }
    // A row of a bubble: a sign or the picture of an app, and words. It lights up in the accent color.
    FrameworkElement Choice(object sign, string text, Action a, bool on = true)
    {
        var d = new DockPanel { Height = 24, Margin = new Thickness(9, 0, 9, 0) }; FrameworkElement i = null; if (sign is string) { var im = ((string)sign).Length < 20 ? AppIcon((string)sign) : null; if (im != null) { i = U.Pic(im, 17); RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); } else i = SignOf((string)sign, 15); } else if (sign is int) i = U.Icon((int)sign, 14, "Text"); if (i != null) { i.Width = 18; i.Margin = new Thickness(0, 0, 8, 0); i.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(i); } d.Children.Add(U.T(text, 13)); var b = new Border { CornerRadius = new CornerRadius(6), Child = d, Background = Brushes.Transparent }; var x = K.Bare(b, text, () => { Unbubble(); a(); }); x.IsEnabled = on;
        x.MouseEnter += (s, e) => { U.Dyn(b, Border.BackgroundProperty, "Accent"); b.Resources["Text"] = Brushes.White; }; x.MouseLeave += (s, e) => { b.Background = Brushes.Transparent; b.Resources.Remove("Text"); }; return x;
    }
    static FrameworkElement Rule(double side = 12) { return U.Dyn(new Border { Height = 1, Margin = new Thickness(side, 5, side, 5) }, Border.BackgroundProperty, "Line"); }
    public static System.Windows.Shapes.Path SignOf(string data, double size, string brush = "Text", double line = 1.25) { return U.Dyn(new System.Windows.Shapes.Path { Data = Geometry.Parse(data), StrokeThickness = line, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 16, Height = 16, LayoutTransform = new ScaleTransform(size / 16, size / 16), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, System.Windows.Shapes.Shape.StrokeProperty, brush); }
    const string GlassesSign = "M1.5,9A2.6,2.6,0,1,1,6.7,9A2.6,2.6,0,1,1,1.5,9ZM9.3,9A2.6,2.6,0,1,1,14.5,9A2.6,2.6,0,1,1,9.3,9ZM6.7,8.6A1.6,1.6,0,0,1,9.3,8.6M1.6,8.4L3,4.4M14.4,8.4L13,4.4", BookSign = "M8,4C6.4,2.8,4.2,2.6,1.6,3V12.4C4.2,12,6.4,12.2,8,13.4C9.6,12.2,11.8,12,14.4,12.4V3C11.8,2.6,9.6,2.8,8,4ZM8,4V13.4", CopySign = "M5.5,5.5V3A1.5,1.5,0,0,1,7,1.5H12.5A1.5,1.5,0,0,1,14,3V8.5A1.5,1.5,0,0,1,12.5,10H10.5M3.5,5.5H9A1.5,1.5,0,0,1,10.5,7V12.5A1.5,1.5,0,0,1,9,14H3.5A1.5,1.5,0,0,1,2,12.5V7A1.5,1.5,0,0,1,3.5,5.5Z", DockSign = "M3,2.5H13A1.5,1.5,0,0,1,14.5,4V12A1.5,1.5,0,0,1,13,13.5H3A1.5,1.5,0,0,1,1.5,12V4A1.5,1.5,0,0,1,3,2.5ZM4.5,10.8H11.5", StarSign = "M8,1.8L9.9,5.9L14.4,6.4L11,9.4L12,13.8L8,11.5L4,13.8L5,9.4L1.6,6.4L6.1,5.9Z", ShieldSign = "M8,1.5L13.5,3.4V7.6C13.5,11,11.2,13.4,8,14.6C4.8,13.4,2.5,11,2.5,7.6V3.4Z";

    // ---- Share ----
    void Share(FrameworkElement at)
    {
        bool web = !cur.Home; var p = new StackPanel { Margin = new Thickness(6, 6, 6, 8) }; if (web)
        {
            var h = new DockPanel { Margin = new Thickness(10, 7, 10, 4) }; var i = Face(cur.Title, cur.Url, 40, 9); i.Margin = new Thickness(0, 0, 10, 0); h.Children.Add(i); var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var t = U.T(cur.Title == "" ? Nice(cur.Url) : cur.Title, 13, true, "Text", true); t.MaxHeight = 36; t.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(t); s.Children.Add(U.T(Nice(cur.Url), 12, false, "Text2")); h.Children.Add(s); p.Children.Add(h); p.Children.Add(Rule(10));
        }
        var title = cur.Title; var url = cur.Url; Action<object, string, Action, bool> add = (g, n, a, on) => p.Children.Add(Choice(g, n, a, on)); add("mail", "Email This Page", () => U.Open("mailto:?subject=" + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(url)), web); add("notes", "Notes", ToNote, web); add("reminders", "Reminders", () => Put("reminder", new Step { { "do", "reminder" }, { "title", title + " " + url } }, "Added to Reminders"), web); add(0xE70B, "Journal", () => { ToJournal(title, url); Banner(0xE70B, "Added to Journal", null, null, null); }, web); add(GlassesSign, "Add to Reading List", ReadLater, web); add(StarSign, "Add to Favorites", () => { marks.Add(new Mark { Kind = "fav", Title = title, Url = url }); Later(); Draw(); }, web); add(BookSign, "Add Bookmark to\u2026", () => EditMark(new Mark { Title = title, Url = url }), web); add(DockSign, "Add to Launchpad\u2026", () => WebApp(title, url), web && U.IsWeb(url) && !webApp); p.Children.Add(Rule(10));
        add(CopySign, "Copy", () => U.Try(() => Clipboard.SetText(url)), web); add(0xE8A5, "Save as PDF\u2026", Pdf, web && Core != null); add(0xE749, "Print\u2026", () => Core.ShowPrintUI(Microsoft.Web.WebView2.Core.CoreWebView2PrintDialogKind.Browser), web && Core != null); add(0xE774, "Open in Another Browser", () => U.Open(url), web && U.IsWeb(url)); if (!webApp) { p.Children.Add(Rule(10)); add(PuzzleSign, "Edit Extensions\u2026", () => Settings("Extensions"), true); } Bubble(at, p, 244);
    }
    void Put(string what, Step s, string done) { U.Async(() => { Act.One(s, new Act.Run_()); return true; }, r => Banner(0xE73E, done, null, null, null), e => Tell("That did not work", e.Message)); }
    static void ToJournal(string title, string url) { Act.Into("Journal", "journal.txt", new[] { Store.Id(), Store.D(DateTime.Now), "", title, url }, null); }
    // A website as an app of its own: its own window without the field, its own picture, its own place in the Dock.
    void WebApp(string title, string url)
    {
        var host = Tab.HostOf(url); var f = K.Field(Regex.Split(title, @"\s[-|\u2013\u2014\u00b7]\s")[0].Trim(), "Name"); var p = new StackPanel(); var i = Face(title, url, 64, 15); i.HorizontalAlignment = HorizontalAlignment.Center; i.Margin = new Thickness(0, 0, 0, 14); p.Children.Add(i); p.Children.Add(f); var u = U.T(host, 12, false, "Text2"); u.HorizontalAlignment = HorizontalAlignment.Center; u.Margin = new Thickness(0, 8, 0, 0); p.Children.Add(u);
        Ask("Add to Launchpad", "The website opens in a window of its own, apart from Safari.", "Add", () => { var n = Regex.Replace(f.Text.Trim(), @"[\\/:*?""<>|]", " ").Trim(); if (n == "") n = host; Uri at_; BitmapSource have; bool ask = !(logos.TryGetValue(host, out have) && have.PixelWidth >= 64) && Uri.TryCreate(url, UriKind.Absolute, out at_) && !SiteLogo.Off; U.Async(() => ask ? SiteLogo.Fetch(new Uri(url)) : null, g => { if (g != null) logos[host] = g; U.Try(() => { MakeApp(n, url, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), n + ".lnk")); Banner(0xE73E, "\u201C" + n + "\u201D is in Launchpad now.", "Open", () => U.Open(Path.Combine(App.Dir, "Safari.exe"), AppArgs(n, url)), null); }); }, e => Tell("The app couldn\u2019t be added", e.Message)); }, p, "Cancel", null, 330);
    }
    static string AppArgs(string n, string url) { return "\"--app=" + url.Replace("\"", "%22") + "\" \"--name=" + n.Replace("\"", "") + "\""; }
    void MakeApp(string n, string url, string lnk)
    {
        var host = Tab.HostOf(url); BitmapSource s; if (!logos.TryGetValue(host, out s)) s = IconOf(host) as BitmapSource; var ico = Path.Combine(Store.Dir, "safari-icons", Regex.Replace(host, @"[^\w.-]", "_") + ".ico"); if (s != null) { Directory.CreateDirectory(Path.GetDirectoryName(ico)); File.WriteAllBytes(ico, Ico(s)); }
        dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); var l = sh.CreateShortcut(lnk); l.TargetPath = Path.Combine(App.Dir, "Safari.exe"); l.Arguments = AppArgs(n, url); l.Description = host; if (File.Exists(ico)) l.IconLocation = ico + ",0"; l.Save();
    }
    // An icon file with one picture of 256 points: the logo on the rounded white tile of macOS.
    static byte[] Ico(BitmapSource s)
    {
        var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); using (var d = v.RenderOpen()) { var r = new Rect(18, 18, 220, 220); d.PushClip(new RectangleGeometry(r, 50, 50)); d.DrawRectangle(Brushes.White, null, r); if (!SiteLogo.Full(s)) r.Inflate(-34, -34); d.DrawImage(s, r); } var t = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32); t.Render(v); var png = SiteLogo.Png(t);
        var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write((short)0); w.Write((short)1); w.Write((short)1); w.Write(new byte[] { 0, 0, 0, 0 }); w.Write((short)1); w.Write((short)32); w.Write(png.Length); w.Write(22); w.Write(png); return m.ToArray();
    }

    // ---- The row under the address: tabs, and topics as pills ----
    void Strip()
    {
        strip.Child = null; if (webApp || layout != 0 || tabs.Count < 2) { strip.Height = 0; return; } strip.Height = 36; strip.Padding = new Thickness(10, 0, 10, 6); var g = new Grid(); Action<GridLength, FrameworkElement, double> put = (w, e, max) => { g.ColumnDefinitions.Add(new ColumnDefinition { Width = w, MaxWidth = max }); Grid.SetColumn(e, g.ColumnDefinitions.Count - 1); g.Children.Add(e); };
        var pins = tabs.Where(t => t.Pin).ToList(); foreach (var t in pins) { var e = TabPill(t, false); e.Margin = new Thickness(1, 0, 1, 0); put(new GridLength(38), e, 38); } var done = new HashSet<string>(); var free = new List<Tab>(); Action flush = () => { if (free.Count == 0) return; var row = new Grid(); foreach (var t in free) { row.ColumnDefinitions.Add(new ColumnDefinition()); var e = TabPill(t, false); Grid.SetColumn(e, row.ColumnDefinitions.Count - 1); row.Children.Add(e); } var box = U.Dyn(new Border { CornerRadius = new CornerRadius(15), Child = row, Height = 30, Padding = new Thickness(1, 0, 1, 0), Margin = new Thickness(2, 0, 2, 0) }, Border.BackgroundProperty, "Ctl"); put(new GridLength(free.Count, GridUnitType.Star), box, double.PositiveInfinity); free.Clear(); };
        foreach (var t in tabs.Where(t => !t.Pin))
        {
            var s = sets.FirstOrDefault(x => x.Id == t.Group); if (s == null) { free.Add(t); continue; } if (!done.Add(s.Id)) continue; flush(); var l = tabs.Where(x => x.Group == s.Id && !x.Pin).ToList(); var h = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(13, 0, s.Shut ? 11 : 7, 0) }; h.Children.Add(U.T(s.Name, 12.5, true)); var n = U.T(l.Count.ToString(), 12.5, false, "Text2"); n.Margin = new Thickness(6, 0, 0, 0); h.Children.Add(n); if (s.Shut) { var ar = U.Icon(0xE76C, 8); ar.Margin = new Thickness(6, 1, 0, 0); h.Children.Add(ar); }
            var hb = K.Bare(h, s.Name + ", " + l.Count + " tabs", () => { s.Shut = !s.Shut; Draw(); Later(); }); hb.ContextMenu = SetMenu(s); hb.ToolTip = string.Join("\n", l.Select(x => "\u2022 " + x.Title)); var d = new DockPanel(); d.Children.Add(hb); if (!s.Shut) { var row = new Grid(); foreach (var x in l) { row.ColumnDefinitions.Add(new ColumnDefinition()); var e = TabPill(x, false); Grid.SetColumn(e, row.ColumnDefinitions.Count - 1); row.Children.Add(e); } d.Children.Add(row); }
            var pill_ = U.Dyn(new Border { CornerRadius = new CornerRadius(15), Child = d, Height = 30, Padding = new Thickness(1, 0, 1, 0), Margin = new Thickness(2, 0, 2, 0) }, Border.BackgroundProperty, s.Shut && l.Contains(cur) ? "Track" : "Ctl"); pill_.AllowDrop = true; pill_.Drop += (o, e) => { var x = tabs.FirstOrDefault(y => y.Id == e.Data.GetData("MacTab") as string); if (x == null || e.Handled) return; e.Handled = true; x.Group = s.Id; x.Pin = false; Loose(); Draw(); Later(); }; if (s.Shut) put(GridLength.Auto, pill_, 240); else put(new GridLength(l.Count + .6, GridUnitType.Star), pill_, double.PositiveInfinity);
        } flush(); strip.Child = g;
    }

    // ---- All tabs at once ----
    TextBox overFind; FrameworkElement overBox;
    async void Overview()
    {
        if (over) { See(cur); return; } await Keep(); over = true; Overs(); if (overFind != null && !App.Testing) Focus_(overFind);
    }
    void Focus_(UIElement x) { Activate(); Dispatcher.BeginInvoke((Action)(() => x.Focus()), System.Windows.Threading.DispatcherPriority.Input); }
    void OverEnd() { if (overBox != null) { right_.Children.Remove(overBox); overBox = null; overFind = null; last.Visibility = Visibility.Visible; first.Opacity = 1; } }
    void Overs()
    {
        if (overBox == null) { overFind = new TextBox(); overBox = SearchBox(overFind); overBox.Width = 190; overBox.Margin = new Thickness(0, 0, 8, 0); ((TextBlock)((Grid)((Border)overBox).Child).Children[1]).Text = "Search Tabs"; last.Visibility = Visibility.Collapsed; first.Opacity = .45; right_.Children.Add(overBox); overFind.TextChanged += (s, e) => OverCards(); overFind.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter) { var t = OverList().FirstOrDefault(); if (t != null) { e.Handled = true; See(t); } } }; }
        still.Visibility = Visibility.Collapsed; Tint_(); OverCards(); Lay();
    }
    List<Tab> OverList() { var q = overFind == null ? "" : overFind.Text.Trim(); return tabs.OrderByDescending(t => t.Pin).ThenBy(t => sets.FindIndex(g => g.Id == t.Group)).Where(t => q.Split(' ').All(w => (t.Title + " " + t.Url).IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList(); }
    void OverCards()
    {
        var w = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 20, 0, 20) }; foreach (var x in OverList())
        {
            var t = x; var d = new DockPanel(); var h = new DockPanel { Height = 26, Margin = new Thickness(4, 0, 26, 0) }; var c = Tool(0xE711, "Close tab", () => { Shut(t); if (tabs.Count > 0 && over) OverCards(); }, 8); c.Width = c.Height = 22; h.Children.Add(c); var mid = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; var set = sets.FirstOrDefault(g => g.Id == t.Group); if (set != null) mid.Children.Add(new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Fill = U.B(set.Color), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = set.Name }); if (t.Pin) mid.Children.Add(U.Icon(0xE718, 10)); var ic = Fav_(t, 14); ic.Margin = new Thickness(0, 0, 5, 0); ic.VerticalAlignment = VerticalAlignment.Center; mid.Children.Add(ic); var n = U.T(t.Title == "" ? Nice(t.Url) : t.Home ? "Start Page" : t.Title, 11.5, true); n.MaxWidth = 150; mid.Children.Add(n); h.Children.Add(mid); DockPanel.SetDock(h, Side.Top); d.Children.Add(h);
            var pic = new Border { CornerRadius = new CornerRadius(0, 0, 11, 11) }; if (t.Shot != null) pic.Background = new ImageBrush(t.Shot) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top }; else { U.Dyn(pic, Border.BackgroundProperty, "Start"); pic.Child = Mid(Fav_(t, 40)); } RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); d.Children.Add(pic);
            var card = U.Dyn(new Border { Width = 238, Height = 171, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Child = d }, Border.BackgroundProperty, "SafCard"); U.Dyn(card, Border.BorderBrushProperty, "Line"); var ring = new Border { CornerRadius = new CornerRadius(15), BorderThickness = new Thickness(3), Child = card, Margin = new Thickness(7), Background = Brushes.Transparent, Cursor = Cursors.Hand }; if (t == cur) U.Dyn(ring, Border.BorderBrushProperty, "Accent"); else ring.BorderBrush = Brushes.Transparent; AutomationProperties.SetName(ring, t.Title); Wire(ring, t); w.Children.Add(ring);
        }
        if (overFind == null || overFind.Text == "") { var plus = U.Icon(0xE710, 38, "Text2"); var b = U.Dyn(new Border { Width = 238, Height = 171, CornerRadius = new CornerRadius(12), Child = Mid(plus) }, Border.BackgroundProperty, "Track"); var k = K.Bare(b, "New tab", () => { over = false; NewTab(); }); k.Margin = new Thickness(10); w.Children.Add(k); } else if (w.Children.Count == 0) { home.Child = X.Empty("No tabs match \u201C" + overFind.Text.Trim() + "\u201D"); return; }
        w.SetBinding(MaxWidthProperty, new System.Windows.Data.Binding("ActualWidth") { Source = hole }); var fit = new Grid(); fit.Children.Add(w); hole.SizeChanged -= OverFit; hole.SizeChanged += OverFit; overWrap = w; OverFit(null, null); home.Child = X.Scroll(fit);
    }
    WrapPanel overWrap; void OverFit(object s, SizeChangedEventArgs e) { if (overWrap == null || !over) return; double n = Math.Max(1, Math.Floor((hole.ActualWidth - 20) / 258)); overWrap.Width = n * 258; }   // Whole cards, and the last row starts at the left.

    // ---- Downloads ----
    Action gotDraw; void GotDraw() { if (gotDraw != null) gotDraw(); }
    void ShowGot(FrameworkElement at)
    {
        var all = new StackPanel { Margin = new Thickness(6, 9, 6, 8) }; var h = new DockPanel { Margin = new Thickness(10, 0, 8, 4) }; var cl = K.Bare(U.T("Clear", 12.5, false, "Accent"), "Clear the list", () => { got.Clear(); gotDraw = null; Unbubble(); Later(); Bar(); }); DockPanel.SetDock(cl, Side.Right); h.Children.Add(cl); h.Children.Add(U.T("Downloads", 13, true)); all.Children.Add(h); var list = new StackPanel(); all.Children.Add(list);
        gotDraw = () => { list.Children.Clear(); foreach (var r in got.AsEnumerable().Reverse().Take(9)) { var x = r; var st = Store.At(x, 3); bool ok = File.Exists(x[1]), going = st != "-1" && st != "100" && st != ""; var d = new DockPanel { Margin = new Thickness(8, 5, 6, 5) }; var im = ok ? Win.Thumb(x[1], 48) : null; FrameworkElement i = im != null ? (FrameworkElement)U.Pic(im, 30) : U.Icon(0xE8A5, 22); i.Width = 34; i.Margin = new Thickness(0, 0, 9, 0); d.Children.Add(i); var o = Tool(0xE721, "Show in Finder", () => { Unbubble(); U.Open(Path.Combine(App.Dir, "Finder.exe"), "\"" + Path.GetDirectoryName(x[1]) + "\""); }, 12); DockPanel.SetDock(o, Side.Right); d.Children.Add(o); var s = new StackPanel(); s.Children.Add(U.T(Path.GetFileName(x[1]), 13)); if (going) { double part; double.TryParse(st, out part); var tr = U.Dyn(new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Margin = new Thickness(0, 5, 0, 3) }, Border.BackgroundProperty, "Track"); var fill = U.Dyn(new Border { CornerRadius = new CornerRadius(2.5), HorizontalAlignment = HorizontalAlignment.Left, Width = part * 2 }, Border.BackgroundProperty, "Accent"); tr.Width = 200; tr.HorizontalAlignment = HorizontalAlignment.Left; tr.Child = fill; s.Children.Add(tr); } s.Children.Add(U.T(st == "-1" ? "Failed" : going ? st + "%" : ok ? Win.Size(new FileInfo(x[1]).Length) : "Moved or deleted", 11, false, "Text2")); d.Children.Add(s); var bx = K.Bare(d, "Open " + Path.GetFileName(x[1]), () => { if (ok && !going) { Unbubble(); Launch(x[1]); } }); bx.ContextMenu = K.Menu(K.Item("Open", () => { Unbubble(); Launch(x[1]); }, null, false, ok), K.Item("Copy Address", () => U.Try(() => Clipboard.SetText(Store.At(x, 2))), null, false, Store.At(x, 2) != ""), K.Item("Remove from List", () => { got.Remove(x); gotDraw(); Later(); Bar(); })); list.Children.Add(bx); } if (got.Count == 0) list.Children.Add(X.Empty("No downloads")); }; gotDraw(); Bubble(at, all, 320);
    }
}
