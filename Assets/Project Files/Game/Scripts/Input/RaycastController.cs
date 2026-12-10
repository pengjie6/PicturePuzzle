using UnityEngine;

namespace Watermelon
{
    [StaticUnload]
    public class RaycastController : MonoBehaviour
    {
        [SerializeField] int maxDistance = 100;
        [SerializeField] LayerMask raycastLayers = ~0;

        private static bool isActive;

        public static event SimpleCallback OnInputActivated;
        public static event SimpleCallback OnObjectTouched;

        private Camera targetCamera;

        private static IInputMode defaultMode;
        private static IInputMode currentMode;

        public static IInputMode CurrentMode => currentMode;
        public static IInputMode DefaultMode => defaultMode;

        public void Init(IInputMode defaultInputMode)
        {
            defaultMode = defaultInputMode;
            currentMode = defaultInputMode;

            targetCamera = Camera.main;

            isActive = true;
        }

        private void Update()
        {
            if (!isActive || UIController.IsPopupOpened)
                return;

            if (InputController.ClickAction.WasPressedThisFrame())
            {
                RaycastHit? hit = TryRaycast();
                if (hit.HasValue)
                    OnObjectTouched?.Invoke();

                currentMode?.OnPointerDown(hit);
            }
            else if (InputController.ClickAction.WasReleasedThisFrame())
            {
                RaycastHit? hit = TryRaycast();

                currentMode?.OnPointerUp(hit);
            }
        }

        private RaycastHit? TryRaycast()
        {
            Ray ray = targetCamera.ScreenPointToRay(InputController.MousePosition);

            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, raycastLayers))
                return hit;

            return null;
        }

        public static void SetDefaultMode(IInputMode mode)
        {
            defaultMode = mode;

            if (currentMode == null)
                currentMode = mode;
        }

        public static void SetMode(IInputMode mode)
        {
            currentMode = mode ?? defaultMode;
        }

        public static void ResetToDefaultMode()
        {
            currentMode = defaultMode;
        }

        public static void Disable()
        {
            isActive = false;
        }

        public static void Enable()
        {
            isActive = true;

            OnInputActivated?.Invoke();
        }

        private static void UnloadStatic()
        {
            isActive = false;

            OnInputActivated = null;
            OnObjectTouched = null;

            defaultMode = null;
            currentMode = null;
        }
    }
}
