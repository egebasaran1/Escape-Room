using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(XRGrabInteractable))]
public class SwordHit : MonoBehaviour
{
    [Header("Referanslar")]
    [SerializeField] private Transform bladeTip;

    [Header("Darbe Ayarları")]
    [SerializeField] private float minSwingSpeed = 2.0f;
    [SerializeField] private float hitForceMultiplier = 6.0f;
    [SerializeField] private float hitCooldown = 0.12f;

    [Header("Titreşim (Haptic)")]
    [SerializeField] private float hapticAmplitude = 0.7f;
    [SerializeField] private float hapticDuration = 0.1f;

    [Header("Olaylar (Vuruş Sesi vb.)")]
    public UnityEvent onHardHit;

    private XRGrabInteractable _grab;
    private Vector3 _lastTipPos;
    private Vector3 _tipVelocity;
    private float _nextHitTime;

    private void Awake()
    {
        _grab = GetComponent<XRGrabInteractable>();
        if (bladeTip == null) bladeTip = transform;
        _lastTipPos = bladeTip.position;
    }

    private void FixedUpdate()
    {
        _tipVelocity = (bladeTip.position - _lastTipPos) / Time.fixedDeltaTime;
        _lastTipPos = bladeTip.position;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!_grab.isSelected || Time.time < _nextHitTime) return;
        if (other.isTrigger || other.transform.IsChildOf(transform)) return;
        if (other.GetComponentInParent<CharacterController>() != null) return;

        float speed = _tipVelocity.magnitude;
        if (speed < minSwingSpeed) return;

        _nextHitTime = Time.time + hitCooldown;

        if (other.attachedRigidbody != null)
        {
            Vector3 hitPoint = other.ClosestPoint(bladeTip.position);
            other.attachedRigidbody.AddForceAtPosition(
                _tipVelocity.normalized * (speed * hitForceMultiplier),
                hitPoint,
                ForceMode.Impulse);
        }

        if (other.TryGetComponent<BreakableCrate>(out var crate) ||
            (other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent(out crate)))
        {
            crate.Break(_tipVelocity);
        }

        TriggerHaptics();
        onHardHit?.Invoke();
    }

    private void TriggerHaptics()
    {
        foreach (var interactor in _grab.interactorsSelecting)
        {
            if (interactor is XRBaseInputInteractor inputInteractor)
                inputInteractor.SendHapticImpulse(hapticAmplitude, hapticDuration);
        }
    }
}