using UnityEngine;
using UnityEngine.Rendering;

namespace Project.Gameplay.Player
{
    /// <summary>
    /// Birinci sahis kol modelini (FP_Arms.fbx) kameraya Blender'daki FP_Cam ile birebir ayni sekilde oturtur.
    /// Modelin icindeki FP_CamPoint / FP_CamFwd / FP_CamUp isaretleri kullanilir; Blender-Unity eksen
    /// donusumunden bagimsizdir. Kurulum: "Bozulma > FP Kollari Kur".
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class FPArmsRig : MonoBehaviour
    {
        [Header("Duvara girmeme")]
        [Tooltip("Kollar ve silah kameraya dogru bu oranda kuculup yaklasir. Ekranda ayni gorunur ama oyuncunun carpisma sinirinin icinde kalir; duvara, kayaya giremez.")]
        [Range(0.2f, 1f)] [SerializeField] private float nearScale = 0.3f;

        [Header("Kol dolgu isigi")]
        [Tooltip("Karanlikta eller kapkara bir leke gibi gorunmesin diye kameraya bagli, cok kisa menzilli zayif isik. Menzil kisa oldugu icin zemini/cevreyi aydinlatmaz.")]
        [SerializeField] private bool fillLight = true;
        [SerializeField] private float fillIntensity = 0.35f;
        [SerializeField] private float fillRange = 0.85f;
        [SerializeField] private Color fillColor = new Color(0.86f, 0.84f, 0.8f);
        [SerializeField] private Vector3 fillOffset = new Vector3(-0.12f, 0.12f, 0.05f);

        private void Awake()
        {
            Align();
            _active = this;
            _smoking = GetComponent<SmokingController>();
            _motion = GetComponent<ViewmodelMotion>();
            if (_motion == null) _motion = gameObject.AddComponent<ViewmodelMotion>();
            if (fillLight && transform.parent != null) BuildFillLight();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true; // kameraya cok yakin, yanlis culling olmasin
            }
        }

        // FBX'in kok dugumune animasyon egrisi yazilirsa bile kollar kameradan kaymasin.
        private void LateUpdate()
        {
            if (_p == null) return;
            Vector3 pos = _pos;
            Quaternion rot = _rot;
            _motion?.Apply(ref pos, ref rot);
            transform.localRotation = rot;
            // Kamera merkezli olcekleme ekrandaki goruntuyu degistirmez. Sigaranin dumani ve isiklari
            // gercek boyuta gore ayarli, o sirada olcek 1 kalir.
            _scale = _smoking != null && _smoking.IsSmoking ? 1f : nearScale;
            transform.localPosition = pos * _scale;
            transform.localScale = Vector3.one * _scale;
            if (_fill != null)
            {
                _fill.transform.localPosition = fillOffset * _scale;
                _fill.range = fillRange * _scale;
                _fill.intensity = fillIntensity * _scale * _scale;   // isik uzakligin karesiyle azalir
            }
        }

        /// <summary>Eldeki bir noktanin, eller gercek boyutta olsaydi duracagi yer (yere dusen sarjor gibi seyler icin).</summary>
        public static Vector3 TrueScalePoint(Vector3 point)
        {
            if (_active == null || _active.transform.parent == null || !_active.isActiveAndEnabled) return point;
            Vector3 cam = _active.transform.parent.position;
            return cam + (point - cam) / _active._scale;
        }

        private void BuildFillLight()
        {
            var go = new GameObject("FP_FillLight");
            go.transform.SetParent(transform.parent, false);
            go.transform.localPosition = fillOffset;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.intensity = fillIntensity;
            l.range = fillRange;
            l.color = fillColor;
            l.shadows = LightShadows.None;
            _fill = l;
        }

        private static FPArmsRig _active;
        private ViewmodelMotion _motion;
        private SmokingController _smoking;
        private Light _fill;
        private float _scale = 1f;
        private Transform _p;
        private Quaternion _rot;
        private Vector3 _pos;

        [ContextMenu("Kameraya Hizala")]
        public void Align()
        {
            Transform p = FindDeep(transform, "FP_CamPoint");
            Transform f = FindDeep(transform, "FP_CamFwd");
            Transform u = FindDeep(transform, "FP_CamUp");
            if (p == null || f == null || u == null)
            {
                Debug.LogWarning("[FPArmsRig] FP_CamPoint/FP_CamFwd/FP_CamUp isaretleri bulunamadi.", this);
                return;
            }

            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            Vector3 cp = transform.InverseTransformPoint(p.position);
            Vector3 cf = transform.InverseTransformPoint(f.position) - cp;
            Vector3 cu = transform.InverseTransformPoint(u.position) - cp;
            Quaternion markerRot = Quaternion.LookRotation(cf, cu); // isaretlerin modele gore yonu

            // Ebeveyn (kamera) uzayinda: isaret ileri = +Z, yukari = +Y, nokta = orijin.
            Quaternion rot = Quaternion.Inverse(markerRot);
            transform.localRotation = rot;
            transform.localPosition = -(rot * cp);
            _p = p; _rot = transform.localRotation; _pos = transform.localPosition;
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
