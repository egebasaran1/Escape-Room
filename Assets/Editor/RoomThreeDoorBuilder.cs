using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Imports the weathered steel exit door PBR textures, builds URP door/frame/hardware materials,
/// and upgrades RoomThree_Greybox/ExitDoor_Root from a sliding greybox cube into a detailed
/// hinged steel bunker door with interior/exterior lever handles and VR grab-handle opening
/// (HingedExitDoorController + XRGrabInteractable).
/// </summary>
[InitializeOnLoad]
public static class RoomThreeDoorBuilder
{
    private const string ScenePath = "Assets/Scenes/RoomThree.unity";
    private const string GreyboxRootName = "RoomThree_Greybox";
    private const string ExitDoorRootName = "ExitDoor_Root";

    private const string RootFolder = "Assets/Materials/RoomThreeDoor";
    private const string TexturesFolder = RootFolder + "/Textures";
    private const string DoorMatPath = RootFolder + "/M_RoomThree_Door.mat";
    private const string FrameMatPath = RootFolder + "/M_RoomThree_DoorFrame.mat";
    private const string HardwareMatPath = RootFolder + "/M_RoomThree_DoorHardware.mat";
    private const string DoorMeshPath = RootFolder + "/RoomThree_DoorLeafMesh.asset";
    private const string UnlockClipPath = "Assets/Audio/cabinet_unlock.wav";

    // Opening in EastRoom east wall: X = 21.2..21.5, Z = 3.5..5.1 (width 1.6m), Y = 0.0..2.6
    private const float WallInnerX = 21.2f;
    private const float WallOuterX = 21.5f;
    private const float DoorZMin = 3.5f;
    private const float DoorZMax = 5.1f;
    private const float OpeningHeight = 2.6f;
    private const float FrameThickness = 0.08f;

    static RoomThreeDoorBuilder()
    {
        EditorApplication.delayCall += TryAutoBuildOnce;
    }

    private static void TryAutoBuildOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (AssetDatabase.LoadAssetAtPath<Material>(DoorMatPath) != null)
            return;

        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), TexturesFolder + "/T_RoomThree_Door_Albedo.png")))
            return;

        Scene active = EditorSceneManager.GetActiveScene();
        bool isRoomThreeOpen = string.Equals(active.path, ScenePath, StringComparison.OrdinalIgnoreCase);

        if (!isRoomThreeOpen && active.isDirty)
        {
            Debug.Log("[RoomThreeDoorBuilder] Another scene has unsaved changes. Save it and click 'Tools/EscapeRoom/Build RoomThree Hinged Exit Door'.");
            return;
        }

        Debug.Log("[RoomThreeDoorBuilder] First-time auto-build triggered for RoomThree hinged exit door.");
        BuildDoorInternal(promptIfOtherSceneDirty: false);
    }

    [MenuItem("Tools/EscapeRoom/Build RoomThree Hinged Exit Door")]
    public static void BuildHingedExitDoor()
    {
        BuildDoorInternal(promptIfOtherSceneDirty: true);
    }

    /// <summary>
    /// Can be called directly by RoomThreeGreyboxBuilder when rebuilding RoomThree.
    /// </summary>
    public static void BuildIntoOpenScene(Scene scene)
    {
        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), TexturesFolder + "/T_RoomThree_Door_Albedo.png")))
            return;

        DoorMaterials mats = CreateOrUpdateMaterials();
        Mesh leafMesh = CreateOrUpdateDoorLeafMesh();
        RebuildExitDoorHierarchy(scene, mats, leafMesh);
    }

    private static void BuildDoorInternal(bool promptIfOtherSceneDirty)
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

        DoorMaterials mats = CreateOrUpdateMaterials();
        Mesh leafMesh = CreateOrUpdateDoorLeafMesh();
        GameObject exitDoorRoot = RebuildExitDoorHierarchy(scene, mats, leafMesh);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
            throw new IOException("Failed to save scene: " + ScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (exitDoorRoot != null)
            Selection.activeGameObject = exitDoorRoot;

        Debug.Log("[RoomThreeDoorBuilder] Built weathered hinged steel ExitDoor with VR grab handle in RoomThree.unity.");
    }

    private struct DoorMaterials
    {
        public Material Door;
        public Material Frame;
        public Material Hardware;
    }

    private static DoorMaterials CreateOrUpdateMaterials()
    {
        EnsureFolderPath(RootFolder);
        EnsureFolderPath(TexturesFolder);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            urpLit = Shader.Find("Standard");

        Texture2D albedo = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_Door_Albedo.png", isNormal: false, isSrgb: true, highQuality: false);
        Texture2D normal = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_Door_Normal.png", isNormal: true, isSrgb: false, highQuality: false);
        Texture2D mask   = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_Door_Mask.png",   isNormal: false, isSrgb: false, highQuality: true);
        Texture2D ao     = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_Door_AO.png",     isNormal: false, isSrgb: false, highQuality: false);

        Material doorMat = LoadOrCreateMaterial(DoorMatPath, urpLit);
        doorMat.SetFloat("_Surface", 0f);
        doorMat.SetFloat("_WorkflowMode", 1f);
        doorMat.SetColor("_BaseColor", Color.white);
        doorMat.SetColor("_Color", Color.white);
        doorMat.SetTexture("_BaseMap", albedo);
        doorMat.SetTextureScale("_BaseMap", Vector2.one);
        doorMat.SetTextureOffset("_BaseMap", Vector2.zero);

        if (normal != null)
        {
            doorMat.SetTexture("_BumpMap", normal);
            doorMat.SetTextureScale("_BumpMap", Vector2.one);
            doorMat.SetFloat("_BumpScale", 1.55f);
            doorMat.EnableKeyword("_NORMALMAP");
        }

        if (mask != null)
        {
            doorMat.SetTexture("_MetallicGlossMap", mask);
            doorMat.SetTextureScale("_MetallicGlossMap", Vector2.one);
            doorMat.SetFloat("_Metallic", 1.0f);
            doorMat.SetFloat("_Smoothness", 1.0f);
            doorMat.SetFloat("_SmoothnessTextureChannel", 0f);
            doorMat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }

        if (ao != null)
        {
            doorMat.SetTexture("_OcclusionMap", ao);
            doorMat.SetTextureScale("_OcclusionMap", Vector2.one);
            doorMat.SetFloat("_OcclusionStrength", 0.85f);
            doorMat.EnableKeyword("_OCCLUSIONMAP");
        }

        doorMat.SetFloat("_SpecularHighlights", 1f);
        doorMat.SetFloat("_EnvironmentReflections", 1f);
        EditorUtility.SetDirty(doorMat);

        // Dark weathered iron door frame
        Material frameMat = LoadOrCreateMaterial(FrameMatPath, urpLit);
        frameMat.SetFloat("_Surface", 0f);
        frameMat.SetFloat("_WorkflowMode", 1f);
        frameMat.SetColor("_BaseColor", new Color(0.14f, 0.16f, 0.17f, 1f));
        frameMat.SetColor("_Color", new Color(0.14f, 0.16f, 0.17f, 1f));
        frameMat.SetFloat("_Metallic", 0.72f);
        frameMat.SetFloat("_Smoothness", 0.34f);
        EditorUtility.SetDirty(frameMat);

        // Worn brushed gunmetal/aged-brass hardware (handles, backplates, hinges) — glints clearly in flashlight
        Material hardwareMat = LoadOrCreateMaterial(HardwareMatPath, urpLit);
        hardwareMat.SetFloat("_Surface", 0f);
        hardwareMat.SetFloat("_WorkflowMode", 1f);
        hardwareMat.SetColor("_BaseColor", new Color(0.56f, 0.54f, 0.48f, 1f));
        hardwareMat.SetColor("_Color", new Color(0.56f, 0.54f, 0.48f, 1f));
        hardwareMat.SetFloat("_Metallic", 0.88f);
        hardwareMat.SetFloat("_Smoothness", 0.58f);
        EditorUtility.SetDirty(hardwareMat);

        return new DoorMaterials { Door = doorMat, Frame = frameMat, Hardware = hardwareMat };
    }

    private static Material LoadOrCreateMaterial(string path, Shader shader)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
            mat.name = Path.GetFileNameWithoutExtension(path);
        }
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
            importer.wrapMode = TextureWrapMode.Clamp;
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

    private static GameObject RebuildExitDoorHierarchy(Scene scene, DoorMaterials mats, Mesh leafMesh)
    {
        Transform greyboxRoot = null;
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (rootGo.name == GreyboxRootName)
            {
                greyboxRoot = rootGo.transform;
                break;
            }
        }

        if (greyboxRoot == null)
        {
            Debug.LogWarning("[RoomThreeDoorBuilder] RoomThree_Greybox not found in RoomThree.unity.");
            return null;
        }

        Transform oldDoor = greyboxRoot.Find(ExitDoorRootName);
        if (oldDoor != null)
            UnityEngine.Object.DestroyImmediate(oldDoor.gameObject);

        GameObject doorRoot = new GameObject(ExitDoorRootName);
        doorRoot.transform.SetParent(greyboxRoot, false);

        // --- 1. Heavy Dark Iron Door Frame ---
        float frameOverhang = 0.035f;
        CreateBoxBounds(doorRoot.transform, "Frame_SouthJamb",
            WallInnerX - frameOverhang, WallOuterX + frameOverhang,
            0f, OpeningHeight,
            DoorZMin, DoorZMin + FrameThickness,
            mats.Frame, withCollider: true);

        CreateBoxBounds(doorRoot.transform, "Frame_NorthJamb",
            WallInnerX - frameOverhang, WallOuterX + frameOverhang,
            0f, OpeningHeight,
            DoorZMax - FrameThickness, DoorZMax,
            mats.Frame, withCollider: true);

        CreateBoxBounds(doorRoot.transform, "Frame_TopLintel",
            WallInnerX - frameOverhang, WallOuterX + frameOverhang,
            OpeningHeight - FrameThickness, OpeningHeight,
            DoorZMin + FrameThickness, DoorZMax - FrameThickness,
            mats.Frame, withCollider: true);

        // Low steel threshold plate along floor
        CreateBoxBounds(doorRoot.transform, "Frame_Threshold",
            WallInnerX - 0.02f, WallOuterX + 0.02f,
            0f, 0.012f,
            DoorZMin + FrameThickness, DoorZMax - FrameThickness,
            mats.Frame, withCollider: false);

        // --- 2. Door Hinge Pivot (North-East edge so outward +X swing never clips North jamb!) ---
        float leafWidth = (DoorZMax - FrameThickness) - (DoorZMin + FrameThickness) - 0.01f; // ~1.43m
        float leafHeight = (OpeningHeight - FrameThickness) - 0.015f;                        // ~2.505m
        float leafThickness = 0.085f;

        Vector3 hingeWorldPos = new Vector3(WallOuterX - 0.04f, 0.012f, DoorZMax - FrameThickness - 0.005f);
        GameObject hingePivot = new GameObject("Door_HingePivot");
        hingePivot.transform.SetParent(doorRoot.transform, false);
        hingePivot.transform.position = hingeWorldPos;
        hingePivot.transform.rotation = Quaternion.identity;

        // 3 heavy steel barrel hinges mounted along the hinge axis (exterior edge)
        Transform hingesGroup = new GameObject("Hinges_Visual").transform;
        hingesGroup.SetParent(doorRoot.transform, false);
        float[] hingeYs = { 0.36f, 1.26f, 2.16f };
        for (int i = 0; i < hingeYs.Length; i++)
        {
            GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = "BarrelHinge_" + (i + 1);
            barrel.transform.SetParent(hingesGroup, false);
            barrel.transform.position = new Vector3(hingeWorldPos.x + 0.018f, hingeYs[i], hingeWorldPos.z + 0.005f);
            barrel.transform.localScale = new Vector3(0.032f, 0.065f, 0.032f);
            barrel.GetComponent<MeshRenderer>().sharedMaterial = mats.Hardware;
            UnityEngine.Object.DestroyImmediate(barrel.GetComponent<Collider>());
        }

        // --- 3. Door Leaf (extends along -Z from hingePivot, X in [-leafThickness..0]) ---
        GameObject doorLeaf = new GameObject("Door_Leaf");
        doorLeaf.transform.SetParent(hingePivot.transform, false);
        doorLeaf.transform.localPosition = new Vector3(-leafThickness * 0.5f, leafHeight * 0.5f, -leafWidth * 0.5f);
        doorLeaf.transform.localRotation = Quaternion.identity;
        doorLeaf.transform.localScale = new Vector3(leafThickness, leafHeight, leafWidth);

        MeshFilter leafMf = doorLeaf.AddComponent<MeshFilter>();
        leafMf.sharedMesh = leafMesh;
        MeshRenderer leafMr = doorLeaf.AddComponent<MeshRenderer>();
        leafMr.sharedMaterial = mats.Door;
        doorLeaf.AddComponent<BoxCollider>(); // Solid door blocker while closed

        // --- 4. Interior & Exterior Heavy Lever Handle Assemblies ---
        float handleLocalY = 1.03f;                  // Ergonomic VR door-handle height (~1.04m from floor)
        float handleLocalZ = -(leafWidth - 0.13f);   // Near South latch edge (~13cm from edge)

        Transform handlesVisual = new GameObject("Handles_Visual").transform;
        handlesVisual.SetParent(hingePivot.transform, false);

        Transform interiorHandlePivot = BuildLeverHandleSide(
            handlesVisual, "Interior", isInteriorSide: true,
            faceLocalX: -leafThickness, handleLocalY, handleLocalZ, mats);

        Transform exteriorHandlePivot = BuildLeverHandleSide(
            handlesVisual, "Exterior", isInteriorSide: false,
            faceLocalX: 0f, handleLocalY, handleLocalZ, mats);

        // --- 5. Dedicated VR Grab Interactable on the Handle ---
        GameObject handleInteractGo = new GameObject("DoorHandle_Interactable");
        handleInteractGo.transform.SetParent(hingePivot.transform, false);
        handleInteractGo.transform.localPosition = new Vector3(-leafThickness * 0.5f, handleLocalY, handleLocalZ + 0.06f);
        handleInteractGo.transform.localRotation = Quaternion.identity;

        Rigidbody handleRb = handleInteractGo.AddComponent<Rigidbody>();
        handleRb.isKinematic = true;
        handleRb.useGravity = false;

        // Generous grab box enclosing both interior & exterior lever handles
        BoxCollider handleCol = handleInteractGo.AddComponent<BoxCollider>();
        handleCol.size = new Vector3(0.32f, 0.24f, 0.30f);
        handleCol.center = Vector3.zero;
        handleCol.isTrigger = false;

        XRGrabInteractable grabInteractable = handleInteractGo.AddComponent<XRGrabInteractable>();
        grabInteractable.trackPosition = false;
        grabInteractable.trackRotation = false;
        grabInteractable.throwOnDetach = false;
        grabInteractable.useDynamicAttach = false;
        grabInteractable.colliders.Clear();
        grabInteractable.colliders.Add(handleCol);

        // --- 6. Audio + HingedExitDoorController on ExitDoor_Root ---
        AudioSource audioSrc = doorRoot.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 0.85f;
        audioSrc.minDistance = 1.5f;
        audioSrc.maxDistance = 16f;

        AudioClip unlockClip = AssetDatabase.LoadAssetAtPath<AudioClip>(UnlockClipPath);

        HingedExitDoorController controller = doorRoot.AddComponent<HingedExitDoorController>();
        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("hingePivot").objectReferenceValue = hingePivot.transform;
        so.FindProperty("handleInteractable").objectReferenceValue = grabInteractable;
        so.FindProperty("interiorHandlePivot").objectReferenceValue = interiorHandlePivot;
        so.FindProperty("exteriorHandlePivot").objectReferenceValue = exteriorHandlePivot;
        so.FindProperty("openOutward").boolValue = true;
        so.FindProperty("maxOpenAngle").floatValue = 105f;
        so.FindProperty("startLocked").boolValue = false; // Ready to grab & test immediately; flip to true for Keypad lock
        so.FindProperty("audioSource").objectReferenceValue = audioSrc;
        if (unlockClip != null)
            so.FindProperty("unlockClip").objectReferenceValue = unlockClip;
        so.ApplyModifiedPropertiesWithoutUndo();

        return doorRoot;
    }

    private static Transform BuildLeverHandleSide(
        Transform parent,
        string sideName,
        bool isInteriorSide,
        float faceLocalX,
        float localY,
        float localZ,
        DoorMaterials mats)
    {
        float dirX = isInteriorSide ? -1f : 1f;

        Transform sideGroup = new GameObject(sideName + "_HandleMount").transform;
        sideGroup.SetParent(parent, false);
        sideGroup.localPosition = new Vector3(faceLocalX, localY, localZ);

        // Tall rectangular forged escutcheon backplate
        CreateLocalPrimitive(sideGroup, PrimitiveType.Cube, "Backplate",
            new Vector3(dirX * 0.008f, -0.025f, 0f),
            new Vector3(0.016f, 0.21f, 0.056f), mats.Frame);

        // Keyhole cylinder rosette below spindle
        CreateLocalPrimitive(sideGroup, PrimitiveType.Cylinder, "KeyholeCylinder",
            new Vector3(dirX * 0.018f, -0.075f, 0f),
            new Vector3(0.028f, 0.009f, 0.028f), mats.Hardware, new Vector3(0f, 0f, 90f));

        // Pivot for rotating lever handle (+X rotation depresses lever arm pointing along +Z downward!)
        Transform handlePivot = new GameObject(sideName + "_HandlePivot").transform;
        handlePivot.SetParent(sideGroup, false);
        handlePivot.localPosition = new Vector3(dirX * 0.016f, 0.015f, 0f);
        handlePivot.localRotation = Quaternion.identity;

        // Round collar & spindle stem sticking out of door face
        CreateLocalPrimitive(handlePivot, PrimitiveType.Cylinder, "SpindleCollar",
            new Vector3(dirX * 0.012f, 0f, 0f),
            new Vector3(0.036f, 0.012f, 0.036f), mats.Hardware, new Vector3(0f, 0f, 90f));

        CreateLocalPrimitive(handlePivot, PrimitiveType.Cylinder, "SpindleNeck",
            new Vector3(dirX * 0.040f, 0f, 0f),
            new Vector3(0.020f, 0.030f, 0.020f), mats.Hardware, new Vector3(0f, 0f, 90f));

        // Main heavy horizontal lever grip extending along +Z (toward hinge / door center)
        CreateLocalPrimitive(handlePivot, PrimitiveType.Cube, "LeverGrip",
            new Vector3(dirX * 0.068f, 0f, 0.075f),
            new Vector3(0.022f, 0.026f, 0.165f), mats.Hardware);

        // Rounded elbow cap
        CreateLocalPrimitive(handlePivot, PrimitiveType.Sphere, "LeverElbow",
            new Vector3(dirX * 0.068f, 0f, 0f),
            new Vector3(0.026f, 0.028f, 0.026f), mats.Hardware);

        // Slight return lip at the tip of the handle
        CreateLocalPrimitive(handlePivot, PrimitiveType.Cube, "LeverTipReturn",
            new Vector3(dirX * 0.056f, 0f, 0.155f),
            new Vector3(0.026f, 0.026f, 0.018f), mats.Hardware);

        return handlePivot;
    }

    private static void CreateLocalPrimitive(
        Transform parent,
        PrimitiveType type,
        string name,
        Vector3 localPos,
        Vector3 localScale,
        Material mat,
        Vector3? localEuler = null)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localEuler.HasValue ? Quaternion.Euler(localEuler.Value) : Quaternion.identity;
        go.transform.localScale = localScale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static GameObject CreateBoxBounds(
        Transform parent,
        string name,
        float xMin, float xMax,
        float yMin, float yMax,
        float zMin, float zMax,
        Material mat,
        bool withCollider)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, (zMin + zMax) * 0.5f);
        go.transform.localScale = new Vector3(Mathf.Abs(xMax - xMin), Mathf.Abs(yMax - yMin), Mathf.Abs(zMax - zMin));
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;

        if (!withCollider)
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());

        return go;
    }

    /// <summary>
    /// Unit [-0.5..0.5] box mesh where BOTH -X (interior) and +X (exterior) faces map full [0..1]
    /// upright door UVs, and thin edges sample the outer steel border cleanly without stretching panels.
    /// </summary>
    private static Mesh CreateOrUpdateDoorLeafMesh()
    {
        if (AssetDatabase.LoadAssetAtPath<Mesh>(DoorMeshPath) != null)
            AssetDatabase.DeleteAsset(DoorMeshPath);

        Vector3[] verts = new Vector3[24];
        Vector3[] norms = new Vector3[24];
        Vector2[] uvs = new Vector2[24];
        int[] tris = new int[36];

        // -X Interior face (viewed from inside EastRoom looking +X: left is +Z, right is -Z, up is +Y)
        SetQuad(0, verts, norms, uvs, tris,
            new Vector3(-0.5f, -0.5f,  0.5f), new Vector3(-0.5f,  0.5f,  0.5f),
            new Vector3(-0.5f,  0.5f, -0.5f), new Vector3(-0.5f, -0.5f, -0.5f),
            Vector3.left,
            new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(1f, 1f), new Vector2(1f, 0f));

        // +X Exterior face (viewed from outside looking -X: left is -Z, right is +Z, up is +Y)
        SetQuad(1, verts, norms, uvs, tris,
            new Vector3( 0.5f, -0.5f, -0.5f), new Vector3( 0.5f,  0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f,  0.5f), new Vector3( 0.5f, -0.5f,  0.5f),
            Vector3.right,
            new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(1f, 1f), new Vector2(1f, 0f));

        // Thin steel edges sample outer clean border strip u in [0.00..0.06]
        // -Z Latch edge
        SetQuad(2, verts, norms, uvs, tris,
            new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f,  0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f, -0.5f), new Vector3( 0.5f, -0.5f, -0.5f),
            Vector3.back,
            new Vector2(0.01f, 0f), new Vector2(0.01f, 1f),
            new Vector2(0.04f, 1f), new Vector2(0.04f, 0f));

        // +Z Hinge edge
        SetQuad(3, verts, norms, uvs, tris,
            new Vector3( 0.5f, -0.5f,  0.5f), new Vector3( 0.5f,  0.5f,  0.5f),
            new Vector3(-0.5f,  0.5f,  0.5f), new Vector3(-0.5f, -0.5f,  0.5f),
            Vector3.forward,
            new Vector2(0.01f, 0f), new Vector2(0.01f, 1f),
            new Vector2(0.04f, 1f), new Vector2(0.04f, 0f));

        // +Y Top edge
        SetQuad(4, verts, norms, uvs, tris,
            new Vector3(-0.5f,  0.5f, -0.5f), new Vector3(-0.5f,  0.5f,  0.5f),
            new Vector3( 0.5f,  0.5f,  0.5f), new Vector3( 0.5f,  0.5f, -0.5f),
            Vector3.up,
            new Vector2(0.01f, 0.96f), new Vector2(0.99f, 0.96f),
            new Vector2(0.99f, 0.99f), new Vector2(0.01f, 0.99f));

        // -Y Bottom edge
        SetQuad(5, verts, norms, uvs, tris,
            new Vector3(-0.5f, -0.5f,  0.5f), new Vector3(-0.5f, -0.5f, -0.5f),
            new Vector3( 0.5f, -0.5f, -0.5f), new Vector3( 0.5f, -0.5f,  0.5f),
            Vector3.down,
            new Vector2(0.01f, 0.01f), new Vector2(0.99f, 0.01f),
            new Vector2(0.99f, 0.04f), new Vector2(0.01f, 0.04f));

        Mesh mesh = new Mesh
        {
            name = "RoomThree_DoorLeafMesh",
            vertices = verts,
            normals = norms,
            uv = uvs,
            triangles = tris
        };

        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        AssetDatabase.CreateAsset(mesh, DoorMeshPath);
        return mesh;
    }

    private static void SetQuad(
        int faceIndex,
        Vector3[] verts, Vector3[] norms, Vector2[] uvs, int[] tris,
        Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
        Vector3 normal,
        Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
    {
        int v = faceIndex * 4;
        int t = faceIndex * 6;
        verts[v + 0] = v0; verts[v + 1] = v1; verts[v + 2] = v2; verts[v + 3] = v3;
        norms[v + 0] = normal; norms[v + 1] = normal; norms[v + 2] = normal; norms[v + 3] = normal;
        uvs[v + 0] = uv0; uvs[v + 1] = uv1; uvs[v + 2] = uv2; uvs[v + 3] = uv3;
        tris[t + 0] = v + 0; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
        tris[t + 3] = v + 0; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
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
