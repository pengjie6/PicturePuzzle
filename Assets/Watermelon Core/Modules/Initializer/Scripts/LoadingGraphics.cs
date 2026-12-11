using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Watermelon
{
    public class LoadingGraphics : MonoBehaviour
    {
        [SerializeField] Camera loadingCamera;
        [SerializeField] CanvasScaler canvasScaler;
        [SerializeField] CanvasGroup canvasGroup;

        [Space]
        [SerializeField] Image backgroundImage;
        [SerializeField] Image loadingImage;
        [SerializeField] TextMeshProUGUI loadingMessageText;
        [SerializeField] TextMeshProUGUI loadingPercentageText;
        [SerializeField] GameObject loadingbarObject;
        [SerializeField] Button retryButton;

        private GameLoading loadingController;

        public void Init(GameLoading loadingController)
        {
            this.loadingController = loadingController;

            DontDestroyOnLoad(gameObject);

            canvasScaler.MatchSize();

            retryButton.onClick.AddListener(OnRetryButtonClicked);
            retryButton.gameObject.SetActive(false);

            loadingbarObject.SetActive(true);

            SetLoadingState(0.0f, "加载中..");
        }

        public void ShowErrorMessage(string message)
        {
            loadingbarObject.SetActive(false);
            retryButton.gameObject.SetActive(true);

            loadingMessageText.text = message;
        }

        public void HideErrorMessage()
        {
            loadingbarObject.SetActive(true);
            retryButton.gameObject.SetActive(false);

            loadingMessageText.text = "加载中..";
        }

        private void OnRetryButtonClicked()
        {
            loadingController.RetryConnection();
        }

        public void SetLoadingState(float state, string message)
        {
            loadingImage.fillAmount = state;
            loadingPercentageText.text = string.Format("{0}%", (state * 100).ToString("0"));
            loadingMessageText.text = message;
        }

        private bool isFinished;

        public void OnLoadingFinished()
        {
            // 保险阀：淡出依赖 Tween 更新。若 Tween 因时间缩放 / 平台差异 / 异常
            // 没有被驱动，加载页会永远停在 100%（WebGL1 上真实出现过）。
            // 这里额外挂一个不依赖 Tween 的计时兜底，到时强制关掉。
            StartCoroutine(ForceFinishCoroutine());

            try
            {
                canvasGroup.DOFade(0.0f, 0.6f, unscaledTime: true).OnComplete(Finish);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Loading] 淡出启动失败，走强制关闭：" + e.Message);
                Finish();
            }
        }

        private IEnumerator ForceFinishCoroutine()
        {
            yield return new WaitForSecondsRealtime(1.5f);

            Finish();
        }

        private void Finish()
        {
            if (isFinished) return;
            isFinished = true;

            Debug.Log("[Loading] loading screen closed");

            // Destroy 要到帧末才真正生效。如果这一帧之后帧循环卡住（WebGL1 上真实出现过），
            // 加载页会被"冻"在屏幕上。所以这里先把所有可见元素就地关掉，
            // 让下一个提交的帧里绝不包含加载页。
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0.0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }

            if (backgroundImage != null) backgroundImage.enabled = false;
            if (loadingImage != null) loadingImage.enabled = false;
            if (loadingbarObject != null) loadingbarObject.SetActive(false);
            if (retryButton != null) retryButton.gameObject.SetActive(false);

            if (loadingCamera != null) loadingCamera.enabled = false;

            gameObject.SetActive(false);

            Destroy(gameObject);
        }
    }
}
