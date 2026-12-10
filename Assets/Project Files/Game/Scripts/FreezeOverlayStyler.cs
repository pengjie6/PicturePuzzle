using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace Watermelon
{
    /// <summary>
    /// 替换"冻结时间"道具的全屏覆盖层贴图 —— 独立文件，不改动任何现有代码。
    ///
    /// 问题原因：
    /// 使用冻结时间道具（PUType.FreezeTimer，道具栏第一个）时，PUFreezeVisualsBehavior 会把
    /// UI Game.prefab 里 "PU Freeze Overlay" 这张 1080x1920 的全屏图淡入，并持续 10 秒。
    /// 而这张图是模板自带的占位美术（freeze_screen_overlay_full.png）：
    /// 浅蓝圆角边框 + 浅蓝椭圆环 + 浅蓝圆角方块 —— 正好横在棋盘正中央，把视野挡死。
    ///
    /// 本脚本做的事：
    /// 运行时生成一张"柔和蓝色光晕"贴图（中间几乎透明、越靠边越亮），
    /// 赋给那个覆盖层 Image，让冻结特效变成一层轻薄的冷色调氛围，不再遮挡棋盘。
    ///
    /// 若以后想恢复模板原始表现，把 ENABLED 改为 false 即可。
    /// </summary>
    public static class FreezeOverlayStyler
    {
        /// <summary>true = 使用柔和光晕替换占位大圈；false = 恢复模板原始覆盖图。</summary>
        private static readonly bool ENABLED = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (!ENABLED) return;

            GameObject host = new GameObject("[FREEZE OVERLAY STYLER]");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<FreezeOverlayStylerRunner>();
        }
    }

    public class FreezeOverlayStylerRunner : MonoBehaviour
    {
        private const float CHECK_INTERVAL = 0.5f;

        /// <summary>光晕主色（浅冰蓝）。</summary>
        private static readonly Color GLOW_COLOR = new Color(0.62f, 0.84f, 1.0f, 1.0f);

        private float nextCheckTime;

        private Sprite softSprite;

        private PUFreezeVisualsBehavior behavior;
        private FieldInfo overlayImageField;
        private FieldInfo defaultColorField;

        private bool logged;

        private void Update()
        {
            if (Time.unscaledTime < nextCheckTime) return;
            nextCheckTime = Time.unscaledTime + CHECK_INTERVAL;

            try
            {
                Apply();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FreezeOverlayStyler] 应用光晕失败：{e.Message}");
            }
        }

        private void Apply()
        {
            // 场景切换后组件会被销毁，这里会自动重新查找（含未激活对象）
            if (behavior == null)
            {
                PUFreezeVisualsBehavior[] candidates = Resources.FindObjectsOfTypeAll<PUFreezeVisualsBehavior>();
                for (int i = 0; i < candidates.Length; i++)
                {
                    PUFreezeVisualsBehavior candidate = candidates[i];
                    if (candidate == null) continue;
                    if (!candidate.gameObject.scene.IsValid()) continue;

                    behavior = candidate;
                    break;
                }

                if (behavior == null) return;
            }

            if (overlayImageField == null)
                overlayImageField = typeof(PUFreezeVisualsBehavior).GetField(
                    "overlayImage", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            if (defaultColorField == null)
                defaultColorField = typeof(PUFreezeVisualsBehavior).GetField(
                    "defaultOverlayColor", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            Image overlayImage = overlayImageField?.GetValue(behavior) as Image;
            if (overlayImage == null) return;

            if (softSprite == null)
                softSprite = BuildSoftGlowSprite();

            if (overlayImage.sprite != softSprite)
            {
                overlayImage.sprite = softSprite;
                overlayImage.type = Image.Type.Simple;
                overlayImage.preserveAspect = false;
                overlayImage.raycastTarget = false;

                if (!logged)
                {
                    logged = true;
                    Debug.Log("[FreezeOverlayStyler] 冻结特效已替换为柔和蓝色光晕（不再遮挡棋盘）");
                }
            }

            // 让淡入的最终颜色为"冰蓝 + 完全不透明"，
            // 真正的透明度由贴图自身的 alpha 渐变决定（中间通透、边缘渐亮）。
            defaultColorField?.SetValue(behavior, GLOW_COLOR);
        }

        /// <summary>
        /// 生成 256x256 的柔和光晕：中心几乎透明，向四周平滑增强，四角最亮。
        /// 这样棋盘中央（玩家真正要看的地方）完全不受影响。
        /// </summary>
        private static Sprite BuildSoftGlowSprite()
        {
            const int SIZE = 256;

            Texture2D texture = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "FreezeGlow"
            };

            Color32[] pixels = new Color32[SIZE * SIZE];
            float half = SIZE * 0.5f;
            const float INV_SQRT2 = 0.70710678f;

            for (int y = 0; y < SIZE; y++)
            {
                float dy = (y + 0.5f - half) / half;

                for (int x = 0; x < SIZE; x++)
                {
                    float dx = (x + 0.5f - half) / half;

                    // 0 = 屏幕中心，1 = 四角
                    float radius = Mathf.Sqrt(dx * dx + dy * dy) * INV_SQRT2;

                    // 中间 45% 区域几乎全透明，之后平滑过渡到边缘
                    float t = Mathf.InverseLerp(0.45f, 1.0f, radius);
                    t = t * t * (3f - 2f * t); // smoothstep

                    float alpha = 0.05f + t * 0.33f;

                    pixels[y * SIZE + x] = new Color32(255, 255, 255,
                        (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            return Sprite.Create(texture, new Rect(0, 0, SIZE, SIZE), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
