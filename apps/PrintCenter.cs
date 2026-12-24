// Print Center: printers and what each is printing; cancel, pause, set the default, print a test page.
using System;
using System.Windows.Media;
using System.Windows.Input;
using System.Collections.Generic;
using System.Linq;
using System.Printing;
using System.Windows;
using System.Windows.Controls;

[assembly: System.Reflection.AssemblyTitle("Print Center")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Print Center", x => { var w = new PrintWin(); App.Win = w; return w; }, dir => ((PrintWin)App.Win).Check(dir)); }
}

class Job { public int Id, Done, Pages; public string Name, State, Who, Printer; public DateTime At; }
class Printer { public string Name, State, Driver, Port, Place; public bool Paused, Shared; public List<Job> Jobs = new List<Job>(); }

class PrintWin : MacWin
{
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly ContentControl body = new ContentControl(); readonly Grid lead = new Grid { Margin = new Thickness(14, 9, 14, 7), Height = 36 }; readonly TextBlock title = U.T("", 14, true), sub = U.T("", 11, false, "Text2"); readonly Button pause; List<Printer> all = new List<Printer>(); string cur = "", normal = "", seen = ""; bool reading;

    public PrintWin() : base("Print Center", "printcenter.png", 860, 540, 240)
    {
        App.Win = this; MinWidth = 700; MinHeight = 400; var tg = Caps(Tool(SideSign, "Show or hide the sidebar", () => ToggleSide(lead))); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg); LeftSide.Children.Add(side); side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (i != null && i.Tag != null && (string)i.Tag != cur) { cur = (string)i.Tag; See(); } };
        var tt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left }; tt.Children.Add(title); tt.Children.Add(sub); lead.Children.Add(tt); var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; pause = Tool(0xE769, "Pause the printer", () => { var p = One; if (p != null) Do(p.Name, x => { if (p.Paused) x.Resume(); else x.Pause(); }); }, 13); bar.Children.Add(Caps(pause, Tool(0xE946, "Printer info", Info, 13), Tool(0xE713, "Printer options", () => { if (One != null) U.Open("rundll32.exe", "printui.dll,PrintUIEntry /e /n \"" + One.Name + "\""); }, 13), Tool(0xE710, "Add a printer", () => U.Open("ms-settings:printers"), 13))); lead.Children.Add(bar); DockPanel.SetDock(lead, System.Windows.Controls.Dock.Top); RightSide.Children.Insert(0, lead); body.Margin = new Thickness(20, 4, 20, 0); RightSide.Children.Add(body);
        PreviewKeyDown += (s, e) => { if (e.Key == Key.F5) { Load(); e.Handled = true; } }; if (App.Testing) return; Load(); K.Every(3000, () => { if (IsActive) Load(); });
    }
    Printer One { get { return all.FirstOrDefault(p => p.Name == cur); } }
    static string Words(string s) { return System.Text.RegularExpressions.Regex.Replace(s.Replace(", ", " · "), "([a-z])([A-Z])", "$1 $2"); }
    // Read away from the window: a printer that is off can take seconds to answer.
    static Tuple<List<Printer>, string> Look()
    {
        var r = new List<Printer>(); string d = ""; try { using (var q = LocalPrintServer.GetDefaultPrintQueue()) d = q.FullName; } catch (Exception) { } using (var s = new LocalPrintServer()) foreach (var q in s.GetPrintQueues(new[] { EnumeratedPrintQueueTypes.Local, EnumeratedPrintQueueTypes.Connections })) using (q)
        {
            var p = new Printer { Name = q.FullName }; r.Add(p); try { q.Refresh(); p.Paused = (q.QueueStatus & PrintQueueStatus.Paused) != 0; p.State = q.QueueStatus == PrintQueueStatus.None ? (q.NumberOfJobs > 0 ? "Printing" : "Ready") : Words(q.QueueStatus.ToString()); p.Driver = q.QueueDriver == null ? "" : q.QueueDriver.Name; p.Port = q.QueuePort == null ? "" : q.QueuePort.Name; p.Place = q.Location; p.Shared = q.IsShared; foreach (var j in q.GetPrintJobInfoCollection()) using (j) p.Jobs.Add(new Job { Id = j.JobIdentifier, Name = j.Name, State = j.JobStatus == PrintJobStatus.None ? "Waiting" : Words(j.JobStatus.ToString()), Pages = j.NumberOfPages, Done = j.NumberOfPagesPrinted, Who = j.Submitter, Printer = p.Name, At = j.TimeJobSubmitted.ToLocalTime() }); } catch (Exception) { if (p.State == null) p.State = "Not answering"; }
        }
        return Tuple.Create(r.OrderBy(p => p.Name != d).ThenBy(p => p.Name).ToList(), d);
    }
    void Load() { if (reading) return; reading = true; U.Async(Look, r => { reading = false; Use(r.Item1, r.Item2); }, e => { reading = false; body.Content = X.Empty("The printers can't be read: " + e.Message); }); }
    void Use(List<Printer> r, string d)
    {
        var now = d + "\n" + string.Join("\n", r.Select(p => p.Name + p.State + p.Paused + string.Join(",", p.Jobs.Select(j => j.Id + j.State + j.Done)))); if (now == seen) return; seen = now; all = r; normal = d; side.Items.Clear(); int n = all.Sum(p => p.Jobs.Count); side.Items.Add(SideRow(0xE8A5, "All Jobs", "", n > 0 ? U.T(n.ToString(), 12, false, "Text2") : null)); side.Items.Add(SideHead("Printers")); foreach (var p in all) { var x = p; var i = SideRow(0xE749, p.Name, p.Name, p.Jobs.Count > 0 ? U.T(p.Jobs.Count.ToString(), 12, false, "Text2") : null); i.ContextMenu = K.Menu(K.Item(p.Paused ? "Resume" : "Pause", () => Do(x.Name, q => { if (x.Paused) q.Resume(); else q.Pause(); })), K.Item("Set as Default Printer", () => { U.Try(() => global::Win.Ok(global::Win.SetDefaultPrinterW(x.Name))); Load(); }, null, p.Name == d), K.Item("Print Test Page", () => Test(x.Name)), K.Item("Cancel All Jobs", () => Ask("Cancel all jobs of \"" + x.Name + "\"?", "What is still waiting won't be printed.", "Cancel Jobs", () => Do(x.Name, q => q.Purge()), null, "Keep"), null, false, p.Jobs.Count > 0)); side.Items.Add(i); } if (all.All(p => p.Name != cur)) cur = ""; side.SelectedItem = side.Items.OfType<ListBoxItem>().FirstOrDefault(i => i.Tag != null && (string)i.Tag == cur); See();
    }
    void See()
    {
        var one = One; title.Text = one == null ? "All Jobs" : one.Name; var js = one == null ? all.SelectMany(p => p.Jobs).OrderBy(j => j.At).ToList() : one.Jobs; sub.Text = one == null ? (js.Count == 0 ? "No jobs" : js.Count + (js.Count == 1 ? " job" : " jobs")) : one.State + (one.Name == normal ? " · Default printer" : ""); pause.IsEnabled = one != null; pause.Opacity = one == null ? .35 : 1; ((TextBlock)pause.Content).Text = ((char)(one != null && one.Paused ? 0xE768 : 0xE769)).ToString(); pause.ToolTip = one != null && one.Paused ? "Resume the printer" : "Pause the printer";
        if (js.Count == 0) { var e = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -30, 0, 0) }; var ic = U.Icon(0xE749, 46, "Text2"); ic.HorizontalAlignment = HorizontalAlignment.Center; ic.Opacity = .6; e.Children.Add(ic); var a = U.T(all.Count == 0 && seen != "" ? "No Printers" : "No Print Jobs", 19, true); a.HorizontalAlignment = HorizontalAlignment.Center; a.Margin = new Thickness(0, 12, 0, 4); e.Children.Add(a); var b = U.T(one != null && one.Paused ? "This printer is paused." : all.Count == 0 && seen != "" ? "Press + to add one." : "What you print appears here until it is done.", 12.5, false, "Text2"); b.HorizontalAlignment = HorizontalAlignment.Center; e.Children.Add(b); body.Content = e; return; }
        var s = new StackPanel(); foreach (var j in js)
        {
            var x = j; var d = new DockPanel { Margin = new Thickness(4, 9, 4, 9) }; var bs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(bs, System.Windows.Controls.Dock.Right); bool held = j.State.Contains("Paused"); bs.Children.Add(Tool(held ? 0xE768 : 0xE769, held ? "Resume this job" : "Pause this job", () => Do(x.Printer, q => { using (var y = q.GetJob(x.Id)) if (held) y.Resume(); else y.Pause(); }), 13)); bs.Children.Add(Tool(0xE711, "Cancel this job", () => Do(x.Printer, q => { using (var y = q.GetJob(x.Id)) y.Cancel(); }), 12)); d.Children.Add(bs); var ic = U.Icon(0xE8A5, 26, "Accent"); ic.Width = 40; d.Children.Add(ic); var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(U.T(j.Name, 13, true)); t.Children.Add(U.T(j.State + " · " + (j.Pages > 0 ? j.Done + " of " + j.Pages + (j.Pages == 1 ? " page" : " pages") + " · " : "") + (one == null ? j.Printer + " · " : "") + j.Who + " · " + K.Time(j.At), 11.5, false, "Text2")); if (j.Pages > 0) { var pb = U.Dyn(new Border { Height = 4, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 6, 20, 0) }, Border.BackgroundProperty, "Track"); var pf = U.Dyn(new Border { CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left }, Border.BackgroundProperty, "Accent"); pb.SizeChanged += (o, e) => pf.Width = pb.ActualWidth * Math.Min(1, (double)x.Done / x.Pages); pb.Child = pf; t.Children.Add(pb); } d.Children.Add(t); s.Children.Add(U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 0, 1), Child = d }, Border.BorderBrushProperty, "Line"));
        }
        body.Content = X.Scroll(s);
    }
    void Info() { var p = One; if (p == null) { Tell("Pick a printer first", "Click a printer on the left."); return; } var t = U.Btn("Print Test Page", () => { Dismiss(); Test(p.Name); }); var d = U.Btn("Set as Default", () => { Dismiss(); U.Try(() => global::Win.Ok(global::Win.SetDefaultPrinterW(p.Name))); Load(); }); Ask(p.Name, p.State, "Done", null, K.Form(X.Info("Driver", p.Driver, "Port", p.Port, "Location", p.Place, "Shared", p.Shared ? "Yes" : "No", "Default", p.Name == normal ? "Yes" : "No"), U.Buttons(d, t)), null, null, 420); }
    // Pausing and cancelling another person's job need administrator rights.
    void Do(string name, Action<PrintQueue> a)
    {
        U.Async(() => { try { using (var s = new PrintServer(null, PrintSystemDesiredAccess.AdministrateServer)) using (var q = s.GetPrintQueue(name, new string[0])) a(q); } catch (Exception) { using (var s = new LocalPrintServer()) using (var q = s.GetPrintQueue(name)) a(q); } return true; }, r => Load(), e => { Tell("The printer refused", e.Message); Load(); });
    }
    void Test(string name) { try { foreach (System.Management.ManagementObject o in new System.Management.ManagementObjectSearcher("SELECT * FROM Win32_Printer WHERE Name = '" + name.Replace("\\", "\\\\").Replace("'", "\\'") + "'").Get()) using (o) o.InvokeMethod("PrintTestPage", null); } catch (Exception e) { Tell("The test page can't be printed", e.Message); } }

    public void Check(string dir)
    {
        var l = Look(); K.Must(l.Item1.Count > 0 && l.Item1.All(p => p.State != null), "printers"); var a = new Printer { Name = "Office Printer", State = "Printing", Driver = "Class Driver", Port = "USB001" }; a.Jobs.Add(new Job { Id = 1, Name = "Report.pdf", State = "Printing", Done = 2, Pages = 5, Who = "Me", Printer = a.Name, At = new DateTime(2026, 12, 24, 9, 30, 0) }); a.Jobs.Add(new Job { Id = 2, Name = "Photo 12.jpg", State = "Waiting", Pages = 1, Who = "Me", Printer = a.Name, At = new DateTime(2026, 12, 24, 9, 31, 0) }); var b = new Printer { Name = "Print to PDF", State = "Ready" }; Use(new List<Printer> { a, b }, "Office Printer"); App.Shot(dir + "/printcenter.png"); cur = "Print to PDF"; See(); App.Shot(dir + "/printcenter-none.png");
    }
}
