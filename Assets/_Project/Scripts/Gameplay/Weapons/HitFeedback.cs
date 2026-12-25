using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Project.Core;

namespace Project.Gameplay.Weapons
{
    /// <summary>
    /// Atis ve isabet geri bildirimi. Sahnede kurulum gerektirmez; WeaponController kendisi ekler.
    /// - Isabet isareti: nisangahta kisa, ince bir carpi. Oldurmede kirmizi ve biraz daha buyuk.
    /// - Sesler: isabet "tik"i, oldurme sesi, vurulan noktada et/yuzey carpma sesi (kodla uretilir, dosya gerekmez).
    /// - Efektler: canlida koyu kan puskurmesi + sis, yuzeyde toz ve kirinti.
    /// - Namlu isigi: atis aninda cevreyi bir an aydinlatan kisa isik.
    /// - Oldurme aninda cok kisa (yaklasik 45 ms) yavaslama; menu/not ekrani zamani durdurduysa dokunmaz.
    /// </summary>
    public class HitFeedback : MonoBehaviour
    {
        [Header("Isabet isareti")]
        [SerializeField] private Color hitColor = new Color(1f, 1f, 1f, 0.85f);
        [SerializeField] private Color killColor = new Color(0.85f, 0.08f, 0.06f, 0.95f);
        [SerializeField] private Color headshotColor = new Color(1f, 0.72f, 0.25f, 0.95f);
        [SerializeField] private float hitMarkerDuration = 0.12f;
        [SerializeField] private float killMarkerDuration = 0.35f;

        [Header("Ses")]
        [Range(0f, 1f)] [SerializeField] private float hitTickVolume = 0.35f;
        [Range(0f, 1f)] [SerializeField] private float killVolume = 0.6f;
        [Range(0f, 1f)] [SerializeField] private float impactVolume = 0.8f;

        [Header("Atis")]
        [Tooltip("Silah sesinin altina eklenen alcak 'gum' ve ormanda yanki.")]
        [Range(0f, 1f)] [SerializeField] private float fireBoomVolume = 0.55f;
        [Range(0f, 1f)] [SerializeField] private float fireTailVolume = 0.4f;
        [Tooltip("Atista gorus acisinin bir an daralmasi (derece).")]
        [SerializeField] private float fovPunch = 2.2f;
        [SerializeField] private float fovRecoverSpeed = 14f;

        [Header("Oldurme yavaslamasi")]
        [SerializeField] private bool hitStopOnKill = true;
        [SerializeField] private float hitStopDuration = 0.045f;
        [SerializeField] private float hitStopTimeScale = 0.05f;

        [Header("Namlu isigi")]
        [SerializeField] private Color muzzleLightColor = new Color(1f, 0.74f, 0.45f);
        [SerializeField] private float muzzleLightIntensity = 7f;
        [SerializeField] private float muzzleLightRange = 7f;
        [SerializeField] private float muzzleLightDuration = 0.05f;

        private RectTransform _markerRoot;
        private Image[] _markerLines;
        private float _markerTimer;
        private float _markerDuration;
        private float _markerScale;
        private Color _markerColor;

        private AudioSource _uiAudio;
        private AudioClip _hitTick, _killSound, _fleshImpact, _surfaceImpact, _headshotTick, _fireBoom, _fireTail;
        private AudioSource _fireAudio;
        private Camera _fovCamera;
        private float _baseFov = -1f;
        private float _fovOffset;

        private ParticleSystem _bloodDrops, _bloodMist, _dust, _debris;

        private Light _muzzleLight;
        private float _muzzleLightTimer;

        private Coroutine _hitStop;

        private void Awake()
        {
            BuildMarker();
            BuildAudio();
            BuildParticles();
            BuildMuzzleLight();
        }

        private void OnDisable()
        {
            if (_hitStop != null) { StopCoroutine(_hitStop); _hitStop = null; RestoreTimeScale(); }
        }

        // ------------------------------------------------------------------ API

        public void OnFire(Transform muzzle) => OnFire(muzzle, null);

        public void OnFire(Transform muzzle, Camera cam)
        {
            if (_fireAudio != null)
            {
                _fireAudio.pitch = Random.Range(0.95f, 1.04f);
                if (_fireBoom != null) _fireAudio.PlayOneShot(_fireBoom, fireBoomVolume);
                if (_fireTail != null) _fireAudio.PlayOneShot(_fireTail, fireTailVolume);
            }
            if (cam != null)
            {
                if (_fovCamera != cam) { _fovCamera = cam; _baseFov = cam.fieldOfView; }
                _fovOffset = -fovPunch;
            }
            if (_muzzleLight == null || muzzle == null) return;
            _muzzleLight.transform.position = muzzle.position + muzzle.forward * 0.08f;
            _muzzleLight.enabled = true;
            _muzzleLight.intensity = muzzleLightIntensity;
            _muzzleLightTimer = muzzleLightDuration;
        }

        /// <param name="flesh">Canliya mi (kan) yoksa yuzeye mi (toz) carpti.</param>
        /// <param name="damaged">Hasar alabilen bir seye mi isabet etti (isabet isareti gosterilir).</param>
        public void OnHit(Vector3 point, Vector3 normal, Vector3 direction, bool flesh, bool damaged, bool killed)
            => OnHit(point, normal, direction, flesh, damaged, killed, false);

        public void OnHit(Vector3 point, Vector3 normal, Vector3 direction, bool flesh, bool damaged, bool killed, bool headshot)
        {
            if (flesh)
            {
                Emit(_bloodDrops, point, Vector3.Lerp(normal, -direction, 0.3f), killed ? 26 : 14);
                Emit(_bloodMist, point, -direction, killed ? 6 : 3);
                // Kursunun cikis tarafina da biraz puskurt: arkadan bakan gozde "icinden gecti" hissi.
                Emit(_bloodDrops, point + direction * 0.15f, direction, killed ? 12 : 5);
                PlayAt(_fleshImpact, point, impactVolume, 0.9f, 1.1f);
                if (headshot)
                {
                    // Kafa: arkaya dogru yogun kan bulutu ve fiskirma, daha tok bir ses.
                    Emit(_bloodMist, point + direction * 0.1f, direction, 12);
                    Emit(_bloodDrops, point + direction * 0.12f, Vector3.Lerp(direction, Vector3.up, 0.25f), 28);
                    PlayAt(_fleshImpact, point, impactVolume, 0.62f, 0.7f);
                }
                // Kursunun arkasindaki zemine kan sicramasi (dusmanin arkasinda iz kalir).
                if (damaged || killed) Project.Gameplay.BloodDecals.SpawnDrop(point + direction * (headshot ? 1.2f : 0.7f));
            }
            else
            {
                Emit(_dust, point, normal, 6);
                Emit(_debris, point, normal, 8);
                PlayAt(_surfaceImpact, point, impactVolume * 0.7f, 0.85f, 1.2f);
            }

            if (damaged)
            {
                ShowMarker(killed, headshot);
                if (headshot) PlayUi(_headshotTick, killVolume * 0.8f, 0.97f, 1.03f);
                if (killed)
                {
                    PlayUi(_killSound, killVolume, 0.95f, 1.05f);
                    if (hitStopOnKill) StartHitStop();
                }
                else if (!headshot)
                {
                    PlayUi(_hitTick, hitTickVolume, 0.92f, 1.08f);
                }
            }
        }

        // ------------------------------------------------------------------ guncelleme

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_markerTimer > 0f)
            {
                _markerTimer -= dt;
                float life = 1f - Mathf.Clamp01(_markerTimer / _markerDuration);   // 0 -> 1
                // Ilk 50 ms'de buyukten yerine oturan "pop", sonra sonme.
                float pop = Mathf.Lerp(1.35f, 1f, Mathf.Clamp01(life * _markerDuration / 0.05f));
                _markerRoot.localScale = Vector3.one * (_markerScale * pop);
                float alpha = life < 0.6f ? 1f : 1f - (life - 0.6f) / 0.4f;
                var c = _markerColor; c.a *= Mathf.Clamp01(alpha);
                foreach (var l in _markerLines) l.color = c;
                if (_markerTimer <= 0f) _markerRoot.gameObject.SetActive(false);
            }

            if (_fovCamera != null && _baseFov > 0f && Mathf.Abs(_fovOffset) > 0.001f)
            {
                _fovOffset = Mathf.Lerp(_fovOffset, 0f, 1f - Mathf.Exp(-fovRecoverSpeed * Time.deltaTime));
                if (Mathf.Abs(_fovOffset) < 0.01f) _fovOffset = 0f;
                _fovCamera.fieldOfView = _baseFov + _fovOffset;
            }

            if (_muzzleLightTimer > 0f)
            {
                _muzzleLightTimer -= Time.deltaTime;
                _muzzleLight.intensity = muzzleLightIntensity * Mathf.Clamp01(_muzzleLightTimer / muzzleLightDuration);
                if (_muzzleLightTimer <= 0f) _muzzleLight.enabled = false;
            }
        }

        // ------------------------------------------------------------------ isabet isareti

        private void BuildMarker()
        {
            var canvasGo = new GameObject("HitMarkerCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = new GameObject("HitMarker", typeof(RectTransform));
            root.transform.SetParent(canvasGo.transform, false);
            _markerRoot = (RectTransform)root.transform;
            _markerRoot.anchorMin = _markerRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _markerRoot.sizeDelta = Vector2.zero;

            _markerLines = new Image[4];
            const float gap = 9f, length = 11f, width = 2.5f;
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject("Line" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_markerRoot, false);
                var rt = (RectTransform)go.transform;
                float angle = 45f + 90f * i;
                Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                rt.sizeDelta = new Vector2(width, length);
                rt.anchoredPosition = dir * (gap + length * 0.5f);
                rt.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);
                var img = go.GetComponent<Image>();
                img.raycastTarget = false;
                _markerLines[i] = img;
            }
            root.SetActive(false);
        }

        private void ShowMarker(bool killed, bool headshot)
        {
            _markerColor = killed ? killColor : (headshot ? headshotColor : hitColor);
            _markerDuration = killed ? killMarkerDuration : (headshot ? 0.22f : hitMarkerDuration);
            _markerScale = killed ? 1.3f : (headshot ? 1.15f : 1f);
            _markerTimer = _markerDuration;
            _markerRoot.gameObject.SetActive(true);
        }

        // ------------------------------------------------------------------ zaman

        private void StartHitStop()
        {
            if (_hitStop != null) return;
            if (UIInputLock.IsLocked || !Mathf.Approximately(Time.timeScale, 1f)) return;
            _hitStop = StartCoroutine(HitStopRoutine());
        }

        private IEnumerator HitStopRoutine()
        {
            Time.timeScale = hitStopTimeScale;
            yield return new WaitForSecondsRealtime(hitStopDuration);
            RestoreTimeScale();
            _hitStop = null;
        }

        private void RestoreTimeScale()
        {
            // Bu arada baska bir sey (duraklatma, not ekrani) zamani degistirdiyse ona dokunma.
            if (Mathf.Approximately(Time.timeScale, hitStopTimeScale)) Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ ses

        private void BuildAudio()
        {
            _uiAudio = gameObject.AddComponent<AudioSource>();
            _uiAudio.playOnAwake = false;
            _uiAudio.spatialBlend = 0f;
            _uiAudio.ignoreListenerPause = false;

            // Atis katmanlari ayri kaynakta: isabet seslerinin perde degisimi yankiyi bozmasin.
            _fireAudio = gameObject.AddComponent<AudioSource>();
            _fireAudio.playOnAwake = false;
            _fireAudio.spatialBlend = 0f;

            _hitTick = Synth("HitTick", 0.07f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * 2600f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 4100f * t) * 0.25f) * Mathf.Exp(-t * 55f)
                + n * Mathf.Exp(-t * 400f) * 0.35f);

            _killSound = Synth("KillConfirm", 0.34f, (t, n) =>
            {
                float thump = Mathf.Sin(2f * Mathf.PI * (115f - 70f * t) * t) * Mathf.Exp(-t * 13f) * 0.9f;
                float tick1 = Mathf.Sin(2f * Mathf.PI * 1750f * t) * Mathf.Exp(-t * 35f) * 0.45f;
                float t2 = t - 0.05f;
                float tick2 = t2 > 0f ? Mathf.Sin(2f * Mathf.PI * 1300f * t2) * Mathf.Exp(-t2 * 30f) * 0.4f : 0f;
                return thump + tick1 + tick2 + n * Mathf.Exp(-t * 120f) * 0.25f;
            });

            _headshotTick = Synth("HeadshotTick", 0.16f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * 3300f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 4950f * t) * 0.3f + Mathf.Sin(2f * Mathf.PI * 6600f * t) * 0.15f)
                * Mathf.Exp(-t * 24f) + n * Mathf.Exp(-t * 300f) * 0.3f);

            float blp = 0f;
            _fireBoom = Synth("FireBoom", 0.22f, (t, n) =>
            {
                blp += (n - blp) * 0.05f;
                return Mathf.Sin(2f * Mathf.PI * (62f - 40f * t) * t) * Mathf.Exp(-t * 15f) * 0.9f + blp * Mathf.Exp(-t * 20f) * 3f;
            });

            float tlp = 0f;
            float[] delays = { 0.05f, 0.23f, 0.48f, 0.82f };
            float[] amps = { 0.6f, 0.45f, 0.28f, 0.16f };
            _fireTail = Synth("FireTail", 1.6f, (t, n) =>
            {
                // Agaclardan geri donen yankilar: alcak geciren gurultu + gecikmeli tekrarlar.
                tlp += (n - tlp) * 0.04f;
                float env = 0f;
                for (int i = 0; i < delays.Length; i++)
                {
                    float d = t - delays[i];
                    if (d > 0f) env += amps[i] * Mathf.Exp(-d * 7f) * Mathf.Clamp01(d / 0.02f);
                }
                return tlp * env * 4.5f;
            });

            float lp = 0f;
            _fleshImpact = Synth("FleshImpact", 0.17f, (t, n) =>
            {
                lp += (n - lp) * 0.12f;   // tek kutuplu alcak geciren: boguk "tup"
                return lp * Mathf.Exp(-t * 28f) * 2.2f + Mathf.Sin(2f * Mathf.PI * (95f - 120f * t) * t) * Mathf.Exp(-t * 24f) * 0.7f;
            });

            float prev = 0f;
            _surfaceImpact = Synth("SurfaceImpact", 0.1f, (t, n) =>
            {
                float hp = n - prev; prev = n;   // yuksek geciren: kuru "cat"
                return hp * Mathf.Exp(-t * 55f) * 0.8f + Mathf.Sin(2f * Mathf.PI * 700f * t) * Mathf.Exp(-t * 70f) * 0.2f;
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
                // Son 5 ms'de yumusak kapanis: tiklama/patlama olmasin.
                float fade = Mathf.Clamp01((seconds - t) / 0.005f);
                data[i] = Mathf.Clamp(f(t, noise) * fade, -1f, 1f);
            }
            var clip = AudioClip.Create(name, count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void PlayUi(AudioClip clip, float volume, float minPitch, float maxPitch)
        {
            if (clip == null) return;
            _uiAudio.pitch = Random.Range(minPitch, maxPitch);
            _uiAudio.PlayOneShot(clip, volume);
        }

        private void PlayAt(AudioClip clip, Vector3 point, float volume, float minPitch, float maxPitch)
        {
            if (clip == null) return;
            var go = new GameObject("ImpactSound");
            go.transform.position = point;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 2f;
            src.maxDistance = 40f;
            src.volume = volume;
            src.pitch = Random.Range(minPitch, maxPitch);
            src.Play();
            Destroy(go, clip.length / Mathf.Max(0.5f, src.pitch) + 0.1f);
        }

        // ------------------------------------------------------------------ parcaciklar

        private void BuildParticles()
        {
            var soft = SoftDotTexture();
            var mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = soft, name = "HitFx_Soft" };

            _bloodDrops = MakeSystem("Fx_BloodDrops", mat, 0.25f, 0.55f, 1.4f, 4.2f, 0.018f, 0.045f,
                new Color(0.28f, 0.015f, 0.01f, 1f), new Color(0.42f, 0.03f, 0.02f, 1f), 1.6f, 22f);
            _bloodMist = MakeSystem("Fx_BloodMist", mat, 0.18f, 0.35f, 0.3f, 0.9f, 0.12f, 0.25f,
                new Color(0.32f, 0.02f, 0.015f, 0.55f), new Color(0.45f, 0.05f, 0.03f, 0.4f), 0.05f, 35f, grow: true);
            _dust = MakeSystem("Fx_Dust", mat, 0.35f, 0.7f, 0.4f, 1.3f, 0.1f, 0.22f,
                new Color(0.32f, 0.29f, 0.24f, 0.5f), new Color(0.42f, 0.38f, 0.31f, 0.35f), -0.05f, 30f, grow: true);
            _debris = MakeSystem("Fx_Debris", mat, 0.3f, 0.6f, 1.8f, 4.5f, 0.012f, 0.03f,
                new Color(0.12f, 0.1f, 0.08f, 1f), new Color(0.22f, 0.19f, 0.15f, 1f), 1.8f, 28f);
        }

        private ParticleSystem MakeSystem(string name, Material mat, float lifeMin, float lifeMax, float speedMin, float speedMax,
            float sizeMin, float sizeMax, Color colA, Color colB, float gravity, float coneAngle, bool grow = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            main.gravityModifier = gravity;
            main.maxParticles = 200;

            var emission = ps.emission; emission.enabled = true; emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = coneAngle;
            shape.radius = 0.01f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            if (grow)
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.6f));
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private static void Emit(ParticleSystem ps, Vector3 point, Vector3 dir, int count)
        {
            if (ps == null || count <= 0) return;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.up;
            ps.transform.SetPositionAndRotation(point, Quaternion.LookRotation(dir.normalized));
            ps.Emit(count);
        }

        private static Texture2D SoftDotTexture()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HitFx_Dot" };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                a = a * a * (3f - 2f * a);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        // ------------------------------------------------------------------ isik

        private void BuildMuzzleLight()
        {
            var go = new GameObject("MuzzleLight");
            go.transform.SetParent(transform, false);
            _muzzleLight = go.AddComponent<Light>();
            _muzzleLight.type = LightType.Point;
            _muzzleLight.color = muzzleLightColor;
            _muzzleLight.range = muzzleLightRange;
            _muzzleLight.intensity = 0f;
            _muzzleLight.shadows = LightShadows.None;
            _muzzleLight.enabled = false;
        }
    }
}
