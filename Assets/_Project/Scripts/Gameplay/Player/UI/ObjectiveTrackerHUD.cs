using System.Collections;
using UnityEngine;
using TMPro;
using Project.Core;
using Project.Systems;

namespace Project.UI
{
    public class ObjectiveTrackerHUD : MonoBehaviour
    {
        [Header("Referanslar")]
        [SerializeField] private CanvasGroup trackerGroup;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text progressText;

        [Header("Gecis Suresi")]
        [SerializeField] private float fadeDuration = 0.25f;

        private IMissionService _missionService;
        private Coroutine _fadeRoutine;
        private bool _visible;

        private int _lastProgress = -1;
        private int _lastTarget = -1;

        private void Awake()
        {
            if (trackerGroup != null)
            {
                trackerGroup.alpha = 0f;
                trackerGroup.interactable = false;
                trackerGroup.blocksRaycasts = false;
            }

            if (progressText != null)
            {
                progressText.text = "";
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<MissionStartedEvent>(OnMissionStarted);
            EventBus.Subscribe<ObjectiveChangedEvent>(OnObjectiveChanged);
            EventBus.Subscribe<MissionCompletedEvent>(OnMissionCompleted);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<MissionStartedEvent>(OnMissionStarted);
            EventBus.Unsubscribe<ObjectiveChangedEvent>(OnObjectiveChanged);
            EventBus.Unsubscribe<MissionCompletedEvent>(OnMissionCompleted);
        }

        private void Update()
        {
            if (_visible)
            {
                RefreshProgress(force: false);
            }
        }

        private void OnMissionStarted(MissionStartedEvent evt)
        {
            Show();
        }

        private void OnObjectiveChanged(ObjectiveChangedEvent evt)
        {
            if (evt.NewObjective == null)
            {
                Hide();
                return;
            }

            Show();
            descriptionText.text = evt.NewObjective.description;
            _lastProgress = -1;
            _lastTarget = -1;
            RefreshProgress(force: true);
        }

        private void OnMissionCompleted(MissionCompletedEvent evt)
        {

            Hide();
        }

        private void RefreshProgress(bool force)
        {
            if (progressText == null) return;
            if (!TryGetMissionService(out var missionService)) return;

            var objective = missionService.CurrentObjective;
            if (objective == null)
            {
                if (force) progressText.text = "";
                return;
            }

            int target = missionService.ObjectiveTarget;
            if (target <= 1)
            {
                if (force) progressText.text = "";
                return;
            }

            int progress = Mathf.Min(missionService.ObjectiveProgress, target);
            if (force || progress != _lastProgress || target != _lastTarget)
            {
                progressText.text = $"{progress}/{target}";
                _lastProgress = progress;
                _lastTarget = target;
            }
        }


        private bool TryGetMissionService(out IMissionService service)
        {
            if (_missionService != null)
            {
                service = _missionService;
                return true;
            }

            try
            {
                _missionService = ServiceLocator.Instance.Get<IMissionService>();
                service = _missionService;
                return true;
            }
            catch (System.InvalidOperationException)
            {
                service = null;
                return false;
            }
        }

        private void Show()
        {
            _visible = true;
            StartFade(1f);
        }

        private void Hide()
        {
            _visible = false;
            StartFade(0f);
        }

        private void StartFade(float target)
        {
            if (trackerGroup == null) return;

            if (_fadeRoutine != null)
            {
                StopCoroutine(_fadeRoutine);
            }
            _fadeRoutine = StartCoroutine(FadeTo(target));
        }

        private IEnumerator FadeTo(float target)
        {
            if (target > 0f)
            {
                trackerGroup.interactable = true;
                trackerGroup.blocksRaycasts = true;
            }

            float start = trackerGroup.alpha;
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                trackerGroup.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / fadeDuration));
                yield return null;
            }
            trackerGroup.alpha = target;

            if (target <= 0f)
            {
                trackerGroup.interactable = false;
                trackerGroup.blocksRaycasts = false;
            }

            _fadeRoutine = null;
        }
    }
}