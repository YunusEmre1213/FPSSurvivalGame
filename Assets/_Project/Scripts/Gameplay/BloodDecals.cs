using System.Collections.Generic;
using UnityEngine;

namespace Project.Gameplay
{
    /// <summary>
    /// Yere dusen kan lekeleri: olen dusmanin altinda gollenme, yarali dusmanin arkasinda damla izi.
    /// Zeminin sekline oturan yumusak kenarli kucuk aglar; en fazla MaxDecals tane tutulur, eskiler solup silinir.
    /// </summary>
    public static class BloodDecals
    {
        private const int MaxDecals = 70;
        private const float Lifetime = 45f;
        private const float FadeTime = 4f;

        private static readonly Queue<GameObject> Live = new Queue<GameObject>();
        private static Material _poolMat, _dropMat;

        public static void SpawnPool(Vector3 position, float scale)
        {
            Spawn(position, Random.Range(0.9f, 1.3f) * scale, PoolMaterial(), grow: true);
        }

        public static void SpawnDrop(Vector3 position)
        {
            Spawn(position, Random.Range(0.12f, 0.26f), DropMaterial(), grow: false);
        }

        private static void Spawn(Vector3 position, float size, Material mat, bool grow)
        {
            if (!Ground(position + Vector3.up * 0.6f, 2.8f, float.NaN, out var hit)) return;
            // Sadece zemine benzer yuzeylere (duvara yapismasin).
            if (hit.normal.y < 0.6f) return;

            var go = new GameObject("BloodDecal");
            go.transform.position = hit.point;
            Vector2[] uv;
            go.AddComponent<MeshFilter>().sharedMesh = Conform(hit, size, grow ? 8 : 3, out uv);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.AddComponent<Fader>().Init(Lifetime, FadeTime, grow ? 1.2f : 0f, uv);

            Live.Enqueue(go);
            while (Live.Count > MaxDecals)
            {
                var old = Live.Dequeue();
                if (old != null) Object.Destroy(old);
            }
        }

        private static readonly RaycastHit[] Hits = new RaycastHit[24];

        /// <summary>
        /// Asagidaki sabit zemini bulur. Ceset, dusman, oyuncu ve yerdeki esyalar sayilmaz: leke onlarin ustunde
        /// kalip onlar gidince havada asili gorunmesin.
        /// </summary>
        /// <param name="near">Verilirse bu yukseklige en yakin yuzey, verilmezse (NaN) en ustteki secilir.</param>
        private static bool Ground(Vector3 from, float depth, float near, out RaycastHit best)
        {
            best = default;
            float score = float.MaxValue;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, Hits, depth, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = Hits[i];
                if (h.collider.attachedRigidbody != null || h.collider is CharacterController || h.collider.GetComponentInParent<IDamageable>() != null) continue;
                float s = float.IsNaN(near) ? h.distance : Mathf.Abs(h.point.y - near);
                if (s < score) { score = s; best = h; }
            }
            return score < float.MaxValue;
        }

        /// <summary>Zeminin sekline oturan kucuk ag: her kosesi ayri ayri yere indirilir, bosluga tasan kisim gorunmez.</summary>
        private static Mesh Conform(RaycastHit center, float size, int cells, out Vector2[] uv)
        {
            int w = cells + 1;
            var v = new Vector3[w * w]; uv = new Vector2[w * w]; var c = new Color[w * w]; var t = new int[cells * cells * 6];
            float spin = Random.value * Mathf.PI * 2f, cos = Mathf.Cos(spin), sin = Mathf.Sin(spin);
            Vector3 n = center.normal;
            for (int y = 0, k = 0; y < w; y++)
            for (int x = 0; x < w; x++, k++)
            {
                uv[k] = new Vector2(x / (float)cells, y / (float)cells);
                float a = (uv[k].x - 0.5f) * size, b = (uv[k].y - 0.5f) * size;
                float dx = a * cos - b * sin, dz = a * sin + b * cos;
                float plane = -(n.x * dx + n.z * dz) / n.y;   // merkezdeki egimin devami
                bool ok = Ground(center.point + new Vector3(dx, plane + 0.4f, dz), 0.8f, center.point.y + plane, out var h) && h.normal.y > 0.5f;
                v[k] = ok ? h.point - center.point + h.normal * 0.015f : new Vector3(dx, plane, dz);
                c[k] = ok ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
            for (int y = 0, k = 0; y < cells; y++)
            for (int x = 0; x < cells; x++)
            {
                int i = y * w + x;
                t[k++] = i; t[k++] = i + w; t[k++] = i + 1; t[k++] = i + 1; t[k++] = i + w; t[k++] = i + w + 1;
            }
            var m = new Mesh { name = "BloodDecal", vertices = v, uv = uv, colors = c, triangles = t };
            m.RecalculateBounds();
            return m;
        }

        private static Material PoolMaterial()
        {
            if (_poolMat == null) _poolMat = MakeMaterial("BloodPool", SplatTexture(64, 9, 0.55f, 1234), new Color(0.2f, 0.01f, 0.01f, 0.92f));
            return _poolMat;
        }

        private static Material DropMaterial()
        {
            if (_dropMat == null) _dropMat = MakeMaterial("BloodDrop", SplatTexture(32, 5, 0.45f, 777), new Color(0.24f, 0.015f, 0.01f, 0.9f));
            return _dropMat;
        }

        private static Material MakeMaterial(string name, Texture2D tex, Color color)
        {
            var m = new Material(Shader.Find("Sprites/Default")) { name = name, mainTexture = tex, color = color };
            m.renderQueue = 2990;   // seffaf nesnelerden once, zeminden sonra
            return m;
        }

        /// <summary>Duzensiz kenarli leke: merkezde dolu, kenarda birkac damla cikintisi.</summary>
        private static Texture2D SplatTexture(int size, int lobes, float baseRadius, int seed)
        {
            var rng = new System.Random(seed);
            var lobeAng = new float[lobes]; var lobeAmp = new float[lobes];
            for (int i = 0; i < lobes; i++) { lobeAng[i] = (float)(rng.NextDouble() * Mathf.PI * 2); lobeAmp[i] = 0.08f + (float)rng.NextDouble() * 0.18f; }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "BloodSplat" };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                float edge = baseRadius;
                for (int i = 0; i < lobes; i++)
                {
                    float d = Mathf.DeltaAngle(a * Mathf.Rad2Deg, lobeAng[i] * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    edge += lobeAmp[i] * Mathf.Exp(-d * d * 18f);
                }
                float alpha = Mathf.Clamp01((edge - r) / 0.06f);
                if (x == 0 || y == 0 || x == size - 1 || y == size - 1) alpha = 0f;   // buyurken kenar pikseli uzamasin
                byte shade = (byte)(200 + 55 * Mathf.Clamp01(r / edge));   // kenar biraz acik: islak kenar hissi
                px[y * size + x] = new Color32(shade, shade, shade, (byte)(alpha * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private class Fader : MonoBehaviour
        {
            private float _age, _life, _fade, _growTime;
            private Mesh _mesh;
            private Vector2[] _uv, _scaled;
            private MeshRenderer _mr;
            private MaterialPropertyBlock _mpb;
            private Color _base;

            public void Init(float life, float fade, float growTime, Vector2[] uv)
            {
                _life = life; _fade = fade; _growTime = growTime; _uv = uv; _scaled = new Vector2[uv.Length];
                _mesh = GetComponent<MeshFilter>().sharedMesh;
                _mr = GetComponent<MeshRenderer>();
                _mpb = new MaterialPropertyBlock();
                _base = _mr.sharedMaterial.color;
                if (_growTime > 0f) Grow(0.3f);
            }

            // Ag yere oturdugu icin olceklenmez; doku ortadan disari dogru buyur.
            private void Grow(float k)
            {
                Vector2 half = new Vector2(0.5f, 0.5f);
                for (int i = 0; i < _uv.Length; i++) _scaled[i] = half + (_uv[i] - half) / k;
                _mesh.uv = _scaled;
            }

            private void OnDestroy()
            {
                if (_mesh != null) Destroy(_mesh);
            }

            private void Update()
            {
                _age += Time.deltaTime;
                if (_growTime > 0f)
                {
                    float k = Mathf.Clamp01(_age / _growTime);
                    if (k >= 1f) _growTime = 0f;
                    Grow(Mathf.Lerp(0.3f, 1f, 1f - (1f - k) * (1f - k)));
                }
                float left = _life - _age;
                if (left < _fade)
                {
                    var c = _base; c.a *= Mathf.Clamp01(left / _fade);
                    _mpb.SetColor("_Color", c);
                    _mr.SetPropertyBlock(_mpb);
                }
                if (left <= 0f) Destroy(gameObject);
            }
        }
    }
}
