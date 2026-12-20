using System;
using RoomFive;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Automatically attaches and configures PuzzleItemRespawnGuard on critical Escape Room items:
/// - CabinetKey.prefab (protects against Room 2 PitLiquid, well drops, and far throws)
/// - Key.prefab (general key fall/distance safety)
/// - RoomFive_Root.prefab ShapeBlocks (protects all 4 blocks with per-block corridor floor
///   respawn spots in RoomFive local space, never interfering while held or in ceiling dispensers)
/// </summary>
[InitializeOnLoad]
public static class PuzzleItemRespawnSetup
{
    private const string CabinetKeyPrefabPath = "Assets/Prefabs/CabinetKey.prefab";
    private const string KeyPrefabPath = "Assets/Prefabs/Key.prefab";
    private const string RoomFivePrefabPath = "Assets/Prefabs/RoomFive_Root.prefab";
    private const string AppliedPrefKey = "EscapeRoom_PuzzleItemRespawnGuard_v1";

    static PuzzleItemRespawnSetup()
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
            ApplyGuards(interactive: false);
        }
        catch (Exception ex)
        {
            EditorPrefs.SetBool(AppliedPrefKey, false);
            Debug.LogError("[PuzzleItemRespawnSetup] Soft-lock koruması uygulanamadı: " + ex);
        }
    }

    [MenuItem("Tools/EscapeRoom/Setup Key & ShapeBlock Soft-Lock Protection")]
    public static void MenuApplyGuards()
    {
        EditorPrefs.SetBool(AppliedPrefKey, true);
        ApplyGuards(interactive: true);
    }

    private static void ApplyGuards(bool interactive)
    {
        int configuredKeys = 0;
        int configuredBlocks = 0;

        // 1) Room 2 CabinetKey.prefab: protect against PitLiquid ("Floor" tag), well/void drops, and far throws
        if (ConfigureKeyPrefab(
                CabinetKeyPrefabPath,
                maxDropBelowHome: 2.0f,
                maxDistanceFromHome: 15.0f,
                respawnOnHazardTag: true,
                hazardTag: "Floor",
                hazardDelay: 0.55f,
                boundsDelay: 1.25f))
        {
            configuredKeys++;
        }

        // 2) General Key.prefab: standard fall/distance safety
        if (ConfigureKeyPrefab(
                KeyPrefabPath,
                maxDropBelowHome: 3.0f,
                maxDistanceFromHome: 16.0f,
                respawnOnHazardTag: false,
                hazardTag: "Floor",
                hazardDelay: 0.6f,
                boundsDelay: 1.5f))
        {
            configuredKeys++;
        }

        // 3) RoomFive_Root.prefab: configure all 4 ShapeBlocks with non-overlapping corridor floor respawn spots
        if (AssetDatabase.LoadAssetAtPath<GameObject>(RoomFivePrefabPath) != null)
        {
            GameObject roomFiveRoot = PrefabUtility.LoadPrefabContents(RoomFivePrefabPath);
            if (roomFiveRoot != null)
            {
                try
                {
                    ShapeBlock[] blocks = roomFiveRoot.GetComponentsInChildren<ShapeBlock>(true);
                    foreach (ShapeBlock block in blocks)
                    {
                        if (block == null)
                            continue;

                        // Each block drops directly beneath its own ceiling dispenser in RoomFive local space
                        Vector3 localPos = block.transform.localPosition;
                        Vector3 safeFloorLocal = new Vector3(localPos.x, 0.50f, localPos.z);

                        // Sync ShapeBlock's own serialized safeRespawnPosition too
                        SerializedObject blockSo = new SerializedObject(block);
                        SerializedProperty safePosProp = blockSo.FindProperty("safeRespawnPosition");
                        if (safePosProp != null)
                            safePosProp.vector3Value = safeFloorLocal;
                        SerializedProperty fallYProp = blockSo.FindProperty("fallRespawnY");
                        if (fallYProp != null)
                            fallYProp.floatValue = -1.0f;
                        blockSo.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(block);

                        PuzzleItemRespawnGuard guard = block.GetComponent<PuzzleItemRespawnGuard>();
                        if (guard == null)
                            guard = block.gameObject.AddComponent<PuzzleItemRespawnGuard>();

                        ApplyGuardSerializedProperties(
                            guard,
                            useCustomLocalHome: true,
                            customLocalHomePos: safeFloorLocal,
                            maxDropBelowHome: 1.2f,
                            maxDistanceFromHome: 7.5f,
                            respawnOnHazardTag: false,
                            hazardTag: "Floor",
                            hazardDelay: 0.5f,
                            boundsDelay: 1.5f);

                        configuredBlocks++;
                    }

                    PrefabUtility.SaveAsPrefabAsset(roomFiveRoot, RoomFivePrefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(roomFiveRoot);
                }
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            $"[PuzzleItemRespawnSetup] Soft-lock koruması uygulandı -> " +
            $"Anahtar Prefab={configuredKeys}, Şekil Bloğu={configuredBlocks}.");

        if (interactive)
        {
            EditorUtility.DisplayDialog(
                "Anahtar & Şekil Bloğu Koruması Eklendi",
                $"• {configuredKeys} anahtar prefab'ına (CabinetKey + Key) kuyu/sıvı/sınır dışı dönüş koruması eklendi.\n" +
                $"• Oda 5'teki {configuredBlocks} şekil bloğuna oda-lokal güvenli koridor dönüş koruması eklendi.\n\n" +
                $"Eşyalar elde tutulurken, tavandaki dispenser içinde beklerken veya kilit/sokete yerleştiğinde asla müdahale etmez.",
                "Tamam");
        }
    }

    private static bool ConfigureKeyPrefab(
        string prefabPath,
        float maxDropBelowHome,
        float maxDistanceFromHome,
        bool respawnOnHazardTag,
        string hazardTag,
        float hazardDelay,
        float boundsDelay)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            return false;

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null)
            return false;

        try
        {
            PuzzleItemRespawnGuard guard = root.GetComponent<PuzzleItemRespawnGuard>();
            if (guard == null)
                guard = root.AddComponent<PuzzleItemRespawnGuard>();

            ApplyGuardSerializedProperties(
                guard,
                useCustomLocalHome: false,
                customLocalHomePos: Vector3.zero,
                maxDropBelowHome: maxDropBelowHome,
                maxDistanceFromHome: maxDistanceFromHome,
                respawnOnHazardTag: respawnOnHazardTag,
                hazardTag: hazardTag,
                hazardDelay: hazardDelay,
                boundsDelay: boundsDelay);

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void ApplyGuardSerializedProperties(
        PuzzleItemRespawnGuard guard,
        bool useCustomLocalHome,
        Vector3 customLocalHomePos,
        float maxDropBelowHome,
        float maxDistanceFromHome,
        bool respawnOnHazardTag,
        string hazardTag,
        float hazardDelay,
        float boundsDelay)
    {
        SerializedObject so = new SerializedObject(guard);
        so.FindProperty("useCustomLocalHome").boolValue = useCustomLocalHome;
        so.FindProperty("customLocalHomePosition").vector3Value = customLocalHomePos;
        so.FindProperty("customLocalHomeEuler").vector3Value = Vector3.zero;
        so.FindProperty("respawnVerticalPadding").floatValue = 0.03f;
        so.FindProperty("maxDropBelowHome").floatValue = maxDropBelowHome;
        so.FindProperty("maxDistanceFromHome").floatValue = maxDistanceFromHome;
        so.FindProperty("respawnOnHazardTag").boolValue = respawnOnHazardTag;
        so.FindProperty("hazardTag").stringValue = hazardTag;
        so.FindProperty("hazardRespawnDelay").floatValue = hazardDelay;
        so.FindProperty("outOfBoundsDelay").floatValue = boundsDelay;
        so.FindProperty("instantVoidDropDepth").floatValue = 6.0f;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(guard);
        EditorUtility.SetDirty(guard.gameObject);
    }
}
