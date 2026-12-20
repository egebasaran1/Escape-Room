using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Oda 2 için 3 aşamalı raylı pota meydan okuması:
/// - 1. ve 2. baskette pota ray üzerinde yumuşakça bir sonraki uzak konuma kayar.
/// - 3. baskette konfeti/kutlama tetiklenir, görünmez sınır kalkar, köprü uzanır ve çıkış kapısı açılır.
/// </summary>
public class Room2BasketChallenge : MonoBehaviour
{
    [Header("Test / Hızlı Geçiş (Easter Egg)")]
    [Tooltip("Açıkken klavyeden B tuşuna her basışta 1 basket sayılır (hızlı test ve sunum için).")]
    [SerializeField] private bool enableSkipShortcut = true;
    [Tooltip("Açıkken B kısayolu yalnızca oyuncu (Camera.main) Oda 2 sınırları içindeyken çalışır.")]
    [SerializeField] private bool requirePlayerInsideForShortcut = true;
    [Tooltip("Room_2 yerel uzayında oyuncunun oda içinde sayılacağı alan (koridor + kuyu + üst oda).")]
    [SerializeField] private Bounds roomLocalBounds = new Bounds(
        new Vector3(-3.15f, 4.85f, 11.625f),
        new Vector3(13.9f, 10.1f, 30.95f)
    );

    [Header("Raylı Pota Ayarları")]
    [SerializeField] private Transform hoopTransform;
    [Tooltip("Pota için sırasıyla 3 konum noktası (HoopPos_1, HoopPos_2, HoopPos_3).")]
    [SerializeField] private Transform[] hoopPositions;
    [SerializeField] private float hoopMoveSpeed = 2.5f;
    [SerializeField] private HoopTrigger hoopTrigger;

    [Header("Köprü, Bariyer ve Çıkış Kapısı")]
    [SerializeField] private GameObject safetyBarrier;
    [SerializeField] private Transform bridgeTransform;
    [SerializeField] private Transform bridgeOpenTarget;
    [Tooltip("Açıkken köprü atış platformu kenarından karşıya doğru teleskopik olarak uzar.")]
    [SerializeField] private bool telescopicBridge = true;
    [Tooltip("Köprü karşı taraftan değil de senin durduğun taraftan uzasın istersen bu tiki değiştir.")]
    [SerializeField] private bool invertExtendDirection = false;
    [Tooltip("Teleskopik köprünün tam açılma süresi (saniye).")]
    [SerializeField] private float bridgeExtendDuration = 1.8f;
    [Tooltip("Köprü mesh'inin Scale=1 iken Z uzunluğu (Modern_Bridge için 6m).")]
    [SerializeField] private float bridgeBaseLength = 6.0f;
    [SerializeField] private float bridgeMoveSpeed = 3.0f;
    [SerializeField] private SlidingExitDoor slidingExitDoor;
    [SerializeField] private Transform exitDoorTransform;
    [SerializeField] private Transform exitDoorOpenTarget;
    [SerializeField] private float doorMoveSpeed = 2.5f;

    [Header("İsteğe Bağlı: 3 Adet LED Gösterge")]
    [SerializeField] private Renderer[] ledRenderers;
    [SerializeField] private Color ledOffColor = new Color(0.75f, 0.12f, 0.12f);
    [SerializeField] private Color ledOnColor = new Color(0.12f, 0.90f, 0.28f);

    [Header("Tamamlanma Olayı")]
    [SerializeField] private UnityEvent onChallengeCompleted;

    private int _currentStage;
    private bool _isCompleted;
    private Vector3 _hoopTargetPos;
    private bool _moveHoop;

    public bool IsCompleted => _isCompleted;
    public int CurrentStage => _currentStage;
    public int TotalStages => (hoopPositions != null && hoopPositions.Length > 0) ? hoopPositions.Length : 3;

    private Vector3 _bridgeFullScale;
    private Vector3 _bridgeNearEdge;
    private Vector3 _bridgeExtendDir;
    private float _bridgeHalfLength;
    private float _bridgeProgress;

    private void Start()
    {
        if (slidingExitDoor == null || !slidingExitDoor.gameObject.scene.IsValid())
        {
            slidingExitDoor = GetComponentInChildren<SlidingExitDoor>(true);
            if (slidingExitDoor == null)
                slidingExitDoor = FindFirstObjectByType<SlidingExitDoor>();
        }

        if (hoopTransform != null && hoopPositions != null && hoopPositions.Length > 0 && hoopPositions[0] != null)
        {
            hoopTransform.position = hoopPositions[0].position;
            _hoopTargetPos = hoopPositions[0].position;
        }

        if (telescopicBridge && bridgeTransform != null)
        {
            _bridgeFullScale = bridgeTransform.localScale;
            Vector3 openPos = bridgeTransform.position;
            _bridgeExtendDir = invertExtendDirection ? -bridgeTransform.forward : bridgeTransform.forward;
            _bridgeHalfLength = (bridgeBaseLength * 0.5f) * _bridgeFullScale.z;
            _bridgeNearEdge = openPos - _bridgeExtendDir * _bridgeHalfLength;
            _bridgeProgress = 0f;

            bridgeTransform.localScale = new Vector3(_bridgeFullScale.x, _bridgeFullScale.y, 0.001f);
            bridgeTransform.position = _bridgeNearEdge;
            bridgeTransform.gameObject.SetActive(false);
        }

        UpdateLeds();
    }

    private void Update()
    {
        if (enableSkipShortcut && Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame)
        {
            if (!requirePlayerInsideForShortcut || IsPlayerInsideRoom())
                OnBasketScored();
        }

        // Pota ray üzerinde hedef konuma yumuşakça kayar.
        if (_moveHoop && hoopTransform != null)
        {
            hoopTransform.position = Vector3.MoveTowards(
                hoopTransform.position,
                _hoopTargetPos,
                hoopMoveSpeed * Time.deltaTime
            );

            if (Vector3.Distance(hoopTransform.position, _hoopTargetPos) < 0.005f)
            {
                hoopTransform.position = _hoopTargetPos;
                _moveHoop = false;
            }
        }

        // 3. basket tamamlandıysa köprüyü uzat ve çıkış kapısını aç.
        if (_isCompleted)
        {
            if (bridgeTransform != null)
            {
                if (telescopicBridge)
                {
                    if (!bridgeTransform.gameObject.activeSelf)
                        bridgeTransform.gameObject.SetActive(true);

                    if (_bridgeProgress < 1f)
                    {
                        float step = bridgeExtendDuration > 0.05f ? Time.deltaTime / bridgeExtendDuration : 1f;
                        _bridgeProgress = Mathf.Min(1f, _bridgeProgress + step);

                        // Yumuşak başla-bitir (smoothstep) — sadece yatayda ileri uzar
                        float tZ = _bridgeProgress * _bridgeProgress * (3f - 2f * _bridgeProgress);
                        float curScaleZ = Mathf.Max(0.001f, _bridgeFullScale.z * tZ);
                        bridgeTransform.localScale = new Vector3(_bridgeFullScale.x, _bridgeFullScale.y, curScaleZ);
                        bridgeTransform.position = _bridgeNearEdge + _bridgeExtendDir * (_bridgeHalfLength * tZ);
                    }
                }
                else if (bridgeOpenTarget != null)
                {
                    bridgeTransform.position = Vector3.MoveTowards(
                        bridgeTransform.position,
                        bridgeOpenTarget.position,
                        bridgeMoveSpeed * Time.deltaTime
                    );
                }
            }

            if (exitDoorTransform != null && exitDoorOpenTarget != null)
            {
                exitDoorTransform.position = Vector3.MoveTowards(
                    exitDoorTransform.position,
                    exitDoorOpenTarget.position,
                    doorMoveSpeed * Time.deltaTime
                );
            }
        }
    }

    /// <summary>
    /// HoopTrigger -> On Any Basket event'ine bağlanır.
    /// </summary>
    public void OnBasketScored()
    {
        if (_isCompleted)
            return;

        _currentStage++;
        UpdateLeds();

        int totalStages = (hoopPositions != null && hoopPositions.Length > 0) ? hoopPositions.Length : 3;
        Debug.Log($"Oda 2 Basket: {_currentStage} / {totalStages}");

        if (_currentStage < totalStages)
        {
            // Bir sonraki uzak pota konumuna kaydır.
            if (hoopPositions[_currentStage] != null)
            {
                _hoopTargetPos = hoopPositions[_currentStage].position;
                _moveHoop = true;
            }
        }
        else
        {
            // 3. basket tamamlandı!
            _isCompleted = true;

            if (safetyBarrier != null)
                safetyBarrier.SetActive(false);

            if (slidingExitDoor != null)
                slidingExitDoor.OpenDoor();

            if (hoopTrigger != null)
                hoopTrigger.TriggerFinalCelebration();

            onChallengeCompleted?.Invoke();
        }
    }

    private bool IsPlayerInsideRoom()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return false;

        Vector3 localPos = transform.InverseTransformPoint(cam.transform.position);
        return roomLocalBounds.Contains(localPos);
    }

    private void OnDrawGizmosSelected()
    {
        if (!requirePlayerInsideForShortcut)
            return;

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.2f, 0.9f, 0.35f, 0.35f);
        Gizmos.DrawWireCube(roomLocalBounds.center, roomLocalBounds.size);
    }

    private void UpdateLeds()
    {
        if (ledRenderers == null)
            return;

        for (int i = 0; i < ledRenderers.Length; i++)
        {
            if (ledRenderers[i] == null)
                continue;

            Color c = i < _currentStage ? ledOnColor : ledOffColor;
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            ledRenderers[i].GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_EmissionColor", c * (i < _currentStage ? 2.2f : 0.45f));
            ledRenderers[i].SetPropertyBlock(mpb);
        }
    }
}
