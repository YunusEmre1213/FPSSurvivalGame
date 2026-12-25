// Yeni eklenen binalarin icini duzeltir ve gorunurluk (occlusion) verisini yeniler.
//  - "Bozulma/Dunya/8 Bina Icleri (zemin + isik)":
//      * bina tabaninin altinda kalan araziyi zeminin altina indirir, icerideki cimeni temizler,
//      * her katin icine golgesiz, los bir nokta isik koyar.
//  - "Bozulma/Dunya/9 Gorunurluk Verisini Yenile": agaclari engelleyici olmaktan cikarir (yaprak
//    arasi gorunur) ve occlusion verisini arka planda yeniden hesaplar.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class InteriorSetup
{
    const string LightName = "IcIsik";
    static readonly Color LightColor = new Color(0.95f, 0.86f, 0.72f);
    // Kasvetli renk ayari koyu tonlari bastirdigi icin ic isiklar gorece guclu tutuluyor
    const float LightIntensity = 10f, LightRange = 8f;

    [MenuItem("Bozulma/Dunya/Bina Isiklarini Guncelle")]
    static void UpdateLights()
    {
        int n = 0;
        foreach (var bgo in Buildings())
            foreach (var l in bgo.GetComponentsInChildren<Light>(true))
                if (l.name == LightName) { Undo.RecordObject(l, "Ic isik"); l.intensity = LightIntensity; l.range = LightRange; l.color = LightColor; n++; }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log($"[Bina] {n} ic isik guncellendi.");
    }

    static List<GameObject> Buildings()
    {
        var list = new List<GameObject>();
        var farm = GameObject.Find("Bozulma_KoyCiftlik");
        if (farm != null)
            foreach (Transform t in farm.transform)
                if (t.name.StartsWith("Koy_")) list.Add(t.gameObject);
        var poi = GameObject.Find("Bozulma_KesifNoktalari");
        if (poi != null)
            foreach (var t in poi.GetComponentsInChildren<Transform>(true))
            {
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                if (src != null && (src.name.StartsWith("Cabin") || src.name.StartsWith("Outhouse"))) list.Add(t.gameObject);
            }
        return list;
    }

    static Bounds WB(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
    }

    // XZ noktasindaki en alttaki yukari bakan bina yuzeyi (kat zemini). Yoksa NaN.
    static float FloorAt(GameObject building, Bounds b, float x, float z, float below = float.NegativeInfinity)
    {
        var from = new Vector3(x, b.max.y + 1f, z);
        float best = float.NaN;
        foreach (var h in Physics.RaycastAll(from, Vector3.down, b.size.y + 3f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!Mine(building, h.collider) && h.collider.gameObject.name != SlabName) continue;
            if (h.normal.y < 0.85f || h.point.y <= below) continue;
            if (float.IsNaN(best) || h.point.y < best) best = h.point.y;
        }
        return best;
    }

    static float CeilingAbove(GameObject building, Vector3 p, float max)
    {
        foreach (var h in Physics.RaycastAll(p, Vector3.up, max, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            if (!(h.collider is TerrainCollider) && h.collider.transform.IsChildOf(building.transform)) return h.point.y;
        return float.NaN;
    }

    const string SlabName = "IcZemin";
    const float Falloff = 3f, Cell = 0.5f;

    class Info { public GameObject go; public Bounds b; public float pad, floor; public List<Vector2> cells = new List<Vector2>(); public Rect rect; }

    static bool Mine(GameObject building, Collider c) => !(c is TerrainCollider) && c.transform.IsChildOf(building.transform) && c.gameObject.name != SlabName;

    // Nokta bina duvarlariyla cevrili mi: 8 yonden en az 7'si binaya carpmali (kapi bosluguna izin)
    static bool Enclosed(GameObject building, Vector3 p, float reach)
    {
        int hit = 0;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            if (Physics.RaycastAll(p, d, reach, ~0, QueryTriggerInteraction.Ignore).Any(h => Mine(building, h.collider))) hit++;
            if (hit + (7 - i) < 7) return false;
        }
        return hit >= 7;
    }

    static Info Analyse(GameObject bgo)
    {
        var inf = new Info { go = bgo, b = WB(bgo) };
        var b = inf.b;
        inf.pad = b.min.y + 0.12f;
        // ic merdiven varsa zemin kati merdivenin dibinde; yoksa duzlenmis arazinin hemen ustunde
        var stairs = bgo.GetComponentsInChildren<Renderer>().Where(r => r.name.Contains("IntStairs")).ToArray();
        inf.floor = stairs.Length > 0 ? stairs.Min(r => r.bounds.min.y) + 0.04f : inf.pad + 0.05f;
        float reach = Mathf.Max(b.size.x, b.size.z) + 1f, y = inf.floor + 1.1f;
        float xmin = float.MaxValue, xmax = float.MinValue, zmin = float.MaxValue, zmax = float.MinValue;
        for (float x = b.min.x + Cell * 0.5f; x < b.max.x; x += Cell)
            for (float z = b.min.z + Cell * 0.5f; z < b.max.z; z += Cell)
            {
                bool all = true;
                for (int k = 0; k < 4 && all; k++)
                    all = Enclosed(bgo, new Vector3(x + ((k & 1) == 0 ? -0.25f : 0.25f) * Cell, y, z + ((k & 2) == 0 ? -0.25f : 0.25f) * Cell), reach);
                if (!all) continue;
                inf.cells.Add(new Vector2(x, z));
                xmin = Mathf.Min(xmin, x); xmax = Mathf.Max(xmax, x); zmin = Mathf.Min(zmin, z); zmax = Mathf.Max(zmax, z);
            }
        inf.rect = inf.cells.Count > 0
            ? Rect.MinMaxRect(xmin - Cell * 0.5f - 0.6f, zmin - Cell * 0.5f - 0.6f, xmax + Cell * 0.5f + 0.6f, zmax + Cell * 0.5f + 0.6f)
            : Rect.MinMaxRect(b.min.x + 0.2f, b.min.z + 0.2f, b.max.x - 0.2f, b.max.z - 0.2f);
        return inf;
    }

    static float RectDist(Rect r, float x, float z)
    {
        float dx = Mathf.Max(r.xMin - x, 0, x - r.xMax), dz = Mathf.Max(r.yMin - z, 0, z - r.yMax);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // Arazi degisince yerinden oynayacak sahne nesneleri (binalar ve arazi haric)
    static void Units(Transform t, HashSet<Transform> skip, List<Transform> outList)
    {
        if (skip.Contains(t) || !t.gameObject.activeInHierarchy || t.GetComponent<Terrain>() != null) return;
        bool unit = PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject) || t.GetComponent<Renderer>() != null || t.GetComponent<Collider>() != null || t.childCount == 0;
        if (unit) { if (t.GetComponent<Camera>() == null && t.GetComponent<Light>() == null) outList.Add(t); return; }
        foreach (Transform c in t) Units(c, skip, outList);
    }

    static Material FloorMaterial(List<Info> infos)
    {
        foreach (var i in infos)
            foreach (var r in i.go.GetComponentsInChildren<Renderer>())
                if (r.name.Contains("Floor_Mid") && r.sharedMaterial != null) return r.sharedMaterial;
        return AssetDatabase.FindAssets("t:Material Wood").Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault();
    }


    // Her katta ~5 m aralikla isik: zemin katinda doseme hucrelerinden, ust katlarda duvarla cevrili noktalardan
    static int PlaceLights(Info inf)
    {
        var bgo = inf.go; var b = WB(bgo);
        foreach (var t in bgo.GetComponentsInChildren<Transform>(true).ToArray())
            if (t != null && t.name == LightName) Undo.DestroyObjectImmediate(t.gameObject);
        var picks = new List<Vector3>();
        bool Free(Vector3 lp) => picks.All(q => Mathf.Abs(q.y - lp.y) > 1.5f || Vector2.Distance(new Vector2(q.x, q.z), new Vector2(lp.x, lp.z)) > 4.5f);
        const float step = 5f;
        // zemin kati
        if (inf.cells.Count > 0)
            for (float x = inf.rect.xMin + 2.5f; x <= inf.rect.xMax - 1f; x += step)
                for (float z = inf.rect.yMin + 2.5f; z <= inf.rect.yMax - 1f; z += step)
                {
                    var c = inf.cells.OrderBy(v => (v - new Vector2(x, z)).sqrMagnitude).First();
                    if ((c - new Vector2(x, z)).magnitude > 1.5f) continue;
                    float ceil = CeilingAbove(bgo, new Vector3(c.x, inf.floor + 0.2f, c.y), 10f);
                    // tavan cok alcaksa (kiris, saman vb.) yine de standart yukseklige koy
                    float top = float.IsNaN(ceil) || ceil < inf.floor + 2.0f ? inf.floor + 2.8f : ceil - 0.45f;
                    var lp = new Vector3(c.x, Mathf.Min(inf.floor + 2.4f, top), c.y);
                    if (Free(lp)) picks.Add(lp);
                }
        // ust katlar
        float reach = Mathf.Max(b.size.x, b.size.z) + 1f;
        for (float x = b.min.x + 1.5f; x <= b.max.x - 1.5f; x += 2.5f)
            for (float z = b.min.z + 1.5f; z <= b.max.z - 1.5f; z += 2.5f)
            {
                float below = inf.floor + 1.0f;
                for (int floorIdx = 0; floorIdx < 3; floorIdx++)
                {
                    float f = FloorAt(bgo, b, x, z, below); if (float.IsNaN(f)) break;
                    float ceil = CeilingAbove(bgo, new Vector3(x, f + 0.2f, z), 8f);
                    if (!float.IsNaN(ceil) && ceil - f > 2.1f && Enclosed(bgo, new Vector3(x, f + 1.1f, z), reach))
                    {
                        var lp = new Vector3(x, Mathf.Min(f + 2.1f, ceil - 0.45f), z);
                        if (Free(lp)) picks.Add(lp);
                    }
                    below = f + 0.5f;
                }
            }
        if (picks.Count == 0 && inf.cells.Count > 0)
        {
            var c = inf.cells.Aggregate(Vector2.zero, (a, v) => a + v) / inf.cells.Count;
            picks.Add(new Vector3(c.x, inf.floor + 2.3f, c.y));
        }
        foreach (var p in picks.Take(24))
        {
            var go = new GameObject(LightName); Undo.RegisterCreatedObjectUndo(go, "Ic isik");
            go.transform.SetParent(bgo.transform, false); go.transform.position = p;
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = LightRange; l.intensity = LightIntensity;
            l.color = LightColor; l.shadows = LightShadows.None;
        }
        return Mathf.Min(24, picks.Count);
    }

    [MenuItem("Bozulma/Dunya/Ic Isiklari Dagit")]
    static void RebuildLights()
    {
        bool oldBack = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true; Physics.SyncTransforms();
        var log = Buildings().Select(Analyse).Select(inf => $"{inf.go.name}: {PlaceLights(inf)}").ToList();
        Physics.queriesHitBackfaces = oldBack;
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Bina] Isiklar: " + string.Join(", ", log));
    }

    [MenuItem("Bozulma/Dunya/8 Bina Icleri (zemin + isik)")]
    static void Fix()
    {
        var terrain = Terrain.activeTerrain; if (terrain == null) { Debug.LogError("[Bina] Terrain yok."); return; }
        var td = terrain.terrainData; var tp = terrain.transform.position;
        bool oldBack = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
        // onceki calistirmanin doseme ve isiklarini kaldir
        foreach (var bgo in Buildings())
            foreach (var t in bgo.GetComponentsInChildren<Transform>(true).ToArray())
                if (t != null && (t.name == LightName || t.name == SlabName)) Undo.DestroyObjectImmediate(t.gameObject);
        Physics.SyncTransforms();

        var infos = Buildings().Select(Analyse).ToList();

        // ---- yerinden oynayacak nesneler ve eski yukseklikleri
        var skip = new HashSet<Transform>(infos.Select(i => i.go.transform));
        var units = new List<Transform>();
        foreach (var root in terrain.gameObject.scene.GetRootGameObjects()) Units(root.transform, skip, units);
        Rect Grow(Rect r, float g) => Rect.MinMaxRect(r.xMin - g, r.yMin - g, r.xMax + g, r.yMax + g);
        units = units.Where(u => infos.Any(i => Grow(i.rect, Falloff + 0.5f).Contains(new Vector2(u.position.x, u.position.z)))).ToList();
        var oldH = units.Select(u => terrain.SampleHeight(u.position)).ToList();

        // ---- arazi: bina altinda duz taban, disarida yumusak gecis
        Undo.RegisterCompleteObjectUndo(td, "Bina icleri");
        int res = td.heightmapResolution; float sx = td.size.x / (res - 1), sz = td.size.z / (res - 1);
        var heights = td.GetHeights(0, 0, res, res);
        int changed = 0;
        foreach (var inf in infos)
        {
            var g = Grow(inf.rect, Falloff);
            int x0 = Mathf.Max(0, Mathf.FloorToInt((g.xMin - tp.x) / sx)), x1 = Mathf.Min(res - 1, Mathf.CeilToInt((g.xMax - tp.x) / sx));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((g.yMin - tp.z) / sz)), z1 = Mathf.Min(res - 1, Mathf.CeilToInt((g.yMax - tp.z) / sz));
            float padN = (inf.pad - tp.y) / td.size.y;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = RectDist(inf.rect, tp.x + x * sx, tp.z + z * sz);
                    if (d > Falloff) continue;
                    float t = Mathf.SmoothStep(0f, 1f, d / Falloff);
                    float nh = Mathf.Lerp(padN, heights[z, x], t);
                    if (Mathf.Abs(nh - heights[z, x]) > 1e-6f) { heights[z, x] = nh; changed++; }
                }
        }
        td.SetHeights(0, 0, heights);

        // ---- cimen: bina tabaninda detay yok
        int dres = td.detailResolution; float dsx = td.size.x / dres, dsz = td.size.z / dres; int cleared = 0;
        for (int l = 0; l < td.detailPrototypes.Length; l++)
        {
            var L = td.GetDetailLayer(0, 0, dres, dres, l);
            foreach (var inf in infos)
            {
                var g = Grow(inf.rect, 0.5f);
                for (int z = Mathf.Max(0, (int)((g.yMin - tp.z) / dsz)); z <= Mathf.Min(dres - 1, (int)((g.yMax - tp.z) / dsz)); z++)
                    for (int x = Mathf.Max(0, (int)((g.xMin - tp.x) / dsx)); x <= Mathf.Min(dres - 1, (int)((g.xMax - tp.x) / dsx)); x++)
                        if (L[z, x] != 0) { L[z, x] = 0; cleared++; }
            }
            td.SetDetailLayer(0, 0, l, L);
        }
        EditorUtility.SetDirty(td);

        // ---- nesneleri araziyle birlikte kaydir
        int moved = 0;
        for (int i = 0; i < units.Count; i++)
        {
            float dh = terrain.SampleHeight(units[i].position) - oldH[i];
            if (Mathf.Abs(dh) < 0.01f) continue;
            Undo.RecordObject(units[i], "Bina icleri"); units[i].position += Vector3.up * dh; moved++;
        }

        // ---- doseme: duvarlarla cevrili hucrelerden tek parca zemin
        var mat = FloorMaterial(infos);
        var log = new List<string>(); int lights = 0;
        foreach (var inf in infos)
        {
            if (inf.cells.Count > 0)
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                var o = inf.go.transform.position;
                foreach (var c in inf.cells)
                {
                    int s = v.Count; float h = Cell * 0.5f;
                    foreach (var (dx, dz) in new[] { (-h, -h), (-h, h), (h, h), (h, -h) })
                    {
                        v.Add(new Vector3(c.x + dx - o.x, inf.floor - o.y, c.y + dz - o.z)); uv.Add(new Vector2((c.x + dx) * 0.5f, (c.y + dz) * 0.5f));
                    }
                    tri.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
                }
                var mesh = new Mesh { name = inf.go.name + "_IcZemin", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
                var slab = new GameObject(SlabName); Undo.RegisterCreatedObjectUndo(slab, "Ic zemin");
                slab.transform.SetParent(inf.go.transform, true); slab.transform.position = o; slab.transform.rotation = Quaternion.identity; slab.transform.localScale = Vector3.one;
                slab.transform.localScale = new Vector3(1f / inf.go.transform.lossyScale.x, 1f / inf.go.transform.lossyScale.y, 1f / inf.go.transform.lossyScale.z);
                slab.AddComponent<MeshFilter>().sharedMesh = mesh;
                slab.AddComponent<MeshRenderer>().sharedMaterial = mat;
                slab.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(slab, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
            }
        }
        Physics.SyncTransforms();

        foreach (var inf in infos) { int k = PlaceLights(inf); lights += k; log.Add($"{inf.go.name}: taban {inf.pad:F2}, doseme {inf.floor:F2} ({inf.cells.Count} hucre), isik {k}"); }
        Physics.queriesHitBackfaces = oldBack;
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        Debug.Log($"[Bina] {string.Join(" | ", log)} || arazi {changed} ornek, cimen {cleared}, kaydirilan nesne {moved}/{units.Count}, isik {lights}, malzeme {(mat != null ? mat.name : "YOK")}");
    }

    [MenuItem("Bozulma/Dunya/Bina Isin Testi (log)")]
    static void RayTest()
    {
        Physics.SyncTransforms(); Physics.queriesHitBackfaces = true;
        var sb = new System.Text.StringBuilder();
        foreach (var bgo in Buildings())
        {
            var b = WB(bgo);
            sb.Append($"\n== {bgo.name} b={b.min:F1}..{b.max:F1} colliders={bgo.GetComponentsInChildren<Collider>().Length}");
            foreach (var h in Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 1f, b.center.z), Vector3.down, b.size.y + 3f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                sb.Append($"\n   {h.collider.name} ({h.collider.GetType().Name}) y={h.point.y:F2} n={h.normal.y:F2} mine={h.collider.transform.IsChildOf(bgo.transform)}");
        }
        foreach (var bgo in Buildings())
        {
            sb.Append($"\n## {bgo.name}");
            foreach (var mf in bgo.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>(); if (r == null) continue;
                sb.Append($"\n   {mf.name} mesh={mf.sharedMesh?.name} b={r.bounds.min:F1}..{r.bounds.max:F1} col={(mf.GetComponent<Collider>()?.GetType().Name ?? "-")}");
            }
        }
        Physics.queriesHitBackfaces = false;
        System.IO.File.WriteAllText("Temp/Bina_Isin.txt", sb.ToString());
        Debug.Log("[Bina] Isin testi Temp/Bina_Isin.txt");
    }

    [MenuItem("Bozulma/Dunya/Bina Ici Onizleme")]
    static void Preview()
    {
        Physics.SyncTransforms(); bool oldBack = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
        int i = 0;
        foreach (var bgo in Buildings())
        {
            var b = WB(bgo);
            float f = FloorAt(bgo, b, b.center.x, b.center.z);
            if (float.IsNaN(f)) f = b.min.y;
            var go = new GameObject("OnizlemeKamerasi") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = 75f; cam.nearClipPlane = 0.05f;
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
            go.transform.position = new Vector3(b.center.x - b.extents.x * 0.45f, f + 1.7f, b.center.z - b.extents.z * 0.35f);
            go.transform.LookAt(new Vector3(b.center.x + b.extents.x * 0.5f, f + 1.2f, b.center.z + b.extents.z * 0.3f));
            var rt = new RenderTexture(960, 540, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes($"Temp/BinaIci_{i++}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
        Physics.queriesHitBackfaces = oldBack;
        Debug.Log($"[Bina] Onizleme {i} goruntu");
    }

    // ================================================================== occlusion
    [MenuItem("Bozulma/Dunya/9 Gorunurluk Verisini Yenile")]
    static void Occlusion()
    {
        int n = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            var root = PrefabUtility.GetNearestPrefabInstanceRoot(r.gameObject); if (root == null) continue;
            var path = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(root));
            if (!path.Contains("Conifer") && !path.Contains("/Trees/") && !path.Contains("/Forest/")) continue;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var f = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                if ((f & StaticEditorFlags.OccluderStatic) == 0) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, f & ~StaticEditorFlags.OccluderStatic); n++;
            }
        }
        EditorSceneManager.MarkSceneDirty(SceneManager());
        UnityEditor.StaticOcclusionCulling.GenerateInBackground();
        Debug.Log($"[Gorunurluk] {n} agac parcasi engelleyici olmaktan cikarildi; hesaplama basladi.");
        EditorApplication.update -= WaitBake; EditorApplication.update += WaitBake;
    }

    static UnityEngine.SceneManagement.Scene SceneManager() => UnityEngine.SceneManagement.SceneManager.GetActiveScene();

    static void WaitBake()
    {
        if (UnityEditor.StaticOcclusionCulling.isRunning) return;
        EditorApplication.update -= WaitBake;
        EditorSceneManager.SaveScene(SceneManager());
        Debug.Log("[Gorunurluk] Hesaplama bitti, sahne kaydedildi.");
    }
}
