using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// RoomThree_Root prefab'ı başka bir sahneye (örn. parlak Skybox & Directional Light içeren ana sahne)
/// sürüklenip bırakıldığında Oda 3'ün loş/karanlık el feneri atmosferini otomatik korur:
/// - Oyuncu (Camera.main) Oda 3'ün 7 iç koridor/oda bölgesinden birine girdiğinde sahnenin
///   Directional Light ve Ambient/Skybox aydınlatmasını yumuşakça Oda 3 loşluğuna çeker.
/// - Oyuncu çıkış kapısından (veya girişten) Oda 3 dışına çıktığında sahnenin orijinal
///   aydınlatmasını yumuşakça geri yükler.
/// - Prefab hangi konuma veya Y açısına yerleştirilirse yerleştirilsin yerel uzayda doğru çalışır.
/// </summary>
public class RoomThreeLightingZone : MonoBehaviour
{
    [Header("Geçiş Ayarları")]
    [Tooltip("Odaya girip çıkarken ışığın yumuşak geçiş süresi (saniye).")]
    [SerializeField] private float transitionDuration = 1.0f;

    [Tooltip("Açıksa oyuncu Oda 3 içindeyken sahnedeki Directional Light'lar kısılır/kapatılır.")]
    [SerializeField] private bool suppressDirectionalLights = true;

    [Header("Oda 3 Loş Ortam Işığı")]
    [SerializeField] private Color dimSkyColor = new Color(0.055f, 0.062f, 0.080f, 1f);
    [SerializeField] private Color dimEquatorColor = new Color(0.038f, 0.042f, 0.052f, 1f);
    [SerializeField] private Color dimGroundColor = new Color(0.022f, 0.024f, 0.030f, 1f);
    [SerializeField] private float dimReflectionIntensity = 0.15f;

    // RoomThree_Root yerel uzayındaki tam 7 oda/koridor alanı (xMin, xMax, zMin, zMax)
    private static readonly Vector4[] InteriorZonesXZ =
    {
        new Vector4(-3.65f,  0.05f,  3.90f,  6.50f), // EntryCorridor
        new Vector4(-0.05f,  2.45f, -0.10f, 13.70f), // WestCorridor
        new Vector4( 2.35f, 16.45f, 11.10f, 13.70f), // TopCorridor
        new Vector4( 5.30f,  7.10f,  9.90f, 11.30f), // MiddleRoomNeck
        new Vector4( 3.90f,  9.70f,  6.30f, 10.10f), // MiddleRoom
        new Vector4(13.90f, 16.50f,  8.50f, 11.30f), // EastConnector
        new Vector4(12.10f, 21.40f, -0.10f,  8.70f), // EastSquareRoom
    };

    private const float MinLocalY = -0.4f;
    private const float MaxLocalY = 3.85f;

    private struct DirectionalLightBackup
    {
        public Light Light;
        public float OriginalIntensity;
        public bool OriginallyEnabled;
    }

    private readonly List<DirectionalLightBackup> _directionalLights = new List<DirectionalLightBackup>();

    private bool _capturedOriginals;
    private Material _origSkybox;
    private Light _origSun;
    private AmbientMode _origAmbientMode;
    private Color _origSkyColor;
    private Color _origEquatorColor;
    private Color _origGroundColor;
    private Color _origAmbientLight;
    private float _origAmbientIntensity;
    private float _origReflectionIntensity;

    private float _blend; // 0 = sahnenin orijinal ışığı, 1 = Oda 3 loş karanlığı
    private bool _isInside;
    private bool _isCurrentlyDimmed;

    private void Start()
    {
        CaptureOriginalSceneLighting();

        // Oyuncu oyun başında doğrudan Oda 3 içinde doğduysa beklemeden anında loş ışığı uygula
        if (IsPlayerInsideRoom())
        {
            _isInside = true;
            _blend = 1f;
            ApplyBlend(1f);
        }
    }

    private void Update()
    {
        if (!_capturedOriginals)
            return;

        _isInside = IsPlayerInsideRoom();
        float target = _isInside ? 1f : 0f;

        if (Mathf.Approximately(_blend, target))
            return;

        float step = transitionDuration > 0.01f ? Time.deltaTime / transitionDuration : 1f;
        _blend = Mathf.MoveTowards(_blend, target, step);
        ApplyBlend(_blend);
    }

    private void OnDisable()
    {
        if (_capturedOriginals && _isCurrentlyDimmed)
        {
            RestoreOriginalSceneLighting();
        }
    }

    private void CaptureOriginalSceneLighting()
    {
        _origSkybox = RenderSettings.skybox;
        _origSun = RenderSettings.sun;
        _origAmbientMode = RenderSettings.ambientMode;
        _origSkyColor = RenderSettings.ambientSkyColor;
        _origEquatorColor = RenderSettings.ambientEquatorColor;
        _origGroundColor = RenderSettings.ambientGroundColor;
        _origAmbientLight = RenderSettings.ambientLight;
        _origAmbientIntensity = RenderSettings.ambientIntensity;
        _origReflectionIntensity = RenderSettings.reflectionIntensity;

        _directionalLights.Clear();
        if (suppressDirectionalLights)
        {
            Light[] allLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (Light l in allLights)
            {
                if (l != null && l.type == LightType.Directional)
                {
                    _directionalLights.Add(new DirectionalLightBackup
                    {
                        Light = l,
                        OriginalIntensity = l.intensity,
                        OriginallyEnabled = l.enabled
                    });
                }
            }
        }

        _capturedOriginals = true;
    }

    private bool IsPlayerInsideRoom()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return false;

        Vector3 local = transform.InverseTransformPoint(cam.transform.position);
        if (local.y < MinLocalY || local.y > MaxLocalY)
            return false;

        for (int i = 0; i < InteriorZonesXZ.Length; i++)
        {
            Vector4 z = InteriorZonesXZ[i];
            if (local.x >= z.x && local.x <= z.y && local.z >= z.z && local.z <= z.w)
                return true;
        }

        return false;
    }

    private void ApplyBlend(float t)
    {
        if (t <= 0.001f)
        {
            RestoreOriginalSceneLighting();
            return;
        }

        _isCurrentlyDimmed = true;
        float smooth = t * t * (3f - 2f * t);

        // Skybox kaynaklı parlak ambient sızmasını önlemek için Trilight moduna geç
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.skybox = smooth > 0.25f ? null : _origSkybox;
        RenderSettings.sun = smooth > 0.25f ? null : _origSun;

        Color startSky = _origAmbientMode == AmbientMode.Flat ? _origAmbientLight : _origSkyColor;
        Color startEq  = _origAmbientMode == AmbientMode.Flat ? _origAmbientLight : _origEquatorColor;
        Color startGnd = _origAmbientMode == AmbientMode.Flat ? _origAmbientLight : _origGroundColor;

        RenderSettings.ambientSkyColor     = Color.Lerp(startSky, dimSkyColor, smooth);
        RenderSettings.ambientEquatorColor = Color.Lerp(startEq,  dimEquatorColor, smooth);
        RenderSettings.ambientGroundColor  = Color.Lerp(startGnd, dimGroundColor, smooth);
        RenderSettings.ambientIntensity    = Mathf.Lerp(_origAmbientIntensity, 1f, smooth);
        RenderSettings.reflectionIntensity = Mathf.Lerp(_origReflectionIntensity, dimReflectionIntensity, smooth);

        for (int i = 0; i < _directionalLights.Count; i++)
        {
            DirectionalLightBackup entry = _directionalLights[i];
            if (entry.Light == null) continue;

            if (smooth >= 0.99f)
            {
                entry.Light.intensity = 0f;
                entry.Light.enabled = false;
            }
            else
            {
                entry.Light.enabled = entry.OriginallyEnabled;
                entry.Light.intensity = Mathf.Lerp(entry.OriginalIntensity, 0f, smooth);
            }
        }
    }

    private void RestoreOriginalSceneLighting()
    {
        _isCurrentlyDimmed = false;

        RenderSettings.skybox = _origSkybox;
        RenderSettings.sun = _origSun;
        RenderSettings.ambientMode = _origAmbientMode;
        RenderSettings.ambientSkyColor = _origSkyColor;
        RenderSettings.ambientEquatorColor = _origEquatorColor;
        RenderSettings.ambientGroundColor = _origGroundColor;
        RenderSettings.ambientLight = _origAmbientLight;
        RenderSettings.ambientIntensity = _origAmbientIntensity;
        RenderSettings.reflectionIntensity = _origReflectionIntensity;

        for (int i = 0; i < _directionalLights.Count; i++)
        {
            DirectionalLightBackup entry = _directionalLights[i];
            if (entry.Light == null) continue;

            entry.Light.enabled = entry.OriginallyEnabled;
            entry.Light.intensity = entry.OriginalIntensity;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.2f, 0.75f, 1f, 0.35f);
        float height = MaxLocalY - MinLocalY;
        float midY = (MinLocalY + MaxLocalY) * 0.5f;

        for (int i = 0; i < InteriorZonesXZ.Length; i++)
        {
            Vector4 z = InteriorZonesXZ[i];
            Vector3 center = new Vector3((z.x + z.y) * 0.5f, midY, (z.z + z.w) * 0.5f);
            Vector3 size = new Vector3(z.y - z.x, height, z.w - z.z);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
