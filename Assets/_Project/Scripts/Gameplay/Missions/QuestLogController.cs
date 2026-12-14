using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Project.Core;
using Project.Data;
using Project.Systems;
using Project.Gameplay.Player;

namespace Project.UI
{

    public class QuestLogController : MonoBehaviour
    {
        [Header("Panel")]
        [Tooltip("Panelin tamamini (arka plan + icerik) saran kok obje. Bu script'in KENDI objesi OLMAMALI - ayri bir obje olmali, yoksa kapatinca script de kendini kapatip olay dinlemeyi birakir.")]
        [SerializeField] private GameObject panelRoot;
        [Tooltip("Icerik tasarsa kaydirma icin (opsiyonel). Panel her acildiginda en uste doner.")]
        [SerializeField] private ScrollRect scrollRect;

        [Header("Aktif Gorev")]
        [SerializeField] private TMP_Text activeMissionTitleText;
        [Tooltip("Sirayla dizilmis hedef satirlari. Hedef sayisi satirdan fazlaysa son satir kopyalanarak yenisi uretilir; fazlasi gizlenir.")]
        [SerializeField] private TMP_Text[] objectiveRows;
        [SerializeField] private TMP_Text emptyStateText;

        [Header("Tamamlanan Gorevler")]
        [Tooltip("Sirayla dizilmis tamamlanan gorev satirlari. En yeni gorev en ustte gosterilir.")]
        [SerializeField] private TMP_Text[] completedMissionRows;
        [Tooltip("Hic tamamlanan gorev yokken gosterilecek yazi (opsiyonel).")]
        [SerializeField] private TMP_Text completedEmptyText;

        [Header("Kapat Butonu (opsiyonel)")]
        [SerializeField] private Button closeButton;

        private IInputProvider _input;
        private IMissionService _missionService;
        private bool _isOpen;
        private bool _closeRequested;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }
        }

        private void Start()
        {
            _input = ActiveInput.Provider;

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnDisable()
        {
            // Panel acikken obje kapanirsa oyun donuk / imlec kilitli kalmasin.
            if (_isOpen) Close();
        }

        private void Update()
        {
            if (_input == null) _input = ActiveInput.Provider;
            if (_input == null) return;

            if (_input.JournalPressedThisFrame)
            {
                if (_isOpen)
                {
                    Close();
                }
                else if (!UIInputLock.IsLocked)
                {
                    Open();
                }
            }
            else if (_isOpen && _input.PausePressedThisFrame)
            {
                // Esc ile kapat. Kapatmayi LateUpdate'e birakiyoruz: ayni karede
                // PauseUIController kilidi acik gorup duraklatma menusunu acmasin.
                _closeRequested = true;
            }
        }

        private void LateUpdate()
        {
            if (!_closeRequested) return;
            _closeRequested = false;
            if (_isOpen) Close();
        }

        private void Open()
        {
            _isOpen = true;

            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }

            Time.timeScale = 0f;
            UIInputLock.Lock();

            Refresh();

            if (scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _closeRequested = false;

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }

            Time.timeScale = 1f;
            UIInputLock.Unlock();
        }

        private void Refresh()
        {
            if (!TryGetMissionService(out var missionService)) return;

            var mission = missionService.ActiveMission;

            if (mission == null)
            {
                if (activeMissionTitleText != null) activeMissionTitleText.gameObject.SetActive(false);
                if (emptyStateText != null) emptyStateText.gameObject.SetActive(true);
                SetAllInactive(objectiveRows);
            }
            else
            {
                if (emptyStateText != null) emptyStateText.gameObject.SetActive(false);
                if (activeMissionTitleText != null)
                {
                    activeMissionTitleText.gameObject.SetActive(true);
                    activeMissionTitleText.text = mission.missionName;
                }

                RefreshObjectiveRows(mission, missionService);
            }

            RefreshCompletedRows(missionService);
        }

        private void RefreshObjectiveRows(MissionData mission, IMissionService missionService)
        {
            int count = mission.objectives?.Count ?? 0;
            EnsureRows(ref objectiveRows, count);
            if (objectiveRows == null) return;

            var currentObjective = missionService.CurrentObjective;
            int currentIndex = currentObjective != null ? mission.objectives.IndexOf(currentObjective) : -1;

            for (int i = 0; i < objectiveRows.Length; i++)
            {
                var row = objectiveRows[i];
                if (row == null) continue;

                if (i >= count)
                {
                    row.gameObject.SetActive(false);
                    continue;
                }

                row.gameObject.SetActive(true);
                var objective = mission.objectives[i];

                string status;
                string body = objective.description;
                if (currentIndex >= 0 && i < currentIndex)
                {
                    status = "<color=#8FB89A>✓</color>"; // tamamlandi - yosun yesili tik
                    body = $"<color=#7B847B><s>{body}</s></color>";
                }
                else if (i == currentIndex)
                {
                    int target = missionService.ObjectiveTarget;
                    status = target > 1
                        ? $"<color=#8FB89A>({Mathf.Min(missionService.ObjectiveProgress, target)}/{target})</color>"
                        : "<color=#8FB89A>▶</color>"; // su anki hedef - oynatma ok isareti
                }
                else
                {
                    status = "<color=#7B847B>•</color>"; // henuz sira gelmedi - soluk noktali
                    body = $"<color=#9AA39A>{body}</color>";
                }

                row.text = $"{status}  {body}";
            }
        }

        private void RefreshCompletedRows(IMissionService missionService)
        {
            var completed = missionService.CompletedMissions;
            int count = completed?.Count ?? 0;

            EnsureRows(ref completedMissionRows, count);
            if (completedEmptyText != null) completedEmptyText.gameObject.SetActive(count == 0);
            if (completedMissionRows == null) return;

            for (int i = 0; i < completedMissionRows.Length; i++)
            {
                var row = completedMissionRows[i];
                if (row == null) continue;

                if (i >= count)
                {
                    row.gameObject.SetActive(false);
                    continue;
                }

                // En yeni tamamlanan en ustte.
                var mission = completed[count - 1 - i];
                row.gameObject.SetActive(true);
                row.text = $"<color=#8FB89A>✓</color>  {mission.missionName}";
            }
        }

        /// <summary>Gerekenden az satir varsa son satiri ayni ebeveyn altinda kopyalar.</summary>
        private static void EnsureRows(ref TMP_Text[] rows, int needed)
        {
            if (rows == null || rows.Length == 0 || rows.Length >= needed) return;

            TMP_Text template = null;
            for (int i = rows.Length - 1; i >= 0 && template == null; i--) template = rows[i];
            if (template == null) return;

            var list = new List<TMP_Text>(rows);
            while (list.Count < needed)
            {
                var clone = Instantiate(template, template.transform.parent);
                clone.name = template.name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9') + list.Count;
                list.Add(clone);
            }
            rows = list.ToArray();
        }

        private void SetAllInactive(TMP_Text[] rows)
        {
            if (rows == null) return;
            foreach (var row in rows)
            {
                if (row != null) row.gameObject.SetActive(false);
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
    }
}
