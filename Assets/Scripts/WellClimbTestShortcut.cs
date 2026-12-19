using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// PC / XR Device Simulator test kısayolu:
/// Oyuncu yalnızca Oda 2'deki kuyu / tünel alanının içindeyken K tuşuna bastığında
/// üst zemindeki çıkış noktasına (Floor_Back) doğrudan ışınlanır.
/// </summary>
public class WellClimbTestShortcut : MonoBehaviour
{
    [Header("Test Kısayolu")]
    [Tooltip("Açıkken oyuncu tünel/kuyu içindeyken kısayol tuşu üst zemine ışınlar.")]
    [SerializeField] private bool enableShortcut = true;
    [SerializeField] private Key shortcutKey = Key.K;
    [Tooltip("Üst zeminde ışınlanılacak hedef nokta (boş bırakılırsa yerel (0, 4.6, 3.0) kullanılır).")]
    [SerializeField] private Transform exitAnchor;

    [Header("Tünel / Kuyu Sınırları (CylindricalWell_Walls yerel uzayı)")]
    [SerializeField] private float wellRadius = 1.80f;
    [SerializeField] private float wellMinY = -0.50f;
    [SerializeField] private float wellMaxY = 4.40f;

    [Tooltip("Kuyuya bağlanan alt giriş koridoru da tünel içi sayılsın.")]
    [SerializeField] private bool includeEntranceCorridor = true;
    [SerializeField] private Bounds corridorLocalBounds = new Bounds(
        new Vector3(0f, 1.3f, -2.6f),
        new Vector3(2.3f, 3.0f, 2.6f)
    );

    private XROrigin _xrOrigin;
    private TeleportationProvider _teleportationProvider;

    private void Update()
    {
        if (!enableShortcut || Keyboard.current == null)
            return;

        if (!Keyboard.current[shortcutKey].wasPressedThisFrame)
            return;

        if (!IsPlayerInsideTunnel())
            return;

        TeleportToExit();
    }

    private bool IsPlayerInsideTunnel()
    {
        if (_xrOrigin == null)
            _xrOrigin = FindFirstObjectByType<XROrigin>();

        Vector3 worldCheckPos;
        if (_xrOrigin != null && _xrOrigin.Camera != null)
        {
            // Yatayda kameranın (vücudun), dikeyde ayakların (XR Origin tabanı) konumunu kullan.
            // Böylece simülatörde Q/E ile kamera yükseltilmiş olsa bile tünel içi algılanır.
            Vector3 camPos = _xrOrigin.Camera.transform.position;
            float floorY = _xrOrigin.Origin != null ? _xrOrigin.Origin.transform.position.y : camPos.y;
            worldCheckPos = new Vector3(camPos.x, floorY, camPos.z);
        }
        else if (Camera.main != null)
        {
            worldCheckPos = Camera.main.transform.position;
        }
        else
        {
            return false;
        }

        Vector3 localPos = transform.InverseTransformPoint(worldCheckPos);

        // 1. Silindirik kuyu içi
        float radialDist = Mathf.Sqrt(localPos.x * localPos.x + localPos.z * localPos.z);
        if (radialDist <= wellRadius && localPos.y >= wellMinY && localPos.y < wellMaxY)
            return true;

        // 2. Kuyuya giren alt tünel koridoru
        if (includeEntranceCorridor && corridorLocalBounds.Contains(localPos))
            return true;

        return false;
    }

    private void TeleportToExit()
    {
        Vector3 targetPos = exitAnchor != null
            ? exitAnchor.position
            : transform.TransformPoint(new Vector3(0f, 4.6f, 3.0f));
        Quaternion targetRot = exitAnchor != null
            ? exitAnchor.rotation
            : transform.rotation;

        if (_teleportationProvider == null)
            _teleportationProvider = FindFirstObjectByType<TeleportationProvider>();

        if (_teleportationProvider != null)
        {
            var request = new TeleportRequest
            {
                destinationPosition = targetPos,
                destinationRotation = targetRot,
                matchOrientation = MatchOrientation.WorldSpaceUp,
                requestTime = Time.time,
            };
            _teleportationProvider.QueueTeleportRequest(request);
            return;
        }

        // Yedek: sahnede TeleportationProvider yoksa XR Origin'i doğrudan taşı
        if (_xrOrigin == null)
            _xrOrigin = FindFirstObjectByType<XROrigin>();

        if (_xrOrigin != null && _xrOrigin.Origin != null)
        {
            var cc = _xrOrigin.Origin.GetComponent<CharacterController>();
            bool wasEnabled = cc != null && cc.enabled;
            if (wasEnabled) cc.enabled = false;

            Vector3 camOffsetXZ = Vector3.zero;
            if (_xrOrigin.Camera != null)
            {
                camOffsetXZ = _xrOrigin.Camera.transform.position - _xrOrigin.Origin.transform.position;
                camOffsetXZ.y = 0f;
            }
            _xrOrigin.Origin.transform.position = targetPos - camOffsetXZ;

            if (wasEnabled) cc.enabled = true;
        }
    }
}
