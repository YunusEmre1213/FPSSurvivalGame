// Bozulma - yol agi verisi. Zemin boyama (yol + kenar camuru), orman (yolda agac yok) ve yol kenari esyalari bunu kullanir.
// Mevcut yollar (baslangic->KN-7->yuva cakil yol, baslangic->koyler ve baslangic->gol toprak yollar) terrain'de boyali durur;
// burada sadece yeni toprak yollar tanimlidir.
using System.Collections.Generic;
using UnityEngine;

public static class RoadNetwork
{
    public class Road
    {
        public string name; public Vector2[] points; public float width; public bool powerLine;
        public List<Vector3> samples;   // ~2 m aralikli merkez cizgisi (y = 0)
        public float length;
    }

    // Noktalar dunya (x, z). Ilk/son nokta baglandigi yere oturur, aradakilere hafif kivrim eklenir.
    public static readonly Road[] Roads =
    {
        new Road { name = "Kilise Yolu", width = 3.8f, powerLine = true, points = new[] {
            new Vector2(12f, 70f), new Vector2(-28f, 102f), new Vector2(-88f, 146f), new Vector2(-150f, 188f), new Vector2(-196f, 192f), new Vector2(-209f, 180f) } },
        new Road { name = "Mezarlik Yolu", width = 3.4f, powerLine = false, points = new[] {
            new Vector2(-118f, 167f), new Vector2(-140f, 102f), new Vector2(-152f, 22f), new Vector2(-142f, -48f), new Vector2(-119f, -96f) } },
        new Road { name = "Guney Yolu", width = 3.6f, powerLine = true, points = new[] {
            new Vector2(-119f, -96f), new Vector2(-80f, -122f), new Vector2(-20f, -166f), new Vector2(60f, -172f), new Vector2(128f, -150f), new Vector2(170f, -108f), new Vector2(188f, -86f) } },
    };

    static bool built;
    static readonly Dictionary<long, List<(Vector3 a, Vector3 b, Road r)>> grid = new Dictionary<long, List<(Vector3, Vector3, Road)>>();
    const float Cell = 16f;
    static long K(int x, int z) => ((long)x << 32) ^ (uint)z;

    public static void Build()
    {
        if (built) return;
        grid.Clear();
        foreach (var r in Roads)
        {
            r.samples = new List<Vector3>();
            var pts = r.points;
            // toplam uzunluk (kivrim zarfi icin)
            float total = 0f; for (int i = 1; i < pts.Length; i++) total += Vector2.Distance(pts[i - 1], pts[i]);
            float acc = 0f;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 p0 = pts[Mathf.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(i + 2, pts.Length - 1)];
                float segLen = Vector2.Distance(p1, p2); int n = Mathf.Max(2, Mathf.CeilToInt(segLen / 2f));
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n;
                    Vector2 c = CatmullRom(p0, p1, p2, p3, t);
                    Vector2 tan = (CatmullRom(p0, p1, p2, p3, Mathf.Min(1f, t + 0.01f)) - CatmullRom(p0, p1, p2, p3, Mathf.Max(0f, t - 0.01f))).normalized;
                    float s = acc + segLen * t;
                    float env = Mathf.Sin(Mathf.Clamp01(s / total) * Mathf.PI);
                    float wob = (Mathf.PerlinNoise(s / 55f + r.name.Length * 3.1f, 0.5f) - 0.5f) * 7f * env;
                    c += new Vector2(-tan.y, tan.x) * wob;
                    r.samples.Add(new Vector3(c.x, 0f, c.y));
                }
                acc += segLen;
            }
            r.samples.Add(new Vector3(pts[pts.Length - 1].x, 0f, pts[pts.Length - 1].y));
            r.length = 0f;
            for (int i = 1; i < r.samples.Count; i++)
            {
                var a = r.samples[i - 1]; var b = r.samples[i]; r.length += Vector3.Distance(a, b);
                int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) / Cell), x1 = Mathf.FloorToInt(Mathf.Max(a.x, b.x) / Cell);
                int z0 = Mathf.FloorToInt(Mathf.Min(a.z, b.z) / Cell), z1 = Mathf.FloorToInt(Mathf.Max(a.z, b.z) / Cell);
                for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                    { if (!grid.TryGetValue(K(x, z), out var l)) grid[K(x, z)] = l = new List<(Vector3, Vector3, Road)>(); l.Add((a, b, r)); }
            }
        }
        built = true;
    }

    /// <summary>Yeniden derlemeden sonra veri degisirse diye: her aracin basinda cagrilir.</summary>
    public static void Reset() { built = false; }

    /// <summary>En yakin yol merkezine yatay uzaklik (yol yoksa buyuk sayi). road: hangi yol, along: yol boyunca metre.</summary>
    public static float Distance(Vector3 p, out Road road)
    {
        Build(); road = null; float best = 1e9f;
        int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
        for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
        {
            if (!grid.TryGetValue(K(cx + a, cz + b), out var l)) continue;
            foreach (var (s0, s1, r) in l)
            {
                Vector2 A = new Vector2(s0.x, s0.z), B = new Vector2(s1.x, s1.z), P = new Vector2(p.x, p.z);
                Vector2 ab = B - A; float t = Mathf.Clamp01(Vector2.Dot(P - A, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                float d = Vector2.Distance(P, A + ab * t);
                if (d < best) { best = d; road = r; }
            }
        }
        return best;
    }

    public static float Distance(Vector3 p) => Distance(p, out _);

    static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }
}
