using System;
using System.Reflection;
using UnityEngine;

namespace Watermelon
{
    /// <summary>
    /// 激励广告奖励发放（独立文件，不改动任何现有代码/场景/预制体）。
    ///
    /// 背景：AdSDK 的 AdConfirm 弹窗（"添加云暖 / 看广告领云暖"）由 jiliBtn
    /// 按钮的序列化事件直接 SetActive 显示，绕过了 AdConfirm.Show()，
    /// 导致其私有回调 onCompleted 始终为 null——玩家看完激励视频后
    /// 不会收到任何云暖奖励。
    ///
    /// 关键细节：AdConfirm 根物体在 jiliBtn 中默认是隐藏的（m_IsActive=0），
    /// 其 Awake（注册静态单例 instance 的地方）要等弹窗第一次被激活才运行。
    /// 因此不能只在场景加载时挂载一次，必须持续轮询：单例一出现就补挂奖励回调。
    ///
    /// 本组件通过运行时创建的常驻宿主物体定期轮询（约每 10 帧），
    /// 在单例出现且回调为空时挂载 GrantReward：
    /// 看完激励视频发放 REWARD_COINS 枚云暖。
    ///
    /// 若以后想调整奖励数额，修改下方 REWARD_COINS 即可；
    /// 把 ENABLED 改为 false 可恢复模板默认行为（看完广告无奖励）。
    /// </summary>
    public class AdRewardGranter : MonoBehaviour
    {
        /// <summary>true = 看完激励广告发放云暖；false = 恢复模板默认行为。</summary>
        private static readonly bool ENABLED = true;

        /// <summary>每次完整观看激励视频奖励的云暖数量。</summary>
        private const int REWARD_COINS = 500;

        private static FieldInfo instanceField;
        private static FieldInfo callbackField;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            if (!ENABLED) return;

            // 创建常驻宿主物体，跨场景持续轮询（弹窗实例可能在任意时刻出现）
            GameObject host = new GameObject("AdRewardGranter (Host)");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<AdRewardGranter>();
        }

        private void Update()
        {
            // 约 10 帧检查一次（弹窗从显示到点击"确定"有数秒间隔，足够挂载）
            if (Time.frameCount % 10 != 0) return;

            HookRewardCallback();
        }

        private static void HookRewardCallback()
        {
            // 缓存反射字段信息
            if (instanceField == null || callbackField == null)
            {
                instanceField = typeof(AdConfirm).GetField("instance",
                    BindingFlags.NonPublic | BindingFlags.Static);
                callbackField = typeof(AdConfirm).GetField("onCompleted",
                    BindingFlags.NonPublic | BindingFlags.Instance);

                if (instanceField == null || callbackField == null) return;
            }

            // 弹窗尚未实例化/激活时单例为 null，静默跳过，下轮再查
            if (instanceField.GetValue(null) is not AdConfirm adConfirm || adConfirm == null) return;

            // 回调已被设置过（含其他代码调用 AdConfirm.Show 设置的）则不覆盖
            if (callbackField.GetValue(adConfirm) is Action existing && existing != null) return;

            callbackField.SetValue(adConfirm, (Action)GrantReward);
            Debug.Log($"[AdRewardGranter] 已挂载激励广告奖励回调（{REWARD_COINS} 云暖/次）。");
        }

        private static void GrantReward()
        {
            CurrencyController.Add(CurrencyType.Coins, REWARD_COINS, "AdConfirmRV");
            SaveController.MarkAsSaveIsRequired();
            Debug.Log($"[AdRewardGranter] 激励视频观看完成，发放 {REWARD_COINS} 云暖。");
        }
    }
}
