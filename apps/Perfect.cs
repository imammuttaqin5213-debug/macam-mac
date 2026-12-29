// A hand-drawn line, rectangle, triangle or oval becomes a clean one when the pen rests at its end.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;

static class Perfect
{
    public static void On(InkCanvas ink)
    {
        var moved = DateTime.Now; var was = new Point(); ink.PreviewMouseMove += (s, e) => { var p = e.GetPosition(ink); if ((p - was).Length > 2) { was = p; moved = DateTime.Now; } };
        ink.StrokeCollected += (s, e) => { if ((DateTime.Now - moved).TotalMilliseconds < 450) return; var p = Of(e.Stroke.StylusPoints.Select(q => new Point(q.X, q.Y)).ToList()); if (p == null) return; var a = e.Stroke.DrawingAttributes.Clone(); a.FitToCurve = false; int i = ink.Strokes.IndexOf(e.Stroke); if (i < 0) return; ink.Strokes.RemoveAt(i); ink.Strokes.Insert(i, new Stroke(new StylusPointCollection(p), a)); };
    }
    // The clean shape as points; null when the line is none of them.
    public static List<Point> Of(List<Point> p)
    {
        if (p.Count < 6) return null; double len = 0; for (int i = 1; i < p.Count; i++) len += (p[i] - p[i - 1]).Length; if (len < 30) return null; Point a = p[0], b = p[p.Count - 1]; if ((b - a).Length > len * .93) return Join(new[] { a, b }); if ((b - a).Length > len * .2) return null;
        var box = new Rect(new Point(p.Min(q => q.X), p.Min(q => q.Y)), new Point(p.Max(q => q.X), p.Max(q => q.Y))); double area = 0; for (int i = 0; i < p.Count; i++) { var u = p[i]; var v = p[(i + 1) % p.Count]; area += u.X * v.Y - v.X * u.Y; } double full = Math.Abs(area) / 2 / Math.Max(1, box.Width * box.Height);
        // How much of its box a shape fills tells them apart: rectangle 1, oval 0.785, triangle or diamond 0.5.
        if (full > .88) return Join(new[] { box.TopLeft, box.TopRight, box.BottomRight, box.BottomLeft, box.TopLeft }); if (full > .66) { var o = new List<Point>(); for (int i = 0; i <= 72; i++) { double t = i * Math.PI / 36; o.Add(new Point(box.X + box.Width / 2 * (1 + Math.Cos(t)), box.Y + box.Height / 2 * (1 + Math.Sin(t)))); } return o; }
        if (full < .38) return null; var far = p.OrderByDescending(q => (q - new Point(box.X + box.Width / 2, box.Y + box.Height / 2)).Length).First(); var two = p.OrderByDescending(q => (q - far).Length).First(); var three = p.OrderByDescending(q => Math.Abs((two.X - far.X) * (q.Y - far.Y) - (two.Y - far.Y) * (q.X - far.X))).First(); double tri = Math.Abs((two.X - far.X) * (three.Y - far.Y) - (two.Y - far.Y) * (three.X - far.X)) / 2; return tri > Math.Abs(area) / 2 * .85 && tri < Math.Abs(area) / 2 * 1.3 ? Join(new[] { far, two, three, far }) : null;
    }
    static List<Point> Join(Point[] c) { var o = new List<Point>(); for (int i = 1; i < c.Length; i++) for (int k = 0; k < 12; k++) o.Add(c[i - 1] + (c[i] - c[i - 1]) * (k / 12.0)); o.Add(c[c.Length - 1]); return o; }
}
