// Bozulma - Survivor karakteri için Unity (URP) içe aktarma yardımcısı.
// Kurulum: Bu dosyayı projede herhangi bir "Editor" klasörüne koy.
// Bozulma_Survivor.fbx ve Textures klasörünü aynı klasöre (ör. Assets/Characters/Bozulma_Survivor/) kopyala.
// Sonra menüden: Tools > Bozulma > Survivor URP Malzemelerini Kur
using System.IO;
using UnityEditor;
using UnityEngine;

public class BozulmaSurvivorImporter : AssetPostprocessor
{
    const string ModelName = "Bozulma_Survivor";

    static readonly string[] Parts =
    {
        "CH_Body", "CL_Jacket", "CL_Sweater_Scarf", "CL_Trousers", "CL_Boots",
        "CL_Gloves", "CL_Beanie", "BP_Backpack", "BP_Harness", "BP_Gear"
    };

    // --- Dokular: normal map ve doğrusal (linear) veri dokuları ---
    void OnPreprocessTexture()
    {
        string file = Path.GetFileNameWithoutExtension(assetPath);
        if (!file.StartsWith("T_")) return;
        if (!assetPath.Replace('\\', '/').Contains(ModelName)) return;

        var ti = (TextureImporter)assetImporter;
        ti.mipmapEnabled = true;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;

        if (file.EndsWith("_Normal"))
        {
            ti.textureType = TextureImporterType.NormalMap;
        }
        else if (file.EndsWith("_MetallicSmoothness") || file.EndsWith("_Occlusion"))
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = false;
        }
        else if (file.EndsWith("_BaseMap"))
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
        }
    }

    // --- Model: Humanoid rig, Blender ölçeği, LOD ---
    void OnPreprocessModel()
    {
        if (Path.GetFileNameWithoutExtension(assetPath) != ModelName) return;
        var mi = (ModelImporter)assetImporter;
        mi.globalScale = 1f;
        mi.useFileScale = true;
        mi.bakeAxisConversion = true;
        mi.importBlendShapes = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.Import; // Blender'ın MikkTSpace tangentleri (bake ile birebir)
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = false;
        mi.optimizeGameObjects = false;
        mi.skinWeights = ModelImporterSkinWeights.Standard; // 4 kemik
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
    }

    [MenuItem("Tools/Bozulma/Survivor URP Malzemelerini Kur")]
    static void SetupMaterials()
    {
        string[] guids = AssetDatabase.FindAssets(ModelName + " t:Model");
        if (guids.Length == 0)
        {
            EditorUtility.DisplayDialog("Bozulma", ModelName + ".fbx projede bulunamadı.", "Tamam");
            return;
        }
        string modelPath = AssetDatabase.GUIDToAssetPath(guids[0]);
        string dir = Path.GetDirectoryName(modelPath).Replace('\\', '/');
        string texDir = dir + "/Textures";
        string matDir = dir + "/Materials";
        if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(dir, "Materials");

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
        {
            EditorUtility.DisplayDialog("Bozulma", "URP Lit shader bulunamadı. Proje URP kullanıyor mu?", "Tamam");
            return;
        }

        var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        int made = 0;
        foreach (string part in Parts)
        {
            string matPath = $"{matDir}/MAT_{part}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = lit;

            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/T_{part}_BaseMap.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/T_{part}_Normal.png");
            var ms = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/T_{part}_MetallicSmoothness.png");
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/T_{part}_Occlusion.png");

            mat.SetColor("_BaseColor", Color.white);
            if (baseMap) mat.SetTexture("_BaseMap", baseMap);
            if (normal)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (ms)
            {
                mat.SetTexture("_MetallicGlossMap", ms);
                mat.SetFloat("_Smoothness", 1f);          // alfa kanalı x 1
                mat.SetFloat("_SmoothnessTextureChannel", 0); // Metallic Alpha
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (ao)
            {
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetFloat("_OcclusionStrength", 0.85f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);

            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "MAT_" + part), mat);
            made++;
        }
        AssetDatabase.SaveAssets();
        importer.SaveAndReimport();
        EditorUtility.DisplayDialog("Bozulma", $"{made} URP malzemesi kuruldu ve modele bağlandı.", "Tamam");
    }
}
