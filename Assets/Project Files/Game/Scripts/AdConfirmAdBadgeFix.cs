using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 修复 AdConfirm 激励视频确认弹窗「广告标识不清晰」的问题（独立新增文件，不改动任何现有脚本/预制体）。
///
/// 原问题：
///   btn_confirm 下的 icon（vd (2).png，原图仅 40x31 的浅色细线图标）localScale 被设为 0.2，
///   实际只渲染约 10x8 像素，叠在棕橙按钮上看起来只是一个小白点。
///
/// 运行时自动处理（仅改内存中的运行时实例，不污染预制体资源）：
///   1. icon 缩放恢复为 1，替换为清晰的白色实心「电视 + 播放三角」图标（48x36），颜色纯白；
///   2. 按钮文字由「确定」改为「看广告」，图标 + 文字整体居中；
///   3. 按钮右上角追加黑底白字的「广告」小角标（不拦截点击）。
///
/// 把 ENABLED 改为 false 即可整体停用。
/// </summary>
public class AdConfirmAdBadgeFix : MonoBehaviour
{
    private static readonly bool ENABLED = true;

    private static readonly HashSet<int> fixedButtons = new HashSet<int>();
    private static Sprite tvPlaySprite;
    private static Sprite roundedSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        if (!ENABLED) return;

        GameObject host = new GameObject("AdConfirmAdBadgeFix (Host)");
        DontDestroyOnLoad(host);
        host.AddComponent<AdConfirmAdBadgeFix>();
    }

    private void Update()
    {
        // 低频轮询即可：AdConfirm 单例只会实例化一次，找到并处理一次后不再重复处理
        if (Time.frameCount % 15 != 0) return;

        foreach (AdConfirm ad in Resources.FindObjectsOfTypeAll<AdConfirm>())
        {
            if (ad == null) continue;
            if (!ad.gameObject.scene.isLoaded) continue; // 跳过 Resources 里的预制体资产本体

            Transform btnTrans = FindDeepChild(ad.transform, "btn_confirm");
            if (btnTrans == null) continue;

            int id = btnTrans.gameObject.GetInstanceID();
            if (fixedButtons.Contains(id)) continue;

            ApplyFix(btnTrans);
            fixedButtons.Add(id);
            Debug.Log("[AdConfirmAdBadgeFix] 已修复激励弹窗「确定」按钮的广告标识。");
        }
    }

    private static void ApplyFix(Transform btn)
    {
        Text btnText = btn.GetComponentInChildren<Text>(true);
        Font font = btnText != null ? btnText.font : null;

        // 1. 图标：恢复缩放、换成高对比白色实心图标
        Transform iconTrans = FindDeepChild(btn, "icon");
        Image iconImg = iconTrans != null ? iconTrans.GetComponent<Image>() : null;
        if (iconImg != null)
        {
            iconImg.transform.localScale = Vector3.one;
            iconImg.sprite = GetTvPlaySprite();
            iconImg.color = Color.white;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            RectTransform irt = iconImg.rectTransform;
            irt.anchorMin = new Vector2(0f, 0.5f);
            irt.anchorMax = new Vector2(0f, 0.5f);
            irt.pivot = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(46f, 36f);
            irt.anchoredPosition = new Vector2(58f, 0f);
            iconImg.transform.SetAsFirstSibling();
        }

        // 2. 按钮文字：明确为「看广告」，并与左侧图标整体居中
        if (btnText != null)
        {
            btnText.text = "看广告";
            btnText.fontSize = 38;
            btnText.alignment = TextAnchor.MiddleCenter;
            btnText.raycastTarget = false;

            RectTransform trt = btnText.rectTransform;
            trt.anchorMin = new Vector2(0.5f, 0.5f);
            trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(160f, 50f);
            trt.anchoredPosition = new Vector2(22f, 0f);
        }

        // 3. 右上角「广告」角标：黑底白字，一眼可辨
        Transform oldBadge = btn.Find("AdBadge");
        if (oldBadge != null) Destroy(oldBadge.gameObject);

        GameObject badge = new GameObject("AdBadge", typeof(RectTransform), typeof(Image));
        badge.transform.SetParent(btn, false);
        badge.transform.localScale = Vector3.one;

        RectTransform brt = (RectTransform)badge.transform;
        brt.anchorMin = new Vector2(1f, 1f);
        brt.anchorMax = new Vector2(1f, 1f);
        brt.pivot = new Vector2(0.5f, 0.5f);
        brt.sizeDelta = new Vector2(82f, 32f);
        brt.anchoredPosition = new Vector2(-45f, -13f);

        Image badgeImg = badge.GetComponent<Image>();
        badgeImg.sprite = GetRoundedSprite();
        badgeImg.type = Image.Type.Sliced;
        badgeImg.color = new Color(0.12f, 0.06f, 0.02f, 0.95f);
        badgeImg.raycastTarget = false;

        GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelGo.transform.SetParent(badge.transform, false);
        labelGo.transform.localScale = Vector3.one;

        RectTransform lrt = (RectTransform)labelGo.transform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = Vector2.zero;

        Text label = labelGo.GetComponent<Text>();
        label.text = "广告";
        label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 21;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        label.raycastTarget = false;
    }

    private static Transform FindDeepChild(Transform root, string childName)
    {
        if (root.name == childName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDeepChild(root.GetChild(i), childName);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>生成 96x72 的白色圆角电视外框 + 实心播放三角图标（带边缘抗锯齿）。</summary>
    private static Sprite GetTvPlaySprite()
    {
        if (tvPlaySprite != null) return tvPlaySprite;

        const int w = 96, h = 72;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;

                // 外框圆角矩形（天线用小矩形近似省略，保持简洁清晰）
                float outer = RoundedRectSdf(px, py, w * 0.5f, h * 0.5f, w * 0.5f - 3f, h * 0.5f - 5f, 11f);
                float inner = RoundedRectSdf(px, py, w * 0.5f, h * 0.5f, w * 0.5f - 9f, h * 0.5f - 11f, 6f);
                float borderAlpha = Mathf.Clamp01(0.5f - Mathf.Max(outer, -inner));

                // 中央实心播放三角
                float tri = TriangleSdf(px, py, 40f, 22f, 40f, 50f, 63f, 36f);
                float triAlpha = Mathf.Clamp01(0.5f - tri);

                float a = Mathf.Max(borderAlpha, triAlpha);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        tvPlaySprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        return tvPlaySprite;
    }

    /// <summary>生成带 9-slice 边界的白色圆角矩形底图，供角标背景拉伸使用。</summary>
    private static Sprite GetRoundedSprite()
    {
        if (roundedSprite != null) return roundedSprite;

        const int size = 32, radius = 9;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float sdf = RoundedRectSdf(x + 0.5f, y + 0.5f, size * 0.5f, size * 0.5f,
                    size * 0.5f - 1f, size * 0.5f - 1f, radius);
                float a = Mathf.Clamp01(0.5f - sdf);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        roundedSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
        return roundedSprite;
    }

    private static float RoundedRectSdf(float px, float py, float cx, float cy, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(px - cx) - (hx - r);
        float qy = Mathf.Abs(py - cy) - (hy - r);
        float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
        return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    private static float TriangleSdf(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
    {
        float d1 = Cross(ax, ay, bx, by, px, py);
        float d2 = Cross(bx, by, cx, cy, px, py);
        float d3 = Cross(cx, cy, ax, ay, px, py);
        bool hasNeg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
        bool hasPos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
        if (!(hasNeg && hasPos))
        {
            // 在三角形内部：返回负距离近似
            return -Mathf.Min(Mathf.Min(Mathf.Abs(d1), Mathf.Abs(d2)), Mathf.Abs(d3)) / 30f;
        }
        float d = Mathf.Min(Mathf.Min(DistToSeg(px, py, ax, ay, bx, by), DistToSeg(px, py, bx, by, cx, cy)),
            DistToSeg(px, py, cx, cy, ax, ay));
        return d;
    }

    private static float Cross(float ax, float ay, float bx, float by, float px, float py)
    {
        return (bx - ax) * (py - ay) - (by - ay) * (px - ax);
    }

    private static float DistToSeg(float px, float py, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay;
        float lenSq = dx * dx + dy * dy;
        float t = lenSq > 0f ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / lenSq) : 0f;
        float ex = px - (ax + t * dx), ey = py - (ay + t * dy);
        return Mathf.Sqrt(ex * ex + ey * ey);
    }
}
