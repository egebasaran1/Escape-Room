using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(XRSocketInteractor))]
public class KeyLockController : MonoBehaviour
{
    [Header("Dolap Referansları")]
    [SerializeField] private Rigidbody doorRigidbody;
    [SerializeField] private XRGrabInteractable doorGrabInteractable;

    [Header("Kulp Mesafe Güvenliği")]
    [Tooltip("El kulptan bu mesafeden fazla uzaklaşırsa tutuş otomatik bırakılır.")]
    [SerializeField] private float maxHandlePullDistance = 0.5f;

    [Header("Olaylar (Ses / Haptic / UI)")]
    public UnityEvent onUnlocked;

    private XRSocketInteractor _socket;
    private bool _isUnlocked;

    private void Awake()
    {
        _socket = GetComponent<XRSocketInteractor>();
        SetDoorLocked(true);
    }

    private void OnEnable()
    {
        _socket.selectEntered.AddListener(OnKeyInserted);
    }

    private void OnDisable()
    {
        _socket.selectEntered.RemoveListener(OnKeyInserted);
    }

    private void Update()
    {
        if (!_isUnlocked || doorGrabInteractable == null || !doorGrabInteractable.isSelected)
            return;

        IXRSelectInteractor interactor = doorGrabInteractable.firstInteractorSelecting;
        if (interactor == null || doorGrabInteractable.interactionManager == null)
            return;

        Vector3 handPos = interactor.GetAttachTransform(doorGrabInteractable).position;
        Vector3 handlePos = doorGrabInteractable.GetAttachTransform(interactor).position;

        if (Vector3.Distance(handPos, handlePos) > maxHandlePullDistance)
        {
            doorGrabInteractable.interactionManager.CancelInteractableSelection(
                (IXRSelectInteractable)doorGrabInteractable);
        }
    }

    private void OnKeyInserted(SelectEnterEventArgs args)
    {
        if (_isUnlocked) return;
        _isUnlocked = true;

        if (args.interactableObject.transform.TryGetComponent<PuzzleItemRespawnGuard>(out var respawnGuard))
            respawnGuard.DisarmPermanently();

        if (args.interactableObject.transform.TryGetComponent<Collider>(out var keyCol))
            keyCol.enabled = false;

        SetDoorLocked(false);
        Debug.Log("[KeyLockController] Anahtar kilide oturdu, dolap kapağı açılabilir!");
        onUnlocked?.Invoke();
    }

    private void SetDoorLocked(bool locked)
    {
        if (doorRigidbody != null)
            doorRigidbody.isKinematic = locked;

        if (doorGrabInteractable != null)
            doorGrabInteractable.enabled = !locked;
    }
}