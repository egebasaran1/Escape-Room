using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Configures Static Occlusion Culling (OccluderStatic / OccludeeStatic), dynamic door
/// OcclusionPortals, an indoor-tuned OcclusionArea, and Umbra bake settings across the
/// Escape Room prefabs and GameScene.unity, then bakes Occlusion Culling data.
/// </summary>
[InitializeOnLoad]
public static class OcclusionCullingSetup
{
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";
    private const string OcclusionDataPath = "Assets/Scenes/GameScene/OcclusionCullingData.asset";
    private const string AppliedPrefKey = "EscapeRoom_OcclusionCulling_Baked_v1";
    private const string ExitDoorPrefabPath = "Assets/Prefabs/Exit_Door.prefab";
    private const string RoomOnePrefabPath = "Assets/Prefabs/RoomOne_Root.prefab";
    private const string RoomThreePrefabPath = "Assets/Prefabs/RoomThree_Root.prefab";
    private const string RoomTwoPrefabPath = "Assets/Prefabs/Room_2.prefab";
    private const string EndGameRoomPrefabPath = "Assets/Prefabs/EndGame_Room.prefab";

    private const string OcclusionAreaObjectName = "OcclusionCulling_ViewArea";

    // Indoor Escape Room tuned Umbra settings (corridors are ~2.4m wide, doorways ~1.6m-2.4m).
    private const float SmallestOccluder = 1.0f;
    private const float SmallestHole = 0.25f;
    private const float BackfaceThreshold = 100f;

    // Subtrees whose renderers move, break, animate, or toggle visibility at runtime.
    // These MUST NEVER be OccluderStatic or OccludeeStatic (they keep Dynamic Occlusion enabled).
    private static readonly string[] DynamicSubtreeNameHints =
    {
        "Door_HingePivot",
        "Door_Leaf",
        "SlidingDoor_Leaf",
        "CabinetDoor_HingePivot",
        "LockedCabinet",
        "Basketball_Hoop",
        "Hoop_Trolley",
        "Modern_Bridge",
        "Basketball",
        "CabinetKey",
        "TacticalFlashlight",
        "Sword",
        "SecurityCamera",
        "LaserBarrier",
        "ClueBox_Root",
        "Keypad_Root",
        "ButtonPuzzle",
        "PuzzleButton",
        "Btn_Restart",
        "Btn_Exit",
        "PitLiquid",
        "SafetyBarrier",
        "Invisible Wall",
        "ClimbExit_",
        "Markers",
        "SpawnPad",
        "HoopPos_",
        "Bridge_OpenTarget",
        "EndGame_ExitGlassWall",
        "ExteriorNightForest",
        "WinScreen_UI",
        "Room_InfoBoards"
    };

    // Static structural geometry names that act as solid opaque occluders (OccluderStatic | OccludeeStatic).
    private static readonly string[] OccluderNameHints =
    {
        "Wall",
        "Floor",
        "Ceiling",
        "Bulkhead",
        "Trim_",
        "PitWall",
        "TopWall",
        "Well_Corridoor",
        "Well_BottomFloor",
        "Well_StoneRim",
        "Well_Shaft",
        "EndRoom_Floor",
        "EndRoom_Ceiling",
        "EndRoom_Wall",
        "EndRoom_Entry"
    };

    // Static decorative/thin/openwork items that should ONLY be OccludeeStatic (never OccluderStatic).
    private static readonly string[] OccludeeOnlyNameHints =
    {
        "Railing",
        "Ceiling_Rail",
        "Frame_",
        "SlidingDoor_Frame",
        "PendantLamp",
        "Lamp",
        "Painting",
        "Rug",
        "Portrait",
        "Pipe",
        "Valve",
        "Bracket",
        "Coupling",
        "MedicineCabinet",
        "Bottle",
        "Gauze",
        "FirstAid",
        "Table",
        "masa",
        "Pedestal",
        "Console",
        "Victory_",
        "Score_IndicatorBoard",
        "LED_Bar",
        "Board_",
        "Hanger_",
        "ClimbRung",
        "LaserFloorStrip",
        "ClueNote"
    };

    private struct ClassificationStats
    {
        public int Occluders;
        public int OccludeesOnly;
        public int DynamicRenderers;
    }

    static OcclusionCullingSetup()
    {
        EditorApplication.delayCall += TryAutoSetupAndBakeOnce;
    }

    private static void TryAutoSetupAndBakeOnce()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false) &&
            AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(OcclusionDataPath) != null)
        {
            return;
        }

        Scene active = EditorSceneManager.GetActiveScene();
        if (active.isDirty)
        {
            Debug.Log("[OcclusionCullingSetup] Aktif sahnede kaydedilmemiş değişiklikler var. " +
                      "Kaydedip 'Tools/EscapeRoom/Setup & Bake Occlusion Culling (GameScene)' menüsünü çalıştırın.");
            return;
        }

        string previousScenePath = active.path;
        EditorPrefs.SetBool(AppliedPrefKey, true);

        try
        {
            RunSetupAndBake(interactive: false);

            if (!string.IsNullOrEmpty(previousScenePath) &&
                !string.Equals(previousScenePath, GameScenePath, StringComparison.OrdinalIgnoreCase))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[OcclusionCullingSetup] Otomatik Occlusion Culling kurulumu başarısız: " + ex);
        }
    }

    [MenuItem("Tools/EscapeRoom/Setup & Bake Occlusion Culling (GameScene)")]
    public static void MenuSetupAndBake()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EditorPrefs.SetBool(AppliedPrefKey, true);
        RunSetupAndBake(interactive: true);
    }

    [MenuItem("Tools/EscapeRoom/Configure Prefabs & Scene Only (No Bake)")]
    public static void MenuConfigureOnly()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        ConfigureAllPrefabs();
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        ConfigureGameScene(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[OcclusionCullingSetup] Prefabs and GameScene configured (bake skipped).");
    }

    /// <summary>
    /// Entry point for Unity batchmode:
    /// Unity.exe -batchmode -nographics -projectPath . -executeMethod OcclusionCullingSetup.RunBatchSetupAndBake -quit
    /// </summary>
    public static void RunBatchSetupAndBake()
    {
        try
        {
            RunSetupAndBake(interactive: false);
        }
        catch (Exception ex)
        {
            Debug.LogError("[OcclusionCullingSetup] Batch setup & bake failed: " + ex);
            EditorApplication.Exit(1);
        }
    }

    private static void RunSetupAndBake(bool interactive)
    {
        ConfigureAllPrefabs();

        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
            throw new InvalidOperationException("Failed to open scene: " + GameScenePath);

        ConfigureGameScene(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        // Apply indoor-tuned Umbra bake parameters and bake occlusion culling data.
        StaticOcclusionCulling.Clear();
        StaticOcclusionCulling.smallestOccluder = SmallestOccluder;
        StaticOcclusionCulling.smallestHole = SmallestHole;
        StaticOcclusionCulling.backfaceThreshold = BackfaceThreshold;

        Debug.Log($"[OcclusionCullingSetup] Baking Occlusion Culling for {GameScenePath} " +
                  $"(smallestOccluder={SmallestOccluder}, smallestHole={SmallestHole}, backfaceThreshold={BackfaceThreshold})...");

        bool ok = StaticOcclusionCulling.Compute();
        if (!ok)
            throw new InvalidOperationException("StaticOcclusionCulling.Compute() returned false.");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        int dataBytes = StaticOcclusionCulling.umbraDataSize;
        bool hasPortals = StaticOcclusionCulling.doesSceneHaveManualPortals;

        string summary =
            $"[OcclusionCullingSetup] Bake succeeded! " +
            $"UmbraDataSize={dataBytes / 1024f:F1} KB ({dataBytes} bytes), " +
            $"ManualPortalsDetected={hasPortals}";

        Debug.Log(summary);

        if (interactive)
        {
            EditorUtility.DisplayDialog(
                "Occlusion Culling Baked",
                $"GameScene Occlusion Culling kurulumu ve bake tamamlandı.\n\n" +
                $"• Bake Data Boyutu: {dataBytes / 1024f:F1} KB\n" +
                $"• Kapı Portalları Algılandı: {(hasPortals ? "Evet" : "Hayır")}\n" +
                $"• Ayarlar: Smallest Occluder={SmallestOccluder}m, Smallest Hole={SmallestHole}m\n\n" +
                $"Window > Rendering > Occlusion Culling > Visualization sekmesinden doğrulayabilirsiniz.",
                "Tamam");
        }
    }

    private static void ConfigureAllPrefabs()
    {
        // Configure nested Exit_Door first so Room_2 inherits its portal and flags cleanly.
        ConfigurePrefab(ExitDoorPrefabPath, ConfigureExitDoorPrefab);
        ConfigurePrefab(RoomOnePrefabPath, ConfigureRoomOnePrefab);
        ConfigurePrefab(RoomThreePrefabPath, ConfigureRoomThreePrefab);
        ConfigurePrefab(RoomTwoPrefabPath, ConfigureRoomTwoPrefab);
        ConfigurePrefab(EndGameRoomPrefabPath, ConfigureEndGameRoomPrefab);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void ConfigurePrefab(string prefabPath, Action<GameObject> configureAction)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null)
        {
            Debug.LogWarning("[OcclusionCullingSetup] Could not load prefab: " + prefabPath);
            return;
        }

        try
        {
            configureAction(root);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void ConfigureExitDoorPrefab(GameObject root)
    {
        ClassificationStats stats = default;
        ClassifyHierarchy(root.transform, parentIsDynamic: false, ref stats);

        // Create stationary OcclusionPortal spanning both closed door leaves (width ~2.36m, height ~2.53m).
        OcclusionPortal portal = EnsureOcclusionPortal(
            parent: root.transform,
            portalName: "ExitDoor_OcclusionPortal",
            localPosition: new Vector3(0f, 1.29f, 0f),
            localRotation: Quaternion.identity,
            size: new Vector3(2.46f, 2.63f, 0.35f),
            initiallyOpen: false);

        SlidingExitDoor controller = root.GetComponent<SlidingExitDoor>();
        if (controller != null)
            SetSerializedObjectReference(controller, "occlusionPortal", portal);

        LogStats("Exit_Door.prefab", stats);
    }

    private static void ConfigureRoomOnePrefab(GameObject root)
    {
        ClassificationStats stats = default;
        ClassifyHierarchy(root.transform, parentIsDynamic: false, ref stats);

        Transform door = root.transform.Find("Door");
        if (door != null)
        {
            // Place portal as a stationary sibling of Door (Door slides upward on open!).
            Vector3 doorPos = door.localPosition;
            Vector3 doorScale = door.localScale;
            Vector3 portalSize = new Vector3(
                Mathf.Max(doorScale.x + 0.12f, 1.5f),
                Mathf.Max(doorScale.y + 0.12f, 2.5f),
                Mathf.Max(doorScale.z + 0.08f, 0.40f));

            OcclusionPortal portal = EnsureOcclusionPortal(
                parent: root.transform,
                portalName: "Door_OcclusionPortal",
                localPosition: doorPos,
                localRotation: door.localRotation,
                size: portalSize,
                initiallyOpen: false);

            SlidingDoorController controller = door.GetComponent<SlidingDoorController>();
            if (controller != null)
                SetSerializedObjectReference(controller, "occlusionPortal", portal);
        }

        LogStats("RoomOne_Root.prefab", stats);
    }

    private static void ConfigureRoomThreePrefab(GameObject root)
    {
        ClassificationStats stats = default;
        ClassifyHierarchy(root.transform, parentIsDynamic: false, ref stats);

        Transform exitDoorRoot = FindDescendantByName(root.transform, "ExitDoor_Root");
        if (exitDoorRoot != null)
        {
            // Opening in EastRoom east wall (RoomThreeDoorBuilder): X=21.2..21.5, Y=0.0..2.6, Z=3.5..5.1
            OcclusionPortal portal = EnsureOcclusionPortal(
                parent: exitDoorRoot,
                portalName: "ExitDoor_OcclusionPortal",
                localPosition: new Vector3(21.35f, 1.30f, 4.30f),
                localRotation: Quaternion.identity,
                size: new Vector3(0.42f, 2.70f, 1.72f),
                initiallyOpen: false);

            HingedExitDoorController controller = exitDoorRoot.GetComponent<HingedExitDoorController>();
            if (controller != null)
                SetSerializedObjectReference(controller, "occlusionPortal", portal);
        }

        LogStats("RoomThree_Root.prefab", stats);
    }

    private static void ConfigureRoomTwoPrefab(GameObject root)
    {
        ClassificationStats stats = default;
        ClassifyHierarchy(root.transform, parentIsDynamic: false, ref stats);
        LogStats("Room_2.prefab", stats);
    }

    private static void ConfigureEndGameRoomPrefab(GameObject root)
    {
        ClassificationStats stats = default;
        ClassifyHierarchy(root.transform, parentIsDynamic: false, ref stats);
        LogStats("EndGame_Room.prefab", stats);
    }

    private static void ConfigureGameScene(Scene scene)
    {
        ClassificationStats sceneStats = default;
        Bounds combinedBounds = default;
        bool hasBounds = false;

        GameObject[] roots = scene.GetRootGameObjects();
        foreach (GameObject rootGo in roots)
        {
            // Classify non-prefab scene geometry (connectors, trims, bulkheads)
            if (!PrefabUtility.IsAnyPrefabInstanceRoot(rootGo) &&
                rootGo.name != OcclusionAreaObjectName &&
                rootGo.GetComponent<Light>() == null)
            {
                ClassifyHierarchy(rootGo.transform, parentIsDynamic: false, ref sceneStats);
            }

            // Ensure every camera in the scene has occlusion culling enabled
            foreach (Camera cam in rootGo.GetComponentsInChildren<Camera>(true))
            {
                cam.useOcclusionCulling = true;
                EditorUtility.SetDirty(cam);
            }

            // Accumulate world bounds of all room/connector renderers to wrap OcclusionArea tightly
            if (rootGo.name == "RoomOne_Root" ||
                rootGo.name == "RoomThree_Root" ||
                rootGo.name == "Room_2" ||
                rootGo.name == "EndGame_Room" ||
                rootGo.name == "Room1_to_Room3_Transition" ||
                rootGo.name == "Room3_to_Room2_Connector")
            {
                foreach (Renderer r in rootGo.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled)
                        continue;

                    if (!hasBounds)
                    {
                        combinedBounds = r.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        combinedBounds.Encapsulate(r.bounds);
                    }
                }
            }
        }

        if (hasBounds)
        {
            // Pad slightly so VR player camera near walls/ceilings stays safely inside view cells
            combinedBounds.Expand(new Vector3(2.0f, 2.0f, 2.0f));
            EnsureOcclusionArea(scene, combinedBounds);
        }

        OcclusionPortal[] allPortals = UnityEngine.Object.FindObjectsByType<OcclusionPortal>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        Debug.Log($"[OcclusionCullingSetup] GameScene scene-level geometry -> " +
                  $"Occluders={sceneStats.Occluders}, OccludeesOnly={sceneStats.OccludeesOnly}, " +
                  $"Dynamic={sceneStats.DynamicRenderers}, ActivePortalsInScene={allPortals.Length}, " +
                  $"ViewAreaBounds=center:{combinedBounds.center} size:{combinedBounds.size}");
    }

    private static void EnsureOcclusionArea(Scene scene, Bounds worldBounds)
    {
        GameObject areaGo = null;
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (rootGo.name == OcclusionAreaObjectName)
            {
                areaGo = rootGo;
                break;
            }
        }

        if (areaGo == null)
        {
            areaGo = new GameObject(OcclusionAreaObjectName);
            SceneManager.MoveGameObjectToScene(areaGo, scene);
        }

        areaGo.transform.position = worldBounds.center;
        areaGo.transform.rotation = Quaternion.identity;
        areaGo.transform.localScale = Vector3.one;
        GameObjectUtility.SetStaticEditorFlags(areaGo, 0);

        OcclusionArea area = areaGo.GetComponent<OcclusionArea>();
        if (area == null)
            area = areaGo.AddComponent<OcclusionArea>();

        SerializedObject so = new SerializedObject(area);
        SerializedProperty sizeProp = so.FindProperty("m_Size");
        SerializedProperty centerProp = so.FindProperty("m_Center");
        SerializedProperty isViewVolProp = so.FindProperty("m_IsViewVolume");

        if (sizeProp != null) sizeProp.vector3Value = worldBounds.size;
        if (centerProp != null) centerProp.vector3Value = Vector3.zero;
        if (isViewVolProp != null) isViewVolProp.boolValue = true;

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(area);
        EditorUtility.SetDirty(areaGo);
    }

    private static OcclusionPortal EnsureOcclusionPortal(
        Transform parent,
        string portalName,
        Vector3 localPosition,
        Quaternion localRotation,
        Vector3 size,
        bool initiallyOpen)
    {
        Transform existing = parent.Find(portalName);
        GameObject portalGo;
        if (existing != null)
        {
            portalGo = existing.gameObject;
        }
        else
        {
            portalGo = new GameObject(portalName);
            portalGo.transform.SetParent(parent, false);
        }

        portalGo.transform.localPosition = localPosition;
        portalGo.transform.localRotation = localRotation;
        portalGo.transform.localScale = Vector3.one;
        GameObjectUtility.SetStaticEditorFlags(portalGo, 0);

        OcclusionPortal portal = portalGo.GetComponent<OcclusionPortal>();
        if (portal == null)
            portal = portalGo.AddComponent<OcclusionPortal>();

        portal.open = initiallyOpen;

        SerializedObject so = new SerializedObject(portal);
        SerializedProperty centerProp = so.FindProperty("m_Center");
        SerializedProperty sizeProp = so.FindProperty("m_Size");
        SerializedProperty openProp = so.FindProperty("m_Open");

        if (centerProp != null) centerProp.vector3Value = Vector3.zero;
        if (sizeProp != null) sizeProp.vector3Value = size;
        if (openProp != null) openProp.boolValue = initiallyOpen;

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(portal);
        EditorUtility.SetDirty(portalGo);

        return portal;
    }

    private static void ClassifyHierarchy(Transform node, bool parentIsDynamic, ref ClassificationStats stats)
    {
        GameObject go = node.gameObject;

        // Leave OcclusionPortal / OcclusionArea helper objects untouched
        if (go.GetComponent<OcclusionPortal>() != null || go.GetComponent<OcclusionArea>() != null)
            return;

        bool isDynamic = parentIsDynamic || IsDynamicObject(go);
        MeshRenderer mr = go.GetComponent<MeshRenderer>();

        if (isDynamic)
        {
            // Strip occlusion & static batching flags from dynamic objects so they never freeze or ghost-occlude
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
            StaticEditorFlags cleaned = flags & ~(StaticEditorFlags.OccluderStatic |
                                                  StaticEditorFlags.OccludeeStatic |
                                                  StaticEditorFlags.BatchingStatic);
            if (cleaned != flags)
                GameObjectUtility.SetStaticEditorFlags(go, cleaned);

            if (mr != null)
            {
                mr.allowOcclusionWhenDynamic = true;
                stats.DynamicRenderers++;
            }
        }
        else if (mr != null && mr.enabled && go.activeSelf)
        {
            bool opaque = HasOnlyOpaqueMaterials(mr);
            bool isOccluder = opaque && ShouldBeOccluder(go, mr);

            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
            if (isOccluder)
            {
                flags |= StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
                stats.Occluders++;
            }
            else
            {
                flags &= ~StaticEditorFlags.OccluderStatic;
                flags |= StaticEditorFlags.OccludeeStatic;
                stats.OccludeesOnly++;
            }

            GameObjectUtility.SetStaticEditorFlags(go, flags);
            mr.allowOcclusionWhenDynamic = true;
        }
        else
        {
            // Non-rendering or disabled static container: clear OccluderStatic just in case
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
            if ((flags & StaticEditorFlags.OccluderStatic) != 0)
            {
                flags &= ~StaticEditorFlags.OccluderStatic;
                GameObjectUtility.SetStaticEditorFlags(go, flags);
            }
        }

        for (int i = 0; i < node.childCount; i++)
        {
            ClassifyHierarchy(node.GetChild(i), isDynamic, ref stats);
        }
    }

    private static bool IsDynamicObject(GameObject go)
    {
        // Component-based detection
        if (go.GetComponent<Rigidbody>() != null ||
            go.GetComponent<Animator>() != null ||
            go.GetComponent<ParticleSystem>() != null ||
            go.GetComponent<Cloth>() != null ||
            go.GetComponent<SkinnedMeshRenderer>() != null ||
            go.GetComponent<LineRenderer>() != null ||
            go.GetComponent<TrailRenderer>() != null ||
            go.GetComponent<CharacterController>() != null ||
            go.GetComponent<Camera>() != null ||
            go.GetComponent<XRGrabInteractable>() != null ||
            go.GetComponent<XRSimpleInteractable>() != null ||
            go.GetComponent<XRSocketInteractor>() != null ||
            go.GetComponent<SlidingDoorController>() != null ||
            go.GetComponent<BreakableCrate>() != null ||
            go.GetComponent<CabinetLockController>() != null ||
            go.GetComponent<ClueLeverBox>() != null ||
            go.GetComponent<PuzzleButton>() != null ||
            go.GetComponent<EndGameButton>() != null ||
            go.GetComponent<LaserBarrierController>() != null ||
            go.GetComponent<SecurityCameraController>() != null ||
            go.GetComponent<BasketballAimAssist>() != null ||
            go.GetComponent<BasketballRespawn>() != null ||
            go.GetComponent<HoopTrigger>() != null ||
            go.GetComponent<FlashlightController>() != null ||
            go.GetComponent<SwordGrabInteractable>() != null ||
            go.GetComponent<KeyLockController>() != null ||
            go.GetComponent<NetSwishAnimation>() != null)
        {
            return true;
        }

        // Name-based detection for sub-hierarchies controlled by a parent script
        string name = go.name;
        foreach (string hint in DynamicSubtreeNameHints)
        {
            if (name.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }

    private static bool ShouldBeOccluder(GameObject go, MeshRenderer mr)
    {
        string name = go.name;

        // Never mark known thin/decorative/openwork items or door frames as Occluders
        foreach (string hint in OccludeeOnlyNameHints)
        {
            if (name.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
        }

        // Also check parent name for known decor groups (e.g., pipes, portrait, medicine cabinet, lamps)
        Transform p = go.transform.parent;
        while (p != null)
        {
            string pName = p.name;
            if (pName.IndexOf("RoomThree_Decor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pName.IndexOf("InteriorDesign", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pName.IndexOf("PendantLamp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pName.IndexOf("ExitDoor_Root", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pName.IndexOf("Exit_Door", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pName.IndexOf("Score_IndicatorBoard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pName.IndexOf("Modern_Railing", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pName.IndexOf("Ceiling_Rail", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }
            p = p.parent;
        }

        // Explicit structural matches
        foreach (string hint in OccluderNameHints)
        {
            if (name.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        // Fallback: large solid geometry (at least two axes >= 1.2m) inside structural containers
        Vector3 size = mr.bounds.size;
        int largeAxes = 0;
        if (size.x >= 1.2f) largeAxes++;
        if (size.y >= 1.2f) largeAxes++;
        if (size.z >= 1.2f) largeAxes++;
        return largeAxes >= 2;
    }

    private static bool HasOnlyOpaqueMaterials(MeshRenderer mr)
    {
        Material[] mats = mr.sharedMaterials;
        if (mats == null || mats.Length == 0)
            return false;

        foreach (Material mat in mats)
        {
            if (mat == null)
                return false;

            // URP Lit/Unlit transparent check (_Surface == 1 means Transparent)
            if (mat.HasProperty("_Surface") && mat.GetFloat("_Surface") > 0.5f)
                return false;

            // Alpha-clipped / transparent render queue check (Opaque is <= 2000; AlphaTest is 2450; Transparent is 3000)
            if (mat.renderQueue >= (int)RenderQueue.AlphaTest)
                return false;

            // Check Tag "RenderType"
            string renderType = mat.GetTag("RenderType", false, "Opaque");
            if (renderType.IndexOf("Transparent", StringComparison.OrdinalIgnoreCase) >= 0 ||
                renderType.IndexOf("Fade", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }
        }

        return true;
    }

    private static void SetSerializedObjectReference(UnityEngine.Object target, string propertyName, UnityEngine.Object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(propertyName);
        if (prop == null)
        {
            Debug.LogWarning($"[OcclusionCullingSetup] Property '{propertyName}' not found on {target.GetType().Name}");
            return;
        }

        prop.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    private static Transform FindDescendantByName(Transform root, string name)
    {
        if (root.name == name)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDescendantByName(root.GetChild(i), name);
            if (found != null)
                return found;
        }
        return null;
    }

    private static void LogStats(string label, ClassificationStats stats)
    {
        Debug.Log($"[OcclusionCullingSetup] {label} -> " +
                  $"OccluderStatic={stats.Occluders}, OccludeeStaticOnly={stats.OccludeesOnly}, " +
                  $"DynamicRenderers={stats.DynamicRenderers}");
    }
}
