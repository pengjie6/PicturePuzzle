using UnityEngine;

namespace Watermelon
{
    public class UIGame : UIPage
    {
        [BoxGroup("References", "References")]
        [SerializeField] RectTransform safeAreaRectTransform;

        [BoxGroup("Top Panel", "Top Panel")]
        [SerializeField] TimerVisualiser gameplayTimer;
        public TimerVisualiser GameplayTimer => gameplayTimer;

        [BoxGroup("Top Panel")]
        [SerializeField] UITargetPanel targetPanel;
        public UITargetPanel TargetPanel => targetPanel;

        [BoxGroup("Top Panel")]
        [SerializeField] LevelPanel levelPanel;

        [BoxGroup("Gameplay")]
        [SerializeField] PUUIController powerUpsUIController;
        public PUUIController PowerUpsUIController => powerUpsUIController;

        [BoxGroup("Message Box")]
        [SerializeField] MessageBox messageBox;
        public MessageBox MessageBox => messageBox;

        public override void Init()
        {
            messageBox.Init();

            NotchSaveArea.RegisterRectTransform(safeAreaRectTransform);

            levelPanel.Init(ActiveSession.Current.DisplayLevelIndex);
            targetPanel.Init(LevelController.LevelRepresentation.LevelData);
        }

        public override void PlayHideAnimation()
        {
            gameplayTimer.Hide();

            UIController.OnPageClosed(this);
        }

        public override void PlayShowAnimation()
        {
            gameplayTimer.Show(LevelController.GameplayTimer);

            UIController.OnPageOpened(this);
        }
    }
}
