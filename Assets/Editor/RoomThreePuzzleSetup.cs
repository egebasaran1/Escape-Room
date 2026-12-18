using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sets up the complete Room Three escape puzzle in RoomThree.unity:
/// 1. Places the table (masa.fbx) + ClueBox_Root inside the Middle Side Room facing the doorway.
/// 2. Sets the Clue_Paper TMP text to "4420".
/// 3. Mounts Keypad_Root flush on the East wall right beside ExitDoor_Root (facing -X into the room)
///    with correctPin = "4420".
/// 4. Locks HingedExitDoorController (startLocked = true) and wires KeypadController.onPinCorrect
///    -> HingedExitDoorController.UnlockDoor().
/// </summary>
[InitializeOnLoad]
public static class RoomThreePuzzleSetup
{
    private const string ScenePath = "Assets/Scenes/RoomThree.unity";
    private const string CustomTablePrefabPath = "Assets/Prefabs/RoomThree_Table.prefab";
    private const string TablePrefabPath = "Assets/Prefabs/masa.fbx";
    private const string ClueBoxPrefabPath = "Assets/Prefabs/ClueBox_Root.prefab";
    private const string KeypadPrefabPath = "Assets/Prefabs/Keypad_Root.prefab";

    private const string PuzzleGroupName = "RoomThree_Puzzle";
    private const string LegacyHolderName = "_ExistingProps_Inactive";
    private const string GreyboxRootName = "RoomThree_Greybox";
    private const string AppliedPrefKey = "EscapeRoom_RoomThree_Puzzle_4420_v1";

    private const string RoomPinCode = "4420";

    // Middle Side Room interior: X in [4.0..9.6], Z in [6.4..10.0], North doorway at X in [5.4..7.0], Z = 10.0
    private static readonly Vector3 TableBasePos = new Vector3(6.6f, 0f, 7.25f);

    // East Square Room East wall interior face: X = 21.20, ExitDoor opening Z in [3.50..5.10]
    // Keypad Cube thickness = 0.05 (half = 0.025), Canvas faces local -Z -> Y=90° makes -Z point West (-X) into room!
    private static readonly Vector3 KeypadWorldPos = new Vector3(21.172f, 1.38f, 3.08f);
    private static readonly Quaternion KeypadWorldRot = Quaternion.Euler(0f, 90f, 0f);

    static RoomThreePuzzleSetup()
    {
        EditorApplication.delayCall += TryAutoApplyOnce;
    }

    private static void TryAutoApplyOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false))
            return;

        Scene active = EditorSceneManager.GetActiveScene();
        bool isRoomThreeOpen = string.Equals(active.path, ScenePath, StringComparison.OrdinalIgnoreCase);

        if (!isRoomThreeOpen && active.isDirty)
        {
            Debug.Log("[RoomThreePuzzleSetup] Another scene has unsaved changes. Save it and click 'Tools/EscapeRoom/Setup RoomThree Puzzle (PIN 4420)'.");
            return;
        }

        EditorPrefs.SetBool(AppliedPrefKey, true);
        SetupPuzzleInternal(promptIfOtherSceneDirty: false);
    }

    [MenuItem("Tools/EscapeRoom/Setup RoomThree Puzzle (PIN 4420)")]
    public static void SetupRoomThreePuzzle()
    {
        SetupPuzzleInternal(promptIfOtherSceneDirty: true);
        EditorPrefs.SetBool(AppliedPrefKey, true);
    }

    private static void SetupPuzzleInternal(bool promptIfOtherSceneDirty)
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

        GameObject tablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CustomTablePrefabPath)
            ?? AssetDatabase.LoadAssetAtPath<GameObject>(TablePrefabPath);
        GameObject clueBoxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ClueBoxPrefabPath);
        GameObject keypadPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KeypadPrefabPath);

        if (clueBoxPrefab == null)
            throw new FileNotFoundException("ClueBox_Root prefab not found at " + ClueBoxPrefabPath);
        if (keypadPrefab == null)
            throw new FileNotFoundException("Keypad_Root prefab not found at " + KeypadPrefabPath);

        // Clean previous puzzle container & stashed legacy duplicates
        HingedExitDoorController doorCtrl = null;
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (rootGo.name == PuzzleGroupName || rootGo.name == LegacyHolderName)
            {
                UnityEngine.Object.DestroyImmediate(rootGo);
                continue;
            }

            if (rootGo.name == GreyboxRootName)
                doorCtrl = rootGo.GetComponentInChildren<HingedExitDoorController>(true);
        }

        GameObject puzzleGroup = new GameObject(PuzzleGroupName);
        SceneManager.MoveGameObjectToScene(puzzleGroup, scene);

        // 1. Place Table (masa) grounded cleanly at Y = 0 inside Middle Side Room
        float tabletopY = 0.78f;
        Vector3 tableCenterXZ = TableBasePos;

        if (tablePrefab != null)
        {
            GameObject tableGo = PrefabUtility.InstantiatePrefab(tablePrefab, scene) as GameObject;
            if (tableGo != null)
            {
                tableGo.name = "MiddleRoom_Table";
                tableGo.transform.SetParent(puzzleGroup.transform, false);
                tableGo.transform.position = TableBasePos;
                tableGo.transform.rotation = Quaternion.identity;

                if (TryComputeRendererBounds(tableGo, out Bounds tb))
                {
                    // Ground table legs cleanly to Y = 0
                    float deltaY = -tb.min.y;
                    tableGo.transform.position += new Vector3(0f, deltaY, 0f);
                    tabletopY = tb.max.y + deltaY;
                    tableCenterXZ = new Vector3(tb.center.x, 0f, tb.center.z);

                    // Ensure solid collider on table so dropped Clue_Paper lands on tabletop
                    if (tableGo.GetComponentInChildren<Collider>() == null)
                    {
                        BoxCollider col = tableGo.AddComponent<BoxCollider>();
                        Vector3 localCenter = tableGo.transform.InverseTransformPoint(new Vector3(tb.center.x, tb.center.y + deltaY, tb.center.z));
                        Vector3 ls = tableGo.transform.lossyScale;
                        col.center = localCenter;
                        col.size = new Vector3(
                            Mathf.Abs(ls.x) > 1e-4f ? tb.size.x / Mathf.Abs(ls.x) : tb.size.x,
                            Mathf.Abs(ls.y) > 1e-4f ? tb.size.y / Mathf.Abs(ls.y) : tb.size.y,
                            Mathf.Abs(ls.z) > 1e-4f ? tb.size.z / Mathf.Abs(ls.z) : tb.size.z);
                    }
                }
            }
        }
        else
        {
            // Fallback greybox pedestal table if masa.fbx is ever missing
            GameObject fallbackTable = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallbackTable.name = "MiddleRoom_Table";
            fallbackTable.transform.SetParent(puzzleGroup.transform, false);
            fallbackTable.transform.position = new Vector3(TableBasePos.x, tabletopY * 0.5f, TableBasePos.z);
            fallbackTable.transform.localScale = new Vector3(1.2f, tabletopY, 0.7f);
        }

        // 2. Place ClueBox_Root on top of table, rotated 180° so front (-Z) faces North doorway (+Z)
        //    and paper exit (+X local -> -X world) slides cleanly onto the right side of the tabletop.
        GameObject clueBoxGo = PrefabUtility.InstantiatePrefab(clueBoxPrefab, scene) as GameObject;
        if (clueBoxGo != null)
        {
            clueBoxGo.name = "ClueBox_Root";
            clueBoxGo.transform.SetParent(puzzleGroup.transform, false);
            clueBoxGo.transform.position = new Vector3(tableCenterXZ.x + 0.10f, tabletopY + 0.002f, tableCenterXZ.z);
            clueBoxGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            // Set Clue_Paper TMP code to "4420"
            Transform cluePaper = clueBoxGo.transform.Find("Clue_Paper");
            TMP_Text[] texts = cluePaper != null
                ? cluePaper.GetComponentsInChildren<TMP_Text>(true)
                : clueBoxGo.GetComponentsInChildren<TMP_Text>(true);

            foreach (TMP_Text tmp in texts)
            {
                SerializedObject tmpSo = new SerializedObject(tmp);
                SerializedProperty textProp = tmpSo.FindProperty("m_text");
                if (textProp != null)
                {
                    textProp.stringValue = RoomPinCode;
                    tmpSo.ApplyModifiedPropertiesWithoutUndo();
                }
                tmp.text = RoomPinCode;
                PrefabUtility.RecordPrefabInstancePropertyModifications(tmp);
                EditorUtility.SetDirty(tmp);
            }

            PrefabUtility.RecordPrefabInstancePropertyModifications(clueBoxGo.transform);
        }

        // 3. Place Keypad_Root flush on the East wall next to the Exit Door handle, facing West (-X) into EastRoom
        GameObject keypadGo = PrefabUtility.InstantiatePrefab(keypadPrefab, scene) as GameObject;
        KeypadController keypadCtrl = null;
        if (keypadGo != null)
        {
            keypadGo.name = "Keypad_Root";
            keypadGo.transform.SetParent(puzzleGroup.transform, false);
            keypadGo.transform.position = KeypadWorldPos;
            keypadGo.transform.rotation = KeypadWorldRot;
            PrefabUtility.RecordPrefabInstancePropertyModifications(keypadGo.transform);

            keypadCtrl = keypadGo.GetComponentInChildren<KeypadController>(true);
            if (keypadCtrl != null)
            {
                SerializedObject kpSo = new SerializedObject(keypadCtrl);
                kpSo.FindProperty("correctPin").stringValue = RoomPinCode;
                kpSo.FindProperty("maxDigits").intValue = RoomPinCode.Length;
                kpSo.ApplyModifiedPropertiesWithoutUndo();

                // Remove any existing persistent listeners on onPinCorrect before adding cleanly
                if (doorCtrl != null)
                {
                    int existingCount = keypadCtrl.onPinCorrect.GetPersistentEventCount();
                    for (int i = existingCount - 1; i >= 0; i--)
                        UnityEventTools.RemovePersistentListener(keypadCtrl.onPinCorrect, i);

                    UnityEventTools.AddPersistentListener(keypadCtrl.onPinCorrect, doorCtrl.UnlockDoor);
                }

                PrefabUtility.RecordPrefabInstancePropertyModifications(keypadCtrl);
                EditorUtility.SetDirty(keypadCtrl);
            }
        }

        // 4. Lock the Hinged Exit Door so it requires PIN 4420 from Keypad_Root
        if (doorCtrl != null)
        {
            SerializedObject doorSo = new SerializedObject(doorCtrl);
            doorSo.FindProperty("startLocked").boolValue = true;
            doorSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(doorCtrl);
        }
        else
        {
            Debug.LogWarning("[RoomThreePuzzleSetup] HingedExitDoorController not found in RoomThree_Greybox; run 'Build RoomThree Hinged Exit Door' first, then re-run this setup.");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
            throw new IOException("Failed to save scene: " + ScenePath);

        AssetDatabase.SaveAssets();
        Selection.activeGameObject = puzzleGroup;
        Debug.Log($"[RoomThreePuzzleSetup] Placed ClueBox_Root (PIN {RoomPinCode}) in Middle Room, mounted Keypad_Root next to ExitDoor, locked door, and wired onPinCorrect -> UnlockDoor().");
    }

    private static bool TryComputeRendererBounds(GameObject root, out Bounds combined)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        combined = default;
        bool hasBounds = false;
        foreach (Renderer r in renderers)
        {
            if (!hasBounds)
            {
                combined = r.bounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(r.bounds);
            }
        }
        return hasBounds;
    }
}
