// The Mac window that System Settings and Finder share.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

static class App
{
    public static MacWin Win;
    public static string Dir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
    public static bool Testing;
    public static string Out;                      // Where the self-check saves its pictures.
    public static int Errors, Patience = 6;
    public static void Log(Exception e)
    {
        Errors++; if (Testing) Console.Error.WriteLine(e);
        try { File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mac-apps.log"), DateTime.Now + " " + e + "\r\n"); } catch (IOException) { }
    }

    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string c, string t);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageW(IntPtr h, int m, IntPtr w, ref Copy c);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr GetPropW(IntPtr h, string n);
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] public struct Copy { public IntPtr id; public int size; public IntPtr data; }

    // One window for each app: a second start hands its argument over to the first.
    public static int Run(string[] a, string name, Func<string, MacWin> make, Action<string> shots)
    {
        string arg = a.FirstOrDefault(x => !x.StartsWith("--")) ?? "", dir = a.Where(x => x.StartsWith("--shots=")).Select(x => x.Substring(8)).FirstOrDefault();
        Testing = dir != null; bool first, pick = a.Any(x => x.StartsWith("--pick=")); var one = new Mutex(!pick, "Macam" + name.Replace(" ", ""), out first);   // A picker for another app stands apart.
        if (!first && !Testing && !pick)
        {
            for (int i = 0; i < 20; i++, Thread.Sleep(100)) // The first one may still be starting.
            {
                var h = FindWindowW(null, name); if (h == IntPtr.Zero || GetPropW(h, "MacamMacApp") == IntPtr.Zero) continue;
                SetForegroundWindow(h); var p = Marshal.StringToHGlobalUni(arg); var c = new Copy { id = (IntPtr)0x4D41, size = arg.Length * 2, data = p }; SendMessageW(h, 0x4A, IntPtr.Zero, ref c); Marshal.FreeHGlobal(p); break;
            }
            return 0;
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        // Scroll bars show while the page moves, unless "Always" is chosen.
        EventManager.RegisterClassHandler(typeof(ScrollViewer), ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((s, e) =>
        {
            var v = (ScrollViewer)s; var b = v.Template == null ? null : v.Template.FindName("PART_VerticalScrollBar", v) as UIElement; if (b == null || b.IsMouseCaptureWithin) return;
            if (Reg.Int(@"HKCU\Software\MacamMac", "scrollBars", 0) != 0) { b.BeginAnimation(UIElement.OpacityProperty, null); b.Opacity = 1; return; }
            if (e.VerticalChange == 0 || e.ExtentHeightChange != 0) { b.Opacity = 0; return; }
            b.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 0, new Duration(TimeSpan.FromMilliseconds(350))) { BeginTime = TimeSpan.FromMilliseconds(900) }); b.Opacity = 0;
        }));
        // Leopard marks a chosen row in dark blue: everything on it turns white.
        Action<ListBoxItem, bool> white = (i, on) => { foreach (var k in new[] { "Text", "Text2", "Accent" }) if (on && !(k == "Accent" && i.Content is Panel && ((Panel)i.Content).Children.OfType<CheckBox>().Any())) i.Resources[k] = Brushes.White; else i.Resources.Remove(k); };
        EventManager.RegisterClassHandler(typeof(ListBoxItem), ListBoxItem.SelectedEvent, new RoutedEventHandler((s, e) => { var i = (ListBoxItem)s; if (U.Look == 3) i.Dispatcher.BeginInvoke((Action)(() => { if (i.IsSelected && (i.Style == U.Res["SideItem"] || i.Style == U.Res["PlainItem"] || i.Style == U.Res["BlueItem"])) white(i, true); }), DispatcherPriority.Loaded); }));
        EventManager.RegisterClassHandler(typeof(ListBoxItem), ListBoxItem.UnselectedEvent, new RoutedEventHandler((s, e) => { if (U.Look == 3) white((ListBoxItem)s, false); }));
        app.DispatcherUnhandledException += (s, e) => { Log(e.Exception); e.Handled = true; if (!Testing && Win != null) Win.Tell("Something went wrong", e.Exception.Message); };
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml")) U.Res = app.Resources = (ResourceDictionary)XamlReader.Load(s);
        // Until Run, nothing brings an await back to this thread: Music, opened with a song to play, went on elsewhere and stopped.
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
        try { Win = make(arg); }
        catch (Exception e) { Log(e); if (!Testing) MessageBox.Show(e.Message, name); return 1; }
        if (Testing) { Directory.CreateDirectory(dir); Win.Dispatcher.BeginInvoke((Action)(() => { Out = dir; try { shots(dir); if (!Win.Zooms()) Log(new Exception("zoom")); } catch (Exception e) { Log(e); } Console.WriteLine("errors " + Errors); Win.Close(); }), DispatcherPriority.ApplicationIdle); }
        if (!Testing && Win.Apart(arg)) { app.MainWindow = Win; new WindowInteropHelper(Win).EnsureHandle(); app.Run(); } else app.Run(Win); GC.KeepAlive(one); return Testing ? Errors : 0;
    }

    // For the self-check: waits until the page has read everything, then saves a picture of the window.
    public static void Shot(string file)
    {
        var end = DateTime.Now.AddSeconds(Patience);
        do { Pump(); } while (U.Pending > 0 && DateTime.Now < end); for (int i = 0; i < 10; i++) Pump();   // The switches move first.
        if (U.Pending > 0) Console.WriteLine("slow " + System.IO.Path.GetFileName(file));
        // The self-check can also turn from light to dark while the page is open: it must look as if it had been dark from the start.
        if (Environment.GetEnvironmentVariable("MACAM_FLIP") == "1") { bool was = Win.IsLight; var w = System.Diagnostics.Stopwatch.StartNew(); Win.Theme(!was); var a = w.ElapsedMilliseconds; Win.UpdateLayout(); Console.WriteLine("turn " + a + "+" + (w.ElapsedMilliseconds - a) + " ms " + System.IO.Path.GetFileName(file)); for (int i = 0; i < 12; i++) Pump(); Save(file); Win.Theme(was); Pump(); return; }
        Save(file);
    }
    public static void Pump() { var f = new DispatcherFrame(); Win.Dispatcher.BeginInvoke((Action)(() => f.Continue = false), DispatcherPriority.ApplicationIdle); Dispatcher.PushFrame(f); Thread.Sleep(25); }
    static void Save(string file)
    {
        var r = new RenderTargetBitmap((int)Win.ActualWidth, (int)Win.ActualHeight, 96, 96, PixelFormats.Pbgra32); r.Render((Visual)Win.Content);
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var o = File.Create(file)) e.Save(o);
    }
}

// One of the three round window buttons. macOS 27 and 26: a drop of glass, lit from below, with a dark rim at its sides
// and a breath of its colour under it (colours measured in pictures of macOS 27). Older models: a flat circle.
class Drop : FrameworkElement
{
    public uint Color; public Geometry Sign; public bool Solid, Lit = true, Over;
    // From above to below, then the rim. The last row is clear glass, the one after it that in Dark mode.
    static readonly double[] At = { 0, .15, .36, .5, .8, 1 };
    static readonly uint[][] Body = {
        new uint[] { 0xFB6A61, 0xFE6F64, 0xFA7368, 0xFA7E76, 0xF78F87, 0xF3867D, 0xC50A0B }, new uint[] { 0xF6B324, 0xFBBA29, 0xFDC029, 0xFDC837, 0xFDD243, 0xF8CC3C, 0x9D3009 },
        new uint[] { 0x5AC822, 0x61CF29, 0x6FD042, 0x81D559, 0x98D977, 0x8FD26C, 0x095309 }, new uint[] { 0xF1F2F3, 0xF5F6F7, 0xEFEFF3, 0xF2F2F6, 0xF6F7F8, 0xEFF0F1, 0xAAABB0 },
        new uint[] { 0x5E5E62, 0x626266, 0x5A5A5E, 0x5F5F63, 0x6C6C70, 0x68686C, 0x2A2A2D } };
    protected override void OnRender(DrawingContext g)
    {
        g.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 16, 16)); var m = new Point(8, 8);
        if (U.Look >= 2)
        {
            g.DrawEllipse(U.B(Lit ? Color : U.Light ? 0xCDCDD0u : 0x5C5C61u), null, m, 6, 6);
            g.DrawEllipse((Brush)U.Res["Gloss"], new Pen(U.B(0, U.Look == 3 ? (byte)120 : (byte)26), .8), m, 5.6, 5.6);
        }
        else
        {
            var c = Body[!Lit ? U.Light ? 3 : 4 : Color == 0xFF5F57 ? 0 : Color == 0xFEBC2E ? 1 : 2]; var body = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; for (int i = 0; i < At.Length; i++) body.GradientStops.Add(new GradientStop(U.C(c[i]), At[i]));
            if (Lit) g.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(U.C(c[4], 90), .7), new GradientStop(U.C(c[4], 0), 1) }), null, new Point(8, 9.2), 8.6, 8.6);
            g.DrawEllipse(body, null, m, 7, 7);
            // The rim: faint above and below, dark at the sides, with a softer line of it inside.
            Func<byte, byte, Brush> rim = (ends, side) => new LinearGradientBrush(new GradientStopCollection { new GradientStop(U.C(c[6], ends), 0), new GradientStop(U.C(c[6], side), .5), new GradientStop(U.C(c[6], ends), 1) }, 90);
            g.DrawEllipse(null, new Pen(rim(26, 74), .9), m, 6.3, 6.3); g.DrawEllipse(null, new Pen(rim(Lit ? (byte)40 : (byte)90, 235), .6), m, 6.7, 6.7);
        }
        if (!Over) return; var ink = Solid ? U.B(0x002800, 165) : U.B(0x280A00, 165); g.PushTransform(new TranslateTransform(2, 2));
        g.DrawGeometry(Solid ? ink : null, Solid ? null : new Pen(ink, 1.35) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Sign); g.Pop();
    }
}

class MacWin : Window
{
    static MacWin() { EventManager.RegisterClassHandler(typeof(ListBoxItem), ListBoxItem.SelectedEvent, new RoutedEventHandler((s, e) => U.Mark((ListBoxItem)s, true))); EventManager.RegisterClassHandler(typeof(ListBoxItem), ListBoxItem.UnselectedEvent, new RoutedEventHandler((s, e) => U.Mark((ListBoxItem)s, false))); }
    protected readonly DockPanel LeftSide = new DockPanel(), RightSide = new DockPanel();
    protected readonly Grid TopBar = new Grid();   // Beside the three buttons.
    protected readonly Border Frame;
    protected bool Fixed;                          // Its size can't be changed.
    readonly bool one;                             // One pane instead of a side and a page.
    readonly double sideW; readonly Border left, rim; readonly System.Windows.Shapes.Path back = new System.Windows.Shapes.Path();
    readonly Grid root = new Grid(), sheet = new Grid { Visibility = Visibility.Collapsed }; protected bool Asking { get { return sheet.Visibility == Visibility.Visible; } }
    protected DockPanel topRow; bool sideOff; double shift;
    bool light; Rect? unzoomed; Action onCancel;
    public const double Edge = 26;
    const string Pers = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    [DllImport("user32", CharSet = CharSet.Unicode)] protected static extern bool SetPropW(IntPtr h, string n, IntPtr v);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int H, int f);

    // side 0: one pane, all of it in LeftSide.
    public MacWin(string title, string icon, double w, double h, double side)
    {
        one = side == 0;
        Title = title; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.CanMinimize;
        Width = w + 2 * Edge; Height = Math.Min(h, SystemParameters.WorkArea.Height - 20) + 2 * Edge; MinWidth = 640; MinHeight = 420; UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 13;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        if (App.Testing) { ShowInTaskbar = false; ShowActivated = false; WindowStartupLocation = WindowStartupLocation.Manual; Left = -4000; }
        var ico = System.IO.Path.Combine(App.Dir, "icons", icon); if (File.Exists(ico)) Icon = BitmapFrame.Create(new Uri(ico));

        var all = new CornerRadius(14); var lr = new CornerRadius(14, 0, 0, 14);
        Frame = new Border { Margin = new Thickness(Edge), CornerRadius = all }; U.Dyn(back, Shape.FillProperty, "WinTop");
        rim = U.Dyn(new Border { Margin = new Thickness(Edge), CornerRadius = all, BorderThickness = new Thickness(1), IsHitTestVisible = false }, Border.BorderBrushProperty, "Edge");
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = one ? new GridLength(1, GridUnitType.Star) : new GridLength(sideW = side) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = one ? new GridLength(0) : new GridLength(1, GridUnitType.Star) }); Frame.Child = g;
        Grid.SetColumnSpan(back, 2); g.Children.Add(back); left = U.Dyn(new Border { CornerRadius = lr, BorderThickness = new Thickness(0, 0, 1, 0), Child = LeftSide }, Border.BackgroundProperty, "SideBg"); U.Dyn(left, Border.BorderBrushProperty, "Line"); g.Children.Add(left);
        Grid.SetColumn(RightSide, 1); g.Children.Add(RightSide); g.SizeChanged += (s, e) => Round(); left.SizeChanged += (s, e) => { Hole(); Inset(); };

        var lights = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(15, 16, 0, 0), Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        // On the left, in the order of a Mac: close, minimize, zoom.
        lights.Children.Add(Light(0xFF5F57, "M3.3,3.3L8.7,8.7M8.7,3.3L3.3,8.7", "Close", Quit));
        lights.Children.Add(Light(0xFEBC2E, "M2.6,6L9.4,6", "Minimize", () => WindowState = WindowState.Minimized));
        lights.Children.Add(Light(0x28C840, "M2.9,2.9L6.1,2.9L2.9,6.1ZM9.1,9.1L5.9,9.1L9.1,5.9Z", "Zoom", Zoom));
        // Clear glass while another app is in front; coloured, with their signs, under the pointer.
        Action tell = () => { foreach (Button b in lights.Children) { var d = (Drop)b.Content; d.Over = lights.IsMouseOver; d.Lit = b.IsEnabled && (IsActive || App.Testing || d.Over); d.InvalidateVisual(); } };
        lights.MouseEnter += (s, e) => tell(); lights.MouseLeave += (s, e) => tell(); Activated += (s, e) => tell(); Deactivated += (s, e) => tell();
        var top = topRow = new DockPanel(); top.Children.Add(lights); top.Children.Add(TopBar); DockPanel.SetDock(top, System.Windows.Controls.Dock.Top); LeftSide.Children.Add(top);

        root.Children.Add(Frame); root.Children.Add(rim); sheet.Margin = new Thickness(Edge); root.Children.Add(sheet); Content = root;
        Theme(Want());
        Frame.MouseLeftButtonDown += (s, e) => { if (e.GetPosition(Frame).Y < 50 && e.ButtonState == MouseButtonState.Pressed) { grab = e.GetPosition(this); if (e.ClickCount == 2) { grab.X = -1; Zoom(); } else if (unzoomed == null) DragMove(); } };
        PreviewMouseMove += (s, e) => Pull(e); PreviewMouseLeftButtonUp += (s, e) => grab.X = -1;
        PreviewKeyDown += (s, e) =>
        {
            bool c = Keyboard.Modifiers == ModifierKeys.Control;
            if (e.Key == Key.Escape && sheet.Visibility == Visibility.Visible) { var f = onCancel; Dismiss(); if (f != null) f(); e.Handled = true; }
            else if (c && e.Key == Key.W) Quit(); else if (c && e.Key == Key.M) WindowState = WindowState.Minimized;
        };
        SourceInitialized += (s, e) => { var hw = new WindowInteropHelper(this).Handle; SetPropW(hw, "MacamMacApp", (IntPtr)1); Inset(); HwndSource.FromHwnd(hw).AddHook(Proc); };
        DpiChanged += (s, e) => Inset();
        // A window opens where it was closed, as on a Mac. A picker for another app and an app with a place of its own don't.
        bool stay = !App.Testing && !Environment.GetCommandLineArgs().Any(x => x.StartsWith("--pick="));
        if (stay) SourceInitialized += (s, e) => { if (WindowStartupLocation == WindowStartupLocation.Manual) { stay = false; return; } var r = Spot(Reg.Str(Spots, title, ""), new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight)); if (r != null) { Left = r.Value.Left; Top = r.Value.Top; if (!Fixed && double.IsInfinity(MaxWidth)) { Width = Math.Max(MinWidth, r.Value.Width); Height = Math.Max(MinHeight, r.Value.Height); } } Avoid(); };
        if (stay) Closing += (s, e) => { var r = unzoomed ?? (WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds); if (moved != null && r.TopLeft == moved.Value) r.Location = meant; if (stay && !r.IsEmpty) Reg.Set(Spots, title, string.Join(",", new[] { r.Left, r.Top, r.Width, r.Height }.Select(v => ((int)v).ToString()))); };
        // When the genie opens the window (it's cloaked meanwhile) it takes a picture of it: the page must be all there by then, not half faded in.
        if (Alive) root.Opacity = 0; ContentRendered += (s, e) => { var hw = new WindowInteropHelper(this).Handle; int cloaked; root.Opacity = 1; if (DwmGetWindowAttribute(hw, 14, out cloaked, 4) != 0 || cloaked == 0) Appear(root, .94, 220); Dispatcher.BeginInvoke((Action)(() => SetPropW(hw, "MacamMacReady", (IntPtr)1)), DispatcherPriority.ContextIdle); };
        SystemEvents.UserPreferenceChanged += Pref; Closed += (s, e) => SystemEvents.UserPreferenceChanged -= Pref; if (!App.Testing) Heed();
    }

    [DllImport("advapi32.dll")] static extern int RegNotifyChangeKeyValue(Microsoft.Win32.SafeHandles.SafeRegistryHandle key, bool below, int what, IntPtr told, bool later);
    // Windows' own message about light and dark can come late or not at all when other windows are busy, so the setting itself is watched too.
    void Heed()
    {
        new Thread(() =>
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Pers.Substring(5))) while (k != null && RegNotifyChangeKeyValue(k.Handle, false, 4, IntPtr.Zero, false) == 0 && !Dispatcher.HasShutdownStarted) Dispatcher.BeginInvoke((Action)(() => { var l = Want(); if (l != light) Theme(l); }), DispatcherPriority.Send);
        }, 1 << 18) { IsBackground = true }.Start();
    }

    const string Spots = @"HKCU\Software\MacamMac\Windows";
    // Null when nothing useful was kept, or when the place is on a screen that is gone.
    // Windows don't open on top of one another: in the free place nearest to its own, or else a step down and to the right.
    Point? moved; Point meant;   // Where it was put instead, and the place it would have had (that one is kept).
    delegate bool EnumProc(IntPtr h, IntPtr l); struct RC { public int L, T, R, B; }
    [DllImport("user32")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern IntPtr GetWindow(IntPtr h, int c);
    [DllImport("user32")] static extern int GetWindowLongW(IntPtr h, int i);
    [DllImport("user32")] static extern int GetWindowTextLengthW(IntPtr h);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr GetPropW(IntPtr h, string n);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RC v, int n);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    void Avoid()
    {
        var a = SystemParameters.WorkArea; var src = PresentationSource.FromVisual(this); if (src == null || double.IsNaN(Left + Top + Width + Height)) return;
        var me = new Rect(Left + Edge, Top + Edge, Math.Max(1, Width - 2 * Edge), Math.Max(1, Height - 2 * Edge)); if (!a.Contains(new Point(me.X + me.Width / 2, me.Y + me.Height / 2))) return;
        var m = src.CompositionTarget.TransformFromDevice; var self = new WindowInteropHelper(this).Handle; var others = new List<Rect>();
        EnumWindows((h, l) =>
        {
            RC r; int cloaked; if (h == self || !IsWindowVisible(h) || IsIconic(h) || GetWindow(h, 4) != IntPtr.Zero || (GetWindowLongW(h, -20) & 0x80) != 0 || GetWindowTextLengthW(h) == 0) return true;
            if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0 || DwmGetWindowAttribute(h, 9, out r, 16) != 0) return true;
            var b = new Rect(m.Transform(new Point(r.L, r.T)), m.Transform(new Point(r.R, r.B))); if (GetPropW(h, "MacamMacApp") != IntPtr.Zero && b.Width > 2 * Edge && b.Height > 2 * Edge) b.Inflate(-Edge, -Edge);
            if (b.Width < a.Width * .95 || b.Height < a.Height * .95) others.Add(b); return true;   // One that fills the screen (the desktop too) can't be avoided.
        }, IntPtr.Zero);
        var p = Free(me, others, a); if (p == me.TopLeft) return; meant = new Point(Left, Top); Left += p.X - me.X; Top += p.Y - me.Y; moved = new Point(Left, Top);
    }
    static Point Free(Rect me, List<Rect> others, Rect a)
    {
        const double gap = 12, step = 28; Func<double, double, bool> free = (x, y) => { var t = new Rect(x, y, me.Width, me.Height); return !others.Any(o => { var i = Rect.Intersect(o, t); return !i.IsEmpty && i.Width > 1 && i.Height > 1; }); };
        if (free(me.X, me.Y)) return me.TopLeft;
        var xs = others.SelectMany(o => new[] { o.Right + gap, o.Left - gap - me.Width }).Concat(new[] { me.X, a.Left + gap, a.Right - gap - me.Width }).ToList(); var ys = others.SelectMany(o => new[] { o.Bottom + gap, o.Top - gap - me.Height }).Concat(new[] { me.Y, a.Top + gap, a.Bottom - gap - me.Height }).ToList();
        var ok = xs.SelectMany(x => ys.Select(y => new Point(x, y))).Where(p => p.X >= a.Left && p.Y >= a.Top && p.X + me.Width <= a.Right && p.Y + me.Height <= a.Bottom && free(p.X, p.Y)).OrderBy(p => (p - me.TopLeft).LengthSquared).ToList(); if (ok.Count > 0) return ok[0];
        Func<Point, bool> taken = p => others.Any(o => Math.Abs(o.X - p.X) < step - 4 && Math.Abs(o.Y - p.Y) < step - 4); var q = me.TopLeft;
        for (int i = 0; i < 60 && taken(q); i++) { q.Offset(step, step); if (q.X + me.Width > a.Right) q.X = a.Left + gap + i % 5 * step; if (q.Y + me.Height > a.Bottom) q.Y = a.Top + gap + i % 7 * 6; }
        return q;
    }
    static Rect? Spot(string kept, Rect screen)
    {
        var v = kept.Split(','); int a, b, c, d; if (v.Length != 4 || !int.TryParse(v[0], out a) || !int.TryParse(v[1], out b) || !int.TryParse(v[2], out c) || !int.TryParse(v[3], out d) || c < 100 || d < 80) return null;
        c = (int)Math.Min(c, screen.Width + 2 * Edge); d = (int)Math.Min(d, screen.Height + 2 * Edge); var bar = Rect.Intersect(new Rect(a + Edge, b + Edge, c - 2 * Edge, 40), screen); return bar.IsEmpty || bar.Width < 120 || bar.Height < 30 ? (Rect?)null : new Rect(a, b, c, d);
    }
    // Windows' "Animation effects" switch rules ours too.
    static bool Alive { get { return SystemParameters.ClientAreaAnimation && !App.Testing; } }
    static readonly IEasingFunction ease = new CubicEase { EasingMode = EasingMode.EaseOut };
    static DoubleAnimation Run(double from, double to, int ms) { return new DoubleAnimation(from, to, new Duration(TimeSpan.FromMilliseconds(ms))) { EasingFunction = ease, FillBehavior = FillBehavior.Stop }; }
    // Comes up a little smaller and see-through, and ends exactly as it was laid out.
    static void Appear(FrameworkElement x, double from, int ms)
    {
        if (!Alive) return; var sc = new ScaleTransform(1, 1); x.RenderTransformOrigin = new Point(.5, .5); x.RenderTransform = sc; x.BeginAnimation(OpacityProperty, Run(0, 1, ms * 2 / 3)); sc.BeginAnimation(ScaleTransform.ScaleXProperty, Run(from, 1, ms)); sc.BeginAnimation(ScaleTransform.ScaleYProperty, Run(from, 1, ms));
    }
    static void Slide(FrameworkElement x, double from) { if (!Alive) return; var t = new TranslateTransform(); x.RenderTransform = t; t.BeginAnimation(TranslateTransform.XProperty, Run(from, 0, 240)); }

    // ---- What is behind the window shows through the left side ----
    // The window's own color leaves the sidebar out, so only the sidebar's film (SideBg) is over what is really there.
    double glass;   // Its width, 0: nothing shows through.
    void Hole()
    {
        var g = (Grid)Frame.Child; double r = Frame.CornerRadius.TopLeft; var all = new RectangleGeometry(new Rect(0, 0, g.ActualWidth, g.ActualHeight), r, r); var m = left.Margin.Left; double w = left.ActualWidth, h = left.ActualHeight; glass = 0;
        if (one || plain || sideOff || U.Look == 3 || w < 3 || h < 3) { back.Data = all; return; }
        // It ends one point inside the edge line, or it shows as a dark outline.
        double c = left.CornerRadius.TopRight; back.Data = new CombinedGeometry(GeometryCombineMode.Exclude, all, m > 0 ? new RectangleGeometry(new Rect(m + 1, m + 1, w - 2, h - 2), c - 1, c - 1) : new RectangleGeometry(new Rect(0, 0, w - 1, h)));
        glass = w;
    }
    // What reaches the corner of the window is cut round with it.
    void Round() { var g = (Grid)Frame.Child; double r = Frame.CornerRadius.TopLeft; g.Clip = new RectangleGeometry(new Rect(0, 0, g.ActualWidth, g.ActualHeight), r, r); Hole(); Inset(); }
    // Light or dark as chosen in Control Center or in System Settings > Appearance; or, when that is on there, as in the pictures of the real apps.
    public static bool Want() { var t = App.Testing ? Environment.GetEnvironmentVariable("MACAM_LIGHT") : null; if (t != null) return t == "1"; return Reg.Int(@"HKCU\Software\MacamMac", "refLook", 0) != 0 ? !U.RefDark : Reg.Int(Pers, "AppsUseLightTheme", 0) != 0; }
    void Pref(object s, UserPreferenceChangedEventArgs e) { Dispatcher.BeginInvoke((Action)(() => { var l = Want(); if (l != light || e.Category == UserPreferenceCategory.Desktop || Glassy() != (U.Film < 255)) Theme(l); })); }
    // The macOS model; the self-check draws any of them.
    // System Settings > Transparency & Effects > See-through apps.
    static bool Glassy() { return App.Testing ? Environment.GetEnvironmentVariable("MACAM_SOLID") != "1" : Reg.Int(@"HKCU\Software\MacamMac", "appGlass", 1) != 0; }
    static int Model() { int m; return App.Testing && int.TryParse(Environment.GetEnvironmentVariable("MACAM_LOOK"), out m) ? m : Math.Max(0, Math.Min(3, Reg.Int(@"HKCU\Software\MacamMac", "macStyle", 1))); }
    public void Theme(bool l)
    {
        int look = Model(); bool bar = look == 3 && !U.RefDark; if (bar) l = true;   // Leopard was always light.
        light = l; U.Borders = App.Testing ? Environment.GetEnvironmentVariable("MACAM_BORDERS") == "1" : Reg.Int(@"HKCU\Software\MacamMac", "showBorders", 0) != 0; U.Film = Glassy() ? (byte)185 : (byte)255; U.Theme(l, U.Own != 0 ? U.Own : (uint)Reg.Int(@"HKCU\Software\MacamMac", "accentColor", 0x007AFF), look); U.Remark();
        double r = new[] { 16.0, 26, 10, 5 }[look]; bool island = look == 1 && !one; if (!plain) U.Dyn(left, Border.BackgroundProperty, look == 3 ? "SideTop" : "SideBg"); Frame.CornerRadius = rim.CornerRadius = new CornerRadius(r); Round(); topRow.MinHeight = bar && !black ? 58 : 0;   // Leopard: the list starts below the title bar.
        if (!one) ((Grid)Frame.Child).ColumnDefinitions[0].Width = new GridLength(sideOff ? 0 : sideW + (island ? 14 : 0));
        left.CornerRadius = island ? new CornerRadius(19) : one ? new CornerRadius(r) : new CornerRadius(r, 0, 0, r); left.Margin = new Thickness(island ? 7 : 0); left.BorderThickness = island ? new Thickness(1) : new Thickness(0, 0, one ? 0 : 1, 0); Hole();
        // Small gray words need more contrast there: any color can be behind them.
        if (one || plain || look == 3) left.Resources.Remove("Text2"); else left.Resources["Text2"] = U.B(l ? 0x4A4A4Fu : 0xD0D0D5u);
        Redraw(this); Themed();
    }
    // What our own controls paint by hand is painted again.
    static void Redraw(DependencyObject o) { var e = o as UIElement; if (e != null && e.GetType().Assembly == typeof(MacWin).Assembly) e.InvalidateVisual(); for (int i = 0, n = VisualTreeHelper.GetChildrenCount(o); i < n; i++) Redraw(VisualTreeHelper.GetChild(o, i)); }
    // What an app draws itself follows light and dark here.
    protected virtual void Themed() { }
    public bool IsLight { get { return light; } }

    // What System Settings adds.
    public virtual void Go(string id) { }
    public virtual void Refresh() { }
    public virtual string Current { get { return ""; } }
    protected virtual void Asked(string arg) { }
    // Something else changes this app's files: first it writes down what it has (true), then it reads them again (false).
    protected virtual void Sync(bool before) { }
    // An argument that opens something of its own, like the panel of Siri: the window stays as it is.
    public virtual bool Apart(string arg) { return false; }

    static Button Light(uint c, string sign, string name, Action a)
    {
        var g = new Drop { Color = c, Sign = Geometry.Parse(sign), Solid = sign.Contains("Z"), Width = 16, Height = 16 };
        var b = new Button { Style = (Style)U.Res["Bare"], Content = g, Margin = new Thickness(0, 0, 7, 0) }; AutomationProperties.SetName(b, name); b.Click += (s, e) => a();
        // The drop swells under the finger and springs back.
        var sc = new ScaleTransform(1, 1); g.RenderTransformOrigin = new Point(.5, .5); g.RenderTransform = sc; Action<double, int, IEasingFunction> to = (v, ms, ease) => { var an = new DoubleAnimation(v, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease }; sc.BeginAnimation(ScaleTransform.ScaleXProperty, an); sc.BeginAnimation(ScaleTransform.ScaleYProperty, an); };
        b.PreviewMouseLeftButtonDown += (s, e) => { if (U.Look <= 1 && Alive) to(1.22, 110, new CubicEase()); }; Action back = () => { if (sc.ScaleX != 1) to(1, 520, new ElasticEase { Oscillations = 2, Springiness = 5 }); }; b.PreviewMouseLeftButtonUp += (s, e) => back(); b.MouseLeave += (s, e) => back(); return b;
    }
    protected static Button Tool(int glyph, string name, Action a, double size = 13)
    {
        var i = U.Icon(glyph, size, "Text"); i.HorizontalAlignment = HorizontalAlignment.Center;
        var b = new Button { Style = (Style)U.Res["Tool"], Content = i, Width = 32, Height = 28, ToolTip = name }; AutomationProperties.SetName(b, name); b.Click += (s, e) => a(); return b;
    }

    // The signs Windows' icon font doesn't have, drawn in a 16 point square.
    protected const string SideSign = "M3.5,2.5H12.5A2,2,0,0,1,14.5,4.5V11.5A2,2,0,0,1,12.5,13.5H3.5A2,2,0,0,1,1.5,11.5V4.5A2,2,0,0,1,3.5,2.5ZM6.2,2.5V13.5M3.2,5.2H4.6M3.2,7.2H4.6M3.2,9.2H4.6", ShareSign = "M5.5,6H4A1,1,0,0,0,3,7V13.5A1,1,0,0,0,4,14.5H12A1,1,0,0,0,13,13.5V7A1,1,0,0,0,12,6H10.5M8,10V1.5M5.3,4.1L8,1.4L10.7,4.1",
        TraySign = "M1.5,8.5L3.8,3.7A1,1,0,0,1,4.7,3.2H11.3A1,1,0,0,1,12.2,3.7L14.5,8.5V12A1.2,1.2,0,0,1,13.3,13.2H2.7A1.2,1.2,0,0,1,1.5,12ZM1.5,8.5H5.3A2.7,2.4,0,0,0,10.7,8.5H14.5", AirSign = "M4.4,13.2A6.3,6.3,0,1,1,11.6,13.2M5.6,11A3.9,3.9,0,1,1,10.4,11M6.9,9A1.6,1.6,0,1,1,9.1,9M8,8.6L5.6,14.5H10.4Z", FilterSign = "M1.5,4H14.5M4,8H12M6.2,12H9.8", TableSign = "M2,3H14V13H2ZM2,6.4H14M2,9.7H14M8,3V13";
    protected static Button Tool(string sign, string name, Action a)
    {
        var p = U.Dyn(new System.Windows.Shapes.Path { Data = Geometry.Parse(sign), StrokeThickness = 1.25, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 16, Height = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, Shape.StrokeProperty, "Text");
        var b = new Button { Style = (Style)U.Res["Tool"], Content = p, Width = 32, Height = 28, ToolTip = name }; AutomationProperties.SetName(b, name); b.Click += (s, e) => a(); return b;
    }
    // Buttons that belong together in one glass capsule, as in the toolbars of macOS Tahoe.
    protected static Border Caps(params UIElement[] parts)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (var x in parts) p.Children.Add(x);
        return new Glass { Height = 32, CornerRadius = new CornerRadius(16), Padding = new Thickness(2, 0, 2, 0), Child = p, VerticalAlignment = VerticalAlignment.Center };
    }
    // A toolbar button with its name under it.
    protected static StackPanel Named(FrameworkElement e, string name) { var t = U.T(name, 10.5, false, "Text2"); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 3, 0, 0); e.HorizontalAlignment = HorizontalAlignment.Center; var p = new StackPanel { Margin = new Thickness(5, 0, 5, 0), VerticalAlignment = VerticalAlignment.Top }; p.Children.Add(e); p.Children.Add(t); return p; }
    // The magnifier of a toolbar: a click opens the field, leaving it empty closes it.
    protected static Border CapsSearch(TextBox find, double wide = 180)
    {
        var fb = SearchBox(find); fb.Background = Brushes.Transparent; fb.BorderThickness = new Thickness(0); fb.Width = wide; fb.Visibility = Visibility.Collapsed; Border c = null; Button mag = null; Action open = () => { mag.Visibility = Visibility.Collapsed; fb.Visibility = Visibility.Visible; c.Padding = new Thickness(0); find.Dispatcher.BeginInvoke((Action)(() => find.Focus()), DispatcherPriority.Input); };
        mag = Tool(0xE721, "Search (Ctrl+F)", open, 14); c = Caps(mag, fb); find.LostKeyboardFocus += (s, e) => { if (find.Text == "") { fb.Visibility = Visibility.Collapsed; mag.Visibility = Visibility.Visible; c.Padding = new Thickness(2, 0, 2, 0); } }; find.TextChanged += (s, e) => { if (find.Text != "" && fb.Visibility != Visibility.Visible) open(); }; c.Tag = open; return c;
    }
    // Hides the sidebar and shows it again. The three buttons move over the page, and `lead`, the first thing on the page's toolbar, makes room.
    protected bool SideOff { get { return sideOff; } }
    protected void ToggleSide(FrameworkElement lead)
    {
        sideOff = !sideOff; var g = (Grid)Frame.Child; var m = lead.Margin;
        if (sideOff) { topRow.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); shift = topRow.DesiredSize.Width; LeftSide.Children.Remove(topRow); topRow.HorizontalAlignment = HorizontalAlignment.Left; topRow.VerticalAlignment = VerticalAlignment.Top; Grid.SetColumnSpan(topRow, 2); g.Children.Add(topRow); }
        else { g.Children.Remove(topRow); topRow.HorizontalAlignment = HorizontalAlignment.Stretch; LeftSide.Children.Insert(0, topRow); }
        lead.Margin = new Thickness(m.Left + (sideOff ? shift : -shift), m.Top, m.Right, m.Bottom); left.Visibility = sideOff ? Visibility.Collapsed : Visibility.Visible; Theme(light);
        Slide(RightSide, sideOff ? sideW : -sideW); if (!sideOff) Slide(left, -sideW);
    }

    // The sidebar rows of macOS Tahoe: small gray headings, and names behind an accent-colored sign.
    protected static ListBoxItem SideHead(string h) { return new ListBoxItem { Content = U.T(U.Look == 3 ? h.ToUpper() : h, 11, true, U.Look == 3 ? "SideCap" : "Text2"), IsEnabled = false, Height = 28, Margin = new Thickness(0, 5, 0, 0), VerticalContentAlignment = VerticalAlignment.Bottom }; }
    protected static ListBoxItem SideRow(int glyph, string name, object tag = null, FrameworkElement end = null)
    {
        var d = new DockPanel(); if (glyph != 0) { var ic = U.Icon(glyph, 15, U.Tint(glyph)); ic.Width = 20; ic.Margin = new Thickness(0, 0, 8, 0); d.Children.Add(ic); } if (end != null) { DockPanel.SetDock(end, System.Windows.Controls.Dock.Right); d.Children.Add(end); } var t = U.T(name); t.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(t);
        var it = new ListBoxItem { Content = d, Tag = tag ?? name, Height = 28, HorizontalContentAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(it, name); return it;
    }

    // A pane that lets nothing through.
    bool plain, black;
    protected void Plain(Brush own = null) { plain = true; if (own != null) { left.Background = own; black = true; topRow.MinHeight = 0; } else U.Dyn(left, Border.BackgroundProperty, "WinTop"); Hole(); }

    double maxW, maxH, minW, minH;   // Kept while the window fills the screen.
    // The one size of a fixed-size app; while it fills the screen, the size to come back to.
    protected void Fix(double w, double h)
    {
        if (unzoomed != null) { maxW = minW = w; maxH = minH = h; unzoomed = new Rect(unzoomed.Value.Left, unzoomed.Value.Top, w, h); }
        else { MaxWidth = MinWidth = Width = w; MaxHeight = MinHeight = Height = h; }
    }
    // Tells the minimize animation how wide the see-through margin is, in pixels, so it leaves it out.
    // For the genie: the see-through margin and the round corners.
    void Inset() { var src = PresentationSource.FromVisual(this); if (src == null) return; var hw = new WindowInteropHelper(this).Handle; double k = src.CompositionTarget.TransformToDevice.M11; SetPropW(hw, "MacamMacInset", (IntPtr)(int)Math.Round(Edge * k)); SetPropW(hw, "MacamMacRound", (IntPtr)(int)Math.Round(Frame.CornerRadius.TopLeft * k));
        // For the genie: where the see-through side is, and the film over it.
        var f = left.Background as SolidColorBrush; long v = 0; if (glass > 0 && f != null && f.Color.A < 255) v = (long)Math.Round(left.Margin.Left * k) | (long)f.Color.A << 8 | (long)Math.Round(glass * k) << 16 | (long)f.Color.R << 32 | (long)f.Color.G << 40 | (long)f.Color.B << 48;
        SetPropW(hw, "MacamMacGlass", new IntPtr(v)); }
    // Close: the window first goes down into the Dock like a minimize (the genie), then the app quits.
    void Quit()
    {
        if (App.Testing || Owner != null || !SystemParameters.ClientAreaAnimation || WindowState == WindowState.Minimized) { Close(); return; }
        WindowState = WindowState.Minimized; var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(950) };
        t.Tick += (s, e) => { t.Stop(); Close(); }; t.Start();
    }
    bool moving; Point grab = new Point(-1, 0);
    void Zoom() { Zoom(SystemParameters.ClientAreaAnimation && !App.Testing); }
    void Zoom(bool show)   // The green button: fill the screen, also for a fixed-size app.
    {
        if (moving) return; var from = new Rect(Left, Top, ActualWidth, ActualHeight); var w = SystemParameters.WorkArea; Rect to;
        if (unzoomed != null)
        {
            to = unzoomed.Value; Action back = () => { unzoomed = null; MaxWidth = maxW; MaxHeight = maxH; MinWidth = minW; MinHeight = minH; Place(to); };
            if (show) Grow(Rect.Offset(to, -from.Left, -from.Top), true, back); else back(); return;
        }
        maxW = MaxWidth; maxH = MaxHeight; minW = MinWidth; minH = MinHeight;   // A fixed app has all four the same size.
        MaxWidth = MaxHeight = double.PositiveInfinity; MinWidth = 0; MinHeight = 0; unzoomed = from; to = new Rect(w.Left - Edge, w.Top - Edge, w.Width + 2 * Edge, w.Height + 2 * Edge);
        if (show) Grow(Rect.Offset(from, -to.Left, -to.Top), false, null, to); Place(to);
    }
    // All four at once, so the window doesn't jump.
    void Place(Rect r)
    {
        var m = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice; int x = (int)Math.Round(r.Left * m.M11), y = (int)Math.Round(r.Top * m.M22);
        SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, x, y, (int)Math.Round(r.Width * m.M11), (int)Math.Round(r.Height * m.M22), 0x14);
    }
    // The page grows out of (or shrinks to) the small place inside the big window. Windows itself doesn't animate see-through windows like ours.
    void Grow(Rect small, bool back, Action done, Rect? size = null)
    {
        moving = true; double W = size == null ? ActualWidth : size.Value.Width, H = size == null ? ActualHeight : size.Value.Height; root.RenderTransformOrigin = new Point(0, 0);
        double x = small.Width / W, y = small.Height / H; var sc = new ScaleTransform(x, y); var mv = new TranslateTransform(small.Left, small.Top); var g = new TransformGroup(); g.Children.Add(sc); g.Children.Add(mv); root.RenderTransform = g;
        var d = new Duration(TimeSpan.FromMilliseconds(320)); Func<double, double, DoubleAnimation> a = (p, q) => new DoubleAnimation(back ? q : p, back ? p : q, d) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
        sc.BeginAnimation(ScaleTransform.ScaleYProperty, a(y, 1)); mv.BeginAnimation(TranslateTransform.XProperty, a(small.Left, 0)); mv.BeginAnimation(TranslateTransform.YProperty, a(small.Top, 0));
        var last = a(x, 1); last.Completed += (s, e) => { root.RenderTransform = Transform.Identity; moving = false; if (done != null) done(); }; sc.BeginAnimation(ScaleTransform.ScaleXProperty, last);
    }
    // Pulling a full-screen window by its top makes it small again, under the pointer.
    void Pull(MouseEventArgs e)
    {
        if (grab.X < 0 || unzoomed == null || moving || e.LeftButton != MouseButtonState.Pressed) return; var p = e.GetPosition(this); if (Math.Abs(p.X - grab.X) + Math.Abs(p.Y - grab.Y) < 8) return;
        grab.X = -1; var u = unzoomed.Value; unzoomed = new Rect(Left + p.X - u.Width * p.X / ActualWidth, Top + p.Y - grab.Y, u.Width, u.Height); Zoom(false); DragMove();
    }
    // For the self-check: the window fills the screen and comes back to the same place.
    static bool Places()
    {
        var wa = new Rect(0, 0, 1280, 760); var sm = new Rect(520, 200, 240, 360); var bigR = new Rect(200, 60, 860, 640); var all1 = new List<Rect>(); for (int i = 0; i < 12; i++) { var q = Free(bigR, all1, wa); if (all1.Any(o => Math.Abs(o.X - q.X) < 6 && Math.Abs(o.Y - q.Y) < 6) || q.X < 0 || q.Y < 0 || q.X + 860 > 1280 || q.Y + 640 > 760) { Console.WriteLine("windows on one another " + i); return false; } all1.Add(new Rect(q, bigR.Size)); }
        var s2 = Free(sm, new List<Rect> { sm }, wa); if (Free(sm, new List<Rect>(), wa) != sm.TopLeft || new Rect(s2, sm.Size).IntersectsWith(sm)) { Console.WriteLine("free place"); return false; }
        return true;
    }
    public virtual bool Zooms()
    {
        var scr = new Rect(0, 0, 1536, 960); if (Spot("100,50,900,600", scr) != new Rect(100, 50, 900, 600) || Spot("3000,50,900,600", scr) != null || Spot("100,-300,900,600", scr) != null || Spot("", scr) != null || Spot("a,b,c,d", scr) != null) { Console.WriteLine("kept place"); return false; }
        if (!Places()) return false;
        var o = new Rect(Left, Top, ActualWidth, ActualHeight); var w = SystemParameters.WorkArea; Zoom(false); UpdateLayout(); bool big = Math.Abs(ActualWidth - 2 * Edge - w.Width) < 2 && Math.Abs(ActualHeight - 2 * Edge - w.Height) < 2 && Math.Abs(Left + Edge - w.Left) < 2;
        if (!big) Console.WriteLine("zoom " + Left + "," + Top + " " + ActualWidth + "x" + ActualHeight + " of " + w); if (big) App.Shot(App.Out + "/zoomed.png"); Zoom(false); UpdateLayout(); if (big) Console.WriteLine("back " + Left + "," + Top + " " + ActualWidth + "x" + ActualHeight + " of " + o); return big && Math.Abs(ActualWidth - o.Width) < 2 && Math.Abs(ActualHeight - o.Height) < 2 && Math.Abs(Left - o.Left) < 2;
    }

    IntPtr Proc(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
    {
        if (m == 0x112 && (w.ToInt64() & 0xFFF0) == 0xF060) { done = true; Quit(); return IntPtr.Zero; }   // Alt+F4 and "Close window" go down into the Dock as well.
        if (m == 0x1E) TimeZoneInfo.ClearCachedData(); // The time or time zone of Windows changed; .NET keeps the old zone otherwise.
        if (m == 0x4A) // Another start hands over its argument.
        {
            var c = (App.Copy)Marshal.PtrToStructure(l, typeof(App.Copy)); if (c.id == (IntPtr)0x4D42 || c.id == (IntPtr)0x4D43) { done = true; U.Try(() => Sync(c.id == (IntPtr)0x4D42)); return (IntPtr)1; } if (c.id != (IntPtr)0x4D41 || c.size < 0 || c.size > 2000) return IntPtr.Zero;
            var p = c.size == 0 ? "" : Marshal.PtrToStringUni(c.data, c.size / 2); done = true;
            Dispatcher.BeginInvoke((Action)(() => { if (!Apart(p)) { if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); } Asked(p); })); return (IntPtr)1;
        }
        if (m == 0x24 && unzoomed != null) { Marshal.WriteInt32(l, 32, 20000); Marshal.WriteInt32(l, 36, 20000); }   // Windows keeps a window no wider than the screen; our see-through margin goes past it.
        if (m == 0x84 && !Fixed && unzoomed == null) // The edges of the window can be dragged.
        {
            int v = (int)(l.ToInt64() & 0xFFFFFFFF); var p = PointFromScreen(new Point((short)v, (short)(v >> 16))); double r = ActualWidth - Edge, b = ActualHeight - Edge; const double k = 5;
            if (p.X < Edge || p.Y < Edge || p.X > r || p.Y > b) return IntPtr.Zero;
            bool R = p.X > r - k, B = p.Y > b - k, T = p.Y < Edge + k, L = p.X < Edge + k; int c = R && B ? 17 : L && B ? 16 : R ? 11 : L ? 10 : B ? 15 : T ? 12 : 0;
            if (c != 0) { done = true; return (IntPtr)c; }
        }
        return IntPtr.Zero;
    }

    // A small panel over the window, like a macOS alert.
    public void Ask(string head, string text, string ok, Action yes, FrameworkElement extra = null, string cancel = "Cancel", Action no = null, double wide = 290)
    {
        var p = new StackPanel { Margin = new Thickness(18) }; var t = U.T(head, 13, true, "Text", true); t.TextAlignment = TextAlignment.Center; p.Children.Add(t);
        var d = U.T(text, 12, false, "Text2", true); d.TextAlignment = TextAlignment.Center; d.Margin = new Thickness(0, 7, 0, 14); p.Children.Add(d);
        if (extra != null) { extra.Margin = new Thickness(0, 0, 0, 14); p.Children.Add(extra); }
        var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 }; onCancel = no;
        if (cancel != null) { var x = U.Btn(cancel, () => { Dismiss(); if (no != null) no(); }); x.Margin = new Thickness(4, 0, 4, 0); g.Children.Add(x); }
        var b = U.Btn(ok, () => { Dismiss(); if (yes != null) yes(); }, true); b.IsDefault = true; b.Margin = new Thickness(4, 0, 4, 0); g.Children.Add(b); p.Children.Add(g);
        var card = U.Dyn(new Border { Width = wide, CornerRadius = new CornerRadius(18), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = p, BorderThickness = new Thickness(1) }, Border.BackgroundProperty, "Menu");
        U.Dyn(card, Border.BorderBrushProperty, "Edge"); sheet.Children.Clear(); sheet.Children.Add(new Border { Background = U.B(0, 90), CornerRadius = Frame.CornerRadius }); sheet.Children.Add(card); sheet.Visibility = Visibility.Visible; Appear(card, .9, 180); if (Alive) sheet.Children[0].BeginAnimation(OpacityProperty, Run(0, 1, 140));
        KeyboardNavigation.SetTabNavigation(sheet, KeyboardNavigationMode.Cycle); Dispatcher.BeginInvoke((Action)(() =>
        {
            // Blue already says which button Enter presses. A focus ring drawn while the panel still grows would stay in the wrong place.
            var ring = b.FocusVisualStyle; b.FocusVisualStyle = null; (extra ?? b).Focus(); b.FocusVisualStyle = ring;
        }), DispatcherPriority.Input);
    }
    public void Dismiss() { onCancel = null; sheet.Visibility = Visibility.Collapsed; sheet.Children.Clear(); }
    public void Tell(string head, string text) { Ask(head, text, "OK", null, null, null); }

    // The rounded search field.
    // bar: the white one of a toolbar; the one of a sidebar is gray.
    protected static Border SearchBox(TextBox find, bool bar = false)
    {
        var fb = bar ? new Glass { Height = 32, CornerRadius = new CornerRadius(16) } : U.Dyn(new Border { Height = 28, CornerRadius = new CornerRadius(14) }, Border.BackgroundProperty, "Ctl"); var fg = new Grid(); fb.Child = fg;
        var mag = U.Icon(0xE721, 12); mag.HorizontalAlignment = HorizontalAlignment.Left; mag.Margin = new Thickness(9, 0, 0, 0); fg.Children.Add(mag);
        var hint = U.T("Search", 13, false, "Text2"); hint.Margin = new Thickness(29, 0, 0, 1); hint.IsHitTestVisible = false; fg.Children.Add(hint);
        find.Template = (ControlTemplate)U.Res["PlainT"]; find.FontSize = 13; find.Background = Brushes.Transparent; find.BorderThickness = new Thickness(0); find.Margin = new Thickness(27, 0, 8, 1);
        U.Dyn(find, Control.ForegroundProperty, "Text"); U.Dyn(find, TextBox.CaretBrushProperty, "Text"); AutomationProperties.SetName(find, "Search"); fg.Children.Add(find);
        find.TextChanged += (s, e) => hint.Visibility = find.Text == "" ? Visibility.Visible : Visibility.Hidden; return fb;
    }
}
