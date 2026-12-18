using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class ClueLeverBox : XRBaseInteractable
{
    [Header("Kol Açı Ayarları (Z Ekseni)")]
    [SerializeField] private float startAngleLeft = 45f;
    [SerializeField] private float endAngleRight = -45f;
    [SerializeField] private float triggerAngle = -35f;
    [SerializeField] private float degreesPerMeter = 350f;
    [SerializeField] private bool lockLeverAfterTrigger = true;

    [Header("Kağıt Çıkış Ayarları")]
    [SerializeField] private Transform cluePaper;
    [SerializeField] private Vector3 paperHiddenLocalPos = new Vector3(0.06f, 0.08f, 0f);
    [SerializeField] private Vector3 paperDispensedLocalPos = new Vector3(0.28f, 0.08f, 0f);
    [SerializeField] private float slideDuration = 0.6f;

    [Header("Titreşim ve Olaylar")]
    [SerializeField] private float hapticAmplitude = 0.5f;
    [SerializeField] private float hapticDuration = 0.1f;
    public UnityEvent onPaperDispensed;

    [Header("Ses (Opsiyonel)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip leverPullClip;
    [Range(0f, 1f)]
    [SerializeField] private float soundVolume = 0.9f;

    private Transform _referenceSpace;
    private XRGrabInteractable _paperGrab;
    private Rigidbody _paperRb;
    private float _currentAngle;
    private float _grabStartLocalX;
    private float _grabStartAngle;
    private bool _dispensed;

    protected override void Awake()
    {
        base.Awake();
        _referenceSpace = transform.parent != null ? transform.parent : transform;
        _currentAngle = startAngleLeft;
        transform.localRotation = Quaternion.Euler(0f, 0f, _currentAngle);

        if (cluePaper != null)
        {
            _paperGrab = cluePaper.GetComponent<XRGrabInteractable>();
            _paperRb = cluePaper.GetComponent<Rigidbody>();

            if (_paperGrab != null) _paperGrab.enabled = false;
            if (_paperRb != null)
            {
                _paperRb.isKinematic = true;
                _paperRb.useGravity = false;
            }

            cluePaper.localPosition = paperHiddenLocalPos;
            cluePaper.gameObject.SetActive(false);
        }

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.85f;
            audioSource.minDistance = 1.5f;
            audioSource.maxDistance = 14f;
        }
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        if (_dispensed && lockLeverAfterTrigger) return;

        Transform hand = args.interactorObject.GetAttachTransform(this);
        _grabStartLocalX = _referenceSpace.InverseTransformPoint(hand.position).x;
        _grabStartAngle = _currentAngle;
    }

    public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
    {
        base.ProcessInteractable(updatePhase);

        if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic) return;
        if (!isSelected || interactorsSelecting.Count == 0) return;
        if (_dispensed && lockLeverAfterTrigger) return;

        Transform hand = interactorsSelecting[0].GetAttachTransform(this);
        float currentLocalX = _referenceSpace.InverseTransformPoint(hand.position).x;
        float deltaX = currentLocalX - _grabStartLocalX;

        // El sağa (+X) gittikçe kol sağa (-Z açısına) yatar
        _currentAngle = Mathf.Clamp(_grabStartAngle - deltaX * degreesPerMeter, endAngleRight, startAngleLeft);
        transform.localRotation = Quaternion.Euler(0f, 0f, _currentAngle);

        if (!_dispensed && _currentAngle <= triggerAngle)
            TriggerDispense();
    }

    private void TriggerDispense()
    {
        _dispensed = true;
        _currentAngle = endAngleRight;
        transform.localRotation = Quaternion.Euler(0f, 0f, _currentAngle);

        if (interactorsSelecting.Count > 0 && interactorsSelecting[0] is XRBaseInputInteractor inputInteractor)
            inputInteractor.SendHapticImpulse(hapticAmplitude, hapticDuration);

        if (leverPullClip != null && audioSource != null)
            audioSource.PlayOneShot(leverPullClip, soundVolume);

        onPaperDispensed?.Invoke();

        if (cluePaper != null)
            StartCoroutine(SlidePaperOut());
    }

    private IEnumerator SlidePaperOut()
    {
        cluePaper.gameObject.SetActive(true);
        cluePaper.localPosition = paperHiddenLocalPos;

        float elapsed = 0f;
        while (elapsed < slideDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / slideDuration);
            cluePaper.localPosition = Vector3.Lerp(paperHiddenLocalPos, paperDispensedLocalPos, t);
            yield return null;
        }

        cluePaper.localPosition = paperDispensedLocalPos;

        if (_paperRb != null)
        {
            _paperRb.isKinematic = false;
            _paperRb.useGravity = true;
            _paperRb.linearVelocity = Vector3.zero;
            _paperRb.angularVelocity = Vector3.zero;
        }

        if (_paperGrab != null)
            _paperGrab.enabled = true;
    }
}
