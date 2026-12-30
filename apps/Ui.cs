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

    public static bool GrayPage;   // Journal: white cards on a gray page.
    public static bool BlueSide;   // System Settings marks its page in the accent color; the other apps in gray, as on macOS Tahoe.
    public static int SideMark;   // The chosen sidebar row on Tahoe: 0 colored words on gray, 1 white on the accent color, 2 plain words, 3 as 0 but as 1 on Golden Gate.
    public static uint SideInk;   // The color of those words, 0: the accent color.
    public static uint Own;   // An accent color of the app itself, 0: the one chosen in System Settings.
    public static int Look = 1;   // 0 Golden Gate, 1 Tahoe, 2 Sequoia, 3 Leopard.
    public static bool Borders;   // Accessibility > Display > Show borders.
    public static bool Light, RefDark;   // RefDark: an app whose reference picture is dark.
    public static byte Film = 185;   // The sidebar: enough of its color to read on, the rest is what is behind the window; 255 when see-through apps are off.
    public static uint SideTone = 0xFAFAFA, WinTone, LightTone;   // WinTone: the window color of an app that is always dark.
    // look: 0 Golden Gate, 1 Tahoe, 2 Sequoia, 3 Leopard.
    public static void Theme(bool light, uint accent, int look)
    {
        var r = new ResourceDictionary(); Action<string, uint, byte> s = (k, c, a) => r[k] = B(c, a);
        Light = light; Look = look; s("Accent", accent, 255); r["Gloss"] = Brushes.Transparent; s("SideCap", 0x6E7C8C, 255);
        s("KeyTop", light ? 0xC3C8CBu : 0x717576u, 255); s("KeyOn", light ? 0x9FA5A9u : 0x9A9D9Eu, 255); s("KeyDig", light ? 0xE3E6E8u : 0x464B4Eu, 255); s("KeyFn", light ? 0xD3D7DAu : 0x313437u, 255); s("KeyBox", light ? 0xE9EBEDu : 0x181B1Du, 255);   // Calculator.
        s("Text", light ? 0x1D1D1Fu : 0xF2F2F4u, 255); s("Text2", look == 3 && !RefDark ? 0x55555Au : light ? 0x7B7B80u : 0x9A9A9Fu, 255);
        s("Win", light ? 0xF2F2F4u : look == 2 ? 0x232425u : 0x1E1E1Eu, 255); s("SideBg", light ? SideTone : 0x242426u, Film);
        s("Card", light ? 0xFFFFFFu : look == 2 ? 0x292A2Bu : 0x2C2C2Du, 255); s("Line", light ? 0x000000u : 0xFFFFFFu, light ? (byte)22 : (byte)20);
        s("Start", light ? look == 0 ? 0xE5E4E4u : 0xE2E4E6u : 0x1E1E1Eu, 255); s("StartBar", light ? look == 0 ? 0xEDECECu : 0xE2E4E6u : look == 0 ? 0x2B2B2Du : 0x1E1E1Eu, 255); s("SafCard", light ? look == 0 ? 0xF9F9F9u : 0xF8F9FBu : 0x2F2F31u, 255); s("Tile", light ? 0xF2F2F2u : 0x3A3A3Cu, 255); s("StartInk", light ? 0x454545u : 0xEBEBEDu, 255);   // Safari's start page.
        s("Edge", light ? 0x000000u : 0xFFFFFFu, 38); s("Ctl", light ? 0x000000u : 0xFFFFFFu, light ? (byte)18 : (byte)30);
        s("Track", light ? 0x000000u : 0xFFFFFFu, light ? (byte)36 : (byte)52); s("Press", light ? 0x000000u : 0xFFFFFFu, 30);
        s("Menu", light ? 0xF7F7F9u : 0x333335u, 255); s("Bar", light ? 0x000000u : 0xFFFFFFu, 90);
        s("Paper", light ? 0xFFFFFFu : 0x333335u, 255); s("Strip", light ? 0xF1F1F3u : look == 2 ? 0x292A2Bu : 0x2C2C2Du, 255); s("Odd", light ? 0x000000u : 0xFFFFFFu, 11); s("Land", light ? 0xFFFFFFu : 0x5A5A5Eu, 255); s("Night", 0x000000, light ? (byte)38 : (byte)90);
        if (light && !BlueSide && !GrayPage) { s("Win", 0xFFFFFF, 255); s("Card", 0xF4F4F6, 255); }   // Pages are white on macOS Tahoe, only System Settings is gray.
        if (WinTone != 0 && !light) s("Win", WinTone, 255); if (LightTone != 0 && light) s("Win", LightTone, 255);
        bool blue = Solid(look); r["Sel"] = blue ? r["Accent"] : light ? B(0x000000, 23) : look == 1 ? B(0xFFFFFF, 30) : r["Track"]; r["SelText"] = blue ? Brushes.White : look != 1 || SideMark == 2 ? r["Text"] : B(Shade(SideInk != 0 ? SideInk : accent, light ? -.14 : .42)); r["RowText"] = blue ? Brushes.White : r["Text"]; s("Caps", light ? 0xFFFFFFu : 0x333335u, 255);
        s("Rim", light ? 0x000000u : 0xFFFFFFu, light ? (byte)26 : (byte)34);
        foreach (var t in Tints) r["Tint" + t.Key] = look == 1 ? r["Text"] : r["Accent"];
        r["Outline"] = Brushes.Transparent; if (Borders) { byte o = light ? (byte)120 : (byte)150; foreach (var k in new[] { "Outline", "Edge", "Rim" }) s(k, light ? 0x000000u : 0xFFFFFFu, o); s("Line", light ? 0x000000u : 0xFFFFFFu, 80); }
        if (look == 2)
        {
            // Sequoia: flat toolbars, a light gray window and a darker sidebar.
            r["Caps"] = r["Rim"] = Brushes.Transparent; if (light && LightTone == 0 && (BlueSide || GrayPage)) s("Win", 0xEDEDEC, 255); if (light) s("SideBg", 0xE1E0DF, Film);
        }
        r["WinTop"] = r["Win"]; r["SideTop"] = r["SideBg"]; if (look != 3 || RefDark) { Swap(r); return; }   // An app that is always dark keeps its own colors.
        // One gray title bar over the whole window, glossy blue for what is chosen, small gel buttons.
        uint pg = BlueSide || GrayPage ? 0xEDEDEDu : 0xFFFFFFu; s("Win", pg, 255); s("SideBg", 0xD6DDE5, 255); s("Edge", 0x000000, 90); s("Card", 0xF7F7F7, 255); s("Rim", 0x000000, 105); s("SelText", 0xFFFFFF, 255);
        r["WinTop"] = Bar(pg); r["SideTop"] = Bar(0xD6DDE5); r["Sel"] = Fall(0x4580C8, 0, 0x578ED2, .05, 0x1A57AD, 1); r["Caps"] = Fall(0xFDFDFD, 0, 0xE4E4E4, .5, 0xD2D2D2, 1);
        var gl = new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(0xFFFFFF, 200), 0), new GradientStop(C(0xFFFFFF, 60), .44), new GradientStop(C(0xFFFFFF, 0), .55), new GradientStop(C(0xFFFFFF, 120), 1) }, 90); gl.Freeze(); r["Gloss"] = gl; Swap(r);
    }
    // Darker words on a light sidebar, lighter ones on a dark one: the color alone reads badly on gray.
    static uint Shade(uint c, double k) { uint o = 0; for (int s = 0; s < 24; s += 8) { double v = c >> s & 255; o |= (uint)(k < 0 ? v * (1 + k) : v + (255 - v) * k) << s; } return o; }
    static bool Solid(int look) { return BlueSide || look == 3 || SideMark == 1 || SideMark == 3 && look == 0; }
    // The words and the sign of the chosen sidebar row take its color, whatever they are made of.
    static readonly HashSet<ListBoxItem> marked = new HashSet<ListBoxItem>();
    public static void Mark(ListBoxItem i, bool on)
    {
        var l = ItemsControl.ItemsControlFromItemContainer(i); if (BlueSide || Look == 3 || l == null || l.Style != Res["Side"]) return; foreach (var k in new[] { "Text", "Text2" }.Concat(Tints.Keys.Select(t => "Tint" + t))) i.Resources.Remove(k); if (!on) { marked.Remove(i); return; }
        marked.RemoveWhere(x => ItemsControl.ItemsControlFromItemContainer(x) == null); marked.Add(i); var ink = i.TryFindResource("SelText") as Brush ?? (Brush)Res["SelText"]; bool white = ink == Brushes.White; i.Resources["Text"] = ink; if (white) i.Resources["Text2"] = B(0xFFFFFF, 200); if (white || Look == 1) foreach (var t in Tints) i.Resources["Tint" + t.Key] = ink;
    }
    public static void Remark() { foreach (var i in marked.ToArray()) Mark(i, true); }
    // The signs in a sidebar: black on Tahoe, the accent color on the other models.
    static readonly Dictionary<string, uint> Tints = new Dictionary<string, uint> { { "Blue", 0x0A84FF }, { "Red", 0xFF453A }, { "Pink", 0xFF2D55 }, { "Orange", 0xFF9500 }, { "Yellow", 0xF5B800 }, { "Green", 0x30C552 }, { "Teal", 0x30B0C7 }, { "Indigo", 0x5E5CE6 }, { "Purple", 0xAF52DE }, { "Gray", 0x8E8E93 } };
    static readonly Dictionary<int, string> GlyphTints = new Dictionary<int, string> {
        { 0xE728, "Pink" }, { 0xE735, "Yellow" }, { 0xE718, "Orange" }, { 0xE8D6, "Pink" }, { 0xE93C, "Pink" }, { 0xE90B, "Pink" }, { 0xF0E2, "Purple" }, { 0xE77B, "Red" }, { 0xE8B9, "Teal" }, { 0xE8B2, "Indigo" }, { 0xE714, "Indigo" }, { 0xE80F, "Orange" }, { 0xE7F4, "Blue" }, { 0xEDA2, "Gray" },
        { 0xE8F1, "Orange" }, { 0xE902, "Green" }, { 0xF4A9, "Purple" }, { 0xE740, "Teal" }, { 0xE896, "Green" }, { 0xE8C8, "Gray" }, { 0xE70F, "Orange" }, { 0xED1A, "Gray" }, { 0xE786, "Red" }, { 0xE710, "Gray" }, { 0xE8D2, "Purple" }, { 0xE713, "Gray" }, { 0xE722, "Green" }, { 0xE749, "Gray" }, { 0xE8FE, "Teal" }, { 0xE16E, "Purple" }, { 0xE7F8, "Blue" }, { 0xE7F1, "Orange" }, { 0xE8EA, "Green" }, { 0xE74D, "Red" }, { 0xE823, "Blue" }, { 0xE707, "Green" } };
    public static string Tint(object sign) { string t; return sign is int && GlyphTints.TryGetValue((int)sign, out t) ? "Tint" + t : "TintBlue"; }
    // All colors at once: one by one, a window with thousands of files looks through all of them for each color.
    static void Swap(ResourceDictionary r) { var m = Res.MergedDictionaries; if (m.Count == 0) m.Add(r); else m[0] = r; }
    static Brush Fall(uint a, double x, uint b, double y, uint c, double z) { var g = new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(a), x), new GradientStop(C(b), y), new GradientStop(C(c), z) }, 90); g.Freeze(); return g; }
    // The gray of a Leopard title bar over the first 54 points, the page's own color below it.
    static Brush Bar(uint page)
    {
        var g = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(0, 100) };
        g.GradientStops.Add(new GradientStop(C(0xC5C5C5), 0)); g.GradientStops.Add(new GradientStop(C(0x969696), .53)); g.GradientStops.Add(new GradientStop(C(0x555555), .5301)); g.GradientStops.Add(new GradientStop(C(0x555555), .54)); g.GradientStops.Add(new GradientStop(C(page), .5401)); g.Freeze(); return g;
    }

    public static TextBlock T(string s, double size = 13, bool bold = false, string brush = "Text", bool wrap = false)
    {
        var t = new TextBlock { Text = s ?? "", FontSize = size, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis };
        if (bold) t.FontWeight = size >= 20 ? FontWeights.Bold : FontWeights.SemiBold;
        return Dyn(t, TextBlock.ForegroundProperty, brush);
    }

    // The small rounded square with a white symbol in front of a name.
    public static FrameworkElement Badge(int glyph, uint color, double size = 20)
    {
        var own = Emblem.For(glyph, color, size); if (own != null) return own;
        var top = C(color); Func<byte, byte> li = v => (byte)Math.Min(255, v + 28);
        var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * .26), VerticalAlignment = VerticalAlignment.Center,
            Background = new LinearGradientBrush(Color.FromRgb(li(top.R), li(top.G), li(top.B)), top, 90) };
        if (color == Dark) { b.BorderThickness = new Thickness(.7); Dyn(b, Border.BorderBrushProperty, "Edge"); }
        b.Child = new TextBlock { Text = ((char)glyph).ToString(), FontFamily = Icons, Foreground = Brushes.White, FontSize = size * .62, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        return b;
    }

    // The filled signs of macOS that Windows' icon font only has as outlines, in a 16 point square.
    public static readonly Dictionary<string, string> Signs = new Dictionary<string, string> {
        { "tray", "M3.2,3H12.8L15,8.6V12.2A1.3,1.3,0,0,1,13.7,13.5H2.3A1.3,1.3,0,0,1,1,12.2V8.6ZM4.1,4.4L2.7,8.3H5.4A2.6,2.2,0,0,0,10.6,8.3H13.3L11.9,4.4Z" },
        { "flag", "M3,1.6V14.6H4.4V9.8C6.6,8.6,8.6,10.8,13.4,9.4V2.6C9,4,6.8,1.6,4.4,2.4V1.6Z" },
        { "phone", "M4.2,1.5C3,2,1.6,3.4,1.8,5C2.4,9.6,6.4,13.6,11,14.2C12.6,14.4,14,13,14.5,11.8L11.4,9.6L9.6,10.8C8,10.2,5.8,8,5.2,6.4L6.4,4.6Z" },
        { "bubble", "M8,1.8C4,1.8,1,4.3,1,7.6C1,9.5,2,11.1,3.6,12.1C3.5,13.2,3,14,2.4,14.6C4,14.5,5.3,13.9,6.2,13.2C6.8,13.3,7.4,13.4,8,13.4C12,13.4,15,10.9,15,7.6C15,4.3,12,1.8,8,1.8Z" },
        { "video", "M2.8,3.5H8.7A1.8,1.8,0,0,1,10.5,5.3V10.7A1.8,1.8,0,0,1,8.7,12.5H2.8A1.8,1.8,0,0,1,1,10.7V5.3A1.8,1.8,0,0,1,2.8,3.5ZM11.5,7L15,4.6V11.4L11.5,9Z" },
        { "mail", "M1,4.3L8,9L15,4.3V11.5A1.5,1.5,0,0,1,13.5,13H2.5A1.5,1.5,0,0,1,1,11.5ZM1.6,3H14.4L8,7.4Z" },
        { "calendar", "M3,2.5H13A2,2,0,0,1,15,4.5V12.5A2,2,0,0,1,13,14.5H3A2,2,0,0,1,1,12.5V4.5A2,2,0,0,1,3,2.5ZM2.4,6V12.4A.8,.8,0,0,0,3.2,13.2H12.8A.8,.8,0,0,0,13.6,12.4V6Z" },
        { "month", "M3,2.5H13A2,2,0,0,1,15,4.5V12.5A2,2,0,0,1,13,14.5H3A2,2,0,0,1,1,12.5V4.5A2,2,0,0,1,3,2.5ZM2.4,6V12.4A.8,.8,0,0,0,3.2,13.2H12.8A.8,.8,0,0,0,13.6,12.4V6ZM4,7.2H5.4V8.6H4ZM7.3,7.2H8.7V8.6H7.3ZM10.6,7.2H12V8.6H10.6ZM4,10.2H5.4V11.6H4ZM7.3,10.2H8.7V11.6H7.3ZM10.6,10.2H12V11.6H10.6Z" },
        { "check", "M6.3,13.6L1.6,8.6L2.9,7.3L6.2,10.8L12.9,2.4L14.4,3.6Z" },
        { "heart", "M8,14.2C3.6,11,1,8.6,1,5.6C1,3.4,2.6,1.9,4.6,1.9C6,1.9,7.3,2.7,8,4C8.7,2.7,10,1.9,11.4,1.9C13.4,1.9,15,3.4,15,5.6C15,8.6,12.4,11,8,14.2Z" },
        { "clock", "M8,1A7,7,0,1,0,8,15A7,7,0,1,0,8,1ZM7.3,3.8H8.6V7.6L11.2,9.2L10.5,10.3L7.3,8.4Z" },
        { "people", "M5.4,2.8A2.5,2.5,0,1,0,5.4,7.8A2.5,2.5,0,1,0,5.4,2.8ZM11.2,3.6A2.1,2.1,0,1,0,11.2,7.8A2.1,2.1,0,1,0,11.2,3.6ZM.6,13C.6,10.6,2.8,8.9,5.4,8.9S10.2,10.6,10.2,13ZM11.4,13C11.4,11.3,10.9,10,9.9,9C12.9,8.2,15.4,10.2,15.4,13Z" },
        { "trash", "M6,1.4H10V2.6H14V4H2V2.6H6ZM3,5H13L12.2,14.6H3.8ZM5.6,6.6L6,13H7L6.8,6.6ZM9.2,6.6L9,13H10L10.4,6.6Z" },
        { "boards", "M5,2H13A2,2,0,0,1,15,4V10A2,2,0,0,1,13,12H5A2,2,0,0,1,3,10V4A2,2,0,0,1,5,2ZM1,5.5V12A2.2,2.2,0,0,0,3.2,14.2H12.4V13H3.6A1.6,1.6,0,0,1,2,11.4V5.5Z" },
        { "pin", "M8,1A5,5,0,0,0,3,6C3,9.6,8,15,8,15S13,9.6,13,6A5,5,0,0,0,8,1ZM8,4.2A1.9,1.9,0,1,1,8,8A1.9,1.9,0,1,1,8,4.2Z" },
        { "butterfly", "M7.4,8C6,4.5,3.6,2.2,1.6,2.4C.6,2.6,1,7.4,3.4,8.6C2.2,9.4,2.2,12.6,4,13.4C5.6,14,7,11.6,7.4,9.6ZM8.6,8C10,4.5,12.4,2.2,14.4,2.4C15.4,2.6,15,7.4,12.6,8.6C13.8,9.4,13.8,12.6,12,13.4C10.4,14,9,11.6,8.6,9.6Z" },
        { "plane", "M15,8C15,7.2,14,6.9,13,6.9H10.4L6.6,1.2H5L6.8,6.9H3.9L2.5,5.2H1.2L2,8L1.2,10.8H2.5L3.9,9.1H6.8L5,14.8H6.6L10.4,9.1H13C14,9.1,15,8.8,15,8Z" },
        { "books", "M1,3H4.4V14H1ZM5.2,1.6H8.4V14H5.2ZM9.2,3.4L12,2.6L15,13.2L12.2,14Z" },
        { "dumbbell", "M1,6.2H2V9.8H1ZM2.7,4.2H4.9V11.8H2.7ZM5.6,7.2H10.4V8.8H5.6ZM11.1,4.2H13.3V11.8H11.1ZM14,6.2H15V9.8H14Z" },
        { "grid", "M1.5,2H4.5V5H1.5ZM6.5,2H9.5V5H6.5ZM11.5,2H14.5V5H11.5ZM1.5,6.7H4.5V9.7H1.5ZM6.5,6.7H9.5V9.7H6.5ZM11.5,6.7H14.5V9.7H11.5ZM1.5,11.4H4.5V14.4H1.5ZM6.5,11.4H9.5V14.4H6.5ZM11.5,11.4H14.5V14.4H11.5Z" },
        { "star", "M8,1.2L10.1,5.7L15,6.3L11.4,9.7L12.3,14.6L8,12.2L3.7,14.6L4.6,9.7L1,6.3L5.9,5.7Z" },
        { "wave", "M1,6.5H2.4V9.5H1ZM3.6,4H5V12H3.6ZM6.2,1.5H7.6V14.5H6.2ZM8.8,4.6H10.2V11.4H8.8ZM11.4,3H12.8V13H11.4ZM14,6.5H15.2V9.5H14Z" },
        { "folder", "M1,4A1.6,1.6,0,0,1,2.6,2.4H5.8L7.4,4H13.4A1.6,1.6,0,0,1,15,5.6V12A1.6,1.6,0,0,1,13.4,13.6H2.6A1.6,1.6,0,0,1,1,12Z" } };
    public static Path Sign(string name, double size, Brush fill = null)
    {
        var p = new Path { Data = Geometry.Parse(Signs[name]), Width = 16, Height = 16, LayoutTransform = new ScaleTransform(size / 16, size / 16), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; p.Fill = fill; if (fill == null) p.SetResourceReference(Shape.FillProperty, "Accent"); return p;
    }
    // A sign in a filled circle, as in the sidebars of Freeform and Reminders.
    public static FrameworkElement Dot(string sign, uint color, double size = 20) { var g = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(new Ellipse { Fill = B(color) }); g.Children.Add(Sign(sign, size * .56, Brushes.White)); return g; }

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

    // An address that came from the internet: only web pages, never a file or a program.
    public static bool IsWeb(string s) { Uri u; return Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http"); }
    public static void Web(string s) { if (IsWeb(s)) Open(new Uri(s).AbsoluteUri); else App.Win.Tell("This can't be opened", "It isn't the address of a web page."); }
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

    // Moves a slider to where something is by now. Not a choice of the person, so nothing is set.
    static bool showing;
    public static void Show(Slider s, double max, double v) { showing = true; try { s.Maximum = max; s.Value = v; } finally { showing = false; } }
    // live: while dragging; otherwise once, on release.
    public static Slider Range(double min, double max, double v, Action<double> set, bool live, double width = 200)
    {
        var s = new Slider { Style = (Style)Res["Range"], Minimum = min, Maximum = max, Value = v, Width = width, SmallChange = (max - min) / 20, LargeChange = (max - min) / 10 };
        bool dirty = false; Action apply = () => { if (dirty) { dirty = false; Try(() => set(s.Value)); } };
        s.ValueChanged += (o, e) => { if (showing) return; dirty = true; if (live || Mouse.LeftButton != MouseButtonState.Pressed) apply(); };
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

// A white capsule or panel that groups the toolbar buttons of macOS Tahoe; without a shadow, as the user wants it. Drawn as plain shapes: a blur effect would slow the window down.
class Glass : Border
{
    public Glass() { U.Dyn(this, BackgroundProperty, "Caps"); U.Dyn(this, BorderBrushProperty, "Rim"); BorderThickness = new Thickness(1); }
    protected override void OnRender(DrawingContext dc)
    {
        if (U.Look >= 2)
        {
            // Small corners before Tahoe; a search field keeps a fill of its own, round in Leopard.
            bool field = Child is Grid, old = U.Look == 3; double r = ActualHeight > 100 ? 8 : field && old ? ActualHeight / 2 : Math.Min(CornerRadius.TopLeft, old ? 4 : 6);
            dc.DrawRoundedRectangle(ActualHeight > 100 ? (Brush)U.Res["Card"] : field ? old ? Brushes.White : (Brush)U.Res["Ctl"] : Background, new Pen(BorderBrush, 1), new Rect(.5, .5, Math.Max(0, ActualWidth - 1), Math.Max(0, ActualHeight - 1)), r, r); return;
        }
        base.OnRender(dc);
    }
}
