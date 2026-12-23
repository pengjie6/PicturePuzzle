using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 修复激励广告按钮「广告图标不明显/变成纯色方块」的问题（独立新增文件，不改动现有贴图/预制体）。
///
/// 原问题：
///   素材 ic_video.png 被替换成了纯米黄渐变方块，导致所有引用它的广告图标只剩一个色块。
///   受影响面板：UI Complete（霞光 x2）、UI Game Over、UI Add Lives Panel、
///   UI PU Purchase Panel、Ads Money（商店）。
///
/// 处理方式：
///   运行时扫描所有 sprite.name 为 "ic_video" 的 Image，替换为代码绘制的
///   白色「小电视外框 + 双天线 + 实心播放三角」图标，纯白高对比、不拦截点击。
///
/// 把 ENABLED 改为 false 即可整体停用。
/// </summary>
public class AdVideoIconFix : MonoBehaviour
{
    private static readonly bool ENABLED = true;
    private const string BROKEN_SPRITE_NAME = "ic_video";

    private static readonly HashSet<int> fixedImages = new HashSet<int>();
    private static Sprite tvSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        if (!ENABLED) return;

        GameObject host = new GameObject("AdVideoIconFix (Host)");
        DontDestroyOnLoad(host);
        host.AddComponent<AdVideoIconFix>();
    }

    private void Update()
    {
        if (Time.frameCount % 15 != 0) return;

        foreach (Image img in Resources.FindObjectsOfTypeAll<Image>())
        {
            if (img == null) continue;
            if (!img.gameObject.scene.isLoaded) continue; // 跳过预制体资产本体

            int id = img.GetInstanceID();
            if (fixedImages.Contains(id)) continue;

            Sprite sp = img.sprite;
            if (sp == null || sp.name != BROKEN_SPRITE_NAME) continue;

            img.sprite = GetTvSprite();
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;

            fixedImages.Add(id);
            Debug.Log("[AdVideoIconFix] 已替换广告图标：" + (img.transform.parent != null ? img.transform.parent.name : img.name));
        }
    }

    /// <summary>生成 128x128 白色小电视（圆角外框 + 天线 + 播放三角）图标，带抗锯齿。</summary>
    private static Sprite GetTvSprite()
    {
        if (tvSprite != null) return tvSprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;

                // 机身圆角外框（外矩形减内矩形形成边框）
                float outer = RoundedRectSdf(px, py, 64f, 53f, 47f, 36f, 13f);
                float inner = RoundedRectSdf(px, py, 64f, 53f, 36f, 25f, 6f);
                float frameAlpha = Mathf.Clamp01(0.5f - Mathf.Max(outer, -inner));

                // 两根小天线
                float ant1 = SegDist(px, py, 55f, 86f, 41f, 105f) - 4.8f;
                float ant2 = SegDist(px, py, 73f, 86f, 87f, 105f) - 4.8f;
                float antAlpha = Mathf.Clamp01(0.5f - Mathf.Min(ant1, ant2));

                // 中央实心播放三角（顶点朝右）
                float tri = TriangleSdf(px, py, 53f, 37f, 53f, 69f, 84f, 53f);
                float triAlpha = Mathf.Clamp01(0.5f - tri);

                float a = Mathf.Max(Mathf.Max(frameAlpha, antAlpha), triAlpha);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        tvSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return tvSprite;
    }

    private static float RoundedRectSdf(float px, float py, float cx, float cy, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(px - cx) - (hx - r);
        float qy = Mathf.Abs(py - cy) - (hy - r);
        float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
        return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    private static float SegDist(float px, float py, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay;
        float lenSq = dx * dx + dy * dy;
        float t = lenSq > 0f ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / lenSq) : 0f;
        float ex = px - (ax + t * dx), ey = py - (ay + t * dy);
        return Mathf.Sqrt(ex * ex + ey * ey);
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
            // 内部：取到三条边距离的负最小值
            float dist = Mathf.Min(Mathf.Min(
                SegDist(px, py, ax, ay, bx, by),
                SegDist(px, py, bx, by, cx, cy)),
                SegDist(px, py, cx, cy, ax, ay));
            return -dist;
        }
        return Mathf.Min(Mathf.Min(
            SegDist(px, py, ax, ay, bx, by),
            SegDist(px, py, bx, by, cx, cy)),
            SegDist(px, py, cx, cy, ax, ay));
    }

    private static float Cross(float ax, float ay, float bx, float by, float px, float py)
    {
        return (bx - ax) * (py - ay) - (by - ay) * (px - ax);
    }
}
