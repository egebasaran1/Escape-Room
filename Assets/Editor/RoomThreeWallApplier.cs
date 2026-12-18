using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Imports the custom weathered/dilapidated Room Three wall PBR textures (Albedo, Strong Normal,
/// Metallic/Smoothness Mask, AO), builds M_RoomThree_Wall.mat (URP Lit), generates seamless
/// world-space UV wall meshes so textures never stretch across corridors of varying lengths,
/// and applies them to all walls under RoomThree_Greybox/Walls in RoomThree.unity.
/// </summary>
[InitializeOnLoad]
public static class RoomThreeWallApplier
{
    private const string ScenePath = "Assets/Scenes/RoomThree.unity";
    private const string RootFolder = "Assets/Materials/RoomThreeWall";
    private const string TexturesFolder = RootFolder + "/Textures";
    private const string MaterialPath = RootFolder + "/M_RoomThree_Wall.mat";
    private const string MeshContainerPath = RootFolder + "/RoomThree_WallMeshes.asset";

    private const string AlbedoPath = TexturesFolder + "/T_RoomThree_Wall_Albedo.png";
    private const string NormalPath = TexturesFolder + "/T_RoomThree_Wall_Normal.png";
    private const string MaskPath = TexturesFolder + "/T_RoomThree_Wall_Mask.png";
    private const string AoPath = TexturesFolder + "/T_RoomThree_Wall_AO.png";

    private const string GreyboxRootName = "RoomThree_Greybox";
    private const float TileSizeMeters = 3.6f; // Matches exact 3.6m floor-to-ceiling wall height

    static RoomThreeWallApplier()
    {
        EditorApplication.delayCall += TryAutoApplyOnce;
    }

    private static void TryAutoApplyOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null)
            return;

        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), AlbedoPath)))
            return;

        Scene active = EditorSceneManager.GetActiveScene();
        bool isRoomThreeOpen = string.Equals(active.path, ScenePath, StringComparison.OrdinalIgnoreCase);

        if (!isRoomThreeOpen && active.isDirty)
        {
            Debug.Log("[RoomThreeWallApplier] Another scene has unsaved changes. Save it and click 'Tools/EscapeRoom/Apply RoomThree Wall Material'.");
            return;
        }

        Debug.Log("[RoomThreeWallApplier] First-time auto-apply triggered for RoomThree dilapidated wall material.");
        ApplyToRoomThreeInternal(promptIfOtherSceneDirty: false);
    }

    [MenuItem("Tools/EscapeRoom/Apply RoomThree Wall Material")]
    public static void ApplyToRoomThree()
    {
        ApplyToRoomThreeInternal(promptIfOtherSceneDirty: true);
    }

    /// <summary>
    /// Can also be invoked directly by RoomThreeGreyboxBuilder after rebuilding walls.
    /// </summary>
    public static void ApplyToOpenRoomThreeScene(Scene scene)
    {
        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), AlbedoPath)))
            return;

        Material wallMat = CreateOrUpdateWallMaterial();
        ApplyMaterialAndWorldUVsToWalls(scene, wallMat);
    }

    private static void ApplyToRoomThreeInternal(bool promptIfOtherSceneDirty)
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        bool isRoomThreeOpen = string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase);

        if (!isRoomThreeOpen)
        {
            if (promptIfOtherSceneDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        if (!scene.IsValid())
            throw new FileNotFoundException("Could not open scene at " + ScenePath);

        Material wallMat = CreateOrUpdateWallMaterial();
        int updatedCount = ApplyMaterialAndWorldUVsToWalls(scene, wallMat);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
            throw new IOException("Failed to save scene: " + ScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[RoomThreeWallApplier] Applied weathered dilapidated URP material + world-space UVs to {updatedCount} walls in RoomThree.unity.");
    }

    private static Material CreateOrUpdateWallMaterial()
    {
        EnsureFolders();

        Texture2D albedo = ConfigureAndLoadTexture(AlbedoPath, isNormal: false, isSrgb: true, highQualityNoBlockyAlpha: false);
        Texture2D normal = ConfigureAndLoadTexture(NormalPath, isNormal: true, isSrgb: false, highQualityNoBlockyAlpha: false);
        Texture2D mask = ConfigureAndLoadTexture(MaskPath, isNormal: false, isSrgb: false, highQualityNoBlockyAlpha: true);
        Texture2D ao = ConfigureAndLoadTexture(AoPath, isNormal: false, isSrgb: false, highQualityNoBlockyAlpha: false);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            urpLit = Shader.Find("Standard");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        bool isNew = mat == null;
        if (isNew)
            mat = new Material(urpLit);
        else
            mat.shader = urpLit;

        mat.name = Path.GetFileNameWithoutExtension(MaterialPath);

        mat.SetFloat("_Surface", 0f);      // Opaque
        mat.SetFloat("_WorkflowMode", 1f); // Metallic
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetTexture("_BaseMap", albedo);
        mat.SetTextureScale("_BaseMap", Vector2.one);
        mat.SetTextureOffset("_BaseMap", Vector2.zero);

        // Strong normal map relief for grazing VR flashlight beams
        if (normal != null)
        {
            mat.SetTexture("_BumpMap", normal);
            mat.SetTextureScale("_BumpMap", Vector2.one);
            mat.SetFloat("_BumpScale", 1.65f);
            mat.EnableKeyword("_NORMALMAP");
        }

        // Metallic (R=0) + Smoothness (A=dry matte vs damp sheen)
        if (mask != null)
        {
            mat.SetTexture("_MetallicGlossMap", mask);
            mat.SetTextureScale("_MetallicGlossMap", Vector2.one);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 1.0f); // Multiplies mask alpha
            mat.SetFloat("_SmoothnessTextureChannel", 0f); // Metallic Alpha
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        else
        {
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.16f);
        }

        // Crevice / crack / broken-plaster Ambient Occlusion
        if (ao != null)
        {
            mat.SetTexture("_OcclusionMap", ao);
            mat.SetTextureScale("_OcclusionMap", Vector2.one);
            mat.SetFloat("_OcclusionStrength", 0.85f);
            mat.EnableKeyword("_OCCLUSIONMAP");
        }

        mat.SetFloat("_SpecularHighlights", 1f);
        mat.SetFloat("_EnvironmentReflections", 1f);

        if (isNew)
            AssetDatabase.CreateAsset(mat, MaterialPath);
        else
            EditorUtility.SetDirty(mat);

        return mat;
    }

    private static Texture2D ConfigureAndLoadTexture(string assetPath, bool isNormal, bool isSrgb, bool highQualityNoBlockyAlpha)
    {
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = isSrgb;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.textureCompression = highQualityNoBlockyAlpha
                ? TextureImporterCompression.CompressedHQ
                : TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static int ApplyMaterialAndWorldUVsToWalls(Scene scene, Material wallMat)
    {
        Transform wallsParent = null;
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (rootGo.name == GreyboxRootName)
            {
                wallsParent = rootGo.transform.Find("Walls");
                break;
            }
        }

        if (wallsParent == null)
        {
            Debug.LogWarning("[RoomThreeWallApplier] Could not find RoomThree_Greybox/Walls in RoomThree.unity.");
            return 0;
        }

        // Recreate clean serialized container asset holding all world-UV wall meshes
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(MeshContainerPath) != null)
            AssetDatabase.DeleteAsset(MeshContainerPath);

        Mesh rootContainerMesh = null;
        int count = 0;

        for (int i = 0; i < wallsParent.childCount; i++)
        {
            Transform wall = wallsParent.GetChild(i);
            MeshFilter mf = wall.GetComponent<MeshFilter>();
            MeshRenderer mr = wall.GetComponent<MeshRenderer>();
            if (mf == null || mr == null)
                continue;

            Mesh wallMesh = BuildWorldUVBoxMesh(wall.name + "_Mesh", wall.position, wall.lossyScale, TileSizeMeters);

            if (rootContainerMesh == null)
            {
                rootContainerMesh = wallMesh;
                AssetDatabase.CreateAsset(rootContainerMesh, MeshContainerPath);
            }
            else
            {
                AssetDatabase.AddObjectToAsset(wallMesh, rootContainerMesh);
            }

            mf.sharedMesh = wallMesh;
            mr.sharedMaterial = wallMat;
            EditorUtility.SetDirty(mf);
            EditorUtility.SetDirty(mr);
            count++;
        }

        AssetDatabase.SaveAssets();
        return count;
    }

    /// <summary>
    /// Creates a unit-sized [-0.5..0.5] box mesh whose UVs are pre-scaled and offset in world space
    /// so every wall (from 1.4m door headers to 16.7m corridors) displays crisp 1:1 textures with
    /// zero stretching, aligned floor-to-ceiling height, and accurate tangent-space normals.
    /// </summary>
    private static Mesh BuildWorldUVBoxMesh(string meshName, Vector3 worldPos, Vector3 worldScale, float tileMeters)
    {
        float invTile = 1.0f / tileMeters;
        float xMin = (worldPos.x - worldScale.x * 0.5f) * invTile;
        float xMax = (worldPos.x + worldScale.x * 0.5f) * invTile;
        float yMin = (worldPos.y - worldScale.y * 0.5f) * invTile;
        float yMax = (worldPos.y + worldScale.y * 0.5f) * invTile;
        float zMin = (worldPos.z - worldScale.z * 0.5f) * invTile;
        float zMax = (worldPos.z + worldScale.z * 0.5f) * invTile;

        Vector3[] vertices = new Vector3[24];
        Vector3[] normals = new Vector3[24];
        Vector2[] uvs = new Vector2[24];
        int[] triangles = new int[36];

        // Face 0: -Z (South-facing exterior/interior, outward normal (0, 0, -1))
        SetQuad(0, vertices, normals, uvs, triangles,
            new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f,  0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f, -0.5f), new Vector3( 0.5f, -0.5f, -0.5f),
            Vector3.back,
            new Vector2(xMin, yMin), new Vector2(xMin, yMax),
            new Vector2(xMax, yMax), new Vector2(xMax, yMin));

        // Face 1: +Z (North-facing, outward normal (0, 0, +1))
        SetQuad(1, vertices, normals, uvs, triangles,
            new Vector3( 0.5f, -0.5f,  0.5f), new Vector3( 0.5f,  0.5f,  0.5f),
            new Vector3(-0.5f,  0.5f,  0.5f), new Vector3(-0.5f, -0.5f,  0.5f),
            Vector3.forward,
            new Vector2(-xMax, yMin), new Vector2(-xMax, yMax),
            new Vector2(-xMin, yMax), new Vector2(-xMin, yMin));

        // Face 2: -X (West-facing, outward normal (-1, 0, 0))
        SetQuad(2, vertices, normals, uvs, triangles,
            new Vector3(-0.5f, -0.5f,  0.5f), new Vector3(-0.5f,  0.5f,  0.5f),
            new Vector3(-0.5f,  0.5f, -0.5f), new Vector3(-0.5f, -0.5f, -0.5f),
            Vector3.left,
            new Vector2(-zMax, yMin), new Vector2(-zMax, yMax),
            new Vector2(-zMin, yMax), new Vector2(-zMin, yMin));

        // Face 3: +X (East-facing, outward normal (+1, 0, 0))
        SetQuad(3, vertices, normals, uvs, triangles,
            new Vector3( 0.5f, -0.5f, -0.5f), new Vector3( 0.5f,  0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f,  0.5f), new Vector3( 0.5f, -0.5f,  0.5f),
            Vector3.right,
            new Vector2(zMin, yMin), new Vector2(zMin, yMax),
            new Vector2(zMax, yMax), new Vector2(zMax, yMin));

        // Face 4: +Y (Top, outward normal (0, +1, 0))
        SetQuad(4, vertices, normals, uvs, triangles,
            new Vector3(-0.5f,  0.5f, -0.5f), new Vector3(-0.5f,  0.5f,  0.5f),
            new Vector3( 0.5f,  0.5f,  0.5f), new Vector3( 0.5f,  0.5f, -0.5f),
            Vector3.up,
            new Vector2(xMin, zMin), new Vector2(xMin, zMax),
            new Vector2(xMax, zMax), new Vector2(xMax, zMin));

        // Face 5: -Y (Bottom, outward normal (0, -1, 0))
        SetQuad(5, vertices, normals, uvs, triangles,
            new Vector3(-0.5f, -0.5f,  0.5f), new Vector3(-0.5f, -0.5f, -0.5f),
            new Vector3( 0.5f, -0.5f, -0.5f), new Vector3( 0.5f, -0.5f,  0.5f),
            Vector3.down,
            new Vector2(xMin, -zMax), new Vector2(xMin, -zMin),
            new Vector2(xMax, -zMin), new Vector2(xMax, -zMax));

        Mesh mesh = new Mesh
        {
            name = meshName,
            vertices = vertices,
            normals = normals,
            uv = uvs,
            triangles = triangles
        };

        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void SetQuad(
        int faceIndex,
        Vector3[] verts,
        Vector3[] norms,
        Vector2[] uvs,
        int[] tris,
        Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
        Vector3 normal,
        Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
    {
        int vBase = faceIndex * 4;
        int tBase = faceIndex * 6;

        verts[vBase + 0] = v0;
        verts[vBase + 1] = v1;
        verts[vBase + 2] = v2;
        verts[vBase + 3] = v3;

        norms[vBase + 0] = normal;
        norms[vBase + 1] = normal;
        norms[vBase + 2] = normal;
        norms[vBase + 3] = normal;

        uvs[vBase + 0] = uv0;
        uvs[vBase + 1] = uv1;
        uvs[vBase + 2] = uv2;
        uvs[vBase + 3] = uv3;

        tris[tBase + 0] = vBase + 0;
        tris[tBase + 1] = vBase + 1;
        tris[tBase + 2] = vBase + 2;
        tris[tBase + 3] = vBase + 0;
        tris[tBase + 4] = vBase + 2;
        tris[tBase + 5] = vBase + 3;
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(RootFolder))
            AssetDatabase.CreateFolder("Assets/Materials", "RoomThreeWall");
        if (!AssetDatabase.IsValidFolder(TexturesFolder))
            AssetDatabase.CreateFolder(RootFolder, "Textures");
    }
}
