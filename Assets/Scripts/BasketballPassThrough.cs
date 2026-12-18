using UnityEngine;

/// <summary>
/// Görünmez bariyerin (SafetyBarrier) oyuncuyu durdururken
/// "Basketball" tag'li topun içinden sorunsuz geçmesini sağlar.
/// Layer çakışması olmadan tüm sahnelerde otomatik çalışır.
/// </summary>
[RequireComponent(typeof(Collider))]
public class BasketballPassThrough : MonoBehaviour
{
    [SerializeField] private string basketballTag = "Basketball";

    private void Start()
    {
        Collider myCollider = GetComponent<Collider>();
        GameObject[] balls = GameObject.FindGameObjectsWithTag(basketballTag);

        foreach (GameObject ball in balls)
        {
            foreach (Collider ballCol in ball.GetComponentsInChildren<Collider>())
            {
                Physics.IgnoreCollision(myCollider, ballCol, true);
            }
        }
    }
}
