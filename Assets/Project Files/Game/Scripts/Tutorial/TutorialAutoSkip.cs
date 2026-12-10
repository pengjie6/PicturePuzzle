using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Watermelon
{
    /// <summary>
    /// 一键关闭模板自带的新手引导（独立文件，不改动任何现有代码/场景）。
    ///
    /// 机制说明：
    /// 1. 存档标记（sceneLoaded 同步执行）：把全部引导的 TutorialBaseSave 标记为
    ///    isFinished，引导 Init 时直接返回，StartTutorial（挂圈圈回调的源头）不会执行；
    /// 2. 强制清扫：进场景后分多次复位教程视觉层。注意：清扫中绝不调用 Init()
    ///    （那会把引导激活），且只处理已初始化的引导（未初始化的引导 saveData 为空，
    ///    读 IsActive 会抛空引用——旧版清扫正是崩溃在这里，导致复位代码永远执行不到，
    ///    圈圈一旦出现就永远擦不掉）；
    /// 3. 终极手段：引导已全局禁用，Tutorial Overlay（教程画布）不存在任何合法用途，
    ///    清扫时直接把整个覆盖层物体 SetActive(false)，指针/遮罩/高亮统统隐藏；
    /// 4. 常驻监视器：每 0.25 秒检查教程画布/指针/遮罩，任何一个被点亮立即强制复位。
    ///
    /// 若以后想恢复引导，把下方 ENABLED 改为 false 即可。
    /// </summary>
    public static class TutorialAutoSkip
    {
        /// <summary>true = 关闭全部引导；false = 恢复模板默认引导。</summary>
        private static readonly bool ENABLED = true;

        private static readonly TutorialID[] ALL_TUTORIAL_IDS =
        {
            TutorialID.FirstLevel,
            TutorialID.PUExtraTime,
            TutorialID.PUHammer,
            TutorialID.PUMerge,
            TutorialID.PUFreeMovement,
        };

        /// <summary>清扫时间点（秒，unscaled）：立即 / 0.2s / 0.6s / 1.5s，覆盖残留视觉层的各阶段。</summary>
        private static readonly float[] SWEEP_DELAYS = { 0f, 0.2f, 0.6f, 1.5f };

        private static GameObject watcherObject;

        private static FieldInfo instanceField;
        private static FieldInfo canvasField;
        private static FieldInfo pointerField;
        private static FieldInfo fadeField;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            if (!ENABLED) return;

            Debug.Log("[TutorialAutoSkip] 启动：引导已全局关闭（若在 Play 中途修改脚本，此日志不出现，需重启 Play）");

            CacheReflectionFields();

            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;

            // 兜底：如果启动时直接进入了 Game 场景（sceneLoaded 时机已错过），立即执行标记与清扫
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.name == GameConsts.SCENE_GAME)
            {
                OnSceneLoaded(activeScene, LoadSceneMode.Single);
            }

            // 常驻监视器：从开机就存在，不依赖 Game 场景加载
            EnsureWatcher();
        }

        private static void CacheReflectionFields()
        {
            System.Type type = typeof(TutorialCanvasController);

            instanceField = type.GetField("instance", BindingFlags.NonPublic | BindingFlags.Static);
            canvasField = type.GetField("tutorialCanvas", BindingFlags.NonPublic | BindingFlags.Static);
            pointerField = type.GetField("pointerAnimator", BindingFlags.NonPublic | BindingFlags.Instance);
            fadeField = type.GetField("fadeCanvasGroup", BindingFlags.NonPublic | BindingFlags.Instance);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!ENABLED) return;
            if (scene.name != GameConsts.SCENE_GAME) return;

            Debug.Log($"[TutorialAutoSkip] 进入 Game 场景：{scene.name}，开始标记引导存档");

            // 在 sceneLoaded（早于所有 Start）同步标记存档完成，
            // 让后续 EnableTutorials -> Init 直接返回，StartTutorial 不会执行。
            MarkAllTutorialsFinished();

            // 强制清扫：分多帧兜底复位残留视觉层
            foreach (float delay in SWEEP_DELAYS)
            {
                Tween.DelayedCall(delay, Sweep);
            }
        }

        private static void MarkAllTutorialsFinished()
        {
            if (!ENABLED) return;

            // 存档系统尚未就绪时延迟重试（正常情况下 Awake 已跑完，不会走到这里）
            if (!SaveController.IsSaveLoaded)
            {
                Debug.LogWarning("[TutorialAutoSkip] 存档系统未就绪，标记延迟重试");
                Tween.DelayedCall(Time.unscaledDeltaTime * 2f, MarkAllTutorialsFinished);
                return;
            }

            bool changed = false;

            foreach (TutorialID tutorialId in ALL_TUTORIAL_IDS)
            {
                TutorialBaseSave save = SaveController.GetSaveObject<TutorialBaseSave>(
                    string.Format(ITutorial.SAVE_IDENTIFIER, tutorialId.ToString()));

                if (save == null)
                {
                    Debug.LogError($"[TutorialAutoSkip] 引导存档获取失败：{tutorialId}");
                    continue;
                }

                if (!save.isFinished || save.isActive)
                {
                    Debug.Log($"[TutorialAutoSkip] 标记引导 {tutorialId}：isFinished={save.isFinished} -> true");
                    save.isFinished = true;
                    save.isActive = false;
                    changed = true;
                }
            }

            if (changed)
            {
                SaveController.MarkAsSaveIsRequired();
                Debug.Log("[TutorialAutoSkip] 全部新手引导已自动标记为完成（已关闭）。");
            }
        }

        /// <summary>
        /// 强制清扫：结束所有仍激活的引导，复位并整体隐藏教程覆盖层，恢复输入。
        /// 注意：这里绝不调用 tutorial.Init()——那会在存档未标记时激活引导。
        /// </summary>
        internal static void Sweep()
        {
            if (!ENABLED) return;

            bool finishedAny = false;

            // 通过反射读取 TutorialController 内部已注册的引导列表（只读，不修改现有代码）
            FieldInfo field = typeof(TutorialController).GetField("registeredTutorials",
                BindingFlags.NonPublic | BindingFlags.Static);

            if (field?.GetValue(null) is List<ITutorial> registered)
            {
                foreach (ITutorial tutorial in registered)
                {
                    if (tutorial == null) continue;

                    try
                    {
                        // 未初始化的引导 saveData 为空，读 IsActive 会抛空引用（旧版崩溃根因），跳过
                        if (!tutorial.IsInitialised) continue;

                        if (tutorial.IsActive)
                        {
                            tutorial.FinishTutorial();
                            finishedAny = true;
                        }
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogWarning($"[TutorialAutoSkip] 处理引导 {tutorial.TutorialID} 时异常：{e.Message}");
                    }
                }
            }

            bool visualsHidden = HideTutorialVisuals();

            // 引导启动时会禁用射线检测，强制恢复，避免挡输入
            RaycastController.Enable();

            // 隐藏引导提示框（若存在且正在显示）
            UIGame gameUI = UIController.GetPage<UIGame>();
            if (gameUI != null && gameUI.MessageBox != null)
            {
                gameUI.MessageBox.Disable();
            }

            if (finishedAny)
            {
                SaveController.MarkAsSaveIsRequired();
                Debug.Log("[TutorialAutoSkip] 已强制结束残留引导并复位教程视觉层。");
            }

            if (visualsHidden)
            {
                Debug.Log("[TutorialAutoSkip] 已隐藏教程覆盖层视觉（画布/指针/遮罩）。");
            }
        }

        /// <summary>
        /// 隐藏教程覆盖层的全部视觉元素。
        /// 返回 true 表示本次确实隐藏了可见内容。
        /// </summary>
        private static bool HideTutorialVisuals()
        {
            if (instanceField == null) CacheReflectionFields();

            TutorialCanvasController instance = instanceField?.GetValue(null) as TutorialCanvasController;
            if (instance == null) return false;

            bool wasVisible = false;

            try
            {
                // 检查三个视觉元素是否有任何一个可见
                Canvas canvas = canvasField?.GetValue(null) as Canvas;
                if (canvas != null && canvas.enabled) wasVisible = true;

                if (pointerField?.GetValue(instance) is Animator pointerAnimator
                    && pointerAnimator.gameObject.activeSelf)
                {
                    wasVisible = true;
                }

                if (fadeField?.GetValue(instance) is CanvasGroup fadeGroup
                    && fadeGroup.gameObject.activeSelf)
                {
                    wasVisible = true;
                }

                // 复位：把被挪到教程画布上的元素放回原位、清掉指针与遮罩
                TutorialCanvasController.ResetPointer();
                TutorialCanvasController.ResetTutorialCanvas();

                // 终极手段：引导已全局禁用，整个教程覆盖层不再有任何合法用途，
                // 直接整体隐藏（指针/遮罩/高亮全都包含在内）
                instance.gameObject.SetActive(false);

                return wasVisible;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[TutorialAutoSkip] 隐藏教程视觉时异常：{e.Message}");
                return false;
            }
        }

        private static void EnsureWatcher()
        {
            if (watcherObject != null) return;

            watcherObject = new GameObject("[TUTORIAL AUTO SKIP WATCHER]");
            UnityEngine.Object.DontDestroyOnLoad(watcherObject);
            watcherObject.AddComponent<TutorialSkipWatcher>();
        }
    }

    /// <summary>
    /// 常驻监视器：教程画布/指针/遮罩只会被引导相关代码点亮。
    /// 引导已被全面禁用，任何一个被点亮必然是残留视觉，立即强制复位。
    /// </summary>
    public class TutorialSkipWatcher : MonoBehaviour
    {
        private const float CHECK_INTERVAL = 0.25f;

        private float nextCheckTime;
        private FieldInfo instanceField;
        private FieldInfo canvasField;
        private FieldInfo pointerField;
        private FieldInfo fadeField;

        private void Update()
        {
            if (Time.unscaledTime < nextCheckTime) return;
            nextCheckTime = Time.unscaledTime + CHECK_INTERVAL;

            try
            {
                if (instanceField == null)
                {
                    System.Type type = typeof(TutorialCanvasController);

                    instanceField = type.GetField("instance", BindingFlags.NonPublic | BindingFlags.Static);
                    canvasField = type.GetField("tutorialCanvas", BindingFlags.NonPublic | BindingFlags.Static);
                    pointerField = type.GetField("pointerAnimator", BindingFlags.NonPublic | BindingFlags.Instance);
                    fadeField = type.GetField("fadeCanvasGroup", BindingFlags.NonPublic | BindingFlags.Instance);
                }

                TutorialCanvasController instance = instanceField?.GetValue(null) as TutorialCanvasController;
                if (instance == null) return;

                bool anyVisible = false;

                if (instance.gameObject.activeSelf)
                {
                    Canvas canvas = canvasField?.GetValue(null) as Canvas;
                    if (canvas != null && canvas.enabled) anyVisible = true;

                    if (pointerField?.GetValue(instance) is Animator pointerAnimator
                        && pointerAnimator.gameObject.activeSelf)
                    {
                        anyVisible = true;
                    }

                    if (fadeField?.GetValue(instance) is CanvasGroup fadeGroup
                        && fadeGroup.gameObject.activeSelf)
                    {
                        anyVisible = true;
                    }
                }

                if (anyVisible)
                {
                    Debug.LogWarning("[TutorialAutoSkip] 监视器发现教程覆盖层被点亮，强制复位");
                    TutorialAutoSkip.Sweep();
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[TutorialAutoSkip] 监视器检查异常：{e.Message}");
            }
        }
    }
}
