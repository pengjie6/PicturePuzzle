using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 修复左侧「侧边栏」按钮（cebianBtn）条纹图标看不清的问题（独立新增文件，不改动现有贴图/预制体/场景）。
///
/// 原问题：
///   cebianBtn 使用的「侧边栏 (2).png」在 2026-12-23 11:23 被替换为纯米黄色块，内部没有任何条纹图案。
///
/// 处理方式：
///   在运行时的 cebianBtn 按钮下新增一个名为 CebianBarsIcon 的子 Image，
///   用代码绘制深棕色三条圆角横线图标（高对比、与整体棕色 UI 风格一致），居中显示且不拦截点击。
///
/// 把 ENABLED 改为 false 即可整体停用。
/// </summary>
public class CebianIconFix : MonoBehaviour
{
    private static readonly bool ENABLED = true;

    private static Sprite barsSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        if (!ENABLED) return;

        GameObject host = new GameObject("CebianIconFix (Host)");
        DontDestroyOnLoad(host);
        host.AddComponent<CebianIconFix>();
    }

    private void Update()
    {
        if (Time.frameCount % 15 != 0) return;

        foreach (Button btn in Resources.FindObjectsOfTypeAll<Button>())
        {
            if (btn == null) continue;
            if (!btn.gameObject.scene.isLoaded) continue; // 跳过预制体资产本体
            if (btn.name != "cebianBtn") continue;
            if (btn.transform.Find("CebianBarsIcon") != null) continue;

            CreateIcon(btn);
            Debug.Log("[CebianIconFix] 已为侧边栏按钮叠加清晰条纹图标。");
        }
    }

    private static void CreateIcon(Button btn)
    {
        GameObject go = new GameObject("CebianBarsIcon", typeof(RectTransform), typeof(Image));
        Transform t = go.transform;
        t.SetParent(btn.transform, false);
        t.localScale = Vector3.one;

        RectTransform rt = (RectTransform)t;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(54f, 42f);
        rt.anchoredPosition = Vector2.zero;

        Image img = go.GetComponent<Image>();
        img.sprite = GetBarsSprite();
        img.color = new Color(0.40f, 0.25f, 0.12f, 1f); // 深棕色，与米黄底强对比
        img.raycastTarget = false; // 不挡按钮点击
    }

    /// <summary>生成 96x72 的三条等距圆角横线图标（带抗锯齿）。</summary>
    private static Sprite GetBarsSprite()
    {
        if (barsSprite != null) return barsSprite;

        const int w = 96, h = 72;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                // 三条横线的中心 y（纹理坐标自下而上）：17 / 36 / 55
                float sdf = Mathf.Min(
                    RoundedRectSdf(px, py, 48f, 55f, 33f, 5.5f, 5.5f),
                    Mathf.Min(
                        RoundedRectSdf(px, py, 48f, 36f, 33f, 5.5f, 5.5f),
                        RoundedRectSdf(px, py, 48f, 17f, 33f, 5.5f, 5.5f)));

                float a = Mathf.Clamp01(0.5f - sdf);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        barsSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        return barsSprite;
    }

    private static float RoundedRectSdf(float px, float py, float cx, float cy, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(px - cx) - (hx - r);
        float qy = Mathf.Abs(py - cy) - (hy - r);
        float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
        return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }
}
