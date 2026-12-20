// Bozulma - kesif noktalari: haritanin bos kalan yerlerine kucuk, hikayeli duraklar.
// Her biri: bir not (NoteInteractable), biraz yagma (LootContainer / pickup), bazilarinda bekci bolgesi.
// Menu: Bozulma/Dunya/5 Kesif Noktalari  (sonra "3 Orman ve Aciklik" calistirilirsa agaclar bu noktalardan cekilir)
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Project.Data;
using Project.Gameplay.Enemies;
using Project.Gameplay.Interaction;
using Project.Gameplay.Items;

public static class PoiSetup
{
    const string RootName = "Bozulma_KesifNoktalari";
    const string Hidden = " [kesif-gizli]";
    const string Art = "Assets/_Project/Art/Models/Environment/POI";
    const string PrefabDir = "Assets/_Project/Prefabs/Environment/POI";
    const string Font = "Assets/_Project/Art/Fonts/Cinzel/static/Cinzel-SemiBold SDF.asset";

    // ad, merkez (x,z), aciklik yaricapi (orman araci kullanir)
    public static readonly (string name, Vector2 at, float clear)[] Spots =
    {
        ("AvciKulubesi",    new Vector2(-15f, 262f),  22f),
        ("TahliyeKonvoyu",  new Vector2(112f, -16f),  20f),
        ("TerkEdilmisKamp", new Vector2(-60f, -230f), 15f),
        ("GozetlemeKulesi", new Vector2(190f, 285f),  16f),
        ("Tarla",           new Vector2(-255f, 35f),  30f),
        ("TelsizIstasyonu", new Vector2(95f, -255f),  20f),
    };

    // surulmus tarla: merkez, boyut, aci (zemin boyamasi kullanir)
    static readonly Vector2 FieldAt = new Vector2(-255f, 35f), FieldSize = new Vector2(30f, 22f); const float FieldYaw = 12f;

    /// <summary>Zemin boyamasi icin: tarla icinde 0..1 agirlik, furrow = saban izi (1 = cukur camur).</summary>
    public static float FieldWeight(Vector3 w, out float furrow)
    {
        var d = new Vector2(w.x - FieldAt.x, w.z - FieldAt.y);
        float a = -FieldYaw * Mathf.Deg2Rad; var l = new Vector2(d.x * Mathf.Cos(a) - d.y * Mathf.Sin(a), d.x * Mathf.Sin(a) + d.y * Mathf.Cos(a));
        float ex = Mathf.Abs(l.x) - FieldSize.x * 0.5f, ez = Mathf.Abs(l.y) - FieldSize.y * 0.5f;
        float edge = Mathf.Max(ex, ez);
        float wgt = 1f - Mathf.Clamp01((edge + 1.2f) / 2.4f);
        furrow = Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(l.y * Mathf.PI / 0.8f)) * 0.8f + 0.1f;
        return wgt;
    }

    // ================================================================== notlar
    static readonly Dictionary<string, (string title, string body)> Notes = new()
    {
        ["AvciKulubesi"] = ("Avcı Defteri",
            "12 Ekim - Üç gündür tek bir kuş sesi yok. Tuzaklar boş. Geyikler kuzeydoğuya, ışığa doğru yürüyor; kaçmıyorlar, yürüyorlar.\n\n" +
            "14 Ekim - Birini vurdum. Yere düştü, sonra kalktı. Gözleri yanlıştı. Leşi yakmak istedim, odun ıslak.\n\n" +
            "15 Ekim - Gece kapının önünde bir şey durdu. Kokladı. Gitmedi, sabaha kadar bekledi.\n\n" +
            "Mermim azaldı. Sandıkta kalanı bıraktım. Gözetleme kulesine çıkacağım; oradan ne olduğunu görebilirim."),
        ["TahliyeKonvoyu"] = ("Tahliye Listesi - 3. Araç",
            "Konvoy KN-7'den geçti, köye ulaşamadı. Motorlar aynı anda sustu. Aküler dolu, marş basmıyor.\n\n" +
            "Askerler yürüyerek devam etmemizi söyledi. Arka araçtakiler 'çağrıyı duyduk' dedi ve ormana girdiler. Kimse onları durdurmadı.\n\n" +
            "Listede 31 isim vardı. Şu an burada 9 kişiyiz.\n\n" +
            "Bunu bulan: kasadaki erzakı al, yolu takip et. Işığa bakma."),
        ["TerkEdilmisKamp"] = ("Islak Günlük",
            "Çadırı yolun uzağına kurduk, kimse bulmasın diye. Ateşi gece yakmıyoruz.\n\n" +
            "Elif uyurken mırıldanıyor. Aynı ezgi, her gece. Nereden öğrendin diye sordum, 'ormandaki kadın söylüyor' dedi.\n\n" +
            "Bugün kurtlar geldi ama bize dokunmadılar. Etrafımızda döndüler, sanki bir şeyi bekliyorlardı.\n\n" +
            "Uyandığımda çadırın kapısı açıktı. Elif yok. İzler kuzeye gidiyor. Peşinden gidiyorum."),
        ["GozetlemeKulesi"] = ("Gözcü Raporu",
            "Gün 2 - Kuzeydoğudaki yeşil ışık geceleri büyüyor. Çevresindeki ağaçlar kuruyor; kuruyan halka her gün birkaç metre genişliyor.\n\n" +
            "Gün 4 - Işığın etrafında hareket var. İnsan boyunda, ama dört ayak üstünde yürüyorlar.\n\n" +
            "Gün 5 - Telsiz istasyonuna rapor verdim. Cevap geldi ama benim sesimdi. Benim dün söylediğim cümleler.\n\n" +
            "Merdiveni kestim. Aşağıda bekliyorlar."),
        ["Tarla"] = ("Gönderilmemiş Mektup",
            "Sevgili Ayten,\n\nEkin kuzeydoğu köşesinden çürümeye başladı. Önce sarardı, sonra karardı. Toprağa elini koyunca ılık, nabız gibi atıyor.\n\n" +
            "Hayvanları gömdüm. Ertesi sabah çukurlar boştu.\n\n" +
            "Korkuluğu tarlanın ortasına ben dikmiştim, yüzü yola bakıyordu. Bu sabah yüzü kuzeydoğuya dönmüştü.\n\n" +
            "Gelme. Ne olursa olsun buraya gelme."),
        ["TelsizIstasyonu"] = ("Telsiz Kaydı - Kanal 4",
            "06:10 - KN-7 cevap vermiyor. Köy cevap vermiyor.\n\n" +
            "09:40 - Tüm frekanslarda aynı uğultu. Kayıt alıp yavaşlattım: konuşma. Dil değil, ama konuşma.\n\n" +
            "13:05 - Gözetleme kulesinden çağrı. Cevap verdim. Sonra kendi sesimi duydum, sabah söylediklerimi tekrarlıyordu.\n\n" +
            "17:30 - Jeneratörün yakıtı bitiyor. Aküleri dolapta bıraktım.\n\n" +
            "Uğultu artık kulaklıkta değil. Odanın içinde."),
    };

    // ================================================================== giris
    [MenuItem("Bozulma/Dunya/5 Kesif Noktalari")]
    static void Build()
    {
        var terrain = Terrain.activeTerrain; if (terrain == null) { Debug.LogError("[Kesif] Terrain yok."); return; }
        H = p => terrain.SampleHeight(p) + terrain.transform.position.y;
        rng = new System.Random(5150);
        BuildParts();

        var old = GameObject.Find(RootName); if (old != null) Undo.DestroyObjectImmediate(old);
        var root = new GameObject(RootName); Undo.RegisterCreatedObjectUndo(root, "Kesif noktalari");
        int hidden = HideRocks();

        var lootEv = AssetDatabase.LoadAssetAtPath<LootTableData>("Assets/_Project/Data/LootTable_Ev.asset");
        var lootAsk = AssetDatabase.LoadAssetAtPath<LootTableData>("Assets/_Project/Data/LootTable_Askeri.asset");
        var log = new List<string>();

        foreach (var (name, at, _) in Spots)
        {
            var g = new GameObject(name); g.transform.SetParent(root.transform, false);
            g.transform.position = new Vector3(at.x, H(new Vector3(at.x, 0, at.y)), at.y);
            cur = g.transform;
            switch (name)
            {
                case "AvciKulubesi": Hunter(lootEv); break;
                case "TahliyeKonvoyu": Convoy(lootAsk, lootEv); break;
                case "TerkEdilmisKamp": Camp(lootEv); break;
                case "GozetlemeKulesi": Tower(lootAsk); break;
                case "Tarla": Farm(lootEv); break;
                case "TelsizIstasyonu": Radio(lootAsk); break;
            }
            log.Add($"{name} {g.GetComponentsInChildren<Renderer>().Length}r");
        }
        CheckpointSetup.FixMaterials(root);   // eski (built-in) shader'li ucuncu parti malzemeler pembe gorunmesin
        foreach (var r in root.GetComponentsInChildren<Renderer>())
            if (r.GetComponentInParent<Light>() == null) GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        Debug.Log($"[Kesif] {Spots.Length} kesif noktasi kuruldu ({string.Join(", ", log)}). Gizlenen kaya: {hidden}.");
    }

    // ================================================================== noktalar
    static System.Func<Vector3, float> H; static System.Random rng; static Transform cur;
    static float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
    static GameObject P(string path) { var g = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (g == null) Debug.LogWarning("[Kesif] Prefab yok: " + path); return g; }
    const string FG = "Assets/_ThirdParty/Flooded_Grounds/Prefabs/", FCP = "Assets/_ThirdParty/URP GanzSe Free Camping Props/Prefabs/", KIT = "Assets/_ThirdParty/Kits/PREFABS/",
                 CP = "Assets/_Project/Prefabs/Environment/Checkpoint/", ENV = "Assets/_Project/Prefabs/Environment/", ST = "Assets/_ThirdParty/Survival Tools/Prefabs/",
                 CAR = "Assets/_ThirdParty/OlegWER/RustyCarsFree/Prefabs/";

    static void Hunter(LootTableData loot)
    {
        var cabin = Put(P(FG + "Buildings/Cabins/Cabin1_DM.prefab"), 0f, 0f, 20f, col: Col.Mesh, obstacle: true);
        Put(P(FG + "Buildings/Cabins/Outhouse_A.prefab"), -11f, 7f, 110f, col: Col.Box, obstacle: true);
        // odun yigini ve kutuk
        for (int i = 0; i < 3; i++) Put(P(KIT + "WOOD.prefab"), 8.5f, -6f + i * 0.35f, 15f + R(-6, 6), lift: i * 0.12f, col: Col.None);
        Put(P(FCP + "FCP_BundleOfWood_Type1_Color1.prefab"), 9.5f, -3.5f, 40f, col: Col.Box);
        Put(P("Assets/_Project/Prefabs/Environment/Trees/Agac_Kutuk.prefab"), 6.5f, -8.5f, 0f, col: Col.Keep);
        Put(P("Assets/_Project/Prefabs/Environment/Trees/Agac_Devrik_Kisa.prefab"), 11f, -9f, 70f, col: Col.Keep);
        var chest = Put(P("Assets/_ThirdParty/Medieval Chest/URP & Built-In/URP/Prefabs/medieval_chest.prefab"), 7.8f, 1.5f, 200f, col: Col.Box);
        Lootable(chest, loot);
        Put(P(ENV + "Pickup_Ammo_01.prefab"), 6.4f, -4.4f, 30f, col: Col.Keep);
        var note = Paper(8.2f, -7.8f, "Agac_Kutuk");   // kutugun ustunde
        Note(note, "AvciKulubesi");
    }

    static void Convoy(LootTableData ask, LootTableData ev)
    {
        // yol boyunca, yola paralel 5 arac; sonuncusu yoldan cikmis
        var path = new[] { new Vector2(86, 0), new Vector2(105, -10), new Vector2(122, -24), new Vector2(139, -40) };
        var cars = new (string p, float s, float side, float yaw)[]
        {
            (CAR + "SM_asset_01.prefab", 2f, 0.6f, 2f), (FG + "Props/Prop_Car_A.prefab", 9f, -0.4f, -4f), (CAR + "SM_asset_04.prefab", 16.5f, 0.9f, 7f),
            (FG + "Props/Prop_Car1_DM.prefab", 24f, -0.2f, -12f), (CAR + "SM_asset_03.prefab", 32f, 4.6f, 38f),
        };
        GameObject lead = null;
        foreach (var (p, s, side, yaw) in cars)
        {
            Along(path, 18f + s, out var pos, out var tan);
            var w = pos + new Vector3(-tan.z, 0, tan.x) * side;
            var go = PutWorld(P(p), w, Quaternion.LookRotation(tan) * Quaternion.Euler(R(-1.5f, 1.5f), yaw, R(-2, 2)), Col.Box, true);
            if (lead == null) lead = go;
        }
        Along(path, 14f, out var c0, out var t0); var sd = new Vector3(-t0.z, 0, t0.x);
        // bavullar, torbalar, kasa
        var bag = PutWorld(P(FCP + "FCP_Backpack_Type1_Color1.prefab"), c0 + sd * 3.2f + t0 * 1f, Quaternion.Euler(0, R(0, 360), 80f), Col.Box);
        Lootable(bag, ev);
        PutWorld(P(FCP + "FCP_Bedroll_Type1_Color1.prefab"), c0 + sd * 3.6f + t0 * 3f, Quaternion.Euler(0, R(0, 360), 0), Col.None);
        var crate = PutWorld(P(FCP + "FCP_WoodenCrate_Type1__Color1.prefab"), c0 - sd * 3.4f + t0 * 8f, Quaternion.Euler(0, R(0, 360), 0), Col.Box);
        Lootable(crate, ask);
        Along(path, 44f, out var c1, out var t1); var s1 = new Vector3(-t1.z, 0, t1.x);
        for (int i = 0; i < 3; i++) PutWorld(P(CP + "CP_BodyBag.prefab"), c1 - s1 * (3.5f + i * 0.9f), Quaternion.LookRotation(s1) * Quaternion.Euler(0, 90 + R(-8, 8), 0), Col.None);
        PutWorld(P(ENV + "Pickup_Water_01.prefab"), c0 + sd * 2.4f - t0 * 1.5f, Quaternion.identity, Col.Keep);
        var note = PaperWorld(c0 - sd * 2.6f + t0 * 5f);
        Note(note, "TahliyeKonvoyu");
        Guard(0, new Vector3Int(1, 1, 2), new Vector2(10f, 26f), 34f);
    }

    static void Camp(LootTableData ev)
    {
        Put(P(Art + "/POI.fbx", "POI_Cadir"), 0f, 2.5f, 15f, col: Col.Mesh);
        Put(P(Art + "/POI.fbx", "POI_Cadir"), -4.2f, -1.5f, 75f, euler: new Vector3(0, 0, 0), col: Col.Mesh);
        Put(P(Art + "/POI.fbx", "POI_SonmusAtes"), 2.6f, -2.2f, 0f, col: Col.None);
        Put(P(FCP + "FCP_CampStool_Type1_Color1.prefab"), 4.1f, -1.2f, 230f, col: Col.Box);
        Put(P(FCP + "FCP_CampStool_Type1_Color1.prefab"), 1.4f, -3.9f, 30f, euler: new Vector3(0, 0, 90f), col: Col.Box); // devrik
        Put(P(FCP + "FCP_CampCookingSetup_Type1_Color1.prefab"), 3.0f, -2.1f, 10f, col: Col.None);
        Put(P(FCP + "FCP_Bedroll_Type1_Color1.prefab"), -1.0f, 5.6f, 100f, col: Col.None);
        var bag = Put(P(FCP + "FCP_Backpack_Type1_Color1.prefab"), 1.8f, 0.6f, 160f, col: Col.Box);
        Lootable(bag, ev);
        Put(P(FCP + "FCP_Lantern_Type1_Color1.prefab"), 4.6f, 0.4f, 0f, euler: new Vector3(0, 0, 80f), col: Col.None);
        Put(P(ST + "cannedfood.prefab"), 3.3f, -1.0f, 40f, col: Col.None);
        Put(P(ENV + "Pickup_Food_01.prefab"), -2.8f, 3.2f, 0f, col: Col.Keep);
        var note = Paper(1.5f, -1.0f, null);
        Note(note, "TerkEdilmisKamp");
        Guard(3, new Vector3Int(0, 1, 2), new Vector2(10f, 22f), 28f);   // kurt
    }

    static void Tower(LootTableData ask)
    {
        // kule yuvaya bakar
        var tower = Put(P(KIT + "TOWER_3.prefab"), 0f, 0f, 200f, col: Col.Mesh, obstacle: true);
        Put(P(CP + "CP_Sandbags.prefab"), 4.2f, 2.5f, 60f, col: Col.Keep);
        Put(P(CP + "CP_Sandbags.prefab"), 3.0f, 4.6f, 20f, col: Col.Keep);
        var crate = Put(P(FCP + "FCP_WoodenCrate_Type1__Color1.prefab"), -3.4f, -2.6f, 25f, col: Col.Box);
        Lootable(crate, ask);
        Put(P(ENV + "Pickup_Battery_03.prefab"), -2.2f, 3.0f, 0f, col: Col.Keep);
        // kesilmis merdiven parcasi yerde
        Put(P(KIT + "WOOD.prefab"), 2.4f, -3.2f, 70f, col: Col.None);
        var note = OnTop(crate, Clipboard(), new Vector3(0f, 0f, 0f), 20f);
        Note(note, "GozetlemeKulesi");
        Guard(0, new Vector3Int(1, 2, 2), new Vector2(8f, 24f), 30f);
    }

    static void Farm(LootTableData ev)
    {
        // tarla citi: bir kenari acik, bazilari egik/devrik
        var fence = P(FG + "Buildings/Structures1/Struct_Fence2_Mid_A.prefab");
        float hx = FieldSize.x * 0.5f + 1.5f, hz = FieldSize.y * 0.5f + 1.5f, seg = 6.5f;
        var rot = Quaternion.Euler(0, FieldYaw, 0);
        int k = 0;
        foreach (var (a, b) in new[] { (new Vector2(-hx, -hz), new Vector2(hx, -hz)), (new Vector2(hx, -hz), new Vector2(hx, hz)), (new Vector2(hx, hz), new Vector2(-hx, hz)), (new Vector2(-hx, hz), new Vector2(-hx, -hz)) })
        {
            float len = Vector2.Distance(a, b); int n = Mathf.FloorToInt(len / seg);
            for (int i = 0; i < n; i++)
            {
                k++;
                if (k == 3 || k == 4) continue;                       // giris boslugu (yol tarafi)
                var m = Vector2.Lerp(a, b, (i + 0.5f) / n);
                var dir = (b - a).normalized;
                var w = cur.position + rot * new Vector3(m.x, 0, m.y);
                var q = rot * Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y)) * Quaternion.Euler(0, 90f, 0);
                if (k % 7 == 0) q = q * Quaternion.Euler(R(60, 85), 0, 0);   // devrik
                else if (k % 5 == 0) q = q * Quaternion.Euler(R(10, 20), 0, R(-4, 4));
                PutWorld(fence, w, q, Col.Box);
            }
        }
        var crow = Put(P(Art + "/POI.fbx", "POI_Korkuluk"), 2f, 1f, FieldYaw + 45f, col: Col.Box);   // yuzu kuzeydoguya donuk
        var wagon = Put(P(FCP + "FCP_Wagon_Type1_Color1.prefab"), -hx - 5f, -4f, FieldYaw + 80f, col: Col.Box, obstacle: true);
        var sack = Put(P("Assets/_ThirdParty/Charttyp/Stylized fantasy pagan village/Prefabs/Sack_closed_2.prefab"), -hx - 3.5f, -1.2f, 30f, col: Col.Box);
        Put(P("Assets/_ThirdParty/Charttyp/Stylized fantasy pagan village/Prefabs/Sack_closed_2.prefab"), -hx - 3.0f, -0.6f, 80f, col: Col.Box);
        Lootable(sack, ev);
        var note = OnTop(wagon, Paper0(), new Vector3(0.3f, 0, 0.2f), 30f);
        Note(note, "Tarla");
    }

    static void Radio(LootTableData ask)
    {
        var mast = Put(P(FG + "Buildings/Structures1/Struct_RadioTower_A.prefab"), 0f, 0f, 30f, col: Col.Mesh, obstacle: true);
        Put(P(KIT + "TENT.prefab"), 9f, -3f, 20f, col: Col.None);
        var table = Put(P(KIT + "TABLE_1.prefab"), 9f, -3f, 20f, col: Col.Box);
        OnTop(table, P("Assets/_ThirdParty/PHOSdigital/HQ_PBR_Radio_Free/Radio.prefab"), new Vector3(-0.4f, 0, 0), 200f, 2.5f);
        var note = OnTop(table, Clipboard(), new Vector3(0.45f, 0, 0.05f), 10f);
        Note(note, "TelsizIstasyonu");
        Put(P(CP + "CP_Generator.prefab"), 13.5f, -1f, 110f, col: Col.Keep);
        Put(P(KIT + "BARREL_YELLOW.prefab"), 14.6f, 0.6f, 0f, col: Col.Box);
        Put(P(KIT + "BARREL_ALUM.prefab"), 12.8f, 1.4f, 0f, euler: new Vector3(90f, 0, 0), col: Col.Box);
        var locker = Put(P("Assets/_ThirdParty/Locker_HQ/Prefabs/locker_rusty_a.prefab"), 6.2f, -6.2f, 200f, col: Col.Box);
        Lootable(locker, ask);
        Put(P(ENV + "Pickup_Battery_03.prefab"), 10.6f, -5.4f, 0f, col: Col.Keep);
        Put(P(CP + "CP_Sandbags_Curve.prefab"), 4.5f, 4f, 200f, col: Col.Keep);
        Guard(0, new Vector3Int(1, 1, 2), new Vector2(10f, 24f), 30f);
    }

    // ================================================================== yerlestirme
    enum Col { Keep, None, Box, Mesh }

    static GameObject Put(GameObject prefab, float x, float z, float yaw, Vector3? euler = null, Col col = Col.Box, bool obstacle = false, float lift = 0f)
    {
        var w = cur.position + new Vector3(x, 0, z);
        var go = PutWorld(prefab, w, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(euler ?? Vector3.zero), col, obstacle);
        if (go != null && lift != 0f) go.transform.position += Vector3.up * lift;
        return go;
    }

    static GameObject PutWorld(GameObject prefab, Vector3 w, Quaternion q, Col col, bool obstacle = false)
    {
        if (prefab == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cur);
        go.transform.rotation = q; go.transform.position = w;
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(rb);
        var b = WB(go);
        go.transform.position += new Vector3(w.x - b.center.x, 0f, w.z - b.center.z);
        b = WB(go);
        // en dusuk kose: yamaca hafif gomulsun, havada kalmasin
        float g = Mathf.Min(H(new Vector3(b.min.x, 0, b.min.z)), H(new Vector3(b.max.x, 0, b.max.z)), H(new Vector3(b.min.x, 0, b.max.z)), H(new Vector3(b.max.x, 0, b.min.z)), H(b.center));
        go.transform.position += Vector3.up * (g - b.min.y - 0.03f);
        if (col == Col.Box && go.GetComponentInChildren<Collider>() == null)
        { var lb = LocalBounds(go); var bc = go.AddComponent<BoxCollider>(); bc.center = lb.center; bc.size = lb.size; }
        else if (col == Col.Mesh)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }
        else if (col == Col.None) foreach (var c in go.GetComponentsInChildren<Collider>()) if (!c.isTrigger) Object.DestroyImmediate(c);
        if (obstacle)
        {
            var lb = LocalBounds(go);
            var holder = new GameObject("NavEngel"); holder.transform.SetParent(go.transform, false); holder.transform.localPosition = lb.center;
            var ob = holder.AddComponent<NavMeshObstacle>(); ob.shape = NavMeshObstacleShape.Box;
            ob.size = new Vector3(Mathf.Max(0.3f, lb.size.x), lb.size.y, Mathf.Max(0.3f, lb.size.z)); ob.carving = true; ob.carveOnlyStationary = true;
        }
        return go;
    }

    /// <summary>Bir nesnenin ust yuzeyine (sinirlarin tepesine) baska bir nesne koyar.</summary>
    static GameObject OnTop(GameObject baseGo, GameObject prefab, Vector3 off, float yaw, float scale = 1f)
    {
        if (baseGo == null || prefab == null) return null;
        var bb = WB(baseGo);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cur);
        go.transform.localScale *= scale;
        go.transform.rotation = baseGo.transform.rotation * Quaternion.Euler(0, yaw, 0);
        go.transform.position = bb.center + baseGo.transform.rotation * off;
        var b = WB(go);
        go.transform.position += new Vector3(0, bb.max.y - b.min.y + 0.002f, 0);
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(rb);
        return go;
    }

    static GameObject Paper(float x, float z, string onName)
    {
        var w = cur.position + new Vector3(x, 0, z);
        if (onName != null)
        {
            var t = cur.GetComponentsInChildren<Transform>().FirstOrDefault(c => c.name.StartsWith(onName));
            if (t != null) return OnTop(t.gameObject, Paper0(), Vector3.zero, R(0, 360));
        }
        return PaperWorld(w);
    }

    static GameObject PaperWorld(Vector3 w)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Paper0(), cur);
        go.transform.rotation = Quaternion.Euler(0, R(0, 360), 0);
        go.transform.position = new Vector3(w.x, H(w) + 0.02f, w.z);
        return go;
    }

    static GameObject Note(GameObject paper, string key)
    {
        if (paper == null) return null;
        var (title, body) = Notes[key];
        paper.name = "Not_" + key;
        var sc = paper.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 1.7f / Mathf.Max(0.01f, paper.transform.lossyScale.x);
        var note = paper.AddComponent<NoteInteractable>();
        var so = new SerializedObject(note);
        so.FindProperty("title").stringValue = title;
        so.FindProperty("body").stringValue = body;
        so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Font);
        so.ApplyModifiedPropertiesWithoutUndo();
        // kucuk bir isik: notu karanlikta gozden kacmasin diye cok zayif sicak parilti degil; sadece yerinde birakilir
        return paper;
    }

    static void Lootable(GameObject g, LootTableData loot)
    {
        if (g == null || loot == null) return;
        var holder = new GameObject(g.name + "_Yagma"); holder.transform.SetParent(cur, false);
        holder.transform.position = WB(g).center;
        g.transform.SetParent(holder.transform, true);
        var trig = holder.AddComponent<SphereCollider>(); trig.isTrigger = true; trig.radius = 1.6f;
        var lc = holder.AddComponent<LootContainer>();
        var so = new SerializedObject(lc); so.FindProperty("lootTable").objectReferenceValue = loot; so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Guard(int kind, Vector3Int guards, Vector2 ring, float leash)
    {
        var zone = cur.gameObject.AddComponent<EnemyGuardZone>();
        var so = new SerializedObject(zone);
        so.FindProperty("kind").enumValueIndex = System.Array.IndexOf(System.Enum.GetValues(typeof(EnemyGuardKind)).Cast<int>().ToArray(), kind);
        so.FindProperty("guards").vector3IntValue = guards;
        so.FindProperty("spawnRing").vector2Value = ring;
        so.FindProperty("leashRadius").floatValue = leash;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Along(Vector2[] pts, float s, out Vector3 pos, out Vector3 tan)
    {
        float acc = 0;
        for (int i = 1; i < pts.Length; i++)
        {
            float d = Vector2.Distance(pts[i - 1], pts[i]);
            if (acc + d >= s || i == pts.Length - 1)
            {
                var p = Vector2.Lerp(pts[i - 1], pts[i], Mathf.Clamp01((s - acc) / d)); var t = (pts[i] - pts[i - 1]).normalized;
                pos = new Vector3(p.x, 0, p.y); pos.y = H(pos); tan = new Vector3(t.x, 0, t.y); return;
            }
            acc += d;
        }
        pos = Vector3.zero; tan = Vector3.forward;
    }

    static int HideRocks()
    {
        // once onceki calistirmada gizlenenleri geri ac
        int n = 0;
        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t.gameObject.scene.IsValid() && t.name.EndsWith(Hidden)) { Undo.RecordObject(t.gameObject, "kaya"); t.name = t.name.Replace(Hidden, ""); t.gameObject.SetActive(true); }
        var roots = new HashSet<GameObject>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            var root = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject) ?? r.gameObject;
            if (!root.name.ToLowerInvariant().Contains("rock") && !root.name.ToLowerInvariant().Contains("kaya")) continue;
            if (root.GetComponentInParent<Terrain>() != null || root.transform.root.name.StartsWith("Bozulma_")) continue;
            if (root.name.ToLowerInvariant().Contains("mountain")) continue;
            roots.Add(root);
        }
        foreach (var root in roots)
        {
            var p = root.transform.position;
            foreach (var (_, at, clear) in Spots)
            {
                float r = clear;
                if ((new Vector2(p.x, p.z) - at).sqrMagnitude < r * r)
                { Undo.RecordObject(root, "kaya"); root.name += Hidden; root.SetActive(false); n++; break; }
            }
        }
        return n;
    }

    static void FixMagenta(GameObject go, string matName, string tex)
    {
        if (go == null) return;
        string path = $"{Art}/Materials/{matName}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", new Color(0.75f, 0.7f, 0.66f));
        m.SetFloat("_Metallic", 0.55f); m.SetFloat("_Smoothness", 0.25f); m.SetTextureScale("_BaseMap", new Vector2(2f, 2f)); EditorUtility.SetDirty(m);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++) if (ms[i] == null || !ms[i].shader.name.StartsWith("Universal") && !ms[i].shader.name.StartsWith("Shader Graphs")) ms[i] = m;
            r.sharedMaterials = ms;
        }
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

    // ================================================================== parcalar
    static readonly Dictionary<string, GameObject> fbxParts = new();
    static GameObject paperPrefab;
    static GameObject Clipboard() => P(CP + "CP_Clipboard.prefab");
    static GameObject Paper0() => paperPrefab;
    static GameObject P(string fbx, string child) => fbxParts.TryGetValue(child, out var g) ? g : null;

    static void BuildParts()
    {
        foreach (var d in new[] { PrefabDir, Art + "/Materials" })
            if (!AssetDatabase.IsValidFolder(d)) AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(d).Replace('\\', '/'), System.IO.Path.GetFileName(d));
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        Material M(string n, string tex, float smooth = 0.1f)
        {
            string path = $"{Art}/Materials/{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = lit; m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            if (tex != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
            EditorUtility.SetDirty(m); return m;
        }
        string T(string n) => $"{Art}/Textures/{n}.png";
        var mats = new Dictionary<string, Material>
        {
            ["M_POI_Ahsap"] = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Models/Environment/Roads/Materials/M_YolAhsap.mat") ?? M("M_POI_Ahsap", "Assets/_Project/Art/Models/Environment/Roads/Textures/T_RoadWood_BaseMap.png"),
            ["M_POI_Cuval"] = M("M_POI_Cuval", T("T_Cuval_BaseMap")), ["M_POI_Kumas"] = M("M_POI_Kumas", T("T_Kumas_BaseMap")),
            ["M_POI_Kanvas"] = M("M_POI_Kanvas", T("T_Kanvas_BaseMap")), ["M_POI_Kul"] = M("M_POI_Kul", T("T_Kul_BaseMap")),
            ["M_POI_Komur"] = M("M_POI_Komur", T("T_Komur_BaseMap")), ["M_POI_Tas"] = M("M_POI_Tas", null), ["M_POI_Ip"] = M("M_POI_Ip", null),
        };
        mats["M_POI_Tas"].SetColor("_BaseColor", new Color(0.2f, 0.2f, 0.19f)); mats["M_POI_Ip"].SetColor("_BaseColor", new Color(0.33f, 0.28f, 0.19f));
        // kanvas iki yuzlu gorunsun (cadirin ici)
        mats["M_POI_Kanvas"].SetFloat("_Cull", 0f); mats["M_POI_Kanvas"].doubleSidedGI = true;
        var paperMat = M("M_POI_Kagit", T("T_Kagit_BaseMap"), 0.05f); paperMat.SetFloat("_Cull", 0f);

        string fbx = Art + "/POI.fbx";
        var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
        if (mi == null) { Debug.LogError("[Kesif] POI.fbx yok."); return; }
        mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
        mi.importCameras = false; mi.importLights = false; mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        foreach (var kv in mats) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        mi.SaveAndReimport();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        fbxParts.Clear();
        foreach (Transform child in model.transform)
        {
            var go = new GameObject(child.name.Replace("POI_", "Kesif_"));
            var vis = new GameObject("Mesh"); vis.transform.SetParent(go.transform, false);
            vis.transform.localRotation = child.localRotation; vis.transform.localScale = child.localScale;
            vis.AddComponent<MeshFilter>().sharedMesh = child.GetComponent<MeshFilter>().sharedMesh;
            vis.AddComponent<MeshRenderer>().sharedMaterials = child.GetComponent<MeshRenderer>().sharedMaterials;
            fbxParts[child.name] = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{go.name}.prefab");
            Object.DestroyImmediate(go);
        }
        // not kagidi: hafif kivrik ince bir yaprak
        {
            string mp = $"{Art}/Materials/Mesh_Kagit.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(mp); bool create = mesh == null; if (create) mesh = new Mesh();
            mesh.Clear(); mesh.name = "Kagit";
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            const int nx = 4, nz = 6; float w = 0.21f, h = 0.297f;
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++)
            {
                float u = i / (float)nx, t = j / (float)nz;
                v.Add(new Vector3((u - 0.5f) * w, 0.004f + Mathf.Sin(t * Mathf.PI) * 0.006f + (u - 0.5f) * (u - 0.5f) * 0.03f + (t > 0.85f ? (t - 0.85f) * 0.12f : 0f), (t - 0.5f) * h));
                uv.Add(new Vector2(u, t));
            }
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) { int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1; tri.AddRange(new[] { a, c, b, b, c, d }); }
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, mp); else EditorUtility.SetDirty(mesh);
            var go = new GameObject("Kesif_NotKagidi");
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = paperMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            paperPrefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/Kesif_NotKagidi.prefab"); Object.DestroyImmediate(go);
        }
        AssetDatabase.SaveAssets();
    }

    // ================================================================== onizleme
    [MenuItem("Bozulma/Dunya/Kesif Onizleme")]
    static void Preview()
    {
        var t = Terrain.activeTerrain; float Hh(Vector3 p) => t.SampleHeight(p) + t.transform.position.y;
        var shots = new (string n, Vector2 at, Vector3 off, float lookY)[]
        {
            ("1_Avci", Spots[0].at, new Vector3(14f, 3f, -14f), 2.5f), ("2_Konvoy", Spots[1].at, new Vector3(-24f, 5f, 6f), 1f),
            ("3_Kamp", Spots[2].at, new Vector3(7f, 2.2f, -7f), 0.6f), ("4_Kule", Spots[3].at, new Vector3(-10f, 2.5f, -12f), 3.5f),
            ("5_Tarla", Spots[4].at, new Vector3(-6f, 2.5f, -24f), 1.2f), ("6_Telsiz", Spots[5].at, new Vector3(22f, 4f, -22f), 8f),
        };
        foreach (var (n, at, off, ly) in shots)
        {
            var c = new Vector3(at.x, 0, at.y); c.y = Hh(c);
            var from = c + off; from.y = Hh(from) + off.y;
            var go = new GameObject("OnizlemeKamerasi") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = 60f; cam.farClipPlane = 1000f; cam.nearClipPlane = 0.05f;
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
            go.transform.position = from; go.transform.LookAt(c + Vector3.up * ly);
            var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes($"Temp/Kesif_{n}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
        Debug.Log("[Kesif] Onizleme Temp/Kesif_*.png");
    }
}
