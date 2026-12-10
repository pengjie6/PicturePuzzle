using System.Collections.Generic;
using UnityEngine;

namespace Watermelon
{
    [System.Serializable]
    public class TargetImage
    {
        private LevelImage levelImage;
        public LevelImage LevelImage => levelImage;

        private List<ImagePart> imageParts;
        public List<ImagePart> ImageParts => imageParts;

        public TargetImage(LevelImage levelImage)
        {
            this.levelImage = levelImage;

            imageParts = new List<ImagePart>();
        }

        public ImagePart RegisterPart(LevelImage.ImagePartData partData, LevelBlockBehavior levelBlockBehavior)
        {
            ImagePart imagePart = new ImagePart(levelBlockBehavior, partData.Position);

            imageParts.Add(imagePart);

            return imagePart;
        }

        public void RegisterPart(ImagePart imagePart)
        {
            imageParts.Add(imagePart);
        }

        public void RemovePart(ImagePart imagePart)
        {
            int index = imageParts.FindIndex(x => x == imagePart);
            if (index != -1)
                imageParts.RemoveAt(index);
        }

        public Bounds GetBounds()
        {
            float minX = float.MaxValue;
            float maxX = float.MinValue;

            float minY = float.MaxValue;

            float minZ = float.MaxValue;
            float maxZ = float.MinValue;

            foreach (ImagePart part in imageParts)
            {
                LevelBlockBehavior block = part.BlockBehavior;
                LevelFigure figure = block.Figure;

                Vector3 blockPosition = block.transform.position;
                Vector2Int size = figure.Size;

                PointData[] points = figure.Points;
                for (int i = 0; i < points.Length; i++)
                {
                    if (points[i].IsFilled)
                    {
                        float x = i % size.x + blockPosition.x;
                        float y = blockPosition.y;
                        float z = i / size.x + blockPosition.z;

                        if (x < minX)
                            minX = x;
                        if (x > maxX)
                            maxX = x;
                        if (y < minY)
                            minY = y;
                        if (z < minZ)
                            minZ = z;
                        if (z > maxZ)
                            maxZ = z;
                    }
                }
            }


            if (minX == float.MaxValue || maxX == float.MinValue || minZ == float.MaxValue || maxZ == float.MinValue)
                return new Bounds(Vector3.zero, Vector3.zero);

            Vector2Int imageSize = levelImage.Size;

            return new Bounds(new Vector3((minX + maxX) / 2, minY + GameConsts.BLOCK_HEIGHT, (minZ + maxZ) / 2), new Vector3(imageSize.x, 0, imageSize.y));
        }

        [System.Serializable]
        public class ImagePart
        {
            [SerializeField] LevelBlockBehavior blockBehavior;
            public LevelBlockBehavior BlockBehavior => blockBehavior;

            [SerializeField] Vector2Int offset;
            public Vector2Int Offset => offset;

            public ImagePart(LevelBlockBehavior blockBehavior, Vector2Int offset)
            {
                this.blockBehavior = blockBehavior;
                this.offset = offset;
            }
        }
    }
}
