using UnityEngine;

/// <summary>
/// Oyuncu (Camera.main) bir sonraki odaya geçtiğinde önceki odanın sürgülü kapısını arkasından anında kapatır.
/// Hem yürüyerek hem de VR ışınlanma (Teleportation) ile geçişleri kaçırmamak için
/// fizik tetikleyicisi yerine belirlenen kutu bölgesini (triggerSize) doğrudan kamera konumuyla kontrol eder.
/// Kapı kapandığında ilgili OcclusionPortal da anında kapanır.
/// </summary>
public class RoomDoorAutoCloser : MonoBehaviour
{
    [Header("Hedef Kapı")]
    [SerializeField] private SlidingDoorController slidingDoor;

    [Header("Tetikleme Bölgesi (Yerel Boyut)")]
    [Tooltip("Oyuncu (Camera.main) bu kutunun içine girdiğinde kapı anında kapanır.")]
    [SerializeField] private Vector3 triggerSize = new Vector3(18f, 4f, 8.2f);

    [Header("Kapanma Ayarları")]
    [Tooltip("Açıksa kapı animasyonsuz, anında kapanır (geri dönme şansı kalmaz).")]
    [SerializeField] private bool closeImmediately = true;

    [Tooltip("Açıksa kapı bir kez kapandıktan sonra bu tetikleyici kendini devre dışı bırakır.")]
    [SerializeField] private bool triggerOnce = true;

    private bool _triggered;

    private void Update()
    {
        if (_triggered && triggerOnce)
            return;

        if (slidingDoor == null || !slidingDoor.IsOpen)
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        Vector3 localPos = transform.InverseTransformPoint(cam.transform.position);
        Vector3 half = triggerSize * 0.5f;

        if (Mathf.Abs(localPos.x) <= half.x &&
            Mathf.Abs(localPos.y) <= half.y &&
            Mathf.Abs(localPos.z) <= half.z)
        {
            _triggered = true;

            if (closeImmediately)
                slidingDoor.CloseDoorImmediate();
            else
                slidingDoor.CloseDoor();

            Debug.Log($"[RoomDoorAutoCloser] '{name}' tetiklendi -> '{slidingDoor.name}' anında kapatıldı.");

            if (triggerOnce)
                enabled = false;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.22f);
        Gizmos.DrawCube(Vector3.zero, triggerSize);
        Gizmos.color = new Color(1f, 0.55f, 0.15f, 0.85f);
        Gizmos.DrawWireCube(Vector3.zero, triggerSize);
    }
}
