using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Project.Core;
using Project.Systems;
using Project.Gameplay.Environment;

namespace Project.Gameplay.Enemies
{
    /// <summary>
    /// Dinamik dusman yoneticisi ("spawn director").
    ///
    /// 1) HARITA GENELI NUFUS: Her tipten km2 basina yogunluk x haritanin yurunebilir alani (NavMesh'ten
    ///    otomatik olculur) kadar dusman haritanin her yerine dagilir ve kendi bolgesinde dolasir.
    ///    Buyuk harita bos kalmaz; nereye gidersen orada da birileri vardir.
    /// 2) OYUNCU CEVRESI: Oyuncunun yakininda (localRadius) her tipten en az belirli sayida dusman bulunur.
    ///    Eksikse uzaktaki, gorunmeyen biri oyuncunun 35-80 m cevresine (gorus disina) tasinir ya da yeni dogar.
    /// 3) Hicbir dusman oyuncunun gozu onunde belirmez veya yok olmaz.
    /// 4) Faz degisince fazlalar geri cekilip gorus disinda kaybolur; gece yogunlugu gece ilerledikce artar,
    ///    elit gecenin ortasinda gelir, arada bir "av" olur.
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        private enum Kind { Oncu, Suru, Elite, Wolf }
        private const int KindCount = 4;

        [Header("Eski sabit noktalar (yedek)")]
        [Tooltip("NavMesh'ten nokta bulunamazsa bu noktalar yedek olarak kullanilir.")]
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private Transform[] wolfSpawnPoints;
        [SerializeField] private float wolfSpawnScatterRadius = 6f;

        [Header("Dusman prefableri")]
        [SerializeField] private GameObject oncuPrefab;
        [SerializeField] private GameObject suruPrefab;
        [SerializeField] private GameObject elitePrefab;
        [SerializeField] private GameObject wolfPrefab;

        [Header("HARITA GENELI yogunluk (km2 basina) - Gunduz / Alacakaranlik / Gece")]
        [Tooltip("Haritanin yurunebilir alani acilista NavMesh'ten olculur; sayi = yogunluk x alan.")]
        [SerializeField] private Vector3 oncuPerKm2 = new Vector3(14f, 18f, 10f);
        [SerializeField] private Vector3 suruPerKm2 = new Vector3(0f, 6f, 30f);
        [SerializeField] private Vector3 wolfPerKm2 = new Vector3(8f, 12f, 20f);
        [Tooltip("Tum yogunluklari topluca olceklemek icin (zorluk/performans ayari).")]
        [SerializeField] private float populationScale = 1f;

        [Header("OYUNCU CEVRESI en az (localRadius icinde) - Oncu")]
        [SerializeField] private int oncuDayCount = 1;
        [SerializeField] private int oncuDuskCount = 2;
        [SerializeField] private int oncuNightCount = 1;

        [Header("OYUNCU CEVRESI en az - Suru")]
        [SerializeField] private int suruDayCount = 0;
        [SerializeField] private int suruDuskCount = 0;
        [SerializeField] private int suruNightCount = 4;

        [Header("OYUNCU CEVRESI en az - Kurt (min-max arasi rastgele, gece sabit)")]
        [SerializeField] private int wolfDayMinCount = 0;
        [SerializeField] private int wolfDayMaxCount = 2;
        [SerializeField] private int wolfDuskMinCount = 0;
        [SerializeField] private int wolfDuskMaxCount = 2;
        [SerializeField] private int wolfNightCount = 4;

        [Header("Elit (sadece gece, sans bazli)")]
        [Range(0f, 1f)]
        [SerializeField] private float eliteNightSpawnChance = 0.3f;
        [SerializeField] private int eliteCountWhenSpawned = 1;
        [Tooltip("Elitin gece icinde ortaya ciktigi an (gece ilerlemesi 0-1 arasi, rastgele secilir). Oyuncunun cevresinde belirir.")]
        [SerializeField] private Vector2 eliteArrivalWindow = new Vector2(0.25f, 0.6f);

        [Header("Mesafeler")]
        [Tooltip("'Oyuncu cevresi' sayilan yaricap.")]
        [SerializeField] private float localRadius = 90f;
        [Tooltip("Oyuncuya bundan yakin dogmaz.")]
        [SerializeField] private float minSpawnDistance = 35f;
        [Tooltip("Oyuncu cevresine getirilen dusmanlar bundan uzak dogmaz.")]
        [SerializeField] private float maxSpawnDistance = 80f;
        [Tooltip("Oyuncu cevresi eksikse, bundan uzaktaki bos dusmanlar oyuncunun yakinina tasinabilir.")]
        [SerializeField] private float relocateMinDistance = 150f;
        [Tooltip("Oyuncu cevresine dogarken izin verilen en fazla yukseklik farki.")]
        [SerializeField] private float maxHeightDifference = 15f;

        [Header("Hiz ve sinirlar")]
        [Tooltip("Nufus kontrolu araligi (saniye).")]
        [SerializeField] private float spawnTickInterval = 0.5f;
        [Tooltip("Her kontrolde en fazla kac dusman dogar (faz basinda harita hizlica dolar, sonra yavaslar).")]
        [SerializeField] private int spawnsPerTick = 3;
        [SerializeField] private int maxSpawnAttemptsPerSpawn = 12;
        [Tooltip("Ayni anda hayatta olabilecek toplam dusman siniri (performans).")]
        [SerializeField] private int maxAliveTotal = 45;

        [Header("Guvenli bolgeler (orn. kamp)")]
        [Tooltip("Bu noktalarin cevresinde dusman dogmaz.")]
        [SerializeField] private Transform[] safeZones;
        [SerializeField] private float safeZoneRadius = 25f;

        [Header("Gece")]
        [Tooltip("Gece boyunca yogunluk carpani (x: gece ilerlemesi 0-1, y: carpan).")]
        [SerializeField] private AnimationCurve nightDensityCurve = new AnimationCurve(
            new Keyframe(0f, 0.5f), new Keyframe(0.4f, 1f), new Keyframe(1f, 1f));
        [Tooltip("Gece avlari arasindaki sure (saniye, min-max).")]
        [SerializeField] private Vector2 huntIntervalRange = new Vector2(45f, 90f);
        [SerializeField] private int huntGroupSize = 3;
        [SerializeField] private float huntRecruitRadius = 120f;
        [Tooltip("Son ses bu kadar yeniyse av oraya gider; degilse oyuncunun cevresinde aranir.")]
        [SerializeField] private float huntNoiseMemory = 45f;

        [Header("Zorluk olcekleme (ADAPT karar servisi baglanana kadar / baglanamazsa YEDEK formul)")]
        [Tooltip("Her TAMAMLANAN gece basina stat artis orani. 0.12 = gece basina %12 daha guclu.")]
        [SerializeField] private float difficultyScalePerNight = 0.12f;

        [Header("Performans")]
        [Tooltip("Acik: dusmanlar yeniden kullanilir (onerilen). Kapali: her seferinde Instantiate/Destroy.")]
        [SerializeField] private bool usePooling = true;

        [Header("Test / Debug (sadece editor ve development build)")]
        [SerializeField] private bool enableTestSpawn = true;
        [SerializeField] private KeyCode testSpawnKey = KeyCode.F9;
        [SerializeField] private float testSpawnDistanceFromPlayer = 5f;
        [SerializeField] private bool logSpawns = false;

        private readonly Dictionary<GameObject, Queue<EnemyController>> _pools = new Dictionary<GameObject, Queue<EnemyController>>();
        private readonly Dictionary<EnemyController, Kind> _kindOf = new Dictionary<EnemyController, Kind>();
        private readonly Dictionary<EnemyController, GameObject> _sourceOf = new Dictionary<EnemyController, GameObject>();
        private readonly List<EnemyController> _active = new List<EnemyController>();

        private readonly int[] _localMin = new int[KindCount];
        private readonly int[] _aliveWorld = new int[KindCount];
        private readonly int[] _aliveLocal = new int[KindCount];

        // NavMesh ucgenleri (alan agirlikli rastgele nokta secimi icin)
        private Vector3[] _navVerts;
        private int[] _navIndices;
        private float[] _navCumulativeArea;
        private float _navAreaKm2;

        private IDayNightService _dayNight;
        private Transform _player;
        private DayNightPhase _phase;
        private float _spawnTimer;
        private float _huntTimer;
        private float _eliteArrivalProgress;
        private bool _eliteThisNight;
        private Vector3 _lastNoisePosition;
        private float _lastNoiseTime = -999f;

        private bool _hasAdaptiveMultiplier;
        private float _adaptiveDifficultyMultiplier = 1f;

        // ------------------------------------------------------------------ yasam dongusu

        private void OnEnable()
        {
            EventBus.Subscribe<DayNightPhaseChangedEvent>(OnPhaseChanged);
            EventBus.Subscribe<DifficultyAdjustedEvent>(OnDifficultyAdjusted);
            EventBus.Subscribe<NoiseEvent>(OnNoise);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<DayNightPhaseChangedEvent>(OnPhaseChanged);
            EventBus.Unsubscribe<DifficultyAdjustedEvent>(OnDifficultyAdjusted);
            EventBus.Unsubscribe<NoiseEvent>(OnNoise);
        }

        private void Start()
        {
            _dayNight = ServiceLocator.Instance.Get<IDayNightService>();
            var playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) _player = playerObj.transform;
            else Debug.LogError("[EnemySpawner] 'Player' tag'li obje bulunamadi - dinamik dogma calismayacak.");

            BuildNavMeshSampler();
            EnterPhase(_dayNight.CurrentPhase);
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (enableTestSpawn && Input.GetKeyDown(testSpawnKey)) SpawnTestWolf();
#endif
            if (_player == null || _dayNight == null) return;

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = spawnTickInterval;
                CleanupDestroyed();
                for (int i = 0; i < spawnsPerTick; i++)
                    if (!SpawnStep()) break;
            }

            if (_phase == DayNightPhase.Night) UpdateHunts();
        }

        // ------------------------------------------------------------------ NavMesh ornekleme

        private void BuildNavMeshSampler()
        {
            var tri = NavMesh.CalculateTriangulation();
            _navVerts = tri.vertices;
            _navIndices = tri.indices;
            int n = _navIndices.Length / 3;
            _navCumulativeArea = new float[n];
            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = _navVerts[_navIndices[i * 3]], b = _navVerts[_navIndices[i * 3 + 1]], c = _navVerts[_navIndices[i * 3 + 2]];
                total += Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                _navCumulativeArea[i] = total;
            }
            _navAreaKm2 = total / 1_000_000f;
            Debug.Log($"[EnemySpawner] Yurunebilir harita alani: {total:F0} m2 ({_navAreaKm2:F2} km2), {n} NavMesh ucgeni.");
        }

        private bool RandomNavMeshPoint(out Vector3 point)
        {
            point = default;
            if (_navCumulativeArea == null || _navCumulativeArea.Length == 0) return false;
            float total = _navCumulativeArea[_navCumulativeArea.Length - 1];
            float r = Random.value * total;
            int lo = 0, hi = _navCumulativeArea.Length - 1;
            while (lo < hi) { int mid = (lo + hi) / 2; if (_navCumulativeArea[mid] < r) lo = mid + 1; else hi = mid; }
            Vector3 a = _navVerts[_navIndices[lo * 3]], b = _navVerts[_navIndices[lo * 3 + 1]], c = _navVerts[_navIndices[lo * 3 + 2]];
            float u = Random.value, v = Random.value;
            if (u + v > 1f) { u = 1f - u; v = 1f - v; }
            point = a + (b - a) * u + (c - a) * v;
            return true;
        }

        // ------------------------------------------------------------------ olaylar

        private void OnPhaseChanged(DayNightPhaseChangedEvent evt) => EnterPhase(evt.NewPhase);

        private void OnDifficultyAdjusted(DifficultyAdjustedEvent evt)
        {
            _adaptiveDifficultyMultiplier = evt.NewMultiplier;
            _hasAdaptiveMultiplier = true;
            Debug.Log($"[EnemySpawner] ADAPT karar servisinden yeni zorluk carpani alindi: {evt.NewMultiplier:F2}x ({evt.Reasoning}) - bundan sonraki doganlara uygulanacak.");
        }

        private void OnNoise(NoiseEvent evt)
        {
            // Gece avi adimlari takip etmez, yoksa oyuncunun yerini hep bilirdi.
            if (evt.IsFootstep) return;
            _lastNoisePosition = evt.Position;
            _lastNoiseTime = Time.time;
        }

        // ------------------------------------------------------------------ faz ve hedefler

        private void EnterPhase(DayNightPhase phase)
        {
            _phase = phase;

            _localMin[(int)Kind.Oncu] = phase switch { DayNightPhase.Day => oncuDayCount, DayNightPhase.Dusk => oncuDuskCount, _ => oncuNightCount };
            _localMin[(int)Kind.Suru] = phase switch { DayNightPhase.Day => suruDayCount, DayNightPhase.Dusk => suruDuskCount, _ => suruNightCount };
            _localMin[(int)Kind.Wolf] = phase switch
            {
                DayNightPhase.Day => Random.Range(wolfDayMinCount, wolfDayMaxCount + 1),
                DayNightPhase.Dusk => Random.Range(wolfDuskMinCount, wolfDuskMaxCount + 1),
                _ => wolfNightCount
            };
            _eliteThisNight = phase == DayNightPhase.Night && Random.value < eliteNightSpawnChance;
            _localMin[(int)Kind.Elite] = _eliteThisNight ? eliteCountWhenSpawned : 0;
            _eliteArrivalProgress = Random.Range(eliteArrivalWindow.x, eliteArrivalWindow.y);
            _huntTimer = Random.Range(huntIntervalRange.x, huntIntervalRange.y);

            RetreatExcess();

            float difficulty = CurrentDifficultyMultiplier();
            int wo = BaseWorldTarget(Kind.Oncu), ws = BaseWorldTarget(Kind.Suru), ww = BaseWorldTarget(Kind.Wolf), we = _localMin[(int)Kind.Elite];
            Debug.Log($"[EnemySpawner] Faz: {phase} - harita geneli hedef: {wo} oncu, {ws} suru, {ww} kurt, {we} elit | oyuncu cevresi en az: " +
                      $"{_localMin[0]} oncu, {_localMin[1]} suru, {_localMin[3]} kurt (zorluk {difficulty:F2}x [{(_hasAdaptiveMultiplier ? "ADAPT" : "sabit formul")}], tamamlanan gece: {CompletedNights()})");

            // Telemetri/ADAPT icin: fazin hedef (en yogun) sayilari.
            EventBus.Publish(new EnemyWaveSpawnedEvent(phase, wo, ws, we, ww, difficulty, _dayNight.NightsSurvived));

            _spawnTimer = 0f;
        }

        private int CompletedNights()
        {
            // DayNightCycle sayaci gecenin BASINDA artiyor (telemetri bunu boyle bekliyor);
            // zorluk icin gercekten tamamlanmis geceleri say.
            int n = _dayNight.NightsSurvived - (_dayNight.CurrentPhase == DayNightPhase.Night ? 1 : 0);
            return Mathf.Max(0, n);
        }

        private float CurrentDifficultyMultiplier()
        {
            return _hasAdaptiveMultiplier ? _adaptiveDifficultyMultiplier : 1f + CompletedNights() * difficultyScalePerNight;
        }

        private float PhaseDensity(Vector3 perPhase) => _phase switch
        {
            DayNightPhase.Day => perPhase.x,
            DayNightPhase.Dusk => perPhase.y,
            _ => perPhase.z
        };

        private int BaseWorldTarget(Kind kind)
        {
            float d = kind switch
            {
                Kind.Oncu => PhaseDensity(oncuPerKm2),
                Kind.Suru => PhaseDensity(suruPerKm2),
                Kind.Wolf => PhaseDensity(wolfPerKm2),
                _ => 0f
            };
            return Mathf.RoundToInt(d * _navAreaKm2 * populationScale);
        }

        private float NightFactor() =>
            _phase == DayNightPhase.Night ? nightDensityCurve.Evaluate(_dayNight.PhaseProgress01) : 1f;

        private int WorldTarget(Kind kind)
        {
            if (kind == Kind.Elite) return LocalTarget(Kind.Elite);
            int world = Mathf.RoundToInt(BaseWorldTarget(kind) * NightFactor());
            world += GuardTargetFor(kind); // yuva / kontrol noktasi bekcileri (gunduz de)
            return Mathf.Max(world, LocalTarget(kind)); // en az oyuncu cevresi kadar
        }

        private int LocalTarget(Kind kind)
        {
            int baseCount = _localMin[(int)kind];
            if (kind == Kind.Elite)
                return _phase == DayNightPhase.Night && _dayNight.PhaseProgress01 >= _eliteArrivalProgress ? baseCount : 0;
            return Mathf.RoundToInt(baseCount * NightFactor());
        }

        private void Recount()
        {
            System.Array.Clear(_aliveWorld, 0, KindCount);
            System.Array.Clear(_aliveLocal, 0, KindCount);
            foreach (var e in _active)
            {
                if (e == null || e.IsDead || e.IsRetreating) continue;
                int k = (int)_kindOf[e];
                _aliveWorld[k]++;
                if (e.DistanceToPlayer() <= localRadius) _aliveLocal[k]++;
            }
        }

        private void RetreatExcess()
        {
            Recount();
            for (int k = 0; k < KindCount; k++)
            {
                int excess = _aliveWorld[k] - WorldTarget((Kind)k);
                if (excess <= 0) continue;

                var candidates = new List<EnemyController>();
                foreach (var e in _active)
                    if (e != null && !e.IsDead && !e.IsRetreating && (int)_kindOf[e] == k) candidates.Add(e);
                // Once oyuncuyla ugrasmayan ve en uzaktakiler cekilir.
                candidates.Sort((a, b) =>
                {
                    int ea = a.IsEngaged ? 1 : 0, eb = b.IsEngaged ? 1 : 0;
                    if (ea != eb) return ea.CompareTo(eb);
                    return b.DistanceToPlayer().CompareTo(a.DistanceToPlayer());
                });
                for (int i = 0; i < excess && i < candidates.Count; i++)
                {
                    var e = candidates[i];
                    // Uzakta ve gorunmuyorsa yurutmeye gerek yok, hemen kaldir.
                    if (e.DistanceToPlayer() > localRadius && !PlayerVisibility.IsVisible(e.transform.position, 1.6f)) e.Despawn();
                    else e.BeginRetreat();
                }
            }
        }

        // ------------------------------------------------------------------ dogma adimi

        /// <summary>Bir dusman dogurur/tasir. Yapacak is yoksa false.</summary>
        private bool SpawnStep()
        {
            Recount();
            int alive = 0;
            for (int k = 0; k < KindCount; k++) alive += _aliveWorld[k];

            // 1) Oncelik: oyuncunun cevresi
            int localKind = -1, localDeficit = 0;
            for (int k = 0; k < KindCount; k++)
            {
                int d = LocalTarget((Kind)k) - _aliveLocal[k];
                if (d > localDeficit && PrefabFor((Kind)k) != null) { localDeficit = d; localKind = k; }
            }
            if (localKind >= 0)
            {
                var kind = (Kind)localKind;
                bool worldFull = _aliveWorld[localKind] >= WorldTarget(kind) || alive >= maxAliveTotal;
                if (worldFull)
                {
                    // Uzaktaki bos birini oyuncunun yakinina tasi (o bolgede zaten kimse onu gormuyor).
                    var far = FindRelocatable(kind);
                    if (far != null && TryRingPosition(out var p)) { far.Despawn(); SpawnAt(kind, p); return true; }
                }
                else if (TryRingPosition(out var p) || TryFallbackPosition(kind, out p))
                {
                    SpawnAt(kind, p);
                    return true;
                }
            }

            // 2) Bekci bolgeleri: yuvalar, kontrol noktasi... cevrelerinde her zaman birkac dusman
            if (alive < maxAliveTotal && TrySpawnGuard())
                return true;

            // 3) Harita geneli nufus
            if (alive >= maxAliveTotal) return false;
            int worldKind = -1, worldDeficit = 0;
            for (int k = 0; k < KindCount; k++)
            {
                if (k == (int)Kind.Elite) continue; // elit sadece oyuncunun cevresinde belirir
                int d = WorldTarget((Kind)k) - _aliveWorld[k];
                if (d > worldDeficit && PrefabFor((Kind)k) != null) { worldDeficit = d; worldKind = k; }
            }
            if (worldKind < 0) return false;

            var wk = (Kind)worldKind;
            if (wk == Kind.Suru && _phase != DayNightPhase.Day && TryNestWorldPosition(out var np))
            {
                SpawnAt(wk, np);
                return true;
            }
            if (TryWorldPosition(out var wp) || TryFallbackPosition(wk, out wp))
            {
                SpawnAt(wk, wp);
                return true;
            }
            return false;
        }

        private EnemyController FindRelocatable(Kind kind)
        {
            EnemyController best = null; float bestDist = relocateMinDistance;
            foreach (var e in _active)
            {
                if (e == null || e.IsDead || e.IsEngaged || e.IsRetreating || _kindOf[e] != kind) continue;
                float d = e.DistanceToPlayer();
                if (d <= bestDist) continue;
                if (PlayerVisibility.IsVisible(e.transform.position, 1.6f)) continue;
                best = e; bestDist = d;
            }
            return best;
        }

        private bool IsValidSpawn(Vector3 p, float minDistFromPlayer, bool checkHeight)
        {
            Vector3 c = _player.position;
            float flat = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.z));
            if (flat < minDistFromPlayer) return false;
            if (checkHeight && Mathf.Abs(p.y - c.y) > maxHeightDifference) return false;
            if (InSafeZone(p)) return false;
            if (PlayerVisibility.IsVisible(p, 1.8f)) return false;
            return true;
        }

        private bool TryRingPosition(out Vector3 position)
        {
            Vector3 center = _player.position;
            for (int i = 0; i < maxSpawnAttemptsPerSpawn; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                Vector3 candidate = center + new Vector3(dir.x, 0f, dir.y) * Random.Range(minSpawnDistance, maxSpawnDistance);
                if (!NavMesh.SamplePosition(candidate, out var hit, 6f, NavMesh.AllAreas)) continue;
                if (!IsValidSpawn(hit.position, minSpawnDistance * 0.9f, true)) continue;
                position = hit.position;
                return true;
            }
            position = default;
            return false;
        }

        private bool TryWorldPosition(out Vector3 position)
        {
            for (int i = 0; i < maxSpawnAttemptsPerSpawn; i++)
            {
                if (!RandomNavMeshPoint(out var p)) break;
                if (!NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas)) continue;
                if (!IsValidSpawn(hit.position, minSpawnDistance, false)) continue;
                position = hit.position;
                return true;
            }
            position = default;
            return false;
        }

        private bool TryFallbackPosition(Kind kind, out Vector3 position)
        {
            var points = (kind == Kind.Wolf && wolfSpawnPoints != null && wolfSpawnPoints.Length > 0) ? wolfSpawnPoints : spawnPoints;
            position = default;
            if (points == null || points.Length == 0) return false;

            for (int i = 0; i < 4; i++)
            {
                var pt = points[Random.Range(0, points.Length)];
                if (pt == null) continue;
                Vector3 c = pt.position;
                if (kind == Kind.Wolf && wolfSpawnScatterRadius > 0f)
                {
                    Vector2 o = Random.insideUnitCircle * wolfSpawnScatterRadius;
                    c += new Vector3(o.x, 0f, o.y);
                }
                if (!NavMesh.SamplePosition(c, out var hit, 8f, NavMesh.AllAreas)) continue;
                if (PlayerVisibility.IsVisible(hit.position, 1.8f)) continue;
                position = hit.position;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ Bozulma yuvalari

        private int PhaseIndex() => _phase == DayNightPhase.Day ? 0 : _phase == DayNightPhase.Dusk ? 1 : 2;

        /// <summary>Bu tip icin tum bekci bolgelerinin (yuva, kontrol noktasi...) toplam hedefi.</summary>
        private int GuardTargetFor(Kind kind)
        {
            int n = 0;
            foreach (var site in EnemyGuardSites.All)
                if (site != null && (int)site.GuardKind == (int)kind) n += site.GuardTarget(PhaseIndex());
            return n;
        }

        /// <summary>Bekcisi eksik ilk bolgeye, oyuncunun gormedigi bir noktada bekci dogurur ve tasmaya baglar.</summary>
        private bool TrySpawnGuard()
        {
            foreach (var site in EnemyGuardSites.All)
            {
                if (site == null) continue;
                var kind = (Kind)(int)site.GuardKind;
                if (PrefabFor(kind) == null || _aliveWorld[(int)kind] >= WorldTarget(kind)) continue;
                int near = 0;
                foreach (var e in _active)
                    if (e != null && !e.IsDead && !e.IsRetreating && _kindOf[e] == kind && site.Contains(e.transform.position, 6f)) near++;
                if (near >= site.GuardTarget(PhaseIndex())) continue;

                for (int i = 0; i < 3; i++)
                {
                    if (!site.TryGetSpawnPoint(out var p)) continue;
                    if (!IsValidSpawn(p, minSpawnDistance * 0.6f, false)) continue;
                    SpawnAt(kind, p);
                    var guard = _active[_active.Count - 1];
                    if (guard != null) guard.SetLeash(site.Center, site.LeashRadius);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Gece harita geneli dogan Suru'lerin bir kismi yuvadan cikar (tasmasiz, dagilirlar).</summary>
        private bool TryNestWorldPosition(out Vector3 position)
        {
            position = default;
            if (CorruptionNest.All.Count == 0) return false;
            var nest = CorruptionNest.All[Random.Range(0, CorruptionNest.All.Count)];
            if (nest == null || Random.value > nest.WorldSpawnShare) return false;
            return nest.TryGetSpawnPoint(out position) && IsValidSpawn(position, minSpawnDistance, false);
        }

        private bool InSafeZone(Vector3 p)
        {
            if (safeZones == null) return false;
            foreach (var z in safeZones)
                if (z != null && (z.position - p).sqrMagnitude < safeZoneRadius * safeZoneRadius) return true;
            return false;
        }

        private GameObject PrefabFor(Kind kind) => kind switch
        {
            Kind.Oncu => oncuPrefab,
            Kind.Suru => suruPrefab,
            Kind.Elite => elitePrefab,
            _ => wolfPrefab
        };

        private void SpawnAt(Kind kind, Vector3 position)
        {
            Vector3 away = position - _player.position; away.y = 0f;
            var rot = away.sqrMagnitude > 0.01f ? Quaternion.LookRotation(away) : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            Spawn(kind, position, rot, CurrentDifficultyMultiplier());
        }

        private EnemyController Spawn(Kind kind, Vector3 position, Quaternion rotation, float difficultyMultiplier)
        {
            var prefab = PrefabFor(kind);
            if (prefab == null) return null;

            EnemyController enemy = null;
            if (usePooling && _pools.TryGetValue(prefab, out var pool))
            {
                while (pool.Count > 0 && enemy == null) enemy = pool.Dequeue(); // yok edilmis olanlari atla
            }

            if (enemy != null)
            {
                enemy.ResetForPool(position, rotation);
            }
            else
            {
                var go = Instantiate(prefab, position, rotation);
                enemy = go.GetComponent<EnemyController>();
                if (enemy == null)
                {
                    Debug.LogError($"[EnemySpawner] {prefab.name} uzerinde EnemyController yok.");
                    Destroy(go);
                    return null;
                }
                _sourceOf[enemy] = prefab;
                _kindOf[enemy] = kind;
                if (usePooling) enemy.Released = Release;
            }

            enemy.ApplyDifficultyScale(difficultyMultiplier);
            _active.Add(enemy);

            if (logSpawns)
                Debug.Log($"[EnemySpawner] {kind} dogdu: {position} (oyuncuya {Vector3.Distance(position, _player != null ? _player.position : position):F0} m)");
            return enemy;
        }

        private void Release(EnemyController enemy)
        {
            _active.Remove(enemy);
            enemy.gameObject.SetActive(false);
            if (_sourceOf.TryGetValue(enemy, out var prefab))
            {
                if (!_pools.TryGetValue(prefab, out var pool)) _pools[prefab] = pool = new Queue<EnemyController>();
                pool.Enqueue(enemy);
            }
        }

        private void CleanupDestroyed()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var e = _active[i];
                if (e != null) continue;
                // Havuz kapaliyken Destroy edilenler: listeden ve sozluklerden temizle.
                _active.RemoveAt(i);
                _kindOf.Remove(e);
                _sourceOf.Remove(e);
            }
        }

        // ------------------------------------------------------------------ gece avi

        private void UpdateHunts()
        {
            _huntTimer -= Time.deltaTime;
            if (_huntTimer > 0f) return;
            _huntTimer = Random.Range(huntIntervalRange.x, huntIntervalRange.y);

            Vector3 target;
            if (Time.time - _lastNoiseTime <= huntNoiseMemory)
            {
                target = _lastNoisePosition;
            }
            else
            {
                // Tam yerini bilmiyorlar: oyuncunun 10-20 m cevresinde ararlar.
                Vector2 o = Random.insideUnitCircle.normalized * Random.Range(10f, 20f);
                target = _player.position + new Vector3(o.x, 0f, o.y);
            }

            var recruits = new List<EnemyController>();
            foreach (var e in _active)
            {
                if (e == null || e.IsDead || e.IsEngaged || e.IsRetreating) continue;
                var k = _kindOf[e];
                if (k != Kind.Suru && k != Kind.Wolf) continue;
                if (e.DistanceToPlayer() > huntRecruitRadius) continue;
                recruits.Add(e);
            }
            recruits.Sort((a, b) => a.DistanceToPlayer().CompareTo(b.DistanceToPlayer()));

            int sent = 0;
            foreach (var e in recruits)
            {
                if (sent >= huntGroupSize) break;
                if (e.Hunt(target)) sent++;
            }
            if (sent > 0) Debug.Log($"[EnemySpawner] Gece avi: {sent} dusman {target} civarini ariyor.");
        }

        // ------------------------------------------------------------------ test

        private void SpawnTestWolf()
        {
            if (wolfPrefab == null || _player == null) return;
            Vector3 desired = _player.position + _player.forward * testSpawnDistanceFromPlayer;
            if (NavMesh.SamplePosition(desired, out var hit, testSpawnDistanceFromPlayer + 5f, NavMesh.AllAreas)) desired = hit.position;
            Spawn(Kind.Wolf, desired, Quaternion.identity, 1f);
            Debug.Log($"[EnemySpawner] TEST: Kurt oyuncunun {testSpawnDistanceFromPlayer}m onune dogdu ({testSpawnKey}).");
        }
    }
}
