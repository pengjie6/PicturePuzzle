using UnityEngine;
using UnityEngine.UI;
using Watermelon.IAPStore;

namespace Watermelon
{
    public class UIMainMenu : UIPage
    {
        public readonly float BUTTONS_RIGHT_OFFSET_X = 300F;

        [BoxGroup("References", "References")]
        [SerializeField] RectTransform safeAreaRectTransform;
        [BoxGroup("References")]
        [SerializeField] RectTransform tapToPlayRect;

        [BoxGroup("Top Panel", "Top Panel")]
        [SerializeField] CurrencyUIPanelSimple coinsPanel;

        [BoxGroup("Side Buttons", "Side Buttons")]
        [SerializeField] UIMainMenuButton noAdsButton;
        [BoxGroup("Side Buttons")]
        [SerializeField] UIMainMenuButton storeButton;
        [BoxGroup("Side Buttons")]
        [SerializeField] UIMainMenuButton freeCoinsButton;

        // 看激励视频免费领金币的奖励数量（道具价格约 100 金币，奖励 100 正好够买一个道具）
        private const int FREE_COINS_REWARD = 100;

        [BoxGroup("Static Map", "Static Map")]
        [SerializeField] StaticMapPanel staticMapPanel;
                
        private UIScaleAnimation coinsLabelScalable;

        private void OnEnable()
        {
            AdsManager.ForcedAdDisabled += ForceAdPurchased;
        }

        private void OnDisable()
        {
            AdsManager.ForcedAdDisabled -= ForceAdPurchased;
        }

        public override void Init()
        {
            coinsLabelScalable = new UIScaleAnimation(coinsPanel);
            coinsPanel.Init();

            staticMapPanel.Init();

            if (noAdsButton.Button != null)
            {
                noAdsButton.Init(BUTTONS_RIGHT_OFFSET_X);
                noAdsButton.Button.onClick.AddListener(NoAdButton);
            }

            if (storeButton.Button != null)
            {
                storeButton.Init(BUTTONS_RIGHT_OFFSET_X);
                storeButton.Button.onClick.AddListener(StoreButton);
            }

            if (freeCoinsButton != null && freeCoinsButton.Button != null)
            {
                freeCoinsButton.Init(BUTTONS_RIGHT_OFFSET_X);
                freeCoinsButton.Button.onClick.AddListener(OnFreeCoinsButtonClicked);
            }

            coinsPanel.AddButton.onClick.AddListener(AddCoinsButton);

            NotchSaveArea.RegisterRectTransform(safeAreaRectTransform);
        }

        #region Show/Hide

        public override void PlayShowAnimation()
        {
            HideAdButton(true);

            coinsLabelScalable.Show();

            ShowAdButton();

            if (storeButton.Button != null) storeButton.Show();

            // 激励视频可用时显示"看广告领金币"按钮，否则隐藏
            if (freeCoinsButton != null && freeCoinsButton.Button != null)
            {
                AdsSettings adsSettings = Monetization.AdsSettings;
                if (adsSettings.RewardedVideoType != AdProvider.Disable && Monetization.IsActive)
                {
                    freeCoinsButton.Show();
                }
                else
                {
                    freeCoinsButton.Hide(immediately: true);
                }
            }

            UIController.OnPageOpened(this);
        }

        public override void PlayHideAnimation()
        {
            UIController.OnPageClosed(this);
        }

        #endregion

        #region Side Buttons

        private void ShowAdButton(bool immediately = false)
        {
            if (noAdsButton.Button == null) return; // 去广告按钮已移除

            if (AdsManager.IsForcedAdEnabled())
            {
                noAdsButton.Show(immediately);
            }
            else
            {
                noAdsButton.Hide(immediately: true);
            }
        }

        private void HideAdButton(bool immediately = false)
        {
            if (noAdsButton.Button == null) return; // 去广告按钮已移除

            if(AdsManager.IsForcedAdEnabled())
            {
                noAdsButton.Hide(immediately);
            }
        }

        private void ForceAdPurchased()
        {
            if (noAdsButton.Button == null) return; // 去广告按钮已移除

            noAdsButton.Hide(true);
        }

        #endregion


        #region Buttons

        public void NoAdButton()
        {
            UIController.ShowPage<UINoAdsOffer>();

            AudioController.PlaySound(AudioController.AudioClips.buttonSound);
        }

        public void StoreButton()
        {
            UIController.ShowPage<UIStore>();

            AudioController.PlaySound(AudioController.AudioClips.buttonSound);
        }

        public void AddCoinsButton()
        {
            UIController.ShowPage<UIStore>();

            AudioController.PlaySound(AudioController.AudioClips.buttonSound);
        }

        // 看激励视频免费领金币
        public void OnFreeCoinsButtonClicked()
        {
            AudioController.PlaySound(AudioController.AudioClips.buttonSound);

            AdsManager.ShowRewardBasedVideo((reward) =>
            {
                if (reward)
                {
                    // 金币飞行动画：从按钮飞向顶部金币栏，落账后数量入存档
                    FloatingCloud.SpawnCurrency(CurrencyType.Coins.ToString(),
                        (RectTransform)freeCoinsButton.Button.transform,
                        coinsPanel.Image.rectTransform, 10, "",
                        () =>
                        {
                            CurrencyController.Add(CurrencyType.Coins, FREE_COINS_REWARD, "FreeCoinsRV");

                            AudioController.PlaySound(AudioController.AudioClips.actionDone);
                        });
                }
            }, "MainMenuFreeCoins");
        }

        #endregion
    }
}
