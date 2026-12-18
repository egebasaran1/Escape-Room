using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Places additional PendantLamp prefab instances across RoomThree.unity and dims all RoomThree
/// pendant lamps so they create moody, low-intensity warm pools while keeping TacticalFlashlight
/// as the primary light source. Does NOT modify PendantLamp.prefab (scene overrides only).
/// </summary>
[InitializeOnLoad]
public static class RoomThreePendantLampSetup
{
    private const string ScenePath = "Assets/Scenes/RoomThree.unity";
    private const string PendantLampPrefabPath = "Assets/Prefabs/PendantLamp.prefab";
    private const string LampGroupName = "RoomThree_PendantLamps";
    private const string AppliedPrefKey = "EscapeRoom_RoomThree_PendantLamps_v1";

    private static readonly Color DimWarmBulbColor = new Color(1.0f, 0.84f, 0.62f, 1f);

    static RoomThreePendantLampSetup()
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
            Debug.Log("[RoomThreePendantLampSetup] Another scene has unsaved changes. Save it and click 'Tools/EscapeRoom/Setup RoomThree Pendant Lamps'.");
            return;
        }

        EditorPrefs.SetBool(AppliedPrefKey, true);
        SetupPendantLampsInternal(promptIfOtherSceneDirty: false);
    }

    [MenuItem("Tools/EscapeRoom/Setup RoomThree Pendant Lamps")]
    public static void SetupPendantLamps()
    {
        SetupPendantLampsInternal(promptIfOtherSceneDirty: true);
        EditorPrefs.SetBool(AppliedPrefKey, true);
    }

    private static void SetupPendantLampsInternal(bool promptIfOtherSceneDirty)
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

        GameObject lampPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PendantLampPrefabPath);
        if (lampPrefab == null)
            throw new FileNotFoundException("Could not find PendantLamp prefab at " + PendantLampPrefabPath);

        // 1. Dim any user-placed PendantLamp already at scene root (preserving its exact position/cordLength)
        int dimmedExisting = 0;
        GameObject existingGroup = null;
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (rootGo.name == LampGroupName)
            {
                existingGroup = rootGo;
                continue;
            }

            if (rootGo.GetComponent<PendantLampController>() != null)
            {
                ConfigureLampDimness(rootGo, overrideCordLength: null, intensity: 1.05f, range: 5.2f, emissionIntensity: 0.72f);
                dimmedExisting++;
            }
        }

        // 2. Recreate the managed additional lamps container so re-running never duplicates lamps
        if (existingGroup != null)
            UnityEngine.Object.DestroyImmediate(existingGroup);

        GameObject group = new GameObject(LampGroupName);
        SceneManager.MoveGameObjectToScene(group, scene);

        // Carefully spaced dim warm pools leaving deep dark stretches for flashlight exploration
        (string name, Vector3 pos, float cordLen, float intensity, float range, float emission)[] lamps =
        {
            // Far north corner of West vertical corridor (acts as a faint distant beacon from entry)
            ("PendantLamp_WestCorridorNorth", new Vector3( 1.2f, 3.6f, 11.8f), 0.75f, 0.85f, 5.2f, 0.65f),

            // Top horizontal corridor midpoint (leaves dark shadow stretches before and after)
            ("PendantLamp_TopCorridorMid",    new Vector3( 9.8f, 3.6f, 12.4f), 0.75f, 0.85f, 5.2f, 0.65f),

            // Center of the Middle Side Room
            ("PendantLamp_MiddleRoom",        new Vector3( 6.8f, 3.6f,  8.2f), 0.85f, 0.90f, 5.5f, 0.68f),

            // Center of the large East Square Room (leaves outer walls & corners dark for flashlight)
            ("PendantLamp_EastRoomCenter",    new Vector3(16.2f, 3.6f,  4.3f), 0.85f, 1.05f, 6.5f, 0.72f),

            // Faint dim pool near the Exit Door on the east wall
            ("PendantLamp_ExitDoor",          new Vector3(20.1f, 3.6f,  4.3f), 0.65f, 0.75f, 4.5f, 0.60f),
        };

        foreach (var spec in lamps)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(lampPrefab, scene) as GameObject;
            if (instance == null)
                continue;

            instance.name = spec.name;
            instance.transform.SetParent(group.transform, false);
            instance.transform.position = spec.pos;
            instance.transform.rotation = Quaternion.identity;

            ConfigureLampDimness(instance, spec.cordLen, spec.intensity, spec.range, spec.emission);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
            throw new IOException("Failed to save scene: " + ScenePath);

        AssetDatabase.SaveAssets();
        Debug.Log($"[RoomThreePendantLampSetup] Dimmed {dimmedExisting} existing lamp(s) and added {lamps.Length} dim PendantLamps to RoomThree.unity.");
    }

    private static void ConfigureLampDimness(
        GameObject lampGo,
        float? overrideCordLength,
        float intensity,
        float range,
        float emissionIntensity)
    {
        PendantLampController ctrl = lampGo.GetComponent<PendantLampController>();
        if (ctrl != null)
        {
            SerializedObject ctrlSo = new SerializedObject(ctrl);
            if (overrideCordLength.HasValue)
                ctrlSo.FindProperty("cordLength").floatValue = overrideCordLength.Value;

            ctrlSo.FindProperty("useCustomColor").boolValue = true;
            ctrlSo.FindProperty("bulbColor").colorValue = DimWarmBulbColor;
            ctrlSo.FindProperty("emissionIntensity").floatValue = emissionIntensity;
            ctrlSo.FindProperty("lightTintStrength").floatValue = 0.85f;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            if (overrideCordLength.HasValue)
                ctrl.SetCordLength(overrideCordLength.Value);
            ctrl.SetBulbColor(DimWarmBulbColor);
            PrefabUtility.RecordPrefabInstancePropertyModifications(ctrl);
            EditorUtility.SetDirty(ctrl);
        }

        Light lampLight = lampGo.GetComponentInChildren<Light>(true);
        if (lampLight != null)
        {
            SerializedObject lightSo = new SerializedObject(lampLight);
            lightSo.FindProperty("m_Intensity").floatValue = intensity;
            lightSo.FindProperty("m_Range").floatValue = range;
            lightSo.FindProperty("m_Color").colorValue = DimWarmBulbColor;
            lightSo.FindProperty("m_Shadows.m_Type").intValue = (int)LightShadows.None;
            lightSo.ApplyModifiedPropertiesWithoutUndo();

            lampLight.intensity = intensity;
            lampLight.range = range;
            lampLight.color = DimWarmBulbColor;
            lampLight.shadows = LightShadows.None;
            PrefabUtility.RecordPrefabInstancePropertyModifications(lampLight);
            EditorUtility.SetDirty(lampLight);
        }

        PrefabUtility.RecordPrefabInstancePropertyModifications(lampGo);
    }
}
