// Building blocks of the pages: groups of rows with switches, sliders and pop-up menus.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

static class U
{
    public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
    public static ResourceDictionary Res;
    public const uint Blue = 0x0A84FF, Gray = 0x8E8E93, Green = 0x30D158, Dark = 0x1C1C1E, Purple = 0xBF5AF2, Pink = 0xFF2D55,
        Red = 0xFF3B30, Indigo = 0x5E5CE6, Teal = 0x30B0C7, Cyan = 0x32ADE6, Orange = 0xFF9500;

    public static Color C(uint rgb, byte a = 255) { return Color.FromArgb(a, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb); }
    public static SolidColorBrush B(uint rgb, byte a = 255) { var b = new SolidColorBrush(C(rgb, a)); b.Freeze(); return b; }
    public static T Dyn<T>(T e, DependencyProperty p, string key) where T : FrameworkElement { e.SetResourceReference(p, key); return e; }

    // look: 0 Golden Gate, 1 Tahoe, 2 Sequoia, 3 Leopard.
    public static void Theme(bool light, uint accent, bool glass, int look)
    {
        Action<string, uint, byte> s = (k, c, a) => Res[k] = B(c, a); bool wall = glass && (look == 1 || look == 2);
        s("Accent", accent, 255);
        s("Text", light ? 0x1D1D1Fu : 0xF2F2F4u, 255); s("Text2", light ? 0x66666Bu : 0x9A9A9Fu, 255);
        s("Win", light ? 0xF2F2F4u : look == 2 ? 0x232425u : 0x1E1E1Eu, 255); s("SideBg", light ? 0xF7F7FAu : 0x242426u, wall ? light ? (byte)230 : look == 1 ? (byte)150 : (byte)105 : (byte)255);
        s("Card", light ? 0xFFFFFFu : look == 2 ? 0x292A2Bu : 0x2C2C2Du, 255); s("Line", light ? 0x000000u : 0xFFFFFFu, light ? (byte)22 : (byte)20);
        s("Edge", light ? 0x000000u : 0xFFFFFFu, 38); s("Ctl", light ? 0x000000u : 0xFFFFFFu, light ? (byte)18 : (byte)30);
        s("Track", light ? 0x000000u : 0xFFFFFFu, light ? (byte)36 : (byte)52); s("Press", light ? 0x000000u : 0xFFFFFFu, 30);
        s("Menu", light ? 0xF7F7F9u : 0x333335u, 255); s("Bar", light ? 0x000000u : 0xFFFFFFu, 90);
        if (look != 3) return;
        s("SideBg", 0xD6DDE5, 255); s("Edge", 0x000000, 90); s("Card", 0xF7F7F7, 255); Res["Win"] = new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(0xC9C9C9), 0), new GradientStop(C(0xA9A9A9), .08), new GradientStop(C(0xEDEDED), .0801), new GradientStop(C(0xEDEDED), 1) }, 90);
    }

    public static TextBlock T(string s, double size = 13, bool bold = false, string brush = "Text", bool wrap = false)
    {
        var t = new TextBlock { Text = s ?? "", FontSize = size, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis };
        if (bold) t.FontWeight = FontWeights.SemiBold;
        return Dyn(t, TextBlock.ForegroundProperty, brush);
    }

    // The small rounded square with a white symbol in front of a name.
    public static FrameworkElement Badge(int glyph, uint color, double size = 20)
    {
        var top = C(color); Func<byte, byte> li = v => (byte)Math.Min(255, v + 28);
        var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * .26), VerticalAlignment = VerticalAlignment.Center,
            Background = new LinearGradientBrush(Color.FromRgb(li(top.R), li(top.G), li(top.B)), top, 90) };
        if (color == Dark) { b.BorderThickness = new Thickness(.7); Dyn(b, Border.BorderBrushProperty, "Edge"); }
        if (glyph == 1)
            b.Child = new Path { Data = Geometry.Parse("M10,3.5A6.5,6.5 0 1 1 10,16.5A6.5,6.5 0 1 1 10,3.5M10,5A5,5 0 0 0 10,15Z"), Fill = Brushes.White, Width = size, Height = size, Stretch = Stretch.None, LayoutTransform = new ScaleTransform(size / 20, size / 20) };
        else if (glyph == '@')
            b.Child = new TextBlock { Text = "@", Foreground = Brushes.White, FontSize = size * .68, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, size * .1) };
        else
            b.Child = new TextBlock { Text = ((char)glyph).ToString(), FontFamily = Icons, Foreground = Brushes.White, FontSize = size * .62, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        return b;
    }

    public static FrameworkElement Icon(int glyph, double size = 13, string brush = "Text2")
    {
        var t = T(((char)glyph).ToString(), size, false, brush); t.FontFamily = Icons; return t;
    }

    public static Border Group(params UIElement[] rows) { return Group((IEnumerable<UIElement>)rows); }
    public static Border Group(IEnumerable<UIElement> rows)
    {
        var p = new StackPanel();
        foreach (var r in rows.Where(r => r != null))
        {
            if (p.Children.Count > 0) p.Children.Add(Dyn(new Border { Height = 1, Margin = new Thickness(12, 0, 12, 0) }, Border.BackgroundProperty, "Line"));
            p.Children.Add(r);
        }
        return Dyn(new Border { CornerRadius = new CornerRadius(12), Child = p, Margin = new Thickness(0, 0, 0, 16) }, Border.BackgroundProperty, "Card");
    }

    public static TextBlock Head(string s) { var t = T(s, 13, true); t.Margin = new Thickness(10, 6, 10, 8); return t; }
    public static TextBlock Note(string s) { var t = T(s, 11, false, "Text2", true); t.Margin = new Thickness(12, -8, 12, 16); return t; }
    public static StackPanel Page(params UIElement[] parts)
    {
        var p = new StackPanel(); foreach (var x in parts.Where(x => x != null)) p.Children.Add(x); return p;
    }
    public static FrameworkElement Right(params UIElement[] parts)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var x in parts.Where(x => x != null)) { ((FrameworkElement)x).Margin = new Thickness(8, 0, 0, 0); p.Children.Add(x); }
        return p;
    }

    public static FrameworkElement Row(string label, UIElement right = null, string sub = null, UIElement icon = null)
    {
        var g = new Grid { MinHeight = 40, Margin = new Thickness(12, 0, 12, 0) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 90 });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (icon != null) { ((FrameworkElement)icon).Margin = new Thickness(0, 0, 10, 0); g.Children.Add(icon); }
        var l = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 7, 14, 7) };
        l.Children.Add(T(label));
        if (!string.IsNullOrEmpty(sub)) l.Children.Add(T(sub, 11, false, "Text2", true));
        Grid.SetColumn(l, 1); g.Children.Add(l);
        if (right != null)
        {
            if (right is ToggleButton || right is Selector || right is RangeBase) AutomationProperties.SetName(right, label);
            ((FrameworkElement)right).VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(right, 2); g.Children.Add(right);
        }
        return g;
    }

    public static FrameworkElement Val(string label, string value, string sub = null)
    {
        var v = T(value, 13, false, "Text2"); v.MaxWidth = 300; v.ToolTip = value; return Row(label, v, sub);
    }

    // A value that takes a moment to read.
    public static FrameworkElement Later(string label, Func<string> read)
    {
        var v = T("…", 13, false, "Text2"); v.MaxWidth = 300;
        Async(read, s => { v.Text = s; v.ToolTip = s; }); return Row(label, v);
    }

    public static FrameworkElement Click(FrameworkElement row, Action a, string name)
    {
        var b = new Button { Style = (Style)Res["Bare"], Content = row };
        AutomationProperties.SetName(b, name); b.Click += (s, e) => a(); return b;
    }

    public static FrameworkElement Nav(string label, string page, int glyph = 0, uint color = 0, string value = null, string sub = null)
    {
        return Click(Row(label, Right(value == null ? null : T(value, 13, false, "Text2"), Icon(0xE76C, 10)), sub, glyph == 0 ? null : Badge(glyph, color, 24)), () => App.Win.Go(page), label);
    }

    // Opens the page of Windows that holds this setting; the arrow says so.
    public static FrameworkElement Link(string label, string target, int glyph = 0, uint color = 0, string sub = null)
    {
        var a = Icon(0xE8A7, 11); a.ToolTip = "Opens in Windows Settings";
        return Click(Row(label, a, sub, glyph == 0 ? null : Badge(glyph, color, 24)), () => Open(target), label);
    }

    public static void Open(string target, string args = null)
    {
        try { Process.Start(new ProcessStartInfo(target, args ?? "") { UseShellExecute = true }); }
        catch (Exception e) { App.Win.Tell("This can't be opened", e.Message); }
    }

    public static ToggleButton Switch(bool on, Action<bool> set, bool enabled = true)
    {
        var t = new ToggleButton { Style = (Style)Res["Switch"], IsChecked = on, IsEnabled = enabled };
        t.Click += (s, e) => Try(() => set(t.IsChecked == true), () => t.IsChecked = !t.IsChecked); return t;
    }

    public static void Try(Action a, Action undo = null)
    {
        try { a(); }
        catch (Exception e) { if (undo != null) undo(); App.Win.Tell("The setting couldn't be changed", (e.InnerException ?? e).Message); }
    }

    public static FrameworkElement Toggle(string label, bool on, Action<bool> set, string sub = null) { return Row(label, Switch(on, set), sub); }

    public static ComboBox Pop(IEnumerable<string> items, int sel, Action<int> set)
    {
        var c = new ComboBox { Style = (Style)Res["Pop"], ItemsSource = items.ToList(), SelectedIndex = sel, MinWidth = 60, Height = 26 };
        int last = sel;
        c.SelectionChanged += (s, e) =>
        {
            int now = c.SelectedIndex; if (now == last || now < 0) return;
            int old = last; last = now; Try(() => set(now), () => { last = old; c.SelectedIndex = old; });
        };
        return c;
    }
    public static FrameworkElement Popup(string label, IEnumerable<string> items, int sel, Action<int> set, string sub = null) { return Row(label, Pop(items, sel, set), sub); }

    // live: while dragging; otherwise once, on release.
    public static Slider Range(double min, double max, double v, Action<double> set, bool live, double width = 200)
    {
        var s = new Slider { Style = (Style)Res["Range"], Minimum = min, Maximum = max, Value = v, Width = width, SmallChange = (max - min) / 20, LargeChange = (max - min) / 10 };
        bool dirty = false; Action apply = () => { if (dirty) { dirty = false; Try(() => set(s.Value)); } };
        s.ValueChanged += (o, e) => { dirty = true; if (live || Mouse.LeftButton != MouseButtonState.Pressed) apply(); };
        s.PreviewMouseLeftButtonUp += (o, e) => s.Dispatcher.BeginInvoke(apply);
        s.LostMouseCapture += (o, e) => apply();
        return s;
    }

    public static FrameworkElement SliderRow(string label, double min, double max, double v, Action<double> set, bool live = false, string lo = null, string hi = null, int gLo = 0, int gHi = 0, double def = double.NaN)
    {
        var r = Range(min, max, v, set, live); AutomationProperties.SetName(r, label);
        if (gLo != 0) return Row(label, Right(Icon(gLo, 13), r, Icon(gHi, 15)));
        if (lo == null) return Row(label, r);
        var p = new StackPanel { Margin = new Thickness(0, 6, 0, 6) }; p.Children.Add(r);
        var d = new DockPanel(); var h = T(hi, 10, false, "Text2"); DockPanel.SetDock(h, System.Windows.Controls.Dock.Right); d.Children.Add(h); d.Children.Add(T(lo, 10, false, "Text2"));
        p.Children.Add(d);
        if (!double.IsNaN(def)) { var m = T("Default", 10, false, "Text2"); var x = 12 + 176 * (def - min) / (max - min); m.HorizontalAlignment = HorizontalAlignment.Left; m.Margin = new Thickness(Math.Max(34, Math.Min(130, x - 18)), 0, 0, 0); d.Children.Clear(); var g = new Grid { Width = 200 }; h.HorizontalAlignment = HorizontalAlignment.Right; g.Children.Add(T(lo, 10, false, "Text2")); g.Children.Add(m); g.Children.Add(h); d.Children.Add(g); }
        return Row(label, p);
    }

    public static Button Btn(string s, Action a, bool primary = false)
    {
        var b = new Button { Style = (Style)Res["Push"], Content = s };
        if (primary) { Dyn(b, Control.BackgroundProperty, "Accent"); b.Foreground = Brushes.White; }
        b.Click += (o, e) => Try(a); return b;
    }
    public static FrameworkElement Buttons(params UIElement[] b) { var r = Right(b); r.Margin = new Thickness(0, 0, 0, 16); return r; }

    // The card at the top of a page: big symbol, name and one sentence.
    public static FrameworkElement Hero(int glyph, uint color, string title, string text)
    {
        var p = new StackPanel { Margin = new Thickness(20, 18, 20, 18) };
        var b = Badge(glyph, color, 52); b.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(b);
        var t = T(title, 17, true); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 9, 0, 3); p.Children.Add(t);
        var d = T(text, 12, false, "Text2", true); d.TextAlignment = TextAlignment.Center; d.HorizontalAlignment = HorizontalAlignment.Center; d.MaxWidth = 390; p.Children.Add(d);
        return Group(p);
    }

    public static int Pending;
    public static void Async<R>(Func<R> work, Action<R> done, Action<Exception> fail = null)
    {
        Pending++; var d = App.Win.Dispatcher;
        Task.Run(() =>
        {
            R r = default(R); Exception ex = null;
            try { r = work(); } catch (Exception e) { ex = e; }
            d.BeginInvoke((Action)(() =>
            {
                Pending--;
                if (ex != null) { Debug.WriteLine(ex); App.Log(ex); if (fail != null) fail(ex.InnerException ?? ex); }
                else done(r);
            }));
        });
    }

    public static Image Pic(ImageSource s, double size) { var i = new Image { Source = s, Width = size, Height = size }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); return i; }
}
