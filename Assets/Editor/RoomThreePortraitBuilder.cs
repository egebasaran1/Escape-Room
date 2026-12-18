using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds a massive ornate antique framed creepy family portrait with HDR emissive glowing red eyes
/// (only on Father, Mother, and Nurse — not the two children) and mounts it across the South Wall
/// of the East Square Room (the wall to the right when facing the Exit Door) in RoomThree.unity.
/// </summary>
[InitializeOnLoad]
public static class RoomThreePortraitBuilder
{
    private const string ScenePath = "Assets/Scenes/RoomThree.unity";
    private const string PortraitRootName = "CreepyFamilyPortrait_Root";
    private const string RootFolder = "Assets/Materials/RoomThreePortrait";
    private const string TexturesFolder = RootFolder + "/Textures";

    private const string PortraitMatPath = RootFolder + "/M_RoomThree_FamilyPortrait.mat";
    private const string FrameWoodMatPath = RootFolder + "/M_RoomThree_PortraitFrameWood.mat";
    private const string FrameGoldMatPath = RootFolder + "/M_RoomThree_PortraitFrameBronze.mat";
    private const string BulbMatPath = RootFolder + "/M_RoomThree_PictureLightBulb.mat";

    private const string AlbedoPath = TexturesFolder + "/T_RoomThree_FamilyPortrait_Albedo.png";
    private const string EmissionPath = TexturesFolder + "/T_RoomThree_FamilyPortrait_Emission.png";
    private const string NormalPath = TexturesFolder + "/T_RoomThree_FamilyPortrait_Normal.png";
    private const string MaskPath = TexturesFolder + "/T_RoomThree_FamilyPortrait_Mask.png";

    private const string AppliedPrefKey = "EscapeRoom_RoomThree_CreepyPortrait_v2";

    // East Square Room South Wall interior face: Z = 0.0, X in [12.2..21.2] (center 16.7), Y in [0..3.6]
    // Facing East (+X) toward ExitDoor -> right wall is South Wall (Z = 0.0), facing North (+Z) into room!
    private static readonly Vector3 WallMountPos = new Vector3(16.70f, 1.81f, 0.0f);
    private static readonly Quaternion WallMountRot = Quaternion.Euler(0f, 180f, 0f); // local -Z -> world +Z

    // Massive wall-filling 16:9 canvas (5.50m x 3.09375m) + 0.20m ornate frame -> 5.90m x 3.49m total!
    private const float CanvasWidth = 5.50f;
    private const float CanvasHeight = 3.09375f;

    static RoomThreePortraitBuilder()
    {
        EditorApplication.delayCall += TryAutoBuildOnce;
    }

    private static void TryAutoBuildOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false))
            return;

        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), AlbedoPath)))
            return;

        Scene active = EditorSceneManager.GetActiveScene();
        bool isRoomThreeOpen = string.Equals(active.path, ScenePath, StringComparison.OrdinalIgnoreCase);

        if (!isRoomThreeOpen && active.isDirty)
        {
            Debug.Log("[RoomThreePortraitBuilder] Another scene has unsaved changes. Save it and click 'Tools/EscapeRoom/Build RoomThree Creepy Portrait'.");
            return;
        }

        EditorPrefs.SetBool(AppliedPrefKey, true);
        BuildPortraitInternal(promptIfOtherSceneDirty: false);
    }

    [MenuItem("Tools/EscapeRoom/Build RoomThree Creepy Portrait")]
    public static void BuildCreepyPortrait()
    {
        BuildPortraitInternal(promptIfOtherSceneDirty: true);
        EditorPrefs.SetBool(AppliedPrefKey, true);
    }

    private static void BuildPortraitInternal(bool promptIfOtherSceneDirty)
    {
        PortraitMaterials mats = CreateOrUpdateMaterials();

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

        // Remove any previous instance before rebuilding cleanly
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (rootGo.name == PortraitRootName)
                UnityEngine.Object.DestroyImmediate(rootGo);
        }

        GameObject portraitRoot = BuildFrameAndCanvas(scene, mats);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
            throw new IOException("Failed to save scene: " + ScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.activeGameObject = portraitRoot;
        Debug.Log("[RoomThreePortraitBuilder] Mounted massive CreepyFamilyPortrait_Root on EastRoom South Wall (right of ExitDoor) in RoomThree.unity.");
    }

    private struct PortraitMaterials
    {
        public Material Portrait;
        public Material FrameWood;
        public Material FrameBronze;
        public Material LampBulb;
    }

    private static PortraitMaterials CreateOrUpdateMaterials()
    {
        EnsureFolderPath(RootFolder);
        EnsureFolderPath(TexturesFolder);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            urpLit = Shader.Find("Standard");

        Texture2D albedo   = ConfigureAndLoadTexture(AlbedoPath,   isNormal: false, isSrgb: true,  clamp: true,  maxSize: 2048);
        Texture2D emission = ConfigureAndLoadTexture(EmissionPath, isNormal: false, isSrgb: true,  clamp: true,  maxSize: 2048);
        Texture2D normal   = ConfigureAndLoadTexture(NormalPath,   isNormal: true,  isSrgb: false, clamp: false, maxSize: 512);
        Texture2D mask     = ConfigureAndLoadTexture(MaskPath,     isNormal: false, isSrgb: false, clamp: true,  maxSize: 512);

        // 1. Portrait material with dusty glass sheen + HDR glowing red eyes emission map
        Material portraitMat = LoadOrCreateMaterial(PortraitMatPath, urpLit);
        portraitMat.SetFloat("_Surface", 0f);
        portraitMat.SetFloat("_WorkflowMode", 1f);
        portraitMat.SetColor("_BaseColor", Color.white);
        portraitMat.SetColor("_Color", Color.white);
        portraitMat.SetTexture("_BaseMap", albedo);
        portraitMat.SetTextureScale("_BaseMap", Vector2.one);
        portraitMat.SetTextureOffset("_BaseMap", Vector2.zero);

        if (normal != null)
        {
            portraitMat.SetTexture("_BumpMap", normal);
            portraitMat.SetTextureScale("_BumpMap", new Vector2(3f, 2f));
            portraitMat.SetFloat("_BumpScale", 0.35f);
            portraitMat.EnableKeyword("_NORMALMAP");
        }

        if (mask != null)
        {
            portraitMat.SetTexture("_MetallicGlossMap", mask);
            portraitMat.SetTextureScale("_MetallicGlossMap", Vector2.one);
            portraitMat.SetFloat("_Metallic", 0f);
            portraitMat.SetFloat("_Smoothness", 1.0f);
            portraitMat.SetFloat("_SmoothnessTextureChannel", 0f);
            portraitMat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }

        if (emission != null)
        {
            portraitMat.SetTexture("_EmissionMap", emission);
            portraitMat.SetTextureScale("_EmissionMap", Vector2.one);
            portraitMat.SetTextureOffset("_EmissionMap", Vector2.zero);
            // Piercing HDR crimson glow so the 6 adult eyes stare out of the darkness even before flashlight hits!
            portraitMat.SetColor("_EmissionColor", new Color(3.8f, 0.14f, 0.08f, 1f));
            portraitMat.EnableKeyword("_EMISSION");
            portraitMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        portraitMat.SetFloat("_SpecularHighlights", 1f);
        portraitMat.SetFloat("_EnvironmentReflections", 1f);
        EditorUtility.SetDirty(portraitMat);

        // 2. Antique charred/aged dark walnut frame wood (reuses our weathered wood normal map if present!)
        Material frameWoodMat = LoadOrCreateMaterial(FrameWoodMatPath, urpLit);
        frameWoodMat.SetFloat("_Surface", 0f);
        frameWoodMat.SetFloat("_WorkflowMode", 1f);
        frameWoodMat.SetColor("_BaseColor", new Color(0.11f, 0.085f, 0.068f, 1f));
        frameWoodMat.SetColor("_Color", new Color(0.11f, 0.085f, 0.068f, 1f));
        frameWoodMat.SetFloat("_Metallic", 0.04f);
        frameWoodMat.SetFloat("_Smoothness", 0.24f);

        Texture2D tableWoodNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Materials/RoomThreeTable/Textures/T_RoomThree_TableWood_Normal.png");
        if (tableWoodNormal != null)
        {
            frameWoodMat.SetTexture("_BumpMap", tableWoodNormal);
            frameWoodMat.SetTextureScale("_BumpMap", new Vector2(3f, 1f));
            frameWoodMat.SetFloat("_BumpScale", 0.9f);
            frameWoodMat.EnableKeyword("_NORMALMAP");
        }
        EditorUtility.SetDirty(frameWoodMat);

        // 3. Tarnished antique dark bronze/gold inner fillet & corner plaques
        Material frameBronzeMat = LoadOrCreateMaterial(FrameGoldMatPath, urpLit);
        frameBronzeMat.SetFloat("_Surface", 0f);
        frameBronzeMat.SetFloat("_WorkflowMode", 1f);
        frameBronzeMat.SetColor("_BaseColor", new Color(0.36f, 0.28f, 0.14f, 1f));
        frameBronzeMat.SetColor("_Color", new Color(0.36f, 0.28f, 0.14f, 1f));
        frameBronzeMat.SetFloat("_Metallic", 0.82f);
        frameBronzeMat.SetFloat("_Smoothness", 0.44f);
        EditorUtility.SetDirty(frameBronzeMat);

        // 4. Warm dim vintage picture-light filament glass tube
        Material bulbMat = LoadOrCreateMaterial(BulbMatPath, urpLit);
        bulbMat.SetFloat("_Surface", 0f);
        bulbMat.SetFloat("_WorkflowMode", 1f);
        bulbMat.SetColor("_BaseColor", new Color(1.0f, 0.88f, 0.66f, 1f));
        bulbMat.SetColor("_Color", new Color(1.0f, 0.88f, 0.66f, 1f));
        bulbMat.SetFloat("_Metallic", 0f);
        bulbMat.SetFloat("_Smoothness", 0.75f);
        bulbMat.SetColor("_EmissionColor", new Color(1.6f, 1.15f, 0.62f, 1f));
        bulbMat.EnableKeyword("_EMISSION");
        bulbMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(bulbMat);

        return new PortraitMaterials { Portrait = portraitMat, FrameWood = frameWoodMat, FrameBronze = frameBronzeMat, LampBulb = bulbMat };
    }

    private static GameObject BuildFrameAndCanvas(Scene scene, PortraitMaterials mats)
    {
        GameObject root = new GameObject(PortraitRootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = WallMountPos;
        root.transform.rotation = WallMountRot;

        // Note: With WallMountRot = Y 180°, local -Z points +Z (North, OUT into the room)!
        // 1. Solid dark backing panel flush against South Wall
        CreateBox(root.transform, "Backing_Board",
            new Vector3(0f, 0f, -0.015f),
            new Vector3(CanvasWidth + 0.10f, CanvasHeight + 0.10f, 0.030f),
            mats.FrameWood, withCollider: true);

        // 2. Portrait Canvas Quad (faces local -Z -> world +Z into room; u=0 is local -X -> world +X = viewer's LEFT!)
        GameObject canvasGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        canvasGo.name = "Portrait_Canvas";
        canvasGo.transform.SetParent(root.transform, false);
        canvasGo.transform.localPosition = new Vector3(0f, 0f, -0.032f);
        canvasGo.transform.localRotation = Quaternion.identity;
        canvasGo.transform.localScale = new Vector3(CanvasWidth, CanvasHeight, 1f);
        canvasGo.GetComponent<MeshRenderer>().sharedMaterial = mats.Portrait;
        UnityEngine.Object.DestroyImmediate(canvasGo.GetComponent<Collider>());

        // 3. Inner Tarnished Antique Bronze Fillet Moulding (tightly borders the photograph)
        Transform innerTrim = CreateGroup(root.transform, "Frame_InnerBronzeTrim");
        float inW = 0.042f;
        float inDepth = 0.055f;
        float inZ = -inDepth * 0.5f - 0.01f;
        float halfW = CanvasWidth * 0.5f;
        float halfH = CanvasHeight * 0.5f;

        CreateBox(innerTrim, "Inner_Top",    new Vector3(0f,  halfH + inW * 0.5f, inZ), new Vector3(CanvasWidth + inW * 2f, inW, inDepth), mats.FrameBronze);
        CreateBox(innerTrim, "Inner_Bottom", new Vector3(0f, -halfH - inW * 0.5f, inZ), new Vector3(CanvasWidth + inW * 2f, inW, inDepth), mats.FrameBronze);
        CreateBox(innerTrim, "Inner_Left",   new Vector3(-halfW - inW * 0.5f, 0f, inZ), new Vector3(inW, CanvasHeight, inDepth), mats.FrameBronze);
        CreateBox(innerTrim, "Inner_Right",  new Vector3( halfW + inW * 0.5f, 0f, inZ), new Vector3(inW, CanvasHeight, inDepth), mats.FrameBronze);

        // 4. Stepped Mid-Tier Dark Carved Wood Frame
        Transform midFrame = CreateGroup(root.transform, "Frame_MidWood");
        float midW = 0.075f;
        float midDepth = 0.088f;
        float midZ = -midDepth * 0.5f;
        float midOffW = halfW + inW + midW * 0.5f;
        float midOffH = halfH + inW + midW * 0.5f;

        CreateBox(midFrame, "Mid_Top",    new Vector3(0f,  midOffH, midZ), new Vector3(CanvasWidth + (inW + midW) * 2f, midW, midDepth), mats.FrameWood);
        CreateBox(midFrame, "Mid_Bottom", new Vector3(0f, -midOffH, midZ), new Vector3(CanvasWidth + (inW + midW) * 2f, midW, midDepth), mats.FrameWood);
        CreateBox(midFrame, "Mid_Left",   new Vector3(-midOffW, 0f, midZ), new Vector3(midW, CanvasHeight + inW * 2f, midDepth), mats.FrameWood);
        CreateBox(midFrame, "Mid_Right",  new Vector3( midOffW, 0f, midZ), new Vector3(midW, CanvasHeight + inW * 2f, midDepth), mats.FrameWood);

        // 5. Heavy Outer Stepped Moulding Crown
        Transform outerFrame = CreateGroup(root.transform, "Frame_OuterMoulding");
        float outW = 0.082f;
        float outDepth = 0.125f;
        float outZ = -outDepth * 0.5f;
        float outOffW = halfW + inW + midW + outW * 0.5f;
        float outOffH = halfH + inW + midW + outW * 0.5f;
        float totalOuterW = CanvasWidth + (inW + midW + outW) * 2f;
        float totalInnerH = CanvasHeight + (inW + midW) * 2f;

        CreateBox(outerFrame, "Outer_Top",    new Vector3(0f,  outOffH, outZ), new Vector3(totalOuterW, outW, outDepth), mats.FrameWood, withCollider: true);
        CreateBox(outerFrame, "Outer_Bottom", new Vector3(0f, -outOffH, outZ), new Vector3(totalOuterW, outW, outDepth), mats.FrameWood, withCollider: true);
        CreateBox(outerFrame, "Outer_Left",   new Vector3(-outOffW, 0f, outZ), new Vector3(outW, totalInnerH, outDepth), mats.FrameWood, withCollider: true);
        CreateBox(outerFrame, "Outer_Right",  new Vector3( outOffW, 0f, outZ), new Vector3(outW, totalInnerH, outDepth), mats.FrameWood, withCollider: true);

        // 6. Ornate Tarnished Bronze Corner Plaques & Center Accents
        Transform ornaments = CreateGroup(root.transform, "Frame_Ornaments");
        float[] sx = { -1f, 1f };
        float[] sy = { -1f, 1f };
        for (int ix = 0; ix < 2; ix++)
        {
            for (int iy = 0; iy < 2; iy++)
            {
                float cx = sx[ix] * (outOffW - 0.02f);
                float cy = sy[iy] * (outOffH - 0.02f);
                CreateBox(ornaments, $"CornerPlaque_{ix}_{iy}",
                    new Vector3(cx, cy, -outDepth - 0.008f),
                    new Vector3(0.21f, 0.21f, 0.018f),
                    mats.FrameBronze);

                CreateBox(ornaments, $"CornerMedallion_{ix}_{iy}",
                    new Vector3(cx, cy, -outDepth - 0.022f),
                    new Vector3(0.095f, 0.095f, 0.014f),
                    mats.FrameBronze,
                    new Vector3(0f, 0f, 45f));
            }
        }

        // Top & bottom center antique crest bar
        CreateBox(ornaments, "Top_Crest",    new Vector3(0f,  outOffH, -outDepth - 0.010f), new Vector3(0.46f, 0.11f, 0.022f), mats.FrameBronze);
        CreateBox(ornaments, "Bottom_Crest", new Vector3(0f, -outOffH, -outDepth - 0.010f), new Vector3(0.46f, 0.11f, 0.022f), mats.FrameBronze);

        // 7. Twin Antique Bronze Picture Lights mounted on top frame over the left & right children
        Transform pictureLights = CreateGroup(root.transform, "Frame_PictureLights");
        BuildAntiquePictureLight(pictureLights, "PictureLight_LeftChild",  localX: -1.85f, mountY: outOffH - 0.01f, frameFrontZ: -outDepth, aimTargetX: -1.92f, mats);
        BuildAntiquePictureLight(pictureLights, "PictureLight_RightChild", localX:  1.85f, mountY: outOffH - 0.01f, frameFrontZ: -outDepth, aimTargetX:  1.92f, mats);

        return root;
    }

    private static void BuildAntiquePictureLight(
        Transform parent,
        string name,
        float localX,
        float mountY,
        float frameFrontZ,
        float aimTargetX,
        PortraitMaterials mats)
    {
        Transform lamp = CreateGroup(parent, name);
        lamp.localPosition = new Vector3(localX, mountY, frameFrontZ);
        lamp.localRotation = Quaternion.identity;

        // Ornate bronze mounting plate bolted onto the upper frame moulding
        CreateBox(lamp, "MountPlate", new Vector3(0f, 0f, -0.012f), new Vector3(0.28f, 0.072f, 0.024f), mats.FrameBronze);
        CreateCylinder(lamp, "MountStud_L", new Vector3(-0.11f, 0f, -0.026f), new Vector3(0.018f, 0.008f, 0.018f), mats.FrameBronze, new Vector3(90f, 0f, 0f));
        CreateCylinder(lamp, "MountStud_R", new Vector3( 0.11f, 0f, -0.026f), new Vector3(0.018f, 0.008f, 0.018f), mats.FrameBronze, new Vector3(90f, 0f, 0f));

        // Twin antique bronze support arms extending forward into the room (local -Z)
        float armLen = 0.34f;
        float[] armXs = { -0.09f, 0.09f };
        for (int i = 0; i < armXs.Length; i++)
        {
            string tag = i == 0 ? "L" : "R";
            CreateCylinder(lamp, "ArmHoriz_" + tag,
                new Vector3(armXs[i], 0.010f, -0.02f - armLen * 0.5f),
                new Vector3(0.016f, armLen * 0.5f, 0.016f),
                mats.FrameBronze, new Vector3(90f, 0f, 0f));

            CreateCylinder(lamp, "ArmDrop_" + tag,
                new Vector3(armXs[i], -0.020f, -0.02f - armLen),
                new Vector3(0.016f, 0.032f, 0.016f),
                mats.FrameBronze);
        }

        // Wide antique tubular brass/bronze lamp hood (0.76m wide, tilted slightly toward the portrait)
        float hoodZ = -0.02f - armLen;
        float hoodY = -0.048f;
        Transform hoodPivot = CreateGroup(lamp, "ShadeHood");
        hoodPivot.localPosition = new Vector3(0f, hoodY, hoodZ);
        hoodPivot.localRotation = Quaternion.Euler(22f, 0f, 0f);

        CreateCylinder(hoodPivot, "HoodBody", Vector3.zero, new Vector3(0.068f, 0.38f, 0.068f), mats.FrameBronze, new Vector3(0f, 0f, 90f));
        CreateCylinder(hoodPivot, "HoodEndCap_L", new Vector3(-0.385f, 0f, 0f), new Vector3(0.074f, 0.012f, 0.074f), mats.FrameBronze, new Vector3(0f, 0f, 90f));
        CreateCylinder(hoodPivot, "HoodEndCap_R", new Vector3( 0.385f, 0f, 0f), new Vector3(0.074f, 0.012f, 0.074f), mats.FrameBronze, new Vector3(0f, 0f, 90f));

        // Warm glowing frosted tube tucked underneath the hood facing down toward the portrait
        CreateCylinder(hoodPivot, "WarmBulbTube", new Vector3(0f, -0.028f, 0.014f), new Vector3(0.028f, 0.33f, 0.028f), mats.LampBulb, new Vector3(0f, 0f, 90f));

        // Focused warm museum SpotLight aimed down onto the child's silhouette on the canvas
        GameObject lightGo = new GameObject("SpotLight");
        lightGo.transform.SetParent(lamp, false);
        lightGo.transform.localPosition = new Vector3(0f, hoodY - 0.055f, hoodZ + 0.01f);

        // Aim from lamp position directly toward the child on the portrait canvas (z = +0.093 relative to frameFrontZ)
        Vector3 localTarget = new Vector3(aimTargetX - localX, -mountY - 0.30f, -frameFrontZ - 0.032f);
        Vector3 aimDir = (localTarget - lightGo.transform.localPosition).normalized;
        lightGo.transform.localRotation = Quaternion.LookRotation(aimDir, Vector3.up);

        Light spot = lightGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(1.0f, 0.85f, 0.62f, 1f);
        spot.intensity = 4.2f;
        spot.range = 4.5f;
        spot.spotAngle = 72f;
        spot.innerSpotAngle = 32f;
        spot.shadows = LightShadows.None;
    }

    private static void CreateCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = euler.HasValue ? Quaternion.Euler(euler.Value) : Quaternion.identity;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static Material LoadOrCreateMaterial(string path, Shader shader)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
            mat.name = Path.GetFileNameWithoutExtension(path);
        }
        return mat;
    }

    private static Texture2D ConfigureAndLoadTexture(string assetPath, bool isNormal, bool isSrgb, bool clamp, int maxSize)
    {
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = isSrgb;
            importer.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = maxSize;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static Transform CreateGroup(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null, bool withCollider = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = euler.HasValue ? Quaternion.Euler(euler.Value) : Quaternion.identity;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!withCollider)
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static void EnsureFolderPath(string folderPath)
    {
        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
