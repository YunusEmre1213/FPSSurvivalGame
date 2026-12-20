// Bozulma - orman yapisi: her yere esit serpilmis agaclari sik orman kumelerine, acik cayirlara ve tek tuk agaclara donusturur.
// Menu: Bozulma/Dunya/3 Orman ve Aciklik
//  - ForestContainer altindaki kucuk koknarlar yeni yerlerine tasinir (silinmez, kesilebilir agac olarak kalir)
//  - Orman cekirdeklerine orta/uzun koknar eklenir (Bozulma_Orman altinda; tekrar calistirinca bastan kurulur)
//  - Orman tabanina kutuk ve devrik agac serpilir (varsa)
//  - Sonunda zemin yeniden boyanir (orman tabani yeni agaclari izler, yuva cevresi olu agaclar yeniden kurulur)
// Dagilim sabit tohumdan uretilir: kac kez calistirilirsa calistirilsin ayni sonucu verir.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Project.Gameplay.Resources;

public static class ForestSetup
{
    const string TreeDir = "Assets/_Project/Prefabs/Environment/Trees";
    const string ExtraRootName = "Bozulma_Orman";
    const string BotdDir = "Assets/_ThirdParty/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs";
    const int Seed = 4127;
    const string Hidden = " [orman-gizli]";

    // ---- ayarlar
    const float ForestShare = 0.42f;      // uygun alanin ne kadari orman olsun
    const float CoreSpacing = 4.6f;       // orman icinde agac araligi (m)
    const float EdgeSpacing = 7.5f;       // orman kenarinda
    const float LoneTreeRate = 0.0035f;   // cayirda 3x3 m hucre basina tek agac olasiligi
    const int MaxExtra = 900;            // eklenecek en fazla orta/uzun agac

    // acik kalacak yerler (merkez x, z, yaricap)
    static readonly Vector3[] Clearings =
    {
        new Vector3(0f, 5f, 48f),       // baslangic / guvenli bolge
        new Vector3(142f, 94f, 42f),    // KN-7
        new Vector3(284f, 188f, 34f),   // yuva cekirdegi
        new Vector3(213f, -88f, 72f),   // koyler
        new Vector3(-120f, -120f, 36f), // mezarlik
        new Vector3(-210f, 155f, 36f),  // kilise
        new Vector3(72f, 170f, 40f),    // gol
    };

    [MenuItem("Bozulma/Dunya/3 Orman ve Aciklik")]
    static void Build()
    {
        var terrain = Terrain.activeTerrain; if (terrain == null) { Debug.LogError("[Orman] Terrain yok."); return; }
        var container = GameObject.Find("ForestContainer");
        if (container == null) { Debug.LogError("[Orman] ForestContainer bulunamadi."); return; }

        RoadNetwork.Reset();
        WorldMoodSetup.UndoDeadTrees();   // yuva cevresindeki olu agaclari kaldir, asillari geri ac

        var small = Load("PF Conifer Small BOTD URP");
        var medium = TreeVariant("PF Conifer Medium BOTD URP", "Agac_Koknar_Orta", small, 0.32f, 8, 5);
        var tall = TreeVariant("PF Conifer Tall BOTD URP", "Agac_Koknar_Uzun", small, 0.38f, 10, 6);
        BuildForestPieces();
        var logs = new[] { "Agac_Kutuk", "Agac_Devrik", "Agac_Devrik_Kisa" }.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{TreeDir}/{n}.prefab")).Where(g => g != null).ToArray();

        // tasinacak agaclar: aktif, kucuk koknar ornekleri
        var movable = new List<GameObject>();
        foreach (Transform c in container.transform)
            if (PrefabUtility.GetCorrespondingObjectFromSource(c.gameObject) == small)
            {
                // gizli olanlar da havuza girer (onceki calistirmada yer bulamayanlar, yol/KN-7 temizligi):
                // yeni yerleri zaten yol ve yerlesimlerin disinda
                if (c.name.EndsWith(Hidden)) { Undo.RecordObject(c.gameObject, "Orman"); c.name = c.name.Substring(0, c.name.Length - Hidden.Length); }
                if (!c.gameObject.activeSelf) { Undo.RecordObject(c.gameObject, "Orman"); c.gameObject.SetActive(true); }
                movable.Add(c.gameObject);
            }
        movable.Sort((a, b) => string.CompareOrdinal(a.name + a.GetInstanceID(), b.name + b.GetInstanceID()));

        var td = terrain.terrainData; Vector3 o = terrain.transform.position, size = td.size;
        var blockers = Blockers(container.transform);
        var road = RoadMask(td);
        bool Blocked(Vector3 p)
        {
            foreach (var c in Clearings) { float dx = p.x - c.x, dz = p.z - c.y; if (dx * dx + dz * dz < c.z * c.z) return true; }
            foreach (var (_, at, clear) in PoiSetup.Spots) { float dx = p.x - at.x, dz = p.z - at.y; if (dx * dx + dz * dz < clear * clear) return true; }
            if (road(p) > 0.12f) return true;
            if (RoadNetwork.Distance(p) < 4.5f) return true;   // yeni toprak yollar
            return blockers.Hit(p);
        }

        // ---- orman alani: buyuk olcekli gurultu + kirik kenar; esik, uygun alanin ForestShare'i orman olacak sekilde secilir
        float N(Vector3 p) => WorldMoodSetup.Fbm(p.x / 190f + 31.7f, p.z / 190f - 12.3f, 21) * 0.82f + WorldMoodSetup.Fbm(p.x / 32f, p.z / 32f, 22) * 0.18f;
        var samples = new List<float>();
        for (float z = o.z + 10; z < o.z + size.z - 10; z += 6)
            for (float x = o.x + 10; x < o.x + size.x - 10; x += 6) { var p = new Vector3(x, 0, z); if (!Blocked(p)) samples.Add(N(p)); }
        samples.Sort();
        float thr = samples[Mathf.Clamp((int)(samples.Count * (1f - ForestShare)), 0, samples.Count - 1)];
        float Core(Vector3 p) => WorldMoodSetup.Smooth(thr, thr + 0.07f, N(p));   // 0 kenar .. 1 derin orman

        // ---- noktalar: titrek izgara + degisken aralikli seyreltme
        var rng = new System.Random(Seed);
        var cand = new List<Vector3>();
        for (float z = o.z + 6; z < o.z + size.z - 6; z += 3f)
            for (float x = o.x + 6; x < o.x + size.x - 6; x += 3f)
                cand.Add(new Vector3(x + (float)rng.NextDouble() * 3f - 1.5f, 0f, z + (float)rng.NextDouble() * 3f - 1.5f));
        for (int i = cand.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (cand[i], cand[j]) = (cand[j], cand[i]); }
        var placed = new List<(Vector3 p, float core)>();
        var hash = new Dictionary<long, List<Vector3>>();
        long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;
        bool Near(Vector3 p, float r)
        {
            int cx = Mathf.FloorToInt(p.x / 10f), cz = Mathf.FloorToInt(p.z / 10f);
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                if (hash.TryGetValue(Key(cx + a, cz + b), out var l)) foreach (var q in l) if ((q - p).sqrMagnitude < r * r) return true;
            return false;
        }
        foreach (var p in cand)
        {
            float n = N(p), core = Core(p); bool inForest = n >= thr;
            float roll = (float)rng.NextDouble();
            if (inForest ? roll > 0.8f + 0.2f * core : roll > LoneTreeRate) continue;
            if (Blocked(p)) continue;
            float r = inForest ? Mathf.Lerp(EdgeSpacing, CoreSpacing, core) : 14f;
            if (Near(p, r)) continue;
            placed.Add((p, inForest ? core : -1f));
            long k = Key(Mathf.FloorToInt(p.x / 10f), Mathf.FloorToInt(p.z / 10f));
            if (!hash.TryGetValue(k, out var lst)) hash[k] = lst = new List<Vector3>(); lst.Add(p);
        }

        // ---- atama: en derin noktalar orta/uzun koknar, gerisi tasinan kucuk koknar
        var order = placed.OrderByDescending(t => t.core).ToList();
        int extra = Mathf.Clamp(order.Count - movable.Count, 0, MaxExtra);
        var extraRoot = GameObject.Find(ExtraRootName);
        if (extraRoot != null) Undo.DestroyObjectImmediate(extraRoot);
        extraRoot = new GameObject(ExtraRootName); Undo.RegisterCreatedObjectUndo(extraRoot, "Orman");
        float H(Vector3 p) => terrain.SampleHeight(p) + o.y;
        int iSmall = 0, nMed = 0, nTall = 0, hidden = 0;
        for (int i = 0; i < order.Count; i++)
        {
            var (p, core) = order[i];
            float yaw = (float)rng.NextDouble() * 360f;
            float s = Mathf.Lerp(0.82f, 1.22f, (float)rng.NextDouble());
            Vector3 pos = new Vector3(p.x, H(p) - 0.12f, p.z);
            if (i < extra)
            {
                bool isTall = rng.NextDouble() < 0.45 * core + 0.15;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(isTall ? tall : medium, extraRoot.transform);
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); go.transform.localScale = Vector3.one * s;
                if (isTall) nTall++; else nMed++;
            }
            else if (iSmall < movable.Count)
            {
                var t = movable[iSmall++].transform;
                Undo.RecordObject(t, "Orman");
                t.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); t.localScale = Vector3.one * s;
            }
        }
        for (; iSmall < movable.Count; iSmall++) { Undo.RecordObject(movable[iSmall], "Orman"); movable[iSmall].SetActive(false); movable[iSmall].name += Hidden; hidden++; }

        // ---- orman tabani: kutuk ve devrik agaclar (orman icinde, agaclara degmeden)
        int nLog = 0;
        if (logs.Length > 0)
        {
            var logRoot = new GameObject("OrmanTabani"); logRoot.transform.SetParent(extraRoot.transform, false);
            foreach (var p in cand)
            {
                float core = Core(p); if (N(p) < thr || rng.NextDouble() > 0.012 + 0.02 * core) continue;
                if (Blocked(p) || Near(p, 2.2f)) continue;
                var prefab = logs[rng.Next(logs.Length)];
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, logRoot.transform);
                go.transform.SetPositionAndRotation(new Vector3(p.x, H(p) - 0.05f, p.z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                go.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.2f, (float)rng.NextDouble());
                nLog++;
            }
        }

        // onizleme icin: en derin orman noktasi ve oradan cayira cikan kenar
        if (order.Count > 0)
        {
            Vector3 deep = order[0].p, edge = deep, dir = Vector3.right;
            for (int a = 0; a < 8; a++)
            {
                var d = Quaternion.Euler(0f, a * 45f, 0f) * Vector3.forward; var q = deep;
                for (int k = 0; k < 60 && N(q) >= thr - 0.02f; k++) q += d * 4f;
                if (a == 0 || (q - deep).sqrMagnitude < (edge - deep).sqrMagnitude) { edge = q; dir = d; }
            }
            SessionState.SetVector3("Bozulma_OrmanDerin", deep);
            SessionState.SetVector3("Bozulma_OrmanKenar", edge + dir * 22f);
        }
        int forestTrees = placed.Count(t => t.core >= 0f);
        Debug.Log($"[Orman] Esik {thr:0.000}. {placed.Count} agac noktasi ({forestTrees} ormanda, {placed.Count - forestTrees} cayirda tek). " +
                  $"Tasinan kucuk koknar {movable.Count - hidden}, gizlenen {hidden}, yeni orta {nMed}, yeni uzun {nTall}, kutuk/devrik {nLog}.");

        WorldMoodSetup.PaintGround();
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
    }

    [MenuItem("Bozulma/Dunya/Orman Onizleme")]
    static void Preview()
    {
        var t = Terrain.activeTerrain;
        Vector3 deep = SessionState.GetVector3("Bozulma_OrmanDerin", Vector3.zero), edge = SessionState.GetVector3("Bozulma_OrmanKenar", Vector3.zero);
        if (deep == Vector3.zero) { Debug.LogWarning("[Orman] Once '3 Orman ve Aciklik' calistir."); return; }
        float H(Vector3 p) => t.SampleHeight(p) + t.transform.position.y;
        var dirIn = (deep - edge).normalized;
        var shots = new[]
        {
            ("1_Kenar", edge + Vector3.up * 1.8f, deep + Vector3.up * 3f),
            ("2_Ic", deep - dirIn * 6f + Vector3.up * 1.7f, deep + dirIn * 30f + Vector3.up * 2.5f),
            ("3_Ustten", edge - dirIn * 40f + Vector3.up * 40f, deep),
        };
        foreach (var (n, from, to) in shots)
        {
            var go = new GameObject("OnizlemeKamerasi") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = 60f; cam.farClipPlane = 1000f;
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
            Vector3 a = from; a.y += H(from); Vector3 b = to; b.y += H(to);
            go.transform.position = a; go.transform.LookAt(b);
            var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes($"Temp/Orman_{n}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
        Debug.Log($"[Orman] Onizleme Temp/Orman_*.png (derin {deep}, kenar {edge})");
    }

    // ================================================================== orman tabani parcalari

    const string ForestArt = "Assets/_Project/Art/Models/Environment/Forest";

    static void BuildForestPieces()
    {
        string fbx = ForestArt + "/Forest.fbx";
        var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
        if (mi == null) { Debug.LogWarning("[Orman] Forest.fbx yok, kutuk/devrik atlandi."); return; }
        if (!AssetDatabase.IsValidFolder(ForestArt + "/Materials")) AssetDatabase.CreateFolder(ForestArt, "Materials");
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        Material M(string n, string tex, Vector2 tile)
        {
            string path = $"{ForestArt}/Materials/{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = lit; m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetTextureScale("_BaseMap", tile);
            m.SetColor("_BaseColor", new Color(0.8f, 0.78f, 0.74f)); m.SetFloat("_Smoothness", 0.12f); m.SetFloat("_SmoothnessTextureChannel", 0f);
            EditorUtility.SetDirty(m); return m;
        }
        var bark = M("M_Kutuk_Kabuk", "Assets/_ThirdParty/Forst/Conifers [BOTD]/Sources/Textures/BODT Conifer Trunk [Albedo] [Smoothness].tif", Vector2.one);
        var end = M("M_Kutuk_Kesik", ForestArt + "/Textures/T_LogEnd_BaseMap.png", Vector2.one);
        mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true;
        mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None; mi.importCameras = false; mi.importLights = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_Bark"), bark);
        mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_LogEnd"), end);
        mi.SaveAndReimport();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (!AssetDatabase.IsValidFolder(TreeDir)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs/Environment", "Trees");
        foreach (var (src, dst) in new[] { ("FR_Stump", "Agac_Kutuk"), ("FR_Log", "Agac_Devrik"), ("FR_LogShort", "Agac_Devrik_Kisa") })
        {
            var child = model.transform.Find(src); if (child == null) { Debug.LogWarning("[Orman] Parca yok: " + src); continue; }
            var go = new GameObject(dst);
            var vis = new GameObject("Mesh"); vis.transform.SetParent(go.transform, false);
            vis.transform.localRotation = child.localRotation; vis.transform.localScale = child.localScale;
            var mf = vis.AddComponent<MeshFilter>(); mf.sharedMesh = child.GetComponent<MeshFilter>().sharedMesh;
            vis.AddComponent<MeshRenderer>().sharedMaterials = child.GetComponent<MeshRenderer>().sharedMaterials;
            var b = vis.GetComponent<MeshRenderer>().bounds;
            var cap = go.AddComponent<CapsuleCollider>(); cap.center = b.center;
            if (src == "FR_Stump") { cap.direction = 1; cap.radius = Mathf.Min(b.extents.x, b.extents.z) * 0.85f; cap.height = Mathf.Max(b.size.y, cap.radius * 2f); }
            else { cap.direction = 0; cap.radius = b.extents.y * 0.9f; cap.height = b.size.x; }
            go.isStatic = true; vis.isStatic = true;
            PrefabUtility.SaveAsPrefabAsset(go, $"{TreeDir}/{dst}.prefab");
            Object.DestroyImmediate(go);
        }
    }

    // ================================================================== yardimcilar

    static GameObject Load(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{BotdDir}/{name}.prefab");

    /// <summary>Orta/uzun koknardan, kucuk koknar gibi kesilebilen ve carpisan bir prefab varyanti yapar.</summary>
    static GameObject TreeVariant(string src, string outName, GameObject small, float trunkRadius, int hits, int wood)
    {
        if (!AssetDatabase.IsValidFolder(TreeDir)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs/Environment", "Trees");
        string path = $"{TreeDir}/{outName}.prefab";
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(Load(src));
        try
        {
            var col = inst.GetComponent<CapsuleCollider>(); if (col == null) col = inst.AddComponent<CapsuleCollider>();
            col.direction = 1; col.radius = trunkRadius; col.height = 4f; col.center = new Vector3(0f, 2f, 0f);
            var ti = inst.GetComponent<TreeInteractable>(); if (ti == null) ti = inst.AddComponent<TreeInteractable>();
            EditorUtility.CopySerialized(small.GetComponent<TreeInteractable>(), ti);
            var so = new SerializedObject(ti);
            so.FindProperty("barAnchor").objectReferenceValue = null;
            so.FindProperty("hitsRequired").intValue = hits;
            so.FindProperty("woodAmountPerTree").intValue = wood;
            so.ApplyModifiedPropertiesWithoutUndo();
            return PrefabUtility.SaveAsPrefabAsset(inst, path);
        }
        finally { Object.DestroyImmediate(inst); }
    }

    static System.Func<Vector3, float> RoadMask(TerrainData td)
    {
        var layers = td.terrainLayers; int gi = System.Array.FindIndex(layers, l => l != null && l.name.ToLowerInvariant().Contains("gravel"));
        if (gi < 0) return _ => 0f;
        int res = td.alphamapResolution; var a = td.GetAlphamaps(0, 0, res, res);
        var t = Terrain.activeTerrain; Vector3 o = t.transform.position, s = td.size;
        return p =>
        {
            int x = Mathf.Clamp(Mathf.FloorToInt((p.x - o.x) / s.x * res), 0, res - 1), y = Mathf.Clamp(Mathf.FloorToInt((p.z - o.z) / s.z * res), 0, res - 1);
            float m = 0f;   // yolun 3 m cevresini de say
            for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++)
                m = Mathf.Max(m, a[Mathf.Clamp(y + dy, 0, res - 1), Mathf.Clamp(x + dx, 0, res - 1), gi]);
            return m;
        };
    }

    class BlockGrid
    {
        readonly Dictionary<long, List<Bounds>> cells = new Dictionary<long, List<Bounds>>();
        static long K(int x, int z) => ((long)x << 32) ^ (uint)z;
        public void Add(Bounds b)
        {
            for (int x = Mathf.FloorToInt(b.min.x / 20f); x <= Mathf.FloorToInt(b.max.x / 20f); x++)
                for (int z = Mathf.FloorToInt(b.min.z / 20f); z <= Mathf.FloorToInt(b.max.z / 20f); z++)
                { if (!cells.TryGetValue(K(x, z), out var l)) cells[K(x, z)] = l = new List<Bounds>(); l.Add(b); }
        }
        public bool Hit(Vector3 p)
        {
            if (!cells.TryGetValue(K(Mathf.FloorToInt(p.x / 20f), Mathf.FloorToInt(p.z / 20f)), out var l)) return false;
            foreach (var b in l) if (p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z) return true;
            return false;
        }
    }

    /// <summary>Agac konmayacak nesneler: yapilar, esyalar, su, kayalar, daglar (agaclar, hayvanlar, oyuncu haric).</summary>
    static BlockGrid Blockers(Transform forest)
    {
        var g = new BlockGrid(); var extra = GameObject.Find(ExtraRootName);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var tr = r.transform;
            if (tr.IsChildOf(forest) || (extra != null && tr.IsChildOf(extra.transform))) continue;
            if (r is ParticleSystemRenderer || r.GetComponentInParent<Canvas>() != null) continue;
            var top = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject) ?? r.gameObject;
            string n = top.name.ToLowerInvariant();
            if (n.Contains("teller") || n.Contains("conifer") || n.Contains("koknar") || n.Contains("deer") || n.Contains("wolf") || n.Contains("player") || n.Contains("survivor") || n.Contains("fp_arms") || n.Contains("grass")) continue;
            var b = r.bounds;
            if (b.size.x > 150f || b.size.z > 150f) continue;
            if (n.Contains("mountain")) { b.extents = new Vector3(b.extents.x * 0.75f, b.extents.y, b.extents.z * 0.75f); }
            else if (n.Contains("rock")) b.Expand(new Vector3(1f, 0f, 1f));
            else b.Expand(new Vector3(5f, 0f, 5f));   // yapilarin cevresinde 2.5 m bosluk
            g.Add(b);
        }
        return g;
    }
}
