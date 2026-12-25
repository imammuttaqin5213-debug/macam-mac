// YouTube Music inside Music: the real site in Microsoft's web view, so that famous songs play in full. The person picks the
// song on the site; the buttons of our player then steer it. The window of an app is layered, where a web view can't be
// drawn, so the view lives in a plain window of its own that belongs to the app and lies exactly over the page.
using System;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

class Tube
{
    public const string Site = "https://music.youtube.com/";
    public string Title = "", Artist = "", Album = "", Pic = ""; public bool Paused = true; public double Position, Length;
    public event Action Changed = delegate { }; public event Action<string> Failed = delegate { };
    readonly Window host; readonly WebView2 web = new WebView2(); readonly DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
    string want; bool ready, asking;

    public Tube(Window owner, string data)
    {
        host = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Background = Brushes.Black, WindowStartupLocation = WindowStartupLocation.Manual, Left = -4000, Top = 0, Width = 800, Height = 500, Title = "YouTube Music", Content = web };
        if (owner != null) { new WindowInteropHelper(owner).EnsureHandle(); host.Owner = owner; }
        web.DefaultBackgroundColor = System.Drawing.Color.Black; web.CreationProperties = new CoreWebView2CreationProperties { UserDataFolder = data };
        clock.Tick += (s, e) => Ask(); host.Closing += (s, e) => clock.Stop(); Begin();
    }
    async void Begin()
    {
        try
        {
            host.Show(); await web.EnsureCoreWebView2Async(null); var c = web.CoreWebView2; c.Settings.AreDevToolsEnabled = false; c.Settings.IsStatusBarEnabled = false;
            // A new window (help, terms) opens in the person's own browser.
            c.NewWindowRequested += (s, e) => { e.Handled = true; if (U.IsWeb(e.Uri)) U.Open(e.Uri); };
            await c.AddScriptToExecuteOnDocumentCreatedAsync(Keys); ready = true; if (want != null) c.Navigate(want); clock.Start();
        }
        catch (Exception e) { Failed(e.Message); }
    }
    public void Go(string url) { want = url; if (ready) web.CoreWebView2.Navigate(url); }
    public void Find(string words) { Go(Site + "search?q=" + Uri.EscapeDataString(words)); }

    // Over this part of the screen, in pixels; null hides it, and the music goes on.
    [System.Runtime.InteropServices.DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int H, int f);
    Rect last;
    public void Place(Rect? r)
    {
        if (r == null) { if (host.IsVisible && ready) host.Hide(); return; } var q = r.Value; if (host.IsVisible && q == last) return; last = q; if (!host.IsVisible) host.Show();
        SetWindowPos(new WindowInteropHelper(host).Handle, IntPtr.Zero, (int)q.X, (int)q.Y, (int)q.Width, (int)q.Height, 0x14);
    }

    const string State = "(()=>{const v=document.querySelector('video'),m=navigator.mediaSession&&navigator.mediaSession.metadata;if(!v||!m)return null;const a=m.artwork||[];return [m.title||'',m.artist||'',m.album||'',a.length?a[a.length-1].src:'',v.paused,v.currentTime||0,isFinite(v.duration)?v.duration:0]})()";
    async void Ask()
    {
        if (asking) return; asking = true;
        try { Read(await web.CoreWebView2.ExecuteScriptAsync(State)); } catch (Exception e) { if (!(e is InvalidOperationException) && !(e is System.Runtime.InteropServices.COMException)) App.Log(e); } finally { asking = false; }
    }
    public bool Read(string json)
    {
        var a = new JavaScriptSerializer().DeserializeObject(json) as object[]; if (a == null || a.Length < 7 || (string)a[0] == "") return false;
        Title = (string)a[0]; Artist = (string)a[1]; Album = (string)a[2]; Pic = U.IsWeb((string)a[3]) ? (string)a[3] : ""; Paused = (bool)a[4]; Position = Convert.ToDouble(a[5]); Length = Convert.ToDouble(a[6]); Changed(); return true;
    }
    async void Do(string js) { if (!ready) return; try { await web.CoreWebView2.ExecuteScriptAsync("(()=>{const v=document.querySelector('video');" + js + "})()"); } catch (InvalidOperationException) { } catch (System.Runtime.InteropServices.COMException) { } }
    static string N(double d) { return d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
    public void Toggle() { Do("if(v)v.paused?v.play():v.pause()"); }
    public void Pause() { Do("if(v)v.pause()"); }
    // The site's own answer to the next and previous keys of a keyboard: its buttons have no names that stay.
    const string Keys = "(()=>{const s=navigator.mediaSession;if(!s)return;const k=window.__keys={},o=s.setActionHandler.bind(s);s.setActionHandler=(a,f)=>{k[a]=f;return o(a,f)}})()";
    public void Step(int d) { Do("const a='" + (d < 0 ? "previoustrack" : "nexttrack") + "',f=(window.__keys||{})[a];if(f)f({action:a})"); }
    public void Seek(double to) { Do("if(v&&!document.querySelector('.ad-showing'))v.currentTime=" + N(to));   /* Not in an advert: it plays out. */ }
    public void Volume(double to) { Do("if(v)v.volume=" + N(Math.Max(0, Math.Min(1, to)))); }
    // A picture of the page, for checks.
    public async System.Threading.Tasks.Task Photo(string file) { using (var f = File.Create(file)) await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, f); }
}
