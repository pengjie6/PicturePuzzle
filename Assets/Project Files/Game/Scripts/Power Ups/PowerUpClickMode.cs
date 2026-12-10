using UnityEngine;

namespace Watermelon
{
    public class PowerUpClickMode : IInputMode
    {
        public void OnPointerDown(RaycastHit? hit)
        {
            if (!hit.HasValue)
                return;

            RaycastHit h = hit.Value;

            IClickableObject clickableObject = h.transform.GetComponent<IClickableObject>();
            if (clickableObject == null)
                return;

            PUController.ApplyToElement(clickableObject, h.point);
        }

        public void OnPointerUp(RaycastHit? hit)
        {

        }
    }
}
