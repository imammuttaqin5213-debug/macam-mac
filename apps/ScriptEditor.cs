// Script Editor: write and run PowerShell, Command Prompt, VBScript or JScript; the result shows below.
using System;
using System.Windows.Documents;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

[assembly: System.Reflection.AssemblyTitle("Script Editor")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Script Editor", x => { var w = new ScriptWin(x); App.Win = w; return w; }, dir => ((ScriptWin)App.Win).Check(dir)); }
}

class ScriptWin : MacWin
{
    static readonly string[] Langs = { "PowerShell", "Command Prompt", "VBScript", "JScript" }, Exts = { ".ps1", ".cmd", ".vbs", ".js" };
    readonly RichTextBox ed = new RichTextBox(); readonly TextBox outp = new TextBox(); readonly ComboBox lang; readonly TextBlock name = U.T("Untitled", 14, true), state = U.T("", 11, false, "Text2"); readonly Button run, stop, rec; readonly Border tabs = new Border { HorizontalAlignment = HorizontalAlignment.Center }, hold = new Border(); readonly Grid page = new Grid(); FrameworkElement library; Process proc; string file, about = "", result = ""; readonly StringBuilder log = new StringBuilder(); bool dirty, painting; int pane = 1;

    public ScriptWin(string arg) : base("Script Editor", "scripteditor.png", 820, 640, 0)
    {
        App.Win = this; Plain(); MinWidth = 620; var bar = new DockPanel { Margin = new Thickness(10, 9, 14, 7), Height = 36, LastChildFill = false }; var tt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) }; tt.Children.Add(name); tt.Children.Add(state); bar.Children.Add(tt);
        rec = Tool(0xE8A5, "New script (Ctrl+N)", New, 13); stop = Tool(0xE71A, "Stop (Ctrl+.)", Stop, 13); run = Tool(0xE768, "Run (Ctrl+R)", Run, 14); var lib = Tool(0xE8F1, "Open the dictionary of commands", Library, 13); var files = Caps(rec, Tool(0xE8E5, "Open (Ctrl+O)", Open, 13), Tool(0xE74E, "Save (Ctrl+S)", () => Save(false), 13), lib); var go = Caps(stop, run, Tool("M3,6.5L7,2.5L9.5,5L5.5,9ZM8,7L14,13L13,14L7,8", "Compile: check the script (Ctrl+K)", Compile)); foreach (var x in new[] { files, go }) { DockPanel.SetDock(x, System.Windows.Controls.Dock.Right); x.Margin = new Thickness(10, 0, 0, 0); bar.Children.Add(x); } TopBar.Children.Add(bar);
        lang = U.Pop(Langs, 0, i => Paint()); System.Windows.Automation.AutomationProperties.SetName(lang, "Language"); lang.HorizontalAlignment = HorizontalAlignment.Left; var nav = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 1), Padding = new Thickness(12, 3, 12, 3), Child = lang }, Border.BorderBrushProperty, "Line"); DockPanel.SetDock(nav, System.Windows.Controls.Dock.Top);
        foreach (var t in new Control[] { ed, outp }) { t.FontFamily = new FontFamily("Cascadia Mono, Consolas"); t.FontSize = 13; t.BorderThickness = new Thickness(0); t.Padding = new Thickness(12, 9, 12, 9); t.Background = Brushes.Transparent; U.Dyn(t, Control.ForegroundProperty, "Text"); } ed.AcceptsTab = true; ed.IsUndoEnabled = true; ed.VerticalScrollBarVisibility = outp.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; ed.SpellCheck.IsEnabled = false; U.Dyn(ed, System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "Text"); outp.AcceptsReturn = true; outp.TextWrapping = TextWrapping.Wrap; System.Windows.Automation.AutomationProperties.SetName(ed, "Script"); System.Windows.Automation.AutomationProperties.SetName(outp, "Result");
        page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5, GridUnitType.Star) }); page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3, GridUnitType.Star) }); page.Children.Add(ed); var split = new GridSplitter { Height = 5, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent }; var foot = new Border { Height = 34, Padding = new Thickness(0, 0, 0, 3), Child = tabs }; var fb = new DockPanel(); DockPanel.SetDock(foot, System.Windows.Controls.Dock.Bottom); fb.Children.Add(foot); fb.Children.Add(outp); var low = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = fb }, Border.BorderBrushProperty, "Track"); Grid.SetRow(low, 2); page.Children.Add(low); Grid.SetRow(split, 1); page.Children.Add(split); hold.Child = page; LeftSide.Children.Add(nav); LeftSide.Children.Add(hold); Pane(1);
        outp.TextChanged += (s, e) => { if (pane == 0) about = outp.Text; }; ed.TextChanged += (s, e) => { if (painting) return; if (!dirty) { dirty = true; Name_(); } }; DataObject.AddPastingHandler(ed, (s, e) => { if (e.DataObject.GetDataPresent(DataFormats.UnicodeText)) { var o = new DataObject(); o.SetData(DataFormats.UnicodeText, e.DataObject.GetData(DataFormats.UnicodeText)); e.DataObject = o; } });
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; if (e.Key == Key.R) Run(); else if (e.Key == Key.K) Compile(); else if (e.Key == Key.N) New(); else if (e.Key == Key.OemPeriod) Stop(); else if (e.Key == Key.S) Save(false); else if (e.Key == Key.O) Open(); else if (e.Key == Key.D1 || e.Key == Key.D2 || e.Key == Key.D3) Pane(e.Key - Key.D1); else return; e.Handled = true; };
        Closing += (s, e) => { if (!dirty || App.Testing) { Stop(); return; } e.Cancel = true; Ask("Do you want to keep this script \"" + Short + "\"?", "You can choose to save your changes, or delete this script now.", "Save", () => { if (Save(false)) { dirty = false; Close(); } }, null, "Delete", () => { dirty = false; Close(); }); };
        Body = ""; if (!string.IsNullOrEmpty(arg) && File.Exists(arg)) Load(arg); dirty = false; Name_(); On(false);
    }
    void On(bool running) { run.IsEnabled = !running; run.Opacity = running ? .35 : 1; stop.IsEnabled = running; stop.Opacity = running ? 1 : .35; }
    // Each line is a paragraph of its own.
    string Body
    {
        get { return string.Join("\r\n", ed.Document.Blocks.OfType<Paragraph>().Select(p => new TextRange(p.ContentStart, p.ContentEnd).Text.Replace("\r\n", "\n").Replace("\n", "\r\n"))); }
        set { painting = true; var d = new FlowDocument { PagePadding = new Thickness(0), PageWidth = 4000 }; foreach (var l in (value ?? "").Replace("\r\n", "\n").Split('\n')) d.Blocks.Add(new Paragraph(new Run(l)) { Margin = new Thickness(0) }); ed.Document = d; painting = false; Paint(); }
    }
    static readonly string[] Words = { "if|else|elseif|foreach|for|while|do|switch|function|return|break|continue|try|catch|finally|throw|param|in|begin|process|end|until", "if|else|for|do|goto|call|exit|set|echo|rem|not|exist|defined|in|setlocal|endlocal|pause", "if|then|else|elseif|end|for|each|next|do|loop|while|wend|select|case|function|sub|dim|set|call|exit|on|error|resume|new|nothing|true|false|and|or|not", "if|else|for|while|do|switch|case|break|continue|function|return|var|new|try|catch|finally|throw|null|true|false|typeof|in" };
    static readonly Brush[] Hues = { U.B(0x8A8A8E), U.B(0xB3261E), U.B(0x0433FF), U.B(0x408000), U.B(0x6B2FB3) };   // Remark, text, word of the language, variable, command.
    // Colors the words, as Compile does on macOS; the cursor stays on its letter.
    void Paint()
    {
        if (painting || ed.Document == null) return; painting = true; ed.BeginChange(); int l = lang == null ? 0 : lang.SelectedIndex; var ps = ed.Document.Blocks.OfType<Paragraph>().ToList(); int at = -1, col = 0; if (ed.CaretPosition.Paragraph != null) { at = ps.IndexOf(ed.CaretPosition.Paragraph); col = new TextRange(ed.CaretPosition.Paragraph.ContentStart, ed.CaretPosition).Text.Length; }
        var rx = new Regex((l == 0 ? "(?<r>#.*$)" : l == 1 ? "(?<r>^\\s*(?:rem\\b|::).*$)" : l == 2 ? "(?<r>'.*$)" : "(?<r>//.*$)") + "|(?<s>\"[^\"]*\"?" + (l == 0 || l == 3 ? "|'[^']*'?" : "") + ")|(?<v>" + (l == 0 ? "\\$[\\w:]+" : l == 1 ? "%[^%\\s]+%|%%\\w" : "(?!)") + ")|(?<c>\\b[A-Za-z]+-[A-Za-z]+\\b)|(?<w>\\b(?:" + Words[l] + ")\\b)", l == 3 ? RegexOptions.None : RegexOptions.IgnoreCase); if (ps.Count < 4000) foreach (var p in ps)
        {
            var t = new TextRange(p.ContentStart, p.ContentEnd).Text; p.Margin = new Thickness(0); p.Inlines.Clear(); int k = 0; foreach (Match m in rx.Matches(t)) { if (m.Length == 0) continue; if (m.Index > k) p.Inlines.Add(new Run(t.Substring(k, m.Index - k))); int h = m.Groups["r"].Success ? 0 : m.Groups["s"].Success ? 1 : m.Groups["w"].Success ? 2 : m.Groups["v"].Success ? 3 : 4; var r = new Run(m.Value) { Foreground = Hues[h] }; if (h == 2) r.FontWeight = FontWeights.SemiBold; if (h == 0) r.FontStyle = FontStyles.Italic; p.Inlines.Add(r); k = m.Index + m.Length; } if (k < t.Length || t == "") p.Inlines.Add(new Run(t.Substring(k)));
        }
        if (at >= 0 && at < ps.Count) { var q = ps[at].ContentStart; int left = col; while (q != null && q.CompareTo(ps[at].ContentEnd) < 0) { if (q.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.Text) { int n = q.GetTextRunLength(LogicalDirection.Forward); if (left <= n) { q = q.GetPositionAtOffset(left); break; } left -= n; } q = q.GetNextContextPosition(LogicalDirection.Forward); } if (q != null) ed.CaretPosition = q; }
        ed.EndChange(); painting = false;
    }
    void Pane(int p) { pane = -1; tabs.Child = K.Tabs(new[] { "Description", "Result", "Log" }, p, Pane); outp.IsReadOnly = p != 0; outp.Text = p == 0 ? about : p == 1 ? result : log.ToString(); outp.FontFamily = new FontFamily(p == 0 ? "Segoe UI Variable Text, Segoe UI" : "Cascadia Mono, Consolas"); pane = p; if (p == 2) outp.ScrollToEnd(); }
    string Short { get { return file == null ? "Untitled" : Path.GetFileName(file); } }
    void Name_() { name.Text = Short + (dirty ? " — Edited" : ""); }
    void New() { try { Process.Start(Process.GetCurrentProcess().MainModule.FileName); } catch (Exception e) { Tell("A new window can't be opened", e.Message); } }
    void Open() { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Scripts|*.ps1;*.cmd;*.bat;*.vbs;*.js|All files|*.*" }; if (d.ShowDialog(this) != true) return; Action go = () => Load(d.FileName); if (dirty) Ask("Replace the script in this window?", "Your changes to \"" + Short + "\" will be lost.", "Replace", go); else go(); }
    void Load(string f) { try { var t = File.ReadAllText(f); file = f; var x = Path.GetExtension(f).ToLowerInvariant(); lang.SelectedIndex = x == ".bat" ? 1 : Math.Max(0, Array.IndexOf(Exts, x)); Body = t; dirty = false; Name_(); } catch (Exception e) { Tell("The script can't be opened", e.Message); } }
    bool Save(bool asNew)
    {
        var f = file; if (f == null || asNew) { var d = new Microsoft.Win32.SaveFileDialog { FileName = Short, DefaultExt = Exts[lang.SelectedIndex], Filter = Langs[lang.SelectedIndex] + "|*" + Exts[lang.SelectedIndex] }; if (d.ShowDialog(this) != true) return false; f = d.FileName; }
        try { File.WriteAllText(f, Body, lang.SelectedIndex == 0 ? new UTF8Encoding(true) : lang.SelectedIndex == 1 ? (Encoding)new UTF8Encoding(false) : Encoding.Unicode); file = f; dirty = false; Name_(); return true; } catch (Exception e) { Tell("The script can't be saved", e.Message); return false; }
    }
    // Reads the script without running it. Only PowerShell can say where a mistake is.
    void Compile()
    {
        Paint(); if (lang.SelectedIndex != 0) { state.Text = "Compiled"; return; } state.Text = "Compiling…"; var t = Body; U.Async(() => Mistake(t), m => { state.Text = m == "" ? "Compiled" : ""; if (m == "") return; var w = m.Split(new[] { '|' }, 2); int n; int.TryParse(w[0], out n); var ps = ed.Document.Blocks.OfType<Paragraph>().ToList(); if (n > 0 && n <= ps.Count) { ed.Focus(); ed.Selection.Select(ps[n - 1].ContentStart, ps[n - 1].ContentEnd); } Tell("Syntax Error", "Line " + w[0] + ": " + w[1]); }, e => { state.Text = ""; Tell("The script can't be checked", e.Message); });
    }
    static string Mistake(string text)
    {
        var f = Path.Combine(Path.GetTempPath(), "macam-check-" + Guid.NewGuid().ToString("N") + ".txt"); File.WriteAllText(f, text, new UTF8Encoding(true)); try { return Ps("$t=$null;$e=$null;[void][System.Management.Automation.Language.Parser]::ParseInput([IO.File]::ReadAllText('" + f.Replace("'", "''") + "'),[ref]$t,[ref]$e);if($e.Count){\"$($e[0].Extent.StartLineNumber)|$($e[0].Message)\"}"); } finally { File.Delete(f); }
    }
    static string Ps(string c) { var p = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes("[Console]::OutputEncoding=[Text.Encoding]::UTF8;$ProgressPreference='SilentlyContinue';" + c))) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 }; using (var x = Process.Start(p)) { var o = x.StandardOutput.ReadToEnd(); x.WaitForExit(); return o.Trim(); } }
    // Every command PowerShell brings, grouped the way macOS shows an app's dictionary.
    void Library()
    {
        if (hold.Child != page) { hold.Child = page; return; } if (library != null) { hold.Child = library; return; } hold.Child = X.Empty("Reading the dictionary…"); U.Async(() => Ps("Get-Command -CommandType Cmdlet -Module Microsoft.PowerShell.Utility,Microsoft.PowerShell.Management,Microsoft.PowerShell.Security,Microsoft.PowerShell.Diagnostics,Microsoft.PowerShell.Core | Sort-Object ModuleName,Name | ForEach-Object { $_.ModuleName + '|' + $_.Name + '|' + (@($_.Definition -split \"`n\" | Where-Object { $_.Trim() })[0]).Trim() }"), t => { library = Book(t.Split('\n').Select(l => l.Trim().Split(new[] { '|' }, 3)).Where(w => w.Length == 3).ToList()); if (hold.Child != page) hold.Child = library; }, e => { hold.Child = page; Tell("The dictionary can't be read", e.Message); });
    }
    FrameworkElement Book(List<string[]> all)
    {
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var suites = new ListBox { Style = (Style)U.Res["Side"], Margin = new Thickness(0, 8, 0, 0) }; var cmds = new ListBox { Style = (Style)U.Res["Long"], Padding = new Thickness(8) }; var text = new ContentControl(); Grid.SetColumn(cmds, 1); Grid.SetColumn(text, 2); g.Children.Add(suites); g.Children.Add(cmds); g.Children.Add(text);
        Func<string, string> nice = n => n.Substring(n.LastIndexOf('.') + 1) + " Suite"; foreach (var n in all.Select(w => w[0]).Distinct()) suites.Items.Add(X.Plain(nice(n), n)); Action<IEnumerable<string[]>, string> show = (ws, n) => { var s = new StackPanel(); var h = new DockPanel { Margin = new Thickness(12, 12, 12, 12) }; var a = U.T(nice(n), 15, true, "Text", true); a.Width = 140; h.Children.Add(a); var b = U.T("Commands that come with PowerShell", 12.5, false, "Text", true); b.TextAlignment = TextAlignment.Right; h.Children.Add(b); s.Children.Add(U.Dyn(new Border { Child = h }, Border.BackgroundProperty, "Track")); foreach (var w in ws) { var t = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(14, 12, 12, 0) }; U.Dyn(t, TextBlock.ForegroundProperty, "Text"); t.Inlines.Add(new Bold(new Run(w[1]))); t.Inlines.Add(new Italic(new Run(" v"))); s.Children.Add(t); foreach (Match m in Regex.Matches(w[2].Substring(Math.Min(w[2].Length, w[1].Length)), "\\[*-(\\w+)\\]?(?: <([^>]+)>)?\\]?")) { var q = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Margin = new Thickness(40, 3, 12, 0) }; U.Dyn(q, TextBlock.ForegroundProperty, "Text"); q.Inlines.Add(new Run("[")); q.Inlines.Add(new Bold(new Run(m.Groups[1].Value))); q.Inlines.Add(new Run((m.Groups[2].Success ? " " + m.Groups[2].Value : "") + "]")); s.Children.Add(q); } } s.Margin = new Thickness(0, 0, 0, 20); text.Content = X.Scroll(s); };
        suites.SelectionChanged += (s, e) => { var i = suites.SelectedItem as ListBoxItem; if (i == null) return; var n = (string)i.Tag; cmds.ItemsSource = all.Where(w => w[0] == n).Select(w => X.Plain(w[1], w)).ToList(); cmds.SelectedIndex = 0; }; cmds.SelectionChanged += (s, e) => { var i = cmds.SelectedItem as ListBoxItem; if (i != null) { var w = (string[])i.Tag; show(new[] { w }, w[0]); } }; cmds.MouseDoubleClick += (s, e) => { var i = cmds.SelectedItem as ListBoxItem; if (i == null) return; hold.Child = page; ed.CaretPosition.InsertTextInRun(((string[])i.Tag)[1] + " "); ed.Focus(); }; suites.SelectedIndex = 0; return g;
    }
    // The script runs from a temporary file, as the person who opened Script Editor.
    public static ProcessStartInfo Command(int l, string path)
    {
        var p = l == 0 ? new ProcessStartInfo("powershell.exe", "-NoProfile -NoLogo -ExecutionPolicy Bypass -File \"" + path + "\"") : l == 1 ? new ProcessStartInfo("cmd.exe", "/d /c \"\"" + path + "\"\"") : new ProcessStartInfo("cscript.exe", "//NoLogo \"" + path + "\"");
        p.UseShellExecute = false; p.CreateNoWindow = true; p.RedirectStandardOutput = p.RedirectStandardError = true; p.StandardOutputEncoding = p.StandardErrorEncoding = l == 0 ? Encoding.UTF8 : Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage); p.WorkingDirectory = Path.GetTempPath(); return p;
    }
    void Run()
    {
        if (proc != null) return; hold.Child = page; Paint(); int l = lang.SelectedIndex; var tmp = Path.Combine(Path.GetTempPath(), "macam-script-" + Guid.NewGuid().ToString("N").Substring(0, 8) + Exts[l]);
        File.WriteAllText(tmp, (l == 0 ? "[Console]::OutputEncoding = [Text.Encoding]::UTF8\r\n" : "") + Body, l == 1 ? (Encoding)new UTF8Encoding(false) : l == 0 ? new UTF8Encoding(true) : Encoding.Unicode);
        result = ""; Pane(1); state.Text = "Running…"; On(true); var started = DateTime.Now; log.Append("— " + started.ToString("HH:mm:ss") + "  " + Short + "\r\n");
        try
        {
            proc = new Process { StartInfo = Command(l, tmp), EnableRaisingEvents = true };
            DataReceivedEventHandler add = (s, e) => { if (e.Data != null) Dispatcher.BeginInvoke((Action)(() => { result += e.Data + "\r\n"; log.Append(e.Data + "\r\n"); if (log.Length > 400000) log.Remove(0, 200000); if (pane == 1 || pane == 2) { outp.AppendText(e.Data + "\r\n"); outp.ScrollToEnd(); } })); };
            proc.OutputDataReceived += add; proc.ErrorDataReceived += add; var me = proc;
            proc.Exited += (s, e) => { int code = 0; try { me.WaitForExit(); code = me.ExitCode; } catch (Exception) { } Dispatcher.BeginInvoke((Action)(() => { if (state.Text != "Stopped") state.Text = "Finished in " + (DateTime.Now - started).TotalSeconds.ToString("0.0", K.Loc) + " s" + (code != 0 ? " · exit code " + code : ""); proc = null; On(false); try { File.Delete(tmp); } catch (IOException) { } })); };
            proc.Start(); proc.BeginOutputReadLine(); proc.BeginErrorReadLine();
        }
        catch (Exception e) { proc = null; On(false); state.Text = ""; Tell("The script can't run", e.Message); }
    }
    void Stop() { var p = proc; if (p == null) return; state.Text = "Stopped"; try { Process.Start(new ProcessStartInfo("taskkill.exe", "/T /F /PID " + p.Id) { CreateNoWindow = true, UseShellExecute = false }).WaitForExit(3000); } catch (Exception) { } }

    void Wait_(Func<bool> until, int sec) { var t0 = DateTime.Now; while (!until() && (DateTime.Now - t0).TotalSeconds < sec) { Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background); System.Threading.Thread.Sleep(40); } }
    public void Check(string dir)
    {
        var src = "# Counts, then says the answer\r\n$x = 6 * 7\r\nforeach ($i in 1..2) { \"Line $i\" }\r\n\"Jawabannya: $x\"\r\nGet-Date -Format yyyy"; Body = src; K.Must(Body == src, "text and back: " + Body); Run(); Wait_(() => proc == null, 30); K.Must(result.Contains("Jawabannya: 42"), "powershell: " + result); App.Shot(dir + "/scripteditor.png"); K.Must(Mistake("if (") != "" && Mistake("1+1") == "", "compile");
        Library(); Wait_(() => library != null, 30); K.Must(library != null, "dictionary"); App.Shot(dir + "/scripteditor-dictionary.png"); Library(); lang.SelectedIndex = 1; Body = "@echo off\r\necho halo"; Run(); Wait_(() => proc == null, 20); K.Must(result.Contains("halo"), "cmd: " + result); lang.SelectedIndex = 2; Body = "WScript.Echo 5 * 5"; Run(); Wait_(() => proc == null, 20); K.Must(result.Contains("25"), "vbs: " + result); dirty = false;
    }
}
