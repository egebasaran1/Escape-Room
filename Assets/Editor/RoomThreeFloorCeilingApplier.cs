using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Imports the custom Room Three Floor (cracked damp concrete slabs) and Ceiling (dark formwork
/// weathered concrete) PBR textures, builds URP Lit materials with strong normals & damp smoothness
/// contrast, generates seamless world-space UV meshes so tiles align cleanly across all corridors
/// and rooms without stretching, and applies them in RoomThree.unity.
/// </summary>
[InitializeOnLoad]
public static class RoomThreeFloorCeilingApplier
{
    private const string ScenePath = "Assets/Scenes/RoomThree.unity";
    private const string GreyboxRootName = "RoomThree_Greybox";

    private const string FloorFolder = "Assets/Materials/RoomThreeFloor";
    private const string FloorTexturesFolder = FloorFolder + "/Textures";
    private const string FloorMaterialPath = FloorFolder + "/M_RoomThree_Floor.mat";
    private const string FloorMeshContainerPath = FloorFolder + "/RoomThree_FloorMeshes.asset";
    private const float FloorTileMeters = 3.2f; // 2x2 concrete slabs -> 1.6m x 1.6m per slab

    private const string CeilingFolder = "Assets/Materials/RoomThreeCeiling";
    private const string CeilingTexturesFolder = CeilingFolder + "/Textures";
    private const string CeilingMaterialPath = CeilingFolder + "/M_RoomThree_Ceiling.mat";
    private const string CeilingMeshContainerPath = CeilingFolder + "/RoomThree_CeilingMeshes.asset";
    private const float CeilingTileMeters = 3.6f;

    static RoomThreeFloorCeilingApplier()
    {
        EditorApplication.delayCall += TryAutoApplyOnce;
    }

    private static void TryAutoApplyOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        bool floorReady = AssetDatabase.LoadAssetAtPath<Material>(FloorMaterialPath) != null;
        bool ceilingReady = AssetDatabase.LoadAssetAtPath<Material>(CeilingMaterialPath) != null;
        if (floorReady && ceilingReady)
            return;

        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), FloorTexturesFolder + "/T_RoomThree_Floor_Albedo.png")))
            return;

        Scene active = EditorSceneManager.GetActiveScene();
        bool isRoomThreeOpen = string.Equals(active.path, ScenePath, StringComparison.OrdinalIgnoreCase);

        if (!isRoomThreeOpen && active.isDirty)
        {
            Debug.Log("[RoomThreeFloorCeilingApplier] Another scene has unsaved changes. Save it and click 'Tools/EscapeRoom/Apply RoomThree Floor & Ceiling Materials'.");
            return;
        }

        Debug.Log("[RoomThreeFloorCeilingApplier] First-time auto-apply triggered for RoomThree Floor & Ceiling materials.");
        ApplyInternal(promptIfOtherSceneDirty: false);
    }

    [MenuItem("Tools/EscapeRoom/Apply RoomThree Floor & Ceiling Materials")]
    public static void ApplyToRoomThree()
    {
        ApplyInternal(promptIfOtherSceneDirty: true);
    }

    /// <summary>
    /// Can be called directly by RoomThreeGreyboxBuilder after rebuilding floors & ceilings.
    /// </summary>
    public static void ApplyToOpenRoomThreeScene(Scene scene)
    {
        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), FloorTexturesFolder + "/T_RoomThree_Floor_Albedo.png")))
            return;

        Material floorMat = CreateOrUpdateSurfaceMaterial(
            FloorFolder, FloorTexturesFolder, FloorMaterialPath, "T_RoomThree_Floor", bumpScale: 1.55f, occlusionStrength: 0.85f);

        Material ceilingMat = CreateOrUpdateSurfaceMaterial(
            CeilingFolder, CeilingTexturesFolder, CeilingMaterialPath, "T_RoomThree_Ceiling", bumpScale: 1.45f, occlusionStrength: 0.85f);

        ApplyToGroup(scene, "Floors", floorMat, FloorMeshContainerPath, FloorTileMeters);
        ApplyToGroup(scene, "Ceiling", ceilingMat, CeilingMeshContainerPath, CeilingTileMeters);
    }

    private static void ApplyInternal(bool promptIfOtherSceneDirty)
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

        Material floorMat = CreateOrUpdateSurfaceMaterial(
            FloorFolder, FloorTexturesFolder, FloorMaterialPath, "T_RoomThree_Floor", bumpScale: 1.55f, occlusionStrength: 0.85f);

        Material ceilingMat = CreateOrUpdateSurfaceMaterial(
            CeilingFolder, CeilingTexturesFolder, CeilingMaterialPath, "T_RoomThree_Ceiling", bumpScale: 1.45f, occlusionStrength: 0.85f);

        int floorCount = ApplyToGroup(scene, "Floors", floorMat, FloorMeshContainerPath, FloorTileMeters);
        int ceilingCount = ApplyToGroup(scene, "Ceiling", ceilingMat, CeilingMeshContainerPath, CeilingTileMeters);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
            throw new IOException("Failed to save scene: " + ScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[RoomThreeFloorCeilingApplier] Applied PBR Floor ({floorCount} slabs) and Ceiling ({ceilingCount} slabs) materials with world-space UVs in RoomThree.unity.");
    }

    private static Material CreateOrUpdateSurfaceMaterial(
        string folder,
        string texturesFolder,
        string materialPath,
        string texturePrefix,
        float bumpScale,
        float occlusionStrength)
    {
        EnsureFolderPath(folder);
        EnsureFolderPath(texturesFolder);

        Texture2D albedo = ConfigureAndLoadTexture(texturesFolder + "/" + texturePrefix + "_Albedo.png", isNormal: false, isSrgb: true, highQuality: false);
        Texture2D normal = ConfigureAndLoadTexture(texturesFolder + "/" + texturePrefix + "_Normal.png", isNormal: true, isSrgb: false, highQuality: false);
        Texture2D mask   = ConfigureAndLoadTexture(texturesFolder + "/" + texturePrefix + "_Mask.png",   isNormal: false, isSrgb: false, highQuality: true);
        Texture2D ao     = ConfigureAndLoadTexture(texturesFolder + "/" + texturePrefix + "_AO.png",     isNormal: false, isSrgb: false, highQuality: false);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            urpLit = Shader.Find("Standard");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        bool isNew = mat == null;
        if (isNew)
            mat = new Material(urpLit);
        else
            mat.shader = urpLit;

        mat.name = Path.GetFileNameWithoutExtension(materialPath);

        mat.SetFloat("_Surface", 0f);
        mat.SetFloat("_WorkflowMode", 1f);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetTexture("_BaseMap", albedo);
        mat.SetTextureScale("_BaseMap", Vector2.one);
        mat.SetTextureOffset("_BaseMap", Vector2.zero);

        if (normal != null)
        {
            mat.SetTexture("_BumpMap", normal);
            mat.SetTextureScale("_BumpMap", Vector2.one);
            mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
        }

        if (mask != null)
        {
            mat.SetTexture("_MetallicGlossMap", mask);
            mat.SetTextureScale("_MetallicGlossMap", Vector2.one);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 1.0f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }

        if (ao != null)
        {
            mat.SetTexture("_OcclusionMap", ao);
            mat.SetTextureScale("_OcclusionMap", Vector2.one);
            mat.SetFloat("_OcclusionStrength", occlusionStrength);
            mat.EnableKeyword("_OCCLUSIONMAP");
        }

        mat.SetFloat("_SpecularHighlights", 1f);
        mat.SetFloat("_EnvironmentReflections", 1f);

        if (isNew)
            AssetDatabase.CreateAsset(mat, materialPath);
        else
            EditorUtility.SetDirty(mat);

        return mat;
    }

    private static Texture2D ConfigureAndLoadTexture(string assetPath, bool isNormal, bool isSrgb, bool highQuality)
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
            importer.textureCompression = highQuality
                ? TextureImporterCompression.CompressedHQ
                : TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static int ApplyToGroup(Scene scene, string groupName, Material mat, string meshContainerPath, float tileMeters)
    {
        Transform groupParent = null;
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (rootGo.name == GreyboxRootName)
            {
                groupParent = rootGo.transform.Find(groupName);
                break;
            }
        }

        if (groupParent == null)
        {
            Debug.LogWarning($"[RoomThreeFloorCeilingApplier] Could not find {GreyboxRootName}/{groupName} in RoomThree.unity.");
            return 0;
        }

        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(meshContainerPath) != null)
            AssetDatabase.DeleteAsset(meshContainerPath);

        Mesh containerRoot = null;
        int count = 0;

        for (int i = 0; i < groupParent.childCount; i++)
        {
            Transform slab = groupParent.GetChild(i);
            MeshFilter mf = slab.GetComponent<MeshFilter>();
            MeshRenderer mr = slab.GetComponent<MeshRenderer>();
            if (mf == null || mr == null)
                continue;

            Mesh mesh = BuildWorldUVBoxMesh(slab.name + "_Mesh", slab.position, slab.lossyScale, tileMeters);

            if (containerRoot == null)
            {
                containerRoot = mesh;
                AssetDatabase.CreateAsset(containerRoot, meshContainerPath);
            }
            else
            {
                AssetDatabase.AddObjectToAsset(mesh, containerRoot);
            }

            mf.sharedMesh = mesh;
            mr.sharedMaterial = mat;
            EditorUtility.SetDirty(mf);
            EditorUtility.SetDirty(mr);
            count++;
        }

        AssetDatabase.SaveAssets();
        return count;
    }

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

        // -Z
        SetQuad(0, vertices, normals, uvs, triangles,
            new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f,  0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f, -0.5f), new Vector3( 0.5f, -0.5f, -0.5f),
            Vector3.back,
            new Vector2(xMin, yMin), new Vector2(xMin, yMax),
            new Vector2(xMax, yMax), new Vector2(xMax, yMin));

        // +Z
        SetQuad(1, vertices, normals, uvs, triangles,
            new Vector3( 0.5f, -0.5f,  0.5f), new Vector3( 0.5f,  0.5f,  0.5f),
            new Vector3(-0.5f,  0.5f,  0.5f), new Vector3(-0.5f, -0.5f,  0.5f),
            Vector3.forward,
            new Vector2(-xMax, yMin), new Vector2(-xMax, yMax),
            new Vector2(-xMin, yMax), new Vector2(-xMin, yMin));

        // -X
        SetQuad(2, vertices, normals, uvs, triangles,
            new Vector3(-0.5f, -0.5f,  0.5f), new Vector3(-0.5f,  0.5f,  0.5f),
            new Vector3(-0.5f,  0.5f, -0.5f), new Vector3(-0.5f, -0.5f, -0.5f),
            Vector3.left,
            new Vector2(-zMax, yMin), new Vector2(-zMax, yMax),
            new Vector2(-zMin, yMax), new Vector2(-zMin, yMin));

        // +X
        SetQuad(3, vertices, normals, uvs, triangles,
            new Vector3( 0.5f, -0.5f, -0.5f), new Vector3( 0.5f,  0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f,  0.5f), new Vector3( 0.5f, -0.5f,  0.5f),
            Vector3.right,
            new Vector2(zMin, yMin), new Vector2(zMin, yMax),
            new Vector2(zMax, yMax), new Vector2(zMax, yMin));

        // +Y (Floor top face — continuous world XZ grid!)
        SetQuad(4, vertices, normals, uvs, triangles,
            new Vector3(-0.5f,  0.5f, -0.5f), new Vector3(-0.5f,  0.5f,  0.5f),
            new Vector3( 0.5f,  0.5f,  0.5f), new Vector3( 0.5f,  0.5f, -0.5f),
            Vector3.up,
            new Vector2(xMin, zMin), new Vector2(xMin, zMax),
            new Vector2(xMax, zMax), new Vector2(xMax, zMin));

        // -Y (Ceiling bottom face — continuous world XZ grid!)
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

        verts[vBase + 0] = v0; verts[vBase + 1] = v1; verts[vBase + 2] = v2; verts[vBase + 3] = v3;
        norms[vBase + 0] = normal; norms[vBase + 1] = normal; norms[vBase + 2] = normal; norms[vBase + 3] = normal;
        uvs[vBase + 0] = uv0; uvs[vBase + 1] = uv1; uvs[vBase + 2] = uv2; uvs[vBase + 3] = uv3;

        tris[tBase + 0] = vBase + 0; tris[tBase + 1] = vBase + 1; tris[tBase + 2] = vBase + 2;
        tris[tBase + 3] = vBase + 0; tris[tBase + 4] = vBase + 2; tris[tBase + 5] = vBase + 3;
    }

    private static void EnsureFolderPath(string folderPath)
    {
        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
