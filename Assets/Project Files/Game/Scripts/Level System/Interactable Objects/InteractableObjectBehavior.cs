using UnityEngine;

namespace Watermelon
{
    public class InteractableObjectBehavior : MonoBehaviour
    {
        protected Vector2Int position;
        public Vector2Int Position => position;

        protected InteractableObjectData data;
        public InteractableObjectData Data => data;

        public void Init(InteractableObjectData data, Vector2Int position)
        {
            this.position = position;
            this.data = data;

            OnCreated();
        }

        /// <summary>
        /// Called when the interactable object is created during level loading.
        /// Override this method to initialize state, visuals, or references.
        /// </summary>
        public virtual void OnCreated() { }

        /// <summary>
        /// Called when any block is picked up by the player.
        /// Override this method to react to block selection, such as updating
        /// visuals, triggering animations, or preparing interaction logic.
        /// </summary>
        public virtual void OnBlockPicked(LevelBlockBehavior levelBlockBehavior) { }

        /// <summary>
        /// Called when any block is released by the player.
        /// Override this method to handle cleanup, finalize interactions,
        /// or update object behavior after the block is dropped.
        /// </summary>
        public virtual void OnBlockReleased(LevelBlockBehavior levelBlockBehavior) { }

        /// <summary>
        /// Determines whether a block can pass through or move across this
        /// interactable object during movement matrix calculation.
        /// Return <c>true</c> to allow the block to pass, or <c>false</c> to
        /// block movement.  
        /// Override this method to implement custom logic (e.g., color walls
        /// that allow only matching-colored blocks to pass).
        /// </summary>
        public virtual bool IsMovable(LevelBlockBehavior levelBlockBehavior) => false;
    }
}
