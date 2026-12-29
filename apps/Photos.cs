// Photos: every picture and video in Pictures and Videos (and the folders added), with albums, editing and a slideshow. The files themselves are never changed: an edit is saved as a copy.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Dock = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("Photos")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { U.SideTone = 0xEDEDED; return App.Run(a, "Photos", x => { var w = new PhotosWin(); App.Win = w; return w; }, dir => ((PhotosWin)App.Win).Check(dir)); }
}

class Pic { public string File; public DateTime Date; public bool Video; public long Size; public string Name { get { return Path.GetFileNameWithoutExtension(File); } } }
class Album { public string Id = Store.Id(), Name; public List<string> Files = new List<string>(); }

// Small pictures for the grid: three at a time, the last asked first, and the newest 500 kept.
static class Thumbs
{
    public class Ask { public string File; public int Turn; public Action<ImageSource> Done; public bool Dead; }
    static readonly Dictionary<string, ImageSource> kept = new Dictionary<string, ImageSource>(); static readonly Queue<string> order = new Queue<string>(); static readonly Stack<Ask> todo = new Stack<Ask>(); static int busy;
    static string Key(string f, int turn) { return turn + "|" + f; }
    public static Ask Get(string f, int turn, Action<ImageSource> done)
    {
        ImageSource i; if (kept.TryGetValue(Key(f, turn), out i)) { done(i); return null; } var a = new Ask { File = f, Turn = turn, Done = done }; U.Pending++; todo.Push(a); if (busy < 3) { busy++; Next(); } return a;
    }
    static void Next()
    {
        while (todo.Count > 0 && todo.Peek().Dead) { todo.Pop(); U.Pending--; } if (todo.Count == 0) { busy--; return; } var a = todo.Pop(); var d = App.Win.Dispatcher;
        Task.Run(() =>
        {
            ImageSource r = null; try { r = Files.Is(a.File, Files.Video) ? global::Win.AppIcon(a.File, 256, true) : PhotoFile.Load(a.File, 320, a.Turn); } catch (Exception) { }
            d.BeginInvoke((Action)(() => { U.Pending--; if (r != null && !kept.ContainsKey(Key(a.File, a.Turn))) { kept[Key(a.File, a.Turn)] = r; order.Enqueue(Key(a.File, a.Turn)); if (order.Count > 500) kept.Remove(order.Dequeue()); } if (!a.Dead) a.Done(r); Next(); }));
        });
    }
}

static class PhotoFile
{
    static BitmapMetadata Meta(string f, Func<BitmapFrame, BitmapMetadata> also = null) { using (var s = File.OpenRead(f)) { var fr = BitmapFrame.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None); return fr.Metadata as BitmapMetadata; } }
    static object Ask(BitmapMetadata m, string q) { try { return m == null ? null : m.GetQuery(q); } catch (Exception) { return null; } }   // Each kind of file knows other questions.
    // The picture the right way up: as the camera held it, then as turned by hand. Turn counts quarter turns to the left.
    public static BitmapSource Load(string f, int w, int turn)
    {
        int o = 0; try { using (var s = File.OpenRead(f)) { var fr = BitmapFrame.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None); var v = Ask(fr.Metadata as BitmapMetadata, "System.Photo.Orientation"); int k = v is ushort ? (ushort)v : 1; o = k == 6 ? 90 : k == 3 ? 180 : k == 8 ? 270 : 0; if (w > fr.PixelWidth) w = 0; } } catch (Exception) { }
        var b = Files.Load(f, w); o = ((o - turn * 90) % 360 + 360) % 360; if (o == 0) return b; var t = new TransformedBitmap(b, new RotateTransform(o)); t.Freeze(); return t;
    }
    // Rows of name and value for the Info window; Lat and Lon when the camera wrote where it was.
    public static List<string> Facts(string f, out double lat, out double lon)
    {
        lat = lon = double.NaN; var o = new List<string>(); if (Files.Is(f, Files.Video)) return o;
        try
        {
            using (var s = File.OpenRead(f))
            {
                var fr = BitmapFrame.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None); var m = fr.Metadata as BitmapMetadata; o.Add("Size"); o.Add(fr.PixelWidth + " × " + fr.PixelHeight + "  (" + (fr.PixelWidth * (double)fr.PixelHeight / 1e6).ToString("0.#", K.En) + " MP)");
                var cam = ((Ask(m, "System.Photo.CameraManufacturer") as string) + " " + (Ask(m, "System.Photo.CameraModel") as string)).Trim(); if (cam != "") { o.Add("Camera"); o.Add(cam); } var dt = Ask(m, "System.Photo.DateTaken"); if (dt is System.Runtime.InteropServices.ComTypes.FILETIME) { var ft = (System.Runtime.InteropServices.ComTypes.FILETIME)dt; o.Add("Taken"); o.Add(DateTime.FromFileTime(((long)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime).ToString("d MMMM yyyy, HH:mm", K.En)); }
                var lens = new List<string>(); var iso = Ask(m, "System.Photo.ISOSpeed"); if (iso != null) lens.Add("ISO " + iso); var fl = Ask(m, "System.Photo.FocalLength"); if (fl is double) lens.Add(((double)fl).ToString("0.#", K.En) + " mm"); var fn = Ask(m, "System.Photo.FNumber"); if (fn is double) lens.Add("ƒ" + ((double)fn).ToString("0.#", K.En)); var ex = Ask(m, "System.Photo.ExposureTime"); if (ex is double && (double)ex > 0) lens.Add((double)ex >= 1 ? ex + " s" : "1/" + Math.Round(1 / (double)ex) + " s"); if (lens.Count > 0) { o.Add("Exposure"); o.Add(string.Join("  ", lens)); }
                lat = Angle(Ask(m, "/app1/ifd/gps/{ushort=2}"), Ask(m, "/app1/ifd/gps/{ushort=1}") as string, "S"); lon = Angle(Ask(m, "/app1/ifd/gps/{ushort=4}"), Ask(m, "/app1/ifd/gps/{ushort=3}") as string, "W"); if (!double.IsNaN(lat) && !double.IsNaN(lon)) { o.Add("Location"); o.Add(lat.ToString("0.#####", K.En) + ", " + lon.ToString("0.#####", K.En)); }
            }
        }
        catch (Exception) { }
        return o;
    }
    static double Angle(object v, string side, string minus) { var a = v as ulong[]; if (a == null || a.Length < 3) return double.NaN; double r = 0, k = 1; foreach (var x in a.Take(3)) { uint n = (uint)(x & 0xFFFFFFFF), d = (uint)(x >> 32); r += d == 0 ? 0 : (double)n / d / k; k *= 60; } return side == minus ? -r : r; }

    static Windows.Media.FaceAnalysis.FaceDetector eyes;
    public static bool HasFace(string f)
    {
        if (eyes == null) eyes = Files.Wait(Windows.Media.FaceAnalysis.FaceDetector.CreateAsync()); var sf = Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(f));
        using (var st = Files.Wait(sf.OpenReadAsync()))
        {
            var d = Files.Wait(Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(st)); double k = Math.Min(1, 720.0 / Math.Max(d.PixelWidth, d.PixelHeight)); var t = new Windows.Graphics.Imaging.BitmapTransform { ScaledWidth = (uint)Math.Max(1, d.PixelWidth * k), ScaledHeight = (uint)Math.Max(1, d.PixelHeight * k) };
            using (var b = Files.Wait(d.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied, t, Windows.Graphics.Imaging.ExifOrientationMode.RespectExifOrientation, Windows.Graphics.Imaging.ColorManagementMode.DoNotColorManage))) using (var gray = Windows.Graphics.Imaging.SoftwareBitmap.Convert(b, Windows.Graphics.Imaging.BitmapPixelFormat.Gray8)) return Files.Wait(eyes.DetectFacesAsync(gray)).Count > 0;
        }
    }
    // Files that are the same byte for byte, in groups.
    public static List<string> Doubles(List<Pic> all)
    {
        var o = new List<string>(); using (var sha = System.Security.Cryptography.SHA256.Create()) foreach (var g in all.GroupBy(p => p.Size).Where(g => g.Key > 0 && g.Count() > 1)) foreach (var h in g.GroupBy(p => { try { using (var s = File.OpenRead(p.File)) return BitConverter.ToString(sha.ComputeHash(s)); } catch (Exception) { return p.File; } }).Where(h => h.Count() > 1)) o.AddRange(h.Select(p => p.File)); return o;
    }
}

// What Edit changes, each from -1 to 1 (0: as it was), and the arithmetic for it.
class Look : Dictionary<string, double>
{
    public double Of(string k) { double v; return TryGetValue(k, out v) ? v : 0; }
    public Look Copy() { var l = new Look(); foreach (var x in this) l[x.Key] = x.Value; return l; }
    public bool None { get { return Values.All(v => Math.Abs(v) < .005); } }
    static double Clip(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
    byte[] Curve(double gain, string ch)
    {
        double L = Of("Light"), ex = Of("Exposure") + L * .35, br = Of("Brightness") + L * .25, ct = Of("Contrast") + L * .1, hi = Of("Highlights") - Math.Max(0, L) * .2, sh = Of("Shadows") + L * .5 + Of("Brilliance") * .5, bp = Of("Black Point"), lo = Of("Black") * .35, top = 1 - Of("White") * .35, mid = Math.Pow(2, -Of("Mid")); var t = new byte[256]; var all = Bend("RGB"); var one = Bend(ch);
        for (int i = 0; i < 256; i++) { double v = i / 255.0 * gain * Math.Pow(2, ex); v = Math.Min(v, 1.2); v += br * v * (1 - Math.Min(1, v)) * 1.2; v += sh * .9 * v * Math.Pow(1 - Math.Min(1, v), 3) * 2; v += hi * .8 * v * v * (1 - Math.Min(1, v)) * 1.6; v = (v - .5) * (1 + ct * .8) + .5; v = (v - bp * .15) / (1 - bp * .15); v = Clip((v - lo) / Math.Max(.05, top - lo)); if (mid != 1) v = Math.Pow(v, mid); if (all != null) v = all[(int)(v * 255 + .5)]; if (one != null) v = one[(int)(v * 255 + .5)]; t[i] = (byte)(v * 255 + .5); } return t;
    }
    public BitmapSource On(BitmapSource s)
    {
        if (None) return s; if (s.Format != PixelFormats.Bgra32) s = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); int w = s.PixelWidth, h = s.PixelHeight, st = w * 4; var p = new byte[st * h]; s.CopyPixels(p, st, 0);
        double tp = Of("Temperature") + Of("Cast") * .5, ti = Of("Tint"); byte[] R = Curve(1 + tp * .22 + ti * .06, "Red"), G = Curve(1 - ti * .14, "Green"), B = Curve(1 - tp * .22 + ti * .06, "Blue");
        double sat = 1 + Of("Saturation") + Of("Color") * .8, vib = Of("Vibrance") + Of("Color") * .3, bw = Of("Intensity"), tone = Of("Tone"), vg = Of("Vignette"), grain = Of("Grain"); if (sat < 0) sat = 0; var wells = Enumerable.Range(0, 6).Where(i => Of("Well " + i + " Hue") != 0 || Of("Well " + i + " Saturation") != 0 || Of("Well " + i + " Luminance") != 0).Select(i => new[] { i * 60.0, Of("Well " + i + " Hue") * 60, Of("Well " + i + " Saturation"), Of("Well " + i + " Luminance") * .5, 45 + Of("Well " + i + " Range") * 30 }).ToArray();
        Parallel.For(0, h, y =>
        {
            int i = y * st; uint seed = (uint)(y * 7919 + 13);
            for (int x = 0; x < w; x++, i += 4)
            {
                double b = B[p[i]], g = G[p[i + 1]], r = R[p[i + 2]], l = .299 * r + .587 * g + .114 * b; double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), k = sat + vib * (1 - (mx - mn) / 255);
                r = l + (r - l) * k; g = l + (g - l) * k; b = l + (b - l) * k; if (wells.Length > 0) One(wells, ref r, ref g, ref b); if (bw > 0) { double q = l + tone * 60 * (l / 255 - .5); r += (q - r) * bw; g += (q - g) * bw; b += (q - b) * bw; }
                if (vg != 0) { double dx = (x - w / 2.0) / (w / 2.0), dy = (y - h / 2.0) / (h / 2.0), f = 1 - vg * .55 * Math.Min(1, Math.Pow((dx * dx + dy * dy) / 1.6, 1.5)); r *= f; g *= f; b *= f; }
                if (grain > 0) { seed = seed * 1664525 + 1013904223; double n = ((seed >> 16) % 41 - 20) * grain; r += n; g += n; b += n; }
                p[i] = (byte)(b < 0 ? 0 : b > 255 ? 255 : b); p[i + 1] = (byte)(g < 0 ? 0 : g > 255 ? 255 : g); p[i + 2] = (byte)(r < 0 ? 0 : r > 255 ? 255 : r);
            }
        });
        int fine = Math.Max(1, Math.Max(w, h) / 1400); double shp = Of("Sharpen"), def = Of("Definition"), nr = Of("Noise Reduction"); if (nr > 0) Mix(p, w, h, fine, -nr * .8); if (shp > 0) Mix(p, w, h, fine, shp * 1.6); if (def > 0) Mix(p, w, h, fine * 16, def * .7);
        var o = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, p, st); o.Freeze(); return o;
    }
    // A curve through five points; null when it is the straight line.
    public double[] Bend(string ch)
    {
        var y = new double[5]; bool any = false; for (int i = 0; i < 5; i++) { double d = Of("Curve " + ch + " " + i); any |= d != 0; y[i] = Clip(i / 4.0 + d); } if (!any) return null; var o = new double[256];
        for (int i = 0; i < 256; i++) { double x = i / 255.0 * 4; int k = Math.Min(3, (int)x); double f = x - k, a = y[k], b = y[k + 1], p = k > 0 ? y[k - 1] : 2 * a - b, q = k < 3 ? y[k + 2] : 2 * b - a, lo = Math.Min(a, b), hi = Math.Max(a, b); o[i] = Math.Max(lo, Math.Min(hi, .5 * (2 * a + (b - p) * f + (2 * p - 5 * a + 4 * b - q) * f * f + (3 * a - p - 3 * b + q) * f * f * f))); } return o;
    }
    // Selective Color: changes only what lies near the chosen color.
    static void One(double[][] wells, ref double r, ref double g, ref double b)
    {
        double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), c = mx - mn; if (c < 4) return; double h = mx == r ? (g - b) / c : mx == g ? 2 + (b - r) / c : 4 + (r - g) / c; h = (h * 60 + 360) % 360; double dh = 0, ds = 0, dl = 0;
        foreach (var w in wells) { double d = Math.Abs(h - w[0]); if (d > 180) d = 360 - d; double k = Math.Max(0, 1 - d / w[4]) * Math.Min(1, c / 40); k = Math.Min(1, k * 1.6); dh += w[1] * k; ds += w[2] * k; dl += w[3] * k; } if (dh == 0 && ds == 0 && dl == 0) return;
        double l = (mx + mn) / 2, c2 = c * Math.Max(0, 1 + ds); h = (h + dh + 360) % 360 / 60; double x = c2 * (1 - Math.Abs(h % 2 - 1)), m = l - c2 / 2; int z = (int)h; double R = z == 0 || z == 5 ? c2 : z == 1 || z == 4 ? x : 0, G = z == 1 || z == 2 ? c2 : z == 0 || z == 3 ? x : 0, B = z == 3 || z == 4 ? c2 : z == 2 || z == 5 ? x : 0; r = (R + m) * (1 + dl); g = (G + m) * (1 + dl); b = (B + m) * (1 + dl);
    }
    // Away from the blurred picture (sharper) or toward it (smoother).
    static void Mix(byte[] p, int w, int h, int r, double k)
    {
        var a = new byte[p.Length]; var b = new byte[p.Length]; Parallel.For(0, h, y => { for (int c = 0; c < 3; c++) { int s = 0, i = y * w * 4 + c; for (int x = -r; x <= r; x++) s += p[i + Math.Max(0, Math.Min(w - 1, x)) * 4]; for (int x = 0; x < w; x++) { a[i + x * 4] = (byte)(s / (2 * r + 1)); s += p[i + Math.Min(w - 1, x + r + 1) * 4] - p[i + Math.Max(0, x - r) * 4]; } } });
        Parallel.For(0, w, x => { for (int c = 0; c < 3; c++) { int s = 0, i = x * 4 + c, st = w * 4; for (int y = -r; y <= r; y++) s += a[i + Math.Max(0, Math.Min(h - 1, y)) * st]; for (int y = 0; y < h; y++) { b[i + y * st] = (byte)(s / (2 * r + 1)); s += a[i + Math.Min(h - 1, y + r + 1) * st] - a[i + Math.Max(0, y - r) * st]; } } });
        Parallel.For(0, h, y => { for (int i = y * w * 4, e = i + w * 4; i < e; i++) if ((i & 3) != 3) { double v = p[i] + (p[i] - b[i]) * k; p[i] = (byte)(v < 0 ? 0 : v > 255 ? 255 : v); } });
    }
    // What the wand and AUTO choose from how the light is spread over the picture.
    public static Look Auto(BitmapSource s)
    {
        s = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); int w = s.PixelWidth, h = s.PixelHeight; var p = new byte[w * h * 4]; s.CopyPixels(p, w * 4, 0); var n = new int[256]; double sum = 0; for (int i = 0; i < p.Length; i += 4) { int l = (p[i] * 114 + p[i + 1] * 587 + p[i + 2] * 299) / 1000; n[l]++; sum += l; }
        int c = 0, lo = 0, hi = 255, all = w * h; while (lo < 100 && (c += n[lo]) < all / 200) lo++; c = 0; while (hi > 155 && (c += n[hi]) < all / 200) hi--; double mean = sum / all / 255; return new Look { { "Black", Math.Min(1, lo / 255.0 / .35 * .8) }, { "White", Math.Min(1, (255 - hi) / 255.0 / .35 * .8) }, { "Shadows", Math.Max(-.3, Math.Min(.6, (.47 - mean) * 1.5)) }, { "Vibrance", .15 } };
    }
}

// A stroke of Clean Up or a click on a red eye, as shares of the picture as it was taken.
class Mend
{
    public static int Care; public bool Eye; public double R; public List<Point> P = new List<Point>();
    public static BitmapSource On(BitmapSource s, List<Mend> all)
    {
        if (all.Count == 0) return s; if (s.Format != PixelFormats.Bgra32) s = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); int w = s.PixelWidth, h = s.PixelHeight; var p = new byte[w * h * 4]; s.CopyPixels(p, w * 4, 0); foreach (var f in all) f.Do(p, w, h); var o = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, p, w * 4); o.Freeze(); return o;
    }
    void Do(byte[] p, int w, int h)
    {
        double r = Math.Max(2, R * w), far = r * 1.4; var q = P.Select(a => new Point(a.X * w, a.Y * h)).ToList(); int x0 = (int)Math.Max(0, q.Min(a => a.X) - far), x1 = (int)Math.Min(w - 1, q.Max(a => a.X) + far), y0 = (int)Math.Max(0, q.Min(a => a.Y) - far), y1 = (int)Math.Min(h - 1, q.Max(a => a.Y) + far), bw = x1 - x0 + 1, bh = y1 - y0 + 1; if (bw < 2 || bh < 2) return;
        var d = new float[bw * bh]; Parallel.For(0, bh, y => { for (int x = 0; x < bw; x++) { double m = 1e9; for (int i = 0; i < q.Count; i++) { double dx = x + x0 - q[i].X, dy = y + y0 - q[i].Y; if (i > 0) { double ax = q[i].X - q[i - 1].X, ay = q[i].Y - q[i - 1].Y, l = ax * ax + ay * ay; if (l > 0) { double t = Math.Max(-1, Math.Min(0, (dx * ax + dy * ay) / l)); dx -= t * ax; dy -= t * ay; } } m = Math.Min(m, dx * dx + dy * dy); } d[y * bw + x] = (float)(Math.Sqrt(m) / r); } });
        if (Eye) { for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) { int i = ((y + y0) * w + x + x0) * 4; double k = Math.Min(1, (1 - d[y * bw + x]) * 4), gb = (p[i] + p[i + 1]) / 2.0; if (k > 0 && p[i + 2] > gb * 1.35 && p[i + 2] > 50) { p[i + 2] = (byte)(p[i + 2] + (gb * .9 - p[i + 2]) * k); } } return; }
        // The surroundings of a place nearby that look most like the surroundings here; its middle covers the mark.
        var ring = new List<int>(); var inside = new List<int>(); int step = Math.Max(1, (int)Math.Sqrt(bw * bh / 4000.0)); for (int y = 0; y < bh; y += step) for (int x = 0; x < bw; x += step) { double v = d[y * bw + x]; if (v > 1 && v < 1.4) ring.Add(y * bw + x); else if (v <= 1) inside.Add(y * bw + x); } double best = 1e18; int ox = 0, oy = 0; double[] shift = null;
        int turns_ = Care == 1 ? 12 : Care == 2 ? 60 : 24; foreach (double far2 in Care == 2 ? new[] { 2.1, 2.4, 2.8, 3.3, 4, 5, 6.5, 8.5, 11 } : new[] { 2.2, 3.0, 4.5, 7 }) for (int a = 0; a < turns_; a++)
            {
                int dx = (int)(Math.Cos(a * 2 * Math.PI / turns_) * far2 * r), dy = (int)(Math.Sin(a * 2 * Math.PI / turns_) * far2 * r); Func<int, bool> bad = i => { int x = i % bw + dx, y = i / bw + dy; if (x + x0 < 0 || y + y0 < 0 || x + x0 >= w || y + y0 >= h) return true; return x >= 0 && y >= 0 && x < bw && y < bh && d[y * bw + x] <= 1.05; }; if (inside.Any(bad)) continue; double e = 0, n = 0; var m = new double[3];
                foreach (int i in ring) { if (bad(i)) continue; int u = ((i / bw + y0) * w + i % bw + x0) * 4, v = u + (dy * w + dx) * 4; n++; for (int c = 0; c < 3; c++) { double z = p[u + c] - p[v + c]; m[c] += z; e += z * z; } } if (n < ring.Count * .4 || n == 0) continue; e = e / n + far2 * 4; if (e < best) { best = e; ox = dx; oy = dy; shift = m.Select(z => z / n).ToArray(); }
            }
        if (shift == null) return; var src = (byte[])p.Clone(); for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) { double k = Math.Min(1, (1.15 - d[y * bw + x]) * 4); if (k <= 0) continue; int sx = x + x0 + ox, sy = y + y0 + oy; if (sx < 0 || sy < 0 || sx >= w || sy >= h) continue; int i = ((y + y0) * w + x + x0) * 4, j = (sy * w + sx) * 4; for (int c = 0; c < 3; c++) { double v = p[i + c] + (src[j + c] + shift[c] - p[i + c]) * k; p[i + c] = (byte)(v < 0 ? 0 : v > 255 ? 255 : v); } }
    }
}

partial class PhotosWin : MacWin
{
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly ContentControl barHost = new ContentControl { Focusable = false, Height = 52 }, page = new ContentControl { Focusable = false }; readonly TextBlock where = U.T("Library", 13, true), span = U.T("", 11, false, "Text2"); readonly TextBox find = new TextBox();
    List<Pic> all = new List<Pic>(), shown = new List<Pic>(); Dictionary<string, Pic> map = new Dictionary<string, Pic>(StringComparer.OrdinalIgnoreCase); readonly HashSet<string> favs, hidden, sel = new HashSet<string>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string, int> turns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string, string> notes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), faces = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); readonly List<Album> albums = new List<Album>();
    string view = "Library", filter = "All Items", only = "", hint = ""; int at = -1, by = 2, zoom = 2; bool whole, looking = true, quiet; Rows rows; readonly Dictionary<string, Border> live = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase); Pic last; List<string> special; Button heart, turnB, shareB;
    static readonly int[] Across = { 1, 3, 5, 8, 12 }; const string RegKey = @"HKCU\Software\MacamMac";

    public PhotosWin() : base("Photos", "photos.png", 1120, 720, 200)
    {
        App.Win = this; favs = Set("photos-favorites.txt"); hidden = Set("photos-hidden.txt"); foreach (var r in Store.Read("photos-turns.txt")) turns[r[0]] = (int)X.Num(Store.At(r, 1)); foreach (var r in Store.Read("photos-captions.txt")) notes[r[0]] = Store.At(r, 1); foreach (var r in Store.Read("photos-people.txt")) faces[r[0]] = Store.At(r, 1); foreach (var r in Store.Read("photos-albums.txt")) albums.Add(new Album { Id = r[0], Name = Store.At(r, 1), Files = r.Skip(2).ToList() });
        LeftSide.Children.Add(side); var tg = Caps(Tool(SideSign, "Show or hide the sidebar", () => { ToggleSide(barHost); })); sideB = tg; tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg);
        side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (quiet || i == null || !(i.Tag is string)) return; View((string)i.Tag); };
        DockPanel.SetDock(barHost, System.Windows.Controls.Dock.Top); RightSide.Children.Add(barHost); RightSide.Children.Add(page); find.TextChanged += (s, e) => { if (at < 0) Fill(); }; PreviewKeyDown += Keys_; SizeChanged += (s, e) => { if (at < 0 && rows != null) Lay(); };
        Sides(); View("Library"); if (!App.Testing) Scan();
    }
    static HashSet<string> Set(string f) { return new HashSet<string>(Store.Read(f).Select(r => r[0]), StringComparer.OrdinalIgnoreCase); }
    int Turned(string f) { int t; return turns.TryGetValue(f, out t) ? t : 0; }

    // ---- The sidebar ----
    static readonly string[] Pinned = { "Favorites", "Recently Saved", "Map", "Videos", "Screenshots", "People & Pets", "Recently Deleted" }; static readonly int[] PinnedSigns = { 0xEB51, 0xE896, 0xE707, 0xE714, 0xE722, 0xE77B, 0xE74D };
    void Sides()
    {
        quiet = true; side.Items.Clear(); side.Items.Add(SideRow(0xE91B, "Library")); side.Items.Add(SideRow(0xE8F1, "Collections"));
        Action<string, Action> group = (h, fill) => { bool shut = Reg.Str(RegKey, "photosShut").Split('|').Contains(h); var t = new DockPanel { Background = Brushes.Transparent }; var ar = U.Icon(shut ? 0xE76C : 0xE70D, 8, "Text2"); DockPanel.SetDock(ar, System.Windows.Controls.Dock.Right); ar.Margin = new Thickness(0, 0, 6, 0); t.Children.Add(ar); t.Children.Add(U.T(h, 11, true, "Text2")); var i = new ListBoxItem { Content = t, Tag = 0, Height = 28, Margin = new Thickness(0, 5, 0, 0), HorizontalContentAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(i, h); i.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; var l = Reg.Str(RegKey, "photosShut").Split('|').Where(x => x != "").ToList(); if (!l.Remove(h)) l.Add(h); Reg.Set(RegKey, "photosShut", string.Join("|", l)); Sides(); }; side.Items.Add(i); if (!shut) fill(); };
        group("Pinned", () => { for (int i = 0; i < Pinned.Length; i++) side.Items.Add(SideRow(PinnedSigns[i], Pinned[i])); });
        group("Albums", () => { side.Items.Add(SideRow(0xE8F1, "All Albums")); foreach (var a in albums) { var x = a; var i = SideRow(0xE8B9, a.Name, "album:" + a.Id); i.ContextMenu = AlbumMenu(x); if (a.Files.Count > 0) { var b = Small(a.Files[0], 20, 4); b.Margin = new Thickness(0, 0, 8, 0); var d = (DockPanel)i.Content; d.Children.RemoveAt(0); d.Children.Insert(0, b); } side.Items.Add(i); } var add = SideRow(0xE710, "New Album", ""); add.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; NewAlbum(); }; side.Items.Add(add); });
        group("Sharing", () => side.Items.Add(SideRow(0xE902, "Shared Albums"))); group("Media Types", () => { side.Items.Add(SideRow(0xE714, "All Videos")); side.Items.Add(SideRow(0xE7F4, "Screen Recordings")); side.Items.Add(SideRow(0xF4A9, "Animated")); side.Items.Add(SideRow(0xE740, "Panoramas")); });
        group("Utilities", () => { side.Items.Add(SideRow(0xE896, "Imports")); side.Items.Add(SideRow(0xE8C8, "Duplicates")); side.Items.Add(SideRow(0xE77B, "Captured by Me")); side.Items.Add(SideRow(0xE70F, "Recently Edited")); side.Items.Add(SideRow(0xED1A, "Hidden")); }); group("Projects", () => side.Items.Add(SideRow(0xE786, "Slideshow")));
        side.SelectedItem = side.Items.OfType<ListBoxItem>().FirstOrDefault(i => (i.Tag as string) == view); quiet = false;
    }
    ContextMenu AlbumMenu(Album a) { return K.Menu(K.Item("Play Slideshow", () => Show_(a.Files.Where(map.ContainsKey).ToList())), K.Item("Rename Album…", () => { var t = K.Field(a.Name, "Name"); Ask("Rename Album", "", "OK", () => { if (t.Text.Trim() == "") return; a.Name = t.Text.Trim(); KeepAlbums(); }, t); }), K.Item("Delete Album…", () => Ask("Delete \"" + a.Name + "\"?", "The photos stay in your library.", "Delete", () => { albums.Remove(a); if (view == "album:" + a.Id) view = "All Albums"; KeepAlbums(); }))); }
    void KeepAlbums() { Store.Write("photos-albums.txt", albums.Select(a => new[] { a.Id, a.Name }.Concat(a.Files).ToArray())); Sides(); if (at < 0) View(view); }
    void NewAlbum() { var pick = Picked(); var t = K.Field("", "Name"); Ask("New Album", pick.Count > 0 ? pick.Count + (pick.Count == 1 ? " selected item goes" : " selected items go") + " into it." : "", "Create", () => { var a = new Album { Name = t.Text.Trim() == "" ? "Untitled Album" : t.Text.Trim(), Files = pick }; albums.Add(a); view = "album:" + a.Id; KeepAlbums(); }, t); }

    // ---- Finding the pictures ----
    IEnumerable<string> Roots() { yield return Files.Folder(Environment.SpecialFolder.MyPictures); yield return Files.Folder(Environment.SpecialFolder.MyVideos); foreach (var f in Reg.Str(RegKey, "photosFolders").Split('|').Where(f => f != "")) yield return f; }
    static List<Pic> Read(IEnumerable<string> files) { return files.Distinct(StringComparer.OrdinalIgnoreCase).Select(f => { try { var i = new FileInfo(f); return new Pic { File = f, Date = i.LastWriteTime, Size = i.Length, Video = Files.Is(f, Files.Video) }; } catch (IOException) { return null; } }).Where(p => p != null).OrderByDescending(p => p.Date).ToList(); }
    void Scan() { looking = true; var kinds = Files.Images.Where(k => k != ".ico").Concat(Files.Video).ToArray(); var roots = Roots().Distinct(StringComparer.OrdinalIgnoreCase).ToList(); U.Async(() => Read(roots.SelectMany(r => Files.Find(r, kinds, true, 30000))), Got); }
    void Got(List<Pic> r) { looking = false; all = r; map = r.ToDictionary(p => p.File, StringComparer.OrdinalIgnoreCase); Sides(); if (at < 0) View(view); }
    void AddFolder() { using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Choose a folder of photos" }) { if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; var v = Reg.Str(RegKey, "photosFolders"); Reg.Set(RegKey, "photosFolders", (v == "" ? "" : v + "|") + d.SelectedPath); Scan(); } }
    static bool Edited(Pic p) { return p.Name.EndsWith("(Edited)"); }
    IEnumerable<Pic> Of(string v)
    {
        if (v == "Hidden") return all.Where(p => hidden.Contains(p.File)); var a = all.Where(p => !hidden.Contains(p.File)); if (v.StartsWith("album:")) { var l = albums.FirstOrDefault(x => "album:" + x.Id == v); return l == null ? new List<Pic>() : l.Files.Where(map.ContainsKey).Select(f => map[f]); }
        switch (v)
        {
            case "Favorites": return a.Where(p => favs.Contains(p.File)); case "Recently Saved": return a.Where(p => p.Date > DateTime.Now.AddDays(-30)); case "Videos": case "All Videos": return a.Where(p => p.Video); case "Imports": return a.Where(p => p.File.IndexOf("Imported", StringComparison.OrdinalIgnoreCase) >= 0 || p.File.IndexOf("DCIM", StringComparison.OrdinalIgnoreCase) >= 0);
            case "Screenshots": return a.Where(p => !p.Video && (p.Name.StartsWith("Screenshot", StringComparison.OrdinalIgnoreCase) || p.Name.StartsWith("Cuplikan layar", StringComparison.OrdinalIgnoreCase) || p.File.IndexOf("\\Screenshots\\", StringComparison.OrdinalIgnoreCase) >= 0)); case "Screen Recordings": return a.Where(p => p.Video && (p.File.IndexOf("Screen Recording", StringComparison.OrdinalIgnoreCase) >= 0 || p.File.IndexOf("Perekaman Layar", StringComparison.OrdinalIgnoreCase) >= 0));
            case "Captured by Me": return Mine(a); case "Animated": return a.Where(p => p.File.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)); case "Panoramas": return a.Where(p => p.Name.StartsWith("PANO", StringComparison.OrdinalIgnoreCase)); case "Recently Edited": return a.Where(Edited); case "People & Pets": return a.Where(p => faces.ContainsKey(p.File) && faces[p.File] == "1"); case "Map": case "Duplicates": return special == null ? new List<Pic>() : special.Where(map.ContainsKey).Select(f => map[f]).Where(p => !hidden.Contains(p.File));
        }
        return a;
    }
    string Name_(string v) { var a = albums.FirstOrDefault(x => "album:" + x.Id == v); return a != null ? a.Name : v; }
    void View(string v)
    {
        if (v == "Recently Deleted") { U.Open("shell:RecycleBinFolder"); Sides(); return; } if (v == "Slideshow") { Show_(shown.Where(p => !p.Video).Select(p => p.File).ToList()); Sides(); return; }
        bool same = v == view; view = v; at = -1; if (!same) { sel.Clear(); filter = "All Items"; } Title = "Photos"; hint = ""; quiet = true; side.SelectedItem = side.Items.OfType<ListBoxItem>().FirstOrDefault(i => (i.Tag as string) == v); quiet = false; Bar();
        if (v == "Collections") { Collections(); return; } if (v == "All Albums") { AlbumPage(); return; }
        if (!same && (v == "Map" || v == "Duplicates") && !App.Testing) { special = null; hint = v == "Map" ? "Looking for photos with a location…" : "Looking for duplicates…"; var src = all.ToList(); U.Async(() => v == "Duplicates" ? PhotoFile.Doubles(src) : src.Where(p => !p.Video && (p.File.EndsWith("jpg", StringComparison.OrdinalIgnoreCase) || p.File.EndsWith("jpeg", StringComparison.OrdinalIgnoreCase))).Take(3000).Where(p => { double a, b; PhotoFile.Facts(p.File, out a, out b); return !double.IsNaN(a) && !double.IsNaN(b); }).Select(p => p.File).ToList(), r => { special = r; hint = ""; if (view == v && at < 0) Fill(); }); }
        if (v == "People & Pets" && !App.Testing) People(); if (v == "Captured by Me" && !App.Testing) Cameras(); Fill();
    }
    bool seeing;
    // Windows' own face finder, on this computer; what it saw is kept so each photo is looked at once.
    void People()
    {
        if (seeing) return; var todo = all.Where(p => !p.Video && !faces.ContainsKey(p.File)).Take(400).Select(p => p.File).ToList(); if (todo.Count == 0) return; seeing = true; hint = "Looking for people in your photos…";
        U.Async(() => todo.Select(f => { try { return new[] { f, PhotoFile.HasFace(f) ? "1" : "0" }; } catch (Exception) { return new[] { f, "0" }; } }).ToList(), r => { seeing = false; hint = ""; foreach (var x in r) faces[x[0]] = x[1]; Store.Write("photos-people.txt", faces.Select(x => new[] { x.Key, x.Value })); if (view == "People & Pets" && at < 0) Fill(); }, e => seeing = false);
    }

    // ---- The toolbar ----
    static FrameworkElement Rule() { return U.Dyn(new Border { Width = 1, Height = 16, Margin = new Thickness(1, 0, 1, 0) }, Border.BackgroundProperty, "Line"); }
    static T Gap<T>(T e, double l = 8) where T : FrameworkElement { e.Margin = new Thickness(l, 0, 0, 0); return e; }
    void Bar()
    {
        var bar = new DockPanel { Margin = new Thickness(16, 6, 12, 4) }; var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var old = where.Parent as Panel; if (old != null) old.Children.Clear(); title.Children.Add(where); title.Children.Add(span); where.Text = Name_(view); var l = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left }; bool lib = view == "Library", plain = view == "Collections" || view == "All Albums"; l.Children.Add(title);
        Button src = null; if (lib) { src = Tool(0xE77B, "Which folders to show", () => { var m = K.Menu(K.Item("All Folders", () => { only = ""; Fill(); }, null, only == "")); m.Items.Add(new Separator()); foreach (var r in Roots().Distinct(StringComparer.OrdinalIgnoreCase)) { var x = r; m.Items.Add(K.Item(Path.GetFileName(x.TrimEnd('\\')), () => { only = x; Fill(); }, null, only == x)); } m.Items.Add(new Separator()); m.Items.Add(K.Item("Add Folder…", AddFolder)); K.Drop(src, m); }); l.Children.Add(Gap(Caps(src), 16)); }
        if (!plain) l.Children.Add(Gap(Caps(Tool(0xE738, "Smaller (-)", () => Zoom(1), 12), Rule(), Tool(0xE710, "Larger (+)", () => Zoom(-1), 12)))); bar.Children.Add(l); FrameworkElement mid = null; leftTools = l; Narrow();
        if (lib) { var t = K.Tabs(new[] { "Years", "Months", "All Photos" }, by, i => { by = i; Bar(); Fill(); }); t.HorizontalAlignment = HorizontalAlignment.Center; mid = t; }
        var e = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; Button fl = null, more = null, info = null;
        if (!plain) { fl = Tool(FilterSign, "Filter: " + filter, () => { var m = K.Menu(); foreach (var f in new[] { "All Items", "Favorites", "Edited", "Photos", "Videos", "Screenshots", "Not in an Album", "★ and up", "★★★ and up", "★★★★ and up", "★★★★★ and up" }) { var x = f; m.Items.Add(K.Item(x, () => { filter = x; Bar(); Fill(); }, null, filter == x)); } K.Drop(fl, m); }); if (filter != "All Items") ((System.Windows.Shapes.Path)fl.Content).SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Accent"); more = Tool(0xE712, "More", () => K.Drop(more, K.Menu(K.Item("Slideshow", () => Show_((sel.Count > 0 ? Picked() : shown.Where(p => !p.Video).Select(p => p.File).ToList()))), K.Item("Select All", All_, "Ctrl+A"), new Separator(), K.Item("New Album…", NewAlbum), K.Item("Add Folder…", AddFolder), K.Item("Import from a Device…", () => U.Open(Path.Combine(App.Dir, "Image Capture.exe"))), K.Item("Refresh", Scan)))); e.Children.Add(Caps(Tool("M3,2.5H13V13.5H3ZM8,5V11M6,6.8L8,4.8L10,6.8M6,9.2L8,11.2L10,9.2", "Show whole photos or squares", () => { whole = !whole; Lay(); }), fl, more)); }
        info = Tool(0xE946, "Info (Ctrl+I)", () => Info(info), 15); shareB = Tool(ShareSign, "Share", () => Share(shareB)); heart = Tool(0xEB51, "Favorite (.)", () => Fav(), 14); turnB = Tool(0xE7AD, "Rotate (Ctrl+R)", () => Turn_(), 14); e.Children.Add(Gap(plain ? Caps(info, shareB) : Caps(info, shareB, heart, turnB)));
        var op = find.Parent; while (op != null && !(op is StackPanel && ((FrameworkElement)op).Tag == (object)"ends")) op = LogicalTreeHelper.GetParent(op); if (searchCaps == null) { searchCaps = CapsSearch(find, 140); find.IsVisibleChanged += (s, a) => Narrow(); } else { var pp = searchCaps.Parent as Panel; if (pp != null) pp.Children.Remove(searchCaps); } e.Tag = "ends"; e.Children.Add(Gap(searchCaps)); DockPanel.SetDock(e, System.Windows.Controls.Dock.Right); bar.Children.Add(e); bar.Children.Add(mid ?? new Border()); barHost.Content = bar; Lit();
    }
    // An open search field takes the place of the buttons beside the title.
    StackPanel leftTools; void Narrow() { for (int i = 1; i < leftTools.Children.Count; i++) leftTools.Children[i].Visibility = find.IsVisible ? Visibility.Collapsed : Visibility.Visible; }
    Border searchCaps;
    void Lit() { if (heart == null) return; var p = Picked(); bool f = p.Count > 0 && p.All(favs.Contains); ((TextBlock)heart.Content).Text = f ? "\uEB52" : "\uEB51"; foreach (var b in new[] { heart, turnB, shareB }) { b.IsEnabled = p.Count > 0; b.Opacity = p.Count > 0 ? 1 : .35; } }
    List<string> Picked() { if (at >= 0) return new List<string> { shown[at].File }; return shown.Where(p => sel.Contains(p.File)).Select(p => p.File).ToList(); }

    // ---- The grid ----
    void Fill()
    {
        if (view == "Collections" || view == "All Albums") { if (find.Text.Trim() == "") { if (view == "Collections") Collections(); else AlbumPage(); return; } view = "Library"; Sides(); Bar(); }
        var q = find.Text.Trim(); var o = Of(view); if (only != "" && view == "Library") o = o.Where(p => p.File.StartsWith(only, StringComparison.OrdinalIgnoreCase)); if (filter != "All Items") { var inAlbum = filter == "Not in an Album" ? new HashSet<string>(albums.SelectMany(a => a.Files), StringComparer.OrdinalIgnoreCase) : null; var ss = filter == "Screenshots" ? new HashSet<Pic>(Of("Screenshots")) : null; o = o.Where(p => filter == "Favorites" ? favs.Contains(p.File) : filter == "Edited" ? Edited(p) || turns.ContainsKey(p.File) : filter == "Photos" ? !p.Video : filter == "Videos" ? p.Video : filter == "Screenshots" ? ss.Contains(p) : filter[0] == '★' ? Starred(p.File) >= filter.Count(c => c == '★') : !inAlbum.Contains(p.File)); }
        if (q != "") o = o.Where(p => Path.GetFileName(p.File).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 || p.Date.ToString("d MMMM yyyy", K.En).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 || (notes.ContainsKey(p.File) && notes[p.File].IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)); shown = o.ToList(); int v = shown.Count(p => p.Video);
        span.Text = shown.Count == 0 ? "" : view == "Library" ? (shown[0].Date.Date == shown[shown.Count - 1].Date.Date ? "" : shown[shown.Count - 1].Date.ToString("MMM yyyy", K.En) + " – ") + shown[0].Date.ToString("d MMM yyyy", K.En) : Count(shown.Count - v, "Photo") + (v > 0 ? ", " + Count(v, "Video") : "") + " · " + shown[0].Date.ToString("MMMM yyyy", K.En);
        if (shown.Count == 0) { rows = null; page.Content = X.Empty(hint != "" ? hint : looking ? "Looking for photos…" : q != "" ? "No Results" : view == "Favorites" ? "No Favorites\n\nSelect a photo and press the heart to add it." : view == "Library" ? "No Photos\n\nPut pictures in your Pictures folder, or add a folder with the ••• button." : view == "Shared Albums" ? "No Shared Albums\n\nSharing with iCloud isn't available on Windows. Use the Share button to send photos." : view.StartsWith("album:") ? "This album is empty.\n\nSelect photos, then right-click and choose Add to Album." : "No Items"); Lit(); return; }
        if (view == "Shared Albums") { page.Content = X.Empty("No Shared Albums\n\nSharing with iCloud isn't available on Windows. Use the Share button to send photos."); span.Text = ""; rows = null; return; }
        if (view == "Library" && by < 2) { Periods(); return; }
        rows = new Rows(Row_) { Padding = new Thickness(0) }; live.Clear(); page.Content = rows; Dispatcher.BeginInvoke((Action)Lay, System.Windows.Threading.DispatcherPriority.Loaded); Lay(); Lit();
    }
    static string Count(int n, string w) { return n.ToString("N0", K.En) + " " + w + (n == 1 ? "" : "s"); }
    double side_;
    void Lay()
    {
        if (rows == null) return; double w = rows.ActualWidth > 50 ? rows.ActualWidth : page.ActualWidth > 50 ? page.ActualWidth : 880; int n = Across[zoom]; double s = Math.Floor((w - (n - 1) * 2) / n * 4) / 4; side_ = Math.Min(s, 900); var first = rows.Items.Count == 0 ? 0 : 0; var l = new List<object>(); for (int i = 0; i < shown.Count; i += n) l.Add(shown.GetRange(i, Math.Min(n, shown.Count - i)).ToArray()); live.Clear(); rows.ItemsSource = l; if (last != null && first == 0) { int k = shown.IndexOf(last); if (k >= n) rows.ScrollIntoView(l[k / n]); }
    }
    static readonly ControlTemplate Bare_ = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate TargetType='ListBoxItem' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><ContentPresenter/></ControlTemplate>");
    void Row_(ListBoxItem i, object o) { i.Template = Bare_; i.Focusable = false; i.Height = side_ + 2; i.Margin = new Thickness(0); var s = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var p in (Pic[])o) s.Children.Add(Tile(p)); i.Content = s; }
    static TextBlock Sign(int g, double size, HorizontalAlignment h) { return new TextBlock { Text = ((char)g).ToString(), FontFamily = U.Icons, Foreground = Brushes.White, FontSize = size, Margin = new Thickness(7), HorizontalAlignment = h, VerticalAlignment = VerticalAlignment.Bottom, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 4, ShadowDepth = 0, Opacity = .5 } }; }
    FrameworkElement Tile(Pic p)
    {
        var img = new Image { Stretch = whole ? Stretch.Uniform : Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.LowQuality); var g = new Grid { Width = side_, Height = side_, Margin = new Thickness(0, 0, 2, 2), ClipToBounds = true, Background = Brushes.Transparent }; if (!whole) U.Dyn(g, Panel.BackgroundProperty, "Ctl"); g.Children.Add(img); if (p.Video) g.Children.Add(Sign(0xE768, 13, HorizontalAlignment.Right)); if (favs.Contains(p.File) && side_ > 60) g.Children.Add(Sign(0xEB52, 13, HorizontalAlignment.Left));
        var rim = U.Dyn(new Border { BorderThickness = new Thickness(3), CornerRadius = new CornerRadius(2), Visibility = sel.Contains(p.File) ? Visibility.Visible : Visibility.Collapsed }, Border.BorderBrushProperty, "Accent"); g.Children.Add(rim); live[p.File] = rim; AutomationProperties.SetName(g, Path.GetFileName(p.File)); Thumbs.Ask a = null; a = Thumbs.Get(p.File, Turned(p.File), t => img.Source = t); g.Unloaded += (s, e) => { if (a != null) a.Dead = true; };
        g.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { Open(shown.IndexOf(p)); return; } Pick(p, Keyboard.Modifiers); }; g.MouseRightButtonDown += (s, e) => { if (!sel.Contains(p.File)) Pick(p, ModifierKeys.None); }; g.MouseRightButtonUp += (s, e) => { e.Handled = true; var m = Menu_(); m.PlacementTarget = g; m.IsOpen = true; }; return g;
    }
    // A picture on its own, for sidebar rows, cards and the row of small pictures.
    Border Small(string f, double w, double round, double h = 0) { if (h == 0) h = w; var b = U.Dyn(new Border { Width = w, Height = h, CornerRadius = new CornerRadius(round) }, Border.BackgroundProperty, "Ctl"); Thumbs.Get(f, Turned(f), t => { if (t != null) b.Background = new ImageBrush(t) { Stretch = Stretch.UniformToFill }; }); return b; }
    void Pick(Pic p, ModifierKeys k)
    {
        if (k == ModifierKeys.Shift && last != null) { int a = shown.IndexOf(last), b = shown.IndexOf(p); if (a >= 0) for (int i = Math.Min(a, b); i <= Math.Max(a, b); i++) sel.Add(shown[i].File); } else if (k == ModifierKeys.Control) { if (!sel.Remove(p.File)) sel.Add(p.File); last = p; } else { sel.Clear(); sel.Add(p.File); last = p; } Rims();
    }
    void Rims() { foreach (var x in live) x.Value.Visibility = sel.Contains(x.Key) ? Visibility.Visible : Visibility.Collapsed; Lit(); }
    void All_() { foreach (var p in shown) sel.Add(p.File); Rims(); }
    void Zoom(int d) { zoom = Math.Max(0, Math.Min(Across.Length - 1, zoom + d)); Lay(); }
    ContextMenu Menu_()
    {
        var f = Picked(); var add = new MenuItem { Header = "Add to Album" }; add.Items.Add(K.Item("New Album…", NewAlbum)); foreach (var a in albums) { var x = a; add.Items.Add(K.Item(x.Name, () => { x.Files.AddRange(f.Where(z => !x.Files.Contains(z, StringComparer.OrdinalIgnoreCase)).ToList()); KeepAlbums(); })); } var here = albums.FirstOrDefault(a => "album:" + a.Id == view); bool one = f.Count == 1, hid = f.Count > 0 && f.All(hidden.Contains);
        return K.Menu(one && at < 0 ? K.Item("Open", () => Open(shown.FindIndex(p => p.File == f[0])), "Enter") : null, one && !map[f[0]].Video ? K.Item("Edit", () => { if (at < 0) Open(shown.FindIndex(p => p.File == f[0])); Edit(); }) : null, K.Item("Get Info", () => Info(shareB), "Ctrl+I"), new Separator(), K.Item(f.All(favs.Contains) ? "Remove from Favorites" : "Favorite", () => Fav(), "."), StarMenu(), one && at >= 0 && map[f[0]].Video ? K.Item("Save Video Frame as Photo", Frame) : null, K.Item("Rotate", () => Turn_(), "Ctrl+R"), add, here != null ? K.Item("Remove from Album", () => { here.Files.RemoveAll(z => f.Contains(z)); sel.Clear(); at = -1; KeepAlbums(); }) : null, new Separator(), f.Count > 0 && f.Count <= 6 && File.Exists(Path.Combine(App.Dir, "Siri.exe")) ? K.Item("Ask Siri", () => U.Open(Path.Combine(App.Dir, "Siri.exe"), "\"ask:" + string.Join("|", f) + "\"")) : null, K.Item("Copy", Copy, "Ctrl+C"), K.Item("Show in Finder", () => U.Open("explorer.exe", "/select,\"" + f[0] + "\"")), K.Item(hid ? "Unhide" : "Hide", () => { foreach (var x in f) if (hid) hidden.Remove(x); else hidden.Add(x); Store.Write("photos-hidden.txt", hidden.Select(x => new[] { x })); sel.Clear(); View(view); }), K.Item("Move to Bin…", Bin, "Del"));
    }

    // ---- Years, Months, Collections and Albums as cards ----
    FrameworkElement Card(string name, string under, string f, double w, double h, Action go, ContextMenu m = null, double size = 13)
    {
        var g = new Grid { Width = w, Height = h }; g.Children.Add(f != null ? Small(f, w, 14, h) : U.Dyn(new Border { CornerRadius = new CornerRadius(14) }, Border.BackgroundProperty, "Card")); g.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Colors.Transparent, .5), new GradientStop(Color.FromArgb(150, 0, 0, 0), 1) }, 90) }); var t = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14, 0, 14, 12) }; t.Children.Add(new TextBlock { Text = name, Foreground = Brushes.White, FontSize = size, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }); if (under != null) t.Children.Add(new TextBlock { Text = under, Foreground = Brushes.White, Opacity = .85, FontSize = 11 }); g.Children.Add(t); var b = K.Bare(g, name, go); b.Margin = new Thickness(0, 0, 16, 16); b.ContextMenu = m; return b;
    }
    void Periods()
    {
        rows = null; var s = new WrapPanel { Margin = new Thickness(20, 10, 4, 10) }; double w = Math.Max(300, page.ActualWidth > 50 ? page.ActualWidth : 880) - 40; int n = by == 0 ? 2 : 3; double c = Math.Floor((w - 16 * n) / n); foreach (var g in shown.GroupBy(p => by == 0 ? p.Date.ToString("yyyy") : p.Date.ToString("MMMM yyyy", K.En)).Take(by == 0 ? 40 : 120)) { var first = g.First(); s.Children.Add(Card(g.Key, Count(g.Count(), "Item"), (g.FirstOrDefault(p => favs.Contains(p.File)) ?? g.FirstOrDefault(p => !p.Video) ?? first).File, c, c * .68, () => { by++; Bar(); last = first; Fill(); }, null, by == 0 ? 26 : 18)); } page.Content = X.Scroll(s);
    }
    FrameworkElement Shelf(string h, IEnumerable<FrameworkElement> cards) { var s = new StackPanel { Margin = new Thickness(20, 8, 0, 4) }; var t = U.T(h, 17, true); t.Margin = new Thickness(0, 0, 0, 10); s.Children.Add(t); var r = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var c in cards) r.Children.Add(c); var sv = new ScrollViewer { Content = r, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false }; sv.PreviewMouseWheel += (o, e) => { e.Handled = true; if (Keyboard.Modifiers == ModifierKeys.Shift) sv.ScrollToHorizontalOffset(sv.HorizontalOffset - e.Delta); else s.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent }); }; s.Children.Add(sv); return s; }
    void Collections()
    {
        rows = null; span.Text = ""; var s = new StackPanel(); var pics = all.Where(p => !p.Video && !hidden.Contains(p.File)).ToList(); if (pics.Count == 0) { page.Content = X.Empty(looking ? "Looking for photos…" : "No Photos"); return; }
        // A memory is a month with a good number of photos; it plays as a slideshow.
        s.Children.Add(Shelf("Memories", pics.GroupBy(p => p.Date.ToString("MMMM yyyy", K.En)).OrderByDescending(g => g.Count()).Take(8).Select(g => { var f = g.Take(60).Select(p => p.File).ToList(); return Card(g.Key.ToUpperInvariant(), Count(g.Count(), "Photo") + "  ▶", f[f.Count / 2], 300, 200, () => Show_(f), null, 18); })));
        s.Children.Add(Shelf("Pinned", Pinned.Take(6).Select(n => { var f = Of(n).FirstOrDefault(); return Card(n, null, f == null ? null : f.File, 150, 150, () => View(n)); }))); if (albums.Count > 0) s.Children.Add(Shelf("Albums", albums.Select(AlbumCard))); s.Children.Add(Shelf("Recent Days", pics.GroupBy(p => p.Date.Date).Take(12).Select(g => { var f = g.First(); return Card(g.Key.ToString("ddd, d MMM", K.En), Count(g.Count(), "Photo"), f.File, 190, 150, () => { by = 2; last = f; View("Library"); }); })));
        s.Children.Add(Shelf("Media Types & Utilities", new[] { "All Videos", "Screen Recordings", "Animated", "Duplicates", "Recently Edited", "Hidden" }.Select(n => { var f = n == "Hidden" ? null : Of(n).FirstOrDefault(); return Card(n, null, f == null ? null : f.File, 150, 110, () => View(n)); }))); page.Content = X.Scroll(s);
    }
    FrameworkElement AlbumCard(Album a) { var f = a.Files.FirstOrDefault(map.ContainsKey); return Card(a.Name, null, f, 190, 190, () => View("album:" + a.Id), AlbumMenu(a)); }
    void AlbumPage() { rows = null; where.Text = "Albums"; span.Text = Count(albums.Count, "Album"); if (albums.Count == 0) { page.Content = X.Empty("No Albums\n\nSelect photos, then right-click and choose Add to Album."); return; } var w = new WrapPanel { Margin = new Thickness(24, 14, 8, 10) }; foreach (var a in albums) w.Children.Add(AlbumCard(a)); page.Content = X.Scroll(w); }

    // ---- One photo ----
    readonly Image large = new Image { Stretch = Stretch.Uniform }; MediaElement movie; double near = 1; ScrollViewer room; readonly StackPanel strip = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
    void Open(int i)
    {
        if (i < 0 || i >= shown.Count) return; bool fresh = at < 0 || edit != null; edit = null; Stage(false); at = i; last = shown[i]; near = 1; var p = shown[i]; Title = Path.GetFileName(p.File) + " - Photos";
        if (fresh)
        {
            var d = new DockPanel(); Free(strip); var sb = new Border { Height = 58, Child = strip }; DockPanel.SetDock(sb, System.Windows.Controls.Dock.Bottom); d.Children.Add(sb); movie = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, Stretch = Stretch.Uniform }; Free(large); var g = new Grid(); room = new ScrollViewer { Content = large, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false }; g.Children.Add(room); g.Children.Add(movie); d.Children.Add(g);
            room.SizeChanged += (s, e) => Fit(); room.PreviewMouseWheel += (s, e) => { e.Handled = true; if (Keyboard.Modifiers == ModifierKeys.Control) { near = Math.Max(1, Math.Min(8, near * (e.Delta > 0 ? 1.2 : 1 / 1.2))); Fit(); } else if (near <= 1) Open(at - Math.Sign(e.Delta)); else room.ScrollToVerticalOffset(room.VerticalOffset - e.Delta); }; g.MouseRightButtonUp += (s, e) => { var m = Menu_(); m.PlacementTarget = g; m.IsOpen = true; };
            Point? grab = null; double ox = 0, oy = 0; g.Background = Brushes.Transparent; g.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { Back_(); return; } if (near > 1) { grab = e.GetPosition(room); ox = room.HorizontalOffset; oy = room.VerticalOffset; g.CaptureMouse(); } else if (shown[at].Video) PlayPause(); }; g.MouseMove += (s, e) => { if (grab == null) return; var q = e.GetPosition(room); room.ScrollToHorizontalOffset(ox - q.X + grab.Value.X); room.ScrollToVerticalOffset(oy - q.Y + grab.Value.Y); }; g.MouseLeftButtonUp += (s, e) => { grab = null; g.ReleaseMouseCapture(); }; page.Content = d;
        }
        OneBar(p); movie.Close(); movie.Source = null; large.Source = null; if (p.Video) { movie.Source = new Uri(p.File); movie.Play(); moving = true; } else { Thumbs.Get(p.File, Turned(p.File), t => { if (large.Source == null && at >= 0 && shown[at] == p) large.Source = t; }); int tn = Turned(p.File); U.Async(() => PhotoFile.Load(p.File, 2400, tn), b => { if (at >= 0 && shown[at] == p) { large.Source = b; Fit(); } }, e => { if (at >= 0 && shown[at] == p) Tell("The photo can't be opened", e.Message); }); }
        strip.Children.Clear(); for (int k = Math.Max(0, i - 9); k <= Math.Min(shown.Count - 1, i + 9); k++) { int j = k; var b = Small(shown[k].File, k == i ? 46 : 34, 4, 46); var c = K.Bare(b, Path.GetFileName(shown[k].File), () => Open(j)); c.Margin = new Thickness(k == i ? 6 : 1, 0, k == i ? 6 : 1, 0); strip.Children.Add(c); } Fit();
    }
    bool moving; void PlayPause() { if (moving) movie.Pause(); else movie.Play(); moving = !moving; }
    static void Free(FrameworkElement e) { var p = e.Parent; if (p is ContentControl) ((ContentControl)p).Content = null; else if (p is Decorator) ((Decorator)p).Child = null; else if (p is Panel) ((Panel)p).Children.Remove(e); }
    void Fit() { if (room == null || room.ActualWidth < 1) return; large.Width = room.ActualWidth * near; large.Height = room.ActualHeight * near; }
    FrameworkElement ZoomBar() { var z = U.Range(1, 6, near, v => { near = v; Fit(); }, true, 76); AutomationProperties.SetName(z, "Zoom"); var a = U.T("−", 13, false, "Text2"); a.Margin = new Thickness(8, 0, 4, 1); var b = U.T("+", 13, false, "Text2"); b.Margin = new Thickness(4, 0, 8, 1); return Caps(a, z, b); }
    void OneBar(Pic p)
    {
        var bar = new Grid { Margin = new Thickness(12, 6, 12, 4) }; var l = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left }; l.Children.Add(Caps(Tool(0xE76B, "Back (Esc)", Back_, 12))); if (!p.Video) l.Children.Add(Gap(ZoomBar())); bar.Children.Add(l);
        var t = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 420 }; var n = U.T(p.Name, 13, true); n.HorizontalAlignment = HorizontalAlignment.Center; n.TextTrimming = TextTrimming.CharacterEllipsis; t.Children.Add(n); var u = U.T(p.Date.ToString("d MMMM yyyy", K.En) + " at " + p.Date.ToString("HH:mm") + "  ·  " + (at + 1).ToString("N0", K.En) + " of " + shown.Count.ToString("N0", K.En), 11, false, "Text2"); u.HorizontalAlignment = HorizontalAlignment.Center; t.Children.Add(u); bar.Children.Add(t);
        var e = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; Button info = null; info = Tool(0xE946, "Info (Ctrl+I)", () => Info(info), 15); shareB = Tool(ShareSign, "Share", () => Share(shareB)); heart = Tool(0xEB51, "Favorite (.)", () => Fav(), 14); turnB = Tool(0xE7AD, "Rotate (Ctrl+R)", () => Turn_(), 14); var wand = Tool(0xE771, "Enhance", () => { Edit(); look = Look.Auto(edit); Draw_(); Tabs_(); }, 14); e.Children.Add(p.Video ? Caps(info, shareB, heart) : Caps(info, shareB, heart, turnB, wand)); if (!p.Video) { var et = U.T("Edit", 13); et.Margin = new Thickness(12, 0, 12, 1); e.Children.Add(Gap(Caps(K.Bare(et, "Edit (Enter)", Edit)))); } bar.Children.Add(e); barHost.Content = bar; Lit();
    }
    void Back_() { if (movie != null) { movie.Close(); movie.Source = null; } large.Source = null; at = -1; edit = null; Stage(false); Title = "Photos"; Bar(); Fill(); }
    void Fav() { var p = Picked(); if (p.Count == 0) return; bool off = p.All(favs.Contains); foreach (var f in p) if (off) favs.Remove(f); else favs.Add(f); Store.Write("photos-favorites.txt", favs.Select(x => new[] { x })); Lit(); if (at < 0) Lay(); }
    void Turn_() { var p = Picked().Where(f => !map[f].Video).ToList(); if (p.Count == 0) return; foreach (var f in p) { int t = (Turned(f) + 1) % 4; if (t == 0) turns.Remove(f); else turns[f] = t; } Store.Write("photos-turns.txt", turns.Select(x => new[] { x.Key, x.Value.ToString() })); if (at >= 0) Open(at); else Lay(); }
    void Copy() { var c = new System.Collections.Specialized.StringCollection(); c.AddRange(Picked().ToArray()); if (c.Count > 0) U.Try(() => Clipboard.SetFileDropList(c)); }
    void Share(FrameworkElement b)
    {
        var f = Picked(); if (f.Count == 0) return; K.Drop(b, K.Menu(K.Item("Copy", Copy), K.Item("Mail…", () => { Copy(); U.Open("mailto:?subject=" + Uri.EscapeDataString(f.Count == 1 ? Path.GetFileNameWithoutExtension(f[0]) : f.Count + " photos")); Tell("Paste the photos into the message", "They are copied. Click in the message and press Ctrl+V."); }), K.Item("Bluetooth…", () => U.Open("fsquirt.exe", "-send")), new Separator(), K.Item("Open in Preview", () => U.Open(Path.Combine(App.Dir, "Preview.exe"), "\"" + f[0] + "\"")), K.Item("Export…", () => { using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Export to" }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) U.Try(() => { foreach (var x in f) { int t = Turned(x); var to = Files.Fresh(d.SelectedPath, Path.GetFileNameWithoutExtension(x), t == 0 ? Path.GetExtension(x) : ".jpg"); if (t == 0) File.Copy(x, to); else Files.Save(PhotoFile.Load(x, 0, t), to); } }); }), K.Item("Print…", () => Print_(f[0])), K.Item("Show in Finder", () => U.Open("explorer.exe", "/select,\"" + f[0] + "\""))));
    }
    void Print_(string f) { if (Files.Is(f, Files.Video)) return; var d = new PrintDialog(); if (d.ShowDialog() != true) return; var v = new DrawingVisual(); var b = PhotoFile.Load(f, 0, Turned(f)); double k = Math.Min(d.PrintableAreaWidth / b.PixelWidth, d.PrintableAreaHeight / b.PixelHeight) * .94, w = b.PixelWidth * k, h = b.PixelHeight * k; using (var c = v.RenderOpen()) c.DrawImage(b, new Rect((d.PrintableAreaWidth - w) / 2, (d.PrintableAreaHeight - h) / 2, w, h)); U.Try(() => d.PrintVisual(v, Path.GetFileName(f))); }
    void Info(FrameworkElement b)
    {
        var f = Picked(); if (f.Count == 0) { Tell(Name_(view), Count(shown.Count, "Item") + ", " + (shown.Sum(p => p.Size) / 1048576.0).ToString("N0", K.En) + " MB"); return; } var x = map[f[0]]; double la, lo; var facts = PhotoFile.Facts(x.File, out la, out lo); facts.InsertRange(0, new[] { "Name", Path.GetFileName(x.File), "Date", x.Date.ToString("dddd, d MMMM yyyy, HH:mm", K.En), "Kind", Path.GetExtension(x.File).Trim('.').ToUpperInvariant() + ", " + (x.Size / 1048576.0).ToString("0.0", K.En) + " MB", "Folder", Path.GetFileName(Path.GetDirectoryName(x.File)) });
        var s = new StackPanel(); s.Children.Add(X.Info(facts.ToArray())); s.Children.Add(StarRow(x.File)); string cap; notes.TryGetValue(x.File, out cap); var t = K.Field(cap ?? "", "Caption and keywords"); t.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(t); if (!double.IsNaN(la) && !double.IsNaN(lo)) { var mb = U.Btn("Show in Maps", () => U.Open("https://www.openstreetmap.org/?mlat=" + la.ToString(K.En) + "&mlon=" + lo.ToString(K.En) + "#map=15/" + la.ToString(K.En) + "/" + lo.ToString(K.En))); mb.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(mb); }
        Ask(f.Count > 1 ? f.Count + " items selected" : "Info", "", "Done", () => { if (t.Text.Trim() == "") notes.Remove(x.File); else notes[x.File] = t.Text.Trim(); Store.Write("photos-captions.txt", notes.Select(n => new[] { n.Key, n.Value })); }, s, "Cancel", null, 400);
    }
    void Bin()
    {
        var f = Picked(); if (f.Count == 0) return; Ask("Move " + (f.Count == 1 ? "this item" : f.Count + " items") + " to the Bin?", (f.Count == 1 ? Path.GetFileName(f[0]) + " can" : "They can") + " be brought back from the Bin.", "Move to Bin", () =>
        { try { if (movie != null) { movie.Close(); movie.Source = null; } large.Source = null; foreach (var x in f) { Files.Bin(x); all.Remove(map[x]); shown.RemoveAll(p => p.File == x); map.Remove(x); sel.Remove(x); } if (at < 0) Fill(); else if (shown.Count == 0) Back_(); else { int k = Math.Min(at, shown.Count - 1); at = -1; Open(k); } } catch (Exception e) { Tell("It can't be moved to the Bin", e.Message); } });
    }
    void Keys_(object s, KeyEventArgs e)
    {
        bool c = Keyboard.Modifiers == ModifierKeys.Control; if (Keyboard.FocusedElement is TextBox && !(e.Key == Key.Escape && at < 0)) return; if (edit != null) { if (e.Key == Key.Escape) Open(at); else if (e.Key == Key.Enter) Done_(); else return; e.Handled = true; return; } if (c && e.Key == Key.F && at < 0) ((Action)searchCaps.Tag)(); else if (c && e.Key == Key.I) Info(null); else if (c && e.Key == Key.R) Turn_(); else if (c && e.Key == Key.C) Copy(); else if (c && e.Key == Key.A && at < 0) All_(); else if (c && e.Key == Key.N) NewAlbum(); else if (c && e.Key >= Key.D0 && e.Key <= Key.D5) Star(e.Key - Key.D0); else if (c) return; else if (e.Key == Key.OemPeriod) Fav(); else if (e.Key == Key.Delete) Bin();
        else if (at >= 0) { if (e.Key == Key.Escape) Back_(); else if (e.Key == Key.Right) Open(at + 1); else if (e.Key == Key.Left) Open(at - 1); else if (e.Key == Key.Space) { if (shown[at].Video) PlayPause(); else Back_(); } else if (e.Key == Key.Enter) { if (!shown[at].Video) Edit(); } else return; }
        else { int k = last == null ? -1 : shown.IndexOf(last), n = Across[zoom]; if (e.Key == Key.OemMinus || e.Key == Key.Subtract) Zoom(1); else if (e.Key == Key.OemPlus || e.Key == Key.Add) Zoom(-1); else if (e.Key == Key.Escape) { sel.Clear(); Rims(); } else if ((e.Key == Key.Enter || e.Key == Key.Space) && k >= 0) Open(k); else { int d = e.Key == Key.Right ? 1 : e.Key == Key.Left ? -1 : e.Key == Key.Down ? n : e.Key == Key.Up ? -n : 0; if (d == 0 || rows == null) return; k = Math.Max(0, Math.Min(shown.Count - 1, k + d)); Pick(shown[k], ModifierKeys.None); rows.ScrollIntoView(rows.Items[k / n]); } } e.Handled = true;
    }

    // ---- Slideshow ----
    void Show_(List<string> files)
    {
        files = files.Where(f => !Files.Is(f, Files.Video)).Take(300).ToList(); if (files.Count == 0) { Tell("There are no photos to play", "Choose an album or select some photos first."); return; } var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, WindowState = WindowState.Maximized, Background = Brushes.Black, Cursor = Cursors.None, Title = "Slideshow", ShowInTaskbar = false, Owner = this }; var g = new Grid { ClipToBounds = true }; w.Content = g; int i = -1;
        Action<int> go = null; go = d => { i = (i + d + files.Count) % files.Count; var f = files[i]; int t = Turned(f); U.Async(() => { try { return PhotoFile.Load(f, 1920, t); } catch (Exception) { return null; } }, b => { if (b == null || !w.IsVisible) return; var im = new Image { Source = b, Stretch = Stretch.Uniform, Opacity = 0, RenderTransformOrigin = new Point(.5, .5) }; var z = new ScaleTransform(1, 1); im.RenderTransform = z; g.Children.Add(im); var fade = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(.9)); fade.Completed += (s, e) => { while (g.Children.Count > 1 && g.Children[0] != im) g.Children.RemoveAt(0); }; im.BeginAnimation(OpacityProperty, fade); foreach (var o in g.Children.OfType<Image>().Where(o => o != im)) o.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromSeconds(.9))); var grow = new DoubleAnimation(1, 1.06, TimeSpan.FromSeconds(6)); z.BeginAnimation(ScaleTransform.ScaleXProperty, grow); z.BeginAnimation(ScaleTransform.ScaleYProperty, grow); }); };
        var tm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; tm.Tick += (s, e) => go(1); w.Closed += (s, e) => tm.Stop(); w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.Close(); else if (e.Key == Key.Space) { if (tm.IsEnabled) tm.Stop(); else tm.Start(); } else if (e.Key == Key.Right || e.Key == Key.Left) { tm.Stop(); tm.Start(); go(e.Key == Key.Right ? 1 : -1); } }; w.MouseDown += (s, e) => w.Close(); w.Show(); go(1); tm.Start();
    }

    // ---- Edit ----
    FrameworkElement sideB; bool staged, sideWas; double tallK, wideK, brush = .02, eyeR = .02; readonly List<Mend> fixes = new List<Mend>(); BitmapSource healed; bool upright; int well; string channel = "RGB"; double pzoom = 1; Grid sheet; ScrollViewer sheetView; static Look kept; static string keptStyle;
    // Editing happens on a dark stage without the sidebar.
    void Stage(bool on) { if (on == staged) return; staged = on; if (on) { sideWas = !SideOff; if (sideWas) { sideB.Visibility = Visibility.Collapsed; ToggleSide(barHost); } } else if (sideWas) { ToggleSide(barHost); sideB.Visibility = Visibility.Visible; } Theme(on ? false : Want()); }
    bool Touched { get { return !Now().None || quarter != 0 || flipped || Math.Abs(lean) > .05 || tallK != 0 || wideK != 0 || wide != new Thickness(0) || fixes.Count > 0 || cut != new Rect(0, 0, 1, 1); } }
    void Undo_() { look = new Look(); style = "Original"; quarter = 0; flipped = false; lean = tallK = wideK = 0; upright = false; aspect = "Freeform"; cut = new Rect(0, 0, 1, 1); fixes.Clear(); healed = null; wide = new Thickness(0); wideShape = "Freeform"; extending = false; }
    BitmapSource edit; Look look = new Look(); int tab, quarter; bool flipped; double lean; Rect cut = new Rect(0, 0, 1, 1); string aspect = "Freeform", style = "Original"; ContentControl tools; Canvas over; Image canvas; bool drawing, again; Border doneB; readonly HashSet<string> open = new HashSet<string> { "Light", "Color", "Black & White" };
    static readonly Dictionary<string, Look> Styles_ = new Dictionary<string, Look> { { "Original", new Look() }, { "Vivid", new Look { { "Saturation", .25 }, { "Contrast", .2 } } }, { "Vivid Warm", new Look { { "Saturation", .25 }, { "Contrast", .2 }, { "Temperature", .35 } } }, { "Vivid Cool", new Look { { "Saturation", .25 }, { "Contrast", .2 }, { "Temperature", -.35 } } }, { "Dramatic", new Look { { "Saturation", -.25 }, { "Contrast", .4 }, { "Shadows", -.2 } } }, { "Dramatic Warm", new Look { { "Saturation", -.2 }, { "Contrast", .4 }, { "Temperature", .35 } } }, { "Dramatic Cool", new Look { { "Saturation", -.2 }, { "Contrast", .4 }, { "Temperature", -.35 } } }, { "Mono", new Look { { "Intensity", 1 } } }, { "Silvertone", new Look { { "Intensity", 1 }, { "Shadows", .3 }, { "Contrast", .15 } } }, { "Noir", new Look { { "Intensity", 1 }, { "Contrast", .6 }, { "Vignette", .3 } } } };
    static readonly string[][] Sections = { new[] { "Light", "\uE706", "Light", "Brilliance", "Exposure", "Highlights", "Shadows", "Brightness", "Contrast", "Black Point" }, new[] { "Color", "\uE790", "Color", "Saturation", "Vibrance", "Cast" }, new[] { "Black & White", "\uE793", "Intensity", "Tone", "Grain" }, new[] { "Red-Eye", "\uE7B3", "" }, new[] { "White Balance", "\uE9CA", "", "Temperature", "Tint" }, new[] { "Curves", "\uE9D2", "" }, new[] { "Levels", "\uE9D9", "", "Black", "Mid", "White" }, new[] { "Definition", "\uE7C9", "", "Definition" }, new[] { "Selective Color", "\uE790", "" }, new[] { "Noise Reduction", "\uE80A", "", "Noise Reduction" }, new[] { "Sharpen", "\uE7E6", "", "Sharpen" }, new[] { "Vignette", "\uEA3A", "", "Vignette" } };
    static readonly HashSet<string> Up = new HashSet<string> { "Intensity", "Grain", "Black", "White", "Definition", "Noise Reduction", "Sharpen" };   // These only go up from nothing.
    void Edit()
    {
        if (at < 0 || shown[at].Video) return; var p = shown[at]; BitmapSource b; try { b = PhotoFile.Load(p.File, 1500, Turned(p.File)); } catch (Exception e) { Tell("The photo can't be edited", e.Message); return; } b = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); b.Freeze(); edit = b; Undo_(); tab = 0; near = pzoom = 1; Stage(true);
        canvas = new Image { Stretch = Stretch.Uniform, Source = b, Margin = new Thickness(22) }; over = new Canvas { Background = Brushes.Transparent }; Paint_(over); var g = new Grid(); sheet = g; g.Children.Add(canvas); g.Children.Add(over); sheetView = new ScrollViewer { Content = g, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false }; sheetView.SizeChanged += (s, e) => Sheet_(); sheetView.PreviewMouseWheel += (s, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; e.Handled = true; pzoom = Math.Max(1, Math.Min(6, pzoom * (e.Delta > 0 ? 1.2 : 1 / 1.2))); Sheet_(); }; canvas.SizeChanged += (s, e) => Frame_(); tools = new ContentControl { Focusable = false, Width = 268 }; var d = new DockPanel(); var tb = U.Dyn(new Border { BorderThickness = new Thickness(1, 0, 0, 0), Child = tools }, Border.BorderBrushProperty, "Line"); DockPanel.SetDock(tb, System.Windows.Controls.Dock.Right); d.Children.Add(tb); d.Children.Add(sheetView); page.Content = d; EditBar(); Tabs_();
    }
    void Sheet_() { if (sheet == null || sheetView.ActualWidth < 1) return; double z = tab == 2 ? 1 : pzoom; sheet.Width = sheetView.ActualWidth * z; sheet.Height = sheetView.ActualHeight * z; }
    StackPanel leftBar;
    void LeftBar()
    {
        if (leftBar == null) return; leftBar.Children.Clear(); if (tab != 2) { var z = U.Range(1, 6, pzoom, v => { pzoom = v; Sheet_(); }, true, 76); AutomationProperties.SetName(z, "Zoom"); var a = U.T("\u2212", 13, false, "Text2"); a.Margin = new Thickness(8, 0, 4, 1); var b = U.T("+", 13, false, "Text2"); b.Margin = new Thickness(4, 0, 8, 1); leftBar.Children.Add(Caps(a, z, b)); } if (!Touched) return;
        var cmp = Tool(0xE89A, "Hold to see the original", () => { }, 14); cmp.PreviewMouseLeftButtonDown += (s, e) => canvas.Source = edit; cmp.PreviewMouseLeftButtonUp += (s, e) => Draw_(); leftBar.Children.Add(Gap(Caps(cmp))); var rt = U.T("Revert to Original", 13); rt.Margin = new Thickness(12, 0, 12, 1); leftBar.Children.Add(Gap(Caps(K.Bare(rt, "Revert to Original", () => { Undo_(); Draw_(); Tabs_(); }))));
    }
    void EditBar()
    {
        var bar = new Grid { Margin = new Thickness(12, 6, 12, 4) }; leftBar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left }; LeftBar(); bar.Children.Add(leftBar);
        var t = K.Tabs(new[] { "Adjust", "Styles", "Crop", "Tools" }, tab, i => { tab = i; EditBar(); Sheet_(); Draw_(); Tabs_(); }); t.HorizontalAlignment = HorizontalAlignment.Center; bar.Children.Add(t); var e2 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; Button info = null, more = null; info = Tool(0xE946, "Info", () => Info(info), 15); heart = Tool(0xEB51, "Favorite", () => Fav(), 14);
        more = Tool(0xE712, "More", () => { var paste = K.Item("Paste Edits", () => { look = kept.Copy(); style = keptStyle; Draw_(); Tabs_(); }); paste.IsEnabled = kept != null; K.Drop(more, K.Menu(K.Item("Copy Edits", () => { kept = look.Copy(); keptStyle = style; }), paste, new Separator(), K.Item("Flip Horizontal", Flip_), K.Item("Rotate Clockwise", () => { Quarter_(); Quarter_(); Quarter_(); Draw_(); }), new Separator(), K.Item("Revert to Original", () => { Undo_(); Draw_(); Tabs_(); }), K.Item("Cancel Editing", () => Open(at), "Esc"))); }, 14);
        turnB = Tool(0xE7AD, "Rotate", () => { Quarter_(); Draw_(); }, 14); shareB = info; e2.Children.Add(Caps(info, more, heart, turnB, Tool(0xE771, "Enhance", () => { look = Look.Auto(edit); Draw_(); Tabs_(); }, 14)));
        var dt = new TextBlock { Text = "Done", FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black, Margin = new Thickness(15, 0, 15, 1), VerticalAlignment = VerticalAlignment.Center }; doneB = new Border { Height = 32, CornerRadius = new CornerRadius(16), Background = U.B(0xFFD60A), Child = K.Bare(dt, "Done (Enter)", Done_), VerticalAlignment = VerticalAlignment.Center }; e2.Children.Add(Gap(doneB)); bar.Children.Add(e2); barHost.Content = bar; Lit();
    }
    void Flip_() { flipped = !flipped; cut = new Rect(1 - cut.Right, cut.Y, cut.Width, cut.Height); Draw_(); }
    void Quarter_() { quarter = (quarter + (flipped ? 3 : 1)) % 4; cut = new Rect(cut.Y, 1 - cut.Right, cut.Height, cut.Width); }
    // The picture turned, flipped, straightened and (when asked) cut.
    // Where a place in the straightened picture comes from (Vertical and Horizontal in Crop).
    Point Tilt(double x, double y) { return new Point((x - .5) * (1 - Math.Abs(tallK) / 40 * (tallK > 0 ? 1 - y : y)) + .5, (y - .5) * (1 - Math.Abs(wideK) / 40 * (wideK > 0 ? 1 - x : x)) + .5); }
    // From a place in what is shown to the same place in the picture as it was taken.
    Point Back(Point p)
    {
        if (tab != 2) p = new Point(cut.X + p.X * cut.Width, cut.Y + p.Y * cut.Height); p = Tilt(p.X, p.Y); double fw = 1 + wide.Left + wide.Right, fh = 1 + wide.Top + wide.Bottom, w = (quarter % 2 == 0 ? edit.PixelWidth : edit.PixelHeight) * fw, h = (quarter % 2 == 0 ? edit.PixelHeight : edit.PixelWidth) * fh; if (Math.Abs(lean) > .05) { double a = Math.Abs(lean) * Math.PI / 180, k = Math.Max((w * Math.Cos(a) + h * Math.Sin(a)) / w, (w * Math.Sin(a) + h * Math.Cos(a)) / h), t = -lean * Math.PI / 180, x = (p.X - .5) * w / k, y = (p.Y - .5) * h / k; p = new Point((x * Math.Cos(t) - y * Math.Sin(t)) / w + .5, (x * Math.Sin(t) + y * Math.Cos(t)) / h + .5); }
        p = new Point(p.X * fw - wide.Left, p.Y * fh - wide.Top); if (flipped) p.X = 1 - p.X; for (int i = 0; i < quarter; i++) p = new Point(1 - p.Y, p.X); return p;
    }
    bool EyeOn { get { return tab == 0 && open.Contains("Red-Eye"); } }
    // The round brush of Tools and Red-Eye.
    void Paint_(Canvas c)
    {
        Mend now = null; System.Windows.Shapes.Polyline line = null; Func<double> size = () => (EyeOn ? eyeR : brush) * canvas.ActualWidth; var tip = new System.Windows.Shapes.Ellipse { Stroke = Brushes.White, StrokeThickness = 1.5, IsHitTestVisible = false }; Func<MouseEventArgs, Point?> at_ = e => { var q = e.GetPosition(canvas); if (canvas.ActualWidth < 2 || q.X < 0 || q.Y < 0 || q.X > canvas.ActualWidth || q.Y > canvas.ActualHeight) return null; return Back(new Point(q.X / canvas.ActualWidth, q.Y / canvas.ActualHeight)); };
        c.MouseLeftButtonDown += (s, e) => { if ((tab != 3 || extending) && !EyeOn) return; var p = at_(e); if (p == null) return; double shown_ = (quarter % 2 == 0 ? cut.Width : cut.Width * edit.PixelHeight / edit.PixelWidth); now = new Mend { Eye = EyeOn, R = (EyeOn ? eyeR : brush) * shown_ }; now.P.Add(p.Value); if (!now.Eye) { line = new System.Windows.Shapes.Polyline { Stroke = U.B(0xFFFFFF, 130), StrokeThickness = size() * 2, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false }; var q = e.GetPosition(c); line.Points.Add(q); line.Points.Add(new Point(q.X + .1, q.Y)); c.Children.Add(line); c.CaptureMouse(); } else { AddFix(now); now = null; } };
        c.MouseMove += (s, e) => { if ((tab != 3 || extending) && !EyeOn) return; var q = e.GetPosition(c); double r = size(); tip.Width = tip.Height = r * 2; Canvas.SetLeft(tip, q.X - r); Canvas.SetTop(tip, q.Y - r); if (!c.Children.Contains(tip)) c.Children.Add(tip); if (now == null) return; var p = at_(e); if (p == null) return; now.P.Add(p.Value); line.Points.Add(q); }; c.MouseLeave += (s, e) => c.Children.Remove(tip);
        c.MouseLeftButtonUp += (s, e) => { if (now == null) return; var f = now; now = null; c.ReleaseMouseCapture(); AddFix(f); };
    }
    void AddFix(Mend f) { fixes.Add(f); healed = null; Draw_(); Tabs_(); }
    BitmapSource Shape_(BitmapSource s, bool cropped)
    {
        bool small = s == edit; if (s == edit && fixes.Count > 0) s = healed ?? (healed = Mend.On(edit, fixes)); if (quarter != 0 || flipped) { var tg = new TransformGroup(); if (quarter != 0) tg.Children.Add(new RotateTransform(-90 * quarter)); if (flipped) tg.Children.Add(new ScaleTransform(-1, 1)); s = new TransformedBitmap(s, tg); }
        s = Stretch_(s, small); if (Math.Abs(lean) > .05) { double w = s.PixelWidth, h = s.PixelHeight, a = Math.Abs(lean) * Math.PI / 180, k = Math.Max((w * Math.Cos(a) + h * Math.Sin(a)) / w, (w * Math.Sin(a) + h * Math.Cos(a)) / h); var v = new DrawingVisual(); using (var c = v.RenderOpen()) { c.PushTransform(new RotateTransform(lean, w / 2, h / 2)); c.PushTransform(new ScaleTransform(k, k, w / 2, h / 2)); c.DrawImage(s, new Rect(0, 0, w, h)); } RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); var r = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32); r.Render(v); s = r; }
        if (tallK != 0 || wideK != 0)
        {
            s = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); int w = s.PixelWidth, h = s.PixelHeight; var a = new byte[w * h * 4]; var b = new byte[a.Length]; s.CopyPixels(a, w * 4, 0);
            Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { var q = Tilt((x + .5) / w, (y + .5) / h); double fx = Math.Max(0, Math.Min(w - 1.001, q.X * w - .5)), fy = Math.Max(0, Math.Min(h - 1.001, q.Y * h - .5)); int ix = (int)fx, iy = (int)fy, i = (iy * w + ix) * 4, o = (y * w + x) * 4, dn = iy + 1 < h ? w * 4 : 0, rt = ix + 1 < w ? 4 : 0; fx -= ix; fy -= iy; for (int c = 0; c < 4; c++) b[o + c] = (byte)((a[i + c] * (1 - fx) + a[i + rt + c] * fx) * (1 - fy) + (a[i + dn + c] * (1 - fx) + a[i + dn + rt + c] * fx) * fy + .5); } }); s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, b, w * 4);
        }
        if (cropped && cut != new Rect(0, 0, 1, 1)) { int x = (int)(cut.X * s.PixelWidth), y = (int)(cut.Y * s.PixelHeight); s = new CroppedBitmap(s, new Int32Rect(x, y, Math.Max(1, Math.Min(s.PixelWidth - x, (int)(cut.Width * s.PixelWidth))), Math.Max(1, Math.Min(s.PixelHeight - y, (int)(cut.Height * s.PixelHeight))))); }
        if (s.CanFreeze && !s.IsFrozen) s.Freeze(); return s;
    }
    Look Now() { var l = look.Copy(); foreach (var x in Styles_[style]) l[x.Key] = l.Of(x.Key) + x.Value; return l; }
    // Draws in the background; while one is being drawn, later changes wait for a single new one.
    void Draw_() { if (edit == null) return; LeftBar(); if (drawing) { again = true; return; } drawing = true; var s = Shape_(edit, tab != 2); var l = Now(); U.Async(() => l.On(s), r => { drawing = false; if (edit == null) return; canvas.Source = r; Frame_(); if (again) { again = false; Draw_(); } }, e => drawing = false); }
    void Done_()
    {
        if (edit == null) return; if (!Touched) { Open(at); return; } var p = shown[at]; var l = Now(); doneB.IsEnabled = false; doneB.Opacity = .5;
        try { var full = new FormatConvertedBitmap(PhotoFile.Load(p.File, 0, Turned(p.File)), PixelFormats.Bgra32, null, 0); var s = Shape_(Mend.On(full, fixes), true); var dir = Path.GetDirectoryName(p.File); var to = Files.Fresh(dir, p.Name.Replace(" (Edited)", "") + " (Edited)", ".jpg"); to = to.EndsWith("(Edited).jpg") ? to : Files.Fresh(dir, p.Name + " " + DateTime.Now.ToString("HHmmss") + " (Edited)", ".jpg"); U.Async(() => { Files.Save(l.On(s), to); return Read(new[] { to })[0]; }, n => { all.Insert(0, n); map[n.File] = n; shown.Insert(at, n); if (view.StartsWith("album:")) { var a = albums.FirstOrDefault(x => "album:" + x.Id == view); if (a != null) { a.Files.Insert(Math.Max(0, a.Files.IndexOf(p.File)), n.File); Store.Write("photos-albums.txt", albums.Select(x => new[] { x.Id, x.Name }.Concat(x.Files).ToArray())); } } Open(at); }, e => { doneB.IsEnabled = true; doneB.Opacity = 1; Tell("The edited photo can't be saved", e.Message); }); }
        catch (Exception e) { doneB.IsEnabled = true; doneB.Opacity = 1; Tell("The photo can't be edited", e.Message); }
    }
    // A bar with a name, a value and a line to drag, as in the editing tools of Photos.
    FrameworkElement Dial(string name, double min, double max, Func<double> get, Action<double> set, string how = "0.00")
    {
        var g = new Grid { Height = 24, Margin = new Thickness(0, 0, 0, 4), Background = Brushes.Transparent, Cursor = Cursors.SizeWE, Focusable = true }; g.Children.Add(U.Dyn(new Border { CornerRadius = new CornerRadius(4) }, Border.BackgroundProperty, "Ctl")); var fill = U.Dyn(new Border { Opacity = .35, HorizontalAlignment = HorizontalAlignment.Left }, Border.BackgroundProperty, "Accent"); g.Children.Add(fill); var line = U.Dyn(new Border { Width = 2, HorizontalAlignment = HorizontalAlignment.Left }, Border.BackgroundProperty, "Text"); g.Children.Add(line); var t = U.T(name, 12); t.Margin = new Thickness(8, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(t); var n = U.T("", 12, false, "Text2"); n.HorizontalAlignment = HorizontalAlignment.Right; n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(0, 0, 8, 0); g.Children.Add(n); AutomationProperties.SetName(g, name);
        Action show = () => { double w = Math.Max(0, g.ActualWidth), v = get(), x = (v - min) / (max - min) * w, z = Math.Max(0, 0 - min) / (max - min) * w; line.Margin = new Thickness(Math.Max(0, Math.Min(w - 2, x - 1)), 0, 0, 0); fill.Margin = new Thickness(Math.Min(x, z), 0, 0, 0); fill.Width = Math.Abs(x - z); n.Text = v.ToString(how, K.En); }; g.SizeChanged += (s, e) => show(); Action<double> go = v => { set(Math.Max(min, Math.Min(max, v))); show(); Draw_(); };
        g.MouseLeftButtonDown += (s, e) => { g.Focus(); if (e.ClickCount == 2) { go(Math.Max(min, 0)); return; } g.CaptureMouse(); go(min + e.GetPosition(g).X / g.ActualWidth * (max - min)); }; g.MouseMove += (s, e) => { if (g.IsMouseCaptured) go(min + e.GetPosition(g).X / g.ActualWidth * (max - min)); }; g.MouseLeftButtonUp += (s, e) => g.ReleaseMouseCapture(); g.KeyDown += (s, e) => { if (e.Key == Key.Left || e.Key == Key.Right) { go(get() + (e.Key == Key.Right ? 1 : -1) * (max - min) / 40); e.Handled = true; } }; return g;
    }
    void Tabs_()
    {
        var s = new StackPanel { Margin = new Thickness(14, 6, 16, 20) }; var hd = U.T(new[] { "ADJUST", "STYLES", "CROP", "TOOLS" }[tab], 12, true, "Text2"); s.Children.Add(hd); s.Children.Add(U.Dyn(new Border { Height = 2, Margin = new Thickness(0, 7, 0, 10) }, Border.BackgroundProperty, "Line"));
        if (tab == 0) foreach (var q in Sections)
            {
                var sec = q; bool op = open.Contains(sec[0]); var keys = sec.Skip(3).ToArray(); var h = new DockPanel { Height = 28 }; var ar = U.Icon(op ? 0xE70D : 0xE76C, 8); ar.Width = 14; h.Children.Add(ar); FrameworkElement ic = Mark(sec[0]) ?? U.Icon(sec[1][0], 13); if (ic is TextBlock) ic.Width = 20; else ic.Margin = new Thickness(3, 0, 4, 0); h.Children.Add(ic); Func<string, bool> mine = k => sec.Skip(2).Contains(k) || sec[0] == "Curves" && k.StartsWith("Curve ") || sec[0] == "Selective Color" && k.StartsWith("Well "); bool set = look.Any(k => mine(k.Key) && Math.Abs(k.Value) > .005) || sec[0] == "Red-Eye" && fixes.Any(f => f.Eye); if (op) { var au = K.Bare(U.Dyn(new Border { CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(1), Padding = new Thickness(5, 0, 5, 1), Child = U.T("AUTO", 9, true, "Text2") }, Border.BorderBrushProperty, "Text2"), "Auto " + sec[0], () => { var a = Look.Auto(edit); if (sec[0] == "Light") look["Shadows"] = a.Of("Shadows"); else if (sec[0] == "Color") look["Vibrance"] = .3; else if (sec[0] == "Levels") { look["Black"] = a.Of("Black"); look["White"] = a.Of("White"); } else if (sec[0] == "Black & White") look["Intensity"] = 1; else if (sec[0] == "Curves") { look["Curve RGB 1"] = -.05; look["Curve RGB 3"] = .05; } else if (keys.Length > 0) look[keys[0]] = .3; Draw_(); Tabs_(); }); if (sec[0] == "Red-Eye" || sec[0] == "Selective Color") au.Visibility = Visibility.Collapsed; DockPanel.SetDock(au, System.Windows.Controls.Dock.Right); h.Children.Add(au); var un = Tool(0xE7A7, "Undo " + sec[0], () => { foreach (var k in look.Keys.Where(mine).ToList()) look.Remove(k); if (sec[0] == "Red-Eye") { fixes.RemoveAll(f => f.Eye); healed = null; } Draw_(); Tabs_(); }, 11); un.Width = 26; un.Opacity = set ? 1 : .35; DockPanel.SetDock(un, System.Windows.Controls.Dock.Right); h.Children.Add(un); }
                h.Children.Add(U.T(sec[0], 13, set)); var hb = K.Bare(h, sec[0], () => { if (!open.Remove(sec[0])) open.Add(sec[0]); Tabs_(); }); hb.HorizontalContentAlignment = HorizontalAlignment.Stretch; s.Children.Add(hb);
                if (op) { var body = new StackPanel { Margin = new Thickness(14, 2, 0, 8) }; if (sec[2] != "") { body.Children.Add(Strip(sec[2])); bool wide = open.Contains(sec[0] + "+"); var ob = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 5) }; var oa = U.Icon(wide ? 0xE70D : 0xE76C, 7, "Text2"); oa.Width = 12; ob.Children.Add(oa); ob.Children.Add(U.T("Options", 11, false, "Text2")); var x = K.Bare(ob, sec[0] + " options", () => { if (!open.Remove(sec[0] + "+")) open.Add(sec[0] + "+"); Tabs_(); }); x.HorizontalAlignment = HorizontalAlignment.Left; body.Children.Add(x); if (!wide) keys = new string[0]; } if (sec[0] == "Red-Eye") { body.Children.Add(Hint("Set the size of the pupil, then click each red eye.")); body.Children.Add(Dial("Size", .005, .1, () => eyeR, v => eyeR = v, "0.000")); } else if (sec[0] == "Curves") Curves_(body); else if (sec[0] == "Selective Color") Wells_(body); foreach (var k in keys) { var key = k; body.Children.Add(Dial(k, Up.Contains(k) ? 0 : -1, 1, () => look.Of(key), v => look[key] = v)); } s.Children.Add(body); } else s.Children.Add(U.Dyn(new Border { Height = 1, Margin = new Thickness(14, 2, 0, 2) }, Border.BackgroundProperty, "Line"));
            }
        else if (tab == 1) { var w = new WrapPanel(); var small = Tiny(150); foreach (var x in Styles_) { var n = x.Key; var im = new Border { Width = 108, Height = 80, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(style == n ? 3 : 0), Background = new ImageBrush(x.Value.On(small)) { Stretch = Stretch.UniformToFill } }; U.Dyn(im, Border.BorderBrushProperty, "Accent"); var t = new StackPanel(); t.Children.Add(im); var c = U.T(n, 11, style == n, style == n ? "Text" : "Text2"); c.HorizontalAlignment = HorizontalAlignment.Center; c.Margin = new Thickness(0, 4, 0, 0); t.Children.Add(c); var b = K.Bare(t, n, () => { style = n; Draw_(); Tabs_(); }); b.Margin = new Thickness(0, 0, 10, 10); w.Children.Add(b); } s.Children.Add(w); }
        else if (tab == 2)
        {
            s.Children.Add(Dial("Straighten", -20, 20, () => lean, v => lean = v, "0.0")); s.Children.Add(Dial("Vertical", -20, 20, () => tallK, v => tallK = v, "0.0")); s.Children.Add(Dial("Horizontal", -20, 20, () => wideK, v => wideK = v, "0.0")); Action<int, string, Action> row = (g, n, a) => { var d = new DockPanel { Height = 30 }; var i = U.Icon(g, 13); i.Width = 24; d.Children.Add(i); d.Children.Add(U.T(n)); if (a == null) { s.Children.Add(d); return; } var b = K.Bare(d, n, a); b.HorizontalContentAlignment = HorizontalAlignment.Left; s.Children.Add(b); }; row(0xE8AB, "Flip", Flip_); row(0xE799, "Aspect", null);
            var named = new[] { "Original", "Freeform", "Square", "16:9", "4:5", "5:7", "4:3", "3:5", "3:2", "Custom" }; foreach (var a in named) { var n = a; bool on = aspect == n || n == "Custom" && !named.Contains(aspect); var d = new DockPanel { Height = 27 }; var c = U.Icon(0xE73E, 10); c.Width = 24; c.Opacity = on ? 1 : 0; d.Children.Add(c); d.Children.Add(U.T(n == "Custom" && on ? "Custom (" + aspect + ")" : n, 13, false, on ? "Text" : "Text2")); var b = K.Bare(d, n, () => { if (n == "Custom") { Custom_(); return; } aspect = n; Aspect(); Tabs_(); LeftBar(); }); b.HorizontalContentAlignment = HorizontalAlignment.Left; s.Children.Add(b); }
            s.Children.Add(U.Dyn(new Border { Height = 2, Margin = new Thickness(0, 8, 0, 10) }, Border.BackgroundProperty, "Line")); var way = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; foreach (var up in new[] { true, false }) { var u = up; var f = new Border { Width = u ? 18 : 28, Height = u ? 28 : 18, CornerRadius = new CornerRadius(2), BorderThickness = new Thickness(upright == u ? 2 : 1), Opacity = aspect == "Freeform" || aspect == "Square" ? .35 : 1 }; U.Dyn(f, Border.BorderBrushProperty, upright == u ? "Text" : "Text2"); var b = K.Bare(new Border { Width = 44, Height = 34, Background = Brushes.Transparent, Child = f }, u ? "Portrait" : "Landscape", () => { upright = u; Aspect(); Tabs_(); }); way.Children.Add(b); } s.Children.Add(way);
            var end = new Grid { Margin = new Thickness(0, 12, 0, 0) }; var auto = U.Btn("Auto", () => { lean = Level(Tiny(400)); Draw_(); Tabs_(); }); auto.HorizontalAlignment = HorizontalAlignment.Left; end.Children.Add(auto); var rb = U.Btn("Reset", () => { cut = new Rect(0, 0, 1, 1); lean = tallK = wideK = 0; upright = false; aspect = "Freeform"; Draw_(); Tabs_(); }); rb.HorizontalAlignment = HorizontalAlignment.Right; end.Children.Add(rb); s.Children.Add(end);
        }
        else if (extending) { s.Children.Add(ToolPills()); ExtendTab(s); }
        else
        {
            s.Children.Add(ToolPills()); var h = new DockPanel { Height = 30 }; var i = U.Icon(0xE75C, 14); i.Width = 24; h.Children.Add(i); h.Children.Add(U.T("Clean Up", 13, true)); s.Children.Add(h); s.Children.Add(Hint("Brush over what you want to remove. It is covered with what lies next to it.")); s.Children.Add(Dial("Size", .005, .1, () => brush, v => brush = v, "0.000")); s.Children.Add(U.Popup("Quality", new[] { "Auto", "Fast", "High Quality" }, Mend.Care, z => { Mend.Care = z; healed = null; Draw_(); })); int n = fixes.Count(f => !f.Eye); var end = new Grid { Margin = new Thickness(0, 10, 0, 0) }; var un = U.Btn("Undo", () => { int k = fixes.FindLastIndex(f => !f.Eye); if (k >= 0) fixes.RemoveAt(k); healed = null; Draw_(); Tabs_(); }); un.HorizontalAlignment = HorizontalAlignment.Left; un.IsEnabled = n > 0; end.Children.Add(un); var rb = U.Btn("Reset", () => { fixes.RemoveAll(f => !f.Eye); healed = null; Draw_(); Tabs_(); }); rb.HorizontalAlignment = HorizontalAlignment.Right; rb.IsEnabled = n > 0; end.Children.Add(rb); s.Children.Add(end);
        }
        tools.Content = X.Scroll(s); Frame_();
    }
    static FrameworkElement Hint(string s) { var t = U.T(s, 11, false, "Text2", true); t.Margin = new Thickness(0, 0, 0, 8); return t; }
    // The colored signs of Color and Selective Color.
    static FrameworkElement Mark(string n)
    {
        if (n == "Color") return new System.Windows.Shapes.Ellipse { Width = 13, Height = 13, StrokeThickness = 2, Stroke = new LinearGradientBrush(new GradientStopCollection { new GradientStop(U.C(0xFF453A), 0), new GradientStop(U.C(0xFFD60A), .3), new GradientStop(U.C(0x30D158), .5), new GradientStop(U.C(0x0A84FF), .75), new GradientStop(U.C(0xBF5AF2), 1) }, 60) }; if (n != "Selective Color") return null;
        var c = new Canvas { Width = 13, Height = 13 }; for (int i = 0; i < 6; i++) { var e = new System.Windows.Shapes.Ellipse { Width = 4.4, Height = 4.4, Fill = U.B(Six[i]) }; Canvas.SetLeft(e, 4.3 + 4.3 * Math.Cos(i * Math.PI / 3)); Canvas.SetTop(e, 4.3 + 4.3 * Math.Sin(i * Math.PI / 3)); c.Children.Add(e); } return c;
    }
    static readonly uint[] Six = { 0xFF453A, 0xFFD60A, 0x30D158, 0x40C8E0, 0x0A84FF, 0xE651C8 };
    void Wells_(StackPanel body)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 8) }; var names = new[] { "Red", "Yellow", "Green", "Cyan", "Blue", "Magenta" }; for (int i = 0; i < 6; i++) { int k = i; var b = K.Bare(new Border { Width = 26, Height = 22, CornerRadius = new CornerRadius(5), Background = U.B(Six[i]), BorderBrush = Brushes.White, BorderThickness = new Thickness(well == i ? 2.5 : 0) }, names[i], () => { well = k; Tabs_(); }); b.Margin = new Thickness(0, 0, 8, 0); row.Children.Add(b); } body.Children.Add(row);
        foreach (var n in new[] { "Hue", "Saturation", "Luminance", "Range" }) { var key = "Well " + well + " " + n; body.Children.Add(Dial(n, -1, 1, () => look.Of(key), v => look[key] = v)); }
    }
    void Curves_(StackPanel body)
    {
        var names = new[] { "RGB", "Red", "Green", "Blue" }; var pick = U.Pop(names, Array.IndexOf(names, channel), i => { channel = names[i]; Tabs_(); }); pick.HorizontalAlignment = HorizontalAlignment.Left; pick.Margin = new Thickness(0, 0, 0, 8); body.Children.Add(pick); const double W = 222, H = 170; var c = new Canvas { Width = W, Height = H, HorizontalAlignment = HorizontalAlignment.Left, Background = U.B(0x000000, 90), ClipToBounds = true }; body.Children.Add(c); uint col = channel == "Red" ? 0xFF453Au : channel == "Green" ? 0x30D158u : channel == "Blue" ? 0x0A84FFu : 0xE5E5EAu;
        var s = Tiny(200); s = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); var p = new byte[s.PixelWidth * s.PixelHeight * 4]; s.CopyPixels(p, s.PixelWidth * 4, 0); var n = new double[64]; for (int i = 0; i < p.Length; i += 4) n[(channel == "Red" ? p[i + 2] : channel == "Green" ? p[i + 1] : channel == "Blue" ? p[i] : (p[i] * 114 + p[i + 1] * 587 + p[i + 2] * 299) / 1000) / 4]++; double top = n.OrderByDescending(x => x).Skip(2).First() + 1; var hist = new PointCollection { new Point(0, H) }; for (int i = 0; i < 64; i++) hist.Add(new Point(i * W / 63, H - Math.Min(1, n[i] / top) * H * .8)); hist.Add(new Point(W, H)); c.Children.Add(new System.Windows.Shapes.Polygon { Points = hist, Fill = U.B(col, 70) });
        for (int i = 1; i < 4; i++) { c.Children.Add(new System.Windows.Shapes.Line { X1 = i * W / 4, X2 = i * W / 4, Y2 = H, Stroke = U.B(0xFFFFFF, 35) }); c.Children.Add(new System.Windows.Shapes.Line { X2 = W, Y1 = i * H / 4, Y2 = i * H / 4, Stroke = U.B(0xFFFFFF, 35) }); } var line = new System.Windows.Shapes.Polyline { Stroke = U.B(col), StrokeThickness = 1.5 }; c.Children.Add(line); var dots = new System.Windows.Shapes.Ellipse[5];
        Action show = () => { var y = look.Bend(channel); var q = new PointCollection(); for (int i = 0; i < 256; i += 3) q.Add(new Point(i / 255.0 * W, H - (y == null ? i / 255.0 : y[i]) * H)); line.Points = q; for (int i = 0; i < 5; i++) Canvas.SetTop(dots[i], H - Math.Max(0, Math.Min(1, i / 4.0 + look.Of("Curve " + channel + " " + i))) * H - 5); };
        // shortcut: five points that move up and down, not any number of points; enough for the usual curves.
        for (int i = 0; i < 5; i++) { int k = i; var key = "Curve " + channel + " " + i; var e = new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Fill = U.B(col), Stroke = Brushes.Black, StrokeThickness = 1, Cursor = Cursors.SizeNS, Focusable = true }; AutomationProperties.SetName(e, channel + " curve, point " + (i + 1)); dots[i] = e; Canvas.SetLeft(e, Math.Max(0, Math.Min(W - 10, i * W / 4 - 5))); c.Children.Add(e); Action<double> put = v => { look[key] = Math.Max(-k / 4.0, Math.Min(1 - k / 4.0, v)); show(); Draw_(); }; e.MouseLeftButtonDown += (o, a) => { e.Focus(); if (a.ClickCount == 2) put(0); else e.CaptureMouse(); a.Handled = true; }; e.MouseMove += (o, a) => { if (e.IsMouseCaptured) put(1 - a.GetPosition(c).Y / H - k / 4.0); }; e.MouseLeftButtonUp += (o, a) => e.ReleaseMouseCapture(); e.KeyDown += (o, a) => { if (a.Key != Key.Up && a.Key != Key.Down) return; put(look.Of(key) + (a.Key == Key.Up ? .02 : -.02)); a.Handled = true; }; } show();
    }
    void Custom_()
    {
        var a = K.Field("", "Width"); var b = K.Field("", "Height"); a.Width = b.Width = 70; Ask("Custom Aspect Ratio", "", "OK", () => { double x = X.Num(a.Text), y = X.Num(b.Text); if (x <= 0 || y <= 0 || x / y > 20 || y / x > 20) return; aspect = x.ToString("0.##", K.En) + ":" + y.ToString("0.##", K.En); upright = false; Aspect(); Tabs_(); LeftBar(); }, K.Form(U.Row("Width", a), U.Row("Height", b)), "Cancel", null, 300);
    }
    // How far the long lines of a picture lean from level or upright, in degrees to turn it back.
    public static double Level(BitmapSource s)
    {
        s = new FormatConvertedBitmap(s, PixelFormats.Gray8, null, 0); int w = s.PixelWidth, h = s.PixelHeight; var p = new byte[w * h]; s.CopyPixels(p, w, 0); var n = new double[61]; double sum = 0; for (int y = 2; y < h - 2; y++) for (int x = 2; x < w - 2; x++) { int i = y * w + x; double gx = p[i + 2] - p[i - 2], gy = p[i + 2 * w] - p[i - 2 * w], m = gx * gx + gy * gy; if (m < 400) continue; double a = Math.Atan2(gy, gx) * 180 / Math.PI; a = a - 90 * Math.Round(a / 90); if (Math.Abs(a) <= 10) { n[(int)Math.Round((a + 10) * 3)] += m; sum += m; } }
        int best = 30; double top = 0; for (int i = 1; i < 60; i++) { double v = n[i - 1] + n[i] + n[i + 1]; if (v > top) { top = v; best = i; } } return sum == 0 || top < sum * .15 ? 0 : -(best / 3.0 - 10);
    }
    BitmapSource Tiny(int w) { double k = Math.Min(1, (double)w / edit.PixelWidth); var t = new TransformedBitmap(edit, new ScaleTransform(k, k)); t.Freeze(); return t; }
    // Five small versions of the photo from less to more; dragging the line over them chooses.
    FrameworkElement Strip(string key)
    {
        double min = Up.Contains(key) ? 0 : -1; var g = new Grid { Height = 42, Cursor = Cursors.SizeWE, Background = Brushes.Transparent }; var u = new UniformGrid { Rows = 1 }; var small = Tiny(90); for (int i = 0; i < 5; i++) { var l = new Look(); l[key] = min + (1 - min) * i / 4; u.Children.Add(new Border { Background = new ImageBrush(l.On(small)) { Stretch = Stretch.UniformToFill }, CornerRadius = new CornerRadius(i == 0 ? 5 : 0, i == 4 ? 5 : 0, i == 4 ? 5 : 0, i == 0 ? 5 : 0) }); } g.Children.Add(u); var line = new Border { Width = 3, Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, -2, 0, -2), CornerRadius = new CornerRadius(1.5) }; g.Children.Add(line); AutomationProperties.SetName(g, key);
        Action show = () => line.Margin = new Thickness(Math.Max(0, (look.Of(key) - min) / (1 - min) * g.ActualWidth - 1.5), -2, 0, -2); g.SizeChanged += (s, e) => show(); Action<Point> go = q => { look[key] = Math.Max(min, Math.Min(1, min + q.X / g.ActualWidth * (1 - min))); show(); Draw_(); }; g.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { look.Remove(key); show(); Draw_(); return; } g.CaptureMouse(); go(e.GetPosition(g)); }; g.MouseMove += (s, e) => { if (g.IsMouseCaptured) go(e.GetPosition(g)); }; g.MouseLeftButtonUp += (s, e) => g.ReleaseMouseCapture(); return g;
    }
    double Ratio() { var s = Shape_(edit, false); double w = s.PixelWidth, h = s.PixelHeight; if (aspect == "Freeform") return 0; double r = aspect == "Original" ? w / h : aspect == "Square" ? 1 : X.Num(aspect.Split(':')[0]) / X.Num(aspect.Split(':')[1]); if (upright && r > 1 ) r = 1 / r; return r / (w / h); }   // As a share of the picture's own shape.
    void Aspect() { double r = Ratio(); if (r == 0) return; double w = 1, h = 1 / r; if (h > 1) { h = 1; w = r; } cut = new Rect((1 - w) / 2, (1 - h) / 2, w, h); Frame_(); }
    // The frame of Crop: a darkened outside, lines in thirds and corners to drag.
    void Frame_()
    {
        if (over == null) return; over.Children.Clear(); over.IsHitTestVisible = tab >= 2 || EyeOn; bool room_ = tab == 2 || tab == 3 && extending; canvas.Margin = new Thickness(room_ ? 22 : 14, room_ ? 22 : 4, room_ ? 22 : 14, room_ ? 22 : 14); if (tab == 3 && extending && edit != null) { ExtendFrame(); return; } if (tab != 2 || edit == null || canvas.ActualWidth < 5) return; var im = new Rect(canvas.TranslatePoint(new Point(0, 0), over), new Size(canvas.ActualWidth, canvas.ActualHeight)); var r = new Rect(im.X + cut.X * im.Width, im.Y + cut.Y * im.Height, cut.Width * im.Width, cut.Height * im.Height);
        over.Children.Add(new System.Windows.Shapes.Path { Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(im), new RectangleGeometry(r)), Fill = U.B(0, 150), IsHitTestVisible = false }); var gl = new GeometryGroup(); for (int i = 1; i < 3; i++) { gl.Children.Add(new LineGeometry(new Point(r.X + r.Width * i / 3, r.Y), new Point(r.X + r.Width * i / 3, r.Bottom))); gl.Children.Add(new LineGeometry(new Point(r.X, r.Y + r.Height * i / 3), new Point(r.Right, r.Y + r.Height * i / 3))); } over.Children.Add(new System.Windows.Shapes.Path { Data = gl, Stroke = U.B(0xFFFFFF, 110), StrokeThickness = 1, IsHitTestVisible = false });
        Action<FrameworkElement, int, int> drag = (e, hx, hy) => { Point? p0 = null; Rect c0 = cut; e.MouseLeftButtonDown += (s, a) => { p0 = a.GetPosition(over); c0 = cut; var o2 = over; MouseEventHandler mv = null; MouseButtonEventHandler up = null; mv = (s2, b) => { var q = b.GetPosition(over); cut = Drag(c0, (q.X - p0.Value.X) / im.Width, (q.Y - p0.Value.Y) / im.Height, hx, hy, Ratio()); Frame_(); }; up = (s2, b) => { o2.MouseMove -= mv; o2.MouseLeftButtonUp -= up; o2.ReleaseMouseCapture(); }; o2.MouseMove += mv; o2.MouseLeftButtonUp += up; o2.CaptureMouse(); a.Handled = true; }; };
        var mid = new System.Windows.Shapes.Rectangle { Width = r.Width, Height = r.Height, Fill = Brushes.Transparent, Stroke = Brushes.White, StrokeThickness = 1, Cursor = Cursors.SizeAll }; Canvas.SetLeft(mid, r.X); Canvas.SetTop(mid, r.Y); over.Children.Add(mid); drag(mid, 0, 0); foreach (var c in new[] { new[] { -1, -1 }, new[] { 1, -1 }, new[] { -1, 1 }, new[] { 1, 1 } }) { double x = c[0] < 0 ? r.X : r.Right, y = c[1] < 0 ? r.Y : r.Bottom; var h = new System.Windows.Shapes.Path { Data = new PathGeometry(new[] { new PathFigure(new Point(x - c[0] * 20, y + c[1] * 1.5), new PathSegment[] { new LineSegment(new Point(x + c[0] * 1.5, y + c[1] * 1.5), true), new LineSegment(new Point(x + c[0] * 1.5, y - c[1] * 20), true) }, false) }), Stroke = Brushes.White, StrokeThickness = 4, Cursor = c[0] == c[1] ? Cursors.SizeNWSE : Cursors.SizeNESW }; over.Children.Add(h); var hit = new System.Windows.Shapes.Rectangle { Width = 26, Height = 26, Fill = Brushes.Transparent, Cursor = h.Cursor }; Canvas.SetLeft(hit, x - 13); Canvas.SetTop(hit, y - 13); over.Children.Add(hit); drag(hit, c[0], c[1]); }
    }
    static Rect Drag(Rect c, double dx, double dy, int hx, int hy, double r)
    {
        if (hx == 0) return new Rect(Math.Max(0, Math.Min(1 - c.Width, c.X + dx)), Math.Max(0, Math.Min(1 - c.Height, c.Y + dy)), c.Width, c.Height); double fx = hx < 0 ? c.Right : c.X, fy = hy < 0 ? c.Bottom : c.Y, w = Math.Max(.05, c.Width + hx * dx), h = Math.Max(.05, c.Height + hy * dy), mw = hx < 0 ? fx : 1 - fx, mh = hy < 0 ? fy : 1 - fy; if (r > 0) { w = Math.Min(w, Math.Min(mw, mh * r)); h = w / r; } else { w = Math.Min(w, mw); h = Math.Min(h, mh); } return new Rect(hx < 0 ? fx - w : fx, hy < 0 ? fy - h : fy, w, h);
    }

    public void Check(string dir)
    {
        var tmp = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "macam-photos-" + Guid.NewGuid().ToString("N"))).FullName;
        for (int k = 0; k < 16; k++) { int w = 480, h = k % 3 == 0 ? 640 : 320; var v = new DrawingVisual(); using (var c = v.RenderOpen()) { c.DrawRectangle(new LinearGradientBrush(U.C((uint)(0x3A7BD5 + k * 0x101500)), U.C((uint)(0xFFD9A0 - k * 0x0A0500)), 90), null, new Rect(0, 0, w, h)); c.DrawEllipse(U.B(0xFFF3C4), null, new Point(60 + k * 22, 90), 34, 34); c.DrawGeometry(U.B((uint)(0x24523B + k * 0x050300)), null, Geometry.Parse("M0," + h + "L0," + (h - 90) + "L" + (80 + k * 9) + "," + (h - 190) + "L260," + (h - 80) + "L380," + (h - 160) + "L480," + (h - 70) + "V" + h + "Z")); } var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); var f = tmp + "\\IMG_" + (1200 + k) + (k == 4 ? ".jpg" : ".png"); Files.Save(r, f); File.SetLastWriteTime(f, new DateTime(2026, 12, 20, 9, 30, 0).AddDays(-k * 23)); }
        Got(Read(Files.Find(tmp, Files.Images, true))); K.Must(all.Count == 16 && all[0].Name == "IMG_1200", "find"); albums.Add(new Album { Name = "Liburan", Files = all.Skip(2).Take(5).Select(p => p.File).ToList() }); albums.Add(new Album { Name = "Keluarga", Files = all.Skip(8).Take(3).Select(p => p.File).ToList() }); KeepAlbums(); Pick(all[1], ModifierKeys.None); Fav(); K.Must(favs.Contains(all[1].File), "favorite"); App.Shot(dir + "/photos.png"); Pick(all[4], ModifierKeys.Shift); K.Must(sel.Count == 4, "select a range"); K.Must(Of("Favorites").Count() == 1 && Of("album:" + albums[0].Id).Count() == 5, "albums"); find.Text = "IMG_1203"; K.Must(shown.Count == 1, "search"); find.Text = ""; filter = "Favorites"; Fill(); K.Must(shown.Count == 1, "filter"); filter = "All Items"; Fill();
        by = 1; Bar(); Fill(); App.Shot(dir + "/photos-months.png"); by = 0; Bar(); Fill(); App.Shot(dir + "/photos-years.png"); by = 2; View("Collections"); App.Shot(dir + "/photos-collections.png"); View("All Albums"); App.Shot(dir + "/photos-albums.png"); View("Library"); Open(3); App.Shot(dir + "/photos-one.png"); K.Must(at == 3 && large.Source != null, "open"); int pw = ((BitmapSource)large.Source).PixelWidth; Turn_(); App.Shot(dir + "/photos-turned.png"); K.Must(((BitmapSource)large.Source).PixelHeight == pw, "rotate");
        Edit(); look["Light"] = .4; look["Saturation"] = .3; Tabs_(); Draw_(); App.Shot(dir + "/photos-edit.png"); open.Add("Curves"); open.Add("Selective Color"); open.Remove("Light"); open.Remove("Color"); open.Remove("Black & White"); look["Curve RGB 1"] = -.12; look["Curve RGB 3"] = .1; Tabs_(); Draw_(); App.Shot(dir + "/photos-curves.png"); { var px = new byte[4]; var flat = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 20, 20, 200, 255 }, 4); new Look { { "Well 0 Saturation", -1 } }.On(flat).CopyPixels(px, 4, 0); K.Must(px[2] - px[0] < 5, "selective color"); new Look { { "Well 4 Saturation", -1 } }.On(flat).CopyPixels(px, 4, 0); K.Must(px[2] == 200, "selective color of another color"); new Look { { "Curve RGB 0", .5 } }.On(flat).CopyPixels(px, 4, 0); K.Must(px[0] > 90, "curves");
            var g8 = new byte[200 * 200 * 4]; for (int i = 0; i < g8.Length; i += 4) { int x = i / 4 % 200, y = i / 800; bool dot = (x - 100) * (x - 100) + (y - 100) * (y - 100) < 60, eye = (x - 30) * (x - 30) + (y - 30) * (y - 30) < 60; g8[i] = (byte)(dot || eye ? 10 : 120 + x / 10); g8[i + 1] = g8[i]; g8[i + 2] = (byte)(eye ? 220 : g8[i]); g8[i + 3] = 255; } var fx = BitmapSource.Create(200, 200, 96, 96, PixelFormats.Bgra32, null, g8, 800); var one = new Mend { R = .06 }; one.P.Add(new Point(.5, .5)); var two = new Mend { R = .06, Eye = true }; two.P.Add(new Point(.15, .15)); var done = Mend.On(fx, new List<Mend> { one, two }); var o8 = new byte[g8.Length]; done.CopyPixels(o8, 800, 0); K.Must(Math.Abs(o8[(100 * 200 + 100) * 4] - 130) < 6, "clean up " + o8[(100 * 200 + 100) * 4]); K.Must(o8[(30 * 200 + 30) * 4 + 2] < 60, "red-eye"); K.Must(Back(new Point(.25, .5)) == new Point(.25, .5), "place"); quarter = 1; K.Must((Back(new Point(.25, .1)) - new Point(.9, .25)).Length < .001, "turned place"); quarter = 0; }
        fixes.Add(new Mend { R = .06, P = { new Point(.2, .2) } }); tab = 3; EditBar(); Tabs_(); Draw_(); App.Shot(dir + "/photos-tools.png"); fixes.Clear(); healed = null; look.Remove("Curve RGB 1"); look.Remove("Curve RGB 3"); tallK = 8; tab = 1; EditBar(); style = "Noir"; Tabs_(); Draw_(); App.Shot(dir + "/photos-styles.png"); tab = 2; EditBar(); aspect = "5:7"; Aspect(); Draw_(); Tabs_(); App.Shot(dir + "/photos-crop.png"); tallK = 0; lean = 5; Done_(); App.Shot(dir + "/photos-done.png"); K.Must(all.Count == 17 && Edited(all[0]) && File.Exists(all[0].File), "save an edited copy"); var ed = Files.Load(all[0].File); K.Must(Math.Abs((double)ed.PixelWidth / ed.PixelHeight - 5.0 / 7) < .02, "crop shape " + ed.PixelWidth + "x" + ed.PixelHeight);
        K.Must(Drag(new Rect(0, 0, 1, 1), -.5, -.2, 1, 1, 0) == new Rect(0, 0, .5, .8), "crop by a corner"); K.Must(PhotoFile.Doubles(all.Concat(Read(new[] { all[2].File })).ToList()).Count == 2, "duplicates"); PhotoFile.HasFace(all[2].File); double la, lo; K.Must(PhotoFile.Facts(all[2].File, out la, out lo).Count >= 2 && double.IsNaN(la), "facts"); MoreCheck(dir);
        var many = new List<Pic>(); for (int i = 0; i < 20000; i++) many.Add(new Pic { File = tmp + "\\none" + i + ".png", Date = DateTime.Now.AddHours(-i) }); var w2 = System.Diagnostics.Stopwatch.StartNew(); Got(many); UpdateLayout(); K.Must(w2.ElapsedMilliseconds < 2500, "20000 photos open slowly: " + w2.ElapsedMilliseconds); Theme(true); Got(Read(Files.Find(tmp, Files.Images, true))); App.Shot(dir + "/photos-light.png"); large.Source = null; Directory.Delete(tmp, true); Directory.Delete(Store.Dir, true);
    }
}
