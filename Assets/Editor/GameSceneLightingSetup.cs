using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Applies Room Three's realistic dark indoor lighting environment globally across GameScene.unity:
/// - Disables Directional Light(s) so outdoor sunlight stops leaking through interior walls.
/// - Removes Skybox and switches Ambient lighting to Room Three's dark Trilight values
///   with low reflection intensity (0.15), letting each room's real Point/Spot lights drive the look.
/// </summary>
[InitializeOnLoad]
public static class GameSceneLightingSetup
{
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";
    private const string AppliedPrefKey = "EscapeRoom_GameScene_DarkLighting_v1";

    // Exact RoomThree.unity / RoomThreeLightingZone interior lighting values
    private static readonly Color DimSkyColor = new Color(0.055f, 0.062f, 0.080f, 1f);
    private static readonly Color DimEquatorColor = new Color(0.038f, 0.042f, 0.052f, 1f);
    private static readonly Color DimGroundColor = new Color(0.022f, 0.024f, 0.030f, 1f);
    private const float DimReflectionIntensity = 0.15f;

    static GameSceneLightingSetup()
    {
        EditorApplication.delayCall += TryAutoApplyOnce;
    }

    private static void TryAutoApplyOnce()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false))
            return;

        Scene active = EditorSceneManager.GetActiveScene();
        if (active.isDirty)
        {
            Debug.Log("[GameSceneLightingSetup] Aktif sahnede kaydedilmemiş değişiklikler var. " +
                      "Kaydedip 'Tools/EscapeRoom/Apply Dark Indoor Lighting (GameScene)' menüsünü çalıştırın.");
            return;
        }

        string previousScenePath = active.path;
        EditorPrefs.SetBool(AppliedPrefKey, true);

        try
        {
            ApplyDarkLighting(interactive: false);

            if (!string.IsNullOrEmpty(previousScenePath) &&
                !string.Equals(previousScenePath, GameScenePath, StringComparison.OrdinalIgnoreCase))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[GameSceneLightingSetup] Otomatik karanlık ışıklandırma uygulanamadı: " + ex);
        }
    }

    [MenuItem("Tools/EscapeRoom/Apply Dark Indoor Lighting (GameScene)")]
    public static void MenuApplyDarkLighting()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EditorPrefs.SetBool(AppliedPrefKey, true);
        ApplyDarkLighting(interactive: true);
    }

    private static void ApplyDarkLighting(bool interactive)
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
            throw new InvalidOperationException("Failed to open scene: " + GameScenePath);

        int disabledDirLights = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Light light in root.GetComponentsInChildren<Light>(true))
            {
                if (light.type == LightType.Directional && light.gameObject.activeSelf)
                {
                    light.gameObject.SetActive(false);
                    EditorUtility.SetDirty(light.gameObject);
                    disabledDirLights++;
                }
            }
        }

        RenderSettings.skybox = null;
        RenderSettings.sun = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = DimSkyColor;
        RenderSettings.ambientEquatorColor = DimEquatorColor;
        RenderSettings.ambientGroundColor = DimGroundColor;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.reflectionIntensity = DimReflectionIntensity;

        DynamicGI.UpdateEnvironment();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[GameSceneLightingSetup] Oda 3 karanlık iç mekân ışıklandırması tüm GameScene'e uygulandı " +
                  $"(Devre dışı bırakılan Directional Light: {disabledDirLights}).");

        if (interactive)
        {
            EditorUtility.DisplayDialog(
                "Karanlık İç Mekân Işıklandırması Uygulandı",
                "GameScene'deki Skybox ve Directional Light kapatılıp Oda 3'ün karanlık Trilight ortam ışığı tüm odalara uygulandı.\n\n" +
                "Artık her oda yalnızca kendi iç Point/Spot ışık kaynaklarıyla aydınlanıyor.",
                "Tamam");
        }
    }
}
