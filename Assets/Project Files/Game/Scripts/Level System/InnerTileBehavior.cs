using UnityEngine;

namespace Watermelon
{
    public class InnerTileBehavior : MonoBehaviour
    {
        [SerializeField] MeshRenderer meshRenderer;

        private Vector2Int position;
        public Vector2Int Position => position;

        private MaterialPropertyBlock materialPropertyBlock;

        public void Init(Vector2Int position)
        {
            this.position = position;
        }

        public void SetColor(Color color)
        {
            if (materialPropertyBlock == null)
                materialPropertyBlock = new MaterialPropertyBlock();

            meshRenderer.GetPropertyBlock(materialPropertyBlock);
            materialPropertyBlock.SetInt("_EmissionOn", 1);
            materialPropertyBlock.SetColor("_EmissionColor", color);
            meshRenderer.SetPropertyBlock(materialPropertyBlock);
        }

        public void ResetColor()
        {
            meshRenderer.SetPropertyBlock(null);
        }
    }
}
