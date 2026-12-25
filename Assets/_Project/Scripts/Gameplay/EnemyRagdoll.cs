using System.Collections.Generic;
using UnityEngine;

namespace Project.Gameplay
{
    public enum HitRegion { Torso, Head, LeftArm, RightArm, LeftLeg, RightLeg }

    /// <summary>
    /// Insansi iskelet (Hips/Spine/Chest/Head/...UpperArm/LowerArm/UpperLeg/LowerLeg) icin calisma aninda kurulan
    /// fizikli ceset. Olum aninda animator kapatilir, govde kursunun carptigi noktadan itilerek yere yigilir.
    /// Havuza donuste fizik kapatilir; animator kemikleri yeniden yerine koyar.
    /// </summary>
    public class EnemyRagdoll : MonoBehaviour
    {
        private class Part
        {
            public string Bone, Child, Parent;
            public float Mass, RadiusFactor;
            public JointKind Kind;
            public Transform T;
            public Rigidbody Rb;
            public Collider Col;
            public Vector3 LocalPos;
            public Quaternion LocalRot;
        }

        private enum JointKind { Root, Spine, Head, Ball, Knee, Elbow }

        private readonly List<Part> _parts = new List<Part>();
        private Animator _animator;
        private bool _built;
        private bool _active;
        private float _scale = 1f;

        public bool IsActive => _active;

        /// <summary>Iskelette gerekli kemikler var mi (yoksa ragdoll kurulmaz, animasyonlu olum kullanilir).</summary>
        public bool IsSupported => Find("Hips") != null && Find("Head") != null && Find("LeftUpperLeg") != null;

        public void SetScale(float s) => _scale = s;

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
        }

        private Transform Find(string name) => FindDeep(transform, name);

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        private void Build()
        {
            if (_built) return;
            _built = true;

            void Add(string bone, string child, string parent, float mass, float radius, JointKind kind)
            {
                var t = Find(bone);
                if (t == null) return;
                _parts.Add(new Part { Bone = bone, Child = child, Parent = parent, Mass = mass, RadiusFactor = radius, Kind = kind, T = t,
                    LocalPos = t.localPosition, LocalRot = t.localRotation });
            }

            Add("Hips", "Spine", null, 12f, 0.16f, JointKind.Root);
            Add("Chest", "Neck", "Hips", 18f, 0.17f, JointKind.Spine);
            Add("Head", null, "Chest", 5f, 0.12f, JointKind.Head);
            Add("LeftUpperArm", "LeftLowerArm", "Chest", 3f, 0.055f, JointKind.Ball);
            Add("LeftLowerArm", "LeftHand", "LeftUpperArm", 2f, 0.045f, JointKind.Elbow);
            Add("RightUpperArm", "RightLowerArm", "Chest", 3f, 0.055f, JointKind.Ball);
            Add("RightLowerArm", "RightHand", "RightUpperArm", 2f, 0.045f, JointKind.Elbow);
            Add("LeftUpperLeg", "LeftLowerLeg", "Hips", 8f, 0.08f, JointKind.Ball);
            Add("LeftLowerLeg", "LeftFoot", "LeftUpperLeg", 4f, 0.06f, JointKind.Knee);
            Add("RightUpperLeg", "RightLowerLeg", "Hips", 8f, 0.08f, JointKind.Ball);
            Add("RightLowerLeg", "RightFoot", "RightUpperLeg", 4f, 0.06f, JointKind.Knee);

            foreach (var p in _parts)
            {
                p.Rb = p.T.gameObject.AddComponent<Rigidbody>();
                p.Rb.mass = p.Mass;
                p.Rb.isKinematic = true;
                p.Rb.interpolation = RigidbodyInterpolation.Interpolate;
                p.Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                p.Rb.solverIterations = 12;
                p.Rb.maxDepenetrationVelocity = 3f;
                p.Rb.linearDamping = 0.05f;
                p.Rb.angularDamping = 0.6f;
                p.Col = MakeCollider(p);
                p.Col.enabled = false;
            }

            // Kokteki carpisma kapsulu (canliyken kullanilan) cesetle carpismasin.
            foreach (var rootCol in GetComponents<Collider>())
                foreach (var p in _parts) Physics.IgnoreCollision(rootCol, p.Col, true);

            // Ayni cesedin parcalari birbirine carpip patlamasin.
            for (int i = 0; i < _parts.Count; i++)
                for (int j = i + 1; j < _parts.Count; j++)
                    Physics.IgnoreCollision(_parts[i].Col, _parts[j].Col, true);
        }

        private Collider MakeCollider(Part p)
        {
            float r = p.RadiusFactor * _scale;
            if (p.Kind == JointKind.Head)
            {
                var s = p.T.gameObject.AddComponent<SphereCollider>();
                s.radius = r / Mathf.Max(0.0001f, p.T.lossyScale.x);
                s.center = p.T.InverseTransformPoint(p.T.position + transform.up * r * 0.6f);
                return s;
            }

            Transform child = p.Child != null ? Find(p.Child) : null;
            Vector3 a = p.T.position;
            Vector3 b = child != null ? child.position : a + transform.up * 0.2f * _scale;
            Vector3 la = p.T.InverseTransformPoint(a), lb = p.T.InverseTransformPoint(b);
            Vector3 axis = lb - la;
            var c = p.T.gameObject.AddComponent<CapsuleCollider>();
            float ax = Mathf.Abs(axis.x), ay = Mathf.Abs(axis.y), az = Mathf.Abs(axis.z);
            c.direction = ax > ay && ax > az ? 0 : (ay > az ? 1 : 2);
            float localScale = Mathf.Max(0.0001f, p.T.lossyScale.x);
            c.radius = r / localScale;
            c.height = axis.magnitude + c.radius * 2f;
            c.center = (la + lb) * 0.5f;
            return c;
        }

        private void MakeJoints()
        {
            foreach (var p in _parts)
            {
                if (p.Parent == null) continue;
                var parent = _parts.Find(x => x.Bone == p.Parent);
                if (parent == null) continue;
                var j = p.T.GetComponent<CharacterJoint>();
                if (j == null) j = p.T.gameObject.AddComponent<CharacterJoint>();
                j.connectedBody = parent.Rb;
                j.enableProjection = true;
                j.enablePreprocessing = false;

                Transform child = p.Child != null ? Find(p.Child) : null;
                Vector3 dir = child != null ? (child.position - p.T.position).normalized : transform.up;
                Vector3 twistW, swingW;
                float low, high, s1, s2;
                switch (p.Kind)
                {
                    case JointKind.Knee:
                        twistW = HingeAxis(p, dir, -transform.forward); swingW = Vector3.Cross(twistW, dir).normalized;
                        low = -4f; high = 115f; s1 = 4f; s2 = 4f; break;
                    case JointKind.Elbow:
                        twistW = HingeAxis(p, dir, transform.forward); swingW = Vector3.Cross(twistW, dir).normalized;
                        low = -4f; high = 125f; s1 = 6f; s2 = 6f; break;
                    case JointKind.Spine:
                        twistW = dir; swingW = transform.right;
                        low = -18f; high = 18f; s1 = 28f; s2 = 20f; break;
                    case JointKind.Head:
                        twistW = transform.up; swingW = transform.right;
                        low = -35f; high = 35f; s1 = 40f; s2 = 30f; break;
                    default: // omuz / kalca
                        bool arm = p.Bone.Contains("Arm");
                        twistW = dir; swingW = Vector3.Cross(dir, transform.forward).sqrMagnitude > 0.01f ? Vector3.Cross(dir, transform.forward).normalized : transform.right;
                        low = arm ? -40f : -20f; high = arm ? 40f : 20f; s1 = arm ? 80f : 60f; s2 = arm ? 60f : 30f; break;
                }
                j.axis = p.T.InverseTransformDirection(twistW).normalized;
                j.swingAxis = p.T.InverseTransformDirection(swingW).normalized;
                j.lowTwistLimit = new SoftJointLimit { limit = low };
                j.highTwistLimit = new SoftJointLimit { limit = high };
                j.swing1Limit = new SoftJointLimit { limit = s1 };
                j.swing2Limit = new SoftJointLimit { limit = s2 };
                var spring = new SoftJointLimitSpring { spring = 0f, damper = 0f };
                j.twistLimitSpring = spring; j.swingLimitSpring = spring;
            }
        }

        /// <summary>
        /// Mentese ekseni: pozitif donus uzvu 'bend' yonune bukecek sekilde secilir (diz geriye, dirsek ileri).
        /// </summary>
        private Vector3 HingeAxis(Part p, Vector3 dir, Vector3 bend)
        {
            Vector3 a = Vector3.Cross(dir, bend);
            if (a.sqrMagnitude < 0.0001f) a = transform.right;
            a.Normalize();
            Vector3 rotated = Quaternion.AngleAxis(10f, a) * dir;
            if (Vector3.Dot(rotated, bend) < Vector3.Dot(dir, bend)) a = -a;
            return a;
        }

        /// <summary>Olum: fizigi ac, kursunun carptigi bolgeye itis uygula.</summary>
        public void Activate(Vector3 hitPoint, Vector3 direction, float impulse, HitRegion region)
        {
            if (!IsSupported) return;
            Build();
            foreach (var p in _parts) { p.LocalPos = p.T.localPosition; p.LocalRot = p.T.localRotation; }
            MakeJoints();

            // Animasyondan gelen hareketi koru: son karedeki hizi tahmin etmek yerine hafif bir dusus hizi ver.
            if (_animator != null) _animator.enabled = false;
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

            Vector3 carry = Vector3.zero;
            var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.enabled) carry = agent.velocity * 0.6f;

            foreach (var p in _parts)
            {
                p.Col.enabled = true;
                p.Rb.isKinematic = false;
                p.Rb.linearVelocity = carry;
                p.Rb.angularVelocity = Vector3.zero;
            }
            _active = true;

            // Itis: vurulan bolgeye en guclu, govdeye biraz; hafif yukari bilesen yere "carpma" yerine savrulma verir.
            Part target = PartFor(region, hitPoint);
            Vector3 push = (direction.normalized + Vector3.up * 0.15f).normalized;
            target?.Rb.AddForceAtPosition(push * impulse, hitPoint, ForceMode.Impulse);
            var hips = _parts.Find(x => x.Bone == "Hips");
            if (hips != null && hips != target) hips.Rb.AddForce(push * impulse * 0.35f, ForceMode.Impulse);
        }

        /// <summary>Yerdeki cesede sonradan sikilan kursun.</summary>
        public void Push(Vector3 hitPoint, Vector3 direction, float impulse)
        {
            if (!_active) return;
            var p = Nearest(hitPoint);
            p?.Rb.AddForceAtPosition(direction.normalized * impulse, hitPoint, ForceMode.Impulse);
        }

        /// <summary>Havuza donus: fizigi kapat, kemikleri eski yerel pozlarina koy, animatoru ac.</summary>
        public void Deactivate()
        {
            if (!_built) return;
            foreach (var p in _parts)
            {
                if (p.Rb != null) { if (!p.Rb.isKinematic) { p.Rb.linearVelocity = Vector3.zero; p.Rb.angularVelocity = Vector3.zero; } p.Rb.isKinematic = true; }
                if (p.Col != null) p.Col.enabled = false;
                var j = p.T.GetComponent<CharacterJoint>();
                if (j != null) Destroy(j);
                p.T.localPosition = p.LocalPos;
                p.T.localRotation = p.LocalRot;
            }
            _active = false;
            if (_animator != null) { _animator.enabled = true; _animator.Rebind(); }
        }

        private Part PartFor(HitRegion region, Vector3 point)
        {
            switch (region)
            {
                case HitRegion.Head: return _parts.Find(x => x.Bone == "Head");
                case HitRegion.LeftArm: return NearestOf(point, "LeftUpperArm", "LeftLowerArm");
                case HitRegion.RightArm: return NearestOf(point, "RightUpperArm", "RightLowerArm");
                case HitRegion.LeftLeg: return NearestOf(point, "LeftUpperLeg", "LeftLowerLeg");
                case HitRegion.RightLeg: return NearestOf(point, "RightUpperLeg", "RightLowerLeg");
                default: return NearestOf(point, "Chest", "Hips");
            }
        }

        private Part NearestOf(Vector3 point, params string[] bones)
        {
            Part best = null; float bd = float.MaxValue;
            foreach (var p in _parts)
            {
                if (System.Array.IndexOf(bones, p.Bone) < 0) continue;
                float d = (p.Rb.worldCenterOfMass - point).sqrMagnitude;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        private Part Nearest(Vector3 point)
        {
            Part best = null; float bd = float.MaxValue;
            foreach (var p in _parts)
            {
                float d = (p.Rb.worldCenterOfMass - point).sqrMagnitude;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        /// <summary>Test icin: dizlerin dogal yone (geriye) bukulup bukulmedigi.</summary>
        public string KneeReport()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var side in new[] { "Left", "Right" })
            {
                var up = Find(side + "UpperLeg"); var lo = Find(side + "LowerLeg"); var ft = Find(side + "Foot");
                if (up == null || lo == null || ft == null) continue;
                Vector3 thigh = (lo.position - up.position).normalized, shin = (ft.position - lo.position).normalized;
                sb.Append($"{side} diz acisi {Vector3.Angle(thigh, shin):F0} ");
            }
            return sb.ToString();
        }
    }
}
