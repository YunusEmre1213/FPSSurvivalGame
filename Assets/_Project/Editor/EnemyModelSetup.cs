// Bozulma - Suru ve Elit dusman modellerinin kurulumu.
// Blender'da Oncu'den turetilen Enemy_Suru.fbx / Enemy_Elite.fbx'i prefab'lara baglar: import ayarlari,
// malzemeler (kiyafetler Oncu'nun malzemelerini paylasir), Animator Controller ve prefab'daki silindirin yerine model.
// Not: Bilincli olarak AssetPostprocessor DEGIL. Yeni bir postprocessor eklemek Unity'nin projedeki tum
// doku/modelleri yeniden iceri almasina yol acar; burada ayarlar sadece bu iki modele uygulanir.
// Menu: Bozulma/Suru ve Elit Dusmanlarini Kur
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using Project.Gameplay.Enemies;

public static class EnemyModelSetup
{
    const string EnemiesRoot = "Assets/_Project/Art/Models/Enemies";
    const string OncuMats = EnemiesRoot + "/Oncu/Materials";
    const string OncuSkin = OncuMats + "/M_Oncu_Skin.mat";
    static readonly Color Glow = new Color(0.42f, 1f, 0.78f);

    class Config
    {
        public string key;            // Suru / Elite
        public string prefab;
        public float scale;           // model olcegi (prefab icinde)
        public float walk, run;       // blend esikleri (m/s, olcekli modelin gercek hizi)
        public float capsuleRadius, capsuleHeight, agentRadius, agentHeight;
        public float emission;        // deri catlak isiltisi carpani
        public Dictionary<string, string> shared = new Dictionary<string, string>();        // FBX malzemesi -> Oncu malzemesi
        public Dictionary<string, (Color c, float smooth, float glow)> flat = new Dictionary<string, (Color, float, float)>();
    }

    static IEnumerable<Config> Configs()
    {
        var suru = new Config
        {
            key = "Suru", prefab = "Assets/_Project/Prefabs/Enemies/Enemy_Suru_01.prefab",
            scale = 0.85f, walk = 1.4f, run = 4.2f,
            capsuleRadius = 0.45f, capsuleHeight = 1.15f, agentRadius = 0.45f, agentHeight = 1.2f, emission = 3.2f,
        };
        foreach (var part in new[] { "Jacket", "Trousers", "Scarf", "Boots", "Gloves", "Maw", "Teeth", "Fiber" })
            suru.shared["M_Suru_" + part] = OncuMats + "/M_Oncu_" + part + ".mat";
        suru.flat["M_Suru_Eye"] = (new Color(0.16f, 0.11f, 0.11f), 0.8f, 0f);   // goz yerine kapanmis islak zar
        suru.flat["M_Suru_Bone"] = (new Color(0.50f, 0.45f, 0.36f), 0.45f, 0f);
        yield return suru;

        var elite = new Config
        {
            key = "Elite", prefab = "Assets/_Project/Prefabs/Enemies/Enemy_Elite_01.prefab",
            scale = 1.18f, walk = 1.1f, run = 2.6f,
            capsuleRadius = 0.6f, capsuleHeight = 2.3f, agentRadius = 0.6f, agentHeight = 2.3f, emission = 2.2f,
        };
        foreach (var part in new[] { "Jacket", "Trousers", "Scarf", "Boots", "Gloves", "Harness", "Eye", "Maw", "Teeth", "Fiber" })
            elite.shared["M_Elite_" + part] = OncuMats + "/M_Oncu_" + part + ".mat";
        elite.flat["M_Elite_Mass"] = (new Color(0.05f, 0.034f, 0.03f), 0.72f, 0f);   // islak lif kutlesi
        elite.flat["M_Elite_Glow"] = (new Color(0.2f, 0.5f, 0.4f), 0.6f, 4f);         // kutledeki parlayan dugumler
        elite.flat["M_Elite_Bone"] = (new Color(0.52f, 0.46f, 0.36f), 0.4f, 0f);
        yield return elite;
    }

    [MenuItem("Bozulma/Suru ve Elit Dusmanlarini Kur")]
    public static void SetupAll()
    {
        foreach (var cfg in Configs())
        {
            string root = $"{EnemiesRoot}/{cfg.key}";
            string model = $"{root}/Enemy_{cfg.key}.fbx";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(model) == null)
            {
                Debug.LogError($"[Dusman] {model} bulunamadi.");
                continue;
            }
            ConfigureImporter(model, cfg.key);
            BuildMaterials(cfg, root, model);
            var controller = BuildController(cfg, model);
            BuildPrefab(cfg, model, controller);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Dusman] Suru ve Elit kurulumu tamam.");
    }

    // ------------------------------------------------------------------ import

    static void ConfigureImporter(string model, string key)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(model);
        mi.globalScale = 1f;
        mi.useFileScale = true;
        mi.bakeAxisConversion = true;
        mi.importBlendShapes = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importNormals = ModelImporterNormals.Import;
        mi.animationType = ModelImporterAnimationType.Generic;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
        mi.optimizeGameObjects = false;
        mi.skinWeights = ModelImporterSkinWeights.Standard;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        mi.SaveAndReimport();

        mi = (ModelImporter)AssetImporter.GetAtPath(model);
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            int i = c.takeName.LastIndexOf('|');
            string n = i >= 0 ? c.takeName.Substring(i + 1) : c.takeName;
            c.name = n;
            c.loopTime = n.EndsWith("_Idle") || n.EndsWith("_Walk") || n.EndsWith("_Run");
            c.loopPose = false;
        }
        mi.clipAnimations = clips;
        mi.SaveAndReimport();
    }

    // ------------------------------------------------------------------ malzemeler

    static Material Mat(string path, Material template)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        else if (template != null)
        {
            m.shader = template.shader;
            m.CopyPropertiesFromMaterial(template);
        }
        m.name = Path.GetFileNameWithoutExtension(path);
        return m;
    }

    static void BuildMaterials(Config cfg, string root, string model)
    {
        string dir = root + "/Materials";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(root, "Materials");
        var importer = (ModelImporter)AssetImporter.GetAtPath(model);
        void Remap(string name, Material m) =>
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), m);

        // Deri: Oncu'nun derisinden turetilir, kendi pisirilmis dokulariyla.
        var skin = Mat($"{dir}/M_{cfg.key}_Skin.mat", AssetDatabase.LoadAssetAtPath<Material>(OncuSkin));
        skin.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{root}/Textures/T_{cfg.key}_Body_BaseMap.png"));
        skin.SetColor("_BaseColor", Color.white);
        skin.EnableKeyword("_EMISSION");
        skin.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        skin.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{root}/Textures/T_{cfg.key}_Body_Emission.png"));
        skin.SetColor("_EmissionColor", Glow * cfg.emission);
        EditorUtility.SetDirty(skin);
        Remap($"M_{cfg.key}_Skin", skin);

        foreach (var kv in cfg.shared)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(kv.Value);
            if (m == null) { Debug.LogWarning($"[Dusman] Paylasilan malzeme yok: {kv.Value}"); continue; }
            Remap(kv.Key, m);
        }

        foreach (var kv in cfg.flat)
        {
            var m = Mat($"{dir}/{kv.Key}.mat", null);
            m.shader = Shader.Find("Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", kv.Value.c);
            m.SetFloat("_Smoothness", kv.Value.smooth);
            m.SetFloat("_Metallic", 0f);
            if (kv.Value.glow > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", Glow * kv.Value.glow);
            }
            EditorUtility.SetDirty(m);
            Remap(kv.Key, m);
        }
        importer.SaveAndReimport();
    }

    // ------------------------------------------------------------------ animator

    static AnimatorController BuildController(Config cfg, string model)
    {
        var clips = AssetDatabase.LoadAllAssetRepresentationsAtPath(model).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
        AnimationClip Clip(string suffix)
        {
            string n = $"{cfg.key}_{suffix}";
            if (clips.TryGetValue(n, out var c)) return c;
            Debug.LogError($"[Dusman] Klip bulunamadi: {n} (mevcut: {string.Join(", ", clips.Keys)})");
            return null;
        }

        string path = $"Assets/_Project/Animations/Enemy_{cfg.key}.controller";
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        ac.AddParameter("Death", AnimatorControllerParameterType.Trigger);
        var sm = ac.layers[0].stateMachine;

        var loco = ac.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(Clip("Idle"), 0f);
        tree.AddChild(Clip("Walk"), cfg.walk);
        tree.AddChild(Clip("Run"), cfg.run);
        sm.defaultState = loco;

        var attack = sm.AddState("Attack");
        attack.motion = Clip("Attack");
        var toAttack = sm.AddAnyStateTransition(attack);
        toAttack.AddCondition(AnimatorConditionMode.If, 0, "Attack");
        toAttack.hasExitTime = false;
        toAttack.duration = 0.08f;
        toAttack.canTransitionToSelf = false;
        var back = attack.AddTransition(loco);
        back.hasExitTime = true;
        back.exitTime = 0.92f;
        back.duration = 0.15f;

        var death = sm.AddState("Death");
        death.motion = Clip("Death");
        var toDeath = sm.AddAnyStateTransition(death);
        toDeath.AddCondition(AnimatorConditionMode.If, 0, "Death");
        toDeath.hasExitTime = false;
        toDeath.duration = 0.08f;
        toDeath.canTransitionToSelf = false;

        EditorUtility.SetDirty(ac);
        return ac;
    }

    // ------------------------------------------------------------------ prefab

    static void BuildPrefab(Config cfg, string model, AnimatorController controller)
    {
        var root = PrefabUtility.LoadPrefabContents(cfg.prefab);
        try
        {
            var mr = root.GetComponent<MeshRenderer>(); if (mr != null) Object.DestroyImmediate(mr);
            var mf = root.GetComponent<MeshFilter>(); if (mf != null) Object.DestroyImmediate(mf);
            var old = root.transform.Find("Model"); if (old != null) Object.DestroyImmediate(old.gameObject);

            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(model), root.transform);
            go.name = "Model";
            var agent = root.GetComponent<NavMeshAgent>();
            float baseOffset = agent != null ? agent.baseOffset : 1f;
            go.transform.localPosition = new Vector3(0f, -baseOffset, 0f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * cfg.scale;

            // Yonu dogrula: bekleme pozunda kafa kalcanin onunde (+Z) olmali.
            var idle = AssetDatabase.LoadAllAssetRepresentationsAtPath(model).OfType<AnimationClip>().FirstOrDefault(c => c.name == cfg.key + "_Idle");
            if (idle != null)
            {
                idle.SampleAnimation(go, 0f);
                var head = Find(go.transform, "Head"); var hips = Find(go.transform, "Hips");
                if (head != null && hips != null &&
                    root.transform.InverseTransformPoint(head.position).z < root.transform.InverseTransformPoint(hips.position).z)
                    go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            var animator = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            var cap = root.GetComponent<CapsuleCollider>();
            if (cap != null)
            {
                cap.radius = cfg.capsuleRadius;
                cap.height = cfg.capsuleHeight;
                cap.center = new Vector3(0f, -baseOffset + cfg.capsuleHeight * 0.5f, 0f);
            }
            if (agent != null)
            {
                agent.radius = cfg.agentRadius;
                agent.height = cfg.agentHeight;
            }

            var sync = root.GetComponent<EnemyAnimatorSync>() ?? root.AddComponent<EnemyAnimatorSync>();
            var so = new SerializedObject(sync);
            so.FindProperty("animator").objectReferenceValue = animator;
            so.FindProperty("speedNormalizer").floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var b = new Bounds(root.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            Debug.Log($"[Dusman] {cfg.key}: boyut {b.size}, yon {go.transform.localEulerAngles.y}");

            PrefabUtility.SaveAsPrefabAsset(root, cfg.prefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // Play modunda: Suru ve Elit'i oyuncunun 7 m onune koyar (gorsel kontrol icin).
    [MenuItem("Bozulma/Test/Suru ve Elit'i Oyuncunun Onune Koy")]
    static void SpawnInFrontOfPlayer()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) { Debug.LogWarning("[Dusman] Oyuncu bulunamadi."); return; }
        var cam = Camera.main != null ? Camera.main.transform : player.transform;
        var fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        var right = Vector3.Cross(Vector3.up, fwd);
        int i = 0;
        foreach (var cfg in Configs())
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(cfg.prefab);
            var p = player.transform.position + fwd * 7f + right * (i++ == 0 ? -1.8f : 1.8f);
            if (NavMesh.SamplePosition(p, out var hit, 5f, NavMesh.AllAreas)) p = hit.position;
            var go = Object.Instantiate(prefab, p, Quaternion.LookRotation(-fwd));
            Debug.Log($"[Dusman] Test: {go.name} {p}");
        }
    }

    [MenuItem("Bozulma/Test/Suru ve Elit'i Oyuncunun Onune Koy", true)]
    static bool SpawnInFrontOfPlayerValidate() => Application.isPlaying;

    static Transform Find(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t) { var r = Find(c, name); if (r != null) return r; }
        return null;
    }
}
