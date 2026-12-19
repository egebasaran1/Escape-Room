using UnityEngine;

/// <summary>
/// Farklı boyutlardaki zemin, duvar veya tavan küplerinin texture Tiling değerini
/// objenin gerçek metre boyutuna göre otomatik eşler (esnemeyi ve boyut farkını yok eder).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Renderer))]
public class AutoScaleTiling : MonoBehaviour
{
    public enum SurfaceMode
    {
        HorizontalFloorOrCeiling, // X ve Z eksenini kullanır (Zemin / Tavan)
        VerticalWall              // Yatay uzunluk ve Y eksenini kullanır (Duvar)
    }

    [SerializeField] private SurfaceMode mode = SurfaceMode.HorizontalFloorOrCeiling;
    [Tooltip("1 texture karesinin gerçek dünyada kaç metre kaplayacağı.")]
    [SerializeField] private float metersPerTile = 2.0f;

    private Renderer _renderer;
    private MaterialPropertyBlock _mpb;
    private static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

    private void OnEnable()
    {
        ApplyTiling();
    }

    private void OnValidate()
    {
        ApplyTiling();
    }

    private void Update()
    {
        if (!Application.isPlaying && transform.hasChanged)
        {
            ApplyTiling();
            transform.hasChanged = false;
        }
    }

    private void ApplyTiling()
    {
        if (metersPerTile <= 0.01f)
            return;

        if (_renderer == null)
            _renderer = GetComponent<Renderer>();
        if (_mpb == null)
            _mpb = new MaterialPropertyBlock();

        Vector3 s = transform.lossyScale;
        Vector3 p = transform.position;
        Vector4 st;

        if (mode == SurfaceMode.HorizontalFloorOrCeiling)
        {
            float tileX = s.x / metersPerTile;
            float tileY = s.z / metersPerTile;
            // Unity Cube üst yüzünde UV'ler (+X -> -X ve +Z -> -Z) yönünde artar.
            float offX = -(p.x + s.x * 0.5f) / metersPerTile;
            float offY = -(p.z + s.z * 0.5f) / metersPerTile;
            st = new Vector4(tileX, tileY, offX, offY);
        }
        else
        {
            float horizontalLength = Mathf.Max(s.x, s.z);
            float tileX = horizontalLength / metersPerTile;
            float tileY = s.y / metersPerTile;
            st = new Vector4(tileX, tileY, 0f, 0f);
        }

        _renderer.GetPropertyBlock(_mpb);
        _mpb.SetVector(BaseMapST, st);
        _renderer.SetPropertyBlock(_mpb);
    }
}
