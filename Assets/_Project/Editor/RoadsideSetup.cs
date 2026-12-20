// Bozulma - yol kenari: elektrik hatti (egik/devrik direkler, sarkan ve kopmus teller), kavsak tabelalari,
// terk edilmis arabalar, yol barikati. Menu: Bozulma/Dunya/4 Yol Kenari
// Her calistirmada "Bozulma_YolKenari" bastan kurulur; dagilim sabit tohumdan gelir.
// Not: bundan sonra "3 Orman ve Aciklik" calistirilirsa agaclar bu esyalarin cevresinden de cekilir.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoadsideSetup
{
    const string Art = "Assets/_Project/Art/Models/Environment/Roads";
    const string Fbx = Art + "/Roads.fbx";
    const string PrefabDir = "Assets/_Project/Prefabs/Environment/Roads";
    const string RootName = "Bozulma_YolKenari";
    const string CarDir = "Assets/_ThirdParty/OlegWER/RustyCarsFree/Prefabs";
    const string BarricadeDir = "Assets/_ThirdParty/Wooden Barricades/Prefabs";

    enum Sign { Kilise, Mezarlik, Koy, Gol, KN7, Kamp, Tehlike, Girmeyin }

    // kavsak tabelalari: konum, oklar (hangi yazi, hangi noktayi gostersin)
    static readonly (Vector2 at, (Sign s, Vector2 aim)[] arrows)[] Junctions =
    {
        (new Vector2(17f, 64f), new[] { (Sign.Kilise, new Vector2(-28f, 102f)), (Sign.Gol, new Vector2(47f, 128f)), (Sign.Kamp, new Vector2(0f, 5f)) }),
        (new Vector2(-112f, 160f), new[] { (Sign.Kilise, new Vector2(-196f, 192f)), (Sign.Mezarlik, new Vector2(-140f, 102f)), (Sign.Kamp, new Vector2(-28f, 102f)) }),
        (new Vector2(-110f, -88f), new[] { (Sign.Mezarlik, new Vector2(-119f, -110f)), (Sign.Koy, new Vector2(-20f, -166f)), (Sign.Kilise, new Vector2(-142f, -48f)) }),
        (new Vector2(40f, 34f), new[] { (Sign.KN7, new Vector2(142f, 94f)), (Sign.Tehlike, new Vector2(284f, 188f)) }),
        (new Vector2(226f, 162f), new[] { (Sign.Girmeyin, new Vector2(284f, 188f)) }),
    };

    // terk edilmis arabalar: yol, yol boyunca metre, yan kayma (+ sol), yola gore aci, araba no
    static readonly (int road, float s, float side, float yaw, int car)[] Cars =
    {
        (0, 120f, -3.2f, 12f, 0),
        (0, 215f, 4.5f, 58f, 3),      // yoldan cikip agaclara dalmis
        (1, 150f, 3.0f, -8f, 1),
        (2, 95f, -3.4f, 168f, 4),
        (2, 262f, 0.8f, 74f, 2),      // barikatta yolu kesmis
    };
    const int BlockRoad = 2; const float BlockS = 255f;   // guney yolu barikati

    [MenuItem("Bozulma/Dunya/4 Yol Kenari")]
    static void Build()
    {
        var terrain = Terrain.activeTerrain; if (terrain == null) { Debug.LogError("[Yol] Terrain yok."); return; }
        RoadNetwork.Reset(); RoadNetwork.Build();
        var parts = BuildPrefabs(); if (parts == null) return;
        float H(Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

        var old = GameObject.Find(RootName); if (old != null) Undo.DestroyObjectImmediate(old);
        var root = new GameObject(RootName); Undo.RegisterCreatedObjectUndo(root, "Yol kenari");
        var rng = new System.Random(911);

        // ---------------- elektrik hatti
        int poles = 0, fallen = 0, leaning = 0, ri = 0;
        foreach (var road in RoadNetwork.Roads)
        {
            ri++;
            if (!road.powerLine) continue;
            var line = new GameObject("ElektrikHatti_" + road.name.Replace(" ", "")); line.transform.SetParent(root.transform, false);
            var list = new List<(Transform t, bool down)>();
            for (float s = 14f; s < road.length - 14f; s += 34f + (float)rng.NextDouble() * 8f)
            {
                Sample(road, s, out var c, out var tan);
                var side = new Vector3(-tan.z, 0f, tan.x);           // sol
                var pos = c + side * 4.1f; pos.y = H(pos) - 0.05f;
                var pole = (GameObject)PrefabUtility.InstantiatePrefab(parts.pole, line.transform);
                // kol yola dik dursun: modelin kol ekseni yerel X ise yaw = yol yonu
                var yaw = Quaternion.LookRotation(tan, Vector3.up) * Quaternion.Euler(0f, parts.armAlongX ? 0f : 90f, 0f);
                double roll = rng.NextDouble();
                bool down = list.Count > 0 && s < road.length - 60f && roll < 0.12;
                if (down)
                {
                    // yoldan disari dogru devrilmis, yarisi gomulu degil, yerde yatiyor
                    pole.transform.SetPositionAndRotation(pos + Vector3.up * 0.15f, Quaternion.AngleAxis(-86f, tan) * yaw);
                    fallen++;
                }
                else
                {
                    float tilt = roll < 0.32 ? Mathf.Lerp(7f, 17f, (float)rng.NextDouble()) : Mathf.Lerp(0f, 3f, (float)rng.NextDouble());
                    // yola dogru/disa (yol ekseni etrafinda) ya da yol boyunca (yan eksen etrafinda) egilir
                    var axis = rng.NextDouble() < 0.6 ? tan : side;
                    if (rng.NextDouble() < 0.5) axis = -axis;
                    pole.transform.SetPositionAndRotation(pos, Quaternion.AngleAxis(tilt, axis.normalized) * yaw);
                    if (tilt > 6f) leaning++;
                }
                list.Add((pole.transform, down));
                poles++;
            }
            // teller
            var wires = new List<(Vector3 a, Vector3 b, float sag, bool toGround)>();
            for (int i = 0; i + 1 < list.Count; i++)
            {
                var (ta, da) = list[i]; var (tb, db) = list[i + 1];
                if (da && db) continue;
                var A = parts.attach.Select(p => ta.TransformPoint(p)).ToArray();
                var B = parts.attach.Select(p => tb.TransformPoint(p)).ToArray();
                for (int k = 0; k < A.Length; k++)
                {
                    if (!da && !db) wires.Add((A[k], B[k], 0.45f + Vector3.Distance(A[k], B[k]) * 0.012f, false));
                    else
                    {
                        // kopmus tel: ayakta olan direkten yere sarkar
                        var from = da ? B[k] : A[k]; var baseOther = da ? ta.position : tb.position;
                        var g = Vector3.Lerp(from, baseOther, 0.55f + 0.08f * k); g.y = H(g) + 0.03f;
                        wires.Add((from, g, 1.2f, true));
                    }
                }
            }
            var wireGo = new GameObject("Teller"); wireGo.transform.SetParent(line.transform, false);
            wireGo.AddComponent<MeshFilter>().sharedMesh = WireMesh(wires, $"{Art}/Generated/Teller_{ri}.asset");
            var mr = wireGo.AddComponent<MeshRenderer>(); mr.sharedMaterial = parts.wireMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------------- kavsak tabelalari
        var signs = new GameObject("Tabelalar"); signs.transform.SetParent(root.transform, false);
        foreach (var (at, arrows) in Junctions)
        {
            var p = new Vector3(at.x, 0f, at.y); p.y = H(p) - 0.02f;
            var post = (GameObject)PrefabUtility.InstantiatePrefab(parts.post, signs.transform);
            post.transform.SetPositionAndRotation(p, Quaternion.Euler(Mathf.Lerp(-3f, 3f, (float)rng.NextDouble()), (float)rng.NextDouble() * 360f, Mathf.Lerp(-4f, 4f, (float)rng.NextDouble())));
            float h = 2.15f;
            foreach (var (s, aim) in arrows)
            {
                var dir = new Vector3(aim.x - at.x, 0f, aim.y - at.y).normalized;
                var a = new GameObject("Ok_" + s);
                a.transform.SetParent(post.transform, false);
                a.transform.position = p + Vector3.up * h;
                // modelde ok ucu yerel +X'e bakiyor (eksen donusumu sonrasi parts.arrowTip)
                float ang = Vector3.SignedAngle(parts.arrowTip, dir, Vector3.up);
                a.transform.rotation = Quaternion.AngleAxis(ang, Vector3.up) * parts.arrowRot;
                a.transform.rotation = Quaternion.AngleAxis(Mathf.Lerp(-6f, 6f, (float)rng.NextDouble()), dir) * a.transform.rotation;   // hafif yamuk
                a.AddComponent<MeshFilter>().sharedMesh = parts.arrows[(int)s];
                a.AddComponent<MeshRenderer>().sharedMaterial = parts.signMat;
                h -= 0.24f;
            }
        }

        // ---------------- arabalar
        var carRoot = new GameObject("TerkEdilmisAraclar"); carRoot.transform.SetParent(root.transform, false);
        var carPrefabs = Enumerable.Range(0, 5).Select(i => AssetDatabase.LoadAssetAtPath<GameObject>($"{CarDir}/SM_asset_0{i}.prefab")).ToArray();
        int nCar = 0;
        foreach (var (road, s, sideOff, yawOff, car) in Cars)
        {
            var r = RoadNetwork.Roads[road]; if (s > r.length - 5f || carPrefabs[car] == null) continue;
            Sample(r, s, out var c, out var tan);
            var target = c + new Vector3(-tan.z, 0f, tan.x) * sideOff;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(carPrefabs[car], carRoot.transform);
            go.transform.rotation = Quaternion.LookRotation(tan, Vector3.up) * Quaternion.Euler(Mathf.Lerp(-2f, 2f, (float)rng.NextDouble()), yawOff, Mathf.Lerp(-3f, 3f, (float)rng.NextDouble()));
            Ground(go, target, H, 0.04f);
            nCar++;
        }

        // ---------------- barikat
        {
            var r = RoadNetwork.Roads[BlockRoad];
            if (BlockS < r.length)
            {
                var block = new GameObject("YolBarikati"); block.transform.SetParent(root.transform, false);
                Sample(r, BlockS, out var c, out var tan);
                var side = new Vector3(-tan.z, 0f, tan.x);
                var b1 = AssetDatabase.LoadAssetAtPath<GameObject>($"{BarricadeDir}/Barricade_01.prefab");
                var b2 = AssetDatabase.LoadAssetAtPath<GameObject>($"{BarricadeDir}/Barricade_02.prefab");
                var spots = new (GameObject g, float side, float along, float yaw)[] { (b1, -1.6f, 0f, 90f), (b2, 2.4f, -1.2f, 96f), (b1, 3.9f, 1.4f, 60f), (b2, -4.4f, -2f, 120f) };
                foreach (var (g, so, al, yw) in spots)
                {
                    if (g == null) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(g, block.transform);
                    go.transform.rotation = Quaternion.LookRotation(tan, Vector3.up) * Quaternion.Euler(0f, yw, 0f);
                    Ground(go, c + side * so + tan * al, H, 0.03f);
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        Debug.Log($"[Yol] Yol kenari kuruldu: {poles} direk ({leaning} egik, {fallen} devrik), {Junctions.Length} tabela, {nCar} araba, 1 barikat. " +
                  $"Yollar: {string.Join(", ", RoadNetwork.Roads.Select(x => $"{x.name} {x.length:0} m"))}");
    }

    [MenuItem("Bozulma/Dunya/Yol Onizleme")]
    static void Preview()
    {
        var t = Terrain.activeTerrain; RoadNetwork.Reset(); RoadNetwork.Build();
        float H(Vector3 p) => t.SampleHeight(p) + t.transform.position.y;
        var shots = new List<(string, Vector3, Vector3)>();
        var j = Junctions[0].at; var jp = new Vector3(j.x, 0f, j.y);
        shots.Add(("1_Tabela", jp + new Vector3(-3.5f, 1.7f, -3f), jp + Vector3.up * 1.9f));
        Sample(RoadNetwork.Roads[0], 40f, out var c0, out var t0);
        shots.Add(("2_ElektrikHatti", c0 - t0 * 6f + Vector3.up * 1.7f, c0 + t0 * 60f + Vector3.up * 4f));
        Sample(RoadNetwork.Roads[BlockRoad], BlockS - 22f, out var c1, out var t1);
        shots.Add(("3_Barikat", c1 + Vector3.up * 1.7f, c1 + t1 * 22f + Vector3.up * 1f));
        Sample(RoadNetwork.Roads[1], 120f, out var c2, out var t2);
        shots.Add(("4_MezarlikYolu", c2 + Vector3.up * 1.7f, c2 + t2 * 40f + Vector3.up * 1.2f));
        Sample(RoadNetwork.Roads[0], 200f, out var c3, out var t3);
        shots.Add(("5_Ustten", c3 + new Vector3(-t3.z, 0, t3.x) * 30f + Vector3.up * 28f, c3 + t3 * 15f));
        foreach (var (n, from, to) in shots)
        {
            var go = new GameObject("OnizlemeKamerasi") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = 60f; cam.farClipPlane = 1000f; cam.nearClipPlane = 0.05f;
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
            Vector3 a = from; a.y += H(from); Vector3 b = to; b.y += H(to);
            go.transform.position = a; go.transform.LookAt(b);
            var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply(); RenderTexture.active = null;
            System.IO.File.WriteAllBytes($"Temp/Yol_{n}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
        Debug.Log("[Yol] Onizleme Temp/Yol_*.png");
    }

    // ================================================================== yardimcilar

    static void Sample(RoadNetwork.Road r, float s, out Vector3 pos, out Vector3 tan)
    {
        float acc = 0f;
        for (int i = 1; i < r.samples.Count; i++)
        {
            float d = Vector3.Distance(r.samples[i - 1], r.samples[i]);
            if (acc + d >= s || i == r.samples.Count - 1)
            {
                float t = d > 0 ? Mathf.Clamp01((s - acc) / d) : 0f;
                pos = Vector3.Lerp(r.samples[i - 1], r.samples[i], t);
                int j0 = Mathf.Max(0, i - 3), j1 = Mathf.Min(r.samples.Count - 1, i + 2);
                tan = (r.samples[j1] - r.samples[j0]); tan.y = 0f; tan.Normalize();
                return;
            }
            acc += d;
        }
        pos = r.samples[0]; tan = Vector3.forward;
    }

    /// <summary>Ucuncu parti prefab pivotlari kayik olabilir: modelin ortasini hedefe getir, tabanini yere oturt.</summary>
    static void Ground(GameObject go, Vector3 target, System.Func<Vector3, float> H, float sink)
    {
        go.transform.position = target;
        var b = WB(go);
        go.transform.position += new Vector3(target.x - b.center.x, 0f, target.z - b.center.z);
        b = WB(go);
        // dort kosenin en yuksek zemini: arac yamaca gomulmesin
        float g = Mathf.Max(H(new Vector3(b.min.x, 0, b.min.z)), H(new Vector3(b.max.x, 0, b.max.z)), H(new Vector3(b.min.x, 0, b.max.z)), H(new Vector3(b.max.x, 0, b.min.z)), H(b.center));
        go.transform.position += Vector3.up * (g - b.min.y - sink);
    }

    static Bounds WB(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    class Parts
    {
        public GameObject pole, post; public Mesh[] arrows; public Material signMat, wireMat;
        public Vector3[] attach; public bool armAlongX; public Vector3 arrowTip; public Quaternion arrowRot = Quaternion.identity;
    }

    static Parts BuildPrefabs()
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
        if (mi == null) { Debug.LogError("[Yol] Roads.fbx yok."); return null; }
        foreach (var d in new[] { PrefabDir, Art + "/Materials", Art + "/Generated" })
            if (!AssetDatabase.IsValidFolder(d)) AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(d).Replace('\\', '/'), System.IO.Path.GetFileName(d));
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        Material M(string n, Color col, float smooth, float metal, string tex = null)
        {
            string path = $"{Art}/Materials/{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = lit; m.SetColor("_BaseColor", col); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); m.SetFloat("_SmoothnessTextureChannel", 0f);
            if (tex != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/{tex}.png"));
            EditorUtility.SetDirty(m); return m;
        }
        var wood = M("M_YolAhsap", new Color(0.85f, 0.83f, 0.8f), 0.1f, 0f, "T_RoadWood_BaseMap");
        var ins = M("M_Izolator", new Color(0.5f, 0.45f, 0.38f), 0.55f, 0f);
        var metal = M("M_DirekMetal", new Color(0.13f, 0.12f, 0.11f), 0.35f, 0.7f);
        var sign = M("M_TabelaAtlas", new Color(0.86f, 0.84f, 0.8f), 0.08f, 0f, "T_SignAtlas_BaseMap");
        var wire = M("M_Tel", new Color(0.05f, 0.05f, 0.05f), 0.3f, 0.6f);
        mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true; mi.isReadable = true;
        mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None; mi.importCameras = false; mi.importLights = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        void Remap(string n, Material m) => mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), m);
        Remap("M_RoadWood", wood); Remap("M_Insulator", ins); Remap("M_PoleMetal", metal); Remap("M_SignAtlas", sign);
        mi.SaveAndReimport();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var parts = new Parts { signMat = sign, wireMat = wire, arrows = new Mesh[8] };

        GameObject Piece(string src, string dst, System.Action<GameObject, MeshFilter> extra)
        {
            var child = model.transform.Find(src);
            var go = new GameObject(dst);
            var vis = new GameObject("Mesh"); vis.transform.SetParent(go.transform, false);
            vis.transform.localRotation = child.localRotation; vis.transform.localScale = child.localScale;
            var mf = vis.AddComponent<MeshFilter>(); mf.sharedMesh = child.GetComponent<MeshFilter>().sharedMesh;
            vis.AddComponent<MeshRenderer>().sharedMaterials = child.GetComponent<MeshRenderer>().sharedMaterials;
            extra(go, mf);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{dst}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        parts.pole = Piece("RD_Pole", "Yol_ElektrikDiregi", (go, mf) =>
        {
            var mesh = mf.sharedMesh; var b = mesh.bounds;
            parts.armAlongX = b.size.x >= b.size.z;
            var col = go.AddComponent<CapsuleCollider>(); col.direction = 1; col.radius = 0.17f; col.height = b.size.y; col.center = new Vector3(0f, b.center.y, 0f);
            // tel baglanti noktalari: izolator alt-agindaki tepe noktalar, kol ekseni boyunca 3 kume
            var mats = mf.GetComponent<MeshRenderer>().sharedMaterials;
            int sub = System.Array.FindIndex(mats, m => m != null && m.name.Contains("Izolator"));
            var verts = mesh.vertices; var pts = new List<Vector3>();
            if (sub >= 0) foreach (var i in mesh.GetIndices(sub)) pts.Add(mf.transform.localRotation * Vector3.Scale(verts[i], mf.transform.localScale));
            var groups = pts.GroupBy(p => Mathf.Round((parts.armAlongX ? p.x : p.z) / 0.25f)).OrderBy(g => g.Key)
                            .Select(g => { var top = g.Max(p => p.y); var avg = g.Aggregate(Vector3.zero, (a, p) => a + p) / g.Count(); return new Vector3(avg.x, top, avg.z); }).ToArray();
            parts.attach = groups.Length >= 2 ? groups : new[] { new Vector3(-1f, 8.2f, 0f), new Vector3(1f, 8.2f, 0f) };
        });
        parts.post = Piece("RD_SignPost", "Yol_TabelaDiregi", (go, mf) =>
        {
            var col = go.AddComponent<BoxCollider>(); var b = mf.sharedMesh.bounds; col.center = b.center; col.size = b.size;
        });
        for (int i = 0; i < 8; i++)
        {
            var child = model.transform.Find($"RD_Arrow_{i}");
            if (child != null) parts.arrows[i] = child.GetComponent<MeshFilter>().sharedMesh;
        }
        // ok ucu yonu: mesh sinirlarinin uzun ekseni, merkezin isaretine gore
        var ab = parts.arrows[0].bounds;
        parts.arrowTip = ab.size.x >= ab.size.z ? new Vector3(Mathf.Sign(ab.center.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(ab.center.z));
        var arrowRot = model.transform.Find("RD_Arrow_0").localRotation;
        parts.arrowTip = arrowRot * parts.arrowTip; parts.arrowRot = arrowRot;
        AssetDatabase.SaveAssets();
        return parts;
    }

    static Mesh WireMesh(List<(Vector3 a, Vector3 b, float sag, bool toGround)> wires, string path)
    {
        var v = new List<Vector3>(); var tri = new List<int>(); var n = new List<Vector3>();
        const int Seg = 14, Sides = 4; const float R = 0.016f;
        foreach (var (a, b, sag, toGround) in wires)
        {
            var pts = new Vector3[Seg + 1];
            for (int i = 0; i <= Seg; i++)
            {
                float t = i / (float)Seg;
                var p = Vector3.Lerp(a, b, t);
                p.y -= toGround ? sag * Mathf.Sin(t * Mathf.PI) * (1f - t) * 1.6f : sag * 4f * t * (1f - t);
                pts[i] = p;
            }
            int baseIdx = v.Count;
            for (int i = 0; i <= Seg; i++)
            {
                var tan = (pts[Mathf.Min(i + 1, Seg)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                var s1 = Vector3.Cross(tan, Vector3.up).normalized; if (s1.sqrMagnitude < 0.01f) s1 = Vector3.right;
                var s2 = Vector3.Cross(tan, s1);
                for (int k = 0; k < Sides; k++)
                {
                    float ang = k / (float)Sides * Mathf.PI * 2f;
                    var dir = s1 * Mathf.Cos(ang) + s2 * Mathf.Sin(ang);
                    v.Add(pts[i] + dir * R); n.Add(dir);
                }
            }
            for (int i = 0; i < Seg; i++)
                for (int k = 0; k < Sides; k++)
                {
                    int a0 = baseIdx + i * Sides + k, a1 = baseIdx + i * Sides + (k + 1) % Sides, b0 = a0 + Sides, b1 = a1 + Sides;
                    tri.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                }
        }
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create = mesh == null;
        if (create) mesh = new Mesh();
        mesh.Clear(); mesh.name = System.IO.Path.GetFileNameWithoutExtension(path);
        mesh.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
        return mesh;
    }
}
