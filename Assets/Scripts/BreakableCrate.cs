using UnityEngine;

public class BreakableCrate : MonoBehaviour
{
    [SerializeField] private int piecesPerAxis = 2;
    [SerializeField] private float scatterForce = 3f;
    [SerializeField] private float debrisLifetime = 5f;

    private bool _broken;

    public void Break(Vector3 hitVelocity)
    {
        if (_broken) return;
        _broken = true;

        Vector3 pieceScale = transform.localScale / piecesPerAxis;
        Material mat = GetComponent<Renderer>() != null ? GetComponent<Renderer>().sharedMaterial : null;

        for (int x = 0; x < piecesPerAxis; x++)
        {
            for (int y = 0; y < piecesPerAxis; y++)
            {
                for (int z = 0; z < piecesPerAxis; z++)
                {
                    GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    piece.transform.localScale = pieceScale * 0.9f;

                    Vector3 offset = new Vector3(
                        (x - (piecesPerAxis - 1) * 0.5f) * pieceScale.x,
                        (y - (piecesPerAxis - 1) * 0.5f) * pieceScale.y,
                        (z - (piecesPerAxis - 1) * 0.5f) * pieceScale.z);

                    piece.transform.position = transform.TransformPoint(offset);
                    piece.transform.rotation = transform.rotation;

                    if (mat != null)
                        piece.GetComponent<Renderer>().sharedMaterial = mat;

                    Rigidbody rb = piece.AddComponent<Rigidbody>();
                    rb.mass = 0.3f;
                    rb.AddForce(hitVelocity * 0.5f + Random.insideUnitSphere * scatterForce, ForceMode.Impulse);

                    Destroy(piece, debrisLifetime);
                }
            }
        }

        Destroy(gameObject);
    }
}