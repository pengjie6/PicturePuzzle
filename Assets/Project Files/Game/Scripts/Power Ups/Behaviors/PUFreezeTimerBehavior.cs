using UnityEngine;

namespace Watermelon
{
    public class PUFreezeTimerBehavior : PUBehavior
    {
        private const string TIMER_UNIQUE_NAME = "freezeTime";

        [SerializeField] PUFreezeAnimationBehavior freezeAnimation;

        private PUTimer timer;

        private PUFreezeTimerSettings timerSettings;

        private TimerVisualiser timerVisualiser;

        public override void Init()
        {
            timerSettings = (PUFreezeTimerSettings)settings;

            timer = null;

            UIGame uiGame = UIController.GetPage<UIGame>();
            timerVisualiser = uiGame.GameplayTimer;

            freezeAnimation.Init();
        }

        public override bool IsActive()
        {
            return true;
        }

        public override bool Activate()
        {
            IsBusy = true;

            LevelController.GameplayTimer.Pause(TIMER_UNIQUE_NAME);

            timer = new PUTimer(timerSettings.TimeFreezeDuration, () =>
            {
                timer = null;
                IsBusy = false;

                LevelController.GameplayTimer.Resume(TIMER_UNIQUE_NAME);
            });
            timer.Pause();

            Bounds levelBounds = LevelController.LevelRepresentation.LevelBounds;
            Vector3 snowflakePosition = new Vector3(levelBounds.center.x, 3f, levelBounds.center.z);

            freezeAnimation.PlayAnimation(snowflakePosition, () =>
            {
                timer?.Resume();
            });

            return true;
        }

        public override void OnTimerTick()
        {
            if (timer != null)
            {
                timerVisualiser.SetFreezeFillAmount(1 - timer.State);
            }
            else
            {
                timerVisualiser.SetFreezeFillAmount(0);
            }
        }

        public override void OnLevelLoaded()
        {
            timerVisualiser.SetFreezeFillAmount(0);
        }

        public override void OnLevelEnded()
        {
            timerVisualiser.SetFreezeFillAmount(0);
        }

        public override void ResetBehavior()
        {
            if (timer != null)
            {
                timer.Disable();
                timer = null;
            }

            IsBusy = false;
        }

        public override PUTimer GetTimer()
        {
            return timer;
        }

        public override bool ApplyToElement(IClickableObject clickableObject, Vector3 clickPosition) => false;
        public override bool IsSelectable() => false;
    }
}
