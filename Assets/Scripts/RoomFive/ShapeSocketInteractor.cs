using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace RoomFive
{
    public class ShapeSocketInteractor : XRSocketInteractor
    {
        [Header("Shape Requirement")]
        [SerializeField] private ShapeType requiredShape = ShapeType.Circle;

        [Header("References")]
        [SerializeField] private Renderer statusLedRenderer;
        [SerializeField] private ShapeWallPuzzleController wallController;

        [Header("LED Feedback")]
        [SerializeField] private Color emptyLedColor = new Color(0.95f, 0.15f, 0.15f, 1f);
        [SerializeField] private Color placedLedColor = new Color(0.15f, 0.95f, 0.35f, 1f);
        [SerializeField] private float ledEmissionIntensity = 2.4f;

        [Header("Placement Haptics")]
        [SerializeField, Range(0f, 1f)] private float placeHapticAmplitude = 0.45f;
        [SerializeField] private float placeHapticDuration = 0.10f;

        private bool _isLockedSolved;

        public ShapeType RequiredShape => requiredShape;
        public ShapeBlock PlacedBlock { get; private set; }
        public bool IsSatisfied => _isLockedSolved || PlacedBlock != null;

        public void ConfigureSocket(ShapeType shape, Renderer ledRenderer, ShapeWallPuzzleController controller)
        {
            requiredShape = shape;
            statusLedRenderer = ledRenderer;
            wallController = controller;
            showInteractableHoverMeshes = true;
        }

        protected override void Awake()
        {
            base.Awake();
            showInteractableHoverMeshes = true;
        }

        protected override void Start()
        {
            base.Start();
            LedVisualUtility.ApplyColor(statusLedRenderer, emptyLedColor, ledEmissionIntensity);
        }

        public override bool CanHover(IXRHoverInteractable interactable)
        {
            return base.CanHover(interactable) && IsMatchingShape(interactable);
        }

        public override bool CanSelect(IXRSelectInteractable interactable)
        {
            return base.CanSelect(interactable) && IsMatchingShape(interactable);
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);

            if (args.interactableObject != null &&
                args.interactableObject.transform != null &&
                args.interactableObject.transform.TryGetComponent(out ShapeBlock block))
            {
                PlacedBlock = block;
                LedVisualUtility.ApplyColor(statusLedRenderer, placedLedColor, ledEmissionIntensity);
                block.TrySendRecentHandHaptic(placeHapticAmplitude, placeHapticDuration);
                wallController?.NotifySocketStateChanged();
            }
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);

            if (_isLockedSolved)
                return;

            PlacedBlock = null;
            LedVisualUtility.ApplyColor(statusLedRenderer, emptyLedColor, ledEmissionIntensity);
            wallController?.NotifySocketStateChanged();
        }

        public void LockSolvedBlock(bool lockBlock)
        {
            _isLockedSolved = true;
            LedVisualUtility.ApplyColor(statusLedRenderer, placedLedColor, ledEmissionIntensity);

            if (lockBlock && PlacedBlock != null)
            {
                Transform targetAttach = attachTransform != null ? attachTransform : transform;
                Pose finalPose = new Pose(targetAttach.position, targetAttach.rotation);
                socketActive = false;
                PlacedBlock.LockInSocket(finalPose);
            }
        }

        private bool IsMatchingShape(IXRInteractable interactable)
        {
            if (_isLockedSolved || interactable == null || interactable.transform == null)
                return false;

            return interactable.transform.TryGetComponent(out ShapeBlock block) && block.ShapeType == requiredShape;
        }
    }
}
