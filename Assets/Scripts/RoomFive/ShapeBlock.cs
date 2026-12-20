using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace RoomFive
{
    [RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
    public class ShapeBlock : MonoBehaviour
    {
        [Header("Shape Identity")]
        [SerializeField] private ShapeType shapeType = ShapeType.Circle;

        [Header("Fall Safety")]
        [SerializeField] private float fallRespawnY = -1f;
        [SerializeField] private Vector3 safeRespawnPosition = new Vector3(0.2f, 0.55f, 5.0f);

        private Rigidbody _rigidbody;
        private XRGrabInteractable _grabInteractable;
        private Transform _spawnReferenceParent;
        private HapticImpulsePlayer _lastHapticPlayer;
        private float _lastHandSelectTime = -10f;
        private bool _isLocked;
        private Pose _lockedWorldPose;

        public ShapeType ShapeType => shapeType;
        public bool IsLocked => _isLocked;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _grabInteractable = GetComponent<XRGrabInteractable>();
            _spawnReferenceParent = transform.parent;
        }

        private void OnEnable()
        {
            if (_grabInteractable != null)
            {
                _grabInteractable.selectEntered.AddListener(HandleSelectEntered);
                _grabInteractable.selectExited.AddListener(HandleSelectExited);
            }
        }

        private void OnDisable()
        {
            if (_grabInteractable != null)
            {
                _grabInteractable.selectEntered.RemoveListener(HandleSelectEntered);
                _grabInteractable.selectExited.RemoveListener(HandleSelectExited);
            }
        }

        private void Update()
        {
            if (_isLocked)
                return;

            if (_rigidbody != null && !_rigidbody.isKinematic)
            {
                float refY = _spawnReferenceParent != null ? _spawnReferenceParent.position.y : 0f;
                if (transform.position.y < refY + fallRespawnY)
                {
                    RespawnToSafeFloorPoint();
                }
            }
        }

        private void LateUpdate()
        {
            if (!_isLocked)
                return;

            if (_rigidbody != null)
            {
                if (!_rigidbody.isKinematic)
                    _rigidbody.isKinematic = true;
                if (_rigidbody.useGravity)
                    _rigidbody.useGravity = false;
            }

            transform.SetPositionAndRotation(_lockedWorldPose.position, _lockedWorldPose.rotation);

            if (TryGetComponent<PuzzleItemRespawnGuard>(out var respawnGuard))
                respawnGuard.DisarmPermanently();
        }

        public void ConfigureInitialState(ShapeType type, Vector3 safePos)
        {
            shapeType = type;
            safeRespawnPosition = safePos;
        }

        public void PrepareHeldInDispenser()
        {
            if (_rigidbody == null)
                _rigidbody = GetComponent<Rigidbody>();

            if (_rigidbody != null)
            {
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
                _rigidbody.useGravity = false;
                _rigidbody.isKinematic = true;
            }
        }

        public void ReleaseFromDispenser()
        {
            if (_isLocked)
                return;

            if (_rigidbody == null)
                _rigidbody = GetComponent<Rigidbody>();

            if (_rigidbody != null)
            {
                _rigidbody.isKinematic = false;
                _rigidbody.useGravity = true;
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
                _rigidbody.WakeUp();
            }
        }

        public void LockInSocket(Pose targetWorldPose)
        {
            _isLocked = true;
            _lockedWorldPose = targetWorldPose;

            if (_grabInteractable == null)
                _grabInteractable = GetComponent<XRGrabInteractable>();
            if (_rigidbody == null)
                _rigidbody = GetComponent<Rigidbody>();

            // Disable grab interactable first so any XRI Detach/OnDisable runs before freezing physics.
            if (_grabInteractable != null)
                _grabInteractable.enabled = false;

            if (_rigidbody != null)
            {
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
                _rigidbody.useGravity = false;
                _rigidbody.isKinematic = true;
            }

            transform.SetPositionAndRotation(_lockedWorldPose.position, _lockedWorldPose.rotation);

            if (TryGetComponent<PuzzleItemRespawnGuard>(out var respawnGuard))
                respawnGuard.DisarmPermanently();
        }

        public bool TrySendRecentHandHaptic(float amplitude, float duration, float maxAgeSeconds = 2.5f)
        {
            if (_lastHapticPlayer == null)
                return false;

            if (Time.time - _lastHandSelectTime > maxAgeSeconds)
                return false;

            return _lastHapticPlayer.SendHapticImpulse(amplitude, duration);
        }

        private void HandleSelectEntered(SelectEnterEventArgs args)
        {
            CacheHandHapticPlayer(args.interactorObject);
        }

        private void HandleSelectExited(SelectExitEventArgs args)
        {
            CacheHandHapticPlayer(args.interactorObject);
        }

        private void CacheHandHapticPlayer(IXRSelectInteractor interactor)
        {
            if (interactor == null || interactor is XRSocketInteractor)
                return;

            HapticImpulsePlayer player = interactor.transform != null
                ? interactor.transform.GetComponentInParent<HapticImpulsePlayer>()
                : null;

            if (player != null)
            {
                _lastHapticPlayer = player;
                _lastHandSelectTime = Time.time;
            }
        }

        public Vector3 GetSafeRespawnWorldPosition()
        {
            return _spawnReferenceParent != null
                ? _spawnReferenceParent.TransformPoint(safeRespawnPosition)
                : safeRespawnPosition;
        }

        public void RespawnToSafeFloorPoint()
        {
            if (_grabInteractable != null && _grabInteractable.isSelected && _grabInteractable.interactionManager != null)
            {
                _grabInteractable.interactionManager.CancelInteractableSelection((IXRSelectInteractable)_grabInteractable);
            }

            Vector3 targetWorldPos = GetSafeRespawnWorldPosition();
            Quaternion targetWorldRot = _spawnReferenceParent != null ? _spawnReferenceParent.rotation : Quaternion.identity;

            if (_rigidbody != null)
            {
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
                _rigidbody.position = targetWorldPos;
                _rigidbody.rotation = targetWorldRot;
            }

            transform.SetPositionAndRotation(targetWorldPos, targetWorldRot);
        }
    }
}
