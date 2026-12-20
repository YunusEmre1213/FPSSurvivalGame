// Bozulma - Askeri kontrol noktasi KN-7 (kamp ile Bozulma Yuvasi arasindaki yol).
// Menu: Bozulma/Kontrol Noktasi/Kur  -> malzemeler, parca prefab'lari, yagma tablosu, acik sahneye yerlestirme,
//       kamp -> kontrol noktasi -> yuva toprak yolu. Tekrar calistirilabilir (eski kurulumu silip yeniden kurar).
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using TMPro;
using Project.Data;
using Project.Gameplay.Enemies;
using Project.Gameplay.Environment;
using Project.Gameplay.Interaction;
using Project.Gameplay.Items;

public static class CheckpointSetup
{
    const string Art = "Assets/_Project/Art/Models/Environment/Checkpoint";
    const string Fbx = Art + "/Checkpoint.fbx";
    const string PrefabDir = "Assets/_Project/Prefabs/Environment/Checkpoint";
    const string RootName = "KontrolNoktasi_KN7";
    static readonly Vector3 Camp = new Vector3(0f, 0f, 0f);
    static readonly Vector3 Nest = new Vector3(284f, 0f, 188f);
    const float SiteT = 0.5f; // kamp-yuva hattinin ortasi

    const string NoteTitle = "KN-7 Nöbet Kaydı";
    const string NoteBody =
        "3. gün - Tahliye konvoyu geçti. Son araçtı. Yolu kapattık; emir açık: kuzeydoğuya kimse geçmeyecek.\n\n" +
        "5. gün - Ormandan bir ışık geliyor. Yeşil. Gece nöbetinde Kemal ağaçların arasında birinin durduğunu söyledi. Durmuyormuş, sallanıyormuş.\n\n" +
        "6. gün - Barikatı kuzeye bakan tarafa taşıdık. Çavuş 'salgın' diyor. Salgın insanı sürüklemez.\n\n" +
        "7. gün - Sabah torbalardan biri boştu. Fermuar İÇERİDEN açılmış. İzler ormana, ışığa doğru gidiyor.\n\n" +
        "8. gün - Telsiz cevap vermiyor. Sesleri artık gündüz de duyuyoruz.\n\n" +
        "Bunu kim bulursa: KUZEYDOĞUYA GİTMEYİN. Orada bir şey büyüyor ve onları çağırıyor.";

    // ================================================================== giris

    [MenuItem("Bozulma/Kontrol Noktasi/Kur")]
    static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[KN-7] Play modundan cik."); return; }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Fbx) == null) { Debug.LogError("[KN-7] " + Fbx + " yok."); return; }
        ConfigureTextures();
        var mats = BuildMaterials();
        ConfigureModel(mats);
        var pieces = BuildPieces();
        var loot = BuildLootTable();
        var root = Place(pieces, loot);
        FixMaterials(root);
        PaintRoad();
        ClearSite(root);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView != null)
            SceneView.lastActiveSceneView.Frame(new Bounds(root.transform.position + Vector3.up * 4f, Vector3.one * 50f), false);
        Debug.Log($"[KN-7] Kuruldu: {root.transform.position}. Sahneyi kaydetmeyi unutma.");
    }

    // ================================================================== varliklar

    static void ConfigureTextures()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art + "/Textures" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            bool normal = p.Contains("_Normal"), changed = false;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type) { ti.textureType = type; changed = true; }
            if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; changed = true; }
            bool alpha = p.Contains("DragMark") || p.Contains("ChainLink");
            if (p.Contains("ChainLink") && !ti.mipMapsPreserveCoverage) { ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.5f; changed = true; }
            if (!normal && ti.alphaIsTransparency != alpha) { ti.alphaIsTransparency = alpha; changed = true; }
            if (p.Contains("GateArm") && ti.wrapModeU != TextureWrapMode.Clamp) { ti.wrapModeU = TextureWrapMode.Clamp; changed = true; }
            if (changed) ti.SaveAndReimport();
        }
    }

    static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/{n}.png");

    static Material Lit(string name, Color color, float smooth, string baseTex = null, string normalTex = null, float metallic = 0f, bool smoothFromAlpha = true)
    {
        string dir = Art + "/Materials";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Art, "Materials");
        string path = $"{dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", color);
        m.SetTexture("_BaseMap", baseTex != null ? Tex(baseTex) : null);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        if (baseTex != null && smoothFromAlpha) { m.SetFloat("_SmoothnessTextureChannel", 1f); m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"); }
        else { m.SetFloat("_SmoothnessTextureChannel", 0f); m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"); }
        if (normalTex != null) { m.SetTexture("_BumpMap", Tex(normalTex)); m.EnableKeyword("_NORMALMAP"); }
        else { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Dictionary<string, Material> BuildMaterials()
    {
        var d = new Dictionary<string, Material>
        {
            ["M_CP_Sandbag"] = Lit("M_CP_Sandbag", Color.white, 1f, "T_Sandbag_BaseMap", "T_Sandbag_Normal"),
            ["M_CP_BodyBag"] = Lit("M_CP_BodyBag", Color.white, 1f, "T_BodyBag_BaseMap", "T_BodyBag_Normal"),
            ["M_CP_Metal"] = Lit("M_CP_Metal", new Color(0.2f, 0.21f, 0.19f), 0.35f, null, null, 0.7f),
            ["M_CP_GateArm"] = Lit("M_CP_GateArm", Color.white, 1f, "T_GateArm_BaseMap"),
            ["M_CP_Sign"] = Lit("M_CP_Sign", Color.white, 1f, "T_Sign_BaseMap"),
            ["M_CP_Note"] = Lit("M_CP_Note", Color.white, 1f, "T_Note_BaseMap"),
            ["M_CP_Board"] = Lit("M_CP_Board", new Color(0.3f, 0.2f, 0.11f), 0.3f),
            ["M_CP_Zip"] = Lit("M_CP_Zip", new Color(0.6f, 0.6f, 0.55f), 0.7f, null, null, 1f),
            ["M_CP_Concrete"] = Lit("M_CP_Concrete", Color.white, 1f, "T_Concrete_BaseMap", "T_Concrete_Normal"),
        };
        d["M_CP_Galv"] = Lit("M_CP_Galv", new Color(0.45f, 0.46f, 0.45f), 0.5f, null, null, 0.85f);
        d["M_CP_Hesco"] = Lit("M_CP_Hesco", Color.white, 1f, "T_Hesco_BaseMap", "T_Hesco_Normal");
        d["M_CP_Soil"] = Lit("M_CP_Soil", new Color(0.2f, 0.15f, 0.1f), 0.1f, null, "T_Sandbag_Normal");
        d["M_CP_Olive"] = Lit("M_CP_Olive", new Color(0.19f, 0.21f, 0.12f), 0.35f, null, null, 0.2f);
        var chain = Lit("M_CP_ChainLink", new Color(0.62f, 0.63f, 0.62f), 0.55f, "T_ChainLink_BaseMap", null, 0.8f, false);
        chain.SetFloat("_AlphaClip", 1f); chain.SetFloat("_Cutoff", 0.5f); chain.EnableKeyword("_ALPHATEST_ON");
        chain.SetFloat("_Cull", 0f); chain.doubleSidedGI = true; chain.renderQueue = (int)RenderQueue.AlphaTest;
        d["M_CP_ChainLink"] = chain;
        var lamp = Lit("M_CP_Lamp", new Color(0.9f, 0.9f, 0.85f), 0.8f);
        lamp.EnableKeyword("_EMISSION"); lamp.SetColor("_EmissionColor", new Color(1f, 0.93f, 0.78f) * 4f);
        lamp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        d["M_CP_Lamp"] = lamp;
        // Tabela UV'si Unity'de ayna gibi geliyor: yatay cevir
        d["M_CP_Sign"].SetTextureScale("_BaseMap", new Vector2(-1f, 1f)); d["M_CP_Sign"].SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
        // Suruklenme izi: alfa kesmeli (zemine golge dusurmez)
        var drag = Lit("M_CP_DragMark", Color.white, 0.55f, "T_DragMark_BaseMap", null, 0f, false);
        drag.SetFloat("_AlphaClip", 1f); drag.SetFloat("_Cutoff", 0.3f); drag.EnableKeyword("_ALPHATEST_ON");
        drag.renderQueue = (int)RenderQueue.AlphaTest;
        d["M_CP_DragMark"] = drag;
        AssetDatabase.SaveAssets();
        return d;
    }

    static void ConfigureModel(Dictionary<string, Material> mats)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
        mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true;
        mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
        mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
        mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk;
        mi.isReadable = false; mi.addCollider = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        foreach (var kv in mats) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        mi.SaveAndReimport();
    }

    /// <summary>FBX'teki her parcayi kendi prefab'ina ayirir (carpismali olanlara kutu collider).</summary>
    static Dictionary<string, GameObject> BuildPieces()
    {
        if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs/Environment", "Checkpoint");
        var noCollider = new HashSet<string> { "CP_DragMark", "CP_Clipboard", "CP_Fence_Torn" }; // yirtik citten gecilebilir
        var thin = new Dictionary<string, Vector3> { ["CP_FloodMast"] = new Vector3(0.12f, 1f, 0.12f) };
        var noShadow = new HashSet<string> { "CP_DragMark" };
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var result = new Dictionary<string, GameObject>();
        foreach (Transform child in model.transform)
        {
            var mf = child.GetComponent<MeshFilter>(); var mr = child.GetComponent<MeshRenderer>();
            if (mf == null || mr == null) continue;
            var go = new GameObject(child.name);
            var vis = new GameObject("Mesh");
            vis.transform.SetParent(go.transform, false);
            vis.transform.localRotation = child.localRotation;
            vis.transform.localScale = child.localScale;
            vis.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var r = vis.AddComponent<MeshRenderer>();
            r.sharedMaterials = mr.sharedMaterials;
            r.shadowCastingMode = noShadow.Contains(child.name) ? ShadowCastingMode.Off : ShadowCastingMode.On;
            if (!noCollider.Contains(child.name))
            {
                var b = mf.sharedMesh.bounds;
                var bc = vis.AddComponent<BoxCollider>(); bc.center = b.center;
                bc.size = thin.TryGetValue(child.name, out var k) ? Vector3.Scale(b.size, k) : b.size;
            }
            result[child.name] = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{child.name}.prefab");
            Object.DestroyImmediate(go);
        }
        return result;
    }

    static LootTableData BuildLootTable()
    {
        const string path = "Assets/_Project/Data/LootTable_Askeri.asset";
        var t = AssetDatabase.LoadAssetAtPath<LootTableData>(path);
        if (t == null) { t = ScriptableObject.CreateInstance<LootTableData>(); AssetDatabase.CreateAsset(t, path); }
        ItemData I(string n) => AssetDatabase.LoadAssetAtPath<ItemData>($"Assets/_Project/Data/{n}.asset");
        t.entries = new List<LootEntry>
        {
            new LootEntry { item = I("Ammo"), weight = 45, minAmount = 10, maxAmount = 24 },
            new LootEntry { item = I("Battery"), weight = 25, minAmount = 1, maxAmount = 2 },
            new LootEntry { item = I("Food"), weight = 15, minAmount = 1, maxAmount = 2 },
            new LootEntry { item = I("TemizSu"), weight = 15, minAmount = 1, maxAmount = 1 },
        };
        t.entries.RemoveAll(e => e.item == null);
        t.rollCount = 2;
        EditorUtility.SetDirty(t);
        AssetDatabase.SaveAssets();
        return t;
    }

    // ================================================================== yerlestirme

    static GameObject FindPrefab(string name)
    {
        foreach (var g in AssetDatabase.FindAssets(name + " t:Prefab"))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (System.IO.Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<GameObject>(p);
        }
        Debug.LogWarning("[KN-7] Prefab bulunamadi: " + name);
        return null;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    /// <summary>Prefab'in kendi yerel uzayindaki boyutu (dondurmeden once).</summary>
    static Vector3 LocalSize(GameObject prefab)
    {
        var tmp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        tmp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var s = WorldBounds(tmp).size;
        Object.DestroyImmediate(tmp);
        return s;
    }

    class Ctx
    {
        public Transform root; public Terrain terrain; public System.Random rnd;
        public readonly Dictionary<string, GameObject> pieces = new Dictionary<string, GameObject>();
        public float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        public float Ground(Vector3 w) => terrain != null ? terrain.SampleHeight(w) + terrain.transform.position.y : root.position.y;
    }

    /// <summary>Yerel (x, z)'ye yerlestirir, zemine oturtur (altini zemine hizalar).</summary>
    static GameObject Put(Ctx c, GameObject prefab, float x, float z, float yaw, Vector3? euler = null, float scale = 1f, float sink = 0.02f, Transform parent = null, bool obstacle = false, bool stripBodies = false)
    {
        if (prefab == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent != null ? parent : c.root);
        go.transform.localScale = prefab.transform.localScale * scale;
        go.transform.rotation = c.root.rotation * Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(euler ?? Vector3.zero);
        Vector3 w = c.root.TransformPoint(new Vector3(x, 0f, z));
        go.transform.position = w;
        var b = WorldBounds(go);
        // Hazir (ucuncu parti) prefab'larin pivotu modelden metrelerce kayik olabilir: modelin ortasini hedefe getir.
        if (!c.pieces.ContainsValue(prefab))
        {
            go.transform.position += new Vector3(w.x - b.center.x, 0f, w.z - b.center.z);
            b = WorldBounds(go);
        }
        float ground = c.Ground(new Vector3(b.center.x, 0f, b.center.z));
        go.transform.position += Vector3.up * (ground - b.min.y - sink);
        if (stripBodies) foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(rb);
        if (obstacle) AddObstacle(go);
        return go;
    }

    /// <summary>Nesnenin kendi yerel uzayindaki sinirlari (dondurulmus nesnede dunya AABB'si gibi sismez).</summary>
    static Bounds LocalBounds(GameObject go)
    {
        bool any = false; var lb = new Bounds();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = go.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (!any) { lb = new Bounds(p, Vector3.zero); any = true; } else lb.Encapsulate(p);
            }
        }
        return lb;
    }

    static void AddObstacle(GameObject go)
    {
        var b = LocalBounds(go);
        var holder = new GameObject("NavEngel");
        holder.transform.SetParent(go.transform, false);
        holder.transform.localPosition = b.center;
        var ob = holder.AddComponent<NavMeshObstacle>();
        ob.shape = NavMeshObstacleShape.Box;
        ob.size = new Vector3(Mathf.Max(0.3f, b.size.x), b.size.y, Mathf.Max(0.3f, b.size.z));
        ob.carving = true; ob.carveOnlyStationary = true;
    }

    static void EnsureCollider(GameObject go)
    {
        if (go == null || go.GetComponentInChildren<Collider>() != null) return;
        var b = LocalBounds(go);
        var bc = go.AddComponent<BoxCollider>();
        bc.center = b.center; bc.size = b.size;
    }

    /// <summary>Uzun ekseni yerel Z'ye hizalamak icin gereken ek yaw (0 ya da 90).</summary>
    static float AlongZ(GameObject prefab) { var s = LocalSize(prefab); return s.x > s.z ? 90f : 0f; }

    /// <summary>Parcanin onu (Blender'da -Y) Unity'de hangi yone bakiyor: alt-mesh 0'in ortalama normali.</summary>
    static Vector3 FrontDir(GameObject piece)
    {
        var mf = piece.GetComponentInChildren<MeshFilter>(); var m = mf.sharedMesh;
        var n = m.normals; var tris = m.GetTriangles(0); Vector3 sum = Vector3.zero;
        for (int i = 0; i < tris.Length; i += 3) sum += n[tris[i]];
        var d = mf.transform.TransformDirection(sum); d.y = 0f;
        return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.back;
    }

    /// <summary>Belirli malzemeli alt-mesh'in ortalama yatay normali (prefab uzayinda).</summary>
    static Vector3 SubmeshFront(GameObject piece, string matName)
    {
        var mf = piece.GetComponentInChildren<MeshFilter>(); var mr = mf.GetComponent<MeshRenderer>(); var m = mf.sharedMesh;
        int sub = System.Array.FindIndex(mr.sharedMaterials, x => x != null && x.name == matName);
        if (sub < 0) return Vector3.forward;
        var n = m.normals; var tris = m.GetTriangles(sub); Vector3 sum = Vector3.zero;
        for (int i = 0; i < tris.Length; i += 3) sum += n[tris[i]];
        var d = mf.transform.TransformDirection(sum); d.y = 0f;
        return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
    }

    static GameObject Group(Ctx c, string name)
    {
        var g = new GameObject(name); g.transform.SetParent(c.root, false); return g;
    }

    static GameObject Place(Dictionary<string, GameObject> pieces, LootTableData loot)
    {
        var old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        var c = new Ctx { terrain = Terrain.activeTerrain, rnd = new System.Random(77) };
        foreach (var kv in pieces) c.pieces[kv.Key] = kv.Value;
        Vector3 site = Vector3.Lerp(Camp, Nest, SiteT);
        Vector3 dir = (Nest - Camp); dir.y = 0f; dir.Normalize();
        var rootGo = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(rootGo, "KN-7");
        c.root = rootGo.transform;
        site.y = c.Ground(site);
        c.root.SetPositionAndRotation(site, Quaternion.LookRotation(dir)); // +Z: yuvaya dogru, -Z: kampa dogru

        var P = new Dictionary<string, GameObject>();
        GameObject F(string n) { if (!P.TryGetValue(n, out var p)) P[n] = p = FindPrefab(n); return p; }

        // ---------------- Cevre: tel orgu cit (x -17..17, z -3..27), guneyde ana kapi, kuzeyde barikatli gecit + yirtik panel
        const float X0 = -17f, X1 = 17f, Z0 = -3f, Z1 = 27f;
        var fence = Group(c, "CevreCiti").transform;
        // Parca yonlerini olcerek bul: panel hangi yerel X yonune uzaniyor, dikenli tel kolu hangi yone (dis) bakiyor
        var fmf = pieces["CP_Fence"].GetComponentInChildren<MeshFilter>();
        Vector3 fc = fmf.transform.TransformPoint(fmf.sharedMesh.bounds.center);
        Vector3 runL = new Vector3(Mathf.Sign(fc.x), 0f, 0f), outL = new Vector3(0f, 0f, Mathf.Sign(fc.z));
        var cmf = pieces["CP_Concertina"].GetComponentInChildren<MeshFilter>();
        Vector3 coilL = new Vector3(Mathf.Sign(cmf.transform.TransformPoint(cmf.sharedMesh.bounds.center).x), 0f, 0f);

        // a->b boyunca 3 m'lik paneller; outward: dis yon (yerel). torn: yirtik panel sirasi, lean: egik panel sirasi
        void FenceRun(Vector2 a, Vector2 b, Vector2 outward, int torn = -1, int lean = -1, bool endPost = true)
        {
            Vector3 d = new Vector3(b.x - a.x, 0f, b.y - a.y); float len = d.magnitude; d /= len;
            Vector3 o = new Vector3(outward.x, 0f, outward.y);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 3f));
            float yaw = Vector3.SignedAngle(runL, d, Vector3.up);
            bool flip = Vector3.Dot(Quaternion.Euler(0f, yaw, 0f) * outL, o) < 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 start = new Vector3(a.x, 0f, a.y) + d * (3f * i);
                Vector3 at = flip ? start + d * 3f : start; float y = flip ? yaw + 180f : yaw;
                var piece = i == torn ? pieces["CP_Fence_Torn"] : pieces["CP_Fence"];
                Vector3 tilt = i == lean ? new Vector3(c.R(9f, 14f) * (c.R(0f, 1f) > 0.5f ? 1f : -1f) * Mathf.Sign(runL.x), 0f, 0f) : Vector3.zero;
                var g = Put(c, piece, at.x, at.z, y + c.R(-0.6f, 0.6f), tilt, 1f, 0.06f, fence, i != torn);
                if (g != null) g.name = i == torn ? "Cit_Yirtik" : "Cit";
            }
            if (endPost)
            {
                Vector3 e = new Vector3(a.x, 0f, a.y) + d * (3f * n);
                Put(c, pieces["CP_FencePost"], e.x, e.z, flip ? yaw + 180f : yaw, null, 1f, 0.06f, fence);
            }
        }
        void CoilRun(Vector2 a, Vector2 b)
        {
            Vector3 d = new Vector3(b.x - a.x, 0f, b.y - a.y); float len = d.magnitude; d /= len;
            float yaw = Vector3.SignedAngle(coilL, d, Vector3.up);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.9f));
            for (int i = 0; i < n; i++)
            {
                Vector3 at = new Vector3(a.x, 0f, a.y) + d * (2.9f * i);
                Put(c, pieces["CP_Concertina"], at.x, at.z, yaw + c.R(-3f, 3f), null, 1f, 0.05f, fence);
            }
        }
        void HescoRun(Vector2 a, int count, Vector2 dir, int doubleFirst = 0)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 p = a + dir * (1.07f * i + 0.53f);
                var h = Put(c, pieces["CP_Hesco"], p.x, p.y, c.R(-2f, 2f), null, 1f, 0.04f, fence, true);
                if (h != null && i < doubleFirst)
                {
                    var h2 = Put(c, pieces["CP_Hesco"], p.x, p.y, c.R(-2f, 2f), null, 1f, 0f, fence);
                    if (h2 != null) h2.transform.position += Vector3.up * (WorldBounds(h).max.y - WorldBounds(h2).min.y - 0.03f);
                }
            }
        }

        // Guney (kamp yonu): ortada kapi, iki yaninda HESCO, koselere tel orgu; onde jilet tel
        HescoRun(new Vector2(-4.6f, Z0), 6, Vector2.left, 2);
        HescoRun(new Vector2(4.6f, Z0), 6, Vector2.right, 2);
        FenceRun(new Vector2(X0, Z0), new Vector2(-11f, Z0), Vector2.down);
        FenceRun(new Vector2(11f, Z0), new Vector2(X1, Z0), Vector2.down);
        CoilRun(new Vector2(-16.5f, Z0 - 1.6f), new Vector2(-5.2f, Z0 - 1.6f));
        CoilRun(new Vector2(5.2f, Z0 - 1.6f), new Vector2(16.5f, Z0 - 1.6f));
        // Bati / dogu
        FenceRun(new Vector2(X0, Z0), new Vector2(X0, Z1), Vector2.left, -1, 6, false);
        FenceRun(new Vector2(X1, Z0), new Vector2(X1, Z1), Vector2.right, -1, 3, false);
        // Kuzey (yuva yonu): ortada barikatli yol gecidi; dogudaki ikinci panel disariya dogru yirtilmis
        FenceRun(new Vector2(X0, Z1), new Vector2(-5f, Z1), Vector2.up);
        FenceRun(new Vector2(5f, Z1), new Vector2(X1, Z1), Vector2.up, 1);
        CoilRun(new Vector2(-4.4f, Z1 + 1.4f), new Vector2(4.6f, Z1 + 1.4f));

        // --- Ana kapi: bariyer (kalkik kalmis) + kapi kulubesi yerine kum torbasi
        var gate = Group(c, "Kapi").transform;
        float post = -3.4f;
        var armMesh = pieces["CP_GateArm"].GetComponentInChildren<MeshFilter>();
        float armSign = Mathf.Sign(armMesh.transform.TransformPoint(armMesh.sharedMesh.bounds.center).x); // kol +X'e mi uzaniyor
        float gy = armSign > 0f ? 0f : 180f;
        Put(c, pieces["CP_GatePost"], post, Z0, gy, parent: gate, obstacle: true);
        var arm = Put(c, pieces["CP_GateArm"], post, Z0, gy, new Vector3(0f, 0f, 72f * armSign), parent: gate); // kalkik kalmis
        if (arm != null)
        {
            Vector3 hinge = c.root.TransformPoint(new Vector3(post, 0f, Z0)); hinge.y = c.Ground(hinge) + 1.12f;
            arm.transform.position = hinge;
        }
        Put(c, pieces["CP_GateRest"], post + 4.4f, Z0, 0f, parent: gate);
        // Kapinin disinda zikzak beton bariyerler, biri devrilmis
        foreach (var (x, z, yaw, tip) in new[] { (-6.3f, -9f, 0f, 0f), (-4.25f, -9.1f, 3f, 0f), (-2.2f, -9f, -4f, 0f),
                                                 (2.2f, -14f, 2f, 0f), (4.25f, -14.1f, -3f, 0f), (6.4f, -13.6f, 24f, 0f),
                                                 (-1.0f, -16.6f, 63f, 82f), (-3.4f, 25.2f, 0f, 0f), (3.6f, 25f, -6f, 0f) })
            Put(c, pieces["CP_Barrier"], x, z, yaw + c.R(-2f, 2f), new Vector3(tip, 0f, 0f), parent: gate, obstacle: tip == 0f);
        // Ic savunma hatti (kuzeye bakar)
        foreach (var (x, z, yaw, curve) in new[] { (-8.8f, 18f, 0f, false), (-4.4f, 18.6f, 8f, false), (5f, 18.2f, -6f, false), (8.6f, 16.4f, -40f, true), (-5.6f, -1.6f, 0f, false) })
            Put(c, pieces[curve ? "CP_Sandbags_Curve" : "CP_Sandbags"], x, z, yaw, parent: gate, obstacle: true);

        // --- Konteynerler (ic kenarlarda; biri ust uste)
        var cont = Group(c, "Konteynerler").transform;
        float cz = AlongZ(F("PfCont40FBeige"));
        var c1 = Put(c, F("PfCont40FBeige"), -12.6f, 6.5f, cz + 2f, parent: cont, obstacle: true); EnsureCollider(c1);
        var c2 = Put(c, F("PfCont20FBlue"), -12.8f, 4.5f, cz - 3f, parent: cont); EnsureCollider(c2);
        if (c1 != null && c2 != null) c2.transform.position += Vector3.up * (WorldBounds(c1).max.y - WorldBounds(c2).min.y);
        var c3 = Put(c, F("PfCont20FBeige"), 13.2f, 3.8f, AlongZ(F("PfCont20FBeige")) - 2f, parent: cont, obstacle: true); EnsureCollider(c3);
        var c4 = Put(c, F("PfCont40FBlue"), 13.4f, 15.5f, AlongZ(F("PfCont40FBlue")) + 8f, parent: cont, obstacle: true); EnsureCollider(c4);

        // --- Gozetleme kulesi (kuzeybati kosesi, yuvaya bakar) + arizali projektor
        var tower = Put(c, F("TOWER_2"), -13.6f, 23.4f, 20f, parent: c.root, obstacle: true); EnsureCollider(tower);
        if (tower != null)
        {
            tower.name = "GozetlemeKulesi";
            var tb = WorldBounds(tower);
            var lgo = new GameObject("Projektor");
            lgo.transform.SetParent(tower.transform, true);
            lgo.transform.position = new Vector3(tb.center.x, tb.max.y - 0.6f, tb.center.z);
            Vector3 aim = c.root.TransformPoint(new Vector3(4f, 0f, 30f)); aim.y = c.Ground(aim);
            lgo.transform.rotation = Quaternion.LookRotation(aim - lgo.transform.position);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Spot; l.spotAngle = 55f; l.innerSpotAngle = 26f; l.range = 40f; l.intensity = 9f;
            l.color = new Color(1f, 0.93f, 0.8f); l.shadows = LightShadows.Soft;
            var fl = lgo.AddComponent<BrokenLightFlicker>();
            var so = new SerializedObject(fl); so.FindProperty("baseIntensity").floatValue = 9f; so.ApplyModifiedPropertiesWithoutUndo();
        }

        // --- Jenerator + projektor direkleri (biri titreyerek calisiyor, kuzeydeki sonmus)
        var power = Group(c, "Enerji").transform;
        var gen = Put(c, pieces["CP_Generator"], -7.8f, 1.2f, 90f, parent: power, obstacle: true);
        foreach (var (x, z, yaw, aimX, aimZ, alive) in new[] { (-9.6f, 2.8f, 0f, 0f, 12f, true), (7.2f, 24.8f, 0f, 9f, 34f, false) })
        {
            var mast = Put(c, pieces["CP_FloodMast"], x, z, yaw, parent: power);
            if (mast == null) continue;
            Vector3 aim = c.root.TransformPoint(new Vector3(aimX, 0f, aimZ)); aim.y = c.Ground(aim);
            Vector3 flat = aim - mast.transform.position; flat.y = 0f;
            Vector3 lampFront = SubmeshFront(pieces["CP_FloodMast"], "M_CP_Lamp"); // lambalarin baktigi yon (prefab uzayi)
            mast.transform.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(lampFront, flat, Vector3.up), 0f);
            var mb = WorldBounds(mast);
            Vector3 head = new Vector3(mb.center.x, mb.max.y - 0.2f, mb.center.z);
            var mr = mast.GetComponentInChildren<MeshRenderer>();
            if (!alive)
            {
                var ms = mr.sharedMaterials;
                for (int k = 0; k < ms.Length; k++) if (ms[k] != null && ms[k].name == "M_CP_Lamp") ms[k] = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Materials/M_CP_Metal.mat");
                mr.sharedMaterials = ms;
                continue;
            }
            var lg = new GameObject("ProjektorIsigi"); lg.transform.SetParent(mast.transform, true);
            lg.transform.position = head; lg.transform.rotation = Quaternion.LookRotation(aim - head);
            var l = lg.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 70f; l.innerSpotAngle = 35f; l.range = 30f; l.intensity = 7f;
            l.color = new Color(1f, 0.95f, 0.85f); l.shadows = LightShadows.Soft;
            var fl = lg.AddComponent<BrokenLightFlicker>();
            var so = new SerializedObject(fl);
            so.FindProperty("baseIntensity").floatValue = 7f; so.FindProperty("bulbRenderer").objectReferenceValue = mr;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // --- Kamp: cadirlar, masa, not, fener, dolaplar
        var camp = Group(c, "Kamp").transform;
        var tent1 = Put(c, F("TENT"), -8f, 11f, 80f, parent: camp, obstacle: true); EnsureCollider(tent1);
        var tent2 = Put(c, F("TENT"), 7.5f, 9.5f, -95f, new Vector3(0f, 0f, 9f), 1f, 0.25f, camp, true); EnsureCollider(tent2); // cokmus
        var table = Put(c, F("TABLE_1"), -4.2f, 8.2f, 12f, parent: camp); EnsureCollider(table);
        if (table != null)
        {
            var tb = WorldBounds(table);
            Vector3 top = new Vector3(tb.center.x, tb.max.y, tb.center.z);
            GameObject OnTable(GameObject prefab, Vector3 off, float yaw, Vector3? eul = null)
            {
                if (prefab == null) return null;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, camp);
                g.transform.rotation = c.root.rotation * Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(eul ?? Vector3.zero);
                g.transform.position = top + c.root.rotation * off;
                var gb = WorldBounds(g); g.transform.position += Vector3.up * (top.y - gb.min.y);
                foreach (var rb in g.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(rb);
                return g;
            }
            var clip = OnTable(pieces["CP_Clipboard"], new Vector3(-0.15f, 0f, 0.05f), 18f);
            OnTable(F("walkie"), new Vector3(0.35f, 0f, 0.15f), 70f, new Vector3(0f, 0f, 90f));
            OnTable(F("firstaid"), new Vector3(0.3f, 0f, -0.25f), -20f);
            var lantern = OnTable(F("FCP_Lantern_Type1_Color1"), new Vector3(-0.55f, 0f, -0.2f), 0f);
            if (lantern != null)
            {
                var lg = new GameObject("FenerIsigi"); lg.transform.SetParent(lantern.transform, false);
                lg.transform.position = WorldBounds(lantern).center;
                var ll = lg.AddComponent<Light>(); ll.type = LightType.Point; ll.range = 6f; ll.intensity = 1.6f; ll.color = new Color(1f, 0.72f, 0.4f); ll.shadows = LightShadows.None;
                var ff = lg.AddComponent<FireFlicker>();
                var so = new SerializedObject(ff); so.FindProperty("baseIntensity").floatValue = 1.6f; so.FindProperty("flickerAmount").floatValue = 0.35f; so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (clip != null)
            {
                clip.name = "NotPanosu_KN7";
                var sc = clip.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 1.7f;
                var note = clip.AddComponent<NoteInteractable>();
                var so = new SerializedObject(note);
                so.FindProperty("title").stringValue = NoteTitle;
                so.FindProperty("body").stringValue = NoteBody;
                so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Cinzel/static/Cinzel-SemiBold SDF.asset");
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        // Yagma: cadirdaki pasli dolaplar ve sandik
        GameObject Lootable(GameObject prefab, float x, float z, float yaw)
        {
            var g = Put(c, prefab, x, z, yaw, parent: camp); if (g == null) return null;
            EnsureCollider(g);
            var holder = new GameObject(prefab.name + "_Yagma");
            holder.transform.SetParent(camp, false);
            holder.transform.position = WorldBounds(g).center;
            g.transform.SetParent(holder.transform, true);
            var trig = holder.AddComponent<SphereCollider>(); trig.isTrigger = true; trig.radius = 1.6f;
            var lc = holder.AddComponent<LootContainer>();
            var so = new SerializedObject(lc); so.FindProperty("lootTable").objectReferenceValue = loot; so.ApplyModifiedPropertiesWithoutUndo();
            return holder;
        }
        Lootable(F("locker_rusty_a"), -9.6f, 8.6f, 90f);
        Lootable(F("locker_rusty_b"), -9.7f, 9.6f, 90f);
        Lootable(F("FCP_WoodenCrate_Type1__Color1"), 10f, 5f, 25f);
        foreach (var (x, z, yaw) in new[] { (9.6f, 6.3f, 5f), (10.4f, 5.9f, 40f) }) { var cr = Put(c, F("FCP_WoodenCrate_Type1__Color1"), x, z, yaw, parent: camp); EnsureCollider(cr); }
        Put(c, F("FCP_Bedroll_Type1_Color1"), -7.6f, 12.4f, 85f, parent: camp);
        Put(c, F("FCP_Backpack_Type1_Color1"), -6.4f, 9.2f, 140f, new Vector3(0f, 0f, 75f), parent: camp);
        foreach (var (p, x, z) in new[] { ("BARREL_YELLOW", 15.6f, 0f), ("BARREL_ALUM", 15.7f, -1.1f), ("BARREL_YELLOW", -9.4f, -0.6f), ("BARREL_ALUM", -10.4f, -0.4f) })
        { var b = Put(c, F(p), x, z, c.R(0, 360), parent: camp); EnsureCollider(b); }
        var bar = Put(c, F("BARREL_ALUM"), -6.2f, 3.8f, 30f, new Vector3(90f, 0f, 0f), parent: camp); EnsureCollider(bar); // devrik
        // Gercek toplanabilirler
        Put(c, F("Pickup_Ammo_01"), -3.6f, 7.4f, 30f, parent: camp);
        Put(c, F("Pickup_Battery_03"), 6.2f, 14.6f, 0f, parent: camp);

        // --- Ceset torbalari ve suruklenme izi (bos torbadan ormana)
        var bodies = Group(c, "Cesetler").transform;
        for (int i = 0; i < 5; i++)
            Put(c, pieces["CP_BodyBag"], 3.4f + i * 0.85f, 12.5f + c.R(-0.25f, 0.25f), 90f + c.R(-8f, 8f), parent: bodies, sink: 0.03f);
        var open = Put(c, pieces["CP_BodyBag_Open"], 7.9f, 13.2f, 70f, parent: bodies, sink: 0.0f);
        // iz bos torbadan kuzey citindeki yirtiga gider
        var drag = Put(c, pieces["CP_DragMark"], 8.3f, 14.2f, 14f, parent: bodies, sink: -0.01f);
        Put(c, pieces["CP_DragMark"], 10.2f, 21.8f, -4f, parent: bodies, sink: -0.01f);
        Put(c, pieces["CP_DragMark"], 9.6f, 29.4f, 10f, parent: bodies, sink: -0.01f);

        // --- Araclar
        var cars = Group(c, "Araclar").transform;
        var car1 = Put(c, F("Prop_Car1_DM"), -1.5f, -20f, 35f, new Vector3(LocalSize(F("Prop_Car1_DM")).x > LocalSize(F("Prop_Car1_DM")).z ? 88f : 0f, 0f, LocalSize(F("Prop_Car1_DM")).x > LocalSize(F("Prop_Car1_DM")).z ? 0f : 88f), parent: cars, obstacle: true); EnsureCollider(car1); // uzun ekseni etrafinda yan yatmis
        var car2 = Put(c, F("Prop_Car_A"), 5.5f, -27f, -160f, parent: cars, obstacle: true); EnsureCollider(car2);

        // --- Kuzeye bakan son savunma hatti: tahta barikatlar + yerde bos kovanlar
        var def = Group(c, "SavunmaHatti").transform;
        foreach (var (p, x, z, yaw) in new[] { ("Barricade_01", -2.4f, 26.6f, 0f), ("Barricade_02", 1.6f, 26.9f, 6f) })
        { var b = Put(c, F(p), x, z, yaw + AlongZ(F(p)) + 90f, parent: def, obstacle: true); EnsureCollider(b); }
        var casing = F("Bullet_Casing");
        for (int i = 0; i < 28; i++)
            Put(c, casing, c.R(-8f, 6f), c.R(16.5f, 21f), c.R(0, 360), new Vector3(90f, 0f, 0f), 1f, 0f, def, false, true);

        // --- Tabelalar: biri kampa, biri yuvaya bakar
        var signs = Group(c, "Tabelalar").transform;
        var front = FrontDir(pieces["CP_Sign"]);
        float signFix = Vector3.SignedAngle(front, Vector3.forward, Vector3.up);
        Put(c, pieces["CP_Sign"], -4.2f, -30f, signFix + 8f, parent: signs);   // kampa bakan (-Z)
        Put(c, pieces["CP_Sign"], 3.8f, 30f, signFix + 180f - 5f, parent: signs);            // yuvaya bakan (+Z)

        // --- Ses
        var wind = F("3D_WindHowl");
        if (wind != null)
        {
            var w = (GameObject)PrefabUtility.InstantiatePrefab(wind, c.root);
            w.transform.localPosition = new Vector3(0f, 3f, 5f);
            foreach (var a in w.GetComponentsInChildren<AudioSource>()) { a.spatialBlend = 1f; a.minDistance = 6f; a.maxDistance = 50f; a.rolloffMode = AudioRolloffMode.Linear; }
        }

        // --- Gezen Oncu'ler
        var zone = rootGo.AddComponent<EnemyGuardZone>();
        var zso = new SerializedObject(zone);
        zso.FindProperty("kind").enumValueIndex = 0; // Oncu
        zso.FindProperty("guards").vector3IntValue = new Vector3Int(1, 2, 2);
        zso.FindProperty("spawnRing").vector2Value = new Vector2(8f, 24f);
        zso.FindProperty("leashRadius").floatValue = 32f;
        zso.ApplyModifiedPropertiesWithoutUndo();

        foreach (Transform t in c.root.GetComponentsInChildren<Transform>())
            if (t.GetComponent<Renderer>() != null && t.GetComponentInParent<Light>() == null)
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

        Debug.Log($"[KN-7] Yer {site}, yon {dir}. Konteyner boyu {(c1 != null ? WorldBounds(c1).size.ToString() : "-")}, kule {(tower != null ? WorldBounds(tower).size.ToString() : "-")}, " +
                  $"blok {LocalSize(F("Struct_FloodWall_A"))}, cadir {LocalSize(F("TENT"))}, masa {LocalSize(F("TABLE_1"))}, araba {LocalSize(F("Prop_Car1_DM"))}");
        return rootGo;
    }

    // ================================================================== alan temizligi

    /// <summary>Kontrol noktasi ve yol uzerindeki arazi agaclarini kaldirir; KN-7 nesnelerine gomulen sahne nesnelerini (kaya vb.) kapatir (Undo ile geri alinabilir).</summary>
    static void ClearSite(GameObject root)
    {
        var terrain = Terrain.activeTerrain;
        Vector3 site = root.transform.position;
        Vector3 a = Camp + (Nest - Camp).normalized * 26f, b = Nest - (Nest - Camp).normalized * 24f;
        if (terrain != null)
        {
            var td = terrain.terrainData; Undo.RegisterCompleteObjectUndo(td, "KN-7 agaclar");
            Vector3 o = terrain.transform.position, sz = td.size;
            Vector2 A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z), d = (B - A).normalized, n = new Vector2(-d.y, d.x); float len = (B - A).magnitude;
            var keep = new List<TreeInstance>(); int removed = 0;
            foreach (var t in td.treeInstances)
            {
                Vector3 w = Vector3.Scale(t.position, sz) + o;
                Vector2 p = new Vector2(w.x, w.z) - A; float along = Vector2.Dot(p, d);
                bool onRoad = along > -3f && along < len + 3f && Mathf.Abs(Vector2.Dot(p, n) - Bend(Mathf.Clamp01(along / len))) < 4.5f;
                bool inSite = Vector2.Distance(new Vector2(w.x, w.z), new Vector2(site.x, site.z)) < 34f;
                if (onRoad || inSite) { removed++; continue; }
                keep.Add(t);
            }
            td.SetTreeInstances(keep.ToArray(), true);
            var tc = terrain.GetComponent<TerrainCollider>(); if (tc != null) { tc.enabled = false; tc.enabled = true; }
            Debug.Log($"[KN-7] {removed} agac kaldirildi.");
        }
        // KN-7 parcalarina gomulen sahne nesneleri
        var mine = root.GetComponentsInChildren<Renderer>().Where(r => r.bounds.size.magnitude > 1.5f).Select(r => r.bounds).ToList();
        var hidden = new List<string>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r.transform.IsChildOf(root.transform) || r is ParticleSystemRenderer) continue;
            var top = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject) ?? r.gameObject;
            if (top.GetComponentInChildren<Terrain>() != null || top.transform.parent == null && top.GetComponentsInChildren<Transform>().Length > 40) continue; // buyuk gruplara dokunma
            var rb = r.bounds;
            if ((rb.center - site).sqrMagnitude > 60f * 60f && !IsNature(top.name)) continue;
            bool hit = false; foreach (var m in mine) if (Shrink(m, 0.3f).Intersects(Shrink(rb, 0.3f))) { hit = true; break; }
            // Sahne nesnesi olarak duran agac/kaya: kontrol noktasinin icinde ya da yolun ustundeyse kaldir
            if (!hit && IsNature(top.name))
            {
                Vector3 c0 = top.transform.position;
                Vector2 q = new Vector2(c0.x - a.x, c0.z - a.z), dd = new Vector2(b.x - a.x, b.z - a.z); float ln = dd.magnitude; dd /= ln;
                float al = Vector2.Dot(q, dd);
                bool onRoad = al > -3f && al < ln + 3f && Mathf.Abs(Vector2.Dot(q, new Vector2(-dd.y, dd.x)) - Bend(Mathf.Clamp01(al / ln))) < 4.5f;
                Vector3 loc = root.transform.InverseTransformPoint(c0);
                bool inSite = Mathf.Abs(loc.x) < 19.5f && loc.z > -34f && loc.z < 33f;
                hit = onRoad || inSite;
            }
            if (!hit || !top.activeSelf || WorldBounds(top).size.magnitude > 25f) continue; // koy/bina gibi buyuk nesneleri kapatma
            Undo.RecordObject(top, "KN-7 cakisan"); top.SetActive(false); hidden.Add(top.name);
        }
        if (hidden.Count > 0) Debug.Log("[KN-7] Cakisan sahne nesneleri kapatildi: " + string.Join(", ", hidden.Distinct()));
    }

    static bool IsNature(string n)
    {
        n = n.ToLowerInvariant();
        return n.Contains("conifer") || n.Contains("tree") || n.Contains("pine") || n.Contains("birch") || n.Contains("bush") || n.Contains("rock") || n.Contains("stone") || n.Contains("oak");
    }

    static Bounds Shrink(Bounds b, float k) { b.extents *= 1f - k; return b; }

    // ================================================================== onizleme

    [MenuItem("Bozulma/Kontrol Noktasi/Onizleme Goruntusu")]
    static void Preview()
    {
        var root = GameObject.Find(RootName); if (root == null) { Debug.LogWarning("[KN-7] Once kur."); return; }
        var t = root.transform;
        var shots = new[] { ("A", new Vector3(-26f, 18f, -30f)), ("B", new Vector3(24f, 14f, 32f)), ("C", new Vector3(-6f, 2.2f, -34f)) };
        foreach (var (n, off) in shots)
        {
            var go = new GameObject("KN7_OnizlemeKamerasi") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = 55f; cam.farClipPlane = 600f;
            go.transform.position = t.TransformPoint(off);
            go.transform.LookAt(t.TransformPoint(new Vector3(0f, 1f, 2f)));
            var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes($"Temp/KN7_{n}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
        Debug.Log("[KN-7] Onizleme Temp/KN7_A/B/C.png");
    }

    // ================================================================== malzeme duzeltme

    /// <summary>
    /// URP'de calismayan (pembe) malzemeleri bulur ve URP/Lit kopyalariyla degistirir. Ucuncu parti varliklara dokunmaz:
    /// kopyalar Checkpoint/Materials/Converted altina yazilir, sadece bu kurulumdaki sahne nesnelerine atanir.
    /// </summary>
    internal static void FixMaterials(GameObject root)
    {
        string dir = Art + "/Materials/Converted";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Art + "/Materials", "Converted");
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var cache = new Dictionary<Material, Material>();
        var seen = new Dictionary<string, bool>();
        int fixedCount = 0;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i]; if (m == null) continue;
                bool broken = IsBroken(m.shader);
                seen[m.shader != null ? m.shader.name : "(yok)"] = broken;
                if (!broken) continue;
                if (!cache.TryGetValue(m, out var conv))
                {
                    string path = $"{dir}/{m.name}_URP.mat";
                    conv = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (conv == null) { conv = new Material(lit); AssetDatabase.CreateAsset(conv, path); }
                    conv.shader = lit;
                    Texture T(params string[] names) { foreach (var n in names) if (m.HasProperty(n) && m.GetTexture(n) != null) return m.GetTexture(n); return null; }
                    var baseTex = T("_BaseMap", "_MainTex", "_Albedo", "_BaseColorMap");
                    conv.SetTexture("_BaseMap", baseTex);
                    string stName = m.HasProperty("_MainTex") ? "_MainTex" : m.HasProperty("_BaseMap") ? "_BaseMap" : null;
                    if (stName != null) { conv.SetTextureScale("_BaseMap", m.GetTextureScale(stName)); conv.SetTextureOffset("_BaseMap", m.GetTextureOffset(stName)); }
                    Color col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                    conv.SetColor("_BaseColor", col);
                    var nrm = T("_BumpMap", "_NormalMap", "_Normal");
                    if (nrm != null) { conv.SetTexture("_BumpMap", nrm); conv.EnableKeyword("_NORMALMAP"); }
                    var mg = T("_MetallicGlossMap", "_Spc", "_MaskMap");
                    if (mg != null) { conv.SetTexture("_MetallicGlossMap", mg); conv.EnableKeyword("_METALLICSPECGLOSSMAP"); conv.SetFloat("_Smoothness", 0.8f); }
                    else { conv.SetFloat("_Metallic", 0f); conv.SetFloat("_Smoothness", 0.25f); }
                    EditorUtility.SetDirty(conv);
                    cache[m] = conv;
                }
                mats[i] = conv; changed = true; fixedCount++;
            }
            if (changed) { r.sharedMaterials = mats; PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[KN-7] Malzeme kontrolu: {string.Join(", ", seen.Select(kv => kv.Key + (kv.Value ? " [BOZUK]" : "")))}. {fixedCount} yuva {cache.Count} URP kopyasiyla degistirildi.");
    }

    static bool IsBroken(Shader s)
    {
        if (s == null || s.name == "Hidden/InternalErrorShader") return true;
        if (!s.isSupported || ShaderUtil.ShaderHasError(s)) return true;
        // URP'de karsiligi olmayan eski (built-in) shader'lar: derlenir ama hic cizilmez/pembe gorunur.
        if (s.name.StartsWith("Flooded_Grounds/") || s.name == "Standard" || s.name.StartsWith("Legacy Shaders/")) return true;
        // Shader Graph: URP hedefi yoksa pembe. Aksi halde saglam say.
        return s.name.StartsWith("Shader Graphs/") && s.FindPassTagValue(0, new ShaderTagId("LightMode")).name == "";
    }

    // ================================================================== toprak yol

    /// <summary>Yolun hattan sapmasi (metre); kontrol noktasinda (t=0.5) sifir, gecitten duz gecer.</summary>
    static float Bend(float t) => (Mathf.Sin(t * Mathf.PI * 2f) * 7f + (Mathf.PerlinNoise(t * 9f, 3.1f) - 0.5f) * 5f) * Mathf.Clamp01(Mathf.Abs(t - SiteT) / 0.09f);

    /// <summary>Kamptan kontrol noktasina ve yuvaya uzanan, kenarlari kirik toprak/cakil yol boyar.</summary>
    static void PaintRoad()
    {
        var terrain = Terrain.activeTerrain; if (terrain == null) return;
        var td = terrain.terrainData;
        var layers = td.terrainLayers;
        int target = System.Array.FindIndex(layers, l => l != null && l.name.ToLowerInvariant().Contains("gravel"));
        if (target < 0) target = System.Array.FindIndex(layers, l => l != null && l.name.ToLowerInvariant().Contains("dir"));
        if (target < 0) { Debug.LogWarning("[KN-7] Yol icin zemin katmani yok."); return; }
        Undo.RegisterCompleteObjectUndo(td, "KN-7 yol");

        Vector3 a = Camp + (Nest - Camp).normalized * 26f, b = Nest - (Nest - Camp).normalized * 24f;
        Vector3 o = terrain.transform.position; int res = td.alphamapResolution;
        float px = res / td.size.x;
        Vector2 A = new Vector2(a.x - o.x, a.z - o.z) * px, B = new Vector2(b.x - o.x, b.z - o.z) * px;
        Vector2 dirv = (B - A).normalized, nrm = new Vector2(-dirv.y, dirv.x);
        float len = (B - A).magnitude, halfW = 2.6f * px, soft = 1.6f * px;
        int x0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(A.x, B.x) - 20 * px), 0, res - 1), x1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(A.x, B.x) + 20 * px), 0, res - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(A.y, B.y) - 20 * px), 0, res - 1), z1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(A.y, B.y) + 20 * px), 0, res - 1);
        int w = x1 - x0 + 1, h = z1 - z0 + 1;
        var map = td.GetAlphamaps(x0, z0, w, h);
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                Vector2 p = new Vector2(x0 + i, z0 + j) - A;
                float along = Vector2.Dot(p, dirv); if (along < -soft || along > len + soft) continue;
                float tAlong = along / len;
                // yol hafifce kivrilir
                float bend = Bend(tAlong) * px;
                float across = Mathf.Abs(Vector2.Dot(p, nrm) - bend);
                float edge = halfW * (0.8f + 0.4f * Mathf.PerlinNoise((x0 + i) * 0.15f, (z0 + j) * 0.15f));
                float s = 1f - Mathf.InverseLerp(edge, edge + soft, across);
                s *= Mathf.Clamp01(Mathf.Min(along, len - along) / soft + 0.5f);
                if (s <= 0f) continue;
                s = Mathf.Min(s, 0.85f + 0.15f * Mathf.PerlinNoise((x0 + i) * 0.4f, (z0 + j) * 0.4f)); // tekerlek izi/ot lekeleri
                for (int l = 0; l < layers.Length; l++) map[j, i, l] = Mathf.Lerp(map[j, i, l], l == target ? 1f : 0f, s);
            }
        td.SetAlphamaps(x0, z0, map);

        // Yolun uzerindeki otlari seyrelt
        int dres = td.detailResolution; float dpx = dres / td.size.x;
        Vector2 DA = new Vector2(a.x - o.x, a.z - o.z) * dpx, DB = new Vector2(b.x - o.x, b.z - o.z) * dpx;
        Vector2 ddir = (DB - DA).normalized, dn = new Vector2(-ddir.y, ddir.x); float dlen = (DB - DA).magnitude;
        int dx0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(DA.x, DB.x) - 12 * dpx), 0, dres - 1), dx1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(DA.x, DB.x) + 12 * dpx), 0, dres - 1);
        int dz0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(DA.y, DB.y) - 12 * dpx), 0, dres - 1), dz1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(DA.y, DB.y) + 12 * dpx), 0, dres - 1);
        for (int layer = 0; layer < td.detailPrototypes.Length; layer++)
        {
            var dm = td.GetDetailLayer(dx0, dz0, dx1 - dx0 + 1, dz1 - dz0 + 1, layer);
            for (int j = 0; j < dm.GetLength(0); j++)
                for (int i = 0; i < dm.GetLength(1); i++)
                {
                    Vector2 p = new Vector2(dx0 + i, dz0 + j) - DA;
                    float along = Vector2.Dot(p, ddir); if (along < 0 || along > dlen) continue;
                    float bend = Bend(along / dlen) * dpx;
                    float across = Mathf.Abs(Vector2.Dot(p, dn) - bend) / dpx;
                    if (across < 3.2f) dm[j, i] = Mathf.RoundToInt(dm[j, i] * Mathf.InverseLerp(1.5f, 3.2f, across) * 0.5f);
                }
            td.SetDetailLayer(dx0, dz0, layer, dm);
        }
        EditorUtility.SetDirty(td);
        Debug.Log($"[KN-7] Yol '{layers[target].name}' ile boyandi ({Vector3.Distance(a, b):F0} m).");
    }
}
