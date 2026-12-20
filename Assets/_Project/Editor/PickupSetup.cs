// Toplanabilir esyalarin gorunumleri. Menu: Bozulma/Pickup/...
using UnityEditor;
using UnityEngine;

public static class PickupSetup
{
    const string Dir = "Assets/_Project/Art/Models/Pickups";
    const string AmmoFbx = Dir + "/Pickup_AmmoCan.fbx";
    const string AmmoPrefab = "Assets/_Project/Prefabs/Environment/Pickup_Ammo_01.prefab";

    [MenuItem("Bozulma/Pickup/Mermi Kutusunu Kur")]
    static void BuildAmmo()
    {
        // dokular
        var nrm = (TextureImporter)AssetImporter.GetAtPath(Dir + "/Textures/T_AmmoCan_Normal.png");
        if (nrm != null && nrm.textureType != TextureImporterType.NormalMap) { nrm.textureType = TextureImporterType.NormalMap; nrm.SaveAndReimport(); }
        foreach (var n in new[] { "T_AmmoCan_BaseMap", "T_AmmoCan_Normal" })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath($"{Dir}/Textures/{n}.png");
            if (ti != null && ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; ti.SaveAndReimport(); }
        }

        // malzemeler
        var can = Lit("M_AmmoCan", Color.white, 0.38f, 0.25f, "T_AmmoCan_BaseMap", "T_AmmoCan_Normal");
        var dark = Lit("M_AmmoMetal", new Color(0.09f, 0.1f, 0.085f), 0.45f, 0.75f);
        var brass = Lit("M_Brass", new Color(0.78f, 0.58f, 0.25f), 0.62f, 1f);
        var copper = Lit("M_Copper", new Color(0.72f, 0.4f, 0.24f), 0.55f, 1f);

        // model
        var mi = (ModelImporter)AssetImporter.GetAtPath(AmmoFbx);
        if (mi == null) { Debug.LogError("[Pickup] Model yok: " + AmmoFbx); return; }
        mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true;
        mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
        mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
        mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk;
        mi.addCollider = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        void Remap(string n, Material m) => mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), m);
        Remap("M_AmmoCan", can); Remap("M_AmmoMetal", dark); Remap("M_Brass", brass); Remap("M_Copper", copper);
        mi.SaveAndReimport();

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(AmmoFbx);
        var srcMf = model.GetComponentInChildren<MeshFilter>(); var srcMr = model.GetComponentInChildren<MeshRenderer>();

        // prefab: kok (WorldPickup + tetik) korunur, kup yerine model alt nesne olur
        var root = PrefabUtility.LoadPrefabContents(AmmoPrefab);
        try
        {
            Object.DestroyImmediate(root.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(root.GetComponent<MeshFilter>());
            root.transform.localPosition = Vector3.zero; root.transform.localScale = Vector3.one;
            var old = root.transform.Find("Model"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var vis = new GameObject("Model");
            vis.transform.SetParent(root.transform, false);
            // eski kupun tabani -0.075'teydi; sahnedeki raf/yerdeki konumlar ayni kalsin
            vis.transform.localPosition = new Vector3(0f, -0.067f, 0f);
            vis.transform.localRotation = srcMf.transform.localRotation;
            vis.transform.localScale = srcMf.transform.localScale;
            vis.AddComponent<MeshFilter>().sharedMesh = srcMf.sharedMesh;
            vis.AddComponent<MeshRenderer>().sharedMaterials = srcMr.sharedMaterials;
            var box = root.GetComponent<BoxCollider>();
            box.isTrigger = true; box.center = new Vector3(0f, 0.2f, 0f); box.size = new Vector3(1.0f, 0.6f, 1.0f);
            PrefabUtility.SaveAsPrefabAsset(root, AmmoPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("[Pickup] Mermi kutusu modeli prefaba takildi: " + AmmoPrefab);
    }

    [MenuItem("Bozulma/Pickup/Mermi Onizleme")]
    static void PreviewAmmo()
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(AmmoPrefab);
        int i = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) != src || i >= 2) continue;
            var go = new GameObject("OnizlemeKamerasi") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = 40f; cam.nearClipPlane = 0.02f;
            var p = t.position;
            go.transform.position = p + new Vector3(0.9f, 0.55f, -1.1f) * (i == 0 ? 1f : 1.8f); go.transform.LookAt(p);
            var rt = new RenderTexture(1200, 800, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(1200, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1200, 800), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes($"Temp/Pickup_Ammo_{i}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
            Debug.Log($"[Pickup] Onizleme {i}: {t.name} @ {p}"); i++;
        }
    }

    static Material Lit(string name, Color color, float smooth, float metal, string baseTex = null, string normalTex = null)
    {
        string path = $"{Dir}/Materials/{name}.mat";
        if (!AssetDatabase.IsValidFolder(Dir + "/Materials")) AssetDatabase.CreateFolder(Dir, "Materials");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        m.SetFloat("_SmoothnessTextureChannel", 0f);
        if (baseTex != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Textures/{baseTex}.png"));
        if (normalTex != null)
        {
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Textures/{normalTex}.png"));
            m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
        }
        EditorUtility.SetDirty(m);
        return m;
    }
}
