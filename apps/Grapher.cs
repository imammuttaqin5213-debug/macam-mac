// Grapher: curves, regions, polar curves and surfaces from typed equations. Drag to move or turn, scroll to zoom.
using System;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

[assembly: System.Reflection.AssemblyTitle("Grapher")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Grapher", x => { var w = new GraphWin(); App.Win = w; return w; }, dir => ((GraphWin)App.Win).Check(dir)); }
}

// A formula, read once into a tree of steps. The values come in as x, y, z, r and t (the angle).
class Expr
{
    readonly string s; int p; public readonly HashSet<char> Uses = new HashSet<char>(); const string Vars = "xyzrt";
    Expr(string t) { s = t.Replace(" ", "").ToLowerInvariant().Replace("π", "pi").Replace("θ", "t").Replace("theta", "t").Replace("×", "*").Replace("·", "*").Replace("÷", "/").Replace("−", "-").Replace("²", "^2").Replace("³", "^3").Replace("√", "sqrt").Replace(",", "."); }
    public static Func<double[], double> Parse(string t, HashSet<char> uses = null)
    {
        var e = new Expr(t); if (e.s == "") throw new FormatException("Type an equation"); var r = e.Sum(); if (e.p < e.s.Length) throw new FormatException("Unexpected \"" + e.s[e.p] + "\""); if (uses != null) uses.UnionWith(e.Uses); return r;
    }
    bool Eat(char c) { if (p < s.Length && s[p] == c) { p++; return true; } return false; }
    Func<double[], double> Sum() { var a = Prod(); while (true) { var l = a; if (Eat('+')) { var b = Prod(); a = v => l(v) + b(v); } else if (Eat('-')) { var b = Prod(); a = v => l(v) - b(v); } else return a; } }
    Func<double[], double> Prod()
    {
        var a = Unary(); while (true)
        {
            var l = a; if (Eat('*')) { var b = Unary(); a = v => l(v) * b(v); } else if (Eat('/')) { var b = Unary(); a = v => l(v) / b(v); }
            else if (p < s.Length && (char.IsLetter(s[p]) || s[p] == '(')) { var b = Unary(); a = v => l(v) * b(v); }   // 2x, 3sin(x), (x+1)(x-1)
            else return a;
        }
    }
    Func<double[], double> Unary() { if (Eat('-')) { var a = Unary(); return v => -a(v); } if (Eat('+')) return Unary(); return Pow(); }
    Func<double[], double> Pow() { var a = Atom(); if (Eat('^')) { var b = Unary(); return v => Math.Pow(a(v), b(v)); } return a; }
    static readonly Dictionary<string, Func<double, double>> Fn = new Dictionary<string, Func<double, double>> { { "sin", Math.Sin }, { "cos", Math.Cos }, { "tan", Math.Tan }, { "sec", x => 1 / Math.Cos(x) }, { "csc", x => 1 / Math.Sin(x) }, { "cot", x => 1 / Math.Tan(x) }, { "asin", Math.Asin }, { "acos", Math.Acos }, { "atan", Math.Atan }, { "sqrt", Math.Sqrt }, { "abs", Math.Abs }, { "ln", Math.Log }, { "log", Math.Log10 }, { "exp", Math.Exp }, { "floor", Math.Floor }, { "ceil", Math.Ceiling }, { "round", Math.Round }, { "sign", x => double.IsNaN(x) ? x : Math.Sign(x) }, { "sinh", Math.Sinh }, { "cosh", Math.Cosh }, { "tanh", Math.Tanh } };
    static readonly string[] ByLength = Fn.Keys.OrderByDescending(k => k.Length).ToArray();
    Func<double[], double> Atom()
    {
        if (Eat('(')) { var a = Sum(); if (!Eat(')')) throw new FormatException("A bracket is missing"); return a; } if (Eat('|')) { var a = Sum(); if (!Eat('|')) throw new FormatException("A | is missing"); return v => Math.Abs(a(v)); }
        int st = p; if (p < s.Length && (char.IsDigit(s[p]) || s[p] == '.')) { while (p < s.Length && (char.IsDigit(s[p]) || s[p] == '.')) p++; double n; if (!double.TryParse(s.Substring(st, p - st), NumberStyles.Float, CultureInfo.InvariantCulture, out n)) throw new FormatException("Bad number"); return v => n; }
        var w = s.Substring(p); foreach (var k in ByLength) if (w.StartsWith(k, StringComparison.Ordinal)) { p += k.Length; var fn = Fn[k]; var a = Unary(); return v => fn(a(v)); }
        if (w.StartsWith("pi", StringComparison.Ordinal)) { p += 2; return v => Math.PI; } if (w != "" && w[0] == 'e') { p++; return v => Math.E; } int i = w == "" ? -1 : Vars.IndexOf(w[0]); if (i >= 0) { p++; Uses.Add(w[0]); return v => v[i]; }
        throw new FormatException(w == "" ? "The equation ends too soon" : char.IsLetter(w[0]) ? "Unknown word \"" + new string(w.TakeWhile(char.IsLetter).ToArray()) + "\"" : "Unexpected \"" + w[0] + "\"");
    }
}

// What a line of the list means: y = f(x), r = f(θ), z = f(x, y), or anything else that x and y must satisfy.
class Eq
{
    public string Text = ""; public bool On = true; public uint Color; public double Width = 2; public string Error = ""; public char Kind = ' '; public char Sign = '='; public Func<double[], double> F;
    public void Read()
    {
        Error = ""; F = null; Kind = ' '; if (Text.Trim() == "") return; try
        {
            var t = Text.Replace("≤", "<").Replace("≥", ">").Replace("<=", "<").Replace(">=", ">"); int k = t.IndexOfAny(new[] { '=', '<', '>' }); if (k < 0) { t = "y=" + t; k = 1; } Sign = t[k]; string l = t.Substring(0, k).Trim().ToLowerInvariant(), r = t.Substring(k + 1); var u = new HashSet<char>(); var b = Expr.Parse(r, u);
            if (Sign == '=' && l == "y" && !u.Overlaps("yzrt")) { Kind = 'y'; F = b; } else if (Sign == '=' && l == "r" && !u.Overlaps("xyzr")) { Kind = 'r'; F = b; } else if (Sign == '=' && l == "z" && !u.Overlaps("zrt")) { Kind = 'z'; F = b; } else { var a = Expr.Parse(l, u); if (u.Contains('z')) throw new FormatException("Write a surface as z = …"); Kind = 'i'; F = v => a(v) - b(v); }
        }
        catch (FormatException e) { Error = e.Message; }
    }
    public double At(double x) { return F(new[] { x, 0, 0, 0, x }); }
}

class GraphWin : MacWin
{
    static readonly uint[] Pens = { 0x0A60FF, 0xE0322B, 0x1E9E3E, 0xF08A00, 0x9A3FD0, 0x00A0B4 }; static readonly string[][] Examples = { new[] { "Sine", "y = sin(x)" }, new[] { "Parabola", "y = x^2/4 - 2" }, new[] { "Circle", "x^2 + y^2 = 9" }, new[] { "Hyperbola", "x^2 - y^2 = 1" }, new[] { "Inequality", "y > x^2 - 3" }, new[] { "Rose (Polar)", "r = 4cos(3t)" }, new[] { "Spiral (Polar)", "r = t/3" }, new[] { "Surface", "z = sin(x)cos(y)" }, new[] { "Saddle", "z = (x^2 - y^2)/8" }, new[] { "Ripple", "z = 3sin(sqrt(x^2+y^2))/(1+sqrt(x^2+y^2)/2)" } };
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly Plot plot = new Plot(); readonly Space space = new Space(); readonly Border hold = new Border(), tabs = new Border { VerticalAlignment = VerticalAlignment.Center }, insp = new Border { Width = 236 }; readonly TextBox line = new TextBox(); readonly TextBlock err = U.T("", 11.5); readonly Grid lead = new Grid { Margin = new Thickness(16, 9, 14, 7), Height = 34 }; readonly TextBlock title = U.T("Untitled", 14, true); readonly List<Eq> eqs = new List<Eq>(); Eq cur; bool three, filling;

    public GraphWin() : base("Grapher", "grapher.png", 1060, 680, 230)
    {
        App.Win = this; MinWidth = 820; MinHeight = 500; var tg = Caps(Tool(SideSign, "Show or hide the equation list", () => ToggleSide(lead))); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg);
        title.HorizontalAlignment = HorizontalAlignment.Left; lead.Children.Add(title); tabs.HorizontalAlignment = HorizontalAlignment.Center; lead.Children.Add(tabs); Button sh = null, eqm = null; sh = Tool(ShareSign, "Export or copy", () => K.Drop(sh, K.Menu(K.Item("Export as Image…", Export), K.Item("Copy Graph", () => { try { Clipboard.SetImage(Picture()); } catch (Exception e) { Tell("The graph can't be copied", e.Message); } })))); eqm = Tool("M11.5,3H4.5L9,8L4.5,13H11.5", "Equation: evaluate, integrate, derive", () => K.Drop(eqm, Tools()));
        var bs = Caps(Tool(0xE71F, "Zoom out (Ctrl+-)", () => Zoom(1.25)), Tool(0xE8A3, "Zoom in (Ctrl++)", () => Zoom(.8)), Tool(0xE80F, "Standard view (Ctrl+0)", Home, 13), eqm, sh, Tool("M8,1.8A6.2,6.2,0,1,0,8,14.2A6.2,6.2,0,1,0,8,1.8ZM8,7.2V11.2M8,4.9V5", "Inspector (Ctrl+I)", () => { insp.Visibility = insp.IsVisible ? Visibility.Collapsed : Visibility.Visible; Inspect(); })); bs.HorizontalAlignment = HorizontalAlignment.Right; lead.Children.Add(bs); DockPanel.SetDock(lead, System.Windows.Controls.Dock.Top); RightSide.Children.Insert(0, lead);
        line.Style = null; line.BorderThickness = new Thickness(0); line.Background = Brushes.Transparent; line.FontFamily = new FontFamily("Cambria Math, Cambria"); line.FontSize = 19; line.VerticalContentAlignment = VerticalAlignment.Center; U.Dyn(line, Control.ForegroundProperty, "Text"); U.Dyn(line, System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "Text"); System.Windows.Automation.AutomationProperties.SetName(line, "Equation"); err.Foreground = U.B(0xE0322B); err.VerticalAlignment = VerticalAlignment.Center; err.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(err, System.Windows.Controls.Dock.Right); var ld = new DockPanel(); ld.Children.Add(err); ld.Children.Add(line); var lb = U.Dyn(new Border { Height = 44, BorderThickness = new Thickness(0, 1, 0, 1), Padding = new Thickness(14, 0, 14, 0), Child = ld }, Border.BorderBrushProperty, "Line"); DockPanel.SetDock(lb, System.Windows.Controls.Dock.Top); RightSide.Children.Add(lb); insp.Visibility = Visibility.Collapsed; insp.BorderThickness = new Thickness(1, 0, 0, 0); U.Dyn(insp, Border.BorderBrushProperty, "Line"); DockPanel.SetDock(insp, System.Windows.Controls.Dock.Right); RightSide.Children.Add(insp); RightSide.Children.Add(hold);
        var hd = U.T("Equation List", 11, true, "Text2"); hd.Margin = new Thickness(18, 4, 0, 4); DockPanel.SetDock(hd, System.Windows.Controls.Dock.Top); LeftSide.Children.Add(hd); Button add = null; add = Tool(0xE710, "Add", () => K.Drop(add, K.Menu(new object[] { K.Item("New Equation", () => Add(new Eq { Text = three ? "z = " : "y = " }), "Ctrl+N"), new Separator(), new MenuItem { Header = "New Equation from Template", IsEnabled = false } }.Concat(Examples.Select(x => (object)K.Item(x[0], () => Add(new Eq { Text = x[1] })))).ToArray())), 12); var rem = Tool(0xE738, "Remove the selected equation", Remove, 12); var low = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 2, 0, 8) }; low.Children.Add(add); low.Children.Add(rem); DockPanel.SetDock(low, System.Windows.Controls.Dock.Bottom); LeftSide.Children.Add(low); LeftSide.Children.Add(side);
        side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (i == null || filling) return; cur = (Eq)i.Tag; Fill(); }; line.TextChanged += (s, e) => { if (filling || cur == null) return; cur.Text = line.Text; cur.Read(); err.Text = cur.Error; Label(); if (cur.Kind == 'z' && !three) Mode(true); else if (cur.Kind != 'z' && cur.Kind != ' ' && three) Mode(false); else Draw(); };
        var saved = App.Testing ? new List<string[]>() : Store.Read("grapher.txt").ToList(); foreach (var r in saved) { double wd; eqs.Add(new Eq { Text = r[0], On = r.Length < 2 || r[1] != "0", Color = r.Length > 2 ? Convert.ToUInt32(r[2], 16) : Pens[eqs.Count % Pens.Length], Width = r.Length > 3 && double.TryParse(r[3], NumberStyles.Float, CultureInfo.InvariantCulture, out wd) ? wd : 2 }); } if (eqs.Count == 0) eqs.Add(new Eq { Text = "y = sin(x)", Color = Pens[0] }); foreach (var q in eqs) q.Read(); cur = eqs[0]; Mode(cur.Kind == 'z'); List(); plot.Moved = () => { if (insp.IsVisible) Inspect(); };
        Closing += (s, e) => { if (!App.Testing) Store.Write("grapher.txt", eqs.Where(q => q.Text.Trim() != "").Select(q => new[] { q.Text, q.On ? "1" : "0", q.Color.ToString("X6"), q.Width.ToString(CultureInfo.InvariantCulture) })); };
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; if (e.Key == Key.N) Add(new Eq { Text = three ? "z = " : "y = " }); else if (e.Key == Key.I) { insp.Visibility = insp.IsVisible ? Visibility.Collapsed : Visibility.Visible; Inspect(); } else if (e.Key == Key.OemPlus || e.Key == Key.Add) Zoom(.8); else if (e.Key == Key.OemMinus || e.Key == Key.Subtract) Zoom(1.25); else if (e.Key == Key.D0) Home(); else return; e.Handled = true; };
    }
    void Zoom(double k) { if (three) space.Zoom(k); else plot.Zoom(k); }
    void Home() { if (three) space.Reset(); else plot.Reset(); Inspect(); }
    void Mode(bool t) { three = t; tabs.Child = K.Tabs(new[] { "2D Graph", "3D Graph" }, t ? 1 : 0, i => { Mode(i == 1); if (three && !eqs.Any(q => q.Kind == 'z')) Add(new Eq { Text = "z = sin(x)cos(y)" }); }); hold.Child = t ? (UIElement)space : plot; Draw(); if (insp.IsVisible) Inspect(); }
    void Add(Eq q) { q.Color = Pens[eqs.Count % Pens.Length]; q.Read(); eqs.Add(q); cur = q; if (q.Kind == 'z' && !three) Mode(true); else if (q.Kind != 'z' && q.Kind != ' ' && three) Mode(false); List(); line.Focus(); line.CaretIndex = line.Text.Length; }
    void Remove() { if (cur == null) return; int i = eqs.IndexOf(cur); eqs.Remove(cur); cur = eqs.Count == 0 ? null : eqs[Math.Min(i, eqs.Count - 1)]; List(); }
    static string Pretty(string t) { return t.Replace("*", "·").Replace("sqrt", "√").Replace("pi", "π").Replace("^2", "²").Replace("^3", "³"); }
    void List()
    {
        filling = true; side.Items.Clear(); foreach (var q in eqs)
        {
            var e = q; var p = new DockPanel { Width = 184 }; var c = new CheckBox { IsChecked = q.On, VerticalAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(c, "Show " + q.Text); c.Click += (s, a) => { e.On = c.IsChecked == true; Draw(); }; p.Children.Add(c); var dot = new Border { Width = 14, Height = 3, CornerRadius = new CornerRadius(1.5), Background = U.B(q.Color), Margin = new Thickness(2, 1, 8, 0) }; p.Children.Add(dot); var t = U.T(Pretty(q.Text), 14.5); t.FontFamily = new FontFamily("Cambria Math, Cambria"); t.TextTrimming = TextTrimming.CharacterEllipsis; p.Children.Add(t); var i = new ListBoxItem { Content = p, Tag = q, Height = 32 }; System.Windows.Automation.AutomationProperties.SetName(i, q.Text); i.ContextMenu = K.Menu(K.Item("Duplicate", () => Add(new Eq { Text = e.Text, Width = e.Width })), K.Item("Delete", () => { cur = e; Remove(); })); side.Items.Add(i); if (q == cur) side.SelectedItem = i;
        }
        filling = false; Fill(); Draw();
    }
    void Label() { foreach (ListBoxItem i in side.Items) if (i.Tag == cur) ((TextBlock)((DockPanel)i.Content).Children[2]).Text = Pretty(cur.Text); }
    void Fill() { filling = true; line.IsEnabled = cur != null; line.Text = cur == null ? "" : cur.Text; err.Text = cur == null ? "" : cur.Error; filling = false; if (insp.IsVisible) Inspect(); }
    void Draw() { var on = eqs.Where(q => q.On && q.F != null).ToList(); if (three) space.Show(on.Where(q => q.Kind == 'z').ToList()); else { plot.Fs = on.Where(q => q.Kind != 'z').ToList(); plot.InvalidateVisual(); } }
    ContextMenu Tools()
    {
        bool f = cur != null && cur.Kind == 'y'; return K.Menu(K.Item("Evaluation…", () => { insp.Visibility = Visibility.Visible; Inspect(); }, null, false, f), K.Item("Integration…", () => { insp.Visibility = Visibility.Visible; Inspect(); }, null, false, f), new Separator(), K.Item("Create Derivative", () => Derive(true), null, false, f), K.Item("Create Integral", () => Derive(false), null, false, f));
    }
    // The new curve is worked out in numbers from the old one, so it always follows it.
    void Derive(bool der)
    {
        var o = cur; var q = new Eq { Text = (der ? "d/dx (" : "∫ (") + Body(o.Text) + ")" + (der ? "" : " dx"), Color = Pens[eqs.Count % Pens.Length], Kind = 'y' }; q.F = der ? (Func<double[], double>)(v => { double h = 1e-5 * Math.Max(1, Math.Abs(v[0])); return (o.At(v[0] + h) - o.At(v[0] - h)) / 2 / h; }) : v => Area(o, 0, v[0], 60); eqs.Add(q); cur = q; List(); err.Text = "";
    }
    static string Body(string t) { return t.Contains("=") ? t.Substring(t.IndexOf('=') + 1).Trim() : t; }
    // Simpson's rule.
    public static double Area(Eq q, double a, double b, int n) { double h = (b - a) / n, s = q.At(a) + q.At(b); for (int i = 1; i < n; i++) s += (i % 2 == 1 ? 4 : 2) * q.At(a + i * h); return s * h / 3; }
    static double Num(string t) { try { return Expr.Parse(t)(new double[5]); } catch (FormatException) { return double.NaN; } }
    static string Say(double v) { return double.IsNaN(v) ? "undefined" : v.ToString("0.######", K.En); }
    double px = 1, ia, ib = 3.14159;
    void Inspect()
    {
        if (!insp.IsVisible && !App.Testing) return; var s = new StackPanel { Margin = new Thickness(14, 12, 14, 14) }; Action<string> head = t => { var h = U.T(t, 12, true); h.Margin = new Thickness(0, s.Children.Count == 0 ? 0 : 16, 0, 8); s.Children.Add(h); }; Func<string, double, Action<double>, FrameworkElement> num = (n, v, set) => { var d = new DockPanel { Margin = new Thickness(0, 0, 0, 7) }; var l = U.T(n, 12, false, "Text2"); l.Width = 62; d.Children.Add(l); var b = K.Field(Say(v), n); b.FontSize = 12; Action go = () => { double w = Num(b.Text); if (!double.IsNaN(w)) set(w); }; b.LostKeyboardFocus += (o, e) => go(); b.KeyDown += (o, e) => { if (e.Key == Key.Enter) go(); }; d.Children.Add(b); return d; };
        if (cur != null) { head("Appearance"); var sw = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) }; foreach (var c in Pens.Concat(new uint[] { 0x1D1D1F, 0x8E8E93 })) { uint k = c; var b = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = U.B(c), Margin = new Thickness(0, 0, 2.5, 0), Child = c == cur.Color ? new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Background = Brushes.White } : null }; sw.Children.Add(K.Bare(b, "Color " + c.ToString("X6"), () => { cur.Color = k; List(); })); } s.Children.Add(sw); var wd = new DockPanel(); var wl = U.T("Line Width", 12, false, "Text2"); wl.Width = 70; wd.Children.Add(wl); wd.Children.Add(U.Range(1, 8, cur.Width, v => { cur.Width = v; Draw(); }, true, 130)); s.Children.Add(wd); }
        if (!three) { head("Axes"); var r = plot.View; s.Children.Add(num("x from", r.X, v => plot.Look(new Rect(new Point(v, r.Y), new Point(Math.Max(v + 1e-3, r.Right), r.Bottom))))); s.Children.Add(num("x to", r.Right, v => plot.Look(new Rect(new Point(r.X, r.Y), new Point(Math.Max(r.X + 1e-3, v), r.Bottom))))); var g = new CheckBox { Content = U.T("Show grid", 12), IsChecked = plot.Grid, Margin = new Thickness(0, 4, 0, 6) }; g.Click += (o, e) => { plot.Grid = g.IsChecked == true; plot.InvalidateVisual(); }; s.Children.Add(g); var pi = new CheckBox { Content = U.T("x in multiples of π", 12), IsChecked = plot.Pi }; pi.Click += (o, e) => { plot.Pi = pi.IsChecked == true; plot.InvalidateVisual(); }; s.Children.Add(pi); }
        if (cur != null && cur.Kind == 'y' && cur.F != null) { head("Evaluation"); s.Children.Add(num("x =", px, v => { px = v; Mark(); Inspect(); })); s.Children.Add(U.T("y = " + Say(cur.At(px)), 12.5)); var sl = U.T("Slope: " + Say((cur.At(px + 1e-5) - cur.At(px - 1e-5)) / 2e-5), 12, false, "Text2"); sl.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(sl); head("Integration"); s.Children.Add(num("From", ia, v => { ia = v; Mark(); Inspect(); })); s.Children.Add(num("To", ib, v => { ib = v; Mark(); Inspect(); })); s.Children.Add(U.T("Area = " + Say(Area(cur, ia, ib, 400)), 12.5)); Mark(); } else plot.Shade = null;
        insp.Child = X.Scroll(s);
    }
    void Mark() { plot.Shade = insp.IsVisible && cur != null && cur.Kind == 'y' ? cur : null; plot.From = ia; plot.To = ib; plot.PointX = px; plot.InvalidateVisual(); }
    BitmapSource Picture() { var e = three ? (FrameworkElement)space : plot; var b = new RenderTargetBitmap((int)(e.ActualWidth * 2), (int)(e.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32); var v = new DrawingVisual(); using (var c = v.RenderOpen()) { c.DrawRectangle(Brushes.White, null, new Rect(0, 0, e.ActualWidth, e.ActualHeight)); c.DrawRectangle(new VisualBrush(e), null, new Rect(0, 0, e.ActualWidth, e.ActualHeight)); } b.Render(v); b.Freeze(); return b; }
    void Export() { var d = new Microsoft.Win32.SaveFileDialog { FileName = "Graph.png", Filter = "PNG|*.png" }; if (d.ShowDialog(this) != true) return; try { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(Picture())); using (var f = File.Create(d.FileName)) e.Save(f); } catch (Exception e) { Tell("The graph can't be saved", e.Message); } }

    public void Check(string dir)
    {
        Func<string, double, double> at = (s, v) => { var q = new Eq { Text = s }; q.Read(); if (q.F == null) throw new Exception(s + ": " + q.Error); return q.At(v); };
        K.Must(at("2x+1", 3) == 7 && at("x^2", -3) == 9 && at("-x^2", 3) == -9 && Math.Abs(at("sin(pi/2)", 0) - 1) < 1e-12 && at("(x+1)(x-1)", 3) == 8 && at("y = 3", 0) == 3 && at("2^3^2", 0) == 512 && Math.Abs(at("2pi", 0) - 2 * Math.PI) < 1e-12 && Math.Abs(at("xsin(x)", 2) - 2 * Math.Sin(2)) < 1e-12 && Math.Abs(at("e^x", 1) - Math.E) < 1e-12 && at("|x|", -4) == 4, "parser");
        Func<string, char> kind = t => { var q = new Eq { Text = t }; q.Read(); return q.Error != "" ? '!' : q.Kind; }; K.Must(kind("x^2+y^2=9") == 'i' && kind("r = 2cos(3θ)") == 'r' && kind("z = xy") == 'z' && kind("y = sin(") == '!' && kind("y > x") == 'i' && kind("foo(x)") == '!', "kinds"); var ar = new Eq { Text = "x^2" }; ar.Read(); K.Must(Math.Abs(Area(ar, 0, 3, 60) - 9) < 1e-9, "area");
        Add(new Eq { Text = "x^2 + y^2 = 9" }); Add(new Eq { Text = "r = 4cos(3t)" }); Add(new Eq { Text = "y > x^2/3 + 3" }); cur = eqs[0]; List(); insp.Visibility = Visibility.Visible; Inspect(); App.Shot(dir + "/grapher.png"); Derive(true); K.Must(Math.Abs(cur.At(0) - 1) < 1e-6, "derivative"); insp.Visibility = Visibility.Collapsed; var sw = System.Diagnostics.Stopwatch.StartNew(); Add(new Eq { Text = Examples[9][1] }); K.Must(three && sw.ElapsedMilliseconds < 1500, "surface " + sw.ElapsedMilliseconds); App.Shot(dir + "/grapher-3d.png"); K.Must(Picture().PixelWidth > 100, "export");
    }
}

class Plot : FrameworkElement
{
    public List<Eq> Fs = new List<Eq>(); public bool Grid = true, Pi; public Eq Shade; public double From, To, PointX; public Action Moved; double cx, cy, unit = 46; Point? drag; Point? mouse;
    public Plot() { ClipToBounds = true; Cursor = Cursors.Cross; }
    public Rect View { get { double w = ActualWidth / unit, h = ActualHeight / unit; return new Rect(cx - w / 2, cy - h / 2, w, h); } }
    public void Look(Rect r) { cx = r.X + r.Width / 2; unit = Math.Max(1e-3, Math.Min(1e6, ActualWidth / r.Width)); Redo(); }
    void Redo() { InvalidateVisual(); if (Moved != null) Moved(); }
    public void Reset() { cx = cy = 0; unit = 46; Redo(); }
    public void Zoom(double k) { unit = Math.Max(1e-3, Math.Min(1e6, unit / k)); Redo(); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { drag = e.GetPosition(this); CaptureMouse(); Cursor = Cursors.ScrollAll; }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (drag == null) return; drag = null; ReleaseMouseCapture(); Cursor = Cursors.Cross; if (Moved != null) Moved(); }
    protected override void OnMouseMove(MouseEventArgs e) { var p = e.GetPosition(this); mouse = p; if (drag != null) { cx -= (p.X - drag.Value.X) / unit; cy += (p.Y - drag.Value.Y) / unit; drag = p; } InvalidateVisual(); }
    protected override void OnMouseLeave(MouseEventArgs e) { mouse = null; InvalidateVisual(); }
    // The point under the pointer stays where it is.
    protected override void OnMouseWheel(MouseWheelEventArgs e) { var p = e.GetPosition(this); double x = cx + (p.X - ActualWidth / 2) / unit, y = cy - (p.Y - ActualHeight / 2) / unit; unit = Math.Max(1e-3, Math.Min(1e6, unit * (e.Delta > 0 ? 1.15 : 1 / 1.15))); cx = x - (p.X - ActualWidth / 2) / unit; cy = y + (p.Y - ActualHeight / 2) / unit; Redo(); e.Handled = true; }
    protected override void OnRender(DrawingContext g)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 10 || h < 10) return; var text = (Brush)FindResource("Text"); var soft = (Brush)FindResource("Text2"); g.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); Func<double, double> sx = x => w / 2 + (x - cx) * unit, sy = y => h / 2 - (y - cy) * unit;
        double step = Math.Pow(10, Math.Floor(Math.Log10(80 / unit))); if (step * unit < 30) step *= 2; if (step * unit < 30) step *= 2.5; double stx = Pi ? Math.PI / 2 * Math.Max(1, Math.Pow(2, Math.Ceiling(Math.Log(34 / unit / Math.PI * 2, 2)))) : step; var fine = new Pen(U.B(0x8E9BB0, 38), 1); var grid = new Pen(U.B(0x8E9BB0, 95), 1); var axis = new Pen(text, 1.3); var r = View;
        if (Grid) { for (double x = Math.Ceiling(r.X / stx * 5) * stx / 5; x <= r.Right; x += stx / 5) g.DrawLine(fine, new Point(sx(x), 0), new Point(sx(x), h)); for (double y = Math.Ceiling(r.Y / step * 5) * step / 5; y <= r.Bottom; y += step / 5) g.DrawLine(fine, new Point(0, sy(y)), new Point(w, sy(y))); }
        double ay = Math.Max(0, Math.Min(h, sy(0))), ax = Math.Max(0, Math.Min(w, sx(0))); for (long i = (long)Math.Ceiling(r.X / stx); i * stx <= r.Right; i++) { double x = i * stx; if (Grid) g.DrawLine(grid, new Point(sx(x), 0), new Point(sx(x), h)); g.DrawLine(axis, new Point(sx(x), ay - 3), new Point(sx(x), ay + 3)); if (i != 0) Label(g, Pi ? PiText(x) : Math.Round(x, 6).ToString(CultureInfo.InvariantCulture), sx(x), Math.Max(4, Math.Min(h - 20, ay + 5)), text, true); }
        for (long i = (long)Math.Ceiling(r.Y / step); i * step <= r.Bottom; i++) { double y = i * step; if (Grid) g.DrawLine(grid, new Point(0, sy(y)), new Point(w, sy(y))); g.DrawLine(axis, new Point(ax - 3, sy(y)), new Point(ax + 3, sy(y))); if (i != 0) Label(g, Math.Round(y, 6).ToString(CultureInfo.InvariantCulture), Math.Max(4, Math.Min(w - 40, ax + 7)), sy(y) - 8, text, false); }
        foreach (var q in Fs.Where(q => q.Kind == 'i')) Region(g, q, w, h);
        g.DrawLine(axis, new Point(sx(0), 0), new Point(sx(0), h)); g.DrawLine(axis, new Point(0, sy(0)), new Point(w, sy(0))); Label(g, "x", w - 14, Math.Min(h - 20, Math.Max(4, ay - 20)), text, false); Label(g, "y", Math.Min(w - 14, ax + 8), 2, text, false);
        if (Shade != null && Fs.Contains(Shade)) { double a = Math.Min(From, To), b = Math.Max(From, To), pa = Math.Max(0, sx(a)), pb = Math.Min(w, sx(b)); if (pb > pa) { var geo = new StreamGeometry(); using (var c = geo.Open()) { c.BeginFigure(new Point(pa, sy(0)), true, true); for (double x = pa; x <= pb; x += 2) c.LineTo(new Point(x, Near(sy(Shade.At(cx + (x - w / 2) / unit)))), false, false); c.LineTo(new Point(pb, sy(0)), false, false); } g.DrawGeometry(U.B(Shade.Color, 45), null, geo); } }
        foreach (var f in Fs)
        {
            var pen = new Pen(U.B(f.Color), f.Width) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; if (f.Kind == 'i') continue; var geo = new StreamGeometry(); using (var c = geo.Open())
            {
                bool open = false; double lastY = 0; if (f.Kind == 'y') for (double px = 0; px <= w; px += .5) { double y = f.At(cx + (px - w / 2) / unit), py = sy(y); bool ok = !double.IsNaN(y) && !double.IsInfinity(y) && Math.Abs(py) < 1e5; if (ok && open && Math.Abs(py - lastY) > h * 2) open = false; if (!ok) { open = false; continue; } if (!open) { c.BeginFigure(new Point(px, py), false, false); open = true; } else c.LineTo(new Point(px, py), true, false); lastY = py; }   // A jump like tan(x) isn't joined.
                else for (int i = 0; i <= 7200; i++) { double t = i * Math.PI / 300, v = f.At(t); if (double.IsNaN(v) || double.IsInfinity(v) || Math.Abs(v * unit) > 1e5) { open = false; continue; } var p = new Point(sx(v * Math.Cos(t)), sy(v * Math.Sin(t))); if (!open) { c.BeginFigure(p, false, false); open = true; } else c.LineTo(p, true, false); }
            }
            geo.Freeze(); g.DrawGeometry(null, pen, geo);
        }
        if (Shade != null && Fs.Contains(Shade)) { double y = Shade.At(PointX); if (!double.IsNaN(y)) g.DrawEllipse(U.B(Shade.Color), new Pen(Brushes.White, 1.5), new Point(sx(PointX), Near(sy(y))), 5, 5); }
        if (mouse != null) { var m = mouse.Value; Label(g, "(" + Say(cx + (m.X - w / 2) / unit) + ", " + Say(cy - (m.Y - h / 2) / unit) + ")", 10, h - 20, soft, false); }
    }
    string Say(double v) { return v.ToString("0." + new string('#', Math.Max(0, Math.Min(6, (int)Math.Ceiling(Math.Log10(unit))))), CultureInfo.InvariantCulture); }
    static double Near(double v) { return double.IsNaN(v) ? 0 : Math.Max(-1e4, Math.Min(1e4, v)); }
    static string PiText(double x) { double n = Math.Round(x / Math.PI * 2); long a = (long)n; if (a % 2 == 0) { a /= 2; return a == 1 ? "π" : a == -1 ? "-π" : a + "π"; } return (a == 1 ? "" : a == -1 ? "-" : a.ToString()) + "π/2"; }
    // Where F changes its sign: the cells of a grid are cut by straight pieces. An inequality is also filled.
    void Region(DrawingContext g, Eq q, double w, double h)
    {
        const double C = 4; int nx = (int)(w / C) + 2, ny = (int)(h / C) + 2; var v = new double[nx, ny]; var env = new double[5]; for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) { double x = cx + (i * C - w / 2) / unit, y = cy - (j * C - h / 2) / unit; env[0] = x; env[1] = y; env[3] = Math.Sqrt(x * x + y * y); env[4] = Math.Atan2(y, x); v[i, j] = q.F(env); }
        var line = new StreamGeometry(); var fill = new StreamGeometry { FillRule = FillRule.Nonzero }; double sg = q.Sign == '<' ? -1 : 1; using (var c = line.Open()) using (var f = fill.Open()) for (int i = 0; i + 1 < nx; i++) for (int j = 0; j + 1 < ny; j++)
        {
            double a = v[i, j], b = v[i + 1, j], d = v[i + 1, j + 1], e = v[i, j + 1]; if (double.IsNaN(a + b + d + e) || double.IsInfinity(a + b + d + e)) continue; double X0 = i * C, Y0 = j * C; if (q.Sign != '=' && a * sg > 0 && b * sg > 0 && d * sg > 0 && e * sg > 0) { int k = i; if (i == 0 || !(v[i - 1, j] * sg > 0 && v[i - 1, j + 1] * sg > 0)) { while (k + 1 < nx && v[k + 1, j] * sg > 0 && v[k + 1, j + 1] * sg > 0) k++; f.BeginFigure(new Point(X0, Y0), true, true); f.LineTo(new Point(k * C, Y0), false, false); f.LineTo(new Point(k * C, Y0 + C), false, false); f.LineTo(new Point(X0, Y0 + C), false, false); } continue; }
            if (a > 0 == b > 0 && b > 0 == d > 0 && d > 0 == e > 0) continue; if (Math.Abs(a - d) > 1e6 && a > 0 != d > 0) continue;   // A pole, not an edge.
            var ps = new List<Point>(4); if (a > 0 != b > 0) ps.Add(new Point(X0 + C * a / (a - b), Y0)); if (b > 0 != d > 0) ps.Add(new Point(X0 + C, Y0 + C * b / (b - d))); if (e > 0 != d > 0) ps.Add(new Point(X0 + C * e / (e - d), Y0 + C)); if (a > 0 != e > 0) ps.Add(new Point(X0, Y0 + C * a / (a - e))); for (int k = 0; k + 1 < ps.Count; k += 2) { c.BeginFigure(ps[k], false, false); c.LineTo(ps[k + 1], true, false); }
        }
        if (q.Sign != '=') g.DrawGeometry(U.B(q.Color, 45), null, fill); g.DrawGeometry(null, new Pen(U.B(q.Color), q.Width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, line);
    }
    static void Label(DrawingContext g, string v, double x, double y, Brush b, bool mid) { var t = new FormattedText(v, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Cambria"), 12, b, 1.25); g.DrawText(t, new Point(mid ? x - t.Width / 2 : x, y)); }
}

// Surfaces over a square of x and y, in a box that can be turned.
class Space : Border
{
    readonly Viewport3D vp = new Viewport3D(); readonly ModelVisual3D body = new ModelVisual3D(); readonly PerspectiveCamera cam = new PerspectiveCamera(new Point3D(0, 0, 32), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 38); readonly AxisAngleRotation3D turn = new AxisAngleRotation3D(new Vector3D(0, 0, 1), -35), tilt = new AxisAngleRotation3D(new Vector3D(1, 0, 0), -62); double half = 6; List<Eq> eqs = new List<Eq>(); Point? from;
    public Space()
    {
        Background = Brushes.Transparent; ClipToBounds = true; Cursor = Cursors.Hand; var t = new Transform3DGroup(); t.Children.Add(new RotateTransform3D(turn)); t.Children.Add(new RotateTransform3D(tilt)); body.Transform = t; vp.Camera = cam; vp.Children.Add(body); var l = new Model3DGroup(); l.Children.Add(new AmbientLight(System.Windows.Media.Color.FromRgb(120, 120, 125))); l.Children.Add(new DirectionalLight(System.Windows.Media.Color.FromRgb(150, 150, 150), new Vector3D(-.4, -.6, -1))); vp.Children.Add(new ModelVisual3D { Content = l }); Child = vp;
        MouseLeftButtonDown += (s, e) => { from = e.GetPosition(this); CaptureMouse(); }; MouseLeftButtonUp += (s, e) => { from = null; ReleaseMouseCapture(); }; MouseMove += (s, e) => { if (from == null) return; var p = e.GetPosition(this); turn.Angle += (p.X - from.Value.X) * .5; tilt.Angle = Math.Max(-180, Math.Min(0, tilt.Angle + (p.Y - from.Value.Y) * .5)); from = p; }; MouseWheel += (s, e) => { cam.Position = new Point3D(0, 0, Math.Max(9, Math.Min(70, cam.Position.Z * (e.Delta > 0 ? .9 : 1.11)))); e.Handled = true; };
    }
    public void Reset() { half = 6; turn.Angle = -35; tilt.Angle = -62; cam.Position = new Point3D(0, 0, 32); Show(eqs); }
    public void Zoom(double k) { half = Math.Max(.05, Math.Min(500, half * k)); Show(eqs); }
    public void Show(List<Eq> qs)
    {
        eqs = qs; const int N = 72; const double B = 6; var g = new Model3DGroup(); double k = B / half; var env = new double[5]; foreach (var q in qs)
        {
            var m = new MeshGeometry3D(); var z = new double[N + 1, N + 1]; for (int i = 0; i <= N; i++) for (int j = 0; j <= N; j++) { env[0] = -half + 2 * half * i / N; env[1] = -half + 2 * half * j / N; z[i, j] = q.F(env) * k; bool bad = double.IsNaN(z[i, j]) || double.IsInfinity(z[i, j]); double c = bad ? 0 : Math.Max(-B, Math.Min(B, z[i, j])); m.Positions.Add(new Point3D(-B + 2 * B * i / N, -B + 2 * B * j / N, c)); m.TextureCoordinates.Add(new Point(.5, (c + B) / 2 / B)); }
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) { bool ok = true; for (int u = 0; u < 4; u++) { double c = z[i + u % 2, j + u / 2]; if (double.IsNaN(c) || Math.Abs(c) > B) ok = false; } if (!ok) continue; int o = i * (N + 1) + j; foreach (var t in new[] { o, o + N + 1, o + 1, o + 1, o + N + 1, o + N + 2 }) m.TriangleIndices.Add(t); }
            var br = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1), MappingMode = BrushMappingMode.Absolute }; var st = qs.Count > 1 ? new uint[] { q.Color, q.Color } : new uint[] { 0x3A32C8, 0x2F7BFF, 0x26C6DA, 0x4CD964, 0xFFD60A, 0xFF9500, 0xFF3B30 }; double lo = B, hi = -B; foreach (var c in m.Positions) { lo = Math.Min(lo, c.Z); hi = Math.Max(hi, c.Z); } br.StartPoint = new Point(0, (lo + B) / 2 / B); br.EndPoint = new Point(0, (Math.Max(hi, lo + .01) + B) / 2 / B); for (int i = 0; i < st.Length; i++) br.GradientStops.Add(new GradientStop(U.C(st[i]), (double)i / (st.Length - 1))); var mat = new MaterialGroup(); mat.Children.Add(new DiffuseMaterial(new DrawingBrush(new GeometryDrawing(br, null, new RectangleGeometry(new Rect(0, 0, 1, 1)))) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1), ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 1, 1) })); mat.Children.Add(new SpecularMaterial(U.B(0xFFFFFF, 50), 40)); g.Children.Add(new GeometryModel3D(m, mat) { BackMaterial = mat });
        }
        var ink = new DiffuseMaterial(U.B(0x55555A)); var thin = new DiffuseMaterial(U.B(0xA8A8AE)); foreach (var a in new[] { -B, B }) foreach (var b in new[] { -B, B }) { Stick(g, new Point3D(-B, a, b), new Point3D(B, a, b), .015, thin); Stick(g, new Point3D(a, -B, b), new Point3D(a, B, b), .015, thin); Stick(g, new Point3D(a, b, -B), new Point3D(a, b, B), .015, thin); }
        Stick(g, new Point3D(-B, 0, 0), new Point3D(B + .8, 0, 0), .03, ink); Stick(g, new Point3D(0, -B, 0), new Point3D(0, B + .8, 0), .03, ink); Stick(g, new Point3D(0, 0, -B), new Point3D(0, 0, B + .8), .03, ink); body.Content = g; body.Children.Clear(); foreach (var w in new[] { new object[] { "x", new Point3D(B + 1.2, 0, 0) }, new object[] { "y", new Point3D(0, B + 1.2, 0) }, new object[] { "z", new Point3D(0, 0, B + 1.2) }, new object[] { half.ToString("0.##", K.En), new Point3D(B, -B - .8, -B) }, new object[] { (-half).ToString("0.##", K.En), new Point3D(-B, -B - .8, -B) } }) body.Children.Add(Word((string)w[0], (Point3D)w[1]));
    }
    static void Stick(Model3DGroup g, Point3D a, Point3D b, double r, Material m) { var d = b - a; var u = Vector3D.CrossProduct(d, Math.Abs(d.Z) > .5 * d.Length ? new Vector3D(1, 0, 0) : new Vector3D(0, 0, 1)); u.Normalize(); var v = Vector3D.CrossProduct(d, u); v.Normalize(); u *= r; v *= r; var e = new MeshGeometry3D(); foreach (var q in new[] { a, b }) foreach (var o in new[] { u, v, -u, -v }) e.Positions.Add(q + o); for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; foreach (var k in new[] { i, j, i + 4, j, j + 4, i + 4 }) e.TriangleIndices.Add(k); } g.Children.Add(new GeometryModel3D(e, m) { BackMaterial = m }); }
    // Standing in the picture, facing the front.
    static ModelVisual3D Word(string s, Point3D at)
    {
        var t = new TextBlock { Text = s, FontFamily = new FontFamily("Cambria"), FontSize = 40, Foreground = U.B(0x3A3A3F) }; double w = .45 * Math.Max(1, s.Length) * .8, h = .9; var m = new MeshGeometry3D(); foreach (var p in new[] { new Point3D(at.X - w / 2, at.Y, at.Z + h / 2), new Point3D(at.X - w / 2, at.Y, at.Z - h / 2), new Point3D(at.X + w / 2, at.Y, at.Z - h / 2), new Point3D(at.X + w / 2, at.Y, at.Z + h / 2) }) m.Positions.Add(p); foreach (var p in new[] { new Point(0, 0), new Point(0, 1), new Point(1, 1), new Point(1, 0) }) m.TextureCoordinates.Add(p); foreach (var i in new[] { 0, 1, 2, 0, 2, 3 }) m.TriangleIndices.Add(i); var b = new DiffuseMaterial(new VisualBrush(t)); return new ModelVisual3D { Content = new GeometryModel3D(m, b) { BackMaterial = b } };
    }
}
