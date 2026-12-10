using UnityEngine;

namespace Watermelon
{
    public sealed class ColorInteractableObjectBehavior : InteractableObjectBehavior
    {
        [SerializeField] MeshRenderer[] meshRenderers;
        [SerializeField] ColorData[] colorDatas;
        [SerializeField] Transform movingPart;

        private TweenCase moveTween;

        public override void OnCreated()
        {
            ColorData colorData = GetColorData(data.ObstacleColor);

            for (int i = 0; i < meshRenderers.Length; i++)
            {
                meshRenderers[i].material = colorData.Material;
            }
        }

        public override void OnBlockPicked(LevelBlockBehavior levelBlockBehavior)
        {
            if (levelBlockBehavior.GetActiveBlockColor() == data.ObstacleColor)
            {
                moveTween.KillActive();
                moveTween = movingPart.DOMoveY(-0.75f, 0.15f).SetEasing(Ease.Type.CubicInOut);
            }
        }

        public override void OnBlockReleased(LevelBlockBehavior levelBlockBehavior)
        {
            moveTween.KillActive();
            moveTween = movingPart.DOMoveY(0f, 0.15f).SetEasing(Ease.Type.CubicInOut);
        }

        public override bool IsMovable(LevelBlockBehavior levelBlockBehavior)
        {
            return levelBlockBehavior.GetActiveBlockColor() == data.ObstacleColor;
        }

        private ColorData GetColorData(BlockColor color)
        {
            for (int i = 0; i < colorDatas.Length; i++)
            {
                if (colorDatas[i].Type == color)
                    return colorDatas[i];
            }

            Debug.LogError($"Color {color} not found in color data array.", this);

            return null;
        }

        [System.Serializable]
        private class ColorData
        {
            [SerializeField] BlockColor type;
            public BlockColor Type => type;

            [SerializeField] Material material;
            public Material Material => material;

            public ColorData(BlockColor type, Material material)
            {
                this.type = type;
                this.material = material;
            }
        }
    }
}
