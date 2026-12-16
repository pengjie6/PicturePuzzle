using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Watermelon
{
    /// <summary>
    /// 场景切换过渡遮罩（独立新增文件，不改动任何现有 UI 资源）。
    ///
    /// 为什么需要它：
    /// 项目里切场景用的是同步的 SceneManager.LoadScene，WebGL 下这一帧会整帧阻塞，
    /// 浏览器只能继续显示上一帧——而上一帧正好是 Overlay 的全黑遮罩，于是玩家看到的是
    /// 「黑屏 3~5 秒」。这里在真正 LoadScene 之前先把一块主题色的加载遮罩渲染出来，
    /// 遮罩挂在 DontDestroyOnLoad 上，所以：
    ///   1. 阻塞期间浏览器显示的是这块遮罩，而不是纯黑；
    ///   2. 新场景第一帧如果还在编译 shader，遮罩依然盖在上面；
    ///   3. 新场景真正渲染出来后，遮罩再淡出。
    ///
    /// 注意：它只改善「观感」，并不会让场景加载变快。
    /// 想彻底缩短加载时间需要做 shader 变体预热 / 资源分包，那是另一件事。
    /// </summary>
    public static class LoadingCurtain
    {
        /// <summary>先让遮罩渲染出来再 LoadScene，留 0.15s 保证浏览器至少绘制过一帧。</summary>
        private const float PRE_LOAD_DELAY = 0.15f;

        private static LoadingCurtainBehaviour instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ResetStatics()
        {
            // 关闭 Domain Reload 时静态字段不会自动清零，这里显式重置一次
            instance = null;
        }

        /// <summary>
        /// 带过渡遮罩的同步加载。参数与 SceneManager.LoadScene(string) 一致，方便直接替换调用。
        /// </summary>
        public static void LoadScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
            {
                Debug.LogWarning("[LoadingCurtain] 场景名为空，忽略");
                return;
            }

            LoadingCurtainBehaviour behaviour = GetOrCreate();
            behaviour.PlayAndLoad(sceneName, PRE_LOAD_DELAY);
        }

        /// <summary>
        /// 只显示遮罩、不切场景（比如要自己控制加载流程时用）。
        /// </summary>
        public static void Show()
        {
            GetOrCreate().ShowImmediately();
        }

        /// <summary>
        /// 手动关闭遮罩。
        /// </summary>
        public static void Hide()
        {
            if (instance != null)
            {
                instance.HideAndDestroy(0.25f);
            }
        }

        private static LoadingCurtainBehaviour GetOrCreate()
        {
            if (instance != null)
            {
                return instance;
            }

            var go = new GameObject("[LoadingCurtain]");
            Object.DontDestroyOnLoad(go);

            instance = go.AddComponent<LoadingCurtainBehaviour>();
            instance.BuildOnce();

            return instance;
        }
    }

    public class LoadingCurtainBehaviour : MonoBehaviour
    {
        // 与游戏主题（幻彩霓虹 + 柔光方块）保持一致
        private static readonly Color BackgroundColor = new Color(0.086f, 0.110f, 0.176f, 1f);
        private static readonly Color DotColor = new Color(0.980f, 0.816f, 0.400f, 1f);

        private const int SORTING_ORDER = 32760;
        private const float WATCHDOG_SECONDS = 20f;

        private CanvasGroup canvasGroup;
        private RectTransform dotRoot;
        private Image[] dots;

        private Coroutine routine;
        private float shownAt;
        private bool isHiding;
        private bool isBuilt;

        private Sprite circleSprite;

        public void BuildOnce()
        {
            if (isBuilt)
            {
                return;
            }

            isBuilt = true;

            // Canvas
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SORTING_ORDER;

            canvasGroup = canvasGo.AddComponent<CanvasGroup>();
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
            canvasGroup.alpha = 0f;

            // 背景
            var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(canvasGo.transform, false);

            var bgRect = bgGo.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;

            var bgImage = bgGo.GetComponent<Image>();
            bgImage.color = BackgroundColor;
            bgImage.raycastTarget = true;

            // 三个跳动的圆点，纯代码绘制，不依赖任何美术资源
            var dotsGo = new GameObject("Dots", typeof(RectTransform));
            dotsGo.transform.SetParent(canvasGo.transform, false);

            dotRoot = dotsGo.GetComponent<RectTransform>();
            dotRoot.anchorMin = new Vector2(0.5f, 0.5f);
            dotRoot.anchorMax = new Vector2(0.5f, 0.5f);
            dotRoot.pivot = new Vector2(0.5f, 0.5f);
            dotRoot.anchoredPosition = Vector2.zero;
            dotRoot.sizeDelta = new Vector2(160f, 40f);

            circleSprite = CreateCircleSprite(64);

            dots = new Image[3];
            for (int i = 0; i < dots.Length; i++)
            {
                var dotGo = new GameObject($"Dot_{i}", typeof(RectTransform), typeof(Image));
                dotGo.transform.SetParent(dotRoot, false);

                var dotRect = dotGo.GetComponent<RectTransform>();
                dotRect.anchorMin = new Vector2(0.5f, 0.5f);
                dotRect.anchorMax = new Vector2(0.5f, 0.5f);
                dotRect.pivot = new Vector2(0.5f, 0.5f);
                dotRect.sizeDelta = new Vector2(18f, 18f);
                dotRect.anchoredPosition = new Vector2((i - 1) * 42f, 0f);

                var dotImage = dotGo.GetComponent<Image>();
                dotImage.sprite = circleSprite;
                dotImage.color = DotColor;
                dotImage.raycastTarget = false;

                dots[i] = dotImage;
            }

            SetDotsAlpha(0.25f);
        }

        public void ShowImmediately()
        {
            BuildOnce();

            shownAt = Time.realtimeSinceStartup;
            isHiding = false;

            // 注意：这里不要 StopCoroutine，LoadRoutine 内部也会调用本方法，
            // 停自己的协程会让整个加载流程直接断掉。
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
        }

        public void PlayAndLoad(string sceneName, float preloadDelay)
        {
            BuildOnce();

            if (routine != null)
            {
                StopCoroutine(routine);
            }

            routine = StartCoroutine(LoadRoutine(sceneName, preloadDelay));
        }

        private IEnumerator LoadRoutine(string sceneName, float preloadDelay)
        {
            ShowImmediately();

            // 先让这一帧画面真正画出来，否则 LoadScene 会把它一起吞掉
            yield return new WaitForSecondsRealtime(preloadDelay);

            Debug.Log($"[LoadingCurtain] 开始加载场景：{sceneName}");

            SceneManager.LoadScene(sceneName);

            // LoadScene 是同步的，能走到这里说明场景已经激活。
            // 再等一帧：新场景第一帧可能要编译 shader，遮罩继续盖着，玩家不会看到黑屏。
            yield return null;

            Debug.Log("[LoadingCurtain] 场景已激活，遮罩淡出");

            routine = null;
            // 淡出比新场景里 Overlay 的 0.3s 黑幕再长一点，
            // 保证玩家看到的是「遮罩 → 游戏画面」，而不是中间闪一层黑
            HideAndDestroy(0.45f);
        }

        public void HideAndDestroy(float fadeDuration)
        {
            if (isHiding || canvasGroup == null)
            {
                return;
            }

            isHiding = true;

            if (routine != null)
            {
                StopCoroutine(routine);
                routine = null;
            }

            StartCoroutine(FadeOutAndDestroy(fadeDuration));
        }

        private IEnumerator FadeOutAndDestroy(float duration)
        {
            float startAlpha = canvasGroup.alpha;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);

                yield return null;
            }

            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;

            Destroy(gameObject);
        }

        private void Update()
        {
            // 兜底：万一场景加载抛异常，遮罩不能把游戏锁死
            if (!isHiding && shownAt > 0f && Time.realtimeSinceStartup - shownAt > WATCHDOG_SECONDS)
            {
                Debug.LogWarning("[LoadingCurtain] 超过 20s 仍未关闭，强制淡出");
                HideAndDestroy(0.25f);
                return;
            }

            if (dots == null)
            {
                return;
            }

            // 三个点错相位跳动
            float time = Time.unscaledTime * 3f;
            for (int i = 0; i < dots.Length; i++)
            {
                if (dots[i] == null)
                {
                    continue;
                }

                float wave = Mathf.Sin(time - i * 0.6f) * 0.5f + 0.5f;
                float alpha = Mathf.Lerp(0.25f, 1f, wave);
                float scale = Mathf.Lerp(0.8f, 1.15f, wave);

                var color = dots[i].color;
                color.a = alpha;
                dots[i].color = color;
                dots[i].rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        private void SetDotsAlpha(float alpha)
        {
            if (dots == null)
            {
                return;
            }

            for (int i = 0; i < dots.Length; i++)
            {
                if (dots[i] == null)
                {
                    continue;
                }

                var color = dots[i].color;
                color.a = alpha;
                dots[i].color = color;
            }
        }

        /// <summary>
        /// 生成一张抗锯齿圆形贴图，避免为「加载圆点」额外引入美术资源。
        /// </summary>
        private static Sprite CreateCircleSprite(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "LoadingCurtainCircle"
            };

            float radius = size * 0.5f;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - radius;
                    float dy = y + 0.5f - radius;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);

                    float alpha = Mathf.Clamp01((radius - distance) / 1.5f);

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();

            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
