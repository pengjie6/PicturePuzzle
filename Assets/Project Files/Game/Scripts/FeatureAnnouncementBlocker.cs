using UnityEngine;

namespace Watermelon
{
    /// <summary>
    /// 关闭"新功能预告弹窗"（FeatureAnnouncementPopup）——独立文件，不改动任何现有代码。
    ///
    /// 问题原因：
    /// 该弹窗是按横屏布局设计的（标题/关闭按钮锚定在左右两侧），竖屏下关闭按钮被挤出屏幕，
    /// 一旦弹出就永远关不掉；而它中间那张 550x550 的"预览大图"（如 combine.png：浅蓝椭圆环 +
    /// 圆角矩形）会一直悬在棋盘上方挡视野——就是你看到的那个圈。
    ///
    /// 本脚本做两件事：
    /// 1. 弹窗一旦被显示，立即关闭（同时解除它的暂停，避免卡死）；
    /// 2. 兜底：如果弹窗处于"画布开着但状态异常"的情况，直接关掉它的画布。
    ///
    /// 若以后想恢复功能预告，把下方 ENABLED 改为 false 即可。
    /// </summary>
    public static class FeatureAnnouncementBlocker
    {
        /// <summary>true = 关闭功能预告弹窗；false = 恢复模板默认行为。</summary>
        private static readonly bool ENABLED = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (!ENABLED) return;

            GameObject host = new GameObject("[FEATURE ANNOUNCEMENT BLOCKER]");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<FeatureAnnouncementBlockerRunner>();
        }
    }

    public class FeatureAnnouncementBlockerRunner : MonoBehaviour
    {
        private const float CHECK_INTERVAL = 0.2f;

        private float nextCheckTime;
        private FeatureAnnouncementPopup cachedPopup;
        private int logCount;

        private void Update()
        {
            if (Time.unscaledTime < nextCheckTime) return;
            nextCheckTime = Time.unscaledTime + CHECK_INTERVAL;

            try
            {
                if (cachedPopup == null)
                {
                    cachedPopup = Object.FindObjectOfType<FeatureAnnouncementPopup>(true);
                    if (cachedPopup == null) return;
                }

                if (cachedPopup.IsPageDisplayed)
                {
                    // 正常路径：让 UIController 走完整的关闭流程（含解除暂停）
                    UIController.HidePage<FeatureAnnouncementPopup>();

                    Log();
                }
                else if (cachedPopup.Canvas != null && cachedPopup.Canvas.enabled)
                {
                    // 兜底：画布还亮着但状态已异常，直接关掉画布
                    cachedPopup.DisableCanvas();

                    Log();
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[FeatureAnnouncementBlocker] 检查异常：{e.Message}");
            }
        }

        private void Log()
        {
            logCount++;

            if (logCount <= 3)
            {
                Debug.Log("[FeatureAnnouncementBlocker] 已关闭功能预告弹窗（避免大图标挡视野）");
            }
        }
    }
}
