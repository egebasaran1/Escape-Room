using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Oda 2 için 3 aşamalı raylı pota meydan okuması:
/// - 1. ve 2. baskette pota ray üzerinde yumuşakça bir sonraki uzak konuma kayar.
/// - 3. baskette konfeti/kutlama tetiklenir, görünmez sınır kalkar, köprü uzanır ve çıkış kapısı açılır.
/// </summary>
public class Room2BasketChallenge : MonoBehaviour
{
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
    [SerializeField] private float bridgeMoveSpeed = 3.0f;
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

    private void Start()
    {
        if (hoopTransform != null && hoopPositions != null && hoopPositions.Length > 0 && hoopPositions[0] != null)
        {
            hoopTransform.position = hoopPositions[0].position;
            _hoopTargetPos = hoopPositions[0].position;
        }

        UpdateLeds();
    }

    private void Update()
    {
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
            if (bridgeTransform != null && bridgeOpenTarget != null)
            {
                bridgeTransform.position = Vector3.MoveTowards(
                    bridgeTransform.position,
                    bridgeOpenTarget.position,
                    bridgeMoveSpeed * Time.deltaTime
                );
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

            if (hoopTrigger != null)
                hoopTrigger.TriggerFinalCelebration();

            onChallengeCompleted?.Invoke();
        }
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
