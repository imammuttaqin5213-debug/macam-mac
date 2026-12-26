// Finds a face and tells whether it is a known one, with Windows' own machine learning and two models:
// YuNet (the place of the eyes, nose and mouth) and AuraFace (512 numbers that are alike for the same person). All on this PC.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Windows.AI.MachineLearning;

// Points are in pixels of the picture: the eye at the left of the picture, the other eye, nose, the two mouth corners.
class Face
{
    public double X, Y, W, H, Score, Light = .5; public double[] P = new double[10];
    // Where the head looks, from -1 to 1: left to right as the picture shows it, and up to down.
    public double Turn { get { double a = P[4] - P[0], b = P[2] - P[4]; return Math.Max(-1, Math.Min(1, (a - b) / Math.Max(1, a + b))); } }
    public double Nod { get { double e = (P[1] + P[3]) / 2, m = (P[7] + P[9]) / 2; return Math.Max(-1, Math.Min(1, ((P[5] - e) / Math.Max(1, m - e) - .53) * 2.5)); } }
}

class FaceEngine
{
    // Measured with a laptop camera in a dark room, several pictures joined: the owner mostly .52 to .75, a brother or sister .22 to .33.
    public const double Same = .5;
    const int N = 640; readonly LearningModelSession find, know; readonly float[] input = new float[3 * N * N];
    public FaceEngine(string dir)
    {
        var d = new LearningModelDevice(LearningModelDeviceKind.Cpu); find = new LearningModelSession(LearningModel.LoadFromFilePath(Path.Combine(dir, "yunet.onnx")), d); know = new LearningModelSession(LearningModel.LoadFromFilePath(Path.Combine(dir, "auraface.onnx")), d);
    }
    // The first use of a model is slow: this gets it over with.
    public void Warm() { var px = new byte[160 * 160 * 4]; Find(px, 160, 160); Know(px, 160, 160, new Face { P = (double[])Spot.Clone() }); }
    // The largest face in a BGRA picture, or null.
    public Face Find(byte[] px, int w, int h)
    {
        double k = Math.Max(w, h) / (double)N; int n = N * N; Array.Clear(input, 0, input.Length);
        for (int y = 0; y < Math.Min(N, (int)(h / k)); y++) for (int x = 0; x < Math.Min(N, (int)(w / k)); x++) { int s = ((int)(y * k) * w + (int)(x * k)) * 4, t = y * N + x; input[t] = px[s]; input[n + t] = px[s + 1]; input[2 * n + t] = px[s + 2]; }
        var got = Run(find, new long[] { 1, 3, N, N }, input); Face best = null;
        foreach (int st in new[] { 8, 16, 32 })
        {
            float[] cls = got["cls_" + st], obj = got["obj_" + st], box = got["bbox_" + st], kps = got["kps_" + st]; int cols = N / st;
            for (int i = 0; i < cls.Length; i++)
            {
                double sc = Math.Sqrt(Math.Max(0, Math.Min(1, cls[i])) * Math.Max(0, Math.Min(1, obj[i]))); if (sc < .6) continue;
                int c = i % cols, r = i / cols; var f = new Face { Score = sc, W = Math.Exp(box[i * 4 + 2]) * st * k, H = Math.Exp(box[i * 4 + 3]) * st * k }; if (best != null && f.W * f.H * sc <= best.W * best.H * best.Score) continue;
                f.X = (c + box[i * 4]) * st * k - f.W / 2; f.Y = (r + box[i * 4 + 1]) * st * k - f.H / 2; for (int j = 0; j < 5; j++) { f.P[j * 2] = (kps[i * 10 + j * 2] + c) * st * k; f.P[j * 2 + 1] = (kps[i * 10 + j * 2 + 1] + r) * st * k; } best = f;
            }
        }
        return best;
    }
    // Everything is let go at once: the garbage collector doesn't see how much memory these hold.
    static Dictionary<string, float[]> Run(LearningModelSession s, long[] shape, float[] data)
    {
        using (var x = TensorFloat.CreateFromArray(shape, data)) { var b = new LearningModelBinding(s); b.Bind(s.Model.InputFeatures[0].Name, x); var o = s.Evaluate(b, "").Outputs.ToDictionary(z => z.Key, z => (TensorFloat)z.Value); var r = o.ToDictionary(z => z.Key, z => All(z.Value.GetAsVectorView())); foreach (var z in o.Values) z.Dispose(); b.Clear(); return r; }
    }
    static float[] All(IReadOnlyList<float> v) { var a = new float[v.Count]; int i = 0; foreach (var x in v) a[i++] = x; return a; }

    static readonly double[] Spot = { 38.2946, 51.6963, 73.5318, 51.5014, 56.0252, 71.7366, 41.5493, 92.3655, 70.7299, 92.2041 };
    // The face turned upright and brought to size, then its 512 numbers with length 1.
    public float[] Know(byte[] px, int w, int h, Face f)
    {
        // Least squares for x' = a x - b y + c, y' = b x + a y + d, from the model's spots to the picture.
        double mx = 0, my = 0, ux = 0, uy = 0; for (int i = 0; i < 5; i++) { mx += Spot[i * 2] / 5; my += Spot[i * 2 + 1] / 5; ux += f.P[i * 2] / 5; uy += f.P[i * 2 + 1] / 5; }
        double a = 0, b = 0, q = 0; for (int i = 0; i < 5; i++) { double x = Spot[i * 2] - mx, y = Spot[i * 2 + 1] - my, u = f.P[i * 2] - ux, v = f.P[i * 2 + 1] - uy; a += x * u + y * v; b += x * v - y * u; q += x * x + y * y; } a /= q; b /= q;
        const int M = 112; var t = new float[3 * M * M]; for (int i = 0; i < t.Length; i++) t[i] = -1; for (int y = 0; y < M; y++) for (int x = 0; x < M; x++)
        {
            double sx = a * (x - mx) - b * (y - my) + ux, sy = b * (x - mx) + a * (y - my) + uy; int x0 = (int)Math.Floor(sx), y0 = (int)Math.Floor(sy); if (x0 < 0 || y0 < 0 || x0 + 1 >= w || y0 + 1 >= h) continue; double fx = sx - x0, fy = sy - y0; int p = (y0 * w + x0) * 4, l = w * 4;
            for (int c = 0; c < 3; c++) t[c * M * M + y * M + x] = -1 + 1 / 127.5f * (float)((px[p + 2 - c] * (1 - fx) + px[p + 6 - c] * fx) * (1 - fy) + (px[p + l + 2 - c] * (1 - fx) + px[p + l + 6 - c] * fx) * fy);
        }
        var r = Run(know, new long[] { 1, 3, M, M }, t).Values.First(); return One(r);
    }
    // How light the face is, from 0 to 1; without one, the middle of the picture, where it should be.
    public static double Middle(byte[] px, int w, int h, Face f = null)
    {
        int x0 = w * 3 / 10, x1 = w * 7 / 10, y0 = h / 5, y1 = h * 4 / 5; if (f != null) { x0 = Math.Max(0, (int)(f.X + f.W * .2)); x1 = Math.Min(w, (int)(f.X + f.W * .8)); y0 = Math.Max(0, (int)(f.Y + f.H * .2)); y1 = Math.Min(h, (int)(f.Y + f.H * .85)); }
        double sum = 0; int n = 0; for (int y = y0; y < y1; y += 6) for (int x = x0; x < x1; x += 6) { int i = (y * w + x) * 4; sum += px[i] * .11 + px[i + 1] * .59 + px[i + 2] * .3; n++; } return sum / Math.Max(1, n) / 255;
    }
    // Local contrast: each part of the picture gets the light it needs, as in CLAHE.
    public static void Even(byte[] px, int w, int h, double clip = 4)
    {
        const int T = 8; var map = new float[T * T][]; for (int ty = 0; ty < T; ty++) for (int tx = 0; tx < T; tx++)
        {
            var c = new double[256]; int n = 0; for (int y = ty * h / T; y < (ty + 1) * h / T; y += 2) for (int x = tx * w / T; x < (tx + 1) * w / T; x += 2) { int i = (y * w + x) * 4; c[(px[i] * 29 + px[i + 1] * 150 + px[i + 2] * 77) >> 8]++; n++; }
            double top = clip * n / 256, more = 0; for (int i = 0; i < 256; i++) if (c[i] > top) { more += c[i] - top; c[i] = top; } var m = map[ty * T + tx] = new float[256]; double sum = 0; for (int i = 0; i < 256; i++) { sum += c[i] + more / 256; m[i] = (float)(sum / n * 255); }
        }
        System.Threading.Tasks.Parallel.For(0, h, y => { double gy = Math.Max(0, Math.Min(T - 1.001, (y + .5) * T / h - .5)); int y0 = (int)gy; float fy = (float)(gy - y0); for (int x = 0; x < w; x++) { double gx = Math.Max(0, Math.Min(T - 1.001, (x + .5) * T / w - .5)); int x0 = (int)gx, i = (y * w + x) * 4; float fx = (float)(gx - x0); int l = (px[i] * 29 + px[i + 1] * 150 + px[i + 2] * 77) >> 8; float v = (map[y0 * T + x0][l] * (1 - fx) + map[y0 * T + x0 + 1][l] * fx) * (1 - fy) + (map[(y0 + 1) * T + x0][l] * (1 - fx) + map[(y0 + 1) * T + x0 + 1][l] * fx) * fy, g = v / Math.Max(1, l); for (int c = 0; c < 3; c++) px[i + c] = (byte)Math.Min(255, px[i + c] * g); } });
    }
    static float[] One(float[] r) { double len = Math.Sqrt(r.Sum(z => (double)z * z)); return r.Select(z => (float)(z / len)).ToArray(); }
    // Several pictures of one face as one: what is noise in each of them falls away.
    public static float[] Mean(IEnumerable<float[]> l) { var m = new float[l.First().Length]; foreach (var v in l) for (int i = 0; i < m.Length; i++) m[i] += v[i]; return One(m); }
    public static double Like(float[] a, float[] b) { double s = 0; for (int i = 0; i < a.Length; i++) s += a[i] * b[i]; return s; }
}
