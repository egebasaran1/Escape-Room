using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Basketbol topu zemine çarptığında veya sahneden düştüğünde
/// belirli bir gecikmeden sonra başlangıç/dolap konumuna geri döndürür.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BasketballRespawn : MonoBehaviour
{
    [Header("Respawn Ayarları")]
    [Tooltip("Topun döneceği konum. Boş bırakılırsa oyunun başındaki konumu kullanılır.")]
    [SerializeField] private Transform respawnPoint;
    [SerializeField] private string floorTag = "Floor";
    [SerializeField] private float respawnDelay = 1.5f;
    [SerializeField] private float liquidRespawnDelay = 0.4f;
    [SerializeField] private float fallResetY = -5f;

    private Rigidbody _rb;
    private XRGrabInteractable _grabInteractable;
    private Vector3 _initialPosition;
    private Quaternion _initialRotation;
    private Coroutine _respawnCoroutine;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _grabInteractable = GetComponent<XRGrabInteractable>();
        _initialPosition = transform.position;
        _initialRotation = transform.rotation;
    }

    private void Update()
    {
        if (IsHeld())
        {
            // Oyuncu topu eline aldığı an bekleyen eski respawn sayacını iptal et.
            if (_respawnCoroutine != null)
            {
                StopCoroutine(_respawnCoroutine);
                _respawnCoroutine = null;
            }
            return;
        }

        if (transform.position.y < fallResetY)
        {
            RespawnNow();
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (IsHeld())
            return;

        if (collision.gameObject.CompareTag(floorTag) && _respawnCoroutine == null)
        {
            _respawnCoroutine = StartCoroutine(RespawnAfterDelay(respawnDelay));
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsHeld())
            return;

        if (other.CompareTag(floorTag))
        {
            // Sıvıya girince sekmeden yavaşlayarak batsın ve kısa sürede dolapta yeniden doğsun.
            _rb.linearVelocity *= 0.25f;
            _rb.angularVelocity *= 0.25f;

            if (_respawnCoroutine != null)
            {
                StopCoroutine(_respawnCoroutine);
            }
            _respawnCoroutine = StartCoroutine(RespawnAfterDelay(liquidRespawnDelay));
        }
    }

    private IEnumerator RespawnAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);

        // Oyuncu bekleme süresinde topu tekrar yakaladıysa ışınlama.
        if (!IsHeld())
        {
            RespawnNow();
        }

        _respawnCoroutine = null;
    }

    /// <summary>
    /// Topu hızını sıfırlayarak hedef konuma ışınlar.
    /// </summary>
    public void RespawnNow()
    {
        if (_respawnCoroutine != null)
        {
            StopCoroutine(_respawnCoroutine);
            _respawnCoroutine = null;
        }

        Vector3 targetPos = respawnPoint != null ? respawnPoint.position : _initialPosition;
        Quaternion targetRot = respawnPoint != null ? respawnPoint.rotation : _initialRotation;

        _rb.linearVelocity = Vector3.zero;
        _rb.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(targetPos, targetRot);
    }

    private bool IsHeld()
    {
        return (_grabInteractable != null && _grabInteractable.isSelected)
            || PCTestController.HeldObject == gameObject;
    }
}
