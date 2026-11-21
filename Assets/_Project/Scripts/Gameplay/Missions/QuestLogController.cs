using UnityEngine;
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

        [Header("Aktif Gorev")]
        [SerializeField] private TMP_Text activeMissionTitleText;
        [Tooltip("Sahnede onceden olusturulmus, sirayla dizilmis hedef satirlari. Bos/yetersiz hedef sayisinda fazlasi otomatik gizlenir.")]
        [SerializeField] private TMP_Text[] objectiveRows;
        [SerializeField] private TMP_Text emptyStateText;

        [Header("Tamamlanan Gorevler")]
        [Tooltip("Sahnede onceden olusturulmus, sirayla dizilmis tamamlanan gorev satirlari.")]
        [SerializeField] private TMP_Text[] completedMissionRows;

        [Header("Kapat Butonu (opsiyonel)")]
        [SerializeField] private UnityEngine.UI.Button closeButton;

        private IInputProvider _input;
        private IMissionService _missionService;
        private bool _isOpen;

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

        private void Update()
        {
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
        }

        private void Close()
        {
            _isOpen = false;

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
                if (activeMissionTitleText != null) activeMissionTitleText.text = "";
                if (emptyStateText != null) emptyStateText.gameObject.SetActive(true);
                SetAllInactive(objectiveRows);
            }
            else
            {
                if (emptyStateText != null) emptyStateText.gameObject.SetActive(false);
                if (activeMissionTitleText != null) activeMissionTitleText.text = mission.missionName;

                RefreshObjectiveRows(mission, missionService);
            }

            RefreshCompletedRows(missionService);
        }

        private void RefreshObjectiveRows(MissionData mission, IMissionService missionService)
        {
            if (objectiveRows == null) return;

            var currentObjective = missionService.CurrentObjective;
            int currentIndex = currentObjective != null ? mission.objectives.IndexOf(currentObjective) : -1;

            for (int i = 0; i < objectiveRows.Length; i++)
            {
                var row = objectiveRows[i];
                if (row == null) continue;

                if (mission.objectives == null || i >= mission.objectives.Count)
                {
                    row.gameObject.SetActive(false);
                    continue;
                }

                row.gameObject.SetActive(true);
                var objective = mission.objectives[i];

                string status;
                if (currentIndex >= 0 && i < currentIndex)
                {
                    status = "<color=#8FB89A>✓</color>"; // tamamlandi - yosun yesili tik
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
                }

                row.text = $"{status}  {objective.description}";
            }
        }

        private void RefreshCompletedRows(IMissionService missionService)
        {
            if (completedMissionRows == null) return;

            var completed = missionService.CompletedMissions;
            int count = completed?.Count ?? 0;

            for (int i = 0; i < completedMissionRows.Length; i++)
            {
                var row = completedMissionRows[i];
                if (row == null) continue;

                if (i >= count)
                {
                    row.gameObject.SetActive(false);
                    continue;
                }

                row.gameObject.SetActive(true);
                row.text = $"<color=#8FB89A>✓</color>  {completed[i].missionName}";
            }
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