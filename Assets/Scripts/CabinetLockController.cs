using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// VR kilitli dolap kontrolcüsü:
/// - Anahtar deliğine (XRSocketInteractor) anahtar takıldığında anahtarı 90° çevirip kilidi açar.
/// - Kilit açıldığında kapak menteşesi (HingeJoint + Rigidbody) ve kulp tutuşu (XRGrabInteractable) aktifleşir.
/// - Kapak kapalıyken içerideki basketbol topunun kapak içinden yanlışlıkla tutulmasını engeller;
///   kapak aralandığında topu hemen tutulabilir hale getirir.
/// </summary>
public class CabinetLockController : MonoBehaviour
{
    [Header("Kilit & Anahtar Referansları")]
    [SerializeField] private XRSocketInteractor keySocket;
    [SerializeField] private Transform lockCylinderPivot;
    [SerializeField] private Transform keyAttachPoint;
    [SerializeField] private Transform lockBoltTransform;

    [Header("Kapak Referansları")]
    [SerializeField] private Rigidbody doorRigidbody;
    [SerializeField] private HingeJoint doorHingeJoint;
    [SerializeField] private XRGrabInteractable doorGrabInteractable;

    [Header("İçerideki Nesne (Basketbol Topu)")]
    [Tooltip("Kapak açılana kadar içerideki topun kapak arkasından yanlışlıkla tutulmasını engeller.")]
    [SerializeField] private bool protectInteriorUntilOpen = true;
    [SerializeField] private float doorOpenRevealAngle = 10f;
    [SerializeField] private XRGrabInteractable interiorItemGrab;
    [SerializeField] private Transform interiorContainer;

    [Header("Kilit Animasyonu & VR Güvenlik")]
    [SerializeField] private float keyTurnDuration = 0.35f;
    [SerializeField] private float keyTurnAngle = 90f;
    [SerializeField] private float latchPopTorque = 0.18f;
    [Tooltip("El kulptan bu mesafeden fazla uzaklaşırsa kapak tutuşu otomatik bırakılır.")]
    [SerializeField] private float maxHandlePullDistance = 0.55f;

    [Header("Ses & Olaylar")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip unlockClip;
    public UnityEvent onUnlocked;

    private bool _isUnlockingOrUnlocked;
    private bool _isDoorUnlocked;
    private bool _interiorRevealed;
    private Quaternion _closedDoorLocalRotation;

    private void Awake()
    {
        if (doorRigidbody != null)
            _closedDoorLocalRotation = doorRigidbody.transform.localRotation;

        if (interiorItemGrab == null && interiorContainer != null)
            interiorItemGrab = interiorContainer.GetComponentInChildren<XRGrabInteractable>(true);

        SetDoorLocked(true);

        if (protectInteriorUntilOpen && interiorItemGrab != null)
        {
            interiorItemGrab.enabled = false;
            _interiorRevealed = false;
        }
        else
        {
            _interiorRevealed = true;
        }
    }

    private void OnEnable()
    {
        if (keySocket != null)
            keySocket.selectEntered.AddListener(OnKeyInserted);
    }

    private void OnDisable()
    {
        if (keySocket != null)
            keySocket.selectEntered.RemoveListener(OnKeyInserted);
    }

    private void Update()
    {
        if (!_isDoorUnlocked)
            return;

        UpdateHandlePullSafety();
        UpdateInteriorReveal();
    }

    private void OnKeyInserted(SelectEnterEventArgs args)
    {
        if (_isUnlockingOrUnlocked)
            return;

        _isUnlockingOrUnlocked = true;
        StartCoroutine(UnlockSequenceCoroutine(args.interactableObject));
    }

    private IEnumerator UnlockSequenceCoroutine(IXRSelectInteractable keyInteractable)
    {
        // XRI selectEntered geçişinin temiz tamamlanması için bir kare bekle.
        yield return null;

        Transform keyTransform = keyInteractable != null ? keyInteractable.transform : null;

        // Soketten güvenli şekilde ayırıp anahtarı kilit silindirine sabitle (kapak açılırken fizik çakışması olmasın).
        if (keySocket != null)
        {
            if (keyInteractable != null && keySocket.interactionManager != null && keySocket.IsSelecting(keyInteractable))
                keySocket.interactionManager.SelectExit((IXRSelectInteractor)keySocket, keyInteractable);

            keySocket.socketActive = false;
            keySocket.enabled = false;
        }

        if (keyTransform != null)
        {
            if (keyTransform.TryGetComponent<PuzzleItemRespawnGuard>(out var respawnGuard))
                respawnGuard.DisarmPermanently();

            foreach (Collider col in keyTransform.GetComponentsInChildren<Collider>(true))
                col.enabled = false;

            // Önce XRGrabInteractable'ı kaldır (Rigidbody'ye [RequireComponent] ile bağlı).
            if (keyTransform.TryGetComponent<XRGrabInteractable>(out var keyGrab))
            {
                keyGrab.enabled = false;
                Destroy(keyGrab);
            }

            if (keyTransform.TryGetComponent<Rigidbody>(out var keyRb))
            {
                keyRb.linearVelocity = Vector3.zero;
                keyRb.angularVelocity = Vector3.zero;
                keyRb.isKinematic = true;
            }

            // XRGrabInteractable tamamen silindikten bir kare sonra Rigidbody'yi kaldır.
            // Aksi halde child Rigidbody, kapak açıldığında PhysX tarafından havada sabit tutulur.
            yield return null;

            if (keyTransform != null)
            {
                if (keyTransform.TryGetComponent<Rigidbody>(out var remainingRb))
                    Destroy(remainingRb);

                Transform targetParent = keyAttachPoint != null ? keyAttachPoint : lockCylinderPivot;
                if (targetParent != null)
                {
                    keyTransform.SetParent(targetParent, false);
                    keyTransform.localPosition = Vector3.zero;
                    keyTransform.localRotation = Quaternion.identity;
                }
            }
        }

        // Anahtarı kilit içinde yumuşakça 90° çevir ve iç sürgüyü geri çek.
        Quaternion startPivotRot = lockCylinderPivot != null ? lockCylinderPivot.localRotation : Quaternion.identity;
        Quaternion endPivotRot = startPivotRot * Quaternion.Euler(0f, 0f, -keyTurnAngle);
        Vector3 boltStartPos = lockBoltTransform != null ? lockBoltTransform.localPosition : Vector3.zero;
        Vector3 boltEndPos = boltStartPos + new Vector3(-0.016f, 0f, 0f);

        float elapsed = 0f;
        float duration = Mathf.Max(0.05f, keyTurnDuration);
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smooth = t * t * (3f - 2f * t);

            if (lockCylinderPivot != null)
                lockCylinderPivot.localRotation = Quaternion.Slerp(startPivotRot, endPivotRot, smooth);

            if (lockBoltTransform != null)
                lockBoltTransform.localPosition = Vector3.Lerp(boltStartPos, boltEndPos, smooth);

            yield return null;
        }

        if (lockCylinderPivot != null)
            lockCylinderPivot.localRotation = endPivotRot;
        if (lockBoltTransform != null)
            lockBoltTransform.localPosition = boltEndPos;

        UnlockDoorNow();
    }

    [ContextMenu("Test Unlock (Play Mode)")]
    public void UnlockDoorNow()
    {
        if (_isDoorUnlocked)
            return;

        _isUnlockingOrUnlocked = true;
        _isDoorUnlocked = true;

        SetDoorLocked(false);

        if (audioSource != null && unlockClip != null)
            audioSource.PlayOneShot(unlockClip);

        // Kilidin serbest kaldığını hissettiren çok hafif bir kapak aralanması.
        if (doorRigidbody != null && latchPopTorque > 0f)
        {
            doorRigidbody.AddTorque(-doorRigidbody.transform.up * latchPopTorque, ForceMode.Impulse);
        }

        Debug.Log("[CabinetLockController] Kilit açıldı, dolap kapağı tutulup açılabilir!");
        onUnlocked?.Invoke();
    }

    private void SetDoorLocked(bool locked)
    {
        if (doorRigidbody != null)
            doorRigidbody.isKinematic = locked;

        if (doorGrabInteractable != null)
            doorGrabInteractable.enabled = !locked;
    }

    private void UpdateHandlePullSafety()
    {
        if (doorGrabInteractable == null || !doorGrabInteractable.isSelected)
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

    private void UpdateInteriorReveal()
    {
        if (_interiorRevealed || interiorItemGrab == null || doorRigidbody == null)
            return;

        float openedAngle = doorHingeJoint != null
            ? Mathf.Abs(doorHingeJoint.angle)
            : Quaternion.Angle(_closedDoorLocalRotation, doorRigidbody.transform.localRotation);

        if (openedAngle >= doorOpenRevealAngle)
        {
            interiorItemGrab.enabled = true;
            _interiorRevealed = true;
        }
    }
}
