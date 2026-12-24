// Chess: a board in 3D for two players or against the computer.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Path = System.IO.Path;

[assembly: System.Reflection.AssemblyTitle("Chess")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Chess", x => { var w = new ChessWin(); App.Win = w; return w; }, dir => ((ChessWin)App.Win).Check(dir)); }
}

// The rules. Squares 0..63, row 0 at the top (black's side). Pieces: 1 pawn 2 knight 3 bishop 4 rook 5 queen 6 king; black is negative.
class Board
{
    public int[] Sq = new int[64]; public bool White = true; public bool[] Moved = new bool[64]; public int Pass = -1, Quiet;   // Pass: the square a pawn has just jumped over. Quiet: half moves without a capture or a pawn move.
    public static Board Start()
    {
        var b = new Board(); int[] back = { 4, 2, 3, 5, 6, 3, 2, 4 };
        for (int c = 0; c < 8; c++) { b.Sq[c] = -back[c]; b.Sq[8 + c] = -1; b.Sq[48 + c] = 1; b.Sq[56 + c] = back[c]; }
        return b;
    }
    public Board Copy() { return new Board { Sq = (int[])Sq.Clone(), White = White, Moved = (bool[])Moved.Clone(), Pass = Pass, Quiet = Quiet }; }
    static bool In(int r, int c) { return r >= 0 && r < 8 && c >= 0 && c < 8; }
    static readonly int[][] KnightD = { new[] { 1, 2 }, new[] { 2, 1 }, new[] { -1, 2 }, new[] { -2, 1 }, new[] { 1, -2 }, new[] { 2, -1 }, new[] { -1, -2 }, new[] { -2, -1 } };
    static readonly int[][] Diag = { new[] { 1, 1 }, new[] { 1, -1 }, new[] { -1, 1 }, new[] { -1, -1 } }, Straight = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
    // Is square s attacked by the side `byWhite`?
    public bool Attacked(int s, bool byWhite)
    {
        int r = s / 8, c = s % 8, sg = byWhite ? 1 : -1;
        int pr = r + (byWhite ? 1 : -1); foreach (var dc in new[] { -1, 1 }) if (In(pr, c + dc) && Sq[pr * 8 + c + dc] == sg) return true;
        foreach (var d in KnightD) if (In(r + d[0], c + d[1]) && Sq[(r + d[0]) * 8 + c + d[1]] == 2 * sg) return true;
        for (int dr = -1; dr <= 1; dr++) for (int dc = -1; dc <= 1; dc++) if ((dr != 0 || dc != 0) && In(r + dr, c + dc) && Sq[(r + dr) * 8 + c + dc] == 6 * sg) return true;
        foreach (var set in new[] { Diag, Straight })
            foreach (var d in set)
                for (int rr = r + d[0], cc = c + d[1]; In(rr, cc); rr += d[0], cc += d[1])
                {
                    int p = Sq[rr * 8 + cc]; if (p == 0) continue;
                    if (p == 5 * sg || p == (set == Diag ? 3 : 4) * sg) return true; break;
                }
        return false;
    }
    public int King(bool white) { return Array.IndexOf(Sq, white ? 6 : -6); }
    public bool InCheck(bool white) { int k = King(white); return k >= 0 && Attacked(k, !white); }
    IEnumerable<int[]> Pseudo()
    {
        int sg = White ? 1 : -1;
        for (int s = 0; s < 64; s++)
        {
            int p = Sq[s] * sg; if (p <= 0) continue; int r = s / 8, c = s % 8;
            Func<int, int, bool> free = (rr, cc) => In(rr, cc) && Sq[rr * 8 + cc] == 0; Func<int, int, bool> foe = (rr, cc) => In(rr, cc) && Sq[rr * 8 + cc] * sg < 0;
            if (p == 1)
            {
                int f = White ? -1 : 1, home = White ? 6 : 1;
                if (free(r + f, c)) { yield return new[] { s, (r + f) * 8 + c }; if (r == home && free(r + 2 * f, c)) yield return new[] { s, (r + 2 * f) * 8 + c }; }
                foreach (var dc in new[] { -1, 1 }) if (foe(r + f, c + dc) || free(r + f, c + dc) && Pass == (r + f) * 8 + c + dc) yield return new[] { s, (r + f) * 8 + c + dc };
            }
            else if (p == 2 || p == 6)
            {
                var ds = p == 2 ? KnightD : Diag.Concat(Straight).ToArray();
                foreach (var d in ds) if (free(r + d[0], c + d[1]) || foe(r + d[0], c + d[1])) yield return new[] { s, (r + d[0]) * 8 + c + d[1] };
                if (p == 6 && !Moved[s] && c == 4 && !InCheck(White))
                {
                    if (Sq[s + 3] == 4 * sg && !Moved[s + 3] && Sq[s + 1] == 0 && Sq[s + 2] == 0 && !Attacked(s + 1, !White)) yield return new[] { s, s + 2 };
                    if (Sq[s - 4] == 4 * sg && !Moved[s - 4] && Sq[s - 1] == 0 && Sq[s - 2] == 0 && Sq[s - 3] == 0 && !Attacked(s - 1, !White)) yield return new[] { s, s - 2 };
                }
            }
            else
            {
                var ds = p == 3 ? Diag : p == 4 ? Straight : Diag.Concat(Straight).ToArray();
                foreach (var d in ds) for (int rr = r + d[0], cc = c + d[1]; In(rr, cc); rr += d[0], cc += d[1]) { if (Sq[rr * 8 + cc] * sg > 0) break; yield return new[] { s, rr * 8 + cc }; if (Sq[rr * 8 + cc] != 0) break; }
            }
        }
    }
    public void Play(int from, int to, int promote = 5)
    {
        int p = Sq[from], a = Math.Abs(p); Quiet = a == 1 || Sq[to] != 0 ? 0 : Quiet + 1; if (a == 1 && to == Pass) Sq[from / 8 * 8 + to % 8] = 0; Pass = a == 1 && Math.Abs(to - from) == 16 ? (from + to) / 2 : -1; Sq[to] = p; Sq[from] = 0; Moved[from] = Moved[to] = true;
        if (a == 6 && Math.Abs(to - from) == 2) { int rf = to > from ? from + 3 : from - 4, rt = to > from ? from + 1 : from - 1; Sq[rt] = Sq[rf]; Sq[rf] = 0; Moved[rt] = true; }
        if (a == 1 && (to < 8 || to >= 56)) Sq[to] = promote * Math.Sign(p);
        White = !White;
    }
    // Two positions are the same when the pieces, the side to move, castling and en passant are.
    public string Same() { return string.Join(",", Sq) + White + Pass + Moved[60] + Moved[56] + Moved[63] + Moved[4] + Moved[0] + Moved[7]; }
    // Neither side has enough left to give mate.
    public bool Bare() { var rest = Sq.Where(p => p != 0 && Math.Abs(p) != 6).Select(Math.Abs).ToList(); return rest.Count == 0 || rest.Count == 1 && (rest[0] == 2 || rest[0] == 3); }
    // The move in the notation of chess: Nf3, exd5, O-O, e8=Q, Rxe8#.
    public string San(int from, int to, int promote = 5)
    {
        int a = Math.Abs(Sq[from]); var name = "abcdefgh"[to % 8] + (8 - to / 8).ToString(); bool take = Sq[to] != 0 || a == 1 && to == Pass; string t;
        if (a == 6 && Math.Abs(to - from) == 2) t = to > from ? "O-O" : "O-O-O"; else if (a == 1) t = (take ? "abcdefgh"[from % 8] + "x" : "") + name + (to < 8 || to >= 56 ? "=" + "  NBRQ"[promote] : "");
        else { var twin = Legal().Where(m => m[1] == to && m[0] != from && Sq[m[0]] == Sq[from]).ToList(); var by = twin.Count == 0 ? "" : twin.All(m => m[0] % 8 != from % 8) ? "abcdefgh"[from % 8] + "" : twin.All(m => m[0] / 8 != from / 8) ? (8 - from / 8) + "" : "abcdefgh"[from % 8] + "" + (8 - from / 8); t = "  NBRQK"[a] + by + (take ? "x" : "") + name; }
        var n = Copy(); n.Play(from, to, promote); return t + (n.InCheck(n.White) ? n.Legal().Count == 0 ? "#" : "+" : "");
    }
    public List<int[]> Legal() { var all = new List<int[]>(); foreach (var m in Pseudo().ToList()) { var b = Copy(); b.Play(m[0], m[1]); if (!b.InCheck(White)) all.Add(m); } return all; }

    // The computer: looks as deep as its time allows, counting material and a little for good squares.
    static readonly int[] Worth = { 0, 100, 320, 330, 500, 900, 0 };
    int Score() { int t = 0; for (int s = 0; s < 64; s++) { int p = Sq[s]; if (p == 0) continue; int a = Math.Abs(p), r = s / 8, c = s % 8, centre = (int)(14 - 2 * (Math.Abs(3.5 - r) + Math.Abs(3.5 - c))), on = p > 0 ? 6 - r : r - 1; t += Math.Sign(p) * (Worth[a] + (a <= 3 ? centre : a == 6 ? -centre : 0) + (a == 1 ? on * 4 : 0)); } return White ? t : -t; }
    static IEnumerable<int[]> Best(Board b, IEnumerable<int[]> ms) { return ms.OrderByDescending(m => b.Sq[m[1]] == 0 ? 0 : 1000 + 10 * Math.Abs(b.Sq[m[1]]) - Math.Abs(b.Sq[m[0]])); }
    int Search(int depth, int a, int b, int ply, DateTime end)
    {
        if (depth <= 0) { int now = Score(); if (now >= b || depth < -3) return now; a = Math.Max(a, now); } else if (Quiet >= 100) return 0; if (depth > 1 && DateTime.UtcNow > end) throw new TimeoutException(); bool any = false;
        foreach (var m in Best(this, Pseudo())) { if (depth <= 0 && Sq[m[1]] == 0) break; var n = Copy(); n.Play(m[0], m[1]); if (n.InCheck(White)) continue; any = true; int v = -n.Search(depth - 1, -b, -a, ply + 1, end); if (v >= b) return v; if (v > a) a = v; }
        return any || depth <= 0 ? a : InCheck(White) ? ply - 100000 : 0;
    }
    // level 1 to 4: how long it may think and how deep it looks.
    public int[] Best(Random rnd, int level = 2)
    {
        var ms = Best(this, Legal().OrderBy(x => rnd.Next())).ToList(); if (ms.Count == 0) return null; int[] best = ms[0]; var end = DateTime.UtcNow.AddSeconds(new[] { .2, .8, 2, 4 }[level - 1]);
        try { for (int d = 1; d <= level + (level == 4 ? 3 : 1); d++) { int bv = -1000000; int[] pick = null; foreach (var m in ms) { var n = Copy(); n.Play(m[0], m[1]); int v = -n.Search(d - 1, -1000000, -bv, 1, end); if (v > bv) { bv = v; pick = m; } } best = pick; ms.Remove(pick); ms.Insert(0, pick); if (bv > 90000) break; } } catch (TimeoutException) { }
        return best;
    }
}

// The pieces and the board as shapes in space: turned on a lathe, the knight cut from its outline. One square is one unit.
static class Wood
{
    static MeshGeometry3D Lathe(double[] p, int n = 32)
    {
        var m = new MeshGeometry3D(); int k = p.Length / 2; for (int j = 0; j < k; j++) for (int i = 0; i <= n; i++) { double a = i * 2 * Math.PI / n; m.Positions.Add(new Point3D(Math.Cos(a) * p[j * 2], p[j * 2 + 1], Math.Sin(a) * p[j * 2])); }
        for (int j = 0; j < k - 1; j++) for (int i = 0; i < n; i++) { int a = j * (n + 1) + i, b = a + n + 1; foreach (var q in new[] { a, b, a + 1, a + 1, b, b + 1 }) m.TriangleIndices.Add(q); } return m;
    }
    static void Join(MeshGeometry3D a, MeshGeometry3D b, double x = 0, double y = 0, double z = 0) { int n = a.Positions.Count; foreach (var p in b.Positions) a.Positions.Add(new Point3D(p.X + x, p.Y + y, p.Z + z)); foreach (var i in b.TriangleIndices) a.TriangleIndices.Add(n + i); }
    static MeshGeometry3D Ball(double r) { return Lathe(Enumerable.Range(0, 11).SelectMany(i => new[] { Math.Sin(i * Math.PI / 10) * r, -Math.Cos(i * Math.PI / 10) * r }).ToArray(), 16); }
    static MeshGeometry3D Box(double w, double h, double d) { var m = new MeshGeometry3D(); foreach (var f in new[] { new[] { 1, 0, 0 }, new[] { -1, 0, 0 }, new[] { 0, 1, 0 }, new[] { 0, -1, 0 }, new[] { 0, 0, 1 }, new[] { 0, 0, -1 } }) { var n = new Vector3D(f[0], f[1], f[2]); var u = f[1] != 0 ? new Vector3D(1, 0, 0) : new Vector3D(0, 1, 0); var v = Vector3D.CrossProduct(n, u); int at = m.Positions.Count; foreach (var q in new[] { -u - v, -u + v, u + v, u - v }) { var p = n + q; m.Positions.Add(new Point3D(p.X * w / 2, p.Y * h / 2, p.Z * d / 2)); } foreach (var i in new[] { 0, 2, 1, 0, 3, 2 }) m.TriangleIndices.Add(at + i); } return m; }
    static readonly double[] Foot = { 0, 0, .36, 0, .37, .05, .35, .1, .29, .13, .3, .17, .24, .21 };
    // The outline of the horse, seen from its left; it looks along -x.
    static readonly double[] Horse = { .2, .2, .23, .38, .21, .58, .14, .76, .06, .87, .03, .98, -.03, .88, -.1, .83, -.17, .75, -.25, .64, -.34, .54, -.34, .46, -.27, .42, -.19, .47, -.1, .49, -.05, .5, -.11, .4, -.18, .31, -.2, .2 };
    static MeshGeometry3D Knight()
    {
        var m = Lathe(Foot.Concat(new[] { .22, .22, 0, .22 }).ToArray()); var o = Enumerable.Range(0, Horse.Length / 2).Select(i => new Point(Horse[i * 2], Horse[i * 2 + 1])).ToList(); int n = o.Count; double cx = 0, cy = .52; var body = new MeshGeometry3D(); var rings = new[] { new[] { .8, -.13 }, new[] { .93, -.1 }, new[] { 1, -.045 }, new[] { 1, .045 }, new[] { .93, .1 }, new[] { .8, .13 } }; foreach (var r in rings) foreach (var p in o) body.Positions.Add(new Point3D(cx + (p.X - cx) * r[0], cy + (p.Y - cy) * r[0], r[1]));
        for (int j = 0; j < rings.Length - 1; j++) for (int i = 0; i < n; i++) { int a = j * n + i, b = j * n + (i + 1) % n, c = a + n, d = b + n; foreach (var q in new[] { a, b, c, b, d, c }) body.TriangleIndices.Add(q); }
        // The two flat sides, cut into triangles ear by ear.
        var left = Enumerable.Range(0, n).ToList(); Func<Point, Point, Point, double> area = (a, b, c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X); int far = (rings.Length - 1) * n; while (left.Count > 2) { bool cut = false; for (int i = 0; i < left.Count; i++) { int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count]; if (area(o[a], o[b], o[c]) <= 0) continue; if (left.Any(q => q != a && q != b && q != c && area(o[a], o[b], o[q]) >= 0 && area(o[b], o[c], o[q]) >= 0 && area(o[c], o[a], o[q]) >= 0)) continue; foreach (var q in new[] { a, c, b, far + a, far + b, far + c }) body.TriangleIndices.Add(q); left.RemoveAt(i); cut = true; break; } if (!cut) break; }
        Join(m, body); return m;
    }
    static MeshGeometry3D[] made;
    public static MeshGeometry3D Shape(int kind)
    {
        if (made == null)
        {
            var pawn = Lathe(Foot.Concat(new[] { .15, .27, .11, .36, .1, .43, .18, .46, .18, .49, .1, .51, .14, .55, .165, .62, .15, .69, .1, .745, 0, .765 }).ToArray()); var bishop = Lathe(Foot.Concat(new[] { .17, .27, .125, .4, .1, .56, .19, .6, .19, .64, .11, .67, .15, .74, .175, .82, .155, .92, .09, 1.02, .04, 1.07, .06, 1.1, .045, 1.14, 0, 1.15 }).ToArray());
            var rook = Lathe(Foot.Concat(new[] { .2, .26, .175, .4, .17, .55, .24, .6, .245, .63, .245, .72, .175, .72, .175, .67, 0, .67 }).ToArray()); for (int i = 0; i < 6; i++) { double a = i * Math.PI / 3; Join(rook, Box(.09, .09, .09), Math.Cos(a) * .205, .755, Math.Sin(a) * .205); }
            var queen = Lathe(Foot.Concat(new[] { .18, .28, .13, .45, .11, .68, .21, .72, .21, .76, .12, .79, .15, .92, .22, 1.1, .17, 1.08, .1, 1.13, 0, 1.15 }).ToArray()); Join(queen, Ball(.055), 0, 1.18); for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4; Join(queen, Ball(.035), Math.Cos(a) * .205, 1.105, Math.Sin(a) * .205); }
            var king = Lathe(Foot.Concat(new[] { .19, .28, .14, .45, .12, .72, .22, .76, .22, .8, .13, .83, .16, .98, .2, 1.12, .19, 1.15, .08, 1.21, 0, 1.22 }).ToArray()); Join(king, Box(.055, .2, .05), 0, 1.3); Join(king, Box(.16, .055, .05), 0, 1.31); made = new[] { null, pawn, Knight(), bishop, rook, queen, king }; foreach (var m in made) if (m != null) m.Freeze();
        }
        return made[kind];
    }
    public static readonly string[] Kinds = { "Wood", "Metal", "Marble", "Grass" };
    static readonly uint[][] Tones = { new uint[] { 0xE9C48C, 0x5A2F18, 0xE8C795, 0x8A5530, 0x4A2917 }, new uint[] { 0xD9DCE1, 0x4B4F57, 0xC3C8CF, 0x6B727C, 0x2F3237 }, new uint[] { 0xF1EEE8, 0x3A3D42, 0xEDEAE4, 0x6D7B77, 0x3B3F40 }, new uint[] { 0xDCEBB4, 0x35602A, 0xA9CF6B, 0x5D9A3C, 0x4C3A22 } };
    public static Material Paint(int kind, bool white) { var g = new MaterialGroup(); g.Children.Add(new DiffuseMaterial(U.B(Tones[kind][white ? 0 : 1]))); g.Children.Add(new SpecularMaterial(U.B(kind == 1 ? 0xFFFFFFu : kind == 2 ? 0xAAAAAAu : kind == 3 ? 0x222222u : 0x6A6055u), kind == 1 ? 45 : 60)); g.Freeze(); return g; }
    // The top of the board: 64 squares, the frame around them and the letters and numbers on it, 9.2 units wide.
    public static Material Top(int kind, bool letters)
    {
        const double u = 110, f = .6 * u, w = 9.2 * u; var t = Tones[kind]; var v = new DrawingVisual(); var rnd = new Random(7); Action<DrawingContext, Rect, uint, bool> grain = (c, r, tone, along) => { c.DrawRectangle(U.B(tone), null, r); c.PushClip(new RectangleGeometry(r)); if (kind == 0) for (int i = 0; i < 9 + (int)(Math.Max(r.Width, r.Height) / 60); i++) { double q = rnd.NextDouble(), z = 1 + rnd.NextDouble() * 5; var pen = new Pen(U.B(rnd.Next(2) == 0 ? 0x3A1C08u : 0xFFE2B0u, (byte)(10 + rnd.Next(22))), z); double sway = rnd.NextDouble() * 14 - 7; if (along) c.DrawLine(pen, new Point(r.X, r.Y + q * r.Height), new Point(r.Right, r.Y + q * r.Height + sway)); else c.DrawLine(pen, new Point(r.X + q * r.Width, r.Y), new Point(r.X + q * r.Width + sway, r.Bottom)); } else if (kind == 2) for (int i = 0; i < 3; i++) { var a = new Point(r.X + rnd.NextDouble() * r.Width, r.Y); var gm = new StreamGeometry(); using (var x = gm.Open()) { x.BeginFigure(a, false, false); x.BezierTo(new Point(a.X + rnd.Next(-60, 60), r.Y + 35), new Point(a.X + rnd.Next(-60, 60), r.Y + 70), new Point(a.X + rnd.Next(-50, 50), r.Bottom), true, false); } c.DrawGeometry(null, new Pen(U.B(0x777A7C, 60), 1.2), gm); } else if (kind == 3) for (int i = 0; i < 90; i++) { double x = r.X + rnd.NextDouble() * r.Width, y = r.Y + rnd.NextDouble() * r.Height; c.DrawLine(new Pen(U.B(rnd.Next(2) == 0 ? 0x1D4A10u : 0xE4F7A0u, 50), 1), new Point(x, y), new Point(x + rnd.Next(-3, 3), y - 6)); } c.Pop(); };
        using (var c = v.RenderOpen())
        {
            grain(c, new Rect(0, 0, w, f), t[4], true); grain(c, new Rect(0, w - f, w, f), t[4], true); grain(c, new Rect(0, f, f, w - 2 * f), t[4], false); grain(c, new Rect(w - f, f, f, w - 2 * f), t[4], false); for (int s = 0; s < 64; s++) grain(c, new Rect(f + s % 8 * u, f + s / 8 * u, u, u), t[(s / 8 + s % 8) % 2 == 0 ? 2 : 3], s % 3 == 0); c.DrawRectangle(null, new Pen(U.B(t[2], 190), 3), new Rect(f - 7, f - 7, w - 2 * f + 14, w - 2 * f + 14));
            if (letters) for (int i = 0; i < 8; i++) foreach (var x in new[] { new object[] { "ABCDEFGH"[i] + "", f + (i + .5) * u, w - f / 2 + 2, 0.0 }, new object[] { "ABCDEFGH"[i] + "", f + (i + .5) * u, f / 2 - 2, 180.0 }, new object[] { 8 - i + "", f / 2 - 2, f + (i + .5) * u, 0.0 }, new object[] { 8 - i + "", w - f / 2 + 2, f + (i + .5) * u, 180.0 } }) { var ft = new FormattedText((string)x[0], K.En, FlowDirection.LeftToRight, new Typeface(new FontFamily("Georgia"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 36, U.B(t[2]), 1); c.PushTransform(new RotateTransform((double)x[3], (double)x[1], (double)x[2])); c.DrawText(ft, new Point((double)x[1] - ft.Width / 2, (double)x[2] - ft.Height / 2)); c.Pop(); }
        }
        var b = new RenderTargetBitmap((int)w, (int)w, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); var g = new MaterialGroup(); g.Children.Add(new DiffuseMaterial(new ImageBrush(b))); if (kind != 3) g.Children.Add(new SpecularMaterial(U.B(0x2A2622), 40)); g.Freeze(); return g;
    }
    public static Material Edge(int kind) { var m = new DiffuseMaterial(U.B(Tones[kind][4])); m.Freeze(); return m; }
    public static MeshGeometry3D Sides() { var m = Box(9.2, .5, 9.2); m.Freeze(); return m; }
    public static MeshGeometry3D Flat(double x0, double z0, double x1, double z1, double y) { var m = new MeshGeometry3D { Positions = new Point3DCollection(new[] { new Point3D(x0, y, z0), new Point3D(x1, y, z0), new Point3D(x1, y, z1), new Point3D(x0, y, z1) }), TextureCoordinates = new PointCollection(new[] { new Point(0, 0), new Point(1, 0), new Point(1, 1), new Point(0, 1) }), TriangleIndices = new Int32Collection(new[] { 0, 2, 1, 0, 3, 2 }) }; m.Freeze(); return m; }
    // An arrow lying on the board from one square to another.
    public static MeshGeometry3D Arrow(int from, int to) { Point a = new Point(from % 8 - 3.5, from / 8 - 3.5), b = new Point(to % 8 - 3.5, to / 8 - 3.5); var d = b - a; double len = d.Length - .4; d.Normalize(); b = a + d * len; var n = new Vector(-d.Y, d.X); var m = new MeshGeometry3D(); foreach (var p in new[] { a + n * .09, a - n * .09, a + d * (len - .38) - n * .09, a + d * (len - .38) + n * .09, a + d * (len - .38) - n * .24, b, a + d * (len - .38) + n * .24 }) m.Positions.Add(new Point3D(p.X, .02, p.Y)); foreach (var i in new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6 }) m.TriangleIndices.Add(i); m.Freeze(); return m; }
}

class Step { public int From, To, Promote; public string San; }

class ChessWin : MacWin
{
    static readonly string[] Names = { "", "pawn", "knight", "bishop", "rook", "queen", "king" }, Sides_ = { "Human vs. Human", "Human vs. Computer", "Computer vs. Human", "Computer vs. Computer" };
    readonly TextBlock state = U.T("", 13, true); readonly List<Board> past = new List<Board>(); readonly List<Step> steps = new List<Step>(); readonly Random rnd = new Random(); readonly Viewport3D view = new Viewport3D(); readonly PerspectiveCamera eye = new PerspectiveCamera { FieldOfView = 34, UpDirection = new Vector3D(0, 1, 0) }; readonly Model3DGroup board = new Model3DGroup(), marks = new Model3DGroup(); readonly ModelVisual3D men = new ModelVisual3D(); readonly Dictionary<Visual3D, int> at = new Dictionary<Visual3D, int>(); readonly Border log = new Border { Width = 210, Visibility = Visibility.Collapsed }; readonly StackPanel lines = new StackPanel(); readonly Grid stage = new Grid { Focusable = true, Background = Brushes.Transparent };
    Board b = Board.Start(); int sel = -1, cursor = -1, mode, level, boardKind, menKind, number = 1, hintFrom = -1, hintTo; List<int[]> legal; bool thinking, lastMove, letters, speak; double turn, tilt = 52; string over; Material[] paint; object voice; int game;
    bool Machine { get { return mode == 3 || mode == 1 && !b.White || mode == 2 && b.White; } }

    public ChessWin() : base("Chess", "chess.png", 760, 700, 0)
    {
        App.Win = this; Plain(); MinWidth = 520; MinHeight = 460; Func<string, int, int, int> num = (k, d, max) => App.Testing ? d : Math.Max(0, Math.Min(max, Reg.Int(@"HKCU\Software\MacamMac", k, d))); mode = num("chessPlayers", 1, 3); level = num("chessLevel", 2, 4); if (level == 0) level = 1; boardKind = num("chessBoard", 0, 3); menKind = num("chessMen", 0, 3); lastMove = num("chessLast", 1, 1) == 1; letters = num("chessLetters", 1, 1) == 1; speak = num("chessSpeak", 0, 1) == 1;
        var bar = new StackPanel { Orientation = Orientation.Horizontal }; Button more = null; more = Tool(0xE712, "Game", () => K.Drop(more, Menu_()), 13); bar.Children.Add(Tool(0xE7A7, "Take Back Move (Ctrl+Z)", Undo, 13)); bar.Children.Add(Tool(0xEA80, "Show Hint (Ctrl+H)", Hint, 13)); bar.Children.Add(Tool(0xE8FD, "Game Log (Ctrl+L)", Log_, 13)); bar.Children.Add(more); var caps = Caps(bar); caps.HorizontalAlignment = HorizontalAlignment.Right; caps.Margin = new Thickness(0, 8, 10, 6); TopBar.Children.Add(caps); state.HorizontalAlignment = HorizontalAlignment.Center; state.IsHitTestVisible = false; state.Margin = new Thickness(90, 0, 160, 0); TopBar.Children.Add(state); AutomationProperties.SetLiveSetting(state, AutomationLiveSetting.Polite);
        stage.Children.Add(new Border { Background = new RadialGradientBrush(U.C(0x6E7076), U.C(0x2B2C30)) { Center = new Point(.5, .4), GradientOrigin = new Point(.5, .35), RadiusX = .8, RadiusY = .8 }, CornerRadius = new CornerRadius(12) }); view.Camera = eye; view.ClipToBounds = true; stage.Children.Add(view); var lights = new Model3DGroup(); lights.Children.Add(new AmbientLight(U.C(0x5C5C60))); lights.Children.Add(new DirectionalLight(U.C(0xC8C2B8), new Vector3D(-.5, -1, -.45))); lights.Children.Add(new DirectionalLight(U.C(0x4A4E58), new Vector3D(.8, -.5, .3))); view.Children.Add(new ModelVisual3D { Content = lights }); view.Children.Add(new ModelVisual3D { Content = board }); view.Children.Add(new ModelVisual3D { Content = marks }); view.Children.Add(men);
        AutomationProperties.SetName(stage, "Chess board. Arrow keys choose a square, Enter plays."); var hold = new DockPanel { Margin = new Thickness(8, 2, 8, 8) }; var sv = new ScrollViewer { Style = (Style)U.Res["Over"], Content = lines }; var lp = new DockPanel { Margin = new Thickness(14, 2, 6, 0) }; var lh = U.T("Game Log", 13, true); lh.Margin = new Thickness(0, 0, 0, 8); DockPanel.SetDock(lh, System.Windows.Controls.Dock.Top); lp.Children.Add(lh); lp.Children.Add(sv); log.Child = lp; DockPanel.SetDock(log, System.Windows.Controls.Dock.Right); hold.Children.Add(log); hold.Children.Add(stage); LeftSide.Children.Add(hold); stage.SizeChanged += (s, e) => Look(); Mouse_(); Keys_(); Closed += (s, e) => game++; Style_(); Look(); Draw(); if (!App.Testing) Loaded += (s, e) => { stage.Focus(); Go_(); };
    }
    void Keep(string k, int v) { if (!App.Testing) Reg.Set(@"HKCU\Software\MacamMac", k, v); }
    ContextMenu Menu_()
    {
        var pl = K.Menu(Sides_.Select((t, i) => (object)K.Item(t, () => { mode = i; Keep("chessPlayers", i); New(); }, null, mode == i)).ToArray()); var m = new ContextMenu(); foreach (var x in new object[] { K.Item("New Game", New, "Ctrl+N"), K.Item("Open Game…", Open_, "Ctrl+O"), K.Item("Save Game…", Save_, "Ctrl+S", false, steps.Count > 0), new Separator() }) m.Items.Add(x); var players = K.Item("Players", () => { }); while (pl.Items.Count > 0) { var i = pl.Items[0]; pl.Items.RemoveAt(0); players.Items.Add(i); } m.Items.Add(players);
        foreach (var x in new object[] { new Separator(), K.Item("Take Back Move", Undo, "Ctrl+Z", false, past.Count > 0), K.Item("Show Hint", Hint, "Ctrl+H", false, over == null), K.Item("Show Last Move", () => { lastMove = !lastMove; Keep("chessLast", lastMove ? 1 : 0); Draw(); }, null, lastMove), K.Item("Game Log", Log_, "Ctrl+L", log.Visibility == Visibility.Visible), K.Item("Turn the Board Around", () => { turn = turn == 180 ? 0 : 180; Look(); }), K.Item("Reset the View", () => { turn = mode == 2 ? 180 : 0; tilt = 52; Look(); }), new Separator(), K.Item("Settings…", Set_, "Ctrl+,") }) m.Items.Add(x); return m;
    }
    void Set_()
    {
        var speed = U.Range(1, 4, level, v => { level = (int)Math.Round(v); Keep("chessLevel", level); }, true, 170); Ask("Chess Settings", "", "Done", () => { }, U.Group(U.Popup("Board", Wood.Kinds, boardKind, i => { boardKind = i; Keep("chessBoard", i); Style_(); Draw(); }), U.Popup("Pieces", Wood.Kinds, menKind, i => { menKind = i; Keep("chessMen", i); Style_(); Draw(); }), U.Row("Computer Plays", speed, "Left is faster, right is stronger."), U.Row("Letters and Numbers", U.Switch(letters, v => { letters = v; Keep("chessLetters", v ? 1 : 0); Style_(); })), U.Row("Show Last Move", U.Switch(lastMove, v => { lastMove = v; Keep("chessLast", v ? 1 : 0); Draw(); })), U.Row("Speak Computer Moves", U.Switch(speak, v => { speak = v; Keep("chessSpeak", v ? 1 : 0); }))), null, null, 420);
    }
    void Say(string t) { if (!speak || App.Testing) return; try { if (voice == null) voice = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice")); voice.GetType().InvokeMember("Speak", System.Reflection.BindingFlags.InvokeMethod, null, voice, new object[] { t, 1 }); } catch (Exception e) { App.Log(e); speak = false; } }
    void Style_() { paint = new[] { Wood.Paint(menKind, true), Wood.Paint(menKind, false) }; board.Children.Clear(); board.Children.Add(new GeometryModel3D(Wood.Flat(-4.6, -4.6, 4.6, 4.6, 0), Wood.Top(boardKind, letters))); board.Children.Add(new GeometryModel3D(Wood.Sides(), Wood.Edge(boardKind)) { Transform = new TranslateTransform3D(0, -.255, 0) }); }
    // The camera goes around the middle of the board; the distance follows the shape of the window.
    void Look() { double w = Math.Max(1, stage.ActualWidth), h = Math.Max(1, stage.ActualHeight), a = turn * Math.PI / 180, t = tilt * Math.PI / 180, d = 18.2; var p = new Point3D(Math.Sin(a) * Math.Cos(t) * d, Math.Sin(t) * d, Math.Cos(a) * Math.Cos(t) * d); eye.FieldOfView = Math.Min(70, w >= h ? 2 * Math.Atan(Math.Tan(17 * Math.PI / 180) * w / h) * 180 / Math.PI * .92 : 34); eye.Position = p; eye.LookDirection = new Point3D(Math.Sin(a) * .55, -.15, Math.Cos(a) * .55) - p; }
    // The place on the board under a point of the window.
    Point? Under(Point m) { double w = stage.ActualWidth, h = stage.ActualHeight; if (w < 1 || h < 1) return null; var f = eye.LookDirection; f.Normalize(); var r = Vector3D.CrossProduct(f, new Vector3D(0, 1, 0)); r.Normalize(); var u = Vector3D.CrossProduct(r, f); double k = Math.Tan(eye.FieldOfView * Math.PI / 360); var d = f + r * ((m.X / w * 2 - 1) * k) + u * ((1 - m.Y / h * 2) * k * h / w); if (d.Y > -1e-6) return null; double t = -eye.Position.Y / d.Y; return new Point(eye.Position.X + d.X * t, eye.Position.Z + d.Z * t); }
    static int Square(Point? p) { if (p == null) return -1; int c = (int)Math.Floor(p.Value.X + 4), r = (int)Math.Floor(p.Value.Y + 4); return c < 0 || r < 0 || c > 7 || r > 7 ? -1 : r * 8 + c; }
    int Hit(Point m) { var h = VisualTreeHelper.HitTest(view, m); int s; return h != null && h.VisualHit is Visual3D && at.TryGetValue((Visual3D)h.VisualHit, out s) ? s : Square(Under(m)); }
    int Aim(Point m) { int h = Hit(m); return sel >= 0 && legal.Any(x => x[0] == sel && x[1] == h) ? h : Square(Under(m)); }
    void Mouse_()
    {
        Point down = new Point(); int held = -1; bool moved = false, spin = false, was = false; double t0 = 0, l0 = 0;
        stage.MouseLeftButtonDown += (s, e) => { stage.Focus(); cursor = -1; down = e.GetPosition(stage); moved = false; int q = Aim(down), h = Hit(down); held = -1; spin = q < 0 && h < 0; t0 = turn; l0 = tilt; if (!spin && !thinking && !Machine && over == null) { if (sel >= 0 && legal.Any(x => x[0] == sel && x[1] == q)) held = sel; else { was = h == sel; Pick(h); held = sel; } } stage.CaptureMouse(); e.Handled = true; };
        stage.MouseRightButtonDown += (s, e) => { down = e.GetPosition(stage); spin = true; t0 = turn; l0 = tilt; stage.CaptureMouse(); };
        stage.MouseMove += (s, e) => { if (!stage.IsMouseCaptured) return; var p = e.GetPosition(stage); if ((p - down).Length > 5) moved = true; if (!moved) return; if (spin) { turn = t0 - (p.X - down.X) * .4; tilt = Math.Max(20, Math.Min(88, l0 + (p.Y - down.Y) * .25)); Look(); } else if (held >= 0) { var u = Under(p); var v = at.Where(x => x.Value == held).Select(x => x.Key).FirstOrDefault() as ModelVisual3D; if (u != null && v != null) Put(v, b.Sq[held], u.Value.X, u.Value.Y, .35); } };
        stage.MouseLeftButtonUp += (s, e) => { if (!stage.IsMouseCaptured) return; stage.ReleaseMouseCapture(); if (spin || held < 0) { spin = false; return; } int q = moved ? Square(Under(e.GetPosition(stage))) : Aim(e.GetPosition(stage)); if (sel >= 0 && legal.Any(x => x[0] == sel && x[1] == q)) { Move(sel, q); return; } if (moved) sel = -1; else if (was) sel = -1; Draw(); }; stage.MouseRightButtonUp += (s, e) => { stage.ReleaseMouseCapture(); spin = false; e.Handled = true; };
    }
    void Keys_()
    {
        PreviewKeyDown += (s, e) => { bool c = Keyboard.Modifiers == ModifierKeys.Control; e.Handled = true; if (c && e.Key == Key.Z) Undo(); else if (c && e.Key == Key.N) New(); else if (c && e.Key == Key.H) Hint(); else if (c && e.Key == Key.L) Log_(); else if (c && e.Key == Key.S) { if (steps.Count > 0) Save_(); } else if (c && e.Key == Key.O) Open_(); else if (c && e.Key == Key.OemComma) Set_(); else e.Handled = false; };
        stage.KeyDown += (s, e) => { int dx = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : 0, dy = e.Key == Key.Up ? -1 : e.Key == Key.Down ? 1 : 0; if (dx != 0 || dy != 0) { if (Math.Cos(turn * Math.PI / 180) < 0) { dx = -dx; dy = -dy; } if (cursor < 0) cursor = 52; else cursor = Math.Max(0, Math.Min(7, cursor / 8 + dy)) * 8 + Math.Max(0, Math.Min(7, cursor % 8 + dx)); AutomationProperties.SetName(stage, Name_(cursor)); Draw(); e.Handled = true; } else if ((e.Key == Key.Enter || e.Key == Key.Space) && cursor >= 0) { Click(cursor); e.Handled = true; } else if (e.Key == Key.Escape && sel >= 0) { sel = -1; Draw(); e.Handled = true; } };
    }
    string Name_(int s) { int p = b.Sq[s]; return At(s) + (p == 0 ? "" : " " + (p > 0 ? "white " : "black ") + Names[Math.Abs(p)]); }
    void Pick(int s) { sel = s >= 0 && b.Sq[s] != 0 && (b.Sq[s] > 0) == b.White ? s : -1; Draw(); }
    void Click(int s) { if (thinking || Machine || over != null) return; if (sel >= 0 && legal.Any(m => m[0] == sel && m[1] == s)) Move(sel, s); else Pick(s); }
    void New() { game++; thinking = false; b = Board.Start(); past.Clear(); steps.Clear(); sel = -1; number++; turn = mode == 2 ? 180 : 0; Look(); Draw(); Go_(); }
    void Undo() { if (thinking || past.Count == 0 || mode == 3) return; int n = (mode == 1 || mode == 2) && !Machine && past.Count >= 2 ? 2 : 1; b = past[past.Count - n]; past.RemoveRange(past.Count - n, n); steps.RemoveRange(steps.Count - n, n); sel = -1; Draw(); Go_(); }
    void Hint() { if (thinking || over != null) return; if (App.Testing) { var h = b.Best(rnd, 1); hintFrom = h[0]; hintTo = h[1]; Draw(); return; } thinking = true; Title_(); var c = b.Copy(); int g = game; U.Async(() => c.Best(rnd, Math.Max(2, level)), m => { if (g != game) return; thinking = false; if (m != null) { hintFrom = m[0]; hintTo = m[1]; } Draw(); }, e => { thinking = false; App.Log(e); Draw(); }); }
    void Move(int from, int to)
    {
        if (Math.Abs(b.Sq[from]) == 1 && (to < 8 || to >= 56) && !App.Testing) { int pick = 0; var names = new[] { "Queen", "Rook", "Bishop", "Knight" }; Draw(); Ask("Promote the Pawn", "Choose the piece the pawn becomes.", "OK", () => { Do(from, to, 5 - pick); Go_(); }, U.Popup("Piece", names, 0, i => pick = i)); return; }
        Do(from, to, 5); Go_();
    }
    void Do(int from, int to, int promote) { steps.Add(new Step { From = from, To = to, Promote = promote, San = b.San(from, to, promote) }); past.Add(b.Copy()); b.Play(from, to, promote); sel = -1; Draw(); }
    // The computer plays when it is its turn. A new game or a closed window makes an old answer worthless.
    void Go_()
    {
        if (!Machine || over != null || App.Testing || thinking) return; thinking = true; Title_(); var copy = b.Copy(); int g = game, l = level; U.Async(() => { var t = DateTime.UtcNow; var m = copy.Best(rnd, l); var left = 450 - (DateTime.UtcNow - t).TotalMilliseconds; if (left > 0) System.Threading.Thread.Sleep((int)left); return m; }, m => { if (g != game) return; thinking = false; if (m != null) { var say = Names[Math.Abs(b.Sq[m[0]])] + " " + At(m[0]) + " to " + At(m[1]); Do(m[0], m[1], 5); Say(say); } Go_(); }, e => { thinking = false; App.Log(e); Draw(); });
    }
    void Put(ModelVisual3D v, int p, double x, double z, double y) { var t = new Transform3DGroup(); if (Math.Abs(p) == 2) t.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), p > 0 ? -62 : 118))); t.Children.Add(new ScaleTransform3D(1.12, 1.12, 1.12)); t.Children.Add(new TranslateTransform3D(x, y, z)); v.Transform = t; }
    static Material Glow(uint c, byte a) { var g = new MaterialGroup(); g.Children.Add(new DiffuseMaterial(U.B(c, a))); g.Children.Add(new EmissiveMaterial(U.B(c, (byte)(a / 3)))); g.Freeze(); return g; }
    void Draw()
    {
        legal = b.Legal(); int check = b.InCheck(b.White) ? b.King(b.White) : -1; var key = b.Same(); over = legal.Count == 0 ? check >= 0 ? (b.White ? "Black" : "White") + " Wins" : "Stalemate" : b.Bare() ? "Draw: too few pieces left" : b.Quiet >= 100 ? "Draw: 50 moves" : past.Count(x => x.Same() == key) >= 2 ? "Draw: same position three times" : null;
        men.Children.Clear(); at.Clear(); for (int s = 0; s < 64; s++) if (b.Sq[s] != 0) { var m = new ModelVisual3D { Content = new GeometryModel3D(Wood.Shape(Math.Abs(b.Sq[s])), paint[b.Sq[s] > 0 ? 0 : 1]) { BackMaterial = paint[b.Sq[s] > 0 ? 0 : 1] } }; Put(m, b.Sq[s], s % 8 - 3.5, s / 8 - 3.5, s == sel ? .12 : 0); men.Children.Add(m); at[m] = s; }
        marks.Children.Clear(); Action<int, uint, byte, double> tile = (s, c, a, w) => marks.Children.Add(new GeometryModel3D(Wood.Flat(s % 8 - 3.5 - w, s / 8 - 3.5 - w, s % 8 - 3.5 + w, s / 8 - 3.5 + w, .01), Glow(c, a))); Action<int, int, uint> arrow = (f, t, c) => { var gm = Glow(c, 190); marks.Children.Add(new GeometryModel3D(Wood.Arrow(f, t), gm) { BackMaterial = gm }); }; if (check >= 0) tile(check, 0xFF3B30, 170, .5); if (sel >= 0) { tile(sel, 0x2E9BFF, 150, .5); foreach (var m in legal.Where(m => m[0] == sel)) tile(m[1], 0x34C759, 130, b.Sq[m[1]] != 0 ? .5 : .2); } if (cursor >= 0 && cursor != sel) tile(cursor, 0xFFD60A, 120, .5); if (hintFrom >= 0) { arrow(hintFrom, hintTo, 0x2E9BFF); hintFrom = -1; } else if (lastMove && steps.Count > 0 && sel < 0) { var l = steps[steps.Count - 1]; arrow(l.From, l.To, 0xFF9500); } Title_(); Lines();
    }
    void Title_() { state.Text = "Game " + number + ": " + new[] { "Human – Human", "Human – Computer", "Computer – Human", "Computer – Computer" }[mode] + "   (" + (over ?? (thinking ? "Thinking…" : (b.White ? "White" : "Black") + " to Move" + (b.InCheck(b.White) ? ", Check" : ""))) + ")"; }
    void Log_() { log.Visibility = log.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; Lines(); }
    void Lines() { if (log.Visibility != Visibility.Visible) return; lines.Children.Clear(); for (int i = 0; i < steps.Count; i += 2) { var g = new Grid { Height = 24 }; foreach (var w in new[] { 34, 78, 78 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) }); var n = U.T(i / 2 + 1 + ".", 12.5, false, "Text2"); g.Children.Add(n); for (int j = 0; j < 2 && i + j < steps.Count; j++) { var t = U.T(steps[i + j].San, 12.5, true); Grid.SetColumn(t, j + 1); g.Children.Add(t); } lines.Children.Add(g); } if (lines.Parent is ScrollViewer) ((ScrollViewer)lines.Parent).ScrollToEnd(); }
    static string At(int s) { return "abcdefgh"[s % 8] + (8 - s / 8).ToString(); }

    // ---- Games as PGN, which every other chess program reads too ----
    string Pgn() { var t = new StringBuilder("[Event \"Chess\"]\r\n[Date \"" + DateTime.Now.ToString("yyyy.MM.dd", K.En) + "\"]\r\n"); string res = over == null ? "*" : over.StartsWith("White") ? "1-0" : over.StartsWith("Black") ? "0-1" : "1/2-1/2"; t.Append("[Result \"" + res + "\"]\r\n\r\n"); for (int i = 0; i < steps.Count; i++) t.Append((i % 2 == 0 ? i / 2 + 1 + ". " : "") + steps[i].San + " "); return t + res + "\r\n"; }
    bool Read(string pgn)
    {
        var nb = Board.Start(); var np = new List<Board>(); var ns = new List<Step>(); pgn = Regex.Replace(Regex.Replace(pgn, @"^\s*\[.*?\]\s*$", "", RegexOptions.Multiline), @"\{[^}]*\}|;[^\n]*|\$\d+", " "); foreach (var w in Regex.Split(pgn, @"\s+")) { var t = Regex.Replace(w, @"^\d+\.+", "").TrimEnd('!', '?', '+', '#').Replace('0', 'O'); if (t == "" || t == "*" || Regex.IsMatch(w, "^(1-0|0-1|1/2-1/2)$")) continue; Step hit = null; foreach (var m in nb.Legal()) { bool up = Math.Abs(nb.Sq[m[0]]) == 1 && (m[1] < 8 || m[1] >= 56); foreach (var p in up ? new[] { 5, 4, 3, 2 } : new[] { 5 }) { var san = nb.San(m[0], m[1], p); if (san.TrimEnd('+', '#') == t) hit = new Step { From = m[0], To = m[1], Promote = p, San = san }; } } if (hit == null) return false; np.Add(nb.Copy()); ns.Add(hit); nb.Play(hit.From, hit.To, hit.Promote); }
        if (ns.Count == 0) return false; game++; thinking = false; b = nb; past.Clear(); past.AddRange(np); steps.Clear(); steps.AddRange(ns); sel = -1; Draw(); return true;
    }
    void Save_() { var d = new Microsoft.Win32.SaveFileDialog { Filter = "Chess game (*.pgn)|*.pgn", FileName = "Game " + number + ".pgn" }; if (d.ShowDialog(this) == true) U.Try(() => File.WriteAllText(d.FileName, Pgn())); }
    void Open_() { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Chess game (*.pgn)|*.pgn" }; if (d.ShowDialog(this) == true) U.Try(() => { if (new FileInfo(d.FileName).Length > 1 << 20 || !Read(File.ReadAllText(d.FileName))) Tell("This game can't be opened", "The file has a move that isn't possible, or no moves."); else Go_(); }); }

    public void Check(string dir)
    {
        K.Must(Board.Start().Legal().Count == 20, "20 first moves"); var m = Board.Start(); m.Play(53, 45); m.Play(12, 28); m.Play(54, 38); m.Play(3, 39); K.Must(m.Legal().Count == 0 && m.InCheck(true), "fool's mate");
        var c = Board.Start(); foreach (var s in new[] { 57, 58, 59, 61, 62 }) c.Sq[s] = 0; K.Must(c.Legal().Any(x => x[0] == 60 && x[1] == 62) && c.Legal().Any(x => x[0] == 60 && x[1] == 58), "castling"); c.Play(60, 62); K.Must(c.Sq[61] == 4 && c.Sq[63] == 0, "rook moves");
        var ep = Board.Start(); ep.Play(52, 36); ep.Play(8, 16); ep.Play(36, 28); ep.Play(11, 27); K.Must(ep.Pass == 19 && ep.San(28, 19) == "exd6" && ep.Legal().Any(x => x[0] == 28 && x[1] == 19), "en passant"); ep.Play(28, 19); K.Must(ep.Sq[27] == 0 && ep.Sq[19] == 1, "en passant takes the pawn"); var bare = new Board(); bare.Sq[4] = -6; bare.Sq[60] = 6; bare.Sq[59] = 3; K.Must(bare.Bare(), "bare kings");
        var mate = Board.Start(); mate.Play(53, 45); mate.Play(12, 28); mate.Play(54, 38); var bm = mate.Best(new Random(1), 1); K.Must(bm[0] == 3 && bm[1] == 39, "finds mate in one"); var clock = System.Diagnostics.Stopwatch.StartNew(); K.Must(Board.Start().Best(new Random(1), 2) != null && clock.ElapsedMilliseconds < 1600, "computer moves in time");
        App.Shot(dir + "/chess.png"); foreach (var q in new[] { new[] { 52, 36 }, new[] { 12, 28 }, new[] { 62, 45 }, new[] { 1, 18 }, new[] { 61, 25 } }) Do(q[0], q[1], 5); K.Must(steps[4].San == "Bb5" && steps[2].San == "Nf3", "notation"); var text = Pgn(); New(); K.Must(Read(text) && steps.Count == 5 && b.Sq[25] == 3, "PGN there and back"); Look(); foreach (var s in new[] { 0, 7, 27, 36, 63 }) { var p = view.Children[0].TransformToAncestor(view).Transform(new Point3D(s % 8 - 3.5, 0, s / 8 - 3.5)); K.Must(Square(Under(p)) == s, "mouse finds square " + At(s)); } Log_(); App.Shot(dir + "/chess-play.png"); b.White = true; Pick(45); Log_(); App.Shot(dir + "/chess-pick.png"); boardKind = 2; menKind = 1; Style_(); turn = 30; tilt = 35; Look(); sel = -1; Draw(); App.Shot(dir + "/chess-marble.png"); Set_(); App.Shot(dir + "/chess-settings.png"); Dismiss(); boardKind = menKind = 0; Style_(); New();
        for (int i = 0; i < 2; i++) { Do(62, 45, 5); Do(1, 18, 5); Do(45, 62, 5); Do(18, 1, 5); } K.Must(over != null && over.Contains("three"), "same position three times: " + over);
    }
}
