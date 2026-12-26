using UnityEngine;

namespace Project.Gameplay.Player
{
    /// <summary>
    /// Ellerin ve tuttugu esyanin agirligi: donuste geriden gelme, ziplama/inis, kosarken indirme,
    /// duvara yaklasinca geri cekme ve nisandayken geri tepme. Yalnizca kol modelini oynatir; kursunun
    /// yonu her zaman kameradan gelir. FPArmsRig kendisi ekler ve sonucu kollara uygular.
    /// </summary>
    public class ViewmodelMotion : MonoBehaviour
    {
        [Header("Donuste gecikme")]
        [Tooltip("Saniyede 100 derece donuste ellerin geride kaldigi aci.")]
        [SerializeField] private float lagPer100 = 1.6f;
        [SerializeField] private float maxLag = 4.5f;
        [SerializeField] private float stiffness = 130f;
        [SerializeField] private float damping = 17f;

        [Header("Yuruyus ve ziplama")]
        [Tooltip("Yana ya da ileri giderken ellerin ters yone kaymasi (metre).")]
        [SerializeField] private float moveShift = 0.008f;
        [Tooltip("Kamera cokmesinin ellere ek etkisi.")]
        [SerializeField] private float landFollow = 0.35f;
        [SerializeField] private float airShift = 0.0025f;

        [Header("Kosarken indirme")]
        [SerializeField] private Vector3 sprintPosition = new Vector3(-0.01f, -0.005f, 0f);
        [SerializeField] private Vector3 sprintRotation = new Vector3(2.5f, -6f, 4f);

        [Tooltip("Kosu bitince silahin one savrulma hizi (derece/sn).")]
        [SerializeField] private float stopSwing = 55f;

        [Header("Duvara yaklasinca")]
        [Tooltip("Duvar bu mesafeden yakinsa eller geri cekilmeye baslar (metre).")]
        [SerializeField] private float wallStart = 0.95f;
        [Tooltip("Bu mesafede tamamen cekilmis olur.")]
        [SerializeField] private float wallFull = 0.5f;
        [SerializeField] private Vector3 wallPosition = new Vector3(-0.01f, -0.02f, -0.07f);
        [SerializeField] private Vector3 wallRotation = new Vector3(8f, -10f, 0f);

        [Header("Engelden atlarken")]
        [Tooltip("Eller engele bastirir gibi asagi iner.")]
        [SerializeField] private Vector3 vaultPosition = new Vector3(-0.03f, 0.005f, 0f);
        [SerializeField] private Vector3 vaultRotation = new Vector3(3f, -14f, 14f);

        [Header("Nisan")]
        [Tooltip("Nisandayken sallanma ve gecikmenin kalan orani.")]
        [Range(0f, 1f)] [SerializeField] private float aimLeftover = 0.25f;
        [Tooltip("Nisanda silahin asagi alinmasi (derece): gezin ust kenari nisan noktasinin hemen altinda kalsin.")]
        [SerializeField] private float aimDrop = 1.15f;
        [SerializeField] private float aimKickBack = 0.028f;
        [SerializeField] private float aimKickUp = 5.5f;

        // Kollarin donme merkezi: kabaca dirsek/omuz arasi, kamera uzayinda.
        private static readonly Vector3 Pivot = new Vector3(0.08f, -0.22f, 0.12f);

        private FirstPersonController _player;
        private Vector3 _lag, _lagVelocity;      // x pitch, y yaw, z roll (derece)
        private Vector3 _shift;
        private float _sprint, _wall, _kick, _kickVelocity, _raised;
        private bool _wasSprinting;
        private CanvasGroup _crosshair;
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        /// <summary>0 = serbest, 1 = duvara dayali, eller cekilmis.</summary>
        public float WallRetract => _wall;
        public float SprintLower => _sprint;
        public Vector3 Lag => _lag;
        public float Kick => _kick;

        private void Start()
        {
            _player = GetComponentInParent<FirstPersonController>();
            var cross = GameObject.Find("Crosshair");
            if (cross != null)
            {
                _crosshair = cross.GetComponent<CanvasGroup>();
                if (_crosshair == null) _crosshair = cross.AddComponent<CanvasGroup>();
                _crosshair.blocksRaycasts = false;
            }
        }

        /// <summary>Atis: kosudan inik silah hemen kalkar; nisandaysa eller geri teper (ates klibi nisanda oynamaz).</summary>
        public void OnFire(bool aiming)
        {
            _raised = 0.6f;
            if (aiming) _kickVelocity += 38f;
        }

        /// <summary>Kol modelinin duragan yerini (kamera uzayi) hareketle birlestirir. FPArmsRig LateUpdate'te cagirir.</summary>
        public void Apply(ref Vector3 position, ref Quaternion rotation)
        {
            if (_player == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if (dt > 0f) Step(dt);

            float aim = _player.AimBlend;
            float loose = Mathf.Lerp(1f, aimLeftover, aim);
            // Tabancada kosu pozu klibin kendisinde (kollar salinir); ustune sabit egim eklemek onu bozar.
            bool pistol = HeldItemAnimator.Active != null && HeldItemAnimator.Active.Current == HeldItemAnimator.Item.Pistol;
            float sprint = pistol ? 0f : Mathf.SmoothStep(0f, 1f, _sprint), wall = Mathf.SmoothStep(0f, 1f, _wall);

            float vault = _player.VaultBlend;
            if (_player.IsVaulting) wall = 0f;

            Vector3 angles = _lag * loose + sprintRotation * sprint + wallRotation * wall + vaultRotation * vault + new Vector3(-aimKickUp * _kick, 0f, 0f);
            Vector3 offset = _shift * loose + sprintPosition * sprint + wallPosition * wall + vaultPosition * vault + new Vector3(0f, 0f, -aimKickBack * _kick);

            Quaternion turn = Quaternion.Euler(angles);
            position = turn * (position - Pivot) + Pivot + offset;
            rotation = turn * rotation;
            // Kamera merkezinden dondurmek silahi ekranda kaydirir ama namlunun ustunden bakisi bozmaz.
            Quaternion drop = Quaternion.Euler(aimDrop * Mathf.SmoothStep(0f, 1f, aim), 0f, 0f);
            position = drop * position;
            rotation = drop * rotation;
            if (_crosshair != null) _crosshair.alpha = 1f - Mathf.Clamp01(aim * 1.6f);
        }

        private void Step(float dt)
        {
            // Donuste geride kalma: hedef aci donus hiziyla orantili, yay yumusakca kovalar ve hafif tasar.
            Vector2 look = _player.LookVelocity;
            float side = Vector3.Dot(_player.PlanarVelocity, _player.transform.right);
            float forward = Vector3.Dot(_player.PlanarVelocity, _player.transform.forward);
            Vector3 target = new Vector3(
                Mathf.Clamp(-look.y * lagPer100 * 0.01f, -maxLag, maxLag),
                Mathf.Clamp(-look.x * lagPer100 * 0.01f, -maxLag, maxLag),
                Mathf.Clamp(look.x * lagPer100 * 0.006f - side * 0.35f, -maxLag, maxLag));
            // Yaylar kucuk adimlarla hesaplanir: dusuk kare hizinda da ayni hissettirir.
            int steps = Mathf.CeilToInt(dt / 0.004f);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                _lagVelocity += ((target - _lag) * stiffness - _lagVelocity * damping) * h;
                _lag += _lagVelocity * h;
                _kickVelocity += (-_kick * 420f - _kickVelocity * 26f) * h;
                _kick = Mathf.Clamp(_kick + _kickVelocity * h, -0.2f, 1.2f);
            }

            Vector3 shift = new Vector3(-side * moveShift * 0.22f, -Mathf.Clamp(_player.VerticalVelocity, -6f, 6f) * airShift, -forward * moveShift * 0.12f);
            _shift = Vector3.Lerp(_shift, shift, 1f - Mathf.Exp(-9f * dt));
            _shift.y += _player.CameraDip * landFollow * dt * 9f;

            _raised -= dt;
            // Kosudan cikis: silah hizla one savrulup yaylanarak toparlanir.
            if (_wasSprinting && !_player.IsSprinting && _player.AimBlend < 0.1f) { _lagVelocity.x += stopSwing; _lagVelocity.z -= stopSwing * 0.35f; }
            _wasSprinting = _player.IsSprinting;

            bool lower = _player.IsSprinting && _raised <= 0f && _player.AimBlend < 0.1f;
            _sprint = Mathf.MoveTowards(_sprint, lower ? 1f : 0f, dt / (lower ? 0.28f : 0.16f));

            float wallTarget = Mathf.InverseLerp(wallStart, wallFull, WallDistance());
            _wall = Mathf.MoveTowards(_wall, wallTarget, dt / 0.18f);
        }

        private float WallDistance()
        {
            var cam = transform.parent;
            if (cam == null) return wallStart;
            int n = Physics.SphereCastNonAlloc(cam.position, 0.08f, cam.forward, _hits, wallStart, ~0, QueryTriggerInteraction.Ignore);
            float best = wallStart;
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (_hits[i].distance >= best || _hits[i].distance <= 0f || c.transform.IsChildOf(_player.transform)) continue;
                if (c.GetComponentInParent<IDamageable>() != null) continue;   // dusman yaklasinca silah inmesin
                best = _hits[i].distance;
            }
            return best;
        }
    }
}
