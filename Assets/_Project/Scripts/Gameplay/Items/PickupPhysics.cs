using UnityEngine;
using Project.Gameplay.Player;

namespace Project.Gameplay.Items
{
    /// <summary>
    /// Yerdeki esyanin (konserve, su, pil, mermi, odun) fizigi. Dokunulana kadar kondugu yerde kipirdamadan durur;
    /// oyuncu carpinca, kursun yiyince ya da baska bir esya vurunca devrilir, yuvarlanir.
    /// Kati carpistirici oyuncuyu engellemez: konserveye takilip tokezlemek yerine onu tekmeler.
    /// Kurulum: "Bozulma > Esya > Yerdeki Esyalara Fizik Kur".
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PickupPhysics : MonoBehaviour
    {
        [Tooltip("Tekme ve kursunla ulasabilecegi en yuksek hiz (m/sn): esya gozden kaybolmasin.")]
        [SerializeField] private float maxSpeed = 7f;

        private const float PlayerRadius = 0.4f;

        private Rigidbody _body;
        private Collider _solid;
        private FirstPersonController _player;
        private float _nextKick;

        public bool AtRest => _body.isKinematic;
        /// <summary>Sahnede kondugu yer.</summary>
        public Vector3 PlacedAt { get; private set; }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            foreach (var c in GetComponentsInChildren<Collider>())
                if (!c.isTrigger) { _solid = c; break; }
            PlacedAt = transform.position;
            _body.maxLinearVelocity = maxSpeed;
            _body.maxDepenetrationVelocity = 1.5f;   // yere hafif gomulu esya firlamasin
            if (_solid != null) _solid.excludeLayers = LayerMask.GetMask("Player");
        }

        private void Start()
        {
            // Altinda sabit bir sey varsa oldugu gibi durur; havada kalmissa dusup yerine oturur.
            if (_solid != null && IsSupported()) _body.isKinematic = true;
            else Wake();
        }

        private bool IsSupported()
        {
            var b = _solid.bounds;
            foreach (var h in Physics.RaycastAll(b.center, Vector3.down, b.extents.y + 0.04f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.attachedRigidbody == null && h.collider.GetComponentInParent<IDamageable>() == null) return true;
            return false;
        }

        /// <summary>Esyayi serbest birakir; bundan sonra kuvvetler isler.</summary>
        public void Wake()
        {
            if (_body.isKinematic) _body.isKinematic = false;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.WakeUp();
        }

        /// <summary>Kursun isabeti: yukaridan sikilsa da yere saplanmaz, one dogru sekip takla atar.</summary>
        public void Shoot(Vector3 point, Vector3 direction, float impulse)
        {
            Wake();
            Vector3 flat = new Vector3(direction.x, 0f, direction.z).normalized;
            float speed = Mathf.Clamp(impulse / _body.mass, 2.5f, maxSpeed * 0.9f);
            _body.linearVelocity = (flat + Vector3.up * 0.45f).normalized * speed;
            // Merkezden uzaga degen kursun daha cok dondurur.
            Vector3 arm = point - _body.worldCenterOfMass;
            _body.angularVelocity = Vector3.Cross(Vector3.up, flat) * (speed * 1.5f) + Vector3.Cross(arm, direction) * (speed * 12f) + Random.insideUnitSphere * 2f;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player")) _player = other.GetComponentInParent<FirstPersonController>();
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player")) _player = null;
        }

        private void OnCollisionEnter(Collision c)
        {
            // Duran esyaya baska bir esya/sarjor carpti: o da devrilsin.
            if (!_body.isKinematic || c.rigidbody == null || c.relativeVelocity.sqrMagnitude < 0.25f) return;
            Vector3 push = c.rigidbody.linearVelocity.sqrMagnitude > 0.01f ? c.rigidbody.linearVelocity : -c.relativeVelocity;
            Wake();
            _body.AddForceAtPosition(push * (c.rigidbody.mass * 0.5f), c.GetContact(0).point, ForceMode.Impulse);
        }

        private void FixedUpdate()
        {
            if (_player != null && _solid != null && Time.time >= _nextKick) TryKick();
            if (!_body.isKinematic && !_body.IsSleeping()) KeepAboveTerrain();
        }

        private void TryKick()
        {
            Vector3 v = _player.PlanarVelocity; v.y = 0f;
            float speed = v.magnitude;
            if (speed < 0.4f) return;

            Vector3 feet = _player.transform.position;
            float height = Mathf.Clamp(_solid.bounds.center.y, feet.y, feet.y + 1.7f);
            Vector3 to = _solid.ClosestPoint(new Vector3(feet.x, height, feet.z)) - feet;
            if (to.y < -0.15f || to.y > 1.7f) return;
            to.y = 0f;
            if (to.magnitude > PlayerRadius + 0.06f || Vector3.Dot(v, to) < 0f) return;

            _nextKick = Time.time + 0.15f;
            Wake();
            // Agir mermi kutusu az, hafif konserve cok gider.
            float light = Mathf.Clamp(0.6f / _body.mass, 0.45f, 1f);
            Vector3 dir = (v / speed + to.normalized * 0.6f).normalized;
            float want = Mathf.Max(0.8f, speed * light);
            float have = Vector3.Dot(_body.linearVelocity, dir);
            if (have < want) _body.linearVelocity += dir * (want - have) + Vector3.up * Mathf.Min(1.3f, speed * 0.3f * light);
            // Ustten itilmis gibi one devrilsin.
            _body.angularVelocity += Vector3.Cross(Vector3.up, dir) * (speed * 2f * light) + Random.insideUnitSphere * light;
        }

        // Ince zeminden kacarsa kaybolmasin.
        private void KeepAboveTerrain()
        {
            var t = Terrain.activeTerrain;
            if (t == null) return;
            Vector3 p = transform.position, local = p - t.transform.position, size = t.terrainData.size;
            if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) return;
            float ground = t.SampleHeight(p) + t.transform.position.y;
            if (p.y > ground - 0.4f) return;
            _body.position = new Vector3(p.x, ground + 0.2f, p.z);
            _body.linearVelocity = Vector3.zero;
        }
    }
}
