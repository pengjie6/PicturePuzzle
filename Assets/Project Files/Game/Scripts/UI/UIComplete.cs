using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

namespace Watermelon
{
    public class UIComplete : UIPage
    {
        [BoxGroup("References", "References")]
        [SerializeField] UIFadeAnimation backgroundFade;
        [BoxGroup("References")]
        [SerializeField] RectTransform safeAreaRectTransform;

        [BoxGroup("Top Panel", "Top Panel")]
        [SerializeField] CurrencyUIPanelSimple coinsPanelUI;

        [BoxGroup("Buttons", "Buttons")]
        [SerializeField] Button nextLevelButton;
        [BoxGroup("Buttons")]
        [SerializeField] Image nextLevelRewardCurrencyImage;
        [BoxGroup("Buttons")]
        [SerializeField] TextMeshProUGUI nextLevelRewardText;

        [Space]
        [BoxGroup("Buttons")]
        [SerializeField] Button extraRewardButton;
        [BoxGroup("Buttons")]
        [SerializeField] TextMeshProUGUI extraRewardText;
        [BoxGroup("Buttons")]
        [SerializeField] Image extraRewardCurrencyImage;
        [BoxGroup("Buttons")]
        [SerializeField] TextMeshProUGUI extraRewardMultiplierText;

        private UIScaleAnimation coinsPanelScalable;

        private CanvasGroup nextLevelCanvasGroup;
        private CanvasGroup extraRewardCanvasGroup;

        private CurrencyAmount currentReward;
        private int rewardMultiplier = 2;

        public override void Init()
        {
            NotchSaveArea.RegisterRectTransform(safeAreaRectTransform);

            nextLevelButton.onClick.AddListener(OnNextLevelButtonClicked);
            extraRewardButton.onClick.AddListener(OnExtraRewardButtonClicked);

            nextLevelCanvasGroup = nextLevelButton.GetComponent<CanvasGroup>();
            extraRewardCanvasGroup = extraRewardButton.GetComponent<CanvasGroup>();

            coinsPanelScalable = new UIScaleAnimation(coinsPanelUI);
        }

        #region Show/Hide
        public override void PlayShowAnimation()
        {
            extraRewardCanvasGroup.alpha = 0;
            extraRewardCanvasGroup.gameObject.SetActive(false);
            extraRewardCanvasGroup.interactable = false;

            nextLevelCanvasGroup.alpha = 0;
            nextLevelCanvasGroup.gameObject.SetActive(false);
            nextLevelCanvasGroup.interactable = false;

            LevelData levelData = LevelController.LevelRepresentation.LevelData;

            GameData gameData = GameData.Data;
            currentReward = levelData.Type == LevelType.Normal ? gameData.DefaultReward : gameData.BossReward;
            rewardMultiplier = gameData.RewardMultiplier;

            Currency rewardCurrency = currentReward.Currency;
            extraRewardCurrencyImage.sprite = rewardCurrency.Icon;
            extraRewardMultiplierText.text = $"云暖 x{rewardMultiplier}";

            nextLevelRewardCurrencyImage.sprite = rewardCurrency.Icon;
            nextLevelRewardText.text = currentReward.Amount.ToString();
            extraRewardText.text = (currentReward.Amount * rewardMultiplier).ToString();

            coinsPanelUI.Init(currentReward.CurrencyType);

            coinsPanelScalable.Hide(immediately: true);

            backgroundFade.Show(duration: 0.3f);

            coinsPanelScalable.Show();

            AdsSettings adsSettings = Monetization.AdsSettings;
            if (adsSettings.RewardedVideoType != AdProvider.Disable && Monetization.IsActive)
            {
                extraRewardCanvasGroup.gameObject.SetActive(true);
                extraRewardCanvasGroup.interactable = true;
                extraRewardCanvasGroup.alpha = 1.0f;
            }

            nextLevelCanvasGroup.gameObject.SetActive(true);
            nextLevelCanvasGroup.interactable = true;
            nextLevelCanvasGroup.alpha = 1.0f;

            UIController.OnPageOpened(this);
        }

        public override void PlayHideAnimation()
        {
            UIController.OnPageClosed(this);
        }
        #endregion

        #region Buttons
        private void OnExtraRewardButtonClicked()
        {
            GraphicRaycaster.enabled = false;

            AudioController.PlaySound(AudioController.AudioClips.buttonSound);

            AdsManager.ShowRewardBasedVideo((reward) =>
            {
                if(reward)
                {
                    int rewardAmount = currentReward.Amount * rewardMultiplier;

                    FloatingCloud.SpawnCurrency(currentReward.CurrencyType.ToString(), (RectTransform)extraRewardButton.transform, coinsPanelUI.Image.rectTransform, 10, "", () =>
                    {
                        CurrencyController.Add(currentReward.CurrencyType, rewardAmount, "CompleteRV");

                        GameController.OnCompleteRewardRecieved();
                    });
                }
                else
                {
                    GraphicRaycaster.enabled = true;
                }
            }, "LevelComplete");
        }

        private void OnNextLevelButtonClicked()
        {
            AudioController.PlaySound(AudioController.AudioClips.buttonSound);

            GraphicRaycaster.enabled = false;

            FloatingCloud.SpawnCurrency(currentReward.CurrencyType.ToString(), (RectTransform)nextLevelButton.transform, coinsPanelUI.Image.rectTransform, 10, "", () =>
            {
                CurrencyController.Add(currentReward.CurrencyType, currentReward.Amount, "Complete");

                GameController.OnCompleteRewardRecieved();
            });
        }
        #endregion
    }
}
