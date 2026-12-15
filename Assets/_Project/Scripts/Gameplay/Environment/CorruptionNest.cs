using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Project.Gameplay.Enemies;

namespace Project.Gameplay.Environment
{
    /// <summary>
    /// Bozulma Yuvasi: Suru'lerin dogdugu ve bekledigi bolge.
    /// - EnemySpawner yuvayi bu kayittan bulur: her fazda yuvanin cevresinde birkac "bekci" Suru tutar
    ///   (gunduz de) ve gece dogan Suru'lerin bir kismini buradan cikarir.
    /// - Kalp atisi: parlayan malzemelerin isiltisi ve yuva isiklari yavasca nabiz gibi atar.
    /// </summary>
    public class CorruptionNest : MonoBehaviour, IEnemyGuardSite
    {
        private static readonly List<CorruptionNest> _all = new List<CorruptionNest>();
        public static IReadOnlyList<CorruptionNest> All => _all;

        [Header("Dogma")]
        [Tooltip("Suru'lerin dogabilecegi halka (yuva merkezinden metre).")]
        [SerializeField] private Vector2 spawnRing = new Vector2(7f, 20f);
        [Tooltip("Bekciler bu yaricapin disina dolasmaz.")]
        [SerializeField] private float leashRadius = 28f;
        [Tooltip("Yuvanin cevresinde tutulacak Suru sayisi: gunduz / alacakaranlik / gece.")]
        [SerializeField] private Vector3Int guards = new Vector3Int(2, 3, 5);
        [Tooltip("Alacakaranlik ve gece harita geneli dogan Suru'lerin ne kadari yuvadan cikar (0-1).")]
        [Range(0f, 1f)] [SerializeField] private float worldSpawnShare = 0.35f;

        [Header("Kalp atisi")]
        [SerializeField] private float beatsPerMinute = 38f;
        [SerializeField] private Renderer[] pulsingRenderers;
        [SerializeField] private Light[] pulsingLights;
        [Tooltip("Parlayan malzemelerin en dusuk / en yuksek isilti carpani.")]
        [SerializeField] private Vector2 emissionRange = new Vector2(0.45f, 1.25f);

        [Header("Atmosfer")]
        [Tooltip("Yuvaya yaklastikca agirligi artan global Volume (renk solmasi, vinyet, gren). Collider gerekmez.")]
        [SerializeField] private Volume atmosphereVolume;
        [Tooltip("Bu mesafenin icinde tam etki, disinda sifir (metre).")]
        [SerializeField] private Vector2 atmosphereFade = new Vector2(12f, 36f);

        private Transform _camera;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock _mpb;
        private readonly List<(Renderer r, int index, Color baseColor)> _emitters = new List<(Renderer, int, Color)>();
        private float[] _lightBase;

        public EnemyGuardKind GuardKind => EnemyGuardKind.Suru;
        public Vector3 Center => transform.position;
        public float LeashRadius => leashRadius;
        public float WorldSpawnShare => worldSpawnShare;

        /// <summary>Faz: 0 gunduz, 1 alacakaranlik, 2 gece.</summary>
        public int GuardTarget(int phase) => phase <= 0 ? guards.x : phase == 1 ? guards.y : guards.z;

        public bool Contains(Vector3 p, float extra)
        {
            Vector3 d = p - Center; d.y = 0f;
            return d.magnitude <= leashRadius + extra;
        }

        /// <summary>Yuva halkasinda NavMesh uzerinde rastgele bir nokta.</summary>
        public bool TryGetSpawnPoint(out Vector3 position)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                Vector3 c = Center + new Vector3(dir.x, 0f, dir.y) * Random.Range(spawnRing.x, spawnRing.y);
                if (NavMesh.SamplePosition(c, out var hit, 4f, NavMesh.AllAreas)) { position = hit.position; return true; }
            }
            position = default;
            return false;
        }

        private void OnEnable() { if (!_all.Contains(this)) _all.Add(this); EnemyGuardSites.Register(this); }
        private void OnDisable() { _all.Remove(this); EnemyGuardSites.Unregister(this); }

        private void Start()
        {
            _mpb = new MaterialPropertyBlock();
            if (pulsingRenderers != null)
                foreach (var r in pulsingRenderers)
                {
                    if (r == null) continue;
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                        if (mats[i] != null && mats[i].IsKeywordEnabled("_EMISSION") && mats[i].HasProperty(EmissionId))
                            _emitters.Add((r, i, mats[i].GetColor(EmissionId)));
                }
            if (pulsingLights != null)
            {
                _lightBase = new float[pulsingLights.Length];
                for (int i = 0; i < pulsingLights.Length; i++) _lightBase[i] = pulsingLights[i] != null ? pulsingLights[i].intensity : 0f;
            }
        }

        private void Update()
        {
            if (atmosphereVolume != null)
            {
                if (_camera == null && Camera.main != null) _camera = Camera.main.transform;
                float d = _camera != null ? Vector3.Distance(_camera.position, Center) : float.MaxValue;
                float w = 1f - Mathf.InverseLerp(atmosphereFade.x, atmosphereFade.y, d);
                atmosphereVolume.weight = w * w * (3f - 2f * w);
                atmosphereVolume.enabled = atmosphereVolume.weight > 0.001f;
            }

            // "lub-dub": iki yakin vurus, sonra uzun bir duraklama.
            float t = Mathf.Repeat(Time.time * beatsPerMinute / 60f, 1f);
            float beat = Pulse(t, 0.0f, 0.09f) + 0.6f * Pulse(t, 0.16f, 0.1f);
            float k = Mathf.Lerp(emissionRange.x, emissionRange.y, Mathf.Clamp01(beat));

            foreach (var (r, index, baseColor) in _emitters)
            {
                if (r == null || !r.isVisible) continue;
                r.GetPropertyBlock(_mpb, index);
                _mpb.SetColor(EmissionId, baseColor * k);
                r.SetPropertyBlock(_mpb, index);
            }
            if (_lightBase != null)
                for (int i = 0; i < pulsingLights.Length; i++)
                    if (pulsingLights[i] != null) pulsingLights[i].intensity = _lightBase[i] * (0.55f + 0.45f * k);
        }

        private static float Pulse(float t, float start, float width)
        {
            float x = (t - start) / width;
            return x < 0f || x > 1f ? 0f : Mathf.Sin(x * Mathf.PI);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.75f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, spawnRing.x);
            Gizmos.DrawWireSphere(transform.position, spawnRing.y);
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, leashRadius);
        }
    }
}
