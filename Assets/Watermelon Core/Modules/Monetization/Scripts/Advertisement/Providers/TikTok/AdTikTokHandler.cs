using System.Threading.Tasks;
using UnityEngine;

namespace Watermelon
{
    /// <summary>
    /// 抖音小游戏广告 Provider。
    /// 桥接到项目自带的 AdSDK（AdManager / TikTokPlatform，基于 TTSDK），
    /// AdManager 负责 TT.InitSDK 与广告位配置，本类只做路由与回调转换。
    /// </summary>
    public class AdTikTokHandler : AdProviderHandler
    {
        private const int WAIT_FRAMES_LIMIT = 600; // 最多等待约 10 秒

        public AdTikTokHandler(AdProvider providerType) : base(providerType) { }

        protected override async Task<bool> InitProviderAsync()
        {
            if (Monetization.VerboseLogging)
                Debug.Log("[AdsManager]: 抖音广告 Provider 正在初始化...");

            // 等待场景中的 AdManager（负责 TT.InitSDK + 创建 TikTokPlatform）就绪。
            // AdManager 位于 Init 场景，Awake 即注册 Instance，Start 中创建平台实例。
            for (int i = 0; i < WAIT_FRAMES_LIMIT; i++)
            {
                if (AdManager.Instance != null && AdManager.Instance.PlatformInstance != null)
                {
                    if (Monetization.VerboseLogging)
                        Debug.Log("[AdsManager]: 抖音广告 Provider 初始化完成");

                    return true;
                }

                await Task.Delay(16);
            }

            Debug.LogWarning("[AdsManager]: 未找到 AdManager 或平台实例，抖音广告 Provider 初始化超时（广告将不可用）");
            return false;
        }

        #region Banner（抖音小游戏不支持横幅广告）

        public override void ShowBanner()
        {
            // 抖音小游戏没有 Banner 广告位，忽略
        }

        public override void HideBanner() { }

        public override void DestroyBanner() { }

        #endregion

        #region 插屏广告

        public override void RequestInterstitial()
        {
            // TikTokPlatform 在创建实例时已自动预加载，无需额外请求
        }

        public override bool IsInterstitialLoaded()
        {
            // 抖音 SDK 的插屏加载状态由 TikTokPlatform 内部处理（未就绪时自行跳过展示），
            // 这里始终视为已就绪，让 AdsManager 的展示流程得以进行
            return true;
        }

        public override void ShowInterstitial(AdvertisementCallback callback)
        {
            var platform = AdManager.Instance != null ? AdManager.Instance.PlatformInstance : null;
            if (platform == null)
            {
                AdsManager.ExecuteInterstitialCallback(false);
                return;
            }

            AdsManager.OnProviderAdDisplayed(providerType, AdType.Interstitial);

            try
            {
                platform.ShowInterstitialAd(AdManager.Instance.PickScreenAdId);
                // 抖音插屏没有展示结果回调，展示后即视为完成（OnClose 时机无法捕获）
                AdsManager.OnProviderAdClosed(providerType, AdType.Interstitial);
                AdsManager.ExecuteInterstitialCallback(true);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[AdsManager]: 插屏广告展示失败：{e.Message}");
                AdsManager.ExecuteInterstitialCallback(false);
            }
        }

        #endregion

        #region 激励视频

        public override void RequestRewardedVideo()
        {
            // TikTokPlatform 在创建实例时已自动预加载，无需额外请求
        }

        public override bool IsRewardedVideoLoaded()
        {
            // 抖音激励视频按次创建实例，实例存在即视为可用
            return true;
        }

        public override void ShowRewardedVideo(AdvertisementCallback callback)
        {
            var platform = AdManager.Instance != null ? AdManager.Instance.PlatformInstance : null;
            if (platform == null)
            {
                AdsManager.ExecuteRewardVideoCallback(false);
                return;
            }

            platform.ShowRewardedVideoAd(AdManager.Instance.PickVideoAdId,
                onSuccess: () =>
                {
                    AdsManager.ExecuteRewardVideoCallback(true);
                },
                onFail: (errorMsg) =>
                {
                    if (!string.IsNullOrEmpty(errorMsg))
                        Debug.LogWarning($"[AdsManager]: 激励视频失败：{errorMsg}");

                    AdsManager.ExecuteRewardVideoCallback(false);
                });
        }

        #endregion
    }
}
