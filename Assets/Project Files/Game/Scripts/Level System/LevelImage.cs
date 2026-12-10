#pragma warning disable 0649

using UnityEngine;
using UnityEngine.Serialization;

namespace Watermelon
{
    [System.Serializable]
    public class LevelImage
    {
        [SerializeField] Vector2Int size = new Vector2Int(2, 2);
        public Vector2Int Size => size;

        [SerializeField] Vector2 scale = Vector2.one;
        public Vector2 Scale => scale;

        [SerializeField] BlockColor color;
        public BlockColor Color => color;

        [SerializeField] Sprite sprite;
        public Sprite Sprite => sprite;

        [SerializeField, FormerlySerializedAs("figures")] ImagePartData[] imageParts;
        public ImagePartData[] ImageParts => imageParts;

        public ImagePartData GetImagePart(int index)
        {
            if(imageParts.IsInRange(index))
                return imageParts[index];

            return null;
        }

        [System.Serializable]
        public class ImagePartData
        {
            [SerializeField] Vector2Int position;
            public Vector2Int Position => position;
        }
    }
}