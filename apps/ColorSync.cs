// ColorSync Utility: the colour profiles Windows keeps (.icc, .icm), what each one says, and calibration.
using System;
using System.Runtime.InteropServices;
using System.Windows.Media.Media3D;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;

[assembly: System.Reflection.AssemblyTitle("ColorSync Utility")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "ColorSync Utility", x => { var w = new SyncWin(); App.Win = w; return w; }, dir => ((SyncWin)App.Win).Check(dir)); }
}

class Icc { public string File, Name, Class, Space, Pcs, Version, Cmm, Maker, Copyright, Bad; public DateTime? Made; public long Size; public List<string> Tags = new List<string>(); public Dictionary<string, double[]> Prim = new Dictionary<string, double[]>(); }

class SyncWin : MacWin
{
    [DllImport("gdi32", CharSet = CharSet.Unicode)] static extern IntPtr CreateDCW(string driver, string device, string port, IntPtr mode); [DllImport("gdi32", CharSet = CharSet.Unicode)] static extern bool GetICMProfileW(IntPtr dc, ref int size, StringBuilder name); [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"spool\drivers\color"); static readonly string[] Tabs = { "Profile First Aid", "Profiles", "Devices", "Filters", "Calculator" }; static readonly int[] Signs = { 0xE95E, 0xE790, 0xE772, 0xE16E, 0xE8EF };
    readonly ContentControl body = new ContentControl(); readonly StackPanel bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; readonly TextBlock title = U.T("", 13, true); List<Icc> all = new List<Icc>(); int tab = 1; string report = "Click Verify to check the profiles Windows keeps."; Icc cur; readonly HashSet<string> shut = new HashSet<string>();

    public SyncWin() : base("ColorSync Utility", "colorsync.png", 760, 620, 0)
    {
        App.Win = this; Plain(); MinWidth = 640; MinHeight = 520; title.HorizontalAlignment = HorizontalAlignment.Center; title.Margin = new Thickness(-70, 15, 0, 0); TopBar.Children.Add(title); var strip = U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 0, 0, 7), Child = bar }, Border.BorderBrushProperty, "Line"); DockPanel.SetDock(strip, System.Windows.Controls.Dock.Top); LeftSide.Children.Add(strip); LeftSide.Children.Add(body); Go_(1);
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers == ModifierKeys.Control && e.Key >= Key.D1 && e.Key <= Key.D5) { Go_(e.Key - Key.D1); e.Handled = true; } }; U.Async(Load, r => { all = r; Go_(tab); });
    }
    static List<Icc> Load() { return Directory.Exists(Dir) ? Directory.GetFiles(Dir).Where(f => f.EndsWith(".icc", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".icm", StringComparison.OrdinalIgnoreCase)).Select(Read).Where(p => p != null).OrderBy(p => p.Name).ToList() : new List<Icc>(); }
    void Go_(int t)
    {
        tab = t; title.Text = Tabs[t]; bar.Children.Clear(); for (int i = 0; i < 5; i++) { int k = i; var p = new StackPanel { Width = 92 }; var ic = U.Icon(Signs[i], 19, i == t ? "Accent" : "Text2"); ic.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(ic); var n = U.T(Tabs[i], 11, false, i == t ? "Accent" : "Text2"); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(0, 4, 0, 0); p.Children.Add(n); var b = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(2, 6, 2, 5), Background = Brushes.Transparent, Child = p }; if (i == t) U.Dyn(b, Border.BackgroundProperty, "Ctl"); bar.Children.Add(K.Bare(b, Tabs[i], () => Go_(k))); }
        if (t == 0) Aid(); else if (t == 1) Profiles(); else if (t == 2) Devices(); else if (t == 3) Filters(); else Calc();
    }
    static double S15(byte[] b, int o) { return (int)U32(b, o) / 65536.0; }
    static string Tag4(byte[] b, int o) { return Encoding.ASCII.GetString(b, o, 4).Trim('\0', ' '); }
    static uint U32(byte[] b, int o) { return (uint)(b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3]); }
    static readonly Dictionary<string, string> Classes = new Dictionary<string, string> { { "mntr", "Display" }, { "scnr", "Input" }, { "prtr", "Output" }, { "link", "Device Link" }, { "spac", "Color Space" }, { "abst", "Abstract" }, { "nmcl", "Named Color" } };
    // The ICC header (128 bytes) and the text tags. Null for files that aren't ICC profiles.
    public static Icc Read(string f)
    {
        byte[] b; try { b = File.ReadAllBytes(f); } catch (Exception) { return null; } if (b.Length < 132 || Tag4(b, 36) != "acsp") return null;
        string c; var p = new Icc { File = f, Size = b.Length, Cmm = Tag4(b, 4), Version = b[8] + "." + (b[9] >> 4) + "." + (b[9] & 15), Class = Classes.TryGetValue(Tag4(b, 12), out c) ? c : Tag4(b, 12), Space = Tag4(b, 16), Pcs = Tag4(b, 20), Maker = Tag4(b, 48), Name = Path.GetFileNameWithoutExtension(f) };
        try { p.Made = new DateTime((b[24] << 8) | b[25], (b[26] << 8) | b[27], (b[28] << 8) | b[29], (b[30] << 8) | b[31], (b[32] << 8) | b[33], (b[34] << 8) | b[35]); } catch (ArgumentException) { }
        if (U32(b, 0) != b.Length) p.Bad = "The header says " + U32(b, 0) + " bytes, the file has " + b.Length + ".";
        uint n = U32(b, 128); for (int i = 0; i < n && 132 + i * 12 + 12 <= b.Length; i++)
        {
            int at = 132 + i * 12; var sig = Tag4(b, at); int off = (int)U32(b, at + 4), len = (int)U32(b, at + 8); if (off < 0 || len < 12 || off + len > b.Length) { p.Bad = "Tag '" + sig + "' lies outside the file."; continue; } var t = Text(b, off, len);
            if (sig == "rXYZ" || sig == "gXYZ" || sig == "bXYZ" || sig == "wtpt") p.Prim[sig] = new[] { S15(b, off + 8), S15(b, off + 12), S15(b, off + 16) }; p.Tags.Add(sig); if (sig == "desc" && t != "") p.Name = t; else if (sig == "cprt") p.Copyright = t;
        }
        return p;
    }
    // 'desc' (v2), 'mluc' (v4) or 'text' tags.
    static string Text(byte[] b, int o, int len)
    {
        var k = Tag4(b, o);
        if (k == "desc") { int n = (int)U32(b, o + 8); return n > 0 && o + 12 + n <= b.Length ? Encoding.ASCII.GetString(b, o + 12, n).TrimEnd('\0') : ""; }
        if (k == "text") return Encoding.ASCII.GetString(b, o + 8, len - 8).TrimEnd('\0');
        if (k == "mluc" && len >= 28) { int sz = (int)U32(b, o + 20), off = (int)U32(b, o + 24); return o + off + sz <= b.Length ? Encoding.BigEndianUnicode.GetString(b, o + off, sz).TrimEnd('\0') : ""; }
        return "";
    }

    // ---- Profile First Aid
    static string Verify(List<Icc> all)
    {
        var b = new StringBuilder("Checking " + all.Count + " profiles…\r\n\r\n"); int bad = 0; foreach (var p in all) { var e = new List<string>(); if (p.Bad != null) e.Add(p.Bad); foreach (var t in new[] { "desc", "cprt", "wtpt" }) if (!p.Tags.Contains(t) && p.Class != "Device Link") e.Add("Required tag '" + t + "' is missing."); if (e.Count == 0) continue; bad++; b.Append(p.File + "\r\n"); foreach (var x in e) b.Append("    " + x + "\r\n"); } b.Append(bad == 0 ? "All profiles are in order.\r\n" : "\r\n" + bad + (bad == 1 ? " profile has" : " profiles have") + " something out of the ordinary.\r\n"); return b + "Verification done at " + DateTime.Now.ToString("HH:mm:ss") + ".";
    }
    void Aid()
    {
        var d = new DockPanel { Margin = new Thickness(20, 14, 20, 18) }; var h = U.T("Verify looks at every installed ColorSync profile and lists what is wrong with it. Repair opens Windows' Color Management, where a profile can be replaced or put back to the way it was.", 12, false, "Text2", true); h.Margin = new Thickness(0, 0, 0, 12); DockPanel.SetDock(h, System.Windows.Controls.Dock.Top); d.Children.Add(h); var bs = U.Right(U.Btn("Repair…", () => U.Open("colorcpl.exe")), U.Btn("Verify", () => { U.Async(Load, r => { all = r; report = Verify(r); if (tab == 0) Aid(); }, e => Tell("The profiles can't be read", e.Message)); }, true)); bs.Margin = new Thickness(0, 12, 0, 0); DockPanel.SetDock(bs, System.Windows.Controls.Dock.Bottom); d.Children.Add(bs); var t = K.Plain(report, "Report", 12); t.IsReadOnly = true; t.AcceptsReturn = true; t.TextWrapping = TextWrapping.Wrap; t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new Thickness(10); d.Children.Add(U.Dyn(new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = new ScrollViewer { Style = (Style)U.Res["Over"], Content = t } }, Border.BorderBrushProperty, "Track")); body.Content = d;
    }
    // ---- Profiles
    void Profiles()
    {
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var side = new ListBox { Style = (Style)U.Res["Side"], Margin = new Thickness(0, 8, 0, 0) }; g.Children.Add(U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = side }, Border.BorderBrushProperty, "Line")); var right = new ContentControl(); Grid.SetColumn(right, 1); g.Children.Add(right); ListBoxItem pick = null;
        foreach (var k in all.GroupBy(p => p.Class).OrderBy(k => k.Key)) { var n = k.Key; var hd = new StackPanel { Orientation = Orientation.Horizontal }; hd.Children.Add(K.Bare(new Border { Width = 18, Background = Brushes.Transparent, Child = U.Icon(shut.Contains(n) ? 0xE76C : 0xE70D, 9) }, "Show or hide " + n, () => { if (!shut.Remove(n)) shut.Add(n); Profiles(); })); hd.Children.Add(U.T(n, 12.5, true)); side.Items.Add(new ListBoxItem { Content = hd, Height = 26, Focusable = false }); if (shut.Contains(n)) continue; foreach (var p in k) { var i = X.Plain(p.Name, p); ((FrameworkElement)i.Content).Margin = new Thickness(18, 0, 0, 0); i.ToolTip = p.Name; side.Items.Add(i); if (p == cur || pick == null || cur == null && p.Name.StartsWith("sRGB Color")) pick = i; } }
        side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (i != null && i.Tag is Icc) { cur = (Icc)i.Tag; right.Content = Card(cur); } }; if (pick == null) right.Content = X.Empty(all.Count == 0 ? "Reading profiles…" : "Pick a profile"); else side.SelectedItem = pick; body.Content = g;
    }
    FrameworkElement Card(Icc p)
    {
        var s = new StackPanel { Margin = new Thickness(20, 14, 20, 18) }; var h = U.T(p.Name, 15, true, "Text", true); s.Children.Add(h); var cl = U.T(p.Class + " profile", 12, false, "Text2"); cl.Margin = new Thickness(0, 2, 0, 10); s.Children.Add(cl); Action<string, string> row = (a, b) => { if (string.IsNullOrEmpty(b)) return; var d = new DockPanel { Margin = new Thickness(0, 0, 0, 5) }; var l = U.T(a + ":", 12, false, "Text2"); l.Width = 96; l.VerticalAlignment = VerticalAlignment.Top; l.TextAlignment = TextAlignment.Right; l.Margin = new Thickness(0, 0, 9, 0); d.Children.Add(l); d.Children.Add(U.T(b, 12, false, "Text", true)); s.Children.Add(d); };
        row("Path", p.File); row("Class", p.Class); row("Space", p.Space); row("PCS", p.Pcs); row("Version", p.Version); row("Created", p.Made == null ? "" : p.Made.Value.ToString("d MMM yyyy", K.En)); row("Size", p.Size.ToString("#,0", K.Loc) + " bytes"); row("CMM", p.Cmm); row("Manufacturer", p.Maker); row("Copyright", p.Copyright);
        if (p.Prim.ContainsKey("rXYZ") && p.Prim.ContainsKey("gXYZ") && p.Prim.ContainsKey("bXYZ")) { var t = U.T("Lab Plot", 12, true); t.Margin = new Thickness(0, 10, 0, 6); s.Children.Add(t); s.Children.Add(Solid(p)); var n = U.T("Drag to turn, scroll to zoom.", 11, false, "Text2"); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(n); } var bs = U.Buttons(U.Btn("Show in Finder", () => U.Open("explorer.exe", "/select,\"" + p.File + "\"")), U.Btn("Assign to a Device…", () => U.Open("colorcpl.exe"))); bs.Margin = new Thickness(0, 14, 0, 0); s.Children.Add(bs); return X.Scroll(s);
    }
    // Every color the profile can make, as a solid in Lab: a, b across and L upwards. Each side of the RGB cube becomes a curved patch.
    static FrameworkElement Solid(Icc p)
    {
        const int N = 14; double[] r = p.Prim["rXYZ"], gg = p.Prim["gXYZ"], b = p.Prim["bXYZ"]; Func<double, double> lin = v => Math.Pow(v, 2.2); Func<double, double> f = t => t > .008856452 ? Math.Pow(t, 1 / 3.0) : t / .128418549 + 4 / 29.0; Func<double, double, double, Point3D> at = (x, y, z) => { double a = lin(x), c = lin(y), d = lin(z), X_ = f((r[0] * a + gg[0] * c + b[0] * d) / .9642), Y_ = f(r[1] * a + gg[1] * c + b[1] * d), Z_ = f((r[2] * a + gg[2] * c + b[2] * d) / .8249); return new Point3D(5 * (X_ - Y_), 1.16 * Y_ - .16 - .5, -2 * (Y_ - Z_)); }; var m = new Model3DGroup(); m.Children.Add(new AmbientLight(Colors.White));
        for (int side = 0; side < 6; side++)
        {
            var g = new MeshGeometry3D(); var px = new byte[(N + 1) * (N + 1) * 4]; for (int i = 0; i <= N; i++) for (int j = 0; j <= N; j++) { double u = (double)i / N, v = (double)j / N, w = side % 2; double[] c = side < 2 ? new[] { w, u, v } : side < 4 ? new[] { u, w, v } : new[] { u, v, w }; g.Positions.Add(at(c[0], c[1], c[2])); g.TextureCoordinates.Add(new Point((i + .5) / (N + 1), (j + .5) / (N + 1))); int o = (j * (N + 1) + i) * 4; px[o] = (byte)(c[2] * 255); px[o + 1] = (byte)(c[1] * 255); px[o + 2] = (byte)(c[0] * 255); px[o + 3] = 255; }
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) { int q = i * (N + 1) + j; foreach (var k in new[] { q, q + 1, q + N + 1, q + 1, q + N + 2, q + N + 1 }) g.TriangleIndices.Add(k); } g.Positions.Freeze(); var br = new ImageBrush(BitmapSource.Create(N + 1, N + 1, 96, 96, PixelFormats.Bgra32, null, px, (N + 1) * 4)) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1) }; var mt = new EmissiveMaterial(br); var all_ = new MaterialGroup(); all_.Children.Add(new DiffuseMaterial(Brushes.Black)); all_.Children.Add(mt); m.Children.Add(new GeometryModel3D(g, all_) { BackMaterial = all_ });
        }
        var ln = new DiffuseMaterial(U.B(0x9A9A9F)); Action<Vector3D> axis = v => { var g = new MeshGeometry3D(); var e = v.X != 0 ? new Vector3D(0, .006, 0) : new Vector3D(.006, 0, 0); var e2 = Vector3D.CrossProduct(v, e); e2.Normalize(); e2 *= .006; foreach (var q in new[] { -v, v }) foreach (var z in new[] { e, e2, -e, -e2 }) g.Positions.Add(new Point3D() + q + z); for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; foreach (var k in new[] { i, j, i + 4, j, j + 4, i + 4 }) g.TriangleIndices.Add(k); } m.Children.Add(new GeometryModel3D(g, ln) { BackMaterial = ln }); }; axis(new Vector3D(1.3, 0, 0)); axis(new Vector3D(0, .8, 0)); axis(new Vector3D(0, 0, 1.3));
        var ay = new AxisAngleRotation3D(new Vector3D(0, 1, 0), -25); var ax = new AxisAngleRotation3D(new Vector3D(1, 0, 0), 18); var tr = new Transform3DGroup(); tr.Children.Add(new RotateTransform3D(ay)); tr.Children.Add(new RotateTransform3D(ax)); var cam = new PerspectiveCamera(new Point3D(0, 0, 4.4), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 36); var vp = new Viewport3D { Camera = cam }; vp.Children.Add(new ModelVisual3D { Content = m, Transform = tr }); var box = U.Dyn(new Border { Height = 250, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), ClipToBounds = true, Child = vp, Background = U.B(0xD9D9DC), Cursor = Cursors.Hand }, Border.BorderBrushProperty, "Track");
        Point? from = null; box.MouseLeftButtonDown += (s, e) => { from = e.GetPosition(box); box.CaptureMouse(); e.Handled = true; }; box.MouseLeftButtonUp += (s, e) => { from = null; box.ReleaseMouseCapture(); }; box.MouseMove += (s, e) => { if (from == null) return; var q = e.GetPosition(box); ay.Angle += (q.X - from.Value.X) * .6; ax.Angle = Math.Max(-89, Math.Min(89, ax.Angle + (q.Y - from.Value.Y) * .6)); from = q; }; box.MouseWheel += (s, e) => { cam.Position = new Point3D(0, 0, Math.Max(2.2, Math.Min(9, cam.Position.Z * (e.Delta > 0 ? .9 : 1.1)))); e.Handled = true; }; return box;
    }
    // ---- Devices
    static List<string[]> Attached()
    {
        var o = new List<string[]>(); int n = 0; foreach (var s in System.Windows.Forms.Screen.AllScreens) { n++; var dc = CreateDCW(null, s.DeviceName, null, IntPtr.Zero); string f = ""; if (dc != IntPtr.Zero) { int z = 512; var b = new StringBuilder(z); if (GetICMProfileW(dc, ref z, b)) f = b.ToString(); DeleteDC(dc); } o.Add(new[] { "Displays", s.Primary ? "Built-in Display" : "Display " + n, f, s.Bounds.Width + " × " + s.Bounds.Height }); }
        foreach (var c in X.Wmi("SELECT Name FROM Win32_PnPEntity WHERE PNPClass = 'Camera'")) o.Add(new[] { "Cameras", X.Get(c, "Name"), "", "" }); foreach (var c in X.Wmi("SELECT Name, DriverName FROM Win32_Printer")) o.Add(new[] { "Printers", X.Get(c, "Name"), "", X.Get(c, "DriverName") }); foreach (var c in X.Wmi("SELECT Name FROM Win32_PnPEntity WHERE PNPClass = 'Image'")) o.Add(new[] { "Scanners", X.Get(c, "Name"), "", "" }); return o;
    }
    void Devices()
    {
        body.Content = X.Empty("Looking for devices…"); U.Async(Attached, ds =>
        {
            if (tab != 2) return; var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var side = new ListBox { Style = (Style)U.Res["Side"], Margin = new Thickness(0, 8, 0, 0) }; g.Children.Add(U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = side }, Border.BorderBrushProperty, "Line")); var right = new ContentControl(); Grid.SetColumn(right, 1); g.Children.Add(right); foreach (var k in ds.GroupBy(d => d[0])) { side.Items.Add(SideHead(k.Key)); foreach (var d in k) side.Items.Add(SideRow(k.Key == "Displays" ? 0xE7F4 : k.Key == "Cameras" ? 0xE722 : k.Key == "Printers" ? 0xE749 : 0xE8FE, d[1], d)); }
            side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (i == null || !(i.Tag is string[])) return; var d = (string[])i.Tag; var p = new StackPanel { Margin = new Thickness(20, 14, 20, 18) }; p.Children.Add(U.T(d[1], 15, true, "Text", true)); var k = U.T("Registered device", 12, false, "Text2"); k.Margin = new Thickness(0, 2, 0, 12); p.Children.Add(k); var name = d[2] == "" ? "" : (all.FirstOrDefault(x => string.Equals(x.File, d[2], StringComparison.OrdinalIgnoreCase)) ?? new Icc { Name = Path.GetFileName(d[2]) }).Name; p.Children.Add(X.Info("Current Profile", name == "" ? "Set by the driver" : name, "File", d[2] == "" ? "" : Path.GetFileName(d[2]), d[0] == "Displays" ? "Resolution" : "Driver", d[3])); var bs = new List<UIElement>(); if (d[0] == "Displays") bs.Add(U.Btn("Calibrate…", () => U.Open("dccw.exe"))); bs.Add(U.Btn("Change Profile…", () => U.Open("colorcpl.exe"))); p.Children.Add(U.Buttons(bs.ToArray())); right.Content = X.Scroll(p); }; side.SelectedItem = side.Items.OfType<ListBoxItem>().FirstOrDefault(i => i.Tag != null); body.Content = g;
        }, e => { if (tab == 2) body.Content = X.Empty("The devices can't be read: " + e.Message); });
    }
    // ---- Filters: what Quartz filters do to a picture
    static readonly string[] Names = { "Black & White", "Blue Tone", "Gray Tone", "Sepia Tone", "Lightness Decrease", "Lightness Increase", "Reduce File Size", "Create Generic PDFX-3 Document" }; int filter = 3; byte[] pic; int pw, ph; string from_;
    public static void Tint(byte[] p, int f)
    {
        for (int i = 0; i + 3 < p.Length; i += 4) { double b = p[i], g = p[i + 1], r = p[i + 2], y = .299 * r + .587 * g + .114 * b; if (f == 0) r = g = b = y > 127 ? 255 : 0; else if (f == 1) { r = y * .72; g = y * .86; b = 40 + y * .85; } else if (f == 2) r = g = b = y; else if (f == 3) { r = 24 + y * .92; g = 12 + y * .82; b = y * .66; } else if (f == 4) { r *= .72; g *= .72; b *= .72; } else if (f == 5) { r = 255 - (255 - r) * .72; g = 255 - (255 - g) * .72; b = 255 - (255 - b) * .72; } p[i] = (byte)Math.Max(0, Math.Min(255, b)); p[i + 1] = (byte)Math.Max(0, Math.Min(255, g)); p[i + 2] = (byte)Math.Max(0, Math.Min(255, r)); }
    }
    void Take(BitmapSource s) { var c = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); pw = c.PixelWidth; ph = c.PixelHeight; pic = new byte[pw * ph * 4]; c.CopyPixels(pic, pw * 4, 0); }
    void Filters()
    {
        if (pic == null) { var px = new byte[320 * 200 * 4]; for (int y = 0; y < 200; y++) for (int x = 0; x < 320; x++) { var c = Tone.FromLab(100 - y * .45, 70 * Math.Cos(x / 51.0), 70 * Math.Sin(x / 51.0)); int o = (y * 320 + x) * 4; px[o] = c.B; px[o + 1] = c.G; px[o + 2] = c.R; px[o + 3] = 255; } pic = px; pw = 320; ph = 200; }
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var side = new ListBox { Style = (Style)U.Res["Side"], Margin = new Thickness(0, 8, 0, 0) }; g.Children.Add(U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = side }, Border.BorderBrushProperty, "Line")); for (int i = 0; i < 7; i++) side.Items.Add(SideRow(0xE16E, Names[i], i)); var img = new Image { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly }; Action show = () => { var q = (byte[])pic.Clone(); if (filter < 6) Tint(q, filter); img.Source = BitmapSource.Create(pw, ph, 96, 96, PixelFormats.Bgra32, null, q, pw * 4); }; side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (i != null) { filter = (int)i.Tag; show(); } }; side.SelectedIndex = filter; var d = new DockPanel { Margin = new Thickness(20, 16, 20, 18) }; var bs = U.Right(U.Btn("Open Image…", () => { var o = new Microsoft.Win32.OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif" }; if (o.ShowDialog(this) != true) return; try { Take(Files.Load(o.FileName)); from_ = o.FileName; show(); } catch (Exception e) { Tell("The picture can't be opened", e.Message); } }), U.Btn("Save As…", () => { var o = new Microsoft.Win32.SaveFileDialog { FileName = (from_ == null ? "Picture" : Path.GetFileNameWithoutExtension(from_)) + " " + Names[filter], Filter = "JPEG|*.jpg|PNG|*.png", FilterIndex = filter == 6 ? 1 : 2 }; if (o.ShowDialog(this) != true) return; try { var q = (BitmapSource)img.Source; BitmapEncoder en = o.FilterIndex == 1 ? new JpegBitmapEncoder { QualityLevel = filter == 6 ? 40 : 92 } : (BitmapEncoder)new PngBitmapEncoder(); en.Frames.Add(BitmapFrame.Create(q)); using (var f = File.Create(o.FileName)) en.Save(f); } catch (Exception e) { Tell("The picture can't be saved", e.Message); } }, true)); bs.Margin = new Thickness(0, 14, 0, 0); DockPanel.SetDock(bs, System.Windows.Controls.Dock.Bottom); d.Children.Add(bs); d.Children.Add(img); Grid.SetColumn(d, 1); g.Children.Add(d); body.Content = g;
    }
    // ---- Calculator
    static readonly string[] Kinds = { "RGB (sRGB)", "RGB (Display P3)", "RGB (Adobe RGB)", "CMYK (generic)", "XYZ (D65)", "Lab (D65)", "Gray" }; Color made = Color.FromRgb(0x33, 0x99, 0xE6); int kindA = 0, kindB = 5;
    public static string[][] Parts(Color c, int k)
    {
        Func<double, string> t = v => v.ToString("0.0000", K.En); Func<string, double[], string[][]> z = (n, v) => v.Select((x, i) => new[] { n.Split(' ')[i], t(x) }).ToArray(); if (k == 1) return z("R G B", Tone.P3(c)); if (k == 2) return z("R G B", Tone.Adobe(c)); if (k == 3) { double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, m = 1 - Math.Max(r, Math.Max(g, b)), d = m >= 1 ? 1 : 1 - m; return z("C M Y K", new[] { (1 - r - m) / d, (1 - g - m) / d, (1 - b - m) / d, m }); } if (k == 4) return z("X Y Z", Tone.Xyz(c)); if (k == 5) return z("L a b", Tone.Lab(c)); if (k == 6) return z("Gray", new[] { Math.Max(0, Math.Min(1, (Tone.Lab(c)[0]) / 100)) }); return z("R G B", new[] { c.R / 255.0, c.G / 255.0, c.B / 255.0 });
    }
    void Calc()
    {
        var g = new Grid { Margin = new Thickness(24, 20, 24, 20) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) }); g.ColumnDefinitions.Add(new ColumnDefinition()); for (int s = 0; s < 2; s++) { bool left = s == 0; var p = new StackPanel(); p.Children.Add(U.Pop(Kinds, left ? kindA : kindB, i => { if (left) kindA = i; else kindB = i; Calc(); })); ((FrameworkElement)p.Children[0]).HorizontalAlignment = HorizontalAlignment.Stretch; p.Children.Add(U.Dyn(new Border { Height = 120, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Background = new SolidColorBrush(made), Margin = new Thickness(0, 14, 0, 16) }, Border.BorderBrushProperty, "Track")); var ps = Parts(made, left ? kindA : kindB); for (int i = 0; i < ps.Length; i++) { int k = i; var d = new DockPanel { Margin = new Thickness(0, 0, 0, 9) }; var l = U.T(ps[i][0], 12.5, true); l.Width = 36; d.Children.Add(l); var v = U.T(ps[i][1], 12.5); v.FontFamily = new FontFamily("Consolas"); v.Width = 70; v.TextAlignment = TextAlignment.Right; DockPanel.SetDock(v, System.Windows.Controls.Dock.Right); d.Children.Add(v); if (left && kindA == 0) { var sl = U.Range(0, 255, k == 0 ? made.R : k == 1 ? made.G : made.B, x => { var b = (byte)Math.Round(x); made = Color.FromRgb(k == 0 ? b : made.R, k == 1 ? b : made.G, k == 2 ? b : made.B); Dispatcher.BeginInvoke((Action)(() => { if (tab == 4 && Mouse.LeftButton == MouseButtonState.Released) Calc(); })); v.Text = (b / 255.0).ToString("0.0000", K.En); }, true, 100); sl.Width = double.NaN; sl.PreviewMouseLeftButtonUp += (o, e) => Dispatcher.BeginInvoke((Action)Calc, System.Windows.Threading.DispatcherPriority.Background); System.Windows.Automation.AutomationProperties.SetName(sl, ps[i][0]); d.Children.Add(sl); } else d.Children.Add(new Border()); p.Children.Add(d); } if (left) { var pk = U.Btn("Pick From Screen…", () => U.Open(Path.Combine(App.Dir, "Digital Color Meter.exe"))); pk.HorizontalAlignment = HorizontalAlignment.Left; var cl = U.Btn("Use Copied Color", () => { try { made = (Color)ColorConverter.ConvertFromString(Clipboard.GetText().Trim()); Calc(); } catch (Exception) { Tell("No color was copied", "Copy one like #3399E6 first, for example in Digital Color Meter."); } }); cl.HorizontalAlignment = HorizontalAlignment.Left; cl.Margin = new Thickness(0, 8, 0, 0); p.Children.Add(pk); p.Children.Add(cl); } Grid.SetColumn(p, left ? 0 : 2); g.Children.Add(p); } var ar = U.Icon(0xE72A, 20); ar.HorizontalAlignment = HorizontalAlignment.Center; ar.VerticalAlignment = VerticalAlignment.Top; ar.Margin = new Thickness(0, 92, 0, 0); Grid.SetColumn(ar, 1); g.Children.Add(ar); body.Content = X.Scroll(g);
    }

    public void Check(string dir)
    {
        all = Load(); K.Must(all.Count > 0, "profiles"); var p = all.FirstOrDefault(x => x.File.EndsWith("sRGB Color Space Profile.icm")); if (p != null) K.Must(p.Space == "RGB" && p.Name.Contains("sRGB") && Math.Abs(p.Prim["gXYZ"][1] - .717) < .02, "srgb"); report = Verify(all); K.Must(report.Contains("Verification done"), "verify"); Go_(1); App.Shot(dir + "/colorsync.png"); Go_(0); App.Shot(dir + "/colorsync-aid.png"); K.Must(Attached().Any(d => d[0] == "Displays"), "devices"); Go_(3); App.Shot(dir + "/colorsync-filters.png"); var q = new byte[] { 10, 200, 100, 255 }; Tint(q, 2); K.Must(q[0] == q[1] && q[1] == q[2], "gray"); Go_(4); K.Must(Parts(Colors.White, 5)[0][1].StartsWith("100") || Parts(Colors.White, 5)[0][1].StartsWith("99.99"), "white"); App.Shot(dir + "/colorsync-calc.png"); Go_(2); App.Shot(dir + "/colorsync-devices.png");
    }
}
