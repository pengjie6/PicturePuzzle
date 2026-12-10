using TMPro;
using UnityEngine;

namespace Watermelon
{
    public class ChainVisualsBehavior : MonoBehaviour
    {
        [SerializeField] TextMeshProUGUI amountText;
        public TextMeshProUGUI AmountText => amountText;

        [SerializeField] GameObject lockObject;
        public GameObject LockObject => lockObject;

        [SerializeField] Transform shackleTransform;

        [SerializeField] GameObject chainsObject;
        public GameObject ChainsObject => chainsObject;

        [SerializeField] ParticleSystem keyParticle;
        public ParticleSystem KeyParticle => keyParticle;

        [SerializeField] ParticleSystem destroyParticle;
        public ParticleSystem DestroyParticle => destroyParticle;

        private TweenCase rotateTweenCase;

        public void PlayOpenAnimation(SimpleCallback completeCallback)
        {
            rotateTweenCase.KillActive();

            shackleTransform.localRotation = Quaternion.identity;
            rotateTweenCase = shackleTransform.DOLocalRotate(Quaternion.Euler(0, -25, 0), 0.15f).OnComplete(() =>
            {
                rotateTweenCase = shackleTransform.DOLocalRotate(Quaternion.Euler(-5, 25, -170), 0.25f).OnComplete(() =>
                {
                    lockObject.SetActive(false);
                    chainsObject.SetActive(false);

                    completeCallback?.Invoke();
                });
            });
        }

        private void OnDestroy()
        {
            rotateTweenCase.KillActive();
        }
    }
}
