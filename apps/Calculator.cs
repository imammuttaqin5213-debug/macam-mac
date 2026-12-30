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
    static int Main(string[] a) { U.RefDark = true; U.WinTone = 0x24292C; return App.Run(a, "Calculator", x => { var w = new CalcWin(); App.Win = w; return w; }, dir => ((CalcWin)App.Win).Check(dir)); }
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
    public static bool Commas = true;
    public static string Show(double v)
    {
        if (double.IsNaN(v)) return "Not a number"; if (double.IsInfinity(v)) return "Undefined"; if (v == 0) return "0"; var a = Math.Abs(v);
        return a >= 1e16 || a < 1e-7 ? v.ToString("0.##########E+0", K.Loc) : ((decimal)v).ToString(Commas ? "#,0.###############" : "0.###############", K.Loc);
    }
    public static string Raw(double v) { var a = Math.Abs(v); var t = v == 0 ? "0" : a >= 1e16 || a < 1e-7 ? v.ToString("0.##############E+0", CultureInfo.InvariantCulture).Replace("E+", "E") : ((decimal)v).ToString("0.###############", CultureInfo.InvariantCulture); return t.Replace('-', '−'); }
    // The digits grouped as this computer writes numbers.
    public static string Pretty(string x)
    {
        var nf = K.Loc.NumberFormat;
        return Regex.Replace(x, @"\d+(\.\d*)?", m => { var p = m.Value.Split('.'); if (m.Index > 0 && x[m.Index - 1] == 'E' || p[0].Length > 28) return m.Value; var w = decimal.Parse(p[0], CultureInfo.InvariantCulture).ToString(Commas ? "#,0" : "0", K.Loc); return p.Length > 1 ? w + nf.NumberDecimalSeparator + p[1] : w; });
    }
}

class CalcWin : MacWin
{
    string ex = "", before = ""; bool done, deg = true, second; int mode, bits = 10, unitKind, from, to = 1; double mem; string bad;
    long acc; string op = "", word = "0"; bool fresh = true;   // Programmer
    readonly List<KeyValuePair<string, string>> tape = new List<KeyValuePair<string, string>>();
    readonly DockPanel body = new DockPanel(); TextBlock big, small; Panel conv, bin; bool rpn, lift; string typed = ""; readonly List<double> st = new List<double>(); bool Rpn { get { return rpn && mode < 2; } }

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
        App.Win = this; Fixed = true; MinWidth = 0; Plain(); rpn = !App.Testing && Reg.Int(@"HKCU\Software\MacamMac", "calcRpn", 0) != 0; Sum.Commas = App.Testing || Reg.Int(@"HKCU\Software\MacamMac", "calcCommas", 1) != 0; LeftSide.Children.Add(body); mode = App.Testing ? 0 : Reg.Int(@"HKCU\Software\MacamMac", "calcMode", 0); if (mode < 0 || mode > 3) mode = 0; Build();
        PreviewTextInput += (s, e) => { foreach (var c in e.Text) Typed(c); e.Handled = true; };
        PreviewKeyDown += (s, e) =>
        {
            bool c = Keyboard.Modifiers == ModifierKeys.Control; e.Handled = true;
            if (c && e.Key >= Key.D1 && e.Key <= Key.D4) Mode(e.Key - Key.D1); else if (c && e.Key == Key.R && mode < 2) { rpn = !rpn; Reg.Set(@"HKCU\Software\MacamMac", "calcRpn", rpn ? 1 : 0); Build(); } else if (c && e.Key == Key.C) Copy(); else if (c && e.Key == Key.V) Paste(); else if (e.Key == Key.Back) Press("⌫"); else if (e.Key == Key.Escape || e.Key == Key.Delete) Press("AC"); else if (e.Key == Key.Enter) Press("="); else e.Handled = false;
        };
    }
    void Copy() { try { Clipboard.SetText(Rpn ? rows[3].Text : big.Text); } catch (System.Runtime.InteropServices.COMException) { } }
    void Paste() { var t = Clipboard.ContainsText() ? Clipboard.GetText().Trim() : ""; double v; if (mode != 2 && t.Length < 40 && double.TryParse(t, NumberStyles.Any, K.Loc, out v)) { if (Rpn) { if (lift || st.Count == 0) st.Insert(0, v); else st[0] = v; typed = ""; lift = true; Draw(); return; } if (done) ex = ""; done = false; ex += Sum.Raw(v); Draw(); } }
    void Typed(char c)
    {
        if (c == '.' || c == ',') Press("."); else if (c == '*' || c == 'x') Press("×"); else if (c == '/' || c == ':') Press("÷"); else if (c == '-') Press("−"); else if (c == '=') Press("=");
        else if (mode == 2) { c = char.ToUpperInvariant(c); if ("0123456789ABCDEF+".IndexOf(c) >= 0) Press(c.ToString()); }
        else if ("0123456789+%()".IndexOf(c) >= 0) Press(c.ToString()); else if (mode == 1 && c == '^') Press("xʸ"); else if (mode == 1 && c == '!') Press("x!");
    }
    void Mode(int m) { mode = m; if (!App.Testing) Reg.Set(@"HKCU\Software\MacamMac", "calcMode", m); Build(); }

    void Build()
    {
        body.Children.Clear(); double w = mode == 1 ? 640 : mode == 2 ? 392 : 272, h = mode == 2 ? 556 : mode == 3 ? 594 : mode == 1 ? 392 : 452; if (Rpn) h += mode == 1 ? 76 : 82; Fix(w + 2 * Edge, h + 2 * Edge);
        TopBar.Children.Clear(); Button hist = null, md = null; hist = Tool(SideSign, "History", () => K.Drop(hist, Tape())); md = Tool(0xE8EF, "Change mode", () => K.Drop(md, Modes()), 14); var tb = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 9, 10, 0) }; tb.Children.Add(hist); var mb = U.Dyn(new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Child = md, Margin = new Thickness(4, 0, 0, 0) }, Border.BackgroundProperty, "KeyBox"); tb.Children.Add(mb); TopBar.Children.Add(tb);
        big = U.T("0", 40); big.HorizontalAlignment = HorizontalAlignment.Right; big.TextTrimming = TextTrimming.None; small = U.T("", 15, false, "Text2"); small.HorizontalAlignment = HorizontalAlignment.Right; small.TextTrimming = TextTrimming.None; conv = bin = null; rows = null;
        if (Rpn) Stack();
        else
        {
            var bb = new Viewbox { Child = big, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Right, Height = 50 }; var sb = new Viewbox { Child = small, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Right, Height = 20 };
            var disp = new StackPanel { Margin = new Thickness(18, 0, 18, 8) }; disp.Children.Add(sb); disp.Children.Add(bb); DockPanel.SetDock(disp, Side.Top); body.Children.Add(disp);
        }
        if (mode == 3) { conv = new StackPanel { Margin = new Thickness(18, 0, 18, 10) }; DockPanel.SetDock(conv, Side.Top); body.Children.Add(conv); Conv(); }
        if (mode == 2) { bin = new StackPanel { Margin = new Thickness(18, 0, 18, 8) }; DockPanel.SetDock(bin, Side.Top); body.Children.Add(bin); var t = K.Tabs(new[] { "8", "10", "16" }, bits == 8 ? 0 : bits == 10 ? 1 : 2, i => { var v = Val(); bits = new[] { 8, 10, 16 }[i]; word = Txt(v); Build(); }); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 0, 0, 10); DockPanel.SetDock(t, Side.Top); body.Children.Add(t); }
        string[] keys; int cols;
        if (mode == 2) { cols = 6; keys = "AND OR D E F AC|NOR XOR A B C ÷|<< >> 7 8 9 ×|X<<Y X>>Y 4 5 6 −|NOT NEG 1 2 3 +|⌫ BIN FF 0 00 =".Split('|', ' '); }
        else
        {
            cols = mode == 1 ? 10 : 4; var basic = (Rpn ? "⌫ C % ÷|7 8 9 ×|4 5 6 −|1 2 3 +|± 0 . enter" : "⌫ AC % ÷|7 8 9 ×|4 5 6 −|1 2 3 +|± 0 . =").Split('|');
            var sci = (second ? "( ) mc m+ m− mr|2nd x² x³ xʸ yˣ 2ˣ|1/x √x ∛x ʸ√x logᵧ log₂|x! sin⁻¹ cos⁻¹ tan⁻¹ e EE|Rand sinh⁻¹ cosh⁻¹ tanh⁻¹ π Rad" : "( ) mc m+ m− mr|2nd x² x³ xʸ eˣ 10ˣ|1/x √x ∛x ʸ√x ln log₁₀|x! sin cos tan e EE|Rand sinh cosh tanh π Rad").Split('|');
            keys = basic.SelectMany((b, i) => (mode == 1 ? sci[i].Split(' ') : new string[0]).Concat(b.Split(' '))).ToArray();
        }
        // Square cells make the keys round.
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = cols, Margin = new Thickness(13, 0, 13, 14) }; if (cols == 4 && mode != 2) { g.Height = (w - 26) / 4 * (keys.Length / 4); g.VerticalAlignment = VerticalAlignment.Bottom; } foreach (var k in keys) g.Children.Add(KeyOf(k)); body.Children.Add(g); Draw();
    }
    FrameworkElement KeyOf(string k)
    {
        bool op1 = k.Length == 1 && "÷×−+=".Contains(k) || k == "enter", top = k == "AC" || k == "C" || k == "%" || k == "⌫", dig = k.Length == 1 && (char.IsDigit(k[0]) || "ABDEF.±".Contains(k) || mode == 2 && k == "C") || k == "FF" || k == "00"; bool off = Rpn && (k == "(" || k == ")"); if (mode == 2 && k == "C") top = false;
        if (mode == 2 && dig) off = bits < 16 && k.Any(c => c >= 'A' && c <= 'F') || bits == 8 && k.Any(c => c == '8' || c == '9');
        string face = k == "." ? K.Loc.NumberFormat.NumberDecimalSeparator : k == "±" ? "+/−" : k == "Rad" ? deg ? "Rad" : "Deg" : k;
        FrameworkElement t = k == "⌫" ? U.Icon(0xE750, 17, "Text") : U.T(face, op1 && k != "enter" ? 23 : face.Length > 3 ? 11.5 : dig && face.Length == 1 ? 20 : top ? 17 : 14, op1); t.HorizontalAlignment = HorizontalAlignment.Center; if (op1) ((TextBlock)t).Foreground = Brushes.White;
        var b = new Border { CornerRadius = new CornerRadius(mode == 0 || mode == 3 ? 27.7 : 24), Child = t, Margin = new Thickness(3), MinHeight = 30, MaxHeight = 150, BorderBrush = U.B(0xFFFFFF, 28), BorderThickness = new Thickness(1) }; if (op1) b.Background = U.B(0xFF8B00); else U.Dyn(b, Border.BackgroundProperty, top ? "KeyTop" : k == "2nd" && second ? "KeyOn" : dig ? "KeyDig" : "KeyFn");
        Button x = null; x = K.Bare(b, k == "⌫" ? "Delete" : k == "BIN" ? "Show or hide the bits" : face, () => Press(k)); x.IsEnabled = !off; if (off) x.Opacity = .4; x.HorizontalContentAlignment = HorizontalAlignment.Stretch; x.VerticalContentAlignment = VerticalAlignment.Stretch; x.Focusable = false; return x;
    }
    // ---- RPN: numbers wait on a stack, an operation takes the last ones ----
    TextBlock[] rows;
    void Stack()
    {
        rows = new TextBlock[4]; var g = new Grid { Margin = new Thickness(16, 2, 13, 10) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); var side = new[] { "x↔y", "R↓", "R↑", "drop" };
        for (int i = 0; i < 4; i++) { g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(mode == 1 ? 34 : 36) }); var t = rows[i] = U.T("", 23); t.TextTrimming = TextTrimming.None; var v = new Viewbox { Child = t, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 4, 0) }; Grid.SetRow(v, i); g.Children.Add(v); if (i > 0) { var l = U.Dyn(new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top }, Border.BackgroundProperty, "Track"); Grid.SetRow(l, i); g.Children.Add(l); } var s = side[i]; var lt = U.T(s, 12); lt.HorizontalAlignment = HorizontalAlignment.Center; var b = K.Bare(new Border { Width = 54, Height = 27, CornerRadius = new CornerRadius(14), Background = U.B(0x313437), BorderBrush = U.B(0xFFFFFF, 28), BorderThickness = new Thickness(1), Child = lt }, new[] { "Swap x and y", "Roll down", "Roll up", "Drop" }[i], () => Press(s)); b.Focusable = false; b.Margin = new Thickness(10, 0, 0, 0); Grid.SetRow(b, i); Grid.SetColumn(b, 1); g.Children.Add(b); }
        DockPanel.SetDock(g, Side.Top); body.Children.Add(g);
    }
    static readonly Dictionary<string, string> One = new Dictionary<string, string> { { "x²", "({0})^2" }, { "x³", "({0})^3" }, { "1/x", "1÷({0})" }, { "√x", "√({0})" }, { "∛x", "∛({0})" }, { "x!", "({0})!" }, { "eˣ", "e^({0})" }, { "10ˣ", "10^({0})" }, { "2ˣ", "2^({0})" } }, Two = new Dictionary<string, string> { { "+", "({1})+({0})" }, { "−", "({1})−({0})" }, { "×", "({1})×({0})" }, { "÷", "({1})÷({0})" }, { "xʸ", "({1})^({0})" }, { "yˣ", "({0})^({1})" }, { "ʸ√x", "({1})^(1÷({0}))" }, { "logᵧ", "ln({1})÷ln({0})" }, { "EE", "({1})×10^({0})" }, { "%", "({1})×({0})÷100" } };
    void Rp(string k)
    {
        bad = null; Func<int, string> at = i => i < st.Count ? Sum.Raw(st[i]) : "0"; Action<double> push = v => { if (lift || st.Count == 0) st.Insert(0, v); else st[0] = v; typed = ""; lift = true; };
        if (k.Length == 1 && (char.IsDigit(k[0]) || k == ".")) { if (typed == "") { if (lift || st.Count == 0) st.Insert(0, 0); lift = true; } if (k == "." && typed.Contains(".") || typed.Length > 18) return; typed = typed == "0" && k != "." ? k : (typed == "" && k == "." ? "0" : typed) + k; double v; double.TryParse(typed.Replace('−', '-'), NumberStyles.Any, CultureInfo.InvariantCulture, out v); st[0] = v; }
        else if (k == "enter" || k == "=") { if (st.Count > 0) st.Insert(0, st[0]); typed = ""; lift = false; } else if (k == "⌫") { if (typed.Length > 1 && typed != "0") { typed = typed.Substring(0, typed.Length - 1); if (typed == "−") typed = "0"; double v; double.TryParse(typed.Replace('−', '-'), NumberStyles.Any, CultureInfo.InvariantCulture, out v); st[0] = v; } else if (st.Count > 0) { st[0] = 0; typed = ""; lift = false; } }
        else if (k == "C" || k == "AC") { if (st.Count > 0 && (st[0] != 0 || typed != "")) st[0] = 0; else st.Clear(); typed = ""; lift = false; } else if (k == "±") { if (st.Count > 0) { st[0] = -st[0]; if (typed != "") typed = typed.StartsWith("−") ? typed.Substring(1) : "−" + typed; } }
        else if (k == "x↔y") { if (st.Count > 1) { var v = st[0]; st[0] = st[1]; st[1] = v; } typed = ""; lift = true; } else if (k == "R↓") { if (st.Count > 1) { var v = st[0]; st.RemoveAt(0); st.Add(v); } typed = ""; lift = true; } else if (k == "R↑") { if (st.Count > 1) { var v = st[st.Count - 1]; st.RemoveAt(st.Count - 1); st.Insert(0, v); } typed = ""; lift = true; } else if (k == "drop") { if (st.Count > 0) st.RemoveAt(0); typed = ""; lift = true; }
        else if (k == "2nd") { second = !second; Build(); return; } else if (k == "Rad") { deg = !deg; Build(); return; } else if (k == "mc") mem = 0; else if (k == "mr") push(mem); else if (k == "m+" || k == "m−") { if (st.Count > 0) mem += k == "m+" ? st[0] : -st[0]; typed = ""; lift = true; } else if (k == "Rand") push(new Random().NextDouble()); else if (k == "π") push(Math.PI); else if (k == "e") push(Math.E);
        else
        {
            string f = null; int n = 1; if (One.TryGetValue(k, out f)) { } else if (Two.TryGetValue(k, out f)) n = 2; else if (Regex.IsMatch(k, "^(sin|cos|tan|ln|log)")) f = k + "({0})"; if (f == null || st.Count < n) return; double v; var sum = string.Format(f, at(0), at(1)); if (!Try(sum, out v)) { bad = "Error"; Draw(); return; } if (double.IsNaN(v) || double.IsInfinity(v)) { bad = Sum.Show(v); Draw(); return; } tape.Add(new KeyValuePair<string, string>(sum, Sum.Raw(v))); if (k == "%") n = 1; st.RemoveRange(0, n); st.Insert(0, v); typed = ""; lift = true;
        }
        Draw();
    }
    static MenuItem Pic(MenuItem m, int glyph) { var t = U.Icon(glyph, 13); t.Width = 16; ((TextBlock)t).ClearValue(TextBlock.ForegroundProperty); m.Icon = t; return m; }
    ContextMenu Modes() { var n = new[] { "Basic", "Scientific", "Programmer", "Convert" }; return K.Menu(n.Select((t, i) => (object)Pic(K.Item(t, () => Mode(i), "Ctrl+" + (i + 1), i == mode), new[] { 0xE8EF, 0xE945, 0xE943, 0xE8AB }[i])).Concat(new object[] { new Separator(), K.Item("RPN Mode", () => { rpn = !rpn; if (!App.Testing) Reg.Set(@"HKCU\Software\MacamMac", "calcRpn", rpn ? 1 : 0); Build(); }, "Ctrl+R", rpn, mode < 2), K.Item("Show Thousands Separators", () => { Sum.Commas = !Sum.Commas; if (!App.Testing) Reg.Set(@"HKCU\Software\MacamMac", "calcCommas", Sum.Commas ? 1 : 0); Draw(); }, null, Sum.Commas) }).ToArray()); }
    ContextMenu Tape()
    {
        var m = new ContextMenu(); if (tape.Count == 0) m.Items.Add(K.Item("No History", () => { }, null, false, false));
        foreach (var t in tape.AsEnumerable().Reverse().Take(14)) { var x = t; m.Items.Add(K.Item(Sum.Pretty(x.Key) + "  =  " + Sum.Pretty(x.Value), () => { if (mode == 2) return; ex = x.Value; before = ""; done = true; Draw(); })); }
        if (tape.Count > 0) { m.Items.Add(new Separator()); m.Items.Add(K.Item("Clear History", () => tape.Clear())); } return m;
    }

    string tail = "";
    void Press(string k)
    {
        if (k == "BIN") { hideBits = !hideBits; ShowProg(); return; } if (Rpn) { Rp(k); return; } if (mode == 2) { Prog(k); ShowProg(); return; }
        bad = null; string num = @"(\d+\.?\d*|\.\d+)(E−?\d*)?$";
        if (k.Length == 1 && char.IsDigit(k[0])) { if (done) ex = ""; ex = Regex.IsMatch(ex, @"(^|[^\d.E])0$") ? ex.Substring(0, ex.Length - 1) + k : ex + k; }
        else if (k == ".") { if (done) ex = ""; var m = Regex.Match(ex, num); if (!m.Success) ex += "0."; else if (m.Value.IndexOf('.') < 0 && m.Value.IndexOf('E') < 0) ex += "."; }
        else if (k.Length == 1 && "+−×÷".Contains(k)) { if (ex == "" && k == "−") ex = "−"; else if (ex != "" && ex != "−" && !ex.EndsWith("(")) ex = Regex.Replace(ex, "[+−×÷^]+$", "") + k; else if (ex.EndsWith("(") && k == "−") ex += k; }
        else if (k == "AC") { ex = ""; before = ""; tail = ""; }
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
        else if (k == "yˣ") { if (ex != "") { tail = "^(" + ex + ")"; ex = ""; } }   // The exponent came first; what is typed next is the base.
        else if (ex != "" && (k == "%" || k == "x²" || k == "x³" || k == "xʸ" || k == "ʸ√x" || k == "x!" || k == "EE")) { if (Regex.IsMatch(ex, @"[\d.)πe!%]$")) ex += k == "%" ? "%" : k == "x²" ? "^2" : k == "x³" ? "^3" : k == "xʸ" ? "^" : k == "x!" ? "!" : k == "EE" ? "E" : "^(1÷"; }
        else if (k == "√x" || k == "∛x") { if (done) ex = ""; ex += k.Substring(0, 1) + "("; }
        else if (Regex.IsMatch(k, "^(sin|cos|tan|ln|log)")) { if (done) ex = ""; ex += k + "("; }
        bool was = done; done = false; if (was) before = ""; Draw();
    }
    bool Try(string x, out double v) { v = 0; if (x == "") return true; try { v = Sum.Of(x, deg); return true; } catch (FormatException) { return false; } catch (OverflowException) { return false; } }
    new void Equals()
    {
        double v; if (ex == "") return; if (tail != "") { ex = "(" + ex + ")" + tail; tail = ""; } if (!Try(ex, out v)) { bad = "Error"; Draw(); bad = null; return; }
        if (double.IsNaN(v) || double.IsInfinity(v)) { bad = Sum.Show(v); before = ex; Draw(); bad = null; ex = ""; return; }
        before = ex; var r = Sum.Raw(v); if (r != ex) tape.Add(new KeyValuePair<string, string>(ex, r)); ex = r; done = true; Draw();
    }
    void Draw()
    {
        if (mode == 2) { ShowProg(); return; } if (Rpn) { for (int i = 0; i < 4; i++) rows[i].Text = i == 3 && bad != null ? bad : 3 - i < st.Count ? i == 3 && typed != "" ? Sum.Pretty(typed) : st[3 - i] == Math.PI ? "π" : st[3 - i] == Math.E ? "e" : Sum.Show(st[3 - i]) : i == 3 ? "0" : ""; return; }
        big.Text = bad ?? (ex == "" ? "0" : done ? Sum.Pretty(ex) : Sum.Pretty(ex)); small.Text = done ? Sum.Pretty(before) : " "; if (conv != null) Conv();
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
            Func<Func<int>, Action<int>, FrameworkElement> unit = (get, set) => { var c = U.Pop(names, get(), i => { set(i); Conv(); }); c.HorizontalAlignment = HorizontalAlignment.Right; return c; }; conv.Children.Add(unit(() => from, i => from = i)); var mid = new Grid { Height = 32 }; mid.Children.Add(U.Dyn(new Border { Height = 1, VerticalAlignment = VerticalAlignment.Center }, Border.BackgroundProperty, "Track")); var kd = U.Pop(Kinds, unitKind, i => { unitKind = i; from = 0; to = 1; conv.Children.Clear(); Dispatcher.BeginInvoke((Action)Conv); }); System.Windows.Automation.AutomationProperties.SetName(kd, "Units"); var kb = new Border { Background = (Brush)U.Res["Win"], Child = kd, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(0, 0, 6, 0) }; mid.Children.Add(kb); var sw = Tool(0xE8CB, "Swap the units", () => { int q = from; from = to; to = q; conv.Children.Clear(); Conv(); }, 12); mid.Children.Add(new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = (Brush)U.Res["KeyBox"], HorizontalAlignment = HorizontalAlignment.Right, Child = sw }); conv.Children.Add(mid);
            var t = U.T("", 40); t.TextTrimming = TextTrimming.None; conv.Children.Add(new Viewbox { Child = t, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Right, Height = 50 }); conv.Children.Add(unit(() => to, i => to = i));
        }
        ((TextBlock)((Viewbox)conv.Children[2]).Child).Text = ok ? Sum.Show(r) : " ";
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
    bool hideBits;
    // The 64 bits under the number; clicking one turns it over.
    void ShowProg()
    {
        big.Text = bad ?? (bits == 10 ? Sum.Pretty(word) : word); small.Text = op == "" ? " " : op; bin.Children.Clear(); bin.Height = 74; if (hideBits) return; long v = Val(); for (int r = 0; r < 2; r++) { var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 32, Height = 19 }; for (int i = 31; i >= 0; i--) { int at = i + (1 - r) * 32; bool on = (v >> at & 1) != 0; var t = U.T(on ? "1" : "0", 11.5, on, on ? "Text" : "Text2"); t.HorizontalAlignment = HorizontalAlignment.Center; var b = K.Bare(new Border { Background = Brushes.Transparent, Child = t }, "Bit " + at + (on ? ", 1" : ", 0"), () => { word = Txt(Val() ^ 1L << at); fresh = true; ShowProg(); }); b.Focusable = false; g.Children.Add(b); } bin.Children.Add(g); var n = new Grid { Height = 16 }; foreach (var x in new[] { 31, 15, 0 }) { var t = U.T(x + (1 - r) * 32 + "", 9, false, "Text2"); t.HorizontalAlignment = x == 31 ? HorizontalAlignment.Left : x == 0 ? HorizontalAlignment.Right : HorizontalAlignment.Center; n.Children.Add(t); } bin.Children.Add(n); }
    }

    public void Check(string dir)
    {
        Func<string, double> f = x => Sum.Of(x, true); Action<string, double> eq = (x, v) => K.Must(Math.Abs(f(x) - v) < 1e-9, x + " = " + f(x));
        eq("0.1+0.2", .3); eq("2+3×4", 14); eq("200+10%", 220); eq("200−10%", 180); eq("50%×8", 4); eq("−2^2", -4); eq("2^3^2", 512); eq("(1+2)(3+4)", 21); eq("sin(30)", .5); eq("cos(90)", 0); eq("5!", 120); eq("2π", 2 * Math.PI); eq("1.5E3", 1500); eq("√(16)+∛(27)", 7); eq("8^(1÷3)", 2); eq("12÷", 12); eq("log₂(8)", 3); eq("(−3)×2", -6); eq("(−8)^(1÷3)", -2); K.Must(double.IsInfinity(f("1÷0")), "1/0");
        Action<string> keys = t => { foreach (var k in t.Split(' ')) Press(k); }; keys("AC 1 2 + 7 ="); K.Must(ex == "19", "12+7 → " + ex); App.Shot(dir + "/calc-basic.png"); keys("AC 5 ± × 3 ="); K.Must(ex == "−15", "-5×3 → " + ex); keys("AC 9 + ± "); keys("AC 2 yˣ 3 ="); K.Must(ex == "9", "2 yˣ 3 → " + ex); keys("AC 1 . . 5 + + 2 ="); K.Must(ex == "3.5", "1.5+2 → " + ex);
        Mode(1); keys("AC √x 1 6 ) + 2 xʸ 3 ="); K.Must(ex == "12", "√16+2³ → " + ex); second = true; Build(); App.Shot(dir + "/calc-sci.png"); second = false; Mode(2); keys("AC 1 2 AND 1 0 ="); K.Must(word == "8", "12 and 10 → " + word); bits = 16; word = Txt(255); Build(); K.Must(word == "FF", "hex"); App.Shot(dir + "/calc-prog.png");
        Mode(3); K.Must(Math.Abs(Conversion(0, 7, 3, 1) - 1.609344) < 1e-9 && Conversion(2, 1, 0, 212) == 100, "convert"); keys("AC 1 2 ."); App.Shot(dir + "/calc-convert.png"); Mode(2); bits = 10; keys("AC 5"); K.Must(Val() == 5, "five"); word = Txt(Val() ^ 1L << 63); K.Must(Val() < 0, "highest bit"); Mode(0); keys("AC 1 2 3 4 5 × 6"); rpn = true; Mode(1); keys("8 enter"); keys("π 4 enter 3"); App.Shot(dir + "/calc-rpn.png"); keys("+"); K.Must(st[0] == 7 && st[1] == Math.PI, "RPN 4 3 +"); keys("drop x↔y 2 xʸ"); K.Must(st[0] == 64, "RPN 8 2 xʸ = " + st[0]); keys("9 √x −"); K.Must(st[0] == 61, "RPN 64 √9 −"); keys("R↓ R↑"); K.Must(st[0] == 61, "RPN roll"); keys("C C"); K.Must(st.Count == 0, "RPN clear"); Mode(0); App.Shot(dir + "/calc-rpn-basic.png");
    }
}
