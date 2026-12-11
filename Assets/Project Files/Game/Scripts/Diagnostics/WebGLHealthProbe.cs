using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// ============================================================================
// 临时诊断探针（只看不改，随时可以整份删除）
//
// 目的：区分"卡住"到底是哪一种
//   A) 帧循环还在跑，只是画面/交互不响应
//   B) 帧循环完全停摆（frameCount 不再增长）
// 判读方式：看日志里 [Probe] 的 frames 是否持续增长。
//   - frames 持续增长 + fps 正常  -> 引擎活着，问题在 UI/逻辑/渲染结果
//   - frames 某次之后不再变化      -> 主循环停摆（i.e. 死循环 / 同步阻塞）
// 本脚本不修改任何游戏逻辑，也不读写存档。
// ============================================================================
public class WebGLHealthProbe : MonoBehaviour
{
    private static WebGLHealthProbe instance;

    // 头 15 秒每秒一条（卡住就发生在这段），之后逐步拉开间隔
    private static readonly float[] EarlyTimes =
    {
        1f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 9f, 10f, 11f, 12f, 13f, 14f, 15f,
        18f, 22f, 26f, 30f, 40f, 50f, 60f
    };

    private int stageIndex;
    private float nextLogTime;
    private int lastFrameCount = -1;
    private float lastLogTime;
    private bool hasWarnedFrameStall;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null)
            return;

        GameObject go = new GameObject("[HealthProbe]");
        go.hideFlags = HideFlags.DontSave;
        DontDestroyOnLoad(go);
        instance = go.AddComponent<WebGLHealthProbe>();
    }

    private void Awake()
    {
        instance = this;

        lastLogTime = Time.realtimeSinceStartup;
        nextLogTime = Time.realtimeSinceStartup + EarlyTimes[0];

        SceneManager.sceneLoaded += OnSceneLoaded;

        Debug.Log("[Probe] 探针已启动 | 设备 = " + SystemInfo.graphicsDeviceType
                  + " | 分辨率 = " + Screen.width + "x" + Screen.height);

        LogSnapshot("boot");
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Debug.Log("[Probe] 场景切换 -> " + scene.name + " (" + mode + ")");
    }

    private void Update()
    {
        float now = Time.realtimeSinceStartup;
        if (now < nextLogTime)
            return;

        stageIndex++;
        nextLogTime = now + (stageIndex < EarlyTimes.Length ? EarlyTimes[stageIndex] : 60f);

        LogSnapshot("t=" + now.ToString("0.0") + "s");
    }

    private void LogSnapshot(string tag)
    {
        float now = Time.realtimeSinceStartup;
        float elapsed = Mathf.Max(0.0001f, now - lastLogTime);
        int framesDelta = lastFrameCount < 0 ? 0 : Time.frameCount - lastFrameCount;
        float fps = lastFrameCount < 0 ? 0f : framesDelta / elapsed;

        StringBuilder sb = new StringBuilder(256);
        sb.Append("[Probe] ").Append(tag);
        sb.Append(" | frames=").Append(Time.frameCount);
        sb.Append(" | fps=").Append(fps.ToString("0.0"));
        sb.Append(" | dt=").Append((Time.unscaledDeltaTime * 1000f).ToString("0")).Append("ms");
        sb.Append(" | scene=").Append(SceneManager.GetActiveScene().name);
        sb.Append(" | timeScale=").Append(Time.timeScale.ToString("0.00"));
        sb.Append(" | res=").Append(Screen.width).Append('x').Append(Screen.height);

        Camera[] cameras = Camera.allCameras;
        sb.Append(" | cameras=").Append(cameras.Length).Append('[');
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera cam = cameras[i];
            if (i > 0) sb.Append(", ");
            sb.Append(cam.name)
              .Append(" depth=").Append(cam.depth)
              .Append(" rt=").Append(cam.targetTexture == null ? "screen" : cam.targetTexture.name);
        }
        sb.Append(']');

        Canvas[] canvases = FindObjectsOfType<Canvas>();
        int activeCanvas = 0;
        for (int i = 0; i < canvases.Length; i++)
        {
            if (canvases[i].isActiveAndEnabled)
                activeCanvas++;
        }
        sb.Append(" | canvas=").Append(activeCanvas).Append('/').Append(canvases.Length);
        sb.Append(" | eventSystem=").Append(EventSystem.current != null ? "ok" : "missing");

        // 加载页对象是否还在（决定性信息）：
        // 若这里是 none 但屏幕上仍然画着加载页 => 渲染/提交层出了问题，不是 UI 没销毁
        Watermelon.LoadingGraphics loadingGraphics = FindObjectOfType<Watermelon.LoadingGraphics>();
        sb.Append(" | loadingPage=");
        if (loadingGraphics == null)
            sb.Append("none");
        else
            sb.Append(loadingGraphics.gameObject.activeInHierarchy ? "active" : "inactive");

        Debug.Log(sb.ToString());

        // 帧循环停摆检测：日志间隔内一帧都没走，基本可以断定主循环卡死
        if (lastFrameCount >= 0 && framesDelta == 0 && elapsed >= 1.5f && !hasWarnedFrameStall)
        {
            hasWarnedFrameStall = true;
            Debug.LogWarning("[Probe] 帧循环已停止响应（" + elapsed.ToString("0.0") + "s 内 0 帧）");
        }

        // 长时间停顿（不是死，而是某一帧干了太多活，比如 shader 链接 / 字库图集生成）
        // 只有平均帧率明显掉下来才算，正常 50~60fps 不要误报
        if (lastFrameCount >= 0 && framesDelta > 0 && elapsed >= 1.5f && (framesDelta / elapsed) < 20f)
        {
            Debug.LogWarning("[Probe] 检测到长停顿：" + elapsed.ToString("0.0") + "s 只走了 "
                             + framesDelta + " 帧（平均 " + (framesDelta / elapsed).ToString("0.0")
                             + "fps，疑似首帧编译 / 字库图集生成）");
        }

        lastFrameCount = Time.frameCount;
        lastLogTime = now;
    }
}
