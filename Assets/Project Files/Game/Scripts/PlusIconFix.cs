using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 修复加号图标被替换成米黄色块的问题（独立新增文件，不改动现有贴图/预制体）。
///
/// 原问题：
///   ic_plus.png（PU Behavior UI 的 Purchase Icon、UI Add Lives Panel 的 Plus Image）
///   与 add_button_pluss.png（Currency Panel Simple / Lives Indicator 的 Add Button 加号）
///   均被替换为米黄渐变方块，导致道具数量为 0 时的「+」补充角标和「+」按钮只剩一个色块。
///
/// 处理方式：
///   运行时扫描 sprite.name 为 "ic_plus" 或 "add_button_pluss" 的 Image，
///   替换为代码绘制的白色圆头粗加号（白加号在深棕/红心/绿圆钮背景上均为高对比）。
///
/// 把 ENABLED 改为 false 即可整体停用。
/// </summary>
public class PlusIconFix : MonoBehaviour
{
    private static readonly bool ENABLED = true;

    private static readonly HashSet<int> fixedImages = new HashSet<int>();
    private static Sprite plusSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        if (!ENABLED) return;

        GameObject host = new GameObject("PlusIconFix (Host)");
        DontDestroyOnLoad(host);
        host.AddComponent<PlusIconFix>();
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
            if (sp == null) continue;
            if (sp.name != "ic_plus" && sp.name != "add_button_pluss") continue;

            img.sprite = GetPlusSprite();
            img.color = Color.white;
            img.preserveAspect = true;
            if (img.GetComponent<Button>() == null) img.raycastTarget = false;

            fixedImages.Add(id);
            Debug.Log("[PlusIconFix] 已替换加号图标：" + (img.transform.parent != null ? img.transform.parent.name : img.name));
        }
    }

    /// <summary>生成 96x96 白色圆头粗加号图标（带抗锯齿）。</summary>
    private static Sprite GetPlusSprite()
    {
        if (plusSprite != null) return plusSprite;

        const int size = 96;
        const float c = size * 0.5f;
        const float halfArm = 30f; // 臂半长
        const float radius = 8.5f; // 线粗半径（总粗 17px）

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float dHoriz = SegDist(px, py, c - halfArm, c, c + halfArm, c);
                float dVert = SegDist(px, py, c, c - halfArm, c, c + halfArm);
                float sdf = Mathf.Min(dHoriz, dVert) - radius;
                float a = Mathf.Clamp01(0.5f - sdf);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        plusSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return plusSprite;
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
