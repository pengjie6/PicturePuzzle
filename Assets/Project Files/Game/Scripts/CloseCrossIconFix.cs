using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 修复各弹窗「关闭按钮缺叉叉」的问题（独立新增文件，不改动现有贴图/预制体/场景）。
///
/// 原问题：
///   素材 close_button_cross.png 被替换成了纯米黄色圆角方块（与文件名不符），
///   导致 Cross Icon（Close Button 子物体）把按钮背景盖住后看起来只是一个米黄方块，没有叉叉。
///   受影响弹窗（共 6 处）：UI Menu Settings、UI Game Settings、UI Add Lives Panel、
///   UI Quit Pop Up、Selection Panel、UI PU Purchase Panel。
///
/// 处理方式：
///   运行时扫描所有仍在使用该 sprite（名字为 close_button_cross）的 Image，
///   替换为代码绘制的深棕色圆头粗叉叉图标，居中清晰显示。
///
/// 把 ENABLED 改为 false 即可整体停用。
/// </summary>
public class CloseCrossIconFix : MonoBehaviour
{
    private static readonly bool ENABLED = true;
    private const string BROKEN_SPRITE_NAME = "close_button_cross";

    private static readonly HashSet<int> fixedImages = new HashSet<int>();
    private static Sprite crossSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        if (!ENABLED) return;

        GameObject host = new GameObject("CloseCrossIconFix (Host)");
        DontDestroyOnLoad(host);
        host.AddComponent<CloseCrossIconFix>();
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

            img.sprite = GetCrossSprite();
            img.color = new Color(0.40f, 0.25f, 0.12f, 1f); // 深棕色，与米黄底强对比
            img.preserveAspect = true;
            img.raycastTarget = false; // 不拦截按钮点击

            fixedImages.Add(id);
            Debug.Log("[CloseCrossIconFix] 已修复关闭按钮叉叉图标：" + img.transform.parent?.name);
        }
    }

    /// <summary>生成 96x96 的两条 45° 圆头粗线交叉图标（带边缘抗锯齿）。</summary>
    private static Sprite GetCrossSprite()
    {
        if (crossSprite != null) return crossSprite;

        const int size = 96;
        const float center = size * 0.5f;
        const float halfSpan = 25f; // 叉臂半长（总跨度约 63px 含线宽）
        const float radius = 6.8f;  // 线条半径（总粗约 13.6px）

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float d1 = SegDist(px, py, center - halfSpan, center - halfSpan, center + halfSpan, center + halfSpan);
                float d2 = SegDist(px, py, center - halfSpan, center + halfSpan, center + halfSpan, center - halfSpan);
                float sdf = Mathf.Min(d1, d2) - radius;
                float a = Mathf.Clamp01(0.5f - sdf);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        crossSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return crossSprite;
    }

    private static float SegDist(float px, float py, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay;
        float lenSq = dx * dx + dy * dy;
        float t = lenSq > 0f ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / lenSq) : 0f;
        float ex = px - (ax + t * dx), ey = py - (ay + t * dy);
        return Mathf.Sqrt(ex * ex + ey * ey);
    }
}
