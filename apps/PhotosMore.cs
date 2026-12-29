// What Photos can do on top of its library and editor: stars, frames of a video, photos taken by the person, and a wider picture.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Makes a picture larger than it was. The outside starts as the mirrored edge, softer the farther out,
// so plain backgrounds (sky, wall, grass) carry on; a face or a building at the edge does not become a whole one.
static class Wider
{
    public static BitmapSource Of(BitmapSource s, double left, double top, double right, double bottom)
    {
        if (s.Format != PixelFormats.Bgra32) s = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); int w = s.PixelWidth, h = s.PixelHeight, l = (int)(left * w), r = (int)(right * w), t = (int)(top * h), b = (int)(bottom * h), W = w + l + r, H = h + t + b; if (W == w && H == h) return s;
        var a = new byte[w * h * 4]; s.CopyPixels(a, w * 4, 0); var levels = new List<byte[]>(); int[] radius = { 0, Math.Max(1, w / 120), Math.Max(2, w / 45), Math.Max(3, w / 18) }; foreach (int q in radius) levels.Add(q == 0 ? a : Blur(a, w, h, q)); var o = new byte[W * H * 4]; double reach = Math.Max(1, Math.Max(Math.Max(l, r), Math.Max(t, b)));
        Parallel.For(0, H, y =>
        {
            for (int x = 0; x < W; x++)
            {
                int sx = x - l, sy = y - t, i = (y * W + x) * 4; double dx = sx < 0 ? -sx : sx >= w ? sx - w + 1 : 0, dy = sy < 0 ? -sy : sy >= h ? sy - h + 1 : 0, d = Math.Sqrt(dx * dx + dy * dy); int mx = Mirror(sx, w), my = Mirror(sy, h), j = (my * w + mx) * 4; double f = Math.Min(2.999, d / reach * 3.2); int k = (int)f; f -= k; var p = levels[k]; var n = levels[k + 1];
                for (int c = 0; c < 3; c++) o[i + c] = (byte)(d == 0 ? a[j + c] : p[j + c] * (1 - f) + n[j + c] * f + .5); o[i + 3] = 255;
            }
        });
        var z = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgra32, null, o, W * 4); z.Freeze(); return z;
    }
    static int Mirror(int v, int n) { if (n < 2) return 0; int p = 2 * n - 2; v = ((v % p) + p) % p; return v < n ? v : p - v; }
    static byte[] Blur(byte[] p, int w, int h, int r)
    {
        var a = new byte[p.Length]; var b = new byte[p.Length]; Parallel.For(0, h, y => { for (int c = 0; c < 3; c++) { int s = 0, i = y * w * 4 + c; for (int x = -r; x <= r; x++) s += p[i + Mirror(x, w) * 4]; for (int x = 0; x < w; x++) { a[i + x * 4] = (byte)(s / (2 * r + 1)); s += p[i + Mirror(x + r + 1, w) * 4] - p[i + Mirror(x - r, w) * 4]; } } });
        Parallel.For(0, w, x => { for (int c = 0; c < 3; c++) { int s = 0, i = x * 4 + c, st = w * 4; for (int y = -r; y <= r; y++) s += a[i + Mirror(y, h) * st]; for (int y = 0; y < h; y++) { b[i + y * st] = (byte)(s / (2 * r + 1)); s += a[i + Mirror(y + r + 1, h) * st] - a[i + Mirror(y - r, h) * st]; } } }); return b;
    }
}

partial class PhotosWin
{
    // ---- Stars ----
    readonly Dictionary<string, int> stars = Store.Read("photos-stars.txt").Where(r => r.Length > 1).GroupBy(r => r[0], StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => (int)X.Num(Store.At(g.Last(), 1)), StringComparer.OrdinalIgnoreCase);
    int Starred(string f) { int n; return stars.TryGetValue(f, out n) ? n : 0; }
    void Star(int n) { var p = Picked(); if (p.Count == 0) return; foreach (var f in p) if (n == 0) stars.Remove(f); else stars[f] = n; Store.Write("photos-stars.txt", stars.Select(x => new[] { x.Key, x.Value.ToString() })); if (at < 0) Fill(); }
    MenuItem StarMenu() { var p = Picked(); int now = p.Count == 0 ? 0 : p.Min(f => Starred(f)); var m = new MenuItem { Header = "Rating" }; for (int i = 0; i <= 5; i++) { int n = i; m.Items.Add(K.Item(n == 0 ? "None" : new string('★', n), () => Star(n), "Ctrl+" + n, now == n)); } return m; }
    // Five stars to click, for the Info window.
    FrameworkElement StarRow(string file)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) }; Action show = null; show = () => { s.Children.Clear(); for (int i = 1; i <= 5; i++) { int n = i; var t = U.T(n <= Starred(file) ? "★" : "☆", 18); if (n <= Starred(file)) t.Foreground = U.B(0xFFCC00); else U.Dyn(t, TextBlock.ForegroundProperty, "Text2"); var b = K.Bare(t, n + (n == 1 ? " star" : " stars"), () => { if (Starred(file) == n) stars.Remove(file); else stars[file] = n; Store.Write("photos-stars.txt", stars.Select(x => new[] { x.Key, x.Value.ToString() })); show(); }); b.Margin = new Thickness(0, 0, 4, 0); s.Children.Add(b); } }; show(); return s;
    }

    // ---- Captured by Me: photos and videos of the camera most of the library was taken with ----
    readonly Dictionary<string, string> cams = Store.Read("photos-cameras.txt").Where(r => r.Length > 1).GroupBy(r => r[0], StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => Store.At(g.Last(), 1), StringComparer.OrdinalIgnoreCase); bool asking;
    void Cameras()
    {
        if (asking) return; var todo = all.Where(p => !p.Video && !cams.ContainsKey(p.File) && (p.File.EndsWith("jpg", StringComparison.OrdinalIgnoreCase) || p.File.EndsWith("jpeg", StringComparison.OrdinalIgnoreCase))).Take(3000).Select(p => p.File).ToList(); if (todo.Count == 0) return; asking = true; hint = "Looking for photos you took…"; U.Async(() => todo.Select(f => new[] { f, Camera(f) }).ToList(), r => { asking = false; hint = ""; foreach (var x in r) cams[x[0]] = x[1]; Store.Write("photos-cameras.txt", cams.Select(x => new[] { x.Key, x.Value })); if (view == "Captured by Me" && at < 0) Fill(); }, e => asking = false);
    }
    static string Camera(string f) { try { using (var s = File.OpenRead(f)) { var m = BitmapFrame.Create(s, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Metadata as BitmapMetadata; return m == null ? "" : ((m.CameraManufacturer ?? "") + " " + (m.CameraModel ?? "")).Trim(); } } catch (Exception) { return ""; } }
    IEnumerable<Pic> Mine(IEnumerable<Pic> a)
    {
        var known = a.Where(p => cams.ContainsKey(p.File) && cams[p.File] != "").ToList(); var top = known.GroupBy(p => cams[p.File]).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault(); return a.Where(p => cams.ContainsKey(p.File) && cams[p.File] != "" && cams[p.File] == top || p.File.IndexOf("\\Camera Roll\\", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    // ---- A frame of a video as a photo ----
    void Frame()
    {
        if (at < 0 || !shown[at].Video || movie == null || movie.NaturalVideoWidth == 0) return; var p = shown[at]; if (moving) PlayPause(); int w = movie.NaturalVideoWidth, h = movie.NaturalVideoHeight; var v = new DrawingVisual(); using (var c = v.RenderOpen()) c.DrawRectangle(new VisualBrush(movie) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect((movie.RenderSize.Width - Fitted(movie, w, h).Width) / 2, (movie.RenderSize.Height - Fitted(movie, w, h).Height) / 2, Math.Max(1, Fitted(movie, w, h).Width), Math.Max(1, Fitted(movie, w, h).Height)) }, null, new Rect(0, 0, w, h)); var at_ = movie.Position;
        // Windows' own reader takes the frame in its full size; the drawn one is only for formats it can't open.
        var rough = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rough.Render(v); rough.Freeze(); var to = Files.Fresh(Path.GetDirectoryName(p.File), p.Name + " " + at_.ToString(@"mm\.ss"), ".jpg");
        U.Async(() => { BitmapSource b; try { b = Still(p.File, at_, w, h); } catch (Exception) { b = rough; } Files.Save(b, to); return Read(new[] { to })[0]; }, n => { all.Insert(0, n); map[n.File] = n; shown.Insert(at + 1, n); Open(at + 1); }, e => Tell("The frame can't be saved", e.Message));
    }
    static Size Fitted(FrameworkElement e, int w, int h) { double k = Math.Min(e.ActualWidth / w, e.ActualHeight / h); return new Size(w * k, h * k); }
    public static BitmapSource Still(string file, TimeSpan when, int w, int h)
    {
        var f = Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(file)); var clip = Files.Wait(Windows.Media.Editing.MediaClip.CreateFromFileAsync(f)); var c = new Windows.Media.Editing.MediaComposition(); c.Clips.Add(clip); if (when >= c.Duration) when = c.Duration - TimeSpan.FromMilliseconds(50); using (var s = Files.Wait(c.GetThumbnailAsync(when, w, h, Windows.Media.Editing.VideoFramePrecision.NearestFrame))) using (var rd = new Windows.Storage.Streams.DataReader(s.GetInputStreamAt(0))) { var raw = new byte[(int)s.Size]; Files.Wait(rd.LoadAsync((uint)raw.Length)); rd.ReadBytes(raw); using (var m = new MemoryStream(raw)) { var b = BitmapFrame.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); b.Freeze(); return b; } }
    }

    // ---- Extend ----
    Thickness wide; string wideShape = "Freeform"; bool extending; BitmapSource widened; string widenedAs;
    FrameworkElement ToolPills() { var t = K.Tabs(new[] { "Clean Up", "Extend" }, extending ? 1 : 0, i => { extending = i == 1; Draw_(); Tabs_(); }); t.HorizontalAlignment = HorizontalAlignment.Left; t.Margin = new Thickness(0, 0, 0, 10); return t; }
    static readonly string[] WideShapes = { "Freeform", "Original", "Square", "16:9", "9:16", "4:5", "5:4", "3:2", "2:3" };
    // How much is added on each side, as a share of the picture.
    void Extend(string shape)
    {
        wideShape = shape; if (shape == "Freeform") { Redo(); return; } double r = edit.PixelWidth / (double)edit.PixelHeight; if (quarter % 2 != 0) r = 1 / r; double want = shape == "Original" ? r : shape == "Square" ? 1 : X.Num(shape.Split(':')[0]) / X.Num(shape.Split(':')[1]); if (shape == "Original") wide = new Thickness(.15); else if (want > r) { double k = Math.Min(1.5, want / r - 1); wide = new Thickness(k / 2, 0, k / 2, 0); } else { double k = Math.Min(1.5, r / want - 1); wide = new Thickness(0, k / 2, 0, k / 2); } Redo();
    }
    void Redo() { healed = null; widened = null; cut = new Rect(0, 0, 1, 1); Draw_(); Tabs_(); }
    BitmapSource Stretch_(BitmapSource s, bool keep) { if (wide == new Thickness(0)) return s; var k = wide + "|" + quarter + flipped + fixes.Count + Mend.Care + shown[at].File; if (keep && widened != null && widenedAs == k) return widened; var w = Wider.Of(s, wide.Left, wide.Top, wide.Right, wide.Bottom); if (keep) { widened = w; widenedAs = k; } return w; }
    void ExtendTab(StackPanel s)
    {
        s.Children.Add(Hint("Drag the edges of the photo outward, or choose a shape. The outside is made on this PC from what lies at the edge; it works best with plain backgrounds.")); foreach (var a in WideShapes) { var n = a; bool on = wideShape == n; var d = new DockPanel { Height = 27 }; var c = U.Icon(0xE73E, 10); c.Width = 24; c.Opacity = on ? 1 : 0; d.Children.Add(c); d.Children.Add(U.T(n, 13, false, on ? "Text" : "Text2")); var b = K.Bare(d, n, () => Extend(n)); b.HorizontalContentAlignment = HorizontalAlignment.Left; s.Children.Add(b); }
        foreach (var q in new[] { "Left", "Top", "Right", "Bottom" }) { var k = q; s.Children.Add(Dial(k, 0, 1, () => k == "Left" ? wide.Left : k == "Top" ? wide.Top : k == "Right" ? wide.Right : wide.Bottom, v => { wide = new Thickness(k == "Left" ? v : wide.Left, k == "Top" ? v : wide.Top, k == "Right" ? v : wide.Right, k == "Bottom" ? v : wide.Bottom); wideShape = "Freeform"; widened = null; cut = new Rect(0, 0, 1, 1); })); }
        var rb = U.Btn("Reset Extend", () => { wide = new Thickness(0); wideShape = "Freeform"; Redo(); }); rb.HorizontalAlignment = HorizontalAlignment.Right; rb.Margin = new Thickness(0, 10, 0, 0); rb.IsEnabled = wide != new Thickness(0); s.Children.Add(rb);
    }
    // Handles in the middle of each side.
    void ExtendFrame()
    {
        if (canvas.ActualWidth < 5) return; var im = new Rect(canvas.TranslatePoint(new Point(0, 0), over), new Size(canvas.ActualWidth, canvas.ActualHeight)); double fw = 1 + wide.Left + wide.Right, fh = 1 + wide.Top + wide.Bottom; var core = new Rect(im.X + im.Width * wide.Left / fw, im.Y + im.Height * wide.Top / fh, im.Width / fw, im.Height / fh); var line = new System.Windows.Shapes.Rectangle { Width = core.Width, Height = core.Height, Stroke = U.B(0xFFFFFF, 120), StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 4 }, IsHitTestVisible = false }; Canvas.SetLeft(line, core.X); Canvas.SetTop(line, core.Y); if (wide != new Thickness(0)) over.Children.Add(line);
        foreach (var q in new[] { 0, 1, 2, 3 }) { int k = q; bool side_1 = k % 2 == 0; var bar = new Border { Width = side_1 ? 5 : 44, Height = side_1 ? 44 : 5, CornerRadius = new CornerRadius(2.5), Background = Brushes.White, BorderBrush = U.B(0x000000, 90), BorderThickness = new Thickness(.5) }; var hit = new Border { Width = side_1 ? 26 : 70, Height = side_1 ? 70 : 26, Background = Brushes.Transparent, Cursor = side_1 ? Cursors.SizeWE : Cursors.SizeNS, Child = bar }; bar.HorizontalAlignment = HorizontalAlignment.Center; bar.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(hit, "Extend " + new[] { "left", "top", "right", "bottom" }[k]); Canvas.SetLeft(hit, (k == 0 ? im.X : k == 2 ? im.Right : im.X + im.Width / 2) - hit.Width / 2); Canvas.SetTop(hit, (k == 1 ? im.Y : k == 3 ? im.Bottom : im.Y + im.Height / 2) - hit.Height / 2); over.Children.Add(hit);
            Point p0 = new Point(); Thickness w0 = wide; bool on = false; hit.MouseLeftButtonDown += (s, e) => { on = true; p0 = e.GetPosition(over); w0 = wide; hit.CaptureMouse(); e.Handled = true; }; hit.MouseMove += (s, e) => { if (!on) return; var z = e.GetPosition(over); double d = side_1 ? (z.X - p0.X) / core.Width : (z.Y - p0.Y) / core.Height; if (k < 2) d = -d; double v = Math.Max(0, Math.Min(1.5, (k == 0 ? w0.Left : k == 1 ? w0.Top : k == 2 ? w0.Right : w0.Bottom) + d)); hit.Tag = v; hit.RenderTransform = new TranslateTransform(side_1 ? z.X - p0.X : 0, side_1 ? 0 : z.Y - p0.Y); };
            hit.MouseLeftButtonUp += (s, e) => { if (!on) return; on = false; hit.ReleaseMouseCapture(); if (!(hit.Tag is double)) return; double v = (double)hit.Tag; wide = new Thickness(k == 0 ? v : wide.Left, k == 1 ? v : wide.Top, k == 2 ? v : wide.Right, k == 3 ? v : wide.Bottom); wideShape = "Freeform"; Redo(); }; }
    }
    void MoreCheck(string dir)
    {
        Edit(); tab = 3; extending = true; EditBar(); Extend("16:9"); K.Must(Math.Abs(wide.Left - wide.Right) < 1e-9 || wide.Top > 0, "extend evenly"); App.Shot(dir + "/photos-extend.png"); var o = Shape_(edit, true); K.Must(Math.Abs((double)o.PixelWidth / o.PixelHeight - 16.0 / 9) < .02, "extended shape " + o.PixelWidth + "x" + o.PixelHeight); extending = false; Open(at); var px = new byte[4]; var flat = BitmapSource.Create(4, 4, 96, 96, PixelFormats.Bgra32, null, Enumerable.Repeat((byte)200, 64).ToArray(), 16); Wider.Of(flat, .5, 0, .5, 0).CopyPixels(new Int32Rect(0, 0, 1, 1), px, 4, 0); K.Must(px[0] == 200, "a plain background stays plain"); Back_(); Pick(shown[2], ModifierKeys.None); Star(4); filter = "★★★★ and up"; Fill(); K.Must(shown.Count == 1, "stars"); filter = "All Items"; Fill();
    }
}
