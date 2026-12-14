using UnityEngine;
using Project.Data;
using Project.Gameplay.Player;

namespace Project.Gameplay.Tools
{
    [DefaultExecutionOrder(100)] // sap mentesesi, govde egilmesinden (HeldItemAnimator) sonra calissin
    public class BucketController : MonoBehaviour
    {
        [Header("Referanslar")]
        [SerializeField] private Transform bucketSocket;
        [SerializeField] private BucketData bucketData;
        [SerializeField] private AudioSource audioSource;

        [Header("Elde Durus (Rest Pose)")]
        [Tooltip("Kova elde dururken socket'e gore yerel pozisyon offseti.")]
        [SerializeField] private Vector3 restPositionOffset;
        [Tooltip("Kova elde dururken socket'e gore yerel rotasyon offseti (derece).")]
        [SerializeField] private Vector3 restRotationOffset;

        [Header("Dolu Gorseli")]
        [SerializeField] private string waterFillChildName = "WaterFill";

        [Header("Yuruyus Sallanmasi (Bob)")]
        [SerializeField] private float bobFrequency = 6f;
        [SerializeField] private float bobAmplitude = 0.02f;
        [SerializeField] private float sprintBobMultiplier = 1.6f;
        [SerializeField] private float blendSpeed = 5f;

        [Header("Yon Egilmesi (Lean)")]
        [SerializeField] private float strafeLeanAmount = 5f;
        [SerializeField] private float forwardLeanAmount = 2.5f;

        private GameObject _bucketModelInstance;
        private Transform _waterFillVisual;
        private bool _isEquipped;
        private bool _isFull;

        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private Vector3 _bobPositionOffset;
        private Vector3 _bobRotationOffset;
        private float _bobTimer;
        private float _bobBlend;

        private IInputProvider _input;

        public bool IsEquipped => _isEquipped;
        public bool IsFull => _isFull;

        /// Dolu kova equip edilmisken true - FirstPersonController hiz dususu icin buna bakar.
        public static bool IsCarryingFullBucket { get; private set; }

        private void Start()
        {
            _input = ActiveInput.Provider;
        }

        private void OnDestroy()
        {
            if (IsCarryingFullBucket) IsCarryingFullBucket = false;
        }

        private void Update()
        {
            if (!_isEquipped || _bucketModelInstance == null) return;

            UpdateBob();

            _bucketModelInstance.transform.localPosition = _basePosition + _bobPositionOffset;
            _bucketModelInstance.transform.localRotation = _baseRotation * Quaternion.Euler(_bobRotationOffset);
        }

        private void UpdateBob()
        {
            if (_input == null)
            {
                _bobPositionOffset = Vector3.zero;
                _bobRotationOffset = Vector3.zero;
                return;
            }

            Vector2 move = _input.MoveInput;
            float moveMagnitude = move.magnitude;
            float speedMultiplier = _input.SprintHeld ? sprintBobMultiplier : 1f;

            float targetBlend = moveMagnitude > 0.1f ? 1f : 0f;
            _bobBlend = Mathf.Lerp(_bobBlend, targetBlend, Time.deltaTime * blendSpeed);

            if (moveMagnitude > 0.1f)
            {
                _bobTimer += Time.deltaTime * bobFrequency * speedMultiplier;
            }

            float horizontal = Mathf.Sin(_bobTimer) * bobAmplitude;
            float vertical = Mathf.Sin(_bobTimer * 2f) * bobAmplitude * 0.5f;

            float strafeLean = -move.x * strafeLeanAmount;
            float forwardLean = move.y * forwardLeanAmount;

            _bobPositionOffset = new Vector3(horizontal, vertical, 0f) * _bobBlend;
            _bobRotationOffset = (new Vector3(vertical * 50f, 0f, horizontal * 70f + strafeLean) + new Vector3(forwardLean, 0f, 0f)) * _bobBlend;
        }

        public void SetEquipped(bool equipped)
        {
            _isEquipped = equipped;

            if (equipped)
            {
                SpawnBucketModel();
            }
            else if (_bucketModelInstance != null)
            {
                Destroy(_bucketModelInstance);
                _bucketModelInstance = null;
                _waterFillVisual = null;
            }

            RefreshCarryingFlag();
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

        // --- Sap mentesesi: kova sapin etrafinda serbest, hep asagi sarkar ---
        [Header("Sap Mentesesi")]
        [Tooltip("Kovanin asagi sarkmaya ne hizla yetistigi (yuksek = daha sert).")]
        [SerializeField] private float hingeFollowSpeed = 10f;
        private Transform _hingePivot, _gripPoint, _gripAxis, _gripHang;

        private void LateUpdate()
        {
            if (_bucketModelInstance == null || _hingePivot == null || _gripPoint == null || _gripAxis == null || _gripHang == null) return;

            Vector3 g = _gripPoint.position;
            Vector3 axis = (_gripAxis.position - g).normalized;
            Vector3 current = Vector3.ProjectOnPlane(_gripHang.position - g, axis);
            Vector3 wanted = Vector3.ProjectOnPlane(Vector3.down, axis);
            if (current.sqrMagnitude < 1e-6f || wanted.sqrMagnitude < 1e-6f) return;

            float angle = Vector3.SignedAngle(current, wanted, axis);
            _hingePivot.RotateAround(g, axis, angle * Mathf.Clamp01(Time.deltaTime * hingeFollowSpeed));
        }

        private void SpawnBucketModel()
        {
            if (_bucketModelInstance != null) Destroy(_bucketModelInstance);
            if (bucketData == null || bucketData.bucketModelPrefab == null || bucketSocket == null) return;

            _bucketModelInstance = Instantiate(bucketData.bucketModelPrefab, bucketSocket);
            _hingePivot = _gripPoint = _gripAxis = _gripHang = null;
            if (HeldItemGrip.Apply(_bucketModelInstance, bucketSocket))
            {
                var t = _bucketModelInstance.transform;
                _hingePivot = FindDeep(t, HeldItemGrip.PivotName);
                _gripPoint = FindDeep(t, HeldItemGrip.GripPointName);
                _gripAxis = FindDeep(t, HeldItemGrip.GripAxisName);
                _gripHang = FindDeep(t, HeldItemGrip.GripForwardName);
            }
            _bucketModelInstance.transform.localPosition = restPositionOffset;
            _bucketModelInstance.transform.localRotation = Quaternion.Euler(restRotationOffset);

            _basePosition = _bucketModelInstance.transform.localPosition;
            _baseRotation = _bucketModelInstance.transform.localRotation;

            var fillTransform = FindDeep(_bucketModelInstance.transform, waterFillChildName);
            _waterFillVisual = fillTransform;
            UpdateFillVisual();
        }

        public bool TryFill()
        {
            if (!_isEquipped || _isFull) return false;

            _isFull = true;
            UpdateFillVisual();
            RefreshCarryingFlag();

            if (audioSource != null && bucketData != null && bucketData.fillSound != null)
            {
                audioSource.PlayOneShot(bucketData.fillSound);
            }

            Debug.Log("[BucketController] Kova dolduruldu.");
            return true;
        }

        public void Empty()
        {
            _isFull = false;
            UpdateFillVisual();
            RefreshCarryingFlag();
        }

        public void HideForBoiling()
        {
            if (_bucketModelInstance != null) _bucketModelInstance.SetActive(false);
        }

        public void ShowAfterBoiling()
        {
            if (_bucketModelInstance != null) _bucketModelInstance.SetActive(true);
        }

        private void UpdateFillVisual()
        {
            if (_waterFillVisual != null) _waterFillVisual.gameObject.SetActive(_isFull);
        }

        private void RefreshCarryingFlag()
        {
            IsCarryingFullBucket = _isEquipped && _isFull;
        }
    }
}
