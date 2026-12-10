using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Watermelon
{
    [RequireComponent(typeof(DevPanel))]
    public class DevPanelGameButtons : MonoBehaviour
    {
        [SerializeField] Button nextLevelButton;
        [SerializeField] Button prevLevelButton;
        [SerializeField] Button failLevelButton;
        [SerializeField] Button completeLevelButton;
        [SerializeField] Button addPUButton;
        [SerializeField] Button resetPUButton;
        [SerializeField] Button getMoneyButton;

        private DevPanel devPanel;

        private void Awake()
        {
            devPanel = GetComponent<DevPanel>();

            nextLevelButton.onClick.AddListener(() => OnNextLevelButtonClicked());
            prevLevelButton.onClick.AddListener(() => OnPrevLevelButtonClicked());
            failLevelButton.onClick.AddListener(() => OnFailLevelButtonClicked());
            completeLevelButton.onClick.AddListener(() => OnCompleteLevelButtonClicked());
            addPUButton.onClick.AddListener(() => OnAddPUButtonClicked());
            resetPUButton.onClick.AddListener(() => OnResetPUButtonClicked());
            getMoneyButton.onClick.AddListener(() => OnGetMoneyButtonClicked());
        }

        private void OnGetMoneyButtonClicked()
        {
            CurrencyController.Add(CurrencyType.Coins, 1000);
        }

        private void OnResetPUButtonClicked()
        {
            PUBehavior[] powerUp = PUController.ActivePowerUps;
            foreach (PUBehavior pu in powerUp)
            {
                PUController.SetPowerUpAmount(pu.Settings.Type, 0);
            }
        }

        private void OnAddPUButtonClicked()
        {
            PUBehavior[] powerUp = PUController.ActivePowerUps;
            foreach (PUBehavior pu in powerUp)
            {
                PUController.SetPowerUpAmount(pu.Settings.Type, 99);
            }
        }

        private void OnPrevLevelButtonClicked()
        {
            ActiveSession activeSession = ActiveSession.Current;
            activeSession.OnLevelCompleted();

            int prevLevelIndex = Mathf.Clamp(ActiveSession.Current.DisplayLevelIndex - 1, 0, int.MaxValue);
            ActiveSession.SetEditorLevelIndex(prevLevelIndex);

            Overlay.Show(0.3f, () =>
            {
                GameController.Unload(() =>
                {
                    SceneManager.LoadScene(GameConsts.SCENE_GAME);
                });
            });

            devPanel.DisablePanel();
        }

        private void OnNextLevelButtonClicked()
        {
            ActiveSession activeSession = ActiveSession.Current;
            activeSession.OnLevelCompleted();

            ActiveSession.SetEditorLevelIndex(activeSession.DisplayLevelIndex + 1);

            Overlay.Show(0.3f, () =>
            {
                GameController.Unload(() =>
                {
                    SceneManager.LoadScene(GameConsts.SCENE_GAME);
                });
            });

            devPanel.DisablePanel();
        }

        private void OnFailLevelButtonClicked()
        {
            GameController.GameOver(true);

            devPanel.DisablePanel();
        }

        private void OnCompleteLevelButtonClicked()
        {
            GameController.GameComplete();
            GameController.ShowCompleteUI();

            devPanel.DisablePanel();
        }
    }
}
