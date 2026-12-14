// Sigara seslerini (cakmak acma/cakma/kapama, nefes, ufleme) sahnedeki SmokingController'a baglar.
// Derleme sonrasi acik sahnede eksik sesleri kendiliginden doldurur (sahneyi kaydetmen gerekir);
// elle: "Bozulma > Sigara Seslerini Bagla".
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Project.Gameplay.Player;

[InitializeOnLoad]
public static class SmokingAudioSetup
{
    private const string Dir = "Assets/_Project/Audio/Smoking/";
    private static readonly (string field, string file)[] Clips =
    {
        ("lighterOpenClip", "SFX_Lighter_Open.wav"),
        ("lighterFlickClip", "SFX_Lighter_Flick.mp3"),
        ("lighterCloseClip", "SFX_Lighter_Close.wav"),
        ("inhaleClip", "SFX_Cig_Inhale.wav"),
        ("exhaleClip", "SFX_Cig_Exhale.wav"),
    };

    static SmokingAudioSetup()
    {
        EditorApplication.delayCall += () => Assign(onlyMissing: true);
        EditorSceneManager.sceneOpened += (scene, mode) => Assign(onlyMissing: true);
    }

    [MenuItem("Bozulma/Sigara Seslerini Bagla")]
    public static void AssignMenu() => Assign(onlyMissing: false);

    /// <summary>FP kollari kurulurken de cagrilir.</summary>
    public static void Assign(SmokingController sc, bool onlyMissing)
    {
        if (sc == null) return;
        var so = new SerializedObject(sc);
        bool changed = false;
        foreach (var (field, file) in Clips)
        {
            var prop = so.FindProperty(field);
            if (prop == null || (onlyMissing && prop.objectReferenceValue != null)) continue;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Dir + file);
            if (clip == null || prop.objectReferenceValue == clip) continue;
            prop.objectReferenceValue = clip;
            changed = true;
        }
        if (!changed) return;
        so.ApplyModifiedProperties();
        if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(sc.gameObject.scene);
        Debug.Log("[SmokingAudioSetup] Sigara sesleri baglandi: " + sc.name + " (sahneyi kaydet).", sc);
    }

    private static void Assign(bool onlyMissing)
    {
        if (Application.isPlaying) return;
        foreach (var sc in Object.FindObjectsByType<SmokingController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Assign(sc, onlyMissing);
    }
}
