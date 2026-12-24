// What the media apps (Preview, Photos, QuickTime Player, Music, Voice Memos, Photo Booth, Image Capture) share.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;

static class Files
{
    // Waits for a Windows (WinRT) call off the UI thread, without the System.Runtime.WindowsRuntime facade.
    public static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op)
    {
        while (op.Status == Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(5);
        if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw op.ErrorCode ?? new OperationCanceledException(); return op.GetResults();
    }
    public static void Wait(Windows.Foundation.IAsyncAction op)
    {
        while (op.Status == Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(5);
        if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw op.ErrorCode ?? new OperationCanceledException();
    }
    public static readonly string[] Images = { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tif", ".tiff", ".ico", ".heic", ".webp", ".jfif" };
    public static readonly string[] Video = { ".mp4", ".m4v", ".mov", ".wmv", ".avi", ".mkv", ".webm", ".3gp", ".mpg", ".mpeg" };
    public static readonly string[] Audio = { ".mp3", ".m4a", ".aac", ".wav", ".wma", ".flac", ".ogg", ".opus" };
    public static bool Is(string f, string[] kind) { return kind.Contains(Path.GetExtension(f).ToLowerInvariant()); }
    // Files of a kind under dir, newest first; folders that can't be read are skipped.
    public static List<string> Find(string dir, string[] kind, bool deep, int max = 20000)
    {
        var o = new List<string>(); var todo = new Stack<string>(); if (Directory.Exists(dir)) todo.Push(dir);
        while (todo.Count > 0 && o.Count < max)
        {
            var d = todo.Pop();
            try { o.AddRange(Directory.EnumerateFiles(d).Where(f => Is(f, kind))); if (deep) foreach (var s in Directory.EnumerateDirectories(d)) if ((new DirectoryInfo(s).Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) == 0) todo.Push(s); }
            catch (UnauthorizedAccessException) { } catch (IOException) { }
        }
        return o.Take(max).OrderByDescending(f => { try { return File.GetLastWriteTime(f); } catch (IOException) { return DateTime.MinValue; } }).ToList();
    }
    public static string Time(TimeSpan t) { return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss"); }
    public static string Folder(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }
    // A picture read whole, so the file isn't kept open; scaled down when `w` is given.
    public static BitmapImage Load(string f, int w = 0)
    {
        var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; if (w > 0) b.DecodePixelWidth = w; b.UriSource = new Uri(f); b.EndInit(); b.Freeze(); return b;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Op { public IntPtr h; public uint func; public string from, to; public ushort flags; public bool aborted; public IntPtr map; public string title; }
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref Op o);
    // To the Bin, so it can be brought back.
    public static void Bin(string f) { var o = new Op { func = 3, from = f + "\0\0", flags = 0x40 | 0x10 | 0x400 | 0x4 }; int r = SHFileOperationW(ref o); if (r != 0 || o.aborted) throw new IOException("Windows could not move it to the Bin (" + r + ")."); }
    public static void Save(BitmapSource s, string f)
    {
        BitmapEncoder e = f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ? new JpegBitmapEncoder { QualityLevel = 92 } : f.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase) ? new BmpBitmapEncoder() : f.EndsWith(".tif", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".tiff", StringComparison.OrdinalIgnoreCase) ? new TiffBitmapEncoder() : (BitmapEncoder)new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(s)); var t = f + ".tmp"; using (var o = File.Create(t)) e.Save(o); if (File.Exists(f)) File.Replace(t, f, null); else File.Move(t, f);
    }
    public static string Fresh(string dir, string name, string ext) { var f = Path.Combine(dir, name + ext); for (int i = 2; File.Exists(f); i++) f = Path.Combine(dir, name + " " + i + ext); return f; }
}
