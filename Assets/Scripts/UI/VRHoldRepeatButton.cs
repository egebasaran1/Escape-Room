using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>
/// Tek tıklamada 1 adım, basılı tutulduğunda ise kısa gecikme sonrası hızlanarak
/// sürekli tekrar eden VR/UI butonu (ses + / - tuşları için).
/// </summary>
public class VRHoldRepeatButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [SerializeField] private float initialHoldDelay = 0.35f;
    [SerializeField] private float repeatInterval = 0.06f;
    [SerializeField] private float fastRepeatInterval = 0.025f;
    [SerializeField] private float fastAfterSeconds = 1.2f;

    public UnityEvent onStep = new UnityEvent();

    private bool _isHeld;
    private float _holdElapsed;
    private float _nextTriggerTime;

    public void OnPointerDown(PointerEventData eventData)
    {
        _isHeld = true;
        _holdElapsed = 0f;
        _nextTriggerTime = initialHoldDelay;
        onStep?.Invoke();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _isHeld = false;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _isHeld = false;
    }

    private void OnDisable()
    {
        _isHeld = false;
    }

    private void Update()
    {
        if (!_isHeld)
            return;

        _holdElapsed += Time.unscaledDeltaTime;
        if (_holdElapsed >= _nextTriggerTime)
        {
            onStep?.Invoke();
            float interval = _holdElapsed >= fastAfterSeconds ? fastRepeatInterval : repeatInterval;
            _nextTriggerTime = _holdElapsed + interval;
        }
    }
}
