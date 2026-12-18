using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Packages all Room Three architectural geometry, puzzle props, lighting, portrait, decor,
/// and TacticalFlashlight in RoomThree.unity into a single drag-and-drop nested prefab:
/// Assets/Prefabs/RoomThree_Root.prefab (keeping scene-level XR Rig / Simulator / Manager separate).
/// Connects RoomThree.unity directly to the saved prefab and verifies internal Keypad -> Door wiring.
/// </summary>
[InitializeOnLoad]
public static class RoomThreePrefabPackager
{
    private const string ScenePath = "Assets/Scenes/RoomThree.unity";
    private const string PrefabPath = "Assets/Prefabs/RoomThree_Root.prefab";
    private const string PrefabRootName = "RoomThree_Root";
    private const string AppliedPrefKey = "EscapeRoom_RoomThree_PrefabPackaged_v5";

    // Scene-level objects that should NOT be baked into the room prefab (each scene provides its own XR rig)
    private static readonly HashSet<string> SceneOnlyRootNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "XR Origin (XR Rig)",
        "XR Interaction Manager",
        "XR Device Simulator",
        "Directional Light",
        "Main Camera",
        "EventSystem"
    };

    static RoomThreePrefabPackager()
    {
        EditorApplication.delayCall += TryAutoPackageOnce;
    }

    private static void TryAutoPackageOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false) && AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
            return;

        Scene active = EditorSceneManager.GetActiveScene();
        bool isRoomThreeOpen = string.Equals(active.path, ScenePath, StringComparison.OrdinalIgnoreCase);

        if (!isRoomThreeOpen && active.isDirty)
        {
            Debug.Log("[RoomThreePrefabPackager] Another scene has unsaved changes. Save it and click 'Tools/EscapeRoom/Package RoomThree as Prefab'.");
            return;
        }

        EditorPrefs.SetBool(AppliedPrefKey, true);
        PackageInternal(promptIfOtherSceneDirty: false);
    }

    [MenuItem("Tools/EscapeRoom/Package RoomThree as Prefab")]
    public static void PackageRoomThreePrefab()
    {
        PackageInternal(promptIfOtherSceneDirty: true);
        EditorPrefs.SetBool(AppliedPrefKey, true);
    }

    private static void PackageInternal(bool promptIfOtherSceneDirty)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");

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

        GameObject roomRoot = null;
        List<GameObject> roomObjects = new List<GameObject>();

        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (rootGo.name == PrefabRootName)
            {
                roomRoot = rootGo;
                continue;
            }

            if (SceneOnlyRootNames.Contains(rootGo.name))
                continue;

            roomObjects.Add(rootGo);
        }

        if (roomRoot == null)
        {
            roomRoot = new GameObject(PrefabRootName);
            SceneManager.MoveGameObjectToScene(roomRoot, scene);
            roomRoot.transform.position = Vector3.zero;
            roomRoot.transform.rotation = Quaternion.identity;
            roomRoot.transform.localScale = Vector3.one;
        }
        else if (PrefabUtility.IsPartOfPrefabInstance(roomRoot))
        {
            // If already a prefab instance and user added new loose objects at root, unpack outermost to re-pack cleanly
            if (roomObjects.Count > 0)
                PrefabUtility.UnpackPrefabInstance(roomRoot, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
        }

        // Reparent all room objects under RoomThree_Root keeping world positions intact
        foreach (GameObject go in roomObjects)
        {
            go.transform.SetParent(roomRoot.transform, worldPositionStays: true);
        }

        // Attach automatic RoomThreeLightingZone so RoomThree_Root preserves its low-light mood in any scene
        if (roomRoot.GetComponent<RoomThreeLightingZone>() == null)
            roomRoot.AddComponent<RoomThreeLightingZone>();

        // Ensure Entry_Wall_West is removed & greybox PlayerSpawn_Marker arrow is hidden
        RemoveEntryWestWall(roomRoot);
        HideSpawnMarker(roomRoot);

        // Ensure KeypadController.onPinCorrect -> HingedExitDoorController.UnlockDoor() is cleanly wired inside RoomThree_Root
        EnsureInternalPuzzleWiring(roomRoot);

        // If RoomThree_Root is already a PrefabInstance of PrefabPath and no loose root objects were added,
        // apply changes cleanly via PrefabUtility.LoadPrefabContents
        GameObject savedPrefab;
        if (PrefabUtility.IsPartOfPrefabInstance(roomRoot) &&
            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(roomRoot) == PrefabPath &&
            roomObjects.Count == 0)
        {
            GameObject prefabContents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                RemoveEntryWestWall(prefabContents);
                HideSpawnMarker(prefabContents);
                if (prefabContents.GetComponent<RoomThreeLightingZone>() == null)
                    prefabContents.AddComponent<RoomThreeLightingZone>();
                AudioSource leftoverAmbient = prefabContents.GetComponent<AudioSource>();
                if (leftoverAmbient != null)
                    UnityEngine.Object.DestroyImmediate(leftoverAmbient);
                EnsureInternalPuzzleWiring(prefabContents);
                PrefabUtility.SaveAsPrefabAsset(prefabContents, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabContents);
            }
            savedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
        else
        {
            bool success;
            savedPrefab = PrefabUtility.SaveAsPrefabAssetAndConnect(
                roomRoot,
                PrefabPath,
                InteractionMode.AutomatedAction,
                out success);

            if (!success || savedPrefab == null)
                throw new IOException("Failed to save RoomThree_Root prefab at " + PrefabPath);
        }

        // Verify internal wiring survived prefab serialization cleanly
        VerifySavedPrefab(savedPrefab);

        EditorSceneManager.MarkSceneDirty(scene);
        bool sceneSaved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!sceneSaved)
            throw new IOException("Failed to save scene: " + ScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.activeObject = savedPrefab;
        EditorGUIUtility.PingObject(savedPrefab);
        Debug.Log($"[RoomThreePrefabPackager] Successfully packaged '{PrefabPath}' ({savedPrefab.transform.childCount} child groups) and connected RoomThree.unity!");
    }

    private static void RemoveEntryWestWall(GameObject root)
    {
        if (root == null)
            return;

        Transform walls = root.transform.Find("RoomThree_Greybox/Walls");
        if (walls == null)
            return;

        Transform westWall = walls.Find("Entry_Wall_West");
        if (westWall != null && !PrefabUtility.IsPartOfPrefabInstance(westWall.gameObject))
            UnityEngine.Object.DestroyImmediate(westWall.gameObject);
    }

    private static void HideSpawnMarker(GameObject root)
    {
        if (root == null)
            return;

        Transform marker = root.transform.Find("RoomThree_Greybox/Markers/PlayerSpawn_Marker");
        if (marker != null && marker.gameObject.activeSelf)
            marker.gameObject.SetActive(false);
    }

    private static void EnsureInternalPuzzleWiring(GameObject roomRoot)
    {
        KeypadController keypad = roomRoot.GetComponentInChildren<KeypadController>(true);
        HingedExitDoorController door = roomRoot.GetComponentInChildren<HingedExitDoorController>(true);

        if (keypad == null || door == null)
            return;

        int count = keypad.onPinCorrect.GetPersistentEventCount();
        for (int i = count - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(keypad.onPinCorrect, i);

        UnityEventTools.AddPersistentListener(keypad.onPinCorrect, door.UnlockDoor);
        EditorUtility.SetDirty(keypad);
    }

    private static void VerifySavedPrefab(GameObject prefabAsset)
    {
        KeypadController keypad = prefabAsset.GetComponentInChildren<KeypadController>(true);
        HingedExitDoorController door = prefabAsset.GetComponentInChildren<HingedExitDoorController>(true);

        if (keypad != null && door != null)
        {
            int listenerCount = keypad.onPinCorrect.GetPersistentEventCount();
            UnityEngine.Object target = listenerCount > 0 ? keypad.onPinCorrect.GetPersistentTarget(0) : null;
            if (target != door)
            {
                Debug.LogWarning("[RoomThreePrefabPackager] Re-linking Keypad -> Door inside prefab asset directly...");
                GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
                try
                {
                    EnsureInternalPuzzleWiring(contents);
                    PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }
        }
    }
}
