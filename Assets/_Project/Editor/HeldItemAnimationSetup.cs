// Birinci sahis kollari (FP_Arms.fbx) kurulumu.
//  - FPArmsImporter: FBX'i Generic olarak ice aktarir (Blender'daki poz birebir korunur),
//    Idle/Walk/Run/Aim kliplerini dongu yapar.
//  - Menu "Bozulma > FP Kollari Kur":
//      * FP_Arms.controller'i olusturur (Equip -> Idle/Walk/Run -> Unequip, Ates/Sarjor/Vurus),
//      * FP kollarini Main Camera'nin altina ekler, esya soketlerini FP sag ele tasir,
//      * govde karakterini sadece golge dusuren hale getirir ve eski kol katmanini kaldirir.
using System.Collections.Generic;
using System.Linq;
using Project.Gameplay.Items;
using Project.Gameplay.Player;
using Project.Gameplay.Tools;
using Project.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public class FPArmsImporter : AssetPostprocessor
{
    public const string FbxPath = "Assets/_Project/Art/Models/HeldProps/FPArms/FP_Arms.fbx";

    private bool IsOurs => assetPath.Replace('\\', '/') == FbxPath;

    private void OnPreprocessModel()
    {
        if (!IsOurs) return;
        var mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Generic;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
        mi.importCameras = false;
        mi.importLights = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.optimizeGameObjects = false; // HoldPoint_* ve FP_Cam* isaretleri sahnede kalmali
    }

    private void OnPreprocessAnimation()
    {
        if (!IsOurs) return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            string n = c.takeName;
            int bar = n.LastIndexOf('|');
            if (bar >= 0) n = n.Substring(bar + 1);
            c.name = n;
            c.loopTime = n.EndsWith("_Idle") || n.EndsWith("_Walk") || n.EndsWith("_Run") || n.EndsWith("_Aim");
        }
        mi.clipAnimations = clips;
    }
}

public static class FPArmsBuilder
{
    private const string OutDir = "Assets/_Project/Animations";
    private const string OutController = OutDir + "/FP_Arms.controller";
    private const string SurvivalistController = "Assets/_ThirdParty/Survivalist/Animations/SurvivalistAnimator.controller";
    private const float WalkSpeed = 4.5f, RunSpeed = 8.1f; // FirstPersonController: moveSpeed, moveSpeed * sprint
    private static readonly string[] Items = { null, "Pistol", "Axe", "Flashlight", "Bucket" }; // HeldItemAnimator.Item sirasi

    /// <summary>Dur/yuru/kos agaclarinin zamani "Cycle" parametresinden gelir; HeldItemAnimator onu adimlara baglar.</summary>
    private static int LinkCycleToSteps(AnimatorController ctrl)
    {
        if (ctrl.parameters.All(p => p.name != "Cycle")) ctrl.AddParameter("Cycle", AnimatorControllerParameterType.Float);
        int n = 0;
        foreach (var s in ctrl.layers[0].stateMachine.states)
        {
            if (!(s.state.motion is BlendTree)) continue;
            s.state.timeParameter = "Cycle"; s.state.timeParameterActive = true; EditorUtility.SetDirty(s.state); n++;
        }
        return n;
    }

    [MenuItem("Bozulma/FP Kol Salinimini Adimlara Bagla")]
    public static void LinkCycleMenu()
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(OutController);
        int n = LinkCycleToSteps(ctrl);
        EditorUtility.SetDirty(ctrl); AssetDatabase.SaveAssets();
        Debug.Log($"[FPKol] {n} hareket durumu adim dongusune baglandi.");
    }

    [MenuItem("Bozulma/FP Kollari Kur")]
    public static void Build()
    {
        // --- 1) Ice aktar, malzemeleri karakterin mevcut malzemelerine bagla ---
        var mi = (ModelImporter)AssetImporter.GetAtPath(FPArmsImporter.FbxPath);
        if (mi == null) { EditorUtility.DisplayDialog("FP Kollari", FPArmsImporter.FbxPath + " bulunamadi.", "Tamam"); return; }
        mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
        mi.SaveAndReimport();

        var clips = AssetDatabase.LoadAllAssetsAtPath(FPArmsImporter.FbxPath).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).GroupBy(c => c.name).ToDictionary(g => g.Key, g => g.First());
        var needed = new List<string> { "Pistol_Aim", "Pistol_Fire", "Pistol_Reload", "Axe_Swing" };
        for (int k = 1; k < Items.Length; k++)
            foreach (var s in new[] { "_Idle", "_Walk", "_Run", "_Equip", "_Unequip" }) needed.Add(Items[k] + s);
        var missing = needed.Where(n => !clips.ContainsKey(n)).ToList();
        if (missing.Count > 0)
        {
            EditorUtility.DisplayDialog("FP Kollari", "Eksik klipler: " + string.Join(", ", missing) + "\nBulunan: " + string.Join(", ", clips.Keys), "Tamam");
            return;
        }

        // --- 2) Animator Controller ---
        if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/_Project", "Animations");
        AssetDatabase.DeleteAsset(OutController);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(OutController);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("HeldItem", AnimatorControllerParameterType.Int);
        ctrl.AddParameter("Aim", AnimatorControllerParameterType.Bool);
        foreach (var t in new[] { "ItemFire", "ItemReload", "ItemSwing", "ItemUnequip" })
            ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);

        var sm = ctrl.layers[0].stateMachine;
        var start = sm.AddState("Lowered", new Vector3(0, -200, 0));
        start.motion = clips["Pistol_Unequip"];
        sm.defaultState = start;

        var equip = new AnimatorState[Items.Length];
        var home = new AnimatorState[Items.Length];
        var unequip = new AnimatorState[Items.Length];
        for (int k = 1; k < Items.Length; k++)
        {
            string n = Items[k];
            equip[k] = sm.AddState(n + "_Equip", new Vector3(250 * k, 0, 0));
            equip[k].motion = clips[n + "_Equip"];

            home[k] = ctrl.CreateBlendTreeInController(n, out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(clips[n + "_Idle"], 0f);
            tree.AddChild(clips[n + "_Walk"], WalkSpeed);
            tree.AddChild(clips[n + "_Run"], RunSpeed);

            unequip[k] = sm.AddState(n + "_Unequip", new Vector3(250 * k, 200, 0));
            unequip[k].motion = clips[n + "_Unequip"];

            var t1 = equip[k].AddTransition(home[k]); t1.hasExitTime = true; t1.exitTime = 0.9f; t1.duration = 0.08f;
            var t2 = home[k].AddTransition(unequip[k]); t2.hasExitTime = false; t2.duration = 0.05f;
            t2.AddCondition(AnimatorConditionMode.If, 0, "ItemUnequip");
        }

        for (int j = 1; j < Items.Length; j++)
        {
            var s = start.AddTransition(equip[j]); s.hasExitTime = false; s.duration = 0.05f;
            s.AddCondition(AnimatorConditionMode.Equals, j, "HeldItem");
            for (int k = 1; k < Items.Length; k++)
            {
                // Indirme bitti -> yeni esyayi cek
                var u = unequip[k].AddTransition(equip[j]); u.hasExitTime = true; u.exitTime = 0.95f; u.duration = 0.05f;
                u.AddCondition(AnimatorConditionMode.Equals, j, "HeldItem");
                if (j == k) continue;
                // Yedek: indirme tetiklenmeden esya degisirse
                var d = home[k].AddTransition(equip[j]); d.hasExitTime = false; d.duration = 0.1f;
                d.AddCondition(AnimatorConditionMode.Equals, j, "HeldItem");
            }
        }

        var aim = sm.AddState("Pistol_Aim", new Vector3(250, 400, 0));
        aim.motion = clips["Pistol_Aim"];
        var ai = home[1].AddTransition(aim); ai.hasExitTime = false; ai.duration = 0.15f; ai.AddCondition(AnimatorConditionMode.If, 0, "Aim");
        var ao = aim.AddTransition(home[1]); ao.hasExitTime = false; ao.duration = 0.15f; ao.AddCondition(AnimatorConditionMode.IfNot, 0, "Aim");
        var au = aim.AddTransition(unequip[1]); au.hasExitTime = false; au.duration = 0.05f; au.AddCondition(AnimatorConditionMode.If, 0, "ItemUnequip");

        AddAction(sm, home[1], clips["Pistol_Fire"], "ItemFire", 0.02f, true);
        AddAction(sm, home[1], clips["Pistol_Reload"], "ItemReload", 0.08f, false);
        AddAction(sm, home[2], clips["Axe_Swing"], "ItemSwing", 0.04f, false);

        // Sigara: durumlara koddan (SmokingController -> PlayState) gecilir; buradan sadece cikislar.
        bool hasSmoke = new[] { "Smoke_Light", "Smoke_Idle", "Smoke_Walk", "Smoke_Run", "Smoke_Puff", "Smoke_Finish" }.All(clips.ContainsKey);
        if (hasSmoke)
        {
            var sLight = sm.AddState("Smoke_Light", new Vector3(0, 600, 0)); sLight.motion = clips["Smoke_Light"];
            var sLoop = ctrl.CreateBlendTreeInController("Smoke", out BlendTree smokeTree, 0);
            smokeTree.blendType = BlendTreeType.Simple1D;
            smokeTree.blendParameter = "Speed";
            smokeTree.useAutomaticThresholds = false;
            smokeTree.AddChild(clips["Smoke_Idle"], 0f);
            smokeTree.AddChild(clips["Smoke_Walk"], WalkSpeed);
            smokeTree.AddChild(clips["Smoke_Run"], RunSpeed);
            var sPuff = sm.AddState("Smoke_Puff", new Vector3(500, 600, 0)); sPuff.motion = clips["Smoke_Puff"];
            var sFinish = sm.AddState("Smoke_Finish", new Vector3(750, 600, 0)); sFinish.motion = clips["Smoke_Finish"];
            var t1 = sLight.AddTransition(sLoop); t1.hasExitTime = true; t1.exitTime = 0.97f; t1.duration = 0.1f;
            var t2 = sPuff.AddTransition(sLoop); t2.hasExitTime = true; t2.exitTime = 0.97f; t2.duration = 0.1f;
            var t3 = sFinish.AddTransition(start); t3.hasExitTime = true; t3.exitTime = 0.97f; t3.duration = 0.05f;
        }
        else
        {
            Debug.LogWarning("[FPArmsBuilder] FP_Arms.fbx icinde sigara klipleri yok - sigara kurulmadi.");
        }
        LinkCycleToSteps(ctrl);
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();

        // --- 3) Sahne ---
        var eq = Object.FindFirstObjectByType<EquipmentController>(FindObjectsInactive.Include);
        var cam = Camera.main;
        if (eq == null || cam == null)
        {
            EditorUtility.DisplayDialog("FP Kollari", "Controller olusturuldu ama sahnede EquipmentController veya MainCamera bulunamadi. Oyun sahnesini acip tekrar calistir.", "Tamam");
            return;
        }

        // Eski FP kollari varsa kaldir (soketler varsa once kameraya geri al)
        var oldRig = cam.GetComponentInChildren<FPArmsRig>(true);
        var socketFields = new (Object comp, string field)[]
        {
            (Object.FindFirstObjectByType<WeaponController>(FindObjectsInactive.Include), "weaponSocket"),
            (Object.FindFirstObjectByType<AxeController>(FindObjectsInactive.Include), "axeSocket"),
            (Object.FindFirstObjectByType<BucketController>(FindObjectsInactive.Include), "bucketSocket"),
            (Object.FindFirstObjectByType<FlashlightController>(FindObjectsInactive.Include), "flashlightSocket"),
        };
        var sockets = new List<Transform>();
        foreach (var (comp, field) in socketFields)
        {
            if (comp == null) continue;
            var t = new SerializedObject(comp).FindProperty(field)?.objectReferenceValue as Transform;
            if (t != null) sockets.Add(t);
        }
        if (oldRig != null)
        {
            foreach (var s in sockets) if (s.IsChildOf(oldRig.transform)) Undo.SetTransformParent(s, cam.transform, "FP Arms");
            Undo.DestroyObjectImmediate(oldRig.gameObject);
        }

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(FPArmsImporter.FbxPath);
        var arms = (GameObject)PrefabUtility.InstantiatePrefab(model, cam.transform);
        Undo.RegisterCreatedObjectUndo(arms, "FP Arms");
        arms.name = "FP_Arms";
        var anim = arms.GetComponent<Animator>();
        if (anim == null) anim = arms.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var rig = arms.AddComponent<FPArmsRig>();
        rig.Align();

        var bodyAnimator = new SerializedObject(eq).FindProperty("animator").objectReferenceValue as Animator;
        var held = arms.AddComponent<HeldItemAnimator>();
        var heldSo = new SerializedObject(held);
        heldSo.FindProperty("speedSource").objectReferenceValue = bodyAnimator;
        heldSo.ApplyModifiedPropertiesWithoutUndo();

        // Sigara bileseni (Y tusu)
        if (hasSmoke) SetupSmoking(arms);

        // Soketleri FP sag ele tasi
        Transform fpHand = FindDeep(arms.transform, "RightHand");
        foreach (var s in sockets)
        {
            Undo.SetTransformParent(s, fpHand, "FP Arms");
            s.localPosition = Vector3.zero; s.localRotation = Quaternion.identity; s.localScale = Vector3.one;
        }

        // Govde: eski kol katmanini birak, Survivalist'e don, sadece golge dussun (kollar FP modelden geliyor)
        var survivalist = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(SurvivalistController);
        if (bodyAnimator != null)
        {
            Undo.RecordObject(bodyAnimator, "FP Arms");
            if (survivalist != null) bodyAnimator.runtimeAnimatorController = survivalist;
            var oldHeld = bodyAnimator.GetComponent<HeldItemAnimator>();
            if (oldHeld != null) Undo.DestroyObjectImmediate(oldHeld);
            foreach (var r in bodyAnimator.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(r, "FP Arms");
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }
        var eqSo = new SerializedObject(eq);
        if (survivalist != null) eqSo.FindProperty("defaultAnimatorController").objectReferenceValue = survivalist;
        eqSo.ApplyModifiedProperties();

        // Onceki denemenin artiklari
        AssetDatabase.DeleteAsset(OutDir + "/PlayerHeldItems.controller");
        AssetDatabase.DeleteAsset(OutDir + "/HeldItemArms.mask");

        EditorSceneManager.MarkSceneDirty(eq.gameObject.scene);
        Selection.activeObject = arms;
        Debug.Log($"[FPArmsBuilder] Kuruldu: {arms.name} -> {cam.name}, {sockets.Count} soket tasindi, controller: {OutController}");
        EditorUtility.DisplayDialog("FP Kollari", $"Kuruldu. {sockets.Count} esya soketi FP sag ele tasindi.\nSahneyi kaydet (Ctrl+S).", "Tamam");
    }

    // ------------------------------------------------------------------ sigara

    private const string VfxDir = "Assets/_Project/Art/VFX";
    private const string SmokeTex = VfxDir + "/T_SmokePuff.png";
    private const string CigFbx = "Assets/_Project/Art/Models/HeldProps/Held_Cigarette.fbx";
    private const string LighterFbx = "Assets/_Project/Art/Models/HeldProps/Held_Lighter.fbx";

    private static void SetupSmoking(GameObject arms)
    {
        var ti = AssetImporter.GetAtPath(SmokeTex) as TextureImporter;
        if (ti != null)
        {
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SmokeTex);
        var smokeMat = MakeParticleMaterial(VfxDir + "/M_Smoke.mat", tex, additive: false);
        var flameMat = MakeParticleMaterial(VfxDir + "/M_LighterFlame.mat", tex, additive: true);

        var smoking = arms.GetComponent<SmokingController>();
        if (smoking == null) smoking = arms.AddComponent<SmokingController>();
        var so = new SerializedObject(smoking);
        so.FindProperty("cigarettePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(CigFbx);
        so.FindProperty("lighterPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(LighterFbx);
        so.FindProperty("smokeMaterial").objectReferenceValue = smokeMat;
        so.FindProperty("flameMaterial").objectReferenceValue = flameMat;
        so.ApplyModifiedPropertiesWithoutUndo();
        SmokingAudioSetup.Assign(smoking, onlyMissing: false);
        if (so.FindProperty("cigarettePrefab").objectReferenceValue == null || so.FindProperty("lighterPrefab").objectReferenceValue == null)
            Debug.LogWarning("[FPArmsBuilder] Held_Cigarette.fbx / Held_Lighter.fbx bulunamadi.");
    }

    private static Material MakeParticleMaterial(string path, Texture2D tex, bool additive)
    {
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) { Debug.LogWarning("[FPArmsBuilder] URP Particles/Unlit shader bulunamadi."); return null; }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew) mat = new Material(shader);
        mat.shader = shader;
        if (tex != null) { mat.SetTexture("_BaseMap", tex); mat.mainTexture = tex; }
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f);                 // Transparent
        mat.SetFloat("_Blend", additive ? 2f : 0f);   // 0 Alpha, 2 Additive
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        if (isNew) AssetDatabase.CreateAsset(mat, path);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void AddAction(AnimatorStateMachine sm, AnimatorState home, AnimationClip clip, string trigger, float blendIn, bool allowRetrigger)
    {
        var st = sm.AddState(clip.name);
        st.motion = clip;
        var tin = home.AddTransition(st); tin.hasExitTime = false; tin.duration = blendIn;
        tin.AddCondition(AnimatorConditionMode.If, 0, trigger);
        if (allowRetrigger)
        {
            var again = st.AddTransition(st); again.hasExitTime = false; again.duration = 0.02f;
            again.AddCondition(AnimatorConditionMode.If, 0, trigger);
        }
        var tout = st.AddTransition(home); tout.hasExitTime = true; tout.exitTime = 0.9f; tout.duration = 0.1f;
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            var found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }
}
