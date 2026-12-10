using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Watermelon.IAPStore;

namespace Watermelon
{
    /// <summary>
    /// 彻底关闭商店（独立文件，不改动任何现有代码/场景/预制体）。
    ///
    /// 背景：此前已删除主菜单的"商店"大按钮，但仍有三条路径可以进入商店：
    /// 1. 主菜单金币栏的"+"按钮（UIMainMenu.AddCoinsButton → ShowPage&lt;UIStore&gt;）；
    /// 2. 星具数量不足时选择星具（PUController → UIStore.OpenAsOverlay）；
    /// 3. 体力不足且金币不够时（UIAddLivesPanel.OnCoinsButtonClick → OpenAsOverlay）。
    ///
    /// 本组件在场景加载后：
    /// - 把商店页面（UI Store.prefab 实例，Menu 与 Game 场景各一份）永久禁用，
    ///   上述所有 ShowPage / OpenAsOverlay 调用都变成无视觉效果的无效操作
    ///   （UIStore 不是 IPopupWindow，不会触发暂停或时间缩放，安全）；
    /// - 隐藏主菜单金币栏的"+"按钮并移除其监听，避免玩家点击无反馈。
    ///
    /// 若以后想恢复商店，把下方 ENABLED 改为 false 即可。
    /// </summary>
    public static class StoreBlocker
    {
        /// <summary>true = 彻底关闭商店；false = 恢复模板默认商店。</summary>
        private static readonly bool ENABLED = true;

        /// <summary>清扫时间点（秒，unscaled）：立即 / 0.3s / 1s，覆盖 UIController 初始化的各阶段。</summary>
        private static readonly float[] SWEEP_DELAYS = { 0f, 0.3f, 1f };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            if (!ENABLED) return;

            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!ENABLED) return;

            // 商店页面实例只存在于主菜单与游戏场景
            if (scene.name != GameConsts.SCENE_GAME && scene.name != GameConsts.SCENE_MENU) return;

            foreach (float delay in SWEEP_DELAYS)
            {
                Tween.DelayedCall(delay, Sweep);
            }
        }

        private static void Sweep()
        {
            if (!ENABLED) return;

            // 1) 永久禁用商店页面物体
            if (UIController.HasPage<UIStore>())
            {
                UIStore store = UIController.GetPage<UIStore>();
                if (store != null && store.gameObject.activeSelf)
                {
                    store.gameObject.SetActive(false);
                    Debug.Log("[StoreBlocker] 商店页面已禁用。");
                }
            }

            // 2) 隐藏主菜单金币栏的"+"按钮并移除其监听
            if (UIController.HasPage<UIMainMenu>())
            {
                UIMainMenu mainMenu = UIController.GetPage<UIMainMenu>();
                if (mainMenu != null)
                {
                    FieldInfo field = typeof(UIMainMenu).GetField("coinsPanel",
                        BindingFlags.NonPublic | BindingFlags.Instance);

                    if (field?.GetValue(mainMenu) is CurrencyUIPanelSimple coinsPanel
                        && coinsPanel.AddButton != null)
                    {
                        Button add_button = coinsPanel.AddButton;
                        add_button.onClick.RemoveAllListeners();

                        if (add_button.gameObject.activeSelf)
                        {
                            add_button.gameObject.SetActive(false);
                            Debug.Log("[StoreBlocker] 金币栏'+'按钮已隐藏。");
                        }
                    }
                }
            }
        }
    }
}
