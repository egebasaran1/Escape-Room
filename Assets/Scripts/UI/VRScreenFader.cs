using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// VR gözlüğü için baş dönmesini önleyen yumuşak siyah ekran karartma (Fade In / Fade Out).
/// Kameranın hemen önünde küçük bir siyah quad oluşturur; Single-Pass Instanced VR'da sorunsuz çalışır.
/// </summary>
public class VRScreenFader : MonoBehaviour
{
    [SerializeField] private Color fadeColor = Color.black;
    [SerializeField] private float fadeInOnStartDuration = 1.0f;

    private Material _fadeMaterial;
    private MeshRenderer _quadRenderer;
    private bool _isFading;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        CreateFadeQuad();
    }

    private void Start()
    {
        if (fadeInOnStartDuration > 0f)
        {
            StartCoroutine(FadeRoutine(1f, 0f, fadeInOnStartDuration));
        }
        else
        {
            SetAlpha(0f);
        }
    }

    public void FadeAndLoadScene(string sceneName, float fadeOutDuration = 1.0f)
    {
        if (_isFading || string.IsNullOrWhiteSpace(sceneName))
            return;

        StartCoroutine(FadeAndLoadRoutine(sceneName, fadeOutDuration));
    }

    private IEnumerator FadeAndLoadRoutine(string sceneName, float duration)
    {
        _isFading = true;
        yield return FadeRoutine(0f, 1f, duration);
        SceneManager.LoadScene(sceneName);
    }

    private IEnumerator FadeRoutine(float fromAlpha, float toAlpha, float duration)
    {
        if (_quadRenderer != null)
            _quadRenderer.enabled = true;

        float elapsed = 0f;
        SetAlpha(fromAlpha);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = duration > 0.001f ? Mathf.Clamp01(elapsed / duration) : 1f;
            float smooth = t * t * (3f - 2f * t);
            SetAlpha(Mathf.Lerp(fromAlpha, toAlpha, smooth));
            yield return null;
        }

        SetAlpha(toAlpha);
        if (toAlpha <= 0.001f && _quadRenderer != null)
            _quadRenderer.enabled = false;
    }

    private void CreateFadeQuad()
    {
        Camera cam = Camera.main;
        Transform parent = cam != null ? cam.transform : transform;

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "VR_FadeOverlay";
        quad.transform.SetParent(parent, false);
        quad.transform.localPosition = new Vector3(0f, 0f, 0.32f);
        quad.transform.localRotation = Quaternion.identity;
        quad.transform.localScale = new Vector3(2f, 2f, 1f);

        Collider col = quad.GetComponent<Collider>();
        if (col != null)
            Destroy(col);

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Unlit/Color");

        _fadeMaterial = new Material(shader);
        // URP Unlit Transparent ayarları
        _fadeMaterial.SetFloat("_Surface", 1f); // Transparent
        _fadeMaterial.SetFloat("_Blend", 0f);   // Alpha
        _fadeMaterial.SetFloat("_ZWrite", 0f);
        _fadeMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        _fadeMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        _fadeMaterial.renderQueue = 4000;
        _fadeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        _quadRenderer = quad.GetComponent<MeshRenderer>();
        _quadRenderer.sharedMaterial = _fadeMaterial;
        _quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _quadRenderer.receiveShadows = false;
    }

    private void SetAlpha(float alpha)
    {
        if (_fadeMaterial == null)
            return;

        Color c = new Color(fadeColor.r, fadeColor.g, fadeColor.b, alpha);
        if (_fadeMaterial.HasProperty(BaseColorId))
            _fadeMaterial.SetColor(BaseColorId, c);
        if (_fadeMaterial.HasProperty(ColorId))
            _fadeMaterial.SetColor(ColorId, c);
    }

    private void OnDestroy()
    {
        if (_fadeMaterial != null)
            Destroy(_fadeMaterial);
    }
}
