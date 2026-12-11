using System;
using System.Reflection;
using UnityEngine;

namespace Watermelon
{
    /// <summary>
    /// 激励广告奖励发放（独立文件，不改动任何现有代码/场景/预制体）。
    ///
    /// 背景：AdSDK 的 AdConfirm 弹窗（"添加星辉 / 看广告领星辉"）由 jiliBtn
    /// 按钮的序列化事件直接 SetActive 显示，绕过了 AdConfirm.Show()，
    /// 导致其私有回调 onCompleted 始终为 null——玩家看完激励视频后
    /// 不会收到任何星辉奖励。
    ///
    /// v2 修复（2026-12-11）：旧版用 GetField("instance")/GetField("onCompleted")
    /// 按名字反射，但 OPS Obfuscator 开启了 Obfuscate_Fields=True，
    /// WebGL 构建会把这两个私有字段重命名，导致 GetField 返回 null、
    /// 回调永远挂不上 → 看完广告静默不发金币。
    ///
    /// 新策略：按"字段类型"匹配而不是按名字匹配——
    ///   - 静态单例字段：类型为 AdConfirm 的 static 字段（全局唯一）
    ///   - 回调字段：类型为 Action 的私有实例字段（AdConfirm 中唯一）
    /// 无论字段被混淆成什么名字都能找到。
    ///
    /// 关键细节：AdConfirm 根物体默认隐藏，其 Awake（注册单例的地方）
    /// 要等弹窗第一次被激活才运行。因此必须持续轮询：单例一出现就补挂回调。
    ///
    /// 若以后想调整奖励数额，修改下方 REWARD_COINS 即可；
    /// 把 ENABLED 改为 false 可恢复模板默认行为（看完广告无奖励）。
    /// </summary>
    public class AdRewardGranter : MonoBehaviour
    {
        /// <summary>true = 看完激励广告发放星辉；false = 恢复模板默认行为。</summary>
        private static readonly bool ENABLED = true;

        /// <summary>每次完整观看激励视频奖励的星辉数量。</summary>
        private const int REWARD_COINS = 500;

        private static FieldInfo instanceField;   // AdConfirm 的静态单例字段（按类型匹配）
        private static FieldInfo callbackField;   // AdConfirm 的回调字段（按 Action 类型匹配）
        private static bool fieldLookupFailedLogged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            if (!ENABLED) return;

            // 创建常驻宿主物体，跨场景持续轮询（弹窗实例可能在任意时刻出现）
            GameObject host = new GameObject("AdRewardGranter (Host)");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<AdRewardGranter>();
            Debug.Log("[AdRewardGranter] v2 已启动（按类型反射，抗混淆字段重命名）。");
        }

        private void Update()
        {
            // 约 10 帧检查一次（弹窗从显示到点击"确定"有数秒间隔，足够挂载）
            if (Time.frameCount % 10 != 0) return;

            HookRewardCallback();
        }

        /// <summary>
        /// 按字段类型定位 AdConfirm 的单例字段与回调字段（对混淆重命名免疫）。
        /// </summary>
        private static void ResolveFields()
        {
            Type t = typeof(AdConfirm);

            // 静态单例：类型恰为 AdConfirm 的 static 字段
            foreach (FieldInfo f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (f.FieldType == t && f.IsStatic)
                {
                    instanceField = f;
                    break;
                }
            }

            // 回调：类型为 Action 的实例字段（AdConfirm 中唯一）
            foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (f.FieldType == typeof(Action))
                {
                    callbackField = f;
                    break;
                }
            }

            if (instanceField == null || callbackField == null)
            {
                if (!fieldLookupFailedLogged)
                {
                    fieldLookupFailedLogged = true;
                    Debug.LogError($"[AdRewardGranter] 无法按类型定位 AdConfirm 字段：" +
                        $"instance={(instanceField != null ? instanceField.Name : "未找到")} " +
                        $"callback={(callbackField != null ? callbackField.Name : "未找到")}。" +
                        "请确认 AdConfirm 结构未被大改。");
                }
                return;
            }

            Debug.Log($"[AdRewardGranter] 字段定位成功（混淆后实际名）：{instanceField.Name} / {callbackField.Name}");
        }

        private static void HookRewardCallback()
        {
            if (instanceField == null || callbackField == null)
            {
                ResolveFields();
                if (instanceField == null || callbackField == null) return;
            }

            // 弹窗尚未实例化/激活时单例为 null，静默跳过，下轮再查
            object raw = instanceField.GetValue(null);
            if (!(raw is AdConfirm adConfirm) || adConfirm == null) return;

            // 回调已被设置过（含其他代码调用 AdConfirm.Show 设置的）则不覆盖
            if (callbackField.GetValue(adConfirm) is Action existing && existing != null) return;

            callbackField.SetValue(adConfirm, (Action)GrantReward);
            Debug.Log($"[AdRewardGranter] 已挂载激励广告奖励回调（{REWARD_COINS} 星辉/次）。");
        }

        private static void GrantReward()
        {
            CurrencyController.Add(CurrencyType.Coins, REWARD_COINS, "AdConfirmRV");
            SaveController.MarkAsSaveIsRequired();
            Debug.Log($"[AdRewardGranter] 激励视频观看完成，发放 {REWARD_COINS} 星辉。");
        }
    }
}
