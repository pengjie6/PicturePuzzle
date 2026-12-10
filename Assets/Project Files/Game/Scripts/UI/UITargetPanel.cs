using UnityEngine;

namespace Watermelon
{
    [System.Serializable]
    public class UITargetPanel
    {
        [SerializeField] GameObject prefab;
        [SerializeField] RectTransform container;

        [Space]
        [SerializeField] FlyingObjects flyingObjects;
        public FlyingObjects FlyingObjects => flyingObjects;

        private UITargetObject[] targets;

        public void Init(LevelData levelData)
        {
            flyingObjects.Init(this);

            LevelImage[] images = levelData.Images;

            targets = new UITargetObject[images.Length];

            for (int i = 0; i < images.Length; i++)
            {
                GameObject targetObject = GameObject.Instantiate(prefab, container);

                UITargetObject behavior = targetObject.GetComponent<UITargetObject>();
                behavior.Init(this, images[i]);

                targets[i] = behavior;
            }
        }

        public UITargetObject GetTargetObject(LevelImage levelImage)
        {
            foreach(UITargetObject target in targets)
            {
                if(target.LevelImage == levelImage)
                    return target;
            }

            Debug.LogError($"Target object can't be found!");

            return null;
        }

        public void OnFlyingObjectHit(UITargetObject hitTarget)
        {
            foreach (UITargetObject target in targets)
            {
                if (target == hitTarget) continue;
                if (!target.gameObject.activeSelf) continue;

                target.PlayImpactAnimation();
            }
        }
    }
}
