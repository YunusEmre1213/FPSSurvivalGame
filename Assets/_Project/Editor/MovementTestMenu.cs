using System.Collections;
using System.Globalization;
using Project.Gameplay.Player;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Hareketi tus basmadan olcer: oyuncuyu havadaki bos bir test pistine alir, sahte girdi verir,
/// hizlanma/durma surelerini, yokusu, ziplamayi ve kamera tepkilerini gunluge yazar. Sadece editorde.
/// </summary>
public static class MovementTestMenu
{
    private class FakeInput : IInputProvider
    {
        public Vector2 Move, Look; public bool Sprint, Crouch; public int JumpFrame = -1;
        public Vector2 MoveInput => Move;
        public Vector2 LookDelta => Look;
        public bool SprintHeld => Sprint;
        public bool CrouchHeld => Crouch;
        public bool JumpPressedThisFrame => Time.frameCount == JumpFrame;
        public bool CrouchTogglePressedThisFrame => false;
        public bool FireHeld => false;
        public bool Aim; public bool AimHeld => Aim;
        public bool LeanLeft, LeanRight; public bool LeanLeftHeld => LeanLeft; public bool LeanRightHeld => LeanRight;
        public bool FirePressedThisFrame => false;
        public int PickupFrame = -1; public bool PickupPressedThisFrame => Time.frameCount == PickupFrame;
        public bool InteractPressedThisFrame => false;
        public bool PausePressedThisFrame => false;
        public bool InventoryPressedThisFrame => false;
        public bool ReloadPressedThisFrame => false;
        public bool FlashlightToggledThisFrame => false;
        public bool EquipWeaponPressedThisFrame => false;
        public bool EquipFlashlightPressedThisFrame => false;
        public bool EquipAxePressedThisFrame => false;
        public bool EquipBucketPressedThisFrame => false;
        public bool JournalPressedThisFrame => false;
        public bool SmokePressedThisFrame => false;
    }

    private static readonly Vector3 Origin = new Vector3(0f, 300f, 0f);

    [MenuItem("Bozulma/Test/8 Hareket Testi (otomatik)")]
    private static void Run()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[HareketTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;
        var fpc = Object.FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) fpc.StartCoroutine(Routine(fpc));
    }

    [MenuItem("Bozulma/Test/9 Ayarlar Panelini Ac")]
    private static void OpenSettings()
    {
        var panel = Object.FindAnyObjectByType<Project.UI.SettingsPanelController>(FindObjectsInactive.Include);
        if (Application.isPlaying && panel != null) { Application.runInBackground = true; panel.Open(); Log("ayarlar acildi"); }
    }

    private static void Log(string s) => Debug.Log("[HareketTest] " + s);
    private static string F(float v, int d = 2) => v.ToString("F" + d, CultureInfo.InvariantCulture);

    private static GameObject Box(Vector3 pos, Vector3 size, Quaternion rot)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = "HareketTestPisti"; g.transform.SetPositionAndRotation(pos, rot); g.transform.localScale = size;
        return g;
    }

    [MenuItem("Bozulma/Test/12 El, Nisan ve Cevre Testi (otomatik)")]
    private static void RunHands()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[ElTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;
        var fpc = Object.FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) fpc.StartCoroutine(HandsRoutine(fpc));
    }

    private static void Shot(string name)
    {
        var cam = Camera.main; var old = cam.targetTexture;
        var rt = new RenderTexture(960, 540, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(960, 540, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply();
        RenderTexture.active = null; cam.targetTexture = old;
        System.IO.File.WriteAllBytes("Temp/El_" + name + ".png", tex.EncodeToPNG());
        Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
    }

    private static IEnumerator HandsRoutine(FirstPersonController fpc)
    {
        const System.Reflection.BindingFlags Priv = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        void L(string s) => Debug.Log("[ElTest] " + s);
        var weapon = Object.FindAnyObjectByType<Project.Gameplay.Weapons.WeaponController>();
        var fpcInput = typeof(FirstPersonController).GetField("_input", Priv); var gunInput = weapon.GetType().GetField("_input", Priv);
        object realInput = fpcInput.GetValue(fpc);
        var cc = fpc.GetComponent<CharacterController>(); var motion = Object.FindAnyObjectByType<ViewmodelMotion>();
        var health = fpc.GetComponent<PlayerHealth>(); var hp = typeof(PlayerHealth).GetField("_currentHealth", Priv);
        var stamina = fpc.GetComponent<PlayerStamina>(); var staminaProp = typeof(PlayerStamina).GetProperty("CurrentStamina");
        Vector3 startPos = fpc.transform.position; Quaternion startRot = fpc.transform.rotation;
        var input = new FakeInput(); fpcInput.SetValue(fpc, input); gunInput.SetValue(weapon, input);
        void Place(Vector3 p) { cc.enabled = false; fpc.transform.position = p; Physics.SyncTransforms(); cc.enabled = true; }
        void Heal(float v) { hp.SetValue(health, v); Project.Core.EventBus.Publish(new PlayerHealthChangedEvent(v, 100f)); }
        var frame = new WaitForEndOfFrame(); var cam = Camera.main;
        var floor = Box(Origin + Vector3.down * 0.5f, new Vector3(200f, 1f, 200f), Quaternion.identity);
        Place(Origin + new Vector3(0f, 0.1f, -90f)); fpc.transform.rotation = Quaternion.identity;
        yield return new WaitForSeconds(0.8f); yield return frame; Shot("1_normal");
        float fov0 = cam.fieldOfView; L($"A silah elde={weapon.enabled && HeldItemAnimator.Active.Current == HeldItemAnimator.Item.Pistol} gorus={F(fov0, 1)}");

        // Donus gecikmesi
        float lagMax = 0f; Vector3 lagAt = Vector3.zero; float t0 = Time.time;
        while (Time.time - t0 < 0.4f) { input.Look = new Vector2(Time.deltaTime * 200f / 2f, 0f); yield return null; if (Mathf.Abs(motion.Lag.y) > Mathf.Abs(lagMax)) { lagMax = motion.Lag.y; lagAt = motion.Lag; } }
        float rate = fpc.LookVelocity.x; yield return frame; Shot("2_donus"); input.Look = Vector2.zero; yield return new WaitForSeconds(0.8f);
        L($"B donus {F(rate, 0)} derece/sn: el gecikmesi={F(lagMax)} derece, durunca={F(motion.Lag.y)} (0)");
        fpc.transform.rotation = Quaternion.identity;

        // Kosu
        input.Move = Vector2.up; input.Sprint = true; yield return new WaitForSeconds(1.1f); yield return frame; Shot("3_kosu");
        L($"C kosu hiz={F(fpc.HorizontalSpeed)} el inmesi={F(motion.SprintLower)} (1.00)");
        // Kosarken nisan: kosu biter
        input.Aim = true; yield return new WaitForSeconds(0.8f);
        L($"D nisanda yuruyus={F(fpc.HorizontalSpeed)} (2.48) kosuyor={fpc.IsSprinting} (False) el inmesi={F(motion.SprintLower)} (0) gorus={F(cam.fieldOfView, 1)} ({F(fov0 * 0.78f, 1)})");
        input.Move = Vector2.zero; input.Sprint = false; staminaProp.SetValue(stamina, 100f); yield return new WaitForSeconds(0.6f); yield return frame; Shot("4_nisan");
        Transform muzzle = null, rear = null;
        foreach (var t in weapon.transform.root.GetComponentsInChildren<Transform>()) { if (t.name == "MuzzlePoint") muzzle = t; if (t.name == "BarrelRear") rear = t; }
        if (muzzle != null && rear != null)
        {
            Vector3 m = cam.WorldToViewportPoint(muzzle.position), r = cam.WorldToViewportPoint(rear.position);
            L($"E nisanda namlu ekranda=({F(m.x, 3)}, {F(m.y, 3)}) arka=({F(r.x, 3)}, {F(r.y, 3)}) merkez 0.5,0.5 | namlu-kamera acisi={F(Vector3.Angle(muzzle.position - rear.position, cam.transform.forward))} derece");
        }
        var breathNow = fpc.GetComponent<PlayerBreath>();
        // Titreme: dinc ve yorgun
        for (int k = 0; k < 2; k++)
        {
            float min = 99f, max = -99f; int f0 = Time.frameCount; t0 = Time.time;
            while (Time.time - t0 < 4f) { if (k == 1) { staminaProp.SetValue(stamina, 0.5f); } yield return null; if (Time.time - t0 < 0.9f) continue; float y = Mathf.DeltaAngle(0f, cam.transform.eulerAngles.y); min = Mathf.Min(min, y); max = Mathf.Max(max, y); }
            L($"F nisan titremesi {(k == 0 ? "dinc" : "yorgun")}: {F(max - min)} derece aralik, yorgunluk={F(breathNow.Strain)} fps={F((Time.frameCount - f0) / 4f, 0)}");
        }
        staminaProp.SetValue(stamina, 100f);
        float y0 = cam.WorldToViewportPoint(muzzle.position).y, yMax = y0, kickMax = 0f; motion.OnFire(true); t0 = Time.time; bool shot = false;
        while (Time.time - t0 < 0.4f) { yield return frame; kickMax = Mathf.Max(kickMax, motion.Kick); yMax = Mathf.Max(yMax, cam.WorldToViewportPoint(muzzle.position).y); if (!shot && motion.Kick > 0.5f) { shot = true; Shot("5_nisan_ates"); } }
        L($"F2 nisanda geri tepme: en fazla={F(kickMax)} namlu ekranda {F((yMax - y0) * 1080f, 0)} piksel (1080p) kalkti, sonra={F(motion.Kick)}"); input.Aim = false; yield return new WaitForSeconds(0.5f);

        // Duvar
        var wall = Box(fpc.transform.position + new Vector3(0f, 1.5f, 0.65f), new Vector3(4f, 3f, 0.2f), Quaternion.identity); Physics.SyncTransforms();
        yield return new WaitForSeconds(0.5f); yield return frame; Shot("6_duvar"); L($"G duvara 0.55 m: el cekilmesi={F(motion.WallRetract)} (~0.9)");
        Object.Destroy(wall); yield return new WaitForSeconds(0.4f); L($"G duvar kalkinca={F(motion.WallRetract)} (0)");

        // Dusus
        foreach (float h in new[] { 2.5f, 5f, 8f })
        {
            Heal(100f); Place(Origin + new Vector3(0f, h + 0.08f, -60f)); yield return new WaitForSeconds(0.05f);
            t0 = Time.time; while (!cc.isGrounded && Time.time - t0 < 3f) yield return null;
            yield return null; float left = (float)hp.GetValue(health); input.Move = Vector2.up; yield return new WaitForSeconds(0.45f);
            L($"H {F(h, 1)} m dusus: hasar={F(100f - left, 0)} topalliyor={fpc.IsLimping} hiz={F(fpc.HorizontalSpeed)}"); input.Move = Vector2.zero;
        }
        yield return new WaitForSeconds(3.2f); L($"H sonra topalliyor={fpc.IsLimping} (False)");

        // Can azken
        Heal(8f); input.Move = Vector2.up; yield return new WaitForSeconds(0.7f); L($"I can 8/100: yuruyus={F(fpc.HorizontalSpeed)} (3.83)"); Heal(100f); input.Move = Vector2.zero;

        // Su
        bool found = false; float deepest = -99f; int waters = 0;
        foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (col.gameObject.layer != 7 || found) continue;
            waters++; var b = col.bounds; var ter = Terrain.activeTerrain;
            for (int i = 0; i < 900 && !found; i++)
            {
                Vector3 p = new Vector3(Mathf.Lerp(b.min.x, b.max.x, (i % 30 + 0.5f) / 30f), 0f, Mathf.Lerp(b.min.z, b.max.z, (i / 30 + 0.5f) / 30f));
                float g = ter.SampleHeight(p) + ter.transform.position.y; p.y = g + 0.1f;
                deepest = Mathf.Max(deepest, b.max.y - g);
                if (b.max.y - g < 0.35f || b.max.y - g > 1.6f) continue;
                Place(p); found = true;
            }
        }
        if (!found) L($"J su bulunamadi: su objesi={waters} en derin={F(deepest)} m");
        else
        {
            yield return new WaitForSeconds(0.4f); input.Move = Vector2.up; input.Sprint = true; yield return new WaitForSeconds(0.7f);
            L($"J suda derinlik={F(WaterAudioZone.WaterDepth)} m hiz={F(fpc.HorizontalSpeed)} (~2.25) kosuyor={fpc.IsSprinting} (False)");
        }
        input.Move = Vector2.zero; input.Sprint = false; Object.Destroy(floor); Place(startPos); fpc.transform.rotation = startRot;
        fpcInput.SetValue(fpc, realInput); gunInput.SetValue(weapon, realInput);
        L("bitti");
    }

    [MenuItem("Bozulma/Test/15 Hareket Testlerini Sirayla Calistir")]
    private static void RunAll()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[HepsiTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;
        var fpc = Object.FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) fpc.StartCoroutine(AllRoutine(fpc));
    }

    /// <summary>Testler ayni oyuncuyu kullandigi icin ust uste binmemeli.</summary>
    private static IEnumerator AllRoutine(FirstPersonController fpc)
    {
        Debug.Log("[HepsiTest] basladi " + System.DateTime.Now.ToString("HH:mm:ss"));
        yield return Routine(fpc); yield return AimFireRoutine(fpc); yield return CombatTestMenu.CrouchRoutine(fpc); yield return StealthRoutine(fpc);
        Debug.Log("[HepsiTest] bitti " + System.DateTime.Now.ToString("HH:mm:ss"));
    }

    [MenuItem("Bozulma/Test/19 Tabancayla Kosu Testi (otomatik)")]
    private static void RunPistolRun()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[KosuTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;
        var fpc = Object.FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) fpc.StartCoroutine(PistolRunRoutine(fpc));
    }

    private static IEnumerator PistolRunRoutine(FirstPersonController fpc)
    {
        const System.Reflection.BindingFlags Priv = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        void L(string s) => Debug.Log("[KosuTest] " + s);
        var weapon = Object.FindAnyObjectByType<Project.Gameplay.Weapons.WeaponController>(); var fpcInput = typeof(FirstPersonController).GetField("_input", Priv); var gunInput = weapon.GetType().GetField("_input", Priv); object real = fpcInput.GetValue(fpc);
        var input = new FakeInput(); fpcInput.SetValue(fpc, input); gunInput.SetValue(weapon, input);
        var cc = fpc.GetComponent<CharacterController>(); var frame = new WaitForEndOfFrame(); var held = HeldItemAnimator.Active; var arms = held.transform; Vector3 startPos = fpc.transform.position; Quaternion startRot = fpc.transform.rotation;
        var staminaProp = typeof(PlayerStamina).GetProperty("CurrentStamina"); var stamina = fpc.GetComponent<PlayerStamina>();
        var floor = Box(Origin + Vector3.down * 0.5f, new Vector3(300f, 1f, 300f), Quaternion.identity);
        cc.enabled = false; fpc.transform.SetPositionAndRotation(Origin + new Vector3(0f, 0.1f, -100f), Quaternion.identity); Physics.SyncTransforms(); cc.enabled = true;
        Transform rh = null, lh = null; foreach (var t in arms.GetComponentsInChildren<Transform>()) { if (t.name == "RightHand") rh = t; if (t.name == "LeftHand") lh = t; }
        var cam = Camera.main.transform; Vector3 At(Transform t) => cam.InverseTransformPoint(t.position) / arms.localScale.x;
        yield return new WaitForSeconds(1.2f); yield return frame; Shot("30_dur");
        input.Move = Vector2.up; yield return new WaitForSeconds(1f);
        float worst = 0f, t0 = Time.time; while (Time.time - t0 < 1f) { yield return frame; worst = Mathf.Max(worst, Mathf.Abs(Mathf.DeltaAngle(held.Cycle * 360f, fpc.StepPhase * 180f)) / 360f); }
        L($"yuruyus: adim-kol farki en fazla={F(worst, 3)} dongu (~0)");
        input.Sprint = true; yield return new WaitForSeconds(1.2f);
        float zr0 = 9f, zr1 = -9f, zl0 = 9f, zl1 = -9f, bestR = 0f, bestL = 0f; worst = 0f; t0 = Time.time; bool[] shot = new bool[4];
        while (Time.time - t0 < 2.5f)
        {
            staminaProp.SetValue(stamina, 100f); yield return frame; float c = held.Cycle; Vector3 r = At(rh), l = At(lh);
            worst = Mathf.Max(worst, Mathf.Abs(Mathf.DeltaAngle(c * 360f, fpc.StepPhase * 180f)) / 360f);
            if (r.z > zr1) { zr1 = r.z; bestR = c; } zr0 = Mathf.Min(zr0, r.z); if (l.z > zl1) { zl1 = l.z; bestL = c; } zl0 = Mathf.Min(zl0, l.z);
            for (int k = 0; k < 4; k++) if (!shot[k] && Time.time - t0 > 0.4f * k && Mathf.Abs(Mathf.DeltaAngle(c * 360f, k * 90f)) < 14f) { shot[k] = true; Shot("31_kos" + k); break; }
        }
        L($"kosu hiz={F(fpc.HorizontalSpeed)} adim-kol farki={F(worst, 3)} | sag el {F(zr0)}..{F(zr1)} m, en onde dongu={F(bestR)} (0) | sol el {F(zl0)}..{F(zl1)} m, en onde={F(bestL)} (0.5)");
        // Susuzluktan azar azar can kaybi "vurulma" sayilmamali: kosu yavaslamaz
        var needs = Object.FindAnyObjectByType<PlayerNeeds>(); var thirst = typeof(PlayerNeeds).GetProperty("Thirst"); object oldThirst = thirst.GetValue(needs); float slowest = 99f; t0 = Time.time;
        while (Time.time - t0 < 1f) { thirst.SetValue(needs, 0f); staminaProp.SetValue(stamina, 100f); yield return null; if (Time.time - t0 > 0.1f) slowest = Mathf.Min(slowest, fpc.HorizontalSpeed); }
        thirst.SetValue(needs, oldThirst); L($"susuzken kosu en yavas={F(slowest)} (6.80)");
        // Kosarken ates: silah hemen one gelmeli
        var mag = weapon.GetType().GetField("_currentMagazineAmmo", Priv); object old = mag.GetValue(weapon); mag.SetValue(weapon, 5); weapon.GetType().GetMethod("AttemptFire", Priv).Invoke(weapon, null);
        yield return new WaitForSeconds(0.08f); yield return frame; Shot("32_kosarken_ates"); mag.SetValue(weapon, old); yield return new WaitForSeconds(0.6f);
        input.Move = Vector2.zero; input.Sprint = false; var vm = held.GetComponent<ViewmodelMotion>(); float swing = 0f; t0 = Time.time; bool mid = false;
        while (Time.time - t0 < 0.8f) { yield return frame; swing = Mathf.Max(swing, vm.Lag.x); if (!mid && Time.time - t0 > 0.12f) { mid = true; Shot("33_durus"); } }
        L($"durus: one savrulma={F(swing, 1)} derece, sonunda={F(vm.Lag.x, 2)} (0) sol el tekrar silahta: iki el arasi={F(Vector3.Distance(At(rh), At(lh)))} m (~0.09)"); Shot("34_son");
        Object.Destroy(floor); cc.enabled = false; fpc.transform.SetPositionAndRotation(startPos, startRot); Physics.SyncTransforms(); cc.enabled = true; fpcInput.SetValue(fpc, real); gunInput.SetValue(weapon, real);
        L("bitti");
    }

    [MenuItem("Bozulma/Test/18 Duvar, Kan ve Esya Fizigi Testi (otomatik)")]
    private static void RunWorldTouch()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[TemasTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;
        var fpc = Object.FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) fpc.StartCoroutine(WorldTouchRoutine(fpc));
    }

    private static IEnumerator WorldTouchRoutine(FirstPersonController fpc)
    {
        const System.Reflection.BindingFlags Priv = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        void L(string s) => Debug.Log("[TemasTest] " + s);
        var weapon = Object.FindAnyObjectByType<Project.Gameplay.Weapons.WeaponController>();
        var fpcInput = typeof(FirstPersonController).GetField("_input", Priv); var gunInput = weapon.GetType().GetField("_input", Priv); object real = fpcInput.GetValue(fpc);
        var input = new FakeInput(); fpcInput.SetValue(fpc, input); gunInput.SetValue(weapon, input);
        var mag = weapon.GetType().GetField("_currentMagazineAmmo", Priv); var fire = weapon.GetType().GetMethod("AttemptFire", Priv); object oldMag = mag.GetValue(weapon);
        var cc = fpc.GetComponent<CharacterController>(); var cam = Camera.main; var frame = new WaitForEndOfFrame(); var ter = Terrain.activeTerrain;
        Vector3 startPos = fpc.transform.position; Quaternion startRot = fpc.transform.rotation;
        void Place(Vector3 p) { cc.enabled = false; fpc.transform.position = p; Physics.SyncTransforms(); cc.enabled = true; }
        float GroundY(Vector3 p) => ter.SampleHeight(p) + ter.transform.position.y;

        // C0 haritadaki esyalar oyun basinda yerinde mi
        int rest = 0, loose = 0, bad = 0; string badNames = "";
        foreach (var p in Object.FindObjectsByType<Project.Gameplay.Items.WorldPickup>(FindObjectsSortMode.None))
        {
            if (!p.TryGetComponent<Project.Gameplay.Items.PickupPhysics>(out var ph)) { bad++; badNames += " fiziksiz:" + p.name; continue; }
            if (ph.AtRest) rest++; else loose++;
            float moved = Vector3.Distance(Vector3.ProjectOnPlane(p.transform.position, Vector3.up), Vector3.ProjectOnPlane(ph.PlacedAt, Vector3.up)); if (moved > 0.6f) badNames += $" kaydi:{p.name} {F(moved, 1)} m";
            if (p.transform.position.y < GroundY(p.transform.position) - 0.3f) { bad++; badNames += $" gomulu:{p.name}@{p.transform.position:F1}"; }
        }
        L($"C0 haritadaki esyalar: yerinde duran={rest} dusup oturan={loose} sorunlu={bad} (0){badNames}");

        // A el ve silah kameradan ne kadar uzanir
        var arms = Object.FindAnyObjectByType<FPArmsRig>(); var scaleField = typeof(FPArmsRig).GetField("nearScale", Priv); float keep = (float)scaleField.GetValue(arms);
        (float min, float max) Reach()
        {
            float lo = 99f, hi = 0f; var tmp = new Mesh();
            foreach (var r in arms.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue; Matrix4x4 m = r.transform.localToWorldMatrix; Mesh mesh;
                if (r is SkinnedMeshRenderer smr) { smr.BakeMesh(tmp, true); mesh = tmp; } else { var mf = r.GetComponent<MeshFilter>(); if (mf == null || !mf.sharedMesh.isReadable) continue; mesh = mf.sharedMesh; }
                foreach (var v in mesh.vertices) { Vector3 p = cam.transform.InverseTransformPoint(m.MultiplyPoint3x4(v)); if (p.z < 0f) continue; lo = Mathf.Min(lo, p.z); hi = Mathf.Max(hi, p.magnitude); }
            }
            Object.Destroy(tmp); return (lo, hi);
        }
        var floor = Box(Origin + Vector3.down * 0.5f, new Vector3(60f, 1f, 60f), Quaternion.identity);
        Place(Origin + Vector3.up * 0.1f); fpc.transform.rotation = Quaternion.identity; yield return new WaitForSeconds(0.6f);
        scaleField.SetValue(arms, 1f); yield return null; yield return frame; var big = Reach(); Shot("20_eski");
        scaleField.SetValue(arms, keep); yield return null; yield return frame; var small = Reach(); Shot("21_yeni");
        var wall = Box(Origin + new Vector3(0.6f, 1.5f, 0.62f), new Vector3(3f, 3f, 0.2f), Quaternion.Euler(0f, 35f, 0f)); Physics.SyncTransforms(); yield return new WaitForSeconds(0.4f);
        scaleField.SetValue(arms, 1f); yield return null; yield return frame; Shot("22_duvar_eski");
        scaleField.SetValue(arms, keep); yield return null; yield return frame; Shot("23_duvar_yeni"); Object.Destroy(wall);
        L($"A uzanma: eski={F(big.max)} m yeni={F(small.max)} m (<0.40 govde yaricapi), en yakin={F(small.min, 3)} m (>0.010)");

        // B kan: engebeli arazide, ustunde bir ceset varken
        Vector3 slope = Vector3.zero; float best = 0f; var rng = new System.Random(3);
        for (int i = 0; i < 4000; i++)
        {
            Vector3 p = ter.transform.position + new Vector3((float)rng.NextDouble() * ter.terrainData.size.x, 0f, (float)rng.NextDouble() * ter.terrainData.size.z); p.y = GroundY(p);
            float bump = 0f; for (int k = 0; k < 4; k++) { Vector3 d = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 0.6f; bump = Mathf.Max(bump, Mathf.Abs(GroundY(p + d) + GroundY(p - d) - 2f * p.y)); }
            if (bump > best && bump < 0.5f && Physics.OverlapSphere(p + Vector3.up * 2.6f, 2.5f).Length == 0) { best = bump; slope = p; }
        }
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); body.transform.SetPositionAndRotation(slope + Vector3.up * 0.35f, Quaternion.Euler(90f, 0f, 0f)); body.transform.localScale = Vector3.one * 0.5f; body.AddComponent<Rigidbody>().isKinematic = true; Physics.SyncTransforms();
        Project.Gameplay.BloodDecals.SpawnPool(slope + Vector3.up * 0.4f, 1f); yield return new WaitForSeconds(1.4f);
        GameObject decal = null; float dist = 99f; foreach (var m in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)) if (m.name == "BloodDecal" && Vector3.Distance(m.transform.position, slope) < dist) { dist = Vector3.Distance(m.transform.position, slope); decal = m.gameObject; }
        Object.Destroy(body); float gap = 0f, under = 0f; int hidden = 0; var dm = decal.GetComponent<MeshFilter>().sharedMesh; var dv = dm.vertices; var dc = dm.colors;
        for (int i = 0; i < dv.Length; i++) { if (dc[i].a < 0.5f) { hidden++; continue; } Vector3 p = decal.transform.position + dv[i]; float h = p.y - GroundY(p); gap = Mathf.Max(gap, h); under = Mathf.Min(under, h); }
        L($"B kan: arazi kivrimi={F(best)} m, lekenin yerden en buyuk ayrilmasi={F(gap, 3)} m, en gomulu={F(under, 3)} m, gizli kose={hidden}/{dv.Length}");
        Place(slope + new Vector3(0f, 0.2f, -2.2f)); fpc.transform.rotation = Quaternion.identity; var pitch = typeof(FirstPersonController).GetField("_pitch", Priv); if (pitch != null) pitch.SetValue(fpc, 35f);
        yield return new WaitForSeconds(0.5f); yield return frame; Shot("24_kan"); if (pitch != null) pitch.SetValue(fpc, 0f);

        // C esyalar: dur, tekmele, vur
        foreach (var n in new[] { "Pickup_Food_01", "Pickup_Water_01", "Pickup_Battery_03", "Pickup_Ammo_01", "Pickup_Wood", "CigEt" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Environment/" + n + ".prefab"); if (prefab == null) { L(n + " yok"); continue; }
            Vector3 at = Origin + new Vector3(0f, 0f, 2f); Place(Origin + new Vector3(0f, 0.1f, -0.5f)); fpc.transform.rotation = Quaternion.identity;
            var go = Object.Instantiate(prefab, at + Vector3.up * 0.4f, prefab.transform.rotation); var ph = go.GetComponent<Project.Gameplay.Items.PickupPhysics>(); var rb = go.GetComponent<Rigidbody>();
            yield return new WaitForSeconds(1.1f); Vector3 p0 = go.transform.position; float lowest = 99f; foreach (var c in go.GetComponentsInChildren<Collider>()) if (!c.isTrigger) lowest = c.bounds.min.y - Origin.y; Quaternion r0 = go.transform.rotation;
            input.Move = Vector2.up; float t0 = Time.time, minSpeed = 99f; while (Time.time - t0 < 0.9f) { yield return null; if (Time.time - t0 > 0.3f) minSpeed = Mathf.Min(minSpeed, fpc.HorizontalSpeed); }
            input.Move = Vector2.zero; yield return new WaitForSeconds(1.4f); float kicked = Vector3.Distance(go.transform.position, p0), turned = Quaternion.Angle(go.transform.rotation, r0);
            // Kursun: esya 3 m onde, kamera ona bakar
            Place(new Vector3(go.transform.position.x, Origin.y + 0.1f, go.transform.position.z - 3f)); yield return new WaitForSeconds(0.2f);
            Vector3 p1 = go.transform.position; Bounds b = default; foreach (var c in go.GetComponentsInChildren<Collider>()) if (!c.isTrigger) b = c.bounds;
            Quaternion old = cam.transform.rotation; cam.transform.rotation = Quaternion.LookRotation(b.center + Vector3.up * b.extents.y * 0.3f - cam.transform.position); mag.SetValue(weapon, 5); fire.Invoke(weapon, null); cam.transform.rotation = old;
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); float speed = rb.linearVelocity.magnitude; yield return new WaitForSeconds(1.8f);
            L($"C {n}: zeminden={F(lowest)} m | tekme: {F(kicked)} m gitti, {F(turned, 0)} derece dondu, oyuncu hizi en az={F(minSpeed)} (4.50) | kursun: {F(speed, 1)} m/sn, {F(Vector3.Distance(go.transform.position, p1))} m gitti, durdu={rb.linearVelocity.magnitude < 0.1f}");
            Object.Destroy(go); yield return null;
        }
        Object.Destroy(floor); mag.SetValue(weapon, oldMag); Place(startPos); fpc.transform.rotation = startRot; fpcInput.SetValue(fpc, real); gunInput.SetValue(weapon, real);
        L("bitti");
    }

    [MenuItem("Bozulma/Test/17 E Egilme ve F Toplama Testi (otomatik)")]
    private static void RunPickupKeys()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[TusTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;
        var fpc = Object.FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) fpc.StartCoroutine(PickupKeysRoutine(fpc));
    }

    private static IEnumerator PickupKeysRoutine(FirstPersonController fpc)
    {
        const System.Reflection.BindingFlags Priv = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        void L(string s) => Debug.Log("[TusTest] " + s);
        var fpcInput = typeof(FirstPersonController).GetField("_input", Priv); object real = fpcInput.GetValue(fpc); var input = new FakeInput(); fpcInput.SetValue(fpc, input);
        var bag = Project.Core.ServiceLocator.Instance.Get<Project.Systems.IItemInventoryService>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Environment/Pickup_Ammo_01.prefab");
        var type = typeof(Project.Gameplay.Items.WorldPickup);
        var go = Object.Instantiate(prefab, fpc.transform.position + fpc.transform.forward * 0.4f + Vector3.up * 0.4f, Quaternion.identity);
        var pickup = go.GetComponent<Project.Gameplay.Items.WorldPickup>();
        var item = (Project.Data.ItemData)type.GetField("item", Priv).GetValue(pickup); int before = bag.GetItemCount(item);
        yield return null; yield return null; type.GetField("_input", Priv).SetValue(pickup, input);
        yield return new WaitForSeconds(0.3f);
        bool near = Project.Gameplay.Interaction.PickupFocus.Any;
        var other = new GameObject("TestAtes"); var ui = Project.UI.InteractionPromptUI.Instance; ui.Show(other, "Atesi kullan (F)");
        string text = ((UnityEngine.UI.Text)ui.GetType().GetField("promptText", Priv).GetValue(ui)).text;
        input.LeanRight = true; yield return new WaitForSeconds(0.4f);
        L($"esya menzilde={near} (True) yazi='{text}' | E basili: egilme={F(fpc.Lean)} (1.00) alinan={bag.GetItemCount(item) - before} (0)");
        input.LeanRight = false; input.PickupFrame = Time.frameCount + 1; yield return new WaitForSeconds(0.4f);
        int got = bag.GetItemCount(item) - before;
        L($"F: alinan={got} (>0) yerde kaldi={go != null} (False) egilme={F(fpc.Lean)} (0.00) menzilde esya={Project.Gameplay.Interaction.PickupFocus.Any} (False)");
        if (got > 0) bag.RemoveItem(item, got);
        if (go != null) Object.Destroy(go); Object.Destroy(other); fpcInput.SetValue(fpc, real);
        L("bitti");
    }

    [MenuItem("Bozulma/Test/16 Haritadaki Citlerden Atlama Testi (otomatik)")]
    private static void RunRealFences()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[CitTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;
        var fpc = Object.FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) fpc.StartCoroutine(RealFenceRoutine(fpc));
    }

    /// <summary>Haritadaki her cit/kasa/barikata gercekten yaklasip olcer, her turden birinde de atlar.</summary>
    private static IEnumerator RealFenceRoutine(FirstPersonController fpc)
    {
        void L(string s) => Debug.Log("[CitTest] " + s);
        var fpcInput = typeof(FirstPersonController).GetField("_input", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        object real = fpcInput.GetValue(fpc); var input = new FakeInput(); fpcInput.SetValue(fpc, input);
        var cc = fpc.GetComponent<CharacterController>(); Vector3 startPos = fpc.transform.position; Quaternion startRot = fpc.transform.rotation;
        var staminaProp = typeof(PlayerStamina).GetProperty("CurrentStamina"); var stamina = fpc.GetComponent<PlayerStamina>();
        void Place(Vector3 p) { cc.enabled = false; fpc.transform.position = p; Physics.SyncTransforms(); cc.enabled = true; }

        var count = new System.Collections.Generic.SortedDictionary<string, int[]>();
        var sample = new System.Collections.Generic.Dictionary<string, (Vector3 feet, Vector3 dir, ObstacleProbe.Result r)>();
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            string raw = c.name + "/" + (c.transform.parent != null ? c.transform.parent.name : "");
            if (c.isTrigger || c is TerrainCollider || !System.Text.RegularExpressions.Regex.IsMatch(raw, "fence|cit|barr|sandbag|crate|barik|rock_wall|kasa|kutuk|log", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) continue;
            string n = System.Text.RegularExpressions.Regex.Replace(raw, @"[ _]*\(\d+\)", "");
            if (!count.TryGetValue(n, out var k)) count[n] = k = new int[4];   // toplam, gecilen, cikilan, asilamayan
            k[0]++; bool any = false;
            for (int i = 0; i < 4 && !any; i++)
            {
                Vector3 dir = (i < 2 ? c.transform.forward : c.transform.right) * (i % 2 == 0 ? 1f : -1f); dir.y = 0f;
                if (dir.sqrMagnitude < 0.2f) dir = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward;
                dir.Normalize(); var b = c.bounds;
                for (int m = 0; m < 3 && !any; m++)
                {
                    Vector3 from = new Vector3(b.center.x, b.min.y + b.size.y * (0.3f + 0.25f * m), b.center.z) - dir * 8f;
                    if (!c.Raycast(new Ray(from, dir), out var hit, 16f)) continue;
                    Vector3 f = hit.point - dir * 0.7f;
                    if (!Physics.Raycast(f + Vector3.up * 0.3f, Vector3.down, out var g, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!ObstacleProbe.TryFind(g.point, dir, 0.95f, 0.55f, 1.6f, cc.radius, 1.8f, fpc.transform, out var r)) continue;
                    any = true; k[r.over ? 1 : 2]++;
                    if (!sample.ContainsKey(n)) sample[n] = (g.point, dir, r);
                }
            }
            if (!any) k[3]++;
        }
        L("olcum (toplam: gecilen/ustune cikilan/asilamayan): " + string.Join(", ", System.Linq.Enumerable.Select(count, kv => $"{kv.Key} {kv.Value[0]}: {kv.Value[1]}/{kv.Value[2]}/{kv.Value[3]}")));

        int done = 0;
        foreach (var kv in sample)
        {
            if (done++ >= 12) break;
            var (feet, dir, r) = kv.Value;
            Place(feet + Vector3.up * 0.1f); fpc.transform.rotation = Quaternion.LookRotation(dir); staminaProp.SetValue(stamina, 100f);
            yield return new WaitForSeconds(0.25f);
            input.Move = Vector2.up; input.JumpFrame = Time.frameCount + 1; bool v = false; float t0 = Time.time;
            while (Time.time - t0 < 1.3f) { yield return null; if (fpc.IsVaulting) { v = true; input.Move = Vector2.zero; } else if (v) break; }
            input.Move = Vector2.zero; input.JumpFrame = -1; yield return new WaitForSeconds(0.25f);
            float off = Vector3.Distance(fpc.transform.position, r.landing);
            L($"{kv.Key}: yukseklik={F(r.height)} {(r.over ? "gecer" : "cikar")} atladi={v} inis noktasina uzaklik={F(off)} yerde={cc.isGrounded}");
        }
        Place(startPos); fpc.transform.rotation = startRot; fpcInput.SetValue(fpc, real);
        L("bitti");
    }

    [MenuItem("Bozulma/Test/14 Koseden Bakma ve Atlama Testi (otomatik)")]
    private static void RunVault()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[AtlamaTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;
        var fpc = Object.FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) fpc.StartCoroutine(VaultRoutine(fpc));
    }

    private static IEnumerator VaultRoutine(FirstPersonController fpc)
    {
        const System.Reflection.BindingFlags Priv = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        void L(string s) => Debug.Log("[AtlamaTest] " + s);
        var weapon = Object.FindAnyObjectByType<Project.Gameplay.Weapons.WeaponController>();
        var fpcInput = typeof(FirstPersonController).GetField("_input", Priv); var gunInput = weapon.GetType().GetField("_input", Priv); object real = fpcInput.GetValue(fpc);
        var cc = fpc.GetComponent<CharacterController>(); var cam = Camera.main; var frame = new WaitForEndOfFrame();
        var staminaProp = typeof(PlayerStamina).GetProperty("CurrentStamina"); var stamina = fpc.GetComponent<PlayerStamina>();
        Vector3 startPos = fpc.transform.position; Quaternion startRot = fpc.transform.rotation;
        var input = new FakeInput(); fpcInput.SetValue(fpc, input); gunInput.SetValue(weapon, input);
        void Place(Vector3 p) { cc.enabled = false; fpc.transform.position = p; Physics.SyncTransforms(); cc.enabled = true; }

        // A haritadaki engellerin yuksekligi
        var sizes = new System.Collections.Generic.SortedDictionary<string, System.Collections.Generic.List<float>>();
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            string n = System.Text.RegularExpressions.Regex.Replace(c.name, @"[ _]*\(?\d+\)?$", "");
            if (c.isTrigger || !System.Text.RegularExpressions.Regex.IsMatch(n, "fence|cit|barr|sandbag|crate|wall|barik", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) continue;
            if (!sizes.TryGetValue(n, out var list)) sizes[n] = list = new System.Collections.Generic.List<float>();
            list.Add(c.bounds.size.y);
        }
        L("A engel yukseklikleri: " + string.Join(", ", System.Linq.Enumerable.Select(sizes, kv => { kv.Value.Sort(); return $"{kv.Key} x{kv.Value.Count} {F(kv.Value[0], 1)}-{F(kv.Value[kv.Value.Count - 1], 1)}"; })));

        // B koseden bakma
        var floor = Box(Origin + Vector3.down * 0.5f, new Vector3(200f, 1f, 200f), Quaternion.identity);
        Place(Origin + new Vector3(0f, 0.1f, -80f)); fpc.transform.rotation = Quaternion.identity; yield return new WaitForSeconds(0.4f);
        float Side() => fpc.transform.InverseTransformPoint(cam.transform.position).x;
        float baseSide = Side(); input.LeanLeft = true; yield return new WaitForSeconds(0.4f); float left = Side() - baseSide; yield return frame; Shot("7_sol");
        input.LeanLeft = false; yield return new WaitForSeconds(0.4f); input.LeanRight = true; yield return new WaitForSeconds(0.4f); float right = Side() - baseSide;
        input.LeanRight = false; yield return new WaitForSeconds(0.4f);
        var side = Box(fpc.transform.position + new Vector3(-0.65f, 1.5f, 0f), new Vector3(0.2f, 3f, 3f), Quaternion.identity); Physics.SyncTransforms(); input.LeanLeft = true; yield return new WaitForSeconds(0.4f);
        L($"B sol={F(left)} sag={F(right)} (-/+0.42) | solda duvar varken={F(Side() - baseSide)}");
        input.LeanLeft = false; Object.Destroy(side); yield return new WaitForSeconds(0.3f);

        // C atlama
        IEnumerator Try(string name, System.Func<Vector3, GameObject[]> build, bool sprint, string shot)
        {
            Vector3 at = Origin + new Vector3(0f, 0f, -40f); Place(at + new Vector3(0f, 0.1f, sprint ? -5f : -2.2f)); fpc.transform.rotation = Quaternion.identity;
            var objs = build(at); Physics.SyncTransforms(); staminaProp.SetValue(stamina, 100f);
            input.Move = Vector2.up; input.Sprint = sprint; float t0 = Time.time; bool vaulted = false; float maxY = 0f, began = 0f, dur = 0f, minHead = 99f; bool taken = false;
            float jumpAt = sprint ? -1.25f : -0.95f;
            while (Time.time - t0 < 2.4f)
            {
                if (fpc.transform.position.z - at.z > jumpAt && input.JumpFrame < 0) input.JumpFrame = Time.frameCount + 1;
                yield return null;
                if (fpc.IsVaulting && !vaulted) { vaulted = true; began = Time.time; }
                if (vaulted && !fpc.IsVaulting && dur == 0f) { dur = Time.time - began; input.Move = Vector2.zero; }
                if (fpc.IsVaulting && Mathf.Abs(fpc.transform.position.z - at.z) < 0.15f) minHead = Mathf.Min(minHead, cam.transform.position.y - Origin.y);
                maxY = Mathf.Max(maxY, fpc.transform.position.y - Origin.y);
                if (shot != null && !taken && fpc.VaultBlend > 0.93f) { taken = true; yield return frame; Shot(shot); }
            }
            input.JumpFrame = -1; input.Move = Vector2.zero; input.Sprint = false;
            Vector3 end = fpc.transform.position - at;
            L($"C {name}: atladi={vaulted} sure={F(dur)} sn, bitis z={F(end.z, 1)} yukseklik={F(end.y)} en yuksek={F(maxY)}{(minHead < 90f ? $" kafa engel ustunde={F(minHead)}" : "")} yerde={cc.isGrounded}");
            foreach (var o in objs) Object.Destroy(o); yield return new WaitForSeconds(0.2f);
        }
        GameObject Wall(Vector3 at, float h, float depth = 0.15f, float bottom = 0f) => Box(at + new Vector3(0f, bottom + h * 0.5f, depth * 0.5f), new Vector3(8f, h, depth), Quaternion.identity);
        yield return Try("cit 1.0 m", a => new[] { Wall(a, 1f) }, false, "8_atlama");
        yield return Try("cit 1.0 m kosarak", a => new[] { Wall(a, 1f) }, true, null);
        yield return Try("duvar 1.5 m", a => new[] { Wall(a, 1.5f, 0.3f) }, false, null);
        yield return Try("duvar 2.0 m (asilamaz)", a => new[] { Wall(a, 2f) }, false, null);
        yield return Try("alcak 0.4 m (normal ziplama)", a => new[] { Wall(a, 0.4f) }, false, null);
        yield return Try("kasa 1.2 m genis (ustune cikar)", a => new[] { Wall(a, 1.2f, 3f) }, false, "9_tirmanma");
        yield return Try("pencere 0.9-2.0 m", a => new[] { Wall(a, 0.9f, 0.25f), Wall(a, 1f, 0.25f, 2f) }, false, "10_pencere");
        yield return Try("arkasi kapali cit", a => new[] { Wall(a, 1f), Wall(a + Vector3.forward * 0.5f, 3f) }, false, null);
        Object.Destroy(floor);

        // D dusman: carve edilmis cit halkasi icinde oyuncu
        Project.Gameplay.Enemies.EnemyController enemy = null;
        foreach (var e in Object.FindObjectsByType<Project.Gameplay.Enemies.EnemyController>(FindObjectsSortMode.None))
            if (e.isActiveAndEnabled && !e.IsDead && e.name.Contains("Oncu")) { enemy = e; break; }
        var ter = Terrain.activeTerrain; Vector3 spot = Vector3.zero; bool ok = false; var rng = new System.Random(5);
        for (int i = 0; i < 6000 && !ok; i++)
        {
            Vector3 p = ter.transform.position + new Vector3((float)rng.NextDouble() * ter.terrainData.size.x, 0f, (float)rng.NextDouble() * ter.terrainData.size.z);
            p.y = ter.SampleHeight(p) + ter.transform.position.y; ok = true;
            for (int k = 0; k < 8 && ok; k++) { Vector3 q = p + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 9f; ok = Mathf.Abs(ter.SampleHeight(q) + ter.transform.position.y - p.y) < 0.5f && UnityEngine.AI.NavMesh.SamplePosition(q, out _, 0.6f, -1); }
            if (ok) ok = Physics.OverlapSphere(p + Vector3.up * 7.5f, 7f).Length == 0 && Physics.OverlapCapsule(p + Vector3.up * 1.6f + Vector3.left * 8f, p + Vector3.up * 1.6f + Vector3.right * 8f, 0.9f).Length == 0; spot = p;
        }
        if (enemy == null || !ok) L($"D denenemedi: oncu={enemy != null} duz alan={ok}");
        else
        {
            var ring = new System.Collections.Generic.List<GameObject>();
            for (int k = 0; k < 4; k++)
            {
                var b = Box(spot + Quaternion.Euler(0f, k * 90f, 0f) * new Vector3(0f, 0.4f, 4f), new Vector3(8.2f, 1.6f, 0.2f), Quaternion.Euler(0f, k * 90f, 0f));
                var o = b.AddComponent<UnityEngine.AI.NavMeshObstacle>(); o.shape = UnityEngine.AI.NavMeshObstacleShape.Box; o.size = Vector3.one; o.carving = true; o.carveOnlyStationary = false; ring.Add(b);
            }
            Place(spot + Vector3.up * 0.15f + Vector3.back * 2f); fpc.transform.rotation = Quaternion.identity;
            var hp = typeof(PlayerHealth).GetField("_currentHealth", Priv); var health = fpc.GetComponent<PlayerHealth>();
            enemy.Agent.Warp(spot + Vector3.forward * 9f); enemy.transform.rotation = Quaternion.LookRotation(Vector3.back); yield return new WaitForSeconds(0.5f);
            enemy.ChangeState(new Project.Gameplay.Enemies.EnemyChaseState(enemy));
            float t0 = Time.time, vaultAt = -1f, top = 0f; bool shotDone = false;
            while (Time.time - t0 < 7f)
            {
                hp.SetValue(health, 100f); yield return null;
                if (enemy.IsVaulting) { if (vaultAt < 0f) vaultAt = Time.time - t0; top = Mathf.Max(top, enemy.Feet.y - spot.y); if (!shotDone && enemy.Feet.y - spot.y > 0.9f) { shotDone = true; yield return frame; Shot("11_dusman"); } }
                else if (vaultAt >= 0f) break;
            }
            Vector3 d = enemy.Feet - spot;
            L($"D oncu 1.2 m citi: atladi={vaultAt >= 0f} ({F(vaultAt, 1)}. sn) tepe={F(top)} m, sonunda merkeze {F(new Vector2(d.x, d.z).magnitude, 1)} m (<4 iceride) navmesh={enemy.Agent.isOnNavMesh}");
            foreach (var o in ring) Object.Destroy(o);

            // E koseden bakani gorme: govde duvar arkasinda, kafa sola uzanmis
            string Sees(float dist)
            {
                enemy.ChangeState(new Project.Gameplay.Enemies.EnemyPatrolState(enemy)); enemy.Agent.Warp(spot + Vector3.forward * (dist - 2f)); Physics.SyncTransforms();
                return $"{F(dist, 0)} m={enemy.HasLineOfSight()}";
            }
            var cover = Box(spot + new Vector3(1.88f, 1.5f, -1f), new Vector3(4f, 4f, 0.2f), Quaternion.identity); Physics.SyncTransforms();
            string hidden = Sees(5f); input.LeanLeft = true; yield return new WaitForSeconds(0.4f); string near = Sees(5f), far = Sees(9f);
            L($"E kose: dururken {hidden} (False) | uzaninca {near} (True) {far} (False)");
            input.LeanLeft = false; Object.Destroy(cover); enemy.Despawn();
        }
        Place(startPos); fpc.transform.rotation = startRot; fpcInput.SetValue(fpc, real); gunInput.SetValue(weapon, real);
        L("bitti");
    }

    [MenuItem("Bozulma/Test/13 Nisanda Ates ve Sarjor Testi (otomatik)")]
    private static void RunAimFire()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[NisanTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;
        var fpc = Object.FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) fpc.StartCoroutine(AimFireRoutine(fpc));
    }

    private static IEnumerator AimFireRoutine(FirstPersonController fpc)
    {
        const System.Reflection.BindingFlags Priv = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        void L(string s) => Debug.Log("[NisanTest] " + s);
        var weapon = Object.FindAnyObjectByType<Project.Gameplay.Weapons.WeaponController>(); var type = weapon.GetType();
        var fpcInput = typeof(FirstPersonController).GetField("_input", Priv); var gunInput = type.GetField("_input", Priv); object real = fpcInput.GetValue(fpc);
        var input = new FakeInput(); fpcInput.SetValue(fpc, input); gunInput.SetValue(weapon, input);
        var mag = type.GetField("_currentMagazineAmmo", Priv); object oldMag = mag.GetValue(weapon); mag.SetValue(weapon, 3);
        var anim = HeldItemAnimator.Active.Animator;
        string State() { foreach (var n in new[] { "Pistol", "Pistol_Aim", "Pistol_Fire", "Pistol_Reload" }) if (anim.GetCurrentAnimatorStateInfo(0).IsName(n)) return n; return "?"; }
        var cross = GameObject.Find("Crosshair").GetComponent<CanvasGroup>();
        for (int k = 1; k <= 3; k++)
        {
            input.Aim = true; float at = Time.time, slowest = 0f; while (State() != "Pistol_Aim" && Time.time - at < 2f) { yield return null; slowest = Mathf.Max(slowest, Time.deltaTime); }
            L($"{k}. nisana gecis {F(Time.time - at)} sn (~0.17), en yavas kare {F(slowest)} sn"); input.Aim = false; yield return new WaitForSeconds(0.7f);
        }
        float c0 = cross.alpha; input.Aim = true; yield return new WaitForSeconds(0.6f);
        string aimed = State(); float c1 = cross.alpha;
        type.GetMethod("AttemptFire", Priv).Invoke(weapon, null); yield return new WaitForSeconds(0.25f); string fired = State();
        input.Aim = false; string after = ""; float t0 = Time.time;
        while (Time.time - t0 < 0.7f) { yield return null; if (!after.EndsWith(State())) after += " " + State(); }
        L($"nisan={aimed} (Pistol_Aim) ates sonrasi={fired} (Pistol_Aim) birakinca:{after} (Pistol_Fire olmamali) mermi={mag.GetValue(weapon)} (2) nisangah {F(c0, 1)}>{F(c1, 1)}>{F(cross.alpha, 1)} (1>0>1)");
        // Sarjor: nisan basili kalsa da poz birakilir, bitince geri doner
        input.Aim = true; yield return new WaitForSeconds(0.5f);
        type.GetField("_reloadBusy", Priv).SetValue(weapon, 1.8f); type.GetMethod("UpdateAim", Priv).Invoke(weapon, null); HeldItemAnimator.Active.Reload();
        after = ""; t0 = Time.time; while (Time.time - t0 < 3f) { yield return null; if (!after.EndsWith(State())) after += " " + State(); }
        L($"nisan basiliyken sarjor:{after} (… Pistol_Reload … Pistol_Aim)");
        mag.SetValue(weapon, oldMag); fpcInput.SetValue(fpc, real); gunInput.SetValue(weapon, real); L("bitti");
    }

    [MenuItem("Bozulma/Test/11 Nefes Testi (otomatik)")]
    private static void RunBreath()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[NefesTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;
        var fpc = Object.FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) fpc.StartCoroutine(BreathRoutine(fpc));
    }

    /// <summary>Kosmadan yalnizca harcayarak yorar, calinan nefesleri zamaniyla yazar, sonra dinlenmeyi izler.</summary>
    private static IEnumerator BreathRoutine(FirstPersonController fpc)
    {
        var stamina = fpc.GetComponent<PlayerStamina>(); var breath = fpc.GetComponent<PlayerBreath>();
        var log = new System.Text.StringBuilder(); string last = ""; float t0 = Time.time, lastAt = 0f;
        while (Time.time - t0 < 30f)
        {
            if (Time.time - t0 < 6f) stamina.TryDrainForSprint(Time.deltaTime * 1.2f);
            string now = breath.LastClipName;
            if (now != last) { last = now; lastAt = Time.time - t0; log.Append($"{F(lastAt, 1)}s {now} ({F(breath.Strain)}) | "); }
            if (Time.time - t0 > 8f && breath.Strain <= 0f && Time.time - t0 - lastAt > 3f) break;
            yield return null;
        }
        Debug.Log("[NefesTest] " + log);
        Debug.Log($"[NefesTest] bitti: son nefes {F(lastAt, 1)} sn, yorgunluk={F(breath.Strain)}, sessiz gecen={F(Time.time - t0 - lastAt, 1)} sn");
    }

    [MenuItem("Bozulma/Test/10 Dayaniklilik ve Gizlilik Testi (otomatik)")]
    private static void RunStealth()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[GizlilikTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;
        var fpc = Object.FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) fpc.StartCoroutine(StealthRoutine(fpc));
    }

    private static IEnumerator StealthRoutine(FirstPersonController fpc)
    {
        const System.Reflection.BindingFlags Priv = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        void L(string s) => Debug.Log("[GizlilikTest] " + s);
        var field = typeof(FirstPersonController).GetField("_input", Priv);
        object realInput = field.GetValue(fpc);
        var cc = fpc.GetComponent<CharacterController>();
        var steps = fpc.GetComponent<PlayerFootsteps>();
        var stamina = fpc.GetComponent<PlayerStamina>();
        var breath = fpc.GetComponent<PlayerBreath>();
        Vector3 startPos = fpc.transform.position; Quaternion startRot = fpc.transform.rotation;
        var input = new FakeInput(); field.SetValue(fpc, input);
        void Place(Vector3 p) { cc.enabled = false; fpc.transform.position = p; Physics.SyncTransforms(); cc.enabled = true; }

        // A zemin dagilimi: arazide 400 nokta
        var counts = new System.Collections.Generic.SortedDictionary<string, int>();
        var terrain = Terrain.activeTerrain; var rng = new System.Random(7);
        cc.enabled = false;
        for (int i = 0; i < 400; i++)
        {
            float x = (float)rng.NextDouble() * terrain.terrainData.size.x, z = (float)rng.NextDouble() * terrain.terrainData.size.z;
            Vector3 w = terrain.transform.position + new Vector3(x, 0f, z); w.y = terrain.SampleHeight(w) + terrain.transform.position.y + 0.08f;
            fpc.transform.position = w;
            string k = steps.Detect().ToString(); counts.TryGetValue(k, out int c); counts[k] = c + 1;
        }
        var slab = GameObject.Find("IcZemin"); string wood = "zemin bulunamadi";
        if (slab != null) { var b = slab.GetComponentInChildren<Renderer>().bounds; fpc.transform.position = new Vector3(b.center.x, b.max.y + 0.08f, b.center.z); wood = steps.Detect().ToString(); }
        Place(startPos);
        L("A zeminler: " + string.Join(", ", System.Linq.Enumerable.Select(counts, kv => $"{kv.Key} {kv.Value}")) + $" | bina ici={wood} (Wood) | baslangic={steps.Detect()}");

        // B duyma: arkasi donuk oncu
        Project.Gameplay.Enemies.EnemyController enemy = null;
        foreach (var e in Object.FindObjectsByType<Project.Gameplay.Enemies.EnemyController>(FindObjectsSortMode.None))
            if (e.isActiveAndEnabled && !e.IsDead && e.name.Contains("Oncu")) { enemy = e; break; }
        if (enemy == null) L("B oncu yok, duyma denenmedi");
        else
        {
            var hear = enemy.GetType().GetField("_nextFootstepHear", Priv);
            var smField = enemy.GetType().GetField("_stateMachine", Priv);
            string State() { var sm = smField.GetValue(enemy); return sm.GetType().GetProperty("CurrentState").GetValue(sm)?.GetType().Name; }
            string Try(float distance, StepKind kind)
            {
                Vector3 p = startPos + Vector3.forward * distance;
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out var h, 2f, UnityEngine.AI.NavMesh.AllAreas)) p = h.position;
                enemy.Agent.Warp(p); enemy.transform.rotation = Quaternion.identity; Physics.SyncTransforms();
                enemy.ChangeState(new Project.Gameplay.Enemies.EnemyPatrolState(enemy)); hear.SetValue(enemy, 0f);
                steps.Step(kind);
                return $"{kind}@{F(Vector3.Distance(enemy.transform.position, fpc.transform.position), 1)}m={(State() == "EnemyInvestigateState" ? "DUYDU" : "duymadi")}";
            }
            string open = Try(3f, StepKind.Crouch) + " " + Try(3f, StepKind.Walk) + " " + Try(9f, StepKind.Walk) + " " + Try(9f, StepKind.Sprint) + " " + Try(16f, StepKind.Sprint);
            var wall = Box(startPos + Vector3.forward * 2f + Vector3.up * 2f, new Vector3(8f, 6f, 0.3f), Quaternion.identity); Physics.SyncTransforms();
            string blocked = Try(9f, StepKind.Sprint);
            Object.Destroy(wall);
            L($"B acikta: {open} | duvar arkasinda: {blocked}");
            enemy.ChangeState(new Project.Gameplay.Enemies.EnemyLungeState(enemy));
            Project.Core.EventBus.Publish(new Project.Gameplay.Enemies.NoiseEvent(startPos, 25f));
            L($"C sicrarken silah sesi: durum={State()} (EnemyLungeState kalmali)");
            enemy.Despawn();
        }

        // D dayaniklilik: bos pistte
        var floor = Box(Origin + Vector3.down * 0.5f, new Vector3(200f, 1f, 200f), Quaternion.identity);
        Place(Origin + new Vector3(0f, 0.1f, -90f)); fpc.transform.rotation = Quaternion.identity;
        input.Move = Vector2.zero; float t0 = Time.time;
        while (stamina.CurrentStamina < 99.9f && Time.time - t0 < 9f) yield return null;
        yield return new WaitForSeconds(0.3f);
        float before = stamina.CurrentStamina; input.JumpFrame = Time.frameCount + 1; yield return null; yield return null; yield return null;
        float cost = before - stamina.CurrentStamina; float full = 0f, tired = 0f; t0 = Time.time;
        while (Time.time - t0 < 1f) { yield return null; full = Mathf.Max(full, fpc.transform.position.y - Origin.y - 0.08f); }
        input.Move = Vector2.up; input.Sprint = true; float s0 = stamina.CurrentStamina; t0 = Time.time;
        while (!stamina.IsExhausted && Time.time - t0 < 9f) yield return null;
        float drain = Time.time - t0; float d0 = Time.time;
        input.JumpFrame = Time.frameCount + 1;
        while (Time.time - d0 < 0.9f) { yield return null; tired = Mathf.Max(tired, fpc.transform.position.y - Origin.y - 0.08f); }
        float strain = breath.Strain, slow = fpc.HorizontalSpeed;
        while (stamina.CurrentStamina <= 0f && Time.time - d0 < 6f) yield return null;
        float wait = Time.time - d0;
        while (fpc.HorizontalSpeed < 6f && Time.time - d0 < 9f) yield return null;
        L($"D ziplama bedeli={F(cost, 1)} (12) dinc ziplama={F(full)} m yorgun={F(tired)} m | {F(s0, 0)} birimden tukenme={F(drain)} sn | tukenince hiz={F(slow)} (4.50) nefes={F(strain)} dolma baslangici={F(wait)} sn kosu geri={F(Time.time - d0)} sn | o an: hiz={F(fpc.HorizontalSpeed)} dayaniklilik={F(stamina.CurrentStamina, 0)} tukenmis={stamina.IsExhausted} kosuyor={fpc.IsSprinting} topal={fpc.IsLimping} can={typeof(PlayerHealth).GetField("_currentHealth", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(Object.FindAnyObjectByType<PlayerHealth>())} yer={fpc.transform.position - Origin}");

        input.Move = Vector2.zero; input.Sprint = false; yield return new WaitForSeconds(0.4f);
        Object.Destroy(floor); Place(startPos); fpc.transform.rotation = startRot; field.SetValue(fpc, realInput);
        L("bitti");
    }

    private static IEnumerator Routine(FirstPersonController fpc)
    {
        var field = typeof(FirstPersonController).GetField("_input", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        object realInput = field.GetValue(fpc);
        var cc = fpc.GetComponent<CharacterController>();
        var cam = fpc.GetComponentInChildren<Camera>();
        var pivot = cam.transform.parent;
        Vector3 startPos = fpc.transform.position; Quaternion startRot = fpc.transform.rotation;
        var input = new FakeInput(); field.SetValue(fpc, input);
        var floor = Box(Origin + Vector3.down * 0.5f, new Vector3(200f, 1f, 200f), Quaternion.identity);
        // 25 derece rampa: +Z yonunde yukselir
        var rampRot = Quaternion.Euler(-25f, 0f, 0f);
        var ramp = Box(Origin + new Vector3(60f, 0f, 20f), new Vector3(10f, 1f, 60f), rampRot);
        var roof = Box(Origin + new Vector3(-60f, 2.6f, 0f), new Vector3(10f, 0.5f, 10f), Quaternion.identity);

        void Place(Vector3 p, Quaternion r) { cc.enabled = false; fpc.transform.SetPositionAndRotation(p, r); Physics.SyncTransforms(); cc.enabled = true; }
        IEnumerator Rest(float t = 0.7f) { input.Move = Vector2.zero; input.Sprint = false; input.Crouch = false; yield return new WaitForSeconds(t); }

        Place(Origin + Vector3.up * 0.1f, Quaternion.identity);
        yield return Rest();
        float baseY = pivot.localPosition.y, baseFov = cam.fieldOfView;
        float t0, t;

        // 1 kalkis / durus
        input.Move = Vector2.up; t0 = Time.time; float t90 = -1f, bobMin = 0f, bobMax = 0f;
        while (Time.time - t0 < 1.5f)
        {
            yield return null; t = Time.time - t0;
            if (t90 < 0f && fpc.HorizontalSpeed >= 4.5f * 0.95f) t90 = t;
            if (t > 0.6f) { float b = pivot.localPosition.y - baseY; bobMin = Mathf.Min(bobMin, b); bobMax = Mathf.Max(bobMax, b); }
        }
        float walk = fpc.HorizontalSpeed;
        input.Move = Vector2.zero; t0 = Time.time; while (fpc.HorizontalSpeed > 0.1f && Time.time - t0 < 2f) yield return null;
        Log($"1 yuruyus: hiz={F(walk)} (4.50) kalkis={F(t90)} sn (~0.15) durus={F(Time.time - t0)} sn (~0.20) salinim={F(bobMin * 100f, 1)}/{F(bobMax * 100f, 1)} cm");

        // 2 ters yone donus
        input.Move = Vector2.up; yield return new WaitForSeconds(0.6f);
        input.Move = Vector2.down; t0 = Time.time;
        while (Vector3.Dot(cc.velocity, fpc.transform.forward) > -2.8f && Time.time - t0 < 2f) yield return null;
        float flip = Time.time - t0; yield return new WaitForSeconds(0.4f); float back = fpc.HorizontalSpeed;
        input.Move = Vector2.right; yield return new WaitForSeconds(0.6f);
        float strafe = fpc.HorizontalSpeed, tilt = Mathf.DeltaAngle(0f, pivot.localEulerAngles.z);
        Log($"2 W'den S'ye={F(flip)} sn geri={F(back)} (3.15) yana={F(strafe)} (3.83) sagaYatis={F(tilt)} derece (-1.00)");

        // 3 kosu, gorus acisi, ani durus
        yield return Rest(); input.Move = Vector2.up; yield return new WaitForSeconds(0.5f);
        input.Sprint = true; t0 = Time.time; float tr = -1f;
        while (Time.time - t0 < 1.6f) { yield return null; if (tr < 0f && fpc.HorizontalSpeed >= 6.7f) tr = Time.time - t0; }
        float sprint = fpc.HorizontalSpeed, fov = cam.fieldOfView - baseFov;
        input.Move = Vector2.zero; input.Sprint = false; t0 = Time.time; float stop = -1f, dip = 0f;
        while (Time.time - t0 < 0.8f) { yield return null; if (stop < 0f && fpc.HorizontalSpeed < 0.1f) stop = Time.time - t0; dip = Mathf.Min(dip, pivot.localPosition.y - baseY); }
        input.Move = Vector2.down; input.Sprint = true; yield return new WaitForSeconds(0.6f);
        Log($"3 kosu={F(sprint)} (6.80) gecis={F(tr)} sn (~0.4) gorusAcisi=+{F(fov, 1)} durus={F(stop)} sn durusCokmesi={F(dip * 100f, 1)} cm geriKosu={F(fpc.HorizontalSpeed)} (3.15 kalmali)");

        // 4 ziplama ve inis
        yield return Rest(); float groundY = fpc.transform.position.y, apex = 0f, landDip = 0f;
        yield return null; input.JumpFrame = Time.frameCount + 1; t0 = Time.time; bool bufferSent = false, second = false, left = false; float landT = -1f;
        while (Time.time - t0 < 2.2f)
        {
            yield return null; float h = fpc.transform.position.y - groundY;
            if (landT < 0f) apex = Mathf.Max(apex, h);
            if (h > 0.3f) left = true;
            if (left && landT < 0f && cc.isGrounded) landT = Time.time - t0;
            if (landT > 0f) { landDip = Mathf.Min(landDip, pivot.localPosition.y - baseY); }
        }
        Log($"4 ziplama tepe={F(apex)} m (1.2) havada={F(landT)} sn inisCokmesi={F(landDip * 100f, 1)} cm");

        // 5 yere degmeden hemen once basilan ziplama
        yield return null; input.JumpFrame = Time.frameCount + 1; t0 = Time.time; left = false;
        while (Time.time - t0 < 1.6f)
        {
            yield return null; float h = fpc.transform.position.y - groundY;
            if (h > 0.6f) left = true;
            if (left && !bufferSent && h < 0.3f && !cc.isGrounded) { bufferSent = true; input.JumpFrame = Time.frameCount + 1; left = false; }
            if (bufferSent && h > 0.6f) second = true;
        }
        Log($"5 erken basilan ziplama calisti={second} (True)");

        // 6 tavan
        yield return Rest(); Place(Origin + new Vector3(-60f, 0.1f, 0f), Quaternion.identity); yield return Rest(0.4f);
        yield return null; input.JumpFrame = Time.frameCount + 1; t0 = Time.time; left = false; landT = -1f;
        while (Time.time - t0 < 1.5f && landT < 0f) { yield return null; float h = fpc.transform.position.y - groundY; if (h > 0.1f) left = true; if (left && cc.isGrounded) landT = Time.time - t0; }
        Log($"6 alcak tavanda ziplama: yere donus={F(landT)} sn (acikta ~0.73)");

        // 7 yokus: cik, sonra kosarak in
        Vector3 up = rampRot * Vector3.forward, n = rampRot * Vector3.up, mid = ramp.transform.position + n * 0.5f;
        Place(mid + up * 3f + Vector3.up * 0.2f, Quaternion.identity); yield return Rest(0.5f);
        input.Move = Vector2.up; yield return new WaitForSeconds(1.2f); float climb = fpc.HorizontalSpeed;
        Place(mid + up * 20f + Vector3.up * 0.2f, Quaternion.Euler(0f, 180f, 0f)); yield return Rest(0.6f);
        input.Move = Vector2.up; input.Sprint = true; t0 = Time.time; int air = 0, frames = 0;
        while (Time.time - t0 < 2.5f) { yield return null; frames++; if (!cc.isGrounded) air++; }
        Log($"7 25 derece yokus: cikis={F(climb)} (~3.9) inis={F(fpc.HorizontalSpeed)} yerden kopan kare={air}/{frames} (0)");

        // 8 fare: toplam donus korunuyor mu, gecikme var mi
        yield return Rest(); float yaw0 = fpc.transform.eulerAngles.y;
        input.Look = new Vector2(1f, 0f); yield return null; float afterOne = Mathf.DeltaAngle(yaw0, fpc.transform.eulerAngles.y);
        input.Look = Vector2.zero; yield return null; yield return null;
        Log($"8 fare: ilk karede={F(afterOne)} derece, sonunda={F(Mathf.DeltaAngle(yaw0, fpc.transform.eulerAngles.y))} (esit olmali)");

        // 9 egilirken yurume
        input.Crouch = true; yield return new WaitForSeconds(0.4f); input.Move = Vector2.up; yield return new WaitForSeconds(0.6f);
        Log($"9 egik yuruyus={F(fpc.HorizontalSpeed)} (2.25) kamera={F(pivot.localPosition.y)} (~0.87)");

        yield return Rest();
        Object.Destroy(floor); Object.Destroy(ramp); Object.Destroy(roof);
        Place(startPos, startRot); field.SetValue(fpc, realInput);
        Log("bitti");
    }
}
