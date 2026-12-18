using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Wires the synthesized Room Three WAV sound effects into ClueBox_Root.prefab, Keypad_Root.prefab,
/// and the active instances (including HingedExitDoorController) in RoomThree.unity.
/// </summary>
[InitializeOnLoad]
public static class RoomThreeAudioSetup
{
    private const string ScenePath = "Assets/Scenes/RoomThree.unity";
    private const string ClueBoxPrefabPath = "Assets/Prefabs/ClueBox_Root.prefab";
    private const string KeypadPrefabPath = "Assets/Prefabs/Keypad_Root.prefab";

    private const string LeverPullClipPath = "Assets/Audio/roomThree_lever_pull.wav";
    private const string KeypadBeepClipPath = "Assets/Audio/roomThree_keypad_beep.wav";
    private const string KeypadOpenClipPath = "Assets/Audio/roomThree_keypad_open.wav";
    private const string KeypadErrorClipPath = "Assets/Audio/roomThree_keypad_error.wav";
    private const string DoorLockedClipPath = "Assets/Audio/roomThree_door_locked.wav";
    private const string DoorOpenClipPath = "Assets/Audio/roomThree_door_open.wav";

    private const string AppliedPrefKey = "EscapeRoom_RoomThree_AudioWired_v1";

    static RoomThreeAudioSetup()
    {
        EditorApplication.delayCall += TryAutoApplyOnce;
    }

    private static void TryAutoApplyOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false))
            return;

        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), LeverPullClipPath)))
            return;

        Scene active = EditorSceneManager.GetActiveScene();
        bool isRoomThreeOpen = string.Equals(active.path, ScenePath, StringComparison.OrdinalIgnoreCase);

        if (!isRoomThreeOpen && active.isDirty)
        {
            Debug.Log("[RoomThreeAudioSetup] Another scene has unsaved changes. Save it and click 'Tools/EscapeRoom/Wire RoomThree Audio'.");
            return;
        }

        EditorPrefs.SetBool(AppliedPrefKey, true);
        WireAudioInternal(promptIfOtherSceneDirty: false);
    }

    [MenuItem("Tools/EscapeRoom/Wire RoomThree Audio")]
    public static void WireRoomThreeAudio()
    {
        WireAudioInternal(promptIfOtherSceneDirty: true);
        EditorPrefs.SetBool(AppliedPrefKey, true);
    }

    private static void WireAudioInternal(bool promptIfOtherSceneDirty)
    {
        AudioClip leverPullClip  = ImportAndLoadClip(LeverPullClipPath);
        AudioClip keypadBeepClip = ImportAndLoadClip(KeypadBeepClipPath);
        AudioClip keypadOpenClip = ImportAndLoadClip(KeypadOpenClipPath);
        AudioClip keypadErrClip  = ImportAndLoadClip(KeypadErrorClipPath);
        AudioClip doorLockedClip = ImportAndLoadClip(DoorLockedClipPath);
        AudioClip doorOpenClip   = ImportAndLoadClip(DoorOpenClipPath);

        // 1. Wire directly into ClueBox_Root.prefab & Keypad_Root.prefab so all instances inherit cleanly
        WireClueBoxPrefab(leverPullClip);
        WireKeypadPrefab(keypadBeepClip, keypadOpenClip, keypadErrClip);

        // 2. Wire into RoomThree.unity scene instances (ClueBox, Keypad, and HingedExitDoor)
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

        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            foreach (ClueLeverBox lever in rootGo.GetComponentsInChildren<ClueLeverBox>(true))
            {
                WireLeverComponent(lever, leverPullClip);
                PrefabUtility.RecordPrefabInstancePropertyModifications(lever);
            }

            foreach (KeypadController keypad in rootGo.GetComponentsInChildren<KeypadController>(true))
            {
                WireKeypadComponent(keypad, keypadBeepClip, keypadOpenClip, keypadErrClip);
                PrefabUtility.RecordPrefabInstancePropertyModifications(keypad);
            }

            foreach (HingedExitDoorController door in rootGo.GetComponentsInChildren<HingedExitDoorController>(true))
            {
                SerializedObject so = new SerializedObject(door);
                if (doorLockedClip != null)
                    so.FindProperty("lockedClip").objectReferenceValue = doorLockedClip;
                if (doorOpenClip != null)
                    so.FindProperty("openClip").objectReferenceValue = doorOpenClip;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(door);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
            throw new IOException("Failed to save scene: " + ScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[RoomThreeAudioSetup] Wired lever pull, keypad beep/OPEN/ERR, and exit door locked/open 3D audio clips in RoomThree.unity.");
    }

    private static void WireClueBoxPrefab(AudioClip leverPullClip)
    {
        if (leverPullClip == null || AssetDatabase.LoadAssetAtPath<GameObject>(ClueBoxPrefabPath) == null)
            return;

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(ClueBoxPrefabPath);
        try
        {
            ClueLeverBox lever = prefabRoot.GetComponentInChildren<ClueLeverBox>(true);
            if (lever != null)
            {
                WireLeverComponent(lever, leverPullClip);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, ClueBoxPrefabPath);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void WireKeypadPrefab(AudioClip beep, AudioClip open, AudioClip err)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(KeypadPrefabPath) == null)
            return;

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(KeypadPrefabPath);
        try
        {
            KeypadController keypad = prefabRoot.GetComponentInChildren<KeypadController>(true);
            if (keypad != null)
            {
                WireKeypadComponent(keypad, beep, open, err);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, KeypadPrefabPath);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void WireLeverComponent(ClueLeverBox lever, AudioClip leverPullClip)
    {
        if (lever == null || leverPullClip == null)
            return;

        SerializedObject so = new SerializedObject(lever);
        so.FindProperty("leverPullClip").objectReferenceValue = leverPullClip;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(lever);
    }

    private static void WireKeypadComponent(KeypadController keypad, AudioClip beep, AudioClip open, AudioClip err)
    {
        if (keypad == null)
            return;

        SerializedObject so = new SerializedObject(keypad);
        if (beep != null) so.FindProperty("keyPressClip").objectReferenceValue = beep;
        if (open != null) so.FindProperty("pinCorrectClip").objectReferenceValue = open;
        if (err != null)  so.FindProperty("pinWrongClip").objectReferenceValue = err;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(keypad);
    }

    private static AudioClip ImportAndLoadClip(string assetPath)
    {
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
    }
}
