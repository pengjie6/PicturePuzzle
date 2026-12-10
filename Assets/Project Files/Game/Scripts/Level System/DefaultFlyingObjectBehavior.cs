using UnityEngine;

namespace Watermelon
{
    public sealed class DefaultFlyingObjectBehavior : FlyingObjectBehavior
    {
        [SerializeField] SimpleBounce startBounce;

        [Space]
        [SerializeField] float duration = 1.0f;
        [SerializeField] Ease.Type easing = Ease.Type.SineInOut;

        public override void Activate()
        {
            Vector2 targetSize = GetPreservedAspectSize(targetObject.PreviewImage);

            startBounce.Init(transform);
            startBounce.Bounce(() =>
            {
                rectTransform.DOSize(targetSize, duration).SetEasing(easing);
                rectTransform.DoFollow(targetObject.transform, Vector3.Distance(targetObject.transform.position, rectTransform.position) / duration, 0.1f, 0).SetEasing(easing).OnComplete(() =>
                {
                    targetObject.OnFlyingObjectHit();

                    onCompleted?.Invoke();

                    Destroy(gameObject);
                });
            });
        }
    }
}
