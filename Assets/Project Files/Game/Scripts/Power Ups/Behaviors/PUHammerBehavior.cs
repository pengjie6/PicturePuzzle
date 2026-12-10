using System.Collections.Generic;
using UnityEngine;

namespace Watermelon
{
    public class PUHammerBehavior : PUBehavior
    {
        private const string TIMER_UNIQUE_NAME = "hammer";

        [SerializeField] ParticleSystem hitParticle;
        [SerializeField] HammerAnimationBehavior hammerAnimation;
        [SerializeField] AudioClip hammerHitSound;

        public override void Init()
        {
            hammerAnimation.Init(this);
        }

        public override void OnSelected()
        {
            base.OnSelected();

            LevelRepresentation levelRepresentation = LevelController.LevelRepresentation;

            List<LevelBlockBehavior> activeBlocks = levelRepresentation.ActiveBlocks;
            foreach (LevelBlockBehavior block in activeBlocks)
            {
                if (IsValidTarget(block))
                {
                    block.EnableOutline();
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

        public override bool Activate()
        {
            return true;
        }

        public override bool ApplyToElement(IClickableObject clickableObject, Vector3 clickPosition)
        {
            if (clickableObject is LevelBlockBehavior levelBlockBehavior)
            {
                if (!IsValidTarget(levelBlockBehavior))
                    return false;

                IsBusy = true;

                LevelController.GameplayTimer.Pause(TIMER_UNIQUE_NAME);

                LevelRepresentation levelRepresentation = LevelController.LevelRepresentation;
                LevelFigure figure = levelBlockBehavior.Figure;

                Vector2Int figureSize = figure.Size;
                Vector2Int figurePivot = figure.PivotPoint;
                Vector2Int blockPosition = levelBlockBehavior.MatrixPosition;
                Vector2Int gridPosition = new Vector2Int(Mathf.RoundToInt(clickPosition.x), Mathf.RoundToInt(clickPosition.z));
                Vector2Int localPosition = new Vector2Int(Mathf.Clamp(gridPosition.x - blockPosition.x, 0, figureSize.x - 1), Mathf.Clamp(gridPosition.y - blockPosition.y, 0, figureSize.y - 1));

                Vector3 realPosition = new Vector3(blockPosition.x + localPosition.x, GameConsts.BLOCK_HEIGHT + 0.1f, blockPosition.y + localPosition.y);

                hammerAnimation.PlayHitAnimation(realPosition, levelBlockBehavior, () =>
                {
                    BlockColor storedColor = levelBlockBehavior.ColorData.Type;
                    TargetImage targetImage = levelBlockBehavior.TargetImage;
                    TargetImage.ImagePart targetImagePart = levelBlockBehavior.ImagePart;
                    Vector2Int partOffset = targetImagePart.Offset;

                    // Remove part
                    targetImage.RemovePart(targetImagePart);

                    levelBlockBehavior.gameObject.SetActive(false);
                    levelBlockBehavior.OnPUApplied(PUType.Hammer);
                    levelBlockBehavior.DisableEffects();

                    LevelController.OnBlockDestructed(levelBlockBehavior);


                    FigureCutAlgorithm figureCutAlgorithm = new FigureCutAlgorithm(levelBlockBehavior, localPosition);
                    List<LevelBlockBehavior> newBlocks = new List<LevelBlockBehavior>();
                    List<FigureCutAlgorithm.FigureSplitResult> newFigures = figureCutAlgorithm.CutFigure();
                    if (!newFigures.IsNullOrEmpty())
                    {
                        void ApplyImage(LevelBlockBehavior blockBehavior, LevelImage blockImage, TargetImage.ImagePart imagePart)
                        {
                            Transform meshTransform = blockBehavior.MeshRenderer.transform;
                            Vector2 imageSize = blockImage.Size;

                            LevelFigure figure = blockBehavior.Figure;

                            float centerX = (imageSize.x - 1) / 2.0f;
                            float centerY = (imageSize.y - 1) / 2.0f;

                            float offsetX = centerX - imagePart.Offset.x - meshTransform.localPosition.x + figure.PivotPoint.x;
                            float offsetY = centerY - imagePart.Offset.y - meshTransform.localPosition.z + figure.PivotPoint.y;

                            blockBehavior.SetImage(targetImage, imagePart, new Vector2(offsetX, offsetY));
                        }

                        LevelBlockBehavior newBlock = levelRepresentation.SpawnBlock(blockPosition + localPosition, BlockType.Single, storedColor, null);
                        newBlocks.Add(newBlock);

                        TargetImage.ImagePart newTargetImage = new TargetImage.ImagePart(newBlock, partOffset + localPosition - figurePivot);
                        targetImage.RegisterPart(newTargetImage);

                        ApplyImage(newBlock, targetImage.LevelImage, newTargetImage);

                        foreach (FigureCutAlgorithm.FigureSplitResult figure in newFigures)
                        {
                            newBlock = levelRepresentation.SpawnBlock(blockPosition + figure.OffestFromOriginalFigure, figure.BlockType, storedColor, null);
                            newBlocks.Add(newBlock);

                            newTargetImage = new TargetImage.ImagePart(newBlock, partOffset + figure.OffestFromOriginalFigure - figurePivot);
                            targetImage.RegisterPart(newTargetImage);

                            ApplyImage(newBlock, targetImage.LevelImage, newTargetImage);
                        }
                    }

                    levelBlockBehavior.OnBlockSplit(newBlocks);

                    LevelController.GameplayTimer.Resume(TIMER_UNIQUE_NAME);

                    AudioController.PlaySound(AudioController.AudioClips.imageComplete);

                    hitParticle.gameObject.SetActive(true);
                    hitParticle.transform.position = realPosition + new Vector3(0, 0.1f, 0);
                    hitParticle.Play();

                    if (hammerHitSound != null)
                        AudioController.PlaySound(hammerHitSound);

                    IsBusy = false;
                });

                return true;
            }

            return false;
        }

        public override bool IsSelectable() => true;

        private bool IsValidTarget(LevelBlockBehavior levelBlockBehavior)
        {
            return levelBlockBehavior != null && !levelBlockBehavior.IsCollected && !levelBlockBehavior.IsDummy() && levelBlockBehavior.BlockData.Type != BlockType.Single && levelBlockBehavior.CanApplyPU(PUType.Hammer);
        }
    }
}
