using TMPro;
using UnityEngine;
using Watermelon;

/// <summary>
/// 修复顶部体力栏（Lives Indicator）爱心与体力数字位置错乱、重叠的问题
/// （独立新增文件，不改动现有脚本/预制体）。
///
/// 原问题：
///   1) Heart Image（120x120）左锚点 anchoredPosition.x=10，而 heart_small.png 的心形只占图中央约 45% 且重心偏下，
///      导致小爱心左半悬在底框左边缘外、整体偏下；
///   2) Lives Amount（体力数字，字号 60）居中叠在 Heart Image 中心，直接压在爱心右侧；
///   3) Time Text 的位置会被 LivesIndicator.OnStatusChanged 里的 defaultTransformData/fullTransformData.Apply 覆盖，
///      所以仅在 Awake/Start 改一次会被刷回去。
///
/// 处理方式：
///   在 LateUpdate 中持续保持整齐布局（按根节点实际宽度比例计算，兼容 UI Main Menu 宽 305 与 prefab 默认 325）：
///     [爱心] [数字]   [倒计时 / 已满]   [+]
///   爱心完整落在底框内左侧，数字排在爱心右侧，倒计时居中于剩余空间，均不与右侧加号重叠。
///
/// 把 ENABLED 改为 false 即可整体停用。
/// </summary>
public class LivesIndicatorLayoutFix : MonoBehaviour
{
    private static readonly bool ENABLED = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        if (!ENABLED) return;

        GameObject host = new GameObject("LivesIndicatorLayoutFix (Host)");
        DontDestroyOnLoad(host);
        host.AddComponent<LivesIndicatorLayoutFix>();
    }

    private void LateUpdate()
    {
        foreach (LivesIndicator indicator in Resources.FindObjectsOfTypeAll<LivesIndicator>())
        {
            if (indicator == null) continue;
            if (!indicator.gameObject.scene.isLoaded) continue; // 跳过预制体资产本体
            if (!indicator.gameObject.activeInHierarchy) continue;

            ApplyLayout(indicator.transform);
        }
    }

    private static void ApplyLayout(Transform root)
    {
        RectTransform rootRt = root as RectTransform;
        if (rootRt == null) return;

        Transform heartTrans = root.Find("Heart Image");
        if (heartTrans == null) return;
        RectTransform heartRt = heartTrans as RectTransform;
        if (heartRt == null) return;

        float w = rootRt.rect.width;
        if (w < 10f) w = 305f;

        // 1. 爱心：左中锚点，完整落在底框内左侧；y 向上微调补偿心形图片重心偏低
        heartRt.anchorMin = new Vector2(0f, 0.5f);
        heartRt.anchorMax = new Vector2(0f, 0.5f);
        heartRt.pivot = new Vector2(0f, 0.5f);
        heartRt.sizeDelta = new Vector2(84f, 84f);
        heartRt.anchoredPosition = new Vector2(10f, 4f);
        heartRt.localScale = Vector3.one;

        // 2. 体力数字（Heart Image 的子物体）：排到爱心右侧（根内 x ≈ 0.29*w 处）
        Transform amountTrans = heartTrans.Find("Lives Amount");
        if (amountTrans != null)
        {
            RectTransform art = amountTrans as RectTransform;
            if (art != null)
            {
                // 相对 Heart Image 左边缘（其左边缘位于根内 x=10）偏移
                float targetCenterInRoot = w * 0.32f;
                art.anchorMin = new Vector2(0f, 0.5f);
                art.anchorMax = new Vector2(0f, 0.5f);
                art.pivot = new Vector2(0.5f, 0.5f);
                art.sizeDelta = new Vector2(76f, 76f);
                art.anchoredPosition = new Vector2(targetCenterInRoot - 10f, -3f);
                art.localScale = Vector3.one;

                TMP_Text tmp = amountTrans.GetComponent<TMP_Text>();
                if (tmp != null) tmp.fontSize = 50f;
            }
        }

        // 3. 倒计时 / 「已满」文本：排在数字右侧到加号之间的区域中心
        Transform timeTrans = root.Find("Time Text");
        if (timeTrans != null)
        {
            RectTransform trt = timeTrans as RectTransform;
            if (trt != null)
            {
                trt.anchorMin = new Vector2(0f, 0.5f);
                trt.anchorMax = new Vector2(0f, 0.5f);
                trt.pivot = new Vector2(0.5f, 0.5f);
                trt.sizeDelta = new Vector2(160f, 80f);
                // 加号按钮激活时略偏左避让加号，隐藏时（满体力）略居中
                Transform addBtn = root.Find("Add Button");
                bool addVisible = addBtn != null && addBtn.gameObject.activeSelf;
                float targetX = addVisible ? w * 0.56f : w * 0.60f;
                trt.anchoredPosition = new Vector2(targetX, 0f);
                trt.localScale = Vector3.one;

                TMP_Text tmp = timeTrans.GetComponent<TMP_Text>();
                if (tmp != null) tmp.fontSize = 38f;
            }
        }
    }
}
