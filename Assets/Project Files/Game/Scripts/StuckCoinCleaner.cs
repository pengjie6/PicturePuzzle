using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Watermelon
{
    /// <summary>
    /// 卡币看门狗（独立兜底组件，不改动任何现有代码/逻辑）。
    ///
    /// 背景：FloatingCloud 飞币动画的流程是——金币在源位置散开(cloudRadius=200)
    /// → 延迟 0.1 秒 → 缩小并飞向金币栏 → 回收进对象池。
    /// 若动画链中途断掉（延迟回调丢失等），金币会永久停留在散开位置，
    /// 看起来就像一枚"卡住的金币"（例如横幅右下角悬空一枚）。
    ///
    /// 原理：FloatingCloud.Animation 会为每次飞币创建一个名为 "Fake Target"
    /// 的临时宿主（字符串字面量，OPS 混淆不会重命名），所有金币都挂在它下面。
    /// 正常一次飞币全程约 1.6 秒内结束并销毁宿主；若宿主存活超过阈值，
    /// 判定为卡币——把宿主下仍显示的金币 SetActive(false)（不销毁宿主，
    /// 动画链若后续恢复也不报错，金币由对象池正常回收）。
    /// </summary>
    public class StuckCoinCleaner : MonoBehaviour
    {
        /// <summary>总开关：false 时本组件完全不做任何事。</summary>
        public const bool ENABLED = true;

        /// <summary>宿主存活超过该秒数判定为卡币（正常飞币 ≤ 约1.6秒，留足余量）。</summary>
        private const float STUCK_THRESHOLD_SECONDS = 4f;

        /// <summary>巡检间隔（秒）。</summary>
        private const float SCAN_INTERVAL = 1f;

        private static StuckCoinCleaner instance;

        /// <summary>上次巡检时看到的宿主（instanceID → 首次见到的时间）。</summary>
        private readonly Dictionary<int, float> fakeTargetFirstSeen = new Dictionary<int, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (!ENABLED) return;
            if (instance != null) return;

            GameObject go = new GameObject("StuckCoinCleaner");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<StuckCoinCleaner>();
            Debug.Log("[StuckCoinCleaner] 卡币看门狗已启动。");
        }

        private void Start()
        {
            InvokeRepeating(nameof(Scan), SCAN_INTERVAL, SCAN_INTERVAL);
        }

        private void Scan()
        {
            HashSet<int> currentIds = new HashSet<int>();

            int sceneCount = SceneManager.sceneCount;
            for (int s = 0; s < sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;

                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    CollectFakeTargets(roots[i].transform, currentIds);
                }
            }

            // 本组件经 DontDestroyOnLoad 常驻，把自己所在场景（DDOL）的根物体也扫一遍
            GameObject[] myRoots = gameObject.scene.GetRootGameObjects();
            for (int i = 0; i < myRoots.Length; i++)
            {
                CollectFakeTargets(myRoots[i].transform, currentIds);
            }

            // 清掉已经消失的宿主记录
            List<int> stale = new List<int>();
            foreach (KeyValuePair<int, float> kv in fakeTargetFirstSeen)
            {
                if (!currentIds.Contains(kv.Key)) stale.Add(kv.Key);
            }
            for (int i = 0; i < stale.Count; i++) fakeTargetFirstSeen.Remove(stale[i]);
        }

        /// <summary>
        /// 深度收集名为 "Fake Target" 的物体：记录首次见到时间，
        /// 存活超过阈值则把其下所有子物体（金币）隐藏。
        /// </summary>
        private void CollectFakeTargets(Transform node, HashSet<int> currentIds)
        {
            if (node.name == "Fake Target")
            {
                int id = node.gameObject.GetInstanceID();
                currentIds.Add(id);

                float firstSeen;
                if (!fakeTargetFirstSeen.TryGetValue(id, out firstSeen))
                {
                    fakeTargetFirstSeen[id] = Time.realtimeSinceStartup;
                }
                else if (Time.realtimeSinceStartup - firstSeen > STUCK_THRESHOLD_SECONDS)
                {
                    int hidden = 0;
                    for (int c = 0; c < node.childCount; c++)
                    {
                        Transform coin = node.GetChild(c);
                        if (coin.gameObject.activeSelf)
                        {
                            coin.gameObject.SetActive(false);
                            hidden++;
                        }
                    }
                    if (hidden > 0)
                        Debug.Log($"[StuckCoinCleaner] 发现卡住的飞币宿主(存活>{STUCK_THRESHOLD_SECONDS}s)，已隐藏 {hidden} 枚金币。");
                }
            }

            for (int c = 0; c < node.childCount; c++)
            {
                CollectFakeTargets(node.GetChild(c), currentIds);
            }
        }
    }
}
