// Music: the songs in the Music folder (and added folders) and a catalog from the internet (MusicNet.cs), with a player bar.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

[assembly: System.Reflection.AssemblyTitle("Music")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { U.SideTone = 0xEDECEA; U.SideInk = 0xFA233B; return App.Run(a, "Music", x => { var w = new MusicWin(x); App.Win = w; return w; }, dir => ((MusicWin)App.Win).Check(dir)); }
}

// File is the path, or the address of a song from the catalog. Lib: a catalog song that was added to the library. Free: plays in full. Live: a radio station.
class Song { public string File, Title, Artist, Album, Pic = "", AlbumId = "", ArtistId = "", Page = ""; public double Secs; public DateTime Added; public bool Lib, Free, Live, Movie; public bool Online { get { return File.StartsWith("http"); } } }

class Play_ { public int Count; public DateTime Last; }
class PlayList { public string Id = Store.Id(), Name; public List<string> Files = new List<string>(); }

class MusicWin : MacWin
{
    const string RegKey = @"HKCU\Software\MacamMac"; const double End = 96;   // Room under a page for the floating player.
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly ContentControl page = new ContentControl { Focusable = false }, pane = new ContentControl { Focusable = false }; Rows list; readonly TextBox find = new TextBox(); readonly TextBlock playing = U.T("Not Playing", 12, true), by = U.T("", 11, false, "Text2"), star = U.Icon(0xE735, 10, "Accent") as TextBlock;
    readonly Deck p; readonly Slider seek; readonly Border art; readonly Button play, shuf, rep, mix, words, next_; readonly HashSet<string> favs; readonly Dictionary<string, Play_> plays = new Dictionary<string, Play_>(StringComparer.OrdinalIgnoreCase); readonly List<PlayList> lists = new List<PlayList>(); readonly List<string> pins = new List<string>();
    List<Song> all = new List<Song>(), queue = new List<Song>(); int qi = -1, sortBy, repeat; string view = "Home", pick, open = ""; bool shuffle, dragging, blend, looking, on, quiet, pinsOpen = true, auto = Reg.Str(RegKey, "musicAutoPlay") != "0", mine; int ticket; double volume = .7; readonly Random rnd = new Random();

    public MusicWin(string arg) : base("Music", "music.png", 1080, 690, 210)
    {
        App.Win = this; p = new Deck(Dispatcher); foreach (var r in Store.Read("music-online.txt")) kept[r[0]] = new Song { File = r[0], Title = Store.At(r, 1), Artist = Store.At(r, 2), Album = Store.At(r, 3), Secs = X.Num(Store.At(r, 4)), Added = Store.D(Store.At(r, 5)) ?? DateTime.MinValue, Pic = Store.At(r, 6), AlbumId = Store.At(r, 7), ArtistId = Store.At(r, 8), Page = Store.At(r, 9), Lib = Store.At(r, 10).Contains("l"), Free = Store.At(r, 10).Contains("f"), Live = Store.At(r, 10).Contains("r") }; favs = new HashSet<string>(Store.Read("music-favorites.txt").Select(r => r[0]), StringComparer.OrdinalIgnoreCase); foreach (var r in Store.Read("music-plays.txt")) plays[r[0]] = new Play_ { Count = (int)X.Num(Store.At(r, 1)), Last = Store.D(Store.At(r, 2)) ?? DateTime.MinValue };
        foreach (var r in Store.Read("music-playlists.txt")) if (r[0] == "pin") pins.Add(Store.At(r, 1)); else lists.Add(new PlayList { Id = r[0], Name = Store.At(r, 1), Files = r.Skip(2).ToList() });
        var me = new DockPanel { Margin = new Thickness(16, 6, 10, 12) }; me.Children.Add(new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = new LinearGradientBrush(U.C(0xA2A2A8), U.C(0x7C7C83), 90), Margin = new Thickness(0, 0, 8, 0), Child = new TextBlock { Text = X.Initials(Environment.UserName), FontSize = 10, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }); me.Children.Add(U.T(App.Testing ? "User" : Environment.UserName, 13, true));
        Button mb = null; mb = K.Bare(me, "Library options", () => K.Drop(mb, K.Menu(K.Item("Add Folder\u2026", AddFolder), K.Item("Refresh Library", Scan)))); mb.HorizontalContentAlignment = HorizontalAlignment.Left; var foot = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = mb }, Border.BorderBrushProperty, "Line"); DockPanel.SetDock(foot, System.Windows.Controls.Dock.Bottom); LeftSide.Children.Add(foot); LeftSide.Children.Add(side); side.Margin = new Thickness(0, 8, 0, 0);
        side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (quiet || i == null || !(i.Tag is string)) return; Go((string)i.Tag, null); };

        // The player floats over the page as a glass capsule, as on macOS Tahoe.
        var bar = U.Dyn(new Border { CornerRadius = new CornerRadius(24), BorderThickness = new Thickness(1), Height = 48, Padding = new Thickness(10, 0, 10, 0), MaxWidth = 640, Margin = new Thickness(16, 0, 16, 16), VerticalAlignment = VerticalAlignment.Bottom }, Border.BackgroundProperty, "Menu"); U.Dyn(bar, Border.BorderBrushProperty, "Edge"); var row = new DockPanel(); bar.Child = row;
        shuf = Tool(0xE8B1, "Shuffle", () => { shuffle = !shuffle; Lit(); }, 12); var prev = Tool(0xEB9E, "Previous (Ctrl+Left)", () => Step(-1), 15); play = Tool(0xE768, "Play (Space)", Toggle, 18); var next = Tool(0xEB9D, "Next (Ctrl+Right)", () => Step(1), 15); rep = Tool(0xE8EE, "Repeat", () => { repeat = (repeat + 1) % 3; Lit(); }, 12);
        art = new Border { Width = 32, Height = 32, Margin = new Thickness(8, 0, 9, 0) }; foreach (var x in new UIElement[] { shuf, prev, play, next, rep, art }) { DockPanel.SetDock(x, System.Windows.Controls.Dock.Left); row.Children.Add(x); }
        mix = Tool(0xE8AB, "AutoMix: fade from song to song", () => { blend = !blend; Lit(); }, 13); Button more = null; more = Tool(0xE712, "More", () => { if (qi >= 0) K.Drop(more, Menu_(queue[qi])); }, 14); words = Tool(0xE8BD, "Lyrics", () => Open_("lyrics"), 14); next_ = Tool(0xE8FD, "Playing Next", () => Open_("next"), 14); Button air = null; air = Tool(AirSign, "Play on", () => K.Drop(air, Speakers())); Button vol = null; vol = Tool(0xE767, "Volume", () => Loud(vol), 15);
        var tail = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 0) }; foreach (var x in new[] { mix, more, words, next_, air, vol }) tail.Children.Add(x); DockPanel.SetDock(tail, System.Windows.Controls.Dock.Right); row.Children.Add(tail);
        seek = U.Range(0, 1, 0, Jump, false, double.NaN); seek.PreviewMouseLeftButtonDown += (s, e) => dragging = true; seek.PreviewMouseLeftButtonUp += (s, e) => dragging = false; AutomationProperties.SetName(seek, "Position"); seek.Height = 14; seek.VerticalAlignment = VerticalAlignment.Bottom; seek.Visibility = Visibility.Hidden;
        var line = U.Dyn(new Border { Height = 2, CornerRadius = new CornerRadius(1), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 5) }, Border.BackgroundProperty, "Ctl"); done = U.Dyn(new Border { Height = 2, CornerRadius = new CornerRadius(1), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 }, Border.BackgroundProperty, "Text"); line.Child = done;
        var mid = new Grid { Background = Brushes.Transparent }; var names = new StackPanel { Margin = new Thickness(0, 5, 0, 0) }; var first = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left }; star.Margin = new Thickness(5, 0, 0, 0); star.Visibility = Visibility.Collapsed; DockPanel.SetDock(star, System.Windows.Controls.Dock.Right); first.Children.Add(star); playing.TextTrimming = by.TextTrimming = TextTrimming.CharacterEllipsis; first.Children.Add(playing); names.Children.Add(first); names.Children.Add(by); mid.Children.Add(names); mid.Children.Add(line); mid.Children.Add(seek); row.Children.Add(mid);
        // Over the names the line becomes a slider.
        mid.MouseEnter += (s, e) => { if (qi >= 0 || tv) { seek.Visibility = Visibility.Visible; line.Visibility = Visibility.Hidden; } }; mid.MouseLeave += (s, e) => { if (dragging) return; seek.Visibility = Visibility.Hidden; line.Visibility = Visibility.Visible; };

        var body = new Grid(); body.ColumnDefinitions.Add(new ColumnDefinition()); body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); body.Children.Add(page); if (U.Look == 3) body.Margin = new Thickness(0, 54, 0, 0); Grid.SetColumn(pane, 1); body.Children.Add(pane); body.Children.Add(bar); RightSide.Children.Add(body);
        var fb = SearchBox(find); fb.Margin = new Thickness(28, 12, 28, 6); searchBox = fb; find.TextChanged += (s, e) => { if (view == "Search") Results(); }; Join();
        p.Volume = volume; p.Ended += () => { if (repeat == 2) { p.Position = 0; p.Play(); } else Step(1, true); }; p.Failed += () => { if (App.Testing || qi < 0) return; by.Text = "Can't play this one"; if (++bad < 4) Step(1, true); else { bad = 0; Icon_(false); } }; p.Toggled += Toggle; p.Skipped += d => Step(d); Closed += (s, e) => { p.Stop(); if (tube != null) tube.End(); }; LocationChanged += (s, e) => Lay(); StateChanged += (s, e) => Lay(); LayoutUpdated += (s, e) => Lay();
        art.Cursor = Cursors.Hand; art.ToolTip = "Now Playing"; art.MouseLeftButtonUp += (s, e) => { if (tv) Go(Tv, null); else if (qi >= 0) Full(true); }; full = new ContentControl { Focusable = false, Visibility = Visibility.Collapsed }; Grid.SetColumnSpan(full, 2); body.Children.Add(full);
        K.Every(300, Tick_);
        PreviewKeyDown += (s, e) => { bool c = Keyboard.Modifiers == ModifierKeys.Control; if (e.Key == Key.Space && !(Keyboard.FocusedElement is TextBox)) Toggle(); else if (c && e.Key == Key.Right) Step(1); else if (c && e.Key == Key.Left) Step(-1); else if (c && e.Key == Key.F) Go("Search", null); else if (c && e.Key == Key.N) NewList(null); else if (e.Key == Key.Escape && full.Visibility == Visibility.Visible) Full(false); else return; e.Handled = true; };
        Cover(art, null, 32); Lit(); Sides(); Go("Home", null); if (!App.Testing) Scan(); if (!App.Testing) Asked(arg);
    }
    readonly Border done; readonly Border searchBox; StackPanel results;
    // A file, play: (go on, or start something) or find:words (play the best match), as the dock's widget and voice commands ask.
    protected override void Asked(string arg)
    {
        if (string.IsNullOrEmpty(arg)) return; if (arg == "play:") { if (qi >= 0) { if (!on) Toggle(); return; } var l = Known().Where(s => plays.ContainsKey(s.File)).OrderByDescending(s => plays[s.File].Last).ToList(); if (l.Count > 0) Start_(l); else Ask_(() => Hits.Songs("top:" + Hits.Land), r => { if (r != null) Start_(r); }); return; }
        if (arg.StartsWith("find:")) { var q = arg.Substring(5).Trim(); if (q == "") return; mine = false; Go("Search", null); find.Text = q; var own = all.Where(s => !s.Online && (s.Title + " " + s.Artist).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList(); if (own.Count > 0) Start_(own); else Ask_(() => Hits.Songs("find:" + q), r => { if (r != null) Start_(r); }); return; }
        if (File.Exists(arg)) { queue = new List<Song> { Read(arg) }; Play(0); }
    }

    // ---- The catalog ----
    const char Cut = '\u2016'; int bad; readonly ContentControl full; readonly Dictionary<string, Song> kept = new Dictionary<string, Song>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string, List<Song>> got = new Dictionary<string, List<Song>>(); readonly Stack<string> trail = new Stack<string>(); List<Song> disk = new List<Song>();
    void Join() { all = disk.Concat(kept.Values.Where(s => s.Lib)).ToList(); }
    IEnumerable<Song> Known() { return disk.Concat(kept.Values); }
    // Catalog songs that were played, liked, listed or added are remembered here; their file is an address.
    void Remember(IEnumerable<Song> l, bool? lib = null)
    {
        bool any = false; foreach (var s in l.Where(s => s.Online).ToList()) { Song k; if (!kept.TryGetValue(s.File, out k)) { kept[s.File] = k = s; any = true; } if (lib != null && k.Lib != lib) { k.Lib = lib.Value; k.Added = DateTime.Now; any = true; } } if (!any) return;
        Store.Write("music-online.txt", kept.Values.Select(s => new[] { s.File, s.Title, s.Artist, s.Album, s.Secs.ToString(System.Globalization.CultureInfo.InvariantCulture), Store.D(s.Added), s.Pic, s.AlbumId, s.ArtistId, s.Page, (s.Lib ? "l" : "") + (s.Free ? "f" : "") + (s.Live ? "r" : "") })); Join();
    }
    bool Has(Song s) { Song k; return kept.TryGetValue(s.File, out k) && k.Lib; }
    // Asks off the screen's thread; null when there is no internet.
    void Ask_<T>(Func<T> get, Action<T> done) where T : class { if (Hits.Off && get.Target != null && App.Testing) { done(null); return; } U.Async(() => { try { return get(); } catch (System.Net.WebException) { return null; } catch (AggregateException) { return null; } }, done); }
    // A part of a page that arrives later. When none arrives, the page says so once.
    void Later<T>(StackPanel to, Func<T> get, Func<T, FrameworkElement> make) where T : class
    {
        var box = new ContentControl { Focusable = false, MinHeight = App.Testing && Hits.Off ? 0 : 250, Content = App.Testing && Hits.Off ? null : Gray() }; to.Children.Add(box); int t = ticket; Action ask = () => Ask_(get, r => { if (t != ticket) return; if (r == null) { if (!App.Testing && !to.Children.OfType<TextBlock>().Any(x => "off".Equals(x.Tag))) { var n = U.T("The catalog can't be reached. Check the internet connection; your own songs still play.", 13, false, "Text2", true); n.Tag = "off"; n.Margin = new Thickness(28, 0, 28, 12); to.Children.Insert(1, n); } box.Content = null; box.MinHeight = 0; return; } box.MinHeight = 0; box.Content = make(r); }); waits.Add(new KeyValuePair<FrameworkElement, Action>(box, ask)); Dispatcher.BeginInvoke((Action)Near, System.Windows.Threading.DispatcherPriority.Loaded);
    }
    // Parts of the page are asked for when they are about to be seen.
    readonly List<KeyValuePair<FrameworkElement, Action>> waits = new List<KeyValuePair<FrameworkElement, Action>>();
    void Near() { foreach (var w in waits.ToList()) { if (!w.Key.IsDescendantOf(this)) continue; double y = w.Key.TranslatePoint(new Point(), page).Y; if (y > page.ActualHeight + 1000) continue; waits.Remove(w); w.Value(); } }
    static FrameworkElement Gray() { var s = new StackPanel { Margin = new Thickness(28, 6, 0, 0), IsHitTestVisible = false }; s.Children.Add(U.Dyn(new Border { Width = 130, Height = 14, CornerRadius = new CornerRadius(7), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14) }, Border.BackgroundProperty, "Ctl")); var g = new StackPanel { Orientation = Orientation.Horizontal }; for (int i = 0; i < 6; i++) g.Children.Add(U.Dyn(new Border { Width = 150, Height = 150, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 20, 0) }, Border.BackgroundProperty, "Ctl")); s.Children.Add(g); return s; }
    static string Key_(string src, string name, string about) { return "n:" + src + Cut + name + Cut + about; }
    void Open(string key) { if (pick != null) trail.Push(pick); pick = key; Draw(); }
    void Back() { pick = trail.Count > 0 ? trail.Pop() : null; Draw(); }
    void OpenAlbum(Song s) { if (s.AlbumId != "") Open(Key_("album:" + s.AlbumId, s.Album, s.Artist)); else if (s.Online) { } else Go("Albums", "a:" + s.Album); }
    void OpenArtist(Song s) { if (s.ArtistId != "") Open(Key_("artist:" + s.ArtistId, s.Artist, "Artist")); else if (s.Free) Open(Key_("freefind:" + s.Artist, s.Artist, "Artist")); else if (!s.Online) Go("Artists", s.Artist); }
    FrameworkElement DiscTile(Disc d, double w) { var k = Key_("album:" + d.Id, d.Name, d.Artist); return Tile(d.Name, d.Artist, new Song { File = "http", Pic = d.Pic, Artist = d.Artist, Album = d.Name }, w, double.NaN, () => Open(k), ListMenu_(k)); }
    ContextMenu ListMenu_(string k) { Action<Action<List<Song>>> with = a => Ask_(() => Hits.Songs(k.Substring(2).Split(Cut)[0]), r => { if (r != null) { got[k] = r; a(r); } }); return K.Menu(K.Item("Play", () => with(l => Start_(l))), K.Item("Shuffle", () => with(Mixed)), K.Item("Add to Library", () => with(l => { Remember(l, true); Sides(); })), K.Item(pins.Contains(k) ? "Unpin" : "Pin", () => Pin(k))); }
    FrameworkElement Picked(string[] l, double w) { var k = Key_(l[3], l[1], l[2]); var b = Mix(l[1], l[2], null, w, () => Open(k), l[3]); b.ContextMenu = ListMenu_(k); return b; }
    FrameworkElement Station(Song s, List<Song> from, double w) { return Tile(s.Title, s.Artist, s, w, double.NaN, () => Start_(from, from.IndexOf(s)), Menu_(s)); }
    FrameworkElement BigDisc(Disc d) { return Big_("ALBUM", d.Name, d.Artist, new Song { File = "http", Pic = d.Pic, Artist = d.Artist, Album = d.Name }, () => Open(Key_("album:" + d.Id, d.Name, d.Artist))); }
    static IEnumerable<string[]> Group(string g) { return Hits.Lists.Where(l => l[0] == g); }

    // A list, an album or an artist from the catalog.
    FrameworkElement NetPage(string k)
    {
        List<Song> l; if (got.TryGetValue(k, out l)) return NetPage_(k, l); var p2 = k.Substring(2).Split(Cut); var wait = new StackPanel(); wait.Children.Add(Head(p2[1])); wait.Children.Add(X.Empty("Loading\u2026")); int t = ticket;
        Ask_(() => Hits.Songs(p2[0]), r => { if (r != null && r.Count > 0) got[k] = r; if (t != ticket) return; if (r == null || r.Count == 0) { var n = new StackPanel(); n.Children.Add(BackBar()); n.Children.Add(Nothing(p2[1], r == null ? "The catalog can't be reached.\n\nCheck the internet connection and try again." : "Nothing to play here in your country.")); page.Content = n; } else page.Content = NetPage_(k, r); }); return wait;
    }
    FrameworkElement BackBar() { var c = Caps(Tool(0xE76B, "Back", Back, 12)); c.HorizontalAlignment = HorizontalAlignment.Left; c.Margin = new Thickness(14, 10, 0, 0); return c; }
    FrameworkElement NetPage_(string k, List<Song> l)
    {
        var p2 = k.Substring(2).Split(Cut); if (!p2[0].StartsWith("artist:")) return AlbumPage(k, p2[1], l, null);
        var s = new StackPanel(); s.Children.Add(BackBar()); s.Children.Add(Head(p2[1])); var bs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(28, 0, 0, 14) }; bs.Children.Add(U.Btn("Play", () => Start_(l), true)); var sh = U.Btn("Shuffle", () => Mixed(l)); sh.Margin = new Thickness(8, 0, 0, 0); bs.Children.Add(sh); var pn = U.Btn(pins.Contains(k) ? "Unpin" : "Pin", () => Pin(k)); pn.Margin = new Thickness(8, 0, 0, 0); bs.Children.Add(pn); s.Children.Add(bs);
        s.Children.Add(Small("Top Songs", l.Take(48).ToList())); Later(s, () => Hits.Discs(p2[0]), d => d.Count == 0 ? null : Shelf("Albums", d.Select(x => DiscTile(x, 150)))); Later(s, () => Hits.Songs("movie:" + p2[1]), v => v.Count == 0 ? null : Shelf("Music Videos", v.Take(20).Select(x => Movie_(x, 210)))); return Scroll(s);
    }
    FrameworkElement Movie_(Song v, double w) { return Tile(v.Title, v.Artist, v, w, 8, () => { p.Pause(); Icon_(false); U.Open(Path.Combine(App.Dir, "QuickTime Player.exe"), "\"" + v.File + "\""); }, null); }
    FrameworkElement KindPage(int i)
    {
        var z = Hits.Kinds[i]; var s = new StackPanel(); s.Children.Add(BackBar()); s.Children.Add(Head(z[0])); Later(s, () => Hits.Songs(z[2]), l => Small("Top Songs", l)); Later(s, () => Hits.Discs(z[2]), d => Shelf("Top Albums", d.Select(x => DiscTile(x, 150)))); if (z[3] != "-") Later(s, () => Hits.Songs("free:" + z[3]), l => l.Count == 0 ? null : Small("Full Songs, Shared Free", l.Take(48).ToList()));
        Later(s, () => Hits.Songs("radio:tag=" + Uri.EscapeDataString(z[0].ToLowerInvariant())), l => l.Count == 0 ? null : Shelf(z[0] + " Radio", l.Take(20).Select(x => Station(x, l, 130)))); return Scroll(s);
    }

    // ---- The sidebar ----
    void Sides()
    {
        quiet = true; side.Items.Clear(); foreach (var v in new[] { new { g = 0xE721, n = "Search" }, new { g = 0xE80F, n = "Home" }, new { g = 0xF0E2, n = "New" }, new { g = 0xE93E, n = "Radio" }, new { g = 0xE768, n = Tv } }) side.Items.Add(SideRow(v.g, v.n)); side.Items.Add(SideHead("Library"));
        var arrow = U.Icon(pinsOpen ? 0xE70D : 0xE76C, 8); var ps = SideRow(0xE718, "Pins", "", arrow); ps.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; pinsOpen = !pinsOpen; Sides(); }; side.Items.Add(ps);
        if (pinsOpen) foreach (var x in pins) { var k = x; var t = k.Substring(2); if (k[0] == 'l') { var l = lists.FirstOrDefault(z => z.Id == t); if (l == null) continue; t = l.Name; } else if (k[0] == 'n') t = k.Split(Cut)[1]; var pi = SideRow(k[0] == 'l' ? 0xE93C : k[0] == 'r' ? 0xE77B : 0xE93C, t, "pin:" + k); pi.Padding = new Thickness(0); pi.Margin = new Thickness(14, 0, 0, 0); pi.ContextMenu = K.Menu(K.Item("Unpin", () => Pin(k))); var songs = Of(k); if (songs.Count > 0) { var b = new Border { Width = 20, Height = 20, Margin = new Thickness(0, 0, 8, 0) }; Cover(b, songs[0], 20); ((DockPanel)pi.Content).Children.RemoveAt(0); ((DockPanel)pi.Content).Children.Insert(0, b); } side.Items.Add(pi); }
        foreach (var v in new[] { new { g = 0xE823, n = "Recently Added" }, new { g = 0xE720, n = "Artists" }, new { g = 0xE93C, n = "Albums" }, new { g = 0xEC4F, n = "Songs" }, new { g = 0xE7F4, n = "Music Videos" }, new { g = 0xE77B, n = "Made for You" } }) side.Items.Add(SideRow(v.g, v.n));
        side.Items.Add(SideHead("Playlists")); side.Items.Add(SideRow(0xF0E2, "All Playlists")); side.Items.Add(SideRow(0xE728, "Favorite Songs"));
        foreach (var l in lists) { var x = l; var i = SideRow(0xE90B, l.Name, "list:" + l.Id); i.ContextMenu = ListMenu(x); side.Items.Add(i); } var add = SideRow(0xE710, "New Playlist", ""); add.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; NewList(null); }; side.Items.Add(add);
        side.SelectedItem = side.Items.OfType<ListBoxItem>().FirstOrDefault(i => (i.Tag as string) == view && view != ""); quiet = false;
    }
    ContextMenu ListMenu(PlayList l) { return K.Menu(K.Item("Play", () => Start_(Of("l:" + l.Id))), K.Item(pins.Contains("l:" + l.Id) ? "Unpin" : "Pin", () => Pin("l:" + l.Id)), K.Item("Rename\u2026", () => { var t = K.Field(l.Name, "Name"); Ask("Rename Playlist", "", "OK", () => { if (t.Text.Trim() == "") return; l.Name = t.Text.Trim(); Keep(); }, t); }), K.Item("Delete\u2026", () => Ask("Delete \"" + l.Name + "\"?", "The songs stay in your library.", "Delete", () => { lists.Remove(l); pins.Remove("l:" + l.Id); if (view == "list:" + l.Id) view = "All Playlists"; Keep(); }))); }
    void Keep() { Store.Write("music-playlists.txt", lists.Select(l => new[] { l.Id, l.Name }.Concat(l.Files).ToArray()).Concat(pins.Select(x => new[] { "pin", x }))); Sides(); Draw(); }
    void NewList(Song s) { var t = K.Field("", "Name"); Ask("New Playlist", "", "Create", () => { var l = new PlayList { Name = t.Text.Trim() == "" ? "Playlist" : t.Text.Trim() }; if (s != null) { l.Files.Add(s.File); Remember(new[] { s }); } lists.Add(l); view = "list:" + l.Id; pick = null; Keep(); }, t); }
    void Pin(string k) { if (!pins.Remove(k)) pins.Add(k); Keep(); }
    // The songs of something that can be pinned: an album (a:), an artist (r:) or a playlist (l:).
    List<Song> Of(string k)
    {
        List<Song> net; if (k[0] == 'n') return got.TryGetValue(k, out net) ? net : new List<Song>(); var n = k.Substring(2); if (k[0] == 'l') { var l = lists.FirstOrDefault(x => x.Id == n); if (l == null) return new List<Song>(); var map = Known().GroupBy(s => s.File, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase); return l.Files.Where(map.ContainsKey).Select(f => map[f]).ToList(); }
        return all.Where(s => (k[0] == 'r' ? s.Artist : s.Album) == n).OrderBy(s => s.Album, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.File, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    void Go(string v, string p2) { trail.Clear(); view = v; pick = p2; quiet = true; side.SelectedItem = side.Items.OfType<ListBoxItem>().FirstOrDefault(i => (i.Tag as string) == v); quiet = false; Draw(); }

    IEnumerable<string> Roots() { yield return Files.Folder(Environment.SpecialFolder.MyMusic); foreach (var f in Reg.Str(RegKey, "musicFolders").Split('|').Where(f => f != "")) yield return f; }
    void AddFolder() { using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Choose a folder of music" }) { if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; var v = Reg.Str(RegKey, "musicFolders"); Reg.Set(RegKey, "musicFolders", (v == "" ? "" : v + "|") + d.SelectedPath); Scan(); } }
    // Tags come from Windows (the same as Explorer shows); remembered in music.txt by file and time.
    public static Song Read(string f)
    {
        var s = new Song { File = f, Title = Path.GetFileNameWithoutExtension(f), Artist = "", Album = "", Added = File.GetCreationTime(f) };
        try { var sf = Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(f)); var m = Files.Wait(sf.Properties.GetMusicPropertiesAsync()); if (!string.IsNullOrWhiteSpace(m.Title)) s.Title = m.Title; s.Artist = m.Artist ?? ""; if (s.Artist == "" && m.AlbumArtist != null) s.Artist = m.AlbumArtist; s.Album = m.Album ?? ""; s.Secs = m.Duration.TotalSeconds; }
        catch (Exception) { }   // Untagged or unreadable: the file name stands in.
        if (s.Artist == "") s.Artist = "Unknown Artist"; if (s.Album == "") s.Album = Path.GetFileName(Path.GetDirectoryName(f)); return s;
    }
    void Scan()
    {
        looking = true; var roots = Roots().ToList();
        U.Async(() =>
        {
            var old = Store.Read("music.txt").Where(r => r.Length >= 7).ToDictionary(r => r[0] + "|" + r[6], r => r, StringComparer.OrdinalIgnoreCase); var o = new List<Song>();
            foreach (var f in roots.SelectMany(r => Files.Find(r, Files.Audio, true)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string stamp; try { stamp = File.GetLastWriteTimeUtc(f).Ticks.ToString(); } catch (IOException) { continue; } string[] r;
                if (old.TryGetValue(f + "|" + stamp, out r)) o.Add(new Song { File = f, Title = r[1], Artist = r[2], Album = r[3], Secs = X.Num(r[4]), Added = Store.D(r[5]) ?? DateTime.MinValue });
                else { var s = Read(f); o.Add(s); }
            }
            Store.Write("music.txt", o.Select(s => new[] { s.File, s.Title, s.Artist, s.Album, s.Secs.ToString(System.Globalization.CultureInfo.InvariantCulture), Store.D(s.Added), File.GetLastWriteTimeUtc(s.File).Ticks.ToString() })); return o;
        }, r => { looking = false; disk = r; Join(); Warm(); if (pick == null && view != "Search" && view != "Radio" && !view.StartsWith("pin:n:")) Draw(); });
    }

    // ---- Pictures of the songs ----
    static readonly Dictionary<string, ImageSource> covers = new Dictionary<string, ImageSource>();
    static readonly uint[] Tints = { 0xFF6482, 0x5E5CE6, 0x30B0C7, 0xFF9F0A, 0x32D74B, 0xBF5AF2, 0x0A84FF, 0xAC8E68 };
    void Cover(Border b, Song s, double size, double round = double.NaN)
    {
        b.CornerRadius = new CornerRadius(double.IsNaN(round) ? size > 60 ? 8 : 5 : round); bool net = s != null && s.Pic != ""; int px = size > 220 ? 600 : size > 60 ? 300 : 100; var key = s == null ? "" : net ? s.Pic + "|" + px : s.Artist + "|" + s.Album; int h = 0; foreach (var c in key) h = (h * 31 + c) & 0xFFFFFF; b.Background = s == null ? (Brush)U.B(0x8E8E93, 90) : new LinearGradientBrush(U.C(Tints[h % 8]), U.C(Tints[h / 8 % 8]), 45); bool call = s != null && s.Live; b.Child = new TextBlock { Text = call ? X.Initials(s.Title) : "\uEC4F", FontFamily = call ? new FontFamily("Segoe UI Variable Display, Segoe UI") : U.Icons, FontWeight = call ? FontWeights.Bold : FontWeights.Normal, FontSize = size * (call ? .36 : .42), Foreground = Brushes.White, Opacity = .85, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (s == null || (App.Testing && Hits.Off)) return; if (App.Testing) asked.Add(Tuple.Create(b, s.Title + " / " + s.Artist)); b.Tag = key; b.Uid = "";
        Action<ImageSource> put = i => { if (i == null) return; b.Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill }; RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality); b.Child = null; b.Uid = ""; };
        // Without a picture of its own: one of its kind. A station keeps its name on it.
        Action other = () => U.Async(() => (ImageSource)Kind_(s), i => { if (i == null || !key.Equals(b.Tag) || b.Background is ImageBrush) return; put(i); b.Uid = "kind"; if (call && size > 100) b.Child = new TextBlock { Text = s.Title, FontSize = size > 160 ? 17 : 14, FontWeight = FontWeights.Bold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = size * .6, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(10, 0, 8, 9) }; }, e => { });
        if (s.Online && !net) { other(); return; } if (net && (s.Live || s.Free) && !covers.ContainsKey(key)) other();   // Their own servers can take long: meanwhile the picture of the kind.
        ImageSource got; if (covers.TryGetValue(key, out got)) { if (got == null) other(); else put(got); return; } int tries = 0; Action ask = null; ask = () => { if (key.Equals(b.Tag)) U.Async(() => (ImageSource)Pic_(s, px), i => { if (i != null || !net) covers[key] = i; if (key.Equals(b.Tag)) put(i); if (i == null) other(); if (i == null && net && !s.Live) Again(ref tries, ask); }, e => other()); }; ask();
    }
    static readonly List<Tuple<Border, string>> asked = new List<Tuple<Border, string>>();   // The self-check looks which stayed empty.
    static System.Windows.Media.Imaging.BitmapSource Kind_(Song s) { try { var k = Hits.Kin(s); var i = k.Key == "" ? null : Fetch(k.Key, 300); return i == null ? null : (System.Windows.Media.Imaging.BitmapSource)Wash(i, U.C(k.Value)); } catch (System.Net.WebException) { return null; } }
    static System.Windows.Media.Imaging.BitmapSource Fetch(string pic, int px) { try { return Hits.Picture(pic, px); } catch (System.Net.WebException) { return null; } catch (Exception e) { if (e is NotSupportedException || e is FileFormatException || e is System.Runtime.InteropServices.COMException || e is ArgumentException) return null; throw; } }   // Some stations have pictures that can't be read.
    static System.Windows.Media.Imaging.BitmapSource Pic_(Song s, int px) { if (s.Pic != "") return Fetch(s.Pic, px); if (s.Online) return null; try { return Inside(s.File); } catch (FileNotFoundException) { return null; } }
    // The picture kept in the file, as Windows reads it; null when it has none.
    static System.Windows.Media.Imaging.BitmapSource Inside(string f)
    {
        var sf = Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(f)); var t = Files.Wait(sf.GetThumbnailAsync(Files.Video.Contains(Path.GetExtension(f).ToLowerInvariant()) ? Windows.Storage.FileProperties.ThumbnailMode.VideosView : Windows.Storage.FileProperties.ThumbnailMode.MusicView, 300)); if (t == null) return null;
        using (t) { if (t.Type != Windows.Storage.FileProperties.ThumbnailType.Image) return null; var r = new Windows.Storage.Streams.DataReader(t.GetInputStreamAt(0)); var op = r.LoadAsync((uint)t.Size); while (op.Status == Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(3); var b = new byte[t.Size]; r.ReadBytes(b); var i = new System.Windows.Media.Imaging.BitmapImage(); i.BeginInit(); i.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; i.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreColorProfile; i.StreamSource = new MemoryStream(b); i.EndInit(); i.Freeze(); return i; }
    }

    // ---- Pages ----
    static TextBlock Head(string t) { var h = U.T(t, 28, true); h.Margin = new Thickness(28, 40, 28, 10); h.TextTrimming = TextTrimming.CharacterEllipsis; return h; }
    FrameworkElement Scroll(StackPanel s) { s.Margin = new Thickness(0, 0, 0, End); return Watch(X.Scroll(s)); }
    FrameworkElement Watch(FrameworkElement sv) { sv.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((o, e) => { if (e.OriginalSource == sv && waits.Count > 0) Near(); })); return sv; }
    // An album or a playlist colors the whole window after its picture, as on macOS.
    static readonly string[] Painted = { "Text", "Text2", "Line", "Edge", "Ctl", "Sel", "SelText", "Accent", "Caps", "Press", "Track" };
    Color? tint; protected override void Themed() { if (tint != null) Paint_(tint); }
    void Paint_(Color? c)
    {
        tint = c;
        foreach (var k in Painted) page.Resources.Remove(k); Resources.Remove("SideBg"); if (c == null) return; var side_ = Dress(page.Resources, paper, c.Value); if (!IsLight) side_ = ((SolidColorBrush)paper.Background).Color; side_.A = U.Film; Resources["SideBg"] = new SolidColorBrush(side_);
    }
    static Color Dress(ResourceDictionary to, Border back, Color x)
    {
         double l = Math.Max(1, .299 * x.R + .587 * x.G + .114 * x.B), dark = Math.Min(1, 46 / l); Func<double, double, Color> mix = (k, w) => Color.FromRgb((byte)(x.R * k + (255 - x.R * k) * w), (byte)(x.G * k + (255 - x.G * k) * w), (byte)(x.B * k + (255 - x.B * k) * w));
        back.Background = new SolidColorBrush(mix(dark, 0)); to["Text"] = to["SelText"] = Brushes.White; to["Accent"] = new SolidColorBrush(mix(Math.Min(1, 130 / l), .35)); to["Text2"] = new SolidColorBrush(mix(dark, .62)); to["Line"] = to["Edge"] = U.B(0xFFFFFF, 34); to["Ctl"] = to["Track"] = to["Press"] = U.B(0xFFFFFF, 36); to["Sel"] = U.B(0xFFFFFF, 40); to["Caps"] = new SolidColorBrush(mix(Math.Min(1, 90 / l), .25)); return mix(Math.Min(1, 120 / l), .5);
    }
    Border paper = new Border(); readonly Dictionary<string, Color> tones = new Dictionary<string, Color>();
    void Tone(Song s, Border at)
    {
        int h = 0; var key = s.Pic != "" ? s.Pic : s.Artist + "|" + s.Album; foreach (var ch in key) h = (h * 31 + ch) & 0xFFFFFF; Color c; if (tones.TryGetValue(key, out c)) { Paint_(c); return; } Paint_(U.C(Tints[h % 8])); if (App.Testing && Hits.Off) return;
        U.Async(() => Avg(Pic_(s, 100) ?? Kind_(s)), v => { if (v == null) return; tones[key] = v.Value; if (paper == at && page.Content == at) Paint_(v); }, e => { });
    }
    static Color? Avg(System.Windows.Media.Imaging.BitmapSource i)
    {
        if (i == null) return null; var t = new System.Windows.Media.Imaging.FormatConvertedBitmap(new System.Windows.Media.Imaging.TransformedBitmap(i, new ScaleTransform(24.0 / i.PixelWidth, 24.0 / i.PixelHeight)), PixelFormats.Bgr32, null, 0); int w = t.PixelWidth, n = w * t.PixelHeight; var p8 = new byte[n * 4]; t.CopyPixels(p8, w * 4, 0); double r = 0, g = 0, b = 0, m = 0; for (int k = 0; k < n * 4; k += 4) { double q = 8 + Math.Max(p8[k], Math.Max(p8[k + 1], p8[k + 2])) - Math.Min(p8[k], Math.Min(p8[k + 1], p8[k + 2])); b += p8[k] * q; g += p8[k + 1] * q; r += p8[k + 2] * q; m += q; } return Color.FromRgb((byte)(r / m), (byte)(g / m), (byte)(b / m));
    }
    // Five stars to click; the same star again takes the rating away.
    readonly Dictionary<string, int> stars = Store.Read("music-ratings.txt").GroupBy(r => r[0]).ToDictionary(g => g.Key, g => (int)X.Num(Store.At(g.Last(), 1)));
    FrameworkElement Stars(string key, string name, double size)
    {
        var t = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand }; Action show = () => { int n; stars.TryGetValue(key, out n); for (int i = 0; i < 5; i++) { var x = (TextBlock)t.Children[i]; x.Text = i < n ? "\uE735" : "\uE734"; x.Opacity = i < n ? 1 : .55; } AutomationProperties.SetName(t, name + ", " + n + " of 5 stars"); };
        for (int i = 0; i < 5; i++) { int k = i + 1; var x = U.Icon(0xE734, size, "Accent"); x.Margin = new Thickness(0, 0, 2, 0); x.MouseLeftButtonDown += (s, e) => { int n; stars.TryGetValue(key, out n); if (n == k) stars.Remove(key); else stars[key] = k; Store.Write("music-ratings.txt", stars.Select(z => new[] { z.Key, z.Value.ToString() })); show(); e.Handled = true; }; t.Children.Add(x); } show(); return t;
    }
    void Draw()
    {
        ticket++; waits.Clear(); Paint_(null); list = null; results = null; hole = null; var parent = searchBox.Parent as Panel; if (parent != null) parent.Children.Remove(searchBox); if (view == Tv && pick == null) { page.Content = TubePage(); return; }
        if (pick != null && pick[0] == 'n' && pick[1] == ':') { page.Content = NetPage(pick); return; } if (pick != null && pick.StartsWith("g:")) { page.Content = KindPage(int.Parse(pick.Substring(2))); return; } if (view.StartsWith("pin:")) { var k = view.Substring(4); page.Content = k[0] == 'n' ? NetPage(k) : Detail(k); return; } if (view.StartsWith("list:")) { page.Content = Detail("l:" + view.Substring(5)); return; } if (pick != null && view != "Artists") { page.Content = Detail(pick); return; }
        if (all.Count == 0 && new[] { "Songs", "Artists", "Albums", "Recently Added" }.Contains(view)) { var e = new StackPanel(); e.Children.Add(Head(view)); e.Children.Add(X.Empty(looking ? "Looking for music\u2026" : "Your library is empty.\n\nAdd songs from Home, New or Search with Add to Library, or put songs in the Music folder.")); if (!looking) { var b = U.Btn("Add Folder\u2026", AddFolder, true); b.HorizontalAlignment = HorizontalAlignment.Center; e.Children.Add(b); } page.Content = e; return; }
        var newest = all.OrderByDescending(s => s.Added).ToList();
        if (view == "Songs") page.Content = SongPage("Songs", all.OrderBy(s => sortBy == 1 ? s.Artist : sortBy == 2 ? s.Album : s.Title, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.Title, StringComparer.CurrentCultureIgnoreCase).ToList(), true);
        else if (view == "Favorite Songs") page.Content = Known().Any(s => favs.Contains(s.File)) ? SongPage(view, Known().Where(s => favs.Contains(s.File)).OrderBy(s => s.Title, StringComparer.CurrentCultureIgnoreCase).ToList(), false) : Nothing(view, "No favorite songs yet.\n\nOpen the \u2022\u2022\u2022 menu of a song and choose Favorite.");
        else if (view == "Artists") page.Content = Artists(); else if (view == "Albums") page.Content = Grid_("Albums", Albums(all.OrderBy(s => s.Album, StringComparer.CurrentCultureIgnoreCase)));
        else if (view == "Recently Added") page.Content = Grid_(view, Albums(newest).Take(60)); else if (view == "Search") Search_(); else if (view == "Music Videos") Videos();
        else if (view == "All Playlists")
        {
            var s = new StackPanel(); s.Children.Add(Head(view)); if (lists.Count > 0) { var w = new WrapPanel { Margin = new Thickness(18, 0, 18, 0) }; foreach (var l in lists) w.Children.Add(Card("l:" + l.Id, l.Name, l.Files.Count + (l.Files.Count == 1 ? " song" : " songs"), 160)); s.Children.Add(w); }
            foreach (var g in Hits.Lists.Select(l => l[0]).Distinct()) { var h = U.T(g, 15, true); h.Margin = new Thickness(28, 6, 0, 8); s.Children.Add(h); var w = new WrapPanel { Margin = new Thickness(18, 0, 18, 0) }; foreach (var l in Group(g)) w.Children.Add(Picked(l, 160)); s.Children.Add(w); } page.Content = Scroll(s);
        }
        else if (view == "Home")
        {
            var s = new StackPanel(); s.Children.Add(Head("Home")); var last = Known().Where(x => plays.ContainsKey(x.File)).OrderByDescending(x => plays[x.File].Last).Take(24).ToList(); string cc = Hits.Land;
            s.Children.Add(Shelf("Top Picks for You", Mixes().Take(4).Select(m => Mix(m.Item1, m.Item2, m.Item3, 220)).Concat(Group("Indonesia").Take(6).Concat(Group("Moods").Take(4)).Select(l => Picked(l, 220)))));
            if (last.Count > 0) s.Children.Add(Shelf("Recently Played", last.Select(x => Station(x, last, 150)))); if (all.Count > 0) s.Children.Add(Shelf("Recently Added", Albums(newest).Take(20).Select(k => Card(k, k.Substring(2), Of(k)[0].Artist, 150))));
            Later(s, () => Hits.Songs("top:" + cc), l => Small("Top Songs", l)); Later(s, () => Hits.Discs("top:" + cc), d => Shelf("Popular Albums", d.Take(30).Select(x => DiscTile(x, 150)))); Later(s, () => Hits.Songs("free:"), l => Small("Full Songs, Shared Free by Their Artists", l.Take(60).ToList()));
            s.Children.Add(Shelf("Made in Indonesia", Group("Indonesia").Skip(6).Select(l => Picked(l, 170)))); s.Children.Add(Shelf("For Every Mood", Group("Moods").Skip(4).Select(l => Picked(l, 170)))); s.Children.Add(Shelf("Through the Decades", Group("Decades").Select(l => Picked(l, 170)))); s.Children.Add(Shelf("Full-Length Playlists", Group("Full songs").Select(l => Picked(l, 170)))); s.Children.Add(Shelf("Around the World", Group("Around the world").Select(l => Picked(l, 170)))); page.Content = Scroll(s);
        }
        else if (view == "New")
        {
            var s = new StackPanel(); s.Children.Add(Head("New")); string cc = Hits.Land; if (Hits.Off) { if (all.Count > 0) { s.Children.Add(Shelf(null, Albums(newest).Take(8).Select(k => Big(k)))); s.Children.Add(Small("Best New Songs", newest.Take(24).ToList())); } }
            Later(s, () => Hits.Discs("top:" + cc), d => Shelf(null, d.Take(12).Select(x => BigDisc(x)))); Later(s, () => Hits.Songs("top:us"), l => Small("Best New Songs", l)); Later(s, () => Hits.Songs("top:" + cc), l => Small("Hits in Your Country", l)); Later(s, () => Hits.Discs("top:us"), d => Shelf("New This Week", d.Select(x => DiscTile(x, 150))));
            foreach (var g in new[] { "Pop:14", "K-Pop:51", "Hip-Hop:18", "Rock:21", "R&B:15", "Dance:17", "Electronic:7", "Latin:12", "Country:6", "Jazz:11", "Anime:29", "Soundtracks:16" }) { var x = g.Split(':'); Later(s, () => Hits.Songs("genre:" + x[1]), l => Small(x[0], l.Take(48).ToList())); } s.Children.Add(Shelf("City Charts", Group("Around the world").Select(l => Picked(l, 170)))); page.Content = Scroll(s);
        }
        else if (view == "Radio")
        {
            var s = new StackPanel(); s.Children.Add(Head("Radio")); foreach (var g in new[] { "Live Now:countrycode=" + cc_(), "Around the World:", "Pop:tag=pop", "Dangdut & Koplo:tag=dangdut", "Jazz:tag=jazz", "Classical:tag=classical", "Lo-Fi & Chill:tag=chillout", "Rock:tag=rock", "Dance:tag=dance", "80s:tag=80s", "90s:tag=90s", "K-Pop:tag=kpop", "Quran & Religi:tag=quran", "News & Talk:tag=news" }) { int c = g.IndexOf(':'); string n = g.Substring(0, c), q = g.Substring(c + 1); Later(s, () => Hits.Songs("radio:" + q), l => l.Count == 0 ? null : Shelf(n, l.Select(x => Station(x, l, n == "Live Now" ? 180 : 140)))); }
            if (all.Count > 0) { s.Children.Add(Shelf("Your Stations", Mixes().Select(m => Mix(m.Item1.Replace(" Mix", " Station"), m.Item2, m.Item3, 220)))); s.Children.Add(Shelf("Artist Stations", all.GroupBy(x => x.Artist).OrderByDescending(g => g.Count()).Take(24).Select(g => { var songs = g.ToList(); return Tile(g.Key, "Station", songs[0], 150, 75, () => Mixed(songs), null); }))); } page.Content = Scroll(s);
        }
        else if (view == "Made for You") { var s = new StackPanel(); s.Children.Add(Head(view)); var w = new WrapPanel { Margin = new Thickness(18, 0, 18, 0) }; foreach (var m in Mixes()) w.Children.Add(Mix(m.Item1, m.Item2, m.Item3, 220)); foreach (var l in Group("Indonesia").Concat(Group("Moods")).Concat(Group("Decades"))) w.Children.Add(Picked(l, 220)); s.Children.Add(w); page.Content = Scroll(s); }
    }
    static string cc_() { return Hits.Land.ToUpperInvariant(); }
    FrameworkElement Nothing(string h, string t) { var s = new StackPanel(); s.Children.Add(Head(h)); s.Children.Add(X.Empty(t)); return s; }
    static IEnumerable<string> Albums(IEnumerable<Song> s) { return s.Select(x => "a:" + x.Album).Distinct(); }
    FrameworkElement Grid_(string h, IEnumerable<string> keys)
    {
        // Rows of covers, made as they come on screen.
        var ks = keys.ToList(); var d = new DockPanel(); var hd = Head(h); DockPanel.SetDock(hd, System.Windows.Controls.Dock.Top); d.Children.Add(hd); var r = new Rows((i, o) => { i.Focusable = false; i.Background = Brushes.Transparent; i.Height = double.NaN; var w = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var k in (string[])o) w.Children.Add(Card(k, k.Substring(2), Of(k)[0].Artist, 160)); i.Content = w; i.Template = Plain_; }) { Padding = new Thickness(18, 0, 10, 0) }; d.Children.Add(r); int was = 0;
        r.SizeChanged += (s, e) => { int n = Math.Max(1, (int)((r.ActualWidth - 30) / 180)); if (n == was) return; was = n; var rows = ks.Select((k, i) => new { k, i }).GroupBy(x => x.i / n).Select(g => (object)g.Select(x => x.k).ToArray()).ToList(); rows.Add(new string[0]); r.ItemsSource = rows; }; r.PreviewMouseLeftButtonDown += (s, e) => { }; return d;
    }
    static readonly ControlTemplate Plain_ = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate TargetType='ListBoxItem' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><ContentPresenter/></ControlTemplate>");
    FrameworkElement Tile(string name, string under, Song pic, double w, double round, Action go, ContextMenu m)
    {
        var s = new StackPanel { Width = w }; var c = new Border { Width = w, Height = w }; Cover(c, pic, w, round); s.Children.Add(c); var t = U.T(name, 13); t.Margin = new Thickness(0, 7, 0, 0); t.TextTrimming = TextTrimming.CharacterEllipsis; var u = U.T(under, 12, false, "Text2"); u.TextTrimming = TextTrimming.CharacterEllipsis; if (round > 20) t.HorizontalAlignment = u.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(t); s.Children.Add(u); var b = K.Bare(s, name, go); b.Margin = new Thickness(10, 0, 10, 18); b.VerticalAlignment = VerticalAlignment.Top; b.ContextMenu = m; return b;
    }
    FrameworkElement Card(string k, string name, string under, double w) { var of = Of(k); return Tile(name, under, of.FirstOrDefault() ?? new Song { File = "http", Title = name, Artist = "", Album = "" }, w, double.NaN, () => { if (k[0] == 'l') Go("list:" + k.Substring(2), null); else { pick = k; Draw(); } }, K.Menu(K.Item("Play", () => Start_(Of(k))), K.Item("Shuffle", () => Mixed(Of(k))), K.Item(pins.Contains(k) ? "Unpin" : "Pin", () => Pin(k)))); }
    FrameworkElement Big(string k) { var f = Of(k)[0]; return Big_("NEW ALBUM", f.Album, f.Artist, f, () => { pick = k; Draw(); }); }
    FrameworkElement Big_(string kind, string name, string who, Song pic, Action go)
    {
        var s = new StackPanel { Width = 250 }; s.Children.Add(U.T(kind, 10, true, "Text2")); var t = U.T(name, 15); t.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(t); var a = U.T(who, 14, false, "Text2"); a.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(a); var c = new Border { Width = 250, Height = 165, Margin = new Thickness(0, 8, 0, 0) }; Cover(c, pic, 250, 8); s.Children.Add(c); var b = K.Bare(s, name, go); b.Margin = new Thickness(10, 0, 8, 14); return b;
    }
    // A heading with a row of cards that moves sideways.
    FrameworkElement Shelf(string h, IEnumerable<FrameworkElement> cards)
    {
        var s = new StackPanel(); var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 0, 18, 0) }; var rest = cards.GetEnumerator(); Action<int> add = n => { while (n-- > 0 && rest.MoveNext()) row.Children.Add(rest.Current); }; add(every ? 500 : 8); var sv = new ScrollViewer { Content = row, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        sv.PreviewMouseWheel += (o, e) => { e.Handled = true; if (Keyboard.Modifiers == ModifierKeys.Shift) sv.ScrollToHorizontalOffset(sv.HorizontalOffset - e.Delta); else ((UIElement)sv.Parent).RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent }); };
        // More cards are made only as they come near.
        sv.ScrollChanged += (o, e) => { if (sv.HorizontalOffset + sv.ViewportWidth * 2 > sv.ExtentWidth) add(4); };
        if (h != null) { var d = new DockPanel { Margin = new Thickness(28, 4, 22, 8) }; var r = Tool(0xE76C, "More of " + h, () => sv.ScrollToHorizontalOffset(sv.HorizontalOffset + sv.ViewportWidth * .8), 11); var l = Tool(0xE76B, "Back", () => sv.ScrollToHorizontalOffset(sv.HorizontalOffset - sv.ViewportWidth * .8), 11); DockPanel.SetDock(r, System.Windows.Controls.Dock.Right); DockPanel.SetDock(l, System.Windows.Controls.Dock.Right); d.Children.Add(r); d.Children.Add(l); d.Children.Add(U.T(h, 15, true)); s.Children.Add(d); sv.ScrollChanged += (o, e) => r.Visibility = l.Visibility = sv.ScrollableWidth > 0 ? Visibility.Visible : Visibility.Hidden; }
        s.Children.Add(sv); return s;
    }
    // Songs four high in columns, as under Best New Songs.
    FrameworkElement Small(string h, List<Song> songs)
    {
        return Shelf(h, songs.Select((x, i) => new { x, i }).GroupBy(z => z.i / 4).Select(g => { var c = new StackPanel { Width = 256, Margin = new Thickness(10, 0, 8, 10) }; foreach (var z in g) c.Children.Add(Line_(z.x, songs)); return (FrameworkElement)c; }));
    }
    FrameworkElement Line_(Song s, List<Song> from)
    {
        var d = new DockPanel { Height = 47, Background = Brushes.Transparent }; var c = new Border { Width = 40, Height = 40, Margin = new Thickness(0, 0, 10, 0) }; Cover(c, s, 40); d.Children.Add(c); Button m = null; m = Tool(0xE712, "More about " + s.Title, () => K.Drop(m, Menu_(s)), 13); DockPanel.SetDock(m, System.Windows.Controls.Dock.Right); d.Children.Add(m); var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var a = U.T(s.Title); a.TextTrimming = TextTrimming.CharacterEllipsis; var b = U.T(s.Artist, 12, false, "Text2"); b.TextTrimming = TextTrimming.CharacterEllipsis; t.Children.Add(a); t.Children.Add(b); d.Children.Add(U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 0, 1), Child = t }, Border.BorderBrushProperty, "Line"));
        d.MouseLeftButtonDown += (o, e) => { if (e.ClickCount == 2) Start_(from, from.IndexOf(s)); }; d.ContextMenu = Menu_(s); AutomationProperties.SetName(d, s.Title + ", " + s.Artist); return d;
    }
    // Mixes from what is in the library and how often it was played.
    List<Tuple<string, string, List<Song>>> Mixes()
    {
        var o = new List<Tuple<string, string, List<Song>>>(); Action<string, string, IEnumerable<Song>> add = (n, w, s) => { var l = s.Take(50).ToList(); if (l.Count > 0) o.Add(Tuple.Create(n, w, l)); }; Func<Song, int> cnt = s => plays.ContainsKey(s.File) ? plays[s.File].Count : 0;
        add("Favorites Mix", "Songs you marked as favorites", all.Where(s => favs.Contains(s.File))); add("Heavy Rotation Mix", "The songs you play most", all.Where(s => cnt(s) > 0).OrderByDescending(cnt)); add("New Music Mix", "The newest songs in your library", all.OrderByDescending(s => s.Added)); add("Discovery Mix", "Songs you haven't played yet", all.Where(s => cnt(s) == 0).OrderBy(s => (s.File.GetHashCode() ^ DateTime.Today.DayOfYear * 7919) & 0x7FFFFFFF)); return o;
    }
    FrameworkElement Mix(string name, string about, List<Song> songs, double w, Action go = null, string src = null)
    {
        int h = 0; foreach (var ch in name) h = (h * 31 + ch) & 0xFFFFFF; var g = new Grid { Width = w, Height = w }; var c = new Border { CornerRadius = new CornerRadius(10), Background = new LinearGradientBrush(U.C(Tints[h % 8]), U.C(Tints[(h + 3) % 8]), 60) }; g.Children.Add(c); var pic = new Border { CornerRadius = new CornerRadius(10) }; g.Children.Add(pic); var dim = new Border { CornerRadius = new CornerRadius(10), Visibility = Visibility.Collapsed, Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(190, 0, 0, 0), 0), new GradientStop(Color.FromArgb(70, 0, 0, 0), .5), new GradientStop(Color.FromArgb(200, 0, 0, 0), 1) }, 90) }; g.Children.Add(dim); Faces(g, pic, dim, songs, src);
        var t = new StackPanel { Margin = new Thickness(16) }; t.Children.Add(new TextBlock { Text = name, FontSize = w < 200 ? 18 : 22, FontWeight = FontWeights.Bold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap }); g.Children.Add(t); g.Children.Add(new TextBlock { Text = about, FontSize = 12, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(16) }); var b = K.Bare(g, name, go ?? (() => Mixed(songs))); if (go == null) b.ToolTip = "Play " + name; b.Margin = new Thickness(10, 0, 8, 18); return b;
    }
    // A picture that didn't come is asked for again: after 5, 10, 20 and 40 seconds.
    static void Again(ref int tries, Action ask) { if (++tries > 4) return; var w = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5 * (1 << tries)) }; w.Tick += (s, e) => { w.Stop(); ask(); }; w.Start(); }
    // The covers of what is in a mix, four in a square; one when there are fewer. Asked for when the card is about to be seen.
    void Faces(FrameworkElement at, Border pic, Border dim, List<Song> songs, string src)
    {
        if (App.Testing && Hits.Off) return; if (App.Testing) asked.Add(Tuple.Create(pic, src ?? "mix")); var key = "mix|" + (src ?? string.Join("|", songs.Take(12).Select(s => s.File))); Action<ImageSource> put = i => { if (i == null) return; pic.Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); dim.Visibility = Visibility.Visible; };
        ImageSource have; if (covers.TryGetValue(key, out have)) { put(have); return; }
        int tries = 0, t = ticket; Action ask = null; ask = () => Hits.Card(() =>
        {
            var i = Card_(songs, src); if (i != null && src != null) Hits.Keep(src, i);
            Dispatcher.BeginInvoke((Action)(() => { if (covers.ContainsKey(key)) return; if (i != null) { covers[key] = i; put(i); pic.Uid = ""; } else if (src != null && t == ticket) Again(ref tries, ask); }));
        });
        // The kept picture at once; without one the picture of its kind until its own is there.
        Action kin = () => U.Async(() => (ImageSource)Kind_(songs != null && songs.Count > 0 ? songs[0] : new Song { File = "http", Title = src ?? "", Artist = "", Album = "" }), i => { if (i == null || covers.ContainsKey(key)) return; put(i); pic.Uid = "kind"; }, e => { });
        Action first = () => { if (src == null) { kin(); ask(); return; } U.Async(() => (ImageSource)Hits.Kept(src), i => { if (i != null) { covers[key] = i; put(i); if (Hits.Old(src)) ask(); } else { kin(); ask(); } }, e => ask()); };
        waits.Add(new KeyValuePair<FrameworkElement, Action>(at, first)); Dispatcher.BeginInvoke((Action)Near, System.Windows.Threading.DispatcherPriority.Loaded);
    }
    // The first four pictures at the same time; more only when one of them is missing.
    static System.Windows.Media.Imaging.BitmapSource Card_(List<Song> songs, string src)
    {
        var l = (src == null ? songs : Hits.Faces(src)).GroupBy(s => s.Pic != "" ? s.Pic : s.Artist + "|" + s.Album).Select(g => g.First()).Take(12).ToList(); var o = l.Take(4).AsParallel().AsOrdered().WithDegreeOfParallelism(4).WithExecutionMode(ParallelExecutionMode.ForceParallelism).Select(s => Pic_(s, 300)).Where(x => x != null).ToList(); if (o.Count < 4) o.AddRange(l.Skip(4).Select(s => Pic_(s, 300)).Where(x => x != null).Take(4 - o.Count)); return Four(o);
    }
    // Soon after the start the cards that were never seen get their pictures too.
    static bool warm;
    static void Warm() { if (warm || App.Testing) return; warm = true; U.Async(() => { System.Threading.Thread.Sleep(3000); return Hits.Lists.Select(x => x[3]).Distinct().Where(x => !Hits.Has(x) && (Art.Of.ContainsKey(x) || x.StartsWith("free:") || x.StartsWith("top:"))).Reverse().ToList(); }, l => { foreach (var x in l) { var src = x; Hits.Card(() => { if (Hits.Has(src)) return; var i = Card_(null, src); if (i != null) Hits.Keep(src, i); }); } }, e => { }); }
    static System.Windows.Media.Imaging.BitmapSource Four(List<System.Windows.Media.Imaging.BitmapSource> l)
    {
        if (l.Count == 0) return null; if (l.Count < 4) return l[0]; const int n = 220; var all4 = new byte[n * 2 * n * 2 * 4];
        for (int k = 0; k < 4; k++) { int w = l[k].PixelWidth, h = l[k].PixelHeight, side = Math.Min(w, h); var sq = new System.Windows.Media.Imaging.CroppedBitmap(l[k], new Int32Rect((w - side) / 2, (h - side) / 2, side, side)); var f = new System.Windows.Media.Imaging.FormatConvertedBitmap(new System.Windows.Media.Imaging.TransformedBitmap(sq, new ScaleTransform((n + .5) / side, (n + .5) / side)), PixelFormats.Bgr32, null, 0); int fw = Math.Min(n, f.PixelWidth), fh = Math.Min(n, f.PixelHeight); f.CopyPixels(new Int32Rect(0, 0, fw, fh), all4, n * 8, (k / 2 * n * n * 2 + k % 2 * n) * 4); }
        var o = System.Windows.Media.Imaging.BitmapSource.Create(n * 2, n * 2, 96, 96, PixelFormats.Bgr32, null, all4, n * 8); o.Freeze(); return o;
    }
    FrameworkElement Artists()
    {
        var names = all.Select(s => s.Artist).Distinct().OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase).ToList(); if (pick == null || !names.Contains(pick)) pick = names[0]; var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) }); g.ColumnDefinitions.Add(new ColumnDefinition());
        var l = new Rows((i, o) => { var n = (string)o; var d = new DockPanel(); var c = new Border { Width = 32, Height = 32, Margin = new Thickness(0, 0, 9, 0) }; Cover(c, n == "" ? null : all.First(s => s.Artist == n), 32, 16); if (n == "") c.Visibility = Visibility.Hidden; d.Children.Add(c); d.Children.Add(new TextBlock { Text = n, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }); i.Content = d; i.Height = n == "" ? End : 42; i.IsEnabled = n != ""; AutomationProperties.SetName(i, n); }) { Padding = new Thickness(8, 40, 8, 0) }; l.ItemsSource = names.Concat(new[] { "" }).ToList(); l.SelectedItem = pick;
        g.Children.Add(U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = l }, Border.BorderBrushProperty, "Line")); var right = new ContentControl { Focusable = false }; Grid.SetColumn(right, 1); g.Children.Add(right); Action fill = () => right.Content = Detail("r:" + pick); l.SelectionChanged += (s, e) => { var n = l.SelectedItem as string; if (string.IsNullOrEmpty(n)) return; pick = n; fill(); }; fill(); return g;
    }
    // An album, an artist or a playlist: its picture, Play and Shuffle, then its songs.
    FrameworkElement Detail(string k)
    {
        var songs = Of(k); PlayList pl = k[0] == 'l' ? lists.FirstOrDefault(l => l.Id == k.Substring(2)) : null; var name = pl != null ? pl.Name : k.Substring(2); if (songs.Count == 0) return Nothing(name, "No songs here yet.\n\nOpen the \u2022\u2022\u2022 menu of a song and choose Add to Playlist."); if (k[0] != 'r') return AlbumPage(k, name, songs, pl);
        var h = new DockPanel { Margin = new Thickness(28, 36, 28, 14) }; var t = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        var nm = U.T(name, 26, true, "Text", true); t.Children.Add(nm); var cnt = U.T(songs.Count + (songs.Count == 1 ? " song, " : " songs, ") + Long(songs.Sum(s => s.Secs)), 12, false, "Text2"); cnt.Margin = new Thickness(0, 4, 0, 10); t.Children.Add(cnt);
        var bs = new StackPanel { Orientation = Orientation.Horizontal }; Action<int, string, Action> btn = (g, w, a) => { var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 14, 0) }; var ic = U.Icon(g, 11, "Accent"); ic.Margin = new Thickness(0, 1, 7, 0); sp.Children.Add(ic); sp.Children.Add(U.T(w, 13, true, "Accent")); var cp = Caps(K.Bare(sp, w, a)); cp.Margin = new Thickness(0, 0, 8, 0); bs.Children.Add(cp); }; btn(0xE768, "Play", () => Start_(songs)); btn(0xE8B1, "Shuffle", () => Mixed(songs)); Button m = null; m = Tool(0xE712, "More", () => K.Drop(m, pl != null ? ListMenu(pl) : K.Menu(K.Item(pins.Contains(k) ? "Unpin" : "Pin", () => Pin(k)), K.Item("Play Next", () => Later_(songs, true)), K.Item("Add to Queue", () => Later_(songs, false))))); bs.Children.Add(Caps(m)); t.Children.Add(bs); h.Children.Add(t);
        return SongPage(null, songs, false, h, pl);
    }
    static string Long(double secs) { var t = TimeSpan.FromSeconds(secs); return t.TotalHours >= 1 ? (int)t.TotalHours + (t.TotalHours >= 2 ? " hours " : " hour ") + t.Minutes + " min" : Math.Max(1, (int)Math.Round(t.TotalMinutes)) + (t.TotalMinutes < 1.5 ? " minute" : " minutes"); }

    // The table of songs. Columns share the width like the page does.
    static Grid Cells() { var g = new Grid(); foreach (var w in new[] { new GridLength(26), new GridLength(5, GridUnitType.Star), new GridLength(3.2, GridUnitType.Star), new GridLength(3.6, GridUnitType.Star), new GridLength(48), new GridLength(34) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w }); return g; }
    FrameworkElement SongPage(string title, List<Song> songs, bool sort, FrameworkElement top = null, PlayList pl = null, bool numbers = false)
    {
        var d = new DockPanel(); if (top == null) { var h = new DockPanel(); var c = U.T(songs.Count + (songs.Count == 1 ? " song" : " songs"), 12, false, "Text2"); c.Margin = new Thickness(0, 0, 28, 14); c.VerticalAlignment = VerticalAlignment.Bottom; DockPanel.SetDock(c, System.Windows.Controls.Dock.Right); h.Children.Add(c); h.Children.Add(Head(title)); top = h; } DockPanel.SetDock(top, System.Windows.Controls.Dock.Top); d.Children.Add(top);
        var cols = Cells(); cols.Margin = new Thickness(27, 0, 27, 0); cols.Height = 24; int k = 0; foreach (var n in new[] { "Title", "Artist", "Album" }) { int j = k++; var t = U.T(n + (sort && sortBy == j ? " \u2304" : ""), 11, sort && sortBy == j, "Text2"); FrameworkElement e = t; if (sort) { var b = K.Bare(t, "Sort by " + n, () => { sortBy = j; Draw(); }); b.HorizontalAlignment = HorizontalAlignment.Left; e = b; } Grid.SetColumn(e, j + 1); cols.Children.Add(e); } var tm = U.T("Time", 11, false, "Text2"); tm.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(tm, 4); cols.Children.Add(tm); DockPanel.SetDock(cols, System.Windows.Controls.Dock.Top); d.Children.Add(cols); var ln = U.Dyn(new Border { Height = 1, Margin = new Thickness(28, 0, 28, 4) }, Border.BackgroundProperty, "Line"); DockPanel.SetDock(ln, System.Windows.Controls.Dock.Top); d.Children.Add(ln); if (numbers) cols.Visibility = ln.Visibility = Visibility.Collapsed;
        var r = new Rows((i, o) =>
        {
            var s = o as Song; if (s == null) { i.Height = End; i.IsEnabled = false; i.Content = null; return; } if (numbers) { Row_(i, s, songs, pl); return; } int at = numbers ? songs.IndexOf(s) + 1 : 0; var g = Cells(); bool now = qi >= 0 && qi < queue.Count && queue[qi].File == s.File; Action<int, string, double, double> cell = (c, w, size, op) => { var x = new TextBlock { Text = w, FontSize = size, Opacity = op, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) }; Grid.SetColumn(x, c); g.Children.Add(x); };
            if (now) { var pic = U.Icon(0xE767, 11, "Accent"); g.Children.Add(pic); } else if (numbers) cell(0, at.ToString(), 12, .6);
            var tp = new DockPanel { Margin = new Thickness(0, 0, 10, 0) }; if (favs.Contains(s.File)) { var st = U.Icon(0xE735, 9, "Accent"); st.Margin = new Thickness(6, 0, 0, 0); DockPanel.SetDock(st, System.Windows.Controls.Dock.Right); tp.Children.Add(st); } tp.HorizontalAlignment = HorizontalAlignment.Left; if (!numbers) { var c = new Border { Width = 26, Height = 26, Margin = new Thickness(0, 0, 9, 0) }; Cover(c, s, 26, 4); tp.Children.Add(c); } tp.Children.Add(new TextBlock { Text = s.Title, FontWeight = now ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }); Grid.SetColumn(tp, 1); g.Children.Add(tp);
            cell(2, s.Artist, 12.5, .72); cell(3, s.Album, 12.5, .72); var len = new TextBlock { Text = s.Secs > 0 ? Files.Time(TimeSpan.FromSeconds(s.Secs)) : "", FontSize = 12, Opacity = .72, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(len, 4); g.Children.Add(len); Button m = null; m = Tool(0xE712, "More about " + s.Title, () => K.Drop(m, Menu_(s, pl)), 13); Grid.SetColumn(m, 5); g.Children.Add(m);
            i.Content = g; i.Height = 36; i.IsEnabled = true; i.HorizontalContentAlignment = HorizontalAlignment.Stretch; AutomationProperties.SetName(i, s.Title + ", " + s.Artist);
        }) { Padding = new Thickness(20, 0, 20, 0) }; var items = songs.Cast<object>().ToList(); items.Add(""); r.ItemsSource = items; list = r; d.Children.Add(r);
        r.MouseDoubleClick += (s, e) => { var x = r.SelectedItem as Song; if (x != null && e.ChangedButton == MouseButton.Left) Start_(songs, songs.IndexOf(x)); }; r.KeyDown += (s, e) => { var x = r.SelectedItem as Song; if (e.Key == Key.Enter && x != null) Start_(songs, songs.IndexOf(x)); }; r.ContextMenuOpening += (s, e) => { e.Handled = true; var x = r.SelectedItem as Song; if (x != null) { var m = Menu_(x, pl); m.PlacementTarget = r; m.IsOpen = true; } }; r.PreviewMouseRightButtonDown += (s, e) => { var v = e.OriginalSource as DependencyObject; while (v != null && !(v is ListBoxItem)) v = v is Visual ? VisualTreeHelper.GetParent(v) : null; if (v != null) r.SelectedItem = ((ListBoxItem)v).Tag; }; r.ContextMenu = new ContextMenu(); return d;
    }
    // A song of an album: favorite, number, name, rating, time.
    void Row_(ListBoxItem i, Song s, List<Song> songs, PlayList pl)
    {
        var g = new Grid(); foreach (var w in new[] { new GridLength(24), new GridLength(34), new GridLength(1, GridUnitType.Star), GridLength.Auto, new GridLength(56), new GridLength(36) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w }); bool now = qi >= 0 && qi < queue.Count && queue[qi].File == s.File, many = songs.Any(x => x.Artist != songs[0].Artist); if (favs.Contains(s.File)) g.Children.Add(U.Icon(0xE735, 10, "Text2"));
        { var pc = new Border { Width = 34, Height = 34, Margin = new Thickness(6, 0, 0, 0) }; Cover(pc, s, 34, 4); g.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star); var dp = new DockPanel(); Grid.SetColumn(dp, 2); dp.HorizontalAlignment = HorizontalAlignment.Left; dp.Children.Add(pc); g.Children.Add(dp); } FrameworkElement n = now ? (FrameworkElement)U.Icon(0xE767, 12, "Text") : U.T((songs.IndexOf(s) + 1).ToString(), 13, false, "Text2"); n.HorizontalAlignment = HorizontalAlignment.Center; Grid.SetColumn(n, 1); g.Children.Add(n); var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(50, 0, 10, 0) }; var tt = U.T(s.Title, 13, now); tt.TextTrimming = TextTrimming.CharacterEllipsis; t.Children.Add(tt); if (many) t.Children.Add(U.T(s.Artist, 11, false, "Text2")); Grid.SetColumn(t, 2); g.Children.Add(t); var st = Stars(s.File, s.Title, 11); Grid.SetColumn(st, 3); g.Children.Add(st);
        var len = U.T(s.Secs > 0 ? Files.Time(TimeSpan.FromSeconds(s.Secs)) : "", 12.5, false, "Text2"); len.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(len, 4); g.Children.Add(len); Button m = null; m = Tool(0xE712, "More about " + s.Title, () => K.Drop(m, Menu_(s, pl)), 13); Grid.SetColumn(m, 5); g.Children.Add(m); var ln = U.Dyn(new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom }, Border.BackgroundProperty, "Line"); Grid.SetColumn(ln, 2); Grid.SetColumnSpan(ln, 4); g.Children.Add(ln);
        i.Content = g; i.Height = many ? 48 : 42; i.IsEnabled = true; i.HorizontalContentAlignment = HorizontalAlignment.Stretch; AutomationProperties.SetName(i, s.Title + ", " + s.Artist);
    }
    FrameworkElement AlbumPage(string k, string name, List<Song> songs, PlayList pl)
    {
        var top = new Grid { Margin = new Thickness(14, 10, 14, 0), Height = 34 }; if (view != "pin:" + k && pl == null) { var back = Caps(Tool(0xE76B, "Back", Back, 12)); back.HorizontalAlignment = HorizontalAlignment.Left; top.Children.Add(back); }
        var ends = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; Button share = null, more = null; bool web = songs[0].Online; var src = k[0] == 'n' ? k.Substring(2).Split(Cut) : null; share = Tool(ShareSign, "Share", () => K.Drop(share, web ? K.Menu(K.Item("Copy Link", () => U.Try(() => Clipboard.SetText(songs[0].Page))), K.Item("Copy as Text", () => U.Try(() => Clipboard.SetText(name + "\r\n" + string.Join("\r\n", songs.Select(s => s.Title + " \u2014 " + s.Artist))))), K.Item("Open in Browser", () => U.Web(songs[0].Page))) : K.Menu(K.Item("Copy", () => U.Try(() => { var c = new System.Collections.Specialized.StringCollection(); c.AddRange(songs.Select(s => s.File).ToArray()); Clipboard.SetFileDropList(c); })), K.Item("Bluetooth\u2026", () => U.Open("fsquirt.exe", "-send")), K.Item("Show in Finder", () => U.Open("explorer.exe", "/select,\"" + songs[0].File + "\"")))));
        more = Tool(0xE712, "More", () => K.Drop(more, pl != null ? ListMenu(pl) : K.Menu(K.Item(pins.Contains(k) ? "Unpin" : "Pin", () => Pin(k)), web ? K.Item("Add to Library", () => { Remember(songs, true); Draw(); }) : null, web ? K.Item("Save as Playlist", () => { var l = new PlayList { Name = name, Files = songs.Select(s => s.File).ToList() }; Remember(songs); lists.Add(l); view = "list:" + l.Id; pick = null; Keep(); }) : null, K.Item("Play Next", () => Later_(songs, true)), K.Item("Add to Queue", () => Later_(songs, false)))), 14); ends.Children.Add(Caps(share, more)); var q = new TextBox(); var qb = SearchBox(q, true); qb.Width = 190; qb.Margin = new Thickness(8, 0, 0, 0); ((TextBlock)((Grid)qb.Child).Children[1]).Text = pl != null || (src != null && !src[0].StartsWith("album:")) ? "Find in Playlist" : "Find in Album"; ends.Children.Add(qb); top.Children.Add(ends);
        var h = new DockPanel { Margin = new Thickness(28, 14, 28, 18) }; var c2 = new Border { Width = 210, Height = 210, Margin = new Thickness(6, 0, 26, 0) }; Cover(c2, songs[0], 210, 8); h.Children.Add(c2); var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var nl = new DockPanel(); if (songs.All(s => favs.Contains(s.File))) { var f = U.Icon(0xE735, 19, "Text2"); f.Margin = new Thickness(10, 2, 0, 0); DockPanel.SetDock(f, System.Windows.Controls.Dock.Right); nl.Children.Add(f); nl.HorizontalAlignment = HorizontalAlignment.Left; } nl.Children.Add(U.T(name, 25, true, "Text", true)); t.Children.Add(nl);
        t.Children.Add(U.T(pl != null ? "Playlist" : src != null ? src[2] : songs.Select(s => s.Artist).Distinct().Count() > 1 ? "Various Artists" : songs[0].Artist, 21)); var info = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) }; bool pure = !web && songs.All(s => !s.Online && new[] { ".flac", ".wav", ".alac", ".aiff" }.Contains(Path.GetExtension(s.File).ToLowerInvariant())); info.Children.Add(U.T(songs.Count + (songs.Count == 1 ? " song" : " songs") + (songs.Any(s => s.Secs > 0) ? ", " + Long(songs.Sum(s => s.Secs)) : "") + (pure ? " \u00B7 Lossless" : web ? songs[0].Free ? " \u00B7 Full songs" : " \u00B7 30-second previews" : ""), 12, true, "Text2")); var st = Stars(k, name, 12); st.Margin = new Thickness(10, 0, 0, 0); info.Children.Add(st); t.Children.Add(info);
        var bs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 26, 0, 0) }; Func<int, string, Action, FrameworkElement> round = (g, w, a) => K.Bare(U.Dyn(new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Child = Mid(U.Icon(g, 13)) }, Border.BackgroundProperty, "Ctl"), w, a); bs.Children.Add(round(0xE8B1, "Shuffle", () => Mixed(songs))); var pt = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; var pi = new TextBlock { Text = "\uE768", FontFamily = U.Icons, FontSize = 12, Foreground = Brushes.Black, Margin = new Thickness(0, 1, 6, 0), VerticalAlignment = VerticalAlignment.Center }; pi.Text = "\uF5B0"; pt.Children.Add(pi); pt.Children.Add(new TextBlock { Text = "Play", FontWeight = FontWeights.SemiBold, FontSize = 14, Foreground = Brushes.Black, VerticalAlignment = VerticalAlignment.Center }); var pb = K.Bare(new Border { Width = 124, Height = 34, CornerRadius = new CornerRadius(17), Background = Brushes.White, Child = pt }, "Play", () => Start_(songs)); pb.Margin = new Thickness(10, 0, 10, 0); bs.Children.Add(pb); bool have = songs.All(Has); bs.Children.Add(web ? round(have ? 0xE73E : 0xE710, have ? "In your library" : "Add to Library", () => { if (!have) { Remember(songs, true); Draw(); } }) : round(0xE73E, "On this PC: show in Finder", () => U.Open("explorer.exe", "/select,\"" + songs[0].File + "\""))); t.Children.Add(bs); h.Children.Add(t);
        var all_ = new StackPanel(); all_.Children.Add(top); all_.Children.Add(h); var body = SongPage(null, songs, false, all_, pl, true); var mine = list; q.TextChanged += (s, e) => { var w = q.Text.Trim(); mine.ItemsSource = songs.Where(x => w == "" || (x.Title + " " + x.Artist).IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0).Cast<object>().Concat(new object[] { "" }).ToList(); }; paper = new Border { CornerRadius = new CornerRadius(0, Frame.CornerRadius.TopRight, Frame.CornerRadius.BottomRight, 0), Child = body }; Tone(songs[0], paper); return paper;
    }
    static FrameworkElement Mid(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Center; e.VerticalAlignment = VerticalAlignment.Center; return e; }
    ContextMenu Menu_(Song s, PlayList from = null)
    {
        var add = new MenuItem { Header = "Add to Playlist" }; add.Items.Add(K.Item("New Playlist\u2026", () => NewList(s))); foreach (var l in lists) { var x = l; add.Items.Add(K.Item(x.Name, () => { if (!x.Files.Contains(s.File)) x.Files.Add(s.File); Remember(new[] { s }); Keep(); })); } bool fav = favs.Contains(s.File);
        return K.Menu(K.Item("Play", () => Start_(new List<Song> { s })), K.Item("Play Next", () => Later_(new List<Song> { s }, true)), K.Item("Add to Queue", () => Later_(new List<Song> { s }, false)), new Separator(), K.Item(fav ? "Undo Favorite" : "Favorite", () => Fav(s)), add, from == null ? null : K.Item("Remove from Playlist", () => { from.Files.Remove(s.File); Keep(); }), s.Online && !s.Live ? K.Item(Has(s) ? "Remove from Library" : "Add to Library", () => { Remember(new[] { s }, !Has(s)); if (pick == null) Draw(); }) : null, new Separator(), s.Live || (s.Online && s.AlbumId == "") ? null : K.Item("Go to Album", () => OpenAlbum(s)), s.Live ? null : K.Item("Go to Artist", () => OpenArtist(s)),
            s.Online && !s.Live ? K.Item("Create Station", () => Ask_(() => Hits.Songs(s.Free ? "free:" + s.Album : "artist:" + s.ArtistId), r => { if (r != null) Mixed(r); })) : null, s.Online && !s.Free && !s.Live ? K.Item("Full Song on YouTube Music", () => U.Open("https://music.youtube.com/search?q=" + Uri.EscapeDataString(s.Title + " " + s.Artist))) : null,
            s.Online ? s.Page == "" ? null : K.Item(s.Live ? "Station Website" : s.Free ? "Open in Audius" : "Open in Apple Music", () => U.Web(s.Page)) : K.Item("Show in Finder", () => U.Open("explorer.exe", "/select,\"" + s.File + "\"")));
    }
    void Search_()
    {
        var d = new DockPanel(); var top = new DockPanel { Margin = new Thickness(18, 12, 22, 6) }; DockPanel.SetDock(top, System.Windows.Controls.Dock.Top); var seg = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (var n in new[] { "Apple Music", "Library" }) { bool lib = n == "Library", lit = lib == mine; var b = new Border { CornerRadius = new CornerRadius(13), Padding = new Thickness(11, 4, 11, 5), Child = U.T(n, 12.5, lit) }; if (lit) U.Dyn(b, Border.BackgroundProperty, "Sel"); seg.Children.Add(K.Bare(b, n, () => { mine = lib; Draw(); })); }
        var sc = Caps(seg); DockPanel.SetDock(sc, System.Windows.Controls.Dock.Right); top.Children.Add(sc); searchBox.Margin = new Thickness(10, 0, 14, 0); ((TextBlock)((Grid)searchBox.Child).Children[1]).Text = mine ? "Your Library" : "Apple Music"; top.Children.Add(searchBox); d.Children.Add(top); results = new StackPanel { Margin = new Thickness(0, 10, 0, End) }; d.Children.Add(Watch(X.Scroll(results))); page.Content = d; Results(); Dispatcher.BeginInvoke((Action)(() => find.Focus()), System.Windows.Threading.DispatcherPriority.Input);
    }
    int typed;
    void Results()
    {
        if (results == null) return; ticket++; waits.Clear(); int t = ++typed; var q = find.Text.Trim(); if (q == "") { results.Children.Clear(); results.Children.Add(mine ? X.Empty("Search your songs, artists, albums and playlists.") : Kinds()); return; }
        if (mine || Hits.Off) { results.Children.Clear(); Own(q); if (results.Children.Count == 0) results.Children.Add(X.Empty("No Results")); return; }
        // Wait until the typing rests.
        var w = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) }; w.Tick += (o, e) => { w.Stop(); if (t != typed || results == null) return; results.Children.Clear(); results.Children.Add(new ContentControl { Focusable = false, Height = 0 }); Found_(q); }; w.Start();
    }
    void Found_(string q)
    {
        var ls = Hits.Lists.Where(l => (l[1] + " " + l[2] + (l[3].StartsWith("mix:") ? " " + l[3].Substring(4) : "")).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).Take(20).ToList(); var to = results;
        Later(to, () => Hits.Songs("find:" + q), l => { if (l.Count == 0) return X.Empty("No Results"); var s = new StackPanel(); s.Children.Add(Shelf("Artists", l.Where(x => x.ArtistId != "").GroupBy(x => x.ArtistId).OrderByDescending(g => g.First().Artist.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).Take(12).Select(g => { var x = g.First(); return Tile(x.Artist, "Artist", x, 120, 60, () => OpenArtist(x), null); }))); s.Children.Add(Small("Songs", l)); return s; });
        Later(to, () => Hits.Discs("find:" + q), d => d.Count == 0 ? null : Shelf("Albums", d.Select(x => DiscTile(x, 150)))); Later(to, () => Hits.Songs("freefind:" + q), l => l.Count == 0 ? null : Small("Full Songs, Shared Free", l.Take(40).ToList())); if (ls.Count > 0) to.Children.Add(Shelf("Playlists", ls.Select(l => Picked(l, 150))));
        Later(to, () => Hits.Songs("movie:" + q), v => v.Count == 0 ? null : Shelf("Music Videos", v.Take(20).Select(x => Movie_(x, 180)))); Later(to, () => Hits.Songs("radio:name=" + Uri.EscapeDataString(q)), l => l.Count == 0 ? null : Shelf("Radio Stations", l.Take(20).Select(x => Station(x, l, 130))));
    }
    void Own(string q)
    {
        Func<string, bool> has = t => t.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
        var al = Albums(all.Where(s => has(s.Album))).Take(12).ToList(); var ar = all.Where(s => has(s.Artist)).GroupBy(s => s.Artist).Take(12).ToList(); var so = all.Where(s => has(s.Title) || has(s.Artist)).Take(32).ToList(); var ls = lists.Where(l => has(l.Name)).ToList();
        if (ar.Count > 0) results.Children.Add(Shelf("Artists", ar.Select(g => Tile(g.Key, "Artist", g.First(), 120, 60, () => Go("Artists", g.Key), null)))); if (so.Count > 0) results.Children.Add(Small("Songs", so)); if (al.Count > 0) results.Children.Add(Shelf("Albums", al.Select(k => Card(k, k.Substring(2), Of(k)[0].Artist, 130)))); if (ls.Count > 0) results.Children.Add(Shelf("Playlists", ls.Select(l => Card("l:" + l.Id, l.Name, "Playlist", 130))));
    }
    // The colored tiles under Browse Categories: the cover of the first album of its chart, washed in the color.
    FrameworkElement Kinds()
    {
        var s = new StackPanel(); var h = U.T("Browse Categories", 15, true); h.Margin = new Thickness(28, 0, 0, 10); s.Children.Add(h); var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5, Margin = new Thickness(21, 0, 21, 0) }; g.SizeChanged += (o, e) => { int n = Math.Max(2, (int)(g.ActualWidth / 158)); if (n != g.Columns) g.Columns = n; };
        for (int i = 0; i < Hits.Kinds.Length; i++)
        {
            int at = i; var z = Hits.Kinds[i]; var c = U.C(Convert.ToUInt32(z[1], 16)); var t = new Grid { Height = 88 }; t.Children.Add(new Border { CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(c) }); var pic = new Border { CornerRadius = new CornerRadius(8), Opacity = 0 }; t.Children.Add(pic);
            t.Children.Add(new TextBlock { Text = z[0], FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(10, 0, 8, 8) }); var b = K.Bare(t, z[0], () => Open("g:" + at)); b.Margin = new Thickness(7); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; g.Children.Add(b);
            if (App.Testing) asked.Add(Tuple.Create(pic, "category " + z[0])); int k = ticket, tries = 0; Action ask = null; ask = () => Ask_(() => { var d = Hits.Discs(z[2]); return d.Count == 0 ? null : Fetch(d[0].Pic, 300); }, m => { if (m == null) { if (k == ticket) Again(ref tries, ask); return; } pic.Background = new ImageBrush(Wash(m, c)) { Stretch = Stretch.UniformToFill }; pic.Opacity = 1; }); ask();
        }
        s.Children.Add(g); return s;
    }
    // Black stays dark and white becomes the color, as the pictures of the categories are.
    static ImageSource Wash(System.Windows.Media.Imaging.BitmapSource i, Color c)
    {
        var f = new System.Windows.Media.Imaging.FormatConvertedBitmap(i, PixelFormats.Bgr32, null, 0); int w = f.PixelWidth, h = f.PixelHeight; var p8 = new byte[w * h * 4]; f.CopyPixels(p8, w * 4, 0); for (int k = 0; k < p8.Length; k += 4) { double l = .4 + .6 * Math.Min(1, (p8[k] * .11 + p8[k + 1] * .59 + p8[k + 2] * .3) / 190); p8[k] = (byte)(c.B * l); p8[k + 1] = (byte)(c.G * l); p8[k + 2] = (byte)(c.R * l); } var o = System.Windows.Media.Imaging.BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, p8, w * 4); o.Freeze(); return o;
    }
    void Videos()
    {
        var s = new StackPanel(); s.Children.Add(Head("Music Videos")); page.Content = Scroll(s); var roots = Roots().ToList(); var own = new ContentControl { Focusable = false }; s.Children.Add(own); foreach (var q in new[] { "Top Artists in Indonesia:Noah", "Tulus:Tulus", "Raisa:Raisa", "Pop:Taylor Swift", "K-Pop:BTS", "Bruno Mars:Bruno Mars", "Coldplay:Coldplay", "BLACKPINK:BLACKPINK" }) { var x = q.Split(':'); Later(s, () => Hits.Songs("movie:" + x[1]), v => v.Count == 0 ? null : Shelf(x[0], v.Take(24).Select(m => Movie_(m, 210)))); }
        if (App.Testing) return; U.Async(() => roots.SelectMany(r => Files.Find(r, Files.Video, true)).Distinct(StringComparer.OrdinalIgnoreCase).Take(300).ToList(), v =>
        {
            if (v.Count == 0) return; own.Content = Shelf("Your Videos", v.Select(f => { var x = f; return Tile(Path.GetFileNameWithoutExtension(f), "Video", new Song { File = f, Artist = "", Album = f }, 180, 8, () => { p.Pause(); Icon_(false); U.Open(Path.Combine(App.Dir, "QuickTime Player.exe"), "\"" + x + "\""); }, null); }));
        });
    }

    // ---- Beside the page: the words, or what plays next ----
    void Open_(string what) { open = open == what ? "" : what; Lit(); Pane(); }
    List<KeyValuePair<double, TextBlock>> sung;
    void Pane()
    {
        sung = null; if (open == "") { pane.Content = null; return; } var s = new StackPanel { Margin = new Thickness(18, 44, 16, End) };
        if (open == "next")
        {
            Next(s);
        }
        else
        {
            var lines = qi < 0 || queue[qi].Online ? null : Words(queue[qi].File); if (lines == null) s.Children.Add(U.T(qi < 0 ? "Play a song to see its lyrics." : queue[qi].Online ? "No lyrics for this song." : "No lyrics for this song.\n\nPut a .lrc or .txt file with the same name beside the song to see them here.", 14, false, "Text2", true)); else { bool timed = lines.Any(l => l.Key >= 0); if (timed) sung = new List<KeyValuePair<double, TextBlock>>(); foreach (var l in lines) { var t = U.T(l.Value == "" ? " " : l.Value, 18, true, timed ? "Text2" : "Text", true); t.Margin = new Thickness(0, 0, 0, 10); if (timed && l.Key >= 0) { var at = l.Key; t.Cursor = Cursors.Hand; t.MouseLeftButtonUp += (o, e) => p.Position = at; sung.Add(new KeyValuePair<double, TextBlock>(at, t)); } s.Children.Add(t); } }
        }
        pane.Content = U.Dyn(new Border { Width = 280, BorderThickness = new Thickness(1, 0, 0, 0), Child = X.Scroll(s) }, Border.BorderBrushProperty, "Line");
    }
    // AutoPlay and AutoMix, then what waits.
    void Next(StackPanel s)
    {
        var two = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-4, 0, -4, 14) }; Action<string, int, bool, Action> pill = (w, g, lit, a) => { var t = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; var ic = U.Icon(g, 12, lit ? "SelText" : "Text"); ic.Margin = new Thickness(0, 1, 6, 0); t.Children.Add(ic); t.Children.Add(U.T(w, 13, true, lit ? "SelText" : "Text")); var c = K.Bare(U.Dyn(new Border { CornerRadius = new CornerRadius(15), Height = 30, Child = t }, Border.BackgroundProperty, lit ? "Sel" : "Ctl"), w + (lit ? ", on" : ", off"), a); c.Margin = new Thickness(4, 0, 4, 0); c.HorizontalContentAlignment = HorizontalAlignment.Stretch; two.Children.Add(c); };
        pill("AutoPlay", 0xE8EE, auto, () => { auto = !auto; Reg.Set(RegKey, "musicAutoPlay", auto ? "1" : "0"); Panes(); }); pill("AutoMix", 0xE8AB, blend, () => { blend = !blend; Lit(); Panes(); }); s.Children.Add(two);
        var hd = new DockPanel { Margin = new Thickness(0, 0, 0, 6) }; var rest = queue.Skip(qi + 1).Take(60).ToList(); if (rest.Count > 0) { var cl = U.T("Clear", 13); cl.Foreground = U.B(0xFA2D48); var cb = K.Bare(cl, "Clear the queue", () => { queue.RemoveRange(qi + 1, queue.Count - qi - 1); Panes(); }); DockPanel.SetDock(cb, System.Windows.Controls.Dock.Right); hd.Children.Add(cb); } hd.Children.Add(U.T("Queue", 15, true)); s.Children.Add(hd); if (rest.Count == 0) s.Children.Add(U.T(auto ? "Similar songs will play." : "Nothing is waiting to play.", 13, false, "Text2", true));
        for (int i = 0; i < rest.Count; i++) { int at = qi + 1 + i; var x = rest[i]; var d = new DockPanel { Height = 46, Background = Brushes.Transparent }; var c = new Border { Width = 34, Height = 34, Margin = new Thickness(0, 0, 9, 0) }; Cover(c, x, 34); d.Children.Add(c); var del = Tool(0xE711, "Remove " + x.Title, () => { if (at < queue.Count) queue.RemoveAt(at); Panes(); }, 10); DockPanel.SetDock(del, System.Windows.Controls.Dock.Right); d.Children.Add(del); var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var a = U.T(x.Title); a.TextTrimming = TextTrimming.CharacterEllipsis; var b = U.T(x.Artist, 12, false, "Text2"); b.TextTrimming = TextTrimming.CharacterEllipsis; t.Children.Add(a); t.Children.Add(b); d.Children.Add(t); d.MouseLeftButtonDown += (o, e) => { if (e.ClickCount == 2) Play(at); }; s.Children.Add(d); }
    }
    void Panes() { if (open != "") Pane(); if (full.Visibility == Visibility.Visible) Full(true); }
    // Now Playing over the whole page: the cover and the controls on the left, the queue on the right.
    TextBlock spent, left_; Slider wide;
    void Full(bool show)
    {
        if (!show || qi < 0) { full.Visibility = Visibility.Collapsed; full.Content = null; wide = null; return; } var s = queue[qi]; var back = new Border { CornerRadius = new CornerRadius(0, Frame.CornerRadius.TopRight, Frame.CornerRadius.BottomRight, 0) }; Dress(back.Resources, back, U.C(0x7A4A55)); var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition()); back.Child = g;
        var x = Caps(Tool(0xE711, "Close (Esc)", () => Full(false), 12)); x.HorizontalAlignment = HorizontalAlignment.Left; x.VerticalAlignment = VerticalAlignment.Top; x.Margin = new Thickness(14, 10, 0, 0); g.Children.Add(x);
        var l = new StackPanel { Width = 300, VerticalAlignment = VerticalAlignment.Center }; var c = new Border { Width = 300, Height = 300 }; Cover(c, s, 300, 8); l.Children.Add(c); var tl = new DockPanel { Margin = new Thickness(0, 16, 0, 8) }; Button m = null; m = Tool(0xE712, "More", () => K.Drop(m, Menu_(s)), 14); var fv = Tool(favs.Contains(s.File) ? 0xE735 : 0xE734, "Favorite", () => { Fav(s); Full(true); }, 14); DockPanel.SetDock(m, System.Windows.Controls.Dock.Right); DockPanel.SetDock(fv, System.Windows.Controls.Dock.Right); tl.Children.Add(m); tl.Children.Add(fv); var n = new StackPanel(); var n1 = U.T(s.Title, 16, true); n1.TextTrimming = TextTrimming.CharacterEllipsis; var n2 = U.T(s.Artist + " \u2014 " + s.Album, 13.5, false, "Text2"); n2.TextTrimming = TextTrimming.CharacterEllipsis; n.Children.Add(n1); n.Children.Add(n2); tl.Children.Add(n); l.Children.Add(tl);
        wide = U.Range(0, 1, 0, Jump, false, double.NaN); AutomationProperties.SetName(wide, "Position"); wide.PreviewMouseLeftButtonDown += (o, e) => dragging = true; wide.PreviewMouseLeftButtonUp += (o, e) => dragging = false; if (!s.Live) l.Children.Add(wide); var tm = new DockPanel(); spent = U.T("0:00", 11, false, "Text2"); left_ = U.T(s.Live ? "LIVE" : "", 11, false, "Text2"); DockPanel.SetDock(left_, System.Windows.Controls.Dock.Right); tm.Children.Add(left_); tm.Children.Add(spent); l.Children.Add(tm);
        var b = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) }; b.Children.Add(Tool(0xE8B1, "Shuffle", () => { shuffle = !shuffle; Lit(); }, 14)); b.Children.Add(Tool(0xEB9E, "Previous", () => Step(-1), 22)); b.Children.Add(Tool(on ? 0xE769 : 0xE768, "Play or pause", () => { Toggle(); Full(true); }, 28)); b.Children.Add(Tool(0xEB9D, "Next", () => Step(1), 22)); b.Children.Add(Tool(0xE8EE, "Repeat", () => { repeat = (repeat + 1) % 3; Lit(); }, 14)); foreach (Button z in b.Children) { z.Width = z.Height = 44; z.Margin = new Thickness(4, 0, 4, 0); } l.Children.Add(b); g.Children.Add(l);
        var r = new StackPanel { Margin = new Thickness(10, 60, 26, 20) }; Next(r); var rs = X.Scroll(r); Grid.SetColumn(rs, 1); g.Children.Add(rs); full.Content = back; full.Visibility = Visibility.Visible; if (App.Testing && Hits.Off) return; U.Async(() => Avg(Pic_(s, 100) ?? Kind_(s)), v => { if (v != null && full.Content == back) Dress(back.Resources, back, v.Value); }, e => { });
    }
    // The words of a song: seconds and line. -1 where the file gives no time.
    static List<KeyValuePair<double, string>> Words(string song)
    {
        foreach (var ext in new[] { ".lrc", ".txt" }) { var f = Path.ChangeExtension(song, ext); if (File.Exists(f) && new FileInfo(f).Length < 1000000) return Words_(File.ReadAllText(f)); } return null;
    }
    static List<KeyValuePair<double, string>> Words_(string text)
    {
        var o = new List<KeyValuePair<double, string>>(); foreach (var raw in text.Replace("\r", "").Split('\n')) { var ms = System.Text.RegularExpressions.Regex.Matches(raw, @"\[(\d+):(\d+(?:[.:]\d+)?)\]"); if (ms.Count == 0) { if (!System.Text.RegularExpressions.Regex.IsMatch(raw, @"^\[[a-zA-Z]+:.*\]$")) o.Add(new KeyValuePair<double, string>(-1, raw)); continue; } var w = raw.Substring(ms[ms.Count - 1].Index + ms[ms.Count - 1].Length).Trim(); foreach (System.Text.RegularExpressions.Match m in ms) o.Add(new KeyValuePair<double, string>(X.Num(m.Groups[1].Value) * 60 + X.Num(m.Groups[2].Value.Replace(':', '.')), w)); }
        return o.Any(x => x.Key >= 0) ? o.Where(x => x.Key >= 0).OrderBy(x => x.Key).ToList() : o;
    }
    ContextMenu Speakers() { var m = K.Menu(K.Item("Play on", () => { }, null, false, false)); U.Try(() => { foreach (var d in Snd.List(0)) { var x = d; m.Items.Add(K.Item(x.Name, () => U.Try(() => Snd.Use(x.Id)), null, x.Current)); } }); return m; }
    void Loud(FrameworkElement at)
    {
        var r = U.Range(0, 1, volume, v => { volume = v; p.Volume = v; if (tv) tube.Volume(v); }, true, 130); AutomationProperties.SetName(r, "Volume"); var h = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 9, 12, 9) }; h.Children.Add(U.Icon(0xE992, 13)); r.Margin = new Thickness(8, 0, 8, 0); h.Children.Add(r); h.Children.Add(U.Icon(0xE995, 13));
        var pop = new System.Windows.Controls.Primitives.Popup { PlacementTarget = at, Placement = System.Windows.Controls.Primitives.PlacementMode.Top, StaysOpen = false, AllowsTransparency = true, IsOpen = true }; pop.Child = U.Dyn(U.Dyn(new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1), Child = h, Margin = new Thickness(6) }, Border.BackgroundProperty, "Menu"), Border.BorderBrushProperty, "Edge");
    }

    // ---- YouTube Music: whole songs of famous artists ----
    const string Tv = "YouTube Music"; Tube tube; bool tv, noTube; int lost; string tubeSong = ""; Border hole;
    bool Tuned()
    {
        if (tube != null) return true; if (noTube || App.Testing) return false;
        try { tube = NewTube(); return true; } catch (Exception e) { if (!(e is IOException) && !(e is BadImageFormatException) && !(e is TypeLoadException)) throw; App.Log(e); noTube = true; return false; }
    }
    // By itself, so that a missing library is noticed in Tuned.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    Tube NewTube() { var t = new Tube(this, Path.Combine(Store.Dir, "youtube-music")); t.Changed += Heard; t.Ended += () => { if (repeat == 2) Play(qi); else Step(1, true); }; t.Missing += Near_; t.Failed += m => { noTube = ++lost > 2; tube = null; tv = false; t.End(); if (p.Far != null) { p.Far = null; Near_(); } App.Log(new Exception("web view: " + m)); if (view == Tv) Draw(); }; return t; }
    FrameworkElement TubePage()
    {
        bool had = tube != null; if (!Tuned()) return Nothing(Tv, "YouTube Music needs the Microsoft Edge WebView2 Runtime.\n\nInstall it from Microsoft, then open Music again."); if (!had) tube.Go(Tube.Site);
        var d = new DockPanel(); var h = U.T("Songs you play in Music sound through here. You can also choose one yourself.", 12, false, "Text2"); h.Margin = new Thickness(28, 18, 28, 12); DockPanel.SetDock(h, System.Windows.Controls.Dock.Top); d.Children.Add(h);
        hole = new Border { Background = Brushes.Black, Margin = new Thickness(1, 0, 1, 80) }; d.Children.Add(hole); return d;
    }
    // Songs of the catalog sound in full through YouTube Music while our own page stays; the 30 seconds of the catalog when it isn't there.
    bool Whole(Song s) { return s.Online && !s.Free && !s.Live && !s.Movie && Tuned(); }
    void Near_() { if (qi < 0 || tv) return; var s = queue[qi]; bool go = on; p.Open(s, () => Bytes(s)); if (go) p.Play(); by.Text = s.Artist + " \u2014 Preview"; }
    void Lay()
    {
        if (tube == null) return; if (hole == null || !hole.IsVisible || WindowState == WindowState.Minimized || !IsVisible || Asking || full.Visibility == Visibility.Visible || hole.ActualWidth < 50 || hole.ActualHeight < 50) { tube.Place(null); return; }
        var a = hole.PointToScreen(new Point(0, 0)); tube.Place(new Rect(a, hole.PointToScreen(new Point(hole.ActualWidth, hole.ActualHeight))));
    }
    // What the site plays shows in our player. Playing there makes it the source; our own songs take over when one is started.
    void Heard()
    {
        if (!tv) { if (tube.Paused) return; p.Far = null; p.Stop(); tv = true; tubeSong = ""; tube.Volume(volume); }
        var key = tube.Title + "|" + tube.Artist; if (key != tubeSong) { tubeSong = key; playing.Text = tube.Title; by.Text = tube.Artist + (tube.Album == "" ? "" : " \u2014 " + tube.Album); Title = tube.Title + " - Music"; star.Visibility = Visibility.Collapsed; var now = new Song { File = Tube.Site, Title = tube.Title, Artist = tube.Artist, Album = tube.Album, Pic = tube.Pic }; Cover(art, now, 32); p.Show(now, () => Bytes(now)); p.State(!tube.Paused); tube.Volume(volume); }
        if (on == tube.Paused) { Icon_(!tube.Paused); p.State(on); } double all_ = Math.Max(1, tube.Length); done.Width = Math.Max(0, ((FrameworkElement)done.Parent).ActualWidth * Math.Min(1, tube.Position / all_)); if (!dragging) { U.Show(seek, all_, tube.Position); seek.ToolTip = Files.Time(TimeSpan.FromSeconds(tube.Position)) + " / " + Files.Time(TimeSpan.FromSeconds(all_)); }
    }
    void Jump(double to) { if (tv) tube.Seek(to); else p.Position = to; }

    // ---- Playing ----
    void Fav(Song s) { if (!favs.Remove(s.File)) favs.Add(s.File); Remember(new[] { s }); Store.Write("music-favorites.txt", favs.Select(f => new[] { f })); if (view == "Favorite Songs") Draw(); else Mark(); Star(); }
    void Mark() { if (list != null) list.Items.Refresh(); }
    void Star() { star.Visibility = qi >= 0 && favs.Contains(queue[qi].File) ? Visibility.Visible : Visibility.Collapsed; }
    void Start_(List<Song> s, int at = 0) { if (s.Count == 0) return; queue = s.ToList(); Play(Math.Max(0, at)); }
    void Mixed(List<Song> s) { Start_(s.OrderBy(x => rnd.Next()).ToList()); }
    void Later_(List<Song> s, bool next) { if (qi < 0) { Start_(s); return; } queue.InsertRange(next ? qi + 1 : queue.Count, s); Panes(); }
    void Play(int i)
    {
        if (i < 0 || i >= queue.Count) return; qi = i; if (tv) { tv = false; tube.Pause(); } var s = queue[i]; p.Volume = blend ? 0 : volume; try { p.Open(s, () => Bytes(s), Whole(s) ? tube : null); } catch (Exception e) { if (!(e is FileNotFoundException) && !(e is UnauthorizedAccessException) && !(e is System.Runtime.InteropServices.COMException)) throw; if (++bad < 4) Step(1, true); else { bad = 0; Icon_(false); } return; } p.Play(); Icon_(true); Remember(new[] { s }); playing.Text = s.Title; by.Text = s.Artist + " \u2014 " + s.Album; Title = s.Title + " - Music"; done.Width = 0; Cover(art, s, 32); Star(); Mark(); Panes();
        Play_ n; if (!plays.TryGetValue(s.File, out n)) plays[s.File] = n = new Play_(); n.Count++; n.Last = DateTime.Now; Store.Write("music-plays.txt", plays.Select(x => new[] { x.Key, x.Value.Count.ToString(), Store.D(x.Value.Last) }));
    }
    static byte[] Bytes(Song s) { var i = Pic_(s, 300) ?? Kind_(s); if (i == null) return null; var e = new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 90 }; e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(i)); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); } }
    // The queue is over: songs like the last one go on.
    void More_()
    {
        var s = queue[qi]; var had = new HashSet<string>(queue.Select(x => x.File)); Action<List<Song>> go = r => { if (r == null || qi < 0 || qi != queue.Count - 1) { Icon_(false); return; } var l = r.Where(x => !had.Contains(x.File)).OrderBy(x => rnd.Next()).Take(20).ToList(); if (l.Count == 0) { Icon_(false); return; } queue.AddRange(l); Play(qi + 1); };
        if (s.Online) Ask_(() => { var l = Hits.Songs(s.Free ? "free:" + s.Album : s.ArtistId != "" ? "artist:" + s.ArtistId : "find:" + s.Artist); return l.Count(x => !had.Contains(x.File)) > 2 ? l : Hits.Songs(s.Free ? "free:" : "top:" + Hits.Land); }, go); else go(all.Where(x => !x.Online && x.Artist == s.Artist).Concat(all.Where(x => !x.Online)).ToList());
    }
    void Toggle() { if (tv) { tube.Toggle(); return; } if (qi < 0) { var s = list == null ? null : list.SelectedItem as Song; var from = list != null ? list.Items.OfType<Song>().ToList() : all; if (from.Count == 0) Asked("play:"); else Start_(from, s == null ? 0 : from.IndexOf(s)); return; } if (on) p.Pause(); else p.Play(); Icon_(!on); }
    void Icon_(bool now) { on = now; ((TextBlock)play.Content).Text = ((char)(now ? 0xE769 : 0xE768)).ToString(); }
    void Step(int d, bool auto = false)
    {
        if (tv) { tube.Step(d); return; } if (queue.Count == 0) return; if (d < 0 && p.Position > 3 && !queue[Math.Max(0, qi)].Live) { p.Position = 0; return; }
        int n = shuffle && d > 0 && queue.Count > 1 ? (qi + 1 + rnd.Next(queue.Count - 1)) % queue.Count : qi + d; if (n >= queue.Count) { if (repeat == 1) n = 0; else if (this.auto && qi >= 0 && !queue[qi].Live) { More_(); return; } else if (!auto) n = 0; else { Icon_(false); p.Stop(); return; } } if (n < 0) n = queue.Count - 1; Play(n);
    }
    void Tick_()
    {
        Lay(); if (tv || qi < 0) return; if (p.Far != null) { var s = queue[qi]; var t = tube.Busy ? "Loading\u2026" : tube.Advert ? "Advertisement on YouTube Music" : s.Artist + " \u2014 " + s.Album; if (by.Text != t) by.Text = t; if (!tube.Busy && tube.Settled && on == tube.Paused) { Icon_(!tube.Paused); p.State(on); } } if (p.Position > 1) bad = 0; if (p.Length <= 0) { if (blend && on) p.Volume = volume; if (wide != null || spent != null) { if (spent != null) spent.Text = Files.Time(TimeSpan.FromSeconds(p.Position)); } return; } double all_ = Math.Max(1, p.Length), now = p.Position; p.Tell(); if (wide != null && !dragging) { U.Show(wide, all_, now); spent.Text = Files.Time(TimeSpan.FromSeconds(now)); left_.Text = "-" + Files.Time(TimeSpan.FromSeconds(Math.Max(0, all_ - now))); } done.Width = Math.Max(0, ((FrameworkElement)done.Parent).ActualWidth * Math.Min(1, now / all_)); if (!dragging) { U.Show(seek, all_, now); seek.ToolTip = Files.Time(TimeSpan.FromSeconds(now)) + " / " + Files.Time(TimeSpan.FromSeconds(all_)); }
        if (blend && on && p.Far == null) p.Volume = volume * Math.Max(0, Math.Min(1, Math.Min(now / 3, (all_ - now) / 3))); else if (Math.Abs(p.Volume - volume) > .01) p.Volume = volume;
        if (sung != null) { var cur = sung.LastOrDefault(x => x.Key <= now + .2).Value; foreach (var x in sung) { bool lit = x.Value == cur; if (lit != "lit".Equals(x.Value.Tag)) { x.Value.Tag = lit ? "lit" : null; x.Value.SetResourceReference(TextBlock.ForegroundProperty, lit ? "Text" : "Text2"); if (lit) x.Value.BringIntoView(); } } }
    }
    void Lit()
    {
        Action<Button, bool> f = (b, l) => ((TextBlock)b.Content).SetResourceReference(TextBlock.ForegroundProperty, l ? "Accent" : "Text"); f(shuf, shuffle); f(rep, repeat > 0); f(mix, blend); f(words, open == "lyrics"); f(next_, open == "next"); ((TextBlock)rep.Content).Text = ((char)(repeat == 2 ? 0xE8ED : 0xE8EE)).ToString();
    }

    public void Check(string dir)
    {
        K.Must(U.IsWeb("https://a.id/x") && !U.IsWeb("C:\\Windows\\notepad.exe") && !U.IsWeb("file:///C:/x.exe") && !U.IsWeb("ms-settings:") && !U.IsWeb(""), "web address"); disk = all; var ar = new[] { "Nidji", "Iwan Fals", "Sheila on 7", "Dewa 19", "Tulus", "Raisa" }; for (int i = 0; i < 4000; i++) all.Add(new Song { File = "C:\\none\\" + i + ".mp3", Title = "Lagu " + i.ToString("0000"), Artist = ar[i / 10 % 6], Album = "Album " + i / 10, Secs = 180 + i % 120, Added = DateTime.Now.AddHours(-i) }); all.Add(new Song { File = "C:\\none\\b.mp3", Title = "Bento", Artist = "Iwan Fals", Album = "Swami", Secs = 270 }); Go("Songs", null);
        var w = System.Diagnostics.Stopwatch.StartNew(); Go("Songs", null); UpdateLayout(); K.Must(w.ElapsedMilliseconds < 1500, "songs open slowly: " + w.ElapsedMilliseconds); K.Must(list.Items.Count == 4002 && ((Song)list.Items[0]).Title == "Bento", "songs sorted"); App.Shot(dir + "/music-songs.png"); sortBy = 1; Draw(); K.Must(((Song)list.Items[0]).Artist == "Dewa 19", "sort by artist"); sortBy = 0;
        Fav(all[2]); Go("Favorite Songs", null); K.Must(list.Items.OfType<Song>().Count() == 1, "favorites"); lists.Add(new PlayList { Id = "p1", Name = "Santai", Files = { all[0].File, all[5].File } }); pins.Add("l:p1"); pins.Add("a:Swami"); Keep(); Go("list:p1", null); K.Must(list.Items.OfType<Song>().Count() == 2, "playlist"); K.Must(Store.Read("music-playlists.txt").Count == 3, "playlists kept");
        queue = all.Take(20).ToList(); qi = 0; playing.Text = all[0].Title; by.Text = all[0].Artist + " \u2014 " + all[0].Album; Cover(art, all[0], 32); Later_(new List<Song> { all[30] }, true); K.Must(queue[1] == all[30] && queue.Count == 21, "play next"); Open_("next"); App.Shot(dir + "/music-next.png"); Open_("next");
        int jumps = 0; var bar = U.Range(0, 1, 0, v => jumps++, false); U.Show(bar, 200, 50); K.Must(jumps == 0 && bar.Value == 50, "a song that plays on is no jump"); bar.Value = 60; K.Must(jumps == 1, "a choice is a jump");
        K.Must(!Whole(new Song { File = "https://x/1.m4a" }) && !Whole(all[0]), "no web view in the check"); Go(Tv, null); K.Must(hole == null, "page without a web view"); var sq4 = Enumerable.Range(0, 4).Select(i => (System.Windows.Media.Imaging.BitmapSource)System.Windows.Media.Imaging.BitmapSource.Create(30, 40 - i, 96, 96, PixelFormats.Bgr32, null, Enumerable.Repeat((byte)(40 * i + 40), 30 * 4 * 40).ToArray(), 120)).ToList(); var four = Four(sq4); var px4 = new byte[four.PixelWidth * four.PixelHeight * 4]; four.CopyPixels(px4, four.PixelWidth * 4, 0); K.Must(four.PixelWidth == 440 && px4[0] == 40 && px4[439 * 4] == 80 && px4[439 * 440 * 4] == 120 && px4[px4.Length - 4] == 160 && Four(sq4.Take(2).ToList()) == sq4[0], "four covers"); Catalog(dir); var ws = Words_("[ti:x]\n[00:12.50][01:02]Halo\n[00:15]Dunia"); K.Must(ws.Count == 3 && ws[0].Key == 12.5 && ws[2].Value == "Halo" && Words_("a\nb").Count == 2, "lyrics");
        foreach (var v in new[] { "Home", "New", "Radio", "Albums", "Artists", "Made for You", "All Playlists", "Search" }) { Go(v, null); if (v == "Search") { find.Text = "iwan"; } App.Shot(dir + "/music-" + v.ToLower().Replace(' ', '-') + ".png"); } find.Text = ""; Go("Albums", "a:Swami"); App.Shot(dir + "/music-album.png"); Theme(true); Go("Home", null); App.Shot(dir + "/music-light.png"); Directory.Delete(Store.Dir, true);
    }

    // MACAM_LIVE=3: every cover of every page, also those further down and to the side, must have a picture.
    static bool every;
    void Audit(string dir)
    {
        every = true; App.Patience = 1; var song = Hits.Songs("top:" + Hits.Land)[0]; var part = Environment.GetEnvironmentVariable("MACAM_PART") ?? ""; int bare = 0; var todo = new List<Tuple<string, Action>>();
        foreach (var v in new[] { "Home", "New", "Radio", "Search", "All Playlists", "Made for You", "Music Videos", "Recently Added", "Artists", "Albums", "Songs", "Favorite Songs" }) { var n = v; todo.Add(Tuple.Create(n, (Action)(() => Go(n, null)))); }
        for (int i = 0; i < Hits.Kinds.Length; i++) { int k = i; todo.Add(Tuple.Create("Kind " + Hits.Kinds[k][0], (Action)(() => Go("Search", "g:" + k)))); } foreach (var l in Hits.Lists) { var x = l; todo.Add(Tuple.Create("List " + x[1], (Action)(() => { Go("Favorite Songs", null); Open(Key_(x[3], x[1], x[2])); }))); }
        todo.Add(Tuple.Create("Artist", (Action)(() => { Go("Favorite Songs", null); OpenArtist(song); }))); todo.Add(Tuple.Create("Album", (Action)(() => { Go("Favorite Songs", null); OpenAlbum(song); }))); todo.Add(Tuple.Create("Find", (Action)(() => { mine = false; Go("Search", null); find.Text = "sheila on 7"; })));
        foreach (var t in todo.Where(t => System.Text.RegularExpressions.Regex.IsMatch(t.Item1, "^(" + part + ")")))
        {
            asked.Clear(); t.Item2(); var w = System.Diagnostics.Stopwatch.StartNew(); Func<List<Tuple<Border, string>>> bareNow = () => asked.Where(a => !(a.Item1.Background is ImageBrush) && a.Item1.IsVisible).ToList();
            long cards_ = -1; do { foreach (var x in waits.ToList()) { waits.Remove(x); x.Value(); } App.Pump(); if (cards_ < 0 && asked.Where(a => !a.Item2.Contains(" / ")).All(a => a.Item1.Uid == "" && a.Item1.Background is ImageBrush)) cards_ = w.ElapsedMilliseconds; } while (w.ElapsedMilliseconds < 1500 || (w.ElapsedMilliseconds < 40000 && (waits.Count > 0 || U.Pending > 0 || bareNow().Count > 0)));
            var no = bareNow(); bare += no.Count; Console.WriteLine(t.Item1 + ": covers " + asked.Count + ", of the kind " + asked.Count(a => a.Item1.Uid == "kind") + " (cards: " + string.Join("; ", asked.Where(a => a.Item1.Uid == "kind" && !a.Item2.Contains(" / ")).Select(a => a.Item2)) + "), the cards after " + cards_ + " ms, empty " + no.Count + " in " + w.ElapsedMilliseconds / 1000 + "s" + (no.Count == 0 ? "" : ": " + string.Join("; ", no.Take(6).Select(a => a.Item2)))); if (!t.Item1.StartsWith("List")) App.Shot(dir + "/all-" + t.Item1.Replace('/', '-') + ".png"); find.Text = "";
        }
        every = false; K.Must(bare == 0, bare + " covers are empty");
    }
    // Reading the answers of the catalog, from samples; with MACAM_LIVE=1 also the real pages.
    void Catalog(string dir)
    {
        var a = Hits.Feed("{'feed':{'entry':[{'im:name':{'label':'Lagu'},'im:artist':{'label':'Tulus','attributes':{'href':'https://x/artist/tulus/55?uo=2'}},'im:collection':{'im:name':{'label':'Manusia'},'link':{'attributes':{'href':'https://x/album/m/77?uo=2'}}},'im:image':[{'label':'https://x/a/55x55bb.png'},{'label':'https://x/a/170x170bb.png'}],'link':[{'attributes':{'rel':'alternate','href':'p'}},{'attributes':{'rel':'enclosure','href':'https://x/s.m4a'}}],'id':{'label':'https://x/song'}}]}}".Replace('\'', '"')); K.Must(a.Count == 1 && a[0].AlbumId == "77" && a[0].ArtistId == "55" && a[0].File == "https://x/s.m4a" && Hits.Sized(a[0].Pic, 300) == "https://x/a/300x300bb.jpg", "catalog chart");
        var b = Hits.Found("{'results':[{'wrapperType':'collection'},{'wrapperType':'track','kind':'song','previewUrl':'https://x/1.m4a','trackName':'A','artistName':'B','collectionName':'C','trackTimeMillis':200000,'collectionId':9,'artistId':8,'artworkUrl100':'https://x/100x100bb.jpg'}]}".Replace('\'', '"')); K.Must(b.Count == 1 && b[0].Secs == 200 && b[0].AlbumId == "9", "catalog search");
        var f = Hits.Shared("{'data':[{'id':'q','title':'T','duration':90,'is_stream_gated':true,'user':{'name':'U'}},{'id':'z','title':'T','duration':90,'genre':'House','is_stream_gated':false,'user':{'name':'U'}}]}".Replace('\'', '"')); K.Must(f.Count == 1 && f[0].Free && f[0].File.Contains("/z/"), "free songs"); K.Must(Hits.Stations("[{'name':'R','url_resolved':'http://x/r','hls':0,'tags':'pop'},{'name':'H','url_resolved':'http://x/h.m3u','hls':0}]".Replace('\'', '"')).Count == 1, "stations");
        Remember(b, true); K.Must(all.Contains(b[0]) && Store.Read("music-online.txt").Count == 1, "added to library"); Remember(b, false); K.Must(!all.Contains(b[0]), "removed from library"); K.Must(Hits.Lists.Select(l => l[1] + l[3]).Distinct().Count() == Hits.Lists.Length, "lists differ");
        Full(true); App.Shot(dir + "/music-full.png"); Full(false); if (Hits.Off) return; var was = disk; disk = new List<Song>(); Join(); App.Patience = 9; find.Text = "";
        if (Environment.GetEnvironmentVariable("MACAM_LIVE") == "1") { Height = 5200; App.Patience = 14; foreach (var v in new[] { "Home", "New", "Radio", "Search", "All Playlists", "Made for You", "Music Videos" }) { var w = System.Diagnostics.Stopwatch.StartNew(); Go(v, null); UpdateLayout(); K.Must(w.ElapsedMilliseconds < 900, v + " opens slowly: " + w.ElapsedMilliseconds); var till7 = DateTime.Now.AddSeconds(8); do App.Shot(dir + "/live-" + v.ToLower().Replace(' ', '-') + ".png"); while (DateTime.Now < till7); } disk = was; Join(); return; }
        if (Environment.GetEnvironmentVariable("MACAM_LIVE") == "3") { Audit(dir); disk = was; Join(); return; }
        App.Patience = 15; foreach (var l in new[] { Hits.Lists[0], Hits.Lists[1], Hits.Lists.First(x => x[3] == "free:") }) { Open(Key_(l[3], l[1], l[2])); App.Shot(dir + "/live-list-" + l[3].Substring(0, 3) + ".png"); K.Must(got.ContainsKey(pick) && got[pick].Count > 20, l[1] + " is empty"); } var one = got[pick]; queue = got[Key_("top:id", Hits.Lists[0][1], Hits.Lists[0][2])].ToList(); qi = 0; Full(true); App.Shot(dir + "/live-full.png"); Full(false); OpenArtist(queue[0]); App.Shot(dir + "/live-artist.png"); Go("Search", "g:2"); App.Shot(dir + "/live-kind.png"); Go("Search", null); find.Text = "sheila on 7"; var till = DateTime.Now.AddSeconds(1); while (DateTime.Now < till) App.Shot(dir + "/live-find.png"); App.Shot(dir + "/live-find.png");
        // Really plays, without sound: a preview, a full song and a station.
        double loud = volume; volume = 0; foreach (var s in new[] { queue[0], one[0], Hits.Songs("radio:countrycode=ID")[0] }) { p.Volume = 0; p.Open(s, () => null); p.Play(); var end = DateTime.Now.AddSeconds(15); while (p.Position < 1 && DateTime.Now < end) System.Threading.Thread.Sleep(100); K.Must(p.Position >= 1, "does not play: " + s.Title); Console.WriteLine("plays " + s.File.Substring(0, 30) + " length " + (int)p.Length); p.Stop(); } volume = loud; find.Text = ""; disk = was; Join(); App.Patience = 6;
    }
}
