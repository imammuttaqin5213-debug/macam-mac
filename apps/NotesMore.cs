// Notes: divider lines, links to notes and their sections, Markdown, and more pens.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using Table = System.Windows.Documents.Table;

partial class NotesWin
{
    Writer writer;
    // ---- A line across the note: one sign on a line of its own, drawn as a thin rule ----
    static bool IsRule(Paragraph p) { return TextOf(p) == Note.Rule; }
    void DressRule(Paragraph p) { foreach (var i in p.Inlines) { i.FontSize = 1; i.Foreground = Brushes.Transparent; i.Background = null; } p.FontSize = 1; p.Foreground = Brushes.Transparent; p.BorderBrush = U.B(0x808080, 120); p.BorderThickness = new Thickness(0, 0, 0, 1); p.Margin = new Thickness(0, 10, 0, 12); }
    void Divider() { PutLine(Note.Rule); }

    // ---- Links ----
    // Titles and headings of a note, from its file.
    List<string> Heads(Note n)
    {
        if (n == cur) return Heads(ed.Document); var f = Store.File(n.Id + ".rtf"); var d = new FlowDocument(); if (!File.Exists(f)) return new List<string>(); using (var s = File.OpenRead(f)) new TextRange(d.ContentStart, d.ContentEnd).Load(s, DataFormats.Rtf); return Heads(d);
    }
    static List<string> Heads(FlowDocument d) { return d.Blocks.OfType<Paragraph>().Skip(1).Where(p => Level(p) > 0).Select(p => TextOf(p).Trim()).Where(t => t != "" && t != Note.Rule && t[0] != Note.Pic).Distinct().ToList(); }
    static int Level(Paragraph p) { var r = new TextRange(p.ContentStart, p.ContentEnd); var z = r.GetPropertyValue(TextElement.FontSizeProperty); var w = r.GetPropertyValue(TextElement.FontWeightProperty); if (!(z is double) || !(w is FontWeight) || (FontWeight)w != FontWeights.Bold) return 0; double s = (double)z; return s >= 22 ? 1 : s >= 17 ? 2 : s >= 14.6 ? 3 : 0; }
    void AddLink()
    {
        if (cur == null || ed.IsReadOnly) return; var chosen = ed.Selection.IsEmpty ? "" : ed.Selection.Text.Trim(); var url = K.Field("", "https://"); var name = K.Field(chosen, "Name (optional)"); var all = notes.Where(n => n.Gone == null).OrderByDescending(n => n.Mod).Take(200).ToList(); int at = 0, sec = 0; bool own = true; var heads = new List<string>(); var more = new ContentControl { Focusable = false }; Action fill = null;
        fill = () => { heads = at == 0 ? new List<string>() : Heads(all[at - 1]); sec = 0; more.Content = heads.Count == 0 ? null : U.Group(U.Popup("Link to Section", new[] { "Whole note" }.Concat(heads), 0, i => sec = i), U.Toggle("Use section title", own, v => own = v)); url.IsEnabled = at == 0; url.Opacity = at == 0 ? 1 : .4; };
        var pick = U.Group(U.Popup("Link to", new[] { "Web address" }.Concat(all.Select(n => n.Title.Length > 34 ? n.Title.Substring(0, 34) + "…" : n.Title)), 0, i => { at = i; fill(); })); pick.Margin = new Thickness(0, 0, 0, 8);
        Ask("Add Link", "", "Add", () => { Uri u; string t = name.Text.Trim(); if (at > 0) { var n = all[at - 1]; var h = sec == 0 ? "" : heads[sec - 1]; u = new Uri("macnote:" + n.Id + "?" + Uri.EscapeDataString(h)); if (t == "") t = h != "" && own ? h : n.Title; } else { var x = url.Text.Trim(); if (x != "" && !x.Contains("://")) x = "https://" + x; if (!Uri.TryCreate(x, UriKind.Absolute, out u) || !u.Scheme.StartsWith("http")) { Tell("That isn't a web address", "It should look like https://example.com."); return; } if (t == "") t = u.AbsoluteUri; } PutLink(t, u); }, K.Form(pick, url, more, name), "Cancel", null, 400);
    }
    void PutLink(string t, Uri u) { if (!ed.Selection.IsEmpty) ed.Selection.Text = ""; var at = ed.CaretPosition.GetInsertionPosition(LogicalDirection.Forward); if (at.Paragraph == null) { ed.Document.Blocks.Add(new Paragraph()); at = ed.Document.Blocks.LastBlock.ContentStart; } var h = new Hyperlink(new Run(t), at) { NavigateUri = u }; Blue(h); h.ElementEnd.InsertTextInRun(" "); var end = h.ElementEnd.GetNextInsertionPosition(LogicalDirection.Forward); if (end != null) ed.CaretPosition = end; ed.Focus(); dirty = true; Save(true); }
    static void Blue(Hyperlink h) { foreach (var i in h.Inlines) { i.ClearValue(TextElement.ForegroundProperty); i.ClearValue(TextElement.BackgroundProperty); } h.ClearValue(TextElement.BackgroundProperty); h.SetResourceReference(TextElement.ForegroundProperty, "Accent"); }
    bool Follow(TextPointer at)
    {
        DependencyObject o = at.Parent; while (o != null && !(o is Hyperlink) && !(o is Paragraph)) o = LogicalTreeHelper.GetParent(o); var h = o as Hyperlink; if (h == null || h.NavigateUri == null) return false; var u = h.NavigateUri; if (u.Scheme.StartsWith("http") || u.Scheme == "mailto") { U.Open(u.AbsoluteUri); return true; } if (u.Scheme != "macnote") return false;
        var q = u.OriginalString.Substring(8); int k = q.IndexOf('?'); var id = k < 0 ? q : q.Substring(0, k); var sec = k < 0 ? "" : Uri.UnescapeDataString(q.Substring(k + 1)); var n = notes.FirstOrDefault(x => x.Id == id); if (n == null || n.Gone != null) { Tell("The note is gone", "It was deleted, or moved to Recently Deleted."); return true; }
        folder = All; kind = 0; Open(n); Sides(); Rows(false); if (sec != "") { var p = ed.Document.Blocks.OfType<Paragraph>().FirstOrDefault(x => TextOf(x).Trim() == sec); if (p != null) { ed.CaretPosition = p.ContentStart; ed.UpdateLayout(); ed.ScrollToVerticalOffset(ed.VerticalOffset + p.ContentStart.GetCharacterRect(LogicalDirection.Forward).Y - 12); } } return true;
    }

    // ---- Markdown ----
    static string Mark(InlineCollection all)
    {
        var o = new StringBuilder(); foreach (var i in all)
        {
            var h = i as Hyperlink; if (h != null) { var t = new TextRange(h.ContentStart, h.ContentEnd).Text; o.Append(h.NavigateUri != null && h.NavigateUri.Scheme.StartsWith("http") ? "[" + t + "](" + h.NavigateUri.AbsoluteUri + ")" : t); continue; } var s = i as Span; if (s != null) { o.Append(Mark(s.Inlines)); continue; } if (i is LineBreak) { o.Append("\n"); continue; } var r = i as Run; if (r == null || r.Text == "") continue; var x = r.Text;
            var core = x.Trim(); if (core == "") { o.Append(x); continue; } var m = ""; bool head = r.Parent is Paragraph && Level((Paragraph)r.Parent) > 0; if (r.FontWeight == FontWeights.Bold && !head) m += "**"; if (r.FontStyle == FontStyles.Italic) m += "*"; if (r.TextDecorations != null && r.TextDecorations.Any(d => d.Location == TextDecorationLocation.Strikethrough)) m += "~~"; int a = x.IndexOf(core, StringComparison.Ordinal); o.Append(x.Substring(0, a)).Append(m).Append(core).Append(new string(m.Reverse().ToArray())).Append(x.Substring(a + core.Length));
        }
        return o.ToString();
    }
    static string Markdown(IEnumerable<Block> bs)
    {
        var o = new List<string>(); foreach (var b in bs)
        {
            var p = b as Paragraph; var l = b as List; var t = b as Table; if (p != null)
            {
                var x = TextOf(p); if (x == Note.Rule) o.Add("---"); else if (PicOf(p) != null) o.Add("![" + PicOf(p) + "](" + PicOf(p) + ")"); else if (p.FontFamily.Source.StartsWith("Cascadia")) o.Add("```\n" + x + "\n```"); else { var m = Mark(p.Inlines); int k = Level(p); if (k > 0 && m.Trim() != "") m = new string('#', k) + " " + m; else if (x.StartsWith(Off + " ")) m = "- [ ] " + m.Substring(m.IndexOf(Off) + 1).TrimStart(); else if (x.StartsWith(On + " ")) m = "- [x] " + m.Substring(m.IndexOf(On) + 1).TrimStart(); o.Add(m); }
            }
            else if (l != null) { int n = 1; foreach (var i in l.ListItems) o.Add((l.MarkerStyle == TextMarkerStyle.Decimal ? n++ + ". " : "- ") + string.Join(" ", i.Blocks.OfType<Paragraph>().Select(q => Mark(q.Inlines)))); }
            else if (t != null) foreach (var g in t.RowGroups) for (int r = 0; r < g.Rows.Count; r++) { o.Add("| " + string.Join(" | ", g.Rows[r].Cells.Select(c => string.Join(" ", c.Blocks.OfType<Paragraph>().Select(q => Mark(q.Inlines))))) + " |"); if (r == 0) o.Add("|" + string.Concat(g.Rows[0].Cells.Select(c => " --- |"))); }
        }
        return string.Join("\n", o);
    }
    static void Inlines_(Paragraph p, string s)
    {
        int at = 0; foreach (Match m in Regex.Matches(s, @"\*\*(?<b>.+?)\*\*|(?<![\w*])\*(?<i>[^*\s][^*]*?)\*(?![\w*])|~~(?<s>.+?)~~|`(?<c>[^`]+)`|\[(?<t>[^\]]+)\]\((?<u>https?://[^)\s]+)\)"))
        {
            if (m.Index > at) p.Inlines.Add(new Run(s.Substring(at, m.Index - at))); at = m.Index + m.Length; if (m.Groups["b"].Success) p.Inlines.Add(new Run(m.Groups["b"].Value) { FontWeight = FontWeights.Bold }); else if (m.Groups["i"].Success) p.Inlines.Add(new Run(m.Groups["i"].Value) { FontStyle = FontStyles.Italic }); else if (m.Groups["s"].Success) p.Inlines.Add(new Run(m.Groups["s"].Value) { TextDecorations = TextDecorations.Strikethrough }); else if (m.Groups["c"].Success) p.Inlines.Add(new Run(m.Groups["c"].Value) { FontFamily = new FontFamily("Cascadia Mono, Consolas") }); else { Uri u; if (!Uri.TryCreate(m.Groups["u"].Value, UriKind.Absolute, out u)) { p.Inlines.Add(new Run(m.Value)); continue; } var h = new Hyperlink(new Run(m.Groups["t"].Value)) { NavigateUri = u }; Blue(h); p.Inlines.Add(h); }
        }
        if (at < s.Length) p.Inlines.Add(new Run(s.Substring(at)));
    }
    List<Block> FromMarkdown(string text)
    {
        var o = new List<Block>(); var ls = text.Replace("\r", "").Split('\n'); Func<string, double, bool, Paragraph> line = (s, z, b) => { var p = new Paragraph { FontSize = z, FontWeight = b ? FontWeights.Bold : FontWeights.Normal, Margin = new Thickness(0, 0, 0, 3) }; Inlines_(p, s); return p; };
        for (int i = 0; i < ls.Length; i++)
        {
            var s = ls[i]; var t = s.Trim(); var h = Regex.Match(t, @"^(#{1,6})\s+(.+?)\s*#*$"); var c = Regex.Match(t, @"^[-*+]\s+\[([ xX])\]\s+(.*)$"); var li = Regex.Match(t, @"^([-*+]|\d+[.)])\s+(.*)$"); if (t == "") continue; if (Regex.IsMatch(t, @"^(-{3,}|\*{3,}|_{3,})$")) { var p = new Paragraph(new Run(Note.Rule)); DressRule(p); o.Add(p); continue; }
            if (h.Success) { int k = h.Groups[1].Length; o.Add(line(h.Groups[2].Value, k == 1 ? 24 : k == 2 ? 18 : 15, true)); continue; } if (c.Success) { o.Add(line((c.Groups[1].Value == " " ? Off : On) + " " + c.Groups[2].Value, 14, false)); continue; }
            if (t.StartsWith("```")) { var b = new List<string>(); while (++i < ls.Length && !ls[i].Trim().StartsWith("```")) b.Add(ls[i]); foreach (var x in b) o.Add(new Paragraph(new Run(x)) { FontFamily = new FontFamily("Cascadia Mono, Consolas"), Background = U.B(0x808080, 40), Padding = new Thickness(8, 4, 0, 4), Margin = new Thickness(0) }); continue; }
            if (li.Success) { bool num = char.IsDigit(t[0]); var l = new List { MarkerStyle = num ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc, Margin = new Thickness(0, 0, 0, 3) }; for (; ; i++) { l.ListItems.Add(new ListItem(line(li.Groups[2].Value, 14, false))); if (i + 1 >= ls.Length) break; var n = ls[i + 1].Trim(); li = Regex.Match(n, @"^([-*+]|\d+[.)])\s+(.*)$"); if (!li.Success || char.IsDigit(n[0]) != num || Regex.IsMatch(n, @"^[-*+]\s+\[[ xX]\]")) break; } o.Add(l); continue; }
            if (t[0] == '|' && i + 1 < ls.Length && Regex.IsMatch(ls[i + 1].Trim(), @"^\|?[\s:|-]+\|?$") && ls[i + 1].Contains("-")) { var tb = new Table { CellSpacing = 0, BorderBrush = U.B(0x808080, 120), BorderThickness = new Thickness(0.5) }; var g = new TableRowGroup(); tb.RowGroups.Add(g); for (int r = i; r < ls.Length && ls[r].Trim().StartsWith("|"); r++) { i = r; if (g.Rows.Count == 1 && Regex.IsMatch(ls[r].Trim(), @"^\|?[\s:|-]+\|?$")) continue; var row = new TableRow(); foreach (var x in ls[r].Trim().Trim('|').Split('|')) { var cell = Cell(); Inlines_((Paragraph)cell.Blocks.FirstBlock, x.Trim()); row.Cells.Add(cell); } g.Rows.Add(row); } for (int k = 0; k < g.Rows.Max(r => r.Cells.Count); k++) tb.Columns.Add(new TableColumn()); o.Add(tb); continue; }
            o.Add(line(t.TrimStart('>', ' '), 14, false));
        }
        return o;
    }
    IEnumerable<Block> Chosen() { return ed.Selection.IsEmpty ? ed.Document.Blocks.ToList() : ed.Document.Blocks.Where(b => b.ContentEnd.CompareTo(ed.Selection.Start) > 0 && b.ContentStart.CompareTo(ed.Selection.End) < 0).ToList(); }
    void CopyMarkdown() { if (cur != null) U.Try(() => Clipboard.SetText(Markdown(Chosen()))); }
    void PasteMarkdown(string text)
    {
        if (cur == null || ed.IsReadOnly || text.Trim() == "") return; ed.BeginChange(); try { if (!ed.Selection.IsEmpty) ed.Selection.Text = ""; Block at = ed.CaretPosition.Paragraph; while (at != null && !(at.Parent is FlowDocument)) { DependencyObject o = at.Parent; while (o != null && !(o is Block)) o = LogicalTreeHelper.GetParent(o); at = o as Block; } var first = at as Paragraph; foreach (var b in FromMarkdown(text)) { if (at == null) ed.Document.Blocks.Add(b); else ed.Document.Blocks.InsertAfter(at, b); at = b; } if (first != null && TextOf(first).Trim() == "") ed.Document.Blocks.Remove(first); if (at != null) ed.CaretPosition = at.ContentEnd; } finally { ed.EndChange(); } dirty = true; Save(true);
    }

    // ---- Pens: name, width, see-through (255 = not), flat tip ----
    static readonly object[][] Pens = { new object[] { "Pen", 2.6, 255, false }, new object[] { "Monoline", 1.4, 255, false }, new object[] { "Marker", 14.0, 120, true }, new object[] { "Pencil", 1.7, 165, false }, new object[] { "Crayon", 7.0, 205, false }, new object[] { "Fountain", 5.0, 255, true }, new object[] { "Reed", 9.0, 255, true }, new object[] { "Watercolor", 22.0, 70, false } };
    static DrawingAttributes Tip(int pen, uint col, double k)
    {
        var p = Pens[pen]; double w = (double)p[1] * k; var c = U.C(col); c.A = (byte)(int)p[2]; var a = new DrawingAttributes { Color = c, Width = w, Height = w, FitToCurve = true }; if ((bool)p[3]) { a.StylusTip = StylusTip.Rectangle; a.Height = Math.Max(1, w * (pen == 2 ? .45 : .22)); var m = new Matrix(); m.Rotate(-38); a.StylusTipTransform = m; } return a;
    }
    InkCanvas Ink(StackPanel into)
    {
        var c = new InkCanvas { Width = 620, Height = 360, Background = Brushes.White }; Perfect.On(c); var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 6) }; uint col = 0x1D1D1F; int pen = 0; double size = 1; var undo = new Stack<Stroke>(); Action set = () => { c.EditingMode = InkCanvasEditingMode.Ink; c.DefaultDrawingAttributes = Tip(pen, col, size); }; set();
        var names = K.Tabs(Pens.Select(p => (string)p[0]).ToArray(), 0, i => { pen = i; set(); }); names.HorizontalAlignment = HorizontalAlignment.Center; names.Margin = new Thickness(0, 10, 0, 0); var sz = U.Range(.4, 3, 1, v => { size = v; set(); }, true, 80); AutomationProperties.SetName(sz, "Thickness"); sz.Margin = new Thickness(10, 0, 10, 0); sz.VerticalAlignment = VerticalAlignment.Center;
        tools.Children.Add(Caps(Tool(0xE75C, "Eraser", () => c.EditingMode = InkCanvasEditingMode.EraseByStroke, 15), Tool(0xEF20, "Select", () => c.EditingMode = InkCanvasEditingMode.Select, 15), Tool(0xE7A7, "Undo", () => { if (c.Strokes.Count > 0) { undo.Push(c.Strokes[c.Strokes.Count - 1]); c.Strokes.RemoveAt(c.Strokes.Count - 1); } }, 15), Tool(0xE7A6, "Redo", () => { if (undo.Count > 0) c.Strokes.Add(undo.Pop()); }, 15))); tools.Children.Add(sz);
        foreach (var x in new uint[] { 0x1D1D1F, 0x007AFF, 0x34C759, 0xFFCC00, 0xFF3B30, 0xAF52DE }) { var k = x; tools.Children.Add(K.Bare(new Border { Width = 28, Height = 30, Background = Brushes.Transparent, Child = new System.Windows.Shapes.Ellipse { Width = 18, Height = 18, Fill = U.B(k), Stroke = U.B(0x808080, 120) } }, "Color " + k.ToString("X6"), () => { col = k; set(); })); } into.Children.Add(new Border { CornerRadius = new CornerRadius(8), ClipToBounds = true, Child = c, HorizontalAlignment = HorizontalAlignment.Center }); into.Children.Add(names); into.Children.Add(tools); var hint = U.T("Rest at the end of a line, rectangle, triangle or oval to make it perfect.", 11, false, "Text2"); hint.HorizontalAlignment = HorizontalAlignment.Center; into.Children.Add(hint); return c;
    }

    void MoreCheck(string dir)
    {
        New(); ed.Document.Blocks.Clear(); ed.Document.Blocks.Add(new Paragraph()); ed.CaretPosition = ed.Document.Blocks.FirstBlock.ContentStart; const string md = "# Liburan\n## Pantai\nBawa **payung** dan *topi*, lihat [peta](https://example.com/peta)\n- [ ] Tiket\n- [x] Hotel\n---\n- pasir\n- ombak\n1. pagi\n2. sore\n| Hari | Biaya |\n| --- | --- |\n| Senin | 100 |"; PasteMarkdown(md); var got = Markdown(ed.Document.Blocks.ToList()); K.Must(got == md, "Markdown and back:\n" + got);
        var a = cur; Save(true); K.Must(Heads(a).SequenceEqual(new[] { "Pantai" }), "headings"); App.Shot(dir + "/notes-markdown.png"); New(); ed.Document.Blocks.Clear(); ed.Document.Blocks.Add(new Paragraph(new Run("Catatan kedua")) { FontSize = 24, FontWeight = FontWeights.Bold }); ed.Document.Blocks.Add(new Paragraph()); ed.CaretPosition = ed.Document.Blocks.LastBlock.ContentEnd; PutLink("Pantai", new Uri("macnote:" + a.Id + "?Pantai")); var b = cur; Open(a); Open(b); var h = ed.Document.Blocks.OfType<Paragraph>().SelectMany(p => p.Inlines).OfType<Hyperlink>().FirstOrDefault(); K.Must(h != null && h.NavigateUri.OriginalString.EndsWith("?Pantai"), "link kept"); K.Must(h != null && Follow(h.ContentStart.GetPositionAtOffset(3)) && cur == a, "link followed"); AddLink(); App.Shot(dir + "/notes-link.png"); Dismiss();
        Open(b); ed.Document.Blocks.Add(new Paragraph(new Run("ini kalimat yang kurang rapi"))); writer.Check(n => App.Shot(dir + "/" + (n == null ? "notes-wait" : "notes-" + n) + ".png")); dirty = false; K.Must(Perfect.Of(Enumerable.Range(0, 60).Select(i => new Point(100 + 50 * Math.Cos(i / 9.5) + i % 3, 100 + 50 * Math.Sin(i / 9.5))).ToList()).Count == 73, "a perfect oval"); foreach (var n in new[] { a, b }) Erase(n); cur = null; Index(); Sides(); Rows(true);
    }
}
