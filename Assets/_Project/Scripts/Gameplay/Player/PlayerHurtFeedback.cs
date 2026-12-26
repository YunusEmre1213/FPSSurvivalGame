using UnityEngine;
using UnityEngine.UI;
using Project.Core;

namespace Project.Gameplay.Player
{
    /// <summary>
    /// Oyuncu vurulunca hissettirir: ekran kenarlarinda kirmizi parlama, saldirinin geldigi yonu gosteren yay,
    /// kamera sarsintisi, kisa sendeleme, boguk duyma ve vurulma sesi; can azsa kalp atisi.
    /// PlayerHealth Awake'te kendisi ekler, sahnede kurulum gerekmez.
    /// </summary>
    public class PlayerHurtFeedback : MonoBehaviour
    {
        [SerializeField] private float flashMaxAlpha = 0.6f;
        [SerializeField] private float flashDuration = 0.7f;
        [SerializeField] private float indicatorDuration = 1.4f;
        [SerializeField] private float shakeAmplitude = 1.6f;
        [SerializeField] private float hitSlowFactor = 0.55f;
        [Range(0f, 1f)] [SerializeField] private float hurtVolume = 0.7f;
        [Range(0f, 1f)] [SerializeField] private float heartbeatVolume = 0.55f;
        [Tooltip("Can bu oranin altindaysa vurulduktan sonra kalp atisi duyulur.")]
        [Range(0f, 1f)] [SerializeField] private float heartbeatHealthFraction = 0.45f;

        private const int IndicatorCount = 3;

        private Image _flash;
        private float _flashTimer, _flashAlpha;
        private RectTransform[] _indicators;
        private Image[] _indicatorImages;
        private Vector3[] _indicatorSources;
        private float[] _indicatorTimers;
        private int _nextIndicator;

        private FirstPersonController _controller;
        private AudioSource _audio;
        private AudioClip _thud, _gasp, _heartbeat;
        private float _heartbeatTimer;
        private float _heartbeatUntil;

        private AudioLowPassFilter _muffle;
        private float _muffleTimer;
        private const float MuffleDuration = 0.8f;

        private float _maxHealthGuess = 100f;

        private void Awake()
        {
            _controller = GetComponent<FirstPersonController>();
            BuildUi();
            BuildAudio();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerDamagedEvent>(OnDamaged);
            EventBus.Subscribe<PlayerHealthChangedEvent>(OnHealthChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerDamagedEvent>(OnDamaged);
            EventBus.Unsubscribe<PlayerHealthChangedEvent>(OnHealthChanged);
        }

        private void OnHealthChanged(PlayerHealthChangedEvent evt)
        {
            if (evt.MaxHealth > 0f) _maxHealthGuess = evt.MaxHealth;
        }

        private void OnDamaged(PlayerDamagedEvent evt)
        {
            // Aclik/susuzluk her karede azar azar can goturur: bu bir vurulma degil, sadece dusuk canda kalp atisi duyulur.
            if (!evt.HasSource && evt.Amount < 1f) { CheckHeartbeat(evt); return; }

            float severity = Mathf.Clamp01(evt.Amount / 30f);   // 30 hasar = tam siddet

            _flashAlpha = Mathf.Max(_flashAlpha * Mathf.Clamp01(_flashTimer / flashDuration), Mathf.Lerp(0.25f, flashMaxAlpha, severity));
            _flashTimer = flashDuration;

            if (evt.HasSource) ShowIndicator(evt.SourcePosition);

            if (_controller != null)
            {
                _controller.AddShake(shakeAmplitude * Mathf.Lerp(0.6f, 1.4f, severity), 0.35f);
                _controller.ApplyHitSlow(hitSlowFactor);
            }

            _audio.pitch = Random.Range(0.92f, 1.05f);
            _audio.PlayOneShot(_thud, hurtVolume);
            _audio.PlayOneShot(_gasp, hurtVolume * 0.6f);

            EnsureMuffle();
            if (_muffle != null) _muffleTimer = MuffleDuration;
            CheckHeartbeat(evt);
        }

        private void CheckHeartbeat(PlayerDamagedEvent evt)
        {
            float frac = _maxHealthGuess > 0f ? evt.ResultingHealth / _maxHealthGuess : 1f;
            if (evt.ResultingHealth > 0f && frac <= heartbeatHealthFraction)
            {
                _heartbeatUntil = Time.time + 4f;
                if (_heartbeatTimer <= 0f) _heartbeatTimer = 0.25f;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                float k = Mathf.Clamp01(_flashTimer / flashDuration);
                var c = _flash.color; c.a = _flashAlpha * k * k;
                _flash.color = c;
                _flash.enabled = _flashTimer > 0f;
            }

            Transform cam = Camera.main != null ? Camera.main.transform : transform;
            for (int i = 0; i < IndicatorCount; i++)
            {
                if (_indicatorTimers[i] <= 0f) continue;
                _indicatorTimers[i] -= dt;
                Vector3 to = _indicatorSources[i] - cam.position; to.y = 0f;
                Vector3 fwd = cam.forward; fwd.y = 0f;
                float angle = Vector3.SignedAngle(fwd, to, Vector3.up);   // saga pozitif
                _indicators[i].localRotation = Quaternion.Euler(0f, 0f, -angle);
                var c = _indicatorImages[i].color;
                c.a = 0.85f * Mathf.Clamp01(_indicatorTimers[i] / (indicatorDuration * 0.5f));
                _indicatorImages[i].color = c;
                if (_indicatorTimers[i] <= 0f) _indicators[i].gameObject.SetActive(false);
            }

            if (_muffle != null)
            {
                if (_muffleTimer > 0f)
                {
                    _muffleTimer -= dt;
                    float k = 1f - Mathf.Clamp01(_muffleTimer / MuffleDuration);
                    _muffle.cutoffFrequency = Mathf.Lerp(650f, 22000f, k * k * k);
                    _muffle.enabled = true;
                }
                else if (_muffle.enabled)
                {
                    _muffle.cutoffFrequency = 22000f;
                    _muffle.enabled = false;
                }
            }

            if (Time.time < _heartbeatUntil)
            {
                _heartbeatTimer -= Time.deltaTime;
                if (_heartbeatTimer <= 0f)
                {
                    _heartbeatTimer = 0.85f;
                    _audio.PlayOneShot(_heartbeat, heartbeatVolume);
                }
            }
            else _heartbeatTimer = 0f;
        }

        private void ShowIndicator(Vector3 source)
        {
            int i = _nextIndicator; _nextIndicator = (_nextIndicator + 1) % IndicatorCount;
            _indicatorSources[i] = source;
            _indicatorTimers[i] = indicatorDuration;
            _indicators[i].gameObject.SetActive(true);
        }

        private void EnsureMuffle()
        {
            if (_muffle != null) return;
            var listener = FindAnyObjectByType<AudioListener>();
            if (listener == null) return;
            _muffle = listener.GetComponent<AudioLowPassFilter>();
            if (_muffle == null) _muffle = listener.gameObject.AddComponent<AudioLowPassFilter>();
            _muffle.cutoffFrequency = 22000f;
            _muffle.enabled = false;
        }

        // ------------------------------------------------------------------ arayuz

        private void BuildUi()
        {
            var canvasGo = new GameObject("HurtFeedbackCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 35;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var flashGo = new GameObject("HurtFlash", typeof(RectTransform), typeof(Image));
            flashGo.transform.SetParent(canvasGo.transform, false);
            var frt = (RectTransform)flashGo.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
            _flash = flashGo.GetComponent<Image>();
            _flash.sprite = MakeSprite(VignetteTexture(128));
            _flash.color = new Color(0.55f, 0.02f, 0.02f, 0f);
            _flash.raycastTarget = false;
            _flash.enabled = false;

            var arc = MakeSprite(ArcTexture(128, 64));
            _indicators = new RectTransform[IndicatorCount];
            _indicatorImages = new Image[IndicatorCount];
            _indicatorSources = new Vector3[IndicatorCount];
            _indicatorTimers = new float[IndicatorCount];
            for (int i = 0; i < IndicatorCount; i++)
            {
                var pivot = new GameObject("HurtDir" + i, typeof(RectTransform));
                pivot.transform.SetParent(canvasGo.transform, false);
                var prt = (RectTransform)pivot.transform;
                prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
                prt.sizeDelta = Vector2.zero;

                var img = new GameObject("Arc", typeof(RectTransform), typeof(Image));
                img.transform.SetParent(prt, false);
                var irt = (RectTransform)img.transform;
                irt.sizeDelta = new Vector2(260f, 130f);
                irt.anchoredPosition = new Vector2(0f, 230f);   // merkezden yukari: dondurulunca yonu gosterir
                var image = img.GetComponent<Image>();
                image.sprite = arc;
                image.color = new Color(0.75f, 0.05f, 0.04f, 0f);
                image.raycastTarget = false;

                _indicators[i] = prt;
                _indicatorImages[i] = image;
                pivot.SetActive(false);
            }
        }

        private static Sprite MakeSprite(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));

        private static Texture2D VignetteTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HurtVignette" };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx * 0.85f + dy * dy * 1.1f);
                float a = Mathf.Clamp01((r - 0.45f) / 0.75f);
                a = a * a * (3f - 2f * a);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        /// <summary>Alt kenari ice bakan, kenarlari solan hilal.</summary>
        private static Texture2D ArcTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HurtArc" };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f;          // -1..1
                float v = (y + 0.5f) / h;                    // 0 alt, 1 ust
                float r = Mathf.Sqrt(u * u + (v + 0.6f) * (v + 0.6f));   // merkez kutunun altinda
                float band = 1f - Mathf.Abs(r - 1.15f) / 0.16f;
                float side = 1f - Mathf.Abs(u);
                float a = Mathf.Clamp01(band) * Mathf.Clamp01(side * 1.6f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        // ------------------------------------------------------------------ ses

        private void BuildAudio()
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            // Boguk duyma filtresi bu sesleri de kismasin diye dinleyiciden bagimsiz degil; kisa oldugu icin sorun degil.

            float lp = 0f;
            _thud = Synth("HurtThud", 0.25f, (t, n) =>
            {
                lp += (n - lp) * 0.08f;
                return Mathf.Sin(2f * Mathf.PI * (70f - 60f * t) * t) * Mathf.Exp(-t * 16f) * 0.95f + lp * Mathf.Exp(-t * 22f) * 2.4f;
            });

            float bp1 = 0f, bp2 = 0f;
            _gasp = Synth("HurtGasp", 0.32f, (t, n) =>
            {
                // Bant geciren gurultu + hizli giris yavas cikis: kesik nefes.
                bp1 += (n - bp1) * 0.35f; bp2 += (bp1 - bp2) * 0.35f;
                float env = Mathf.Clamp01(t / 0.04f) * Mathf.Exp(-t * 9f);
                return (bp1 - bp2) * env * 3.2f;
            });

            _heartbeat = Synth("Heartbeat", 0.55f, (t, n) =>
            {
                float b1 = Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t * 22f);
                float t2 = t - 0.2f;
                float b2 = t2 > 0f ? Mathf.Sin(2f * Mathf.PI * 46f * t2) * Mathf.Exp(-t2 * 26f) * 0.75f : 0f;
                return (b1 + b2) * 0.95f;
            });
        }

        private static AudioClip Synth(string name, float seconds, System.Func<float, float, float> f)
        {
            const int rate = 44100;
            int count = Mathf.CeilToInt(seconds * rate);
            var data = new float[count];
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float fade = Mathf.Clamp01((seconds - t) / 0.01f);
                data[i] = Mathf.Clamp(f(t, noise) * fade, -1f, 1f);
            }
            var clip = AudioClip.Create(name, count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
