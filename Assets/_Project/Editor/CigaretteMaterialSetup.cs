// Sigara ucu (kor, kul, yanik kagit) icin URP malzemelerini olusturur ve Held_Cigarette.fbx'teki
// malzemelere otomatik esler. Derleme sonrasi kendiliginden calisir; elle: "Bozulma > Sigara Malzemelerini Kur".
using System.Linq;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class CigaretteMaterialSetup
{
    private const string Vfx = "Assets/_Project/Art/VFX";
    private const string CigFbx = "Assets/_Project/Art/Models/HeldProps/Held_Cigarette.fbx";

    static CigaretteMaterialSetup()
    {
        EditorApplication.delayCall += () => Setup(force: false);
    }

    [MenuItem("Bozulma/Sigara Malzemelerini Kur")]
    public static void SetupMenu() => Setup(force: true);

    private static void Setup(bool force)
    {
        if (AssetImporter.GetAtPath(CigFbx) is not ModelImporter mi) return;
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) return;

        var ember = Ensure(Vfx + "/M_CigEmber.mat", lit, m =>
        {
            m.SetTexture("_BaseMap", Load(Vfx + "/T_CigEmber_Base.png"));
            m.SetColor("_BaseColor", new Color(0.55f, 0.36f, 0.20f)); // yakilmadan once tutun rengi (kod degistirir)
            m.SetTexture("_EmissionMap", Load(Vfx + "/T_CigEmber_Emission.png"));
            m.SetColor("_EmissionColor", Color.black);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetFloat("_Smoothness", 0.15f);
        });
        var ash = Ensure(Vfx + "/M_CigAsh.mat", lit, m =>
        {
            m.SetTexture("_BaseMap", Load(Vfx + "/T_CigAsh.png"));
            m.SetColor("_BaseColor", new Color(0.92f, 0.91f, 0.89f));
            m.SetFloat("_Smoothness", 0.05f);
        });
        var charred = Ensure(Vfx + "/M_CigChar.mat", lit, m =>
        {
            m.SetColor("_BaseColor", new Color(0.05f, 0.035f, 0.025f));
            m.SetFloat("_Smoothness", 0.1f);
        });

        var map = mi.GetExternalObjectMap();
        bool changed = false;
        changed |= Remap(mi, map, "M_Cig_Ember", ember);
        changed |= Remap(mi, map, "M_Cig_Ash", ash);
        changed |= Remap(mi, map, "M_Cig_Char", charred);
        if (changed || force)
        {
            mi.SaveAndReimport();
            Debug.Log("[CigaretteMaterialSetup] Sigara ucu malzemeleri (kor/kul/yanik kagit) Held_Cigarette.fbx'e baglandi.");
        }
    }

    private static Texture2D Load(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

    private static Material Ensure(string path, Shader shader, System.Action<Material> configure)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(shader);
        configure(mat);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static bool Remap(ModelImporter mi, System.Collections.Generic.Dictionary<AssetImporter.SourceAssetIdentifier, Object> map, string name, Material mat)
    {
        if (mat == null) return false;
        var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
        if (map.TryGetValue(id, out var current) && current == mat) return false;
        mi.AddRemap(id, mat);
        return true;
    }
}
