using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds PBR materials and mounts the 10-blade mechanical iris well cover (Well_IrisCover)
/// into Assets/Prefabs/Room_2.prefab under Top/Well_TopPlatform_And_Rim.
/// Starts fully open while climbing the well and spirals shut & locks once the player steps
/// safely onto the upper arena floor, preventing anyone or any item from falling back down.
/// </summary>
[InitializeOnLoad]
public static class WellIrisCoverSetup
{
    private const string Room2PrefabPath = "Assets/Prefabs/Room_2.prefab";
    private const string IrisRootName = "Well_IrisCover";
    private const string AppliedPrefKey = "EscapeRoom_Room2_WellIrisCover_v2";

    private const string HousingObjPath = "Assets/Models/Room2/Room2_WellIrisHousing.obj";
    private const string BladeObjPath = "Assets/Models/Room2/Room2_WellIrisBlade.obj";

    private const string MaterialsFolder = "Assets/Materials/Room2";
    private const string MatFrameDarkPath = MaterialsFolder + "/Mat_Room2_IrisFrameDark.mat";
    private const string MatBladeArmorPath = MaterialsFolder + "/Mat_Room2_IrisBladeArmor.mat";
    private const string MatSteelTrimPath = MaterialsFolder + "/Mat_Room2_IrisSteelTrim.mat";
    private const string MatLedPath = MaterialsFolder + "/Mat_Room2_IrisLed.mat";

    private const string SlideClipPath = "Assets/Audio/door_slide_open.wav";
    private const string LockClipPath = "Assets/Audio/cabinet_unlock.wav";

    private const int BladeCount = 10;
    private const float PivotRadius = 1.72f;
    private const float BladeAlternateStepY = 0.0025f;

    private struct IrisMaterials
    {
        public Material FrameDark;
        public Material BladeArmor;
        public Material SteelTrim;
        public Material Led;
    }

    static WellIrisCoverSetup()
    {
        EditorApplication.delayCall += TryAutoApplyOnce;
    }

    internal static void TryAutoApplyOnce()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false))
            return;

        if (AssetDatabase.LoadAssetAtPath<GameObject>(HousingObjPath) == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(BladeObjPath) == null)
        {
            return;
        }

        EditorPrefs.SetBool(AppliedPrefKey, true);

        try
        {
            ApplyIrisCover(interactive: false);
        }
        catch (Exception ex)
        {
            EditorPrefs.SetBool(AppliedPrefKey, false);
            Debug.LogError("[WellIrisCoverSetup] Kuyu diyafram kapağı eklenemedi: " + ex);
        }
    }

    [MenuItem("Tools/EscapeRoom/Setup Room 2 Mechanical Well Iris Cover")]
    public static void MenuApplyIrisCover()
    {
        EditorPrefs.SetBool(AppliedPrefKey, true);
        ApplyIrisCover(interactive: true);
    }

    private static void ApplyIrisCover(bool interactive)
    {
        EnsureModelsColliderFree();
        IrisMaterials mats = EnsureMaterials();

        GameObject housingAsset = LoadRequiredAsset<GameObject>(HousingObjPath);
        GameObject bladeAsset = LoadRequiredAsset<GameObject>(BladeObjPath);
        AudioClip slideClip = AssetDatabase.LoadAssetAtPath<AudioClip>(SlideClipPath);
        AudioClip lockClip = AssetDatabase.LoadAssetAtPath<AudioClip>(LockClipPath);

        GameObject roomRoot = PrefabUtility.LoadPrefabContents(Room2PrefabPath);
        if (roomRoot == null)
            throw new InvalidOperationException("Could not load prefab: " + Room2PrefabPath);

        try
        {
            Transform rimParent = FindDeepChild(roomRoot.transform, "Well_TopPlatform_And_Rim");
            if (rimParent == null)
                throw new InvalidOperationException("Could not find 'Well_TopPlatform_And_Rim' in Room_2.prefab");

            Transform existing = rimParent.Find(IrisRootName);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);

            GameObject irisRoot = CreateEmpty(IrisRootName, rimParent);
            irisRoot.transform.localPosition = Vector3.zero;
            irisRoot.transform.localRotation = Quaternion.identity;

            List<Renderer> ledRenderers = new List<Renderer>(BladeCount + 1);

            // 1) Machined circular housing bezel + 10 bolts + 360° status LED ring
            GameObject housingGo = BuildMeshObject("IrisHousing", irisRoot.transform, housingAsset, mats);
            MeshRenderer housingMr = housingGo.GetComponent<MeshRenderer>();
            if (housingMr != null)
                ledRenderers.Add(housingMr);

            // 2) 10 Articulated Armor Iris Blades
            GameObject bladesContainer = CreateEmpty("IrisBlades", irisRoot.transform);
            bladesContainer.transform.localPosition = new Vector3(0f, 0.024f, 0f);

            Transform[] bladePivots = new Transform[BladeCount];
            for (int i = 0; i < BladeCount; i++)
            {
                float slotAngle = i * (360f / BladeCount);
                float microY = (i % 2 == 0) ? BladeAlternateStepY : -BladeAlternateStepY;

                GameObject slotGo = CreateEmpty($"BladeSlot_{i:00}", bladesContainer.transform);
                slotGo.transform.localPosition = new Vector3(0f, microY, 0f);
                slotGo.transform.localRotation = Quaternion.Euler(0f, slotAngle, 0f);

                GameObject pivotGo = BuildMeshObject("BladePivot", slotGo.transform, bladeAsset, mats);
                pivotGo.transform.localPosition = new Vector3(PivotRadius, 0f, 0f);
                pivotGo.transform.localRotation = Quaternion.identity;

                bladePivots[i] = pivotGo.transform;

                MeshRenderer bladeMr = pivotGo.GetComponent<MeshRenderer>();
                if (bladeMr != null)
                    ledRenderers.Add(bladeMr);
            }

            // 3) Walkable circular seal floor collider (disabled while open, enabled when iris closes)
            // Built-in Cylinder height is 2.0, radius is 0.5 -> scale (3.20, 0.042, 3.20) gives
            // radius 1.60m, thickness 0.084m; centered at y=0.042 -> top sits flush at y=+0.084 (Floor_Back top is +0.085)!
            GameObject sealGo = CreateEmpty("IrisSealFloorCollider", irisRoot.transform);
            sealGo.transform.localPosition = new Vector3(0f, 0.042f, 0f);
            sealGo.transform.localScale = new Vector3(3.20f, 0.042f, 3.20f);

            Mesh cylinderMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            MeshCollider sealCol = sealGo.AddComponent<MeshCollider>();
            sealCol.sharedMesh = cylinderMesh;
            sealCol.convex = true;
            sealCol.enabled = false;

            // 4) 3D Spatial AudioSource for heavy slide & mechanical lock clunk
            AudioSource audio = irisRoot.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1.0f;
            audio.minDistance = 2.5f;
            audio.maxDistance = 22.0f;
            audio.rolloffMode = AudioRolloffMode.Logarithmic;

            // 5) Wire WellIrisCoverController
            WellIrisCoverController ctrl = irisRoot.AddComponent<WellIrisCoverController>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("bladesContainer").objectReferenceValue = bladesContainer.transform;

            SerializedProperty pivotsProp = so.FindProperty("bladePivots");
            pivotsProp.arraySize = bladePivots.Length;
            for (int i = 0; i < bladePivots.Length; i++)
                pivotsProp.GetArrayElementAtIndex(i).objectReferenceValue = bladePivots[i];

            SerializedProperty ledsProp = so.FindProperty("ledRenderers");
            ledsProp.arraySize = ledRenderers.Count;
            for (int i = 0; i < ledRenderers.Count; i++)
                ledsProp.GetArrayElementAtIndex(i).objectReferenceValue = ledRenderers[i];

            so.FindProperty("sealFloorCollider").objectReferenceValue = sealCol;
            so.FindProperty("sealTeleportArea").objectReferenceValue = null;
            so.FindProperty("closedBladeAngleDeg").floatValue = -54f;
            so.FindProperty("openBladesLocalY").floatValue = 0.024f;
            so.FindProperty("closedBladesLocalY").floatValue = 0.055f;
            so.FindProperty("closeDuration").floatValue = 1.15f;
            so.FindProperty("audioSource").objectReferenceValue = audio;
            if (slideClip != null)
                so.FindProperty("closeSlideClip").objectReferenceValue = slideClip;
            if (lockClip != null)
                so.FindProperty("lockClunkClip").objectReferenceValue = lockClip;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(ctrl);
            EditorUtility.SetDirty(irisRoot);

            PrefabUtility.SaveAsPrefabAsset(roomRoot, Room2PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(roomRoot);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        SceneView.RepaintAll();

        Debug.Log("[WellIrisCoverSetup] Oda 2 kuyusuna 10 kanatlı mekanik diyafram (iris) kapağı eklendi.");

        if (interactive)
        {
            EditorUtility.DisplayDialog(
                "Kuyu Diyafram (İris) Kapağı Eklendi",
                "• Oda 2 kuyu ağzına 10 kanatlı zırhlı çelik diyafram kapağı ve LED çerçeve yerleştirildi.\n" +
                "• Oyuncu kuyudan tırmanıp üst zemine güvenli mesafeye çıktığında otomatik spiral kapanıp kilitlenir.\n" +
                "• Kapandığında üstünde yürünebilir & teleport edilebilir zemin aktif olur; aşağı tekrar düşülemez.",
                "Tamam");
        }
    }

    private static GameObject BuildMeshObject(string name, Transform parent, GameObject modelAsset, IrisMaterials mats)
    {
        MeshFilter srcFilter = modelAsset.GetComponentInChildren<MeshFilter>(true);
        MeshRenderer srcRenderer = modelAsset.GetComponentInChildren<MeshRenderer>(true);
        if (srcFilter == null || srcFilter.sharedMesh == null)
            throw new InvalidOperationException("Model asset has no MeshFilter/sharedMesh: " + modelAsset.name);

        GameObject go = CreateEmpty(name, parent);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = srcFilter.sharedMesh;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;
        mr.allowOcclusionWhenDynamic = true;

        Material[] srcMats = srcRenderer != null ? srcRenderer.sharedMaterials : Array.Empty<Material>();
        int subMeshCount = Mathf.Max(1, mf.sharedMesh.subMeshCount);
        Material[] mapped = new Material[subMeshCount];
        for (int i = 0; i < subMeshCount; i++)
        {
            string matName = (i < srcMats.Length && srcMats[i] != null) ? srcMats[i].name : string.Empty;
            mapped[i] = ResolveMaterial(matName, mats);
        }
        mr.sharedMaterials = mapped;

        EditorUtility.SetDirty(go);
        return go;
    }

    private static Material ResolveMaterial(string objMatName, IrisMaterials mats)
    {
        if (objMatName.IndexOf("Led", StringComparison.OrdinalIgnoreCase) >= 0)
            return mats.Led;
        if (objMatName.IndexOf("Trim", StringComparison.OrdinalIgnoreCase) >= 0)
            return mats.SteelTrim;
        if (objMatName.IndexOf("Armor", StringComparison.OrdinalIgnoreCase) >= 0)
            return mats.BladeArmor;
        return mats.FrameDark;
    }

    private static void EnsureModelsColliderFree()
    {
        string[] paths = { HousingObjPath, BladeObjPath };
        foreach (string path in paths)
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer != null && importer.addCollider)
            {
                importer.addCollider = false;
                importer.SaveAndReimport();
            }
        }
    }

    private static IrisMaterials EnsureMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialsFolder))
            AssetDatabase.CreateFolder("Assets/Materials", "Room2");

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            throw new InvalidOperationException("Could not find shader 'Universal Render Pipeline/Lit'");

        return new IrisMaterials
        {
            FrameDark = CreateOrUpdateLitMat(
                MatFrameDarkPath, urpLit,
                baseColor: new Color(0.14f, 0.16f, 0.19f, 1f),
                metallic: 0.78f,
                smoothness: 0.46f,
                emission: null),

            BladeArmor = CreateOrUpdateLitMat(
                MatBladeArmorPath, urpLit,
                baseColor: new Color(0.24f, 0.27f, 0.31f, 1f),
                metallic: 0.82f,
                smoothness: 0.54f,
                emission: null),

            SteelTrim = CreateOrUpdateLitMat(
                MatSteelTrimPath, urpLit,
                baseColor: new Color(0.64f, 0.68f, 0.73f, 1f),
                metallic: 0.90f,
                smoothness: 0.68f,
                emission: null),

            Led = CreateOrUpdateLitMat(
                MatLedPath, urpLit,
                baseColor: new Color(1.00f, 0.52f, 0.08f, 1f),
                metallic: 0f,
                smoothness: 0.65f,
                emission: new Color(2.60f, 1.35f, 0.20f, 1f)),
        };
    }

    private static Material CreateOrUpdateLitMat(
        string assetPath,
        Shader shader,
        Color baseColor,
        float metallic,
        float smoothness,
        Color? emission)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }

        mat.SetColor("_BaseColor", baseColor);
        mat.SetColor("_Color", baseColor);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);

        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Transform FindDeepChild(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (string.Equals(child.name, name, StringComparison.Ordinal))
                return child;

            Transform nested = FindDeepChild(child, name);
            if (nested != null)
                return nested;
        }
        return null;
    }

    private static T LoadRequiredAsset<T>(string path) where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
            throw new InvalidOperationException("Required asset not found at: " + path);
        return asset;
    }

    private static GameObject CreateEmpty(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go;
    }
}

internal sealed class WellIrisAssetWatcher : AssetPostprocessor
{
    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (importedAssets == null)
            return;

        foreach (string path in importedAssets)
        {
            if (path.StartsWith("Assets/Models/Room2/Room2_WellIris", StringComparison.OrdinalIgnoreCase) &&
                path.EndsWith(".obj", StringComparison.OrdinalIgnoreCase))
            {
                EditorApplication.delayCall += WellIrisCoverSetup.TryAutoApplyOnce;
                return;
            }
        }
    }
}
