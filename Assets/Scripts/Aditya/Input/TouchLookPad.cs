using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StealMan.TouchControls
{
    /// <summary>
    /// Multi-touch safe transparent touch panel covering the right screen area.
    /// Rotates camera pitch (-25° to +55°) and yaw cleanly on drag with strict pointerId isolation.
    /// Double-tap gesture removed to prevent accidental slow-mo triggers during thumb re-grips.
    /// </summary>
    public class TouchLookPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private int activePointerId = -1;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId == -1)
            {
                activePointerId = eventData.pointerId;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;

            if (ActiveEntityCameraFocus.Instance != null)
            {
                ActiveEntityCameraFocus.Instance.AddLookInput(eventData.delta);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
            {
                activePointerId = -1;
            }
        }

        public void ResetPointer()
        {
            activePointerId = -1;
        }

        private void OnDisable()
        {
            activePointerId = -1;
        }
    }

    /// <summary>
    /// BGMI / CoD Mobile style Fire button handler:
    /// - Tracks its own activePointerId on OnPointerDown
    /// - Fires weapon on tap and continues firing while held
    /// - Forwards drag deltas while holding Fire button directly to camera look controller
    ///   so dragging your thumb while shooting smoothly moves the crosshair/camera onto moving targets
    /// - Releases on OnPointerUp
    /// </summary>
    public class FireButtonLookDragHandler : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private int activePointerId = -1;
        private bool isHeld = false;
        private Combat.PlayerWeapon playerWeapon;

        private void ResolveWeapon()
        {
            if (playerWeapon == null)
                playerWeapon = UnityEngine.Object.FindAnyObjectByType<Combat.PlayerWeapon>(FindObjectsInactive.Include);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId == -1)
            {
                activePointerId = eventData.pointerId;
                isHeld = true;
                ResolveWeapon();
                if (playerWeapon != null)
                {
                    playerWeapon.TryFire();
                }
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;

            if (ActiveEntityCameraFocus.Instance != null)
            {
                ActiveEntityCameraFocus.Instance.AddLookInput(eventData.delta);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
            {
                activePointerId = -1;
                isHeld = false;
            }
        }

        private void Update()
        {
            if (isHeld && activePointerId != -1)
            {
                ResolveWeapon();
                if (playerWeapon != null)
                {
                    playerWeapon.TryFire();
                }
            }
        }
    }

    /// <summary>
    /// BGMI / CoD Mobile style Aim button handler:
    /// - Tracks its own activePointerId
    /// - Forwards drag deltas to camera look smoothly while holding/aiming
    /// - Releases on OnPointerUp
    /// </summary>
    public class AimButtonLookDragHandler : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private int activePointerId = -1;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId == -1)
            {
                activePointerId = eventData.pointerId;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;

            if (ActiveEntityCameraFocus.Instance != null)
            {
                ActiveEntityCameraFocus.Instance.AddLookInput(eventData.delta);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
            {
                activePointerId = -1;
            }
        }

        public void ResetPointer()
        {
            activePointerId = -1;
        }

        private void OnDisable()
        {
            activePointerId = -1;
        }
    }
}
