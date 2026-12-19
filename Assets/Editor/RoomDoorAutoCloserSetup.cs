using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Configures Room1_DoorAutoCloser in GameScene.unity so Room 1's sliding door slams shut
/// immediately behind the player once they enter Room 3 (and removes any legacy Room3_DoorAutoCloser).
/// </summary>
[InitializeOnLoad]
public static class RoomDoorAutoCloserSetup
{
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";
    private const string AppliedPrefKey = "EscapeRoom_DoorAutoClosers_Setup_v2";

    private const string Room1CloserName = "Room1_DoorAutoCloser";
    private const string Room3CloserName = "Room3_DoorAutoCloser";

    static RoomDoorAutoCloserSetup()
    {
        EditorApplication.delayCall += TryAutoSetupOnce;
    }

    private static void TryAutoSetupOnce()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false))
            return;

        Scene active = EditorSceneManager.GetActiveScene();
        if (active.isDirty)
        {
            Debug.Log("[RoomDoorAutoCloserSetup] Aktif sahnede kaydedilmemiş değişiklikler var. " +
                      "Kaydedip 'Tools/EscapeRoom/Setup Room 1 Door Auto-Closer (GameScene)' menüsünü çalıştırın.");
            return;
        }

        string previousScenePath = active.path;
        EditorPrefs.SetBool(AppliedPrefKey, true);

        try
        {
            RunSetup(interactive: false);

            if (!string.IsNullOrEmpty(previousScenePath) &&
                !string.Equals(previousScenePath, GameScenePath, StringComparison.OrdinalIgnoreCase))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[RoomDoorAutoCloserSetup] Otomatik kurulum başarısız: " + ex);
        }
    }

    [MenuItem("Tools/EscapeRoom/Setup Room 1 Door Auto-Closer (GameScene)")]
    public static void MenuSetup()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EditorPrefs.SetBool(AppliedPrefKey, true);
        RunSetup(interactive: true);
    }

    private static void RunSetup(bool interactive)
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
            throw new InvalidOperationException("Failed to open scene: " + GameScenePath);

        // Remove Room 3 -> Room 2 auto-closer if it exists from an earlier setup.
        GameObject oldRoom3Closer = FindRoot(scene, Room3CloserName);
        if (oldRoom3Closer != null)
        {
            UnityEngine.Object.DestroyImmediate(oldRoom3Closer);
            Debug.Log("[RoomDoorAutoCloserSetup] Room3_DoorAutoCloser sahneden kaldırıldı.");
        }

        GameObject roomOne = FindRoot(scene, "RoomOne_Root");
        SlidingDoorController room1Door = roomOne != null
            ? roomOne.GetComponentInChildren<SlidingDoorController>(true)
            : null;

        if (room1Door == null)
            throw new InvalidOperationException("Could not find SlidingDoorController inside RoomOne_Root.");

        // Room 1 Door is at Z = 11.0 (back face 11.20), transition frame at Z = 11.52.
        // Trigger zone spans Z = 12.1 .. 20.3 so as soon as the player steps/teleports into Room 3,
        // the door snaps shut immediately behind them with no chance to walk back.
        RoomDoorAutoCloser closer1 = EnsureAutoCloser(
            scene,
            Room1CloserName,
            worldCenter: new Vector3(1.14f, 1.80f, 16.20f),
            triggerSize: new Vector3(18.0f, 4.0f, 8.2f));

        SerializedObject so = new SerializedObject(closer1);
        so.FindProperty("slidingDoor").objectReferenceValue = room1Door;
        so.FindProperty("closeImmediately").boolValue = true;
        so.FindProperty("triggerOnce").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(closer1);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log("[RoomDoorAutoCloserSetup] Room1_DoorAutoCloser anında kapanacak şekilde güncellendi.");

        if (interactive)
        {
            EditorUtility.DisplayDialog(
                "Oda 1 Kapı Kapanma Güncellendi",
                "• Room1_DoorAutoCloser: Oyuncu Oda 3'e geçtiği anda Oda 1 kapısı animasyonsuz, anında kapanır.\n" +
                "• Room3_DoorAutoCloser: Kaldırıldı.",
                "Tamam");
        }
    }

    private static RoomDoorAutoCloser EnsureAutoCloser(
        Scene scene,
        string objectName,
        Vector3 worldCenter,
        Vector3 triggerSize)
    {
        GameObject go = FindRoot(scene, objectName);
        if (go == null)
        {
            go = new GameObject(objectName);
            SceneManager.MoveGameObjectToScene(go, scene);
        }

        go.transform.position = worldCenter;
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        GameObjectUtility.SetStaticEditorFlags(go, 0);

        RoomDoorAutoCloser closer = go.GetComponent<RoomDoorAutoCloser>();
        if (closer == null)
            closer = go.AddComponent<RoomDoorAutoCloser>();

        SerializedObject so = new SerializedObject(closer);
        so.FindProperty("triggerSize").vector3Value = triggerSize;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(closer);
        EditorUtility.SetDirty(go);
        return closer;
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name)
                return root;
        }
        return null;
    }
}
