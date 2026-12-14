// Bozulma - Oncu dusman modeli kurulumu.
// Enemy_Oncu.fbx'i (Blender'da Bozulma_Survivor'dan bozularak uretildi) Enemy_Oncu_01 prefab'ina baglar:
// URP malzemeleri, Animator Controller (Idle/Walk/Run blend + Attack + Death) ve prefab'daki silindirin yerine model.
// Menu: Bozulma/Oncu Dusmanini Kur
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public class OncuEnemySetup : AssetPostprocessor
{
    const string Root = "Assets/_Project/Art/Models/Enemies/Oncu";
    const string ModelPath = Root + "/Enemy_Oncu.fbx";
    const string MatDir = Root + "/Materials";
    const string TexDir = Root + "/Textures";
    const string SurvivorTex = "Assets/_Project/Art/Models/Bozulma_Survivor/Textures";
    const string SurvivorMat = "Assets/_Project/Art/Models/Bozulma_Survivor/Materials";
    const string ControllerPath = "Assets/_Project/Animations/Enemy_Oncu.controller";
    const string PrefabPath = "Assets/_Project/Prefabs/Enemies/Enemy_Oncu_01.prefab";

    // Blender hiz birimi m/s: EnemyAnimatorSync.speedNormalizer = 1 ile birebir.
    const float WalkSpeed = 1.2f;
    const float RunSpeed = 3.0f;

    // (Blender malzeme adi, Survivor kaynak malzemesi, pisirilmis base map)
    static readonly (string mat, string source, string baseMap)[] Cloth =
    {
        ("M_Oncu_Skin", "MAT_CH_Body", "T_Oncu_Body_BaseMap"),
        ("M_Oncu_Jacket", "MAT_CL_Jacket", "T_Oncu_Jacket_BaseMap"),
        ("M_Oncu_Trousers", "MAT_CL_Trousers", "T_Oncu_Trousers_BaseMap"),
        ("M_Oncu_Scarf", "MAT_CL_Sweater_Scarf", "T_Oncu_Scarf_BaseMap"),
        ("M_Oncu_Harness", "MAT_BP_Harness", "T_Oncu_Harness_BaseMap"),
        ("M_Oncu_Boots", "MAT_CL_Boots", "T_Oncu_Boots_BaseMap"),
        ("M_Oncu_Gloves", "MAT_CL_Gloves", "T_Oncu_Gloves_BaseMap"),
    };

    // ------------------------------------------------------------------ import

    void OnPreprocessModel()
    {
        if (assetPath.Replace('\\', '/') != ModelPath) return;
        var mi = (ModelImporter)assetImporter;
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
    }

    void OnPreprocessAnimation()
    {
        if (assetPath.Replace('\\', '/') != ModelPath) return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            string n = ShortName(c.takeName);
            c.name = n;
            bool loop = n == "Oncu_Idle" || n == "Oncu_Walk" || n == "Oncu_Run";
            c.loopTime = loop;
            c.loopPose = false;
            c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = false;
        }
        mi.clipAnimations = clips;
    }

    void OnPreprocessTexture()
    {
        string p = assetPath.Replace('\\', '/');
        if (!p.StartsWith(TexDir)) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true;
        ti.mipmapEnabled = true;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
    }

    static string ShortName(string take)
    {
        int i = take.LastIndexOf('|');
        return i >= 0 ? take.Substring(i + 1) : take;
    }

    // ------------------------------------------------------------------ menu

    [MenuItem("Bozulma/Oncu Dusmanini Kur")]
    public static void Setup()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null)
        {
            Debug.LogError("[Oncu] " + ModelPath + " bulunamadi.");
            return;
        }

        AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);
        BuildMaterials();
        var controller = BuildController();
        BuildPrefab(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[Oncu] Kurulum tamam: malzemeler, " + ControllerPath + ", " + PrefabPath);
    }

    static Material LoadOrCreate(string name, Material template)
    {
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        else if (template != null)
        {
            m.CopyPropertiesFromMaterial(template);
            m.shader = template.shader;
        }
        m.name = name;
        return m;
    }

    static void BuildMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Root, "Materials");

        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        var lit = Shader.Find("Universal Render Pipeline/Lit");

        foreach (var (matName, source, baseMap) in Cloth)
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(SurvivorMat + "/" + source + ".mat");
            var m = LoadOrCreate(matName, src);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + baseMap + ".png");
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);

            if (matName == "M_Oncu_Skin")
            {
                var em = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_Oncu_Body_Emission.png");
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetTexture("_EmissionMap", em);
                m.SetColor("_EmissionColor", new Color(0.42f, 1f, 0.78f) * 2.2f);
                m.SetFloat("_Smoothness", 0.55f); // biraz islak, olu deri
            }
            EditorUtility.SetDirty(m);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matName), m);
        }

        void Flat(string name, Color c, float smooth, Color emission = default)
        {
            var m = LoadOrCreate(name, null);
            m.shader = lit;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            if (emission.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
            EditorUtility.SetDirty(m);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), m);
        }

        Flat("M_Oncu_Eye", new Color(0.70f, 0.72f, 0.66f), 0.75f);   // sut gibi bulanik goz
        Flat("M_Oncu_Maw", new Color(0.20f, 0.05f, 0.05f), 0.8f);    // islak agiz ici
        Flat("M_Oncu_Teeth", new Color(0.58f, 0.52f, 0.36f), 0.35f);
        Flat("M_Oncu_Fiber", new Color(0.05f, 0.04f, 0.04f), 0.7f);  // islak kok lifleri

        importer.SaveAndReimport();
    }

    static AnimatorController BuildController()
    {
        var clips = AssetDatabase.LoadAllAssetRepresentationsAtPath(ModelPath).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);

        AnimationClip Clip(string n)
        {
            if (clips.TryGetValue(n, out var c)) return c;
            Debug.LogError("[Oncu] Klip bulunamadi: " + n + " (mevcut: " + string.Join(", ", clips.Keys) + ")");
            return null;
        }

        if (File.Exists(ControllerPath)) AssetDatabase.DeleteAsset(ControllerPath);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        ac.AddParameter("Death", AnimatorControllerParameterType.Trigger);

        var sm = ac.layers[0].stateMachine;

        var loco = ac.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(Clip("Oncu_Idle"), 0f);
        tree.AddChild(Clip("Oncu_Walk"), WalkSpeed);
        tree.AddChild(Clip("Oncu_Run"), RunSpeed);
        // Yurume/kosma klipleri ayak kaymasini azaltmak icin hiza gore hizlanir.
        var children = tree.children;
        children[1].timeScale = 1f;
        children[2].timeScale = 1f;
        tree.children = children;
        sm.defaultState = loco;

        var attack = sm.AddState("Attack");
        attack.motion = Clip("Oncu_Attack");
        var toAttack = sm.AddAnyStateTransition(attack);
        toAttack.AddCondition(AnimatorConditionMode.If, 0, "Attack");
        toAttack.hasExitTime = false;
        toAttack.duration = 0.06f;
        toAttack.canTransitionToSelf = false;
        var back = attack.AddTransition(loco);
        back.hasExitTime = true;
        back.exitTime = 0.9f;
        back.duration = 0.15f;

        var death = sm.AddState("Death");
        death.motion = Clip("Oncu_Death");
        var toDeath = sm.AddAnyStateTransition(death);
        toDeath.AddCondition(AnimatorConditionMode.If, 0, "Death");
        toDeath.hasExitTime = false;
        toDeath.duration = 0.08f;
        toDeath.canTransitionToSelf = false;

        EditorUtility.SetDirty(ac);
        return ac;
    }

    static void BuildPrefab(AnimatorController controller)
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            // Eski silindir gorunumu
            var mf = root.GetComponent<MeshFilter>();
            var mr = root.GetComponent<MeshRenderer>();
            if (mr != null) Object.DestroyImmediate(mr);
            if (mf != null) Object.DestroyImmediate(mf);

            var old = root.transform.Find("Model");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
            model.name = "Model";

            // NavMeshAgent baseOffset koku yukari kaldirir; ayaklar yere bassin.
            var agent = root.GetComponent<UnityEngine.AI.NavMeshAgent>();
            float baseOffset = agent != null ? agent.baseOffset : 1f;
            model.transform.localPosition = new Vector3(0f, -baseOffset, 0f);
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            // Yonu dogrula: kambur durusta kafa kalcanin onunde olmali (+Z).
            var idle = AssetDatabase.LoadAllAssetRepresentationsAtPath(ModelPath).OfType<AnimationClip>().FirstOrDefault(c => c.name == "Oncu_Idle");
            if (idle != null)
            {
                idle.SampleAnimation(model, 0f);
                var head = FindDeep(model.transform, "Head");
                var hips = FindDeep(model.transform, "Hips");
                if (head != null && hips != null)
                {
                    float fwd = root.transform.InverseTransformPoint(head.position).z - root.transform.InverseTransformPoint(hips.position).z;
                    if (fwd < 0f) model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
            }

            var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                smr.updateWhenOffscreen = false;
            }

            var cap = root.GetComponent<CapsuleCollider>();
            if (cap != null) { cap.radius = 0.4f; cap.height = 2f; cap.center = Vector3.zero; }

            var sync = root.GetComponent<Project.Gameplay.Enemies.EnemyAnimatorSync>()
                       ?? root.AddComponent<Project.Gameplay.Enemies.EnemyAnimatorSync>();
            var so = new SerializedObject(sync);
            so.FindProperty("animator").objectReferenceValue = animator;
            so.FindProperty("speedNormalizer").floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var bounds = new Bounds(root.transform.position, Vector3.zero);
            foreach (var r in model.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
            Debug.Log($"[Oncu] Model boyutu: {bounds.size} (yukseklik {bounds.size.y:F2} m), yon: {model.transform.localEulerAngles.y}");

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var r = FindDeep(c, name);
            if (r != null) return r;
        }
        return null;
    }
}
