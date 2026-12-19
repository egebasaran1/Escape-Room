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

    [Tooltip("Hedef noktanın ScoreTrigger merkezine göre dikey ofseti (çember üst düzlemi ~+0.30m yukarıda).")]
    [SerializeField] private float targetHeightOffset = 0.30f;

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

        // Tavanı aşmadan (max peakY = targetPos.y + 1.95m) mümkün olan en dik iniş açılı
        // parabolik basket hızını hesapla (1., 2. ve 3. aşamada çember merkezine temiz düşüş).
        float horizontalDist = toTargetFlat.magnitude;
        float g = Mathf.Abs(Physics.gravity.y);
        if (g < 0.01f) g = 9.81f;

        float minPeakY = Mathf.Max(startPos.y, targetPos.y) + 0.50f;
        float maxPeakY = Mathf.Max(minPeakY, targetPos.y + 2.02f);
        float peakY = Mathf.Clamp(targetPos.y + 0.90f + horizontalDist * 0.17f, minPeakY, maxPeakY);

        float tUp = Mathf.Sqrt(2f * (peakY - startPos.y) / g);
        float tDown = Mathf.Sqrt(2f * (peakY - targetPos.y) / g);
        float flightTime = Mathf.Max(0.25f, tUp + tDown);

        // PhysX semi-implicit Euler entegrasyonu her sabit adımda (0.5 * g * dt) kadar
        // dikey kayıp oluşturur; bunu telafi etmezsek uzak mesafede top ön çembere çarpar.
        float eulerCompY = 0.5f * g * Time.fixedDeltaTime;

        Vector3 idealVel = new Vector3(
            (targetPos.x - startPos.x) / flightTime,
            Mathf.Sqrt(2f * g * (peakY - startPos.y)) + eulerCompY,
            (targetPos.z - startPos.z) / flightTime
        );

        // Açı ne kadar yakınsa yardım o kadar doğal hissettirir.
        float angleFactor = 1f - (angle / maxAssistAngle) * 0.5f;
        float blend = Mathf.Clamp01(assistStrength * angleFactor);

        _rb.linearVelocity = Vector3.Lerp(currentVel, idealVel, blend);
    }
}
