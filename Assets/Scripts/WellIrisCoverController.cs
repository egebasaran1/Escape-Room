using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Oda 2'deki tırmanma kuyusu için 10 kanatlı mekanik diyafram (iris) kapağı kontrolcüsü:
/// - Oyuncu kuyudan tırmanıp üst zemine güvenli mesafeye çıktığında (veya K kısayoluyla
///   üst platforma geçtiğinde) otomatik olarak 10 çelik kanadı spiral biçimde kapatır.
/// - Kapandığında üstünde yürünebilir ve teleport edilebilir sağlam bir zemin collider'ı açar;
///   böylece oyuncu, basketbol topu veya anahtar tekrar kuyuya düşemez.
/// - LED şeritleri açıkken yanıp sönen uyarı kehribarından (amber), kilitlenince
///   soğuk camgöbeği/turkuaz (cyan) renge döner.
/// </summary>
public class WellIrisCoverController : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Mekanizma Referansları")]
    [SerializeField] private Transform bladesContainer;
    [SerializeField] private Transform[] bladePivots;
    [SerializeField] private Renderer[] ledRenderers;
    [SerializeField] private Collider sealFloorCollider;
    [SerializeField] private TeleportationArea sealTeleportArea;

    [Header("Hareket Ayarları")]
    [Tooltip("Kapalı konumda her kanadın kendi pivotu etrafındaki dönüş açısı (derece).")]
    [SerializeField] private float closedBladeAngleDeg = -54f;
    [SerializeField] private float openBladesLocalY = 0.024f;
    [SerializeField] private float closedBladesLocalY = 0.055f;
    [SerializeField] private float closeDuration = 1.15f;

    [Header("Oyuncu Çıkış Algılama (Yerel Uzay)")]
    [Tooltip("Oyuncu ayaklarının üst platformda sayılması için minimum yerel Y yüksekliği.")]
    [SerializeField] private float minExitLocalY = -0.22f;
    [SerializeField] private float maxExitLocalY = 3.80f;
    [Tooltip("Kuyu merkezinden yatay uzaklık bu değeri geçtiğinde kuyu ağzı güvenli şekilde terk edilmiş sayılır.")]
    [SerializeField] private float exitClearRadius = 2.05f;
    [Tooltip("Oda 2 üst arenasının dışındaki odalarda yanlış tetiklenmeyi engeller.")]
    [SerializeField] private float maxArenaDetectRadius = 18.0f;
    [Tooltip("Oyuncu güvenli üst zeminde bu süre boyunca kaldığında kapak kapanır.")]
    [SerializeField] private float triggerConfirmDelay = 0.35f;

    [Header("LED Renkleri (Bloom Uyumlu)")]
    [SerializeField] private Color openAmberColor = new Color(1.00f, 0.52f, 0.08f, 1f);
    [SerializeField] private float openEmissionIntensity = 2.6f;
    [SerializeField] private Color lockedCyanColor = new Color(0.14f, 0.88f, 1.00f, 1f);
    [SerializeField] private float lockedEmissionIntensity = 3.2f;

    [Header("Ses & Olaylar")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip closeSlideClip;
    [SerializeField] private AudioClip lockClunkClip;
    public UnityEvent onIrisClosed;

    private XROrigin _xrOrigin;
    private MaterialPropertyBlock _ledPropBlock;
    private int[] _ledSlotIndices;
    private Coroutine _animRoutine;

    private bool _isClosingOrClosed;
    private bool _isFullyClosed;
    private float _safeOutsideTimer;
    private float _currentProgress;

    public bool IsClosed => _isFullyClosed;

    private void Awake()
    {
        _ledPropBlock = new MaterialPropertyBlock();
        CacheLedSlotIndices();
        ApplyIrisState(0f, sealActive: false);
    }

    private void CacheLedSlotIndices()
    {
        if (ledRenderers == null)
        {
            _ledSlotIndices = System.Array.Empty<int>();
            return;
        }

        _ledSlotIndices = new int[ledRenderers.Length];
        for (int i = 0; i < ledRenderers.Length; i++)
        {
            int found = -1;
            Renderer r = ledRenderers[i];
            if (r != null)
            {
                Material[] mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] != null &&
                        mats[m].name.IndexOf("IrisLed", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        found = m;
                        break;
                    }
                }
            }
            _ledSlotIndices[i] = found;
        }
    }

    private void Update()
    {
        if (!_isClosingOrClosed)
        {
            // Açıkken amber LED'lerde yumuşak uyarı nabzı
            float pulse = 0.78f + 0.22f * Mathf.Sin(Time.time * 3.2f);
            ApplyLedColor(openAmberColor, openEmissionIntensity * pulse);

            if (IsPlayerSafelyOnUpperPlatform())
            {
                _safeOutsideTimer += Time.deltaTime;
                if (_safeOutsideTimer >= triggerConfirmDelay)
                {
                    CloseAndLock();
                }
            }
            else
            {
                _safeOutsideTimer = 0f;
            }
        }
    }

    private bool IsPlayerSafelyOnUpperPlatform()
    {
        if (_xrOrigin == null)
            _xrOrigin = FindFirstObjectByType<XROrigin>();

        Vector3 checkWorldPos;
        if (_xrOrigin != null && _xrOrigin.Camera != null)
        {
            Vector3 camPos = _xrOrigin.Camera.transform.position;
            float feetY = _xrOrigin.Origin != null ? _xrOrigin.Origin.transform.position.y : camPos.y - 1.5f;
            checkWorldPos = new Vector3(camPos.x, feetY, camPos.z);
        }
        else if (Camera.main != null)
        {
            Vector3 camPos = Camera.main.transform.position;
            checkWorldPos = new Vector3(camPos.x, camPos.y - 1.5f, camPos.z);
        }
        else
        {
            return false;
        }

        Vector3 localPos = transform.InverseTransformPoint(checkWorldPos);
        if (localPos.y < minExitLocalY || localPos.y > maxExitLocalY)
            return false;

        float radialDist = Mathf.Sqrt(localPos.x * localPos.x + localPos.z * localPos.z);
        return radialDist >= exitClearRadius && radialDist <= maxArenaDetectRadius;
    }

    [ContextMenu("Test: Kapağı Kapat")]
    public void CloseAndLock()
    {
        if (_isClosingOrClosed)
            return;

        _isClosingOrClosed = true;
        if (_animRoutine != null)
            StopCoroutine(_animRoutine);

        _animRoutine = StartCoroutine(CloseIrisRoutine());
    }

    [ContextMenu("Test: Kapağı Aç")]
    public void ResetOpen()
    {
        if (_animRoutine != null)
        {
            StopCoroutine(_animRoutine);
            _animRoutine = null;
        }

        _isClosingOrClosed = false;
        _isFullyClosed = false;
        _safeOutsideTimer = 0f;
        ApplyIrisState(0f, sealActive: false);
    }

    private IEnumerator CloseIrisRoutine()
    {
        if (audioSource != null && closeSlideClip != null)
        {
            audioSource.pitch = 0.80f;
            audioSource.PlayOneShot(closeSlideClip, 0.85f);
        }

        float elapsed = 0f;
        float duration = Mathf.Max(0.15f, closeDuration);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // Smooth cubic ease with subtle mechanical lock acceleration at the end
            float eased = t < 0.85f
                ? SmoothStep01(t / 0.85f) * 0.94f
                : 0.94f + SmoothStep01((t - 0.85f) / 0.15f) * 0.06f;

            ApplyIrisState(eased, sealActive: eased >= 0.15f);
            yield return null;
        }

        ApplyIrisState(1f, sealActive: true);
        _isFullyClosed = true;

        if (sealTeleportArea != null)
            sealTeleportArea.enabled = true;

        if (audioSource != null && lockClunkClip != null)
        {
            audioSource.pitch = 0.72f;
            audioSource.PlayOneShot(lockClunkClip, 0.95f);
        }

        Debug.Log("[WellIrisCoverController] Kuyu diyafram kapağı kapandı ve kilitlendi.");
        onIrisClosed?.Invoke();
        _animRoutine = null;
    }

    private void ApplyIrisState(float progress, bool sealActive)
    {
        _currentProgress = Mathf.Clamp01(progress);

        if (bladesContainer != null)
        {
            Vector3 p = bladesContainer.localPosition;
            p.y = Mathf.Lerp(openBladesLocalY, closedBladesLocalY, _currentProgress);
            bladesContainer.localPosition = p;
        }

        if (bladePivots != null)
        {
            Quaternion bladeRot = Quaternion.Euler(0f, closedBladeAngleDeg * _currentProgress, 0f);
            for (int i = 0; i < bladePivots.Length; i++)
            {
                if (bladePivots[i] != null)
                    bladePivots[i].localRotation = bladeRot;
            }
        }

        if (sealFloorCollider != null)
            sealFloorCollider.enabled = sealActive;

        if (!sealActive && sealTeleportArea != null)
            sealTeleportArea.enabled = false;

        Color ledCol = Color.Lerp(openAmberColor, lockedCyanColor, _currentProgress);
        float ledInt = Mathf.Lerp(openEmissionIntensity, lockedEmissionIntensity, _currentProgress);
        ApplyLedColor(ledCol, ledInt);
    }

    private void ApplyLedColor(Color baseColor, float emissionIntensity)
    {
        if (ledRenderers == null || ledRenderers.Length == 0)
            return;

        if (_ledPropBlock == null)
            _ledPropBlock = new MaterialPropertyBlock();

        if (_ledSlotIndices == null || _ledSlotIndices.Length != ledRenderers.Length)
            CacheLedSlotIndices();

        for (int i = 0; i < ledRenderers.Length; i++)
        {
            Renderer r = ledRenderers[i];
            int ledMatIndex = _ledSlotIndices[i];
            if (r == null || ledMatIndex < 0)
                continue;

            r.GetPropertyBlock(_ledPropBlock, ledMatIndex);
            _ledPropBlock.SetColor(BaseColorId, baseColor);
            _ledPropBlock.SetColor(ColorId, baseColor);
            _ledPropBlock.SetColor(EmissionColorId, baseColor * emissionIntensity);
            r.SetPropertyBlock(_ledPropBlock, ledMatIndex);
        }
    }

    private static float SmoothStep01(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }
}
