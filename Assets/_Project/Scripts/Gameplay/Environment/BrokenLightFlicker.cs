using UnityEngine;

namespace Project.Gameplay.Environment
{
    /// <summary>Arizali lamba: cogunlukla yanar, arada kisa kesintiler ve titreme patlamalari yapar, bazen uzun sure soner.</summary>
    [RequireComponent(typeof(Light))]
    public class BrokenLightFlicker : MonoBehaviour
    {
        [SerializeField] private float baseIntensity = 5f;
        [Tooltip("Iki ariza arasindaki sure (saniye).")]
        [SerializeField] private Vector2 calmDuration = new Vector2(1.5f, 7f);
        [Tooltip("Titreme patlamasi suresi (saniye).")]
        [SerializeField] private Vector2 burstDuration = new Vector2(0.2f, 1.4f);
        [Range(0f, 1f)] [SerializeField] private float longOutageChance = 0.15f;
        [Tooltip("Lambanin kendi isikli malzemesi (opsiyonel) - isikla birlikte soner.")]
        [SerializeField] private Renderer bulbRenderer;

        private Light _light;
        private float _timer, _burstEnd;
        private bool _out;
        private MaterialPropertyBlock _mpb;
        private Color _bulbColor;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _light = GetComponent<Light>();
            _timer = Random.Range(calmDuration.x, calmDuration.y);
            if (bulbRenderer != null)
            {
                _mpb = new MaterialPropertyBlock();
                // Rendererin birden cok malzemesi olabilir: isik veren (en parlak emisyonlu) olani esas al.
                _bulbColor = Color.black;
                foreach (var m in bulbRenderer.sharedMaterials)
                {
                    if (m == null || !m.HasProperty(EmissionId) || !m.IsKeywordEnabled("_EMISSION")) continue;
                    var e = m.GetColor(EmissionId);
                    if (e.maxColorComponent > _bulbColor.maxColorComponent) _bulbColor = e;
                }
                if (_bulbColor.maxColorComponent <= 0f) _bulbColor = Color.white;
            }
        }

        private void Update()
        {
            float k;
            if (Time.time < _burstEnd)
            {
                // patlama: hizli acik/kapali
                k = Mathf.PerlinNoise(Time.time * 35f, 0.3f) > 0.5f ? Random.Range(0.6f, 1.1f) : Random.Range(0f, 0.08f);
            }
            else
            {
                _timer -= Time.deltaTime;
                if (_timer <= 0f)
                {
                    if (_out) { _out = false; _timer = Random.Range(calmDuration.x, calmDuration.y); }
                    else if (Random.value < longOutageChance) { _out = true; _timer = Random.Range(2f, 6f); }
                    else { _burstEnd = Time.time + Random.Range(burstDuration.x, burstDuration.y); _timer = Random.Range(calmDuration.x, calmDuration.y); }
                }
                k = _out ? 0f : 0.92f + 0.08f * Mathf.PerlinNoise(Time.time * 3f, 1.7f);
            }
            _light.intensity = baseIntensity * k;
            if (bulbRenderer != null)
            {
                bulbRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionId, _bulbColor * k);
                bulbRenderer.SetPropertyBlock(_mpb);
            }
        }
    }
}
