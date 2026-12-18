using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Builds a clean, watertight greybox skeleton for RoomThree.unity based on the top-down layout sketch:
/// - Entry corridor on the west (player spawn X facing +X)
/// - West vertical corridor with south dead-end flashlight alcove (TacticalFlashlight on floor)
/// - Top horizontal corridor connecting east
/// - Middle rectangular side room connected to the south side of the top corridor via a short doorway neck
/// - East vertical connector dropping into the large east square room
/// - Exit door centered on the far east wall of the east square room
/// </summary>
[InitializeOnLoad]
public static class RoomThreeGreyboxBuilder
{
    private const string ScenePath = "Assets/Scenes/RoomThree.unity";
    private const string MaterialsFolder = "Assets/Materials/Greybox";
    private const string SentinelMaterialPath = MaterialsFolder + "/M_Greybox_Floor.mat";
    private const string FlashlightPrefabPath = "Assets/Prefabs/TacticalFlashlight.prefab";
    private const string XrOriginPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
    private const string XrSimulatorPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.3.2/XR Device Simulator/XR Device Simulator.prefab";

    private const string RootName = "RoomThree_Greybox";
    private const string LegacyHolderName = "_ExistingProps_Inactive";
    private const string PreviewLightsName = "Greybox_PreviewLights";
    private const string DimLightingPrefKey = "EscapeRoom_RoomThree_DimLighting_v1";

    // Architectural metrics (meters)
    private const float WallHeight = 3.6f;
    private const float WallThickness = 0.3f;
    private const float SlabThickness = 0.2f;
    private const float DoorWidth = 1.6f;
    private const float DoorHeight = 2.6f;

    // Key coordinates
    private static readonly Vector3 PlayerSpawnPos = new Vector3(-2.4f, 0f, 5.2f);
    private static readonly Quaternion PlayerSpawnRot = Quaternion.Euler(0f, 90f, 0f);
    private static readonly Vector3 FlashlightPos = new Vector3(1.2f, 0.032f, 1.2f);
    private static readonly Quaternion FlashlightRot = Quaternion.Euler(0f, 35f, 0f);

    static RoomThreeGreyboxBuilder()
    {
        EditorApplication.delayCall += TryAutoBuildOnce;
    }

    private static void TryAutoBuildOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        Scene active = EditorSceneManager.GetActiveScene();
        bool isRoomThreeOpen = string.Equals(active.path, ScenePath, StringComparison.OrdinalIgnoreCase);

        if (AssetDatabase.LoadAssetAtPath<Material>(SentinelMaterialPath) == null)
        {
            if (!isRoomThreeOpen && active.isDirty)
            {
                Debug.Log("[RoomThreeGreyboxBuilder] Another scene has unsaved changes. Save it and click 'Tools/EscapeRoom/Build RoomThree Greybox' to build RoomThree.");
                return;
            }

            Debug.Log("[RoomThreeGreyboxBuilder] First-time auto-build triggered for RoomThree.unity.");
            BuildRoomThreeGreyboxInternal(promptIfOtherSceneDirty: false);
            EditorPrefs.SetBool(DimLightingPrefKey, true);
            return;
        }

        if (!EditorPrefs.GetBool(DimLightingPrefKey, false))
        {
            if (!isRoomThreeOpen && active.isDirty)
            {
                Debug.Log("[RoomThreeGreyboxBuilder] Another scene has unsaved changes. Save it and click 'Tools/EscapeRoom/Apply RoomThree Dim Lighting'.");
                return;
            }

            EditorPrefs.SetBool(DimLightingPrefKey, true);
            ApplyRoomThreeDimLightingInternal(promptIfOtherSceneDirty: false);
        }
    }

    [MenuItem("Tools/EscapeRoom/Build RoomThree Greybox")]
    public static void BuildRoomThreeGreybox()
    {
        BuildRoomThreeGreyboxInternal(promptIfOtherSceneDirty: true);
        EditorPrefs.SetBool(DimLightingPrefKey, true);
    }

    [MenuItem("Tools/EscapeRoom/Apply RoomThree Dim Lighting")]
    public static void ApplyRoomThreeDimLighting()
    {
        ApplyRoomThreeDimLightingInternal(promptIfOtherSceneDirty: true);
        EditorPrefs.SetBool(DimLightingPrefKey, true);
    }

    private static void ApplyRoomThreeDimLightingInternal(bool promptIfOtherSceneDirty)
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

        ConfigureDimLighting(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
            throw new IOException("Failed to save scene: " + ScenePath);

        AssetDatabase.SaveAssets();
        Debug.Log("[RoomThreeGreyboxBuilder] Removed room lights and applied dim (low-light) ambient settings to RoomThree.unity.");
    }

    private static void BuildRoomThreeGreyboxInternal(bool promptIfOtherSceneDirty)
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

        EnsureFolders();
        GreyboxMaterials mats = CreateOrUpdateMaterials();

        CleanupPreviousObjects(scene);

        GameObject root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);

        Transform floorsParent = CreateGroup(root.transform, "Floors");
        Transform wallsParent = CreateGroup(root.transform, "Walls");
        Transform ceilingParent = CreateGroup(root.transform, "Ceiling");
        Transform exitDoorParent = CreateGroup(root.transform, "ExitDoor_Root");
        Transform markersParent = CreateGroup(root.transform, "Markers");

        BuildFloorsAndCeilings(floorsParent, ceilingParent, mats);
        BuildWalls(wallsParent, mats);
        RoomThreeWallApplier.ApplyToOpenRoomThreeScene(scene);
        RoomThreeFloorCeilingApplier.ApplyToOpenRoomThreeScene(scene);
        BuildExitDoor(exitDoorParent, mats);
        RoomThreeDoorBuilder.BuildIntoOpenScene(scene);
        BuildMarkers(markersParent, mats);

        SetupFlashlight(scene);
        SetupXrPlayer(scene);
        ConfigureDimLighting(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
            throw new IOException("Failed to save scene: " + ScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.activeGameObject = root;
        Debug.Log("[RoomThreeGreyboxBuilder] RoomThree greybox built and saved cleanly.");
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialsFolder))
            AssetDatabase.CreateFolder("Assets/Materials", "Greybox");
    }

    private struct GreyboxMaterials
    {
        public Material Floor;
        public Material Wall;
        public Material Ceiling;
        public Material Door;
        public Material DoorFrame;
        public Material SpawnMarker;
    }

    private static GreyboxMaterials CreateOrUpdateMaterials()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            urpLit = Shader.Find("Standard");

        return new GreyboxMaterials
        {
            Floor = CreateOrUpdateMaterial(MaterialsFolder + "/M_Greybox_Floor.mat", urpLit, new Color(0.42f, 0.44f, 0.47f, 1f), 0.15f),
            Wall = CreateOrUpdateMaterial(MaterialsFolder + "/M_Greybox_Wall.mat", urpLit, new Color(0.73f, 0.75f, 0.78f, 1f), 0.08f),
            Ceiling = CreateOrUpdateMaterial(MaterialsFolder + "/M_Greybox_Ceiling.mat", urpLit, new Color(0.56f, 0.58f, 0.61f, 1f), 0.08f),
            Door = CreateOrUpdateMaterial(MaterialsFolder + "/M_Greybox_ExitDoor.mat", urpLit, new Color(0.30f, 0.52f, 0.44f, 1f), 0.25f),
            DoorFrame = CreateOrUpdateMaterial(MaterialsFolder + "/M_Greybox_DoorFrame.mat", urpLit, new Color(0.24f, 0.26f, 0.30f, 1f), 0.20f),
            SpawnMarker = CreateOrUpdateMaterial(MaterialsFolder + "/M_Greybox_SpawnMarker.mat", urpLit, new Color(0.25f, 0.52f, 0.74f, 1f), 0.20f),
        };
    }

    private static Material CreateOrUpdateMaterial(string path, Shader shader, Color color, float smoothness)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew)
            mat = new Material(shader);
        else
            mat.shader = shader;

        mat.name = Path.GetFileNameWithoutExtension(path);
        mat.SetColor("_BaseColor", color);
        mat.SetColor("_Color", color);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", smoothness);

        if (isNew)
            AssetDatabase.CreateAsset(mat, path);
        else
            EditorUtility.SetDirty(mat);

        return mat;
    }

    private static void CleanupPreviousObjects(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        GameObject legacyHolder = null;

        foreach (GameObject go in roots)
        {
            if (go.name == LegacyHolderName)
            {
                legacyHolder = go;
                break;
            }
        }

        List<GameObject> toDestroy = new List<GameObject>();
        List<GameObject> toStash = new List<GameObject>();

        foreach (GameObject go in roots)
        {
            if (go.name == RootName ||
                go.name == "RoomOne_Root" ||
                go.name == "Plane" ||
                go.name == "TacticalFlashlight" ||
                go.name == "XR Interaction Manager" ||
                go.name == "XR Origin (XR Rig)" ||
                go.name == "XR Device Simulator")
            {
                toDestroy.Add(go);
            }
            else if (go.name == "Keypad_Root" || go.name == "ClueBox_Root" || go.name == "masa")
            {
                toStash.Add(go);
            }
        }

        foreach (GameObject go in toDestroy)
            UnityEngine.Object.DestroyImmediate(go);

        if (toStash.Count > 0)
        {
            if (legacyHolder == null)
            {
                legacyHolder = new GameObject(LegacyHolderName);
                SceneManager.MoveGameObjectToScene(legacyHolder, scene);
            }

            foreach (GameObject go in toStash)
            {
                go.transform.SetParent(legacyHolder.transform, true);
                go.SetActive(false);
            }
            legacyHolder.SetActive(false);
        }
    }

    private static void BuildFloorsAndCeilings(Transform floorsParent, Transform ceilingParent, GreyboxMaterials mats)
    {
        // 7 non-overlapping rectangular zones matching the top-down layout exactly
        // Format: (name, xMin, xMax, zMin, zMax)
        (string name, float xMin, float xMax, float zMin, float zMax)[] zones =
        {
            ("EntryCorridor",   -3.6f,  0.0f,  4.0f,  6.4f),
            ("WestCorridor",     0.0f,  2.4f,  0.0f, 13.6f),
            ("TopCorridor",      2.4f, 16.4f, 11.2f, 13.6f),
            ("MiddleRoomNeck",   5.4f,  7.0f, 10.0f, 11.2f),
            ("MiddleRoom",       4.0f,  9.6f,  6.4f, 10.0f),
            ("EastConnector",   14.0f, 16.4f,  8.6f, 11.2f),
            ("EastRoom",        12.2f, 21.5f,  0.0f,  8.6f), // Extends +0.3m under east exit threshold
        };

        foreach (var z in zones)
        {
            CreateBoxBounds(
                floorsParent,
                "Floor_" + z.name,
                z.xMin, z.xMax,
                -SlabThickness, 0f,
                z.zMin, z.zMax,
                mats.Floor,
                withCollider: true);

            CreateBoxBounds(
                ceilingParent,
                "Ceiling_" + z.name,
                z.xMin, z.xMax,
                WallHeight, WallHeight + SlabThickness,
                z.zMin, z.zMax,
                mats.Ceiling,
                withCollider: true);
        }
    }

    private static void BuildWalls(Transform wallsParent, GreyboxMaterials mats)
    {
        float t = WallThickness;
        float h = WallHeight;

        // 1. Entry Corridor (X: -3.6..0.0, Z: 4.0..6.4)
        CreateBoxBounds(wallsParent, "Entry_Wall_West",  -3.6f - t, -3.6f, 0f, h,  4.0f - t,  6.4f + t, mats.Wall);
        CreateBoxBounds(wallsParent, "Entry_Wall_North", -3.6f,      0.0f, 0f, h,  6.4f,      6.4f + t, mats.Wall);
        CreateBoxBounds(wallsParent, "Entry_Wall_South", -3.6f,      0.0f, 0f, h,  4.0f - t,  4.0f,     mats.Wall);

        // 2. West Vertical Corridor (X: 0.0..2.4, Z: 0.0..13.6)
        CreateBoxBounds(wallsParent, "WestCorr_Wall_West_Lower", -t,   0.0f,     0f, h, -t,    4.0f - t, mats.Wall);
        CreateBoxBounds(wallsParent, "WestCorr_Wall_West_Upper", -t,   0.0f,     0f, h,  6.4f + t, 13.6f + t, mats.Wall);
        CreateBoxBounds(wallsParent, "WestCorr_Wall_South",       0.0f, 2.4f + t, 0f, h, -t,    0.0f,     mats.Wall);
        CreateBoxBounds(wallsParent, "WestCorr_Wall_East",        2.4f, 2.4f + t, 0f, h,  0.0f, 11.2f,    mats.Wall);

        // 3. Top Horizontal Corridor (X: 2.4..16.4, Z: 11.2..13.6)
        CreateBoxBounds(wallsParent, "TopCorr_Wall_North",       0.0f,     16.4f + t, 0f, h, 13.6f,     13.6f + t, mats.Wall);
        CreateBoxBounds(wallsParent, "TopCorr_Wall_South_Left",  2.4f + t,  5.4f,     0f, h, 11.2f - t, 11.2f,     mats.Wall);
        CreateBoxBounds(wallsParent, "TopCorr_Wall_South_Right", 7.0f,     14.0f,     0f, h, 11.2f - t, 11.2f,     mats.Wall);

        // 4. Middle Room Neck (X: 5.4..7.0, Z: 10.0..11.2)
        CreateBoxBounds(wallsParent, "MiddleNeck_Wall_West", 5.4f - t, 5.4f,     0f, h, 10.0f + t, 11.2f - t, mats.Wall);
        CreateBoxBounds(wallsParent, "MiddleNeck_Wall_East", 7.0f,     7.0f + t, 0f, h, 10.0f + t, 11.2f - t, mats.Wall);

        // 5. Middle Side Room (X: 4.0..9.6, Z: 6.4..10.0)
        CreateBoxBounds(wallsParent, "MiddleRoom_Wall_North_Left",  4.0f - t, 5.4f,     0f, h, 10.0f,    10.0f + t, mats.Wall);
        CreateBoxBounds(wallsParent, "MiddleRoom_Wall_North_Right", 7.0f,     9.6f + t, 0f, h, 10.0f,    10.0f + t, mats.Wall);
        CreateBoxBounds(wallsParent, "MiddleRoom_Wall_West",        4.0f - t, 4.0f,     0f, h,  6.4f - t, 10.0f,    mats.Wall);
        CreateBoxBounds(wallsParent, "MiddleRoom_Wall_East",        9.6f,     9.6f + t, 0f, h,  6.4f - t, 10.0f,    mats.Wall);
        CreateBoxBounds(wallsParent, "MiddleRoom_Wall_South",       4.0f,     9.6f,     0f, h,  6.4f - t,  6.4f,    mats.Wall);

        // 6. East Connector Corridor (X: 14.0..16.4, Z: 8.6..11.2)
        CreateBoxBounds(wallsParent, "EastConn_Wall_West", 14.0f - t, 14.0f,     0f, h, 8.6f + t, 11.2f - t, mats.Wall);
        CreateBoxBounds(wallsParent, "EastConn_Wall_East", 16.4f,     16.4f + t, 0f, h, 8.6f + t, 13.6f,     mats.Wall);

        // 7. East Square Room (X: 12.2..21.2, Z: 0.0..8.6)
        CreateBoxBounds(wallsParent, "EastRoom_Wall_North_Left",  12.2f - t, 14.0f,     0f, h,  8.6f,  8.6f + t, mats.Wall);
        CreateBoxBounds(wallsParent, "EastRoom_Wall_North_Right", 16.4f,     21.2f + t, 0f, h,  8.6f,  8.6f + t, mats.Wall);
        CreateBoxBounds(wallsParent, "EastRoom_Wall_West",        12.2f - t, 12.2f,     0f, h, -t,     8.6f,     mats.Wall);
        CreateBoxBounds(wallsParent, "EastRoom_Wall_South",       12.2f,     21.2f + t, 0f, h, -t,     0.0f,     mats.Wall);

        // Far East Wall with centered Exit Doorway opening (center Z = 4.3, width = 1.6 -> Z: 3.5..5.1, height = 2.6)
        float doorCenterZ = 4.3f;
        float doorZMin = doorCenterZ - DoorWidth * 0.5f;
        float doorZMax = doorCenterZ + DoorWidth * 0.5f;

        CreateBoxBounds(wallsParent, "EastRoom_Wall_East_South",      21.2f, 21.2f + t, 0f,         h, 0.0f,     doorZMin, mats.Wall);
        CreateBoxBounds(wallsParent, "EastRoom_Wall_East_North",      21.2f, 21.2f + t, 0f,         h, doorZMax, 8.6f,     mats.Wall);
        CreateBoxBounds(wallsParent, "EastRoom_Wall_East_DoorHeader", 21.2f, 21.2f + t, DoorHeight, h, doorZMin, doorZMax, mats.Wall);
    }

    private static void BuildExitDoor(Transform exitDoorParent, GreyboxMaterials mats)
    {
        float wallInnerX = 21.2f;
        float wallOuterX = 21.2f + WallThickness;
        float doorCenterZ = 4.3f;
        float doorZMin = doorCenterZ - DoorWidth * 0.5f;
        float doorZMax = doorCenterZ + DoorWidth * 0.5f;

        float frameThickness = 0.08f;
        float frameOverhang = 0.03f;

        // Simple greybox door frame
        CreateBoxBounds(
            exitDoorParent,
            "Frame_SouthJamb",
            wallInnerX - frameOverhang, wallOuterX + frameOverhang,
            0f, DoorHeight,
            doorZMin, doorZMin + frameThickness,
            mats.DoorFrame,
            withCollider: true);

        CreateBoxBounds(
            exitDoorParent,
            "Frame_NorthJamb",
            wallInnerX - frameOverhang, wallOuterX + frameOverhang,
            0f, DoorHeight,
            doorZMax - frameThickness, doorZMax,
            mats.DoorFrame,
            withCollider: true);

        CreateBoxBounds(
            exitDoorParent,
            "Frame_TopLintel",
            wallInnerX - frameOverhang, wallOuterX + frameOverhang,
            DoorHeight - frameThickness, DoorHeight,
            doorZMin + frameThickness, doorZMax - frameThickness,
            mats.DoorFrame,
            withCollider: true);

        // Sliding exit door panel
        GameObject doorPanel = CreateBoxBounds(
            exitDoorParent,
            "ExitDoor_Panel",
            wallInnerX + 0.07f, wallOuterX - 0.07f,
            0f, DoorHeight - frameThickness,
            doorZMin + frameThickness, doorZMax - frameThickness,
            mats.Door,
            withCollider: true);

        SlidingDoorController doorCtrl = doorPanel.AddComponent<SlidingDoorController>();
        SerializedObject so = new SerializedObject(doorCtrl);
        so.FindProperty("openOffset").vector3Value = new Vector3(0f, DoorHeight, 0f);
        so.FindProperty("openDuration").floatValue = 2.0f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildMarkers(Transform markersParent, GreyboxMaterials mats)
    {
        // Player spawn visual marker (X ->)
        GameObject spawnMarker = new GameObject("PlayerSpawn_Marker");
        spawnMarker.transform.SetParent(markersParent, false);
        spawnMarker.transform.position = PlayerSpawnPos;
        spawnMarker.transform.rotation = PlayerSpawnRot;

        // Flat floor pad + forward arrow pointing along local +Z (which is world +X)
        CreateLocalBox(spawnMarker.transform, "SpawnPad", new Vector3(0f, 0.004f, 0f), new Vector3(0.70f, 0.008f, 0.70f), mats.SpawnMarker, withCollider: false);
        CreateLocalBox(spawnMarker.transform, "ArrowShaft", new Vector3(0f, 0.008f, 0.50f), new Vector3(0.14f, 0.008f, 0.45f), mats.SpawnMarker, withCollider: false);
        CreateLocalBox(spawnMarker.transform, "ArrowTipLeft", new Vector3(-0.10f, 0.008f, 0.76f), new Vector3(0.10f, 0.008f, 0.28f), mats.SpawnMarker, withCollider: false, localEuler: new Vector3(0f, 40f, 0f));
        CreateLocalBox(spawnMarker.transform, "ArrowTipRight", new Vector3(0.10f, 0.008f, 0.76f), new Vector3(0.10f, 0.008f, 0.28f), mats.SpawnMarker, withCollider: false, localEuler: new Vector3(0f, -40f, 0f));

        // Flashlight spot reference marker (future table location, no mesh)
        GameObject flashlightMarker = new GameObject("FlashlightSpot_Marker");
        flashlightMarker.transform.SetParent(markersParent, false);
        flashlightMarker.transform.position = new Vector3(FlashlightPos.x, 0f, FlashlightPos.z);
    }

    private static void ConfigureDimLighting(Scene scene)
    {
        // Remove all greybox preview room lights and disable/remove directional sunlight
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            Transform previewLights = rootGo.transform.Find(PreviewLightsName);
            if (previewLights != null)
                UnityEngine.Object.DestroyImmediate(previewLights.gameObject);

            if (rootGo.name == PreviewLightsName)
            {
                UnityEngine.Object.DestroyImmediate(rootGo);
                continue;
            }

            if (rootGo.name == "Directional Light")
            {
                Light dirLight = rootGo.GetComponent<Light>();
                if (dirLight != null)
                    dirLight.enabled = false;
                rootGo.SetActive(false);
            }
        }

        // Low-light (loş) ambient lighting: dim enough for dramatic flashlight gameplay,
        // yet walls/silhouettes remain faintly visible before picking up the flashlight.
        RenderSettings.skybox = null;
        RenderSettings.sun = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.055f, 0.062f, 0.080f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.038f, 0.042f, 0.052f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.022f, 0.024f, 0.030f, 1f);
        RenderSettings.ambientIntensity = 1.0f;
        RenderSettings.reflectionIntensity = 0.15f;
        RenderSettings.fog = false;
        DynamicGI.UpdateEnvironment();
    }

    private static void SetupFlashlight(Scene scene)
    {
        GameObject flashlightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FlashlightPrefabPath);
        if (flashlightPrefab == null)
        {
            Debug.LogWarning("[RoomThreeGreyboxBuilder] TacticalFlashlight prefab not found at " + FlashlightPrefabPath);
            return;
        }

        GameObject flashlight = PrefabUtility.InstantiatePrefab(flashlightPrefab, scene) as GameObject;
        if (flashlight != null)
        {
            flashlight.name = "TacticalFlashlight";
            flashlight.transform.position = FlashlightPos;
            flashlight.transform.rotation = FlashlightRot;
        }
    }

    private static void SetupXrPlayer(Scene scene)
    {
        // XR Interaction Manager
        GameObject managerGo = new GameObject("XR Interaction Manager");
        SceneManager.MoveGameObjectToScene(managerGo, scene);
        managerGo.AddComponent<XRInteractionManager>();

        // XR Origin (XR Rig) placed at X -> facing +X
        GameObject xrOriginPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(XrOriginPrefabPath);
        if (xrOriginPrefab != null)
        {
            GameObject xrOrigin = PrefabUtility.InstantiatePrefab(xrOriginPrefab, scene) as GameObject;
            if (xrOrigin != null)
            {
                xrOrigin.name = "XR Origin (XR Rig)";
                xrOrigin.transform.position = PlayerSpawnPos;
                xrOrigin.transform.rotation = PlayerSpawnRot;
            }
        }
        else
        {
            Debug.LogWarning("[RoomThreeGreyboxBuilder] XR Origin prefab not found at " + XrOriginPrefabPath);
        }

        // XR Device Simulator (for PC playtesting, matching roomOne.unity)
        GameObject simPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(XrSimulatorPrefabPath);
        if (simPrefab != null)
        {
            GameObject sim = PrefabUtility.InstantiatePrefab(simPrefab, scene) as GameObject;
            if (sim != null)
            {
                sim.name = "XR Device Simulator";
                sim.transform.position = Vector3.zero;
                sim.transform.rotation = Quaternion.identity;
            }
        }
    }

    private static Transform CreateGroup(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static GameObject CreateBoxBounds(
        Transform parent,
        string name,
        float xMin, float xMax,
        float yMin, float yMax,
        float zMin, float zMax,
        Material mat,
        bool withCollider = true)
    {
        Vector3 center = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, (zMin + zMax) * 0.5f);
        Vector3 size = new Vector3(Mathf.Abs(xMax - xMin), Mathf.Abs(yMax - yMin), Mathf.Abs(zMax - zMin));

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.localScale = size;

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        if (renderer != null && mat != null)
            renderer.sharedMaterial = mat;

        if (!withCollider)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null)
                UnityEngine.Object.DestroyImmediate(col);
        }

        return go;
    }

    private static GameObject CreateLocalBox(
        Transform parent,
        string name,
        Vector3 localPos,
        Vector3 localScale,
        Material mat,
        bool withCollider = true,
        Vector3? localEuler = null)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localEuler.HasValue ? Quaternion.Euler(localEuler.Value) : Quaternion.identity;
        go.transform.localScale = localScale;

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        if (renderer != null && mat != null)
            renderer.sharedMaterial = mat;

        if (!withCollider)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null)
                UnityEngine.Object.DestroyImmediate(col);
        }

        return go;
    }
}
