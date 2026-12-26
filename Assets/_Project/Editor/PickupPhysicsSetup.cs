using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Project.Gameplay.Items;

/// <summary>Toplanabilir esya prefablarina kati carpistirici, agirlik ve PickupPhysics ekler; tekrar calistirilabilir.</summary>
public static class PickupPhysicsSetup
{
    const string Dir = "Assets/_Project/Prefabs/Environment";
    const string MatPath = Dir + "/Esya.physicMaterial";

    [MenuItem("Bozulma/Esya/Yerdeki Esyalara Fizik Kur")]
    public static void Run()
    {
        if (Application.isPlaying) { Debug.LogWarning("[EsyaFizik] Oyun durdurulunca calistir."); return; }
        var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(MatPath);
        if (mat == null) { mat = new PhysicsMaterial(); AssetDatabase.CreateAsset(mat, MatPath); }
        mat.dynamicFriction = 0.55f; mat.staticFriction = 0.6f; mat.bounciness = 0.2f; mat.bounceCombine = PhysicsMaterialCombine.Average;
        EditorUtility.SetDirty(mat);

        foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { Dir }).Select(AssetDatabase.GUIDToAssetPath))
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<WorldPickup>() == null) continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            string info = Setup(root, mat);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("[EsyaFizik] " + info);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // Sahnede sabit (static) isaretli kopyalar fizikle hareket edemez.
        var scene = EditorSceneManager.GetActiveScene(); bool wasDirty = scene.isDirty; int cleared = 0, total = 0, added = 0;
        foreach (var p in Object.FindObjectsByType<WorldPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            total++;
            // Prefabdan gelmeyen, sahneye elle konmus esyalar.
            if (p.GetComponent<PickupPhysics>() == null) { Debug.Log("[EsyaFizik] sahne: " + Setup(p.gameObject, mat)); added++; }
            foreach (var t in p.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetStaticEditorFlags(t.gameObject) != 0) { GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); cleared++; }
        }
        if (cleared + added > 0) EditorSceneManager.MarkSceneDirty(scene);
        bool saved = cleared + added > 0 && !wasDirty && EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[EsyaFizik] bitti: sahnede {total} esya, {added} tanesine fizik eklendi, {cleared} static isareti kalkti, sahne onceden kirli={wasDirty}, kaydedildi={saved}");
    }

    static string Setup(GameObject root, PhysicsMaterial mat)
    {
        foreach (var c in root.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) Object.DestroyImmediate(c);
        // Balta ve kova da ayni kurallarla: disbukey kabuk.

        var mf = root.GetComponentInChildren<MeshFilter>(); var mesh = mf.sharedMesh;
        string n = root.name; float mass; Collider solid;
        if (n.Contains("Wood"))
        {
            var c = mf.gameObject.AddComponent<CapsuleCollider>(); c.direction = 1; c.radius = mesh.bounds.extents.x; c.height = mesh.bounds.size.y; c.center = mesh.bounds.center; solid = c; mass = 1.8f;
        }
        else if (n.Contains("Ammo") || n.EndsWith("Et"))
        {
            var c = mf.gameObject.AddComponent<BoxCollider>(); c.center = mesh.bounds.center; c.size = mesh.bounds.size; solid = c; mass = n.Contains("Ammo") ? 2.2f : 0.6f;
        }
        else
        {
            // Konserve/sise/pil: disbukey kabuk - dik durur, devrilince yuvarlanir.
            var c = mf.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = mesh; c.convex = true; solid = c;
            mass = n.Contains("Food") ? 0.5f : n.Contains("Water") ? 0.6f : n.Contains("Battery") ? 0.4f : 1.6f;
        }
        solid.sharedMaterial = mat;

        if (!root.TryGetComponent<Rigidbody>(out var rb)) rb = root.AddComponent<Rigidbody>();
        rb.mass = mass; rb.linearDamping = 0.15f; rb.angularDamping = 1.8f; rb.isKinematic = false; rb.useGravity = true;
        if (root.GetComponent<PickupPhysics>() == null) root.AddComponent<PickupPhysics>();
        return $"{n}: {solid.GetType().Name} boy={Vector3.Scale(mesh.bounds.size, mf.transform.lossyScale):F2} m, {mass} kg, tetik={root.GetComponentsInChildren<Collider>().Count(c => c.isTrigger)}, parca={root.GetComponentsInChildren<MeshFilter>().Length}";
    }
}
