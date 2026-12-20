using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds a realistic modern architectural gallery lighting system for Room 1 (RoomOne_Root.prefab)
/// and harmonizes GameScene.unity without ever touching any of the 5 colored PuzzleLamps:
/// - Removes non-puzzle general PendantLamps so the 5 colored PuzzleLamps stand out as the sole pendants
/// - 3 matte-black & brushed-brass ceiling H-track rails carrying 4 focused hero gallery spotlights:
///   Spot_PuzzleTableTask, Spot_PaintingBauhaus, Spot_PaintingAbstract, and Spot_ExitDoorAccent
/// - 8 minimalist matte-black & brass up/down architectural concrete wall sconces grazing perimeter walls
/// - Balanced wide-range indirect room fills + a box-projected ReflectionProbe for realistic sheen
/// </summary>
[InitializeOnLoad]
public static class RoomOneLightingSetup
{
    private const string RoomOnePrefabPath = "Assets/Prefabs/RoomOne_Root.prefab";
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";
    private const string AppliedPrefKey = "EscapeRoom_RoomOne_ArchitecturalLighting_v7";

    private const string LegacyDownLightsGroupName = "RoomOne_FloorDownLights";
    private const string ArchLightingGroupName = "RoomOne_ArchitecturalLighting";

    private const string ModelsFolder = "Assets/Models/Room1";
    private const string TrackRailObjPath = ModelsFolder + "/Room1_TrackRail.obj";
    private const string TrackSpotBaseObjPath = ModelsFolder + "/Room1_TrackSpotBase.obj";
    private const string TrackSpotHeadObjPath = ModelsFolder + "/Room1_TrackSpotHead.obj";
    private const string WallSconceObjPath = ModelsFolder + "/Room1_WallSconce.obj";
    private const string SpotBeamWideObjPath = ModelsFolder + "/Room1_SpotBeamWide.obj";
    private const string SpotBeamFocusObjPath = ModelsFolder + "/Room1_SpotBeamFocus.obj";

    private const string MaterialsFolder = "Assets/Materials/Room1";
    private const string MatBlackPath = MaterialsFolder + "/Mat_Room1_FixtureBlack.mat";
    private const string MatBrassPath = MaterialsFolder + "/Mat_Room1_FixtureBrass.mat";
    private const string MatDarkInnerPath = MaterialsFolder + "/Mat_Room1_FixtureDarkInner.mat";
    private const string MatLensNeutralPath = MaterialsFolder + "/Mat_Room1_LensWarmNeutral.mat";
    private const string MatLensGalleryPath = MaterialsFolder + "/Mat_Room1_LensGalleryWarm.mat";
    private const string MatLensCoolPath = MaterialsFolder + "/Mat_Room1_LensCoolAccent.mat";

    private const string MatBeamNeutralPath = MaterialsFolder + "/Mat_Room1_BeamWarmNeutral.mat";
    private const string MatBeamGalleryPath = MaterialsFolder + "/Mat_Room1_BeamGalleryWarm.mat";
    private const string MatBeamCoolPath = MaterialsFolder + "/Mat_Room1_BeamCoolAccent.mat";

    private const string VolumetricBeamShaderName = "Room1/VolumetricBeam";

    // Curated architectural color temperatures (linear-friendly URP tints)
    private static readonly Color WarmNeutral3800K = new Color(1.00f, 0.95f, 0.87f, 1f);
    private static readonly Color GalleryWarm3200K = new Color(1.00f, 0.91f, 0.78f, 1f);
    private static readonly Color SconceAmber2700K = new Color(1.00f, 0.84f, 0.60f, 1f);
    private static readonly Color ExitCool4500K    = new Color(0.94f, 0.97f, 1.00f, 1f);
    private static readonly Color BounceWarmFill   = new Color(1.00f, 0.94f, 0.86f, 1f);

    private enum LensTone
    {
        WarmNeutral,
        GalleryWarm,
        CoolAccent
    }

    private struct FixtureMaterials
    {
        public Material Black;
        public Material Brass;
        public Material DarkInner;
        public Material LensNeutral;
        public Material LensGallery;
        public Material LensCool;
        public Material BeamNeutral;
        public Material BeamGallery;
        public Material BeamCool;
    }

    private struct TrackSpotSpec
    {
        public string Name;
        public Vector3 RailMountPos;
        public Vector3 TargetPos;
        public float Intensity;
        public float Range;
        public float SpotAngle;
        public float InnerSpotAngle;
        public Color Color;
        public LensTone Lens;
        public LightShadows Shadows;
        public float BeamLengthScale;
    }

    private struct WallSconceSpec
    {
        public string Name;
        public Vector3 WallPos;
        public float YawDegrees;
    }

    static RoomOneLightingSetup()
    {
        EditorApplication.delayCall += TryAutoApplyOnce;
    }

    internal static void TryAutoApplyOnce()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false))
            return;

        // Wait until Unity has imported our OBJ models and custom beam shader before applying
        if (AssetDatabase.LoadAssetAtPath<GameObject>(TrackRailObjPath) == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(TrackSpotBaseObjPath) == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(TrackSpotHeadObjPath) == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(WallSconceObjPath) == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(SpotBeamWideObjPath) == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(SpotBeamFocusObjPath) == null ||
            Shader.Find(VolumetricBeamShaderName) == null)
        {
            return;
        }

        EditorPrefs.SetBool(AppliedPrefKey, true);

        try
        {
            ApplyRoomOneLighting(interactive: false);
        }
        catch (Exception ex)
        {
            // Reset pref key so it can retry after any transient import finishes
            EditorPrefs.SetBool(AppliedPrefKey, false);
            Debug.LogError("[RoomOneLightingSetup] Oda 1 gerçekçi ışıklandırma uygulanamadı: " + ex);
        }
    }

    [MenuItem("Tools/EscapeRoom/Setup Room 1 Realistic Lighting")]
    public static void MenuApplyRoomOneLighting()
    {
        EditorPrefs.SetBool(AppliedPrefKey, true);
        ApplyRoomOneLighting(interactive: true);
    }

    private static void ApplyRoomOneLighting(bool interactive)
    {
        EnsureModelsColliderFree();
        FixtureMaterials mats = EnsureMaterials();

        GameObject railAsset = LoadRequiredAsset<GameObject>(TrackRailObjPath);
        GameObject spotBaseAsset = LoadRequiredAsset<GameObject>(TrackSpotBaseObjPath);
        GameObject spotHeadAsset = LoadRequiredAsset<GameObject>(TrackSpotHeadObjPath);
        GameObject sconceAsset = LoadRequiredAsset<GameObject>(WallSconceObjPath);
        GameObject beamWideAsset = LoadRequiredAsset<GameObject>(SpotBeamWideObjPath);
        GameObject beamFocusAsset = LoadRequiredAsset<GameObject>(SpotBeamFocusObjPath);

        int removedGeneralLampCount = 0;
        int untouchedPuzzleLampCount = 0;
        int trackRailCount = 0;
        int trackSpotCount = 0;
        int wallSconceCount = 0;

        GameObject root = PrefabUtility.LoadPrefabContents(RoomOnePrefabPath);
        if (root == null)
            throw new InvalidOperationException("Could not load prefab: " + RoomOnePrefabPath);

        try
        {
            // 1) Remove non-puzzle general PendantLamps — NEVER touch any PuzzleLamp!
            Transform lampsContainer = root.transform.Find("Lamps");
            if (lampsContainer == null)
                throw new InvalidOperationException("Could not find 'Lamps' container in RoomOne_Root.prefab");

            PendantLampController[] lamps = lampsContainer.GetComponentsInChildren<PendantLampController>(true);
            List<GameObject> generalLampsToRemove = new List<GameObject>();
            foreach (PendantLampController lamp in lamps)
            {
                if (IsPuzzleLamp(lamp))
                {
                    // Strictly untouched by user request
                    untouchedPuzzleLampCount++;
                    continue;
                }

                generalLampsToRemove.Add(lamp.gameObject);
            }

            foreach (GameObject lampGo in generalLampsToRemove)
            {
                if (lampGo != null)
                {
                    UnityEngine.Object.DestroyImmediate(lampGo);
                    removedGeneralLampCount++;
                }
            }

            // 2) Remove old invisible floating down-spots (replaced by real 3D architectural track fixtures)
            Transform legacyGroup = root.transform.Find(LegacyDownLightsGroupName);
            if (legacyGroup != null)
                UnityEngine.Object.DestroyImmediate(legacyGroup.gameObject);

            // 3) Rebuild RoomOne_ArchitecturalLighting cleanly (idempotent)
            Transform existingArch = root.transform.Find(ArchLightingGroupName);
            if (existingArch != null)
                UnityEngine.Object.DestroyImmediate(existingArch.gameObject);

            GameObject archRoot = CreateEmpty(ArchLightingGroupName, root.transform);
            GameObject railsGroup = CreateEmpty("CeilingTracks", archRoot.transform);
            GameObject spotsGroup = CreateEmpty("TrackSpotlights", archRoot.transform);
            GameObject sconcesGroup = CreateEmpty("WallSconces", archRoot.transform);
            GameObject bounceGroup = CreateEmpty("IndirectBounceFills", archRoot.transform);

            // 3A) 3 Architectural Ceiling H-Track Rails (only the rails holding our 4 hero spotlights)
            (string name, Vector3 pos)[] railSpecs =
            {
                ("TrackRail_SouthWest",    new Vector3(-4.00f, 6.00f, -5.50f)),
                ("TrackRail_NorthGallery", new Vector3(-7.40f, 6.00f,  5.00f)),
                ("TrackRail_NorthCenter",  new Vector3( 1.13f, 6.00f,  5.00f)),
            };

            foreach (var r in railSpecs)
            {
                GameObject railGo = BuildMeshFixture(r.name, railsGroup.transform, railAsset, mats, LensTone.WarmNeutral);
                railGo.transform.localPosition = r.pos;
                railGo.transform.localRotation = Quaternion.identity;
                trackRailCount++;
            }

            // 3B) 4 Focused Hero Museum Track Spotlights (Puzzle Table, 2 Paintings, Exit Door)
            TrackSpotSpec[] spotSpecs =
            {
                // Focused puzzle console & clue note task light (passes well below all 5 PuzzleLamps)
                new TrackSpotSpec
                {
                    Name = "Spot_PuzzleTableTask",
                    RailMountPos = new Vector3(-4.00f, 5.93f, -4.35f),
                    TargetPos = new Vector3(-9.60f, 1.10f, -4.32f),
                    Intensity = 38f,
                    Range = 12.5f,
                    SpotAngle = 48f,
                    InnerSpotAngle = 22f,
                    Color = GalleryWarm3200K,
                    Lens = LensTone.GalleryWarm,
                    Shadows = LightShadows.Soft,
                    BeamLengthScale = 1.25f
                },
                // Gallery art spotlights on West wall paintings
                new TrackSpotSpec
                {
                    Name = "Spot_PaintingBauhaus",
                    RailMountPos = new Vector3(-7.40f, 5.93f, 2.85f),
                    TargetPos = new Vector3(-10.50f, 4.15f, 2.85f),
                    Intensity = 20f,
                    Range = 8.5f,
                    SpotAngle = 54f,
                    InnerSpotAngle = 24f,
                    Color = GalleryWarm3200K,
                    Lens = LensTone.GalleryWarm,
                    Shadows = LightShadows.None,
                    BeamLengthScale = 0.82f
                },
                new TrackSpotSpec
                {
                    Name = "Spot_PaintingAbstract",
                    RailMountPos = new Vector3(-7.40f, 5.93f, 6.60f),
                    TargetPos = new Vector3(-10.50f, 2.27f, 6.90f),
                    Intensity = 30f,
                    Range = 10.5f,
                    SpotAngle = 58f,
                    InnerSpotAngle = 26f,
                    Color = GalleryWarm3200K,
                    Lens = LensTone.GalleryWarm,
                    Shadows = LightShadows.None
                },
                // Exit Door architectural accent spot
                new TrackSpotSpec
                {
                    Name = "Spot_ExitDoorAccent",
                    RailMountPos = new Vector3(1.13f, 5.93f, 7.60f),
                    TargetPos = new Vector3(1.13f, 2.00f, 10.50f),
                    Intensity = 34f,
                    Range = 12.0f,
                    SpotAngle = 72f,
                    InnerSpotAngle = 32f,
                    Color = ExitCool4500K,
                    Lens = LensTone.CoolAccent,
                    Shadows = LightShadows.Soft
                },
            };

            foreach (TrackSpotSpec spec in spotSpecs)
            {
                BuildArticulatedTrackSpot(
                    spotsGroup.transform, spec,
                    spotBaseAsset, spotHeadAsset,
                    beamWideAsset, beamFocusAsset,
                    mats);
                trackSpotCount++;
            }

            // 3C) 8 Architectural Up/Down Concrete Wall Sconces (Y = 2.65m)
            // Creates signature warm parabolic up/down light cones grazing the board-formed concrete walls.
            WallSconceSpec[] sconceSpecs =
            {
                new WallSconceSpec { Name = "WallSconce_EastSouth",    WallPos = new Vector3( 10.50f, 2.65f, -5.80f), YawDegrees = -90f },
                new WallSconceSpec { Name = "WallSconce_EastNorth",    WallPos = new Vector3( 10.50f, 2.65f,  5.20f), YawDegrees = -90f },
                new WallSconceSpec { Name = "WallSconce_SouthWest",    WallPos = new Vector3( -3.80f, 2.65f, -10.50f), YawDegrees = 0f },
                new WallSconceSpec { Name = "WallSconce_SouthEast",    WallPos = new Vector3(  5.40f, 2.65f, -10.50f), YawDegrees = 0f },
                new WallSconceSpec { Name = "WallSconce_NorthFarWest", WallPos = new Vector3( -7.20f, 2.65f,  10.50f), YawDegrees = 180f },
                new WallSconceSpec { Name = "WallSconce_NorthLeft",    WallPos = new Vector3( -2.60f, 2.65f,  10.50f), YawDegrees = 180f },
                new WallSconceSpec { Name = "WallSconce_NorthRight",   WallPos = new Vector3(  5.20f, 2.65f,  10.50f), YawDegrees = 180f },
                new WallSconceSpec { Name = "WallSconce_WestSouth",    WallPos = new Vector3(-10.50f, 2.65f, -8.40f), YawDegrees = 90f },
            };

            foreach (WallSconceSpec sc in sconceSpecs)
            {
                BuildWallSconce(sconcesGroup.transform, sc, sconceAsset, mats);
                wallSconceCount++;
            }

            // 3D) 2 Balanced Indirect Room Bounce Fills (keeps walkways & East side naturally lit without ceiling clutter)
            EnsurePointLight(
                bounceGroup.transform,
                "RoomBounce_South",
                localPosition: new Vector3(2.00f, 4.40f, -5.50f),
                intensity: 14.0f,
                range: 20.0f,
                color: BounceWarmFill);

            EnsurePointLight(
                bounceGroup.transform,
                "RoomBounce_North",
                localPosition: new Vector3(2.00f, 4.40f, 4.80f),
                intensity: 14.0f,
                range: 20.0f,
                color: BounceWarmFill);

            // 3E) Box-Projected ReflectionProbe for realistic specular sheen on dark wood floor & brass/metal trim
            CreateReflectionProbe(archRoot.transform);

            PrefabUtility.SaveAsPrefabAsset(root, RoomOnePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        // 4) Clean up any ad-hoc scene-override duplicate PendantLamps in GameScene.unity (strictly preserving PuzzleLamps!)
        int cleanedSceneDuplicates = CleanGameSceneDuplicatePendants();

        // 5) Clean up unused LensHalo assets so the project stays tidy
        string[] obsoleteHaloAssets =
        {
            ModelsFolder + "/Room1_LensHaloSphere.obj",
            ModelsFolder + "/Room1_LensHaloSphere.mtl",
            MaterialsFolder + "/Room1_LensHalo.shader",
            MaterialsFolder + "/Mat_Room1_HaloWarmNeutral.mat",
            MaterialsFolder + "/Mat_Room1_HaloGalleryWarm.mat",
            MaterialsFolder + "/Mat_Room1_HaloCoolAccent.mat",
        };
        foreach (string obsoletePath in obsoleteHaloAssets)
        {
            if (AssetDatabase.LoadMainAssetAtPath(obsoletePath) != null)
                AssetDatabase.DeleteAsset(obsoletePath);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        SceneView.RepaintAll();

        Debug.Log(
            $"[RoomOneLightingSetup] Oda 1 gerçekçi mimari ışıklandırması güncellendi -> " +
            $"Ray={trackRailCount}, Ray Spotu={trackSpotCount}, Duvar Apliği={wallSconceCount}, " +
            $"Kaldırılan Genel Sarkıt={removedGeneralLampCount}, Dokunulmayan Bulmaca Lambası={untouchedPuzzleLampCount}, " +
            $"Temizlenen Sahne Kopyası={cleanedSceneDuplicates}.");

        if (interactive)
        {
            EditorUtility.DisplayDialog(
                "Oda 1 Işıklandırma Güncellendi",
                $"• {removedGeneralLampCount} adet genel PendantLamp kaldırıldı; {untouchedPuzzleLampCount} adet PuzzleLamp'e HİÇ dokunulmadı.\n" +
                $"• {trackRailCount} adet tavan ışık rayı ve köşeleri/çıkışı da kapsayan {trackSpotCount} adet yönlendirilebilir galeri spotu yerleştirildi.\n" +
                $"• {wallSconceCount} adet yukarı/aşağı beton duvar apliği ve yumuşak dolgu yeniden dengelendi.",
                "Tamam");
        }
    }

    private static bool IsPuzzleLamp(PendantLampController lamp)
    {
        if (lamp == null)
            return false;

        return lamp.UseCustomColor ||
               lamp.name.StartsWith("PuzzleLamp", StringComparison.OrdinalIgnoreCase);
    }

    private static Light FindPointLight(PendantLampController lamp)
    {
        Light[] childLights = lamp.GetComponentsInChildren<Light>(true);
        foreach (Light l in childLights)
        {
            if (l != null && l.type == LightType.Point)
                return l;
        }
        return null;
    }

    private static void BuildArticulatedTrackSpot(
        Transform parent,
        TrackSpotSpec spec,
        GameObject baseAsset,
        GameObject headAsset,
        GameObject beamWideAsset,
        GameObject beamFocusAsset,
        FixtureMaterials mats)
    {
        // Pivot in RoomOne_Root local space sits 0.175m below the rail adapter
        const float pivotDrop = 0.175f;
        Vector3 pivotPos = spec.RailMountPos + new Vector3(0f, -pivotDrop, 0f);
        Vector3 delta = spec.TargetPos - pivotPos;
        float horizDist = Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);

        float yawDeg = horizDist > 0.01f
            ? Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg
            : 0f;
        float pitchDeg = Mathf.Atan2(-delta.y, horizDist) * Mathf.Rad2Deg;

        GameObject spotRoot = CreateEmpty(spec.Name, parent);
        spotRoot.transform.localPosition = spec.RailMountPos;
        spotRoot.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

        // Vertical rail adapter + U-yoke
        GameObject baseGo = BuildMeshFixture("Base", spotRoot.transform, baseAsset, mats, spec.Lens);
        baseGo.transform.localPosition = Vector3.zero;
        baseGo.transform.localRotation = Quaternion.identity;

        // Articulated barrel head pivoting inside the U-yoke
        GameObject headGo = BuildMeshFixture("Head", spotRoot.transform, headAsset, mats, spec.Lens);
        headGo.transform.localPosition = new Vector3(0f, -pivotDrop, 0f);
        headGo.transform.localRotation = Quaternion.Euler(pitchDeg, 0f, 0f);

        // Soft Fresnel-faded volumetric light shaft pouring cleanly from the spotlight lens (+Z)
        bool isFocusedBeam = spec.SpotAngle < 75f;
        GameObject beamAsset = isFocusedBeam ? beamFocusAsset : beamWideAsset;
        GameObject beamGo = BuildSingleMatVisual(
            "VolumetricBeam", headGo.transform, beamAsset, ResolveBeamMaterial(mats, spec.Lens));
        beamGo.transform.localPosition = new Vector3(0f, 0f, 0.092f);
        beamGo.transform.localRotation = Quaternion.identity;
        float zScale = spec.BeamLengthScale > 0.01f ? spec.BeamLengthScale : 1.0f;
        beamGo.transform.localScale = new Vector3(1f, 1f, zScale);

        // Real SpotLight positioned just in front of the convex frosted lens (+Z)
        EnsureSpotLight(
            headGo.transform,
            "SpotLight",
            localPosition: new Vector3(0f, 0f, 0.125f),
            localRotation: Quaternion.identity,
            intensity: spec.Intensity,
            range: spec.Range,
            spotAngle: spec.SpotAngle,
            innerSpotAngle: spec.InnerSpotAngle,
            color: spec.Color,
            shadows: spec.Shadows);
    }

    private static GameObject BuildSingleMatVisual(
        string name,
        Transform parent,
        GameObject modelAsset,
        Material material)
    {
        MeshFilter srcFilter = modelAsset.GetComponentInChildren<MeshFilter>(true);
        if (srcFilter == null || srcFilter.sharedMesh == null)
            throw new InvalidOperationException("Visual model asset has no MeshFilter/sharedMesh: " + modelAsset.name);

        GameObject go = CreateEmpty(name, parent);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = srcFilter.sharedMesh;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.allowOcclusionWhenDynamic = true;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        mr.sharedMaterial = material;

        EditorUtility.SetDirty(go);
        return go;
    }

    private static Material ResolveBeamMaterial(FixtureMaterials mats, LensTone lensTone)
    {
        switch (lensTone)
        {
            case LensTone.GalleryWarm: return mats.BeamGallery;
            case LensTone.CoolAccent: return mats.BeamCool;
            default: return mats.BeamNeutral;
        }
    }

    private static void BuildWallSconce(
        Transform parent,
        WallSconceSpec spec,
        GameObject sconceAsset,
        FixtureMaterials mats)
    {
        GameObject sconceGo = BuildMeshFixture(spec.Name, parent, sconceAsset, mats, LensTone.GalleryWarm);
        sconceGo.transform.localPosition = spec.WallPos;
        sconceGo.transform.localRotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);

        // Upward warm cone grazing upper concrete panel
        EnsureSpotLight(
            sconceGo.transform,
            "SconceUpSpot",
            localPosition: new Vector3(0f, 0.23f, 0.21f),
            localRotation: Quaternion.Euler(-90f, 0f, 0f),
            intensity: 6.0f,
            range: 9.0f,
            spotAngle: 92f,
            innerSpotAngle: 28f,
            color: SconceAmber2700K,
            shadows: LightShadows.None);

        // Downward warm cone grazing lower concrete panel & floor edge
        EnsureSpotLight(
            sconceGo.transform,
            "SconceDownSpot",
            localPosition: new Vector3(0f, -0.23f, 0.21f),
            localRotation: Quaternion.Euler(90f, 0f, 0f),
            intensity: 8.5f,
            range: 10.5f,
            spotAngle: 104f,
            innerSpotAngle: 32f,
            color: SconceAmber2700K,
            shadows: LightShadows.None);
    }

    private static GameObject BuildMeshFixture(
        string name,
        Transform parent,
        GameObject modelAsset,
        FixtureMaterials mats,
        LensTone lensTone)
    {
        MeshFilter srcFilter = modelAsset.GetComponentInChildren<MeshFilter>(true);
        MeshRenderer srcRenderer = modelAsset.GetComponentInChildren<MeshRenderer>(true);
        if (srcFilter == null || srcFilter.sharedMesh == null)
            throw new InvalidOperationException("Model asset has no MeshFilter/sharedMesh: " + modelAsset.name);

        GameObject go = CreateEmpty(name, parent);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = srcFilter.sharedMesh;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;
        mr.allowOcclusionWhenDynamic = true;

        Material[] srcMats = srcRenderer != null ? srcRenderer.sharedMaterials : Array.Empty<Material>();
        int subMeshCount = Mathf.Max(1, mf.sharedMesh.subMeshCount);
        Material[] mapped = new Material[subMeshCount];
        for (int i = 0; i < subMeshCount; i++)
        {
            string matName = (i < srcMats.Length && srcMats[i] != null) ? srcMats[i].name : string.Empty;
            mapped[i] = ResolveFixtureMaterial(matName, mats, lensTone);
        }
        mr.sharedMaterials = mapped;

        EditorUtility.SetDirty(go);
        return go;
    }

    private static Material ResolveFixtureMaterial(string objMatName, FixtureMaterials mats, LensTone lensTone)
    {
        if (objMatName.IndexOf("Brass", StringComparison.OrdinalIgnoreCase) >= 0)
            return mats.Brass;
        if (objMatName.IndexOf("DarkInner", StringComparison.OrdinalIgnoreCase) >= 0)
            return mats.DarkInner;
        if (objMatName.IndexOf("Lens", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            switch (lensTone)
            {
                case LensTone.GalleryWarm: return mats.LensGallery;
                case LensTone.CoolAccent: return mats.LensCool;
                default: return mats.LensNeutral;
            }
        }
        return mats.Black;
    }

    private static void CreateReflectionProbe(Transform parent)
    {
        GameObject probeGo = CreateEmpty("RoomOne_ReflectionProbe", parent);
        probeGo.transform.localPosition = new Vector3(0f, 3.10f, 0f);

        ReflectionProbe probe = probeGo.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
        probe.boxProjection = true;
        probe.size = new Vector3(21.2f, 6.0f, 21.2f);
        probe.resolution = 128;
        probe.intensity = 0.85f;
        probe.blendDistance = 0.5f;
        probe.nearClipPlane = 0.1f;
        probe.farClipPlane = 30f;
        probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
        probe.backgroundColor = new Color(0.04f, 0.045f, 0.055f, 1f);

        EditorUtility.SetDirty(probe);
        EditorUtility.SetDirty(probeGo);
    }

    private static void EnsureSpotLight(
        Transform parent,
        string childName,
        Vector3 localPosition,
        Quaternion localRotation,
        float intensity,
        float range,
        float spotAngle,
        float innerSpotAngle,
        Color color,
        LightShadows shadows)
    {
        Transform existing = parent.Find(childName);
        GameObject go = existing != null ? existing.gameObject : CreateEmpty(childName, parent);

        go.transform.localPosition = localPosition;
        go.transform.localRotation = localRotation;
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
        light.shadows = shadows;
        if (shadows != LightShadows.None)
        {
            light.shadowStrength = 0.65f;
            light.shadowBias = 0.03f;
            light.shadowNormalBias = 0.25f;
            light.shadowResolution = LightShadowResolution.Medium;
        }
        light.renderMode = LightRenderMode.Auto;

        EditorUtility.SetDirty(light);
        EditorUtility.SetDirty(go);
    }

    private static void EnsurePointLight(
        Transform parent,
        string childName,
        Vector3 localPosition,
        float intensity,
        float range,
        Color color)
    {
        Transform existing = parent.Find(childName);
        GameObject go = existing != null ? existing.gameObject : CreateEmpty(childName, parent);

        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        Light light = go.GetComponent<Light>();
        if (light == null)
            light = go.AddComponent<Light>();

        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.Auto;

        EditorUtility.SetDirty(light);
        EditorUtility.SetDirty(go);
    }

    /// <summary>
    /// Removes ad-hoc scene-added duplicate PendantLamp overrides (e.g. PendantLamp (5..10))
    /// inside GameScene.unity's RoomOne_Root/Lamps so they don't collide with the new ceiling tracks.
    /// Strictly never touches PuzzleLamps or any lamp belonging to RoomOne_Root.prefab.
    /// </summary>
    private static int CleanGameSceneDuplicatePendants()
    {
        Scene active = EditorSceneManager.GetActiveScene();
        bool gameSceneWasOpen = string.Equals(active.path, GameScenePath, StringComparison.OrdinalIgnoreCase);
        bool openedTemp = false;
        string previousScenePath = active.path;

        Scene targetScene = active;
        if (!gameSceneWasOpen)
        {
            if (active.isDirty)
                return 0;

            targetScene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            openedTemp = true;
        }

        if (!targetScene.IsValid())
            return 0;

        int removedCount = 0;
        bool wasDirty = targetScene.isDirty;

        foreach (GameObject rootGo in targetScene.GetRootGameObjects())
        {
            if (!string.Equals(rootGo.name, "RoomOne_Root", StringComparison.Ordinal))
                continue;

            Transform lamps = rootGo.transform.Find("Lamps");
            if (lamps == null)
                continue;

            List<GameObject> toRemove = new List<GameObject>();
            for (int i = 0; i < lamps.childCount; i++)
            {
                Transform child = lamps.GetChild(i);
                if (child == null)
                    continue;

                PendantLampController ctrl = child.GetComponent<PendantLampController>();
                if (ctrl == null || IsPuzzleLamp(ctrl))
                    continue;

                // Only remove lamps that were added as scene overrides on top of RoomOne_Root.prefab
                if (PrefabUtility.IsAddedGameObjectOverride(child.gameObject))
                    toRemove.Add(child.gameObject);
            }

            foreach (GameObject extraLamp in toRemove)
            {
                UnityEngine.Object.DestroyImmediate(extraLamp);
                removedCount++;
            }

            // Also revert any stale m_Intensity scene override on general (non-puzzle) PendantLamps
            // so GameScene inherits the balanced prefab lighting cleanly.
            foreach (PendantLampController ctrl in lamps.GetComponentsInChildren<PendantLampController>(true))
            {
                if (ctrl == null || IsPuzzleLamp(ctrl))
                    continue;

                Light pointLight = FindPointLight(ctrl);
                if (pointLight != null)
                {
                    SerializedObject so = new SerializedObject(pointLight);
                    SerializedProperty intensityProp = so.FindProperty("m_Intensity");
                    if (intensityProp != null && intensityProp.prefabOverride)
                    {
                        PrefabUtility.RevertPropertyOverride(intensityProp, InteractionMode.AutomatedAction);
                        removedCount++;
                    }
                }
            }
        }

        if (removedCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(targetScene);
            if (!wasDirty || openedTemp)
                EditorSceneManager.SaveScene(targetScene);
        }

        if (openedTemp && !string.IsNullOrEmpty(previousScenePath) &&
            !string.Equals(previousScenePath, GameScenePath, StringComparison.OrdinalIgnoreCase))
        {
            EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
        }

        return removedCount;
    }

    private static void EnsureModelsColliderFree()
    {
        string[] paths =
        {
            TrackRailObjPath,
            TrackSpotBaseObjPath,
            TrackSpotHeadObjPath,
            WallSconceObjPath,
            SpotBeamWideObjPath,
            SpotBeamFocusObjPath
        };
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

    private static FixtureMaterials EnsureMaterials()
    {
        EnsureFolder("Assets/Materials", "Room1");

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            throw new InvalidOperationException("Could not find shader 'Universal Render Pipeline/Lit'");

        Shader beamShader = Shader.Find(VolumetricBeamShaderName);
        if (beamShader == null)
            throw new InvalidOperationException("Could not find shader '" + VolumetricBeamShaderName + "'");

        var mats = new FixtureMaterials
        {
            Black = CreateOrUpdateLitMat(
                MatBlackPath, urpLit,
                baseColor: new Color(0.09f, 0.095f, 0.105f, 1f),
                metallic: 0.65f,
                smoothness: 0.42f,
                emission: null),

            Brass = CreateOrUpdateLitMat(
                MatBrassPath, urpLit,
                baseColor: new Color(0.76f, 0.60f, 0.34f, 1f),
                metallic: 0.85f,
                smoothness: 0.58f,
                emission: null),

            DarkInner = CreateOrUpdateLitMat(
                MatDarkInnerPath, urpLit,
                baseColor: new Color(0.04f, 0.04f, 0.045f, 1f),
                metallic: 0.20f,
                smoothness: 0.22f,
                emission: null),

            LensNeutral = CreateOrUpdateLitMat(
                MatLensNeutralPath, urpLit,
                baseColor: new Color(1.00f, 0.97f, 0.91f, 1f),
                metallic: 0f,
                smoothness: 0.72f,
                emission: new Color(3.80f, 3.50f, 2.90f, 1f)),

            LensGallery = CreateOrUpdateLitMat(
                MatLensGalleryPath, urpLit,
                baseColor: new Color(1.00f, 0.93f, 0.78f, 1f),
                metallic: 0f,
                smoothness: 0.72f,
                emission: new Color(4.20f, 3.30f, 2.10f, 1f)),

            LensCool = CreateOrUpdateLitMat(
                MatLensCoolPath, urpLit,
                baseColor: new Color(0.95f, 0.98f, 1.00f, 1f),
                metallic: 0f,
                smoothness: 0.72f,
                emission: new Color(3.60f, 3.90f, 4.40f, 1f)),

            BeamNeutral = CreateOrUpdateBeamMat(
                MatBeamNeutralPath, beamShader,
                color: new Color(1.00f, 0.95f, 0.85f, 1f),
                intensity: 0.24f,
                edgePower: 2.0f,
                axialPower: 2.05f,
                coreBoost: 0.70f),

            BeamGallery = CreateOrUpdateBeamMat(
                MatBeamGalleryPath, beamShader,
                color: new Color(1.00f, 0.89f, 0.72f, 1f),
                intensity: 0.28f,
                edgePower: 1.9f,
                axialPower: 1.90f,
                coreBoost: 0.80f),

            BeamCool = CreateOrUpdateBeamMat(
                MatBeamCoolPath, beamShader,
                color: new Color(0.86f, 0.94f, 1.00f, 1f),
                intensity: 0.27f,
                edgePower: 1.9f,
                axialPower: 1.90f,
                coreBoost: 0.80f),
        };

        return mats;
    }

    private static Material CreateOrUpdateBeamMat(
        string assetPath,
        Shader shader,
        Color color,
        float intensity,
        float edgePower,
        float axialPower,
        float coreBoost)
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

        mat.SetColor("_Color", color);
        mat.SetFloat("_Intensity", intensity);
        mat.SetFloat("_EdgePower", edgePower);
        mat.SetFloat("_AxialPower", axialPower);
        mat.SetFloat("_CoreBoost", coreBoost);
        mat.SetFloat("_NearFade", 0.025f);
        EditorUtility.SetDirty(mat);
        return mat;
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

    private static void EnsureFolder(string parentFolder, string childName)
    {
        string full = parentFolder + "/" + childName;
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parentFolder, childName);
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

/// <summary>
/// Triggers RoomOneLightingSetup automatically as soon as the Room 1 fixture OBJ models finish importing.
/// </summary>
internal sealed class RoomOneLightingAssetWatcher : AssetPostprocessor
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
            bool isRoom1Model = path.StartsWith("Assets/Models/Room1/", StringComparison.OrdinalIgnoreCase) &&
                                path.EndsWith(".obj", StringComparison.OrdinalIgnoreCase);
            bool isRoom1Shader = path.StartsWith("Assets/Materials/Room1/", StringComparison.OrdinalIgnoreCase) &&
                                 path.EndsWith(".shader", StringComparison.OrdinalIgnoreCase);
            if (isRoom1Model || isRoom1Shader)
            {
                EditorApplication.delayCall += RoomOneLightingSetup.TryAutoApplyOnce;
                return;
            }
        }
    }
}
