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
using Side = System.Windows.Controls.Dock;
using IOPath = System.IO.Path;

[assembly: System.Reflection.AssemblyTitle("Finder")]

static class Start
{
    [STAThread]
    static int Main(string[] a)
    {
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

class It { public string Path, Name, App, Sub, Kind = ""; public bool Dir, Drive; public long Size = -1; public DateTime Mod; public object Shell; }

static class Tags
{
    public static readonly string[] Names = { "Red", "Orange", "Yellow", "Green", "Blue", "Purple", "Gray" };
    public static readonly uint[] Colors = { 0xFF453A, 0xFF9F0A, 0xFFD60A, 0x32D74B, 0x0A84FF, 0xBF5AF2, 0x98989D };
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

class FinderWin : MacWin
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FileOp { public IntPtr h; public int what; [MarshalAs(UnmanagedType.LPWStr)] public string from, to; public ushort flags; public int aborted; public IntPtr map; [MarshalAs(UnmanagedType.LPWStr)] public string title; }
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref FileOp o);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Info { public IntPtr icon; public int index, attr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfoW(string p, int attr, ref Info i, int size, int flags);

    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }, files = new ListBox { Style = (Style)U.Res["Files"] };
    readonly TextBlock title = U.T("", 15, true), status = U.T("", 11, false, "Text2");
    readonly TextBox find = new TextBox(); readonly Border findBox;
    readonly Slider size = new Slider { Style = (Style)U.Res["Range"], Minimum = 40, Maximum = 128, Width = 90 };
    readonly StackPanel pills = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 16, 6) };
    readonly Grid heads = new Grid { Margin = new Thickness(18, 0, 18, 2) };
    readonly List<string> hist = new List<string>(); readonly Button back, fwd, share, tag; int at = -1, run; bool quiet, list; string sort = "Name", cat = "All"; bool down;
    List<It> all = new List<It>(); FileSystemWatcher watch; readonly DispatcherTimer again = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }, typing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
    const string Me = @"HKCU\Software\MacamMac";
    public static string PickOut, PickTitle; public static bool PickMany, PickDirs; public static string[] PickExt; Button pickOk;
    static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string F(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }
    static string Downloads { get { var p = Environment.ExpandEnvironmentVariables(Reg.Str(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", "{374DE290-123F-4565-9164-39C4925E467B}")); return p != "" ? p : IOPath.Combine(Home, "Downloads"); } }

    public FinderWin() : base("Finder", "finder.png", 860, 560, 190)
    {
        App.Win = this; LeftSide.Children.Add(side); list = Reg.Int(Me, "finderList", 0) != 0; size.Value = Reg.Int(Me, "finderSize", 64);
        side.SelectionChanged += (s, e) => { var it = side.SelectedItem as ListBoxItem; if (!quiet && it != null) Go((string)it.Tag); };

        var bar = new DockPanel { Margin = new Thickness(12, 12, 12, 8), Background = Brushes.Transparent };
        back = Tool(0xE76B, "Back", () => Step(-1)); fwd = Tool(0xE76C, "Forward", () => Step(1)); bar.Children.Add(back); bar.Children.Add(fwd);
        findBox = SearchBox(find); findBox.Width = 150; findBox.Visibility = Visibility.Collapsed; Button mag = null;
        Action<bool> searching = on => { findBox.Visibility = on ? Visibility.Visible : Visibility.Collapsed; mag.Visibility = on ? Visibility.Collapsed : Visibility.Visible; if (on) Dispatcher.BeginInvoke((Action)(() => find.Focus()), DispatcherPriority.Input); else { find.Text = ""; files.Focus(); } };
        mag = Tool(0xE721, "Search", () => searching(true)); find.LostKeyboardFocus += (s, e) => { if (find.Text == "") searching(false); };
        find.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { searching(false); e.Handled = true; } if (e.Key == Key.Down) files.Focus(); };
        find.TextChanged += (s, e) => { typing.Stop(); typing.Start(); }; typing.Tick += (s, e) => { typing.Stop(); Load(); };
        Button view = null, group = null, more = null; share = tag = null;
        more = Tool(0xE712, "More", () => Hang(more, FolderMenu())); tag = Tool(0xE8EC, "Tags", () => Hang(tag, TagMenu())); share = Tool(0xE72D, "Share", () => Hang(share, ShareMenu()));
        group = Tool(0xE8CB, "Sort by", () => { var m = new ContextMenu(); foreach (var x in new[] { "Name", "Kind", "Date Modified", "Size" }) { var k = x; m.Items.Add(Mi(k, () => Sort(k), null, sort == k)); } Hang(group, m); });
        view = Tool(0xF0E2, "View", () => { var m = new ContextMenu(); m.Items.Add(Mi("as Icons", () => View(false), "Ctrl+1", !list)); m.Items.Add(Mi("as List", () => View(true), "Ctrl+2", list)); Hang(view, m); });
        foreach (UIElement x in new UIElement[] { findBox, mag, more, tag, share, group, view }) { DockPanel.SetDock(x, Side.Right); bar.Children.Add(x); }
        title.Margin = new Thickness(10, 0, 8, 0); bar.Children.Add(title);
        var foot = new DockPanel { Margin = new Thickness(14, 3, 14, 4), Height = 22 }; DockPanel.SetDock(size, Side.Right); AutomationProperties.SetName(size, "Icon size"); foot.Children.Add(size); foot.Children.Add(status); status.HorizontalAlignment = HorizontalAlignment.Center; status.Margin = new Thickness(90, 0, 0, 0);
        var footLine = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = foot }, Border.BorderBrushProperty, "Line");
        DockPanel.SetDock(bar, Side.Top); DockPanel.SetDock(footLine, Side.Bottom); DockPanel.SetDock(pills, Side.Top); DockPanel.SetDock(heads, Side.Top);
        RightSide.Children.Add(bar); if (PickOut != null) RightSide.Children.Add(PickBar()); RightSide.Children.Add(footLine); RightSide.Children.Add(pills); RightSide.Children.Add(heads); RightSide.Children.Add(files);
        ScrollViewer.SetHorizontalScrollBarVisibility(files, ScrollBarVisibility.Disabled);
        size.ValueChanged += (s, e) => { foreach (ListBoxItem i in files.Items) { var c = i.Content as FrameworkElement; if (c != null && !list) Fit(i); } };
        size.PreviewMouseLeftButtonUp += (s, e) => Reg.Set(Me, "finderSize", (int)size.Value); size.LostKeyboardFocus += (s, e) => Reg.Set(Me, "finderSize", (int)size.Value);

        files.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((s, e) => Icons()));
        files.SelectionChanged += (s, e) => { foreach (ListBoxItem i in e.AddedItems.Cast<object>().Concat(e.RemovedItems.Cast<object>()).OfType<ListBoxItem>()) Paint(i); Status(); };
        files.MouseDoubleClick += (s, e) => { var i = Hit(e.OriginalSource); if (i != null && e.ChangedButton == MouseButton.Left && !(e.OriginalSource is TextBox)) Open(); };
        files.PreviewMouseLeftButtonDown += (s, e) => { grab = Hit(e.OriginalSource) != null && !(Up<TextBox>(e.OriginalSource) != null) ? (Point?)e.GetPosition(this) : null; if (Hit(e.OriginalSource) == null && Up<System.Windows.Controls.Primitives.ScrollBar>(e.OriginalSource) == null) { files.UnselectAll(); files.Focus(); } };
        files.PreviewMouseMove += (s, e) => Drag(e); files.PreviewMouseLeftButtonUp += (s, e) => grab = null;
        files.PreviewMouseRightButtonUp += (s, e) => { var i = Hit(e.OriginalSource); if (i == null) files.UnselectAll(); else if (!i.IsSelected) { files.UnselectAll(); i.IsSelected = true; } var m = i == null ? FolderMenu() : FileMenu(); if (m.Items.Count > 0) { m.PlacementTarget = files; m.IsOpen = true; } e.Handled = true; };
        files.AllowDrop = true; files.DragOver += (s, e) => { e.Effects = Wanted(e, Under(e)); e.Handled = true; }; files.Drop += (s, e) => Dropped(e, Under(e));
        side.AllowDrop = true; side.DragOver += (s, e) => { e.Effects = Wanted(e, SideUnder(e)); e.Handled = true; }; side.Drop += (s, e) => Dropped(e, SideUnder(e));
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
        quiet = true; find.Text = ""; quiet = false; typing.Stop(); back.IsEnabled = at > 0; fwd.IsEnabled = at < hist.Count - 1; title.Text = NameOf(Here); Title = "Finder"; Places(); cat = "All"; Watch(); Load();
        files.Focus();
    }
    static string NameOf(string p)
    {
        if (p == "recents") return "Recents"; if (p == "apps") return "Applications"; if (p == "pc") return "This PC"; if (p == "trash") return "Trash"; if (p.StartsWith("tag:")) return Tags.Names[int.Parse(p.Substring(4)) - 1];
        if (p.Length <= 3) { var d = new DriveInfo(p); return (d.IsReady && d.VolumeLabel != "" ? d.VolumeLabel : "Local Disk") + " (" + p.Substring(0, 2) + ")"; }
        return p == F(Environment.SpecialFolder.MyPictures) ? "Images" : p == F(Environment.SpecialFolder.MyVideos) ? "Movies" : p == Downloads ? "Downloads" : p == F(Environment.SpecialFolder.MyDocuments) ? "Documents" : IOPath.GetFileName(p);
    }
    // The folders File Explorer keeps under Quick access, in its order. Until they are read: the usual ones.
    static List<string> pinned; static readonly List<string> Usual = new List<string> { F(Environment.SpecialFolder.DesktopDirectory), Downloads, F(Environment.SpecialFolder.MyDocuments), F(Environment.SpecialFolder.MyPictures), F(Environment.SpecialFolder.MyMusic), F(Environment.SpecialFolder.MyVideos) };
    static int GlyphOf(string p)
    {
        return p == F(Environment.SpecialFolder.DesktopDirectory) ? 0xE7F4 : p == F(Environment.SpecialFolder.MyDocuments) ? 0xE8A5 : p == Downloads ? 0xE896 : p == F(Environment.SpecialFolder.MyPictures) ? 0xE8B9 : p == F(Environment.SpecialFolder.MyMusic) ? 0xE8D6 : p == F(Environment.SpecialFolder.MyVideos) ? 0xE8B2 : 0xE8B7;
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
        Action<string> head = t => { var h = U.T(t, 11, true, "Text2"); side.Items.Add(new ListBoxItem { Content = h, IsEnabled = false, Height = 24, Margin = new Thickness(0, side.Items.Count == 0 ? 0 : 10, 0, 0) }); };
        Action<string, string, int, uint> add = (id, name, glyph, dot) =>
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal }; FrameworkElement i = dot != 0 ? (FrameworkElement)new Ellipse { Width = 10, Height = 10, Fill = U.B(dot), Margin = new Thickness(4, 0, 4, 0) } : U.Icon(glyph, 14, "Accent"); i.Width = dot != 0 ? 10 : 18; r.Children.Add(i);
            var t = U.T(name); t.ClearValue(TextBlock.ForegroundProperty); t.Margin = new Thickness(7, 0, 0, 1); t.MaxWidth = 122; r.Children.Add(t); var it = new ListBoxItem { Content = r, Tag = id, Height = 27 };
            if (id == Here) { now = it; if (dot == 0) ((TextBlock)i).Foreground = Brushes.White; } side.Items.Add(it);
        };
        head("Favorites"); add("recents", "Recents", 0xE823, 0); add("apps", "Applications", 0xE71D, 0);
        foreach (var p in pinned ?? Usual) add(p, NameOf(p), GlyphOf(p), 0); if (!(pinned ?? Usual).Contains(Home)) add(Home, IOPath.GetFileName(Home), 0xE80F, 0);
        var od = Environment.GetEnvironmentVariable("OneDrive"); if (!string.IsNullOrEmpty(od) && Directory.Exists(od)) { head("Cloud Storage"); add(od, "OneDrive", 0xE753, 0); }
        head("Locations"); add("pc", "This PC", 0xE7F4, 0); foreach (var d in DriveInfo.GetDrives().Where(x => x.IsReady)) add(d.Name, NameOf(d.Name), 0xEDA2, 0); add("trash", "Trash", 0xE74D, 0);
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
        return new It { Path = f.FullName, Name = n, Dir = d, Size = d ? -1 : ((FileInfo)f).Length, Mod = f.LastWriteTime, Kind = d ? "Folder" : "" };
    }
    static It PathIt(string p) { return Directory.Exists(p) ? FileIt(new DirectoryInfo(p)) : File.Exists(p) ? FileIt(new FileInfo(p)) : null; }
    // As in File Explorer: hidden files only when it shows them too.
    static readonly FileAttributes Unseen = Reg.Int(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", 2) == 1 ? FileAttributes.System : FileAttributes.Hidden | FileAttributes.System;
    // Like macOS, names starting with a dot (apps' settings folders) stay out of sight unless hidden files are shown.
    static bool Shown(FileSystemInfo f) { return (f.Attributes & Unseen) == 0 && ((Unseen & FileAttributes.Hidden) == 0 || !f.Name.StartsWith(".")); }
    static List<It> Read(string p, string q, Func<bool> stop)
    {
        if (p == "apps") return Win.Apps().Where(a => !a.Key.StartsWith("http", StringComparison.OrdinalIgnoreCase)).Select(a => new It { App = a.Key, Path = a.Key, Name = a.Value, Kind = "Application" }).ToList();
        if (p == "pc") return DriveInfo.GetDrives().Where(d => d.IsReady).Select(d => new It { Path = d.Name, Name = NameOf(d.Name), Dir = true, Drive = true, Kind = "Disk", Sub = Win.Size(d.AvailableFreeSpace) + " available" }).ToList();
        if (p.StartsWith("tag:")) return Tags.With(int.Parse(p.Substring(4))).Select(PathIt).Where(x => x != null).ToList();
        if (p == "recents") return Recent();
        if (p == "trash") return Trash();
        var r = new List<It>();
        if (string.IsNullOrEmpty(q)) { foreach (var f in new DirectoryInfo(p).EnumerateFileSystemInfos()) if (Shown(f)) try { r.Add(FileIt(f)); } catch (IOException) { } return r; }
        var todo = new Queue<string>(); todo.Enqueue(p);   // The nearest folders first.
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
            if (my != run) return; if (q != "" && Folder == null) l = l.Where(x => x.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList(); all = l; Fill(sel);
        }, e => { if (my != run) return; all = new List<It>(); Fill(sel); status.Text = e is UnauthorizedAccessException || e.InnerException is UnauthorizedAccessException ? "You don't have permission to open this folder" : e.Message; });
    }

    // ---- Showing ----------------------------------------------------------------
    void Sort(string k) { down = sort == k && list && !down; sort = k; Fill(Sel().Select(x => x.Path).ToList()); }
    void View(bool l) { list = l; Reg.Set(Me, "finderList", l ? 1 : 0); Fill(Sel().Select(x => x.Path).ToList()); }
    static string Kind(It i)
    {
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
        l = dated ? l.OrderByDescending(i => i.Mod) : sort == "Kind" ? l.OrderBy(i => Kind(i)).ThenBy(key, Nat) : sort == "Date Modified" ? l.OrderByDescending(i => i.Mod) : sort == "Size" ? l.OrderByDescending(i => i.Size) : l.OrderBy(i => i.Dir ? 0 : 1).ThenBy(key, Nat);
        if (down) l = l.Reverse(); var todo = l.ToList(); int my = run;
        heads.Visibility = list ? Visibility.Visible : Visibility.Collapsed; if (list) Heads();
        files.ItemsPanel = Panel(list); files.Items.Clear(); size.Visibility = list ? Visibility.Hidden : Visibility.Visible;
        Action<int> part = null; part = from =>   // Big folders appear in parts so that the window keeps answering.
        {
            if (my != run || from > 0 && (files.Items.Count != from)) return;
            foreach (var i in todo.Skip(from).Take(150)) { var it = Item(i); files.Items.Add(it); if (sel.Contains(i.Path)) it.IsSelected = true; }
            Dispatcher.BeginInvoke((Action)Icons, DispatcherPriority.Loaded); if (from + 150 < todo.Count) Dispatcher.BeginInvoke((Action)(() => part(from + 150)), DispatcherPriority.Background);
        };
        part(0); Status();
    }
    [DllImport("shlwapi", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
    static int StrCmp(string a, string b) { return StrCmpLogicalW(a, b); }
    static readonly IComparer<string> Nat = Comparer<string>.Create(StrCmp);
    static ItemsPanelTemplate Panel(bool l) { var f = new FrameworkElementFactory(l ? typeof(StackPanel) : typeof(WrapPanel)); return new ItemsPanelTemplate(f); }
    static readonly double[] Cols = { 0, 150, 80, 150 };
    static Grid Columns() { var g = new Grid(); foreach (var c in Cols) g.ColumnDefinitions.Add(new ColumnDefinition { Width = c == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(c) }); return g; }
    void Heads()
    {
        heads.Children.Clear(); var g = Columns(); string[] n = { "Name", "Date Modified", "Size", "Kind" };
        for (int i = 0; i < 4; i++) { var x = n[i]; var t = U.T(x + (sort == x ? down ? "  ⌄" : "  ⌃" : ""), 11, sort == x, "Text2"); var b = U.Click(t, () => Sort(x), "Sort by " + x); b.Margin = new Thickness(i == 0 ? 8 : 0, 0, 0, 0); Grid.SetColumn(b, i); g.Children.Add(b); }
        heads.Children.Add(g);
    }

    ListBoxItem Item(It i)
    {
        var it = new ListBoxItem { Tag = i }; AutomationProperties.SetName(it, i.Name); int tg = i.App == null && !i.Drive ? Tags.Of(i.Path) : 0; var pic = new Image { Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); if (i.Dir) pic.Source = i.Drive ? Disk : FolderPic(i.Path);
        var name = U.T(i.Name, 12); name.ClearValue(TextBlock.ForegroundProperty); var dot = tg == 0 ? null : new Ellipse { Width = 9, Height = 9, Fill = U.B(Tags.Colors[tg - 1]), Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        if (list)
        {
            var g = Columns(); g.Height = 26; var r = new DockPanel { Margin = new Thickness(8, 0, 8, 0) }; pic.Width = pic.Height = 18; r.Children.Add(pic); if (dot != null) { DockPanel.SetDock(dot, Side.Right); r.Children.Add(dot); } name.Margin = new Thickness(8, 0, 4, 1); name.TextTrimming = TextTrimming.CharacterEllipsis; r.Children.Add(name); g.Children.Add(r);
            string[] v = { i.Mod.Year > 1980 ? i.Mod.ToString("d MMM yyyy, HH:mm") : "--", i.Size >= 0 ? Win.Size(i.Size) : "--", Kind(i) }; for (int c = 0; c < 3; c++) { var t = U.T(v[c], 12, false, "Text2"); Grid.SetColumn(t, c + 1); t.Margin = new Thickness(0, 0, 8, 0); g.Children.Add(t); }
            it.Content = new Border { CornerRadius = new CornerRadius(6), Child = g };
        }
        else
        {
            var p = new StackPanel { Margin = new Thickness(3, 4, 3, 8) }; p.Children.Add(new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(5), HorizontalAlignment = HorizontalAlignment.Center, Child = pic });
            name.TextWrapping = TextWrapping.Wrap; name.TextAlignment = TextAlignment.Center; name.MaxHeight = 32; var r = new StackPanel { Orientation = Orientation.Horizontal }; if (dot != null) r.Children.Add(dot); r.Children.Add(name);
            p.Children.Add(new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 1, 5, 2), HorizontalAlignment = HorizontalAlignment.Center, Child = r, Margin = new Thickness(0, 2, 0, 0) });
            if (i.Sub != null) { var s = U.T(i.Sub, 11, false, "Accent"); s.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(s); }
            it.Content = p; it.VerticalAlignment = VerticalAlignment.Top; Fit(it);
        }
        return it;
    }
    void Fit(ListBoxItem it)
    {
        var p = (StackPanel)it.Content; double s = size.Value; p.Width = Math.Max(92, s + 34); var pic = (Image)((Border)p.Children[0]).Child; pic.Width = pic.Height = s; ((TextBlock)((StackPanel)((Border)p.Children[1]).Child).Children.OfType<TextBlock>().First()).MaxWidth = p.Width - 24;
    }
    void Paint(ListBoxItem it)
    {
        bool on = it.IsSelected; if (list) { var b = (Border)it.Content; if (on) U.Dyn(b, Border.BackgroundProperty, "Accent"); else b.Background = null; if (on) it.Foreground = Brushes.White; else it.ClearValue(ForegroundProperty); return; }
        var p = (StackPanel)it.Content; var a = (Border)p.Children[0]; var n = (Border)p.Children[1]; if (on) { U.Dyn(a, Border.BackgroundProperty, "Ctl"); U.Dyn(n, Border.BackgroundProperty, "Accent"); it.Foreground = Brushes.White; } else { a.Background = null; n.Background = null; it.ClearValue(ForegroundProperty); }
    }
    ScrollViewer Sv() { files.ApplyTemplate(); return (ScrollViewer)files.Template.FindName("Sv", files); }
    static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>();
    void Icons()   // Only for what is in view.
    {
        double h = files.ActualHeight; foreach (ListBoxItem it in files.Items)
        {
            var i = (It)it.Tag; if (i.Dir || i.Shell != null || !it.IsLoaded) continue; var y = it.TranslatePoint(new Point(), files).Y; if (y > h + 100) break; if (y < -200) continue;
            i.Shell = 1; var pic = list ? ((DockPanel)((Grid)((Border)it.Content).Child).Children[0]).Children.OfType<Image>().First() : (Image)((Border)((StackPanel)it.Content).Children[0]).Child;
            var key = i.Path + "|" + i.Mod.Ticks; BitmapSource had; if (cache.TryGetValue(key, out had)) { pic.Source = had; i.Shell = null; continue; }
            U.Async(() => i.App != null ? MacIcons.For(i.App) ?? Win.AppIcon(@"shell:AppsFolder\" + i.App, 128) : Win.AppIcon(i.Path, 128, true), b => { i.Shell = null; if (b == null) b = Blank; if (cache.Count > 1500) cache.Clear(); cache[key] = b; pic.Source = b; });
        }
    }
    static BitmapSource blank; static BitmapSource Blank { get { return blank ?? (blank = Flat(new GeometryDrawing(U.B(0xE8E8EA), new Pen(U.B(0xB8B8BC), 2), Geometry.Parse("M34,14L80,14L100,34L100,114L34,114Z")))); } }
    static BitmapSource Flat(Drawing d) { var v = new DrawingVisual(); using (var c = v.RenderOpen()) c.DrawDrawing(d); var r = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze(); return r; }

    // The folder and disk are our own drawings.
    static readonly uint[] FolderColors = { 0x3FA9F5, 0x3FA9F5, 0xA66BD3, 0xF77FB3, 0xEE5A5F, 0xF59B3A, 0xF2C230, 0x6CC35A, 0x9A9AA0, 0x9BA6E0 };
    static readonly Dictionary<string, ImageSource> folders = new Dictionary<string, ImageSource>();
    static ImageSource FolderPic(string path)
    {
        int g = path == Downloads ? 0xE896 : path == F(Environment.SpecialFolder.MyDocuments) ? 0xE8A5 : path == F(Environment.SpecialFolder.MyPictures) ? 0xE8B9 : path == F(Environment.SpecialFolder.MyMusic) ? 0xE8D6 : path == F(Environment.SpecialFolder.MyVideos) ? 0xE8B2 : path == F(Environment.SpecialFolder.DesktopDirectory) ? 0xE7F4 : 0;
        int n = Math.Max(0, Math.Min(FolderColors.Length - 1, global::Dock.Get("folderColor", 0))); var k = n + "|" + g; ImageSource s; if (folders.TryGetValue(k, out s)) return s;
        var c = U.C(FolderColors[n]); Func<double, Color> mix = v => v >= 0 ? Color.FromRgb((byte)(c.R + (255 - c.R) * v), (byte)(c.G + (255 - c.G) * v), (byte)(c.B + (255 - c.B) * v)) : Color.FromRgb((byte)(c.R * (1 + v)), (byte)(c.G * (1 + v)), (byte)(c.B * (1 + v)));
        var d = new DrawingGroup(); d.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 128, 128))));
        d.Children.Add(new GeometryDrawing(new LinearGradientBrush(mix(-.12), mix(-.28), 90), null, Geometry.Parse("M6,30Q6,20 16,20L44,20Q49,20 53,24L58,29L112,29Q122,29 122,39L122,60L6,60Z")));
        d.Children.Add(new GeometryDrawing(new LinearGradientBrush(mix(.34), mix(.02), 90), null, new RectangleGeometry(new Rect(6, 40, 116, 69), 10, 10)));
        d.Children.Add(new GeometryDrawing(U.B(0xFFFFFF, 90), null, new RectangleGeometry(new Rect(15, 40, 98, 1.6))));
        if (g != 0) { var t = new FormattedText(((char)g).ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe Fluent Icons"), 34, Brushes.Black, null, TextFormattingMode.Ideal); d.Children.Add(new GeometryDrawing(new SolidColorBrush(mix(-.3)), null, t.BuildGeometry(new Point(64 - t.Width / 2, 75 - t.Height / 2)))); }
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
        int n = files.Items.Count, s = files.SelectedItems.Count; long b = Sel().Sum(x => Math.Max(0, x.Size)); string free = ""; var root = Folder == null ? null : IOPath.GetPathRoot(Folder);
        try { if (root != null && root.Length == 3) free = ", " + Win.Size(new DriveInfo(root).AvailableFreeSpace) + " available"; } catch (IOException) { }
        if (n < all.Count && cat == "All") n = all.Count; status.Text = s > 0 ? s + " of " + n + " selected" + (b > 0 ? ", " + Win.Size(b) : "") : n + (n == 1 ? " item" : " items") + free;
        share.IsEnabled = tag.IsEnabled = s > 0 && Sel().All(x => x.App == null && !x.Drive) && Here != "trash";
    }

    // ---- What can be done --------------------------------------------------------
    IEnumerable<It> Sel() { return files.SelectedItems.OfType<ListBoxItem>().Select(x => (It)x.Tag); }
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
        if (one != null && Folder == null) m.Items.Add(Mi("Show in Enclosing Folder", () => Go(IOPath.GetDirectoryName(one.Path)))); sep();
        m.Items.Add(Mi("Move to Trash", ToTrash, "Del")); m.Items.Add(Mi("Delete Immediately…", ForGood, "Shift+Del")); sep();
        if (one != null) { m.Items.Add(Mi("Get Info", () => Details(one), "Ctrl+I")); m.Items.Add(Mi("Rename", Rename, "F2")); } if (Folder != null) m.Items.Add(Mi("Duplicate", Duplicate, "Ctrl+D")); if (one != null) m.Items.Add(Mi("Quick Look", Look, "Space")); sep();
        m.Items.Add(Mi("Copy", () => Copy(false), "Ctrl+C")); m.Items.Add(Mi("Cut", () => Copy(true), "Ctrl+X")); sep(); m.Items.Add(TagRow(m)); return m;
    }
    FrameworkElement TagRow(ContextMenu m)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 3, 0, 4) }; int now = Sel().Select(x => Tags.Of(x.Path)).FirstOrDefault();
        for (int i = 1; i <= 7; i++) { int n = i; var e = new Ellipse { Width = 14, Height = 14, Fill = U.B(Tags.Colors[i - 1]), StrokeThickness = 2, Stroke = now == i ? Brushes.White : Brushes.Transparent }; var b = U.Click(e, () => { m.IsOpen = false; SetTag(now == n ? 0 : n); }, Tags.Names[i - 1]); b.Margin = new Thickness(0, 0, 7, 0); p.Children.Add(b); } return p;
    }
    void SetTag(int n) { U.Try(() => { foreach (var x in Sel()) Tags.Set(x.Path, n); Load(true); }); }
    ContextMenu TagMenu() { var m = new ContextMenu(); int now = Sel().Select(x => Tags.Of(x.Path)).FirstOrDefault(); for (int i = 1; i <= 7; i++) { int n = i; m.Items.Add(Mi(Tags.Names[i - 1], () => SetTag(now == n ? 0 : n), null, now == n)); } return m; }
    ContextMenu ShareMenu() { var m = new ContextMenu(); m.Items.Add(Mi("Copy", () => Copy(false), "Ctrl+C")); m.Items.Add(Mi("Copy as Path", () => U.Try(() => Clipboard.SetText(string.Join("\r\n", Sel().Select(x => x.Path)))))); m.Items.Add(Mi("Show in File Explorer", () => U.Open("explorer.exe", "/select,\"" + Sel().First().Path + "\""))); return m; }
    ContextMenu FolderMenu()
    {
        var m = new ContextMenu(); if (Here == "trash") { m.Items.Add(Mi("Empty Trash…", files.Items.Count > 0 ? (Action)Empty : null)); return m; }
        if (Folder != null) { m.Items.Add(Mi("New Folder", NewFolder, "Ctrl+Shift+N")); m.Items.Add(Mi("Paste", Clipboard.ContainsFileDropList() ? (Action)Paste : null, "Ctrl+V")); m.Items.Add(new Separator()); m.Items.Add(Mi("Get Info", () => Details(PathIt(Folder)))); m.Items.Add(Mi("Show in File Explorer", () => U.Open("explorer.exe", "\"" + Folder + "\""))); m.Items.Add(new Separator()); }
        m.Items.Add(Mi("as Icons", () => View(false), "Ctrl+1", !list)); m.Items.Add(Mi("as List", () => View(true), "Ctrl+2", list)); m.Items.Add(new Separator()); foreach (var x in new[] { "Name", "Kind", "Date Modified", "Size" }) { var k = x; m.Items.Add(Mi("Sort by " + k, () => Sort(k), null, sort == k)); } return m;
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
        Ask("Are you sure you want to delete " + what + "?", "It will be deleted immediately. You can't undo this action.", "Delete", () => Erase(l));
    }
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
        var it = files.SelectedItems.Count == 1 ? (ListBoxItem)files.SelectedItem : null; if (it == null || editing) return; var i = (It)it.Tag; if (i.App != null || i.Drive || Here == "trash") return;
        var t = list ? ((DockPanel)((Grid)((Border)it.Content).Child).Children[0]).Children.OfType<TextBlock>().First() : ((StackPanel)((Border)((StackPanel)it.Content).Children[1]).Child).Children.OfType<TextBlock>().First(); var host = (Panel)t.Parent; int at0 = host.Children.IndexOf(t);
        var real = IOPath.GetFileName(i.Path); var box = new TextBox { Text = real, FontSize = 12, MinWidth = 90, MaxWidth = list ? 400 : 130, Template = (ControlTemplate)U.Res["FieldT"], Margin = t.Margin }; box.Foreground = Brushes.White; box.CaretBrush = Brushes.White; if (IsLight && !it.IsSelected) box.Foreground = Brushes.Black;
        editing = true; bool done = false; host.Children[at0].Visibility = Visibility.Collapsed; host.Children.Insert(at0, box); AutomationProperties.SetName(box, "New name");
        Action<bool> end = ok =>
        {
            if (done) return; done = true; editing = false; host.Children.Remove(box); t.Visibility = Visibility.Visible; var n = box.Text.Trim(); if (!ok || n == real || n == "") return;
            if (n.IndexOfAny(IOPath.GetInvalidFileNameChars()) >= 0 || n.EndsWith(".")) { Tell("The name “" + n + "” can't be used", "Try a name without \\ / : * ? \" < > |"); return; }
            var to = IOPath.Combine(IOPath.GetDirectoryName(i.Path), n); if ((File.Exists(to) || Directory.Exists(to)) && !string.Equals(to, i.Path, StringComparison.OrdinalIgnoreCase)) { Tell("The name “" + n + "” is already taken", "Please choose a different name."); return; }
            U.Try(() => { int tg = Tags.Of(i.Path); if (i.Dir) Directory.Move(i.Path, to); else File.Move(i.Path, to); if (tg != 0) { Tags.Set(i.Path, 0); Tags.Set(to, tg); } all.Remove(i); all.Add(PathIt(to)); Fill(new List<string> { to }); });
        };
        box.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; end(true); files.Focus(); } else if (e.Key == Key.Escape) { e.Handled = true; end(false); files.Focus(); } }; box.LostKeyboardFocus += (s, e) => end(true);
        box.Focus(); var dotAt = i.Dir ? -1 : real.LastIndexOf('.'); if (dotAt > 0) box.Select(0, dotAt); else box.SelectAll();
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
        else if (new[] { ".txt", ".md", ".log", ".json", ".csv", ".xml", ".ini", ".py", ".js", ".cs", ".cpp", ".html", ".css", ".ps1" }.Contains(x)) try { using (var r = new StreamReader(i.Path)) { var c = new char[6000]; int n = r.Read(c, 0, 6000); v = new ScrollViewer { Style = (Style)U.Res["Over"], MaxHeight = 380, Content = U.T(new string(c, 0, n), 12, false, "Text", true) }; } } catch (IOException e) { App.Log(e); }
        if (v == null) { Details(i); return; } Ask(i.Name, Kind(i) + ", " + Win.Size(i.Size), "Close", null, v, "Open", Open, 560);
    }
    void Keys(object s, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox) return; var m = Keyboard.Modifiers; bool c = m == ModifierKeys.Control; Action a = null;
        if (e.Key == Key.Enter) a = Open; else if (e.Key == Key.Space && m == 0) a = Look; else if (e.Key == Key.F2) a = Rename; else if (e.Key == Key.Delete && (m == 0 || m == ModifierKeys.Shift)) a = m != 0 || Here == "trash" ? (Action)ForGood : ToTrash; else if (e.Key == Key.Back) a = () => Step(-1); else if (e.Key == Key.F5) a = () => Load(true);
        else if (c && e.Key == Key.C) a = () => Copy(false); else if (c && e.Key == Key.X) a = () => Copy(true); else if (c && e.Key == Key.V) a = Paste; else if (c && e.Key == Key.D) a = Duplicate; else if (c && e.Key == Key.A) a = files.SelectAll; else if (c && e.Key == Key.F) a = () => { findBox.Visibility = Visibility.Visible; find.Focus(); }; else if (c && e.Key == Key.I) a = () => Details(Sel().FirstOrDefault(x => x.App == null && !x.Drive));
        else if (c && e.Key == Key.D1) a = () => View(false); else if (c && e.Key == Key.D2) a = () => View(true); else if (m == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.N) a = NewFolder; else if (m == ModifierKeys.Alt && e.SystemKey == Key.Left) a = () => Step(-1); else if (m == ModifierKeys.Alt && e.SystemKey == Key.Right) a = () => Step(1);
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
            Go(t); wait(); Must(string.Join(",", files.Items.OfType<ListBoxItem>().Select(x => ((It)x.Tag).Name)) == "Sub,a2.txt,a10.txt", "folders first, numbers in order");
            Pick("a2.txt"); Duplicate(); wait(); Must(Directory.GetFiles(t).Length == 3 && File.Exists(t + @"\a2.txt"), "duplicate"); Pick("a10.txt"); Do(1, new[] { t + @"\a10.txt" }, t + @"\Sub"); wait(); Must(File.Exists(t + @"\Sub\a10.txt") && !File.Exists(t + @"\a10.txt"), "moved");
            Pick("a2.txt"); SetTag(3); wait(); Must(Tags.Of(t + @"\a2.txt") == 3, "tag"); Tags.Set(t + @"\a2.txt", 0);
            find.Text = "needle"; typing.Stop(); Load(); wait(); Must(files.Items.Count == 1, "search in folders"); find.Text = ""; typing.Stop(); Load(); wait();
            // Deleting: to the Trash, back again, and for good.
            var gone = "FinderCheck gone " + Process.GetCurrentProcess().Id; File.WriteAllText(t + "\\" + gone + ".txt", "x"); Directory.CreateDirectory(t + "\\" + gone + "\\in"); File.WriteAllText(t + "\\" + gone + "\\in\\f.txt", "x"); Load(); wait();
            Pick(gone + ".txt", gone); Must(files.SelectedItems.Count == 2, "picked"); ToTrash(); wait(); Must(!File.Exists(t + "\\" + gone + ".txt") && !Directory.Exists(t + "\\" + gone), "to the Trash");
            Go("trash"); wait(); Must(files.Items.OfType<ListBoxItem>().Count(x => ((It)x.Tag).Name.StartsWith(gone)) == 2, "in the Trash");
            files.UnselectAll(); foreach (ListBoxItem x in files.Items) if (((It)x.Tag).Name.StartsWith(gone) && ((It)x.Tag).Dir) x.IsSelected = true; PutBack(); wait(); Must(File.Exists(t + "\\" + gone + "\\in\\f.txt"), "put back");
            Load(); wait(); files.UnselectAll(); foreach (ListBoxItem x in files.Items) if (((It)x.Tag).Name.StartsWith(gone)) x.IsSelected = true; Must(files.SelectedItems.Count == 1, "one left"); Erase(Sel().ToList()); wait(); Load(); wait(); Must(!files.Items.OfType<ListBoxItem>().Any(x => ((It)x.Tag).Name.StartsWith(gone)), "erased from the Trash");
            Go(t); wait(); Pick(gone); Erase(Sel().ToList()); wait(); Must(!Directory.Exists(t + "\\" + gone), "deleted for good");
            var time = Stopwatch.StartNew(); Go(Environment.SystemDirectory); wait(); Console.WriteLine("big folder " + files.Items.Count + " items " + time.ElapsedMilliseconds + " ms"); Go(t); wait();
            Must(U_Target("missing.lnk") == "", "missing shortcut"); Must(Cat("Visual Studio Code") == "Developer Tools" && Cat("Roblox Player") == "Games" && Cat("Something") == "Other", "categories");
        }
        finally { Go(Home); wait(); Directory.Delete(t, true); }
        foreach (var p in new[] { "pc", "apps", "recents", "trash", F(Environment.SpecialFolder.MyDocuments), Home }) { Go(p); App.Shot(IOPath.Combine(dir, "finder-" + (p.Contains("\\") ? IOPath.GetFileName(p) : p) + ".png")); }
        bool was = list; list = true; Load(); App.Shot(IOPath.Combine(dir, "finder-list.png")); list = was; Theme(true); Load(); App.Shot(IOPath.Combine(dir, "finder-light.png"));
    }
}
