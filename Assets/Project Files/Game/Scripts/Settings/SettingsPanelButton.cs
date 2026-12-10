using UnityEngine;
using UnityEngine.UI;

namespace Watermelon
{
    [RequireComponent(typeof(Button))]
    public class SettingsPanelButton : MonoBehaviour
    {
        public Button Button { get; private set; }

        private void Awake()
        {
            Button = GetComponent<Button>();
            Button.onClick.AddListener(OnClick);
        }

        private void OnClick()
        {
            UIController.ShowPage<UISettings>();

            // Play button sound
            AudioController.PlaySound(AudioController.AudioClips.buttonSound);

            // 打开设置面板时展示插屏广告（内置频率控制：首次延迟/间隔由 Monetization Settings 管理）
            AdsManager.ShowInterstitial(null, "Settings");
        }
    }
}
