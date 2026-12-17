using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Nitecore P30 tarzı taktik alüminyum el fenerinin tüm 3D parçalarını
/// (dişli taktik bezel, soğutma kanallı kafa, baklava desenli tutamak/kapak,
/// derin parabolik ayna reflektör, LED mercek, yan/arka kauçuk tuş, cam lens ve ışık hüzmesi)
/// hem Edit Mode hem Play Mode'da üretir.
/// Fener +Z yönüne bakar; pivot (0,0,0) gövde ortasındadır.
/// </summary>
[ExecuteAlways]
public class FlashlightMeshBuilder : MonoBehaviour
{
    [Header("Mesh Filter Referansları")]
    [SerializeField] private MeshFilter bodyAnodizedFilter;
    [SerializeField] private MeshFilter gripKnurledFilter;
    [SerializeField] private MeshFilter reflectorFilter;
    [SerializeField] private MeshFilter ledEmitterFilter;
    [SerializeField] private MeshFilter glassLensFilter;
    [SerializeField] private MeshFilter sideSwitchFilter;
    [SerializeField] private MeshFilter tailSwitchFilter;
    [SerializeField] private MeshFilter beamConeFilter;

    private static Mesh _bodyMesh;
    private static Mesh _gripMesh;
    private static Mesh _reflectorMesh;
    private static Mesh _ledMesh;
    private static Mesh _glassMesh;
    private static Mesh _sideSwitchMesh;
    private static Mesh _tailSwitchMesh;
    private static Mesh _beamConeMesh;

    private void OnEnable()
    {
        EnsureMeshes();
    }

    private void OnValidate()
    {
        EnsureMeshes();
    }

    private void EnsureMeshes()
    {
        if (bodyAnodizedFilter != null)
        {
            if (_bodyMesh == null) _bodyMesh = BuildAnodizedBodyMesh();
            if (bodyAnodizedFilter.sharedMesh != _bodyMesh) bodyAnodizedFilter.sharedMesh = _bodyMesh;
        }

        if (gripKnurledFilter != null)
        {
            if (_gripMesh == null) _gripMesh = BuildKnurledGripMesh();
            if (gripKnurledFilter.sharedMesh != _gripMesh) gripKnurledFilter.sharedMesh = _gripMesh;
        }

        if (reflectorFilter != null)
        {
            if (_reflectorMesh == null) _reflectorMesh = BuildParabolicReflectorMesh();
            if (reflectorFilter.sharedMesh != _reflectorMesh) reflectorFilter.sharedMesh = _reflectorMesh;
        }

        if (ledEmitterFilter != null)
        {
            if (_ledMesh == null) _ledMesh = BuildLedEmitterMesh();
            if (ledEmitterFilter.sharedMesh != _ledMesh) ledEmitterFilter.sharedMesh = _ledMesh;
        }

        if (glassLensFilter != null)
        {
            if (_glassMesh == null) _glassMesh = BuildGlassLensMesh();
            if (glassLensFilter.sharedMesh != _glassMesh) glassLensFilter.sharedMesh = _glassMesh;
        }

        if (sideSwitchFilter != null)
        {
            if (_sideSwitchMesh == null) _sideSwitchMesh = BuildSideSwitchMesh();
            if (sideSwitchFilter.sharedMesh != _sideSwitchMesh) sideSwitchFilter.sharedMesh = _sideSwitchMesh;
        }

        if (tailSwitchFilter != null)
        {
            if (_tailSwitchMesh == null) _tailSwitchMesh = BuildTailSwitchMesh();
            if (tailSwitchFilter.sharedMesh != _tailSwitchMesh) tailSwitchFilter.sharedMesh = _tailSwitchMesh;
        }

        if (beamConeFilter != null)
        {
            if (_beamConeMesh == null) _beamConeMesh = BuildBeamConeMesh(0.025f, 0.72f, 2.8f, 32);
            if (beamConeFilter.sharedMesh != _beamConeMesh) beamConeFilter.sharedMesh = _beamConeMesh;
        }
    }

    #region Low-level Geometry Helpers

    private sealed class Builder
    {
        public readonly List<Vector3> Verts = new List<Vector3>();
        public readonly List<Vector3> Norms = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int> Tris = new List<int>();

        public void AddSmoothQuad(
            Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector3 n0, Vector3 n1, Vector3 n2, Vector3 n3,
            Vector3 expectedOutward,
            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
        {
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), expectedOutward) < 0f)
            {
                Vector3 tp = p1; p1 = p3; p3 = tp;
                Vector3 tn = n1; n1 = n3; n3 = tn;
                Vector2 tu = uv1; uv1 = uv3; uv3 = tu;
            }

            int idx = Verts.Count;
            Verts.Add(p0); Norms.Add(n0); Uvs.Add(uv0);
            Verts.Add(p1); Norms.Add(n1); Uvs.Add(uv1);
            Verts.Add(p2); Norms.Add(n2); Uvs.Add(uv2);
            Verts.Add(p3); Norms.Add(n3); Uvs.Add(uv3);

            Tris.Add(idx); Tris.Add(idx + 1); Tris.Add(idx + 2);
            Tris.Add(idx); Tris.Add(idx + 2); Tris.Add(idx + 3);
        }

        public void AddFlatQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 desiredNormal, float uvScale = 8f)
        {
            Vector3 n = desiredNormal.normalized;
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) < 0f)
            {
                Vector3 tp = p1; p1 = p3; p3 = tp;
            }

            int idx = Verts.Count;
            Verts.Add(p0); Norms.Add(n); Uvs.Add(new Vector2(p0.x * uvScale, p0.z * uvScale));
            Verts.Add(p1); Norms.Add(n); Uvs.Add(new Vector2(p1.x * uvScale, p1.z * uvScale));
            Verts.Add(p2); Norms.Add(n); Uvs.Add(new Vector2(p2.x * uvScale, p2.z * uvScale));
            Verts.Add(p3); Norms.Add(n); Uvs.Add(new Vector2(p3.x * uvScale, p3.z * uvScale));

            Tris.Add(idx); Tris.Add(idx + 1); Tris.Add(idx + 2);
            Tris.Add(idx); Tris.Add(idx + 2); Tris.Add(idx + 3);
        }

        public void AddFlatTri(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 desiredNormal, float uvScale = 10f)
        {
            Vector3 n = desiredNormal.normalized;
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) < 0f)
            {
                Vector3 tp = p1; p1 = p2; p2 = tp;
            }

            int idx = Verts.Count;
            Verts.Add(p0); Norms.Add(n); Uvs.Add(new Vector2(p0.x * uvScale + 0.5f, p0.y * uvScale + 0.5f));
            Verts.Add(p1); Norms.Add(n); Uvs.Add(new Vector2(p1.x * uvScale + 0.5f, p1.y * uvScale + 0.5f));
            Verts.Add(p2); Norms.Add(n); Uvs.Add(new Vector2(p2.x * uvScale + 0.5f, p2.y * uvScale + 0.5f));

            Tris.Add(idx); Tris.Add(idx + 1); Tris.Add(idx + 2);
        }

        public void AddBox(Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3 p000 = center + new Vector3(-h.x, -h.y, -h.z);
            Vector3 p100 = center + new Vector3( h.x, -h.y, -h.z);
            Vector3 p110 = center + new Vector3( h.x,  h.y, -h.z);
            Vector3 p010 = center + new Vector3(-h.x,  h.y, -h.z);
            Vector3 p001 = center + new Vector3(-h.x, -h.y,  h.z);
            Vector3 p101 = center + new Vector3( h.x, -h.y,  h.z);
            Vector3 p111 = center + new Vector3( h.x,  h.y,  h.z);
            Vector3 p011 = center + new Vector3(-h.x,  h.y,  h.z);

            AddFlatQuad(p001, p101, p111, p011, Vector3.forward);
            AddFlatQuad(p100, p000, p010, p110, Vector3.back);
            AddFlatQuad(p101, p100, p110, p111, Vector3.right);
            AddFlatQuad(p000, p001, p011, p010, Vector3.left);
            AddFlatQuad(p011, p111, p110, p010, Vector3.up);
            AddFlatQuad(p000, p100, p101, p001, Vector3.down);
        }

        /// <summary>
        /// Z ekseni boyunca torna (lathe) yüzeyi üretir.
        /// profile[i] = (radius, z). inward = true ise normaller içe (reflektör gibi) bakar.
        /// </summary>
        public void AddLatheZ(Vector2[] profile, int radialSegments, bool inward = false, float uTile = 1f, float vScale = 12f)
        {
            for (int r = 0; r < profile.Length - 1; r++)
            {
                float rad0 = profile[r].x;
                float z0 = profile[r].y;
                float rad1 = profile[r + 1].x;
                float z1 = profile[r + 1].y;

                float dz = z1 - z0;
                float dr = rad1 - rad0;
                Vector2 n2 = new Vector2(dz, -dr).normalized;
                if (n2.sqrMagnitude < 0.0001f) n2 = Vector2.right;
                if (inward) n2 = -n2;

                float v0 = z0 * vScale;
                float v1 = z1 * vScale;

                for (int s = 0; s < radialSegments; s++)
                {
                    float a0 = (s / (float)radialSegments) * Mathf.PI * 2f;
                    float a1 = ((s + 1) / (float)radialSegments) * Mathf.PI * 2f;
                    float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                    float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                    Vector3 p00 = new Vector3(c0 * rad0, s0 * rad0, z0);
                    Vector3 p10 = new Vector3(c1 * rad0, s1 * rad0, z0);
                    Vector3 p01 = new Vector3(c0 * rad1, s0 * rad1, z1);
                    Vector3 p11 = new Vector3(c1 * rad1, s1 * rad1, z1);

                    Vector3 n0 = new Vector3(c0 * n2.x, s0 * n2.x, n2.y).normalized;
                    Vector3 n1 = new Vector3(c1 * n2.x, s1 * n2.x, n2.y).normalized;
                    Vector3 faceN = (n0 + n1).normalized;

                    float u0 = (s / (float)radialSegments) * uTile;
                    float u1 = ((s + 1) / (float)radialSegments) * uTile;

                    if (rad0 < 0.0002f && rad1 >= 0.0002f)
                    {
                        AddFlatTri(p00, p11, p01, faceN);
                    }
                    else if (rad1 < 0.0002f && rad0 >= 0.0002f)
                    {
                        AddFlatTri(p00, p10, p01, faceN);
                    }
                    else
                    {
                        AddSmoothQuad(p00, p10, p11, p01, n0, n1, n1, n0, faceN,
                            new Vector2(u0, v0), new Vector2(u1, v0),
                            new Vector2(u1, v1), new Vector2(u0, v1));
                    }
                }
            }
        }

        public Mesh ToMesh(string meshName)
        {
            var mesh = new Mesh
            {
                name = meshName,
                hideFlags = HideFlags.HideAndDontSave
            };
            mesh.SetVertices(Verts);
            mesh.SetNormals(Norms);
            mesh.SetUVs(0, Uvs);
            mesh.SetTriangles(Tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }

    #endregion

    private static Mesh BuildAnodizedBodyMesh()
    {
        var b = new Builder();
        int segs = 48;

        // 1. Tailcap rear rim (z = -0.092 to -0.083)
        b.AddLatheZ(new Vector2[]
        {
            new Vector2(0.0085f, -0.090f),
            new Vector2(0.0118f, -0.092f),
            new Vector2(0.0138f, -0.091f),
            new Vector2(0.0148f, -0.088f),
            new Vector2(0.0148f, -0.083f),
        }, segs);

        // 2. Machined mid-rear tactical collar rings between tailcap and main grip (z = -0.056 to -0.043)
        b.AddLatheZ(new Vector2[]
        {
            new Vector2(0.0146f, -0.056f),
            new Vector2(0.0130f, -0.055f),
            new Vector2(0.0130f, -0.052f),
            new Vector2(0.0154f, -0.051f),
            new Vector2(0.0154f, -0.046f),
            new Vector2(0.0130f, -0.045f),
            new Vector2(0.0130f, -0.043f),
            new Vector2(0.0142f, -0.0425f),
        }, segs);

        // 3. Neck, 4 CNC Cooling Fins, Flared Head & Front Bezel Base (z = +0.004 to +0.089)
        b.AddLatheZ(new Vector2[]
        {
            // Transition from knurled grip into head neck
            new Vector2(0.0142f,  0.004f),
            new Vector2(0.0168f,  0.006f),
            new Vector2(0.0176f,  0.012f),

            // Cooling Fin 1
            new Vector2(0.0222f,  0.014f),
            new Vector2(0.0224f,  0.0175f),
            new Vector2(0.0185f,  0.0185f),
            new Vector2(0.0185f,  0.0215f),

            // Cooling Fin 2
            new Vector2(0.0252f,  0.0225f),
            new Vector2(0.0254f,  0.0260f),
            new Vector2(0.0212f,  0.0270f),
            new Vector2(0.0212f,  0.0300f),

            // Cooling Fin 3
            new Vector2(0.0276f,  0.0310f),
            new Vector2(0.0278f,  0.0345f),
            new Vector2(0.0235f,  0.0355f),
            new Vector2(0.0235f,  0.0385f),

            // Cooling Fin 4
            new Vector2(0.0290f,  0.0395f),
            new Vector2(0.0292f,  0.0435f),
            new Vector2(0.0252f,  0.0445f),
            new Vector2(0.0252f,  0.0470f),

            // Main flared tactical head body with signature machined step groove
            new Vector2(0.0295f,  0.0485f),
            new Vector2(0.0298f,  0.0660f),
            new Vector2(0.0285f,  0.0672f),
            new Vector2(0.0285f,  0.0695f),
            new Vector2(0.0294f,  0.0708f),
            new Vector2(0.0290f,  0.0875f),
            new Vector2(0.0282f,  0.0890f),
        }, segs);

        // 4. Inner bezel step wall (around front glass edge)
        b.AddLatheZ(new Vector2[]
        {
            new Vector2(0.0246f,  0.0855f),
            new Vector2(0.0246f,  0.0890f),
        }, segs, inward: true);

        // 5. Crenellated Tactical Crown Bezel (6 scalloped defensive teeth, z = 0.0885 -> 0.0942)
        int crownSegs = 60;
        float rOut = 0.0286f;
        float rIn = 0.0246f;
        float zBase = 0.0885f;

        float CrownZ(float angle)
        {
            // 6 crisp flat-topped crenellations with scalloped notches
            float wave = Mathf.Cos(angle * 6f);
            float t = Mathf.Clamp01((wave + 0.25f) * 1.4f);
            return Mathf.Lerp(0.0895f, 0.0945f, t);
        }

        for (int s = 0; s < crownSegs; s++)
        {
            float a0 = (s / (float)crownSegs) * Mathf.PI * 2f;
            float a1 = ((s + 1) / (float)crownSegs) * Mathf.PI * 2f;
            float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
            float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
            float z0 = CrownZ(a0);
            float z1 = CrownZ(a1);

            Vector3 bo0 = new Vector3(c0 * rOut, s0 * rOut, zBase);
            Vector3 bo1 = new Vector3(c1 * rOut, s1 * rOut, zBase);
            Vector3 to0 = new Vector3(c0 * rOut, s0 * rOut, z0);
            Vector3 to1 = new Vector3(c1 * rOut, s1 * rOut, z1);

            Vector3 bi0 = new Vector3(c0 * rIn, s0 * rIn, zBase);
            Vector3 bi1 = new Vector3(c1 * rIn, s1 * rIn, zBase);
            Vector3 ti0 = new Vector3(c0 * rIn, s0 * rIn, z0);
            Vector3 ti1 = new Vector3(c1 * rIn, s1 * rIn, z1);

            Vector3 nOut0 = new Vector3(c0, s0, 0f);
            Vector3 nOut1 = new Vector3(c1, s1, 0f);
            Vector3 faceOut = (nOut0 + nOut1).normalized;

            // Outer wall
            b.AddSmoothQuad(bo0, bo1, to1, to0, nOut0, nOut1, nOut1, nOut0, faceOut,
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            // Inner wall
            b.AddSmoothQuad(bi1, bi0, ti0, ti1, -nOut1, -nOut0, -nOut0, -nOut1, -faceOut,
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            // Top rim face
            b.AddFlatQuad(to0, to1, ti1, ti0, Vector3.forward, 8f);
        }

        // 6. Raised CNC Side-Switch Housing Boss on top (+Y) of head neck
        b.AddBox(new Vector3(0f, 0.0235f, 0.028f), new Vector3(0.0155f, 0.010f, 0.024f));

        return b.ToMesh("TacticalFlashlight_Body_Mesh");
    }

    private static Mesh BuildKnurledGripMesh()
    {
        var b = new Builder();
        int segs = 36;

        // Main battery barrel knurled sleeve (z = -0.043 to +0.004)
        b.AddLatheZ(new Vector2[]
        {
            new Vector2(0.0142f, -0.043f),
            new Vector2(0.0142f,  0.004f),
        }, segs, inward: false, uTile: 2.0f, vScale: 22f);

        // Rear tailcap knurled sleeve (z = -0.0835 to -0.056)
        b.AddLatheZ(new Vector2[]
        {
            new Vector2(0.0147f, -0.0835f),
            new Vector2(0.0147f, -0.0560f),
        }, segs, inward: false, uTile: 2.0f, vScale: 22f);

        return b.ToMesh("TacticalFlashlight_KnurledGrip_Mesh");
    }

    private static Mesh BuildParabolicReflectorMesh()
    {
        var b = new Builder();
        int rings = 20;
        var profile = new Vector2[rings + 1];
        float zMin = 0.0365f;
        float zMax = 0.0862f;
        float rMin = 0.0046f;
        float rMax = 0.0245f;

        // Parabolic dish: r^2 grows linearly with z -> deep mirror thrower like Nitecore P30!
        for (int i = 0; i <= rings; i++)
        {
            float t = i / (float)rings;
            float z = Mathf.Lerp(zMin, zMax, t);
            float r = Mathf.Sqrt(Mathf.Lerp(rMin * rMin, rMax * rMax, t));
            profile[i] = new Vector2(r, z);
        }

        b.AddLatheZ(profile, 48, inward: true, uTile: 1f, vScale: 10f);
        return b.ToMesh("TacticalFlashlight_Reflector_Mesh");
    }

    private static Mesh BuildLedEmitterMesh()
    {
        var b = new Builder();
        // Ceramic LED base pad at z = 0.0365
        b.AddBox(new Vector3(0f, 0f, 0.0362f), new Vector3(0.0068f, 0.0068f, 0.0014f));

        // Optical LED dome at focus
        int rings = 8;
        var profile = new Vector2[rings + 1];
        float rDome = 0.0036f;
        for (int i = 0; i <= rings; i++)
        {
            float a = (i / (float)rings) * (Mathf.PI * 0.5f);
            profile[i] = new Vector2(Mathf.Cos(a) * rDome, 0.0369f + Mathf.Sin(a) * 0.0026f);
        }
        b.AddLatheZ(profile, 20, inward: false);
        return b.ToMesh("TacticalFlashlight_LedEmitter_Mesh");
    }

    private static Mesh BuildGlassLensMesh()
    {
        var b = new Builder();
        int segs = 36;
        float r = 0.0245f;
        float z = 0.0864f;
        Vector3 center = new Vector3(0f, 0f, z);
        for (int s = 0; s < segs; s++)
        {
            float a0 = (s / (float)segs) * Mathf.PI * 2f;
            float a1 = ((s + 1) / (float)segs) * Mathf.PI * 2f;
            Vector3 p0 = new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, z);
            Vector3 p1 = new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, z);
            b.AddFlatTri(center, p0, p1, Vector3.forward, 16f);
        }
        return b.ToMesh("TacticalFlashlight_GlassLens_Mesh");
    }

    private static Mesh BuildSideSwitchMesh()
    {
        var b = new Builder();
        // Centered at local (0,0,0) so FlashlightController can animate pressing it along -Y!
        b.AddBox(new Vector3(0f, 0f, 0f), new Vector3(0.0105f, 0.0042f, 0.0175f));
        // 3 tactile rubber grip ridges on top of switch pad
        b.AddBox(new Vector3(0f, 0.0024f, -0.0045f), new Vector3(0.0085f, 0.0010f, 0.0018f));
        b.AddBox(new Vector3(0f, 0.0024f,  0.0000f), new Vector3(0.0085f, 0.0010f, 0.0018f));
        b.AddBox(new Vector3(0f, 0.0024f,  0.0045f), new Vector3(0.0085f, 0.0010f, 0.0018f));
        return b.ToMesh("TacticalFlashlight_SideSwitch_Mesh");
    }

    private static Mesh BuildTailSwitchMesh()
    {
        var b = new Builder();
        int rings = 6;
        var profile = new Vector2[rings + 1];
        float r = 0.0084f;
        for (int i = 0; i <= rings; i++)
        {
            float a = (i / (float)rings) * (Mathf.PI * 0.5f);
            profile[i] = new Vector2(Mathf.Cos(a) * r, -0.0895f - Mathf.Sin(a) * 0.0038f);
        }
        b.AddLatheZ(profile, 20, inward: true); // faces -Z
        return b.ToMesh("TacticalFlashlight_TailSwitch_Mesh");
    }

    private static Mesh BuildBeamConeMesh(float nearR, float farR, float length, int segs)
    {
        var b = new Builder();
        // Double-sided soft volumetric cone (starts at local z = 0, extends to +length; V=0 at lens, V=1 at far end)
        for (int s = 0; s < segs; s++)
        {
            float a0 = (s / (float)segs) * Mathf.PI * 2f;
            float a1 = ((s + 1) / (float)segs) * Mathf.PI * 2f;
            float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
            float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

            Vector3 p00 = new Vector3(c0 * nearR, s0 * nearR, 0f);
            Vector3 p10 = new Vector3(c1 * nearR, s1 * nearR, 0f);
            Vector3 p01 = new Vector3(c0 * farR,  s0 * farR,  length);
            Vector3 p11 = new Vector3(c1 * farR,  s1 * farR,  length);

            Vector3 n0 = new Vector3(c0, s0, 0f);
            Vector3 n1 = new Vector3(c1, s1, 0f);
            Vector3 faceN = (n0 + n1).normalized;

            float u0 = s / (float)segs;
            float u1 = (s + 1) / (float)segs;

            b.AddSmoothQuad(p00, p10, p11, p01, n0, n1, n1, n0, faceN,
                new Vector2(u0, 0f), new Vector2(u1, 0f),
                new Vector2(u1, 1f), new Vector2(u0, 1f));
        }
        return b.ToMesh("TacticalFlashlight_BeamCone_Mesh");
    }
}
