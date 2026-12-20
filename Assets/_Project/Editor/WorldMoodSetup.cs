// Bozulma - dunyanin havasi: kasvetli atmosfer, kurallara gore zemin boyama, yuvadan yayilan bozulma.
// Menu: Bozulma/Dunya/...
//  1 Kasvetli Atmosfer  -> gunduz/aksam/gece isik+sis degerleri, renk soldurma (post-processing), sahne isik ayarlari
//  2 Zemini Boya        -> yeni zemin katmanlari; cimen tonlari, kuru ot, orman tabani, cigir/yol kenari camuru,
//                          yuvanin cevresinde kuruyan ot + bozulmus toprak + olu/curuyen agaclar
//  Temel Zemine Don     -> 2'den onceki zemine (Library'deki yedek) geri doner
// Zemin boyamasi her zaman ilk calistirmadaki "temel" zeminden yeniden uretilir; tekrar calistirmak birikmez.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Project.Gameplay.Environment;
using Project.Systems;

public static class WorldMoodSetup
{
    const string ArtDir = "Assets/_Project/Art/Terrain";
    const string BaselinePath = "Library/BozulmaTerrainBaseline.bin";
    const string DeadRootName = "Bozulma_OluAgaclar";
    static readonly Vector3 NestFallback = new Vector3(284f, 0f, 188f);

    // ================================================================== 1) atmosfer

    [MenuItem("Bozulma/Dunya/1 Kasvetli Atmosfer")]
    static void ApplyAtmosphere()
    {
        var ctrl = Object.FindFirstObjectByType<DayNightLightingController>();
        if (ctrl == null) { Debug.LogError("[Dunya] DayNightLightingController bulunamadi."); return; }
        var so = new SerializedObject(ctrl);
        void Phase(string n, Color light, float li, Color fog, float fd, float amb)
        {
            var p = so.FindProperty(n);
            p.FindPropertyRelative("lightColor").colorValue = light;
            p.FindPropertyRelative("lightIntensity").floatValue = li;
            p.FindPropertyRelative("fogColor").colorValue = fog;
            p.FindPropertyRelative("fogDensity").floatValue = fd;
            p.FindPropertyRelative("ambientIntensity").floatValue = amb;
        }
        // Gunduz: bulutlu, soluk, gri-yesil sis; uzak daglar sise gomulur
        Phase("dayLighting", new Color(0.78f, 0.8f, 0.8f), 0.9f, new Color(0.47f, 0.5f, 0.49f), 0.009f, 0.95f);
        // Aksam: soluk pas rengi, kalin sis
        Phase("duskLighting", new Color(0.78f, 0.47f, 0.33f), 0.36f, new Color(0.26f, 0.22f, 0.22f), 0.019f, 0.48f);
        // Gece: neredeyse karanlik, mavi-siyah sis
        Phase("nightLighting", new Color(0.48f, 0.58f, 0.85f), 0.14f, new Color(0.045f, 0.06f, 0.075f), 0.033f, 0.3f);
        so.ApplyModifiedProperties();

        // Editorde de oyundaki gunduz gibi gorunsun
        var lightProp = so.FindProperty("directionalLight").objectReferenceValue as Light;
        if (lightProp != null) { Undo.RecordObject(lightProp, "Atmosfer"); lightProp.color = new Color(0.78f, 0.8f, 0.8f); lightProp.intensity = 0.9f; }
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.47f, 0.5f, 0.49f); RenderSettings.fogDensity = 0.009f; RenderSettings.ambientIntensity = 0.95f;
        var sky = so.FindProperty("skyboxBlendMaterial").objectReferenceValue as Material;
        var day = so.FindProperty("daySkyTexture").objectReferenceValue as Cubemap;
        if (sky != null)
        {
            RenderSettings.skybox = sky;
            if (day != null) { sky.SetTexture("_TextureA", day); sky.SetTexture("_TextureB", day); sky.SetFloat("_Blend", 0f); }
        }

        // Genel post-processing: renkleri soldur, hafif soguk-yesil, kontrast, gren, vinyet
        var vol = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.isGlobal && v.sharedProfile != null && !v.sharedProfile.name.Contains("Nest"));
        if (vol == null) { Debug.LogWarning("[Dunya] Global Volume yok."); }
        else
        {
            var prof = vol.sharedProfile;
            T Get<T>() where T : VolumeComponent
            {
                if (!prof.TryGet<T>(out var c)) { c = prof.Add<T>(false); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, prof); }
                c.active = true; return c;
            }
            var ca = Get<ColorAdjustments>();
            ca.saturation.Override(-24f); ca.contrast.Override(8f); ca.postExposure.Override(0.25f);
            ca.colorFilter.Override(new Color(0.93f, 0.98f, 0.96f));
            var wb = Get<WhiteBalance>(); wb.temperature.Override(-9f); wb.tint.Override(6f);
            var lgg = Get<LiftGammaGain>();
            lgg.lift.Override(new Vector4(0.98f, 1.0f, 1.03f, 0f));   // golgeler hafif soguk (ofset yok: siyahlari ezmesin)
            lgg.gamma.Override(new Vector4(1f, 1f, 1f, 0f));
            var fg = Get<FilmGrain>(); fg.type.Override(FilmGrainLookup.Medium2); fg.intensity.Override(0.2f); fg.response.Override(0.8f);
            var vg = Get<Vignette>(); vg.intensity.Override(0.33f); vg.smoothness.Override(0.45f);
            EditorUtility.SetDirty(prof);
            AssetDatabase.SaveAssets();
        }
        EditorSceneManager.MarkSceneDirty(ctrl.gameObject.scene);
        Debug.Log("[Dunya] Kasvetli atmosfer uygulandi (gunduz/aksam/gece isik+sis, renk ayari, gren, vinyet).");
    }

    // ================================================================== 2) zemin

    class Baseline
    {
        public int res, dres; public string[] layers; public float[,,] alpha; public List<int[,]> details = new List<int[,]>();
    }

    static void SaveBaseline(TerrainData td)
    {
        int res = td.alphamapResolution, dres = td.detailResolution;
        var a = td.GetAlphamaps(0, 0, res, res);
        using var w = new BinaryWriter(File.Create(BaselinePath));
        w.Write(1); w.Write(res); w.Write(dres);
        var ls = td.terrainLayers; w.Write(ls.Length);
        foreach (var l in ls) w.Write(l != null ? AssetDatabase.GetAssetPath(l) : "");
        for (int y = 0; y < res; y++) for (int x = 0; x < res; x++) for (int l = 0; l < ls.Length; l++) w.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(a[y, x, l]) * 255f));
        w.Write(td.detailPrototypes.Length);
        for (int d = 0; d < td.detailPrototypes.Length; d++)
        {
            var m = td.GetDetailLayer(0, 0, dres, dres, d);
            for (int y = 0; y < dres; y++) for (int x = 0; x < dres; x++) w.Write((short)Mathf.Clamp(m[y, x], 0, short.MaxValue));
        }
        Debug.Log($"[Dunya] Temel zemin yedeklendi: {BaselinePath} ({res}x{res}, {ls.Length} katman, {td.detailPrototypes.Length} ot katmani)");
    }

    static Baseline LoadBaseline()
    {
        if (!File.Exists(BaselinePath)) return null;
        using var r = new BinaryReader(File.OpenRead(BaselinePath));
        r.ReadInt32(); var b = new Baseline { res = r.ReadInt32(), dres = r.ReadInt32() };
        int n = r.ReadInt32(); b.layers = new string[n]; for (int i = 0; i < n; i++) b.layers[i] = r.ReadString();
        b.alpha = new float[b.res, b.res, n];
        for (int y = 0; y < b.res; y++) for (int x = 0; x < b.res; x++) for (int l = 0; l < n; l++) b.alpha[y, x, l] = r.ReadByte() / 255f;
        int dn = r.ReadInt32();
        for (int d = 0; d < dn; d++)
        {
            var m = new int[b.dres, b.dres];
            for (int y = 0; y < b.dres; y++) for (int x = 0; x < b.dres; x++) m[y, x] = r.ReadInt16();
            b.details.Add(m);
        }
        return b;
    }

    static TerrainLayer FindLayer(string fileNamePart)
    {
        foreach (var g in AssetDatabase.FindAssets("t:TerrainLayer"))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileNameWithoutExtension(p).Contains(fileNamePart)) return AssetDatabase.LoadAssetAtPath<TerrainLayer>(p);
        }
        Debug.LogWarning("[Dunya] Zemin katmani bulunamadi: " + fileNamePart);
        return null;
    }

    static TerrainLayer MakeLayer(string name, TerrainLayer src, Color tint, Texture2D diffuse = null, Texture2D normal = null, float tile = 0f, float smooth = 0f)
    {
        string path = $"{ArtDir}/{name}.terrainlayer";
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        bool create = layer == null;
        if (create) layer = new TerrainLayer();
        if (src != null) EditorUtility.CopySerialized(src, layer);
        if (diffuse != null) layer.diffuseTexture = diffuse;
        if (normal != null) layer.normalMapTexture = normal;
        if (tile > 0f) layer.tileSize = new Vector2(tile, tile);
        if (src == null) { layer.smoothness = smooth; layer.metallic = 0f; }
        layer.diffuseRemapMin = Vector4.zero;
        layer.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);
        layer.name = name;
        if (create) AssetDatabase.CreateAsset(layer, path); else EditorUtility.SetDirty(layer);
        return layer;
    }

    [MenuItem("Bozulma/Dunya/2 Zemini Boya (cimen, orman, camur, bozulma)")]
    internal static void PaintGround()
    {
        var terrain = Terrain.activeTerrain; if (terrain == null) { Debug.LogError("[Dunya] Terrain yok."); return; }
        var td = terrain.terrainData;
        if (!File.Exists(BaselinePath)) SaveBaseline(td);
        var b = LoadBaseline();
        if (b.res != td.alphamapResolution || b.dres != td.detailResolution) { Debug.LogError("[Dunya] Yedek cozunurlugu terrain ile uyusmuyor; 'Temel Zemine Don' yerine yedegi silip tekrar dene."); return; }

        // ---- dokular ve katmanlar
        if (!AssetDatabase.IsValidFolder(ArtDir)) AssetDatabase.CreateFolder("Assets/_Project/Art", "Terrain");
        foreach (var n in new[] { "T_Corrupt_Ground_BaseMap", "T_Corrupt_Ground_Normal" })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath($"{ArtDir}/Textures/{n}.png");
            if (ti == null) continue;
            var type = n.EndsWith("Normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type || ti.maxTextureSize != 1024) { ti.textureType = type; ti.maxTextureSize = 1024; ti.SaveAndReimport(); }
        }
        var lMuted = MakeLayer("TL_Cimen_Soluk", FindLayer("Grass 07"), new Color(0.8f, 0.83f, 0.76f));
        var lDry = MakeLayer("TL_Cimen_Kuru", FindLayer("Grass 05"), new Color(1f, 0.88f, 0.62f));
        var lDark = MakeLayer("TL_Cimen_Koyu", FindLayer("Grass 09"), new Color(0.78f, 0.8f, 0.76f));
        var lForest = MakeLayer("TL_OrmanTabani", FindLayer("Ground03"), new Color(0.85f, 0.85f, 0.85f));
        var lMud = MakeLayer("TL_Camur", FindLayer("GR_Dirt1"), new Color(0.7f, 0.67f, 0.64f));
        var lCorrupt = MakeLayer("TL_Bozulma", null, Color.white,
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArtDir}/Textures/T_Corrupt_Ground_BaseMap.png"),
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArtDir}/Textures/T_Corrupt_Ground_Normal.png"), 7f, 0.2f);
        AssetDatabase.SaveAssets();

        // ---- temel katmanlarin rolleri
        int res = b.res, nb = b.layers.Length;
        int grassIdx = System.Array.FindIndex(b.layers, p => Path.GetFileName(p).ToLowerInvariant().Contains("grass"));
        if (grassIdx < 0) grassIdx = 0;
        var keep = new List<int>();   // korunan temel katmanlar (yol, tas, yuva zemini...) - kullanilmayanlar atilir
        for (int l = 0; l < nb; l++)
        {
            if (l == grassIdx) continue;
            float mx = 0f; for (int y = 0; y < res; y += 2) for (int x = 0; x < res; x += 2) mx = Mathf.Max(mx, b.alpha[y, x, l]);
            if (mx > 0.02f) keep.Add(l); else Debug.Log($"[Dunya] Kullanilmayan katman cikarildi: {b.layers[l]}");
        }
        var newLayers = new List<TerrainLayer> { lMuted };
        foreach (var l in keep) newLayers.Add(AssetDatabase.LoadAssetAtPath<TerrainLayer>(b.layers[l]));
        int iDry = newLayers.Count; newLayers.Add(lDry);
        int iDark = newLayers.Count; newLayers.Add(lDark);
        int iForest = newLayers.Count; newLayers.Add(lForest);
        int iMud = newLayers.Count; newLayers.Add(lMud);
        int iCor = newLayers.Count; newLayers.Add(lCorrupt);
        int L = newLayers.Count;

        Vector3 o = terrain.transform.position, size = td.size;
        float px = size.x / res; // metre/piksel
        Vector3 W(int x, int y) => new Vector3(o.x + (x + 0.5f) * size.x / res, 0f, o.z + (y + 0.5f) * size.z / res);

        // ---- agac yogunlugu (sahne nesnesi olarak duran agaclar + arazi agaclari)
        UndoDeadTrees();              // once gizlenmis asil agaclari geri ac, sonra listele
        var trees = SceneTrees();
        var treePos = trees.Select(t => t.transform.position).ToList();
        foreach (var ti in td.treeInstances) treePos.Add(Vector3.Scale(ti.position, size) + o);
        var dens = new float[res, res];
        int tr = Mathf.CeilToInt(6.5f / px);
        foreach (var p in treePos)
        {
            int cx = Mathf.FloorToInt((p.x - o.x) / px), cy = Mathf.FloorToInt((p.z - o.z) / px);
            for (int y = cy - tr; y <= cy + tr; y++)
                for (int x = cx - tr; x <= cx + tr; x++)
                {
                    if (x < 0 || y < 0 || x >= res || y >= res) continue;
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / tr;
                    if (d < 1f) dens[y, x] += (1f - d * d);
                }
        }

        // ---- yol/tas/yuva gibi "dolu" alanlarin cevresi (camur halkasi)
        var occ = new float[res, res];
        for (int y = 0; y < res; y++) for (int x = 0; x < res; x++) { float s = 0f; foreach (var l in keep) s += b.alpha[y, x, l]; occ[y, x] = Mathf.Clamp01(s); }
        var occBlur = Blur(occ, Mathf.CeilToInt(3.5f / px), 2);

        Vector3 nest = NestCenter();
        var outA = new float[res, res, L];
        var corrField = new float[res, res]; var witherField = new float[res, res]; var forestField = new float[res, res]; var mudField = new float[res, res];
        var roadField = new float[res, res];
        RoadNetwork.Reset();
        int iDirt = newLayers.FindIndex(l => l != null && l.name.ToLowerInvariant().Contains("dirground"));
        if (iDirt < 0) iDirt = iMud;
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                Vector3 w = W(x, y);
                float g = b.alpha[y, x, grassIdx];
                var v = new float[L];
                for (int k = 0; k < keep.Count; k++) v[1 + k] = b.alpha[y, x, keep[k]];

                // orman tabani: agac kumelerinin altinda, kenarlari kirik
                float f = Smooth(0.35f, 1.6f, dens[y, x]) * Mathf.Lerp(0.7f, 1f, Fbm(w.x * 0.08f, w.z * 0.08f, 11));
                // camur: dolu alanlarin hemen cevresi
                float m = Mathf.Clamp01(Smooth(0.04f, 0.45f, occBlur[y, x]) * (1f - occ[y, x]) * 1.3f) * Mathf.Lerp(0.55f, 1f, Fbm(w.x * 0.12f, w.z * 0.12f, 12));
                // cimen tonlari: buyuk olcekte kuru/koyu lekeler
                float nDry = Fbm(w.x / 55f + 3.1f, w.z / 55f, 13), nDark = Fbm(w.x / 30f, w.z / 30f + 7.7f, 14);
                float wDry = Smooth(0.46f, 0.62f, nDry) * 3f + 0.1f;
                float wDark = Smooth(0.5f, 0.66f, nDark) * 2.2f + Smooth(0.05f, 0.4f, dens[y, x]) * 0.8f;
                float wMuted = 1f;
                float rest = g * (1f - f) * (1f - m);
                float sum = wDry + wDark + wMuted;
                v[0] = rest * wMuted / sum; v[iDry] = rest * wDry / sum; v[iDark] = rest * wDark / sum;
                v[iForest] = g * f; v[iMud] = g * (1f - f) * m;

                // ---- yeni toprak yollar: ortada ezilmis cimen seridi, kenarlarda camur
                float rdist = RoadNetwork.Distance(w, out var rroad);
                if (rroad != null && rdist < rroad.width + 3f)
                {
                    float half = rroad.width * 0.5f * Mathf.Lerp(0.85f, 1.15f, Fbm(w.x * 0.15f, w.z * 0.15f, 18));
                    float rw = 1f - Smooth(half - 0.6f, half + 0.5f, rdist);
                    float strip = (1f - Smooth(0.15f, 0.55f, rdist)) * Smooth(0.45f, 0.7f, Fbm(w.x * 0.2f, w.z * 0.2f, 19)) * 0.6f;
                    float verge = (Smooth(half - 0.6f, half + 0.5f, rdist) - Smooth(half + 0.5f, half + 2.6f, rdist)) * 0.55f;
                    float T = 0f; for (int l = 0; l < L; l++) T += v[l];
                    T = Mathf.Max(T, 1e-3f);
                    for (int l = 0; l < L; l++) v[l] *= 1f - rw;
                    v[iDirt] += rw * (1f - strip) * T;
                    v[iDry] += rw * strip * T;
                    v[iMud] += verge * T;
                    roadField[y, x] = Mathf.Max(rw, verge * 0.8f);
                }

                // ---- kesif noktasi tarlasi: saban izli camur
                float fw = PoiSetup.FieldWeight(w, out float furrow);
                if (fw > 0f)
                {
                    float T = 0f; for (int l = 0; l < L; l++) T += v[l];
                    T = Mathf.Max(T, 1e-3f);
                    for (int l = 0; l < L; l++) v[l] *= 1f - fw;
                    v[iMud] += fw * furrow * T; v[iDirt] += fw * (1f - furrow) * 0.6f * T; v[iDry] += fw * (1f - furrow) * 0.4f * T;
                    roadField[y, x] = Mathf.Max(roadField[y, x], fw * 0.85f);
                }

                // ---- bozulma: yuvadan disari, gurultulu dallar halinde
                float dx = w.x - nest.x, dz = w.z - nest.z, r = Mathf.Sqrt(dx * dx + dz * dz);
                float ang = Mathf.Atan2(dz, dx);
                float warp = Fbm(Mathf.Cos(ang) * 1.6f + 20f, Mathf.Sin(ang) * 1.6f + r / 45f, 15);
                float tend = Mathf.Pow(Mathf.Clamp01(Mathf.PerlinNoise(Mathf.Cos(ang) * 3.5f + 40f, Mathf.Sin(ang) * 3.5f + 40f) * 1.6f - 0.55f), 1.5f);
                float reff = r - (warp - 0.5f) * 40f - tend * 55f;
                float cw = 1f - Smooth(28f, 50f, reff);            // bozulmus toprak
                float ww = 1f - Smooth(42f, 120f, reff);           // kuruyan, solan ot
                cw *= Mathf.Lerp(0.75f, 1f, Fbm(w.x * 0.1f, w.z * 0.1f, 16));
                if (ww > 0f)
                {
                    float amt = ww * 0.85f;
                    float lush = v[0] + v[iDark];
                    float speck = Smooth(0.55f, 0.75f, Fbm(w.x * 0.35f, w.z * 0.35f, 17)) * ww;
                    v[iDry] += lush * amt * (1f - speck * 0.6f);
                    v[iCor] += lush * amt * speck * 0.6f;
                    v[0] *= 1f - amt; v[iDark] *= 1f - amt;
                    float fa = v[iForest] * ww * 0.4f; v[iForest] -= fa; v[iCor] += fa;
                }
                if (cw > 0f) { for (int l = 0; l < L; l++) v[l] *= 1f - cw; v[iCor] += cw; }

                float tot = 0f; for (int l = 0; l < L; l++) tot += v[l];
                if (tot <= 1e-5f) { v[0] = 1f; tot = 1f; }
                for (int l = 0; l < L; l++) outA[y, x, l] = v[l] / tot;
                corrField[y, x] = cw; witherField[y, x] = ww; forestField[y, x] = f; mudField[y, x] = m;
            }

        Undo.RegisterCompleteObjectUndo(td, "Zemin boyama");
        td.terrainLayers = newLayers.ToArray();
        td.SetAlphamaps(0, 0, outA);

        // ---- otlar: orman tabaninda, camurda ve bozulmada seyrelir
        int dres = b.dres;
        for (int d = 0; d < b.details.Count && d < td.detailPrototypes.Length; d++)
        {
            var src = b.details[d]; var dst = new int[dres, dres];
            for (int y = 0; y < dres; y++)
                for (int x = 0; x < dres; x++)
                {
                    if (src[y, x] == 0) continue;
                    int ax = Mathf.Clamp(x * res / dres, 0, res - 1), ay = Mathf.Clamp(y * res / dres, 0, res - 1);
                    float k = (1f - 0.7f * forestField[ay, ax]) * (1f - 0.85f * mudField[ay, ax]) * (1f - 0.65f * witherField[ay, ax]) * (1f - corrField[ay, ax]) * (1f - roadField[ay, ax]);
                    dst[y, x] = Mathf.RoundToInt(src[y, x] * k);
                }
            td.SetDetailLayer(0, 0, d, dst);
        }
        EditorUtility.SetDirty(td);

        string dead = DyingTrees(trees, nest);
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        Debug.Log($"[Dunya] Zemin boyandi: {L} katman ({string.Join(", ", newLayers.Select(l => l != null ? l.name : "-"))}). " +
                  $"{treePos.Count} agac yogunluga katildi, {dead}. Yuva merkezi {nest}.");
    }

    [MenuItem("Bozulma/Dunya/Temel Zemine Don")]
    static void RestoreBaseline()
    {
        var terrain = Terrain.activeTerrain; var b = LoadBaseline();
        if (terrain == null || b == null) { Debug.LogWarning("[Dunya] Yedek yok."); return; }
        var td = terrain.terrainData;
        Undo.RegisterCompleteObjectUndo(td, "Temel zemin");
        td.terrainLayers = b.layers.Select(p => AssetDatabase.LoadAssetAtPath<TerrainLayer>(p)).ToArray();
        td.SetAlphamaps(0, 0, b.alpha);
        for (int d = 0; d < b.details.Count && d < td.detailPrototypes.Length; d++) td.SetDetailLayer(0, 0, d, b.details[d]);
        EditorUtility.SetDirty(td);
        UndoDeadTrees();
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        Debug.Log("[Dunya] Temel zemine donuldu.");
    }

    // ================================================================== agaclar

    static List<GameObject> SceneTrees()
    {
        var list = new List<GameObject>(); var deadRoot = DeadRoot(false);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var top = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject) ?? r.gameObject;
            string n = top.name.ToLowerInvariant();
            if (!(n.Contains("conifer") || n.Contains("koknar") || n.Contains("tree") || n.Contains("pine") || n.Contains("birch") || n.Contains("oak"))) continue;
            if (deadRoot != null && top.transform.IsChildOf(deadRoot.transform)) continue;
            if (!list.Contains(top)) list.Add(top);
        }
        return list;
    }

    static GameObject DeadRoot(bool create)
    {
        var go = GameObject.Find(DeadRootName);
        if (go == null && create) { go = new GameObject(DeadRootName); Undo.RegisterCreatedObjectUndo(go, "Olu agaclar"); }
        return go;
    }

    internal static void UndoDeadTrees()
    {
        var root = DeadRoot(false); if (root == null) return;
        var inactive = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => !t.gameObject.activeSelf).ToList();
        foreach (Transform c in root.transform)
            foreach (var t in inactive)
                if ((t.position - c.position).sqrMagnitude < 0.01f && (t.name.ToLowerInvariant().Contains("conifer") || t.name.ToLowerInvariant().Contains("koknar"))) { Undo.RecordObject(t.gameObject, "Agac"); t.gameObject.SetActive(true); }
        Undo.DestroyObjectImmediate(root);
        // curuyen yapraklar: malzeme ustune yazmalari geri al
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.sharedMaterials.Any(m => m != null && m.name.EndsWith("_Curuk")) && PrefabUtility.IsPartOfPrefabInstance(r))
            {
                var so = new SerializedObject(r); var p = so.FindProperty("m_Materials");
                PrefabUtility.RevertPropertyOverride(p, InteractionMode.AutomatedAction);
            }
    }

    /// <summary>Yuvaya yakin agaclari olu (yapraksiz) koknarla degistirir; biraz daha uzaktakilerin yapraklarini kahverengilestirir.</summary>
    static string DyingTrees(List<GameObject> trees, Vector3 nest)
    {
        UndoDeadTrees();
        var bare = AssetDatabase.FindAssets("PF Conifer Bare BOTD URP t:Prefab").Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault();
        var root = DeadRoot(true);
        var cache = new Dictionary<Material, Material>();
        int replaced = 0, tinted = 0;
        foreach (var t in trees)
        {
            if (t == null || !t.activeInHierarchy) continue;
            Vector3 p = t.transform.position; float r = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(nest.x, nest.z));
            float jitter = (Mathf.PerlinNoise(p.x * 0.07f, p.z * 0.07f) - 0.5f) * 30f;
            float re = r + jitter;
            if (re < 75f && bare != null && (t.name.ToLowerInvariant().Contains("conifer") || t.name.ToLowerInvariant().Contains("koknar")))
            {
                var d = (GameObject)PrefabUtility.InstantiatePrefab(bare, root.transform);
                d.transform.SetPositionAndRotation(p, t.transform.rotation * Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(p.x, p.z) - 0.5f) * 8f));
                d.transform.localScale = t.transform.lossyScale;
                d.name = "OluKoknar";
                Undo.RegisterCreatedObjectUndo(d, "Olu agac");
                Undo.RecordObject(t, "Agac"); t.SetActive(false);
                replaced++;
            }
            else if (re < 140f)
            {
                float k = Mathf.InverseLerp(140f, 75f, re); // 0..1 yuvaya dogru artar
                foreach (var rend in t.GetComponentsInChildren<Renderer>())
                {
                    var ms = rend.sharedMaterials; bool ch = false;
                    for (int i = 0; i < ms.Length; i++)
                    {
                        var m = ms[i]; if (m == null || !m.name.ToLowerInvariant().Contains("lea")) continue;
                        if (!cache.TryGetValue(m, out var dm)) cache[m] = dm = DyingMaterial(m);
                        if (k > 0.25f) { ms[i] = dm; ch = true; }
                    }
                    if (ch) { Undo.RecordObject(rend, "Curuyen yaprak"); rend.sharedMaterials = ms; PrefabUtility.RecordPrefabInstancePropertyModifications(rend); tinted++; }
                }
            }
        }
        return $"{replaced} agac olu koknarla degisti, {tinted} yaprak curudu";
    }

    static Material DyingMaterial(Material src)
    {
        string dir = ArtDir + "/Curuk";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(ArtDir, "Curuk");
        string path = $"{dir}/{src.name}_Curuk.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
        else m.CopyPropertiesFromMaterial(src);
        m.name = src.name + "_Curuk";
        if (m.HasProperty("_HueVariation")) m.SetColor("_HueVariation", new Color(0.5f, 0.33f, 0.14f, 0.75f));
        foreach (var c in new[] { "_BaseColor", "_Color", "_TintColor", "_Tint" })
            if (m.HasProperty(c)) { var col = m.GetColor(c); m.SetColor(c, new Color(col.r * 0.72f, col.g * 0.6f, col.b * 0.45f, col.a)); }
        EditorUtility.SetDirty(m);
        return m;
    }

    // ================================================================== onizleme

    [MenuItem("Bozulma/Dunya/Onizleme Goruntusu")]
    static void Preview()
    {
        var t = Terrain.activeTerrain; Vector3 nest = NestCenter();
        float H(Vector3 p) => t != null ? t.SampleHeight(p) + t.transform.position.y : 0f;
        var shots = new List<(string, Vector3, Vector3)>
        {
            ("1_Kamp", new Vector3(-6f, 2.2f, -8f), new Vector3(40f, 1.5f, 30f)),
            ("2_Cayir", new Vector3(80f, 1.8f, 30f), new Vector3(140f, 2f, 90f)),
            ("3_YuvayaYaklasim", new Vector3(200f, 2f, 130f), nest + new Vector3(0f, 3f, 0f)),
            ("4_YuvaUstten", nest + new Vector3(-70f, 45f, -60f), nest),
            ("5_Genel", new Vector3(-60f, 70f, -80f), new Vector3(150f, 0f, 110f)),
            ("6_YuvaYakin", nest + new Vector3(-55f, 2.5f, -30f), nest + new Vector3(0f, 2f, 0f)),
        };
        foreach (var (n, from, to) in shots)
        {
            var go = new GameObject("OnizlemeKamerasi") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = 60f; cam.farClipPlane = 1000f;
            var data = cam.GetUniversalAdditionalCameraData(); data.renderPostProcessing = true;
            Vector3 a = from; a.y += H(from); Vector3 b = to; if (to.y < 5f) b.y += H(to);
            go.transform.position = a; go.transform.LookAt(b);
            var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes($"Temp/Dunya_{n}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
        // Ustten, sissiz harita: zemin boyamasini gormek icin
        if (t != null)
        {
            bool fog = RenderSettings.fog; RenderSettings.fog = false;
            var go = new GameObject("OnizlemeKamerasi") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.orthographic = true; cam.farClipPlane = 2000f;
            var sz = t.terrainData.size; Vector3 c = t.transform.position + new Vector3(sz.x * 0.5f, 500f, sz.z * 0.5f);
            go.transform.SetPositionAndRotation(c, Quaternion.Euler(90f, 0f, 0f)); cam.orthographicSize = sz.z * 0.5f; cam.aspect = 1f;
            var rt = new RenderTexture(1400, 1400, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1400, 1400, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1400, 1400), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes("Temp/Dunya_7_Harita.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
            RenderSettings.fog = fog;
        }
        Debug.Log("[Dunya] Onizleme Temp/Dunya_*.png");
    }

    [MenuItem("Bozulma/Dunya/Isik Durumu (log)")]
    static void LogLighting()
    {
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) Debug.Log($"[Dunya] Isik {l.name} aktif={l.isActiveAndEnabled} yogunluk={l.intensity} renk={l.color} yon={l.transform.forward} golge={l.shadows}");
        var sh = RenderSettings.ambientProbe; var c = new Color[1]; sh.Evaluate(new[] { Vector3.up }, c);
        Debug.Log($"[Dunya] Ortam: mod={RenderSettings.ambientMode} yogunluk={RenderSettings.ambientIntensity} probYukari={c[0]} sky={(RenderSettings.skybox ? RenderSettings.skybox.name : "-")} sis={RenderSettings.fog}/{RenderSettings.fogMode}/{RenderSettings.fogDensity} sun={(RenderSettings.sun ? RenderSettings.sun.name : "-")}");
        foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            Debug.Log($"[Dunya] Volume {v.name} global={v.isGlobal} agirlik={v.weight} oncelik={v.priority} profil={(v.sharedProfile ? v.sharedProfile.name : "-")} bilesenler={(v.sharedProfile ? string.Join(",", v.sharedProfile.components.Where(x => x.active).Select(x => x.GetType().Name)) : "")}");
    }

    [MenuItem("Bozulma/Dunya/Harita Analizi (Temp)")]
    static void DumpMap()
    {
        var t = Terrain.activeTerrain; var td = t.terrainData; Vector3 o = t.transform.position, sz = td.size;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"TERRAIN {o.x} {o.z} {sz.x} {sz.y} {sz.z}");
        for (float z = o.z + 5; z < o.z + sz.z; z += 10) { for (float x = o.x + 5; x < o.x + sz.x; x += 10) sb.Append(t.SampleHeight(new Vector3(x, 0, z)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(' '); sb.AppendLine(); }
        var seen = new HashSet<GameObject>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var top = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
            if (top == null) { top = r.gameObject; while (top.transform.parent != null && top.transform.parent.GetComponent<Renderer>() != null) top = top.transform.parent.gameObject; }
            if (!seen.Add(top)) continue;
            var b = r.bounds; foreach (var rr in top.GetComponentsInChildren<Renderer>()) b.Encapsulate(rr.bounds);
            string path = top.name; var p = top.transform.parent; int depth = 0; while (p != null && depth < 3) { path = p.name + "/" + path; p = p.parent; depth++; }
            sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "OBJ\t{0}\t{1:0.0}\t{2:0.0}\t{3:0.0}\t{4:0.0}\t{5:0.0}\t{6:0.0}", path.Replace('\t', ' '), b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z));
        }
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) sb.AppendLine($"LIGHT\t{l.name}\t{l.type}\t{l.transform.position.x:0}\t{l.transform.position.z:0}");
        foreach (var a in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) sb.AppendLine($"AUDIO\t{a.name}\t{(a.clip ? a.clip.name : "-")}\t{a.transform.position.x:0}\t{a.transform.position.z:0}");
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            var n = mb.GetType().Name;
            if (n.Contains("Spawner") || n.Contains("GuardZone") || n.Contains("Animal") || n.Contains("Loot") || n.Contains("Pickup") || n.Contains("Note") || n.Contains("Nest") || n.Contains("Enemy") || n.Contains("Quest") || n.Contains("Interact"))
                sb.AppendLine($"COMP\t{n}\t{mb.name}\t{mb.transform.position.x:0}\t{mb.transform.position.z:0}");
        }
        sb.AppendLine($"DETAIL {td.detailPrototypes.Length} TREES {td.treeInstanceCount} LAYERS {string.Join(",", td.terrainLayers.Select(l => l ? l.name : "-"))}");
        File.WriteAllText("Temp/Harita_Analiz.txt", sb.ToString());
        Debug.Log($"[Dunya] Harita analizi yazildi: Temp/Harita_Analiz.txt ({seen.Count} nesne)");
    }

    // ================================================================== yardimcilar

    static Vector3 NestCenter()
    {
        var n = Object.FindFirstObjectByType<CorruptionNest>();
        return n != null ? n.transform.position : NestFallback;
    }

    internal static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

    internal static float Fbm(float x, float y, int seed)
    {
        float s = 0f, amp = 0.5f, f = 1f, norm = 0f; float ox = seed * 17.13f, oy = seed * 9.71f;
        for (int i = 0; i < 4; i++) { s += Mathf.PerlinNoise(x * f + ox, y * f + oy) * amp; norm += amp; amp *= 0.5f; f *= 2.03f; }
        return s / norm;
    }

    static float[,] Blur(float[,] src, int radius, int passes)
    {
        int h = src.GetLength(0), w = src.GetLength(1);
        var a = (float[,])src.Clone(); var tmp = new float[h, w];
        for (int p = 0; p < passes; p++)
        {
            for (int y = 0; y < h; y++)
            {
                float acc = 0f; int cnt = 0;
                for (int x = -radius; x < w + radius; x++)
                {
                    int addX = x + radius; if (addX < w) { acc += a[y, addX]; cnt++; }
                    int subX = x - radius - 1; if (subX >= 0) { acc -= a[y, subX]; cnt--; }
                    if (x >= 0 && x < w) tmp[y, x] = acc / Mathf.Max(1, cnt);
                }
            }
            for (int x = 0; x < w; x++)
            {
                float acc = 0f; int cnt = 0;
                for (int y = -radius; y < h + radius; y++)
                {
                    int addY = y + radius; if (addY < h) { acc += tmp[addY, x]; cnt++; }
                    int subY = y - radius - 1; if (subY >= 0) { acc -= tmp[subY, x]; cnt--; }
                    if (y >= 0 && y < h) a[y, x] = acc / Mathf.Max(1, cnt);
                }
            }
        }
        return a;
    }
}
