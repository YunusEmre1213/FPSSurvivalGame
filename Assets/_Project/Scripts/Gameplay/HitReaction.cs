using UnityEngine;
using UnityEngine.AI;

namespace Project.Gameplay
{
    /// <summary>
    /// Vurulan canlinin gorunur tepkisi: kursunun geldigi yone dogru kisa bir sarsilma (model geriye yatar),
    /// hafif geri itilme, adimin kesilmesi ve bir anlik kirmizimsi parlama.
    /// Hazir "vurulma" animasyonu olmayan modellerde de calisir; animasyonun ustune eklenir.
    /// EnemyController ve AnimalController Awake'te bunu kendileri ekler.
    /// </summary>
    public class HitReaction : MonoBehaviour
    {
        [Tooltip("Vurulunca modelin geriye yatma acisi (derece).")]
        [SerializeField] private float leanAngle = 16f;
        [Tooltip("Geri itilme mesafesi (metre).")]
        [SerializeField] private float knockbackDistance = 0.35f;
        [Tooltip("Geri itilmenin suresi (saniye).")]
        [SerializeField] private float knockbackDuration = 0.12f;
        [Tooltip("Parlama suresi (saniye).")]
        [SerializeField] private float flashDuration = 0.08f;
        [SerializeField] private Color flashColor = new Color(1f, 0.32f, 0.26f, 1f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        // Bolgesel kemik sarsilmasi: animasyonun ustune eklenen kisa yaylar (kafa geri kopar, omuz savrulur, diz bukulur).
        private class BoneKick { public Transform Bone; public Vector3 Axis; public float Angle, Vel, Stiff, Damp; }
        private readonly System.Collections.Generic.List<BoneKick> _kicks = new System.Collections.Generic.List<BoneKick>();
        private Transform _bHead, _bNeck, _bChest, _bSpine, _bHips, _bLArm, _bRArm, _bLLeg, _bRLeg, _bLKnee, _bRKnee;
        private float _dip, _dipVel;

        private NavMeshAgent _agent;
        private EnemyRagdoll _ragdoll;
        private bool RagdollActive => _ragdoll != null && _ragdoll.IsActive;
        private Transform _model;
        private Quaternion _modelBaseRotation;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;

        // Yay: yatma acisi ve hizi
        private float _lean;
        private float _leanVelocity;
        private Vector3 _leanAxisLocal = Vector3.right;

        private Vector3 _knockDir;
        private float _knockTimer;
        private float _flashTimer;

        private float _staggerCooldown;
        private bool _staggerOnlyOnHeadshot;
        private float _nextStaggerTime;

        private Vector3 _modelBasePosition;
        private float _lift;

        // Olum itisi: ajan kapaliyken kok obje kursun yonunde kayar, zemine oturtulur.
        private Vector3 _deathDir;
        private float _deathTimer;
        private const float DeathPushDistance = 0.7f;
        private const float DeathPushDuration = 0.28f;

        /// <summary>Dusman tipine gore sersemleme ayari (EnemyController Awake'te cagirir).</summary>
        public void Configure(float staggerCooldown, bool staggerOnlyOnHeadshot)
        {
            _staggerCooldown = staggerCooldown;
            _staggerOnlyOnHeadshot = staggerOnlyOnHeadshot;
        }

        /// <summary>Modeli yerden kaldirir (sicrama yayi icin). 0 = normal.</summary>
        public void SetLift(float height)
        {
            if (_model == null) return;
            _lift = height;
            _model.localPosition = _modelBasePosition + Vector3.up * (height / Mathf.Max(0.01f, transform.lossyScale.y));
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _ragdoll = GetComponent<EnemyRagdoll>();
            var animator = GetComponentInChildren<Animator>();
            // Kok objeyi dondurmek NavMeshAgent ile kavga eder; sadece alt model objesini yatir.
            if (animator != null && animator.transform != transform)
            {
                _model = animator.transform;
                _modelBaseRotation = _model.localRotation;
                _modelBasePosition = _model.localPosition;
            }
            _bHead = Bone("Head"); _bNeck = Bone("Neck"); _bChest = Bone("UpperChest") ?? Bone("Chest"); _bSpine = Bone("Spine");
            _bHips = Bone("Hips"); _bLArm = Bone("LeftUpperArm"); _bRArm = Bone("RightUpperArm");
            _bLLeg = Bone("LeftUpperLeg"); _bRLeg = Bone("RightUpperLeg"); _bLKnee = Bone("LeftLowerLeg"); _bRKnee = Bone("RightLowerLeg");
            _renderers = GetComponentsInChildren<Renderer>(true);
            _mpb = new MaterialPropertyBlock();
        }

        private Transform Bone(string n) => Deep(transform, n);
        private static Transform Deep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = Deep(c, n); if (r != null) return r; }
            return null;
        }

        private void Kick(Transform bone, Vector3 axisWorld, float impulse, float stiff = 260f, float damp = 18f)
        {
            if (bone == null || axisWorld.sqrMagnitude < 0.0001f) return;
            var k = _kicks.Find(x => x.Bone == bone);
            if (k == null) { k = new BoneKick { Bone = bone }; _kicks.Add(k); }
            k.Axis = axisWorld.normalized; k.Vel += impulse; k.Stiff = stiff; k.Damp = damp;
        }

        /// <summary>Bolgeye gore kemik tepkisi. dir = kursun yonu (dunya).</summary>
        public void React(Vector3 direction, bool killed, HitRegion region)
        {
            React(direction, killed, region == HitRegion.Head);
            if (RagdollActive || killed) return;
            Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (flat.sqrMagnitude < 0.0001f) flat = -transform.forward;
            flat.Normalize();
            Vector3 tip = Vector3.Cross(Vector3.up, flat);          // bu eksende + donus: kursun yonune devrilme
            float side = Vector3.Dot(flat, transform.right);
            switch (region)
            {
                case HitRegion.Head:
                    Kick(_bHead, tip, 900f, 220f, 15f);              // kafa geri kopar
                    Kick(_bNeck, tip, 500f, 240f, 16f);
                    Kick(_bChest, tip, 250f);
                    break;
                case HitRegion.LeftArm:
                case HitRegion.RightArm:
                    // Omuz geriye savrulur, govde vurulan tarafa doner.
                    Kick(region == HitRegion.LeftArm ? _bLArm : _bRArm, tip, 1100f, 200f, 14f);
                    Kick(_bChest, Vector3.up, (region == HitRegion.LeftArm ? 1f : -1f) * 420f * Mathf.Sign(Vector3.Dot(flat, transform.forward) + 0.01f), 230f, 16f);
                    break;
                case HitRegion.LeftLeg:
                case HitRegion.RightLeg:
                    // Diz bukulur, kalca o tarafa coker; kisa bir "dizinin ustune dusme".
                    bool left = region == HitRegion.LeftLeg;
                    Kick(left ? _bLKnee : _bRKnee, transform.right, 900f, 200f, 14f);   // + donus: baldir geriye (diz bukulur)
                    Kick(_bHips, transform.forward, (left ? 1f : -1f) * 300f, 230f, 16f);
                    Kick(_bChest, tip, 260f);
                    _dipVel -= 2.2f;
                    break;
                default:
                    Kick(_bChest, tip, 650f, 230f, 16f);
                    Kick(_bSpine, tip, 350f, 240f, 17f);
                    Kick(_bHead, -tip, 300f, 260f, 18f);               // kafa geride kalir (kamci etkisi)
                    Kick(_bChest, Vector3.up, side * 260f, 240f, 17f);
                    break;
            }
        }

        private void UpdateBoneKicks(float dt)
        {
            for (int i = _kicks.Count - 1; i >= 0; i--)
            {
                var k = _kicks[i];
                k.Vel += (-k.Angle * k.Stiff - k.Vel * k.Damp) * dt;
                k.Angle += k.Vel * dt;
                k.Angle = Mathf.Clamp(k.Angle, -55f, 55f);
                if (k.Bone != null) k.Bone.rotation = Quaternion.AngleAxis(k.Angle, k.Axis) * k.Bone.rotation;
                if (Mathf.Abs(k.Angle) < 0.05f && Mathf.Abs(k.Vel) < 0.05f) _kicks.RemoveAt(i);
            }
            if (Mathf.Abs(_dip) > 0.001f || Mathf.Abs(_dipVel) > 0.001f)
            {
                _dipVel += (-_dip * 120f - _dipVel * 14f) * dt;
                _dip = Mathf.Clamp(_dip + _dipVel * dt, -0.22f, 0.05f);
                if (_model != null) _model.localPosition = _modelBasePosition + Vector3.up * ((_lift + _dip) / Mathf.Max(0.01f, transform.lossyScale.y));
            }
        }

        private void OnDisable()
        {
            _kicks.Clear(); _dip = 0f; _dipVel = 0f;
            _lean = 0f; _leanVelocity = 0f; _knockTimer = 0f; _deathTimer = 0f; _nextStaggerTime = 0f;
            if (_model != null) { _model.localRotation = _modelBaseRotation; _model.localPosition = _modelBasePosition; }
            _lift = 0f;
            ClearFlash();
        }

        /// <summary>Kursun isabeti. direction = kursunun gidis yonu (dunya).</summary>
        public void React(Vector3 direction, bool killed) => React(direction, killed, false);

        public void React(Vector3 direction, bool killed, bool headshot)
        {
            if (_ragdoll == null) _ragdoll = GetComponent<EnemyRagdoll>();
            // Fizikli cesette govdeyi fizik tasir; burada sadece parlama.
            if (RagdollActive) { _flashTimer = flashDuration; ApplyFlash(1f); return; }

            Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (flat.sqrMagnitude < 0.0001f) flat = -transform.forward;
            flat.Normalize();

            // Yatma ekseni: kursun yonune dik yatay eksen -> model kursunun gittigi yone devrilir.
            Vector3 axisWorld = Vector3.Cross(Vector3.up, flat);
            Transform space = _model != null && _model.parent != null ? _model.parent : transform;
            _leanAxisLocal = space.InverseTransformDirection(axisWorld).normalized;
            bool canStagger = killed || headshot || (!_staggerOnlyOnHeadshot && Time.time >= _nextStaggerTime);
            // Sersemletmeyen isabet de gorunur olsun: daha kucuk bir sarsilma.
            _leanVelocity += leanAngle * (killed ? 48f : (canStagger ? (headshot ? 44f : 36f) : 16f));

            if (killed)
            {
                _deathDir = flat;
                _deathTimer = DeathPushDuration;
            }
            else if (canStagger)
            {
                _nextStaggerTime = Time.time + _staggerCooldown;
                _knockDir = flat;
                _knockTimer = knockbackDuration;
                // Adimi kes: hizi neredeyse sifirla, ajan kendi ivmesiyle yeniden hizlanir (kisa sendeleme).
                if (_agent != null && _agent.enabled && _agent.isOnNavMesh) _agent.velocity *= 0.1f;
            }

            _flashTimer = flashDuration;
            ApplyFlash(1f);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (RagdollActive)
            {
                _knockTimer = 0f; _deathTimer = 0f; _leanVelocity = 0f;
                if (_flashTimer > 0f) { _flashTimer -= dt; if (_flashTimer <= 0f) ClearFlash(); else ApplyFlash(_flashTimer / flashDuration); }
                return;
            }

            if (_knockTimer > 0f)
            {
                float step = Mathf.Min(dt, _knockTimer);
                _knockTimer -= dt;
                if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                    _agent.Move(_knockDir * (knockbackDistance / knockbackDuration) * step);
            }

            if (_deathTimer > 0f)
            {
                float step = Mathf.Min(dt, _deathTimer);
                _deathTimer -= dt;
                float k = _deathTimer / DeathPushDuration;   // yavaslayarak dur
                Vector3 p = transform.position + _deathDir * (DeathPushDistance / DeathPushDuration) * 2f * k * step;
                if (Physics.Raycast(p + Vector3.up * 1f, Vector3.down, out var g, 3f, ~0, QueryTriggerInteraction.Ignore)
                    && !g.collider.transform.IsChildOf(transform))
                    p.y = g.point.y;
                transform.position = p;
            }

            if (_model != null && (Mathf.Abs(_lean) > 0.01f || Mathf.Abs(_leanVelocity) > 0.01f))
            {
                // Hafif sonumlu yay: hizla yatar, bir kez hafifce geri salinip yerine oturur.
                _leanVelocity += (-_lean * 320f - _leanVelocity * 22f) * dt;
                _lean += _leanVelocity * dt;
                _model.localRotation = Quaternion.AngleAxis(_lean, _leanAxisLocal) * _modelBaseRotation;
            }

            UpdateBoneKicks(dt);

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f) ClearFlash();
                else ApplyFlash(_flashTimer / flashDuration);
            }
        }

        private void ApplyFlash(float t)
        {
            foreach (var r in _renderers)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    int id = m.HasProperty(BaseColorId) ? BaseColorId : (m.HasProperty(ColorId) ? ColorId : -1);
                    if (id == -1) continue;
                    Color baseColor = m.GetColor(id);
                    r.GetPropertyBlock(_mpb, i);
                    _mpb.SetColor(id, Color.Lerp(baseColor, flashColor, 0.55f * t));
                    r.SetPropertyBlock(_mpb, i);
                }
            }
        }

        private void ClearFlash()
        {
            if (_renderers == null) return;
            foreach (var r in _renderers)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                int n = r.sharedMaterials.Length;
                for (int i = 0; i < n; i++) r.SetPropertyBlock(null, i);
            }
        }
    }
}
