using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Enables filmic ACES Tonemapping and subtle VR-friendly Bloom on DefaultVolumeProfile.asset
/// and turns on Render Post Processing on the XR Main Camera so the effect renders in both
/// Game View and VR headsets across MainMenu and GameScene.
/// </summary>
[InitializeOnLoad]
public static class PostProcessingSetup
{
    private const string DefaultVolumeProfilePath = "Assets/Settings/DefaultVolumeProfile.asset";
    private const string XROriginPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string AppliedPrefKey = "EscapeRoom_PostProcessing_ACES_Bloom_v1";

    static PostProcessingSetup()
    {
        EditorApplication.delayCall += TryAutoApplyOnce;
    }

    private static void TryAutoApplyOnce()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false))
            return;

        EditorPrefs.SetBool(AppliedPrefKey, true);

        try
        {
            ApplyPostProcessing(interactive: false);
        }
        catch (Exception ex)
        {
            EditorPrefs.SetBool(AppliedPrefKey, false);
            Debug.LogError("[PostProcessingSetup] ACES Tonemapping ve Bloom uygulanamadı: " + ex);
        }
    }

    [MenuItem("Tools/EscapeRoom/Enable ACES Tonemapping and Bloom")]
    public static void MenuApplyPostProcessing()
    {
        EditorPrefs.SetBool(AppliedPrefKey, true);
        ApplyPostProcessing(interactive: true);
    }

    private static void ApplyPostProcessing(bool interactive)
    {
        // 1) Configure DefaultVolumeProfile.asset (used globally by PC_RPAsset & Mobile_RPAsset)
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DefaultVolumeProfilePath);
        if (profile == null)
            throw new InvalidOperationException("Could not load DefaultVolumeProfile at: " + DefaultVolumeProfilePath);

        if (!profile.TryGet(out Tonemapping tonemapping))
            tonemapping = profile.Add<Tonemapping>(true);

        tonemapping.active = true;
        tonemapping.mode.overrideState = true;
        tonemapping.mode.value = TonemappingMode.ACES;
        EditorUtility.SetDirty(tonemapping);

        if (!profile.TryGet(out Bloom bloom))
            bloom = profile.Add<Bloom>(true);

        bloom.active = true;
        bloom.threshold.overrideState = true;
        bloom.threshold.value = 1.05f;
        bloom.intensity.overrideState = true;
        bloom.intensity.value = 0.28f;
        bloom.scatter.overrideState = true;
        bloom.scatter.value = 0.62f;
        bloom.highQualityFiltering.overrideState = true;
        bloom.highQualityFiltering.value = true;
        EditorUtility.SetDirty(bloom);

        // Subtle exposure lift (+0.12 EV) so ACES filmic contrast doesn't over-darken dim rooms
        if (!profile.TryGet(out ColorAdjustments colorAdj))
            colorAdj = profile.Add<ColorAdjustments>(true);

        colorAdj.active = true;
        colorAdj.postExposure.overrideState = true;
        colorAdj.postExposure.value = 0.12f;
        EditorUtility.SetDirty(colorAdj);

        EditorUtility.SetDirty(profile);

        // 2) Enable Render Post Processing on XR Origin prefab's Main Camera
        int updatedCameras = 0;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(XROriginPrefabPath) != null)
        {
            GameObject xrRoot = PrefabUtility.LoadPrefabContents(XROriginPrefabPath);
            if (xrRoot != null)
            {
                try
                {
                    updatedCameras += EnablePostProcessingOnCameras(xrRoot);
                    PrefabUtility.SaveAsPrefabAsset(xrRoot, XROriginPrefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(xrRoot);
                }
            }
        }

        // 3) Also ensure cameras in currently active scene (and MainMenu/GameScene if clean) have Post Processing on
        updatedCameras += EnsureSceneCamerasPostProcessing(GameScenePath);
        updatedCameras += EnsureSceneCamerasPostProcessing(MainMenuScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        SceneView.RepaintAll();

        Debug.Log(
            $"[PostProcessingSetup] ACES Tonemapping ve VR uyumlu Bloom aktif edildi " +
            $"(Threshold=1.05, Intensity=0.28, Scatter=0.62, PostExposure=+0.12, Güncellenen Kamera={updatedCameras}).");

        if (interactive)
        {
            EditorUtility.DisplayDialog(
                "ACES Tonemapping & Bloom Aktif Edildi",
                "• DefaultVolumeProfile üzerinde Tonemapping -> ACES açıldı.\n" +
                "• VR dostu yumuşak Bloom (Threshold: 1.05, Intensity: 0.28) açıldı.\n" +
                "• Karanlık odaların aşırı kararmaması için +0.12 Post Exposure dengelendi.\n" +
                "• XR Main Camera üzerinde Render Post Processing aktif edildi.",
                "Tamam");
        }
    }

    private static int EnablePostProcessingOnCameras(GameObject root)
    {
        int count = 0;
        Camera[] cameras = root.GetComponentsInChildren<Camera>(true);
        foreach (Camera cam in cameras)
        {
            if (cam == null)
                continue;

            UniversalAdditionalCameraData data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null)
                data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();

            if (!data.renderPostProcessing)
            {
                data.renderPostProcessing = true;
                EditorUtility.SetDirty(data);
                EditorUtility.SetDirty(cam.gameObject);
                count++;
            }
        }
        return count;
    }

    private static int EnsureSceneCamerasPostProcessing(string scenePath)
    {
        Scene active = EditorSceneManager.GetActiveScene();
        bool isAlreadyOpen = string.Equals(active.path, scenePath, StringComparison.OrdinalIgnoreCase);
        bool openedTemp = false;
        string previousPath = active.path;

        Scene target = active;
        if (!isAlreadyOpen)
        {
            if (active.isDirty || AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
                return 0;

            target = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            openedTemp = true;
        }

        if (!target.IsValid())
            return 0;

        bool wasDirty = target.isDirty;
        int updated = 0;
        foreach (GameObject rootGo in target.GetRootGameObjects())
        {
            updated += EnablePostProcessingOnCameras(rootGo);
        }

        if (updated > 0)
        {
            EditorSceneManager.MarkSceneDirty(target);
            if (!wasDirty || openedTemp)
                EditorSceneManager.SaveScene(target);
        }

        if (openedTemp && !string.IsNullOrEmpty(previousPath) &&
            !string.Equals(previousPath, scenePath, StringComparison.OrdinalIgnoreCase))
        {
            EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
        }

        return updated;
    }
}
