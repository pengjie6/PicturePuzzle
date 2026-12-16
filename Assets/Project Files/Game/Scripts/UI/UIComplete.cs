using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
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

        /// <summary>本局双倍奖励是否已领取（防止重复触发）。</summary>
        private bool extraRewardClaimed;

        public override void Init()
        {
            NotchSaveArea.RegisterRectTransform(safeAreaRectTransform);

            nextLevelButton.onClick.AddListener(OnNextLevelButtonClicked);
            extraRewardButton.onClick.AddListener(OnExtraRewardButtonClicked);

            nextLevelCanvasGroup = nextLevelButton.GetComponent<CanvasGroup>();
            extraRewardCanvasGroup = extraRewardButton.GetComponent<CanvasGroup>();

            coinsPanelScalable = new UIScaleAnimation(coinsPanelUI);

            // 广告入口可见性增强：按钮顶部叠加"广告"角标（字体复用现有 CJK 文本，保证"广告"二字可渲染）
            ExtraRewardAdBadge.Attach(extraRewardButton, extraRewardMultiplierText.font);
        }

        #region Show/Hide
        public override void PlayShowAnimation()
        {
            extraRewardClaimed = false;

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
            extraRewardMultiplierText.text = $"彩晶 x{rewardMultiplier}";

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
            if (extraRewardClaimed) return;

            AudioController.PlaySound(AudioController.AudioClips.buttonSound);

            // 先弹出 AdConfirm 确认面板：玩家点"确认"后才播放激励广告
            AdConfirm.Show(OnExtraRewardAdWatched);

            // 监视弹窗：若玩家直接关闭/广告失败未发放，清理残留回调，避免影响其他广告入口
            StartCoroutine(WatchAdConfirmWindow());
        }

        private IEnumerator WatchAdConfirmWindow()
        {
            yield return null; // 等弹窗实例化

            GameObject confirmGo = AdConfirmHelper.GetInstanceObject();
            if (confirmGo == null) yield break;

            yield return new WaitUntil(() => confirmGo == null || !confirmGo.activeInHierarchy);

            if (!extraRewardClaimed)
            {
                AdConfirmHelper.ClearRewardCallback();
            }
        }

        private void OnExtraRewardAdWatched()
        {
            // 过期保护：页面已关闭/已领取时不再发放（回调可能被其他入口复用后残留）
            if (!gameObject.activeInHierarchy || extraRewardClaimed) return;

            extraRewardClaimed = true;

            // 用完即清，让 AdRewardGranter 之后能重新给"看广告领500"入口挂回调
            AdConfirmHelper.ClearRewardCallback();

            GraphicRaycaster.enabled = false;

            int rewardAmount = currentReward.Amount * rewardMultiplier;

            FloatingCloud.SpawnCurrency(currentReward.CurrencyType.ToString(), (RectTransform)extraRewardButton.transform, coinsPanelUI.Image.rectTransform, 10, "", () =>
            {
                CurrencyController.Add(currentReward.CurrencyType, rewardAmount, "CompleteRV");

                GameController.OnCompleteRewardRecieved();
            });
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
