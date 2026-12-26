using System.Linq;
using UnityEngine;
using Project.Core;

namespace Project.Gameplay.Player
{
    /// <summary>
    /// Yorulunca duyulan nefes: dayaniklilik azaldikca siklasir ve yukselir, dinlendikce yavaslayip kesilir.
    /// Sesler Resources/Nefes klasorunden adina gore yuklenir: Hafif_Al, Hafif_Ver, Agir_Al, Agir_Ver.
    /// FirstPersonController kendisi ekler.
    /// </summary>
    public class PlayerBreath : MonoBehaviour
    {
        [Tooltip("Nefes, dayaniklilik bu oranin altina inince baslar (0-1).")]
        [Range(0f, 1f)] [SerializeField] private float startBelow = 0.5f;
        [Range(0f, 1f)] [SerializeField] private float breathVolume = 0.55f;
        [Tooltip("Yorgunluk bunu gecince sert nefese doner (0-1).")]
        [Range(0f, 1f)] [SerializeField] private float heavyAbove = 0.55f;
        [Tooltip("Hafif yorgunken iki nefes arasindaki bosluk (saniye).")]
        [SerializeField] private float calmPause = 0.7f;
        [Tooltip("Nefes nefeseyken iki nefes arasindaki bosluk (saniye).")]
        [SerializeField] private float heavyPause = 0.05f;

        private PlayerStamina _stamina;
        private AudioSource _audio;
        private AudioClip[] _calmIn, _calmOut, _heavyIn, _heavyOut;
        private AudioClip _last, _lastIn, _lastOut;
        private float _timer;
        private bool _nextIsInhale = true;
        private bool _heavy;
        private bool _dead;

        /// <summary>0 = dinc, 1 = nefes nefese. Kamera da bunu kullanir.</summary>
        public float Strain { get; private set; }
        /// <summary>En son calinan nefes (test icin).</summary>
        public string LastClipName => _last != null ? _last.name : "";

        private void Awake()
        {
            _stamina = GetComponent<PlayerStamina>();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;

            var all = UnityEngine.Resources.LoadAll<AudioClip>("Nefes");
            AudioClip[] Pick(string prefix) => all.Where(c => c.name.StartsWith(prefix)).ToArray();
            _calmIn = Pick("Hafif_Al"); _calmOut = Pick("Hafif_Ver");
            _heavyIn = Pick("Agir_Al"); _heavyOut = Pick("Agir_Ver");
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerDiedEvent>(OnDied);
            EventBus.Subscribe<PlayerRespawnedEvent>(OnRespawned);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerDiedEvent>(OnDied);
            EventBus.Unsubscribe<PlayerRespawnedEvent>(OnRespawned);
        }

        private void OnRespawned(PlayerRespawnedEvent evt) => _dead = false;

        private void OnDied(PlayerDiedEvent evt)
        {
            _audio.Stop();
            Strain = 0f;
            _nextIsInhale = true;
            _dead = true;
        }

        private void Update()
        {
            if (_stamina == null || _dead) return;
            float fraction = _stamina.CurrentStamina / _stamina.MaxStamina;
            float target = _stamina.IsExhausted ? 1f : Mathf.Clamp01((startBelow - fraction) / startBelow);
            // Nefes hemen kesilmez: hizli yukselir, yavas iner.
            Strain = Mathf.MoveTowards(Strain, target, (target > Strain ? 1.5f : 0.3f) * Time.deltaTime);

            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            if (_nextIsInhale && Strain < 0.05f) return;   // alinan nefes mutlaka verilir, sonra susar

            if (_nextIsInhale) _heavy = Strain >= heavyAbove;   // al-ver cifti ayni sertlikte olsun
            var clips = _nextIsInhale ? (_heavy ? _heavyIn : _calmIn) : (_heavy ? _heavyOut : _calmOut);
            if (clips.Length == 0) { _timer = 1f; return; }

            int i = Random.Range(0, clips.Length);
            if (clips[i] == (_nextIsInhale ? _lastIn : _lastOut) && clips.Length > 1) i = (i + 1) % clips.Length;
            _last = clips[i];
            if (_nextIsInhale) _lastIn = _last; else _lastOut = _last;
            _audio.pitch = Random.Range(0.96f, 1.04f);
            _audio.PlayOneShot(_last, breathVolume * Mathf.Lerp(0.5f, 1f, Strain));

            // Verilen nefesin kuyrugu sonraki alisin altinda kalabilir; bosluk yorgunlukla kapanir.
            float length = Mathf.Min(_last.length, 0.95f) / _audio.pitch;
            float pause = _nextIsInhale ? 0f : Mathf.Lerp(calmPause, heavyPause, Strain) * Random.Range(0.85f, 1.15f);
            _timer = length * 0.93f + pause;
            _nextIsInhale = !_nextIsInhale;
        }
    }
}
