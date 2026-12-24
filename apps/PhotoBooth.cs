// Photo Booth: the camera with effects; photos go to Pictures\Photo Booth.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;

[assembly: System.Reflection.AssemblyTitle("Photo Booth")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { U.RefDark = true; U.WinTone = 0x1E1E1E; return App.Run(a, "Photo Booth", x => { var w = new BoothWin(); App.Win = w; return w; }, dir => ((BoothWin)App.Win).Check(dir)); }
}

// What each effect does to a frame, off the UI thread. Color effects work on the values; bends use a table of where each point comes from.
static class Fx
{
    public static readonly string[] Names = { "Sepia", "Black and White", "Plastic Camera", "Comic Book", "Normal", "Color Pencil", "Glow", "Thermal Camera", "X-Ray", "Bulge", "Dent", "Twirl", "Squeeze", "Normal", "Mirror", "Light Tunnel", "Fish Eye", "Stretch" };
    static readonly Dictionary<string, int[]> maps = new Dictionary<string, int[]>();
    static byte B(double v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v); }
    static int[] Map(int fx, int w, int h)
    {
        var key = fx + " " + w + " " + h; lock (maps) { int[] o; if (maps.TryGetValue(key, out o)) return o; } var m = new int[w * h]; double cx = w / 2.0, cy = h / 2.0, R = Math.Min(w, h) * .42;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            double dx = x - cx, dy = y - cy, d = Math.Sqrt(dx * dx + dy * dy), k = d / R, sx = x, sy = y; if (fx == 9 && k < 1) { double f = .45 + .55 * k * k; sx = cx + dx * f; sy = cy + dy * f; } else if (fx == 10 && k < 1 && d > 0) { double f = Math.Pow(k, -.45); sx = cx + dx * f; sy = cy + dy * f; } else if (fx == 11 && k < 1.15) { double a = 2.6 * Math.Pow(1 - k / 1.15, 1.5), c = Math.Cos(a), s = Math.Sin(a); sx = cx + dx * c - dy * s; sy = cy + dx * s + dy * c; } else if (fx == 12) { double f = 1 + .9 * Math.Exp(-k * k * 1.4); sx = cx + dx * f; sy = cy + dy * f; } else if (fx == 14) sx = x < cx ? x : w - 1 - x; else if (fx == 15 && k > .75) { sx = cx + dx / d * R * .75; sy = cy + dy / d * R * .75; } else if (fx == 16) { double q = d / Math.Sqrt(cx * cx + cy * cy), f = .5 + .5 * q * q; sx = cx + dx * f; sy = cy + dy * f; } else if (fx == 17) { double f = Math.Abs(dx) / cx; sx = cx + dx * (.35 + .65 * f); }
            m[y * w + x] = (Math.Max(0, Math.Min(h - 1, (int)sy)) * w + Math.Max(0, Math.Min(w - 1, (int)sx))) * 4;
        }
        lock (maps) { if (maps.Count > 24) maps.Clear(); maps[key] = m; } return m;
    }
    public static byte[] Do(byte[] p, int w, int h, int fx)
    {
        if (fx == 4 || fx == 13) return p; var o = new byte[p.Length]; if (fx >= 9) { var m = Map(fx, w, h); for (int i = 0, j = 0; i < m.Length; i++, j += 4) { int k = m[i]; o[j] = p[k]; o[j + 1] = p[k + 1]; o[j + 2] = p[k + 2]; o[j + 3] = 255; } return o; }
        System.Threading.Tasks.Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4; double b = p[i], g = p[i + 1], r = p[i + 2], l = .299 * r + .587 * g + .114 * b; double edge = 0; if (fx == 3 || fx == 5) { int ii = (y * w + Math.Min(w - 1, x + 2)) * 4, jj = (Math.Min(h - 1, y + 2) * w + x) * 4; double a = .299 * p[ii + 2] + .587 * p[ii + 1] + .114 * p[ii], c = .299 * p[jj + 2] + .587 * p[jj + 1] + .114 * p[jj]; edge = Math.Abs(a - l) + Math.Abs(c - l); }
                if (fx == 0) { r = l * 1.08 + 22; g = l * .95 + 8; b = l * .72; } else if (fx == 1) r = g = b = (l - 128) * 1.12 + 128; else if (fx == 2) { double dx = (x - w / 2.0) / w * 2, dy = (y - h / 2.0) / h * 2, v = 1.12 - .5 * (dx * dx + dy * dy) * .7; r = (l + (r - l) * 1.5 + 12) * v; g = (l + (g - l) * 1.4) * v; b = (l + (b - l) * 1.1 + 10) * v; } else if (fx == 3) { Func<double, double> q = v => Math.Floor(v / 52) * 52 + 34; r = q(r * 1.1); g = q(g * 1.1); b = q(b * 1.1); if (edge > 38) r = g = b = 12; } else if (fx == 5) { double t = Math.Max(0, 1 - edge / 34); r = (230 + (r - l) * .8) * t + r * .45 * (1 - t); g = (230 + (g - l) * .8) * t + g * .45 * (1 - t); b = (228 + (b - l) * .8) * t + b * .45 * (1 - t); } else if (fx == 6) { double t = l / 255; r = r + (255 - r) * t * .75; g = g + (255 - g) * t * .7; b = b + (255 - b) * t * .7; } else if (fx == 7) { double t = l / 255; r = t < .5 ? 0 : (t - .5) * 4 * 255; g = t < .25 ? t * 4 * 255 : t < .75 ? 255 : (1 - t) * 4 * 255; b = t < .25 ? 255 : t < .5 ? (.5 - t) * 4 * 255 : 0; if (t < .1) { g = 0; r = 60; b = 140 + t * 1100; } } else if (fx == 8) { double t = 255 - l; r = t * .82; g = t * .92; b = t + 18; }
                o[i] = B(b); o[i + 1] = B(g); o[i + 2] = B(r); o[i + 3] = 255;
            }
        }); return o;
    }
    // Every k-th point, for the small pictures of the effects page.
    public static byte[] Small(byte[] p, int w, int h, int k, out int sw, out int sh) { sw = w / k; sh = h / k; var o = new byte[sw * sh * 4]; for (int y = 0; y < sh; y++) for (int x = 0; x < sw; x++) Buffer.BlockCopy(p, (y * k * w + x * k) * 4, o, (y * sw + x) * 4, 4); return o; }
    // Four pictures as one, two by two.
    public static byte[] Four(List<byte[]> l, int w, int h) { int hw = w / 2, hh = h / 2, sw, sh; var o = new byte[w * h * 4]; for (int k = 0; k < 4; k++) { var s = Small(l[k], w, h, 2, out sw, out sh); for (int y = 0; y < sh; y++) Buffer.BlockCopy(s, y * sw * 4, o, ((y + k / 2 * hh) * w + k % 2 * hw) * 4, sw * 4); } return o; }
}

class BoothWin : MacWin
{
    readonly Grid stage = new Grid { Background = Brushes.Black, ClipToBounds = true }; readonly Image live = new Image { Stretch = Stretch.UniformToFill, RenderTransformOrigin = new Point(.5, .5) }, still = new Image { Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed }; MediaElement film; readonly System.Windows.Controls.Primitives.UniformGrid nine = new System.Windows.Controls.Primitives.UniformGrid { Rows = 3, Columns = 3, Background = Brushes.Black, Visibility = Visibility.Collapsed }; readonly Border flash = new Border { Background = Brushes.White, Opacity = 0, IsHitTestVisible = false }; readonly StackPanel strip = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }, counting = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed }, modes = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; readonly TextBlock note = new TextBlock { Text = "Starting the camera…", FontSize = 14, Foreground = U.B(0xB8B8BD), TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center, MaxWidth = 460 }; readonly Border middle = new Border(), right = new Border { VerticalAlignment = VerticalAlignment.Center };
    readonly Image[] small = new Image[9]; readonly WriteableBitmap[] smallMap = new WriteableBitmap[9]; MediaCapture cap; MediaFrameReader reader; WriteableBitmap wb; byte[] last; int lw, lh, mode = 1, page; volatile int effect = 4; volatile bool effects, busy, showing; bool mirror = true, flashOn = true, countOn = true, canFilm, waiting; string dir, shown, recording; DateTime began; System.Windows.Threading.DispatcherTimer clock;

    public BoothWin() : base("Photo Booth", "photobooth.png", 860, 690, 0)
    {
        App.Win = this; Plain(); MinWidth = 620; MinHeight = 520; dir = App.Testing ? Path.Combine(Store.Dir, "booth") : Path.Combine(Files.Folder(Environment.SpecialFolder.MyPictures), "Photo Booth"); Directory.CreateDirectory(dir); var tt = U.T("Photo Booth", 13, true); tt.HorizontalAlignment = HorizontalAlignment.Center; tt.Margin = new Thickness(-70, 14, 0, 6); TopBar.Children.Add(tt); Flip();
        stage.Children.Add(live); stage.Children.Add(nine); stage.Children.Add(still); stage.Children.Add(note); stage.Children.Add(flash); for (int i = 0; i < 9; i++) { int k = i; small[i] = new Image { Stretch = Stretch.UniformToFill, RenderTransformOrigin = new Point(.5, .5) }; var g = new Grid { Background = U.B(0x111111), ClipToBounds = true, Margin = new Thickness(1) }; g.Children.Add(small[i]); var t = new TextBlock { FontSize = 12.5, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 7), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 4, ShadowDepth = 0, Opacity = .9 } }; g.Children.Add(t); g.Tag = t; var b = K.Bare(g, "Effect " + (i + 1), () => { effect = page * 9 + k; Grid_(false); }); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.VerticalContentAlignment = VerticalAlignment.Stretch; nine.Children.Add(b); }
        var bar = new Grid { Height = 66, Margin = new Thickness(16, 0, 16, 0) }; modes.HorizontalAlignment = HorizontalAlignment.Left; right.HorizontalAlignment = HorizontalAlignment.Right; middle.HorizontalAlignment = HorizontalAlignment.Center; middle.VerticalAlignment = VerticalAlignment.Center; bar.Children.Add(modes); bar.Children.Add(middle); bar.Children.Add(counting); bar.Children.Add(right);
        var sv = new ScrollViewer { Style = (Style)U.Res["Over"], HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = strip, Height = 74 }; sv.PreviewMouseWheel += (s, e) => { sv.ScrollToHorizontalOffset(sv.HorizontalOffset - e.Delta); e.Handled = true; }; var sb = new Border { Background = U.B(0x141414), CornerRadius = new CornerRadius(0, 0, 14, 14), Padding = new Thickness(8, 6, 8, 6), Child = sv }; DockPanel.SetDock(sb, System.Windows.Controls.Dock.Bottom); LeftSide.Children.Add(sb); DockPanel.SetDock(bar, System.Windows.Controls.Dock.Bottom); LeftSide.Children.Add(bar); LeftSide.Children.Add(stage);
        PreviewKeyDown += (s, e) => { if (e.Key == Key.Space || e.Key == Key.Enter) { if (shown == null) Shoot(); else Back(); } else if (e.Key == Key.Escape) { if (effects) Grid_(false); else Back(); } else if (e.Key == Key.Delete && shown != null) Delete(shown); else return; e.Handled = true; }; Bar(); Strip(); if (!App.Testing) Camera(); Closing += (s, e) => Off();
    }
    static FrameworkElement Glyph(string path, double w, double h, bool on) { return new Border { Width = 40, Height = 30, CornerRadius = new CornerRadius(7), Background = on ? U.B(0x4A4A4D) : Brushes.Transparent, Child = new System.Windows.Shapes.Path { Data = Geometry.Parse(path), Width = w, Height = h, Stretch = Stretch.Uniform, Stroke = U.B(on ? 0xFFFFFFu : 0xB8B8BDu), StrokeThickness = 1.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }; }
    Button Word(string s, Action a) { return K.Bare(new Border { Background = U.B(0x3A3A3D), CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 5, 14, 6), Child = new TextBlock { Text = s, FontSize = 13, Foreground = Brushes.White } }, s, a); }
    void Bar()
    {
        modes.Children.Clear(); right.Child = null; middle.Child = null; if (effects) { middle.Child = K.Tabs(new[] { "Color", "Bends" }, page, i => { page = i; Grid_(true); }); right.Child = Word("Done", () => Grid_(false)); return; }
        if (shown != null) { Button sh = null; sh = Word("Share", () => K.Drop(sh, K.Menu(K.Item("Copy", () => { try { var l = new System.Collections.Specialized.StringCollection(); l.Add(shown); var o = new DataObject(); o.SetFileDropList(l); if (Files.Is(shown, Files.Images)) o.SetImage(Files.Load(shown)); Clipboard.SetDataObject(o, true); } catch (Exception e) { Tell("This can't be copied", e.Message); } }), K.Item("Export…", Export), K.Item("Open in Preview", () => U.Open(Path.Combine(App.Dir, Files.Is(shown, Files.Video) ? "QuickTime Player.exe" : "Preview.exe"), "\"" + shown + "\"")), K.Item("Show in Finder", () => U.Open("explorer.exe", "/select,\"" + shown + "\"")), new Separator(), K.Item("Delete", () => Delete(shown))))); modes.Children.Add(sh); middle.Child = Round(false); right.Child = null; return; }
        var n = new[] { "Take four quick pictures", "Take a still picture", "Record a movie clip" }; var p = new[] { "M1,1H9V7H1ZM11,1H19V7H11ZM1,9H9V15H1ZM11,9H19V15H11Z", "M1,1H19V15H1Z", "M1,1H19V15H1ZM5,1V15M15,1V15M1,4.5H5M1,8H5M1,11.5H5M15,4.5H19M15,8H19M15,11.5H19" }; for (int i = 0; i < 3; i++) { int k = i; var b = K.Bare(Glyph(p[i], 21, 17, mode == i), n[i], () => { if (recording != null || waiting) return; if (k == 2 && !canFilm && !App.Testing) { Tell("Movies aren't possible now", "The camera is in use by another app, or doesn't record. Close the other app and open Photo Booth again."); return; } mode = k; Bar(); }); System.Windows.Automation.AutomationProperties.SetItemStatus(b, mode == i ? "selected" : ""); modes.Children.Add(b); }
        middle.Child = Round(true); var r = new StackPanel { Orientation = Orientation.Horizontal }; Button op = null; op = K.Bare(new Border { Background = Brushes.Transparent, Padding = new Thickness(8), Child = new TextBlock { Text = "\uE712", FontFamily = U.Icons, FontSize = 14, Foreground = U.B(0xB8B8BD) } }, "Options", () => K.Drop(op, K.Menu(K.Item("Countdown", () => countOn = !countOn, null, countOn), K.Item("Screen Flash", () => flashOn = !flashOn, null, flashOn), K.Item("Auto Flip New Photos", () => { mirror = !mirror; Flip(); }, null, mirror), new Separator(), K.Item("Show Photos in Finder", () => U.Open(dir))))); r.Children.Add(op); r.Children.Add(Word("Effects", () => Grid_(true))); right.Child = r;
    }
    Button Round(bool shoot)
    {
        bool rec = recording != null; var inner = rec ? new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(4), Background = Brushes.White } : (UIElement)new TextBlock { Text = mode == 2 && shoot ? "\uE714" : "\uE722", FontFamily = U.Icons, FontSize = 21, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; if (rec) { ((Border)inner).HorizontalAlignment = HorizontalAlignment.Center; ((Border)inner).VerticalAlignment = VerticalAlignment.Center; }
        return K.Bare(new Border { Width = 54, Height = 54, CornerRadius = new CornerRadius(27), BorderThickness = new Thickness(2), BorderBrush = U.B(0xFFFFFF, 60), Background = shoot ? U.B(0xE5322B) : U.B(0x4A4A4D), Child = inner }, !shoot ? "Back to the camera" : rec ? "Stop recording" : mode == 2 ? "Record a movie (Space)" : "Take a picture (Space)", () => { if (shoot) Shoot(); else Back(); });
    }
    void Flip() { live.RenderTransform = new ScaleTransform(mirror ? -1 : 1, 1); foreach (var i in small) if (i != null) i.RenderTransform = live.RenderTransform; }
    void Grid_(bool on) { effects = on; if (on) Back(); nine.Visibility = on ? Visibility.Visible : Visibility.Collapsed; live.Visibility = on ? Visibility.Collapsed : Visibility.Visible; for (int i = 0; i < 9; i++) { var b = (Button)nine.Children[i]; var g = (Grid)b.Content; ((TextBlock)g.Tag).Text = Fx.Names[page * 9 + i]; System.Windows.Automation.AutomationProperties.SetName(b, Fx.Names[page * 9 + i]); if (on) small[i].RenderTransform = live.RenderTransform; } Bar(); }

    void Camera()
    {
        U.Async(() =>
        {
            // On its own the app may record; when another app has the camera, watching along is still possible.
            MediaCapture c = null; Exception why = null; bool film = false; foreach (var m in new[] { 2, 1, 0 }) { c = new MediaCapture(); try { Files.Wait(c.InitializeAsync(new MediaCaptureInitializationSettings { StreamingCaptureMode = m == 2 ? StreamingCaptureMode.AudioAndVideo : StreamingCaptureMode.Video, MemoryPreference = MediaCaptureMemoryPreference.Cpu, SharingMode = m > 0 ? MediaCaptureSharingMode.ExclusiveControl : MediaCaptureSharingMode.SharedReadOnly })); film = m > 0; why = null; break; } catch (Exception e) { why = e; c.Dispose(); } } if (why != null) throw why;
            var src = c.FrameSources.Values.FirstOrDefault(s => s.Info.SourceKind == MediaFrameSourceKind.Color && s.Info.MediaStreamType == Windows.Media.Capture.MediaStreamType.VideoPreview) ?? c.FrameSources.Values.FirstOrDefault(s => s.Info.SourceKind == MediaFrameSourceKind.Color); if (src == null) { c.Dispose(); throw new InvalidOperationException("No color camera was found."); }
            var r = Files.Wait(c.CreateFrameReaderAsync(src, Windows.Media.MediaProperties.MediaEncodingSubtypes.Bgra8)); r.FrameArrived += OnFrame; var st = Files.Wait(r.StartAsync()); if (st != MediaFrameReaderStartStatus.Success) { r.Dispose(); c.Dispose(); throw new InvalidOperationException("The camera did not start (" + st + ")."); } cap = c; reader = r; canFilm = film; return 0;
        }, x => note.Text = "", e => note.Text = "The camera can't be used: " + e.Message + "\n\nCheck that a camera is connected and that System Settings > Privacy > Camera lets desktop apps use it.");
    }
    // On the camera's thread: copies the picture and does the effect there, then the window shows the newest one.
    void OnFrame(MediaFrameReader r, MediaFrameArrivedEventArgs a)
    {
        if (busy || showing) return; using (var f = r.TryAcquireLatestFrame())
        {
            var sb = f == null || f.VideoMediaFrame == null ? null : f.VideoMediaFrame.SoftwareBitmap; if (sb == null) return; busy = true; try
            {
                using (var b = Windows.Graphics.Imaging.SoftwareBitmap.Convert(sb, Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Ignore)) { int w = b.PixelWidth, h = b.PixelHeight; var buf = new Windows.Storage.Streams.Buffer((uint)(w * h * 4)); b.CopyToBuffer(buf); var px = new byte[buf.Length]; using (var dr = Windows.Storage.Streams.DataReader.FromBuffer(buf)) dr.ReadBytes(px); Frame_(px, w, h); }
            }
            catch (Exception) { busy = false; }   // A frame that comes while the camera closes.
        }
    }
    void Frame_(byte[] px, int w, int h)
    {
        if (effects) { int sw, sh, pg = page; var s = Fx.Small(px, w, h, Math.Max(1, w / 320), out sw, out sh); var l = new byte[9][]; System.Threading.Tasks.Parallel.For(0, 9, i => l[i] = Fx.Do(s, sw, sh, pg * 9 + i)); Dispatcher.BeginInvoke((Action)(() => { busy = false; for (int i = 0; i < 9; i++) { if (smallMap[i] == null || smallMap[i].PixelWidth != sw || smallMap[i].PixelHeight != sh) small[i].Source = smallMap[i] = new WriteableBitmap(sw, sh, 96, 96, PixelFormats.Bgr32, null); smallMap[i].WritePixels(new Int32Rect(0, 0, sw, sh), l[i], sw * 4, 0); } }), DispatcherPriority.Render); return; }
        var o = Fx.Do(px, w, h, effect); Dispatcher.BeginInvoke((Action)(() => { busy = false; last = o; lw = w; lh = h; if (wb == null || wb.PixelWidth != w || wb.PixelHeight != h) live.Source = wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgr32, null); wb.WritePixels(new Int32Rect(0, 0, w, h), o, w * 4, 0); }), DispatcherPriority.Render);
    }
    void Shoot()
    {
        if (recording != null) { Film(false); return; } if (last == null || waiting) return; if (effects) Grid_(false); Back(); Action go = () => { if (mode == 2) Film(true); else if (mode == 1) { Flash(); Keep(last); } else Four(); }; if (!countOn || App.Testing) { go(); return; }
        waiting = true; int n = 3; counting.Children.Clear(); for (int i = 3; i > 0; i--) counting.Children.Add(new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Margin = new Thickness(6, 0, 6, 0), Background = U.B(0x3A3A3D), Child = new TextBlock { Text = i.ToString(), FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }); middle.Visibility = Visibility.Collapsed; counting.Visibility = Visibility.Visible; Action lit = () => { for (int i = 0; i < 3; i++) ((Border)counting.Children[i]).Background = U.B(3 - i >= n + 1 || 3 - i == n ? 0xE5322Bu : 0x3A3A3Du); if (Snd_ != null) Snd_(); }; lit();
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; t.Tick += (s, e) => { if (--n > 0) { lit(); return; } t.Stop(); waiting = false; counting.Visibility = Visibility.Collapsed; middle.Visibility = Visibility.Visible; go(); }; t.Start();
    }
    readonly Action Snd_ = () => { if (!App.Testing) System.Media.SystemSounds.Asterisk.Play(); };
    void Flash() { if (flashOn) flash.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(450))); }
    void Four() { waiting = true; var l = new List<byte[]>(); int w = lw, h = lh; Action one = () => { Flash(); l.Add(last); }; one(); if (App.Testing) { l.Add(last); l.Add(last); l.Add(last); waiting = false; Keep(Fx.Four(l, w, h)); return; } var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; t.Tick += (s, e) => { if (lw != w || lh != h) { t.Stop(); waiting = false; return; } one(); if (l.Count < 4) return; t.Stop(); waiting = false; Keep(Fx.Four(l, w, h)); }; t.Start(); }
    string Name_() { return "Photo on " + DateTime.Now.ToString("d-MM-yy 'at' HH.mm"); }
    void Keep(byte[] px) { BitmapSource s = BitmapSource.Create(lw, lh, 96, 96, PixelFormats.Bgr32, null, px, lw * 4); if (mirror) s = new TransformedBitmap(s, new ScaleTransform(-1, 1)); try { Files.Save(s, Files.Fresh(dir, Name_(), ".jpg")); Strip(); } catch (Exception e) { Tell("The photo can't be saved", e.Message); } }
    // The clip comes straight from the camera with the microphone, without the effect.
    void Film(bool on)
    {
        if (waiting) return; waiting = true; var c = cap; if (c == null) { waiting = false; return; } if (on) { var f = Files.Fresh(dir, "Movie on " + DateTime.Now.ToString("d-MM-yy 'at' HH.mm"), ".mp4"); U.Async(() => { Film_(c, f); return 0; }, x => { waiting = false; recording = f; began = DateTime.Now; Bar(); clock = K.Every(500, () => note.Text = "● " + Files.Time(DateTime.Now - began)); note.VerticalAlignment = VerticalAlignment.Top; note.Margin = new Thickness(0, 12, 0, 0); note.Foreground = U.B(0xFF453A); }, e => { waiting = false; try { if (File.Exists(f) && new FileInfo(f).Length == 0) File.Delete(f); } catch (IOException) { } Tell("The movie can't be recorded", e.Message); }); }
        else U.Async(() => { Files.Wait(c.StopRecordAsync()); return 0; }, x => Filmed(), e => { Filmed(); Tell("The recording ended with an error", e.Message); });
    }
    void Filmed() { waiting = false; recording = null; clock.Stop(); note.Text = ""; Bar(); Strip(); }
    static void Film_(MediaCapture c, string f) { var d = Files.Wait(Windows.Storage.StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(f))); var o = Files.Wait(d.CreateFileAsync(Path.GetFileName(f), Windows.Storage.CreationCollisionOption.ReplaceExisting)); Files.Wait(c.StartRecordToStorageFileAsync(Windows.Media.MediaProperties.MediaEncodingProfile.CreateMp4(Windows.Media.MediaProperties.VideoEncodingQuality.Auto), o)); }
    void Strip()
    {
        strip.Children.Clear(); foreach (var f in Files.Find(dir, Files.Images.Concat(new[] { ".mp4" }).ToArray(), false, 60).AsEnumerable().Reverse())
        {
            var ff = f; var g = new Grid { Height = 62, Width = 82, ClipToBounds = true }; if (Files.Is(f, Files.Video)) { try { g.Children.Add(new Image { Source = global::Win.Thumb(f, 160), Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }); } catch (Exception) { } g.Children.Add(new TextBlock { Text = "\uE714", FontFamily = U.Icons, FontSize = 13, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(5) }); } else try { g.Children.Add(new Image { Source = Files.Load(f, 160), Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }); } catch (Exception) { continue; }
            var b = K.Bare(new Border { BorderThickness = new Thickness(2), BorderBrush = f == shown ? Brushes.White : Brushes.Transparent, Child = g, Margin = new Thickness(2, 0, 2, 0) }, Path.GetFileName(f), () => Show_(ff)); b.ContextMenu = K.Menu(K.Item("Export…", () => { Show_(ff); Export(); }), K.Item("Show in Finder", () => U.Open("explorer.exe", "/select,\"" + ff + "\"")), K.Item("Delete", () => Delete(ff))); strip.Children.Add(b);
        }
        Dispatcher.BeginInvoke((Action)(() => { var sv = strip.Parent as ScrollViewer; if (sv != null) sv.ScrollToRightEnd(); }), DispatcherPriority.Loaded);
    }
    void Show_(string f)
    {
        if (recording != null || waiting) return; if (effects) Grid_(false); Back(); try { if (Files.Is(f, Files.Video)) { film = new MediaElement { Source = new Uri(f), LoadedBehavior = MediaState.Play, Stretch = Stretch.Uniform }; stage.Children.Add(film); live.Visibility = Visibility.Collapsed; } else { still.Source = Files.Load(f); still.Visibility = Visibility.Visible; live.Visibility = Visibility.Collapsed; } } catch (Exception e) { Tell("This can't be opened", e.Message); return; } shown = f; showing = true; Bar(); Strip();
    }
    void Back() { if (shown == null) return; shown = null; showing = false; still.Visibility = Visibility.Collapsed; still.Source = null; if (film != null) { film.Close(); stage.Children.Remove(film); film = null; } live.Visibility = Visibility.Visible; Bar(); Strip(); }
    void Export() { var f = shown; var d = new Microsoft.Win32.SaveFileDialog { FileName = Path.GetFileName(f), Filter = "Same kind|*" + Path.GetExtension(f) }; if (d.ShowDialog(this) == true) try { File.Copy(f, d.FileName, true); } catch (Exception e) { Tell("This can't be exported", e.Message); } }
    void Delete(string f) { if (shown == f) Back(); try { Files.Bin(f); } catch (Exception e) { Tell("This can't be deleted", e.Message); } Strip(); }
    void Off() { var r = reader; var c = cap; reader = null; cap = null; try { if (recording != null && c != null) Files.Wait(c.StopRecordAsync()); if (r != null) { r.FrameArrived -= OnFrame; Files.Wait(r.StopAsync()); r.Dispose(); } if (c != null) c.Dispose(); } catch (Exception) { } }

    public void Check(string d)
    {
        int w = 640, h = 480; var f = new byte[w * h * 4]; for (int i = 0; i < f.Length; i += 4) { int x = i / 4 % w, y = i / 4 / w; bool face = Math.Pow((x - 320) / 110.0, 2) + Math.Pow((y - 230) / 140.0, 2) < 1, eye = Math.Pow((x - 280) / 14.0, 2) + Math.Pow((y - 200) / 9.0, 2) < 1 || Math.Pow((x - 360) / 14.0, 2) + Math.Pow((y - 200) / 9.0, 2) < 1; f[i] = (byte)(eye ? 30 : face ? 140 : 90 + x / 6); f[i + 1] = (byte)(eye ? 25 : face ? 180 : 120 + y / 6); f[i + 2] = (byte)(eye ? 20 : face ? 235 : 90 + (x / 40 + y / 40) % 2 * 40); f[i + 3] = 255; }
        var g = Fx.Do(new byte[] { 10, 200, 100, 255 }, 1, 1, 1); K.Must(g[0] == g[1] && g[1] == g[2], "b&w"); var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 18; i++) K.Must(Fx.Do(f, w, h, i).Length == f.Length, "effect " + i); K.Must(sw.ElapsedMilliseconds < 2500, "effects took " + sw.ElapsedMilliseconds); Action pump = () => Dispatcher.Invoke(() => { }, DispatcherPriority.Background); note.Text = ""; canFilm = true; Frame_(f, w, h); pump(); Shoot(); mode = 0; Shoot(); mode = 1; K.Must(Directory.GetFiles(dir).Length == 2, "saved"); Bar(); flash.BeginAnimation(UIElement.OpacityProperty, null); App.Shot(d + "/photobooth.png"); Grid_(true); Frame_(f, w, h); pump(); App.Shot(d + "/photobooth-color.png"); page = 1; Grid_(true); Frame_(f, w, h); pump(); App.Shot(d + "/photobooth-bends.png"); Grid_(false); Show_(Directory.GetFiles(dir)[0]); App.Shot(d + "/photobooth-photo.png"); Back();
        // With MACAM_LIVE=1 the real camera is tried too: a few frames and a two second clip, both thrown away unseen.
        if (Environment.GetEnvironmentVariable("MACAM_LIVE") == "1") { last = null; Camera(); var end = DateTime.Now.AddSeconds(15); while (last == null && DateTime.Now < end) { pump(); System.Threading.Thread.Sleep(20); } K.Must(last != null, "camera: " + note.Text); if (canFilm) { var m = Path.Combine(dir, "clip.mp4"); Film_(cap, m); end = DateTime.Now.AddSeconds(2); while (DateTime.Now < end) { pump(); System.Threading.Thread.Sleep(20); } Files.Wait(cap.StopRecordAsync()); K.Must(new FileInfo(m).Length > 20000, "clip"); } else K.Must(false, "no filming"); Off(); }
        Directory.Delete(Store.Dir, true);
    }
}
