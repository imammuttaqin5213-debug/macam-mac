// Digital Color Meter: the colour under the pointer, enlarged, with its values.
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

[assembly: System.Reflection.AssemblyTitle("Digital Color Meter")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { U.LightTone = 0xF6F6F6; return App.Run(a, "Digital Color Meter", x => { var w = new MeterWin(); App.Win = w; return w; }, dir => ((MeterWin)App.Win).Check(dir)); }
}

static class Screen
{
    [StructLayout(LayoutKind.Sequential)] public struct P { public int X, Y; }
    [DllImport("user32")] public static extern bool GetCursorPos(out P p);
    // Pixels of the screen around (x, y), n by n, as BGRA.
    public static byte[] Around(int x, int y, int n)
    {
        using (var bm = new System.Drawing.Bitmap(n, n, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
        {
            using (var g = System.Drawing.Graphics.FromImage(bm)) g.CopyFromScreen(x - n / 2, y - n / 2, 0, 0, new System.Drawing.Size(n, n));
            var d = bm.LockBits(new System.Drawing.Rectangle(0, 0, n, n), System.Drawing.Imaging.ImageLockMode.ReadOnly, bm.PixelFormat); var b = new byte[n * n * 4];
            Marshal.Copy(d.Scan0, b, 0, b.Length); bm.UnlockBits(d); return b;
        }
    }
}

class MeterWin : MacWin
{
    const string RegKey = @"HKCU\Software\MacamMac"; const double Box = 150; static readonly string[] Spaces = { "Display native values", "Display in P3", "Display in sRGB", "Display in generic RGB", "Display in Adobe RGB", "Display in L*a*b*" }, Styles = { "Decimal", "Hexadecimal", "Percentage" };
    readonly Image zoom = new Image { Width = Box, Height = Box, Stretch = Stretch.Fill }; readonly Border swatch = new Border { Width = 86, Height = 80, BorderThickness = new Thickness(1) }, aim = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1.5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, halo = new Border { BorderBrush = Brushes.White, BorderThickness = new Thickness(1.5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; readonly TextBlock names = U.T("", 16), vals = U.T("", 16), screen = U.T("", 12.5); readonly ComboBox space; int style, size = 1, lockX = int.MinValue, lockY = int.MinValue; bool locked; Color cur; Screen.P at;

    public MeterWin() : base("Digital Color Meter", "colormeter.png", 430, 270, 0)
    {
        App.Win = this; Plain(); Fix(430 + 2 * Edge, 262 + 2 * Edge); Topmost = !App.Testing; RenderOptions.SetBitmapScalingMode(zoom, BitmapScalingMode.NearestNeighbor); if (!App.Testing) { style = Math.Max(0, Math.Min(2, Reg.Int(RegKey, "meterFormat", 0))); size = Math.Max(0, Math.Min(8, Reg.Int(RegKey, "meterAperture", 1))); }
        var ti = U.T("Digital Color Meter", 13, true); ti.HorizontalAlignment = HorizontalAlignment.Center; ti.VerticalAlignment = VerticalAlignment.Top; ti.Margin = new Thickness(-70, 15, 0, 6); TopBar.Children.Add(ti); Button more = null; more = Tool(0xE712, "View", () => K.Drop(more, View())); more.HorizontalAlignment = HorizontalAlignment.Right; more.VerticalAlignment = VerticalAlignment.Top; more.Margin = new Thickness(0, 10, 8, 0); TopBar.Children.Add(more);
        var g = new Grid { Margin = new Thickness(18, 6, 18, 14) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Box + 2) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var zb = U.Dyn(new Border { Width = Box + 2, Height = Box + 2, BorderThickness = new Thickness(1), Child = new Grid { Children = { zoom, halo, aim } } }, Border.BorderBrushProperty, "Track"); g.Children.Add(zb);
        var right = new StackPanel { Margin = new Thickness(18, 0, 0, 0) }; Grid.SetColumn(right, 1); g.Children.Add(right); space = U.Pop(Spaces, App.Testing ? 0 : Math.Max(0, Math.Min(5, Reg.Int(RegKey, "meterSpace", 0))), i => { if (!App.Testing) Reg.Set(RegKey, "meterSpace", i); Paint(); }); space.HorizontalAlignment = HorizontalAlignment.Stretch; System.Windows.Automation.AutomationProperties.SetName(space, "Color space"); space.Opacity = 0; space.Height = 28;
        // The pop-up of this app is a white box with a blue end; the real one lies on top of it, unseen.
        var picked = U.T(Spaces[space.SelectedIndex], 13); picked.Margin = new Thickness(11, 0, 30, 1); picked.VerticalAlignment = VerticalAlignment.Center; space.SelectionChanged += (s, e) => { if (space.SelectedIndex >= 0) picked.Text = Spaces[space.SelectedIndex]; }; var tip = new Border { Width = 21, Height = 22, CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 3, 0), Child = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,4L3.5,.5L7,4M0,8.5L3.5,12L7,8.5"), Stroke = Brushes.White, StrokeThickness = 1.7, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }; U.Dyn(tip, Border.BackgroundProperty, "Accent"); var face = U.Dyn(new Border { CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(1) }, Border.BackgroundProperty, "Card"); U.Dyn(face, Border.BorderBrushProperty, "Line"); space.IsKeyboardFocusWithinChanged += (s, e) => U.Dyn(face, Border.BorderBrushProperty, space.IsKeyboardFocusWithin ? "Accent" : "Line"); right.Children.Add(new Grid { Margin = new Thickness(0, 0, 0, 14), Children = { face, picked, tip, space } });
        U.Dyn(swatch, Border.BorderBrushProperty, "Track"); var sv = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 0) }; sv.Children.Add(swatch); foreach (var t in new[] { names, vals }) { t.LineHeight = 26; t.VerticalAlignment = VerticalAlignment.Center; sv.Children.Add(t); } names.Margin = new Thickness(20, 0, 0, 0); vals.Margin = new Thickness(10, 0, 0, 0); right.Children.Add(sv); screen.Margin = new Thickness(2, 13, 0, 0); right.Children.Add(screen);
        var sl = U.Range(0, 8, size, v => { size = (int)Math.Round(v); if (!App.Testing) Reg.Set(RegKey, "meterAperture", size); Aim(); }, true, Box - 6); sl.Margin = new Thickness(0, 12, 0, 0); System.Windows.Automation.AutomationProperties.SetName(sl, "Aperture size"); Grid.SetRow(sl, 1); g.Children.Add(sl); var ap = U.T("Aperture Size", 12.5); ap.Margin = new Thickness(20, 13, 0, 0); Grid.SetRow(ap, 1); Grid.SetColumn(ap, 1); g.Children.Add(ap); LeftSide.Children.Add(U.Dyn(new Border { Child = g }, Border.BackgroundProperty, "Win"));
        PreviewKeyDown += (s, e) => { bool c = (Keyboard.Modifiers & ModifierKeys.Control) != 0, sh = (Keyboard.Modifiers & ModifierKeys.Shift) != 0; if (!c) return; if (e.Key == Key.C && sh) Copy(true); else if (e.Key == Key.C) Copy(false); else if (e.Key == Key.L) Lock(3); else if (e.Key == Key.X) Lock(1); else if (e.Key == Key.Y) Lock(2); else return; e.Handled = true; }; Aim(); if (!App.Testing) K.Every(50, Sample);
    }
    ContextMenu View()
    {
        var m = new ContextMenu(); for (int i = 0; i < 3; i++) { int k = i; m.Items.Add(K.Item("Display Values as " + Styles[i], () => { style = k; if (!App.Testing) Reg.Set(RegKey, "meterFormat", k); Paint(); }, null, style == k)); } m.Items.Add(new Separator()); m.Items.Add(K.Item("Lock Horizontally", () => Lock(1), "Ctrl+X", lockX != int.MinValue)); m.Items.Add(K.Item("Lock Vertically", () => Lock(2), "Ctrl+Y", lockY != int.MinValue)); m.Items.Add(K.Item("Hold the Color", () => Lock(3), "Ctrl+L", locked)); m.Items.Add(new Separator()); m.Items.Add(K.Item("Copy Color as Text", () => Copy(false), "Ctrl+C")); m.Items.Add(K.Item("Copy Color as Image", () => Copy(true), "Ctrl+Shift+C")); m.Items.Add(new Separator()); m.Items.Add(K.Item("Float Above Other Windows", () => Topmost = !Topmost, null, Topmost)); return m;
    }
    void Lock(int what) { if (what == 1) lockX = lockX == int.MinValue ? at.X : int.MinValue; else if (what == 2) lockY = lockY == int.MinValue ? at.Y : int.MinValue; else locked = !locked; Paint(); }
    // The square in the middle is what gets averaged: 1, 3, 5 … pixels wide.
    int N { get { return Math.Max(31, (2 * size + 1) * 2 + 1); } }
    void Aim() { double w = Box / N * (2 * size + 1); aim.Width = aim.Height = Math.Max(9, w + 3); halo.Width = halo.Height = aim.Width + 3; if (last != null && last.Length == N * N * 4) Put(last); }
    byte[] last;
    void Sample()
    {
        if (locked || WindowState == WindowState.Minimized) return; Screen.P p; if (!Screen.GetCursorPos(out p)) return; if (lockX != int.MinValue) p.X = lockX; if (lockY != int.MinValue) p.Y = lockY; at = p;
        try { var s = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(p.X, p.Y)); screen.Text = s.Primary ? "Built-in Display" : "External Display"; screen.ToolTip = s.Bounds.Width + " × " + s.Bounds.Height + ", " + p.X + ", " + p.Y; var px = Screen.Around(p.X, p.Y, N); if (last != null && last.Length == px.Length && last.SequenceEqual(px)) return; Put(px); } catch (Exception) { }   // The secure desktop (UAC) can't be read; the next tick tries again.
    }
    void Put(byte[] px)
    {
        last = px; int n = N; zoom.Source = BitmapSource.Create(n, n, 96, 96, PixelFormats.Bgr32, null, px, n * 4); long r = 0, g = 0, b = 0; int k = 0; for (int y = n / 2 - size; y <= n / 2 + size; y++) for (int x = n / 2 - size; x <= n / 2 + size; x++) { int c = (y * n + x) * 4; b += px[c]; g += px[c + 1]; r += px[c + 2]; k++; } cur = Color.FromRgb((byte)((r + k / 2) / k), (byte)((g + k / 2) / k), (byte)((b + k / 2) / k)); Paint();
    }
    public static string[] Values(Color c, int space, int style)
    {
        if (space == 5) return Tone.Lab(c).Select(v => v.ToString("0.0", K.En)).ToArray(); var a = space == 1 ? Tone.P3(c) : space == 4 ? Tone.Adobe(c) : new[] { c.R / 255.0, c.G / 255.0, c.B / 255.0 }; return a.Select(v => style == 1 ? "0x" + ((int)Math.Round(v * 255)).ToString("X2") : style == 2 ? (v * 100).ToString("0.0", K.En) + "%" : ((int)Math.Round(v * 255)).ToString()).ToArray();
    }
    void Paint() { swatch.Background = new SolidColorBrush(cur); names.Text = space.SelectedIndex == 5 ? "L*:\na*:\nb*:" : "R:\nG:\nB:"; vals.Text = string.Join("\n", Values(cur, space.SelectedIndex, style)); swatch.Opacity = 1; swatch.ToolTip = locked ? "Held. Ctrl+L lets go." : null; }
    void Copy(bool image)
    {
        try { if (!image) { Clipboard.SetText(style == 1 && space.SelectedIndex != 5 ? "#" + string.Concat(Values(cur, space.SelectedIndex, 1)).Replace("0x", "") : string.Join(", ", Values(cur, space.SelectedIndex, style))); return; } var px = new byte[64 * 64 * 4]; for (int i = 0; i < px.Length; i += 4) { px[i] = cur.B; px[i + 1] = cur.G; px[i + 2] = cur.R; } Clipboard.SetImage(BitmapSource.Create(64, 64, 96, 96, PixelFormats.Bgr32, null, px, 256)); } catch (Exception e) { Tell("The color can't be copied", e.Message); }
    }

    public void Check(string dir)
    {
        var o = Color.FromRgb(255, 128, 0); K.Must(string.Join(",", Values(o, 0, 1)) == "0xFF,0x80,0x00", "hex"); var l = Tone.Lab(Colors.White); K.Must(Math.Abs(l[0] - 100) < .1 && Math.Abs(l[1]) < .1, "lab white"); K.Must(Tone.FromLab(Tone.Lab(o)[0], Tone.Lab(o)[1], Tone.Lab(o)[2]) == o, "lab and back"); K.Must(Values(Colors.White, 1, 0)[1] == "255" && Values(Colors.White, 4, 0)[2] == "255", "white in p3 and adobe"); K.Must(Screen.Around(10, 10, N).Length == N * N * 4, "screen read");
        var px = new byte[N * N * 4]; for (int i = 0; i < N * N; i++) { bool edge = i % N > N - 8; px[i * 4] = (byte)(edge ? 250 : 240); px[i * 4 + 1] = (byte)(edge ? 240 : 219); px[i * 4 + 2] = (byte)(edge ? 235 : 198); } screen.Text = "Built-in Display"; Put(px); K.Must(vals.Text == "198\n219\n240", "average: " + vals.Text); App.Shot(dir + "/colormeter.png");
    }
}
