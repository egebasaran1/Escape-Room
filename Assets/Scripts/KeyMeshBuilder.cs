using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dolap kilidi için gerçekçi 3D pirinç anahtar mesh'i (içi oyuk oval halka,
/// torna yaka, silindirik gövde ve dişli kilit ucu) üretir.
/// Pivot (0,0,0) anahtar yakasındadır; gövde +Z yönüne, halka -Z yönüne, dişler -Y yönüne uzanır.
/// </summary>
[ExecuteAlways]
public class KeyMeshBuilder : MonoBehaviour
{
    [SerializeField] private MeshFilter keyMeshFilter;

    private static Mesh _sharedKeyMesh;

    private void OnEnable()
    {
        EnsureMesh();
    }

    private void OnValidate()
    {
        EnsureMesh();
    }

    private void EnsureMesh()
    {
        if (keyMeshFilter == null)
            keyMeshFilter = GetComponent<MeshFilter>();

        if (keyMeshFilter == null)
            return;

        if (_sharedKeyMesh == null)
            _sharedKeyMesh = BuildBrassKeyMesh();

        if (keyMeshFilter.sharedMesh != _sharedKeyMesh)
            keyMeshFilter.sharedMesh = _sharedKeyMesh;
    }

    private static Mesh BuildBrassKeyMesh()
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        void AddSmoothQuad(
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

            int idx = verts.Count;
            verts.Add(p0); norms.Add(n0); uvs.Add(uv0);
            verts.Add(p1); norms.Add(n1); uvs.Add(uv1);
            verts.Add(p2); norms.Add(n2); uvs.Add(uv2);
            verts.Add(p3); norms.Add(n3); uvs.Add(uv3);

            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        void AddFlatQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 desiredNormal)
        {
            Vector3 n = desiredNormal.normalized;
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) < 0f)
            {
                Vector3 tp = p1; p1 = p3; p3 = tp;
            }

            int idx = verts.Count;
            verts.Add(p0); norms.Add(n); uvs.Add(new Vector2(p0.z * 8f, p0.y * 8f));
            verts.Add(p1); norms.Add(n); uvs.Add(new Vector2(p1.z * 8f, p1.y * 8f));
            verts.Add(p2); norms.Add(n); uvs.Add(new Vector2(p2.z * 8f, p2.y * 8f));
            verts.Add(p3); norms.Add(n); uvs.Add(new Vector2(p3.z * 8f, p3.y * 8f));

            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        void AddFlatTri(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 desiredNormal)
        {
            Vector3 n = desiredNormal.normalized;
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) < 0f)
            {
                Vector3 tp = p1; p1 = p2; p2 = tp;
            }

            int idx = verts.Count;
            verts.Add(p0); norms.Add(n); uvs.Add(new Vector2(p0.x * 10f, p0.y * 10f));
            verts.Add(p1); norms.Add(n); uvs.Add(new Vector2(p1.x * 10f, p1.y * 10f));
            verts.Add(p2); norms.Add(n); uvs.Add(new Vector2(p2.x * 10f, p2.y * 10f));

            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        void AddBox(Vector3 center, Vector3 size)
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

        void AddLatheZ(Vector2[] profile, int radialSegments)
        {
            // profile[i] = (radius, z)
            int rings = profile.Length;
            for (int r = 0; r < rings - 1; r++)
            {
                float rad0 = profile[r].x;
                float z0 = profile[r].y;
                float rad1 = profile[r + 1].x;
                float z1 = profile[r + 1].y;
                float dz = z1 - z0;
                float dr = rad1 - rad0;
                // Outward 2D normal in (r, z) plane: (dz, -dr)
                Vector2 n2 = new Vector2(dz, -dr).normalized;
                if (n2.sqrMagnitude < 0.0001f) n2 = Vector2.right;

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
                            new Vector2(s / (float)radialSegments, z0 * 10f),
                            new Vector2((s + 1) / (float)radialSegments, z0 * 10f),
                            new Vector2((s + 1) / (float)radialSegments, z1 * 10f),
                            new Vector2(s / (float)radialSegments, z1 * 10f));
                    }
                }
            }
        }

        // 1. Hollow Oval Bow (Handle Ring) in the YZ plane (so it sits vertically when teeth point down!)
        // Wait: in real keys, the flat face of the bow is in the SAME plane as the bit/teeth (YZ plane),
        // so you pinch the bow sides with thumb & index finger on +/-X and turn!
        int pathSegs = 36;
        int tubeSegs = 12;
        float bowCenterZ = -0.036f;
        float bowRadY = 0.020f;
        float bowRadZ = 0.025f;
        float tubeRadInPlane = 0.0052f;
        float tubeRadThickness = 0.0038f;

        var bowVerts = new Vector3[pathSegs][];
        var bowNorms = new Vector3[pathSegs][];

        for (int i = 0; i < pathSegs; i++)
        {
            float theta = (i / (float)pathSegs) * Mathf.PI * 2f;
            float cosT = Mathf.Cos(theta);
            float sinT = Mathf.Sin(theta);

            Vector3 centerPt = new Vector3(0f, sinT * bowRadY, bowCenterZ + cosT * bowRadZ);
            // Outward in YZ plane
            Vector3 radialYZ = new Vector3(0f, sinT / bowRadY, cosT / bowRadZ).normalized;
            Vector3 sideX = Vector3.right;

            bowVerts[i] = new Vector3[tubeSegs];
            bowNorms[i] = new Vector3[tubeSegs];

            for (int j = 0; j < tubeSegs; j++)
            {
                float phi = (j / (float)tubeSegs) * Mathf.PI * 2f;
                float cp = Mathf.Cos(phi);
                float sp = Mathf.Sin(phi);

                Vector3 offset = radialYZ * (cp * tubeRadInPlane) + sideX * (sp * tubeRadThickness);
                Vector3 n = (radialYZ * (cp / tubeRadInPlane) + sideX * (sp / tubeRadThickness)).normalized;

                bowVerts[i][j] = centerPt + offset;
                bowNorms[i][j] = n;
            }
        }

        for (int i = 0; i < pathSegs; i++)
        {
            int iNext = (i + 1) % pathSegs;
            for (int j = 0; j < tubeSegs; j++)
            {
                int jNext = (j + 1) % tubeSegs;
                Vector3 p00 = bowVerts[i][j];
                Vector3 p10 = bowVerts[iNext][j];
                Vector3 p01 = bowVerts[i][jNext];
                Vector3 p11 = bowVerts[iNext][jNext];

                Vector3 n00 = bowNorms[i][j];
                Vector3 n10 = bowNorms[iNext][j];
                Vector3 n01 = bowNorms[i][jNext];
                Vector3 n11 = bowNorms[iNext][jNext];
                Vector3 faceN = (n00 + n10 + n01 + n11).normalized;

                AddSmoothQuad(p00, p10, p11, p01, n00, n10, n11, n01, faceN,
                    new Vector2(i / (float)pathSegs, j / (float)tubeSegs),
                    new Vector2((i + 1) / (float)pathSegs, j / (float)tubeSegs),
                    new Vector2((i + 1) / (float)pathSegs, (j + 1) / (float)tubeSegs),
                    new Vector2(i / (float)pathSegs, (j + 1) / (float)tubeSegs));
            }
        }

        // Ornamental decorative boss & collar bridge connecting bow to shaft (z = -0.015 to +0.074)
        Vector2[] shaftProfile = new Vector2[]
        {
            new Vector2(0.000f, -0.015f),
            new Vector2(0.0075f, -0.014f),
            new Vector2(0.0095f, -0.010f),
            new Vector2(0.0068f, -0.006f),
            // Raised beaded collar right at z = 0 (keyhole stop)
            new Vector2(0.0102f, -0.003f),
            new Vector2(0.0102f,  0.001f),
            new Vector2(0.0065f,  0.003f),
            new Vector2(0.0052f,  0.006f),
            // Main cylindrical key barrel
            new Vector2(0.0050f,  0.058f),
            // Chamfered tip
            new Vector2(0.0038f,  0.062f),
            new Vector2(0.0000f,  0.064f),
        };
        AddLatheZ(shaftProfile, 18);

        // 2. Classic Warded Bit (Multi-notched Teeth extending toward -Y near tip)
        float bitThickness = 0.0044f;
        // Spine bar joining shaft to teeth
        AddBox(new Vector3(0f, -0.0085f, 0.047f), new Vector3(bitThickness, 0.010f, 0.023f));
        // Tooth 1 (front-most tall tooth)
        AddBox(new Vector3(0f, -0.0165f, 0.0555f), new Vector3(bitThickness, 0.012f, 0.0056f));
        // Tooth 2 (middle step)
        AddBox(new Vector3(0f, -0.0145f, 0.0475f), new Vector3(bitThickness, 0.008f, 0.0052f));
        // Tooth 3 (rear deep warded tooth)
        AddBox(new Vector3(0f, -0.0175f, 0.0390f), new Vector3(bitThickness, 0.014f, 0.0060f));
        // Small lower notch crossbar on tooth 1
        AddBox(new Vector3(0f, -0.0205f, 0.0525f), new Vector3(bitThickness, 0.004f, 0.0056f));

        var mesh = new Mesh
        {
            name = "CabinetKey_Brass_Procedural",
            hideFlags = HideFlags.HideAndDontSave
        };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }
}
