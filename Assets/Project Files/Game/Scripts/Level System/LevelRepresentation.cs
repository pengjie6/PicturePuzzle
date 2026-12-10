using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Watermelon
{
    public class LevelRepresentation
    {
        public LevelData LevelData { get; private set; }
        public Vector2Int Size => LevelData.Size;

        public Transform LevelTransform { get; private set; }
        public EnvironmentData EnvironmentData { get; private set; }
        public EnvironmentSpawner EnvironmentSpawner { get; private set; }

        public LevelElementData[,] LevelMatrix { get; private set; }
        public InnerTileBehavior[,] InnerTiles { get; private set; }
        public List<LevelBlockBehavior> ActiveBlocks { get; private set; }
        public List<InteractableObjectBehavior> InteractableObjects { get; private set; }
        public List<TargetImage> TargetImages { get; private set; }

        public bool AllImagesCompleted => TargetImages.Count == 0;

        public Bounds LevelBounds => EnvironmentSpawner.GetBounds();

        public LevelRepresentation(LevelData level, EnvironmentData environmentData)
        {
            EnvironmentData = environmentData;
            LevelData = level;

            GameObject levelObject = new GameObject("[LEVEL]");
            LevelTransform = levelObject.transform;

            Vector2Int levelSize = Size;
            LevelElementData[] levelElements = level.LevelElements;

            LevelMatrix = new LevelElementData[levelSize.x, levelSize.y];

            LevelElementData element;

            for (int i = 0; i < levelElements.Length; i++)
            {
                element = levelElements[i];

                LevelMatrix[element.Position.x, element.Position.y] = element;
            }

            EnvironmentSpawner = new EnvironmentSpawner(this);

            TargetImages = new List<TargetImage>();
            foreach(LevelImage img in level.Images)
            {
                TargetImages.Add(new TargetImage(img));
            }

            InnerTiles = new InnerTileBehavior[levelSize.x, levelSize.y];
        }

        public void SpawnEnvironment()
        {
            EnvironmentSpawner.SpawnBorders(LevelData.LevelElements);
        }

        public void SpawnInteractiveObjects()
        {
            InteractableObjects = new List<InteractableObjectBehavior>();

            LevelElementData[] levelElements = LevelData.LevelElements;
            for(int i = 0; i < levelElements.Length; i++)
            {
                if (levelElements[i].Type == ElementType.InteractableObject)
                {
                    InteractableObjectType interactableObjectType = levelElements[i].InteractableObjectData.Type;
                    if(interactableObjectType != InteractableObjectType.None)
                    {
                        LevelInteractableObjectData interactableObjectData = LevelController.GetInteractableObject(interactableObjectType);
                        if (interactableObjectData != null)
                        {
                            GameObject interactableObject = Object.Instantiate(interactableObjectData.Prefab, LevelTransform);

                            interactableObject.transform.position = new Vector3(levelElements[i].Position.x, 0, levelElements[i].Position.y);

                            InteractableObjectBehavior interactableObjectBehavior = interactableObject.GetComponent<InteractableObjectBehavior>();
                            interactableObjectBehavior.Init(levelElements[i].InteractableObjectData, levelElements[i].Position);

                            InteractableObjects.Add(interactableObjectBehavior);
                        }
                    }
                }
            }
        }

        public LevelBlockBehavior SpawnBlock(Vector2Int position, BlockType blockType, BlockColor blockColor, IEnumerable<BlockEffectData> effects)
        {
            BlockData blockData = LevelController.GetBlockData(blockType);
            if (blockData != null)
            {
                GameObject blockPrefab = blockData.Prefab;

                GameObject block = Object.Instantiate(blockPrefab, LevelTransform);

                LevelBlockBehavior blockBehavior = block.GetComponent<LevelBlockBehavior>();
                LevelFigure figure = blockBehavior.Figure;
                Vector2Int pivotPoint = figure.PivotPoint;
                Transform meshTransform = blockBehavior.MeshRenderer.transform;

                int x = position.x - pivotPoint.x;
                int y = position.y - pivotPoint.y;

                block.transform.position = new Vector3(x, 0, y);

                blockBehavior.Init(blockData);

                BlockColorData colorData = LevelController.GetBlockColorData(blockColor);

                blockBehavior.SetColor(colorData);

                if (effects != null)
                {
                    foreach (BlockEffectData effect in effects)
                    {
                        BlockEffectType effectType = effect.Type;
                        if (effectType != BlockEffectType.None)
                        {
                            LevelBlockEffectData effectData = LevelController.GetEffectData(effectType);

                            effectData.Behavior.ApplyEffect(blockBehavior, effect);
                        }
                    }
                }

                ActiveBlocks.Add(blockBehavior);

                return blockBehavior;
            }

            return null;
        }

        public void SpawnEditorBlock(Vector2Int position, BlockType blockType, LevelImage levelImage, LevelImage.ImagePartData imagePartData, IEnumerable<BlockEffectData> effects)
        {
            BlockData blockData = LevelController.GetBlockData(blockType);
            if (blockData != null)
            {
                GameObject blockPrefab = blockData.Prefab;

                GameObject block = Object.Instantiate(blockPrefab, LevelTransform);

                LevelBlockBehavior blockBehavior = block.GetComponent<LevelBlockBehavior>();
                LevelFigure figure = blockBehavior.Figure;
                Vector2Int pivotPoint = figure.PivotPoint;

                int x = position.x - pivotPoint.x;
                int y = position.y - pivotPoint.y;

                block.transform.position = new Vector3(x, 0, y);

                blockBehavior.Init(blockData);

                Vector2 imageSize = levelImage.Size;

                float centerX = (imageSize.x - 1) / 2.0f;
                float centerY = (imageSize.y - 1) / 2.0f;

                float offsetX = imagePartData.Position.x - centerX;
                float offsetY = imagePartData.Position.y - centerY + (imageSize.y - figure.Size.y);

                BlockColorData colorData = LevelController.GetBlockColorData(levelImage.Color);

                blockBehavior.SetColor(colorData);
            }
        }

        public void SpawnBlocks()
        {
            ActiveBlocks = new List<LevelBlockBehavior>();

            LevelElementData[] levelElements = LevelData.LevelElements;
            for (int i = 0; i < levelElements.Length; i++)
            {
                LevelElementData levelElement = levelElements[i];
                if (levelElement.Type == ElementType.Block)
                {
                    if (levelElement.BlockImageID != -1 && levelElement.BlockFigureID != -1)
                    {
                        LevelImage blockImage = LevelData.GetImage(levelElement.BlockImageID);
                        if (blockImage == null) continue;

                        LevelImage.ImagePartData imagePartData = blockImage.GetImagePart(levelElement.BlockFigureID);
                        if(imagePartData == null) continue;

                        LevelBlockBehavior blockBehavior = SpawnBlock(levelElement.Position, levelElement.BlockType, blockImage.Color, levelElement.BlockEffects);

                        Transform meshTransform = blockBehavior.MeshRenderer.transform;
                        LevelFigure figure = blockBehavior.Figure;
                        Vector2 imageSize = blockImage.Size;

                        float centerX = (imageSize.x - 1) / 2.0f;
                        float centerY = (imageSize.y - 1) / 2.0f;

                        float offsetX = centerX - imagePartData.Position.x - meshTransform.localPosition.x + figure.PivotPoint.x;
                        float offsetY = centerY - imagePartData.Position.y - meshTransform.localPosition.z + figure.PivotPoint.y;

                        TargetImage targetImage = GetTargetImage(blockImage);
                        TargetImage.ImagePart imagePart = targetImage.RegisterPart(imagePartData, blockBehavior);

                        blockBehavior.SetImage(targetImage, imagePart, new Vector2(offsetX, offsetY));
                    }
                    else
                    {
                        SpawnBlock(levelElement.Position, levelElement.BlockType, BlockColor.Gray, levelElement.BlockEffects);
                    }
                }
            }

            CombineBlocks();
        }

        public void CombineBlocks()
        {
            IEnumerable<List<LevelBlockBehavior>> combinedBlocks = ActiveBlocks.Where(block => block.HasEffect(BlockEffectType.Combines)).GroupBy(block => block.GetEffect(BlockEffectType.Combines).EffectData.combineGroupID).Select(group => group.ToList());
            foreach (List<LevelBlockBehavior> blockGroup in combinedBlocks)
            {
                CombinedEffectBehavior.CombineBlocks(blockGroup);
            }
        }

        public void OnBlockDestructed(LevelBlockBehavior block)
        {
            ActiveBlocks.Remove(block);
        }

        public void OnImageCompleted(TargetImage targetImage)
        {
            TargetImages.Remove(targetImage);
        }

        public void OnInnerTileSpawned(Vector2Int position, InnerTileBehavior innerTileBehavior)
        {
            if (!InnerTiles.IsInsideMatrix(position)) return;

            InnerTiles[position.x, position.y] = innerTileBehavior;
        }

        public InnerTileBehavior GetInnerTile(int x, int y)
        {
            if (!InnerTiles.IsInsideMatrix(x, y)) return null;

            return InnerTiles[x, y];
        }

        public TargetImage GetTargetImage(LevelImage levelImage)
        {
            foreach (TargetImage targetImage in TargetImages)
            {
                if (targetImage.LevelImage == levelImage)
                    return targetImage;
            }

            return null;
        }

        public void DrawGizmos()
        {
            if (EnvironmentSpawner == null) return;

            var levelBounds = EnvironmentSpawner.GetBounds();

            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(levelBounds.center, levelBounds.size);
        }
    }
}
