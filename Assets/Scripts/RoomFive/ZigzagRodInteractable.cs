using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace RoomFive
{
    public class ZigzagRodInteractable : XRBaseInteractable
    {
        [Header("Puzzle Link")]
        [SerializeField] private ZigzagPuzzleController puzzleController;

        [Header("Grab Haptics")]
        [SerializeField, Range(0f, 1f)] private float grabHapticAmplitude = 0.25f;
        [SerializeField] private float grabHapticDuration = 0.06f;

        private bool _isLocked;

        public bool IsLocked => _isLocked;

        public void ConfigureController(ZigzagPuzzleController controller)
        {
            puzzleController = controller;
        }

        protected override void Awake()
        {
            base.Awake();
            selectMode = InteractableSelectMode.Single;
        }

        public override bool IsHoverableBy(IXRHoverInteractor interactor)
        {
            return !_isLocked && base.IsHoverableBy(interactor);
        }

        public override bool IsSelectableBy(IXRSelectInteractor interactor)
        {
            return !_isLocked && base.IsSelectableBy(interactor);
        }

        public void SetLocked(bool locked)
        {
            _isLocked = locked;
            if (_isLocked && isSelected && interactionManager != null)
            {
                interactionManager.CancelInteractableSelection((IXRSelectInteractable)this);
            }
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            SendHaptic(grabHapticAmplitude, grabHapticDuration);
            puzzleController?.NotifyRodGrabbed(args.interactorObject);
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            puzzleController?.NotifyRodReleased();
        }

        public bool TryGetInteractorRay(out Ray ray, out Vector3 fallbackHandWorldPos)
        {
            IXRSelectInteractor interactor = firstInteractorSelecting;
            if (interactor == null)
            {
                ray = default;
                fallbackHandWorldPos = Vector3.zero;
                return false;
            }

            if (interactor is NearFarInteractor nearFar && nearFar.curveOrigin != null)
            {
                ray = new Ray(nearFar.curveOrigin.position, nearFar.curveOrigin.forward);
                Transform attach = nearFar.GetAttachTransform(this);
                fallbackHandWorldPos = attach != null ? attach.position : nearFar.transform.position;
                return true;
            }

            if (interactor is XRRayInteractor rayInteractor)
            {
                Transform originT = rayInteractor.rayOriginTransform != null
                    ? rayInteractor.rayOriginTransform
                    : rayInteractor.transform;
                ray = new Ray(originT.position, originT.forward);
                fallbackHandWorldPos = originT.position;
                return true;
            }

            Transform fallbackT = interactor.GetAttachTransform(this);
            if (fallbackT == null)
                fallbackT = interactor.transform;

            ray = new Ray(fallbackT.position, fallbackT.forward);
            fallbackHandWorldPos = fallbackT.position;
            return true;
        }

        public void SendHaptic(float amplitude, float duration)
        {
            IXRSelectInteractor interactor = firstInteractorSelecting;
            if (interactor == null)
                return;

            if (interactor is XRBaseInputInteractor inputInteractor)
            {
                inputInteractor.SendHapticImpulse(amplitude, duration);
                return;
            }

            HapticImpulsePlayer player = interactor.transform != null
                ? interactor.transform.GetComponentInParent<HapticImpulsePlayer>()
                : null;
            if (player != null)
                player.SendHapticImpulse(amplitude, duration);
        }
    }
}
