using UnityEngine;

/// <summary>
/// Sahnedeki "Basketball" tag'li topun SphereCollider bileşenini
/// oyun başlarken otomatik olarak Cloth bileşenine bağlar.
/// </summary>
[RequireComponent(typeof(Cloth))]
public class ClothBallBinder : MonoBehaviour
{
    [SerializeField] private string basketballTag = "Basketball";

    private void Start()
    {
        Cloth cloth = GetComponent<Cloth>();
        GameObject ball = GameObject.FindGameObjectWithTag(basketballTag);
        if (ball == null)
            return;

        SphereCollider sphereCol = ball.GetComponentInChildren<SphereCollider>();
        if (sphereCol != null)
        {
            cloth.sphereColliders = new ClothSphereColliderPair[]
            {
                new ClothSphereColliderPair(sphereCol)
            };
        }
    }
}
