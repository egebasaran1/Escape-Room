using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Gerçek VR fırlatmalarında oyuncunun özgür atış hissini bozmadan
/// potaya doğru yapılan makul şutlara hafif hedef yardımı (Aim Assist) uygular.
/// Pota ray üzerinde hareket etse bile HoopTrigger'ın anlık konumunu otomatik takip eder.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
public class BasketballAimAssist : MonoBehaviour
{
    [Header("Hedef Yardımı (Aim Assist)")]
    [Tooltip("0 = Yardım yok (tam ham fizik), 1 = Tam isabet. Önerilen: 0.45 - 0.65")]
    [Range(0f, 1f)]
    [SerializeField] private float assistStrength = 0.55f;

    [Tooltip("Oyuncunun şut yönü ile pota arasındaki maksimum yatay sapma açısı (derece).")]
    [SerializeField] private float maxAssistAngle = 30f;

    [Tooltip("Top sadece elden bırakılırsa (düşürülürse) yardım devreye girmesin diye minimum atış hızı.")]
    [SerializeField] private float minThrowSpeed = 2.0f;

    [Tooltip("Hedef noktanın çember merkezine göre dikey ofseti (hafif üstten girmesi için).")]
    [SerializeField] private float targetHeightOffset = 0.25f;

    [Tooltip("Boş bırakılırsa sahnedeki HoopTrigger otomatik bulunur.")]
    [SerializeField] private Transform targetHoop;

    private Rigidbody _rb;
    private XRGrabInteractable _grab;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _grab = GetComponent<XRGrabInteractable>();
    }

    private void OnEnable()
    {
        _grab.selectExited.AddListener(OnReleased);
    }

    private void OnDisable()
    {
        _grab.selectExited.RemoveListener(OnReleased);
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        if (assistStrength <= 0.001f)
            return;

        StartCoroutine(ApplyAssistNextFixedUpdate());
    }

    private IEnumerator ApplyAssistNextFixedUpdate()
    {
        // XRGrabInteractable'ın kendi fırlatma hızını uygulamasını bekle.
        yield return new WaitForFixedUpdate();
        ApplyAssistToCurrentVelocity();
    }

    /// <summary>
    /// Mevcut hız vektörüne (hem gerçek VR hem simülatör fırlatması) hafif pota yardımı uygular.
    /// </summary>
    public void ApplyAssistToCurrentVelocity()
    {
        if (assistStrength <= 0.001f)
            return;

        if (targetHoop == null)
        {
            HoopTrigger trigger = FindFirstObjectByType<HoopTrigger>();
            if (trigger != null)
                targetHoop = trigger.transform;
            else
                return;
        }

        Vector3 currentVel = _rb.linearVelocity;
        if (currentVel.magnitude < minThrowSpeed)
            return;

        Vector3 startPos = transform.position;
        Vector3 targetPos = targetHoop.position + Vector3.up * targetHeightOffset;

        Vector3 toTargetFlat = targetPos - startPos;
        toTargetFlat.y = 0f;

        Vector3 velFlat = currentVel;
        velFlat.y = 0f;

        if (toTargetFlat.sqrMagnitude < 0.25f || velFlat.sqrMagnitude < 0.25f)
            return;

        // Oyuncu potaya değil başka bir yöne (duvara/yere) atıyorsa hiç müdahale etme.
        float angle = Vector3.Angle(velFlat.normalized, toTargetFlat.normalized);
        if (angle > maxAssistAngle)
            return;

        // İdeal parabolik basket hızını fizik formülüyle hesapla.
        float horizontalDist = toTargetFlat.magnitude;
        float flightTime = Mathf.Clamp(horizontalDist / 4.8f, 0.55f, 1.35f);
        Vector3 gravity = Physics.gravity;

        Vector3 idealVel = new Vector3(
            (targetPos.x - startPos.x) / flightTime,
            (targetPos.y - startPos.y - 0.5f * gravity.y * flightTime * flightTime) / flightTime,
            (targetPos.z - startPos.z) / flightTime
        );

        // Açı ne kadar yakınsa yardım o kadar doğal hissettirir.
        float angleFactor = 1f - (angle / maxAssistAngle) * 0.5f;
        float blend = Mathf.Clamp01(assistStrength * angleFactor);

        _rb.linearVelocity = Vector3.Lerp(currentVel, idealVel, blend);
    }
}
