using UnityEngine;

namespace Watermelon
{
    public class DefaultClickMode : IInputMode
    {
        public void OnPointerDown(RaycastHit? hit)
        {
            if (!hit.HasValue)
                return;

            RaycastHit h = hit.Value;

            IClickableObject clickableObject = h.transform.GetComponent<IClickableObject>();
            if (clickableObject == null)
                return;

            if (clickableObject.CanBeClicked())
            {
                clickableObject.OnObjectClicked();
            }
            else
            {
                clickableObject.OnClickBlocked();
            }
        }

        public void OnPointerUp(RaycastHit? hit)
        {
            LevelController.OnObjectReleased();
        }
    }
}
