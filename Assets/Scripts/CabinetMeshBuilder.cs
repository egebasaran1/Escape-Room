using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kilitli dolap için kabartmalı Shaker kapak, pahlı üst tabla, kavisli D-kulp,
/// pirinç anahtar deliği rozeti, kilit yuvası, menteşe, konik ayak ve top standı
/// 3D mesh'lerini hem Edit Mode hem Play Mode'da üretir.
/// </summary>
[ExecuteAlways]
public class CabinetMeshBuilder : MonoBehaviour
{
    [Header("Mesh Filter Referansları")]
    [SerializeField] private MeshFilter topCapFilter;
    [SerializeField] private MeshFilter doorPanelFilter;
    [SerializeField] private MeshFilter handleFilter;
    [SerializeField] private MeshFilter escutcheonFilter;
    [SerializeField] private MeshFilter keyholeSlotFilter;
    [SerializeField] private MeshFilter upperHingeFilter;
    [SerializeField] private MeshFilter lowerHingeFilter;
    [SerializeField] private MeshFilter ballCradleFilter;
    [SerializeField] private MeshFilter[] legFilters;

    private static Mesh _topCapMesh;
    private static Mesh _doorPanelMesh;
    private static Mesh _handleMesh;
    private static Mesh _escutcheonMesh;
    private static Mesh _keyholeSlotMesh;
    private static Mesh _hingeMesh;
    private static Mesh _ballCradleMesh;
    private static Mesh _legMesh;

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
        if (topCapFilter != null)
        {
            if (_topCapMesh == null)
                _topCapMesh = BuildBeveledBoxMesh("Cabinet_TopCap_Mesh", 0.80f, 0.034f, 0.54f, 0.006f);
            if (topCapFilter.sharedMesh != _topCapMesh)
                topCapFilter.sharedMesh = _topCapMesh;
        }

        if (doorPanelFilter != null)
        {
            if (_doorPanelMesh == null)
                _doorPanelMesh = BuildShakerDoorMesh("Cabinet_ShakerDoor_Mesh", 0.752f, 1.024f, 0.032f, 0.088f, 0.011f, 0.004f);
            if (doorPanelFilter.sharedMesh != _doorPanelMesh)
                doorPanelFilter.sharedMesh = _doorPanelMesh;
        }

        if (handleFilter != null)
        {
            if (_handleMesh == null)
                _handleMesh = BuildCurvedHandleMesh("Cabinet_Handle_Mesh", 0.19f, 0.044f, 0.0085f, 0.016f);
            if (handleFilter.sharedMesh != _handleMesh)
                handleFilter.sharedMesh = _handleMesh;
        }

        if (escutcheonFilter != null)
        {
            if (_escutcheonMesh == null)
                _escutcheonMesh = BuildEscutcheonPlateMesh("Cabinet_Escutcheon_Mesh", 0.056f, 0.116f, 0.007f);
            if (escutcheonFilter.sharedMesh != _escutcheonMesh)
                escutcheonFilter.sharedMesh = _escutcheonMesh;
        }

        if (keyholeSlotFilter != null)
        {
            if (_keyholeSlotMesh == null)
                _keyholeSlotMesh = BuildKeyholeSlotMesh("Cabinet_KeyholeSlot_Mesh");
            if (keyholeSlotFilter.sharedMesh != _keyholeSlotMesh)
                keyholeSlotFilter.sharedMesh = _keyholeSlotMesh;
        }

        if (upperHingeFilter != null || lowerHingeFilter != null)
        {
            if (_hingeMesh == null)
                _hingeMesh = BuildBarrelHingeMesh("Cabinet_BarrelHinge_Mesh", 0.076f, 0.0085f);
            if (upperHingeFilter != null && upperHingeFilter.sharedMesh != _hingeMesh)
                upperHingeFilter.sharedMesh = _hingeMesh;
            if (lowerHingeFilter != null && lowerHingeFilter.sharedMesh != _hingeMesh)
                lowerHingeFilter.sharedMesh = _hingeMesh;
        }

        if (ballCradleFilter != null)
        {
            if (_ballCradleMesh == null)
                _ballCradleMesh = BuildRingCradleMesh("Cabinet_BallCradle_Mesh", 0.088f, 0.112f, 0.032f, 32);
            if (ballCradleFilter.sharedMesh != _ballCradleMesh)
                ballCradleFilter.sharedMesh = _ballCradleMesh;
        }

        if (legFilters != null && legFilters.Length > 0)
        {
            if (_legMesh == null)
                _legMesh = BuildTaperedLegMesh("Cabinet_TaperedLeg_Mesh", 0.12f, 0.017f, 0.011f, 16);
            for (int i = 0; i < legFilters.Length; i++)
            {
                if (legFilters[i] != null && legFilters[i].sharedMesh != _legMesh)
                    legFilters[i].sharedMesh = _legMesh;
            }
        }
    }

    #region Mesh Builder Helper

    private sealed class MeshBuilder
    {
        public readonly List<Vector3> Verts = new List<Vector3>();
        public readonly List<Vector3> Norms = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int> Tris = new List<int>();

        public void AddFlatQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 desiredNormal, float uvScale = 1f)
        {
            Vector3 n = desiredNormal.normalized;
            Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
            if (Vector3.Dot(cross, n) < 0f)
            {
                Vector3 tmp = p1;
                p1 = p3;
                p3 = tmp;
            }

            Vector3 uAxis, vAxis;
            ComputePlanarAxes(n, out uAxis, out vAxis);

            int baseIdx = Verts.Count;
            AddVert(p0, n, uAxis, vAxis, uvScale);
            AddVert(p1, n, uAxis, vAxis, uvScale);
            AddVert(p2, n, uAxis, vAxis, uvScale);
            AddVert(p3, n, uAxis, vAxis, uvScale);

            Tris.Add(baseIdx);
            Tris.Add(baseIdx + 1);
            Tris.Add(baseIdx + 2);
            Tris.Add(baseIdx);
            Tris.Add(baseIdx + 2);
            Tris.Add(baseIdx + 3);
        }

        public void AddFlatTri(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 desiredNormal, float uvScale = 1f)
        {
            Vector3 n = desiredNormal.normalized;
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) < 0f)
            {
                Vector3 tmp = p1;
                p1 = p2;
                p2 = tmp;
            }

            Vector3 uAxis, vAxis;
            ComputePlanarAxes(n, out uAxis, out vAxis);

            int baseIdx = Verts.Count;
            AddVert(p0, n, uAxis, vAxis, uvScale);
            AddVert(p1, n, uAxis, vAxis, uvScale);
            AddVert(p2, n, uAxis, vAxis, uvScale);

            Tris.Add(baseIdx);
            Tris.Add(baseIdx + 1);
            Tris.Add(baseIdx + 2);
        }

        public void AddBox(Vector3 center, Vector3 size, float uvScale = 1f)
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

            AddFlatQuad(p001, p101, p111, p011, Vector3.forward, uvScale);
            AddFlatQuad(p100, p000, p010, p110, Vector3.back, uvScale);
            AddFlatQuad(p101, p100, p110, p111, Vector3.right, uvScale);
            AddFlatQuad(p000, p001, p011, p010, Vector3.left, uvScale);
            AddFlatQuad(p011, p111, p110, p010, Vector3.up, uvScale);
            AddFlatQuad(p000, p100, p101, p001, Vector3.down, uvScale);
        }

        public void AddCylinderY(Vector3 bottomCenter, float height, float bottomRadius, float topRadius, int segments, bool capBottom = true, bool capTop = true)
        {
            float y0 = bottomCenter.y;
            float y1 = bottomCenter.y + height;
            float slope = (bottomRadius - topRadius) / Mathf.Max(0.0001f, height);

            for (int i = 0; i < segments; i++)
            {
                float a0 = (i / (float)segments) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segments) * Mathf.PI * 2f;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                Vector3 b0 = new Vector3(bottomCenter.x + c0 * bottomRadius, y0, bottomCenter.z + s0 * bottomRadius);
                Vector3 b1 = new Vector3(bottomCenter.x + c1 * bottomRadius, y0, bottomCenter.z + s1 * bottomRadius);
                Vector3 t0 = new Vector3(bottomCenter.x + c0 * topRadius, y1, bottomCenter.z + s0 * topRadius);
                Vector3 t1 = new Vector3(bottomCenter.x + c1 * topRadius, y1, bottomCenter.z + s1 * topRadius);

                Vector3 n0 = new Vector3(c0, slope, s0).normalized;
                Vector3 n1 = new Vector3(c1, slope, s1).normalized;
                Vector3 faceN = (n0 + n1).normalized;

                AddSmoothQuad(b0, b1, t1, t0, n0, n1, n1, n0, faceN,
                    new Vector2(i / (float)segments, 0f),
                    new Vector2((i + 1) / (float)segments, 0f),
                    new Vector2((i + 1) / (float)segments, height * 2f),
                    new Vector2(i / (float)segments, height * 2f));

                if (capTop && topRadius > 0.0001f)
                    AddFlatTri(new Vector3(bottomCenter.x, y1, bottomCenter.z), t0, t1, Vector3.up, 2f);
                if (capBottom && bottomRadius > 0.0001f)
                    AddFlatTri(new Vector3(bottomCenter.x, y0, bottomCenter.z), b1, b0, Vector3.down, 2f);
            }
        }

        public void AddCylinderZ(Vector3 backCenter, float length, float backRadius, float frontRadius, int segments, bool capBack = true, bool capFront = true)
        {
            float z0 = backCenter.z;
            float z1 = backCenter.z + length;
            float slope = (backRadius - frontRadius) / Mathf.Max(0.0001f, length);

            for (int i = 0; i < segments; i++)
            {
                float a0 = (i / (float)segments) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segments) * Mathf.PI * 2f;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                Vector3 p00 = new Vector3(backCenter.x + c0 * backRadius, backCenter.y + s0 * backRadius, z0);
                Vector3 p10 = new Vector3(backCenter.x + c1 * backRadius, backCenter.y + s1 * backRadius, z0);
                Vector3 p01 = new Vector3(backCenter.x + c0 * frontRadius, backCenter.y + s0 * frontRadius, z1);
                Vector3 p11 = new Vector3(backCenter.x + c1 * frontRadius, backCenter.y + s1 * frontRadius, z1);

                Vector3 n0 = new Vector3(c0, s0, slope).normalized;
                Vector3 n1 = new Vector3(c1, s1, slope).normalized;
                Vector3 faceN = (n0 + n1).normalized;

                AddSmoothQuad(p00, p10, p11, p01, n0, n1, n1, n0, faceN,
                    new Vector2(i / (float)segments, 0f),
                    new Vector2((i + 1) / (float)segments, 0f),
                    new Vector2((i + 1) / (float)segments, 1f),
                    new Vector2(i / (float)segments, 1f));

                if (capFront && frontRadius > 0.0001f)
                    AddFlatTri(new Vector3(backCenter.x, backCenter.y, z1), p01, p11, Vector3.forward, 4f);
                if (capBack && backRadius > 0.0001f)
                    AddFlatTri(new Vector3(backCenter.x, backCenter.y, z0), p10, p00, Vector3.back, 4f);
            }
        }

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

            int baseIdx = Verts.Count;
            Verts.Add(p0); Norms.Add(n0); Uvs.Add(uv0);
            Verts.Add(p1); Norms.Add(n1); Uvs.Add(uv1);
            Verts.Add(p2); Norms.Add(n2); Uvs.Add(uv2);
            Verts.Add(p3); Norms.Add(n3); Uvs.Add(uv3);

            Tris.Add(baseIdx);
            Tris.Add(baseIdx + 1);
            Tris.Add(baseIdx + 2);
            Tris.Add(baseIdx);
            Tris.Add(baseIdx + 2);
            Tris.Add(baseIdx + 3);
        }

        public void AddTubeAlongPath(List<Vector3> path, float radius, int radialSegments)
        {
            int count = path.Count;
            if (count < 2) return;

            var rings = new Vector3[count][];
            var ringNormals = new Vector3[count][];

            for (int i = 0; i < count; i++)
            {
                Vector3 tangent;
                if (i == 0) tangent = (path[1] - path[0]).normalized;
                else if (i == count - 1) tangent = (path[count - 1] - path[count - 2]).normalized;
                else tangent = (path[i + 1] - path[i - 1]).normalized;

                Vector3 refAxis = Mathf.Abs(Vector3.Dot(tangent, Vector3.right)) < 0.9f ? Vector3.right : Vector3.up;
                Vector3 binormal = Vector3.Cross(tangent, refAxis).normalized;
                Vector3 normal = Vector3.Cross(binormal, tangent).normalized;

                rings[i] = new Vector3[radialSegments];
                ringNormals[i] = new Vector3[radialSegments];

                for (int j = 0; j < radialSegments; j++)
                {
                    float angle = (j / (float)radialSegments) * Mathf.PI * 2f;
                    Vector3 radialDir = (Mathf.Cos(angle) * binormal + Mathf.Sin(angle) * normal).normalized;
                    rings[i][j] = path[i] + radialDir * radius;
                    ringNormals[i][j] = radialDir;
                }
            }

            for (int i = 0; i < count - 1; i++)
            {
                float v0 = i / (float)(count - 1);
                float v1 = (i + 1) / (float)(count - 1);

                for (int j = 0; j < radialSegments; j++)
                {
                    int jNext = (j + 1) % radialSegments;
                    float u0 = j / (float)radialSegments;
                    float u1 = (j + 1) / (float)radialSegments;

                    Vector3 p00 = rings[i][j];
                    Vector3 p10 = rings[i][jNext];
                    Vector3 p01 = rings[i + 1][j];
                    Vector3 p11 = rings[i + 1][jNext];

                    Vector3 n00 = ringNormals[i][j];
                    Vector3 n10 = ringNormals[i][jNext];
                    Vector3 n01 = ringNormals[i + 1][j];
                    Vector3 n11 = ringNormals[i + 1][jNext];
                    Vector3 faceN = (n00 + n10 + n01 + n11).normalized;

                    AddSmoothQuad(p00, p10, p11, p01, n00, n10, n11, n01, faceN,
                        new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
                }
            }
        }

        public void AddDomeZ(Vector3 baseCenter, float radius, float height, int radialSegments, int rings)
        {
            for (int r = 0; r < rings; r++)
            {
                float t0 = (r / (float)rings) * (Mathf.PI * 0.5f);
                float t1 = ((r + 1) / (float)rings) * (Mathf.PI * 0.5f);
                float rad0 = Mathf.Cos(t0) * radius;
                float rad1 = Mathf.Cos(t1) * radius;
                float z0 = baseCenter.z + Mathf.Sin(t0) * height;
                float z1 = baseCenter.z + Mathf.Sin(t1) * height;

                for (int s = 0; s < radialSegments; s++)
                {
                    float a0 = (s / (float)radialSegments) * Mathf.PI * 2f;
                    float a1 = ((s + 1) / (float)radialSegments) * Mathf.PI * 2f;
                    float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                    float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                    Vector3 p00 = new Vector3(baseCenter.x + c0 * rad0, baseCenter.y + s0 * rad0, z0);
                    Vector3 p10 = new Vector3(baseCenter.x + c1 * rad0, baseCenter.y + s1 * rad0, z0);
                    Vector3 p01 = new Vector3(baseCenter.x + c0 * rad1, baseCenter.y + s0 * rad1, z1);
                    Vector3 p11 = new Vector3(baseCenter.x + c1 * rad1, baseCenter.y + s1 * rad1, z1);

                    Vector3 n00 = new Vector3(c0 * Mathf.Cos(t0), s0 * Mathf.Cos(t0), Mathf.Sin(t0)).normalized;
                    Vector3 n10 = new Vector3(c1 * Mathf.Cos(t0), s1 * Mathf.Cos(t0), Mathf.Sin(t0)).normalized;
                    Vector3 n01 = new Vector3(c0 * Mathf.Cos(t1), s0 * Mathf.Cos(t1), Mathf.Sin(t1)).normalized;
                    Vector3 n11 = new Vector3(c1 * Mathf.Cos(t1), s1 * Mathf.Cos(t1), Mathf.Sin(t1)).normalized;
                    Vector3 faceN = (n00 + n10 + n01 + n11).normalized;

                    if (rad1 > 0.0001f)
                    {
                        AddSmoothQuad(p00, p10, p11, p01, n00, n10, n11, n01, faceN,
                            Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    }
                    else
                    {
                        AddFlatTri(p00, p10, p01, faceN, 1f);
                    }
                }
            }
        }

        private void AddVert(Vector3 p, Vector3 n, Vector3 uAxis, Vector3 vAxis, float uvScale)
        {
            Verts.Add(p);
            Norms.Add(n);
            Uvs.Add(new Vector2(Vector3.Dot(p, uAxis) * uvScale, Vector3.Dot(p, vAxis) * uvScale));
        }

        private static void ComputePlanarAxes(Vector3 n, out Vector3 uAxis, out Vector3 vAxis)
        {
            if (Mathf.Abs(n.y) > 0.9f)
            {
                uAxis = Vector3.right;
                vAxis = Vector3.forward;
            }
            else if (Mathf.Abs(n.x) > 0.9f)
            {
                uAxis = Vector3.forward;
                vAxis = Vector3.up;
            }
            else
            {
                uAxis = Vector3.right;
                vAxis = Vector3.up;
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

    private static Mesh BuildBeveledBoxMesh(string meshName, float width, float height, float depth, float bevel)
    {
        var mb = new MeshBuilder();
        float hx = width * 0.5f;
        float hy = height * 0.5f;
        float hz = depth * 0.5f;
        float b = Mathf.Min(bevel, Mathf.Min(hx, Mathf.Min(hy, hz)) * 0.4f);

        // Top inset face
        Vector3 t0 = new Vector3(-hx + b, hy, -hz + b);
        Vector3 t1 = new Vector3( hx - b, hy, -hz + b);
        Vector3 t2 = new Vector3( hx - b, hy,  hz - b);
        Vector3 t3 = new Vector3(-hx + b, hy,  hz - b);
        mb.AddFlatQuad(t3, t2, t1, t0, Vector3.up, 1.2f);

        // Upper edge ring (at y = hy - b)
        Vector3 u0 = new Vector3(-hx, hy - b, -hz);
        Vector3 u1 = new Vector3( hx, hy - b, -hz);
        Vector3 u2 = new Vector3( hx, hy - b,  hz);
        Vector3 u3 = new Vector3(-hx, hy - b,  hz);

        // Lower edge ring (at y = -hy)
        Vector3 l0 = new Vector3(-hx, -hy, -hz);
        Vector3 l1 = new Vector3( hx, -hy, -hz);
        Vector3 l2 = new Vector3( hx, -hy,  hz);
        Vector3 l3 = new Vector3(-hx, -hy,  hz);

        // Top 4 bevel slopes
        mb.AddFlatQuad(u3, u2, t2, t3, (Vector3.up + Vector3.forward).normalized, 1.2f);
        mb.AddFlatQuad(u2, u1, t1, t2, (Vector3.up + Vector3.right).normalized, 1.2f);
        mb.AddFlatQuad(u1, u0, t0, t1, (Vector3.up + Vector3.back).normalized, 1.2f);
        mb.AddFlatQuad(u0, u3, t3, t0, (Vector3.up + Vector3.left).normalized, 1.2f);

        // 4 vertical side faces
        mb.AddFlatQuad(l3, l2, u2, u3, Vector3.forward, 1.2f);
        mb.AddFlatQuad(l2, l1, u1, u2, Vector3.right, 1.2f);
        mb.AddFlatQuad(l1, l0, u0, u1, Vector3.back, 1.2f);
        mb.AddFlatQuad(l0, l3, u3, u0, Vector3.left, 1.2f);

        // Bottom face
        mb.AddFlatQuad(l0, l1, l2, l3, Vector3.down, 1.2f);

        return mb.ToMesh(meshName);
    }

    private static Mesh BuildShakerDoorMesh(string meshName, float width, float height, float thickness, float stileWidth, float recessDepth, float outerBevel)
    {
        var mb = new MeshBuilder();
        float hx = width * 0.5f;
        float hy = height * 0.5f;
        float hz = thickness * 0.5f;
        float b = outerBevel;

        // Inner recessed panel bounds
        float ix = hx - stileWidth;
        float iy = hy - stileWidth;
        float chamfer = 0.010f;
        float cx = ix - chamfer;
        float cy = iy - chamfer;
        float zFront = hz;
        float zRecess = hz - recessDepth;
        float zBack = -hz;

        // Outer beveled front perimeter points
        Vector3 fo0 = new Vector3(-hx + b, -hy + b, zFront);
        Vector3 fo1 = new Vector3( hx - b, -hy + b, zFront);
        Vector3 fo2 = new Vector3( hx - b,  hy - b, zFront);
        Vector3 fo3 = new Vector3(-hx + b,  hy - b, zFront);

        // Outer side edge ring (stepped back by outerBevel)
        Vector3 oe0 = new Vector3(-hx, -hy, zFront - b);
        Vector3 oe1 = new Vector3( hx, -hy, zFront - b);
        Vector3 oe2 = new Vector3( hx,  hy, zFront - b);
        Vector3 oe3 = new Vector3(-hx,  hy, zFront - b);

        // Back ring
        Vector3 bk0 = new Vector3(-hx, -hy, zBack);
        Vector3 bk1 = new Vector3( hx, -hy, zBack);
        Vector3 bk2 = new Vector3( hx,  hy, zBack);
        Vector3 bk3 = new Vector3(-hx,  hy, zBack);

        // Inner frame opening (on zFront)
        Vector3 fi0 = new Vector3(-ix, -iy, zFront);
        Vector3 fi1 = new Vector3( ix, -iy, zFront);
        Vector3 fi2 = new Vector3( ix,  iy, zFront);
        Vector3 fi3 = new Vector3(-ix,  iy, zFront);

        // Inner recessed panel corners (on zRecess)
        Vector3 rc0 = new Vector3(-cx, -cy, zRecess);
        Vector3 rc1 = new Vector3( cx, -cy, zRecess);
        Vector3 rc2 = new Vector3( cx,  cy, zRecess);
        Vector3 rc3 = new Vector3(-cx,  cy, zRecess);

        // 4 Front Shaker Frame Rails & Stiles
        mb.AddFlatQuad(fo0, fo1, fi1, fi0, Vector3.forward, 1.2f); // Bottom rail
        mb.AddFlatQuad(fi3, fi2, fo2, fo3, Vector3.forward, 1.2f); // Top rail
        mb.AddFlatQuad(fo0, fi0, fi3, fo3, Vector3.forward, 1.2f); // Left stile
        mb.AddFlatQuad(fi1, fo1, fo2, fi2, Vector3.forward, 1.2f); // Right stile

        // 4 Chamfered Inner Moldings stepping into the recessed panel
        mb.AddFlatQuad(fi0, fi1, rc1, rc0, (Vector3.forward + Vector3.up).normalized, 1.2f);
        mb.AddFlatQuad(rc3, rc2, fi2, fi3, (Vector3.forward + Vector3.down).normalized, 1.2f);
        mb.AddFlatQuad(fi0, rc0, rc3, fi3, (Vector3.forward + Vector3.right).normalized, 1.2f);
        mb.AddFlatQuad(rc1, fi1, fi2, rc2, (Vector3.forward + Vector3.left).normalized, 1.2f);

        // Recessed Center Panel
        mb.AddFlatQuad(rc0, rc1, rc2, rc3, Vector3.forward, 1.2f);

        // 4 Outer Front Bevels
        mb.AddFlatQuad(oe0, oe1, fo1, fo0, (Vector3.forward + Vector3.down).normalized, 1.2f);
        mb.AddFlatQuad(fo3, fo2, oe2, oe3, (Vector3.forward + Vector3.up).normalized, 1.2f);
        mb.AddFlatQuad(oe0, fo0, fo3, oe3, (Vector3.forward + Vector3.left).normalized, 1.2f);
        mb.AddFlatQuad(fo1, oe1, oe2, fo2, (Vector3.forward + Vector3.right).normalized, 1.2f);

        // 4 Outer Side Faces
        mb.AddFlatQuad(bk0, bk1, oe1, oe0, Vector3.down, 1.2f);
        mb.AddFlatQuad(oe3, oe2, bk2, bk3, Vector3.up, 1.2f);
        mb.AddFlatQuad(bk0, oe0, oe3, bk3, Vector3.left, 1.2f);
        mb.AddFlatQuad(oe1, bk1, bk2, oe2, Vector3.right, 1.2f);

        // Back Face
        mb.AddFlatQuad(bk1, bk0, bk3, bk2, Vector3.back, 1.2f);

        return mb.ToMesh(meshName);
    }

    private static Mesh BuildCurvedHandleMesh(string meshName, float height, float projection, float barRadius, float rosetteRadius)
    {
        var mb = new MeshBuilder();
        float halfH = height * 0.5f;
        float bendR = Mathf.Min(0.022f, projection * 0.5f);

        // Build smooth D-pull bar centerline from top mount -> front bar -> bottom mount
        var path = new List<Vector3>();
        path.Add(new Vector3(0f, halfH, 0.002f));
        path.Add(new Vector3(0f, halfH, projection - bendR));

        int arcSteps = 7;
        for (int i = 1; i <= arcSteps; i++)
        {
            float t = (i / (float)arcSteps) * (Mathf.PI * 0.5f);
            float y = (halfH - bendR) + Mathf.Cos(t) * bendR;
            float z = (projection - bendR) + Mathf.Sin(t) * bendR;
            path.Add(new Vector3(0f, y, z));
        }

        for (int i = 0; i <= arcSteps; i++)
        {
            float t = (i / (float)arcSteps) * (Mathf.PI * 0.5f);
            float y = (-halfH + bendR) - Mathf.Sin(t) * bendR;
            float z = (projection - bendR) + Mathf.Cos(t) * bendR;
            path.Add(new Vector3(0f, y, z));
        }

        path.Add(new Vector3(0f, -halfH, 0.002f));

        mb.AddTubeAlongPath(path, barRadius, 16);

        // Top & Bottom mounting rosettes (beveled brass discs against the door face)
        mb.AddCylinderZ(new Vector3(0f, halfH, 0f), 0.006f, rosetteRadius, rosetteRadius * 0.85f, 18, true, true);
        mb.AddCylinderZ(new Vector3(0f, -halfH, 0f), 0.006f, rosetteRadius, rosetteRadius * 0.85f, 18, true, true);

        return mb.ToMesh(meshName);
    }

    private static Mesh BuildEscutcheonPlateMesh(string meshName, float width, float height, float depth)
    {
        var mb = new MeshBuilder();
        float hw = width * 0.5f;
        float hh = height * 0.5f;
        float cornerR = hw * 0.78f;
        float straightHalfH = Mathf.Max(0.005f, hh - cornerR);
        float bevel = 0.0025f;

        // Build rounded stadium/pill perimeter points
        var outerPts = new List<Vector2>();
        var innerPts = new List<Vector2>();
        int arcSegs = 12;

        // Top semicircle (angle 0 -> PI)
        for (int i = 0; i <= arcSegs; i++)
        {
            float a = (i / (float)arcSegs) * Mathf.PI;
            float x = Mathf.Cos(a) * hw;
            float y = straightHalfH + Mathf.Sin(a) * cornerR;
            outerPts.Add(new Vector2(x, y));
            innerPts.Add(new Vector2(Mathf.Cos(a) * (hw - bevel), straightHalfH + Mathf.Sin(a) * (cornerR - bevel)));
        }

        // Bottom semicircle (angle PI -> 2*PI)
        for (int i = 0; i <= arcSegs; i++)
        {
            float a = Mathf.PI + (i / (float)arcSegs) * Mathf.PI;
            float x = Mathf.Cos(a) * hw;
            float y = -straightHalfH + Mathf.Sin(a) * cornerR;
            outerPts.Add(new Vector2(x, y));
            innerPts.Add(new Vector2(Mathf.Cos(a) * (hw - bevel), -straightHalfH + Mathf.Sin(a) * (cornerR - bevel)));
        }

        int n = outerPts.Count;
        float zMid = depth - bevel;
        Vector3 frontCenter = new Vector3(0f, 0f, depth);
        Vector3 backCenter = new Vector3(0f, 0f, 0f);

        for (int i = 0; i < n; i++)
        {
            int next = (i + 1) % n;
            Vector2 o0 = outerPts[i], o1 = outerPts[next];
            Vector2 in0 = innerPts[i], in1 = innerPts[next];

            Vector3 b0 = new Vector3(o0.x, o0.y, 0f);
            Vector3 b1 = new Vector3(o1.x, o1.y, 0f);
            Vector3 m0 = new Vector3(o0.x, o0.y, zMid);
            Vector3 m1 = new Vector3(o1.x, o1.y, zMid);
            Vector3 f0 = new Vector3(in0.x, in0.y, depth);
            Vector3 f1 = new Vector3(in1.x, in1.y, depth);

            Vector2 midDir = ((o0 + o1) * 0.5f).normalized;
            Vector3 sideN = new Vector3(midDir.x, midDir.y, 0f);
            Vector3 bevelN = (sideN + Vector3.forward).normalized;

            mb.AddFlatQuad(b0, b1, m1, m0, sideN, 4f);
            mb.AddFlatQuad(m0, m1, f1, f0, bevelN, 4f);
            mb.AddFlatTri(frontCenter, f0, f1, Vector3.forward, 4f);
            mb.AddFlatTri(backCenter, b1, b0, Vector3.back, 4f);
        }

        // Raised circular lock cylinder bezel at center
        mb.AddCylinderZ(new Vector3(0f, 0f, depth - 0.001f), 0.0065f, 0.0175f, 0.0155f, 24, false, true);

        // Two miniature decorative brass screw heads (top & bottom)
        mb.AddDomeZ(new Vector3(0f, hh - 0.014f, depth), 0.0038f, 0.0022f, 12, 4);
        mb.AddDomeZ(new Vector3(0f, -hh + 0.014f, depth), 0.0038f, 0.0022f, 12, 4);

        return mb.ToMesh(meshName);
    }

    private static Mesh BuildKeyholeSlotMesh(string meshName)
    {
        var mb = new MeshBuilder();
        // Placed right on the front face of the lock cylinder (z = 0.0128 -> 0.0136)
        float zFront = 0.0134f;
        float zBack = 0.0124f;
        float boreY = 0.0022f;
        float boreR = 0.0056f;

        // Circular upper keyhole bore
        mb.AddCylinderZ(new Vector3(0f, boreY, zBack), zFront - zBack, boreR, boreR, 20, false, true);

        // Vertical tapered keyway slot extending down below the bore
        float topW = 0.0022f;
        float botW = 0.0032f;
        float slotTopY = boreY;
        float slotBotY = boreY - 0.0135f;

        Vector3 p0 = new Vector3(-botW, slotBotY, zFront);
        Vector3 p1 = new Vector3( botW, slotBotY, zFront);
        Vector3 p2 = new Vector3( topW, slotTopY, zFront);
        Vector3 p3 = new Vector3(-topW, slotTopY, zFront);
        mb.AddFlatQuad(p0, p1, p2, p3, Vector3.forward, 8f);

        // Subtle side depth for keyway slot
        Vector3 b0 = new Vector3(-botW, slotBotY, zBack);
        Vector3 b1 = new Vector3( botW, slotBotY, zBack);
        Vector3 b2 = new Vector3( topW, slotTopY, zBack);
        Vector3 b3 = new Vector3(-topW, slotTopY, zBack);
        mb.AddFlatQuad(b0, b1, p1, p0, Vector3.down, 8f);
        mb.AddFlatQuad(b1, b2, p2, p1, Vector3.right, 8f);
        mb.AddFlatQuad(b3, b0, p0, p3, Vector3.left, 8f);

        return mb.ToMesh(meshName);
    }

    private static Mesh BuildBarrelHingeMesh(string meshName, float height, float radius)
    {
        var mb = new MeshBuilder();
        float halfH = height * 0.5f;

        // Main cylindrical barrel (centered at origin)
        mb.AddCylinderY(new Vector3(0f, -halfH, 0f), height, radius, radius, 16, true, true);

        // Decorative end caps / finials
        mb.AddCylinderY(new Vector3(0f, halfH, 0f), 0.005f, radius * 1.12f, radius * 0.72f, 16, true, true);
        mb.AddCylinderY(new Vector3(0f, -halfH - 0.005f, 0f), 0.005f, radius * 0.72f, radius * 1.12f, 16, true, true);

        // Subtle knuckle collar rings
        mb.AddCylinderY(new Vector3(0f, -0.003f, 0f), 0.006f, radius * 1.08f, radius * 1.08f, 16, true, true);

        // Mounting leaf extending back into cabinet frame
        mb.AddBox(new Vector3(0.011f, 0f, -0.006f), new Vector3(0.022f, height * 0.86f, 0.004f), 2f);

        return mb.ToMesh(meshName);
    }

    private static Mesh BuildRingCradleMesh(string meshName, float innerR, float outerR, float height, int segments)
    {
        var mb = new MeshBuilder();
        float bevel = 0.003f;

        for (int i = 0; i < segments; i++)
        {
            float a0 = (i / (float)segments) * Mathf.PI * 2f;
            float a1 = ((i + 1) / (float)segments) * Mathf.PI * 2f;
            float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
            float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

            Vector3 ib0 = new Vector3(c0 * innerR, 0f, s0 * innerR);
            Vector3 ib1 = new Vector3(c1 * innerR, 0f, s1 * innerR);
            Vector3 ob0 = new Vector3(c0 * outerR, 0f, s0 * outerR);
            Vector3 ob1 = new Vector3(c1 * outerR, 0f, s1 * outerR);

            Vector3 it0 = new Vector3(c0 * (innerR + bevel), height, s0 * (innerR + bevel));
            Vector3 it1 = new Vector3(c1 * (innerR + bevel), height, s1 * (innerR + bevel));
            Vector3 ot0 = new Vector3(c0 * (outerR - bevel), height, s0 * (outerR - bevel));
            Vector3 ot1 = new Vector3(c1 * (outerR - bevel), height, s1 * (outerR - bevel));

            Vector3 outDir = new Vector3((c0 + c1) * 0.5f, 0f, (s0 + s1) * 0.5f).normalized;

            mb.AddFlatQuad(ob0, ob1, ot1, ot0, (outDir + Vector3.up * 0.15f).normalized, 2f);
            mb.AddFlatQuad(ib1, ib0, it0, it1, (-outDir + Vector3.up * 0.25f).normalized, 2f);
            mb.AddFlatQuad(it0, it1, ot1, ot0, Vector3.up, 2f);
            mb.AddFlatQuad(ob1, ob0, ib0, ib1, Vector3.down, 2f);
        }

        return mb.ToMesh(meshName);
    }

    private static Mesh BuildTaperedLegMesh(string meshName, float height, float topRadius, float bottomRadius, int segments)
    {
        var mb = new MeshBuilder();
        // Origin at bottom of leg (y = 0) to top (y = height)
        // Leveling foot pad
        mb.AddCylinderY(new Vector3(0f, 0f, 0f), 0.008f, bottomRadius * 1.25f, bottomRadius * 1.15f, segments, true, true);
        // Main tapered leg shaft
        mb.AddCylinderY(new Vector3(0f, 0.008f, 0f), height - 0.016f, bottomRadius, topRadius, segments, false, false);
        // Top mounting flange
        mb.AddCylinderY(new Vector3(0f, height - 0.008f, 0f), 0.008f, topRadius * 1.35f, topRadius * 1.35f, segments, true, true);

        return mb.ToMesh(meshName);
    }
}
