// What the stage 1 apps (Stickies, TextEdit, Chess, ...) share on top of Kit.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

static class X
{
    public static ScrollViewer Scroll(FrameworkElement c) { c.VerticalAlignment = VerticalAlignment.Top; return new ScrollViewer { Style = (Style)U.Res["Over"], Content = c }; }
    public static FrameworkElement Empty(string s) { var t = U.T(s, 15, false, "Text2", true); t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; t.Margin = new Thickness(30); return t; }
    // A row of the side list: a name and a smaller line under it.
    public static ListBoxItem Item(string title, string sub, object tag, double width = 200)
    {
        var p = new StackPanel { Width = width }; p.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis });
        if (!string.IsNullOrEmpty(sub)) p.Children.Add(new TextBlock { Text = sub, FontSize = 12, Opacity = .7, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
        var i = new ListBoxItem { Content = p, Tag = tag, Height = string.IsNullOrEmpty(sub) ? 30 : 48 }; AutomationProperties.SetName(i, title); return i;
    }
    public static ListBoxItem Plain(string title, object tag) { var i = new ListBoxItem { Content = U.T(title), Tag = tag, Height = 28 }; AutomationProperties.SetName(i, title); return i; }
    // Saves a short moment after the last change.
    public static DispatcherTimer Later(Action a, int ms = 600) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); a(); }; return t; }
    public static void Again(DispatcherTimer t) { t.Stop(); t.Start(); }
    // Every row of a WMI query as name=value text.
    public static List<Dictionary<string, string>> Wmi(string query, string scope = @"root\cimv2")
    {
        var all = new List<Dictionary<string, string>>();
        using (var s = new ManagementObjectSearcher(scope, query))
            foreach (ManagementObject o in s.Get())
                using (o) { var d = new Dictionary<string, string>(); foreach (var p in o.Properties) d[p.Name] = p.Value == null ? "" : p.Value is Array ? string.Join(", ", ((Array)p.Value).Cast<object>()) : p.Value.ToString(); all.Add(d); }
        return all;
    }
    public static string Get(Dictionary<string, string> d, string k) { string v; return d != null && d.TryGetValue(k, out v) ? v.Trim() : ""; }
    public static double Num(string s) { double d; return double.TryParse(s, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out d) ? d : 0; }
    // Rows of label and value, the empty ones left out.
    public static Border Info(params string[] pairs)
    {
        var rows = new List<UIElement>(); for (int i = 0; i + 1 < pairs.Length; i += 2) if (!string.IsNullOrEmpty(pairs[i + 1])) rows.Add(U.Val(pairs[i], pairs[i + 1]));
        return U.Group(rows);
    }
    public static string Initials(string name) { var w = (name ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); return w.Length == 0 ? "?" : (w[0].Substring(0, 1) + (w.Length > 1 ? w[w.Length - 1].Substring(0, 1) : "")).ToUpper(); }
}

// A table as macOS draws it: small headings, striped rows, the chosen row in blue. Only the rows on screen exist.
class Row : System.ComponentModel.INotifyPropertyChanged
{
    public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged; public string[] C { get; set; } public object Tag; public Brush Dot { get; set; } public ImageSource Icon { get; set; }
    public void Take(Row o) { Tag = o.Tag; bool icon = Icon != o.Icon, dot = Dot != o.Dot, c = !C.SequenceEqual(o.C); Icon = o.Icon; Dot = o.Dot; C = o.C; if (PropertyChanged == null) return; if (icon) PropertyChanged(this, new System.ComponentModel.PropertyChangedEventArgs("Icon")); if (dot) PropertyChanged(this, new System.ComponentModel.PropertyChangedEventArgs("Dot")); if (c) PropertyChanged(this, new System.ComponentModel.PropertyChangedEventArgs("C")); }
}
class Table : DockPanel
{
    public readonly ListBox List; readonly TextBlock[] heads; readonly string[] names; public Action<int> Sort; public Action<Row> Pick;
    // cols: "Name:120" or "Name:*" or "Name:-70" (at the right side of its column) or "Name:=70" (in the middle). lead: "dot" puts a colored dot in front, "icon" a picture, and then the stripes go from edge to edge.
    public Table(bool mono, string lead, params string[] cols)
    {
        Func<string, string> esc = s => System.Security.SecurityElement.Escape(s); var defs = ""; var cells = ""; heads = new TextBlock[cols.Length]; names = cols.Select(c => c.Split(':')[0]).ToArray(); bool flat = lead == "icon"; int lw = flat ? 24 : 18; var hg = new Grid { Height = 24, Margin = new Thickness(18, 0, 18, 0) }; if (lead != "") { defs += "<ColumnDefinition Width='" + lw + "'/>"; hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(lw) }); cells += flat ? "<Image Width='16' Height='16' HorizontalAlignment='Left' Source='{Binding Icon}'/>" : "<Ellipse Width='8' Height='8' HorizontalAlignment='Left' Fill='{Binding Dot}'/>"; } int o = lead != "" ? 1 : 0;
        for (int i = 0; i < cols.Length; i++)
        {
            var w = cols[i].Split(':')[1]; bool right = w.StartsWith("-"), mid = w.StartsWith("="); if (right || mid) w = w.Substring(1); defs += "<ColumnDefinition Width='" + w + "'/>"; hg.ColumnDefinitions.Add(new ColumnDefinition { Width = w == "*" ? new GridLength(1, GridUnitType.Star) : new GridLength(X.Num(w)) }); cells += "<TextBlock Grid.Column='" + (i + o) + "' Text='{Binding C[" + i + "]}' TextTrimming='CharacterEllipsis' VerticalAlignment='Center' Margin='0,0,10,0' TextAlignment='" + (right ? "Right" : mid ? "Center" : "Left") + "'/>"; int at = i;
            var h = heads[i] = U.T(names[i], 11.5, false, "Text2"); h.TextAlignment = right ? TextAlignment.Right : mid ? TextAlignment.Center : TextAlignment.Left; h.Margin = new Thickness(0, 0, 10, 0); var b = new Border { Background = Brushes.Transparent, Child = h }; b.MouseLeftButtonUp += (s, e) => { if (Sort != null) Sort(at); }; Grid.SetColumn(b, i + o); hg.Children.Add(b); if (i > 0) { var l = U.Dyn(new Border { Width = 1, Height = 14, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-7, 0, 0, 0) }, Border.BackgroundProperty, "Line"); Grid.SetColumn(l, i + o); hg.Children.Add(l); }
        }
        var hb = U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 0, 1), Child = hg }, Border.BorderBrushProperty, "Line"); SetDock(hb, System.Windows.Controls.Dock.Top); Children.Add(hb);
        const string ns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'"; List = new ListBox { Style = (Style)U.Res["Long"], Padding = flat ? new Thickness(0) : new Thickness(8, 2, 8, 8), AlternationCount = 2, FontSize = 12 }; ScrollViewer.SetHorizontalScrollBarVisibility(List, ScrollBarVisibility.Disabled); if (mono) List.FontFamily = new FontFamily("Cascadia Mono, Consolas"); U.Dyn(List, Control.ForegroundProperty, "Text");
        List.ItemTemplate = (DataTemplate)System.Windows.Markup.XamlReader.Parse("<DataTemplate " + ns + "><Grid Height='22' Margin='" + (flat ? 18 : 10) + ",0'><Grid.ColumnDefinitions>" + defs + "</Grid.ColumnDefinitions>" + cells + "</Grid></DataTemplate>");
        List.ItemContainerStyle = (Style)System.Windows.Markup.XamlReader.Parse("<Style " + ns + " TargetType='ListBoxItem'><Setter Property='HorizontalContentAlignment' Value='Stretch'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'><Border x:Name='B' CornerRadius='" + (flat ? 0 : 6) + "' Background='Transparent'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='ItemsControl.AlternationIndex' Value='1'><Setter TargetName='B' Property='Background' Value='{DynamicResource Card}'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter TargetName='B' Property='Background' Value='#2563E1'/><Setter Property='Foreground' Value='White'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");
        Children.Add(List); List.SelectionChanged += (s, e) => { var r = List.SelectedItem as Row; if (r != null && Pick != null) Pick(r); };
    }
    public void Mark(int col, bool up) { for (int i = 0; i < heads.Length; i++) { heads[i].Text = names[i] + (i == col ? up ? "  \u25B4" : "  \u25BE" : ""); heads[i].FontWeight = i == col ? FontWeights.SemiBold : FontWeights.Normal; } }
    public void Show(IList<Row> rows) { live = null; List.ItemsSource = rows; }
    // For lists that change every moment: the rows stay and only their words change, so nothing jumps or blinks.
    System.Collections.ObjectModel.ObservableCollection<Row> live;
    public void Change(IList<Row> rows, int sel) { if (live == null) List.ItemsSource = live = new System.Collections.ObjectModel.ObservableCollection<Row>(); while (live.Count > rows.Count) live.RemoveAt(live.Count - 1); for (int i = 0; i < rows.Count; i++) if (i < live.Count) live[i].Take(rows[i]); else live.Add(rows[i]); if (List.SelectedIndex != sel) List.SelectedIndex = sel; }
}

// Colors in other spaces. The screen's own values are read as sRGB.
static class Tone
{
    static double Lin(double v) { return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); }
    static double Enc(double v) { return v < 0 ? 0 : v > 1 ? 1 : v <= .0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - .055; }
    static readonly double[] Srgb = { .4124564, .3575761, .1804375, .2126729, .7151522, .0721750, .0193339, .1191920, .9503041 }, ToSrgb = { 3.2404542, -1.5371385, -.4985314, -.9692660, 1.8760108, .0415560, .0556434, -.2040259, 1.0572252 }, ToP3 = { 2.4934969, -.9313836, -.4027108, -.8294890, 1.7626641, .0236247, .0358458, -.0761724, .9568845 }, ToAdobe = { 2.0413690, -.5649464, -.3446944, -.9692660, 1.8760108, .0415560, .0134474, -.1183897, 1.0154096 };
    static double[] Mul(double[] m, double[] v) { return new[] { m[0] * v[0] + m[1] * v[1] + m[2] * v[2], m[3] * v[0] + m[4] * v[1] + m[5] * v[2], m[6] * v[0] + m[7] * v[1] + m[8] * v[2] }; }
    public static double[] Xyz(Color c) { return Mul(Srgb, new[] { Lin(c.R / 255.0), Lin(c.G / 255.0), Lin(c.B / 255.0) }); }
    static byte B8(double v) { return (byte)Math.Round(Math.Max(0, Math.Min(1, v)) * 255); }
    public static Color FromXyz(double[] v) { var r = Mul(ToSrgb, v); return Color.FromRgb(B8(Enc(r[0])), B8(Enc(r[1])), B8(Enc(r[2]))); }
    public static double[] P3(Color c) { return Mul(ToP3, Xyz(c)).Select(Enc).ToArray(); }
    public static double[] Adobe(Color c) { return Mul(ToAdobe, Xyz(c)).Select(v => Math.Pow(Math.Max(0, Math.Min(1, v)), 1 / 2.19921875)).ToArray(); }
    static double F(double t) { return t > .008856452 ? Math.Pow(t, 1 / 3.0) : t / .128418549 + 4 / 29.0; }
    static double Fi(double t) { return t > 6 / 29.0 ? t * t * t : .128418549 * (t - 4 / 29.0); }
    public static double[] Lab(Color c) { var v = Xyz(c); double x = F(v[0] / .95047), y = F(v[1]), z = F(v[2] / 1.08883); return new[] { 116 * y - 16, 500 * (x - y), 200 * (y - z) }; }
    public static Color FromLab(double l, double a, double b) { double y = (l + 16) / 116; return FromXyz(new[] { .95047 * Fi(y + a / 500), Fi(y), 1.08883 * Fi(y - b / 200) }); }
}
