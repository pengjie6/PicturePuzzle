using UnityEngine;
using UnityEngine.UI;

namespace Watermelon
{
    public class UITargetObject : MonoBehaviour
    {
        private readonly static int ANIMATOR_COLLECT_HASH = Animator.StringToHash("Collect");
        private readonly static int ANIMATOR_IMPACT_HASH = Animator.StringToHash("Impact");

        [SerializeField] Image previewImage;
        public Image PreviewImage => previewImage;

        private RectTransform rectTransform;
        public RectTransform RectTransform => rectTransform;

        private LevelImage levelImage;
        public LevelImage LevelImage => levelImage;

        private LayoutElement layoutElement;
        private Animator animator;

        private UITargetPanel targetPanel;

        private bool isBusy;

        private void Awake()
        {
            rectTransform = (RectTransform)transform;

            layoutElement = GetComponent<LayoutElement>();
            animator = GetComponent<Animator>();
        }

        public void Init(UITargetPanel targetPanel, LevelImage levelImage)
        {
            this.targetPanel = targetPanel;
            this.levelImage = levelImage;

            previewImage.sprite = levelImage.Sprite;
        }

        public void PlayImpactAnimation()
        {
            if (isBusy) return;

            animator.Play(ANIMATOR_IMPACT_HASH, -1, 0);
        }

        [Button]
        public void OnFlyingObjectHit()
        {
            isBusy = true;

            targetPanel.OnFlyingObjectHit(this);

            animator.Play(ANIMATOR_COLLECT_HASH, -1, 0);
        }

        public void OnCollectAnimationPlayed()
        {
            isBusy = false;

            gameObject.SetActive(false);

            GameController.ShowCompleteUI();
        }
    }
}
