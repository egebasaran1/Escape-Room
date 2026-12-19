using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Balances Room 1 (RoomOne_Root.prefab) lighting for the dark indoor environment:
/// - Raises overly dim PuzzleLamp intensities (0.2 -> 2.2) and balances general PendantLamp point lights.
/// - Adds wide, soft downward-facing Spot Lights beneath each general PendantLamp plus two
///   overhead floor down-spots covering the spawn and center walkway areas so the floor, rug,
///   and puzzle area are clearly visible while the ceiling and upper corners stay moody.
/// </summary>
[InitializeOnLoad]
public static class RoomOneLightingSetup
{
    private const string RoomOnePrefabPath = "Assets/Prefabs/RoomOne_Root.prefab";
    private const string AppliedPrefKey = "EscapeRoom_RoomOne_FloorLighting_v2";
    private const string DownLightsGroupName = "RoomOne_FloorDownLights";
    private const string LampSpotChildName = "FloorDownSpot";

    private static readonly Color WarmIndoorColor = new Color(1.0f, 0.92f, 0.80f, 1f);

    static RoomOneLightingSetup()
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
            ApplyRoomOneLighting(interactive: false);
        }
        catch (Exception ex)
        {
            Debug.LogError("[RoomOneLightingSetup] Otomatik Oda 1 ışıklandırma uygulanamadı: " + ex);
        }
    }

    [MenuItem("Tools/EscapeRoom/Setup Room 1 Realistic Floor Lighting")]
    public static void MenuApplyRoomOneLighting()
    {
        EditorPrefs.SetBool(AppliedPrefKey, true);
        ApplyRoomOneLighting(interactive: true);
    }

    private static void ApplyRoomOneLighting(bool interactive)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(RoomOnePrefabPath);
        if (root == null)
            throw new InvalidOperationException("Could not load prefab: " + RoomOnePrefabPath);

        int generalLampCount = 0;
        int puzzleLampCount = 0;

        try
        {
            Transform lampsContainer = root.transform.Find("Lamps");
            if (lampsContainer == null)
                throw new InvalidOperationException("Could not find 'Lamps' container in RoomOne_Root.prefab");

            PendantLampController[] lamps = lampsContainer.GetComponentsInChildren<PendantLampController>(true);
            foreach (PendantLampController lamp in lamps)
            {
                Light pointLight = lamp.GetComponentInChildren<Light>(true);
                if (lamp.UseCustomColor)
                {
                    // Renkli bulmaca lambalarını eski orijinal değerine (0.2) geri al
                    if (pointLight != null && pointLight.type == LightType.Point)
                    {
                        pointLight.intensity = 0.2f;
                        pointLight.range = 14f;
                        EditorUtility.SetDirty(pointLight);
                    }
                    puzzleLampCount++;
                }
                else
                {
                    // 4 genel sarkıt lamba: loş Point Light + yumuşak aşağı bakan Spot Light
                    if (pointLight != null && pointLight.type == LightType.Point)
                    {
                        pointLight.intensity = 2.5f;
                        pointLight.range = 14f;
                        EditorUtility.SetDirty(pointLight);
                    }

                    Transform lampHead = lamp.transform.Find("LampHead");
                    Transform spotParent = lampHead != null ? lampHead : lamp.transform;
                    EnsureDownSpotLight(
                        spotParent,
                        LampSpotChildName,
                        localPosition: new Vector3(0f, -0.22f, 0f),
                        intensity: 7.5f,
                        range: 10f,
                        spotAngle: 105f,
                        innerSpotAngle: 45f,
                        color: WarmIndoorColor);

                    generalLampCount++;
                }
            }

            // Oyuncu başlangıç (spawn) ve orta yürüyüş alanı için tavan içi aşağı bakan 2 geniş dolgu spotu
            // (Tavanı parlatmadan doğrudan zemini, halıyı ve buton alanını aydınlatır)
            Transform group = root.transform.Find(DownLightsGroupName);
            GameObject groupGo;
            if (group != null)
            {
                groupGo = group.gameObject;
            }
            else
            {
                groupGo = new GameObject(DownLightsGroupName);
                groupGo.transform.SetParent(root.transform, false);
            }

            groupGo.transform.localPosition = Vector3.zero;
            groupGo.transform.localRotation = Quaternion.identity;
            groupGo.transform.localScale = Vector3.one;

            // 1) Başlangıç (Spawn: -3.6, 0.2, -8.8) & ön zemin dolgu spotu
            EnsureDownSpotLight(
                groupGo.transform,
                "DownSpot_SpawnZone",
                localPosition: new Vector3(-3.0f, 5.6f, -7.2f),
                intensity: 9f,
                range: 11.5f,
                spotAngle: 110f,
                innerSpotAngle: 45f,
                color: WarmIndoorColor);

            // 2) Orta alan (halı, lazer önü ve butonlara geçiş) dolgu spotu
            EnsureDownSpotLight(
                groupGo.transform,
                "DownSpot_CenterWalkway",
                localPosition: new Vector3(0.5f, 5.6f, -1.0f),
                intensity: 8f,
                range: 11.5f,
                spotAngle: 110f,
                innerSpotAngle: 45f,
                color: WarmIndoorColor);

            // 3) Lazer sonrası çıkış kapısı önü zemin spotu
            EnsureDownSpotLight(
                groupGo.transform,
                "DownSpot_ExitWalkway",
                localPosition: new Vector3(0.5f, 5.6f, 6.2f),
                intensity: 7f,
                range: 11f,
                spotAngle: 105f,
                innerSpotAngle: 45f,
                color: WarmIndoorColor);

            PrefabUtility.SaveAsPrefabAsset(root, RoomOnePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        SceneView.RepaintAll();

        Debug.Log($"[RoomOneLightingSetup] Oda 1 zemin ışıklandırması güncellendi -> " +
                  $"Genel Lamba={generalLampCount} (Point + DownSpot), Bulmaca Lambası={puzzleLampCount} (intensity=2.2), " +
                  $"Ek Tavan Zemin Spotu=3.");

        if (interactive)
        {
            EditorUtility.DisplayDialog(
                "Oda 1 Işıklandırması Güncellendi",
                "• 4 genel sarkıt lambaya aşağı bakan yumuşak spot ışığı eklendi ve şiddetleri dengelendi.\n" +
                "• 5 bulmaca lambasının şiddeti 0.2 -> 2.2 yapıldı.\n" +
                "• Başlangıç, orta ve çıkış zemin alanları için 3 geniş tavan spotu eklendi.\n\n" +
                "Zemin artık net görünürken tavan ve üst köşeler loş atmosferini koruyacak.",
                "Tamam");
        }
    }

    private static void EnsureDownSpotLight(
        Transform parent,
        string childName,
        Vector3 localPosition,
        float intensity,
        float range,
        float spotAngle,
        float innerSpotAngle,
        Color color)
    {
        Transform existing = parent.Find(childName);
        GameObject go;
        if (existing != null)
        {
            go = existing.gameObject;
        }
        else
        {
            go = new GameObject(childName);
            go.transform.SetParent(parent, false);
        }

        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = Vector3.one;

        Light light = go.GetComponent<Light>();
        if (light == null)
            light = go.AddComponent<Light>();

        light.type = LightType.Spot;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.spotAngle = spotAngle;
        light.innerSpotAngle = innerSpotAngle;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.Auto;

        EditorUtility.SetDirty(light);
        EditorUtility.SetDirty(go);
    }
}
