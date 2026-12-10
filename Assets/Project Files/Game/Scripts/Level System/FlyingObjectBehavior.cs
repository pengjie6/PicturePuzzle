using UnityEngine;
using UnityEngine.UI;

namespace Watermelon
{
    public abstract class FlyingObjectBehavior : MonoBehaviour
    {
        [SerializeField]
        protected Image image;

        protected LevelImage levelImage;
        protected UITargetObject targetObject;
        protected SimpleCallback onCompleted;

        protected RectTransform rectTransform;

        public void Init(Bounds bounds, Sprite icon, UITargetObject targetObject, SimpleCallback onCompleted)
        {
            this.targetObject = targetObject;
            this.onCompleted = onCompleted;

            image.sprite = icon;

            rectTransform = (RectTransform)transform;

            levelImage = targetObject.LevelImage;

            Canvas canvas = UIController.MainCanvas;

            Rect screenRect = GetScreenRectFromBounds(Camera.main, bounds);

            ApplyScreenRectToUIRect(screenRect, canvas, rectTransform);

            rectTransform.sizeDelta *= levelImage.Scale;

            gameObject.SetActive(true);
        }

        public static Rect GetScreenRectFromBounds(Camera cam, Bounds bounds)
        {
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;

            Vector3[] corners =
            {
                new Vector3(min.x, min.y, min.z),
                new Vector3(min.x, min.y, max.z),
                new Vector3(min.x, max.y, min.z),
                new Vector3(min.x, max.y, max.z),
                new Vector3(max.x, min.y, min.z),
                new Vector3(max.x, min.y, max.z),
                new Vector3(max.x, max.y, min.z),
                new Vector3(max.x, max.y, max.z),
            };

            for (int i = 0; i < corners.Length; i++)
                corners[i] = cam.WorldToScreenPoint(corners[i]);

            Vector3 minScreen = corners[0];
            Vector3 maxScreen = corners[0];

            for (int i = 1; i < corners.Length; i++)
            {
                minScreen = Vector3.Min(minScreen, corners[i]);
                maxScreen = Vector3.Max(maxScreen, corners[i]);
            }

            return Rect.MinMaxRect(minScreen.x, minScreen.y, maxScreen.x, maxScreen.y);
        }

        public static void ApplyScreenRectToUIRect(Rect screenRect, Canvas canvas, RectTransform uiRect)
        {
            RectTransform canvasRect = (RectTransform)canvas.transform;
            Camera cam = canvas.worldCamera;

            Vector2 minLocal;
            Vector2 maxLocal;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect,
                screenRect.min,
                cam,
                out minLocal);

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect,
                screenRect.max,
                cam,
                out maxLocal);

            Vector2 size = maxLocal - minLocal;
            Vector2 center = (minLocal + maxLocal) * 0.5f;

            uiRect.anchoredPosition = center;
            uiRect.sizeDelta = size;
        }

        protected Vector2 GetPreservedAspectSize(Image target)
        {
            RectTransform rt = (RectTransform)target.transform;

            Rect rect = rt.rect;

            if (target.sprite == null)
                return rect.size;

            float spriteWidth = target.sprite.rect.width;
            float spriteHeight = target.sprite.rect.height;
            float spriteAspect = spriteWidth / spriteHeight;

            float rectWidth = rect.width;
            float rectHeight = rect.height;
            float rectAspect = rectWidth / rectHeight;

            if (rectAspect > spriteAspect)
            {
                float height = rectHeight;
                float width = height * spriteAspect;

                return new Vector2(width, height);
            }
            else
            {
                float width = rectWidth;
                float height = width / spriteAspect;

                return new Vector2(width, height);
            }
        }


        public abstract void Activate();
    }
}
