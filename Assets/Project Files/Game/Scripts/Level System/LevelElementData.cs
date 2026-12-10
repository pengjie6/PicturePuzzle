using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Serialization;

namespace Watermelon
{
    [System.Serializable]
    public class LevelElementData
    {
        [SerializeField, Hide] ElementType type; // we hide it in editor to avoid unexpected behaviour
        public ElementType Type => type;

        [SerializeField, Hide] Vector2Int position;// we hide it in editor to avoid unexpected behaviour
        public Vector2Int Position => position;

        [Space]
        [SerializeField, ShowIf("IsBlock")] int blockImageID = -1;
        public int BlockImageID => blockImageID;

        [SerializeField, ShowIf("IsBlock"), FormerlySerializedAs("blockFigureID")] int blockImagePartID = -1;
        public int BlockFigureID => blockImagePartID;

        [SerializeField] BlockType blockType;
        public BlockType BlockType => blockType;

        [Obsolete]
        [SerializeField] BlockColor blockColor;
        [Obsolete]
        public BlockColor BlockColor => blockColor;

        [Header("Special Effects")]
        [SerializeField, ShowIf("IsBlock")] BlockEffectData[] blockEffects;
        public BlockEffectData[] BlockEffects => blockEffects;

        [Header("Interactable Object")]
        [SerializeField, ShowIf("IsInteractableObject")] InteractableObjectData interactableObjectData;
        public InteractableObjectData InteractableObjectData => interactableObjectData;

        public void OnValidate()
        {
            blockEffects = blockEffects.OrderBy(x => EditorEffectsHelper.GetSortingOrder(x.Type)).ToArray();
        }

        #region editor stuff

        public bool IsInteractableObject()
        {
            return type == ElementType.InteractableObject;
        }

        public bool IsBlock()
        {
            return type == ElementType.Block;
        }

        public bool IsBlockEffectVisible()
        {
            return (IsBlock() && (blockEffects.Length > 0));
        }

        #endregion
    }
}
