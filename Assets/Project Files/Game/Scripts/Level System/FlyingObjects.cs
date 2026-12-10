using UnityEngine;

namespace Watermelon
{
    [System.Serializable]
    public class FlyingObjects
    {
        [SerializeField] GameObject prefab;
        [SerializeField] Transform containerTransform;

        [System.NonSerialized]
        private UITargetPanel targetPanel;

        public void Init(UITargetPanel targetPanel)
        {
            this.targetPanel = targetPanel;
        }

        public FlyingObjectBehavior Activate(Bounds bounds, LevelImage levelImage, SimpleCallback onCompleted)
        {
            UITargetObject targetObject = targetPanel.GetTargetObject(levelImage);
            if(targetObject != null)
            {
                GameObject flyingObject = GameObject.Instantiate(prefab, containerTransform);

                FlyingObjectBehavior flyingObjectBehavior = flyingObject.GetComponent<FlyingObjectBehavior>();
                flyingObjectBehavior.Init(bounds, levelImage.Sprite, targetObject, onCompleted);
                flyingObjectBehavior.Activate();

                return flyingObjectBehavior;
            }

            return null;
        }
    }
}
