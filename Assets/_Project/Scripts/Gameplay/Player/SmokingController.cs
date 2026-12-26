using System.Collections;
using UnityEngine;
using Project.Gameplay.Items;

namespace Project.Gameplay.Player
{
    /// <summary>
    /// Sigara: Y ile yak, kendiliginden yavas yavas icilir, Y ile (ya da bitince) fiskeyle atilir.
    ///
    /// Akis (zamanlar Blender'daki kliplerle ayni, 30 fps):
    ///   Smoke_Light  : sol el sigarayi agza koyar, birakir (sigara agizda kalir), sag el cakmagi
    ///                  getirir, kapak acilir, alev yanar, uc tutusur, cakmak iner, sol el sigarayi geri alir.
    ///   Smoke        : elde tutma (Idle/Walk/Run karisimi). Uctan ince duman yukselir, kor parlar.
    ///   Smoke_Puff   : aralarla nefes; kor parlar, sigara hizli yanar, ardindan agizdan duman uflenir.
    ///   Smoke_Finish : izmarit fiskeyle atilir (fizikli dusar, bir sure tutmeye devam eder), esya geri gelir.
    ///
    /// FP_Arms objesinde durur; kurulum: "Bozulma > FP Kollari Kur".
    /// </summary>
    public class SmokingController : MonoBehaviour
    {
        [Header("Modeller")]
        [SerializeField] private GameObject cigarettePrefab;
        [SerializeField] private GameObject lighterPrefab;

        [Header("Gorsel efektler")]
        [SerializeField] private Material smokeMaterial;
        [SerializeField] private Material flameMaterial;

        [Header("Sure ayarlari")]
        [Tooltip("Sigaranin tamamen bitmesi icin gecen sure (saniye, nefesler haric bekleme ile).")]
        [SerializeField] private float burnDuration = 90f;
        [Tooltip("Nefesler arasi bekleme (saniye, min-max).")]
        [SerializeField] private Vector2 puffInterval = new Vector2(7f, 11f);
        [Tooltip("Nefes sirasinda yanma hizi carpani.")]
        [SerializeField] private float puffBurnMultiplier = 6f;

        [Header("Ses (opsiyonel)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip lighterOpenClip;
        [SerializeField] private AudioClip lighterFlickClip;
        [SerializeField] private AudioClip lighterCloseClip;
        [SerializeField] private AudioClip inhaleClip;
        [SerializeField] private AudioClip exhaleClip;

        // Klip zamanlari (saniye) - Blender'daki anahtar karelerle eslesir.
        private const float LightReleaseToMouth = 14f / 30f;
        private const float LightShowLighter = 20f / 30f;
        private const float LightLidOpen = 30f / 30f;
        private const float LightFlameOn = 36f / 30f;
        private const float LightEmberLit = 50f / 30f;
        private const float LightFlameOff = 64f / 30f;
        private const float LightLidClose = 68f / 30f;
        private const float LightHideLighter = 76f / 30f;
        private const float LightGrabFromMouth = 82f / 30f;
        private const float LightEnd = 100f / 30f;
        private const float PuffInhaleStart = 16f / 30f;
        private const float PuffInhaleEnd = 50f / 30f;
        private const float PuffExhale = 64f / 30f;
        private const float PuffEnd = 110f / 30f;
        private const float FinishRelease = 14f / 30f;
        private const float FinishEnd = 36f / 30f;

        private EquipmentController _equipment;
        private IInputProvider _input;
        private Transform _cam;
        private Transform _leftSocket, _rightSocket;

        private bool _active;
        public bool IsSmoking => _active;
        private bool _stopRequested;
        private float _burn;           // 0..1
        private float _glow;           // kor parlakligi hedefi
        private float _glowCurrent;
        private bool _burning;

        // sigara parcalari
        private GameObject _cig;
        private Transform _paper, _ember, _tip, _burnEnd;
        private Vector3 _paperScale0, _emberLocal0, _burnDeltaLocal;
        private int _paperAxis;
        private float _paperMinScale;
        private Material _emberMat;
        private Light _emberLight;
        private ParticleSystem _tipSmoke;
        // yanan uc ayrintilari
        private Transform _ash, _charRing;
        private Vector3 _ashScale0;
        private int _ashAxis;
        private float _ash01;              // kulun boyu (0..1 = 0..8 mm)
        private float _ashPerBurn;         // yanma ilerlemesi basina kul artisi
        private float _ashDropAt;
        private float _litBlend;           // 0 = tutun rengi (yanmamis), 1 = komurlesmis
        private Transform _halo;
        private Material _haloMat;
        private ParticleSystem _sparks;
        private ParticleSystem _ashFlakes;
        private const float AshFullLength = 0.008f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // cakmak parcalari
        private GameObject _lighter;
        private Transform _lid, _hingeA, _hingeB, _lidTip, _flamePoint;
        private Quaternion _lidClosedLocal;
        private Vector3 _lidClosedPos;
        private float _lidSign = 1f;
        private float _lidAngle, _lidTarget;
        private ParticleSystem _flame;
        private Light _flameLight;

        private ParticleSystem _exhale;
        private Transform _mouth;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        // ------------------------------------------------------------------ kurulum

        private void Start()
        {
            _input = ActiveInput.Provider;
            _equipment = FindFirstObjectByType<EquipmentController>();
            if (_equipment != null) _equipment.HandsActionInterrupted += RequestStop;

            var cam = Camera.main;
            _cam = cam != null ? cam.transform : transform.parent;

            _leftSocket = CreateSocket("LeftHand", "CigaretteSocket");
            _rightSocket = CreateSocket("RightHand", "LighterSocket");

            // Sesler oyuncunun kendi sesi: 2D (kulaga dogrudan), tek AudioSource uzerinden.
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
                audioSource.volume = 0.85f;
            }

            _mouth = new GameObject("MouthPoint").transform;
            _mouth.SetParent(_cam, false);
            _mouth.localPosition = new Vector3(0f, -0.07f, 0.08f);
            _exhale = CreateExhaleSystem(_mouth);
        }

        private void OnDestroy()
        {
            if (_equipment != null) _equipment.HandsActionInterrupted -= RequestStop;
        }

        private Transform CreateSocket(string boneName, string socketName)
        {
            Transform bone = FindDeep(transform, boneName);
            if (bone == null)
            {
                Debug.LogWarning($"[SmokingController] FP kollarinda '{boneName}' kemigi bulunamadi.", this);
                return transform;
            }
            var s = new GameObject(socketName).transform;
            s.SetParent(bone, false);
            return s;
        }

        // ------------------------------------------------------------------ girdi

        private void Update()
        {
            if (_input == null) _input = ActiveInput.Provider;
            if (_input != null && _input.SmokePressedThisFrame)
            {
                if (!_active) TryStart();
                else RequestStop();
            }

            UpdateEmberGlow();
            UpdateLid();
        }

        public void RequestStop()
        {
            if (_active) _stopRequested = true;
        }

        private void TryStart()
        {
            if (cigarettePrefab == null || lighterPrefab == null || HeldItemAnimator.Active == null)
            {
                Debug.LogWarning("[SmokingController] Sigara/cakmak modeli veya FP kollari atanmamis. 'Bozulma > FP Kollari Kur' calistir.", this);
                return;
            }
            float delay = _equipment != null ? _equipment.BeginHandsAction() : 0f;
            if (delay < 0f) return; // esya degisimi suruyor
            StartCoroutine(SmokeRoutine(delay));
        }

        // ------------------------------------------------------------------ ana akis

        private IEnumerator SmokeRoutine(float unequipDelay)
        {
            _active = true;
            _stopRequested = false;
            _burn = 0f;
            _burning = false;
            var held = HeldItemAnimator.Active;

            if (unequipDelay > 0f) yield return new WaitForSeconds(unequipDelay + 0.05f);
            else yield return null;   // FPArmsRig elleri gercek boyuta getirsin, uzunluklar dogru olculsun

            SpawnCigarette();
            SpawnLighter();
            _lighter.SetActive(false);

            // ---- yakma
            held.PlayState("Smoke_Light", 0.12f);
            float t = 0f;
            bool released = false, shown = false, lidOpened = false, flameOn = false, lit = false, flameOff = false, lidClosed = false, hidden = false, grabbed = false;
            while (t < LightEnd)
            {
                t += Time.deltaTime;
                if (!released && t >= LightReleaseToMouth) { released = true; _cig.transform.SetParent(_cam, true); }
                if (!shown && t >= LightShowLighter) { shown = true; _lighter.SetActive(true); }
                if (!lidOpened && t >= LightLidOpen) { lidOpened = true; _lidTarget = 115f; Play(lighterOpenClip); }
                if (!flameOn && t >= LightFlameOn) { flameOn = true; SetFlame(true); Play(lighterFlickClip); }
                if (!lit && t >= LightEmberLit) { lit = true; Ignite(); Play(inhaleClip, 0.8f); } // yakarken cekilen ilk nefes
                if (!flameOff && t >= LightFlameOff) { flameOff = true; SetFlame(false); }
                if (!lidClosed && t >= LightLidClose) { lidClosed = true; _lidTarget = 0f; Play(lighterCloseClip); }
                if (!hidden && t >= LightHideLighter) { hidden = true; _lighter.SetActive(false); }
                if (!grabbed && t >= LightGrabFromMouth) { grabbed = true; _cig.transform.SetParent(_leftSocket, true); }
                yield return null;
            }
            if (!released || !grabbed) _cig.transform.SetParent(_leftSocket, true);
            held.PlayState("Smoke", 0.15f);
            // Yaktiktan sonra ilk dumani uflemek.
            StartCoroutine(ExhaleRoutine());
            Play(exhaleClip);

            // ---- icme dongusu
            float nextPuff = Random.Range(puffInterval.x * 0.5f, puffInterval.x);
            while (_burn < 1f && !_stopRequested)
            {
                nextPuff -= Time.deltaTime;
                AdvanceBurn(1f);
                if (nextPuff <= 0f)
                {
                    yield return PuffRoutine(held);
                    nextPuff = Random.Range(puffInterval.x, puffInterval.y);
                }
                yield return null;
            }

            // ---- atma
            held.PlayState("Smoke_Finish", 0.1f);
            t = 0f;
            bool thrown = false;
            while (t < FinishEnd)
            {
                t += Time.deltaTime;
                if (!thrown && t >= FinishRelease) { thrown = true; ThrowButt(); }
                yield return null;
            }
            if (!thrown) ThrowButt();

            if (_lighter != null) Destroy(_lighter);
            _equipment?.EndHandsAction();
            _active = false;
        }

        private IEnumerator PuffRoutine(HeldItemAnimator held)
        {
            held.PlayState("Smoke_Puff", 0.12f);
            float t = 0f;
            bool inhaled = false, exhaled = false;
            while (t < PuffEnd)
            {
                t += Time.deltaTime;
                bool inhaling = t >= PuffInhaleStart && t <= PuffInhaleEnd;
                if (inhaling && !inhaled) { inhaled = true; Play(inhaleClip); }
                _glow = inhaling ? 1f : 0.35f;
                AdvanceBurn(inhaling ? puffBurnMultiplier : 1f);
                // Nefes cekerken kordan arada bir kucuk kivilcim kopar.
                if (inhaling && _sparks != null && Random.value < Time.deltaTime * 4f) _sparks.Emit(1);
                if (!exhaled && t >= PuffExhale) { exhaled = true; StartCoroutine(ExhaleRoutine()); Play(exhaleClip); }
                if (_stopRequested && t < PuffInhaleStart) break; // nefese baslamadan durdurulduysa hemen birak
                yield return null;
            }
            _glow = 0.35f;
            held.PlayState("Smoke", 0.15f);
            // Nefesten sonra arada bir kul silkilir.
            if (_ash01 > 0.4f && Random.value < 0.35f) DropAsh();
        }

        // ------------------------------------------------------------------ sigara

        private void SpawnCigarette()
        {
            _cig = Instantiate(cigarettePrefab, _leftSocket);
            HeldItemGrip.Apply(_cig, _leftSocket);
            _cig.transform.localPosition = Vector3.zero;
            _cig.transform.localRotation = Quaternion.identity;

            _paper = FindDeep(_cig.transform, "Paper");
            _ember = FindDeep(_cig.transform, "Ember");
            _tip = FindDeep(_cig.transform, "TipPoint");
            _burnEnd = FindDeep(_cig.transform, "BurnEnd");

            if (_paper != null && _tip != null && _burnEnd != null)
            {
                _paperScale0 = _paper.localScale;
                Vector3 toTipLocal = _paper.InverseTransformPoint(_tip.position);
                Vector3 a = new Vector3(Mathf.Abs(toTipLocal.x), Mathf.Abs(toTipLocal.y), Mathf.Abs(toTipLocal.z));
                _paperAxis = a.x > a.y && a.x > a.z ? 0 : (a.y > a.z ? 1 : 2);
                float full = Vector3.Distance(_paper.position, _tip.position);
                float min = Vector3.Distance(_paper.position, _burnEnd.position);
                _paperMinScale = full > 0.0001f ? Mathf.Clamp01(min / full) : 0.1f;
            }
            if (_ember != null && _tip != null && _burnEnd != null)
            {
                // Kor, kagidin ucundan (yanmamis halde) filtreye yakin yanma sonuna kadar ilerler.
                _emberLocal0 = _ember.localPosition;
                var parent = _ember.parent;
                _burnDeltaLocal = parent.InverseTransformPoint(_burnEnd.position) - _emberLocal0;

                var r = _ember.GetComponent<Renderer>();
                if (r != null)
                {
                    _emberMat = r.material; // kopya
                    _emberMat.EnableKeyword("_EMISSION");
                    _emberMat.SetColor(EmissionColorId, Color.black);
                }
                var lightGo = new GameObject("EmberLight");
                lightGo.transform.SetParent(_ember, false);
                lightGo.transform.localPosition = parent.InverseTransformVector(_tip.position - _burnEnd.position).normalized * 0.004f;
                _emberLight = lightGo.AddComponent<Light>();
                _emberLight.type = LightType.Point;
                _emberLight.color = new Color(1f, 0.38f, 0.10f);
                _emberLight.range = 0.2f;
                _emberLight.intensity = 0f;
                _emberLight.shadows = LightShadows.None;

                _tipSmoke = CreateTipSmoke(_ember);
                _sparks = CreateSparks(_ember);
                _ashFlakes = CreateAshFlakes(_ember);
                _halo = CreateHalo(_ember);

                // Kul: korun onunde, ates ucuna dogru uzar. Ekseni ve uzama oranini geometriden bul.
                _ash = FindDeep(_cig.transform, "Ash");
                _charRing = FindDeep(_cig.transform, "CharRing");
                if (_ash != null)
                {
                    _ashScale0 = _ash.localScale;
                    Vector3 d = _ash.InverseTransformDirection(_tip.position - _burnEnd.position);
                    Vector3 a = new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z));
                    _ashAxis = a.x > a.y && a.x > a.z ? 0 : (a.y > a.z ? 1 : 2);
                    float burnLength = Vector3.Distance(_tip.position, _burnEnd.position);
                    _ashPerBurn = burnLength / AshFullLength;
                    _ash01 = 0f;
                    _ashDropAt = Random.Range(0.55f, 1f);
                    SetAshLength(0f);
                }
                if (_charRing != null) _charRing.gameObject.SetActive(false);
            }
            _glow = 0f; _glowCurrent = 0f; _litBlend = 0f;
            ApplyEmberBaseColor();
        }

        private void Ignite()
        {
            _burning = true;
            _glow = 1f;
            if (_tipSmoke != null) _tipSmoke.Play();
            if (_charRing != null) _charRing.gameObject.SetActive(true);
            StartCoroutine(SettleGlow());
        }

        private void ApplyEmberBaseColor()
        {
            // Yanmamis uc: tutun kahvesi. Yandikca komurlesmis kor dokusuna (beyaz carpan) gecer.
            if (_emberMat != null)
                _emberMat.SetColor(BaseColorId, Color.Lerp(new Color(0.55f, 0.36f, 0.20f), Color.white, _litBlend));
        }

        private void SetAshLength(float v)
        {
            if (_ash == null) return;
            _ash01 = Mathf.Clamp01(v);
            bool visible = _ash01 > 0.02f;
            if (_ash.gameObject.activeSelf != visible) _ash.gameObject.SetActive(visible);
            Vector3 s = _ashScale0;
            float k = Mathf.Max(0.02f, _ash01);
            if (_ashAxis == 0) s.x *= k; else if (_ashAxis == 1) s.y *= k; else s.z *= k;
            _ash.localScale = s;
        }

        /// <summary>Kul kopup duser: yere dogru gri kirintilar, kul sifirlanir.</summary>
        private void DropAsh()
        {
            if (_ash == null || _ash01 < 0.15f) return;
            if (_ashFlakes != null)
            {
                _ashFlakes.transform.position = _ash.position;
                _ashFlakes.Emit(Mathf.RoundToInt(Mathf.Lerp(6, 18, _ash01)));
            }
            SetAshLength(0f);
            _ashDropAt = Random.Range(0.55f, 1f);
        }

        private IEnumerator SettleGlow()
        {
            yield return new WaitForSeconds(0.8f);
            if (_glow > 0.35f) _glow = 0.35f;
        }

        private void AdvanceBurn(float speed)
        {
            if (!_burning || burnDuration <= 0f) return;
            float before = _burn;
            _burn = Mathf.Clamp01(_burn + Time.deltaTime * speed / burnDuration);

            // Yanan kagit kule donusur; belli bir boydan sonra kendiliginden kopar.
            if (_ash != null)
            {
                SetAshLength(_ash01 + (_burn - before) * _ashPerBurn);
                if (_ash01 >= _ashDropAt) DropAsh();
            }

            if (_paper != null)
            {
                Vector3 s = _paperScale0;
                float k = Mathf.Lerp(1f, _paperMinScale, _burn);
                if (_paperAxis == 0) s.x *= k; else if (_paperAxis == 1) s.y *= k; else s.z *= k;
                _paper.localScale = s;
            }
            if (_ember != null) _ember.localPosition = _emberLocal0 + _burnDeltaLocal * _burn;
        }

        private void UpdateEmberGlow()
        {
            if (_emberMat == null && _emberLight == null) return;
            // Iki farkli hizda gurultu: yavas "nefes alan" kor + hizli kucuk kipirtilar.
            float slow = Mathf.PerlinNoise(Time.time * 0.9f, 0.3f);
            float fast = Mathf.PerlinNoise(Time.time * 11f, 1.7f);
            float flicker = 0.78f + 0.16f * slow + 0.08f * fast;
            _glowCurrent = Mathf.MoveTowards(_glowCurrent, _burning ? _glow : 0f, Time.deltaTime * (_glow > _glowCurrent ? 3.5f : 1.2f));
            float g = _glowCurrent * flicker;

            if (_burning && _litBlend < 1f) { _litBlend = Mathf.MoveTowards(_litBlend, 1f, Time.deltaTime * 1.8f); ApplyEmberBaseColor(); }

            if (_emberMat != null)
            {
                // Isima dokusu (catlaklar + sicak kenar) bu renkle carpilir; nefeste sarilasir.
                // Gercek bir kor kucuk ve sonuktur: beklerken bloom esiginin altinda kalir, sadece nefeste hafifce parlar.
                Color hot = Color.Lerp(new Color(1f, 0.22f, 0.04f), new Color(1f, 0.45f, 0.12f), Mathf.Clamp01((g - 0.35f) / 0.65f));
                _emberMat.SetColor(EmissionColorId, hot * (0.15f + g * 1.6f) * (_burning ? 1f : 0f));
                // Kor hucreleri yavasca "akar".
                _emberMat.SetTextureOffset("_BaseMap", new Vector2(Time.time * 0.012f, Time.time * 0.007f));
            }
            // Isik sadece parmaklari hafifce turuncuya boyar (gece fark edilir, gunduz neredeyse gorunmez).
            if (_emberLight != null) _emberLight.intensity = g * 0.08f;
            if (_haloMat != null && _halo != null)
            {
                float a = _burning ? Mathf.Clamp01(0.03f + g * 0.14f) : 0f;
                _haloMat.SetColor(BaseColorId, new Color(1f, 0.38f, 0.10f, a));
                _halo.localScale = Vector3.one * (0.005f + 0.006f * g);
            }
        }

        private void ThrowButt()
        {
            if (_cig == null) return;
            var butt = _cig;
            _cig = null;
            butt.transform.SetParent(null, true);

            var col = butt.AddComponent<CapsuleCollider>();
            col.radius = 0.004f; col.height = 0.05f;
            var rb = butt.AddComponent<Rigidbody>();
            rb.mass = 0.01f;
            rb.linearDamping = 0.3f;
            rb.angularDamping = 0.5f;
            Vector3 dir = _cam.forward * 2.6f + _cam.up * 1.3f - _cam.right * 0.4f;
            rb.AddForce(dir * rb.mass, ForceMode.Impulse);
            rb.AddTorque(Random.insideUnitSphere * 0.0004f, ForceMode.Impulse);

            // Firlatilinca kul kopar; kor bir sure daha yanip duman cikarir, sonra soner.
            DropAsh();
            if (_halo != null) Destroy(_halo.gameObject);
            StartCoroutine(ButtFade(butt, _emberMat, _emberLight, _tipSmoke));
            _emberMat = null; _emberLight = null; _tipSmoke = null;
            _halo = null; _haloMat = null; _ash = null; _charRing = null;
            _burning = false;
        }

        private IEnumerator ButtFade(GameObject butt, Material mat, Light light, ParticleSystem smoke)
        {
            float t = 0f, dur = 6f;
            while (t < dur && butt != null)
            {
                t += Time.deltaTime;
                float g = 0.4f * (1f - t / dur) * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 6f, 0.7f));
                if (mat != null) mat.SetColor(EmissionColorId, new Color(1f, 0.22f, 0.04f) * (g * 1.6f));
                if (light != null) light.intensity = g * 0.08f;
                yield return null;
            }
            if (smoke != null) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (butt != null) Destroy(butt, 8f);
        }

        // ------------------------------------------------------------------ cakmak

        private void SpawnLighter()
        {
            _lighter = Instantiate(lighterPrefab, _rightSocket);
            HeldItemGrip.Apply(_lighter, _rightSocket);
            _lighter.transform.localPosition = Vector3.zero;
            _lighter.transform.localRotation = Quaternion.identity;

            _lid = FindDeep(_lighter.transform, "LighterLid");
            _hingeA = FindDeep(_lighter.transform, "HingeA");
            _hingeB = FindDeep(_lighter.transform, "HingeB");
            _lidTip = FindDeep(_lighter.transform, "LidTip");
            _flamePoint = FindDeep(_lighter.transform, "FlamePoint");
            _lidAngle = 0f; _lidTarget = 0f;

            if (_lid != null)
            {
                _lidClosedLocal = _lid.localRotation;
                _lidClosedPos = _lid.localPosition;
                // Kapak hangi yone acilir? Kapagin ucunun daha cok yukari kalktigi yonu sec.
                // (LidTip isareti govdeye bagli; kapakla birlikte hareket etsin diye kapagin yerel uzayinda tutuyoruz.)
                if (_hingeA != null && _hingeB != null && _lidTip != null && _flamePoint != null)
                {
                    Vector3 tipInLid = _lid.InverseTransformPoint(_lidTip.position);
                    Vector3 up = (_flamePoint.position - _lighter.transform.position).normalized;
                    float best = float.NegativeInfinity;
                    _lidSign = 1f;
                    foreach (float s in new[] { 1f, -1f })
                    {
                        _lid.localRotation = _lidClosedLocal;
                        _lid.localPosition = _lidClosedPos;
                        Vector3 axis = (_hingeB.position - _hingeA.position).normalized;
                        _lid.RotateAround(_hingeA.position, axis, 90f * s);
                        float h = Vector3.Dot(_lid.TransformPoint(tipInLid) - _hingeA.position, up);
                        if (h > best) { best = h; _lidSign = s; }
                    }
                    ApplyLid(0f);
                }
            }

            if (_flamePoint != null)
            {
                _flame = CreateFlameSystem(_flamePoint);
                var lg = new GameObject("FlameLight");
                lg.transform.SetParent(_flamePoint, false);
                _flameLight = lg.AddComponent<Light>();
                _flameLight.type = LightType.Point;
                _flameLight.color = new Color(1f, 0.62f, 0.25f);
                _flameLight.range = 2.5f;
                _flameLight.intensity = 0f;
                _flameLight.shadows = LightShadows.None;
            }
        }

        private void ApplyLid(float angle)
        {
            if (_lid == null) return;
            _lid.localRotation = _lidClosedLocal;
            _lid.localPosition = _lidClosedPos;
            if (_hingeA == null || _hingeB == null) return;
            Vector3 axis = (_hingeB.position - _hingeA.position).normalized;
            _lid.RotateAround(_hingeA.position, axis, angle * _lidSign);
        }

        private void UpdateLid()
        {
            if (_lid == null || _lighter == null || !_lighter.activeInHierarchy) return;
            if (!Mathf.Approximately(_lidAngle, _lidTarget))
            {
                _lidAngle = Mathf.MoveTowards(_lidAngle, _lidTarget, 900f * Time.deltaTime);
                ApplyLid(_lidAngle);
            }
            if (_flameLight != null && _flameLight.intensity > 0f)
                _flameLight.intensity = 1.4f * (0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 18f, 0.1f));
        }

        private void SetFlame(bool on)
        {
            if (_flame != null) { if (on) _flame.Play(); else _flame.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
            if (_flameLight != null) _flameLight.intensity = on ? 1.4f : 0f;
        }

        // ------------------------------------------------------------------ parcaciklar

        private ParticleSystem NewSystem(string name, Transform parent, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateSparks(Transform parent)
        {
            var ps = NewSystem("EmberSparks", parent, flameMaterial != null ? flameMaterial : smokeMaterial);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.0012f, 0.0026f);
            main.startColor = new Color(1f, 0.62f, 0.22f, 1f);
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 20;
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.002f;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.08f; noise.frequency = 6f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 0.6f), new GradientColorKey(new Color(0.4f, 0.05f, 0f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            return ps;
        }

        private ParticleSystem CreateAshFlakes(Transform parent)
        {
            var ps = NewSystem("AshFlakes", parent, smokeMaterial);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.002f, 0.005f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.62f, 0.61f, 0.6f, 1f);
            main.gravityModifier = 0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.003f;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.12f; noise.frequency = 3f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            return ps;
        }

        /// <summary>Korun etrafinda yumusak, kameraya donuk bir parilti (gercek bloom'u taklit eder).</summary>
        private Transform CreateHalo(Transform parent)
        {
            if (flameMaterial == null) return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "EmberHalo";
            var c = go.GetComponent<Collider>(); if (c != null) Destroy(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            var r = go.GetComponent<MeshRenderer>();
            _haloMat = new Material(flameMaterial);
            _haloMat.SetColor(BaseColorId, new Color(1f, 0.42f, 0.12f, 0f));
            r.sharedMaterial = _haloMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.transform.localScale = Vector3.one * 0.01f;
            return go.transform;
        }

        private ParticleSystem CreateTipSmoke(Transform parent)
        {
            var ps = NewSystem("TipSmoke", parent, smokeMaterial);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.005f, 0.025f);
            // Uctan cikan "yan duman" incedir ve hafif mavimsi gorunur; yukseldikce acilip dagilir.
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.011f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.74f, 0.78f, 0.86f, 0.28f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            var em = ps.emission; em.rateOverTime = 18f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.0015f;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            // Uc eksen de ayni modda olmali (TwoConstants); aksi halde Unity "Particle Velocity curves must all be in the same mode" hatasi verir.
            vel.x = new ParticleSystem.MinMaxCurve(-0.005f, 0.005f);
            vel.y = new ParticleSystem.MinMaxCurve(0.10f, 0.16f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.005f, 0.005f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.06f; noise.frequency = 2.2f; noise.scrollSpeed = 0.6f;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 6f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            return ps;
        }

        private ParticleSystem CreateExhaleSystem(Transform parent)
        {
            var ps = NewSystem("ExhaleSmoke", parent, smokeMaterial);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.82f, 0.82f, 0.85f, 0.32f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 150;
            main.gravityModifier = -0.02f;
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 14f; sh.radius = 0.01f;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.18f; noise.frequency = 1.2f; noise.scrollSpeed = 0.4f;
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 0.08f; lim.dampen = 0.08f;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(1f, 7f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.6f, 0.35f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            return ps;
        }

        private IEnumerator ExhaleRoutine()
        {
            if (_exhale == null) yield break;
            // Agiz noktasini kameranin baktigi yone cevir; duman ileri ve hafif asagi uflenir.
            _exhale.transform.rotation = Quaternion.LookRotation(_cam.forward - _cam.up * 0.15f, _cam.up);
            float t = 0f, dur = 1.1f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float rate = Mathf.Lerp(70f, 8f, t / dur);
                _exhale.Emit(Mathf.Max(1, Mathf.RoundToInt(rate * Time.deltaTime + Random.value)));
                yield return null;
            }
        }

        private ParticleSystem CreateFlameSystem(Transform parent)
        {
            var ps = NewSystem("Flame", parent, flameMaterial != null ? flameMaterial : smokeMaterial);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.014f);
            main.startColor = new Color(1f, 0.75f, 0.35f, 1f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = 70f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6f; sh.radius = 0.0015f;
            sh.rotation = Vector3.zero;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.55f, 0.75f, 1f), 0f), new GradientColorKey(new Color(1f, 0.85f, 0.45f), 0.25f), new GradientColorKey(new Color(1f, 0.45f, 0.1f), 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            // Alev her zaman dunya yukarisina dogru yanar (LateUpdate'te de korunur).
            ps.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            return ps;
        }

        private void LateUpdate()
        {
            // Kor parlamasi daima kameraya doner (billboard).
            if (_halo != null && _cam != null)
                _halo.rotation = Quaternion.LookRotation(_halo.position - _cam.position, _cam.up);

            // Cakmak egilse de alev dik yanar.
            if (_flame != null && _flamePoint != null)
                _flame.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
        }

        private void Play(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return;
            if (audioSource != null)
            {
                audioSource.pitch = Random.Range(0.96f, 1.04f); // her seferinde birebir ayni duyulmasin
                audioSource.PlayOneShot(clip, volume);
            }
            else AudioSource.PlayClipAtPoint(clip, _cam != null ? _cam.position : transform.position, 0.6f * volume);
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
