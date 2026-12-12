using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Basketbol potası çemberinin içindeki Trigger alanına yerleştirilir.
/// Top yukarıdan aşağı doğru geçtiğinde skoru/oyun bitişini tetikler.
/// </summary>
public class HoopTrigger : MonoBehaviour
{
    [Header("Algılama Ayarları")]
    [SerializeField] private string basketballTag = "Basketball";
    [Tooltip("Topun sadece yukarıdan aşağı düşerken basket sayılması için açık bırakın.")]
    [SerializeField] private bool requireDownwardMotion = true;

    [Header("Başarı Olayları")]
    [Tooltip("İsteğe bağlı: Basket olunca aktif edilecek Tebrikler UI objesi.")]
    [SerializeField] private GameObject winScreenUI;
    [SerializeField] private UnityEvent onScore;

    private bool _hasScored;

    private void OnTriggerEnter(Collider other)
    {
        if (_hasScored)
            return;

        if (!other.CompareTag(basketballTag))
            return;

        if (requireDownwardMotion && other.attachedRigidbody != null)
        {
            if (other.attachedRigidbody.linearVelocity.y >= 0f)
                return;
        }

        _hasScored = true;
        Debug.Log("BASKET! Tebrikler, Kaçışı Tamamladınız!");

        if (winScreenUI != null)
            winScreenUI.SetActive(true);

        onScore?.Invoke();
    }

    /// <summary>
    /// Test sırasında veya oyunu yeniden başlatırken skoru sıfırlar.
    /// </summary>
    public void ResetScore()
    {
        _hasScored = false;
        if (winScreenUI != null)
            winScreenUI.SetActive(false);
    }
}
