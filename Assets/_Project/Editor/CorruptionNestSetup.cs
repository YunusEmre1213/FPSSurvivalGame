// Bozulma - "Bozulma Yuvasi" bolgesi: yer analizi ve sahneye yerlestirme.
// Menu: Bozulma/Yuva/Yer Analizi  -> Temp/BozulmaNestSite.png + konsola en iyi adaylar
// Menu: Bozulma/Yuva/Yuvayi Kur   -> malzemeler, parca prefab'lari ve acik sahneye yuva (tekrar calistirilabilir)
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Project.Gameplay.Environment;

public static class CorruptionNestSetup
{
    const string Art = "Assets/_Project/Art/Models/Environment/CorruptionNest";
    const string Fbx = Art + "/CorruptionNest.fbx";
    const string PrefabDir = "Assets/_Project/Prefabs/Environment/CorruptionNest";
    const string RootName = "BozulmaYuvasi";
    static readonly Vector3 Site = new Vector3(284f, 0f, 188f);      // Yer Analizi aday 1 (kuzeydogu, duz aciklik)
    static readonly Vector3 FaceToward = new Vector3(0f, 0f, 0f);    // giris kampa bakar
    static readonly Color Glow = new Color(0.42f, 1f, 0.78f);

    // ================================================================== kurulum

    [MenuItem("Bozulma/Yuva/Yuvayi Kur")]
    static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Yuva] Play modundan cik."); return; }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Fbx) == null) { Debug.LogError("[Yuva] " + Fbx + " yok."); return; }
        ConfigureTextures();
        var mats = BuildMaterials();
        ConfigureModel(mats);
        var prefabs = BuildPrefabs();
        var root = PlaceInScene(prefabs);
        PaintTerrain(root.transform.position);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView != null)
            SceneView.lastActiveSceneView.Frame(new Bounds(root.transform.position + Vector3.up * 3f, Vector3.one * 40f), false);
        Debug.Log($"[Yuva] Kuruldu: {root.transform.position}. Sahneyi kaydetmeyi unutma.");
    }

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
            if (!normal && ti.alphaIsTransparency) { ti.alphaIsTransparency = false; changed = true; }
            if (changed) ti.SaveAndReimport();
        }
    }

    static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/{name}.png");

    static Material LitMat(string name)
    {
        string dir = Art + "/Materials";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Art, "Materials");
        string path = $"{dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        m.SetFloat("_Metallic", 0f);
        return m;
    }

    static void Surface(Material m, string baseTex, string normalTex, float smooth, Vector2 tiling, float bump = 1f)
    {
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_BaseMap", Tex(baseTex));
        m.SetTextureScale("_BaseMap", tiling);
        m.SetTexture("_BumpMap", Tex(normalTex)); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_SmoothnessTextureChannel", 1f); m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        m.SetFloat("_Smoothness", smooth);
    }

    static void Emission(Material m, Texture2D map, Color c)
    {
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        m.SetTexture("_EmissionMap", map);
        m.SetColor("_EmissionColor", c);
    }

    static Dictionary<string, Material> BuildMaterials()
    {
        var fiber = LitMat("M_Nest_Fiber");
        Surface(fiber, "T_Nest_Fiber_BaseMap", "T_Nest_Fiber_Normal", 0.85f, Vector2.one, 1.2f);

        var flesh = LitMat("M_Nest_Flesh");
        Surface(flesh, "T_Nest_Flesh_BaseMap", "T_Nest_Flesh_Normal", 0.9f, new Vector2(2f, 2f), 1.1f);
        Emission(flesh, Tex("T_Nest_Flesh_Emission"), Glow * 1.6f);

        var membrane = LitMat("M_Nest_Membrane");
        Surface(membrane, "T_Nest_Membrane_BaseMap", "T_Nest_Membrane_Normal", 0.85f, new Vector2(2f, 1f), 0.8f);
        Emission(membrane, Tex("T_Nest_Membrane_Emission"), Glow * 1.3f);

        var glow = LitMat("M_Nest_Glow");
        glow.SetColor("_BaseColor", new Color(0.2f, 0.5f, 0.4f));
        glow.SetTexture("_BaseMap", null); glow.SetTexture("_BumpMap", null); glow.DisableKeyword("_NORMALMAP");
        glow.SetFloat("_Smoothness", 0.7f);
        Emission(glow, null, Glow * 5f);

        foreach (var m in new[] { fiber, flesh, membrane, glow }) EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return new Dictionary<string, Material> { ["M_Nest_Fiber"] = fiber, ["M_Nest_Flesh"] = flesh, ["M_Nest_Membrane"] = membrane, ["M_Nest_Glow"] = glow };
    }

    static void ConfigureModel(Dictionary<string, Material> mats)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
        mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true;
        mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
        mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
        mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk;
        mi.isReadable = false; mi.addCollider = false; mi.generateSecondaryUV = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        foreach (var kv in mats) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        mi.SaveAndReimport();
    }

    // Parca -> (carpisma, NavMesh engeli yaricapi/yuksekligi, golge)
    static readonly Dictionary<string, (bool collider, float obstacleR, float obstacleH, bool shadows)> PieceInfo = new Dictionary<string, (bool, float, float, bool)>
    {
        ["Nest_Core"] = (true, 2.0f, 3.2f, true),
        ["Nest_Arch"] = (true, 0f, 0f, true),
        ["Nest_Spire_A"] = (true, 0.65f, 5f, true),
        ["Nest_Spire_B"] = (true, 0.65f, 4f, true),
        ["Nest_Pod"] = (true, 0.6f, 2.2f, true),
        ["Nest_Roots"] = (false, 0f, 0f, true),
        ["Nest_Veins"] = (false, 0f, 0f, false),
    };

    static Dictionary<string, GameObject> BuildPrefabs()
    {
        if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs/Environment", "CorruptionNest");
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var result = new Dictionary<string, GameObject>();
        foreach (Transform child in model.transform)
        {
            var mf = child.GetComponent<MeshFilter>(); var mr = child.GetComponent<MeshRenderer>();
            if (mf == null || mr == null) continue;
            PieceInfo.TryGetValue(child.name, out var info);

            var go = new GameObject(child.name);
            var vis = new GameObject("Mesh");
            vis.transform.SetParent(go.transform, false);
            vis.transform.localRotation = child.localRotation;
            vis.transform.localScale = child.localScale;
            vis.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var r = vis.AddComponent<MeshRenderer>();
            r.sharedMaterials = mr.sharedMaterials;
            r.shadowCastingMode = info.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
            if (info.collider) vis.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            if (info.obstacleR > 0f)
            {
                var ob = go.AddComponent<NavMeshObstacle>();
                ob.shape = NavMeshObstacleShape.Capsule;
                ob.radius = info.obstacleR; ob.height = info.obstacleH; ob.center = new Vector3(0f, info.obstacleH * 0.5f, 0f);
                ob.carving = true; ob.carveOnlyStationary = true;
            }
            string path = $"{PrefabDir}/{child.name}.prefab";
            result[child.name] = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }
        return result;
    }

    /// <summary>Cekirdekteki acikligin yerel yonu: yerde suruklenen dokunaclar sadece o taraftan 5.6 m'yi asar.</summary>
    static Vector3 CoreOpeningDir(GameObject corePrefab)
    {
        var mf = corePrefab.GetComponentInChildren<MeshFilter>();
        var t = mf.transform;
        var verts = mf.sharedMesh.vertices; // isReadable kapali olsa da editor'de okunabilir
        Vector3 sum = Vector3.zero; int n = 0;
        foreach (var v in verts)
        {
            Vector3 w = corePrefab.transform.InverseTransformPoint(t.TransformPoint(v));
            Vector2 h = new Vector2(w.x, w.z);
            if (w.y < 0.4f && h.magnitude > 5.6f) { sum += new Vector3(w.x, 0f, w.z).normalized; n++; }
        }
        return n > 0 ? sum.normalized : Vector3.forward;
    }

    static GameObject PlaceInScene(Dictionary<string, GameObject> prefabs)
    {
        var old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        var terrain = Terrain.activeTerrain;
        Vector3 center = Site;
        if (terrain != null) center.y = terrain.SampleHeight(center) + terrain.transform.position.y;
        Vector3 face = FaceToward - center; face.y = 0f;

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Bozulma Yuvasi");
        root.transform.SetPositionAndRotation(center, Quaternion.LookRotation(face.normalized));

        var rnd = new System.Random(1213);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        GameObject Place(string piece, float x, float z, float yaw, float scale = 1f, float sink = 0.05f, float tilt = 0f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[piece], root.transform);
            Vector3 w = root.transform.TransformPoint(new Vector3(x, 0f, z));
            if (terrain != null) w.y = terrain.SampleHeight(w) + terrain.transform.position.y;
            go.transform.position = w - Vector3.up * sink * scale;
            go.transform.rotation = root.transform.rotation * Quaternion.Euler(R(-tilt, tilt), yaw, R(-tilt, tilt));
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        // Cekirdek: aciklik giris yonune (+Z) baksin
        Vector3 open = CoreOpeningDir(prefabs["Nest_Core"]);
        float coreYaw = Vector3.SignedAngle(open, Vector3.forward, Vector3.up);
        var core = Place("Nest_Core", 0f, 0f, coreYaw, 1.15f, 0.15f);

        // Giris kemeri ve kemere uzanan yol boyunca damarlar
        Place("Nest_Arch", 0f, 15f, 0f, 1.1f, 0.2f);
        Place("Nest_Arch", 1.5f, 23f, 12f, 0.85f, 0.3f, 4f);
        foreach (var (x, z, s) in new[] { (0f, 8f, 1.2f), (-1f, 19f, 1f), (2f, 28f, 0.8f), (-9f, -4f, 1.1f), (10f, 2f, 1f), (3f, -12f, 1.2f), (-6f, 12f, 0.9f) })
            Place("Nest_Veins", x, z, R(0, 360), s, 0.0f);

        // Dikenler: yuvayi cevreleyen, arkaya dogru yogunlasan kemik/lif kuleleri
        foreach (var (p, x, z, s) in new[] { ("Nest_Spire_A", -9f, -5f, 1.1f), ("Nest_Spire_B", 10f, -3f, 1.2f), ("Nest_Spire_A", 6f, -13f, 1.35f),
                                             ("Nest_Spire_B", -13f, 4f, 1f), ("Nest_Spire_A", -4f, -15f, 0.9f), ("Nest_Spire_B", 14f, 9f, 0.8f),
                                             ("Nest_Spire_A", -16f, -11f, 1.5f) })
            Place(p, x, z, R(0, 360), s, 0.25f, 6f);

        // Kokler: yuvadan disari yayilan dokunaclar
        foreach (var (x, z, s) in new[] { (-7f, 3f, 1.3f), (8f, -7f, 1.4f), (-3f, -9f, 1.2f), (12f, 4f, 1f), (-12f, -8f, 1.1f), (5f, 10f, 0.9f), (-10f, 10f, 1f) })
            Place("Nest_Roots", x, z, R(0, 360), s, 0.0f);

        // Kozalar: icinde birileri olan zar keseler
        var pods = new List<GameObject>();
        foreach (var (x, z, s) in new[] { (-6f, 7f, 1f), (7.5f, 7f, 1.1f), (-11f, -2f, 0.95f), (12f, -8f, 1.05f), (2.5f, -10.5f, 1f), (-3.5f, 10.5f, 0.85f) })
            pods.Add(Place("Nest_Pod", x, z, R(0, 360), s, 0.1f, 14f));

        // Isiklar (golgesiz, nabizla atar)
        var lights = new List<Light>();
        Light AddLight(string name, Vector3 local, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = local;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = Glow; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            lights.Add(l);
            return l;
        }
        AddLight("Isik_Kalp", new Vector3(0f, 2.2f, 0f), 6f, 22f);
        AddLight("Isik_Giris", new Vector3(0f, 3.5f, 15f), 2.5f, 11f);
        AddLight("Isik_Arka", new Vector3(0f, 1.2f, -11f), 2.5f, 12f);

        // Yerde surunen yesilimsi sis
        var mist = new GameObject("Sis");
        mist.transform.SetParent(root.transform, false);
        mist.transform.localPosition = new Vector3(0f, 0.8f, 2f);
        var ps = mist.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true; main.prewarm = true; main.duration = 10f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 20f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(7f, 13f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.62f, 0.55f, 0.16f), new Color(0.3f, 0.45f, 0.4f, 0.1f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 110;
        var em = ps.emission; em.rateOverTime = 6f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(44f, 1.2f, 50f); shape.randomDirectionAmount = 1f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
        var pr = mist.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/VFX/M_Smoke.mat");
        pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
        pr.sortingFudge = 10f;

        // Ses: derin, titresimli bir ugultu
        var soundPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ThirdParty/Flooded_Grounds/Prefabs/Sounds/3D_DeepRattle.prefab");
        if (soundPrefab != null)
        {
            var snd = (GameObject)PrefabUtility.InstantiatePrefab(soundPrefab, root.transform);
            snd.name = "Ses_Ugultu";
            snd.transform.localPosition = new Vector3(0f, 2f, 0f);
            foreach (var a in snd.GetComponentsInChildren<AudioSource>())
            {
                a.spatialBlend = 1f; a.loop = true; a.playOnAwake = true;
                a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 5f; a.maxDistance = 55f; a.volume = 0.8f;
            }
        }

        // Atmosfer: yaklastikca renkler solar, kenarlar kararir, goruntu titrer (CorruptionNest agirligi surer)
        var volGo = new GameObject("Atmosfer");
        volGo.transform.SetParent(root.transform, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true; vol.priority = 20f; vol.weight = 0f;
        vol.sharedProfile = BuildVolumeProfile();
        vol.enabled = false;

        // Yuva davranisi
        var nest = root.AddComponent<CorruptionNest>();
        var so = new SerializedObject(nest);
        var rends = root.GetComponentsInChildren<MeshRenderer>()
            .Where(r => r.sharedMaterials.Any(m => m != null && m.IsKeywordEnabled("_EMISSION"))).ToArray();
        var rp = so.FindProperty("pulsingRenderers"); rp.arraySize = rends.Length;
        for (int i = 0; i < rends.Length; i++) rp.GetArrayElementAtIndex(i).objectReferenceValue = rends[i];
        var lp = so.FindProperty("pulsingLights"); lp.arraySize = lights.Count;
        for (int i = 0; i < lights.Count; i++) lp.GetArrayElementAtIndex(i).objectReferenceValue = lights[i];
        so.FindProperty("atmosphereVolume").objectReferenceValue = vol;
        so.ApplyModifiedPropertiesWithoutUndo();

        Debug.Log($"[Yuva] Cekirdek acikligi yerel {open} -> yaw {coreYaw:F0}. Nabiz: {rends.Length} renderer, {lights.Count} isik.");
        return root;
    }

    static VolumeProfile BuildVolumeProfile()
    {
        string path = Art + "/VP_CorruptionNest.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
        T Get<T>() where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var c)) return c;
            c = profile.Add<T>(false);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }
        var ca = Get<ColorAdjustments>();
        ca.saturation.Override(-38f); ca.colorFilter.Override(new Color(0.86f, 1f, 0.93f)); ca.postExposure.Override(-0.2f); ca.contrast.Override(12f);
        var vg = Get<Vignette>();
        vg.intensity.Override(0.42f); vg.smoothness.Override(0.5f); vg.color.Override(new Color(0.01f, 0.06f, 0.04f));
        var chr = Get<ChromaticAberration>(); chr.intensity.Override(0.4f);
        var fg = Get<FilmGrain>(); fg.intensity.Override(0.5f); fg.response.Override(0.6f);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    /// <summary>Yuvanin cevresini koyu topraga boyar, cekirdegin icindeki agac ve otlari temizler.</summary>
    static void PaintTerrain(Vector3 center)
    {
        var terrain = Terrain.activeTerrain;
        if (terrain == null) return;
        var td = terrain.terrainData;
        Undo.RegisterCompleteObjectUndo(td, "Bozulma Yuvasi zemin");
        var layers = td.terrainLayers;
        Debug.Log("[Yuva] Zemin katmanlari: " + string.Join(", ", layers.Select((l, i) => $"{i}:{(l != null ? l.name : "-")}")));
        int target = -1;
        foreach (var key in new[] { "mud", "dirt", "moss", "ground" })
        {
            target = System.Array.FindIndex(layers, l => l != null && l.name.ToLowerInvariant().Contains(key));
            if (target >= 0) break;
        }
        Vector3 local = center - terrain.transform.position;
        const float paintR = 26f, clearR = 7.5f;
        if (target >= 0)
        {
            int res = td.alphamapResolution;
            float px = res / td.size.x;
            int cx = Mathf.RoundToInt(local.x / td.size.x * res), cz = Mathf.RoundToInt(local.z / td.size.z * res);
            int r = Mathf.CeilToInt(paintR * px);
            int x0 = Mathf.Clamp(cx - r, 0, res - 1), z0 = Mathf.Clamp(cz - r, 0, res - 1);
            int w = Mathf.Clamp(cx + r, 0, res - 1) - x0 + 1, h = Mathf.Clamp(cz + r, 0, res - 1) - z0 + 1;
            var a = td.GetAlphamaps(x0, z0, w, h);
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float dx = (x0 + i - cx) / px, dz = (z0 + j - cz) / px;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    float edge = paintR * (0.75f + 0.25f * Mathf.PerlinNoise((x0 + i) * 0.08f, (z0 + j) * 0.08f));
                    float s = Mathf.Clamp01(1f - Mathf.InverseLerp(edge * 0.55f, edge, d));
                    if (s <= 0f) continue;
                    for (int l = 0; l < layers.Length; l++)
                        a[j, i, l] = Mathf.Lerp(a[j, i, l], l == target ? 1f : 0f, s);
                }
            td.SetAlphamaps(x0, z0, a);
            Debug.Log($"[Yuva] Zemin '{layers[target].name}' ile boyandi.");
        }
        else Debug.LogWarning("[Yuva] Uygun koyu zemin katmani bulunamadi, boyama atlandi.");

        // Agaclar
        var trees = td.treeInstances;
        var kept = trees.Where(t =>
        {
            var p = Vector3.Scale(t.position, td.size);
            return new Vector2(p.x - local.x, p.z - local.z).magnitude > clearR + 3f;
        }).ToArray();
        if (kept.Length != trees.Length) { td.treeInstances = kept; Debug.Log($"[Yuva] {trees.Length - kept.Length} agac kaldirildi."); }

        // Ot/detay: cekirdegin icinde sifir, cevrede seyrek
        int dres = td.detailResolution;
        float dpx = dres / td.size.x;
        int dcx = Mathf.RoundToInt(local.x * dpx), dcz = Mathf.RoundToInt(local.z / td.size.z * dres);
        int dr = Mathf.CeilToInt(18f * dpx);
        int dx0 = Mathf.Clamp(dcx - dr, 0, dres - 1), dz0 = Mathf.Clamp(dcz - dr, 0, dres - 1);
        int dw = Mathf.Clamp(dcx + dr, 0, dres - 1) - dx0 + 1, dh = Mathf.Clamp(dcz + dr, 0, dres - 1) - dz0 + 1;
        for (int layer = 0; layer < td.detailPrototypes.Length; layer++)
        {
            var map = td.GetDetailLayer(dx0, dz0, dw, dh, layer);
            for (int j = 0; j < dh; j++)
                for (int i = 0; i < dw; i++)
                {
                    float d = new Vector2((dx0 + i - dcx) / dpx, (dz0 + j - dcz) / dpx).magnitude;
                    float keep = Mathf.InverseLerp(clearR, 18f, d);
                    map[j, i] = Mathf.RoundToInt(map[j, i] * keep * keep);
                }
            td.SetDetailLayer(dx0, dz0, layer, map);
        }
        EditorUtility.SetDirty(td);
    }
    // Kacinilacak bilinen bolgeler (merkez, yaricap)
    static readonly (string name, Vector2 c, float r)[] Avoid =
    {
        ("Kamp", new Vector2(0, 0), 170f),
        ("Koy", new Vector2(228, -102), 120f),
        ("Mezarlik", new Vector2(-124, -126), 110f),
        ("Gol", new Vector2(60, 152), 90f),
    };

    [MenuItem("Bozulma/Yuva/Yer Analizi")]
    static void AnalyzeSite()
    {
        var terrain = Terrain.activeTerrain;
        if (terrain == null) { Debug.LogError("[Yuva] Terrain yok."); return; }
        var td = terrain.terrainData; var o = terrain.transform.position; var size = td.size;
        const float step = 4f;
        int nx = Mathf.FloorToInt(size.x / step), nz = Mathf.FloorToInt(size.z / step);
        var h = new float[nx, nz]; var nav = new bool[nx, nz]; var slope = new float[nx, nz];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                float u = (i + 0.5f) / nx, v = (j + 0.5f) / nz;
                h[i, j] = td.GetInterpolatedHeight(u, v);
                slope[i, j] = td.GetSteepness(u, v);
                var w = new Vector3(o.x + u * size.x, o.y + h[i, j], o.z + v * size.z);
                nav[i, j] = NavMesh.SamplePosition(w, out _, 1.5f, NavMesh.AllAreas);
            }

        // Aday puanlama: 22 m yaricapta duz + yurunebilir, bilinen yerlerden uzak, kenardan uzak
        var cands = new List<(Vector3 p, float score, float flat, float navFrac)>();
        int R = Mathf.CeilToInt(22f / step);
        for (int i = R; i < nx - R; i += 2)
            for (int j = R; j < nz - R; j += 2)
            {
                var w = new Vector2(o.x + (i + 0.5f) * step, o.z + (j + 0.5f) * step);
                if (Avoid.Any(a => (w - a.c).magnitude < a.r)) continue;
                if (Mathf.Abs(w.x) > size.x * 0.5f - 60 || Mathf.Abs(w.y) > size.z * 0.5f - 60) continue;
                float sl = 0, navc = 0, cnt = 0, hmin = 1e9f, hmax = -1e9f;
                for (int a = -R; a <= R; a++)
                    for (int b = -R; b <= R; b++)
                    {
                        if (a * a + b * b > R * R) continue;
                        sl += slope[i + a, j + b]; navc += nav[i + a, j + b] ? 1 : 0; cnt++;
                        hmin = Mathf.Min(hmin, h[i + a, j + b]); hmax = Mathf.Max(hmax, h[i + a, j + b]);
                    }
                float avgSlope = sl / cnt, navFrac = navc / cnt;
                if (navFrac < 0.85f || avgSlope > 12f) continue;
                float distCamp = w.magnitude;
                float score = navFrac * 40f - avgSlope * 1.5f - (hmax - hmin) * 0.8f + Mathf.Min(distCamp, 300f) * 0.05f;
                cands.Add((new Vector3(w.x, o.y + h[i, j], w.y), score, avgSlope, navFrac));
            }
        var best = new List<(Vector3 p, float score, float flat, float navFrac)>();
        foreach (var c in cands.OrderByDescending(c => c.score))
            if (best.All(b => (b.p - c.p).magnitude > 80f)) { best.Add(c); if (best.Count == 6) break; }

        // Goruntu: yukseklik (gri), navmesh disi (kirmizimsi), adaylar (yesil), bilinen yerler (mavi)
        float hMax = 0; foreach (var v in h) hMax = Mathf.Max(hMax, v);
        var tex = new Texture2D(nx, nz);
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                float g = 0.15f + 0.85f * h[i, j] / Mathf.Max(1f, hMax);
                tex.SetPixel(i, j, nav[i, j] ? new Color(g, g, g) : new Color(g * 0.6f + 0.3f, g * 0.4f, g * 0.4f));
            }
        void Dot(Vector2 w, Color c, int r)
        {
            int ci = Mathf.RoundToInt((w.x - o.x) / step), cj = Mathf.RoundToInt((w.y - o.z) / step);
            for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++)
                    if (a * a + b * b <= r * r && ci + a >= 0 && ci + a < nx && cj + b >= 0 && cj + b < nz) tex.SetPixel(ci + a, cj + b, c);
        }
        foreach (var a in Avoid) Dot(a.c, new Color(0.2f, 0.5f, 1f), 3);
        for (int k = 0; k < best.Count; k++) Dot(new Vector2(best[k].p.x, best[k].p.z), k == 0 ? Color.green : new Color(0.6f, 1f, 0.2f), 3);
        tex.Apply();
        Directory.CreateDirectory("Temp");
        File.WriteAllBytes("Temp/BozulmaNestSite.png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        Debug.Log($"[Yuva] Terrain {o} boyut {size}, en yuksek {hMax:F1} m");
        for (int k = 0; k < best.Count; k++)
            Debug.Log($"[Yuva] Aday {k}: {best[k].p} puan {best[k].score:F1} egim {best[k].flat:F1} nav {best[k].navFrac:P0}");
    }
}
