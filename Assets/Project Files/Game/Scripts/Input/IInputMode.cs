using UnityEngine;

namespace Watermelon
{
    public interface IInputMode
    {
        void OnPointerDown(RaycastHit? hit);
        void OnPointerUp(RaycastHit? hit);
    }
}
