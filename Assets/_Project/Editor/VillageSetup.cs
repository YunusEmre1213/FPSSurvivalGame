// Bozulma - koy duzenlemesi. Ilk adim: iki koy kopyasini incele (Temp/Koy_Analiz.txt).
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.AI;
using TMPro;
using Project.Data;
using Project.Gameplay.Interaction;
using Project.Gameplay.Items;

public static class VillageSetup
{
    [MenuItem("Bozulma/Dunya/Koy Analizi (Temp)")]
    static void Analyze()
    {
        var sb = new StringBuilder();
        foreach (var root in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name.StartsWith("Villages")))
        {
            sb.AppendLine($"=== {root.name} pos {root.position} rotY {root.eulerAngles.y:0} scale {root.localScale} cocuk {root.childCount} aktif {root.gameObject.activeSelf}");
            foreach (Transform c in root)
            {
                var rs = c.GetComponentsInChildren<Renderer>(true);
                var b = rs.Length > 0 ? rs[0].bounds : new Bounds(c.position, Vector3.zero); foreach (var r in rs) b.Encapsulate(r.bounds);
                var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(c.gameObject);
                var mbs = c.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m != null && m.GetType().Namespace != null && m.GetType().Namespace.StartsWith("Project")).Select(m => m.GetType().Name + "@" + m.name).Distinct();
                sb.AppendLine($"  {c.name} | kaynak {(src != null ? AssetDatabase.GetAssetPath(src) : "-")} | merkez ({b.center.x:0},{b.center.z:0}) boyut ({b.size.x:0}x{b.size.y:0}x{b.size.z:0}) aktif {c.gameObject.activeSelf} | {string.Join(", ", mbs)}");
            }
        }
        // sahnede koy evlerine referans veren gorev hedefleri
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb == null || mb.GetType().Namespace == null || !mb.GetType().Namespace.StartsWith("Project")) continue;
            var t = mb.transform; var top = t; while (top.parent != null) top = top.parent;
            if (!top.name.StartsWith("Villages")) continue;
            var so = new SerializedObject(mb); var it = so.GetIterator();
            var props = new StringBuilder();
            while (it.NextVisible(true)) if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue != null) props.Append($"{it.name}={it.objectReferenceValue.name}; ");
            sb.AppendLine($"BILESEN {top.name}/{t.name}: {mb.GetType().Name} pos ({t.position.x:0},{t.position.z:0}) {props}");
        }
        System.IO.File.WriteAllText("Temp/Koy_Analiz.txt", sb.ToString());
        Debug.Log("[Koy] Analiz Temp/Koy_Analiz.txt");
    }

    const string PrefabDir = "Assets/_Project/Prefabs/Environment/Village";
    const string SrcScene = "Assets/_ThirdParty/Flooded_Grounds/Scenes/PreAsembeld_Buildings.unity";
    public static readonly string[] Candidates =
    {
        "Pref_BrickHouse_A", "Pref_BrickHouse_B", "Pref_BrickHouse_C", "Pref_Cabin2_A", "Pref_Cabin2_B", "Pref_Barn2_A", "Pref_Barn2_B",
        "Pref_GreenHouse_B", "Pref_GreenHouse1_A", "Pref_IndBuilding2_A", "Pref_IndBuilding2_B", "Pref_Cabin1_B",
    };

    /// <summary>Hazir kurulmus binalari kaynak sahneden prefab olarak alir (ucuncu parti sahneye dokunmaz).</summary>
    internal static void ExtractPrefabs()
    {
        if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs/Environment", "Village");
        var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var src = EditorSceneManager.OpenScene(SrcScene, OpenSceneMode.Additive);
        try
        {
            foreach (var root in src.GetRootGameObjects())
            {
                if (!Candidates.Contains(root.name)) continue;
                string path = $"{PrefabDir}/Koy_{root.name.Replace("Pref_", "")}.prefab";
                var copy = Object.Instantiate(root); copy.name = root.name;
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(copy, active);
                copy.transform.position = Vector3.zero;
                PrefabUtility.SaveAsPrefabAsset(copy, path);
                Object.DestroyImmediate(copy);
            }
        }
        finally { EditorSceneManager.CloseScene(src, true); }
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Bozulma/Dunya/Koy Bina Fotograflari (Temp)")]
    static void Photos()
    {
        ExtractPrefabs();
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var lgo = new GameObject("L"); var l = lgo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.3f;
            lgo.transform.rotation = Quaternion.Euler(40f, -35f, 0f); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lgo, scene);
            var cgo = new GameObject("C"); var cam = cgo.AddComponent<Camera>(); cam.scene = scene; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.32f, 0.34f, 0.36f); cam.fieldOfView = 35f; UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cgo, scene);
            var rt = new RenderTexture(640, 480, 24); cam.targetTexture = rt;
            var log = new StringBuilder();
            for (int i = 0; i < Candidates.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Koy_{Candidates[i].Replace("Pref_", "")}.prefab"); if (prefab == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                CheckpointSetup.FixMaterials(go);
                var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) { Object.DestroyImmediate(go); continue; }
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float d = b.extents.magnitude / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.0f;
                cgo.transform.position = b.center + new Vector3(0.75f, 0.5f, -1f).normalized * d;
                cgo.transform.LookAt(b.center); cam.nearClipPlane = d * 0.02f; cam.farClipPlane = d * 4f;
                cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(640, 480, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 640, 480), 0, 0); tex.Apply(); RenderTexture.active = null;
                System.IO.File.WriteAllBytes($"Temp/KoyFoto_{i:00}.png", tex.EncodeToPNG()); Object.DestroyImmediate(tex);
                log.AppendLine($"{i} {Candidates[i]} boyut {b.size.x:0.0}x{b.size.y:0.0}x{b.size.z:0.0} merkez-pivot {(b.center - go.transform.position).ToString("0.0")} r={rs.Length}");
                Object.DestroyImmediate(go);
            }
            cam.targetTexture = null; rt.Release();
            Debug.Log("[Koy] Fotograflar\n" + log);
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // ================================================================== kopyanin yerine ciftlik kumesi
    const string RootName = "Bozulma_KoyCiftlik";
    const string OldTag = " [eski kopya]";
    const string NoteTitle = "Köy Duyurusu";
    const string NoteBody =
        "TAHLİYE DUYURUSU\n\nKN-7'den gelecek konvoy salı sabahı köy meydanında olacaktır. Herkes yanına bir çanta, su ve ilaçlarını alsın. " +
        "Hayvanlar ahırda bırakılacak. Ormana kimse girmesin.\n\n- Muhtarlık\n\n" +
        "(Altına kurşun kalemle eklenmiş)\nSalı geçti. Konvoy gelmedi. Geceleri ahırdan ses geliyor ama hayvanların hepsi öldü.\n" +
        "Biz güneye, telsiz kulesine yürüyoruz. Bizi arayan olursa oraya gelsin.";

    static System.Func<Vector3, float> H; static Transform cur;

    [MenuItem("Bozulma/Dunya/6 Koy Duzenle (kopyayi kaldir, ciftlik kur)")]
    static void Build()
    {
        var terrain = Terrain.activeTerrain; if (terrain == null) { Debug.LogError("[Koy] Terrain yok."); return; }
        H = p => terrain.SampleHeight(p) + terrain.transform.position.y;
        ExtractPrefabs();

        // 1) kopyayi kapat (silmez; adiyla isaretler)
        int off = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "Villages (1)" || t.name == "Villages (1)" + OldTag)
            {
                Undo.RecordObject(t.gameObject, "Koy kopyasi");
                t.name = "Villages (1)" + OldTag; t.gameObject.SetActive(false); off++;
            }

        // 2) ciftlik kumesi
        var old = GameObject.Find(RootName); if (old != null) Undo.DestroyObjectImmediate(old);
        var root = new GameObject(RootName); Undo.RegisterCreatedObjectUndo(root, "Koy ciftlik");
        cur = root.transform;
        GameObject P(string path) { var g = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (g == null) Debug.LogWarning("[Koy] Prefab yok: " + path); return g; }
        string V(string n) => $"{PrefabDir}/Koy_{n}.prefab";
        const string FCP = "Assets/_ThirdParty/URP GanzSe Free Camping Props/Prefabs/", KIT = "Assets/_ThirdParty/Kits/PREFABS/", ENV = "Assets/_Project/Prefabs/Environment/";

        var house = Put(P(V("BrickHouse_B")), new Vector3(216f, 0, -38f), 0f, true);
        var barn = Put(P(V("Barn2_B")), new Vector3(248f, 0, -40f), 0f, true);
        var shop = Put(P(V("IndBuilding2_A")), new Vector3(198f, 0, -62f), 90f, true);

        var lootEv = AssetDatabase.LoadAssetAtPath<LootTableData>("Assets/_Project/Data/LootTable_Ev.asset");
        // avlu
        Put(P(FCP + "FCP_Wagon_Type1_Color1.prefab"), new Vector3(229f, 0, -60f), 115f, false, col: true);
        Put(P("Assets/_ThirdParty/OlegWER/RustyCarsFree/Prefabs/SM_asset_02.prefab"), new Vector3(237f, 0, -64f), 205f, false, col: true);
        Put(P(FCP + "FCP_BundleOfWood_Type1_Color1.prefab"), new Vector3(205f, 0, -49f), 20f, false, col: true);
        Put(P(KIT + "BARREL_YELLOW.prefab"), new Vector3(207.5f, 0, -57f), 0f, false, col: true);
        Put(P(KIT + "BARREL_ALUM.prefab"), new Vector3(208.2f, 0, -58.2f), 40f, false, col: true);
        Put(P(KIT + "BARREL_ALUM.prefab"), new Vector3(209.4f, 0, -56.5f), 0f, false, col: true, euler: new Vector3(90f, 0, 0));
        var c1 = Put(P(FCP + "FCP_WoodenCrate_Type1__Color1.prefab"), new Vector3(239f, 0, -50f), 15f, false, col: true);
        Lootable(c1, lootEv);
        var c2 = Put(P("Assets/_ThirdParty/Locker_HQ/Prefabs/locker_rusty_b.prefab"), new Vector3(206.5f, 0, -66f), 270f, false, col: true);
        Lootable(c2, lootEv);
        // duyuru masasi: evin onunde
        var hb = WB(house);
        var table = Put(P(KIT + "TABLE_1.prefab"), new Vector3(hb.center.x + 4f, 0, hb.min.z - 3f), 8f, false, col: true);
        var paper = OnTop(table, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Environment/POI/Kesif_NotKagidi.prefab"), 0f);
        if (paper != null)
        {
            paper.name = "Not_KoyDuyurusu";
            var sc = paper.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 1.7f;
            var note = paper.AddComponent<NoteInteractable>(); var so = new SerializedObject(note);
            so.FindProperty("title").stringValue = NoteTitle; so.FindProperty("body").stringValue = NoteBody;
            so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Cinzel/static/Cinzel-SemiBold SDF.asset");
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        // kopyadan kalkan toplanabilirlerin yerine (ust uste yigmadan)
        foreach (var (p, x, z) in new[] { ("Pickup_Food_01", 226f, -52f), ("Pickup_Food_01", 244f, -59f), ("Pickup_Water_01", 211f, -52f), ("Pickup_Water_01", 250f, -57f),
                                          ("Pickup_Ammo_01", 203f, -71f), ("Pickup_Battery_03", 233f, -49f), ("Pickup_Battery_03", 196f, -72f) })
            Put(P(ENV + p + ".prefab"), new Vector3(x, 0, z), Random.Range(0f, 360f), false);

        CheckpointSetup.FixMaterials(root);
        foreach (var r in root.GetComponentsInChildren<Renderer>())
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        Debug.Log($"[Koy] Kopya kapatildi ({off}). Ciftlik kuruldu: ev {(house != null)}, ahir {(barn != null)}, atolye {(shop != null)}; {root.GetComponentsInChildren<Renderer>().Length} renderer.");
    }

    static GameObject Put(GameObject prefab, Vector3 w, float yaw, bool building, bool col = false, Vector3? euler = null)
    {
        if (prefab == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cur);
        go.transform.rotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(euler ?? Vector3.zero);
        go.transform.position = w;
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(rb);
        var b = WB(go);
        go.transform.position += new Vector3(w.x - b.center.x, 0, w.z - b.center.z);
        b = WB(go);
        float[] hs = { H(new Vector3(b.min.x, 0, b.min.z)), H(new Vector3(b.max.x, 0, b.max.z)), H(new Vector3(b.min.x, 0, b.max.z)), H(new Vector3(b.max.x, 0, b.min.z)), H(b.center) };
        go.transform.position += Vector3.up * (hs.Min() - b.min.y - (building ? 0.1f : 0.03f));
        if (building)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null && !mf.name.ToLowerInvariant().Contains("glass"))
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }
        else if (col && go.GetComponentInChildren<Collider>() == null)
        {
            var lb = LocalBounds(go); var bc = go.AddComponent<BoxCollider>(); bc.center = lb.center; bc.size = lb.size;
        }
        return go;
    }

    static GameObject OnTop(GameObject baseGo, GameObject prefab, float yaw)
    {
        if (baseGo == null || prefab == null) return null;
        var bb = WB(baseGo);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cur);
        go.transform.rotation = baseGo.transform.rotation * Quaternion.Euler(0, yaw, 0);
        go.transform.position = bb.center;
        var b = WB(go); go.transform.position += new Vector3(0, bb.max.y - b.min.y + 0.002f, 0);
        return go;
    }

    static void Lootable(GameObject g, LootTableData loot)
    {
        if (g == null || loot == null) return;
        var holder = new GameObject(g.name + "_Yagma"); holder.transform.SetParent(cur, false);
        holder.transform.position = WB(g).center; g.transform.SetParent(holder.transform, true);
        var trig = holder.AddComponent<SphereCollider>(); trig.isTrigger = true; trig.radius = 1.6f;
        var lc = holder.AddComponent<LootContainer>(); var so = new SerializedObject(lc);
        so.FindProperty("lootTable").objectReferenceValue = loot; so.ApplyModifiedPropertiesWithoutUndo();
    }

    static Bounds WB(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
    }

    static Bounds LocalBounds(GameObject go)
    {
        bool any = false; var lb = new Bounds();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue; var mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = go.transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!any) { lb = new Bounds(p, Vector3.zero); any = true; } else lb.Encapsulate(p);
            }
        }
        return lb;
    }

    // ================================================================== navigasyon
    [MenuItem("Bozulma/Dunya/7 Navigasyonu Yeniden Pisir")]
    static void Rebake()
    {
        var surfaces = Object.FindObjectsByType<Unity.AI.Navigation.NavMeshSurface>(FindObjectsSortMode.None);
        if (surfaces.Length == 0) { Debug.LogWarning("[Koy] NavMeshSurface yok."); return; }
        Unity.AI.Navigation.Editor.NavMeshAssetManager.instance.StartBakingSurfaces(surfaces);
        Debug.Log($"[Koy] {surfaces.Length} NavMeshSurface pisirilmeye basladi.");
    }

    [MenuItem("Bozulma/Dunya/Koy Onizleme")]
    static void Preview()
    {
        var t = Terrain.activeTerrain; float Hh(Vector3 p) => t.SampleHeight(p) + t.transform.position.y;
        var shots = new (string n, Vector3 from, Vector3 to)[]
        {
            ("1_Avlu", new Vector3(214f, 1.7f, -80f), new Vector3(226f, 4f, -45f)),
            ("2_Yol", new Vector3(176f, 1.7f, -66f), new Vector3(215f, 3f, -45f)),
            ("3_Ustten", new Vector3(170f, 60f, -110f), new Vector3(222f, 0f, -70f)),
        };
        foreach (var (n, from, to) in shots)
        {
            var go = new GameObject("OnizlemeKamerasi") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = 60f; cam.farClipPlane = 1000f; cam.nearClipPlane = 0.05f;
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
            var a = from; a.y += Hh(from); var b = to; b.y += Hh(to);
            go.transform.position = a; go.transform.LookAt(b);
            var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes($"Temp/Koy_{n}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
        Debug.Log("[Koy] Onizleme Temp/Koy_*.png");
    }
}
