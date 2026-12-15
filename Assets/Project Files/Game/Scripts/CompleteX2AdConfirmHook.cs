using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Watermelon
{
    /// <summary>
    /// 完成面板「金币 x2」按钮接入 AdConfirm 确认弹窗（独立文件，不改动任何现有代码/场景/预制体）。
    ///
    /// 现状：UIComplete.OnExtraRewardButtonClicked 直接调 AdsManager.ShowRewardBasedVideo，
    /// 点击后没有任何确认弹窗。本文件在运行时接管该按钮，新流程为：
    ///   点击「金币 x2」→ 弹出 AdConfirm 确认面板 → 点「确定」→ 真机播放激励视频
    ///   → 看完广告才发放 双倍金币；编辑器内（无真广告平台）点「确定」即发放。
    ///
    /// 实现要点（与 AdRewardGranter 同款抗混淆思路）：
    ///  - 轮询定位 UIComplete 实例，按「按钮内 TMP 文本含 x + 数字」识别双倍按钮
    ///    （不依赖字段名，对 OPS Obfuscator 的字段重命名免疫）；
    ///  - Button.onClick.RemoveAllListeners() 只移除运行时监听（即 UIComplete.Init
    ///    代码里 AddListener 的那个），再挂自己的监听，Inspector 序列化事件不受影响；
    ///  - 奖励数额从公开数据重算（LevelData.Type → GameData.DefaultReward/BossReward
    ///    × RewardMultiplier），与 PlayShowAnimation 的口径完全一致；
    ///  - 看完广告后清空 AdConfirm 的回调字段：jiliBtn 是用序列化事件直接 SetActive
    ///    显示面板、绕过 Show() 的，若残留回调，jiliBtn 看完广告会误触发双倍奖励；
    ///  - 残留触发兜底：若回调在完成面板已关闭后才被触发（先点 x2 又关弹窗、之后经
    ///    jiliBtn 看完广告），此时按 AdRewardGranter 的规则发放 500 檐火，
    ///    保证「看完广告必有奖励」。
    ///
    /// 把 ENABLED 改为 false 即可整体停用，恢复原有「直接播放、无确认」的行为。
    /// </summary>
    public class CompleteX2AdConfirmHook : MonoBehaviour
    {
        /// <summary>true = 双倍按钮先弹确认弹窗；false = 恢复模板默认行为。</summary>
        private static readonly bool ENABLED = true;

        private static FieldInfo adConfirmInstanceField; // AdConfirm 静态单例字段（按类型匹配）
        private static FieldInfo adConfirmCallbackField; // AdConfirm 回调字段（按 Action 类型匹配）

        /// <summary>已接管过的 UIComplete 实例（按 InstanceID 记录，跨关卡重载自动重新接管）。</summary>
        private static readonly HashSet<int> hookedPages = new HashSet<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            if (!ENABLED) return;

            GameObject host = new GameObject("CompleteX2AdConfirmHook (Host)");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<CompleteX2AdConfirmHook>();
            Debug.Log("[CompleteX2AdConfirmHook] 已启动：完成面板「金币 x2」将先弹确认弹窗。");
        }

        private void Update()
        {
            // 约 10 帧检查一次（按钮文本由 PlayShowAnimation 生成，出现到可点击有数秒间隔，足够挂载）
            if (Time.frameCount % 10 != 0) return;

            foreach (UIComplete page in Resources.FindObjectsOfTypeAll<UIComplete>())
            {
                if (page == null) continue;
                if (!page.gameObject.scene.isLoaded) continue; // 跳过 prefab 资产本体
                if (hookedPages.Contains(page.gameObject.GetInstanceID())) continue;

                Button x2Button = FindX2Button(page);
                if (x2Button == null) continue; // 文本尚未生成（面板未展示过），下轮再查

                x2Button.onClick.RemoveAllListeners();
                UIComplete pageRef = page;
                Button buttonRef = x2Button;
                x2Button.onClick.AddListener(() => OnX2Clicked(pageRef, buttonRef));

                hookedPages.Add(page.gameObject.GetInstanceID());
                Debug.Log("[CompleteX2AdConfirmHook] 已接管完成面板「金币 x2」按钮。");
            }
        }

        /// <summary>
        /// 双倍按钮 = 含 TMP 子文本「金币 x2」（小写 x + 数字）的按钮；
        /// 「继续听雨」按钮文本只有数字和汉字，不会误中。
        /// </summary>
        private static Button FindX2Button(UIComplete page)
        {
            foreach (Button button in page.GetComponentsInChildren<Button>(true))
            {
                TextMeshProUGUI[] texts = button.GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (TextMeshProUGUI text in texts)
                {
                    string t = text.text;
                    if (string.IsNullOrEmpty(t)) continue;
                    if (!t.Contains("x") && !t.Contains("X")) continue;

                    bool hasDigit = false;
                    foreach (char c in t)
                    {
                        if (char.IsDigit(c)) { hasDigit = true; break; }
                    }
                    if (hasDigit) return button;
                }
            }
            return null;
        }

        private static void OnX2Clicked(UIComplete page, Button x2Button)
        {
            AudioController.PlaySound(AudioController.AudioClips.buttonSound);

            // 弹确认面板：确认后真机播激励视频，看完回调；编辑器内确认即回调
            AdConfirm.Show(() => OnAdWatched(page, x2Button));
        }

        private static void OnAdWatched(UIComplete page, Button x2Button)
        {
            bool pageActive = page != null && page.gameObject.activeInHierarchy;

            // 先清回调再发奖励，避免奖励过程中被其他路径复用
            ClearAdConfirmCallback();

            if (pageActive)
            {
                GrantDoubleReward(page, x2Button);
            }
            else
            {
                // 残留回调场景：不在完成面板上下文（例如先点 x2 又关弹窗，之后经 jiliBtn
                // 看完广告）。按 AdRewardGranter 的规则兜底发放，保证看完广告必有奖励。
                CurrencyController.Add(CurrencyType.Coins, 500, "AdConfirmRV");
                SaveController.MarkAsSaveIsRequired();
                Debug.Log("[CompleteX2AdConfirmHook] 非完成面板上下文触发，按 jiliBtn 规则发放 500 檐火。");
            }
        }

        /// <summary>
        /// 发放双倍奖励：金额口径与 UIComplete.PlayShowAnimation 一致。
        /// </summary>
        private static void GrantDoubleReward(UIComplete page, Button x2Button)
        {
            LevelRepresentation representation = LevelController.LevelRepresentation;
            LevelData levelData = representation != null ? representation.LevelData : null;
            if (levelData == null)
            {
                Debug.LogError("[CompleteX2AdConfirmHook] LevelRepresentation 不可用，无法计算奖励。");
                return;
            }

            GameData gameData = GameData.Data;
            CurrencyAmount currentReward = levelData.Type == LevelType.Normal ? gameData.DefaultReward : gameData.BossReward;
            int rewardAmount = currentReward.Amount * gameData.RewardMultiplier;
            CurrencyType currencyType = currentReward.CurrencyType;

            CurrencyUIPanelSimple coinsPanel = page.GetComponentInChildren<CurrencyUIPanelSimple>(true);
            RectTransform targetRect = coinsPanel != null && coinsPanel.Image != null ? coinsPanel.Image.rectTransform : null;

            if (targetRect != null)
            {
                // 先入账再飞币：飞币动画链若中断（金币卡在半空）也不影响奖励到账
                CurrencyController.Add(currencyType, rewardAmount, "CompleteX2");
                GameController.OnCompleteRewardRecieved();
                FloatingCloud.SpawnCurrency(currencyType.ToString(), (RectTransform)x2Button.transform, targetRect, 10, "", null);
            }
            else
            {
                CurrencyController.Add(currencyType, rewardAmount, "CompleteX2");
                GameController.OnCompleteRewardRecieved();
            }

            Debug.Log($"[CompleteX2AdConfirmHook] 激励视频观看完成，双倍奖励 +{rewardAmount} {currencyType}。");
        }

        /// <summary>
        /// 清空 AdConfirm 的回调字段（按字段类型定位，抗混淆重命名）。
        /// </summary>
        private static void ClearAdConfirmCallback()
        {
            try
            {
                if (adConfirmInstanceField == null || adConfirmCallbackField == null)
                {
                    Type t = typeof(AdConfirm);

                    foreach (FieldInfo f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (f.FieldType == t && f.IsStatic) { adConfirmInstanceField = f; break; }
                    }

                    foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (f.FieldType == typeof(Action)) { adConfirmCallbackField = f; break; }
                    }
                }

                object instance = adConfirmInstanceField != null ? adConfirmInstanceField.GetValue(null) : null;
                if (instance != null && adConfirmCallbackField != null)
                {
                    adConfirmCallbackField.SetValue(instance, null);
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[CompleteX2AdConfirmHook] 清空 AdConfirm 回调失败：" + e.Message);
            }
        }
    }
}
