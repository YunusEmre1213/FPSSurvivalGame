using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Project.Core;
using Project.Gameplay.Player;

namespace Project.Systems
{
    /// <summary>
    /// ADAPT canli-adaptasyon hatti - Adim 2 + Adim 3.
    ///
    /// TelemetryListener'in CSV'ye yazdigi olaylarin AYNISINI dinler, ama CSV'ye
    /// hic yazmaz - bunun yerine son "pencere" (bir onceki Dusk'tan bu yana gecen
    /// sure) icin bir davranis ozeti biriktirir. Her Day->Dusk gecisinde (Night
    /// BASLAMADAN ONCE, EnemySpawner henuz o gecenin dalgasini spawn etmeden)
    /// bu ozeti ADAPT karar servisine (adapt_server.py, /adapt endpoint'i) HTTP
    /// ile POST eder, donen yeni zorluk carpanini EventBus uzerinden yayinlar
    /// (DifficultyAdjustedEvent) ve pencereyi sifirlar. Boylece karar, Night
    /// basladiginda EnemySpawner'a zaten ulasmis oluyor.
    ///
    /// TelemetryListener ile bu script birbirinden TAMAMEN BAGIMSIZ calisir -
    /// ikisi de ayni EventBus olaylarina abone olur, biri arsiv/arastirma verisi
    /// (CSV) icin, digeri canli karar (HTTP) icin. Boylece ikisi birbirine
    /// karismaz; TelemetryListener'a dokunmuyoruz.
    ///
    /// Adim 4'te: enemy spawn sistemi DifficultyAdjustedEvent'e abone olup
    /// kendi difficultyMultiplier degerini bununla guncelleyecek - bu dosyada
    /// degisiklik gerekmeyecek.
    /// </summary>
    public class PlayerBehaviorWindowTracker : MonoBehaviour
    {
        [Header("Referanslar (bos birakilirsa TelemetryListener'daki gibi otomatik aranir)")]
        [Tooltip("Bos birakilirsa 'Player' tag'li objeden otomatik alinir.")]
        [SerializeField] private Transform player;
        [Tooltip("Us/kamp konumu - ELLE ATAMAN GEREKIYOR (TelemetryListener'daki gibi).")]
        [SerializeField] private Transform baseTransform;
        [SerializeField] private PlayerNeeds playerNeeds;
        [SerializeField] private PlayerStamina playerStamina;

        [Header("ADAPT karar servisi")]
        [Tooltip("adapt_server.py calisirken dinledigi adres - degistirmen gerekmez.")]
        [SerializeField] private string adaptServerUrl = "http://127.0.0.1:5005/adapt";
        [Tooltip("Sunucu bu sureden uzun cevap vermezse istek iptal edilir, oyun kilitlenmez.")]
        [SerializeField] private int requestTimeoutSeconds = 5;

        // --- O anki durum (pencere sifirlaninca da SIFIRLANMAZ, surekli guncel tutulur) ---
        private float _health = 100f;
        private float _maxHealth = 100f;
        private float _currentDifficultyMultiplier = 1f;

        // --- Pencere boyunca biriken sayaclar (ResetWindow() ile sifirlanir) ---
        private int _woodTotal;
        private int _huntCount;
        private int _meatTotal;
        private int _consumeCount;
        private float _hungerRestoredTotal;
        private float _thirstRestoredTotal;
        private int _sicknessCount;
        private int _damageEvents;
        private float _damageTotal;
        private int _killsTotal;

        public int NightsSurvived { get; private set; }

        // TelemetryListener'daki session_id'den BAGIMSIZ, ayni yontemle uretilen bir
        // kimlik - sadece adapt_server.py'nin karar loglarinda ("bu karar hangi
        // oturuma ait") ayirt edici bir etiket olarak kullaniliyor.
        private string _sessionId;

        private void Awake()
        {
            _sessionId = Guid.NewGuid().ToString("N").Substring(0, 8);

            if (player == null)
            {
                var playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null)
                {
                    player = playerObj.transform;
                    if (playerNeeds == null) playerNeeds = playerObj.GetComponent<PlayerNeeds>();
                    if (playerStamina == null) playerStamina = playerObj.GetComponent<PlayerStamina>();
                }
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<DayNightPhaseChangedEvent>(OnDayNightPhaseChanged);
            EventBus.Subscribe<TreeChoppedEvent>(OnTreeChopped);
            EventBus.Subscribe<AnimalDiedEvent>(OnAnimalHunted);
            EventBus.Subscribe<ItemConsumedEvent>(OnItemConsumed);
            EventBus.Subscribe<PlayerHealthChangedEvent>(OnPlayerHealthChanged);
            EventBus.Subscribe<PlayerDamagedEvent>(OnPlayerDamaged);
            EventBus.Subscribe<EnemyKilledEvent>(OnEnemyKilled);
            EventBus.Subscribe<EnemyWaveSpawnedEvent>(OnEnemyWaveSpawned);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<DayNightPhaseChangedEvent>(OnDayNightPhaseChanged);
            EventBus.Unsubscribe<TreeChoppedEvent>(OnTreeChopped);
            EventBus.Unsubscribe<AnimalDiedEvent>(OnAnimalHunted);
            EventBus.Unsubscribe<ItemConsumedEvent>(OnItemConsumed);
            EventBus.Unsubscribe<PlayerHealthChangedEvent>(OnPlayerHealthChanged);
            EventBus.Unsubscribe<PlayerDamagedEvent>(OnPlayerDamaged);
            EventBus.Unsubscribe<EnemyKilledEvent>(OnEnemyKilled);
            EventBus.Unsubscribe<EnemyWaveSpawnedEvent>(OnEnemyWaveSpawned);
        }

        private void OnDayNightPhaseChanged(DayNightPhaseChangedEvent evt)
        {
            // BILEREK Night'ta degil, Dusk'ta tetikliyoruz: EnemySpawner, Night
            // basladigi an SENKRON olarak o gecenin dalgasini spawn ediyor - HTTP
            // yanitimiz oraya yetismez. Dusk, Night'tan once gelen bir faz oldugu
            // icin HTTP round-trip'in (yerel agda cok hizli olsa da) tamamlanip
            // DifficultyAdjustedEvent'in EnemySpawner'a ulasmasi icin yeterli pay
            // birakiyor - boylece karar, SONRAKI degil O GECENIN spawn'ini etkiler.
            if (evt.NewPhase.ToString() == "Dusk")
            {
                StartCoroutine(SendSnapshotAndApplyDecision());
            }
        }

        /// <summary>
        /// O ana kadarki pencere ozetini ADAPT karar servisine POST eder, yaniti
        /// bekler ve karari uygular. Sunucuya ulasilamazsa (kapaliysa, zaman asimina
        /// ugrarsa) zorluk degismeden birakilir - oyunu ASLA kilitlemez/durdurmaz.
        /// Istegin sonucu ne olursa olsun pencere sifirlanir (yeni gun basliyor).
        /// </summary>
        private IEnumerator SendSnapshotAndApplyDecision()
        {
            var snapshot = GetSnapshot();
            string json = JsonUtility.ToJson(snapshot);

            using (var request = new UnityWebRequest(adaptServerUrl, "POST"))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = requestTimeoutSeconds;

                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    var decision = JsonUtility.FromJson<DirectorDecisionResponse>(request.downloadHandler.text);
                    ApplyDecision(decision);
                }
                else
                {
                    Debug.LogWarning($"[PlayerBehaviorWindowTracker] ADAPT servisine ulasilamadi ({request.error}) - zorluk degismeden devam ediyor.");
                }
            }

            ResetWindow();
        }

        private void ApplyDecision(DirectorDecisionResponse decision)
        {
            _currentDifficultyMultiplier = decision.difficulty_multiplier;
            Debug.Log($"[PlayerBehaviorWindowTracker] Yeni zorluk carpani: {decision.difficulty_multiplier} ({decision.reasoning})");

            // Adim 4'te enemy spawn sistemi bu olaya abone olup kendi
            // difficultyMultiplier degerini bununla guncelleyecek.
            EventBus.Publish(new DifficultyAdjustedEvent(decision.difficulty_multiplier, decision.reasoning));
        }

        private void OnTreeChopped(TreeChoppedEvent evt)
        {
            _woodTotal += evt.WoodAmount;
        }

        private void OnAnimalHunted(AnimalDiedEvent evt)
        {
            _huntCount++;
            _meatTotal += evt.MeatAmount;
        }

        private void OnItemConsumed(ItemConsumedEvent evt)
        {
            _consumeCount++;
            _hungerRestoredTotal += evt.HungerRestore;
            _thirstRestoredTotal += evt.ThirstRestore;
            if (evt.CausedSickness) _sicknessCount++;
        }

        private void OnPlayerHealthChanged(PlayerHealthChangedEvent evt)
        {
            _health = evt.CurrentHealth;
            _maxHealth = evt.MaxHealth;
        }

        private void OnPlayerDamaged(PlayerDamagedEvent evt)
        {
            _damageEvents++;
            _damageTotal += evt.Amount;
        }

        private void OnEnemyKilled(EnemyKilledEvent evt)
        {
            _killsTotal++;
        }

        private void OnEnemyWaveSpawned(EnemyWaveSpawnedEvent evt)
        {
            _currentDifficultyMultiplier = evt.DifficultyMultiplier;
            NightsSurvived = evt.NightsSurvived;
        }

        /// <summary>O ana kadarki pencerenin ozetini dondurur (sifirlamaz - ResetWindow()'u AYRI cagirman lazim).</summary>
        public BehaviorWindowSnapshot GetSnapshot()
        {
            float distanceFromBase = (player != null && baseTransform != null)
                ? Vector3.Distance(player.position, baseTransform.position)
                : -1f;

            return new BehaviorWindowSnapshot
            {
                session_id = _sessionId,
                nights_survived = NightsSurvived,
                current_difficulty_multiplier = _currentDifficultyMultiplier,
                current_health = _health,
                current_max_health = _maxHealth,
                current_hunger = playerNeeds != null ? playerNeeds.Hunger : -1f,
                current_thirst = playerNeeds != null ? playerNeeds.Thirst : -1f,
                distance_from_base = distanceFromBase,
                wood_total = _woodTotal,
                hunt_count = _huntCount,
                meat_total = _meatTotal,
                consume_count = _consumeCount,
                hunger_restored_total = _hungerRestoredTotal,
                thirst_restored_total = _thirstRestoredTotal,
                sickness_count = _sicknessCount,
                damage_events = _damageEvents,
                damage_total = _damageTotal,
                kills_total = _killsTotal,
            };
        }

        /// <summary>
        /// Pencereyi sifirlar - bir sonraki gun/gece dongusu icin sayaclari temizler.
        /// Can/aclik/susuzluk/zorluk gibi "o anki durum" degerleri SIFIRLANMAZ (zaten
        /// surekli guncel tutuluyor), sadece bu pencere boyunca BIRIKEN sayimlar
        /// (odun, avlanma, hasar, oldurme vb.) sifirlanir.
        /// </summary>
        public void ResetWindow()
        {
            _woodTotal = 0;
            _huntCount = 0;
            _meatTotal = 0;
            _consumeCount = 0;
            _hungerRestoredTotal = 0f;
            _thirstRestoredTotal = 0f;
            _sicknessCount = 0;
            _damageEvents = 0;
            _damageTotal = 0f;
            _killsTotal = 0;
        }
    }

    /// <summary>
    /// adapt_server.py'nin /adapt endpoint'ine JSON olarak gonderilecek payload.
    /// Alan isimleri BILEREK adapt_server.py'deki decide_difficulty() fonksiyonunun
    /// bekledigi isimlerle ES ESLESECEK sekilde secildi (Adim 3'te JsonUtility.ToJson
    /// ile serilestirilip oyle gonderilecek).
    /// </summary>
    [System.Serializable]
    public class BehaviorWindowSnapshot
    {
        public string session_id;
        public int nights_survived;
        public float current_difficulty_multiplier;
        public float current_health;
        public float current_max_health;
        public float current_hunger;
        public float current_thirst;
        public float distance_from_base;
        public int wood_total;
        public int hunt_count;
        public int meat_total;
        public int consume_count;
        public float hunger_restored_total;
        public float thirst_restored_total;
        public int sickness_count;
        public int damage_events;
        public float damage_total;
        public int kills_total;

        // C# alan adlarini JSON'da snake_case olarak uretmek icin [SerializeField]
        // yerine dogrudan bu alan isimleriyle tanimladik - JsonUtility alan adini
        // oldugu gibi kullanir, bu yuzden alanlari zaten snake_case yazdik.
    }

    /// <summary>
    /// adapt_server.py'nin /adapt endpoint'inin DONDURDUGU JSON'un karsiligi.
    /// Alan adlari adapt_server.py'deki DirectorDecision ile BIREBIR ayni
    /// (difficulty_multiplier, delta_applied, reasoning).
    /// </summary>
    [System.Serializable]
    public class DirectorDecisionResponse
    {
        public float difficulty_multiplier;
        public float delta_applied;
        public string reasoning;
    }
}