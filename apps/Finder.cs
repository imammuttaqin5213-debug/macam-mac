// Finder: the files of this computer in a Mac window. Copying, moving and deleting is done by
// Windows' own shell, so its questions and Undo work, and deleted files go to the Recycle Bin.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Windows.ApplicationModel.DataTransfer;
using Side = System.Windows.Controls.Dock;
using DataObject = System.Windows.DataObject;
using Clipboard = System.Windows.Clipboard;
using DragEventArgs = System.Windows.DragEventArgs;
using IOPath = System.IO.Path;

[assembly: System.Reflection.AssemblyTitle("Finder")]

static class Start
{
    [STAThread]
    static int Main(string[] a)
    {
        U.SideMark = 2;
        U.SideTone = 0xEDEDED;
        // --pick=<file>: another app wants files, as its Open dialog; the paths go there, one a line.
        Func<string, string> opt = k => a.Where(x => x.StartsWith("--" + k + "=")).Select(x => x.Substring(k.Length + 3)).FirstOrDefault();
        FinderWin.PickOut = opt("pick"); FinderWin.PickMany = a.Contains("--multi"); FinderWin.PickDirs = a.Contains("--folders"); FinderWin.PickTitle = opt("title");
        var ext = opt("types"); if (!string.IsNullOrEmpty(ext) && !ext.Split(';').Any(x => x == "*" || x == "*.*")) FinderWin.PickExt = ext.Split(';').Select(x => x.Trim().TrimStart('*')).Where(x => x.StartsWith(".")).ToArray();
        return App.Run(a, "Finder", arg => { var w = new FinderWin(); App.Win = w; w.Go(arg == "" || (FinderWin.PickOut != null && !Directory.Exists(arg)) ? "recents" : arg); return w; }, dir =>
        {
            var w = (FinderWin)App.Win; w.SelfCheck(dir);
        });
    }
}

class It { public string Path, Name, App, Sub, Kind = ""; public bool Dir, Drive, Head, Odd; public int Depth; public long Size = -1; public DateTime Mod, Made, Seen; public object Shell; }

static class Tags
{
    public static readonly string[] Names = { "Red", "Orange", "Yellow", "Green", "Blue", "Purple", "Gray" };
    public static readonly uint[] Colors = { 0xFF453A, 0xFF9F0A, 0xFFD60A, 0x32D74B, 0x5093F8, 0xBF5AF2, 0x98989D };
    const string K = @"HKCU\Software\MacamMac\Tags";
    public static int Of(string path) { return Reg.Int(K, path, 0); }
    public static void Set(string path, int i)
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(K.Substring(5))) if (i == 0) k.DeleteValue(path, false); else k.SetValue(path, i, Microsoft.Win32.RegistryValueKind.DWord);
    }
    public static IEnumerable<string> With(int i) { return Reg.Names(K).Where(p => Of(p) == i); }
}

// The macOS icons the user chose for apps: "part of the app's id=icon".
static class MacIcons
{
    static List<KeyValuePair<string, string>> map;
    public static BitmapSource For(string id)
    {
        if (map == null)
        {
            var f = IOPath.Combine(App.Dir, @"icons\map.txt");
            map = !File.Exists(f) ? new List<KeyValuePair<string, string>>() : File.ReadAllLines(f).Where(l => l.IndexOf('=') > 0 && l[0] != '#').Select(l => new KeyValuePair<string, string>(l.Substring(0, l.LastIndexOf('=')).Trim(), l.Substring(l.LastIndexOf('=') + 1).Trim())).ToList();
        }
        if (!global::Dock.On("macIcons")) return null; var hit = map.FirstOrDefault(m => id.IndexOf(m.Key, StringComparison.OrdinalIgnoreCase) >= 0); if (hit.Key == null) return null;
        return Win.Thumb(IOPath.Combine(App.Dir, "icons", new[] { "", "dark", "clear", "tinted" }[Math.Max(0, Math.Min(3, global::Dock.Get("iconStyle", 0)))], hit.Value + ".png"), 160);
    }
}

partial class FinderWin : MacWin
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FileOp { public IntPtr h; public int what; [MarshalAs(UnmanagedType.LPWStr)] public string from, to; public ushort flags; public int aborted; public IntPtr map; [MarshalAs(UnmanagedType.LPWStr)] public string title; }
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref FileOp o);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Info { public IntPtr icon; public int index, attr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfoW(string p, int attr, ref Info i, int size, int flags);

    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }, files = new ListBox { Style = (Style)U.Res["Files"] };
    readonly TextBlock title = U.T("", 15, true), status = U.T("", 11, false, "Text2");
    readonly TextBox find = new TextBox(); readonly Action openFind;
    readonly Slider size = new Slider { Style = (Style)U.Res["Range"], Minimum = 40, Maximum = 128, Width = 90 };
    readonly StackPanel pills = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 16, 6) };
    readonly Grid heads = new Grid();
    List<string> hist = new List<string>(); readonly Button back, fwd, share, tag; int at = -1, run; bool quiet; string sort = "Name", cat = "All", group = "None"; bool down;
    // How the files are shown: 0 icons, 1 list, 2 columns, 3 gallery.
    int mode; bool list { get { return mode == 1 || mode == 2; } } bool peek, pathOn, statusOn, dirsTop; static bool reveal;
    readonly DockPanel body = new DockPanel { ClipToBounds = true }, filesBox = new DockPanel(); readonly StackPanel cols = new StackPanel { Orientation = Orientation.Horizontal }, path = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 14, 0), Height = 24 };
    readonly Border pane = new Border { Width = 236, BorderThickness = new Thickness(1, 0, 0, 0) }, pathLine, footLine; readonly Image big = new Image { Margin = new Thickness(24, 14, 24, 14), Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly }; readonly Border[] views = new Border[4]; readonly Border[] seps = new Border[3];
    readonly HashSet<string> open = new HashSet<string>(); readonly Dictionary<string, List<It>> kids = new Dictionary<string, List<It>>(); List<string> first; readonly Border air = new Border { Visibility = Visibility.Collapsed };
    class Tab { public List<string> Hist = new List<string>(); public int At = -1; } readonly List<Tab> tabs = new List<Tab> { new Tab() }; Tab tab; readonly Grid tabBar = new Grid { Height = 28, Margin = new Thickness(10, 0, 10, 6), Visibility = Visibility.Collapsed };
    List<It> all = new List<It>(); FileSystemWatcher watch; readonly DispatcherTimer again = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }, typing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
    const string Me = @"HKCU\Software\MacamMac";
    public static string PickOut, PickTitle; public static bool PickMany, PickDirs; public static string[] PickExt; Button pickOk;
    static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string F(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }
    static string Downloads { get { var p = Environment.ExpandEnvironmentVariables(Reg.Str(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", "{374DE290-123F-4565-9164-39C4925E467B}")); return p != "" ? p : IOPath.Combine(Home, "Downloads"); } }

    public FinderWin() : base("Finder", "finder.png", 860, 560, 190)
    {
        App.Win = this; LeftSide.Children.Add(side); side.Margin = new Thickness(0, 10, 0, 0); mode = Math.Max(0, Math.Min(3, Reg.Int(Me, "finderView", 0))); peek = Reg.Int(Me, "finderPeek", 0) != 0; pathOn = Reg.Int(Me, "finderPath", 0) != 0; statusOn = Reg.Int(Me, "finderStatus", 1) != 0; dirsTop = Reg.Int(Me, "finderTop", 0) != 0; group = Reg.Str(Me, "finderGroup", "None"); tab = tabs[0]; hist = tab.Hist; size.Value = Reg.Int(Me, "finderSize", 64);
        side.SelectionChanged += (s, e) => { var it = side.SelectedItem as ListBoxItem; if (!quiet && it != null) Go((string)it.Tag); };

        var bar = new DockPanel { Margin = new Thickness(10, 10, 12, 8), Background = Brushes.Transparent, LastChildFill = false };
        back = Tool(0xE76B, "Back", () => Step(-1)); fwd = Tool(0xE76C, "Forward", () => Step(1));
        var searchCaps = CapsSearch(find, 160); openFind = (Action)searchCaps.Tag;
        find.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { find.Text = ""; files.Focus(); e.Handled = true; } if (e.Key == Key.Down) files.Focus(); };
        find.TextChanged += (s, e) => { typing.Stop(); typing.Start(); }; typing.Tick += (s, e) => { typing.Stop(); Load(); };
        Button groupB = null, more = null; share = tag = null;
        more = Tool(0xE712, "More", () => Hang(more, FolderMenu())); tag = Tool(TagSign, "Tags", () => Hang(tag, TagMenu())); share = Tool(ShareSign, "Share", () => Hang(share, ShareMenu()));
        groupB = Tool(GroupSign, "Group by", () => Hang(groupB, GroupMenu())); groupB.Width = 46; var gc = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(3, 0, 0, 0) }; var gp = (FrameworkElement)groupB.Content; groupB.Content = null; gc.Children.Add(gp); var ch = U.Icon(0xE70D, 8, "Text"); ch.Margin = new Thickness(5, 1, 0, 0); gc.Children.Add(ch); groupB.Content = gc;
        var vs = new List<UIElement>(); string[] signs = { IconsSign, ListSign, ColsSign, GallerySign }, says = { "Show items as icons", "Show items in a list", "Show items in columns", "Show items in a gallery" };
        for (int i = 0; i < 4; i++) { int n = i; if (i > 0) vs.Add(seps[i - 1] = U.Dyn(new Border { Width = 1, Height = 16 }, Border.BackgroundProperty, "Line")); vs.Add(views[i] = new Border { CornerRadius = new CornerRadius(13), Height = 26, Child = Tool(signs[i], says[i], () => View(n)) }); }
        Border lead = Caps(back, U.Dyn(new Border { Width = 1, Height = 16 }, Border.BackgroundProperty, "Line"), fwd), a1 = Caps(vs.ToArray()), a2 = Caps(groupB), a3 = Caps(share, tag, more); bar.Children.Add(lead); title.Margin = new Thickness(12, 0, 8, 1); title.Opacity = .8; bar.Children.Add(title);
        foreach (var x in new[] { searchCaps, a3, a2, a1 }) { DockPanel.SetDock(x, Side.Right); x.Margin = new Thickness(10, 0, 0, 0); bar.Children.Add(x); }
        bar.SizeChanged += (s, e) => title.MaxWidth = Math.Max(40, bar.ActualWidth - 440);
        var foot = new DockPanel { Margin = new Thickness(14, 3, 14, 4), Height = 22 }; DockPanel.SetDock(size, Side.Right); AutomationProperties.SetName(size, "Icon size"); foot.Children.Add(size); foot.Children.Add(status); status.HorizontalAlignment = HorizontalAlignment.Center; status.Margin = new Thickness(90, 0, 0, 0);
        footLine = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = foot, Visibility = statusOn ? Visibility.Visible : Visibility.Collapsed }, Border.BorderBrushProperty, "Line"); pathLine = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = new ScrollViewer { Content = path, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false }, Visibility = pathOn ? Visibility.Visible : Visibility.Collapsed }, Border.BorderBrushProperty, "Line");
        foreach (UIElement x in new UIElement[] { bar, tabBar, pills }) DockPanel.SetDock(x, Side.Top); DockPanel.SetDock(footLine, Side.Bottom); DockPanel.SetDock(pathLine, Side.Bottom); DockPanel.SetDock(heads, Side.Top); filesBox.Children.Add(heads); filesBox.Children.Add(files);
        RightSide.Children.Add(bar); RightSide.Children.Add(tabBar); if (PickOut != null) RightSide.Children.Add(PickBar()); RightSide.Children.Add(footLine); RightSide.Children.Add(pathLine); RightSide.Children.Add(pills); RightSide.Children.Add(body);
        U.Dyn(pane, Border.BorderBrushProperty, "Line"); U.Dyn(pane, Border.BackgroundProperty, "SideBg"); Air(); Arrange(); body.SizeChanged += (s, e) => { if (mode == 2 && Math.Abs(e.PreviousSize.Width - e.NewSize.Width) > 1) Parents(); };
        files.PreviewMouseWheel += (s, e) => { if (mode != 3) return; Sv().ScrollToHorizontalOffset(Sv().HorizontalOffset - e.Delta); e.Handled = true; };
        ScrollViewer.SetHorizontalScrollBarVisibility(files, ScrollBarVisibility.Disabled);
        size.ValueChanged += (s, e) => { foreach (ListBoxItem i in files.Items) { var c = i.Content as FrameworkElement; if (c != null && !list) Fit(i); } };
        size.PreviewMouseLeftButtonUp += (s, e) => Reg.Set(Me, "finderSize", (int)size.Value); size.LostKeyboardFocus += (s, e) => Reg.Set(Me, "finderSize", (int)size.Value);

        files.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((s, e) => Icons()));
        files.SelectionChanged += (s, e) => { foreach (ListBoxItem i in e.AddedItems.Cast<object>().Concat(e.RemovedItems.Cast<object>()).OfType<ListBoxItem>()) Paint(i); Status(); Peek(); };
        files.MouseDoubleClick += (s, e) => { var i = Hit(e.OriginalSource); if (i != null && e.ChangedButton == MouseButton.Left && !(e.OriginalSource is TextBox)) Open(); };
        files.PreviewMouseLeftButtonDown += (s, e) => { grab = Hit(e.OriginalSource) != null && !(Up<TextBox>(e.OriginalSource) != null) ? (Point?)e.GetPosition(this) : null; if (Hit(e.OriginalSource) == null && Up<System.Windows.Controls.Primitives.ScrollBar>(e.OriginalSource) == null) { files.UnselectAll(); files.Focus(); } };
        files.PreviewMouseMove += (s, e) => Drag(e); files.PreviewMouseLeftButtonUp += (s, e) => grab = null;
        files.PreviewMouseRightButtonUp += (s, e) => { var i = Hit(e.OriginalSource); if (i == null) files.UnselectAll(); else if (!i.IsSelected) { files.UnselectAll(); i.IsSelected = true; } var m = i == null ? FolderMenu() : FileMenu(); if (m.Items.Count > 0) { m.PlacementTarget = files; m.IsOpen = true; } e.Handled = true; };
        files.AllowDrop = true; files.DragOver += (s, e) => { e.Effects = Wanted(e, Under(e)); e.Handled = true; if (e.Effects != DragDropEffects.None && Reg.Int(Me, "finderSpring", 1) != 0) Spring(Under(e)); }; files.Drop += (s, e) => Dropped(e, Under(e));
        side.PreviewMouseRightButtonUp += (s, e) => SideMenu(e); side.AllowDrop = true; side.DragOver += (s, e) => { e.Effects = Wanted(e, SideUnder(e)); e.Handled = true; if (e.Effects != DragDropEffects.None && Reg.Int(Me, "finderSpring", 1) != 0) Spring(SideUnder(e)); }; side.Drop += (s, e) => Dropped(e, SideUnder(e));
        PreviewMouseDown += (s, e) => { if (e.ChangedButton == MouseButton.XButton1) Step(-1); if (e.ChangedButton == MouseButton.XButton2) Step(1); };
        KeyDown += Keys; again.Tick += (s, e) => { again.Stop(); if (editing) return; Load(true); };
        Closed += (s, e) => { if (watch != null) watch.Dispose(); };
        ReadPinned(); Activated += (s, e) => { ReadPinned(); if (at >= 0 && (Here == "pc" || Here == "trash")) Load(true); };
    }

    // ---- Places --------------------------------------------------------------
    string Here { get { return hist[at]; } }
    string Folder { get { return at >= 0 && IOPath.IsPathRooted(Here) ? Here : null; } }
    public override string Current { get { return Here; } }
    public override void Refresh() { Load(true); }
    protected override void Asked(string arg) { if (arg != "") Go(arg); }
    public override void Go(string p)
    {
        if (IOPath.IsPathRooted(p)) { if (p.Length > 3) p = p.TrimEnd('\\'); if (!Directory.Exists(p)) { Tell("The folder “" + IOPath.GetFileName(p) + "” can't be found", "It may have been moved or renamed."); if (at >= 0) return; p = Home; } }
        if (at >= 0 && Here == p) { Load(true); return; }
        hist.RemoveRange(at + 1, hist.Count - at - 1); hist.Add(p); at++; Arrive();
    }
    void Step(int d) { if (at + d >= 0 && at + d < hist.Count) { at += d; Arrive(); } }
    void Arrive()
    {
        quiet = true; find.Text = ""; quiet = false; typing.Stop(); back.IsEnabled = at > 0; fwd.IsEnabled = at < hist.Count - 1; title.Text = NameOf(Here) + (Here == F(Environment.SpecialFolder.MyDocuments) || Here == F(Environment.SpecialFolder.DesktopDirectory) ? " — Local" : ""); Title = "Finder"; Places(); cat = "All"; tab.At = at; open.Clear(); kids.Clear(); air.Visibility = Here == "airdrop" ? Visibility.Visible : Visibility.Collapsed; body.Visibility = Here == "airdrop" ? Visibility.Hidden : Visibility.Visible; TabStrip(); Crumbs(); Watch(); Load(); if (mode == 2) Parents(); Peek();
        files.Focus();
    }
    static string NameOf(string p)
    {
        if (p.StartsWith("smart:")) { var sm = Smart.Of(p); return sm == null ? "Smart Folder" : sm.Name; } if (p == "recents") return "Recents"; if (p == "apps") return "Applications"; if (p == "airdrop") return "AirDrop"; if (p.Equals(Environment.ExpandEnvironmentVariables("%PUBLIC%"), StringComparison.OrdinalIgnoreCase)) return "Shared"; if (p == "pc") return "This PC"; if (p == "trash") return "Trash"; if (p.StartsWith("tag:")) return Tags.Names[int.Parse(p.Substring(4)) - 1];
        if (p.Length <= 3) { var d = new DriveInfo(p); return (d.IsReady && d.VolumeLabel != "" ? d.VolumeLabel : "Local Disk") + " (" + p.Substring(0, 2) + ")"; }
        return p == F(Environment.SpecialFolder.MyPictures) ? "Images" : p == F(Environment.SpecialFolder.MyVideos) ? "Movies" : p == Downloads ? "Downloads" : p == F(Environment.SpecialFolder.MyDocuments) ? "Documents" : IOPath.GetFileName(p);
    }
    // The folders File Explorer keeps under Quick access, in its order. Until they are read: the usual ones.
    static List<string> pinned; static readonly List<string> Usual = new List<string> { F(Environment.SpecialFolder.DesktopDirectory), Downloads, F(Environment.SpecialFolder.MyDocuments), F(Environment.SpecialFolder.MyPictures), F(Environment.SpecialFolder.MyMusic), F(Environment.SpecialFolder.MyVideos) };
    static string TintOf(object sign) { return (sign as string) == DeskSign ? "TintTeal" : (sign as string) == DocSign ? "TintOrange" : (sign as string) == DownSign ? "TintGreen" : U.Tint(sign); }
    static object GlyphOf(string p)
    {
        return p == F(Environment.SpecialFolder.DesktopDirectory) ? DeskSign : p == F(Environment.SpecialFolder.MyDocuments) ? DocSign : p == Downloads ? (object)DownSign : p == F(Environment.SpecialFolder.MyPictures) ? 0xE8B9 : p == F(Environment.SpecialFolder.MyMusic) ? 0xE8D6 : p == F(Environment.SpecialFolder.MyVideos) ? 0xE8B2 : 0xE8B7;
    }
    static List<string> Quick()
    {
        dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")), f = sh.NameSpace("shell:::{679f85cb-0220-4080-b29b-5540cc05aab6}"); var r = new List<string>(); if (f == null) return r;
        foreach (dynamic i in f.Items()) { var p = (string)i.Path; if (IOPath.IsPathRooted(p) && p.Length > 3 && Directory.Exists(p) && !r.Contains(p)) r.Add(p); } return r;
    }
    void ReadPinned()
    {
        var t = new Thread(() => { List<string> r; try { r = Sta(Quick); } catch (Exception e) { App.Log(e); return; } Dispatcher.BeginInvoke((Action)(() => { if (r.Count == 0 || pinned != null && r.SequenceEqual(pinned)) return; pinned = r; if (at >= 0) Places(); })); });
        t.IsBackground = true; t.Start();
    }
    void Places()
    {
        quiet = true; side.Items.Clear(); object now = null;
        Action<string> head = t => { var h = U.T(U.Look == 3 ? t.ToUpper() : t, 11, true, U.Look == 3 ? "SideCap" : "Text2"); side.Items.Add(new ListBoxItem { Content = h, IsEnabled = false, Height = 24, Margin = new Thickness(0, side.Items.Count == 0 ? 0 : 10, 0, 0) }); };
        Action<string, string, object, uint, string> put = (id, name, sign, dot, tone) =>
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal }; FrameworkElement i = dot != 0 ? new Ellipse { Width = 11, Height = 11, Fill = U.B(dot), Margin = new Thickness(3.5, 0, 3.5, 0) } : sign is string ? U.Dyn(new System.Windows.Shapes.Path { Data = Geometry.Parse((string)sign), StrokeThickness = 1.45, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Height = 16, VerticalAlignment = VerticalAlignment.Center }, Shape.StrokeProperty, tone) : U.Icon((int)sign, 15, tone); if (dot == 0) i.Width = 18; r.Children.Add(i);
            var t = U.T(name); t.ClearValue(TextBlock.ForegroundProperty); t.Margin = new Thickness(7, 0, 0, 1); t.MaxWidth = 122; if (id == Here) t.FontWeight = FontWeights.SemiBold; r.Children.Add(t); var it = new ListBoxItem { Content = r, Tag = id, Height = 28 }; AutomationProperties.SetName(it, name);
            if (id == Here) now = it; side.Items.Add(it);
        };
        Action<string, string, int, uint> add = (id, name, glyph, dot) => put(id, name, glyph, dot, U.Tint(glyph)), grey = (id, name, glyph, dot) => put(id, name, glyph, dot, "Text2");
        put("recents", "Recents", ClockSign, 0, "TintBlue"); var pub = Environment.ExpandEnvironmentVariables("%PUBLIC%"); if (Directory.Exists(pub)) put(pub, "Shared", SharedSign, 0, "TintGreen");
        head("Favorites"); put("apps", "Applications", AppSign, 0, "TintIndigo");
        foreach (var p in pinned ?? Usual) if (p != pub) put(p, NameOf(p), GlyphOf(p), 0, TintOf(GlyphOf(p))); if (!(pinned ?? Usual).Contains(Home)) add(Home, IOPath.GetFileName(Home), 0xE80F, 0);
        foreach (var r in Smart.All) put("smart:" + r.Id, r.Name, GearSign, 0, "TintPurple"); head("Locations"); var od = Environment.GetEnvironmentVariable("OneDrive"); if (!string.IsNullOrEmpty(od) && Directory.Exists(od)) put(od, "OneDrive", CloudSign, 0, "Text2");
        put("airdrop", "AirDrop", AirSign, 0, "Text2"); grey("pc", "This PC", 0xE7F4, 0); foreach (var d in DriveInfo.GetDrives().Where(x => x.IsReady)) grey(d.Name, NameOf(d.Name), 0xEDA2, 0); put("trash", "Trash", TrashSign, 0, "Text2");
        head("Tags"); for (int i = 0; i < 7; i++) add("tag:" + (i + 1), Tags.Names[i], 0, Tags.Colors[i]);
        side.SelectedItem = now; quiet = false;
    }

    // ---- Reading ---------------------------------------------------------------
    void Watch()
    {
        if (watch != null) { watch.Dispose(); watch = null; } if (Folder == null) return;
        try
        {
            watch = new FileSystemWatcher(Folder) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite };
            Action go = () => Dispatcher.BeginInvoke((Action)(() => { again.Stop(); again.Start(); })); watch.Created += (s, e) => go(); watch.Deleted += (s, e) => go(); watch.Renamed += (s, e) => go(); watch.Changed += (s, e) => go(); watch.EnableRaisingEvents = true;
        }
        catch (Exception e) { if (watch != null) watch.Dispose(); watch = null; if (!(e is IOException || e is ArgumentException || e is UnauthorizedAccessException)) App.Log(e); }   // Without it the page just doesn't follow changes.
    }
    static It FileIt(FileSystemInfo f)
    {
        var d = f is DirectoryInfo; var n = f.Name; if (!d && n.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
        return new It { Path = f.FullName, Name = n, Dir = d, Size = d ? -1 : ((FileInfo)f).Length, Mod = f.LastWriteTime, Made = f.CreationTime, Seen = f.LastAccessTime, Kind = d ? "Folder" : "" };
    }
    static It PathIt(string p) { return Directory.Exists(p) ? FileIt(new DirectoryInfo(p)) : File.Exists(p) ? FileIt(new FileInfo(p)) : null; }
    // As in File Explorer: hidden files only when it shows them too.
    static readonly FileAttributes Unseen = Reg.Int(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", 2) == 1 ? FileAttributes.System : FileAttributes.Hidden | FileAttributes.System;
    // Like macOS, names starting with a dot (apps' settings folders) stay out of sight unless hidden files are shown.
    static bool Shown(FileSystemInfo f) { return reveal ? (f.Attributes & FileAttributes.System) == 0 : (f.Attributes & Unseen) == 0 && ((Unseen & FileAttributes.Hidden) == 0 || !f.Name.StartsWith(".")); }
    static List<It> Read(string p, string q, Func<bool> stop)
    {
        if (p == "apps") return Win.Apps().Where(a => !a.Key.StartsWith("http", StringComparison.OrdinalIgnoreCase)).Select(a => new It { App = a.Key, Path = a.Key, Name = a.Value, Kind = "Application" }).ToList();
        if (p == "pc") return DriveInfo.GetDrives().Where(d => d.IsReady).Select(d => new It { Path = d.Name, Name = NameOf(d.Name), Dir = true, Drive = true, Kind = "Disk", Sub = Win.Size(d.AvailableFreeSpace) + " available" }).ToList();
        if (p.StartsWith("tag:")) return Tags.With(int.Parse(p.Substring(4))).Select(PathIt).Where(x => x != null).ToList();
        if (p == "recents") return Recent(); if (p.StartsWith("smart:")) return SmartRead(p, stop);
        if (p == "trash") return Trash(); if (p == "airdrop") return new List<It>();
        var r = new List<It>();
        if (string.IsNullOrEmpty(q)) { foreach (var f in new DirectoryInfo(p).EnumerateFileSystemInfos()) if (Shown(f)) try { r.Add(FileIt(f)); } catch (IOException) { } return r; }
        var todo = new Queue<string>(); todo.Enqueue(!App.Testing && Reg.Int(Me, "finderScope", 0) == 1 ? Home : p);   // The nearest folders first.
        while (todo.Count > 0 && r.Count < 300 && !stop())
            try { foreach (var f in new DirectoryInfo(todo.Dequeue()).EnumerateFileSystemInfos()) { if (!Shown(f)) continue; if (f.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) r.Add(FileIt(f)); if (f is DirectoryInfo && (f.Attributes & FileAttributes.ReparsePoint) == 0) todo.Enqueue(f.FullName); } }
            catch (UnauthorizedAccessException) { } catch (IOException) { }
        return r;
    }
    static readonly object shell = new object();   // One at a time: threads would share the shell's objects.
    static T Sta<T>(Func<T> f)
    {
        T r = default(T); Exception x = null; var t = new Thread(() => { try { r = f(); } catch (Exception e) { x = e; } }); t.SetApartmentState(ApartmentState.STA); lock (shell) { t.Start(); t.Join(); } if (x != null) throw new InvalidOperationException(x.Message, x); return r;
    }
    static string Target(string lnk) { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); return (string)sh.CreateShortcut(lnk).TargetPath; }
    static List<It> Recent()
    {
        return Sta(() =>
        {
            var r = new List<It>();
            foreach (var f in new DirectoryInfo(F(Environment.SpecialFolder.Recent)).GetFiles("*.lnk").OrderByDescending(x => x.LastWriteTime).Take(150))
            {
                string t = ""; try { t = Target(f.FullName); } catch (COMException) { } if (t == "" || !File.Exists(t) || r.Any(x => x.Path == t)) continue; var i = PathIt(t); i.Mod = f.LastWriteTime; r.Add(i); if (r.Count == 60) break;
            }
            return r;
        });
    }
    static List<It> Trash()
    {
        return Sta(() =>
        {
            var r = new List<It>(); dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); foreach (dynamic i in sh.NameSpace(10).Items()) { bool d = i.IsFolder && Directory.Exists((string)i.Path); r.Add(new It { Path = (string)i.Path, Name = (string)i.Name, Dir = d, Kind = d ? "Folder" : (string)i.Type, Size = d ? -1 : Convert.ToInt64(i.Size), Mod = (DateTime)i.ModifyDate }); }
            return r;
        });
    }
    void Load(bool keep = false)
    {
        if (at < 0 || quiet) return; int my = ++run; var p = Here; var q = find.Text.Trim(); var sel = keep ? Sel().Select(x => x.Path).ToList() : new List<string>(); if (!keep) Sv().ScrollToTop();
        if (q != "" && Folder != null) status.Text = "Searching…";
        U.Async(() => Read(p, Folder == null ? null : q, () => my != run), l =>
        {
            if (my != run) return; if (q != "" && Folder == null) l = l.Where(x => x.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList(); all = l; if (first != null) { sel = first.Count == 1 && first[0] == "" ? null : first; first = null; } Fill(sel);
        }, e => { if (my != run) return; all = new List<It>(); Fill(sel); status.Text = e is UnauthorizedAccessException || e.InnerException is UnauthorizedAccessException ? "You don't have permission to open this folder" : e.Message; });
    }

    // ---- Showing ----------------------------------------------------------------
    void Sort(string k) { down = sort == k && mode == 1 && !down; sort = k; Fill(Sel().Select(x => x.Path).ToList()); }
    static readonly string[] Sorts = { "Name", "Kind", "Date Last Opened", "Date Modified", "Date Created", "Size", "Tags" };
    const string IconsSign = "M2,2H6.6V6.6H2ZM9.4,2H14V6.6H9.4ZM2,9.4H6.6V14H2ZM9.4,9.4H14V14H9.4Z", ListSign = "M1.8,3.5H2.2M5,3.5H14.5M1.8,8H2.2M5,8H14.5M1.8,12.5H2.2M5,12.5H14.5", ColsSign = "M2.5,2.8H13.5A1,1,0,0,1,14.5,3.8V12.2A1,1,0,0,1,13.5,13.2H2.5A1,1,0,0,1,1.5,12.2V3.8A1,1,0,0,1,2.5,2.8ZM5.8,2.8V13.2M10.2,2.8V13.2", GallerySign = "M2.5,2.3H13.5A1,1,0,0,1,14.5,3.3V9A1,1,0,0,1,13.5,10H2.5A1,1,0,0,1,1.5,9V3.3A1,1,0,0,1,2.5,2.3ZM2,13.2H2.4M5.1,13.2H5.5M8.2,13.2H8.6M11.3,13.2H11.7M14,13.2H14.2",
        GroupSign = "M1.8,2H14.2M2,4.5H4.6V7H2ZM6.7,4.5H9.3V7H6.7ZM11.4,4.5H14V7H11.4ZM1.8,9.3H14.2M2,11.8H4.6V14.3H2ZM6.7,11.8H9.3V14.3H6.7ZM11.4,11.8H14V14.3H11.4Z", TagSign = "M9.4,2H13.2A0.9,0.9,0,0,1,14.1,2.9V6.7A1,1,0,0,1,13.8,7.4L7.5,13.8A1,1,0,0,1,6.1,13.8L2.3,10A1,1,0,0,1,2.3,8.6L8.7,2.3A1,1,0,0,1,9.4,2ZM11.5,4.6V4.7", DeskSign = "M3,3H13A1.5,1.5,0,0,1,14.5,4.5V11.5A1.5,1.5,0,0,1,13,13H3A1.5,1.5,0,0,1,1.5,11.5V4.5A1.5,1.5,0,0,1,3,3ZM4,10.9H12M4,10.4H12", DocSign = "M4.3,1.6H9L13,5.6V13A1.4,1.4,0,0,1,11.6,14.4H4.3A1.4,1.4,0,0,1,2.9,13V3A1.4,1.4,0,0,1,4.3,1.6ZM8.8,1.8V5.8H12.8", DownSign = "M8,1.6A6.4,6.4,0,1,1,7.99,1.6ZM8,4.8V11M5.4,8.6L8,11.1L10.6,8.6", ClockSign = "M8,1.6A6.4,6.4,0,1,1,7.99,1.6ZM8,4.4V8.2H4.9",
        SharedSign = "M8,13H3A1.5,1.5,0,0,1,1.5,11.5V4A1.3,1.3,0,0,1,2.8,2.7H5.6L7,4.2H12.5A1.5,1.5,0,0,1,14,5.7V6.3M1.5,6.4H8.8M12,8.2A1.4,1.4,0,1,1,11.99,8.2ZM9.4,14A2.6,2.2,0,0,1,14.6,14Z", TrashSign = "M2.3,3.9H13.7M6,3.9V2.3H10V3.9M3.6,3.9L4.3,13.2A1.2,1.2,0,0,0,5.5,14.4H10.5A1.2,1.2,0,0,0,11.7,13.2L12.4,3.9M6.3,6.5L6.5,11.9M9.7,6.5L9.5,11.9M8,6.5V11.9", CloudSign = "M4.4,12.6A3,3,0,0,1,4.2,6.7A4.1,4.1,0,0,1,12,7.3A2.7,2.7,0,0,1,12,12.6Z",
        AppSign = "M8.8,2.2L3.4,13.2M7.2,2.2L12.8,13.2M1.4,10H9M12,10H14.6";
    static Brush Marked { get { var b = U.Res["Accent"] as SolidColorBrush; return b != null && b.Color.R == 0 && b.Color.B > 240 ? U.B(0x2962D9) : (Brush)U.Res["Accent"]; } }   // The blue of a chosen file, measured.
    bool Narrow { get { return mode == 2 || peek; } }
    int fills;
    void View(int n)
    {
        mode = n; Reg.Set(Me, "finderView", n); Arrange(); Fill(Sel().Select(x => x.Path).ToList()); if (n == 2) Parents(); Peek();
    }
    void TogglePeek() { peek = !peek; Reg.Set(Me, "finderPeek", peek ? 1 : 0); View(mode); }
    void Arrange()
    {
        pane.Width = mode < 2 ? 320 : 236;
        for (int i = 0; i < 4; i++) if (mode == i) U.Dyn(views[i], Border.BackgroundProperty, "Ctl"); else views[i].Background = null; for (int i = 0; i < 3; i++) seps[i].Opacity = mode == i || mode == i + 1 ? 0 : 1;
        body.Children.Clear(); cols.Children.Clear(); filesBox.Height = double.NaN; if (mode > 1 || peek) { DockPanel.SetDock(pane, Side.Right); body.Children.Add(pane); }
        if (mode == 2) { DockPanel.SetDock(cols, Side.Left); body.Children.Add(cols); }
        if (mode == 3) { DockPanel.SetDock(filesBox, Side.Bottom); filesBox.Height = 92; body.Children.Add(filesBox); body.Children.Add(big); } else body.Children.Add(filesBox);
    }

    // ---- Groups, and folders opened inside the list -------------------------------
    static string When(DateTime d)
    {
        var t = DateTime.Today; if (d.Year < 1980) return "Unknown"; if (d >= t) return "Today"; if (d >= t.AddDays(-1)) return "Yesterday"; if (d >= t.AddDays(-7)) return "Previous 7 Days"; if (d >= t.AddDays(-30)) return "Previous 30 Days"; return d.Year == t.Year ? d.ToString("MMMM", System.Globalization.CultureInfo.InvariantCulture) : d.Year.ToString();
    }
    static readonly Dictionary<string, string> openers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    [DllImport("shlwapi", CharSet = CharSet.Unicode)] static extern int AssocQueryStringW(int flags, int what, string ext, string extra, System.Text.StringBuilder r, ref int n);
    static string Opener(It i)
    {
        if (i.Dir) return "Finder"; var x = IOPath.GetExtension(i.Path); string r; if (x == "") return "Other"; if (openers.TryGetValue(x, out r)) return r;
        int n = 260; var b = new System.Text.StringBuilder(n); r = AssocQueryStringW(0, 4, x, null, b, ref n) == 0 && b.Length > 0 ? b.ToString() : "Other"; return openers[x] = r;
    }
    string GroupOf(It i)
    {
        if (group == "Kind") return i.Dir ? "Folders" : Kind(i); if (group == "Application") return Opener(i); if (group == "Date Modified") return When(i.Mod); if (group == "Date Last Opened") return When(i.Seen); if (group == "Date Created" || group == "Date Added") return When(i.Made);
        if (group == "Tags") { int t = Tags.Of(i.Path); return t == 0 ? "No Tags" : Tags.Names[t - 1]; }
        if (group == "Size") return i.Size < 0 ? "Folders" : i.Size > 1000000000 ? "Over 1 GB" : i.Size > 100000000 ? "100 MB to 1 GB" : i.Size > 1000000 ? "1 MB to 100 MB" : i.Size > 10000 ? "10 KB to 1 MB" : "Up to 10 KB";
        var c = i.Name.Length > 0 ? char.ToUpper(i.Name[0]) : '#'; return char.IsLetter(c) ? c.ToString() : "#";
    }
    List<It> Grouped(List<It> l)
    {
        Func<It, DateTime> date = i => group == "Date Modified" ? i.Mod : group == "Date Last Opened" ? i.Seen : i.Made; var g = l.GroupBy(i => GroupOf(i)).ToList();
        g = (group.StartsWith("Date") ? g.OrderByDescending(x => x.Max(date)) : group == "Size" ? g.OrderByDescending(x => x.Max(i => i.Size)) : group == "Tags" ? g.OrderBy(x => x.Key == "No Tags" ? 9 : Array.IndexOf(Tags.Names, x.Key)) : g.OrderBy(x => x.Key, Nat)).ToList();
        var r = new List<It>(); foreach (var x in g) { r.Add(new It { Head = true, Name = x.Key, Path = "" }); r.AddRange(x); } return r;
    }
    List<It> Opened(List<It> l, int depth)
    {
        var r = new List<It>(); foreach (var i in l) { i.Depth = depth; r.Add(i); List<It> k; if (i.Dir && open.Contains(i.Path) && kids.TryGetValue(i.Path, out k)) r.AddRange(Opened(k.OrderBy(x => x.Name, Nat).ToList(), depth + 1)); } return r;
    }
    void Twist(It i)
    {
        var keep = Sel().Select(x => x.Path).ToList(); if (open.Remove(i.Path)) { Fill(keep); return; }
        var p = i.Path; U.Async(() => Read(p, null, () => false), l => { kids[p] = l; open.Add(p); Fill(keep); }, e => Tell("The folder can't be opened", e is UnauthorizedAccessException ? "You don't have permission to see its contents." : e.Message));
    }
    ContextMenu GroupMenu()
    {
        var m = new ContextMenu(); foreach (var x in new[] { "None", "Name", "Kind", "Application", "Date Last Opened", "Date Added", "Date Modified", "Date Created", "Size", "Tags" }) { var k = x; m.Items.Add(Mi(k, () => { group = k; Reg.Set(Me, "finderGroup", k); Fill(Sel().Select(y => y.Path).ToList()); }, null, group == k)); if (x == "None") m.Items.Add(new Separator()); }
        m.Items.Add(new Separator()); var by = new MenuItem { Header = "Sort By" }; foreach (var x in Sorts) { var k = x; by.Items.Add(Mi(k, () => Sort(k), null, sort == k)); } m.Items.Add(by); return m;
    }
    class LessC : System.Windows.Data.IValueConverter
    {
        public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c) { return Math.Max(60, (double)v - 24); } public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) { return v; }
    }
    static readonly LessC Less = new LessC();

    // ---- The columns: the folders above, this folder, and what is in the chosen one ---------
    void Parents()
    {
        cols.Children.Clear(); if (Folder == null) return; int room = Math.Max(1, (int)((body.ActualWidth - 236 - 190) / 180)); var up = new List<string>(); var p = Folder; while (up.Count < room && (p = IOPath.GetDirectoryName(p)) != null) up.Insert(0, p);
        string prev = null; for (int i = up.Count - 1; i >= 0; i--) { prev = i == up.Count - 1 ? Folder : up[i + 1]; var dir = up[i]; cols.Children.Insert(0, Column(dir, prev, x => { if (x.Dir) Go(x.Path); else { first = new List<string> { x.Path }; Go(dir); } }, 180)); }
    }
    FrameworkElement Column(string dir, string mark, Action<It> click, double w)
    {
        var l = new ListBox { Style = (Style)U.Res["Files"], SelectionMode = SelectionMode.Single, ItemsPanel = Panel(1) }; ScrollViewer.SetHorizontalScrollBarVisibility(l, ScrollBarVisibility.Disabled);
        U.Async(() => Read(dir, null, () => false).OrderBy(x => x.Name, Nat).Take(1000).ToList(), r =>
        {
            ListBoxItem on = null; foreach (var i in r)
            {
                var me = i; var d = new DockPanel { Height = 24, Margin = new Thickness(8, 0, 8, 0) }; var pic = new Image { Width = 17, Height = 17, Source = i.Dir ? FolderPic(i.Path) : null }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); d.Children.Add(pic); if (i.Dir) { var ch = U.Icon(0xE76C, 8, "Text2"); DockPanel.SetDock(ch, Side.Right); d.Children.Add(ch); }
                var t = U.T(i.Name); t.Margin = new Thickness(7, 0, 4, 1); d.Children.Add(t); var it = new ListBoxItem { Tag = i, Content = new Border { CornerRadius = new CornerRadius(6), Child = d } }; AutomationProperties.SetName(it, i.Name); it.PreviewMouseLeftButtonUp += (s, e) => { e.Handled = true; click(me); };
                if (string.Equals(i.Path, mark, StringComparison.OrdinalIgnoreCase)) { on = it; U.Dyn((Border)it.Content, Border.BackgroundProperty, "Sel"); if (U.Look == 3) it.Resources["Text"] = it.Resources["Text2"] = Brushes.White; }
                if (!i.Dir) it.Loaded += (s, e) => { if (pic.Source != null) return; var key = me.Path + "|" + me.Mod.Ticks; BitmapSource had; if (cache.TryGetValue(key, out had)) { pic.Source = had; return; } U.Async(() => Win.AppIcon(me.Path, 128, true), b => { pic.Source = b ?? Blank; if (b != null) cache[key] = b; }); };
                l.Items.Add(it);
            }
            if (on != null) Dispatcher.BeginInvoke((Action)(() => on.BringIntoView()), DispatcherPriority.Loaded);
        }, e => { l.Items.Add(new ListBoxItem { IsEnabled = false, Content = U.T("  No permission", 12, false, "Text2") }); });
        return U.Dyn(new Border { Width = w, BorderThickness = new Thickness(0, 0, 1, 0), Child = l }, Border.BorderBrushProperty, "Line");
    }

    // ---- The preview -----------------------------------------------------------------------
    static readonly System.Globalization.CultureInfo K0 = System.Globalization.CultureInfo.GetCultureInfo("en-US");
    bool due; string shown = ""; int peeks; bool full;
    void Peek() { if (due || mode < 2 && !peek) return; due = true; Dispatcher.BeginInvoke((Action)(() => { due = false; ShowPane(); }), DispatcherPriority.Background); }
    static readonly string[] Pics = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tif", ".tiff", ".heic" };
    void ShowPane()
    {
        var l = Sel().ToList(); var i = l.Count == 1 ? l[0] : null; var key = mode + "|" + full + "|" + (i == null ? l.Count + Here : i.Path + i.Mod.Ticks + Tags.Of(i.Path)); if (key == shown) return; shown = key; int my = ++peeks; big.Source = null;
        if (mode == 2 && i != null && (i.Dir || i.Drive)) { var dir = i.Path; U.Dyn(pane, Border.BackgroundProperty, "Win"); pane.Child = Column(dir, null, x => { first = new List<string> { x.Path }; Go(dir); }, 235); return; }
        U.Dyn(pane, Border.BackgroundProperty, "SideBg"); if (i == null) { pane.Child = l.Count == 0 ? null : U.T(l.Count + " items selected", 13, false, "Text2"); if (pane.Child != null) ((FrameworkElement)pane.Child).HorizontalAlignment = HorizontalAlignment.Center; return; }
        var p = new StackPanel { Margin = new Thickness(12, 12, 12, 12) }; var pic = new Image { MaxHeight = mode < 2 ? 260 : 210, MaxWidth = mode < 2 ? 296 : 210, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 16) }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); if (mode != 3) p.Children.Add(pic);
        Action<ImageSource> show = b => { if (my != peeks) return; pic.Source = b; big.Source = b; }; var ext = IOPath.GetExtension(i.Path).ToLowerInvariant(); bool image = !i.Dir && i.App == null && Pics.Contains(ext);
        if (i.Dir) show(i.Drive ? Disk : FolderPic(i.Path)); else { var f = i.Path; var app = i.App; U.Async(() => (image ? Win.Thumb(f, 900) : null) ?? (app != null ? MacIcons.For(app) ?? Win.AppIcon(@"shell:AppsFolder\" + app, 256) : Win.AppIcon(f, 256, true)), b => show(b ?? Blank)); }
        var n = U.T(i.Name, 13, true, "Text", true); n.Opacity = .82; p.Children.Add(n); p.Children.Add(U.T(Kind(i) + (i.Size >= 0 ? " - " + Win.Size(i.Size) : ""), 12, false, "Text2"));
        if (i.App == null && !i.Drive && Here != "trash")
        {
            var h = new DockPanel { Margin = new Thickness(0, 12, 0, 3) }; var more = U.Click(U.T(full ? "Show Less" : "Show More", 11, false, "Accent"), () => { full = !full; ShowPane(); }, "Show more information"); DockPanel.SetDock(more, Side.Right); h.Children.Add(more); h.Children.Add(U.T("Information", 12, true)); p.Children.Add(h);
            Func<string, string, TextBlock> row = (k, v) => { var d = new DockPanel { Margin = new Thickness(0, 4, 0, 4) }; d.Children.Add(U.T(k, 11, false, "Text2")); var t = U.T(v, 11); t.HorizontalAlignment = HorizontalAlignment.Right; t.Margin = new Thickness(8, 0, 0, 0); t.ToolTip = v; d.Children.Add(t); p.Children.Add(U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 0, 1), Child = d }, Border.BorderBrushProperty, "Line")); return t; };
            Func<DateTime, string> on = d => mode < 2 ? d.ToString("dddd, MMMM d, yyyy 'at' ", K0) + d.ToString("h:mm tt", K0) : d.ToString("d MMM yyyy 'at' HH:mm"); row("Created", on(i.Made)); row("Modified", on(i.Mod)); if (full) { row("Last opened", on(i.Seen)); row("Where", IOPath.GetDirectoryName(i.Path)); if (!i.Dir) row("Opens with", Opener(i)); }
            if (image) { var t = row("Dimensions", "…"); var f = i.Path; U.Async(() => { using (var s = File.OpenRead(f)) { var d = BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0]; return d.PixelWidth + " × " + d.PixelHeight; } }, v => t.Text = v, e => t.Text = "--"); }
            p.Children.Add(new Border { Height = 10 }); p.Children.Add(U.T("Tags", 12, true)); int tg = Tags.Of(i.Path); var tr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 14) }; if (tg != 0) tr.Children.Add(new Ellipse { Width = 10, Height = 10, Fill = U.B(Tags.Colors[tg - 1]), Margin = new Thickness(0, 0, 6, 0) }); FrameworkElement add = null; add = U.Click(U.T(tg != 0 ? Tags.Names[tg - 1] : "Add Tags…", 12, false, tg != 0 ? "Text" : "Text2"), () => { var m = TagMenu(); m.PlacementTarget = add; m.IsOpen = true; }, "Tags"); tr.Children.Add(add); p.Children.Add(tr);
            var acts = new Grid(); int c = 0; Action<int, string, Action> act = (g, t, a) => { acts.ColumnDefinitions.Add(new ColumnDefinition()); var s = new StackPanel(); var ic = U.Icon(g, 17, "Accent"); ic.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(ic); var x = U.T(t, 10, false, "Text2"); x.HorizontalAlignment = HorizontalAlignment.Center; x.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(x); var b = U.Click(s, a, t); Grid.SetColumn(b, c++); acts.Children.Add(b); };
            if (new[] { ".jpg", ".jpeg", ".png", ".bmp" }.Contains(ext)) act(0xE7AD, "Rotate Left", () => RotateLeft(i.Path)); if (image || ext == ".pdf") act(0xE70F, "Markup", () => U.Open(IOPath.Combine(App.Dir, "Preview.exe"), "\"" + i.Path + "\"")); act(0xE712, "More…", () => { var m = FileMenu(); m.PlacementTarget = acts; m.IsOpen = true; }); p.Children.Add(acts);
        }
        pane.Child = new ScrollViewer { Style = (Style)U.Res["Over"], Content = p };
    }
    // The picture itself is turned, as Finder does; the old file stays until the new one is complete.
    void RotateLeft(string f)
    {
        U.Async(() =>
        {
            var tmp = f + ".macam-tmp"; try
            {
                using (var b = System.Drawing.Image.FromFile(f))
                {
                    var kind = b.RawFormat; b.RotateFlip(System.Drawing.RotateFlipType.Rotate270FlipNone); if (kind.Equals(System.Drawing.Imaging.ImageFormat.Jpeg)) { var q = new System.Drawing.Imaging.EncoderParameters(1); q.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 96L); b.Save(tmp, System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders().First(x => x.FormatID == System.Drawing.Imaging.ImageFormat.Jpeg.Guid), q); } else b.Save(tmp, kind);
                }
                File.Replace(tmp, f, null);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); } return true;
        }, x => { first = null; Load(true); }, e => Tell("The picture couldn't be turned", e.Message));
    }

    // ---- Tabs and the path bar -----------------------------------------------------------------
    void NewTab(string p) { var t = new Tab(); tabs.Insert(tabs.IndexOf(tab) + 1, t); tab.At = at; tab = t; hist = t.Hist; at = -1; Go(p); }
    void ToTab(Tab t) { if (t == tab) return; tab.At = at; tab = t; hist = t.Hist; at = t.At; Arrive(); }
    void CloseTab(Tab t) { if (tabs.Count < 2) return; int i = tabs.IndexOf(t); tabs.Remove(t); if (t == tab) { tab = tabs[Math.Min(i, tabs.Count - 1)]; hist = tab.Hist; at = tab.At; Arrive(); } else TabStrip(); }
    void TabStrip()
    {
        tabBar.Children.Clear(); tabBar.ColumnDefinitions.Clear(); tabBar.Visibility = tabs.Count > 1 ? Visibility.Visible : Visibility.Collapsed; if (tabs.Count < 2) return; int c = 0;
        foreach (var x in tabs)
        {
            var t = x; tabBar.ColumnDefinitions.Add(new ColumnDefinition()); var d = new Grid { Background = Brushes.Transparent }; var n = U.T(NameOf(t.Hist[t == tab ? at : t.At]), 12, t == tab); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(24, 0, 24, 1); d.Children.Add(n);
            var shut = Tool(0xE711, "Close Tab", () => CloseTab(t), 8); shut.Width = shut.Height = 20; shut.HorizontalAlignment = HorizontalAlignment.Left; shut.Opacity = 0; d.MouseEnter += (s, e) => shut.Opacity = 1; d.MouseLeave += (s, e) => shut.Opacity = 0;
            var b = new Border { CornerRadius = new CornerRadius(14), Margin = new Thickness(1, 0, 1, 0), Child = d }; if (t == tab) U.Dyn(b, Border.BackgroundProperty, "Ctl"); d.MouseLeftButtonUp += (s, e) => { if (Up<Button>(e.OriginalSource) == null) ToTab(t); }; d.Children.Add(shut); AutomationProperties.SetName(b, n.Text); Grid.SetColumn(b, c++); tabBar.Children.Add(b);
        }
        tabBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); var plus = Tool(0xE710, "New Tab", () => NewTab(Here), 11); Grid.SetColumn(plus, c); tabBar.Children.Add(plus);
    }
    void Crumbs()
    {
        path.Children.Clear(); if (!pathOn || at < 0) return; var l = new List<string>(); for (var p = Folder; p != null; p = IOPath.GetDirectoryName(p)) l.Insert(0, p); if (l.Count == 0) l.Add(Here);
        foreach (var x in l) { var to = x; if (path.Children.Count > 0) { var ch = U.Icon(0xE76C, 7); ch.Margin = new Thickness(5, 1, 5, 0); path.Children.Add(ch); } var r = new StackPanel { Orientation = Orientation.Horizontal }; if (IOPath.IsPathRooted(x)) r.Children.Add(new Image { Source = x.Length <= 3 ? Disk : FolderPic(x), Width = 14, Height = 14, Margin = new Thickness(0, 0, 4, 0) }); r.Children.Add(U.T(NameOf(x), 11, false, "Text2")); path.Children.Add(U.Click(r, () => Go(to), NameOf(x))); } ((ScrollViewer)pathLine.Child).ScrollToRightEnd();
    }

    // ---- AirDrop: Windows' own Nearby sharing ---------------------------------------------------
    const string Cdp = @"HKCU\Software\Microsoft\Windows\CurrentVersion\CDP";
    void Air()
    {
        var p = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; p.Children.Add(U.Dyn(new System.Windows.Shapes.Path { Data = Geometry.Parse(AirSign), Stretch = Stretch.Uniform, StrokeThickness = 5, Width = 92, Height = 92, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round }, Shape.StrokeProperty, "Accent"));
        var a = U.T("AirDrop lets you share instantly with people nearby.", 14, true); a.HorizontalAlignment = HorizontalAlignment.Center; a.Margin = new Thickness(0, 22, 0, 6); p.Children.Add(a); var b = U.T("On this computer it uses Nearby Sharing of Windows. Choose files, click Share, then the device.", 12, false, "Text2"); b.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(b);
        var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 26, 0, 0) }; var t = U.T("Allow me to be discovered by:", 13, false, "Accent"); t.Margin = new Thickness(0, 0, 8, 0); r.Children.Add(t);
        r.Children.Add(U.Pop(new[] { "No One", "My Devices Only", "Everyone" }, Math.Max(0, Math.Min(2, Reg.Int(Cdp, "NearShareChannelUserAuthzPolicy", 0))), i => { Reg.Set(Cdp, "NearShareChannelUserAuthzPolicy", i); Reg.Set(Cdp, "CdpSessionUserAuthzPolicy", i); })); p.Children.Add(r);
        air.Child = p; Grid.SetColumn(air, 1); air.Margin = new Thickness(0, 60, 0, 40); ((Grid)Frame.Child).Children.Add(air);
    }
    [ComImport, Guid("3A3DCD6C-3EAB-43DC-BCDE-45671CE800C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IShareUi { IntPtr GetForWindow(IntPtr w, ref Guid id); void ShowShareUIForWindow(IntPtr w); }
    static T Wait<T>(Windows.Foundation.IAsyncOperation<T> o) { while (o.Status == Windows.Foundation.AsyncStatus.Started) Thread.Sleep(5); return o.GetResults(); }
    List<Windows.Storage.IStorageItem> sending; DataTransferManager sender;
    void ShareSheet()   // The share window of Windows, with apps, mail and nearby devices.
    {
        var l = Sel().Where(x => x.App == null && !x.Drive).ToList(); if (l.Count == 0 || Here == "trash") return;
        U.Async(() => l.Select(x => x.Dir ? (Windows.Storage.IStorageItem)Wait(Windows.Storage.StorageFolder.GetFolderFromPathAsync(x.Path)) : Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(x.Path))).ToList(), items => U.Try(() =>
        {
            sending = items; var h = new WindowInteropHelper(this).Handle; var ui = (IShareUi)System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeMarshal.GetActivationFactory(typeof(DataTransferManager));
            if (sender == null) { var id = new Guid("a5caee9b-8708-49d1-8d36-67d25a8da00c"); var raw = ui.GetForWindow(h, ref id); sender = (DataTransferManager)Marshal.GetObjectForIUnknown(raw); Marshal.Release(raw); sender.DataRequested += (s, e) => { e.Request.Data.Properties.Title = sending.Count == 1 ? sending[0].Name : sending.Count + " items"; e.Request.Data.SetStorageItems(sending); }; }
            if (!App.Testing) ui.ShowShareUIForWindow(h);
        }), e => Tell("These items can't be shared", e.Message));
    }

    // ---- More for the chosen files ----------------------------------------------------------------
    void Compress()   // With the tar that comes with Windows.
    {
        var l = Sel().Where(x => x.App == null && !x.Drive).Select(x => x.Path).ToList(); if (l.Count == 0) return; var dir = IOPath.GetDirectoryName(l[0]); var name = l.Count == 1 ? IOPath.GetFileName(l[0]) : "Archive"; var zip = IOPath.Combine(dir, name + ".zip"); for (int i = 2; File.Exists(zip); i++) zip = IOPath.Combine(dir, name + " " + i + ".zip"); status.Text = "Compressing…";
        U.Async(() =>
        {
            var a = "-a -c -f \"" + zip + "\" -C \"" + dir.TrimEnd('\\') + "\\.\" " + string.Join(" ", l.Where(x => IOPath.GetDirectoryName(x) == dir).Select(x => "\"./" + IOPath.GetFileName(x) + "\"")); using (var p = Process.Start(new ProcessStartInfo(IOPath.Combine(Environment.SystemDirectory, "tar.exe"), a) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true })) { var err = p.StandardError.ReadToEnd(); p.WaitForExit(); if (p.ExitCode != 0) throw new IOException(err.Trim()); } return zip;
        }, z => { first = new List<string> { z }; Load(true); }, e => { Load(true); Tell("The items couldn't be compressed", e.Message); });
    }
    void Alias()
    {
        var i = Sel().FirstOrDefault(); if (i == null) return; var at0 = IOPath.Combine(IOPath.GetDirectoryName(i.Path), i.Name + " alias"); var lnk = at0 + ".lnk"; for (int n = 2; File.Exists(lnk); n++) lnk = at0 + " " + n + ".lnk";
        U.Async(() => Sta(() => { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); var s = sh.CreateShortcut(lnk); s.TargetPath = i.Path; s.Save(); return true; }), x => { first = new List<string> { lnk }; Load(true); }, e => Tell("The alias couldn't be made", e.Message));
    }
    void Gather()
    {
        var l = Sel().Where(x => !x.Drive).Select(x => x.Path).ToList(); if (Folder == null || l.Count == 0) return; var p = IOPath.Combine(Folder, "New Folder With Items"); for (int i = 2; Directory.Exists(p) || File.Exists(p); i++) p = IOPath.Combine(Folder, "New Folder With Items " + i);
        U.Try(() => { Directory.CreateDirectory(p); first = new List<string> { p }; Do(1, l, p); });
    }
    void Modes(string dir)   // Self-check of the four views, groups, tabs and quick actions, on made-up files.
    {
        var t = IOPath.Combine(IOPath.GetTempPath(), "Documents " + Process.GetCurrentProcess().Id); Directory.CreateDirectory(t + @"\Projects\Garden"); Directory.CreateDirectory(t + @"\Notes"); int was = mode; bool wasPeek = peek; var wasGroup = group; Action<string> shot = n => App.Shot(IOPath.Combine(dir, "finder-" + n + ".png"));
        try
        {
            string[] names = { "Adopt a Cat Poster.jpg", "Close View.jpg", "Food choices.jpg", "Mountain views.png" }; for (int k = 0; k < 4; k++) using (var b = new System.Drawing.Bitmap(640, 420)) using (var g = System.Drawing.Graphics.FromImage(b)) { using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(new System.Drawing.Rectangle(0, 0, 640, 420), System.Drawing.Color.FromArgb(240 - k * 50, 120 + k * 30, 60 + k * 40), System.Drawing.Color.FromArgb(60 + k * 30, 80, 200 - k * 30), 40f)) g.FillRectangle(br, 0, 0, 640, 420); b.Save(t + "\\" + names[k], k == 3 ? System.Drawing.Imaging.ImageFormat.Png : System.Drawing.Imaging.ImageFormat.Jpeg); }
            foreach (var n in new[] { "Briefing.txt", "Editing Checklist.txt", "Full Floor Plan.txt", "Korean Diner.html", "Picnic plan.md" }) File.WriteAllText(t + "\\" + n, "Text of " + n); File.WriteAllText(t + @"\Projects\plan.txt", "x");
            Theme(true); mode = 0; group = "None"; peek = false; Arrange(); Go(t); shot("check"); shot("icons"); Must(((It)((ListBoxItem)files.Items[0]).Tag).Name == names[0] && files.Items.Count == 11, "folders among the files");
            Tags.Set(t + "\\" + names[1], 5); View(1); Pick(names[0]); shot("list"); peek = true; View(1); Pick(names[0]); shot("check"); shot("preview"); Twist(all.First(x => x.Name == "Projects")); shot("check"); Must(files.Items.OfType<ListBoxItem>().Any(x => ((It)x.Tag).Name == "plan.txt" && ((It)x.Tag).Depth == 1), "folder opened in the list"); shot("twist");
            peek = false; group = "Kind"; View(1); shot("group"); Must(files.Items.OfType<ListBoxItem>().Any(x => ((It)x.Tag).Head), "groups"); View(0); shot("group-icons"); group = "None";
            View(2); Pick("Projects"); shot("check"); shot("columns"); Pick(names[2]); shot("check"); shot("columns-file"); View(3); Pick(names[3]); files.ScrollIntoView(files.SelectedItem); shot("check"); shot("gallery");
            View(0); Pick(names[3]); RotateLeft(t + "\\" + names[3]); shot("check"); using (var b = System.Drawing.Image.FromFile(t + "\\" + names[3])) Must(b.Width == 420 && b.Height == 640, "turned");
            Pick("Briefing.txt", "Picnic plan.md"); Compress(); shot("check"); shot("check"); Must(File.Exists(t + @"\Archive.zip") && new FileInfo(t + @"\Archive.zip").Length > 100, "compressed"); Pick("Briefing.txt"); Alias(); shot("check"); Must(File.Exists(t + @"\Briefing.txt alias.lnk"), "alias");
            Pick("Briefing.txt", "Picnic plan.md"); Gather(); shot("check"); Must(File.Exists(t + @"\New Folder With Items\Briefing.txt"), "folder with the chosen files"); Pick("Full Floor Plan.txt"); ShareSheet(); shot("check"); Must(sender != null, "share window ready");
            pathOn = true; pathLine.Visibility = Visibility.Visible; NewTab(t + @"\Projects"); Must(tabs.Count == 2 && Here.EndsWith("Projects"), "new tab"); shot("tabs"); CloseTab(tab); Must(tabs.Count == 1 && Here == t, "tab closed"); pathOn = false; pathLine.Visibility = Visibility.Collapsed; Go("airdrop"); shot("airdrop"); Theme(false); View(1); Go(t); shot("dark"); Theme(true);
        }
        finally { Tags.Set(t + "\\Close View.jpg", 0); mode = was; peek = wasPeek; group = wasGroup; Reg.Set(Me, "finderView", was); Reg.Set(Me, "finderPeek", peek ? 1 : 0); Arrange(); Go(Home); shot("check"); Directory.Delete(t, true); }
    }

    // The names macOS has for the usual kinds; the others are named by Windows.
    static readonly Dictionary<string, string> Mac = "jpg,jpeg=JPEG image|png=PNG image|gif=GIF image|webp=WebP image|bmp=Windows BMP image|tif,tiff=TIFF image|heic=HEIF image|svg=SVG document|pdf=PDF document|txt,log=Plain Text Document|rtf=RTF Document|md=Markdown Document|html,htm=HTML text|css=CSS|js=JavaScript|json=JSON|xml=XML text|csv=CSV Document|py=Python script|cs=C# Source File|cpp=C++ Source File|ps1=PowerShell script|zip=ZIP archive|rar=RAR archive|7z=7-Zip archive|mp3=MP3 audio|wav=Waveform audio|m4a=Apple MPEG-4 audio|flac=FLAC audio|mp4=MPEG-4 movie|mov=QuickTime movie|avi=AVI movie|mkv=Matroska movie|docx,doc=Microsoft Word document|xlsx,xls=Microsoft Excel workbook|pptx,ppt=Microsoft PowerPoint presentation|exe=Application|lnk=Alias|iso=Disk Image|ttf=TrueType font|otf=OpenType font"
        .Split('|').SelectMany(x => x.Split('=')[0].Split(',').Select(e => new { e, n = x.Split('=')[1] })).ToDictionary(x => "." + x.e, x => x.n, StringComparer.OrdinalIgnoreCase);
    static string Kind(It i)
    {
        string mac; if (i.Kind == "" && Mac.TryGetValue(IOPath.GetExtension(i.Path), out mac)) i.Kind = mac;
        if (i.Kind == "") { var n = new Info(); i.Kind = SHGetFileInfoW(IOPath.GetExtension(i.Path) == "" ? "x" : "x" + IOPath.GetExtension(i.Path), 0x80, ref n, Marshal.SizeOf(typeof(Info)), 0x410) != IntPtr.Zero ? n.type : "Document"; } return i.Kind;
    }
    static readonly string[,] Cats = { { "Productivity", "word|excel|powerpoint|outlook|notepad|calendar|to do|onenote|teams|office|sticky|claude|chatgpt|codex|copilot|reminders|notes" }, { "Creativity", "canva|capcut|photo|paint|clipchamp|adobe|premiere|after effects|obs|blender|figma|camera|audacity|snip" }, { "Developer Tools", "code|terminal|git|python|powershell|command prompt|visual studio|qoder|orca|freebuff|antigravity|node|developer|roblox studio|wsl|kali|deepai|ubuntu|idle" }, { "Entertainment", "spotify|music|netflix|media|vlc|movies|tv|youtube|video" }, { "Social", "whatsapp|discord|telegram|instagram|facebook|tiktok|zoom|messenger|phone link" }, { "Games", "roblox|game|xbox|steam|epic|minecraft|solitaire|valorant" }, { "Utilities", "windhawk|fan|virtualbox|avast|settings|calculator|clock|recorder|magnifier|narrator|keyboard|security|driver|amd|cleanup|defragment|registry|task manager|control panel|explorer|7-zip|winrar|uninstall|update|tools|monitor|diagnostic|information|services|weather|maps" } };
    static string Cat(string n) { n = n.ToLowerInvariant(); for (int i = 0; i < Cats.GetLength(0); i++) if (Cats[i, 1].Split('|').Any(w => System.Text.RegularExpressions.Regex.IsMatch(n, @"\b" + System.Text.RegularExpressions.Regex.Escape(w)))) return Cats[i, 0]; return "Other"; }
    void Fill(List<string> sel)
    {
        bool apps = Here == "apps"; pills.Children.Clear(); IEnumerable<It> l = all;
        if (apps)
        {
            foreach (var c in new[] { "All", "Productivity", "Creativity", "Utilities", "Developer Tools", "Entertainment", "Social", "Games", "Other" })
            {
                var x = c; if (x != "All" && !all.Any(i => Cat(i.Name) == x)) continue; var t = U.T(x, 11); var b = U.Dyn(new Border { CornerRadius = new CornerRadius(11), Padding = new Thickness(9, 3, 9, 4), Child = t }, Border.BackgroundProperty, cat == x ? "Accent" : "Ctl"); if (cat == x) t.Foreground = Brushes.White;
                var k = U.Click(b, () => { cat = x; Fill(new List<string>()); }, x); k.Margin = new Thickness(0, 0, 6, 0); pills.Children.Add(k);
            }
            if (cat != "All") l = l.Where(i => Cat(i.Name) == cat);
        }
        pills.Visibility = apps ? Visibility.Visible : Visibility.Collapsed;
        if (PickOut != null) l = l.Where(i => i.Dir || i.Drive || (!PickDirs && i.App == null && (PickExt == null || PickExt.Any(x => i.Path.EndsWith(x, StringComparison.OrdinalIgnoreCase)))));
        Comparison<string> name = StrCmp; Func<It, string> key = i => i.Name; bool dated = Here == "recents" && sort == "Name";
        l = dated ? l.OrderByDescending(i => i.Mod) : sort == "Kind" ? l.OrderBy(i => Kind(i)).ThenBy(key, Nat) : sort == "Date Modified" ? l.OrderByDescending(i => i.Mod) : sort == "Size" ? l.OrderByDescending(i => i.Size) : sort == "Date Created" ? l.OrderByDescending(i => i.Made) : sort == "Date Last Opened" ? l.OrderByDescending(i => i.Seen) : sort == "Tags" ? l.OrderBy(i => { int g = Tags.Of(i.Path); return g == 0 ? 9 : g; }).ThenBy(key, Nat) : l.OrderBy(key, Nat);
        if (down) l = l.Reverse(); if (dirsTop) l = l.OrderBy(i => i.Dir ? 0 : 1); var todo = l.ToList(); if (mode < 2 && group != "None" && !apps) todo = Grouped(todo); if (mode == 1) todo = Opened(todo, 0); int my = ++fills, line = 0; foreach (var i in todo) { line = i.Head ? 0 : line + 1; i.Odd = line % 2 == 0 && line > 0; i.Shell = null; }
        if (sel == null) { sel = new List<string>(); if (todo.Count > 0) sel.Add(todo[0].Path); } if (mode == 3 && sel.Count == 0 && todo.Count > 0) sel = new List<string> { todo[0].Path };
        heads.Visibility = mode == 1 ? Visibility.Visible : Visibility.Collapsed; if (mode == 1) Heads();
        files.ItemsPanel = Panel(list ? 1 : mode == 3 ? 2 : 0); Sv().HorizontalScrollBarVisibility = mode == 3 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled; files.Items.Clear(); size.Visibility = mode != 0 ? Visibility.Hidden : Visibility.Visible;
        Action<int> part = null; part = from =>   // Big folders appear in parts so that the window keeps answering.
        {
            if (my != fills || from > 0 && (files.Items.Count != from)) return;
            foreach (var i in todo.Skip(from).Take(150)) { var it = Item(i); files.Items.Add(it); if (sel.Contains(i.Path)) it.IsSelected = true; }
            Dispatcher.BeginInvoke((Action)Icons, DispatcherPriority.Loaded); if (from == 0 && files.SelectedItem != null && mode > 1) files.ScrollIntoView(files.SelectedItem); if (from + 150 < todo.Count) Dispatcher.BeginInvoke((Action)(() => part(from + 150)), DispatcherPriority.Background);
        };
        part(0); Status();
    }
    [DllImport("shlwapi", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
    static int StrCmp(string a, string b) { return StrCmpLogicalW(a, b); }
    static readonly IComparer<string> Nat = Comparer<string>.Create(StrCmp);
    static ItemsPanelTemplate Panel(int k) { var f = new FrameworkElementFactory(k > 0 ? typeof(StackPanel) : typeof(WrapPanel)); if (k == 2) f.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal); return new ItemsPanelTemplate(f); }
    static readonly double[] Cols = { 0, 150, 80, 150 };
    Grid Columns() { var g = new Grid(); foreach (var c in Narrow ? new double[] { 0 } : Cols) g.ColumnDefinitions.Add(new ColumnDefinition { Width = c == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(c) }); return g; }
    void Heads()
    {
        heads.Children.Clear(); var g = Columns(); string[] n = { "Name", "Date Modified", "Size", "Kind" };
        for (int i = 0; i < (Narrow ? 1 : 4); i++) { var x = n[i]; var t = U.T(x, 11, sort == x, sort == x ? "Text" : "Text2"); var hd = new DockPanel { Background = Brushes.Transparent }; if (sort == x) { var ar = U.Icon(down ? 0xE70D : 0xE70E, 8, "Text2"); ar.Margin = new Thickness(0, 0, 14, 0); DockPanel.SetDock(ar, Side.Right); hd.Children.Add(ar); } hd.Children.Add(t); var b = U.Click(hd, () => Sort(x), "Sort by " + x); b.Margin = new Thickness(i == 0 ? 49 : 0, 0, 0, 0); Grid.SetColumn(b, i); g.Children.Add(b); }
        heads.Children.Add(U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(10, 5, 10, 6), Child = g }, Border.BorderBrushProperty, "Line"));
    }

    ListBoxItem Item(It i)
    {
        var it = new ListBoxItem { Tag = i }; if (i.Head) { var h = U.T(i.Name, 13, true); h.Margin = new Thickness(8, 10, 0, 5); it.Content = new Border { Child = h }; it.IsEnabled = false; it.SetBinding(WidthProperty, new System.Windows.Data.Binding("ActualWidth") { Source = files, Converter = Less }); return it; } AutomationProperties.SetName(it, i.Name); int tg = i.App == null && !i.Drive ? Tags.Of(i.Path) : 0; var pic = new Image { Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); if (i.Dir) pic.Source = i.Drive ? Disk : FolderPic(i.Path);
        var name = U.T(i.Name, 12); name.ClearValue(TextBlock.ForegroundProperty); var dot = tg == 0 ? null : new Ellipse { Width = 9, Height = 9, Fill = U.B(Tags.Colors[tg - 1]), Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        if (list)
        {
            var g = Columns(); g.Height = 24; var r = new DockPanel { Margin = new Thickness(mode == 2 ? 8 : 6 + i.Depth * 18, 0, 8, 0) }; pic.Width = pic.Height = 17;
            if (mode == 1) { var tw = U.Icon(open.Contains(i.Path) ? 0xE70D : 0xE76C, 8, "Text2"); tw.Width = 14; FrameworkElement k = tw; if (i.Dir && !i.Drive && Here != "trash") { var me = i; k = U.Click(tw, () => Twist(me), "Show what is in " + i.Name); } else tw.Visibility = Visibility.Hidden; k.Margin = new Thickness(0, 0, 4, 0); r.Children.Add(k); } else if (i.Dir || i.Drive) { var ch = U.Icon(0xE76C, 8, "Text2"); DockPanel.SetDock(ch, Side.Right); r.Children.Add(ch); }
            r.Children.Add(pic); if (dot != null) { DockPanel.SetDock(dot, Side.Right); r.Children.Add(dot); } name.FontSize = 13; name.Margin = new Thickness(7, 0, 4, 1); name.TextTrimming = TextTrimming.CharacterEllipsis; r.Children.Add(name); g.Children.Add(r);
            string[] v = { i.Mod.Year > 1980 ? Stamp(i.Mod) : "--", i.Size >= 0 ? Win.Size(i.Size) : "--", Kind(i) }; for (int c = 0; c < (Narrow ? 0 : 3); c++) { var t = U.T(v[c], 12, false, "Text2"); Grid.SetColumn(t, c + 1); t.Margin = new Thickness(0, 0, 8, 0); g.Children.Add(t); if (c == 1 && i.Dir && !i.Drive && Here != "trash" && Reg.Int(Me, "finderSizes", 0) != 0) { var me = i; var st = t; if (me.Size >= 0) continue; U.Async(() => Win.FolderSize(me.Path), z => { me.Size = z; st.Text = Win.Size(z); }, e => { }); } }
            it.Content = new Border { CornerRadius = new CornerRadius(6), Child = g }; Paint(it);
        }
        else
        {
            var p = new StackPanel { Margin = new Thickness(3, 4, 3, 8) }; p.Children.Add(new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(5), HorizontalAlignment = HorizontalAlignment.Center, Child = pic });
            name.TextWrapping = TextWrapping.Wrap; name.TextAlignment = TextAlignment.Center; name.MaxHeight = 32; var r = new StackPanel { Orientation = Orientation.Horizontal }; if (dot != null) r.Children.Add(dot); r.Children.Add(name);
            p.Children.Add(new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 1, 5, 2), HorizontalAlignment = HorizontalAlignment.Center, Child = r, Margin = new Thickness(0, 2, 0, 0) });
            if (i.Sub != null) { var s = U.T(i.Sub, 11, false, "Accent"); s.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(s); }
            it.Content = p; it.VerticalAlignment = VerticalAlignment.Top; if (mode == 3) { ((UIElement)p.Children[1]).Visibility = Visibility.Collapsed; it.ToolTip = i.Name; } Fit(it);
        }
        return it;
    }
    void Fit(ListBoxItem it)
    {
        if (((It)it.Tag).Head) return; var p = (StackPanel)it.Content; double s = mode == 3 ? 52 : size.Value; p.Width = mode == 3 ? 66 : Math.Max(104, s + 38); var pic = (Image)((Border)p.Children[0]).Child; pic.Width = pic.Height = s; ((TextBlock)((StackPanel)((Border)p.Children[1]).Child).Children.OfType<TextBlock>().First()).MaxWidth = p.Width - 24;
    }
    void Paint(ListBoxItem it)
    {
        bool on = it.IsSelected; if (((It)it.Tag).Head) return; if (it.Content is Border) { var b = (Border)it.Content; b.Background = on ? Marked : null; if (!on && mode == 1 && ((It)it.Tag).Odd) U.Dyn(b, Border.BackgroundProperty, "Odd"); foreach (var t in ((Grid)b.Child).Children.OfType<TextBlock>()) if (on) t.Foreground = Brushes.White; else U.Dyn(t, TextBlock.ForegroundProperty, "Text2"); if (on) it.Foreground = Brushes.White; else it.ClearValue(ForegroundProperty); return; }
        var p = (StackPanel)it.Content; var a = (Border)p.Children[0]; var n = (Border)p.Children[1]; if (on) { U.Dyn(a, Border.BackgroundProperty, "Ctl"); n.Background = Marked; it.Foreground = Brushes.White; } else { a.Background = null; n.Background = null; it.ClearValue(ForegroundProperty); }
    }
    ScrollViewer Sv() { files.ApplyTemplate(); return (ScrollViewer)files.Template.FindName("Sv", files); }
    static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>();
    void Icons()   // Only for what is in view.
    {
        double h = files.ActualHeight; foreach (ListBoxItem it in files.Items)
        {
            var i = (It)it.Tag; if (i.Head || i.Dir || i.Shell != null || !it.IsLoaded) continue; var q = it.TranslatePoint(new Point(), files); var y = mode == 3 ? q.X : q.Y; if (y > (mode == 3 ? files.ActualWidth : h) + 100) break; if (y < -200) continue;
            i.Shell = 1; var pic = list ? ((DockPanel)((Grid)((Border)it.Content).Child).Children[0]).Children.OfType<Image>().First() : (Image)((Border)((StackPanel)it.Content).Children[0]).Child;
            var key = i.Path + "|" + i.Mod.Ticks; BitmapSource had; if (cache.TryGetValue(key, out had)) { pic.Source = had; i.Shell = null; continue; }
            U.Async(() => i.App != null ? MacIcons.For(i.App) ?? Win.AppIcon(@"shell:AppsFolder\" + i.App, 128) : Framed(i, Win.AppIcon(i.Path, 128, true)), b => { i.Shell = null; if (b == null) b = Blank; if (cache.Count > 1500) cache.Clear(); cache[key] = b; pic.Source = b; });
        }
    }
    // Pictures and pages get round corners and a soft shadow, drawn once into the icon itself so that scrolling stays quick.
    static BitmapSource Framed(It i, BitmapSource b)
    {
        var x = IOPath.GetExtension(i.Path).ToLowerInvariant(); if (b == null || !Pics.Contains(x) && x != ".pdf" && x != ".docx" && x != ".pptx" && x != ".xlsx") return b; int w = b.PixelWidth, h = b.PixelHeight; var one = new byte[4]; b.CopyPixels(new Int32Rect(w / 2, 0, 1, 1), one, 4, 0); if (one[3] < 250 || Math.Min(w, h) < 24) return b;
        var v = new DrawingVisual(); using (var c = v.RenderOpen())
        {
            for (int k = 5; k > 0; k--) c.DrawRoundedRectangle(U.B(0x000000, 13), null, new Rect(6 - k, 7 - k, w + 2 * k, h + 2 * k), 5 + k, 5 + k); var r = new Rect(6, 5, w, h); c.PushClip(new RectangleGeometry(r, 6, 6)); c.DrawImage(b, r); c.Pop();
        }
        var o = new RenderTargetBitmap(w + 12, h + 13, 96, 96, PixelFormats.Pbgra32); o.Render(v); o.Freeze(); return o;
    }
    static BitmapSource blank; static BitmapSource Blank { get { return blank ?? (blank = Flat(new GeometryDrawing(U.B(0xE8E8EA), new Pen(U.B(0xB8B8BC), 2), Geometry.Parse("M34,14L80,14L100,34L100,114L34,114Z")))); } }
    static BitmapSource Flat(Drawing d) { var v = new DrawingVisual(); using (var c = v.RenderOpen()) c.DrawDrawing(d); var r = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze(); return r; }

    // The folder and disk are our own drawings.
    static readonly uint[] FolderColors = { 0x3FA9F5, 0x3FA9F5, 0xA66BD3, 0xF77FB3, 0xEE5A5F, 0xF59B3A, 0xF2C230, 0x6CC35A, 0x9A9AA0, 0x9BA6E0 };
    static readonly Dictionary<string, ImageSource> folders = new Dictionary<string, ImageSource>();
    static ImageSource FolderPic(string path)
    {
        var own = Faces.Of(path); int g = path == Downloads ? 0xE896 : path == F(Environment.SpecialFolder.MyDocuments) ? 0xE8A5 : path == F(Environment.SpecialFolder.MyPictures) ? 0xE8B9 : path == F(Environment.SpecialFolder.MyMusic) ? 0xE8D6 : path == F(Environment.SpecialFolder.MyVideos) ? 0xE8B2 : path == F(Environment.SpecialFolder.DesktopDirectory) ? 0xE7F4 : 0;
        int n = Math.Max(0, Math.Min(FolderColors.Length - 1, global::Dock.Get("folderColor", 0))); if (own != null) { int o; if (int.TryParse(own[1], out o) && o > 0 && o < FolderColors.Length) n = o; } return Face(n, own == null ? "" : own[2], g);
    }
    static ImageSource Face(int n, string sign, int g)
    {
        var k = n + "|" + g + sign; ImageSource s; if (folders.TryGetValue(k, out s)) return s;
        var c = U.C(FolderColors[n]); Func<double, Color> mix = v => v >= 0 ? Color.FromRgb((byte)(c.R + (255 - c.R) * v), (byte)(c.G + (255 - c.G) * v), (byte)(c.B + (255 - c.B) * v)) : Color.FromRgb((byte)(c.R * (1 + v)), (byte)(c.G * (1 + v)), (byte)(c.B * (1 + v)));
        var d = new DrawingGroup(); d.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 128, 128)))); bool blue = n < 2;   // The blue of macOS Tahoe, measured.
        d.Children.Add(new GeometryDrawing(new LinearGradientBrush(blue ? U.C(0x4FA3D8) : mix(-.12), blue ? U.C(0x3F8FC6) : mix(-.28), 90), null, Geometry.Parse("M6,30Q6,20 16,20L44,20Q49,20 53,24L58,29L112,29Q122,29 122,39L122,60L6,60Z")));
        d.Children.Add(new GeometryDrawing(new LinearGradientBrush(blue ? U.C(0x8ECFF4) : mix(.34), blue ? U.C(0x5FA8D7) : mix(.02), 90), null, new RectangleGeometry(new Rect(6, 40, 116, 69), 10, 10)));
        d.Children.Add(new GeometryDrawing(U.B(0xFFFFFF, 90), null, new RectangleGeometry(new Rect(15, 40, 98, 1.6))));
        if (g != 0 || sign != "") { if (sign == "") sign = ((char)g).ToString(); var t = new FormattedText(sign, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(sign[0] >= 0xE000 && sign[0] < 0xF900 ? "Segoe Fluent Icons" : "Segoe UI Emoji, Segoe UI Semibold"), sign[0] >= 0xE000 && sign[0] < 0xF900 ? 34 : 40, Brushes.Black, null, TextFormattingMode.Ideal); d.Children.Add(new GeometryDrawing(new SolidColorBrush(blue ? U.C(0x3F86B8) : mix(-.3)), null, t.BuildGeometry(new Point(64 - t.Width / 2, 75 - t.Height / 2)))); }
        return folders[k] = Flat(d);
    }
    static ImageSource disk; static ImageSource Disk
    {
        get
        {
            if (disk != null) return disk; var d = new DrawingGroup(); d.Children.Add(new GeometryDrawing(new LinearGradientBrush(U.C(0xF4F4F6), U.C(0xC3C3C8), 90), null, Geometry.Parse("M24,30Q26,24 32,24L96,24Q102,24 104,30L118,72L10,72Z")));
            d.Children.Add(new GeometryDrawing(new LinearGradientBrush(U.C(0xA9A9AF), U.C(0x85858C), 90), null, new RectangleGeometry(new Rect(10, 70, 108, 32), 8, 8))); d.Children.Add(new GeometryDrawing(U.B(0x5BE36B), null, new EllipseGeometry(new Point(104, 86), 3, 3))); return disk = Flat(d);
        }
    }
    void Status()
    {
        int n = files.Items.OfType<ListBoxItem>().Count(x => !((It)x.Tag).Head), s = Sel().Count(); long b = Sel().Sum(x => Math.Max(0, x.Size)); string free = ""; var root = Folder == null ? null : IOPath.GetPathRoot(Folder);
        try { if (root != null && root.Length == 3) free = ", " + Win.Size(new DriveInfo(root).AvailableFreeSpace) + " available"; } catch (IOException) { }
        if (n < all.Count && cat == "All") n = all.Count; status.Text = s > 0 ? s + " of " + n + " selected" + (b > 0 ? ", " + Win.Size(b) : "") : n + (n == 1 ? " item" : " items") + free;
        share.IsEnabled = tag.IsEnabled = s > 0 && Sel().All(x => x.App == null && !x.Drive) && Here != "trash";
    }

    // ---- What can be done --------------------------------------------------------
    IEnumerable<It> Sel() { return files.SelectedItems.OfType<ListBoxItem>().Select(x => (It)x.Tag).Where(x => !x.Head); }
    static T Up<T>(object o) where T : DependencyObject { var d = o as DependencyObject; while (d != null && !(d is T)) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d); return d as T; }
    static ListBoxItem Hit(object o) { return Up<ListBoxItem>(o); }
    static MenuItem Mi(string t, Action a, string keys = null, bool on = false) { var m = new MenuItem { Header = t, InputGestureText = keys ?? "", IsChecked = on, IsEnabled = a != null }; if (a != null) m.Click += (s, e) => a(); return m; }
    void Hang(Button b, ContextMenu m) { m.PlacementTarget = b; m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; m.IsOpen = true; }
    ContextMenu FileMenu()
    {
        var m = new ContextMenu(); var l = Sel().ToList(); if (l.Count == 0) return m; var one = l.Count == 1 ? l[0] : null; Action sep = () => m.Items.Add(new Separator());
        if (Here == "trash") { m.Items.Add(Mi("Put Back", PutBack)); m.Items.Add(Mi("Delete Immediately…", ForGood, "Del")); sep(); m.Items.Add(Mi("Empty Trash…", Empty)); return m; }
        m.Items.Add(Mi("Open", Open, "Enter")); if (l[0].App != null || l[0].Drive) return m;
        if (one != null && !one.Dir) m.Items.Add(Mi("Open With…", () => U.Open("rundll32.exe", "shell32.dll,OpenAs_RunDLL " + one.Path)));
        if (one != null && Folder == null) m.Items.Add(Mi("Show in Enclosing Folder", () => { first = new List<string> { one.Path }; Go(IOPath.GetDirectoryName(one.Path)); })); sep();
        m.Items.Add(Mi("Move to Trash", ToTrash, "Del")); m.Items.Add(Mi("Delete Immediately…", ForGood, "Shift+Del")); sep();
        if (one != null) { m.Items.Add(Mi("Get Info", () => Details(one), "Ctrl+I")); m.Items.Add(Mi("Rename", Rename, "F2")); } else m.Items.Add(Mi("Rename " + l.Count + " Items…", RenameMany, "F2")); if (Folder != null) m.Items.Add(Mi("Duplicate", Duplicate, "Ctrl+D")); if (one != null) m.Items.Add(Mi("Quick Look", Look, "Space")); m.Items.Add(Mi(one != null ? "Compress “" + one.Name + "”" : "Compress", Compress)); if (one != null) m.Items.Add(Mi("Make Alias", Alias)); if (Folder != null && l.Count > 1) m.Items.Add(Mi("New Folder with Selection (" + l.Count + " Items)", Gather)); if (one != null && one.Dir) m.Items.Add(Mi("Open in New Tab", () => NewTab(one.Path))); m.Items.Add(Mi("Share…", ShareSheet)); AddQuick(m, l); sep();
        m.Items.Add(Mi("Copy", () => Copy(false), "Ctrl+C")); m.Items.Add(Mi("Cut", () => Copy(true), "Ctrl+X")); sep(); m.Items.Add(TagRow(m)); return m;
    }
    FrameworkElement TagRow(ContextMenu m)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 3, 0, 4) }; int now = Sel().Select(x => Tags.Of(x.Path)).FirstOrDefault();
        for (int i = 1; i <= 7; i++) { int n = i; var e = new Ellipse { Width = 14, Height = 14, Fill = U.B(Tags.Colors[i - 1]), StrokeThickness = 2, Stroke = now == i ? Brushes.White : Brushes.Transparent }; var b = U.Click(e, () => { m.IsOpen = false; SetTag(now == n ? 0 : n); }, Tags.Names[i - 1]); b.Margin = new Thickness(0, 0, 7, 0); p.Children.Add(b); } return p;
    }
    void SetTag(int n) { U.Try(() => { foreach (var x in Sel()) Tags.Set(x.Path, n); Load(true); }); }
    ContextMenu TagMenu() { var m = new ContextMenu(); int now = Sel().Select(x => Tags.Of(x.Path)).FirstOrDefault(); for (int i = 1; i <= 7; i++) { int n = i; m.Items.Add(Mi(Tags.Names[i - 1], () => SetTag(now == n ? 0 : n), null, now == n)); } return m; }
    ContextMenu ShareMenu() { var m = new ContextMenu(); m.Items.Add(Mi("Share With…", ShareSheet)); m.Items.Add(new Separator()); m.Items.Add(Mi("Copy", () => Copy(false), "Ctrl+C")); m.Items.Add(Mi("Copy as Path", () => U.Try(() => Clipboard.SetText(string.Join("\r\n", Sel().Select(x => x.Path)))))); m.Items.Add(Mi("Show in File Explorer", () => U.Open("explorer.exe", "/select,\"" + Sel().First().Path + "\""))); return m; }
    ContextMenu FolderMenu()
    {
        var m = new ContextMenu(); if (Here == "trash") { m.Items.Add(Mi("Empty Trash…", files.Items.Count > 0 ? (Action)Empty : null)); return m; }
        if (Folder != null) { m.Items.Add(Mi("New Folder", NewFolder, "Ctrl+Shift+N")); m.Items.Add(Mi("Paste", Clipboard.ContainsFileDropList() ? (Action)Paste : null, "Ctrl+V")); m.Items.Add(new Separator()); m.Items.Add(Mi("Get Info", () => Details(PathIt(Folder)))); m.Items.Add(Mi("Show in File Explorer", () => U.Open("explorer.exe", "\"" + Folder + "\""))); m.Items.Add(new Separator()); }
        m.Items.Add(Mi("New Tab", () => NewTab(Here), "Ctrl+T")); m.Items.Add(Mi("New Smart Folder…", () => EditSmart(null), "Ctrl+Alt+N")); m.Items.Add(new Separator()); string[] v = { "as Icons", "as List", "as Columns", "as Gallery" }; for (int i = 0; i < 4; i++) { int n = i; m.Items.Add(Mi(v[i], () => View(n), "Ctrl+" + (i + 1), mode == i)); }
        m.Items.Add(new Separator()); var by = new MenuItem { Header = "Sort By" }; foreach (var x in Sorts) { var k = x; by.Items.Add(Mi(k, () => Sort(k), null, sort == k)); } by.Items.Add(new Separator()); by.Items.Add(Mi("Keep Folders on Top", () => { dirsTop = !dirsTop; Reg.Set(Me, "finderTop", dirsTop ? 1 : 0); Fill(Sel().Select(x => x.Path).ToList()); }, null, dirsTop)); m.Items.Add(by);
        m.Items.Add(Mi("Show Preview", TogglePeek, "Ctrl+Shift+P", peek)); m.Items.Add(Mi("Show Path Bar", () => { pathOn = !pathOn; Reg.Set(Me, "finderPath", pathOn ? 1 : 0); pathLine.Visibility = pathOn ? Visibility.Visible : Visibility.Collapsed; Crumbs(); }, null, pathOn)); m.Items.Add(Mi("Show Status Bar", () => { statusOn = !statusOn; Reg.Set(Me, "finderStatus", statusOn ? 1 : 0); footLine.Visibility = statusOn ? Visibility.Visible : Visibility.Collapsed; }, null, statusOn)); m.Items.Add(Mi("Show Hidden Files", () => { reveal = !reveal; Load(true); }, "Ctrl+Shift+.", reveal)); m.Items.Add(new Separator()); m.Items.Add(Mi("Finder Settings…", Settings, "Ctrl+,")); return m;
    }

    // ---- Picking for another app ------------------------------------------------
    UIElement PickBar()
    {
        Title = PickTitle ?? (PickDirs ? "Choose a Folder" : "Open"); Topmost = true;
        // Marks the window for the dock's App Lock, which leaves pickers open (the user's choice).
        SourceInitialized += (s, e) => SetPropW(new System.Windows.Interop.WindowInteropHelper(this).Handle, "MacamPicker", (IntPtr)1);
        var cancel = U.Btn("Cancel", Close); pickOk = U.Btn(PickDirs ? "Choose" : "Open", Choose, true);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(14, 8, 14, 10) };
        cancel.Margin = new Thickness(0, 0, 8, 0); row.Children.Add(cancel); row.Children.Add(pickOk);
        var b = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = row }, Border.BorderBrushProperty, "Line"); DockPanel.SetDock(b, Side.Bottom);
        PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape && !(e.OriginalSource is TextBox)) { Close(); e.Handled = true; } };
        files.SelectionMode = PickMany ? SelectionMode.Extended : SelectionMode.Single;
        return b;
    }
    List<string> Picked()
    {
        var l = Sel().Where(i => i.App == null && Here != "trash").ToList();
        if (PickDirs) { var d = l.Where(i => i.Dir || i.Drive).Select(i => i.Path).ToList(); return d.Count > 0 ? d : Folder != null ? new List<string> { Folder } : d; }
        return l.Where(i => !i.Dir && !i.Drive && File.Exists(i.Path)).Select(i => i.Path).Take(PickMany ? int.MaxValue : 1).ToList();
    }
    void Choose()
    {
        var l = Picked(); if (l.Count == 0) return;
        U.Try(() => { File.WriteAllLines(PickOut, l, new System.Text.UTF8Encoding(false)); Close(); });
    }

    void Open()
    {
        var l = Sel().ToList(); if (l.Count == 0 || Here == "trash") return; if (l.Count == 1 && (l[0].Dir || l[0].Drive)) { Go(l[0].Path); return; }
        if (PickOut != null) { Choose(); return; }
        foreach (var i in l.Take(15))
        {
            if (i.App != null && i.App.Contains("immersivecontrolpanel") && File.Exists(IOPath.Combine(App.Dir, "System Settings.exe"))) { U.Open(IOPath.Combine(App.Dir, "System Settings.exe")); continue; } if (i.App != null) { U.Open("explorer.exe", @"shell:AppsFolder\" + i.App); continue; } if (i.Dir) { continue; }
            var t = i.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? U_Target(i.Path) : ""; if (t != "" && Directory.Exists(t)) { Go(t); return; }
            var p = i.Path; U.Try(() => Process.Start(new ProcessStartInfo(p) { UseShellExecute = true, WorkingDirectory = IOPath.GetDirectoryName(p) }));
        }
    }
    static string U_Target(string p) { try { return Target(p) ?? ""; } catch (COMException) { return ""; } }
    // what: 1 move, 2 copy, 3 delete; undo 0x40, or 0 for good. The names go in as a list that ends with two zeros.
    // On a thread of its own, so the window stays usable while many files are done.
    void Do(int what, IEnumerable<string> from, string to, int extra = 0, Action done = null, int undo = 0x40, Action failed = null)
    {
        var o = new FileOp { h = App.Testing ? IntPtr.Zero : new WindowInteropHelper(this).Handle, what = what, from = string.Join("\0", from) + "\0", to = to == null ? null : to + "\0", flags = (ushort)(undo | extra | (App.Testing ? 0x414 : 0)) };
        status.Text = what == 3 ? "Deleting…" : what == 2 ? "Copying…" : "Moving…";
        U.Async(() => { int r = 0; var t = new Thread(() => r = SHFileOperationW(ref o)); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); return r; }, r =>
        {
            if (r != 0 && r != 1223 && o.aborted == 0) { if (App.Testing) App.Log(new Exception("file operation " + what + ": " + r)); if (failed != null) failed(); else Tell("This couldn't be finished", r == 5 || r == 0x78 ? "You don't have permission to change these items." : what == 3 ? "Some items couldn't be deleted. They may be open in another app." : "Some items couldn't be copied or moved. They may be open in another app, or the folder may be protected."); }
            Load(true); if (r == 0 && o.aborted == 0 && done != null) done();
        });
    }
    // Shift+Delete, or Delete in the Trash itself.
    void ForGood()
    {
        var l = Sel().Where(x => x.App == null && !x.Drive).ToList(); if (l.Count == 0) return; var what = l.Count == 1 ? "“" + l[0].Name + "”" : l.Count + " items";
        Sure(what, () => Erase(l));
    }
    void Sure(string what, Action yes) { Ask("Are you sure you want to delete " + what + "?", "It will be deleted immediately. You can't undo this action.", "Delete", yes); }
    void Erase(List<It> l)
    {
        var p = l.Select(x => x.Path).ToList();   // In the Trash each "$R" item has an "$I" file with where it came from.
        bool trash = Here == "trash";
        if (trash) p.AddRange(p.Where(x => IOPath.GetFileName(x).StartsWith("$R")).Select(x => IOPath.Combine(IOPath.GetDirectoryName(x), "$I" + IOPath.GetFileName(x).Substring(2))).Where(File.Exists).ToList());
        Do(3, p, null, 0x10, null, 0, trash ? (Action)(() => TrashDelete(l)) : null);
    }
    // The Recycle Bin's own delete verb, used when Windows refuses the plain file
    // operation on the "$R" items (for example after a Windows update changed them).
    void TrashDelete(List<It> l)
    {
        var names = l.Select(x => x.Path).ToList();
        U.Async(() => Sta(() =>
        {
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); var hit = new List<object>();
            foreach (dynamic i in sh.NameSpace(10).Items()) if (names.Contains((string)i.Path)) hit.Add(i);
            foreach (dynamic i in hit) i.InvokeVerb("delete");
            return hit.Count;
        }), n => Load(true), e => Tell("Some items couldn't be deleted", e.Message));
    }
    void ToTrash()
    {
        var l = Sel().Where(x => x.App == null && !x.Drive).Select(x => x.Path).ToList(); if (l.Count == 0 || Here == "trash") return;
        Do(3, l, null, 0x4000 | 0x10);   // Windows still asks when something can't go to the Trash and would be lost.
    }
    void Copy(bool cut)
    {
        var l = Sel().Where(x => x.App == null && !x.Drive).Select(x => x.Path).ToArray(); if (l.Length == 0 || Here == "trash") return; var d = new DataObject(); var c = new StringCollection(); c.AddRange(l); d.SetFileDropList(c); d.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(cut ? 2 : 5))); U.Try(() => Clipboard.SetDataObject(d, true));
    }
    void Paste()
    {
        if (Folder == null || !Clipboard.ContainsFileDropList()) return; var l = Clipboard.GetFileDropList().Cast<string>().ToList(); var m = Clipboard.GetDataObject().GetData("Preferred DropEffect") as MemoryStream; bool cut = m != null && (m.ReadByte() & 2) != 0; Action clear = () => Clipboard.Clear();
        bool same = l.All(x => string.Equals(IOPath.GetDirectoryName(x), Folder, StringComparison.OrdinalIgnoreCase)); if (cut && same) return; Do(cut ? 1 : 2, l, Folder, same ? 8 : 0, cut ? clear : null);
    }
    void Duplicate() { if (Folder != null) { var l = Sel().Where(x => !x.Drive).Select(x => x.Path).ToList(); if (l.Count > 0) Do(2, l, Folder, 8); } }
    void NewFolder()
    {
        if (Folder == null) return; var n = "untitled folder"; for (int i = 2; Directory.Exists(IOPath.Combine(Folder, n)) || File.Exists(IOPath.Combine(Folder, n)); i++) n = "untitled folder " + i; var p = IOPath.Combine(Folder, n);
        U.Try(() => { Directory.CreateDirectory(p); all.Add(PathIt(p)); Fill(new List<string> { p }); var it = files.Items.OfType<ListBoxItem>().FirstOrDefault(x => ((It)x.Tag).Path == p); if (it == null) return; it.BringIntoView(); Dispatcher.BeginInvoke((Action)Rename, DispatcherPriority.Loaded); });
    }
    bool editing;
    void Rename()
    {
        if (Sel().Count() > 1) { RenameMany(); return; } var it = files.SelectedItems.Count == 1 ? (ListBoxItem)files.SelectedItem : null; if (it == null || editing || mode == 3) return; var i = (It)it.Tag; if (i.App != null || i.Drive || Here == "trash") return;
        var t = list ? ((DockPanel)((Grid)((Border)it.Content).Child).Children[0]).Children.OfType<TextBlock>().First() : ((StackPanel)((Border)((StackPanel)it.Content).Children[1]).Child).Children.OfType<TextBlock>().First(); var host = (Panel)t.Parent; int at0 = host.Children.IndexOf(t);
        var real = IOPath.GetFileName(i.Path); var box = new TextBox { Text = real, FontSize = 12, MinWidth = 90, MaxWidth = list ? 400 : 130, Template = (ControlTemplate)U.Res["FieldT"], Margin = t.Margin }; box.Foreground = Brushes.White; box.CaretBrush = Brushes.White; if (IsLight && !it.IsSelected) box.Foreground = Brushes.Black;
        editing = true; bool done = false; host.Children[at0].Visibility = Visibility.Collapsed; host.Children.Insert(at0, box); AutomationProperties.SetName(box, "New name");
        Action<bool> end = ok =>
        {
            if (done) return; done = true; editing = false; host.Children.Remove(box); t.Visibility = Visibility.Visible; var n = box.Text.Trim(); if (!ok || n == real || n == "") return;
            if (n.IndexOfAny(IOPath.GetInvalidFileNameChars()) >= 0 || n.EndsWith(".")) { Tell("The name “" + n + "” can't be used", "Try a name without \\ / : * ? \" < > |"); return; }
            var to = IOPath.Combine(IOPath.GetDirectoryName(i.Path), n); if ((File.Exists(to) || Directory.Exists(to)) && !string.Equals(to, i.Path, StringComparison.OrdinalIgnoreCase)) { Tell("The name “" + n + "” is already taken", "Please choose a different name."); return; }
            U.Try(() => { int tg = Tags.Of(i.Path); if (i.Dir) Directory.Move(i.Path, to); else File.Move(i.Path, to); if (tg != 0) { Tags.Set(i.Path, 0); Tags.Set(to, tg); } if (i.Dir) Faces.Moved(i.Path, to); all.Remove(i); all.Add(PathIt(to)); Fill(new List<string> { to }); });
        };
        box.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; end(true); files.Focus(); } else if (e.Key == Key.Escape) { e.Handled = true; end(false); files.Focus(); } }; box.LostKeyboardFocus += (s, e) => end(true);
        if (!i.Dir) Suggest(i.Path, box, n => { box.Text = n; end(true); files.Focus(); }); box.Focus(); var dotAt = i.Dir ? -1 : real.LastIndexOf('.'); if (dotAt > 0) box.Select(0, dotAt); else box.SelectAll();
    }
    void PutBack()
    {
        var l = Sel().Select(x => x.Path).ToList();
        U.Async(() => Sta(() => { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); var hit = new List<object>(); foreach (dynamic i in sh.NameSpace(10).Items()) if (l.Contains((string)i.Path)) hit.Add(i); foreach (dynamic i in hit) i.InvokeVerb("undelete"); return hit.Count; }), n => Load(), e => Tell("It couldn't be put back", e.Message));
    }
    void Empty() { Ask("Are you sure you want to permanently erase the items in the Trash?", "You can't undo this action.", "Empty Trash", () => { status.Text = "Emptying the Trash…"; U.Async(() => Win.SHEmptyRecycleBinW(IntPtr.Zero, null, 7), e => { if (e != 0 && e != -2147418113) Tell("The Trash couldn't be emptied", "Some items may be in use."); Load(); }); }); }
    void Details(It i)
    {
        if (i == null) return; var p = new StackPanel(); Func<string, string, TextBlock> add = (k, v) => { var d = new DockPanel { Margin = new Thickness(0, 2, 0, 2) }; var a = U.T(k + ":", 12, false, "Text2"); a.Width = 74; a.TextAlignment = TextAlignment.Right; a.VerticalAlignment = VerticalAlignment.Top; d.Children.Add(a); var b = U.T(v, 12, false, "Text", true); b.Margin = new Thickness(8, 0, 0, 0); d.Children.Add(b); p.Children.Add(d); return b; };
        add("Kind", Kind(i)); var sz = add("Size", i.Dir ? "Calculating…" : Win.Size(i.Size) + " (" + i.Size.ToString("N0") + " bytes)"); add("Where", IOPath.GetDirectoryName(i.Path) ?? i.Path); add("Created", (i.Dir ? Directory.GetCreationTime(i.Path) : File.GetCreationTime(i.Path)).ToString("d MMMM yyyy, HH:mm")); add("Modified", i.Mod.ToString("d MMMM yyyy, HH:mm")); int tg = Tags.Of(i.Path); if (tg != 0) add("Tag", Tags.Names[tg - 1]);
        if (i.Dir) U.Async(() => Win.FolderSize(i.Path), b => sz.Text = Win.Size(b)); Ask(i.Name, "Info", "OK", null, p, null);
    }
    void Look()   // Pictures and text open in the window; other files open in their app.
    {
        var i = Sel().FirstOrDefault(); if (i == null || i.App != null || i.Dir) return; var x = IOPath.GetExtension(i.Path).ToLowerInvariant(); FrameworkElement v = null;
        if (new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp" }.Contains(x)) { var b = Win.Thumb(i.Path, 900); if (b != null) v = new Image { Source = b, MaxHeight = 380 }; }
        else if (new[] { ".txt", ".md", ".log", ".json", ".csv", ".xml", ".ini", ".py", ".js", ".cs", ".cpp", ".html", ".css", ".ps1" }.Contains(x)) try { using (var r = new StreamReader(i.Path)) { var c = new char[6000]; int n = r.Read(c, 0, 6000); v = new ScrollViewer { Style = (Style)U.Res["Over"], MaxHeight = 380, Content = x == ".md" ? Ai.Rich(new string(c, 0, n), 13, "Text") : (FrameworkElement)U.T(new string(c, 0, n), 12, false, "Text", true) }; } } catch (IOException e) { App.Log(e); }
        if (v == null) { Details(i); return; } Ask(i.Name, Kind(i) + ", " + Win.Size(i.Size), "Close", null, v, "Open", Open, 560);
    }
    void Keys(object s, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox) return; var m = Keyboard.Modifiers; bool c = m == ModifierKeys.Control; Action a = null;
        if (e.Key == Key.Enter) a = Open; else if (e.Key == Key.Space && m == 0) a = Look; else if (e.Key == Key.F2) a = Rename; else if (e.Key == Key.Delete && (m == 0 || m == ModifierKeys.Shift)) a = m != 0 || Here == "trash" ? (Action)ForGood : ToTrash; else if (e.Key == Key.Back) a = () => Step(-1); else if (e.Key == Key.F5) a = () => Load(true);
        else if (c && e.Key == Key.C) a = () => Copy(false); else if (c && e.Key == Key.X) a = () => Copy(true); else if (c && e.Key == Key.V) a = Paste; else if (c && e.Key == Key.D) a = Duplicate; else if (c && e.Key == Key.A) a = files.SelectAll; else if (c && e.Key == Key.F) a = openFind; else if (c && e.Key == Key.I) a = () => Details(Sel().FirstOrDefault(x => x.App == null && !x.Drive));
        else if (c && e.Key == Key.D1) a = () => View(0); else if (c && e.Key == Key.D2) a = () => View(1); else if (c && e.Key == Key.D3) a = () => View(2); else if (c && e.Key == Key.D4) a = () => View(3); else if (c && e.Key == Key.T) a = () => NewTab(Here); else if (c && e.Key == Key.W) a = () => { if (tabs.Count > 1) CloseTab(tab); else Close(); }; else if (c && e.Key == Key.Tab) a = () => ToTab(tabs[(tabs.IndexOf(tab) + 1) % tabs.Count]);
        else if (m == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.P) a = TogglePeek; else if (m == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.OemPeriod) a = () => { reveal = !reveal; Load(true); };
        else if (mode == 2 && m == 0 && e.Key == Key.Right) a = () => { var d = Sel().FirstOrDefault(); if (d != null && (d.Dir || d.Drive)) { first = new List<string> { "" }; Go(d.Path); } }; else if (mode == 2 && m == 0 && e.Key == Key.Left) a = () => { var me = Folder; var up = me == null ? null : IOPath.GetDirectoryName(me); if (up != null) { first = new List<string> { me }; Go(up); } }; else if (mode == 1 && m == 0 && (e.Key == Key.Right || e.Key == Key.Left)) a = () => { var d = Sel().FirstOrDefault(); if (d != null && d.Dir && open.Contains(d.Path) != (e.Key == Key.Right)) Twist(d); };
        else if (c && e.Key == Key.OemComma) a = Settings; else if (m == (ModifierKeys.Control | ModifierKeys.Alt) && e.Key == Key.N) a = () => EditSmart(null); else if (m == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.N) a = NewFolder; else if (m == ModifierKeys.Alt && e.SystemKey == Key.Left) a = () => Step(-1); else if (m == ModifierKeys.Alt && e.SystemKey == Key.Right) a = () => Step(1);
        else if (m == ModifierKeys.Alt && e.SystemKey == Key.Up || c && e.Key == Key.Up) a = () => { if (Folder != null) Go(IOPath.GetDirectoryName(Folder) ?? "pc"); };
        if (a != null) { a(); e.Handled = true; }
    }

    // ---- Dragging -------------------------------------------------------------------
    Point? grab;
    void Drag(MouseEventArgs e)
    {
        if (grab == null || e.LeftButton != MouseButtonState.Pressed || editing || Here == "trash") return; var d = e.GetPosition(this) - grab.Value; if (Math.Abs(d.X) < 6 && Math.Abs(d.Y) < 6) return; var l = Sel().Where(x => x.App == null && !x.Drive).Select(x => x.Path).ToArray(); grab = null; if (l.Length == 0) return;
        var o = new DataObject(DataFormats.FileDrop, l); DragDrop.DoDragDrop(files, o, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); Load(true);
    }
    string Under(DragEventArgs e) { var i = Hit(e.OriginalSource); var t = i == null ? null : i.Tag as It; return t != null && t.Dir && Here != "trash" ? t.Path : Here == "trash" ? "trash" : Folder; }
    static string SideUnder(DragEventArgs e) { var i = Hit(e.OriginalSource); var t = i == null ? null : i.Tag as string; return t != null && (t == "trash" || IOPath.IsPathRooted(t)) ? t : null; }
    static DragDropEffects Wanted(DragEventArgs e, string to)
    {
        var l = e.Data.GetData(DataFormats.FileDrop) as string[]; if (l == null || l.Length == 0 || to == null) return DragDropEffects.None; if (to == "trash") return DragDropEffects.Move;
        if (l.Any(x => string.Equals(x, to, StringComparison.OrdinalIgnoreCase) || to.StartsWith(x + "\\", StringComparison.OrdinalIgnoreCase))) return DragDropEffects.None; bool ctrl = (e.KeyStates & DragDropKeyStates.ControlKey) != 0; if (!ctrl && l.All(x => string.Equals(IOPath.GetDirectoryName(x), to.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) return DragDropEffects.None;
        return (ctrl || IOPath.GetPathRoot(l[0]).ToUpperInvariant() != IOPath.GetPathRoot(to).ToUpperInvariant() ? DragDropEffects.Copy : DragDropEffects.Move) & e.AllowedEffects;
    }
    void Dropped(DragEventArgs e, string to)
    {
        var f = Wanted(e, to); e.Effects = f; e.Handled = true; if (f == DragDropEffects.None) return; var l = (string[])e.Data.GetData(DataFormats.FileDrop); Dispatcher.BeginInvoke((Action)(() => { if (to == "trash") Do(3, l, null, 0x4010); else Do(f == DragDropEffects.Copy ? 2 : 1, l, to); }));
    }

    // ---- Self-check: works only in a folder of its own ---------------------------------
    static void Must(bool ok, string what) { if (!ok) App.Log(new Exception("check failed: " + what)); }
    void Pick(params string[] n) { files.UnselectAll(); foreach (ListBoxItem i in files.Items) if (n.Contains(((It)i.Tag).Name)) i.IsSelected = true; }
    public void SelfCheck(string dir)
    {
        var t = IOPath.Combine(IOPath.GetTempPath(), "FinderCheck" + Process.GetCurrentProcess().Id); Directory.CreateDirectory(t + @"\Sub\Deep"); File.WriteAllText(t + @"\a10.txt", "ten"); File.WriteAllText(t + @"\a2.txt", "two"); File.WriteAllText(t + @"\Sub\Deep\needle.txt", "x"); Action wait = () => App.Shot(IOPath.Combine(dir, "finder-check.png"));
        try
        {
            Go(t); wait(); Must(string.Join(",", files.Items.OfType<ListBoxItem>().Select(x => ((It)x.Tag).Name)) == "a2.txt,a10.txt,Sub", "by name, numbers in order");
            Pick("a2.txt"); Duplicate(); wait(); Must(Directory.GetFiles(t).Length == 3 && File.Exists(t + @"\a2.txt"), "duplicate"); Pick("a10.txt"); Do(1, new[] { t + @"\a10.txt" }, t + @"\Sub"); wait(); Must(File.Exists(t + @"\Sub\a10.txt") && !File.Exists(t + @"\a10.txt"), "moved");
            Pick("a2.txt"); SetTag(3); wait(); Must(Tags.Of(t + @"\a2.txt") == 3, "tag"); Tags.Set(t + @"\a2.txt", 0);
            find.Text = "needle"; typing.Stop(); Load(); wait(); Must(files.Items.Count == 1, "search in folders"); find.Text = ""; typing.Stop(); Load(); wait();
            // Deleting: to the Trash, back again, and for good.
            var gone = "FinderCheck gone " + Process.GetCurrentProcess().Id; File.WriteAllText(t + "\\" + gone + ".txt", "x"); Directory.CreateDirectory(t + "\\" + gone + "\\in"); File.WriteAllText(t + "\\" + gone + "\\in\\f.txt", "x"); Load(); wait();
            Pick(gone + ".txt", gone); Must(files.SelectedItems.Count == 2, "picked"); ToTrash(); wait(); Must(!File.Exists(t + "\\" + gone + ".txt") && !Directory.Exists(t + "\\" + gone), "to the Trash");
            Go("trash"); wait(); Must(files.Items.OfType<ListBoxItem>().Count(x => ((It)x.Tag).Name.StartsWith(gone)) == 2, "in the Trash"); files.SelectAll(); { var cm = FileMenu(); cm.PlacementTarget = this; cm.IsOpen = true; App.Pump(); App.Pump(); var bm = new RenderTargetBitmap((int)(cm.ActualWidth * 2) + 80, (int)(cm.ActualHeight * 2) + 80, 192, 192, PixelFormats.Pbgra32); bm.Render(cm); var en = new PngBitmapEncoder(); en.Frames.Add(BitmapFrame.Create(bm)); using (var o = File.Create(IOPath.Combine(dir, "finder-trash-menu.png"))) en.Save(o); cm.IsOpen = false; } ForGood(); App.Shot(IOPath.Combine(dir, "finder-trash-two.png")); Dismiss(); files.UnselectAll();
            files.UnselectAll(); foreach (ListBoxItem x in files.Items) if (((It)x.Tag).Name.StartsWith(gone) && ((It)x.Tag).Dir) x.IsSelected = true; PutBack(); wait(); Must(File.Exists(t + "\\" + gone + "\\in\\f.txt"), "put back");
            Load(); wait(); files.UnselectAll(); foreach (ListBoxItem x in files.Items) if (((It)x.Tag).Name.StartsWith(gone)) x.IsSelected = true; Must(files.SelectedItems.Count == 1, "one left"); Erase(Sel().ToList()); wait(); Load(); wait(); Must(!files.Items.OfType<ListBoxItem>().Any(x => ((It)x.Tag).Name.StartsWith(gone)), "erased from the Trash");
            Go(t); wait(); Pick(gone); Erase(Sel().ToList()); wait(); Must(!Directory.Exists(t + "\\" + gone), "deleted for good");
            var time = Stopwatch.StartNew(); Go(Environment.SystemDirectory); wait(); Console.WriteLine("big folder " + files.Items.Count + " items " + time.ElapsedMilliseconds + " ms"); Go(t); wait();
            Must(U_Target("missing.lnk") == "", "missing shortcut"); Must(Cat("Visual Studio Code") == "Developer Tools" && Cat("Roblox Player") == "Games" && Cat("Something") == "Other", "categories");
        }
        finally { Go(Home); wait(); Directory.Delete(t, true); }
        Go("trash"); wait(); foreach (var w in new[] { "a.txt", "Laporan_keuangan_bulan_Desember_2026_revisi_terakhir_yang_benar_sekali.docx" }) { Sure("“" + w + "”", null); App.Shot(IOPath.Combine(dir, "finder-ask-" + w.Length + ".png")); Dismiss(); } Empty(); App.Shot(IOPath.Combine(dir, "finder-ask-empty.png")); Dismiss();
        foreach (var p in new[] { "pc", "apps", "recents", "trash", F(Environment.SpecialFolder.MyDocuments), Home }) { Go(p); App.Shot(IOPath.Combine(dir, "finder-" + (p.Contains("\\") ? IOPath.GetFileName(p) : p) + ".png")); }
        Modes(dir); MoreCheck(dir);
    }
}
