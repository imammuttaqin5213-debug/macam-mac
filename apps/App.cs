// System Settings: the menu on the left and the way between pages.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("System Settings")]

class Pg { public string Id, Title, Words, Parent; public int Glyph, Group; public uint Color; public Func<UIElement> Build; }

static class Start
{
    [STAThread]
    static int Main(string[] a)
    {
        var only = a.Where(x => x.StartsWith("--only=")).Select(x => x.Substring(7)).FirstOrDefault() ?? "";
        U.BlueSide = true; return App.Run(a, "System Settings", page => { var w = new SettingsWin(); App.Win = w; page = Widgets.Target(page); w.Go(Pages.ById.ContainsKey(page) ? page : "general"); return w; }, dir =>
        {
            if (only != "") App.Patience = 45;
            foreach (var light in new[] { true, false })
            {
                App.Win.Theme(light);
                if (light && (only == "" || only == "widgets")) Widgets.Shots(n => App.Shot(System.IO.Path.Combine(dir, n + ".png")));
                foreach (var p in Pages.All.Where(x => !x.Id.StartsWith("widgets") && (only == "" || only.Split(',').Contains(x.Id)) && (light || x.Id == "appearance" || x.Id == "general" || x.Id == "dock"))) { App.Win.Go(p.Id); App.Shot(System.IO.Path.Combine(dir, p.Id + (light ? "" : "-dark") + ".png")); }
            }
            if (only == "" || only == "write") { Pages.CheckWrites(); Pages.CheckMore(); Emblem.Sheet(System.IO.Path.Combine(dir, "emblems.png")); }
            Console.WriteLine("pages " + Pages.All.Count);
        });
    }
}

class SettingsWin : MacWin
{
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] };
    readonly TextBox find = new TextBox();
    readonly ScrollViewer body = new ScrollViewer { Style = (Style)U.Res["Over"] };
    readonly TextBlock title = U.T("", 15, true);
    readonly List<string> hist = new List<string>();
    readonly Button back, fwd;
    int at = -1; bool quiet;

    public SettingsWin() : base("System Settings", "settings.png", 740, 690, 226)
    {
        App.Win = this;
        var fb = SearchBox(find); fb.Margin = new Thickness(10, 6, 10, 10); find.TextChanged += (s, e) => Menu();
        find.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape) find.Text = "";
            var it = e.Key == Key.Enter && find.Text != "" ? side.Items.OfType<ListBoxItem>().FirstOrDefault(x => x.Tag != null) : null; if (it != null) Go((string)it.Tag);
        };
        DockPanel.SetDock(fb, Side.Top); LeftSide.Children.Add(fb); LeftSide.Children.Add(side);
        side.SelectionChanged += (s, e) => { var it = side.SelectedItem as ListBoxItem; if (!quiet && it != null) Go((string)it.Tag); };

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 12, 0, 8) }; back = Tool(0xE76B, "Back", () => Step(-1)); fwd = Tool(0xE76C, "Forward", () => Step(1));
        bar.Children.Add(Caps(back, U.Dyn(new Border { Width = 1, Height = 16 }, Border.BackgroundProperty, "Line"), fwd)); title.Margin = new Thickness(12, 0, 0, 0); bar.Children.Add(title); DockPanel.SetDock(bar, Side.Top); RightSide.Children.Add(bar); RightSide.Children.Add(body);
        PreviewMouseDown += (s, e) => { if (e.ChangedButton == MouseButton.XButton1) Step(-1); if (e.ChangedButton == MouseButton.XButton2) Step(1); };
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; if (e.Key == Key.F) find.Focus(); if (e.Key == Key.OemOpenBrackets) Step(-1); if (e.Key == Key.OemCloseBrackets) Step(1); };
        StateChanged += (s, e) => { if (at >= 0) Widgets.Editing(hist[at].StartsWith("widgets") && WindowState != WindowState.Minimized); }; Menu();
    }

    void Menu()
    {
        quiet = true; side.Items.Clear(); var q = find.Text.Trim().ToLowerInvariant(); int grp = 0;
        if (q == "")
        {
            var ac = new StackPanel { Orientation = Orientation.Horizontal }; ac.Children.Add(Pages.Avatar(34)); var ap = new StackPanel { Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            foreach (var t in new[] { U.T(Pages.UserName, 13, true), U.T("Windows Account", 11) }) { t.MaxWidth = 140; Inherit(t); ap.Children.Add(t); }
            ac.Children.Add(ap); side.Items.Add(new ListBoxItem { Content = ac, Tag = "account", Height = 48, Margin = new Thickness(0, 0, 0, 8) });
        }
        // Pages of one chosen item aren't found by searching.
        foreach (var p in Pages.All.Where(x => q == "" ? x.Parent == null && x.Id != "account" : x.Id != "network.detail" && x.Id != "widgets.edit" && x.Id != "notif.app" && (x.Title + " " + x.Words).ToLowerInvariant().Contains(q)))
        {
            var top = p; while (top.Parent != null) top = Pages.ById[top.Parent];
            var r = new StackPanel { Orientation = Orientation.Horizontal }; var own = p.Glyph != 0 ? p : top; r.Children.Add(U.Badge(own.Glyph, own.Color));
            var both = new StackPanel { Margin = new Thickness(8, 0, 0, 1), VerticalAlignment = VerticalAlignment.Center }; r.Children.Add(both);
            var t = U.T(p.Title); t.MaxWidth = 160; Inherit(t); both.Children.Add(t);
            if (q != "" && top != p) { var u = U.T(top.Title, 10); Inherit(u); u.Opacity = .65; both.Children.Add(u); }
            side.Items.Add(new ListBoxItem { Content = r, Tag = p.Id, Height = both.Children.Count > 1 ? 40 : 28, Margin = new Thickness(0, q == "" && p.Group != grp ? 12 : 0, 0, 0) }); grp = p.Group;
        }
        if (side.Items.Count == 0) side.Items.Add(new ListBoxItem { Content = U.T("No results", 13, false, "Text2"), IsEnabled = false, Height = 40 });
        quiet = false; Mark();
    }
    static void Inherit(TextBlock t) { t.ClearValue(TextBlock.ForegroundProperty); }   // White on the selected item.
    void Mark()
    {
        if (at < 0) return;
        quiet = true; ListBoxItem it = null;
        for (var p = Pages.ById[hist[at]]; it == null && p != null; p = p.Parent == null ? null : Pages.ById[p.Parent]) it = side.Items.OfType<ListBoxItem>().FirstOrDefault(x => (string)x.Tag == p.Id);
        side.SelectedItem = it; if (it != null) it.BringIntoView(); quiet = false;
    }

    protected override void Asked(string p) { p = Widgets.Target(p); if (Pages.ById.ContainsKey(p)) Go(p); }
    public override void Go(string id)
    {
        if (at < 0 || hist[at] != id || id == "widgets.edit") { hist.RemoveRange(at + 1, hist.Count - at - 1); hist.Add(id); at++; }
        Show(at);
    }
    public void Scroll(double y) { body.UpdateLayout(); body.ScrollToVerticalOffset(y); }   // For the self-check.
    void Step(int d) { if (at + d >= 0 && at + d < hist.Count) { at += d; Show(at); } }
    public override string Current { get { return hist[at]; } }
    public override void Refresh() { var y = body.VerticalOffset; Show(at); body.UpdateLayout(); body.ScrollToVerticalOffset(y); }
    void Show(int i)
    {
        var p = Pages.ById[hist[i]]; title.Text = p.Id == "widgets.edit" ? Widgets.Title : p.Title; Widgets.Editing(p.Id.StartsWith("widgets") && WindowState != WindowState.Minimized); back.IsEnabled = i > 0; fwd.IsEnabled = i < hist.Count - 1; UIElement c;
        try { c = p.Build(); } catch (Exception e) { App.Log(e); c = U.Group(U.Row("This page couldn't be read", null, e.Message)); }
        body.Content = new Border { Padding = new Thickness(18, 6, 18, 14), Child = c, MaxWidth = 900 }; body.ScrollToTop(); Mark();
    }
}
