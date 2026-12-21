// Calculator: Basic, Scientific, Programmer and Convert.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("Calculator")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Calculator", x => { var w = new CalcWin(); App.Win = w; return w; }, dir => ((CalcWin)App.Win).Check(dir)); }
}

// Reads "12+3×4" and works it out in the usual order.
class Sum
{
    static readonly string[] Fn = { "sinh⁻¹(", "cosh⁻¹(", "tanh⁻¹(", "sin⁻¹(", "cos⁻¹(", "tan⁻¹(", "sinh(", "cosh(", "tanh(", "sin(", "cos(", "tan(", "log₁₀(", "log₂(", "ln(", "√(", "∛(" };
    readonly string s; int i; readonly bool deg; bool pct;
    Sum(string x, bool d) { s = x; deg = d; }
    public static double Of(string x, bool deg)
    {
        x = x.TrimEnd('+', '−', '×', '÷', '^', 'E'); var p = new Sum(x, deg); var v = p.Add(); if (p.i < x.Length) throw new FormatException();
        return double.Parse(v.ToString("G15", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);   // 0.1 + 0.2 is 0.3.
    }
    bool Eat(char c) { if (i < s.Length && s[i] == c) { i++; return true; } return false; }
    double Add()
    {
        double v = Mul();
        for (; ; ) { int g = Eat('+') ? 1 : Eat('−') ? -1 : 0; if (g == 0) return v; pct = false; double b = Mul(); if (pct) b *= v; pct = false; v += g * b; }   // 200 + 10% is 220.
    }
    double Mul()
    {
        double v = Neg();
        for (; ; )
        {
            if (Eat('×')) { v *= Neg(); pct = false; } else if (Eat('÷')) { v /= Neg(); pct = false; }
            else if (i < s.Length && (s[i] == '(' || s[i] == 'π' || s[i] == 'e' || char.IsDigit(s[i]) || Fn.Any(f => string.CompareOrdinal(s, i, f, 0, f.Length) == 0))) { v *= Pow(); pct = false; }
            else return v;
        }
    }
    double Neg() { return Eat('−') ? -Neg() : Pow(); }
    double Pow() { double v = Post(); if (Eat('^')) { var e = Neg(); double r = Math.Round(1 / e); v = v < 0 && e != Math.Floor(e) && Math.Abs(1 / e - r) < 1e-12 && r % 2 != 0 ? -Math.Pow(-v, e) : Math.Pow(v, e); pct = false; } return v; }
    double Post()
    {
        double v = One(); pct = false;
        for (; ; ) { if (Eat('!')) { v = Fact(v); pct = false; } else if (Eat('%')) { v /= 100; pct = true; } else return v; }
    }
    static double Fact(double n) { if (n < 0 || n != Math.Floor(n)) return double.NaN; double r = 1; for (int k = 2; k <= n && k <= 171; k++) r *= k; return r; }
    double One()
    {
        if (Eat('π')) return Math.PI; if (Eat('e')) return Math.E;
        if (Eat('(')) { var v = Add(); Eat(')'); pct = false; return v; }
        foreach (var f in Fn) if (string.CompareOrdinal(s, i, f, 0, f.Length) == 0) { i += f.Length; var v = Add(); Eat(')'); pct = false; return Do(f, v); }
        var m = Regex.Match(s.Substring(i), @"^(\d+\.?\d*|\.\d+)(E−?\d+)?"); if (!m.Success) throw new FormatException();
        i += m.Length; return double.Parse(m.Value.Replace('−', '-'), CultureInfo.InvariantCulture);
    }
    double Do(string f, double v)
    {
        double k = deg ? Math.PI / 180 : 1; Func<double, double> near = x => Math.Abs(x - Math.Round(x)) < 1e-15 ? Math.Round(x) : x;
        switch (f)
        {
            case "sin(": return near(Math.Sin(v * k)); case "cos(": return near(Math.Cos(v * k)); case "tan(": return near(Math.Cos(v * k)) == 0 ? double.NaN : near(Math.Tan(v * k));
            case "sin⁻¹(": return Math.Asin(v) / k; case "cos⁻¹(": return Math.Acos(v) / k; case "tan⁻¹(": return Math.Atan(v) / k;
            case "sinh(": return Math.Sinh(v); case "cosh(": return Math.Cosh(v); case "tanh(": return Math.Tanh(v);
            case "sinh⁻¹(": return v < 0 ? -Math.Log(-v + Math.Sqrt(v * v + 1)) : Math.Log(v + Math.Sqrt(v * v + 1)); case "cosh⁻¹(": return Math.Log(v + Math.Sqrt(v * v - 1)); case "tanh⁻¹(": return .5 * Math.Log((1 + v) / (1 - v));
            case "ln(": return Math.Log(v); case "log₂(": return Math.Log(v, 2); case "log₁₀(": return Math.Log10(v); case "√(": return Math.Sqrt(v); default: return v < 0 ? -Math.Pow(-v, 1.0 / 3) : Math.Pow(v, 1.0 / 3);
        }
    }
    public static string Show(double v)
    {
        if (double.IsNaN(v)) return "Not a number"; if (double.IsInfinity(v)) return "Undefined"; if (v == 0) return "0"; var a = Math.Abs(v);
        return a >= 1e16 || a < 1e-7 ? v.ToString("0.##########E+0", K.Loc) : ((decimal)v).ToString("#,0.###############", K.Loc);
    }
    public static string Raw(double v) { var a = Math.Abs(v); var t = v == 0 ? "0" : a >= 1e16 || a < 1e-7 ? v.ToString("0.##############E+0", CultureInfo.InvariantCulture).Replace("E+", "E") : ((decimal)v).ToString("0.###############", CultureInfo.InvariantCulture); return t.Replace('-', '−'); }
    // The digits grouped as this computer writes numbers.
    public static string Pretty(string x)
    {
        var nf = K.Loc.NumberFormat;
        return Regex.Replace(x, @"\d+(\.\d*)?", m => { var p = m.Value.Split('.'); if (m.Index > 0 && x[m.Index - 1] == 'E' || p[0].Length > 28) return m.Value; var w = decimal.Parse(p[0], CultureInfo.InvariantCulture).ToString("#,0", K.Loc); return p.Length > 1 ? w + nf.NumberDecimalSeparator + p[1] : w; });
    }
}

class CalcWin : MacWin
{
    string ex = "", before = ""; bool done, deg = true, second; int mode, bits = 10, unitKind, from, to = 1; double mem; string bad;
    long acc; string op = "", word = "0"; bool fresh = true;   // Programmer
    readonly List<KeyValuePair<string, string>> tape = new List<KeyValuePair<string, string>>();
    readonly DockPanel body = new DockPanel(); TextBlock big, small; Panel conv;

    static readonly string[] Kinds = { "Length", "Weight", "Temperature", "Area", "Volume", "Speed", "Time", "Data", "Energy", "Pressure" };
    static readonly string[][] Units = {
        new[] { "Meters=1", "Centimeters=0.01", "Millimeters=0.001", "Kilometers=1000", "Inches=0.0254", "Feet=0.3048", "Yards=0.9144", "Miles=1609.344", "Nautical Miles=1852" },
        new[] { "Kilograms=1", "Grams=0.001", "Milligrams=0.000001", "Metric Tons=1000", "Ounces=0.028349523125", "Pounds=0.45359237", "Stones=6.35029318" },
        new[] { "Celsius", "Fahrenheit", "Kelvin" },
        new[] { "Square Meters=1", "Square Centimeters=0.0001", "Square Kilometers=1000000", "Hectares=10000", "Acres=4046.8564224", "Square Feet=0.09290304", "Square Miles=2589988.110336" },
        new[] { "Liters=1", "Milliliters=0.001", "Cubic Meters=1000", "Gallons=3.785411784", "Cups=0.2365882365", "Fluid Ounces=0.0295735295625", "Tablespoons=0.01478676478125", "Teaspoons=0.00492892159375" },
        new[] { "Kilometers/Hour=1", "Meters/Second=3.6", "Miles/Hour=1.609344", "Knots=1.852" },
        new[] { "Seconds=1", "Minutes=60", "Hours=3600", "Days=86400", "Weeks=604800", "Years=31557600", "Milliseconds=0.001" },
        new[] { "Megabytes=1000000", "Gigabytes=1000000000", "Kilobytes=1000", "Terabytes=1000000000000", "Bytes=1", "Bits=0.125", "Mebibytes=1048576", "Gibibytes=1073741824" },
        new[] { "Joules=1", "Kilojoules=1000", "Kilocalories=4184", "Kilowatt-Hours=3600000" },
        new[] { "Pascals=1", "Bars=100000", "Atmospheres=101325", "PSI=6894.757293168", "Millimeters of Mercury=133.322387415" } };

    public CalcWin() : base("Calculator", "calculator.png", 236, 420, 0)
    {
        App.Win = this; Fixed = true; MinWidth = 0; LeftSide.Children.Add(body); mode = App.Testing ? 0 : Reg.Int(@"HKCU\Software\MacamMac", "calcMode", 0); if (mode < 0 || mode > 3) mode = 0; Build();
        PreviewTextInput += (s, e) => { foreach (var c in e.Text) Typed(c); e.Handled = true; };
        PreviewKeyDown += (s, e) =>
        {
            bool c = Keyboard.Modifiers == ModifierKeys.Control; e.Handled = true;
            if (c && e.Key >= Key.D1 && e.Key <= Key.D4) Mode(e.Key - Key.D1); else if (c && e.Key == Key.C) Copy(); else if (c && e.Key == Key.V) Paste(); else if (e.Key == Key.Back) Press("⌫"); else if (e.Key == Key.Escape || e.Key == Key.Delete) Press("AC"); else if (e.Key == Key.Enter) Press("="); else e.Handled = false;
        };
    }
    void Copy() { try { Clipboard.SetText(big.Text); } catch (System.Runtime.InteropServices.COMException) { } }
    void Paste() { var t = Clipboard.ContainsText() ? Clipboard.GetText().Trim() : ""; double v; if (mode != 2 && t.Length < 40 && double.TryParse(t, NumberStyles.Any, K.Loc, out v)) { if (done) ex = ""; done = false; ex += Sum.Raw(v); Draw(); } }
    void Typed(char c)
    {
        if (c == '.' || c == ',') Press("."); else if (c == '*' || c == 'x') Press("×"); else if (c == '/' || c == ':') Press("÷"); else if (c == '-') Press("−"); else if (c == '=') Press("=");
        else if (mode == 2) { c = char.ToUpperInvariant(c); if ("0123456789ABCDEF+".IndexOf(c) >= 0) Press(c.ToString()); }
        else if ("0123456789+%()".IndexOf(c) >= 0) Press(c.ToString()); else if (mode == 1 && c == '^') Press("xʸ"); else if (mode == 1 && c == '!') Press("x!");
    }
    void Mode(int m) { mode = m; if (!App.Testing) Reg.Set(@"HKCU\Software\MacamMac", "calcMode", m); Build(); }

    void Build()
    {
        body.Children.Clear(); double w = mode == 1 ? 548 : mode == 2 ? 330 : 236, h = mode == 2 ? 430 : mode == 3 ? 540 : mode == 1 ? 390 : 400; Fix(w + 2 * Edge, h + 2 * Edge);
        TopBar.Children.Clear(); var hist = Tool(0xE81C, "History", () => { }); hist.HorizontalAlignment = HorizontalAlignment.Right; hist.Margin = new Thickness(0, 8, 8, 0); hist.Click += (s, e) => K.Drop(hist, Tape()); TopBar.Children.Add(hist);
        big = U.T("0", 40); big.HorizontalAlignment = HorizontalAlignment.Right; big.TextTrimming = TextTrimming.None; small = U.T("", 15, false, "Text2"); small.HorizontalAlignment = HorizontalAlignment.Right; small.TextTrimming = TextTrimming.None;
        var bb = new Viewbox { Child = big, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Right, Height = 50 }; var sb = new Viewbox { Child = small, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Right, Height = 20 };
        var disp = new StackPanel { Margin = new Thickness(16, 0, 16, 8) }; disp.Children.Add(sb); disp.Children.Add(bb); DockPanel.SetDock(disp, Side.Top); body.Children.Add(disp); conv = null;
        if (mode == 3) { conv = new StackPanel { Margin = new Thickness(12, 0, 12, 10) }; DockPanel.SetDock(conv, Side.Top); body.Children.Add(conv); Conv(); }
        if (mode == 2) { var t = K.Tabs(new[] { "8", "10", "16" }, bits == 8 ? 0 : bits == 10 ? 1 : 2, i => { var v = Val(); bits = new[] { 8, 10, 16 }[i]; word = Txt(v); Build(); }); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 0, 0, 10); DockPanel.SetDock(t, Side.Top); body.Children.Add(t); }
        string[] keys; int cols;
        if (mode == 2) { cols = 6; keys = "AND OR D E F AC|NOR XOR A B C ÷|<< >> 7 8 9 ×|X<<Y X>>Y 4 5 6 −|NOT NEG 1 2 3 +|⌫ mode FF 0 00 =".Split('|', ' '); }
        else
        {
            cols = mode == 1 ? 10 : 4; var basic = "AC ± % ÷|7 8 9 ×|4 5 6 −|1 2 3 +|mode 0 . =".Split('|');
            var sci = (second ? "( ) mc m+ m− mr|2nd x² x³ yˣ x! 2ˣ|1/x √x ∛x ʸ√x logᵧ log₂|Rand sin⁻¹ cos⁻¹ tan⁻¹ e EE|⌫ sinh⁻¹ cosh⁻¹ tanh⁻¹ π Rad" : "( ) mc m+ m− mr|2nd x² x³ xʸ eˣ 10ˣ|1/x √x ∛x ʸ√x ln log₁₀|x! sin cos tan e EE|Rand sinh cosh tanh π Rad").Split('|');
            keys = basic.SelectMany((b, i) => (mode == 1 ? sci[i].Split(' ') : new string[0]).Concat(b.Split(' '))).ToArray();
        }
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = cols, Margin = new Thickness(9, 0, 9, 10) }; foreach (var k in keys) g.Children.Add(KeyOf(k)); body.Children.Add(g); Draw();
    }
    FrameworkElement KeyOf(string k)
    {
        bool op1 = "÷×−+=".Contains(k), top = k == "AC" || k == "±" || k == "%", dig = k.Length == 1 && (char.IsDigit(k[0]) || "ABCDEF.".Contains(k)) || k == "FF" || k == "00" || k == "mode"; bool off = false;
        if (mode == 2 && dig && k != "mode") off = bits < 16 && k.Any(c => c >= 'A') || bits == 8 && k.Any(c => c == '8' || c == '9');
        string face = k == "mode" ? "" : k == "." ? K.Loc.NumberFormat.NumberDecimalSeparator : k == "Rad" ? deg ? "Rad" : "Deg" : k == "AC" && ex != "" && !done && mode != 2 ? "⌫" : k;
        FrameworkElement t = k == "mode" ? U.Icon(0xE8EF, 15, "Text") : U.T(face, op1 ? 21 : face.Length > 3 ? 11 : dig ? 18 : 14, op1); t.HorizontalAlignment = HorizontalAlignment.Center; if (op1) ((TextBlock)t).Foreground = Brushes.White;
        var b = new Border { CornerRadius = new CornerRadius(24), Child = t, Margin = new Thickness(2.5), MinHeight = mode == 0 ? 47 : mode == 1 ? 42 : mode == 2 ? 38 : 40, MaxHeight = 150 }; if (op1) b.Background = U.B(0xFF9F0A); else U.Dyn(b, Border.BackgroundProperty, dig ? "Ctl" : "Track"); if (k == "2nd" && second) U.Dyn(b, Border.BackgroundProperty, "Bar");
        Button x = null; x = K.Bare(b, k == "mode" ? "Change mode" : face == "⌫" ? "Delete" : face, () => { if (k == "mode") K.Drop(x, Modes()); else Press(face == "⌫" ? "⌫" : k); }); x.IsEnabled = !off; if (off) x.Opacity = .35; x.HorizontalContentAlignment = HorizontalAlignment.Stretch; x.VerticalContentAlignment = VerticalAlignment.Stretch; x.Focusable = false; return x;
    }
    ContextMenu Modes() { var n = new[] { "Basic", "Scientific", "Programmer", "Convert" }; return K.Menu(n.Select((t, i) => (object)K.Item(t, () => Mode(i), "Ctrl+" + (i + 1), i == mode)).ToArray()); }
    ContextMenu Tape()
    {
        var m = new ContextMenu(); if (tape.Count == 0) m.Items.Add(K.Item("No History", () => { }, null, false, false));
        foreach (var t in tape.AsEnumerable().Reverse().Take(14)) { var x = t; m.Items.Add(K.Item(Sum.Pretty(x.Key) + "  =  " + Sum.Pretty(x.Value), () => { if (mode == 2) return; ex = x.Value; before = ""; done = true; Draw(); })); }
        if (tape.Count > 0) { m.Items.Add(new Separator()); m.Items.Add(K.Item("Clear History", () => tape.Clear())); } return m;
    }

    void Press(string k)
    {
        if (mode == 2) { Prog(k); ShowProg(); return; }
        bad = null; string num = @"(\d+\.?\d*|\.\d+)(E−?\d*)?$";
        if (k.Length == 1 && char.IsDigit(k[0])) { if (done) ex = ""; ex = Regex.IsMatch(ex, @"(^|[^\d.E])0$") ? ex.Substring(0, ex.Length - 1) + k : ex + k; }
        else if (k == ".") { if (done) ex = ""; var m = Regex.Match(ex, num); if (!m.Success) ex += "0."; else if (m.Value.IndexOf('.') < 0 && m.Value.IndexOf('E') < 0) ex += "."; }
        else if (k.Length == 1 && "+−×÷".Contains(k)) { if (ex == "" && k == "−") ex = "−"; else if (ex != "" && ex != "−" && !ex.EndsWith("(")) ex = Regex.Replace(ex, "[+−×÷^]+$", "") + k; else if (ex.EndsWith("(") && k == "−") ex += k; }
        else if (k == "AC") { ex = ""; before = ""; }
        else if (k == "⌫") { if (done) ex = ""; else { var f = Regex.Match(ex, @"(sinh⁻¹|cosh⁻¹|tanh⁻¹|sin⁻¹|cos⁻¹|tan⁻¹|sinh|cosh|tanh|sin|cos|tan|ln|log₂|log₁₀|√|∛)\($"); if (ex != "") ex = ex.Substring(0, ex.Length - (f.Success ? f.Length : 1)); } }
        else if (k == "=") { Equals(); return; }
        else if (k == "±") { if (ex == "") ex = "−"; else if (ex == "−") ex = ""; else { var m = Regex.Match(ex, @"\(−([\d.]+(E−?\d+)?)\)$"); if (m.Success) ex = ex.Substring(0, m.Index) + m.Groups[1].Value; else if ((m = Regex.Match(ex, "^−" + num)).Success) ex = ex.Substring(1); else if ((m = Regex.Match(ex, num)).Success) ex = m.Index == 0 ? "−" + ex : ex.Substring(0, m.Index) + "(−" + m.Value + ")"; else ex = "−(" + ex + ")"; } }
        else if (k == "2nd") { second = !second; Build(); return; }
        else if (k == "Rad") { deg = !deg; Build(); return; }
        else if (k == "mc") mem = 0; else if (k == "mr") { if (done) ex = ""; ex += mem < 0 ? "(" + Sum.Raw(mem) + ")" : Sum.Raw(mem); }
        else if (k == "m+" || k == "m−") { double v; if (Try(ex, out v)) mem += k == "m+" ? v : -v; return; }
        else if (k == "Rand") { if (done) ex = ""; ex += new Random().NextDouble().ToString("0.############", CultureInfo.InvariantCulture); }
        else if (k == "π" || k == "e" || k == "(") { if (done) ex = ""; ex += k; }
        else if (k == ")") { if (ex.Count(c => c == '(') > ex.Count(c => c == ')')) ex += k; }
        else if (k == "eˣ" || k == "10ˣ" || k == "2ˣ") { if (done) ex = ""; ex += (k == "eˣ" ? "e" : k == "10ˣ" ? "10" : "2") + "^"; }
        else if (k == "1/x") ex = ex == "" ? "" : "1÷(" + ex + ")"; else if (k == "logᵧ") ex = ex == "" ? "" : "ln(" + ex + ")÷ln(";
        else if (k == "yˣ") { ex = "^(" + ex + ")"; before = ""; bad = "Type y first with xʸ"; ex = ex.Substring(2, ex.Length - 3) + "^"; bad = null; }
        else if (ex != "" && (k == "%" || k == "x²" || k == "x³" || k == "xʸ" || k == "ʸ√x" || k == "x!" || k == "EE")) { if (Regex.IsMatch(ex, @"[\d.)πe!%]$")) ex += k == "%" ? "%" : k == "x²" ? "^2" : k == "x³" ? "^3" : k == "xʸ" ? "^" : k == "x!" ? "!" : k == "EE" ? "E" : "^(1÷"; }
        else if (k == "√x" || k == "∛x") { if (done) ex = ""; ex += k.Substring(0, 1) + "("; }
        else if (Regex.IsMatch(k, "^(sin|cos|tan|ln|log)")) { if (done) ex = ""; ex += k + "("; }
        bool was = done; done = false; if (was) before = ""; Draw();
    }
    bool Try(string x, out double v) { v = 0; if (x == "") return true; try { v = Sum.Of(x, deg); return true; } catch (FormatException) { return false; } catch (OverflowException) { return false; } }
    new void Equals()
    {
        double v; if (ex == "") return; if (!Try(ex, out v)) { bad = "Error"; Draw(); bad = null; return; }
        if (double.IsNaN(v) || double.IsInfinity(v)) { bad = Sum.Show(v); before = ex; Draw(); bad = null; ex = ""; return; }
        before = ex; var r = Sum.Raw(v); if (r != ex) tape.Add(new KeyValuePair<string, string>(ex, r)); ex = r; done = true; Draw();
    }
    void Draw()
    {
        if (mode == 2) { ShowProg(); return; }
        big.Text = bad ?? (ex == "" ? "0" : done ? Sum.Pretty(ex) : Sum.Pretty(ex)); small.Text = done ? Sum.Pretty(before) : " "; if (conv != null) Conv();
        // The first key deletes while something is being typed, and clears after that.
        var g = body.Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().FirstOrDefault(); if (g == null) return; int at = mode == 1 ? 6 : 0; g.Children.RemoveAt(at); g.Children.Insert(at, KeyOf("AC"));
    }

    // ---- Convert ----
    static double Conversion(int kind, int a, int b, double v)
    {
        if (kind == 2) { double c = a == 0 ? v : a == 1 ? (v - 32) / 1.8 : v - 273.15; return b == 0 ? c : b == 1 ? c * 1.8 + 32 : c + 273.15; }
        Func<int, double> f = i => double.Parse(Units[kind][i].Split('=')[1], CultureInfo.InvariantCulture); return v * f(a) / f(b);
    }
    void Conv()
    {
        double v; bool ok = Try(ex, out v); double r = Conversion(unitKind, from, to, v); r = double.Parse(r.ToString("G10", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture); var names = Units[unitKind].Select(x => x.Split('=')[0]).ToArray();
        if (conv.Children.Count == 0)
        {
            conv.Children.Add(U.Group(U.Popup("Units", Kinds, unitKind, i => { unitKind = i; from = 0; to = 1; conv.Children.Clear(); Dispatcher.BeginInvoke((Action)Conv); }), U.Row("From", U.Pop(names, from, i => { from = i; Conv(); })), U.Row("To", U.Pop(names, to, i => { to = i; Conv(); }))));
            ((Border)conv.Children[0]).Margin = new Thickness(0); var t = U.T("", 20, true, "Accent"); t.HorizontalAlignment = HorizontalAlignment.Right; t.Margin = new Thickness(0, 6, 4, 0); conv.Children.Add(t);
        }
        ((TextBlock)conv.Children[1]).Text = ok ? "= " + Sum.Show(r) : " ";
    }

    // ---- Programmer: whole numbers of 64 bits, one operation after the other ----
    long Val() { try { return bits == 10 ? long.Parse(word.Replace('−', '-'), CultureInfo.InvariantCulture) : Convert.ToInt64(word, bits); } catch (OverflowException) { return bits == 10 ? long.MaxValue : -1; } }
    string Txt(long v) { return bits == 10 ? v.ToString(CultureInfo.InvariantCulture).Replace('-', '−') : Convert.ToString(v, bits).ToUpperInvariant(); }
    void Run() { long v = Val(); unchecked { switch (op) { case "+": acc += v; break; case "−": acc -= v; break; case "×": acc *= v; break; case "÷": if (v == 0) { op = ""; acc = 0; bad = "Undefined"; return; } acc = v == -1 ? -acc : acc / v; break; case "AND": acc &= v; break; case "OR": acc |= v; break; case "XOR": acc ^= v; break; case "NOR": acc = ~(acc | v); break; case "X<<Y": acc <<= (int)v; break; case "X>>Y": acc >>= (int)v; break; default: acc = v; break; } } word = Txt(acc); }
    void Prog(string k)
    {
        bad = null;
        if (Regex.IsMatch(k, "^([0-9A-F]|FF|00)$")) { if (k.Any(c => (c >= 'A' ? c - 'A' + 10 : c - '0') >= bits)) return; var w = fresh || word == "0" ? k : word + k; if (w == "00") w = "0"; if (w.Length > (bits == 10 ? 18 : bits == 16 ? 16 : 21)) return; word = w; fresh = false; return; }
        if (k == "AC") { word = "0"; acc = 0; op = ""; fresh = true; } else if (k == "⌫") word = fresh || word.Length < 2 ? "0" : word.Substring(0, word.Length - 1);
        else if (k == "NOT") { word = Txt(~Val()); fresh = true; } else if (k == "NEG" || k == "±") { word = Txt(unchecked(-Val())); fresh = true; } else if (k == "<<") { word = Txt(Val() << 1); fresh = true; } else if (k == ">>") { word = Txt(Val() >> 1); fresh = true; }
        else if (k == "=") { Run(); op = ""; fresh = true; } else if (k != "." && k != "%") { if (!fresh || op == "") Run(); op = bad == null ? k : ""; fresh = true; }
    }
    void ShowProg() { big.Text = bad ?? (bits == 10 ? Sum.Pretty(word) : word); small.Text = op == "" ? "Bin " + Convert.ToString(Val(), 2) : op; }

    public void Check(string dir)
    {
        Func<string, double> f = x => Sum.Of(x, true); Action<string, double> eq = (x, v) => K.Must(Math.Abs(f(x) - v) < 1e-9, x + " = " + f(x));
        eq("0.1+0.2", .3); eq("2+3×4", 14); eq("200+10%", 220); eq("200−10%", 180); eq("50%×8", 4); eq("−2^2", -4); eq("2^3^2", 512); eq("(1+2)(3+4)", 21); eq("sin(30)", .5); eq("cos(90)", 0); eq("5!", 120); eq("2π", 2 * Math.PI); eq("1.5E3", 1500); eq("√(16)+∛(27)", 7); eq("8^(1÷3)", 2); eq("12÷", 12); eq("log₂(8)", 3); eq("(−3)×2", -6); eq("(−8)^(1÷3)", -2); K.Must(double.IsInfinity(f("1÷0")), "1/0");
        Action<string> keys = t => { foreach (var k in t.Split(' ')) Press(k); }; keys("AC 1 2 + 7 ="); K.Must(ex == "19", "12+7 → " + ex); App.Shot(dir + "/calc-basic.png"); keys("AC 5 ± × 3 ="); K.Must(ex == "−15", "-5×3 → " + ex); keys("AC 9 + ± "); keys("AC 1 . . 5 + + 2 ="); K.Must(ex == "3.5", "1.5+2 → " + ex);
        Mode(1); keys("AC √x 1 6 ) + 2 xʸ 3 ="); K.Must(ex == "12", "√16+2³ → " + ex); second = true; Build(); App.Shot(dir + "/calc-sci.png"); second = false; Mode(2); keys("AC 1 2 AND 1 0 ="); K.Must(word == "8", "12 and 10 → " + word); bits = 16; word = Txt(255); Build(); K.Must(word == "FF", "hex"); App.Shot(dir + "/calc-prog.png");
        Mode(3); K.Must(Math.Abs(Conversion(0, 7, 3, 1) - 1.609344) < 1e-9 && Conversion(2, 1, 0, 212) == 100, "convert"); keys("AC 1 2 ."); App.Shot(dir + "/calc-convert.png"); Theme(true); Mode(0); keys("AC 1 2 3 4 5 × 6"); App.Shot(dir + "/calc-light.png");
    }
}
