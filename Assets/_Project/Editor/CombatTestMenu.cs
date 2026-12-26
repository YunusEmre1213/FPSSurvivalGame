using UnityEditor;
using UnityEngine;
using Project.Gameplay;
using Project.Gameplay.Enemies;
using Project.Gameplay.Weapons;

/// <summary>
/// Oyun modunda savas sistemini elle denemeden kontrol etmek icin: en yakin dusmani oyuncunun onune getirir,
/// saldirtir; isabet efektlerini (govde/kafa/oldurme) tetikler. Sadece editorde.
/// </summary>
public static class CombatTestMenu
{
    private static EnemyController Nearest(out Transform player)
    {
        var p = GameObject.FindGameObjectWithTag("Player");
        player = p != null ? p.transform : null;
        EnemyController best = null; float bestD = float.MaxValue;
        foreach (var e in Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
        {
            if (!e.isActiveAndEnabled || e.IsDead || player == null) continue;
            float d = Vector3.Distance(e.transform.position, player.position);
            if (d < bestD) { bestD = d; best = e; }
        }
        return best;
    }

    [MenuItem("Bozulma/Test/1 Dusmani Onume Getir ve Saldirt")]
    private static void Bring()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[SavasTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;   // sadece bu oyun oturumu: editor arkadayken de zaman aksin
        var e = Nearest(out var player);
        if (e == null) { Debug.LogWarning("[SavasTest] Aktif dusman yok."); return; }
        Transform cam = Camera.main != null ? Camera.main.transform : player;
        Vector3 fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        Vector3 pos = player.position + fwd * 7f;
        bool sampled = UnityEngine.AI.NavMesh.SamplePosition(pos, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas);
        if (sampled) pos = hit.position;
        bool warped = e.Agent.Warp(pos);
        e.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(player.position - pos, Vector3.up));
        e.ChangeState(new EnemyChaseState(e));
        Debug.Log($"[SavasTest] {e.name} -> {pos} (navmesh {sampled}, warp {warped}), oyuncuya {Vector3.Distance(pos, player.position):F1} m, t={Time.time:F1}");
    }

    [MenuItem("Bozulma/Test/4 Durum Raporu")]
    private static void Report()
    {
        if (!Application.isPlaying) return;
        var e = Nearest(out var player);
        var ph = player != null ? player.GetComponent<Project.Gameplay.Player.PlayerHealth>() : null;
        string state = e != null ? GetState(e) : "-";
        Debug.Log($"[SavasTest] t={Time.time:F1} timeScale={Time.timeScale} dusman={(e != null ? e.name : "yok")} mesafe={(e != null ? Vector3.Distance(e.transform.position, player.position) : -1):F1} durum={state} hiz={(e != null ? e.Agent.speed : 0):F1} can={(e != null ? e.HealthFraction : 0):F2}");
    }

    private static string GetState(EnemyController e)
    {
        var smF = typeof(EnemyController).GetField("_stateMachine", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var sm = smF?.GetValue(e);
        var cur = sm?.GetType().GetProperty("CurrentState")?.GetValue(sm);
        return cur != null ? cur.GetType().Name : "null";
    }

    [MenuItem("Bozulma/Test/2 Govdeye Vur")]
    private static void BodyHit() => Hit(false);

    [MenuItem("Bozulma/Test/3 Kafaya Vur")]
    private static void HeadHit() => Hit(true);

    private static void Hit(bool head)
    {
        if (!Application.isPlaying) return;
        var e = Nearest(out var player);
        var fb = Object.FindAnyObjectByType<HitFeedback>();
        if (e == null || player == null) { Debug.LogWarning("[SavasTest] Dusman/oyuncu yok."); return; }
        Vector3 origin = Camera.main.transform.position;
        Vector3 target = e.transform.position + Vector3.up * 1.0f;
        Vector3 dir = (target - origin).normalized;
        bool wasDead = e.IsDead;
        float dmg = 28f * (head ? e.HeadshotMultiplier : 1f);
        var region = head ? HitRegion.Head : HitRegion.Torso;
        e.TakeHit(dmg, region, target, dir);
        bool killed = !wasDead && e.IsDead;
        e.GetComponent<HitReaction>()?.React(dir, killed, region);
        _lastHit = e;
        fb?.OnHit(target, -dir, dir, true, true, killed, head);
        Debug.Log($"[SavasTest] {e.name}: {(head ? "KAFA" : "govde")} {dmg} hasar, can orani {e.HealthFraction:F2}{(killed ? " - OLDU" : "")}, kafa kemigi: {HeadName(e)}");
    }

    private static EnemyController _lastHit;

    [MenuItem("Bozulma/Test/5 Ceset Raporu")]
    private static void CorpseReport()
    {
        if (!Application.isPlaying || _lastHit == null) return;
        var e = _lastHit; var rd = e.GetComponent<EnemyRagdoll>();
        Transform B(string n) { foreach (var t in e.GetComponentsInChildren<Transform>()) if (t.name == n) return t; return null; }
        float gy = e.transform.position.y - 1f;
        var hits = Physics.RaycastAll(B("Hips").position + Vector3.up * 2f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        foreach (var h in hits) if (!h.collider.transform.IsChildOf(e.transform) && h.distance < best) { best = h.distance; gy = h.point.y; }
        var terr = Terrain.activeTerrain;
        if (terr != null) Debug.Log($"[SavasTest] zemin {gy:F2}, arazi {terr.SampleHeight(B("Hips").position) + terr.transform.position.y:F2}");
        string H(string n) { var t = B(n); return t != null ? (t.position.y - gy).ToString("F2") : "-"; }
        Debug.Log($"[SavasTest] t={Time.time:F1} ceset aktif={rd != null && rd.IsActive} yerden: kafa {H("Head")} gogus {H("Chest")} kalca {H("Hips")} ayak {H("LeftFoot")}/{H("RightFoot")} | {rd?.KneeReport()} | olcek {B("Hips")?.lossyScale.x:F3}");
    }

    [MenuItem("Bozulma/Test/6 Ceset Goruntusu")]
    private static void CorpseShot()
    {
        if (!Application.isPlaying || _lastHit == null) return;
        Transform hips = null;
        foreach (var t in _lastHit.GetComponentsInChildren<Transform>()) if (t.name == "Hips") hips = t;
        var src = Camera.main;
        var go = new GameObject("CorpseCam"); var cam = go.AddComponent<Camera>();
        cam.CopyFrom(src); cam.fieldOfView = 50f;
        Vector3 c = hips.position;
        int i = 0;
        foreach (var off in new[] { new Vector3(2.2f, 1.6f, 0.6f), new Vector3(-0.6f, 1.8f, -2.2f) })
        {
            cam.transform.position = c + off; cam.transform.LookAt(c);
            var rt = new RenderTexture(960, 540, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes($"Temp/Ceset_{i++}.png", tex.EncodeToPNG());
            cam.targetTexture = null; Object.Destroy(rt); Object.Destroy(tex);
        }
        Object.Destroy(go);
        Debug.Log("[SavasTest] ceset goruntusu yazildi");
    }

    [MenuItem("Bozulma/Test/7 Egilme Testi (otomatik)")]
    private static void CrouchTest()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[EgilmeTest] Oyun modunda calistir."); return; }
        Application.runInBackground = true;
        var fpc = Object.FindAnyObjectByType<Project.Gameplay.Player.FirstPersonController>();
        if (fpc != null) fpc.StartCoroutine(CrouchRoutine(fpc));
    }

    internal static System.Collections.IEnumerator CrouchRoutine(Project.Gameplay.Player.FirstPersonController fpc)
    {
        var cc = fpc.GetComponent<CharacterController>();
        void Log(string step) => Debug.Log($"[EgilmeTest] {step}: egik={fpc.IsCrouching} boy={cc.height:F2} merkez={cc.center.y:F2} ayakY={fpc.transform.position.y:F3} kameraY={Camera.main.transform.position.y - fpc.transform.position.y:F2} yerde={cc.isGrounded}");
        GameObject Box(Vector3 pos, Vector3 size, Quaternion rot)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "EgilmeTestKutusu"; g.transform.SetPositionAndRotation(pos, rot); g.transform.localScale = size;
            Physics.SyncTransforms();
            return g;
        }

        Log("1 ayakta");
        fpc.ToggleCrouch(); yield return new WaitForSeconds(0.6f); Log("2 egildi");

        var roof = Box(fpc.transform.position + Vector3.up * 1.45f, new Vector3(2f, 0.2f, 2f), Quaternion.identity);
        fpc.ToggleCrouch(); yield return new WaitForSeconds(0.6f); Log("3 tavan altinda kalkmaya calisti (egik kalmali)");
        Object.Destroy(roof); yield return new WaitForSeconds(0.6f); Log("4 tavan kalkti (ayakta olmali)");

        // Kurdun gozu zaten alcak; siper farki insansi dusmanda olculur.
        var e = Nearest(out var player);
        foreach (var c in Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
            if (c.isActiveAndEnabled && !c.IsDead && c.name.Contains("Oncu")) { e = c; break; }
        if (e == null) { Debug.Log("[EgilmeTest] dusman yok, gorus denenmedi"); yield break; }
        Vector3 fwd = fpc.transform.forward;
        Vector3 pos = player.position + fwd * 7f;
        if (UnityEngine.AI.NavMesh.SamplePosition(pos, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) pos = hit.position;
        e.Agent.Warp(pos); e.enabled = false; e.Agent.isStopped = true;   // yerinde dursun, sadece gorusu olc
        yield return null;
        Debug.Log($"[EgilmeTest] 5 {e.name} acikta: ayakta goruyor={e.HasLineOfSight()}");
        var wall = Box(player.position + fwd * 1.5f + Vector3.up * 0.55f, new Vector3(4f, 1.1f, 0.2f), fpc.transform.rotation);
        Debug.Log($"[EgilmeTest] 6 1,1 m siper arkasinda ayakta: goruyor={e.HasLineOfSight()}");
        fpc.ToggleCrouch(); yield return new WaitForSeconds(0.6f);
        Debug.Log($"[EgilmeTest] 7 ayni siperde egik: goruyor={e.HasLineOfSight()}");
        Object.Destroy(wall); fpc.ToggleCrouch(); e.enabled = true; e.Agent.isStopped = false;
        yield return new WaitForSeconds(0.6f); Log("8 bitti");
    }

    private static string HeadName(EnemyController e)
    {
        var f = typeof(EnemyController).GetField("_head", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var t = f?.GetValue(e) as Transform;
        return t != null ? $"{t.name} (yerden {t.position.y - e.transform.position.y:F2} m)" : "bulunamadi";
    }
}
