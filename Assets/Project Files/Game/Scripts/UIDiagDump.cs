using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Watermelon
{
    /// <summary>
    /// 临时诊断工具（独立文件，不改动任何现有代码）。
    ///
    /// 用途：定位"点击道具后出现的大圈圈"到底是哪个 UI 物体画出来的。
    /// 使用：进入 Play，点击一次道具，然后在 Console 里搜索 "[UI DIAG]"，
    ///       把所有以 [UI DIAG] 开头的行发出来即可精确定位。
    ///
    /// 定位完成后把 ENABLED 改为 false（或删除本文件）即可，无任何副作用。
    /// </summary>
    public static class UIDiagDump
    {
        private static readonly bool ENABLED = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (!ENABLED) return;

            GameObject host = new GameObject("[UI DIAG]");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<UIDiagRunner>();
        }
    }

    public class UIDiagRunner : MonoBehaviour
    {
        private float dumpAtTime = -1f;
        private int dumpCount;

        private void Update()
        {
            bool clicked = Input.GetMouseButtonDown(0)
                || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began);

            if (clicked)
            {
                dumpAtTime = Time.unscaledTime + 0.25f;
            }

            if (dumpAtTime > 0 && Time.unscaledTime >= dumpAtTime)
            {
                dumpAtTime = -1f;

                dumpCount++;
                if (dumpCount > 4) return;

                Dump();
            }
        }

        private void Dump()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"[UI DIAG] ===== 第 {dumpCount} 次点击诊断（屏幕 {Screen.width}x{Screen.height}）=====");

            // ---- 1. 所有可见的大尺寸 UI 图形 ----
            Graphic[] graphics = Object.FindObjectsOfType<Graphic>(true);
            List<Graphic> big = new List<Graphic>();

            foreach (Graphic g in graphics)
            {
                if (g == null || !g.gameObject.activeInHierarchy) continue;

                Canvas canvas = g.canvas;
                if (canvas == null || !canvas.enabled) continue;

                Vector2 size = g.rectTransform.rect.size;
                if (Mathf.Abs(size.x) > 220f || Mathf.Abs(size.y) > 220f)
                {
                    big.Add(g);
                }
            }

            big.Sort((a, b) =>
            {
                Vector2 sa = a.rectTransform.rect.size;
                Vector2 sb2 = b.rectTransform.rect.size;
                return (Mathf.Abs(sb2.x * sb2.y)).CompareTo(Mathf.Abs(sa.x * sa.y));
            });

            sb.AppendLine($"[UI DIAG] 可见大尺寸UI（>220）共 {big.Count} 个，按面积从大到小列出前 30：");

            int limit = Mathf.Min(30, big.Count);
            for (int i = 0; i < limit; i++)
            {
                Graphic g = big[i];

                string spriteName = "-";
                string extra = "";

                if (g is Image img)
                {
                    if (img.sprite != null) spriteName = img.sprite.name;
                    extra = $" type={img.type} fill={img.fillAmount:F2}";
                }
                else if (g is RawImage)
                {
                    spriteName = "RawImage";
                }

                sb.AppendLine(
                    $"[UI DIAG] #{i} {GetPath(g.transform)} | size={g.rectTransform.rect.size} | " +
                    $"color=({g.color.r:F2},{g.color.g:F2},{g.color.b:F2},{g.color.a:F2}) | " +
                    $"sprite={spriteName}{extra} | canvas={g.canvas.name}(order={g.canvas.sortingOrder})");
            }

            // ---- 2. 3D 渲染物：名字/材质可疑的 ----
            Renderer[] renderers = Object.FindObjectsOfType<Renderer>(true);
            int count3D = 0;

            sb.AppendLine("[UI DIAG] 3D 可疑渲染物（名字或材质含 ring/circle/outline/highlight/pointer/hint）：");

            foreach (Renderer r in renderers)
            {
                if (r == null || !r.gameObject.activeInHierarchy || !r.enabled) continue;
                if (r.gameObject.layer == 5) continue;

                string shaderName = r.sharedMaterial != null ? r.sharedMaterial.shader.name : "-";
                string lowerName = r.gameObject.name.ToLower();
                string lowerShader = shaderName.ToLower();

                bool suspicious = lowerName.Contains("ring") || lowerName.Contains("circle")
                    || lowerName.Contains("outline") || lowerName.Contains("highlight")
                    || lowerName.Contains("pointer") || lowerName.Contains("hint")
                    || lowerShader.Contains("outline") || lowerShader.Contains("ring");

                if (suspicious && count3D < 25)
                {
                    sb.AppendLine(
                        $"[UI DIAG] 3D {GetPath(r.transform)} | shader={shaderName} | bounds={r.bounds.size}");
                    count3D++;
                }
            }

            if (count3D == 0)
                sb.AppendLine("[UI DIAG] （无）");

            Debug.Log(sb.ToString());
        }

        private static string GetPath(Transform t)
        {
            string path = t.name;

            Transform current = t.parent;
            int guard = 0;

            while (current != null && guard < 12)
            {
                path = current.name + "/" + path;
                current = current.parent;
                guard++;
            }

            return path;
        }
    }
}
