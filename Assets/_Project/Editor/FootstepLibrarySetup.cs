using System.Collections.Generic;
using System.Linq;
using Project.Gameplay.Player;
using UnityEditor;
using UnityEngine;

/// <summary>"Footsteps - Essentials" paketindeki sesleri zeminlere dagitip Resources/FootstepLibrary varligini kurar.</summary>
public static class FootstepLibrarySetup
{
    private const string Pack = "Assets/_ThirdParty/Footsteps - Essentials";
    private const string AssetPath = "Assets/_Project/Resources/FootstepLibrary.asset";
    private const int MaxPerSet = 10;

    [MenuItem("Bozulma/Ses/Adim Kutuphanesini Kur")]
    public static void Build()
    {
        var lib = AssetDatabase.LoadAssetAtPath<FootstepLibrary>(AssetPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<FootstepLibrary>();
            AssetDatabase.CreateAsset(lib, AssetPath);
        }
        lib.sets = new[]
        {
            Make(GroundSurface.Grass,  "Grass", 1f, 0.85f),
            Make(GroundSurface.Leaves, "Leaves", 0.9f, 1.25f),
            Make(GroundSurface.Mud,    "Mud", 0.9f, 0.8f),
            Make(GroundSurface.Dirt,   "DirtyGround", 1f, 0.9f),
            Make(GroundSurface.Gravel, "Gravel", 0.85f, 1.25f),
            Make(GroundSurface.Wood,   "Wood", 0.9f, 1.15f),
            Make(GroundSurface.Metal,  "Metal", 0.75f, 1.35f),
            Make(GroundSurface.Rock,   "Rock", 0.9f, 1f),
        };
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssetIfDirty(lib);
        Debug.Log("[AdimSesi] kuruldu: " + string.Join(", ", lib.sets.Select(s => $"{s.surface} {s.walk.Length}/{s.run.Length}/{s.jump.Length}/{s.land.Length}")));
        var terrain = Terrain.activeTerrain;
        if (terrain != null)
            Debug.Log("[AdimSesi] arazi katmanlari: " + string.Join(", ", terrain.terrainData.terrainLayers.Select(l => $"{l.name}={PlayerFootsteps.FromLayer(l)}")));
    }

    private static FootstepLibrary.Set Make(GroundSurface surface, string folder, float volume, float loudness)
    {
        var all = AssetDatabase.FindAssets("t:AudioClip", new[] { $"{Pack}/Footsteps_{folder}" })
            .Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
        AudioClip[] Pick(System.Func<string, bool> match) => all.Where(match).Take(MaxPerSet)
            .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(c => c != null).ToArray();
        string Name(string p) => System.IO.Path.GetFileNameWithoutExtension(p);
        return new FootstepLibrary.Set
        {
            surface = surface, volume = volume, loudness = loudness,
            walk = Pick(p => p.Contains("_Walk/")),
            run = Pick(p => p.Contains("_Run/")),
            jump = Pick(p => Name(p).Contains("Jump_Start")),
            land = Pick(p => Name(p).Contains("Jump_Land")),
        };
    }
}
