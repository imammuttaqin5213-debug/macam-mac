// TextEdit: rich text and plain text documents (.rtf, .txt), one file per window.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

[assembly: System.Reflection.AssemblyTitle("TextEdit")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "TextEdit", x => { var w = new TextEditWin(x); App.Win = w; return w; }, dir => ((TextEditWin)App.Win).Check(dir)); }
}

// Inches over the page. The markers move the indents of the chosen paragraphs: bar = first line, triangle = the other lines, right triangle = the right side.
class Ruler : FrameworkElement
{
    const double X0 = 11, Inch = 96; readonly RichTextBox ed; readonly Func<System.Collections.Generic.IEnumerable<Paragraph>> some; public double Zoom = 1; int held = -1;
    public Ruler(RichTextBox e, Func<System.Collections.Generic.IEnumerable<Paragraph>> s) { ed = e; some = s; Height = 34; ToolTip = "Drag the markers to change the indents"; AutomationProperties.SetName(this, "Ruler"); }
    Paragraph Now { get { return ed.CaretPosition == null ? null : ed.CaretPosition.Paragraph; } }
    static double Val(double v) { return double.IsNaN(v) ? 0 : v; }
    double[] At() { var p = Now; double l = p == null ? 0 : Val(p.Margin.Left), f = p == null ? 0 : l + Val(p.TextIndent), r = p == null ? 0 : Val(p.Margin.Right); return new[] { X0 + f * Zoom, X0 + l * Zoom, ActualWidth - 10 - r * Zoom }; }
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = 34; if (w < 40) return; var text = (Brush)U.Res["Text"]; var line = new Pen((Brush)U.Res["Track"], 1); var tick = new Pen((Brush)U.Res["Text2"], .8); dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); foreach (var y in new[] { .5, 14.5, 33.5 }) dc.DrawLine(line, new Point(0, y), new Point(w, y)); double step = Inch * Zoom / 8;
        for (int i = 0; X0 + i * step < w - 4; i++) { double x = Math.Round(X0 + i * step) + .5; dc.DrawLine(tick, new Point(x, 15), new Point(x, i % 8 == 0 ? 31 : i % 4 == 0 ? 22 : i % 2 == 0 ? 19 : 17.5)); if (i % 8 == 0) dc.DrawText(new FormattedText((i / 8).ToString(), K.En, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, text), new Point(x + 3, 17)); }
        var a = At(); var ink = (Brush)U.Res["Text2"]; Action<double, double> tri = (x, y) => { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(x - 5.5, y), true, true); c.LineTo(new Point(x + 5.5, y), true, false); c.LineTo(new Point(x, y + 7), true, false); } g.Freeze(); dc.DrawGeometry(ink, null, g); }; dc.DrawRoundedRectangle(ink, null, new Rect(a[0] - 5.5, 2, 11, 3), 1, 1); tri(a[1], 7); tri(a[2], 7);
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { var p = e.GetPosition(this); var a = At(); held = -1; if (Math.Abs(p.X - a[2]) < 9) held = 2; else if (Math.Abs(p.X - a[0]) < 9 && p.Y < 6) held = 0; else if (Math.Abs(p.X - a[1]) < 9) held = 1; else if (Math.Abs(p.X - a[0]) < 9) held = 0; if (held >= 0) { CaptureMouse(); e.Handled = true; } }
    protected override void OnMouseMove(MouseEventArgs e) { if (held >= 0 && IsMouseCaptured) Set(held, e.GetPosition(this).X); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { held = -1; ReleaseMouseCapture(); }
    // To the nearest sixteenth of an inch.
    public void Set(int what, double x)
    {
        double max = Math.Max(0, (ActualWidth - 10 - X0) / Zoom - 60), v = what == 2 ? (ActualWidth - 10 - x) / Zoom : (x - X0) / Zoom; v = Math.Max(0, Math.Min(max, Math.Round(v / 6) * 6)); ed.BeginChange(); foreach (var p in some().ToList()) { double l = Val(p.Margin.Left), r = Val(p.Margin.Right), f = l + Val(p.TextIndent); if (what == 0) p.TextIndent = v - l; else if (what == 1) { p.Margin = new Thickness(v, Val(p.Margin.Top), r, Val(p.Margin.Bottom)); p.TextIndent = Math.Max(0, f + v - l) - v; } else p.Margin = new Thickness(l, Val(p.Margin.Top), v, Val(p.Margin.Bottom)); } ed.EndChange(); InvalidateVisual();
    }
}

class TextEditWin : MacWin
{
    readonly RichTextBox ed = new RichTextBox(); readonly TextBlock name = U.T("Untitled", 13, true); readonly ComboBox fonts, sizes, face; readonly WrapPanel bar; readonly DockPanel findBar, fmt; readonly Ruler ruler; readonly TextBox what, with; readonly Button[] aligns; readonly Border ink, page; readonly TextBlock space, edited = U.T("", 13, false, "Text2"); bool plain; Writer writer; string file; bool dirty, quiet;
    static readonly double[] Sizes = { 9, 10, 11, 12, 13, 14, 16, 18, 20, 24, 28, 36, 48, 64, 72 };

    public TextEditWin(string arg) : base("TextEdit", "textedit.png", 820, 620, 0)
    {
        App.Win = this; Plain(); MinWidth = 520;
        name.HorizontalAlignment = HorizontalAlignment.Center; edited.Opacity = .6; var tl = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = U.Look < 2 ? HorizontalAlignment.Left : HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = U.Look < 2 ? new Thickness(12, 15, 50, 0) : new Thickness(0, 15, 70, 0) }; var pg = U.Icon(0xE8A5, 14); name.FontSize = 14; pg.Margin = new Thickness(0, 0, 7, 0); tl.Children.Add(pg); tl.Children.Add(name); tl.Children.Add(edited); TopBar.Children.Add(tl); Button more = null; more = Tool(0xE712, "File and view", () => K.Drop(more, FileMenu()), 14); more.HorizontalAlignment = HorizontalAlignment.Right; more.VerticalAlignment = VerticalAlignment.Top; more.Margin = new Thickness(0, 10, 10, 0); TopBar.Children.Add(more);
        bar = new WrapPanel { Margin = new Thickness(12, 2, 0, 8), Height = 27, ClipToBounds = true }; Func<UIElement[], Border> seg = xs => { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var x in xs) p.Children.Add(x); var bd = new Border { CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 8, 0), Height = 26, Child = p }; U.Dyn(bd, Border.BackgroundProperty, "Ctl"); bar.Children.Add(bd); return bd; };
        Button st = null, li = null, sp = null, fg = null, bg = null, hi = null; seg(new UIElement[] { Sign("B", "Bold (Ctrl+B)", EditingCommands.ToggleBold), Sign("I", "Italic (Ctrl+I)", EditingCommands.ToggleItalic), Sign("U", "Underline (Ctrl+U)", EditingCommands.ToggleUnderline), Sign("S", "Strikethrough", null) });
        fg = Tool(0xE790, "Text color", () => K.Drop(fg, Colours(false)), 13); ink = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(7), Background = Brushes.Black, BorderBrush = U.B(0x808080, 120), BorderThickness = new Thickness(1) }; fg.Content = ink; fg.Width = 26; fg.Height = 26; fg.Margin = new Thickness(0, 0, 6, 0); bar.Children.Add(fg); bg = Tool("M3,14L8,2L13,14M5,10H11", "Text background", () => K.Drop(bg, Colours(true))); var nb = new Grid(); var ba = (UIElement)bg.Content; bg.Content = null; nb.Children.Add(ba); nb.Children.Add(new System.Windows.Shapes.Line { X1 = 15, Y1 = 1, X2 = 1, Y2 = 15, Stroke = U.B(0xFF3B30), StrokeThickness = 1.4 }); bg.Content = nb; bg.Width = 26; bg.Height = 24; seg(new UIElement[] { bg });
        var names = Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(f => f).ToList(); int at = names.IndexOf("Helvetica"); if (at < 0) at = Math.Max(0, names.IndexOf("Arial")); fonts = U.Pop(names, at, i => Apply(TextElement.FontFamilyProperty, new FontFamily(names[i]))); fonts.Width = 126; AutomationProperties.SetName(fonts, "Font"); seg(new UIElement[] { fonts });
        face = U.Pop(new[] { "Regular", "Bold", "Oblique", "Bold Oblique" }, 0, i => { if (quiet) return; Apply(TextElement.FontWeightProperty, i % 2 == 1 ? FontWeights.Bold : FontWeights.Normal); Apply(TextElement.FontStyleProperty, i > 1 ? FontStyles.Italic : FontStyles.Normal); }); AutomationProperties.SetName(face, "Typeface"); seg(new UIElement[] { face }); sizes = U.Pop(Sizes.Select(s => s.ToString()), 3, i => Apply(TextElement.FontSizeProperty, Sizes[i])); AutomationProperties.SetName(sizes, "Size"); seg(new UIElement[] { sizes });
        aligns = new[] { Tool(0xE8E4, "Align left", () => EditingCommands.AlignLeft.Execute(null, ed), 13), Tool(0xE8E3, "Center", () => EditingCommands.AlignCenter.Execute(null, ed), 13), Tool(0xE8E2, "Align right", () => EditingCommands.AlignRight.Execute(null, ed), 13), Tool("M2,4H14M2,7H14M2,10H14M2,13H14", "Justify", () => EditingCommands.AlignJustify.Execute(null, ed)) }; seg(aligns);
        sp = Tool(0xE8E5, "Line spacing", () => K.Drop(sp, Spaces()), 13); space = U.T("1.0", 12.5); sp.Content = Mid(space); seg(new UIElement[] { sp }); li = Tool(0xE8FD, "Lists", () => K.Drop(li, Lists_()), 13); seg(new UIElement[] { li }); st = Tool(0xE8E5, "Styles", () => K.Drop(st, Styles_()), 14); st.Width = 44; st.Content = Mid(U.T("\u00B6 \u02C5", 13)); seg(new UIElement[] { st }); hi = Tool(0xE7E6, "Highlight", () => { var v = ed.Selection.GetPropertyValue(TextElement.BackgroundProperty) as SolidColorBrush; Apply(TextElement.BackgroundProperty, v != null && v.Color == U.C(0xFFF07A) ? null : U.B(0xFFF07A)); }, 13); seg(new UIElement[] { hi }); Button wr = null; wr = Tool(0xE8E9, "Write with Siri", () => writer.Open(wr), 13); wr.Content = Writer.Ball(14); seg(new UIElement[] { wr });
        // What doesn't fit waits behind an arrow, as in every toolbar of a Mac.
        Button over = null; over = Tool(0xE76C, "More of the toolbar", () => K.Drop(over, K.Menu(K.Item("Line Spacing\u2026", () => K.Drop(over, Spaces())), K.Item("Lists\u2026", () => K.Drop(over, Lists_())), K.Item("Styles\u2026", () => K.Drop(over, Styles_())), K.Item("Highlight", () => hi.RaiseEvent(new RoutedEventArgs(Button.ClickEvent))), K.Item("Write with Siri\u2026", () => writer.Open(ed)))), 11); over.Width = 26; over.Margin = new Thickness(0, 0, 8, 6); fmt = new DockPanel(); DockPanel.SetDock(over, System.Windows.Controls.Dock.Right); fmt.Children.Add(over); fmt.Children.Add(bar); fmt.SizeChanged += (s, e) => { double w = 0; bool cut = false; foreach (FrameworkElement x in bar.Children) { x.Visibility = Visibility.Visible; x.Measure(new Size(double.PositiveInfinity, 27)); w += x.DesiredSize.Width; if (w > fmt.ActualWidth - 46) { cut = true; x.Visibility = Visibility.Hidden; } } over.Visibility = cut ? Visibility.Visible : Visibility.Hidden; };
        ruler = new Ruler(ed, Paras); foreach (var x in new FrameworkElement[] { fmt, ruler }) { DockPanel.SetDock(x, System.Windows.Controls.Dock.Top); LeftSide.Children.Add(x); } ruler.Visibility = Rule() ? Visibility.Visible : Visibility.Collapsed;
        findBar = new DockPanel { Margin = new Thickness(12, 0, 12, 7), Visibility = Visibility.Collapsed }; what = K.Field("", "Find", 190); with = K.Field("", "Replace with", 190); findBar.Children.Add(what); var fr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 6, 0) }; fr.Children.Add(Tool(0xE76B, "Previous", () => Seek(false), 11)); fr.Children.Add(Tool(0xE76C, "Next", () => Seek(true), 11)); findBar.Children.Add(fr); findBar.Children.Add(with); var rs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) }; rs.Children.Add(U.Btn("Replace", () => { if (string.Equals(ed.Selection.Text, what.Text, StringComparison.CurrentCultureIgnoreCase) && what.Text != "") ed.Selection.Text = with.Text; Seek(true); })); var ra = U.Btn("All", () => { int n = ReplaceAll(); Tell(n + (n == 1 ? " place replaced" : " places replaced"), ""); }); ra.Margin = new Thickness(6, 0, 0, 0); rs.Children.Add(ra); var dn = U.Btn("Done", () => Finder(false)); dn.Margin = new Thickness(6, 0, 0, 0); rs.Children.Add(dn); findBar.Children.Add(rs); DockPanel.SetDock(findBar, System.Windows.Controls.Dock.Top); LeftSide.Children.Add(findBar); what.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter) { Seek(true); e.Handled = true; } };
        ed.Background = Brushes.Transparent; Ink(null); U.Dyn(ed, System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "Text"); DataObject.AddPastingHandler(ed, (s, e) => Dispatcher.BeginInvoke((Action)Natural)); ed.BorderThickness = new Thickness(0); ed.Padding = new Thickness(8, 6, 8, 12); ed.FontSize = 12; ed.FontFamily = new FontFamily(names[at]); ed.AcceptsTab = true; var tight = new Style(typeof(Paragraph)); tight.Setters.Add(new Setter(Block.MarginProperty, new Thickness(0))); ed.Resources[typeof(Paragraph)] = tight; ed.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; AutomationProperties.SetName(ed, "Document"); SpellCheck.SetIsEnabled(ed, false);
        ed.Document.PagePadding = new Thickness(0); page = new Border { CornerRadius = new CornerRadius(0, 0, 13, 13), Margin = new Thickness(1, 0, 1, 1), Padding = new Thickness(0, 0, 0, 8), Child = null }; var room = new Grid(); room.Children.Add(ed); writer = new Writer(this, ed, room, () => true); writer.After = Natural; page.Child = room; U.Dyn(page, Border.BackgroundProperty, "Win"); LeftSide.Children.Add(page);
        ed.TextChanged += (s, e) => { if (!quiet && !dirty) { dirty = true; Title_(); } }; ed.SelectionChanged += (s, e) => Sync(); ed.PreviewTextInput += Quotes; Closed += (s, e) => { if (voice != null) voice.Dispose(); };
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers == ModifierKeys.Control) { if (e.Key == Key.S) { Save(false); e.Handled = true; } else if (e.Key == Key.O) { Open(); e.Handled = true; } else if (e.Key == Key.N) { New(); e.Handled = true; } else if (e.Key == Key.F) { Finder(true); e.Handled = true; } else if (e.Key == Key.P) { Print(); e.Handled = true; } else if (e.Key == Key.OemPlus || e.Key == Key.OemMinus) { Grow(e.Key == Key.OemPlus ? 1 : -1); e.Handled = true; } } else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.S) { Save(true); e.Handled = true; } };
        Closing += (s, e) => { if (!dirty || App.Testing) return; e.Cancel = true; Ask("Save changes to \"" + Short + "\"?", "Your changes will be lost if you don't save them.", "Save", () => { if (Save(false)) { dirty = false; Close(); } }, null, "Don't Save", () => { dirty = false; Close(); }); };
        if (!string.IsNullOrEmpty(arg) && File.Exists(arg)) Load(arg);
    }
    protected override void Asked(string arg) { if (!string.IsNullOrEmpty(arg) && File.Exists(arg)) { if (dirty) Tell("Save this document first", "TextEdit keeps one document open: save or close \"" + Short + "\", then open the other file."); else Load(arg); } }
    string Short { get { return file == null ? "Untitled" : Path.GetFileName(file); } }
    void Title_() { name.Text = Short; edited.Text = dirty ? " \u2014 Edited" : ""; Title = Short + " - TextEdit"; }
    static bool Marked(string f) { return f.EndsWith(".rtf", StringComparison.OrdinalIgnoreCase); }
    static bool Rule() { return App.Testing || Reg.Int(@"HKCU\Software\MacamMac", "textRuler", 1) != 0; }
    // Plain text has no format bar and one even font, as on a Mac.
    void Mode(bool p) { plain = p; bar.Visibility = fmt.Visibility = p ? Visibility.Collapsed : Visibility.Visible; ruler.Visibility = !p && Rule() ? Visibility.Visible : Visibility.Collapsed; ed.FontFamily = new FontFamily(p ? "Menlo, Cascadia Mono, Consolas" : "Helvetica, Arial"); if (p) { quiet = true; var r = new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd); r.ClearAllProperties(); quiet = false; } }
    void Apply(DependencyProperty p, object v)
    {
        if (quiet) return; if (p == TextElement.BackgroundProperty && v != null) { var c = ed.Selection.GetPropertyValue(TextElement.ForegroundProperty) as SolidColorBrush; if (c != null && c.Color == ((SolidColorBrush)ed.Foreground).Color) ed.Selection.ApplyPropertyValue(TextElement.ForegroundProperty, Brushes.Black); }
        ed.Selection.ApplyPropertyValue(p, v); if (p == TextElement.BackgroundProperty || p == TextElement.ForegroundProperty) Natural(); ed.Focus();
    }
    // The page is dark in Dark, like on a Mac: black text without a background of its own takes the page's ink.
    // Files and paper always get black.
    void Ink(Brush b) { if (b == null) U.Dyn(ed, Control.ForegroundProperty, "Text"); else ed.Foreground = b; }
    void Natural()
    {
        bool was = quiet; quiet = true; try
        {
            for (var at = ed.Document.ContentStart; at != null; at = at.GetNextContextPosition(LogicalDirection.Forward))
            {
                var t = at.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.ElementStart ? at.GetAdjacentElement(LogicalDirection.Forward) as TextElement : null; var c = t == null || t.Background != null ? null : t.ReadLocalValue(TextElement.ForegroundProperty) as SolidColorBrush;
                if (c != null && (Math.Max(c.Color.R, Math.Max(c.Color.G, c.Color.B)) < 40 || c.Color == ((SolidColorBrush)U.Res["Text"]).Color)) t.ClearValue(TextElement.ForegroundProperty);
            }
        }
        finally { quiet = was; }
    }
    void Sync()
    {
        ruler.InvalidateVisual(); quiet = true; var f = ed.Selection.GetPropertyValue(TextElement.FontFamilyProperty) as FontFamily; if (f != null) { var i = ((System.Collections.Generic.List<string>)fonts.ItemsSource).IndexOf(f.Source); if (i >= 0) fonts.SelectedIndex = i; }
        var z = ed.Selection.GetPropertyValue(TextElement.FontSizeProperty); if (z is double) { var i = Array.IndexOf(Sizes, Math.Round((double)z)); if (i >= 0) sizes.SelectedIndex = i; }
        var w = ed.Selection.GetPropertyValue(TextElement.FontWeightProperty); var it = ed.Selection.GetPropertyValue(TextElement.FontStyleProperty); face.SelectedIndex = (w is FontWeight && (FontWeight)w == FontWeights.Bold ? 1 : 0) + (it is FontStyle && (FontStyle)it == FontStyles.Italic ? 2 : 0); var c = ed.Selection.GetPropertyValue(TextElement.ForegroundProperty) as SolidColorBrush; if (c != null) ink.Background = c; var al = ed.Selection.GetPropertyValue(Block.TextAlignmentProperty); if (al is TextAlignment) for (int i = 0; i < 4; i++) { bool on = i == new[] { 0, 2, 1, 3 }[(int)(TextAlignment)al]; var t = aligns[i].Content as TextBlock; if (t != null) t.SetResourceReference(TextBlock.ForegroundProperty, on ? "Accent" : "Text"); var s = aligns[i].Content as System.Windows.Shapes.Shape; if (s != null) s.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, on ? "Accent" : "Text"); }
        var pa = ed.CaretPosition.Paragraph; double lh = pa == null || double.IsNaN(pa.LineHeight) ? 1 : pa.LineHeight / (pa.FontSize * 1.2); space.Text = lh.ToString("0.0", K.En); quiet = false;
    }
    ContextMenu Colours(bool back)
    {
        var c = new[] { "Black=000000", "Gray=8E8E93", "White=FFFFFF", "Red=FF3B30", "Orange=FF9500", "Yellow=FFCC00", "Green=28A745", "Blue=0A84FF", "Purple=AF52DE", "Brown=A2845E" }; var m = K.Menu(c.Select(x => (object)K.Item(x.Split('=')[0], () => { Apply(back ? TextElement.BackgroundProperty : TextElement.ForegroundProperty, U.B(Convert.ToUInt32(x.Split('=')[1], 16))); Sync(); })).ToArray()); if (back) m.Items.Insert(0, K.Item("None", () => Apply(TextElement.BackgroundProperty, null))); return m;
    }
    Button Sign(string t, string tip, RoutedUICommand c) { var b = Tool(0xE8DD, tip, () => { if (c != null) c.Execute(null, ed); else { var v = ed.Selection.GetPropertyValue(Inline.TextDecorationsProperty) as TextDecorationCollection; Apply(Inline.TextDecorationsProperty, v != null && v.Count > 0 ? new TextDecorationCollection() : TextDecorations.Strikethrough); } Sync(); }, 13); var x = U.T(t, 13, t == "B"); if (t == "I") { x.FontStyle = FontStyles.Italic; x.FontFamily = new FontFamily("Georgia"); } if (t == "U") x.TextDecorations = TextDecorations.Underline; if (t == "S") x.TextDecorations = TextDecorations.Strikethrough; b.Content = Mid(x); return b; }
    static TextBlock Mid(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Center; return t; }
    ContextMenu Styles_() { Func<string, double, bool, bool, object> a = (n, z, b, i) => K.Item(n, () => { Apply(TextElement.FontSizeProperty, z); Apply(TextElement.FontWeightProperty, b ? FontWeights.Bold : FontWeights.Normal); Apply(TextElement.FontStyleProperty, i ? FontStyles.Italic : FontStyles.Normal); Sync(); }); return K.Menu(a("Default", 12, false, false), a("Bold", 12, true, false), a("Italic", 12, false, true), new Separator(), a("Title", 28, true, false), a("Heading", 18, true, false), a("Subheading", 14, true, false), a("Caption", 10, false, false)); }
    ContextMenu Lists_()
    {
        Func<string, TextMarkerStyle, object> a = (n, m) => K.Item(n, () => { var p = ed.CaretPosition.Paragraph; bool inl = p != null && p.Parent is ListItem; if (!inl) EditingCommands.ToggleBullets.Execute(null, ed); p = ed.Selection.Start.Paragraph; var li = p == null ? null : p.Parent as ListItem; if (li != null) ((List)li.Parent).MarkerStyle = m; }); return K.Menu(K.Item("None", () => { var p = ed.CaretPosition.Paragraph; var li = p == null ? null : p.Parent as ListItem; if (li != null) { var m = ((List)li.Parent).MarkerStyle; (m == TextMarkerStyle.Disc || m == TextMarkerStyle.Circle || m == TextMarkerStyle.Square || m == TextMarkerStyle.Box ? EditingCommands.ToggleBullets : EditingCommands.ToggleNumbering).Execute(null, ed); } }), a("\u2022   Bullet", TextMarkerStyle.Disc), a("\u25E6   Circle", TextMarkerStyle.Circle), a("\u25AA   Square", TextMarkerStyle.Box), a("1.   Numbers", TextMarkerStyle.Decimal), a("a.   Letters", TextMarkerStyle.LowerLatin), a("A.   Capitals", TextMarkerStyle.UpperLatin), a("I.   Roman", TextMarkerStyle.UpperRoman));
    }
    ContextMenu Spaces() { return K.Menu(new[] { 1.0, 1.2, 1.5, 2, 2.5, 3 }.Select(k => (object)K.Item(k.ToString("0.0", K.En), () => { foreach (var p in Paras()) p.LineHeight = k == 1 ? double.NaN : p.FontSize * 1.2 * k; dirty = true; Title_(); Sync(); })).ToArray()); }
    System.Collections.Generic.IEnumerable<Paragraph> Paras() { var p = ed.Selection.Start.Paragraph; var e = ed.Selection.End.Paragraph; while (p != null) { yield return p; if (p == e) yield break; var n = p.ContentEnd.GetNextInsertionPosition(LogicalDirection.Forward); p = n == null ? null : n.Paragraph; } }
    ContextMenu FileMenu()
    {
        var t = new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd).Text; int w = System.Text.RegularExpressions.Regex.Matches(t, @"\w+").Count; bool sc = SpellCheck.GetIsEnabled(ed);
        return K.Menu(K.Item("New", New, "Ctrl+N"), K.Item("Open\u2026", Open, "Ctrl+O"), K.Item("Save", () => Save(false), "Ctrl+S"), K.Item("Save As\u2026", () => Save(true), "Ctrl+Shift+S"), K.Item("Print\u2026", Print, "Ctrl+P"), K.Item("Export as PDF\u2026", Pdf_), new Separator(), K.Item("Find and Replace\u2026", () => Finder(true), "Ctrl+F"), K.Item(plain ? "Make Rich Text" : "Make Plain Text", () => { if (plain) { Mode(false); file = null; dirty = true; Title_(); } else Ask("Convert this document to plain text?", "You'll lose all text styles, such as fonts and colors.", "OK", () => { Mode(true); file = null; dirty = true; Title_(); }); }), K.Item("Check Spelling While Typing", () => SpellCheck.SetIsEnabled(ed, !sc), null, sc), K.Item("Smart Quotes", () => { curly = !curly; Reg.Set(@"HKCU\Software\MacamMac", "textQuotes", curly ? 1 : 0); }, null, curly, !plain), K.Item("Write with Siri\u2026", () => writer.Open(ed)), K.Item("Start Speaking", () => Speak(true)), K.Item("Stop Speaking", () => Speak(false), null, false, voice != null && voice.State == System.Speech.Synthesis.SynthesizerState.Speaking), new Separator(), K.Item("Zoom In", () => Grow(1), "Ctrl++"), K.Item("Zoom Out", () => Grow(-1), "Ctrl+-"), K.Item("Show Ruler", () => { bool on = ruler.Visibility != Visibility.Visible; Reg.Set(@"HKCU\Software\MacamMac", "textRuler", on ? 1 : 0); ruler.Visibility = on ? Visibility.Visible : Visibility.Collapsed; }, null, ruler.Visibility == Visibility.Visible, !plain), K.Item("Page Color", () => { var c = ed.Background as SolidColorBrush; bool y = c != null && c.Color == U.C(0xFFF8E1); ed.Background = page.Background = y ? Brushes.White : U.B(0xFFF8E1); }), new Separator(), K.Item(w + (w == 1 ? " word, " : " words, ") + t.Count(c => c >= ' ') + " characters", () => { }, null, false, false));
    }
    double grow = 1; void Grow(int d) { Action after = () => { ruler.Zoom = grow; ruler.InvalidateVisual(); }; Dispatcher.BeginInvoke(after); grow = Math.Max(.5, Math.Min(4, grow * (d > 0 ? 1.15 : 1 / 1.15))); if (Math.Abs(grow - 1) < .05) grow = 1; ed.LayoutTransform = new ScaleTransform(grow, grow); }
    System.Speech.Synthesis.SpeechSynthesizer voice;
    void Speak(bool on) { if (voice != null) voice.SpeakAsyncCancelAll(); if (!on) return; var t = ed.Selection.IsEmpty ? new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd).Text : ed.Selection.Text; if (t.Trim() == "") return; U.Try(() => { voice = voice ?? new System.Speech.Synthesis.SpeechSynthesizer(); voice.SetOutputToDefaultAudioDevice(); voice.SpeakAsync(t); }); }
    // Curly quotes open after a space or a bracket and close after anything else.
    static string Curl(char before, string q) { bool open = before == 0 || char.IsWhiteSpace(before) || "([{\u201C\u2018".IndexOf(before) >= 0; return q == "\"" ? open ? "\u201C" : "\u201D" : open ? "\u2018" : "\u2019"; }
    bool curly = Reg.Int(@"HKCU\Software\MacamMac", "textQuotes", 0) != 0;
    void Quotes(object s, TextCompositionEventArgs e) { if (!curly || plain || e.Text != "\"" && e.Text != "'") return; var b = ed.Selection.Start.GetTextInRun(LogicalDirection.Backward); ed.Selection.Text = Curl(b == "" ? '\0' : b[b.Length - 1], e.Text); ed.CaretPosition = ed.Selection.End; e.Handled = true; }
    void Pdf_()
    {
        var d = new PrintDialog(); try { d.PrintQueue = new System.Printing.LocalPrintServer().GetPrintQueue("Microsoft Print to PDF"); } catch (System.Printing.PrintSystemException) { Tell("PDF isn't available", "Turn on Microsoft Print to PDF in Windows' optional features."); return; } Paper(d);
    }
    void Print() { var d = new PrintDialog(); if (d.ShowDialog() == true) Paper(d); }
    void Paper(PrintDialog d) { U.Try(() => { using (var m = new MemoryStream()) { Ink(Brushes.Black); try { new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd).Save(m, DataFormats.XamlPackage); } finally { Ink(null); } var f = new FlowDocument { PagePadding = new Thickness(64), ColumnWidth = 9999, FontFamily = ed.FontFamily, FontSize = ed.FontSize }; new TextRange(f.ContentStart, f.ContentEnd).Load(m, DataFormats.XamlPackage); f.PageWidth = d.PrintableAreaWidth; f.PageHeight = d.PrintableAreaHeight; d.PrintDocument(((IDocumentPaginatorSource)f).DocumentPaginator, Short); } }); }
    void Finder(bool on) { findBar.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (on) { if (!ed.Selection.IsEmpty && ed.Selection.Text.Length < 80 && !ed.Selection.Text.Contains("\n")) what.Text = ed.Selection.Text; what.Focus(); what.SelectAll(); } else ed.Focus(); }
    TextRange Hit(TextPointer from, bool ahead)
    {
        TextRange last = null; var q = what.Text; for (var p = ahead ? from : ed.Document.ContentStart; p != null; p = p.GetNextContextPosition(LogicalDirection.Forward)) if (p.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.Text) { var t = p.GetTextInRun(LogicalDirection.Forward); for (int i = t.IndexOf(q, StringComparison.CurrentCultureIgnoreCase); i >= 0; i = i + 1 < t.Length ? t.IndexOf(q, i + 1, StringComparison.CurrentCultureIgnoreCase) : -1) { var a = p.GetPositionAtOffset(i); var r = new TextRange(a, a.GetPositionAtOffset(q.Length)); if (ahead) return r; if (r.End.CompareTo(from) > 0) return last; last = r; } } return last;
    }
    void Seek(bool ahead) { if (what.Text == "") return; var r = Hit(ahead ? ed.Selection.End : ed.Selection.Start, ahead) ?? Hit(ahead ? ed.Document.ContentStart : ed.Document.ContentEnd, ahead); if (r == null) { System.Media.SystemSounds.Beep.Play(); return; } ed.Selection.Select(r.Start, r.End); ed.Focus(); }
    int ReplaceAll() { if (what.Text == "") return 0; int n = 0; ed.BeginChange(); var p = ed.Document.ContentStart; for (; ; ) { var r = Hit(p, true); if (r == null || n > 100000) break; r.Text = with.Text; p = r.End; n++; } ed.EndChange(); return n; }
    void New() { if (dirty) { Ask("Discard this document?", "Your changes to \"" + Short + "\" will be lost.", "Discard", () => { dirty = false; New(); }); return; } quiet = true; ed.Document.Blocks.Clear(); file = null; dirty = false; quiet = false; Mode(false); Title_(); }
    void Open()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "Documents|*.rtf;*.txt;*.html;*.htm;*.md;*.csv;*.log;*.xml;*.json;*.ini|All files|*.*" }; if (d.ShowDialog(this) != true) return;
        if (dirty) Ask("Discard this document?", "Your changes to \"" + Short + "\" will be lost.", "Discard", () => Load(d.FileName)); else Load(d.FileName);
    }
    public void Load(string f)
    {
        try
        {
            var len = new FileInfo(f).Length; if (len > 30000000) { Tell("The document is too large", "TextEdit opens files up to 30 MB."); return; } quiet = true; ed.Document.Blocks.Clear(); var r = new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd); Mode(!Marked(f)); quiet = true;
            if (Marked(f)) using (var s = File.OpenRead(f)) r.Load(s, DataFormats.Rtf); else r.Text = Read(f); Natural();
            file = f; dirty = false; Title_();
        }
        catch (Exception e) { Tell("The document can't be opened", e.Message); }
        finally { quiet = false; }
    }
    // UTF-8 when the bytes are valid UTF-8, otherwise the code page of Windows.
    static string Read(string f) { var b = File.ReadAllBytes(f); if (b.Length > 1 && (b[0] == 0xFF && b[1] == 0xFE || b[0] == 0xFE && b[1] == 0xFF)) return File.ReadAllText(f); try { return new System.Text.UTF8Encoding(false, true).GetString(b).TrimStart('\uFEFF'); } catch (System.Text.DecoderFallbackException) { return System.Text.Encoding.Default.GetString(b); } }
    // A new document gets its first line as a name.
    string Suggested() { var l = new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd).Text.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x != "") ?? ""; l = string.Concat(l.Split(Path.GetInvalidFileNameChars())).Trim('.', ' '); if (l.Length > 48) { l = l.Substring(0, 48); int i = l.LastIndexOf(' '); if (i > 20) l = l.Substring(0, i); } return l == "" ? "Untitled" : l; }
    bool Save(bool asNew)
    {
        var f = file;
        if (f == null || asNew) { var d = new Microsoft.Win32.SaveFileDialog { FileName = file == null ? Suggested() : Short, DefaultExt = plain ? ".txt" : ".rtf", Filter = plain ? "Plain Text (*.txt)|*.txt|All files|*.*" : "Rich Text (*.rtf)|*.rtf|Plain Text (*.txt)|*.txt" }; if (d.ShowDialog(this) != true) return false; f = d.FileName; }
        try { Write(f); file = f; dirty = false; Title_(); return true; } catch (Exception e) { Tell("The document can't be saved", e.Message); return false; }
    }
    // Writes next to the file first, so a failed save never leaves half a document.
    public void Write(string f)
    {
        var t = f + ".tmp"; var r = new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd);
        Ink(Brushes.Black); try { using (var s = File.Create(t)) { if (!Marked(f)) { var b = new System.Text.UTF8Encoding(false).GetBytes(r.Text); s.Write(b, 0, b.Length); } else r.Save(s, DataFormats.Rtf); } } finally { Ink(null); }
        if (File.Exists(f)) File.Replace(t, f, null); else File.Move(t, f);
    }

    public void Check(string dir)
    {
        K.Must(Curl(' ', "\"") == "\u201C" && Curl('a', "\"") == "\u201D" && Curl('n', "'") == "\u2019", "smart quotes");
        ed.Document.Blocks.Clear(); ed.Document.Blocks.Add(new Paragraph(new Bold(new Run("Surat untuk Ibu"))) { FontSize = 24 }); ed.Document.Blocks.Add(new Paragraph(new Run("Halo, apa kabar? Ini ditulis di TextEdit."))); what.Text = "ini"; ed.CaretPosition = ed.Document.ContentStart; Seek(true); K.Must(ed.Selection.Text == "Ini", "find: " + ed.Selection.Text); with.Text = "Ini"; K.Must(ReplaceAll() == 1, "replace all"); K.Must(Suggested() == "Surat untuk Ibu", "suggested name"); writer.Check(n => { if (n != null) App.Shot(dir + "/textedit-" + n + ".png"); else App.Shot(dir + "/textedit-wait.png"); }); ed.CaretPosition = ed.Document.ContentStart; Sync(); K.Must(face.SelectedIndex == 1, "face"); App.Shot(dir + "/textedit.png"); ruler.Set(1, 11 + 96); K.Must(ed.CaretPosition.Paragraph.Margin.Left == 96, "ruler"); App.Shot(dir + "/textedit-ruler.png"); ruler.Set(1, 11); K.Must(ed.CaretPosition.Paragraph.Margin.Left == 0, "ruler back");
        var tmp = Path.Combine(Path.GetTempPath(), "macam-te-" + Guid.NewGuid().ToString("N")); Write(tmp + ".rtf"); Write(tmp + ".txt"); ed.Document.Blocks.Clear(); Load(tmp + ".rtf");
        K.Must(new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd).Text.Contains("apa kabar"), "rtf again"); K.Must(!File.ReadAllText(tmp + ".rtf").Contains("red242"), "a file keeps black text"); ed.SelectAll(); var got = ed.Selection.GetPropertyValue(TextElement.ForegroundProperty) as SolidColorBrush; K.Must(got != null && got.Color == ((SolidColorBrush)U.Res["Text"]).Color, "text takes the page's ink"); App.Shot(dir + "/textedit-again.png");
        Apply(TextElement.BackgroundProperty, U.B(0xFFF07A)); got = ed.Selection.GetPropertyValue(TextElement.ForegroundProperty) as SolidColorBrush; K.Must(got != null && got.Color == Colors.Black, "black on a highlight"); Apply(TextElement.BackgroundProperty, null); got = ed.Selection.GetPropertyValue(TextElement.ForegroundProperty) as SolidColorBrush; K.Must(got != null && got.Color == ((SolidColorBrush)U.Res["Text"]).Color, "highlight off"); K.Must(File.ReadAllText(tmp + ".txt").Contains("Surat untuk Ibu"), "txt"); Load(tmp + ".txt"); K.Must(plain && bar.Visibility == Visibility.Collapsed && new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd).Text.StartsWith("Surat untuk Ibu"), "plain"); Finder(true); App.Shot(dir + "/textedit-plain.png"); Finder(false); File.Delete(tmp + ".rtf"); File.Delete(tmp + ".txt"); dirty = false;
    }
}
