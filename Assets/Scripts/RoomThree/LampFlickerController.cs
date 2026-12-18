using System.Collections;
using UnityEngine;

/// <summary>
/// Arızalı / titreyen sarkıt lamba efekti:
/// - Normalde kısık ve sabit yanar, rastgele aralıklarla gerçekçi elektrik temassızlığı
///   (kısa kesintiler ve hızlı titreşimler) üretir.
/// - Hem Point Light şiddetini hem de GlassGlobe ampulünün Emission parlaklığını senkron düşürür.
/// </summary>
public class LampFlickerController : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Referanslar (Boşsa Otomatik Bulunur)")]
    [SerializeField] private Light targetLight;
    [SerializeField] private Renderer bulbRenderer;

    [Header("Titreşim Zamanlaması (Saniye)")]
    [SerializeField] private float minCalmDuration = 2.2f;
    [SerializeField] private float maxCalmDuration = 5.5f;
    [SerializeField] private int minFlickerSteps = 3;
    [SerializeField] private int maxFlickerSteps = 8;

    [Header("Şiddet & Renk")]
    [SerializeField] private Color bulbColor = new Color(1.0f, 0.84f, 0.62f, 1f);
    [SerializeField] private float baseEmissionIntensity = 0.65f;
    [Range(0f, 0.3f)]
    [SerializeField] private float minDipMultiplier = 0.04f;
    [Range(0f, 0.4f)]
    [SerializeField] private float blackoutChance = 0.28f;

    private float _baseLightIntensity;
    private MaterialPropertyBlock _mpb;
    private Coroutine _flickerRoutine;

    private void Awake()
    {
        if (targetLight == null)
            targetLight = GetComponentInChildren<Light>(true);

        if (bulbRenderer == null)
        {
            Transform head = transform.Find("LampHead");
            if (head != null)
            {
                Transform globe = head.Find("GlassGlobe");
                if (globe != null)
                    bulbRenderer = globe.GetComponent<Renderer>();
            }
        }

        _mpb = new MaterialPropertyBlock();
    }

    private void Start()
    {
        if (targetLight != null)
            _baseLightIntensity = targetLight.intensity;
        else
            _baseLightIntensity = 0.85f;

        ApplyFactor(1f);
        _flickerRoutine = StartCoroutine(FlickerLoop());
    }

    private void OnDisable()
    {
        if (_flickerRoutine != null)
        {
            StopCoroutine(_flickerRoutine);
            _flickerRoutine = null;
        }
        ApplyFactor(1f);
    }

    private IEnumerator FlickerLoop()
    {
        // Başlangıçta her lamba farklı fazda başlasın
        yield return new WaitForSeconds(Random.Range(0.8f, 2.4f));

        while (true)
        {
            // 1. Sakin yanma evresi (çok hafif elektrik dalgalanması ile)
            float calmTime = Random.Range(minCalmDuration, maxCalmDuration);
            float elapsed = 0f;
            while (elapsed < calmTime)
            {
                elapsed += Time.deltaTime;
                float subtleHum = 0.96f + 0.04f * Mathf.PerlinNoise(Time.time * 7.5f, 1.3f);
                ApplyFactor(subtleHum);
                yield return null;
            }

            // 2. Arızalı titreşim patlaması
            int steps = Random.Range(minFlickerSteps, maxFlickerSteps + 1);
            for (int i = 0; i < steps; i++)
            {
                bool deepDip = Random.value < 0.65f;
                float factor = deepDip
                    ? Random.Range(minDipMultiplier, 0.25f)
                    : Random.Range(0.70f, 1.10f);

                ApplyFactor(factor);
                yield return new WaitForSeconds(Random.Range(0.035f, 0.11f));
            }

            // 3. Bazen kısa bir tam sönme (gerilim anı), sonra tekrar açılma
            if (Random.value < blackoutChance)
            {
                ApplyFactor(0.02f);
                yield return new WaitForSeconds(Random.Range(0.18f, 0.45f));
                ApplyFactor(1.12f);
                yield return new WaitForSeconds(0.05f);
            }

            ApplyFactor(1f);
        }
    }

    private void ApplyFactor(float multiplier)
    {
        if (targetLight != null)
            targetLight.intensity = _baseLightIntensity * multiplier;

        if (bulbRenderer != null)
        {
            bulbRenderer.GetPropertyBlock(_mpb);
            Color dimmedBase = Color.Lerp(new Color(0.18f, 0.16f, 0.14f, 1f), bulbColor, Mathf.Clamp01(multiplier));
            _mpb.SetColor(BaseColorId, dimmedBase);
            _mpb.SetColor(EmissionColorId, bulbColor * (baseEmissionIntensity * multiplier));
            bulbRenderer.SetPropertyBlock(_mpb);
        }
    }
}
