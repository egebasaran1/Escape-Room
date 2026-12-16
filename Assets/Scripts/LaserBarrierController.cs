using UnityEngine;

/// <summary>
/// Çukur önündeki lazer güvenlik bariyerini yönetir.
/// Inspector'daki Barrier Width ile genişliği (iki duvar arası) gerçek zamanlı ayarlar
/// ve Play Mode'da lazer ışınlarına hafif bir enerji titreşimi (pulse) verir.
/// </summary>
[ExecuteAlways]
public class LaserBarrierController : MonoBehaviour
{
    [Header("Boyut Ayarı")]
    [Tooltip("Sol ve sağ duvar arasındaki lazer genişliği (metre).")]
    [Range(1f, 30f)]
    [SerializeField] private float barrierWidth = 15f;

    [Tooltip("Lazer çekirdeğinin kalınlığı (metre).")]
    [Range(0.005f, 0.05f)]
    [SerializeField] private float coreThickness = 0.014f;

    [Tooltip("Dış parlama halesinin kalınlığı (metre).")]
    [Range(0.015f, 0.12f)]
    [SerializeField] private float glowThickness = 0.042f;

    [Header("Canlı Titreşim Efekti (Play Mode)")]
    [SerializeField] private bool animatePulse = true;
    [SerializeField] private float pulseSpeed = 5.5f;
    [SerializeField] private float pulseAmount = 0.16f;

    [Header("Referanslar")]
    [SerializeField] private Transform leftEmitter;
    [SerializeField] private Transform rightEmitter;
    [SerializeField] private Transform[] coreBeams;
    [SerializeField] private Transform[] glowBeams;

    private void OnEnable()
    {
        ApplyWidth();
    }

    private void OnValidate()
    {
        barrierWidth = Mathf.Max(0.5f, barrierWidth);
        coreThickness = Mathf.Clamp(coreThickness, 0.004f, 0.06f);
        glowThickness = Mathf.Clamp(glowThickness, coreThickness * 1.5f, 0.15f);
        ApplyWidth();
    }

    private void Update()
    {
        if (!Application.isPlaying || !animatePulse || glowBeams == null)
            return;

        float halfLen = barrierWidth * 0.5f;
        for (int i = 0; i < glowBeams.Length; i++)
        {
            Transform glow = glowBeams[i];
            if (glow == null)
                continue;

            float wave = 1f + Mathf.Sin(Time.time * pulseSpeed + i * 1.3f) * pulseAmount;
            float g = glowThickness * wave;
            glow.localScale = new Vector3(g, halfLen, g);
        }
    }

    public void SetBarrierWidth(float width)
    {
        barrierWidth = Mathf.Max(0.5f, width);
        ApplyWidth();
    }

    private void ApplyWidth()
    {
        float half = barrierWidth * 0.5f;

        if (leftEmitter != null)
        {
            Vector3 p = leftEmitter.localPosition;
            leftEmitter.localPosition = new Vector3(-half, p.y, p.z);
        }

        if (rightEmitter != null)
        {
            Vector3 p = rightEmitter.localPosition;
            rightEmitter.localPosition = new Vector3(half, p.y, p.z);
        }

        // Unity'nin varsayılan Cylinder mesh'i 2 birim yüksekliğinde ve 90° Z döndürülmüştür.
        if (coreBeams != null)
        {
            foreach (Transform beam in coreBeams)
            {
                if (beam == null)
                    continue;
                beam.localScale = new Vector3(coreThickness, half, coreThickness);
            }
        }

        if (glowBeams != null)
        {
            foreach (Transform glow in glowBeams)
            {
                if (glow == null)
                    continue;
                glow.localScale = new Vector3(glowThickness, half, glowThickness);
            }
        }
    }
}
