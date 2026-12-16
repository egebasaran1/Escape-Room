using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// İskandinav tarzı sarkıt ahşap lambayı yönetir.
/// Inspector'daki Cord Length ile kablo uzunluğunu, Bulb Color ile ampul & ışık rengini
/// gerçek zamanlı (Edit Mode ve Play Mode'da) ayarlar.
/// </summary>
[ExecuteAlways]
public class PendantLampController : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Sarkıt Uzunluğu")]
    [Tooltip("Tavandan lamba başına kadar kablo uzunluğu (metre). Farklı uzunluklar için bunu değiştirin.")]
    [Range(0.25f, 6.0f)]
    [SerializeField] private float cordLength = 1.8f;

    [Tooltip("Siyah kablo kalınlığı (metre).")]
    [SerializeField] private float cordThickness = 0.014f;

    [Header("Ampul & Işık Rengi (Bulmaca İçin)")]
    [Tooltip("Açıksa bu lambaya özel renk uygulanır (diğer lambaları etkilemez).")]
    [SerializeField] private bool useCustomColor = false;

    [Tooltip("Ampulün ve ışığın rengi (örn: Sarı, Mor, Turuncu, Beyaz, Mavi).")]
    [SerializeField] private Color bulbColor = new Color(1f, 0.91f, 0.78f, 1f);

    [Tooltip("Buzlu cam ampulün parlama gücü.")]
    [Range(0.5f, 4.0f)]
    [SerializeField] private float emissionIntensity = 1.6f;

    [Tooltip("Odaya yayılan Point Light'ın bu renge ne kadar boyanacağı (1 = tamamen renkli ışık, 0.5 = daha yumuşak).")]
    [Range(0f, 1f)]
    [SerializeField] private float lightTintStrength = 0.8f;

    [Header("Parça Referansları")]
    [SerializeField] private Transform cordTransform;
    [SerializeField] private Transform lampHeadTransform;
    [SerializeField] private MeshFilter woodShadeFilter;
    [SerializeField] private Renderer glassGlobeRenderer;
    [SerializeField] private Light lampLight;

    private static Mesh _sharedShadeMesh;
    private static readonly Color DefaultWarmLight = new Color(1f, 0.91f, 0.78f, 1f);
    private MaterialPropertyBlock _globePropBlock;
    private bool _hasColorOverride;
    private Color _overrideColor;

    public bool UseCustomColor => useCustomColor;

    private void OnEnable()
    {
        AutoFindReferences();
        EnsureShadeMesh();
        ApplyLength();
        ApplyColor();
    }

    private void OnValidate()
    {
        cordLength = Mathf.Max(0.2f, cordLength);
        cordThickness = Mathf.Clamp(cordThickness, 0.005f, 0.05f);
        AutoFindReferences();
        EnsureShadeMesh();
        ApplyLength();
        ApplyColor();
    }

    public void SetCordLength(float length)
    {
        cordLength = Mathf.Max(0.2f, length);
        ApplyLength();
    }

    public void SetBulbColor(Color color)
    {
        useCustomColor = true;
        bulbColor = color;
        ApplyColor();
    }

    /// <summary>
    /// Bulmaca doğru/yanlış geri bildiriminde lambanın rengini geçici veya kalıcı olarak değiştirir.
    /// </summary>
    public void SetOverrideColor(Color color)
    {
        AutoFindReferences();
        _hasColorOverride = true;
        _overrideColor = color;
        ApplyColor();
    }

    /// <summary>
    /// Lambayı kendi orijinal ampul & ışık rengine döndürür.
    /// </summary>
    public void ResetOriginalColor()
    {
        AutoFindReferences();
        _hasColorOverride = false;
        ApplyColor();
    }

    private void AutoFindReferences()
    {
        if (lampHeadTransform == null)
            return;

        if (glassGlobeRenderer == null)
        {
            Transform globe = lampHeadTransform.Find("GlassGlobe");
            if (globe != null)
                glassGlobeRenderer = globe.GetComponent<Renderer>();
        }

        if (lampLight == null)
        {
            lampLight = lampHeadTransform.GetComponentInChildren<Light>(true);
        }
    }

    private void ApplyLength()
    {
        if (cordTransform != null)
        {
            cordTransform.localPosition = new Vector3(0f, -cordLength * 0.5f, 0f);
            // Unity'nin varsayılan Cylinder mesh'i 2 birim yüksekliğindedir.
            cordTransform.localScale = new Vector3(cordThickness, cordLength * 0.5f, cordThickness);
        }

        if (lampHeadTransform != null)
        {
            lampHeadTransform.localPosition = new Vector3(0f, -cordLength, 0f);
        }
    }

    private void ApplyColor()
    {
        if (_globePropBlock == null)
            _globePropBlock = new MaterialPropertyBlock();

        if (_hasColorOverride)
        {
            ApplyColorToVisuals(_overrideColor, Mathf.Max(lightTintStrength, 0.85f));
            return;
        }

        if (!useCustomColor)
        {
            if (glassGlobeRenderer != null)
                glassGlobeRenderer.SetPropertyBlock(null);

            if (lampLight != null)
                lampLight.color = DefaultWarmLight;

            return;
        }

        ApplyColorToVisuals(bulbColor, lightTintStrength);
    }

    private void ApplyColorToVisuals(Color color, float tintStrength)
    {
        if (glassGlobeRenderer != null)
        {
            glassGlobeRenderer.GetPropertyBlock(_globePropBlock);
            _globePropBlock.SetColor(BaseColorId, color);
            _globePropBlock.SetColor(ColorId, color);
            _globePropBlock.SetColor(EmissionColorId, color * emissionIntensity);
            glassGlobeRenderer.SetPropertyBlock(_globePropBlock);
        }

        if (lampLight != null)
        {
            lampLight.color = Color.Lerp(DefaultWarmLight, color, tintStrength);
        }
    }

    private void EnsureShadeMesh()
    {
        if (woodShadeFilter == null)
            return;

        if (_sharedShadeMesh == null)
            _sharedShadeMesh = BuildTurnedWoodShadeMesh(48);

        if (woodShadeFilter.sharedMesh != _sharedShadeMesh)
            woodShadeFilter.sharedMesh = _sharedShadeMesh;
    }

    /// <summary>
    /// Fotoğraftaki yuvarlak üst gövde + geniş kubbeli içi oyuk ahşap abajuru
    /// 48 segmentli torna (lathe) tekniğiyle pürüzsüz normal ve UV'lerle üretir.
    /// </summary>
    private static Mesh BuildTurnedWoodShadeMesh(int radialSegments)
    {
        Vector2[] profile = new Vector2[]
        {
            // Üst yuvarlak kubbeli boyun (dome top)
            new Vector2(0.010f, -0.024f),
            new Vector2(0.024f, -0.026f),
            new Vector2(0.042f, -0.034f),
            new Vector2(0.058f, -0.048f),
            new Vector2(0.068f, -0.066f),
            new Vector2(0.072f, -0.086f),

            // Dikey ahşap boyun
            new Vector2(0.073f, -0.125f),
            new Vector2(0.075f, -0.148f),

            // Boyundan geniş şapkaya yumuşak geçiş + geniş kubbe
            new Vector2(0.092f, -0.154f),
            new Vector2(0.128f, -0.160f),
            new Vector2(0.168f, -0.172f),
            new Vector2(0.205f, -0.190f),
            new Vector2(0.232f, -0.212f),
            new Vector2(0.246f, -0.234f),
            new Vector2(0.248f, -0.252f),

            // Kalın yuvarlatılmış alt kenar (torna ahşap kalınlığı)
            new Vector2(0.242f, -0.262f),
            new Vector2(0.228f, -0.262f),

            // İç oyuk yüzey (ampulün oturduğu kısım)
            new Vector2(0.205f, -0.252f),
            new Vector2(0.165f, -0.236f),
            new Vector2(0.115f, -0.218f),
            new Vector2(0.060f, -0.205f),
            new Vector2(0.002f, -0.200f),
        };

        int rings = profile.Length;
        int cols = radialSegments + 1;

        float[] vCoords = new float[rings];
        float totalLen = 0f;
        for (int i = 1; i < rings; i++)
        {
            totalLen += Vector2.Distance(profile[i], profile[i - 1]);
            vCoords[i] = totalLen;
        }
        if (totalLen > 0f)
        {
            for (int i = 0; i < rings; i++)
                vCoords[i] /= totalLen;
        }

        Vector2[] profileNormals = new Vector2[rings];
        for (int i = 0; i < rings; i++)
        {
            Vector2 prev = profile[Mathf.Max(0, i - 1)];
            Vector2 next = profile[Mathf.Min(rings - 1, i + 1)];
            Vector2 tangent = (next - prev).normalized;
            profileNormals[i] = new Vector2(-tangent.y, tangent.x).normalized;
        }

        var vertices = new Vector3[rings * cols];
        var normals = new Vector3[rings * cols];
        var uvs = new Vector2[rings * cols];
        var triangles = new List<int>((rings - 1) * radialSegments * 6);

        for (int r = 0; r < rings; r++)
        {
            float rad = profile[r].x;
            float y = profile[r].y;
            Vector2 pn = profileNormals[r];

            for (int c = 0; c < cols; c++)
            {
                float u = (float)c / radialSegments;
                float angle = u * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                int idx = r * cols + c;
                vertices[idx] = new Vector3(rad * cos, y, rad * sin);
                normals[idx] = new Vector3(pn.x * cos, pn.y, pn.x * sin).normalized;
                uvs[idx] = new Vector2(u * 2f, vCoords[r] * 1.5f);
            }
        }

        for (int r = 0; r < rings - 1; r++)
        {
            for (int c = 0; c < radialSegments; c++)
            {
                int i0 = r * cols + c;
                int i1 = i0 + 1;
                int i2 = (r + 1) * cols + c;
                int i3 = i2 + 1;

                triangles.Add(i0);
                triangles.Add(i1);
                triangles.Add(i2);

                triangles.Add(i1);
                triangles.Add(i3);
                triangles.Add(i2);
            }
        }

        var mesh = new Mesh
        {
            name = "PendantLamp_WoodShade_Procedural",
            hideFlags = HideFlags.HideAndDontSave
        };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }
}
