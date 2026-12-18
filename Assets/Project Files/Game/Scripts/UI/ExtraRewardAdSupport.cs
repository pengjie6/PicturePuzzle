using System;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Watermelon
{
    /// <summary>
    /// 通关界面"看广告领双倍"按钮的可见性增强 + AdConfirm 复用辅助。
    ///
    /// 1. ExtraRewardAdBadge：在按钮顶部叠加一个"广告"角标（暖黄底、深蓝字、呼吸动画），
    ///    让玩家一眼看出这是广告入口。纯运行时构建，不改预制体。
    ///
    /// 2. AdConfirmHelper：按"字段类型"反射访问 AdConfirm 的单例与回调
    ///    （与 AdRewardGranter 同款抗混淆方案——OPS 会重命名私有字段，按名字反射不可靠），
    ///    用于弹窗关闭后清理残留回调，避免过期回调影响"看广告领500"入口。
    /// </summary>
    public static class ExtraRewardAdBadge
    {
        private const string BadgeName = "AdBadge";

        /// <summary>在按钮顶部挂一个"广告"角标，重复调用安全（已存在则重建）。</summary>
        public static void Attach(Button ownerButton, TMP_FontAsset cjkFont)
        {
            if (ownerButton == null) return;

            Transform old = ownerButton.transform.Find(BadgeName);
            if (old != null) UnityEngine.Object.Destroy(old.gameObject);

            GameObject badge = new GameObject(BadgeName, typeof(RectTransform), typeof(Image), typeof(AdBadgePulse));
            RectTransform rt = badge.GetComponent<RectTransform>();
            rt.SetParent(ownerButton.transform, false);
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 2f);   // 骑在按钮上边缘，像个标签
            rt.sizeDelta = new Vector2(204f, 52f);
            rt.localScale = Vector3.one;

            Image bg = badge.GetComponent<Image>();
            bg.sprite = RoundedSpriteFactory.Get();
            bg.type = Image.Type.Sliced;
            bg.color = new Color(1f, 0.72f, 0.24f);      // 暖黄，贴合暮蓝主题

            GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform lrt = labelGo.GetComponent<RectTransform>();
            lrt.SetParent(badge.transform, false);
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;

            TextMeshProUGUI label = labelGo.GetComponent<TextMeshProUGUI>();
            label.font = cjkFont;
            label.text = "视频广告";
            label.fontSize = 38;
            label.color = new Color(0.10f, 0.14f, 0.24f); // 深暮蓝
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
        }
    }

    /// <summary>角标呼吸动画（用 unscaledDeltaTime，广告暂停 timeScale 时仍在动）。</summary>
    public class AdBadgePulse : MonoBehaviour
    {
        private float t;

        private void Update()
        {
            t += Time.unscaledDeltaTime * 3.5f;
            float s = 1f + Mathf.Sin(t) * 0.08f;
            transform.localScale = new Vector3(s, s, 1f);
        }
    }

    /// <summary>抗混淆的 AdConfirm 反射访问器（按字段类型匹配，不依赖字段名）。</summary>
    public static class AdConfirmHelper
    {
        private static FieldInfo instanceField;   // AdConfirm 的静态单例字段
        private static FieldInfo callbackField;   // onCompleted（唯一的 Action 实例字段）

        private static void ResolveFields()
        {
            if (instanceField != null && callbackField != null) return;

            Type t = typeof(AdConfirm);

            foreach (FieldInfo f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (f.IsStatic && f.FieldType == t)
                {
                    instanceField = f;
                    break;
                }
            }

            foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (f.FieldType == typeof(Action))
                {
                    callbackField = f;
                    break;
                }
            }
        }

        /// <summary>取当前 AdConfirm 单例的 GameObject；未实例化返回 null。</summary>
        public static GameObject GetInstanceObject()
        {
            ResolveFields();
            if (instanceField == null) return null;

            AdConfirm adConfirm = instanceField.GetValue(null) as AdConfirm;
            return adConfirm != null ? adConfirm.gameObject : null;
        }

        /// <summary>清空 AdConfirm 的奖励回调（调用后 AdRewardGranter 可重新挂载"领500"回调）。</summary>
        public static void ClearRewardCallback()
        {
            ResolveFields();
            if (instanceField == null || callbackField == null) return;

            AdConfirm adConfirm = instanceField.GetValue(null) as AdConfirm;
            if (adConfirm == null) return;

            callbackField.SetValue(adConfirm, null);
        }
    }

    /// <summary>运行时生成圆角矩形白色贴图（9-slice 边框，任意尺寸不失真）。</summary>
    internal static class RoundedSpriteFactory
    {
        private static Sprite cached;

        internal static Sprite Get()
        {
            if (cached != null) return cached;

            const int size = 96;
            const float radius = size * 0.32f;

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 到"圆角矩形"内部的有符号距离判定
                    float cx = Mathf.Clamp(x, radius, size - radius);
                    float cy = Mathf.Clamp(y, radius, size - radius);
                    float dx = x - cx;
                    float dy = y - cy;
                    bool inside = dx * dx + dy * dy <= radius * radius;
                    pixels[y * size + x] = inside
                        ? new Color32(255, 255, 255, 255)
                        : new Color32(0, 0, 0, 0);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            cached = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            return cached;
        }
    }
}
