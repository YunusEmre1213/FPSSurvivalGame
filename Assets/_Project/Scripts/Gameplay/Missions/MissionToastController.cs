using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using Project.Core;
using Project.Systems;

namespace Project.UI
{

    public class MissionToastController : MonoBehaviour
    {
        [Header("Referanslar")]
        [SerializeField] private CanvasGroup toastGroup;
        [SerializeField] private RectTransform toastRect;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;

        [Header("Zamanlama")]
        [SerializeField] private float fadeInDuration = 0.35f;
        [SerializeField] private float holdDuration = 3f;
        [SerializeField] private float fadeOutDuration = 0.5f;
        [SerializeField] private float gapBetweenToasts = 0.2f;

        [Header("Kayma Hareketi")]
        [Tooltip("Bildirim gizliyken, dinlenme pozisyonunun bu kadar yukarisinda baslar ve asagi kayarak gelir.")]
        [SerializeField] private float slideDistance = 40f;

        private readonly Queue<(string title, string body)> _queue = new Queue<(string, string)>();
        private Coroutine _playingRoutine;
        private Vector2 _restingPosition;

        private void Awake()
        {
            if (toastRect != null)
            {
                _restingPosition = toastRect.anchoredPosition;
            }

            if (toastGroup != null)
            {
                toastGroup.alpha = 0f;
                toastGroup.interactable = false;
                toastGroup.blocksRaycasts = false;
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

        private void OnMissionStarted(MissionStartedEvent evt)
        {
            if (evt.Mission == null) return;
            Enqueue("YENÝ GÖREV", evt.Mission.missionName);
        }

        private void OnObjectiveChanged(ObjectiveChangedEvent evt)
        {
            if (evt.NewObjective == null) return;
            Enqueue("HEDEF", evt.NewObjective.description);
        }

        private void OnMissionCompleted(MissionCompletedEvent evt)
        {
            if (evt.Mission == null) return;
            Enqueue("GÖREV TAMAMLANDI", evt.Mission.missionName);
        }

        private void Enqueue(string title, string body)
        {
            _queue.Enqueue((title, body));

            if (_playingRoutine == null)
            {
                _playingRoutine = StartCoroutine(ProcessQueue());
            }
        }

        private IEnumerator ProcessQueue()
        {
            while (_queue.Count > 0)
            {
                var (title, body) = _queue.Dequeue();
                titleText.text = title;
                bodyText.text = body;

                Vector2 hiddenPosition = _restingPosition + new Vector2(0f, slideDistance);

                toastGroup.interactable = true;
                toastGroup.blocksRaycasts = true;
                yield return FadeAndSlide(0f, 1f, hiddenPosition, _restingPosition, fadeInDuration);

                yield return new WaitForSeconds(holdDuration);

                yield return FadeAndSlide(1f, 0f, _restingPosition, hiddenPosition, fadeOutDuration);
                toastGroup.interactable = false;
                toastGroup.blocksRaycasts = false;

                if (_queue.Count > 0)
                {
                    yield return new WaitForSeconds(gapBetweenToasts);
                }
            }

            _playingRoutine = null;
        }

        private IEnumerator FadeAndSlide(float fromAlpha, float toAlpha, Vector2 fromPos, Vector2 toPos, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                toastGroup.alpha = Mathf.Lerp(fromAlpha, toAlpha, t);
                toastRect.anchoredPosition = Vector2.Lerp(fromPos, toPos, t);
                yield return null;
            }

            toastGroup.alpha = toAlpha;
            toastRect.anchoredPosition = toPos;
        }
    }
}