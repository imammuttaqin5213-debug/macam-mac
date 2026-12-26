// The pages of System Settings, in the order of the menu on the left.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Devices.Radios;
using DS = Dock;

static class Pages
{
    public const string Pers = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", Cur = @"HKCU\Software\Microsoft\Windows\CurrentVersion", Desk = @"HKCU\Control Panel\Desktop", NT = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
    public static readonly List<Pg> All = new List<Pg>();
    public static readonly Dictionary<string, Pg> ById = new Dictionary<string, Pg>();
    public static string UserName { get { var n = ""; try { n = Win.Wmi("select FullName from Win32_UserAccount where LocalAccount=true and Name='" + Environment.UserName.Replace("'", "\\'") + "'", "FullName"); } catch (Exception e) { App.Log(e); } return n == "" ? Environment.UserName : n; } }

    static void P(string id, string title, int glyph, uint color, int group, Func<UIElement> build, string words = "", string parent = null)
    {
        var p = new Pg { Id = id, Title = title, Glyph = glyph, Color = color, Group = group, Build = build, Words = words, Parent = parent }; All.Add(p); ById[id] = p;
    }

    static Pages()
    {
        P("account", "Account", 0xE77B, U.Gray, 9, Account, "user profile picture microsoft");
        P("wifi", "Wi‑Fi", 0xE701, U.Blue, 0, WifiPage, "wifi wireless network internet password");
        P("bluetooth", "Bluetooth", 0xE702, U.Blue, 0, BtPage, "headphones mouse keyboard devices");
        P("network", "Network", 0xE774, U.Blue, 0, NetPage, "ethernet ip dns firewall vpn proxy");
        P("battery", "Energy", 0xE945, U.Green, 0, Battery, "battery power sleep health plan");
        P("general", "General", 0xE713, U.Gray, 1, General);
        P("accessibility", "Accessibility", 0xE776, U.Blue, 1, Access, "narrator magnifier contrast motion captions");
        P("appearance", "Appearance", 1, U.Dark, 1, Appearance, "dark light theme accent color icons glass");
        P("siri", "Apple Intelligence & Siri", 0xE720, U.Purple, 1, Siri, "assistant voice copilot speech");
        P("menubar", "Control Center", 0xE9E9, U.Gray, 1, MenuBar, "menu bar clock widgets logo");
        P("widgets", "Widgets", 0xF246, U.Teal, 1, Widgets.Home, "desktop gallery clock weather photo note stack");
        P("island", "Dynamic Island", 0xE7F4, U.Dark, 1, Island, "notch music notifications");
        P("dock", "Desktop & Dock", 0xE90E, U.Dark, 1, DockPage, "size magnification hide minimize hot corners trash");
        P("displays", "Displays", 0xE706, U.Blue, 1, Displays, "brightness resolution night shift refresh rate");
        P("saver", "Screen Saver", 0xE8B9, U.Cyan, 1, Saver);
        P("spotlight", "Spotlight", 0xE721, U.Gray, 1, Spot, "search index");
        P("wallpaper", "Wallpaper", 0xE771, U.Teal, 1, Wallpaper, "background picture photo");
        P("notifications", "Notifications", 0xEA8F, U.Red, 2, Notif, "alerts banners apps");
        P("sound", "Sound", 0xE767, U.Pink, 2, Sound, "volume output input microphone speaker mute");
        P("focus", "Focus", 0xE708, U.Indigo, 2, FocusPage, "do not disturb");
        P("screentime", "Screen Time", 0xE916, U.Indigo, 2, ScreenTime, "family limits uptime");
        P("lock", "Lock Screen", 0xE72E, U.Dark, 3, LockPage, "password display off sleep");
        P("privacy", "Privacy & Security", 0xE8D7, U.Blue, 3, Privacy, "location camera microphone permissions defender");
        P("touchid", "Touch ID & Password", 0xE928, U.Pink, 3, TouchId, "windows hello fingerprint pin");
        P("users", "Users & Groups", 0xE716, U.Blue, 3, Users, "accounts login");
        P("internet", "Internet Accounts", '@', U.Blue, 4, () => U.Page(U.Hero('@', U.Blue, "Internet Accounts", "Accounts used by mail, calendar and other apps."), U.Group(U.Link("Email & Accounts", "ms-settings:emailandaccounts"), U.Link("Work or School Accounts", "ms-settings:workplace"))), "email mail");
        P("games", "Game Center", 0xE7FC, U.Green, 4, Games, "xbox game mode");
        P("cloud", "iCloud", 0xE753, U.Cyan, 4, () => U.Page(U.Hero(0xE753, U.Cyan, "OneDrive", "On Windows, the cloud for your files and photos is OneDrive."), U.Group(U.Link("OneDrive Folder", Environment.GetEnvironmentVariable("OneDrive") ?? "ms-settings:onedrive"), U.Link("Windows Backup", "ms-settings:backup"))), "onedrive backup");
        P("keyboard", "Keyboard", 0xE765, U.Gray, 5, Keyb, "key repeat input sources dictation language");
        P("mouse", "Mouse", 0xE962, U.Gray, 5, MousePage, "tracking speed click scroll");
        P("trackpad", "Trackpad", 0xEFA5, U.Gray, 5, Trackpad, "touchpad gestures tap natural scrolling");
        P("printers", "Printers & Scanners", 0xE749, U.Gray, 5, Printers, "print");

        P("effects", "Transparency & Effects", 0xE794, U.Blue, 0, Effects, "glass liquid blur springy animation transparency widgets spotlight clear", "appearance");
        P("about", "About", 0xE7F8, U.Gray, 0, About, "chip memory serial name version windows", "general");
        P("update", "Software Update", 0xE895, U.Gray, 0, Update, "windows update", "general");
        P("storage", "Storage", 0xEDA2, U.Gray, 0, Storage, "disk space trash", "general");
        P("airdrop", "AirDrop & Handoff", 0xE93E, U.Blue, 0, AirDrop, "nearby sharing", "general");
        P("loginitems", "Login Items", 0xEA37, U.Gray, 0, Login, "startup apps", "general");
        P("language", "Language & Region", 0xF2B7, U.Blue, 0, Lang, "format currency calendar", "general");
        P("datetime", "Date & Time", 0xEC92, U.Blue, 0, Date, "clock time zone 24 hour", "general");
        P("transfer", "Transfer or Reset", 0xE72C, U.Gray, 0, () => U.Page(U.Group(U.Link("Recovery and Reset", "ms-settings:recovery", 0, 0, "Windows asks again before anything is erased."), U.Link("Windows Backup", "ms-settings:backup"))), "recovery erase", "general");
        P("network.detail", "Details", 0, 0, 0, () => NetDetail(net), "", "network");
        P("wifi.known", "Known Networks", 0, 0, 0, Known, "saved forget", "wifi");
        P("a11y.display", "Display", 0xE7F4, U.Blue, 0, AccDisplay, "transparency motion contrast color filter text size cursor", "accessibility");
        P("a11y.audio", "Audio", 0xE767, U.Blue, 0, () => U.Page(U.Group(U.Toggle("Play stereo audio as mono", Reg.Int(@"HKCU\Software\Microsoft\Multimedia\Audio", "AccessibilityMonoMixState", 0) != 0, v => { Reg.Set(@"HKCU\Software\Microsoft\Multimedia\Audio", "AccessibilityMonoMixState", v ? 1 : 0); }, "Starts with the next sound device change or sign-in."), U.Link("Captions", "ms-settings:easeofaccess-closedcaptioning"))), "mono captions", "accessibility");
        foreach (var c in Caps) { var x = c; P("privacy." + x.Key, x.Name, x.Glyph, x.Color, 0, () => CapPage(x), "permission apps", "privacy"); }
        P("widgets.add", "Add Widget", 0, 0, 0, Widgets.Gallery, "gallery make create", "widgets"); P("widgets.edit", "Widget", 0, 0, 0, Widgets.Editor, "", "widgets");
        P("notif.app", "App", 0, 0, 0, NotifApp, "", "notifications");
        // Pages that only make sense for a chosen item don't belong in the search.
        ById["network.detail"].Title = "Details"; ById["notif.app"].Title = "Notifications";
    }

    // Self-check: every way of changing something, with the value it already has.
    public static void CheckWrites()
    {
        Action<string, Action> t = (n, a) => { try { a(); Console.WriteLine("write ok: " + n); } catch (Exception e) { App.Log(new Exception("write failed: " + n + ": " + e.Message)); } };
        t("trackpad", () => { Win.Touch v; if (Win.GetTouch(out v)) Win.SetTouch(v); }); t("brightness", () => { int b = Power.Read(Power.Bright, Power.OnAc); if (b >= 0) Power.Write(Power.Bright, Power.OnAc, b); });
        t("sleep", () => Power.Write(Power.SleepAfter, false, Power.Read(Power.SleepAfter, false))); t("plan", () => Power.Active = Power.Active); t("volume", () => { double v = Snd.Get(0); if (v >= 0) { Snd.Set(0, v); Snd.Mute(0, Snd.Muted(0)); } });
        t("sound output", () => { var d = Snd.List(0).FirstOrDefault(x => x.Current); if (d != null) Snd.Use(d.Id); }); t("focus", () => Snd.Focus = Snd.Focus); t("key repeat", () => Win.Ok(Win.SystemParametersInfoW(11, Win.Get(10), IntPtr.Zero, 0))); t("mouse speed", () => Win.Ok(Win.SystemParametersInfoW(0x71, 0, (IntPtr)Win.Get(0x70), 0)));
        t("display", () => Scr.Set(Scr.Now, false)); t("printer", () => { var p = new System.Drawing.Printing.PrinterSettings().PrinterName; if (p != "") Win.Ok(Win.SetDefaultPrinterW(p)); }); t("widgets", Widgets.Check); t("dock", () => { DS.Set("selfCheck", 5); if (DS.Get("selfCheck", 0) != 5) throw new Exception("not kept"); using (var k = Registry.CurrentUser.CreateSubKey(@"Software\MacamMac")) k.DeleteValue("selfCheck"); });
    }

    static FrameworkElement ModToggle(string label, string key, bool def = true, string sub = null) { return U.Toggle(label, DS.On(key, def), v => DS.Set(key, v ? 1 : 0), sub); }
    static UIElement Fill(Func<List<UIElement>> now) { return U.Group(now()); }
    // A group filled in when its content has been read.
    static Border Soon<R>(Func<R> read, Func<R, IEnumerable<UIElement>> rows, string empty)
    {
        var b = U.Group(U.Row("Loading…"));
        U.Async(read, r =>
        {
            var l = rows(r).ToList(); if (l.Count == 0) l.Add(U.Row(empty));
            var g = U.Group(l); var c = g.Child; g.Child = null; b.Child = c;
        }, e => { var g = U.Group(U.Row("This couldn't be read", null, e.Message)); var c = g.Child; g.Child = null; b.Child = c; });
        return b;
    }

    public static FrameworkElement Avatar(double size)
    {
        var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\AccountPictures"); BitmapSource pic = null;
        try
        {
            var sid = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value; var f = Reg.Str(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\" + sid, "Image240");
            if (f != "" && File.Exists(f)) pic = Win.Thumb(f, 240);
        }
        catch (Exception e) { App.Log(e); }
        var o = new Ellipse { Width = size, Height = size };
        if (pic != null) { o.Fill = new ImageBrush(pic) { Stretch = Stretch.UniformToFill }; return o; }
        var g = new Grid { Width = size, Height = size }; o.Fill = new LinearGradientBrush(U.C(0xA8ADB8), U.C(0x7C818C), 90); g.Children.Add(o);
        g.Children.Add(new TextBlock { Text = UserName.Substring(0, 1).ToUpper(), Foreground = Brushes.White, FontSize = size * .46, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }); return g;
    }

    static UIElement Account()
    {
        var p = new StackPanel { Margin = new Thickness(0, 18, 0, 18) }; var a = Avatar(76); a.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(a);
        var t = U.T(UserName, 19, true); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 8, 0, 0); p.Children.Add(t);
        return U.Page(U.Group(p), U.Group(U.Link("Personal Information", "ms-settings:yourinfo", 0xE77B, U.Gray), U.Nav("Sign‑In & Security", "touchid", 0xE72E, U.Gray), U.Link("Family", "ms-settings:family-group", 0xE716, U.Blue)), U.Group(U.Nav("iCloud", "cloud", 0xE753, U.Cyan), U.Nav("Internet Accounts", "internet", '@', U.Blue)));
    }

    // ---- Wi-Fi and network -------------------------------------------------
    static DispatcherTimer wifiTick;
    static FrameworkElement RadioRow(RadioKind k, string name, string text, int glyph)
    {
        var sw = U.Switch(false, on => U.Async(() => { RadioSwitch.Set(k, on); return 0; }, r => App.Win.Refresh(), e => { App.Win.Refresh(); App.Win.Tell(name + " couldn't be changed", e.Message); }), false);
        U.Async(() => RadioSwitch.State(k), s => { if (s != null) { sw.IsEnabled = true; sw.IsChecked = s; } });
        return U.Row(name, sw, text, U.Badge(glyph, U.Blue, 36));
    }
    static UIElement Bars(int signal) { var g = signal > 75 ? 0xE701 : signal > 50 ? 0xE874 : signal > 25 ? 0xE873 : 0xE872; return U.Icon(g, 14, "Text"); }
    static UIElement WifiPage()
    {
        var mine = new Border(); var other = new Border(); string seen = null;
        Action read = () => U.Async(Wifi.List, l =>
        {
            var key = string.Join("|", l.Select(n => n.Ssid + n.Connected + n.Signal / 26)); if (key == seen) return; seen = key;
            var on = l.FirstOrDefault(n => n.Connected);
            mine.Child = on == null ? null : U.Group(U.Row(on.Ssid, U.Right(on.Secure ? U.Icon(0xE72E, 12, "Text") : null, Bars(on.Signal), U.Btn("Details…", () => ShowNet("Wi‑Fi"))), "● Connected"));
            var rest = l.Where(n => !n.Connected).ToList();
            other.Child = U.Page(U.Head("Other Networks"), U.Group(rest.Count == 0 ? new UIElement[] { U.Row("Looking for networks…") } : rest.Select(n => (UIElement)U.Click(U.Row(n.Ssid, U.Right(n.Secure ? U.Icon(0xE72E, 12, "Text") : null, Bars(n.Signal)), n.Profile != null ? "Known network" : null), () => Join(n), "Join " + n.Ssid))));
        }, e => { mine.Child = null; other.Child = U.Group(U.Row("No networks to show", null, e.Message)); });
        U.Async(() => { Wifi.Scan(); return 0; }, r => { }, e => { }); read();
        if (wifiTick != null) wifiTick.Stop();
        wifiTick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; wifiTick.Tick += (s, e) => { if (App.Win.Current != "wifi") { wifiTick.Stop(); return; } if (App.Win.WindowState != WindowState.Minimized) read(); }; wifiTick.Start();
        return U.Page(U.Group(RadioRow(RadioKind.WiFi, "Wi‑Fi", "Connect to the internet and other devices on your network.", 0xE701)), mine, other, U.Group(U.Nav("Known Networks", "wifi.known"), U.Link("Advanced…", "ms-settings:network-wifisettings")));
    }
    static void Join(Net n)
    {
        Action<string> go = pw => U.Async(() => { Wifi.Join(n, pw); return 0; }, r => { }, e => App.Win.Tell("“" + n.Ssid + "” couldn't be joined", e.Message));
        if (n.Profile != null || !n.Secure) { go(null); return; }
        var f = new PasswordBox { Template = (ControlTemplate)U.Res["FieldT"], FontSize = 13 }; U.Dyn(f, Control.ForegroundProperty, "Text"); U.Dyn(f, PasswordBox.CaretBrushProperty, "Text"); System.Windows.Automation.AutomationProperties.SetName(f, "Password");
        App.Win.Ask("Enter the password for “" + n.Ssid + "”", "Windows saves it and joins this network by itself next time.", "Join", () => { var pw = f.Password; f.Clear(); if (pw.Length < 8) App.Win.Tell("The password is too short", "Wi‑Fi passwords have at least 8 characters."); else go(pw); }, f);
    }
    static UIElement Known()
    {
        return U.Page(U.Note("Windows joins these networks by itself when they are in reach."), Soon(Wifi.Known, l => l.Select(n => (UIElement)U.Row(n, U.Btn("Forget…", () => App.Win.Ask("Forget “" + n + "”?", "You need its password to join it again.", "Forget", () => U.Try(() => { Wifi.Forget(n); App.Win.Refresh(); }))))), "No known networks"));
    }
    static string net;
    static void ShowNet(string id) { net = id == "Wi‑Fi" ? Nics().Where(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211).Select(n => n.Id).FirstOrDefault() : id; App.Win.Go("network.detail"); }
    static IEnumerable<NetworkInterface> Nics() { return NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel && !n.Description.Contains("Virtual") && !n.Name.Contains("*")).OrderByDescending(n => n.OperationalStatus == OperationalStatus.Up); }
    static UIElement NetPage()
    {
        return U.Page(U.Group(Nics().Select(n => { var up = n.OperationalStatus == OperationalStatus.Up; var wl = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211; return (UIElement)U.Click(U.Row(n.Name, U.Icon(0xE76C, 10), (up ? "● Connected" : "○ Not connected"), U.Badge(wl ? 0xE701 : 0xE839, up ? U.Blue : U.Gray, 26)), () => ShowNet(n.Id), n.Name); })),
            U.Head("Other Services"), U.Group(U.Link("Firewall", "windowsdefender://network", 0xEA18, U.Orange), U.Link("VPN", "ms-settings:network-vpn", 0xE705, U.Gray), U.Link("Proxies", "ms-settings:network-proxy", 0xE12B, U.Gray)));
    }
    static UIElement NetDetail(string id)
    {
        var n = Nics().FirstOrDefault(x => x.Id == id) ?? Nics().FirstOrDefault(); if (n == null) return U.Group(U.Row("No network adapter was found"));
        var ip = n.GetIPProperties(); var v4 = ip.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork); var up = n.OperationalStatus == OperationalStatus.Up;
        return U.Page(U.Group(U.Val(n.Name, up ? "Connected" : "Not connected"), U.Val("Adapter", n.Description), up ? U.Val("Speed", n.Speed / 1000000 + " Mbps") : null), U.Head("TCP/IP"),
            U.Group(U.Val("IP address", v4 == null ? "–" : v4.Address.ToString()), U.Val("Subnet mask", v4 == null ? "–" : v4.IPv4Mask.ToString()), U.Val("Router", string.Join(", ", ip.GatewayAddresses.Select(g => g.Address.ToString()).DefaultIfEmpty("–"))), U.Val("DNS servers", string.Join(", ", ip.DnsAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString()).DefaultIfEmpty("–"))), U.Val("Hardware (MAC) address", string.Join(":", n.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("x2"))))),
            U.Group(U.Link("Change these addresses", n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "ms-settings:network-wifi" : "ms-settings:network-ethernet")));
    }
    static UIElement BtPage()
    {
        return U.Page(U.Group(RadioRow(RadioKind.Bluetooth, "Bluetooth", "Connect to accessories you can use for activities such as streaming music, typing and gaming.", 0xE702)), U.Head("My Devices"),
            Soon(Bt.List, l => l.Select(d => { int m = d.Cls >> 8 & 31; return (UIElement)U.Row(d.Name, U.Btn("Remove…", () => App.Win.Ask("Remove “" + d.Name + "”?", "You need to pair it again to use it.", "Remove", () => U.Async(() => { Bt.Remove(d.Addr); return 0; }, r => App.Win.Refresh(), e => App.Win.Tell("It couldn't be removed", e.Message)))), d.Connected ? "Connected" : "Not connected", U.Badge(m == 4 ? 0xE7F6 : m == 5 ? 0xE962 : m == 2 ? 0xE8EA : 0xE702, U.Gray, 26)); }), "No paired devices"),
            U.Group(U.Link("Pair a new device…", "ms-settings-connectabledevices:devicediscovery"), U.Link("Advanced…", "ms-settings:bluetooth")));
    }

    // ---- Battery -----------------------------------------------------------
    static readonly int[] Mins = { 1, 2, 3, 5, 10, 15, 20, 30, 45, 60, 120, 180, 300, 0 };
    static string MinName(int m) { return m == 0 ? "Never" : m < 60 ? "For " + m + (m == 1 ? " minute" : " minutes") : "For " + m / 60 + (m == 60 ? " hour" : " hours"); }
    static FrameworkElement Timeout(string label, Guid what, bool ac)
    {
        int now = Power.Read(what, ac) / 60; var l = Mins.ToList(); if (!l.Contains(now)) l.Insert(0, now);
        return U.Popup(label, l.Select(MinName), l.IndexOf(now), i => Power.Write(what, ac, l[i] * 60));
    }
    static UIElement Battery()
    {
        var s = System.Windows.Forms.SystemInformation.PowerStatus; var has = s.BatteryChargeStatus != System.Windows.Forms.BatteryChargeStatus.NoSystemBattery; var pct = (int)Math.Round(s.BatteryLifePercent * 100);
        var plans = Power.Plans(); var act = Power.Active;
        return U.Page(has ? U.Group(U.Val("Battery level", pct + "%" + (Power.OnAc ? (pct > 98 ? " – Charged" : " – Power adapter") : "")), U.Later("Battery health", () => { var r = global::Windows.Devices.Power.Battery.AggregateBattery.GetReport(); double f = r.FullChargeCapacityInMilliwattHours ?? 0, d = r.DesignCapacityInMilliwattHours ?? 0; return d <= 0 ? "Unknown" : Math.Round(100 * f / d) + "% of its original capacity"; }),
                s.BatteryLifeRemaining > 0 ? U.Val("Time remaining", s.BatteryLifeRemaining / 3600 + ":" + (s.BatteryLifeRemaining / 60 % 60).ToString("00")) : null) : null,
            U.Head("Energy Mode"), U.Group(U.Popup("Power plan", plans.Select(p => p.Value), plans.FindIndex(p => p.Key == act), i => { Power.Active = plans[i].Key; App.Win.Refresh(); }, "“Performa Maksimal” keeps the processor at full speed.")),
            has ? U.Head("On Battery") : null, has ? U.Group(Timeout("Turn display off when inactive", Power.ScreenOff, false), Timeout("Sleep when inactive", Power.SleepAfter, false)) : null,
            U.Head("On Power Adapter"), U.Group(Timeout("Turn display off when inactive", Power.ScreenOff, true), Timeout("Sleep when inactive", Power.SleepAfter, true)),
            U.Group(U.Link("Battery usage by app", "ms-settings:batterysaver-usagedetails"), U.Link("Options…", "ms-settings:powersleep")));
    }

    // ---- General -----------------------------------------------------------
    static UIElement General()
    {
        return U.Page(U.Hero(0xE713, U.Gray, "General", "Manage your overall setup and preferences, such as software updates, device language, AirDrop, and more."),
            U.Group(U.Nav("About", "about", 0xE7F8, U.Gray), U.Nav("Software Update", "update", 0xE895, U.Gray), U.Nav("Storage", "storage", 0xEDA2, U.Gray)),
            U.Group(U.Nav("AirDrop & Handoff", "airdrop", 0xE93E, U.Blue)),
            U.Group(U.Nav("Date & Time", "datetime", 0xEC92, U.Blue), U.Nav("Language & Region", "language", 0xF2B7, U.Blue), U.Nav("Login Items", "loginitems", 0xEA37, U.Gray), U.Link("Default Apps", "ms-settings:defaultapps", 0xE71D, U.Gray), U.Link("Sharing", "ms-settings:remotedesktop", 0xE72D, U.Gray), U.Link("Time Machine", "ms-settings:backup", 0xE81C, U.Gray), U.Nav("Transfer or Reset", "transfer", 0xE72C, U.Gray)));
    }
    static string WinName { get { int b = Reg.Int(NT, "CurrentBuildNumber", 0); return Reg.Str(NT, "ProductName").Replace("Windows 10", b >= 22000 ? "Windows 11" : "Windows 10"); } }
    // A laptop with a wallpaper on its screen, as the reference shows the computer itself.
    static UIElement Laptop()
    {
        var c = new Canvas { Width = 150, Height = 88, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) }; Action<UIElement, double, double> at = (e, x, y) => { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); };
        at(new Border { Width = 118, Height = 78, CornerRadius = new CornerRadius(6, 6, 2, 2), Background = U.B(0x1C1C1E) }, 16, 0); at(new Border { Width = 110, Height = 69, CornerRadius = new CornerRadius(3, 3, 0, 0), Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(U.C(0x6FC3F7), 0), new GradientStop(U.C(0x2F6FE4), .55), new GradientStop(U.C(0x16307F), 1) }, 60) }, 20, 4);
        at(new System.Windows.Shapes.Path { Data = Geometry.Parse("M20,58C48,30,74,64,130,24V73H20Z"), Fill = U.B(0xFFFFFF, 60) }, 0, 0); at(new Border { Width = 150, Height = 7, CornerRadius = new CornerRadius(1, 1, 5, 5), Background = new LinearGradientBrush(U.C(0xD9DADE), U.C(0x9A9BA1), 90) }, 0, 78); at(new Border { Width = 24, Height = 3, CornerRadius = new CornerRadius(0, 0, 3, 3), Background = U.B(0x8A8B91) }, 63, 78); return c;
    }
    static UIElement About()
    {
        var m = Scr.Now; var c = new DriveInfo("C");
        var p = new StackPanel { Margin = new Thickness(0, 20, 0, 18) }; p.Children.Add(Laptop());
        var t = U.T("", 19, true); t.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(t); U.Async(() => Win.Wmi("select Manufacturer from Win32_ComputerSystem", "Manufacturer") + " " + Win.Wmi("select Model from Win32_ComputerSystem", "Model"), s => t.Text = s);
        return U.Page(U.Group(p), U.Group(U.Val("Name", Environment.MachineName), U.Val("Chip", Reg.Str(@"HKLM\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString").Trim()), U.Later("Graphics", () => Win.Wmi("select Name from Win32_VideoController", "Name")), U.Later("Memory", () => Math.Round(double.Parse(Win.Wmi("select Capacity from Win32_PhysicalMemory", "Capacity")) * CountSticks() / 1073741824) + " GB"), U.Later("Serial number", () => Win.Wmi("select SerialNumber from Win32_BIOS", "SerialNumber"))),
            U.Head("Windows"), U.Group(U.Row(WinName, U.T("Version " + Reg.Str(NT, "DisplayVersion"), 13, false, "Text2"), "Build " + Reg.Str(NT, "CurrentBuildNumber") + "." + Reg.Int(NT, "UBR", 0))),
            U.Head("Displays"), U.Group(U.Row("Built‑in Display", U.Btn("Display Settings…", () => App.Win.Go("displays")), m.w + " × " + m.ht + ", " + m.hz + " Hz")),
            U.Head("Storage"), U.Group(U.Row(c.VolumeLabel == "" ? "Windows (C:)" : c.VolumeLabel, U.Btn("Storage Settings…", () => App.Win.Go("storage")), Win.Size(c.AvailableFreeSpace) + " available of " + Win.Size(c.TotalSize))),
            U.Buttons(U.Btn("Change Name…", () => U.Open("ms-settings:about")), U.Btn("System Report…", () => U.Open("msinfo32.exe"))));
    }
    static int CountSticks() { using (var s = new System.Management.ManagementObjectSearcher("select Capacity from Win32_PhysicalMemory")) return s.Get().Count; }
    static UIElement Update()
    {
        return U.Page(U.Hero(0xE895, U.Gray, WinName, "Version " + Reg.Str(NT, "DisplayVersion") + " (" + Reg.Str(NT, "CurrentBuildNumber") + "." + Reg.Int(NT, "UBR", 0) + ")"),
            U.Group(U.Row("Updates come from Windows Update", U.Btn("Check Now", () => U.Open("ms-settings:windowsupdate-action"), true), "The download runs in Windows' own window.")), U.Head("Recent Updates"),
            Soon(() =>
            {
                dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session")); dynamic q = s.CreateUpdateSearcher(); int n = q.GetTotalHistoryCount(); var r = new List<string[]>(); if (n == 0) return r;
                foreach (dynamic h in q.QueryHistory(0, Math.Min(12, n))) r.Add(new[] { (string)h.Title, ((DateTime)h.Date).ToLocalTime().ToString("d MMM yyyy"), (int)h.ResultCode == 2 ? "Installed" : (int)h.ResultCode == 1 ? "In progress" : "Failed" }); return r;
            }, l => l.Take(8).Select(h => (UIElement)U.Row(h[0], U.T(h[2], 12, false, "Text2"), h[1])), "No updates yet"),
            U.Group(U.Link("Pause and advanced options", "ms-settings:windowsupdate-options"), U.Link("Remove an update", "ms-settings:windowsupdate-history")));
    }

    static List<KeyValuePair<string, long>> used;
    static UIElement Storage()
    {
        var c = new DriveInfo("C"); double total = c.TotalSize, free = c.AvailableFreeSpace; var bar = new Grid { Height = 22, Margin = new Thickness(12, 4, 12, 8) }; var clip = new Border { CornerRadius = new CornerRadius(6), Child = bar }; var names = new WrapPanel { Margin = new Thickness(12, 0, 12, 10) }; var list = new StackPanel();
        uint[] col = { 0xFF3B30, 0xFF9500, 0xFFCC00, 0x34C759, 0x0A84FF, 0xBF5AF2, 0x8E8E93 };
        Action<List<KeyValuePair<string, long>>> draw = l =>
        {
            bar.Children.Clear(); bar.ColumnDefinitions.Clear(); names.Children.Clear(); var all = l.ToList(); double rest = total - free - l.Sum(x => (double)x.Value); all.Add(new KeyValuePair<string, long>("Windows and Other", (long)Math.Max(0, rest))); var rows = new List<UIElement>();
            for (int i = 0; i <= all.Count; i++)
            {
                double v = i < all.Count ? all[i].Value : free; bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(v, 1), GridUnitType.Star) });
                var b = new Border { Margin = new Thickness(0, 0, 1.5, 0) }; if (i < all.Count) b.Background = U.B(col[Math.Min(i, 6)]); else U.Dyn(b, Border.BackgroundProperty, "Track"); Grid.SetColumn(b, i); bar.Children.Add(b); if (i == all.Count) break;
                var n = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 4) }; n.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = U.B(col[Math.Min(i, 6)]), Margin = new Thickness(0, 0, 5, 0) }); n.Children.Add(U.T(all[i].Key, 11, false, "Text2")); names.Children.Add(n); rows.Add(U.Val(all[i].Key, Win.Size(v)));
            }
            list.Children.Clear(); list.Children.Add(U.Group(rows));
        };
        draw(used ?? new List<KeyValuePair<string, long>>());
        if (used == null)
        {
            Func<Environment.SpecialFolder, string> f = Environment.GetFolderPath; var h = f(Environment.SpecialFolder.UserProfile); var note = U.T("Measuring…", 11, false, "Text2"); names.Children.Add(note);
            U.Async(() => new[] { new[] { "Applications", f(Environment.SpecialFolder.ProgramFiles), f(Environment.SpecialFolder.ProgramFilesX86), System.IO.Path.Combine(f(Environment.SpecialFolder.LocalApplicationData), "Programs") }, new[] { "Documents", f(Environment.SpecialFolder.MyDocuments), f(Environment.SpecialFolder.DesktopDirectory) }, new[] { "Photos", f(Environment.SpecialFolder.MyPictures) }, new[] { "Movies", f(Environment.SpecialFolder.MyVideos) }, new[] { "Music", f(Environment.SpecialFolder.MyMusic) }, new[] { "Downloads", System.IO.Path.Combine(h, "Downloads") } }
                .Select(x => new KeyValuePair<string, long>(x[0], x.Skip(1).Where(Directory.Exists).Sum(d => Win.FolderSize(d)))).ToList(), l => { used = l; draw(l); });
        }
        var top = new StackPanel(); top.Children.Add(U.Row("C:", U.T(Win.Size(free) + " available of " + Win.Size(total), 12, false, "Text2"))); top.Children.Add(clip); top.Children.Add(names);
        return U.Page(U.Group(top), U.Head("Recommendations"), U.Group(U.Row("Empty Trash", U.Btn("Empty…", () => App.Win.Ask("Are you sure you want to permanently erase the items in the Trash?", "You can't undo this action.", "Empty Trash", () => U.Try(() => { int e = Win.SHEmptyRecycleBinW(IntPtr.Zero, null, 7); if (e != 0 && e != -2147418113) System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(e); }))), "Erase items you've moved to the Trash."), U.Link("Remove large or temporary files", "ms-settings:storagesense"), U.Link("Uninstall apps", "ms-settings:appsfeatures")), list,
            U.Group(DriveInfo.GetDrives().Where(d => d.IsReady && d.Name != "C:\\").Select(d => (UIElement)U.Val((d.VolumeLabel == "" ? "Drive" : d.VolumeLabel) + " (" + d.Name.TrimEnd('\\') + ")", Win.Size(d.AvailableFreeSpace) + " available of " + Win.Size(d.TotalSize))).DefaultIfEmpty(U.Row("No other drives"))));
    }
    static UIElement AirDrop()
    {
        const string k = Cur + @"\CDP"; int m = Reg.Int(k, "NearShareChannelUserAuthzPolicy", 0);
        return U.Page(U.Group(U.Popup("AirDrop", new[] { "No One", "My Devices Only", "Everyone Nearby" }, Math.Max(0, Math.Min(2, m)), i => { Reg.Set(k, "NearShareChannelUserAuthzPolicy", i); if (i > 0) Reg.Set(k, "CdpSessionUserAuthzPolicy", i); }, "Uses Windows' Nearby Sharing: it works with other Windows PCs, not with iPhone or Mac.")),
            U.Group(U.Link("Received files folder", "ms-settings:crossdevice"), U.Link("Phone Link", "ms-settings:mobile-devices")));
    }
    static UIElement Login()
    {
        const string run = @"\Run", ok = Cur + @"\Explorer\StartupApproved\Run"; var rows = new List<UIElement>();
        foreach (var n in Reg.Names(Cur + run).Where(x => x != ""))
        {
            var name = n; var v = Reg.Get(ok, name) as byte[];
            rows.Add(U.Toggle(System.Text.RegularExpressions.Regex.Replace(name, "_[0-9A-F]{16,}$", ""), v == null || v.Length == 0 || (v[0] & 1) == 0, on => { var b = new byte[12]; b[0] = (byte)(on ? 2 : 3); if (!on) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(b, 4); Reg.Set(ok, name, b); }));
        }
        if (rows.Count == 0) rows.Add(U.Row("No items"));
        return U.Page(U.Head("Open at Login"), U.Group(rows), U.Note("These items open automatically when you log in. Switching one off doesn't remove the app."), U.Head("For All Users"),
            U.Group(Reg.Names(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run").Where(x => x != "").Select(x => (UIElement)U.Row(x)).DefaultIfEmpty(U.Row("No items"))), U.Group(U.Link("Manage all login items", "ms-settings:startupapps")));
    }
    static UIElement Lang()
    {
        var c = System.Globalization.CultureInfo.CurrentCulture; var l = (Reg.Get(@"HKCU\Control Panel\International\User Profile", "Languages") as string[]) ?? new string[0];
        return U.Page(U.Head("Preferred Languages"), U.Group(l.Select((x, i) => (UIElement)U.Row(new System.Globalization.CultureInfo(x).NativeName, i == 0 ? U.T("Primary", 12, false, "Text2") : null)).DefaultIfEmpty(U.Row(System.Globalization.CultureInfo.InstalledUICulture.NativeName))), U.Group(U.Link("Add or reorder languages…", "ms-settings:regionlanguage")),
            U.Group(U.Val("Region", new System.Globalization.RegionInfo(c.Name).NativeName), U.Val("First day of week", c.DateTimeFormat.GetDayName(c.DateTimeFormat.FirstDayOfWeek)), U.Val("Date format", DateTime.Now.ToString("d", c)), U.Val("Number format", 1234567.89.ToString("N2", c)), U.Val("Currency", 1234.5.ToString("C", c)), U.Link("Change formats", "ms-settings:regionformatting")));
    }
    static UIElement Date()
    {
        var now = U.T(DateTime.Now.ToString("d MMMM yyyy, HH:mm:ss"), 13, false, "Text2"); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; t.Tick += (s, e) => { if (App.Win.Current != "datetime") t.Stop(); now.Text = DateTime.Now.ToString("d MMMM yyyy, HH:mm:ss"); }; t.Start();
        const string k = @"HKCU\Control Panel\International"; var h24 = Reg.Str(k, "sShortTime", "HH:mm").Contains("H"); TimeZoneInfo.ClearCachedData();
        return U.Page(U.Group(U.Row("Date and time", now), U.Toggle("24‑hour time", h24, v => { Reg.Set(k, "sShortTime", v ? "HH:mm" : "h:mm tt"); Reg.Set(k, "sTimeFormat", v ? "HH:mm:ss" : "h:mm:ss tt"); Reg.Set(k, "iTime", v ? "1" : "0"); Win.Changed("intl"); })),
            U.Group(U.Val("Time zone", TimeZoneInfo.Local.DisplayName), U.Val("Set time and date automatically", Reg.Str(@"HKLM\SYSTEM\CurrentControlSet\Services\W32Time\Parameters", "Type") == "NoSync" ? "Off" : "On"), U.Link("Change time zone or set the time", "ms-settings:dateandtime")));
    }

    // ---- Look --------------------------------------------------------------
    static UIElement Access()
    {
        return U.Page(U.Hero(0xE776, U.Blue, "Accessibility", "Personalize this computer in ways that work best for you with accessibility features for vision, hearing, motor and speech."),
            U.Head("Vision"), U.Group(U.Link("VoiceOver", "ms-settings:easeofaccess-narrator", 0xE8D4, U.Dark, "Narrator"), U.Link("Zoom", "ms-settings:easeofaccess-magnifier", 0xE8A3, U.Dark, "Magnifier"), U.Nav("Display", "a11y.display", 0xE7F4, U.Blue)),
            U.Head("Hearing"), U.Group(U.Nav("Audio", "a11y.audio", 0xE767, U.Blue), U.Link("Captions", "ms-settings:easeofaccess-closedcaptioning", 0xE7F0, U.Dark)),
            U.Head("Motor"), U.Group(U.Link("Voice Control", "ms-settings:easeofaccess-speechrecognition", 0xE720, U.Blue), U.Link("Keyboard", "ms-settings:easeofaccess-keyboard", 0xE765, U.Gray), U.Link("Pointer Control", "ms-settings:easeofaccess-mouse", 0xE962, U.Gray)));
    }
    static UIElement AccDisplay()
    {
        const string cf = @"HKCU\Software\Microsoft\ColorFiltering"; int anim = Win.Get(0x1042);
        return U.Page(U.Group(U.Toggle("Reduce motion", anim == 0, v => Win.Ok(Win.SystemParametersInfoW(0x1043, 0, (IntPtr)(v ? 0 : 1), 3)), "Fewer animations in windows and menus."), U.Toggle("Reduce transparency", Reg.Int(Pers, "EnableTransparency", 1) == 0, v => { Reg.Set(Pers, "EnableTransparency", v ? 0 : 1); Win.Changed("ImmersiveColorSet"); }), U.Link("Increase contrast", "ms-settings:easeofaccess-highcontrast")),
            U.Head("Text"), U.Group(U.Link("Text size", "ms-settings:easeofaccess-display")), U.Head("Pointer"), U.Group(U.Link("Pointer size and color", "ms-settings:easeofaccess-mousepointer")),
            U.Head("Color Filters"), U.Group(U.Val("Color filters", Reg.Int(cf, "Active", 0) != 0 ? "On" : "Off"), U.Link("Choose a filter", "ms-settings:easeofaccess-colorfilter")));
    }
    static readonly KeyValuePair<string, uint>[] Accents = { K("Blue", 0x007AFF), K("Purple", 0x953D96), K("Pink", 0xF74F9E), K("Red", 0xE0383E), K("Orange", 0xF7821B), K("Yellow", 0xE3AE00), K("Green", 0x62BA46), K("Graphite", 0x8C8C8C), K("Lavender", 0x8F9BD8) };
    [System.Runtime.InteropServices.DllImport("user32")] static extern bool SetSysColors(int n, int[] what, int[] color);
    // The color behind selected text in classic windows.
    static void Highlight(int i)
    {
        var c = U.C(i == 0 ? 0x0078D7 : Accents[i - 1].Value); Reg.Set(@"HKCU\Control Panel\Colors", "Hilight", c.R + " " + c.G + " " + c.B); Reg.Set(@"HKCU\Software\MacamMac", "highlightColor", i); SetSysColors(1, new[] { 13 }, new[] { c.R | c.G << 8 | c.B << 16 });
    }
    static FrameworkElement ColorPop(string label, int sel, uint auto, Action<int> set, string sub = null) { return U.Row(label, U.Right(new Ellipse { Width = 14, Height = 14, Fill = U.B(sel == 0 ? auto : Accents[sel - 1].Value) }, U.Pop(new[] { "Automatic" }.Concat(Accents.Select(a => a.Key)), sel, i => { set(i); App.Win.Refresh(); })), sub); }
    static KeyValuePair<string, uint> K(string n, uint c) { return new KeyValuePair<string, uint>(n, c); }
    static uint Bgr(uint c) { return 0xFF000000 | (c & 255) << 16 | c & 0xFF00 | c >> 16 & 255; }
    static void SetAccent(uint c)
    {
        Reg.Set(@"HKCU\Software\MacamMac", "accentColor", (int)c); var pal = new byte[32]; double[] f = { .75, .5, .25, 0, -.2, -.4, -.6, 0 };
        for (int i = 0; i < 8; i++) for (int j = 0; j < 4; j++) { double v = j == 3 ? 255 : (byte)(c >> (16 - 8 * j)); pal[i * 4 + j] = (byte)(j == 3 ? 255 : f[i] >= 0 ? v + (255 - v) * f[i] : v * (1 + f[i])); }
        const string a = Cur + @"\Explorer\Accent", d = @"HKCU\Software\Microsoft\Windows\DWM"; Reg.Set(a, "AccentPalette", pal); Reg.Set(a, "AccentColorMenu", unchecked((int)Bgr(c))); Reg.Set(a, "StartColorMenu", unchecked((int)Bgr(c)));
        Reg.Set(d, "AccentColor", unchecked((int)Bgr(c))); Reg.Set(d, "ColorizationColor", unchecked((int)(0xC4000000 | c))); Win.Changed("ImmersiveColorSet"); App.Win.Theme(App.Win.IsLight); App.Win.Refresh();
    }
    static FrameworkElement Pick(FrameworkElement pic, string name, bool on, Action a, double radius)
    {
        var p = new StackPanel(); var b = new Border { Padding = new Thickness(2), CornerRadius = new CornerRadius(radius), BorderThickness = new Thickness(3), Child = pic, HorizontalAlignment = HorizontalAlignment.Center, BorderBrush = Brushes.Transparent }; if (on) U.Dyn(b, Border.BorderBrushProperty, "Accent"); p.Children.Add(b);
        var t = U.T(name, 11, on); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 2, 0, 2); p.Children.Add(t); return U.Click(p, () => U.Try(a), name);
    }
    static FrameworkElement Mini(int kind)
    {
        if (kind == 2) { var a = Mini(1); var b = Mini(0); b.Clip = new RectangleGeometry(new Rect(34, 0, 34, 46), 0, 0); var both = new Grid(); both.Children.Add(a); both.Children.Add(b); both.Clip = new RectangleGeometry(new Rect(0, 0, 68, 46), 7, 7); return both; }
        bool lite = kind == 1; var g = new Canvas { Width = 68, Height = 46, ClipToBounds = true }; g.Background = new LinearGradientBrush(U.C(lite ? 0xA9CDF6u : 0x2B2E78u), U.C(lite ? 0x3F82DEu : 0x4B3FC0u), 45); Action<double, double, double, double, Brush, double> r = (x, y, w, h, b, k) => { var e = new Rectangle { Width = w, Height = h, Fill = b, RadiusX = k, RadiusY = k }; Canvas.SetLeft(e, x); Canvas.SetTop(e, y); g.Children.Add(e); };
        r(5, 5, 34, 17, U.B(lite ? 0xFFFFFFu : 0x15164Au), 4); r(9, 10, 22, 6, U.B(U.Blue), 3); r(17, 25, 60, 30, U.B(lite ? 0xFFFFFFu : 0x141416u), 5); r(22, 31, 4, 4, U.B(0xFF5F57), 2); r(28, 31, 4, 4, U.B(0xFEBC2E), 2); r(34, 31, 4, 4, U.B(0x28C840), 2);
        g.Clip = new RectangleGeometry(new Rect(0, 0, 68, 46), 7, 7); return g;
    }
    // The rainbow circle: any color.
    static FrameworkElement Wheel(bool on, uint now)
    {
        var g = new Canvas { Width = 18, Height = 18, Clip = new EllipseGeometry(new Point(9, 9), 9, 9) }; uint[] c = { 0xFF3B30, 0xFF9500, 0xFFCC00, 0x34C759, 0x00C7BE, 0x007AFF, 0x5856D6, 0xFF2D92 };
        for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4, b = a + Math.PI / 4; g.Children.Add(new Polygon { Fill = U.B(c[i]), Points = new PointCollection { new Point(9, 9), new Point(9 + 14 * Math.Cos(a), 9 + 14 * Math.Sin(a)), new Point(9 + 14 * Math.Cos(b), 9 + 14 * Math.Sin(b)) } }); }
        var p = Pick(g, on ? "Custom" : " ", on, () => { using (var d = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb((int)(now >> 16 & 255), (int)(now >> 8 & 255), (int)(now & 255)) }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) SetAccent((uint)d.Color.ToArgb() & 0xFFFFFF); }, 14); System.Windows.Automation.AutomationProperties.SetName(p, "Custom color"); return p;
    }
    static UIElement Appearance()
    {
        var lite = Reg.Int(Pers, "AppsUseLightTheme", 0) != 0; var acc = (uint)Reg.Int(@"HKCU\Software\MacamMac", "accentColor", 0x007AFF); int st = DS.Get("iconStyle", 0);
        bool auto = DS.On("autoTheme", false); Action<int> mode = v => { Reg.Set(@"HKCU\Software\MacamMac", "refLook", 0); DS.Set("autoTheme", v == 2 ? 1 : 0); if (v == 2) v = DateTime.Now.Hour >= 6 && DateTime.Now.Hour < 18 ? 1 : 0; Reg.Set(Pers, "AppsUseLightTheme", v); Reg.Set(Pers, "SystemUsesLightTheme", v); App.Win.Theme(v != 0); App.Win.Refresh(); U.Async(() => { Win.Changed("ImmersiveColorSet"); return 0; }, r => { }); };
        var cols = new StackPanel { Orientation = Orientation.Horizontal }; cols.Children.Add(Wheel(!Accents.Any(x => x.Value == acc), acc));
        foreach (var a in Accents) { var x = a; var b = Pick(new Ellipse { Width = 18, Height = 18, Fill = U.B(x.Value) }, x.Value == acc ? x.Key : " ", x.Value == acc, () => SetAccent(x.Value), 14); System.Windows.Automation.AutomationProperties.SetName(b, x.Key); cols.Children.Add(b); }
        string[] sn = { "Default", "Dark", "Clear", "Tinted" }, sd = { "", "dark", "clear", "tinted" }; var icons = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < 4; i++) { int j = i; var f = System.IO.Path.Combine(App.Dir, "icons", sd[i], "weather.png"); var pic = U.Pic(File.Exists(f) ? Win.Thumb(f, 96) : null, 38); icons.Children.Add(Pick(i == 2 && App.Win.IsLight ? new Border { Background = U.B(0x8E8E9A), CornerRadius = new CornerRadius(9), Child = pic } : (FrameworkElement)pic, sn[i], st == i, () => { DS.Set("iconStyle", j); App.Win.Refresh(); }, 12)); }
        return U.Page(U.Group(U.Row("Appearance", U.Right(Pick(Mini(1), "Light", !auto && lite, () => mode(1), 11), Pick(Mini(0), "Dark", !auto && !lite, () => mode(0), 11), Pick(Mini(2), "Auto", auto, () => mode(2), 11)))), U.Head("Theme"),
            U.Group(U.Row("Color", cols), ColorPop("Text highlight color", Reg.Int(@"HKCU\Software\MacamMac", "highlightColor", 0), 0xD08CC0, Highlight)), U.Group(U.Row("Icon & widget style", icons, "For the Mac apps, the widgets and panels, and the pop-ups of Windows. Other apps keep their own icon."), ColorPop("Folder color", DS.Get("folderColor", 0), 0x0A84FF, i => DS.Set("folderColor", i), "Folders in Finder.")),
            U.Head("Windows"), U.Group(U.Toggle("Colors of the reference pictures", Reg.Int(@"HKCU\Software\MacamMac", "refLook", 0) != 0, v => { Reg.Set(@"HKCU\Software\MacamMac", "refLook", v ? 1 : 0); App.Win.Theme(MacWin.Want()); }, "The apps look like Apple's own pictures, whether Windows is light or dark."), U.Popup("Show scroll bars", new[] { "When scrolling", "Always" }, Reg.Int(@"HKCU\Software\MacamMac", "scrollBars", 0), i => { Reg.Set(@"HKCU\Software\MacamMac", "scrollBars", i); Reg.Set(@"HKCU\Control Panel\Accessibility", "DynamicScrollbars", 1 - i); App.Win.Refresh(); }), ModToggle("Mac buttons on every window", "trafficLights")), U.Group(U.Nav("Transparency & Effects", "effects", 0xE794, U.Blue)), U.Group(U.Popup("macOS style", new[] { "macOS Golden Gate", "macOS Tahoe", "macOS Sequoia", "Mac OS X Leopard" }, Reg.Int(@"HKCU\Software\MacamMac", "macStyle", 1), i => { Reg.Set(@"HKCU\Software\MacamMac", "macStyle", i); App.Win.Theme(Reg.Int(Pers, "AppsUseLightTheme", 0) != 0); App.Win.Refresh(); })));
    }
    static UIElement Effects()
    {
        return U.Page(U.Group(U.SliderRow("Liquid Glass", 0, 100, DS.Get("glassTint", 20), v => DS.Set("glassTint", (int)v), false, "Clear", "Tinted"), Widgets.Films()[0], Widgets.Films()[1], U.Toggle("Transparency", Reg.Int(Pers, "EnableTransparency", 1) != 0, v => { Reg.Set(Pers, "EnableTransparency", v ? 1 : 0); App.Win.Theme(App.Win.IsLight); U.Async(() => { Win.Changed("ImmersiveColorSet"); return 0; }, r => { }); }, "The wallpaper shines through the left side of windows."), ModToggle("Glass in File Explorer", "explorerGlass"), ModToggle("Springy movement", "jellyEffect"), U.SliderRow("Animation speed", 25, 200, DS.Get("animationSpeed", 100), v => DS.Set("animationSpeed", (int)v), false, "Slow", "Fast", 0, 0, 100)));
    }
    static UIElement Siri()
    {
        return U.Page(U.Hero(0xE720, U.Purple, "Siri", "Open Spotlight and press the microphone to ask. It opens apps, changes the volume or brightness and searches the web."), U.Group(ModToggle("Spotlight", "spotlight", true, "The search field on the desktop. The magnifier in the menu bar always opens Spotlight."), ModToggle("Siri", "siri", true, "The microphone in Spotlight: speak to open apps, change the volume or brightness and search the web.")),
            U.Group(U.Link("Copilot", "ms-settings:privacy-copilot", 0xE99A, U.Purple), U.Link("Speech", "ms-settings:speech", 0xE720, U.Gray), U.Link("Voice activation", "ms-settings:privacy-voiceactivation", 0xE767, U.Gray)));
    }
    static UIElement MenuBar()
    {
        return U.Page(U.Head("Menu Bar"), U.Group(ModToggle("Show File, Edit, View and other menus", "menuBarMenus"), ModToggle("Keep the menu bar above windows", "menuBarOnTop", false, "Windows start below it, as on a Mac."), U.Popup("Menu bar logo", new[] { "Apple", "Windows" }, DS.Get("menuBarWindowsLogo", 0), i => DS.Set("menuBarWindowsLogo", i))),
            U.Head("Desktop"), U.Group(U.Toggle("Show widgets on the desktop", DS.Get("hideDesktopWidgets", 0) == 0, v => DS.Set("hideDesktopWidgets", v ? 0 : 1)), U.Nav("Widgets", "widgets", 0xF246, U.Teal, null, "Add your own and change each one"), ModToggle("Clock on the desktop", "desktopClock"), U.SliderRow("Clock size", 40, 250, DS.Get("clockSize", 100), v => DS.Set("clockSize", (int)v), false, "Small", "Large")),
            U.Head("Control Center Modules"), U.Group(U.Nav("Wi‑Fi", "wifi", 0xE701, U.Blue), U.Nav("Bluetooth", "bluetooth", 0xE702, U.Blue), U.Nav("Focus", "focus", 0xE708, U.Indigo), U.Nav("Display", "displays", 0xE706, U.Blue), U.Nav("Sound", "sound", 0xE767, U.Pink), U.Nav("Battery", "battery", 0xE83F, U.Green)));
    }
    static UIElement Island()
    {
        return U.Page(U.Head("Dynamic Island"), U.Group(ModToggle("Dynamic Island", "notch", true, "Shows music, files being dragged and the volume at the top of the screen."), ModToggle("Show notifications in it", "notchNotifications", true, "App notifications drop out of the notch.")));
    }
    static UIElement DockPage()
    {
        bool big = DS.Get("magnification", 170) > 100;
        return U.Page(U.Head("Dock"), U.Group(U.SliderRow("Size", 18, 32, DS.Get("iconSize", 26), v => DS.Set("iconSize", (int)v), false, "Small", "Large", 0, 0, 26), U.Toggle("Magnification", big, v => { if (!v) Reg.Set(@"HKCU\Software\MacamMac", "lastMagnification", DS.Get("magnification", 170)); DS.Set("magnification", v ? Reg.Int(@"HKCU\Software\MacamMac", "lastMagnification", 170) : 100); App.Win.Refresh(); }), big ? U.SliderRow("Magnification size", 110, 200, DS.Get("magnification", 170), v => DS.Set("magnification", (int)v), false, "Small", "Large", 0, 0, 170) : null, U.Val("Position on screen", "Bottom"),
            U.Popup("Hide the Dock", new[] { "Never", "While an app is in use", "Automatically" }, !DS.On("keepDockVisible") ? 2 : DS.On("dockHideWithApps") ? 1 : 0, i => { DS.Set("keepDockVisible", i < 2 ? 1 : 0); DS.Set("dockHideWithApps", i == 1 ? 1 : 0); }), ModToggle("Minimize a window by clicking its icon", "clickMinimizes", false), ModToggle("Animate opening applications", "bounceOnLaunch"), U.Popup("Show indicators for open applications", new[] { "Dot", "Windows line" }, DS.Get("nativeIndicator", 0), i => DS.Set("nativeIndicator", i)), ModToggle("Show app names when hovering", "labels"), ModToggle("Show the Trash in the Dock", "dockTrash")),
            U.Head("Desktop"), U.Group(U.Popup("Show items on the desktop", new[] { "On", "Off" }, Reg.Int(Cur + @"\Explorer\Advanced", "HideIcons", 0), i => { Reg.Set(Cur + @"\Explorer\Advanced", "HideIcons", i); Win.DesktopIcons(i == 0); }), ModToggle("Hot Corners", "hotCorners", true, "Bottom left: Launchpad. Bottom right: Mission Control.")), U.Head("Windows"), U.Group(U.Toggle("Drag windows to screen edges to tile", Reg.Str(Desk, "WindowArrangementActive", "1") != "0", v => Win.Ok(Win.SystemParametersInfoW(0x83, v ? 1 : 0, IntPtr.Zero, 3))), ModToggle("Mac app switcher on Alt+Tab", "altTab"), ModToggle("Quick Look with the space bar", "quickLook", true, "Previews the selected file.")),
            U.Group(U.Link("Default web browser", "ms-settings:defaultapps"), U.Link("Multitasking", "ms-settings:multitasking")));
    }
    static UIElement Displays()
    {
        var m = Scr.Now; var ac = Power.OnAc; int br = Power.Read(Power.Bright, ac); var all = Scr.All();
        var sizes = all.Where(x => x.w >= 1024).GroupBy(x => x.w * 100000L + x.ht).OrderByDescending(g => g.Key).Select(g => g.OrderByDescending(x => x.hz == m.hz).ThenByDescending(x => x.hz).First()).ToList(); var hz = all.Where(x => x.w == m.w && x.ht == m.ht).GroupBy(x => x.hz).Select(g => g.First()).OrderByDescending(x => x.hz).ToList();
        Action<Scr.Mode> use = n =>
        {
            Scr.Set(n, false); int left = 15; bool done = false; var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; Action undo = () => { if (done) return; done = true; t.Stop(); Scr.Set(m, false); App.Win.Dismiss(); App.Win.Refresh(); };
            var c = U.T("Going back in 15 seconds", 12, false, "Text2"); c.HorizontalAlignment = HorizontalAlignment.Center; t.Tick += (s, e) => { c.Text = "Going back in " + --left + " seconds"; if (left <= 0) undo(); }; t.Start();
            App.Win.Ask("Keep this display setting?", "The display goes back by itself if you don't answer.", "Keep", () => { if (done) return; done = true; t.Stop(); Scr.Set(n, true); App.Win.Refresh(); }, c, "Go Back", undo);
        };
        return U.Page(U.Hero(0xE7F4, U.Blue, "Built‑in Display", m.w + " × " + m.ht), U.Group(br >= 0 ? U.SliderRow("Brightness", 0, 100, br, v => Power.Write(Power.Bright, ac, (int)v), true, null, null, 0xE706, 0xE706) : null, U.Popup("Resolution", sizes.Select(x => x.w + " × " + x.ht), sizes.FindIndex(x => x.w == m.w && x.ht == m.ht), i => use(sizes[i])), U.Popup("Refresh rate", hz.Select(x => x.hz + " Hertz"), hz.FindIndex(x => x.hz == m.hz), i => use(hz[i]))),
            U.Group(U.Link("Night Shift", "ms-settings:nightlight", 0, 0, "Warmer colors in the evening."), U.Link("Text and app size", "ms-settings:display"), U.Link("Arrange or connect displays", "ms-settings:display")));
    }
    static UIElement Saver()
    {
        var sys = Environment.GetFolderPath(Environment.SpecialFolder.System); string[] f = { "", "scrnsave.scr", "Bubbles.scr", "Ribbons.scr", "Mystify.scr", "PhotoScreensaver.scr" }, n = { "None", "Blank", "Bubbles", "Ribbons", "Mystify", "Photos" }; var cur = Reg.Str(Desk, "SCRNSAVE.EXE"); int sel = cur == "" ? 0 : Math.Max(0, Array.FindIndex(f, x => x != "" && cur.EndsWith(x, StringComparison.OrdinalIgnoreCase))); int tm = 0; Win.SystemParametersInfoW(14, 0, ref tm, 0); int[] mins = { 1, 2, 3, 5, 10, 15, 20, 30, 60 }; int now = Math.Max(1, tm / 60); var l = mins.Contains(now) ? mins : mins.Concat(new[] { now }).ToArray();
        return U.Page(U.Hero(0xE8B9, U.Cyan, "Screen Saver", "Shown when the computer isn't used for a while."), U.Group(U.Popup("Screen saver", n, sel, i => { using (var k = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop")) if (i == 0) k.DeleteValue("SCRNSAVE.EXE", false); else k.SetValue("SCRNSAVE.EXE", System.IO.Path.Combine(sys, f[i])); Win.Ok(Win.SystemParametersInfoW(17, i == 0 ? 0 : 1, IntPtr.Zero, 3)); App.Win.Refresh(); }), U.Popup("Start when inactive", l.Select(MinName), Array.IndexOf(l, now), i => Win.Ok(Win.SystemParametersInfoW(15, l[i] * 60, IntPtr.Zero, 3)))),
            sel == 0 ? null : U.Buttons(U.Btn("Options…", () => U.Open(System.IO.Path.Combine(sys, f[sel]), "/c")), U.Btn("Preview", () => U.Open(System.IO.Path.Combine(sys, f[sel]), "/s"), true)));
    }
    static UIElement Spot()
    {
        return U.Page(U.Hero(0xE721, U.Gray, "Spotlight", "Finds apps, files and answers on this computer."), U.Group(ModToggle("Spotlight", "spotlight")), U.Group(U.Link("Search permissions", "ms-settings:search-permissions"), U.Link("Search index", "ms-settings:cortana-windowssearch", 0, 0, "Which folders Windows looks through.")));
    }
    static readonly string[] Ext = { ".jpg", ".jpeg", ".png", ".bmp", ".webp" };
    static UIElement Wallpaper()
    {
        var cur = Win.WallFile; string[] st = { "10", "6", "2", "0", "22" }, sn = { "Fill Screen", "Fit to Screen", "Stretch to Fill Screen", "Center", "Span" };
        Action<string> set = f => { Win.Ok(Win.SystemParametersInfoW(20, 0, f, 3)); App.Win.Refresh(); };
        var prev = new Border { Width = 176, Height = 110, CornerRadius = new CornerRadius(8), Margin = new Thickness(12) }; U.Dyn(prev, Border.BackgroundProperty, "Track"); U.Async(() => Win.Thumb(cur, 360), b => { if (b != null) prev.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; });
        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 14, 0) }; right.Children.Add(U.Popup("", sn, Math.Max(0, Array.IndexOf(st, Reg.Str(Desk, "WallpaperStyle", "10"))), i => { Reg.Set(Desk, "WallpaperStyle", st[i]); Reg.Set(Desk, "TileWallpaper", "0"); set(cur); })); var name = U.T(System.IO.Path.GetFileNameWithoutExtension(Reg.Str(Desk, "WallPaper", "Wallpaper")), 13, true); name.Margin = new Thickness(12, 0, 0, 0); right.Children.Insert(0, name);
        right.Children.Add(U.Right(U.Btn("Screen Saver…", () => App.Win.Go("saver")), U.Btn("Add Photo…", () => { var d = new OpenFileDialog { Filter = "Pictures|*.jpg;*.jpeg;*.png;*.bmp;*.webp" }; if (d.ShowDialog(App.Win) == true) set(d.FileName); })));
        var dp = new DockPanel(); DockPanel.SetDock(prev, System.Windows.Controls.Dock.Left); dp.Children.Add(prev); dp.Children.Add(right);
        Func<string, string, FrameworkElement> grid = (head, dir) =>
        {
            var w = new WrapPanel { Margin = new Thickness(4, 0, 0, 12) };
            U.Async(() => !Directory.Exists(dir) ? new List<string>() : Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Where(x => Ext.Contains(System.IO.Path.GetExtension(x).ToLower())).Take(24).ToList(), l =>
            {
                foreach (var x in l)
                {
                    var f = x; var b = new Border { Width = 104, Height = 65, CornerRadius = new CornerRadius(8) }; U.Dyn(b, Border.BackgroundProperty, "Track"); U.Async(() => Win.Thumb(f, 220), t => { if (t != null) b.Background = new ImageBrush(t) { Stretch = Stretch.UniformToFill }; });
                    var n = System.IO.Path.GetFileNameWithoutExtension(f); var p = Pick(b, n.Length > 17 ? n.Substring(0, 16) + "…" : n, string.Equals(f, cur, StringComparison.OrdinalIgnoreCase), () => set(f), 11); p.Margin = new Thickness(0, 0, 4, 6); w.Children.Add(p);
                }
                if (l.Count == 0) w.Children.Add(U.T("No pictures here", 12, false, "Text2"));
            });
            return U.Page(U.Head(head), w);
        };
        return U.Page(U.Group(dp), grid("Your Wallpapers", System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Wallpapers")), grid("From Windows", @"C:\Windows\Web"));
    }

    // ---- Notifications, sound, focus ----------------------------------------
    const string NS = Cur + @"\Notifications\Settings"; static string napp, nname;
    static string AppName(string id, Dictionary<string, string> apps)
    {
        string n; if (apps.TryGetValue(id, out n)) return n; var hit = apps.FirstOrDefault(a => a.Key.StartsWith(id, StringComparison.OrdinalIgnoreCase)); if (hit.Value != null) return hit.Value;
        var s = id.Split('!')[0].Split('_')[0]; if (s.Contains("\\") || s.Contains("#")) s = System.IO.Path.GetFileNameWithoutExtension(s.Replace('#', '\\')); return s.StartsWith("Microsoft.") ? s.Substring(10) : s;
    }
    static UIElement Notif()
    {
        return U.Page(U.Group(U.Toggle("Allow notifications", Reg.Int(Cur + @"\PushNotifications", "ToastEnabled", 1) != 0, v => Reg.Set(Cur + @"\PushNotifications", "ToastEnabled", v ? 1 : 0), "Off: apps show no banners. It may need a sign‑out."), ModToggle("Show them in the Dynamic Island", "notchNotifications")), U.Head("Application Notifications"),
            Soon(() => { var a = Win.Apps(); return Reg.Keys(NS).Where(k => !k.StartsWith("Windows.") || k.Contains("!")).Select(k => new { Id = k, Name = AppName(k, a), Icon = Win.AppIcon(@"shell:AppsFolder\" + k, 48) }).Where(x => x.Icon != null).GroupBy(x => x.Name).Select(g => g.First()).OrderBy(x => x.Name).ToList(); },
                l => l.Select(x => (UIElement)U.Click(U.Row(x.Name, U.Icon(0xE76C, 10), Reg.Int(NS + "\\" + x.Id, "Enabled", 1) != 0 ? "Banners, Sounds" : "Off", U.Pic(x.Icon, 28)), () => { napp = x.Id; nname = x.Name; App.Win.Go("notif.app"); }, x.Name)), "No apps yet"));
    }
    static UIElement NotifApp()
    {
        if (napp == null) return U.Group(U.Row("Choose an app in Notifications")); var k = NS + "\\" + napp; Func<string, bool> on = v => Reg.Int(k, v, 1) != 0; Func<string, string, FrameworkElement> t = (l, v) => U.Toggle(l, on(v), x => Reg.Set(k, v, x ? 1 : 0));
        return U.Page(U.Head(nname), U.Group(t("Allow notifications", "Enabled")), U.Group(t("Show banners", "ShowBanner"), t("Show in Notification Center", "ShowInActionCenter"), U.Toggle("Play sound for notifications", Reg.Str(k, "SoundFile", "x") != "", x => { using (var r = Registry.CurrentUser.CreateSubKey(k.Substring(5))) if (x) r.DeleteValue("SoundFile", false); else r.SetValue("SoundFile", ""); })));
    }
    static UIElement Vol(int flow)
    {
        double v = Snd.Get(flow); if (v < 0) return U.Row(flow == 0 ? "Output volume" : "Input volume", U.T("Not available", 13, false, "Text2"));
        return U.SliderRow(flow == 0 ? "Output volume" : "Input volume", 0, 1, v, x => Snd.Set(flow, x), true, null, null, flow == 0 ? 0xE992 : 0xE720, flow == 0 ? 0xE767 : 0xE720);
    }
    static UIElement Devs(int flow)
    {
        var l = Snd.List(flow); return U.Group(l.Select(d => (UIElement)U.Click(U.Row(d.Name, d.Current ? U.Icon(0xE73E, 13, "Accent") : null), () => U.Try(() => { Snd.Use(d.Id); App.Win.Refresh(); }), d.Name)).DefaultIfEmpty(U.Row("No devices")));
    }
    static UIElement Sound()
    {
        return U.Page(U.Head("Output"), Devs(0), U.Group(Vol(0), U.Toggle("Mute", Snd.Muted(0), v => Snd.Mute(0, v))), U.Head("Input"), Devs(1), U.Group(Vol(1), U.Toggle("Mute microphone", Snd.Muted(1), v => Snd.Mute(1, v))),
            U.Group(U.Link("Volume of each app", "ms-settings:apps-volume"), U.Link("Sound effects", "control.exe mmsys.cpl"), U.Link("More sound settings", "ms-settings:sound")));
    }
    static UIElement FocusPage()
    {
        bool on = false; string err = null; try { on = Snd.Focus; } catch (Exception e) { err = e.Message; }
        return U.Page(U.Group(U.Row("Do Not Disturb", U.Switch(on, v => Snd.Focus = v, err == null), err ?? "Notifications stay silent and wait in Notification Center.", U.Badge(0xE708, U.Indigo, 26))), U.Group(U.Link("Priority notifications", "ms-settings:quiethours"), U.Link("Focus sessions", "ms-settings:focus")));
    }
    static UIElement ScreenTime()
    {
        var up = TimeSpan.FromMilliseconds(Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency); var l = Process.GetProcesses().Where(p => p.MainWindowHandle != IntPtr.Zero && p.MainWindowTitle != "" && !new[] { "TextInputHost", "ApplicationFrameHost", "SystemSettings", "explorer" }.Contains(p.ProcessName)).Select(p => { try { return new { N = p.ProcessName, S = DateTime.Now - p.StartTime }; } catch (Exception) { return null; } }).Where(x => x != null).GroupBy(x => x.N).Select(g => g.OrderByDescending(x => x.S).First()).OrderByDescending(x => x.S).Take(10);
        Func<TimeSpan, string> f = t => t.TotalHours >= 1 ? (int)t.TotalHours + " h " + t.Minutes + " min" : t.Minutes + " min";
        return U.Page(U.Group(U.Val("Time since the computer started", f(up))), U.Head("Apps Open Now"), U.Group(l.Select(x => (UIElement)U.Val(char.ToUpper(x.N[0]) + x.N.Substring(1), "open for " + f(x.S)))), U.Note("Windows doesn't keep a daily history that apps can read."), U.Group(U.Link("Family limits", "ms-settings:family-group")));
    }

    // ---- Lock, privacy, users ----------------------------------------------
    static UIElement LockPage()
    {
        return U.Page(U.Group(U.Nav("Screen saver", "saver"), Timeout("Turn display off on battery when inactive", Power.ScreenOff, false), Timeout("Turn display off on power adapter when inactive", Power.ScreenOff, true)),
            U.Group(U.Link("Require password after sleep", "ms-settings:signinoptions"), U.Link("Lock screen picture and message", "ms-settings:lockscreen")), U.Buttons(U.Btn("Lock Screen Now", () => U.Open("rundll32.exe", "user32.dll,LockWorkStation"))));
    }
    class Cap { public string Key, Name; public int Glyph; public uint Color; }
    static readonly Cap[] Caps = { new Cap { Key = "location", Name = "Location Services", Glyph = 0xE81D, Color = U.Blue }, new Cap { Key = "contacts", Name = "Contacts", Glyph = 0xE779, Color = U.Gray }, new Cap { Key = "appointments", Name = "Calendars", Glyph = 0xE787, Color = U.Red }, new Cap { Key = "picturesLibrary", Name = "Photos", Glyph = 0xE8B9, Color = U.Orange }, new Cap { Key = "webcam", Name = "Camera", Glyph = 0xE722, Color = U.Gray }, new Cap { Key = "microphone", Name = "Microphone", Glyph = 0xE720, Color = U.Orange }, new Cap { Key = "documentsLibrary", Name = "Files & Folders", Glyph = 0xE8B7, Color = U.Cyan }, new Cap { Key = "broadFileSystemAccess", Name = "Full Disk Access", Glyph = 0xEDA2, Color = U.Gray }, new Cap { Key = "graphicsCaptureProgrammatic", Name = "Screen Recording", Glyph = 0xE7F4, Color = U.Red }, new Cap { Key = "userNotificationListener", Name = "Notification Access", Glyph = 0xEA8F, Color = U.Red } };
    const string CS = Cur + @"\CapabilityAccessManager\ConsentStore\";
    static UIElement Privacy()
    {
        return U.Page(U.Hero(0xE8D7, U.Blue, "Privacy & Security", "Choose which apps may use your data, location, camera and microphone, and keep the computer safe."), U.Group(Caps.Select(c => (UIElement)U.Nav(c.Name, "privacy." + c.Key, c.Glyph, c.Color, Reg.Keys(CS + c.Key).Count(k => k != "NonPackaged") + ""))), U.Head("Security"),
            U.Group(U.Link("Windows Security", "windowsdefender:", 0xEA18, U.Blue), U.Link("FileVault", "ms-settings:deviceencryption", 0xE72E, U.Gray, "Device encryption"), U.Link("Find My", "ms-settings:findmydevice", 0xE81D, U.Green), U.Link("Analytics & Improvements", "ms-settings:privacy-feedback", 0xE9D9, U.Blue), U.Link("Advertising", "ms-settings:privacy-general", 0xE789, U.Blue)));
    }
    static UIElement CapPage(Cap c)
    {
        var k = CS + c.Key; Func<string, bool> on = p => Reg.Str(p, "Value", "Allow") == "Allow"; Func<string, Action<bool>> set = p => v => Reg.Set(p, "Value", v ? "Allow" : "Deny"); bool sys = Reg.Str("HKLM" + k.Substring(4), "Value", "Allow") == "Allow";
        return U.Page(U.Group(U.Row(c.Name, U.Switch(on(k) && sys, v => { set(k)(v); App.Win.Refresh(); }, sys), sys ? "Off: no app may use this." : "Switched off for the whole computer in Windows Settings.", U.Badge(c.Glyph, c.Color, 26))), U.Head("Apps"),
            Soon(() => { var a = Win.Apps(); return Reg.Keys(k).Where(x => x != "NonPackaged").Select(x => { var id = a.Keys.FirstOrDefault(z => z.StartsWith(x + "!", StringComparison.OrdinalIgnoreCase)); return new { Key = x, Name = id != null ? a[id] : AppName(x, a), Icon = id == null ? null : Win.AppIcon(@"shell:AppsFolder\" + id, 48) }; }).Where(x => x.Icon != null).OrderBy(x => x.Name).ToList(); }, l => l.Select(x => (UIElement)U.Row(x.Name, U.Switch(on(k + "\\" + x.Key), set(k + "\\" + x.Key), on(k) && sys), null, U.Pic(x.Icon, 26))), "No apps have asked for this"),
            Reg.Keys(k + @"\NonPackaged").Length == 0 ? null : U.Group(U.Toggle("Desktop apps", on(k + @"\NonPackaged"), set(k + @"\NonPackaged"), string.Join(", ", Reg.Keys(k + @"\NonPackaged").Select(x => System.IO.Path.GetFileNameWithoutExtension(x.Replace('#', '\\'))).Distinct().Take(12)))));
    }
    static UIElement TouchId()
    {
        return U.Page(U.Hero(0xE928, U.Pink, "Touch ID & Password", "Fingerprint, face, PIN and the password you use to log in."), U.Group(U.Link("Fingerprint", "ms-settings:signinoptions-launchfingerprintenrollment", 0xE928, U.Pink), U.Link("Password and PIN", "ms-settings:signinoptions", 0xE72E, U.Gray)));
    }
    static UIElement Users()
    {
        return U.Page(Soon(() => { var r = new List<string[]>(); using (var s = new System.Management.ManagementObjectSearcher("select Name,FullName from Win32_UserAccount where LocalAccount=true and Disabled=false")) foreach (System.Management.ManagementObject o in s.Get()) r.Add(new[] { (string)o["Name"], (string)o["FullName"] }); return r; }, l => l.Select(u => (UIElement)U.Row(string.IsNullOrEmpty(u[1]) ? u[0] : u[1], null, u[0].Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase) ? "You" : "User", u[0].Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase) ? Avatar(30) : U.Badge(0xE77B, U.Gray, 30))), "No users"),
            U.Group(U.Link("Add User…", "ms-settings:otherusers"), U.Link("Your picture and name", "ms-settings:yourinfo")));
    }
    static UIElement Games()
    {
        const string k = @"HKCU\Software\Microsoft\GameBar"; return U.Page(U.Hero(0xE7FC, U.Green, "Games", "Windows gives a game more of the computer while you play."), U.Group(U.Toggle("Game Mode", Reg.Int(k, "AutoGameModeEnabled", 1) != 0, v => Reg.Set(k, "AutoGameModeEnabled", v ? 1 : 0))), U.Group(U.Link("Game Bar", "ms-settings:gaming-gamebar"), U.Link("Captures", "ms-settings:gaming-gamedvr"), U.Link("Graphics for each game", "ms-settings:display-advancedgraphics")));
    }

    // ---- Input -------------------------------------------------------------
    static UIElement Keyb()
    {
        return U.Page(U.Group(U.SliderRow("Key repeat rate", 0, 31, Win.Get(10), v => Win.Ok(Win.SystemParametersInfoW(11, (int)Math.Round(v), IntPtr.Zero, 3)), false, "Slow", "Fast"), U.SliderRow("Delay until repeat", 0, 3, 3 - Win.Get(22), v => Win.Ok(Win.SystemParametersInfoW(23, 3 - (int)Math.Round(v), IntPtr.Zero, 3)), false, "Long", "Short")),
            U.Head("Text Input"), U.Group(U.Val("Input sources", string.Join(", ", System.Windows.Forms.InputLanguage.InstalledInputLanguages.Cast<System.Windows.Forms.InputLanguage>().Select(x => x.LayoutName).Distinct())), U.Link("Edit input sources", "ms-settings:regionlanguage"), U.Link("Spelling and suggestions", "ms-settings:typing")), U.Head("Dictation"), U.Group(U.Val("Dictation", "Press Win + H"), U.Link("Speech", "ms-settings:privacy-speech")),
            U.Head("Keyboard Shortcuts"), U.Group(U.Val("Switch apps", "Alt + Tab"), U.Val("Quick Look a file", "Space"), U.Val("Screenshot", "Win + Shift + S"), U.Val("Clipboard history", "Win + V"), U.Val("Emoji & symbols", "Win + ."), U.Val("Lock screen", "Win + L")));
    }
    static UIElement MousePage()
    {
        int[] a = new int[3]; Win.SystemParametersInfoW(3, 0, a, 0); int dbl = Reg.Int(@"HKCU\Control Panel\Mouse", "DoubleClickSpeed", 500); int[] ln = { 1, 2, 3, 5, 8, 12 }; int sl = Win.Get(0x68); var ll = ln.Contains(sl) ? ln : ln.Concat(new[] { sl }).ToArray();
        return U.Page(U.Group(U.SliderRow("Tracking speed", 1, 20, Win.Get(0x70), v => Win.Ok(Win.SystemParametersInfoW(0x71, 0, (IntPtr)(int)Math.Round(v), 3)), false, "Slow", "Fast"), U.Toggle("Pointer acceleration", a[2] != 0, v => Win.Ok(Win.SystemParametersInfoW(4, 0, v ? new[] { 6, 10, 1 } : new[] { 0, 0, 0 }, 3)))),
            U.Group(U.SliderRow("Double‑click speed", 200, 900, 1100 - dbl, v => { int ms = 1100 - (int)v; Win.SetDoubleClickTime(ms); Reg.Set(@"HKCU\Control Panel\Mouse", "DoubleClickSpeed", ms + ""); }, false, "Slow", "Fast"), U.Popup("Primary button", new[] { "Left", "Right" }, Reg.Int(@"HKCU\Control Panel\Mouse", "SwapMouseButtons", 0), i => { Win.SwapMouseButton(i == 1); Reg.Set(@"HKCU\Control Panel\Mouse", "SwapMouseButtons", i + ""); })),
            U.Group(U.Popup("Lines for each scroll step", ll.Select(x => x + ""), Array.IndexOf(ll, sl), i => Win.Ok(Win.SystemParametersInfoW(0x69, ll[i], IntPtr.Zero, 3))), U.Toggle("Scroll windows under the pointer", Win.Get(0x201C) != 0, v => Win.Ok(Win.SystemParametersInfoW(0x201D, 0, (IntPtr)(v ? 1 : 0), 3)))), U.Group(U.Link("Advanced…", "ms-settings:mousetouchpad")));
    }
    static UIElement Trackpad()
    {
        Win.Touch t; if (!Win.GetTouch(out t)) return U.Page(U.Group(U.Link("Trackpad", "ms-settings:devices-touchpad", 0, 0, "This version of Windows only lets its own page change the trackpad.")));
        Func<int, bool> on = b => (t.on & 1 << b) != 0; Func<int, Action<bool>> set = b => v => { Win.Touch n; Win.GetTouch(out n); n.on = v ? n.on | 1 << b : n.on & ~(1 << b); Win.SetTouch(n); };
        return U.Page(U.Head("Point & Click"), U.Group(U.SliderRow("Tracking speed", 1, 20, t.speed, v => { Win.Touch n; Win.GetTouch(out n); n.speed = (int)Math.Round(v); Win.SetTouch(n); }, false, "Slow", "Fast"), U.Toggle("Tap to click", on(2), set(2), "Tap with one finger."), U.Toggle("Secondary click", on(4), set(4), "Tap with two fingers."), U.Toggle("Click in the bottom right corner", on(5), set(5)), U.Toggle("Double‑tap and drag", on(3), set(3))),
            U.Head("Scroll & Zoom"), U.Group(U.Toggle("Natural scrolling", !on(9), v => set(9)(!v), "Content follows the movement of your fingers."), U.Toggle("Scroll with two fingers", on(7), set(7)), U.Toggle("Zoom in or out", on(8), set(8), "Pinch with two fingers.")), U.Head("More Gestures"), U.Group(U.Link("Three and four finger gestures", "ms-settings:devices-touchpad", 0, 0, "Mission Control, app switching and desktops.")));
    }
    static UIElement Printers()
    {
        return U.Page(U.Head("Printers"), Soon(() => { var d = new System.Drawing.Printing.PrinterSettings().PrinterName; return System.Drawing.Printing.PrinterSettings.InstalledPrinters.Cast<string>().Select(x => new { N = x, D = x == d }).ToList(); }, l => l.Select(p => (UIElement)U.Row(p.N, p.D ? (UIElement)U.T("Default", 12, false, "Text2") : U.Btn("Make Default", () => { Win.Ok(Win.SetDefaultPrinterW(p.N)); App.Win.Refresh(); }), null, U.Badge(0xE749, U.Gray, 26))), "No printers"), U.Group(U.Link("Add Printer, Scanner or Fax…", "ms-settings:printers")));
    }
}
