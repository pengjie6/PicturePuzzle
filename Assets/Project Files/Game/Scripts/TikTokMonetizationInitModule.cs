using UnityEngine;

namespace Watermelon
{
    /// <summary>
    /// 抖音小游戏变现初始化模块。
    /// 项目已移除 AdMob / AppLovin / LevelPlay 等第三方广告 SDK，
    /// 广告统一通过 AdSDK 的 AdManager（TTSDK，抖音小游戏）提供。
    /// 本模块在 Core 初始化时激活 Watermelon AdsManager 并路由到抖音 Provider，
    /// 使游戏 UI 中的 AdsManager.ShowRewardBasedVideo / ShowInterstitial 等调用真正走抖音广告。
    /// </summary>
    [RegisterModule("Monetization (TikTok)", order: 10)]
    public class TikTokMonetizationInitModule : InitModule
    {
        public override string ModuleName => "Monetization (TikTok)";

        [SerializeField] MonetizationSettings settings;
        public MonetizationSettings Settings => settings;

        public override void CreateComponent()
        {
            if (settings == null)
            {
                Debug.LogError("[Monetization]: 变现设置（Monetization Settings）未配置！", this);

                return;
            }

            // 激活 Monetization 并初始化广告系统（广告位由 Init 场景中的 AdManager 提供）
            Monetization.Init(settings);
            AdsManager.Init(settings);
        }
    }
}
