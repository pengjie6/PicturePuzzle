using System.Collections.Generic;
using UnityEngine;

namespace Watermelon
{
    public class PUMergeBehavior : PUBehavior
    {
        private const string TIMER_UNIQUE_NAME = "merge";

        public override void Init()
        {

        }

        public override void OnSelected()
        {
            base.OnSelected();

            LevelRepresentation levelRepresentation = LevelController.LevelRepresentation;

            List<TargetImage> targetImages = levelRepresentation.TargetImages;
            foreach (TargetImage targetImage in targetImages)
            {
                bool imageCanBeMerged = true;
                List<TargetImage.ImagePart> imageParts = targetImage.ImageParts;
                foreach (TargetImage.ImagePart part in imageParts)
                {
                    if(!IsValidTarget(part.BlockBehavior))
                    {
                        imageCanBeMerged = false;

                        break;
                    }
                }

                if(imageCanBeMerged)
                {
                    foreach (TargetImage.ImagePart part in imageParts)
                    {
                        part.BlockBehavior.EnableOutline();
                    }
                }
            }
        }

        public override void OnDeselected()
        {
            base.OnDeselected();

            LevelRepresentation levelRepresentation = LevelController.LevelRepresentation;

            List<LevelBlockBehavior> activeBlocks = levelRepresentation.ActiveBlocks;
            foreach (LevelBlockBehavior block in activeBlocks)
            {
                block.DisableOutline();
            }
        }

        public override bool ApplyToElement(IClickableObject clickableObject, Vector3 clickPosition)
        {
            if (clickableObject is LevelBlockBehavior levelBlockBehavior)
            {
                if (!IsValidTarget(levelBlockBehavior))
                    return false;

                TargetImage targetImage = levelBlockBehavior.TargetImage;
                List<TargetImage.ImagePart> imageParts = targetImage.ImageParts;
                foreach (TargetImage.ImagePart part in imageParts)
                {
                    if (!IsValidTarget(part.BlockBehavior))
                    {
                        return false;
                    }
                }

                IsBusy = true;

                LevelController.GameplayTimer.Pause(TIMER_UNIQUE_NAME);

                LevelRepresentation levelRepresentation = LevelController.LevelRepresentation;

                Bounds levelBounds = levelRepresentation.LevelBounds;
                Vector3 position = new Vector3(levelBounds.center.x, 0, levelBounds.center.z);
                Vector2Int imageSize = targetImage.LevelImage.Size;
                Vector2 sizeOffset = new Vector2(imageSize.x * 0.5f, imageSize.y * 0.5f);

                TweenCaseCollection tweenCaseCollection = new TweenCaseCollection();
                for (int i = 0; i < imageParts.Count; i++)
                {
                    TargetImage.ImagePart part = imageParts[i];
                    Vector2Int offset = part.Offset;
                    Vector2Int pivotPoint = part.BlockBehavior.Figure.PivotPoint;
                    LevelBlockBehavior blockBehavior = imageParts[i].BlockBehavior;
                    Vector3 blockPosition = blockBehavior.transform.position;
                    Vector3 direction = (blockPosition - position).normalized;

                    blockBehavior.OnPUApplied(PUType.Merge);
                    blockBehavior.DisableEffects();

                    tweenCaseCollection += blockBehavior.transform.DOMove(blockPosition + new Vector3(direction.x * Random.Range(0.2f, 0.8f), 1.5f, direction.z * Random.Range(0.2f, 0.8f)), 0.8f).SetEasing(Ease.Type.BackOut).OnComplete(() =>
                    {
                        tweenCaseCollection += blockBehavior.transform.DOMove(position + new Vector3(part.Offset.x - sizeOffset.x + 0.5f - pivotPoint.x, 1.5f, part.Offset.y - sizeOffset.y - pivotPoint.y), 0.3f).SetEasing(Ease.Type.CubicOut);
                    });
                }

                tweenCaseCollection.OnComplete(() =>
                {
                    LevelController.GameplayTimer.Resume(TIMER_UNIQUE_NAME);

                    LevelController.CollectImage(targetImage);

                    Haptic.Play(Haptic.HAPTIC_HARD);

                    AudioController.PlaySound(AudioController.AudioClips.imageComplete);

                    IsBusy = false;
                });

                return true;
            }

            return false;
        }

        public override bool Activate() => true;
        public override bool IsSelectable() => true;

        private bool IsValidTarget(LevelBlockBehavior levelBlockBehavior)
        {
            return levelBlockBehavior != null && !levelBlockBehavior.IsCollected && !levelBlockBehavior.IsDummy() && levelBlockBehavior.CanApplyPU(PUType.Merge);
        }
    }
}
