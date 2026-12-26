using System.Collections.Generic;
using UnityEngine;
using Project.Core;
using Project.Gameplay.Enemies;

namespace Project.Gameplay.Player
{
    public enum StepKind { Crouch, Walk, Sprint }

    /// <summary>
    /// Oyuncunun ayaginin altindaki zemini bulur, ona uygun sesi calar ve dusmanlarin duyacagi gurultuyu yayar.
    /// FirstPersonController kendisi ekler; adimin ne zaman atildigina o karar verir.
    /// </summary>
    public class PlayerFootsteps : MonoBehaviour
    {
        [Header("Ses")]
        [Range(0f, 1f)] [SerializeField] private float crouchVolume = 0.35f;
        [Range(0f, 1f)] [SerializeField] private float walkVolume = 0.8f;
        [Range(0f, 1f)] [SerializeField] private float sprintVolume = 1f;

        [Header("Dusmanlarin duydugu mesafe (metre)")]
        [SerializeField] private float crouchNoise = 1.2f;
        [SerializeField] private float walkNoise = 5f;
        [SerializeField] private float sprintNoise = 14f;
        [SerializeField] private float landNoise = 8f;

        private AudioSource _source;
        private AudioClip[] _fallbackSteps;
        private AudioClip _fallbackJump, _fallbackLand;
        private FootstepLibrary _library;
        private CharacterController _body;
        private AudioClip _last;

        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private readonly Dictionary<Collider, GroundSurface> _colliderCache = new Dictionary<Collider, GroundSurface>();
        private Terrain _terrain;
        private GroundSurface[] _layerSurfaces;

        public GroundSurface CurrentSurface { get; private set; }

        public void Setup(AudioSource source, AudioClip[] steps, AudioClip jump, AudioClip land)
        {
            _source = source; _fallbackSteps = steps; _fallbackJump = jump; _fallbackLand = land;
            _body = GetComponent<CharacterController>();
            _library = UnityEngine.Resources.Load<FootstepLibrary>("FootstepLibrary");
        }

        public void Step(StepKind kind)
        {
            // Suda ses ve sicrama WaterAudioZone'un isi; gurultu yine cikar.
            bool water = WaterAudioZone.IsPlayerInWater;
            var set = Refresh();
            float volume = kind == StepKind.Crouch ? crouchVolume : kind == StepKind.Walk ? walkVolume : sprintVolume;
            if (!water) Play(set != null ? (kind == StepKind.Sprint ? set.run : set.walk) : null, _fallbackSteps, volume, set);

            float radius = kind == StepKind.Crouch ? crouchNoise : kind == StepKind.Walk ? walkNoise : sprintNoise;
            Emit(radius * (water ? 1.3f : Loudness(set)));
        }

        public void Jump()
        {
            var set = Refresh();
            Play(set?.jump, _fallbackJump != null ? new[] { _fallbackJump } : null, walkVolume, set);
        }

        /// <param name="impact">Yere carpma hizi (m/s). Normal ziplama yaklasik 6.</param>
        public void Land(float impact)
        {
            var set = Refresh();
            float force = Mathf.Clamp(impact / 6f, 0.5f, 1.6f);
            Play(set?.land, _fallbackLand != null ? new[] { _fallbackLand } : null, Mathf.Min(1f, 0.85f * force), set);
            Emit(landNoise * force * Loudness(set));
        }

        private static float Loudness(FootstepLibrary.Set set) => set != null ? set.loudness : 1f;

        private void Emit(float radius) => EventBus.Publish(new NoiseEvent(transform.position, radius, true));

        private void Play(AudioClip[] clips, AudioClip[] fallback, float volume, FootstepLibrary.Set set)
        {
            if (_source == null) return;
            if (clips == null || clips.Length == 0) clips = fallback;
            if (clips == null || clips.Length == 0) return;

            // Ayni ses ust uste gelmesin; perde ve siddet hafifce oynasin.
            int i = Random.Range(0, clips.Length);
            if (clips[i] == _last && clips.Length > 1) i = (i + 1) % clips.Length;
            _last = clips[i];
            _source.pitch = Random.Range(0.94f, 1.06f);
            _source.PlayOneShot(clips[i], volume * (set != null ? set.volume : 1f) * Random.Range(0.88f, 1f));
        }

        // ------------------------------------------------------------------ zemin

        private FootstepLibrary.Set Refresh()
        {
            CurrentSurface = Detect();
            return _library != null ? _library.Get(CurrentSurface) : null;
        }

        /// <summary>Ayagin altindaki yuzey: arazide en baskin boya katmani, yapilarda malzeme/obje adi.</summary>
        public GroundSurface Detect()
        {
            float reach = 0.6f + (_body != null ? _body.radius : 0.4f);
            int n = Physics.RaycastNonAlloc(transform.position + Vector3.up * 0.5f, Vector3.down, _hits, 0.5f + reach, ~0, QueryTriggerInteraction.Ignore);
            Collider best = null; float bestDistance = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (_hits[i].distance >= bestDistance || _hits[i].collider.transform.IsChildOf(transform)) continue;
                best = _hits[i].collider; bestDistance = _hits[i].distance;
            }
            if (best == null) return CurrentSurface;
            if (best is TerrainCollider) return FromTerrain(best.GetComponent<Terrain>());

            if (!_colliderCache.TryGetValue(best, out var surface))
            {
                surface = FromCollider(best);
                _colliderCache[best] = surface;
            }
            return surface;
        }

        private GroundSurface FromTerrain(Terrain terrain)
        {
            if (terrain == null) return GroundSurface.Grass;
            var data = terrain.terrainData;
            if (_terrain != terrain || _layerSurfaces == null)
            {
                _terrain = terrain;
                var layers = data.terrainLayers;
                _layerSurfaces = new GroundSurface[layers.Length];
                for (int i = 0; i < layers.Length; i++)
                    _layerSurfaces[i] = FromLayer(layers[i]);
            }

            Vector3 local = transform.position - terrain.transform.position;
            int x = Mathf.Clamp((int)(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
            int z = Mathf.Clamp((int)(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
            var weights = data.GetAlphamaps(x, z, 1, 1);
            // Ayni yuzeye giden katmanlar (uc ayri cim gibi) birlikte sayilsin.
            var totals = new float[8];
            int bestIndex = 0;
            for (int i = 0; i < _layerSurfaces.Length && i < weights.GetLength(2); i++)
            {
                int s = (int)_layerSurfaces[i];
                totals[s] += weights[0, 0, i];
                if (totals[s] > totals[bestIndex]) bestIndex = s;
            }
            return (GroundSurface)bestIndex;
        }

        /// <summary>Katmanin adi bir sey soylemiyorsa ("NewLayer") dokusunun adina bakilir.</summary>
        public static GroundSurface FromLayer(TerrainLayer layer)
        {
            if (layer == null) return GroundSurface.Grass;
            var byTexture = layer.diffuseTexture != null ? FromName(layer.diffuseTexture.name, GroundSurface.Grass) : GroundSurface.Grass;
            return FromName(layer.name, byTexture);
        }

        private static GroundSurface FromCollider(Collider c)
        {
            string names = c.name + " " + (c.transform.parent != null ? c.transform.parent.name : "");
            var r = c.GetComponent<Renderer>();
            if (r == null) r = c.GetComponentInChildren<Renderer>();
            if (r != null) foreach (var m in r.sharedMaterials) if (m != null) names += " " + m.name;
            return FromName(names, GroundSurface.Rock);
        }

        public static GroundSurface FromName(string name, GroundSurface fallback)
        {
            string n = name.ToLowerInvariant();
            bool Has(params string[] keys) { foreach (var k in keys) if (n.Contains(k)) return true; return false; }

            if (Has("iczemin", "wood", "plank", "tahta", "ahsap", "cabin", "barn", "pallet", "watchtower")) return GroundSurface.Wood;
            if (Has("metal", "container", "steel", "rust", "truck", "barrel")) return GroundSurface.Metal;
            if (Has("orman", "leaf", "leaves", "forest", "ground03")) return GroundSurface.Leaves;
            if (Has("camur", "mud", "bozulma", "swamp")) return GroundSurface.Mud;
            if (Has("gravel", "cakil", "pebble")) return GroundSurface.Gravel;
            if (Has("cimen", "grass")) return GroundSurface.Grass;
            if (Has("dirt", "toprak", "soil", "ground", "sand")) return GroundSurface.Dirt;
            if (Has("rock", "stone", "concrete", "beton", "brick", "asphalt", "road", "cliff")) return GroundSurface.Rock;
            return fallback;
        }
    }
}
