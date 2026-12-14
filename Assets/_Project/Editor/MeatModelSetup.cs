// Cig et (CigEt.prefab) icin Blender'da modellenen et modelini prefab'a uygular.
// - Meat_Raw.fbx ice aktarildiginda otomatik calisir (prefab hala Unity kupunu kullaniyorsa).
// - Elle: menu "Bozulma > Et Modelini Uygula".
// Prefab'in GUID'i, WorldPickup (esya: Cig Et), Rigidbody ve tetik collider'i korunur; geyik referanslari bozulmaz.
using System.Linq;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public class MeatModelSetup : AssetPostprocessor
{
    private const float PickupRadius = 0.7f;

    // Derlemeden sonra: prefab et modeline gecmis ama toplama kuresi yoksa (eski kurulum) bir kez duzelt.
    static MeatModelSetup()
    {
        EditorApplication.delayCall += () =>
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) return;
            var mf = prefab.GetComponent<MeshFilter>();
            bool usesMeat = mf != null && mf.sharedMesh != null && mf.sharedMesh.name != "Cube";
            bool hasSphere = prefab.GetComponents<SphereCollider>().Any(s => s.isTrigger);
            if (usesMeat && !hasSphere) Apply();
        };
    }

    private const string Dir = "Assets/_Project/Art/Models/Meat";
    private const string Fbx = Dir + "/Meat_Raw.fbx";
    private const string BaseTex = Dir + "/T_RawMeat_BaseColor.png";
    private const string NormalTex = Dir + "/T_RawMeat_Normal.png";
    private const string MatPath = Dir + "/M_RawMeat.mat";
    private const string PrefabPath = "Assets/_Project/Prefabs/Environment/CigEt.prefab";

    private void OnPreprocessTexture()
    {
        if (assetPath == NormalTex)
        {
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.NormalMap;
        }
    }

    private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        if (!imported.Contains(Fbx)) return;
        EditorApplication.delayCall += () =>
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var mf = prefab != null ? prefab.GetComponent<MeshFilter>() : null;
            // Sadece hala Unity'nin hazir kupu duruyorsa otomatik uygula; elle yapilan ayarlari ezme.
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "Cube") Apply();
        };
    }

    [MenuItem("Bozulma/Et Modelini Uygula")]
    public static void Apply()
    {
        var mesh = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Mesh>().FirstOrDefault();
        if (mesh == null) { Debug.LogWarning("[MeatModelSetup] " + Fbx + " icinde mesh bulunamadi."); return; }

        // --- malzeme (URP Lit, islak et gorunumu)
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) { Debug.LogWarning("[MeatModelSetup] URP Lit shader bulunamadi."); return; }
            mat = new Material(lit);
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BaseTex);
        var nrmTex = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalTex);
        if (baseTex != null) { mat.SetTexture("_BaseMap", baseTex); mat.mainTexture = baseTex; }
        mat.SetColor("_BaseColor", Color.white);
        if (nrmTex != null)
        {
            mat.SetTexture("_BumpMap", nrmTex);
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
        }
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.62f); // cig et islak ve hafif parlak
        EditorUtility.SetDirty(mat);

        // --- prefab
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var mf = root.GetComponent<MeshFilter>();
            if (mf == null) mf = root.AddComponent<MeshFilter>();
            var mr = root.GetComponent<MeshRenderer>();
            if (mr == null) mr = root.AddComponent<MeshRenderer>();
            mf.sharedMesh = mesh;
            mr.sharedMaterial = mat;
            root.transform.localScale = Vector3.one; // model gercek boyutta (~26 x 14 x 8 cm)

            Bounds b = mesh.bounds;
            foreach (var box in root.GetComponents<BoxCollider>())
            {
                if (box.isTrigger)
                {
                    // Eski kutu tetik kaldirilir; yerine yonden bagimsiz bir kure gelir (asagida).
                    Object.DestroyImmediate(box, true);
                }
                else
                {
                    box.center = b.center;
                    box.size = b.size * 0.92f; // fizik: modelin govdesi
                }
            }
            // Toplama alani: WorldPickup oyuncunun (CharacterController) bu tetige GIRMESINE bakiyor.
            // Et kucuk ve yerde yattigi icin genis bir kure olmali; yoksa oyuncu ustune basmadan giremez.
            var sphere = root.GetComponents<SphereCollider>().FirstOrDefault(s => s.isTrigger);
            if (sphere == null) { sphere = root.AddComponent<SphereCollider>(); sphere.isTrigger = true; }
            sphere.center = b.center;
            sphere.radius = PickupRadius;
            var rb = root.GetComponent<Rigidbody>();
            if (rb != null) rb.mass = 0.6f;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[MeatModelSetup] CigEt prefab'i et modeline guncellendi (" + mesh.name + ", " + mesh.triangles.Length / 3 + " ucgen).");
    }
}
