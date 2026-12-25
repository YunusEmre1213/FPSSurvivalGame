using System.Collections.Generic;
using UnityEngine;

namespace Project.Gameplay
{
    /// <summary>
    /// Yere dusen kan lekeleri: olen dusmanin altinda gollenme, yarali dusmanin arkasinda damla izi.
    /// Zemine yatirilmis yumusak kenarli kucuk dortgenler; en fazla MaxDecals tane tutulur, eskiler solup silinir.
    /// </summary>
    public static class BloodDecals
    {
        private const int MaxDecals = 70;
        private const float Lifetime = 45f;
        private const float FadeTime = 4f;

        private static readonly Queue<GameObject> Live = new Queue<GameObject>();
        private static Mesh _quad;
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
            if (!Physics.Raycast(position + Vector3.up * 0.6f, Vector3.down, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                return;
            // Sadece zemine benzer yuzeylere (duvara yapismasin).
            if (hit.normal.y < 0.6f) return;

            var go = new GameObject("BloodDecal");
            go.transform.SetPositionAndRotation(hit.point + hit.normal * 0.012f,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(Random.onUnitSphere, hit.normal).normalized + hit.normal * 0.0001f, hit.normal)
                * Quaternion.Euler(90f, 0f, 0f));
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = Quad();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.AddComponent<Fader>().Init(Lifetime, FadeTime, grow ? 1.2f : 0f, size);

            Live.Enqueue(go);
            while (Live.Count > MaxDecals)
            {
                var old = Live.Dequeue();
                if (old != null) Object.Destroy(old);
            }
        }

        private static Mesh Quad()
        {
            if (_quad != null) return _quad;
            _quad = new Mesh { name = "BloodQuad" };
            _quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            // Iki yuzlu: hangi yone donerse donsun gorunsun.
            _quad.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
            _quad.RecalculateNormals();
            _quad.RecalculateBounds();
            return _quad;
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
                byte shade = (byte)(200 + 55 * Mathf.Clamp01(r / edge));   // kenar biraz acik: islak kenar hissi
                px[y * size + x] = new Color32(shade, shade, shade, (byte)(alpha * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private class Fader : MonoBehaviour
        {
            private float _age, _life, _fade, _growTime, _size;
            private MeshRenderer _mr;
            private MaterialPropertyBlock _mpb;
            private Color _base;

            public void Init(float life, float fade, float growTime, float size)
            {
                _life = life; _fade = fade; _growTime = growTime; _size = size;
                _mr = GetComponent<MeshRenderer>();
                _mpb = new MaterialPropertyBlock();
                _base = _mr.sharedMaterial.color;
                if (_growTime > 0f) transform.localScale = Vector3.one * (_size * 0.3f);
            }

            private void Update()
            {
                _age += Time.deltaTime;
                if (_growTime > 0f && _age < _growTime)
                {
                    float k = _age / _growTime;
                    transform.localScale = Vector3.one * (_size * Mathf.Lerp(0.3f, 1f, 1f - (1f - k) * (1f - k)));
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
