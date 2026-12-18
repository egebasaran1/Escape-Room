using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds a detailed weathered industrial bunker workbench prefab (Assets/Prefabs/RoomThree_Table.prefab)
/// using custom 1024x1024 PBR wood & rusted-iron textures, and places two instances in RoomThree.unity:
/// 1. South flashlight alcove (with TacticalFlashlight resting cleanly on the tabletop).
/// 2. Middle side room (replacing masa.fbx under ClueBox_Root, seated flush at Y = 0.82m).
/// </summary>
[InitializeOnLoad]
public static class RoomThreeTableBuilder
{
    public const string TablePrefabPath = "Assets/Prefabs/RoomThree_Table.prefab";
    public const float TableTopHeight = 0.82f;

    private const string ScenePath = "Assets/Scenes/RoomThree.unity";
    private const string RootFolder = "Assets/Materials/RoomThreeTable";
    private const string TexturesFolder = RootFolder + "/Textures";
    private const string WoodMatPath = RootFolder + "/M_RoomThree_TableWood.mat";
    private const string MetalMatPath = RootFolder + "/M_RoomThree_TableMetal.mat";
    private const string BoltMatPath = RootFolder + "/M_RoomThree_TableBolts.mat";
    private const string MeshesAssetPath = RootFolder + "/RoomThree_TableMeshes.asset";

    private const string PuzzleGroupName = "RoomThree_Puzzle";
    private const string FlashlightTableName = "Flashlight_Table";
    private const string MiddleRoomTableName = "MiddleRoom_Table";
    private const string AppliedPrefKey = "EscapeRoom_RoomThree_CustomTables_v1";

    // Table architectural dimensions (meters)
    private const float Width = 1.18f;
    private const float Depth = 0.68f;
    private const float PlankThickness = 0.044f;

    // Scene placements
    private static readonly Vector3 FlashlightTablePos = new Vector3(1.20f, 0f, 0.56f);
    private static readonly Vector3 FlashlightOnTablePos = new Vector3(1.18f, TableTopHeight + 0.032f, 0.58f);
    private static readonly Quaternion FlashlightOnTableRot = Quaternion.Euler(0f, 38f, 0f);

    private static readonly Vector3 MiddleRoomTablePos = new Vector3(6.60f, 0f, 7.25f);
    private static readonly Vector3 ClueBoxOnTablePos = new Vector3(6.72f, TableTopHeight + 0.002f, 7.25f);
    private static readonly Quaternion ClueBoxOnTableRot = Quaternion.Euler(0f, 180f, 0f);

    static RoomThreeTableBuilder()
    {
        EditorApplication.delayCall += TryAutoBuildOnce;
    }

    private static void TryAutoBuildOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false) && AssetDatabase.LoadAssetAtPath<GameObject>(TablePrefabPath) != null)
            return;

        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), TexturesFolder + "/T_RoomThree_TableWood_Albedo.png")))
            return;

        Scene active = EditorSceneManager.GetActiveScene();
        bool isRoomThreeOpen = string.Equals(active.path, ScenePath, StringComparison.OrdinalIgnoreCase);

        if (!isRoomThreeOpen && active.isDirty)
        {
            Debug.Log("[RoomThreeTableBuilder] Another scene has unsaved changes. Save it and click 'Tools/EscapeRoom/Build & Place RoomThree Tables'.");
            return;
        }

        EditorPrefs.SetBool(AppliedPrefKey, true);
        BuildAndPlaceInternal(promptIfOtherSceneDirty: false);
    }

    [MenuItem("Tools/EscapeRoom/Build & Place RoomThree Tables")]
    public static void BuildAndPlaceTables()
    {
        BuildAndPlaceInternal(promptIfOtherSceneDirty: true);
        EditorPrefs.SetBool(AppliedPrefKey, true);
    }

    private static void BuildAndPlaceInternal(bool promptIfOtherSceneDirty)
    {
        TableMaterials mats = CreateOrUpdateMaterials();
        Mesh[] plankMeshes = CreateOrUpdatePlankMeshes();
        GameObject prefabAsset = BuildAndSaveTablePrefab(mats, plankMeshes);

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

        PlaceTablesInScene(scene, prefabAsset);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
            throw new IOException("Failed to save scene: " + ScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[RoomThreeTableBuilder] Built RoomThree_Table.prefab and placed weathered industrial tables under TacticalFlashlight and ClueBox_Root.");
    }

    private struct TableMaterials
    {
        public Material Wood;
        public Material Metal;
        public Material Bolts;
    }

    private static TableMaterials CreateOrUpdateMaterials()
    {
        EnsureFolderPath("Assets/Prefabs");
        EnsureFolderPath(RootFolder);
        EnsureFolderPath(TexturesFolder);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            urpLit = Shader.Find("Standard");

        // 1. Weathered Timber Plank Material
        Texture2D wAlbedo = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_TableWood_Albedo.png", false, true, false);
        Texture2D wNormal = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_TableWood_Normal.png", true, false, false);
        Texture2D wMask   = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_TableWood_Mask.png",   false, false, true);
        Texture2D wAo     = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_TableWood_AO.png",     false, false, false);

        Material woodMat = LoadOrCreateMaterial(WoodMatPath, urpLit);
        ConfigurePbrMaterial(woodMat, wAlbedo, wNormal, wMask, wAo, bumpScale: 1.50f, metallic: 0f, occlusion: 0.85f);

        // 2. Rusted Blackened Iron Frame Material
        Texture2D mAlbedo = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_TableMetal_Albedo.png", false, true, false);
        Texture2D mNormal = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_TableMetal_Normal.png", true, false, false);
        Texture2D mMask   = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_TableMetal_Mask.png",   false, false, true);
        Texture2D mAo     = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_TableMetal_AO.png",     false, false, false);

        Material metalMat = LoadOrCreateMaterial(MetalMatPath, urpLit);
        ConfigurePbrMaterial(metalMat, mAlbedo, mNormal, mMask, mAo, bumpScale: 1.35f, metallic: 1.0f, occlusion: 0.80f);

        // 3. Worn Steel Bolts & Rivets Material (subtle metallic glint under flashlight)
        Material boltMat = LoadOrCreateMaterial(BoltMatPath, urpLit);
        boltMat.SetFloat("_Surface", 0f);
        boltMat.SetFloat("_WorkflowMode", 1f);
        boltMat.SetColor("_BaseColor", new Color(0.45f, 0.44f, 0.42f, 1f));
        boltMat.SetColor("_Color", new Color(0.45f, 0.44f, 0.42f, 1f));
        boltMat.SetFloat("_Metallic", 0.88f);
        boltMat.SetFloat("_Smoothness", 0.55f);
        EditorUtility.SetDirty(boltMat);

        return new TableMaterials { Wood = woodMat, Metal = metalMat, Bolts = boltMat };
    }

    private static void ConfigurePbrMaterial(
        Material mat,
        Texture2D albedo,
        Texture2D normal,
        Texture2D mask,
        Texture2D ao,
        float bumpScale,
        float metallic,
        float occlusion)
    {
        mat.SetFloat("_Surface", 0f);
        mat.SetFloat("_WorkflowMode", 1f);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetTexture("_BaseMap", albedo);
        mat.SetTextureScale("_BaseMap", Vector2.one);
        mat.SetTextureOffset("_BaseMap", Vector2.zero);

        if (normal != null)
        {
            mat.SetTexture("_BumpMap", normal);
            mat.SetTextureScale("_BumpMap", Vector2.one);
            mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
        }

        if (mask != null)
        {
            mat.SetTexture("_MetallicGlossMap", mask);
            mat.SetTextureScale("_MetallicGlossMap", Vector2.one);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", 1.0f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }

        if (ao != null)
        {
            mat.SetTexture("_OcclusionMap", ao);
            mat.SetTextureScale("_OcclusionMap", Vector2.one);
            mat.SetFloat("_OcclusionStrength", occlusion);
            mat.EnableKeyword("_OCCLUSIONMAP");
        }

        mat.SetFloat("_SpecularHighlights", 1f);
        mat.SetFloat("_EnvironmentReflections", 1f);
        EditorUtility.SetDirty(mat);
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

    private static Texture2D ConfigureAndLoadTexture(string assetPath, bool isNormal, bool isSrgb, bool highQuality)
    {
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = isSrgb;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.textureCompression = highQuality
                ? TextureImporterCompression.CompressedHQ
                : TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    /// <summary>
    /// Creates 5 distinct UV-sliced plank meshes so each wooden board on the tabletop & lower shelf
    /// displays its own unique grain, knots, scratches, and oil stains without repeating!
    /// </summary>
    private static Mesh[] CreateOrUpdatePlankMeshes()
    {
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(MeshesAssetPath) != null)
            AssetDatabase.DeleteAsset(MeshesAssetPath);

        Mesh[] meshes = new Mesh[5];
        for (int i = 0; i < 5; i++)
        {
            float v0 = i * 0.20f;
            float v1 = v0 + 0.20f;
            float uShift = (i * 0.27f) % 1.0f;
            meshes[i] = BuildPlankMesh("TablePlank_Mesh_" + i, uShift, uShift + 0.92f, v0, v1);

            if (i == 0)
                AssetDatabase.CreateAsset(meshes[i], MeshesAssetPath);
            else
                AssetDatabase.AddObjectToAsset(meshes[i], meshes[0]);
        }

        AssetDatabase.SaveAssets();
        return meshes;
    }

    private static GameObject BuildAndSaveTablePrefab(TableMaterials mats, Mesh[] plankMeshes)
    {
        GameObject root = new GameObject("RoomThree_Table");

        try
        {
            Transform visuals = CreateChild(root.transform, "Visuals");

            // --- 1. Tabletop: 5 individual weathered heavy timber planks (top flush at Y = 0.820m) ---
            Transform topPlanks = CreateChild(visuals, "Tabletop_Planks");
            float plankLenX = Width - 0.032f;   // fits tightly inside steel angle-iron rim
            float plankDepthZ = 0.122f;
            float plankGapZ = 0.0055f;
            float totalPlankSpanZ = 5 * plankDepthZ + 4 * plankGapZ; // 0.632m
            float startZ = -totalPlankSpanZ * 0.5f + plankDepthZ * 0.5f;
            float plankCenterY = TableTopHeight - PlankThickness * 0.5f;

            for (int i = 0; i < 5; i++)
            {
                float pz = startZ + i * (plankDepthZ + plankGapZ);
                GameObject plank = new GameObject("TopPlank_" + i);
                plank.transform.SetParent(topPlanks, false);
                plank.transform.localPosition = new Vector3(0f, plankCenterY, pz);
                plank.transform.localScale = new Vector3(plankLenX, PlankThickness, plankDepthZ);
                plank.AddComponent<MeshFilter>().sharedMesh = plankMeshes[i];
                plank.AddComponent<MeshRenderer>().sharedMaterial = mats.Wood;
            }

            // --- 2. Heavy Forged Steel Perimeter Apron & Corner Brackets ---
            Transform frame = CreateChild(visuals, "Steel_Frame");
            float apronHeight = 0.068f;
            float apronCenterY = TableTopHeight - 0.002f - apronHeight * 0.5f; // Top 2mm below wood surface so Clue_Paper slides freely!
            float rimThick = 0.018f;

            // 4 outer angle-iron apron rails
            CreateVisualBox(frame, "Apron_Front", new Vector3(0f, apronCenterY, -Depth * 0.5f + rimThick * 0.5f), new Vector3(Width, apronHeight, rimThick), mats.Metal);
            CreateVisualBox(frame, "Apron_Back",  new Vector3(0f, apronCenterY,  Depth * 0.5f - rimThick * 0.5f), new Vector3(Width, apronHeight, rimThick), mats.Metal);
            CreateVisualBox(frame, "Apron_Left",  new Vector3(-Width * 0.5f + rimThick * 0.5f, apronCenterY, 0f), new Vector3(rimThick, apronHeight, Depth - rimThick * 2f), mats.Metal);
            CreateVisualBox(frame, "Apron_Right", new Vector3( Width * 0.5f - rimThick * 0.5f, apronCenterY, 0f), new Vector3(rimThick, apronHeight, Depth - rimThick * 2f), mats.Metal);

            // 2 central steel under-support crossbars under the planks
            CreateVisualBox(frame, "UnderSupport_Left",  new Vector3(-0.20f, TableTopHeight - PlankThickness - 0.014f, 0f), new Vector3(0.036f, 0.028f, Depth - 0.06f), mats.Metal);
            CreateVisualBox(frame, "UnderSupport_Right", new Vector3( 0.20f, TableTopHeight - PlankThickness - 0.014f, 0f), new Vector3(0.036f, 0.028f, Depth - 0.06f), mats.Metal);

            // Corner gusset plates & decorative rivets/bolts around the apron
            float[] sx = { -1f, 1f };
            float[] sz = { -1f, 1f };
            float legOffX = Width * 0.5f - 0.052f;
            float legOffZ = Depth * 0.5f - 0.052f;

            Transform bolts = CreateChild(visuals, "Hardware_Bolts");

            // Rivets along front & back apron rails
            float[] boltXs = { -0.52f, -0.26f, 0f, 0.26f, 0.52f };
            for (int iz = 0; iz < 2; iz++)
            {
                float zFace = sz[iz] * (Depth * 0.5f + 0.004f);
                for (int ib = 0; ib < boltXs.Length; ib++)
                {
                    CreateVisualCylinder(bolts, $"ApronBolt_FB_{iz}_{ib}",
                        new Vector3(boltXs[ib], apronCenterY, zFace),
                        new Vector3(0.016f, 0.005f, 0.016f), mats.Bolts, new Vector3(90f, 0f, 0f));
                }
            }

            // Rivets along left & right apron rails
            float[] boltZs = { -0.26f, 0f, 0.26f };
            for (int ix = 0; ix < 2; ix++)
            {
                float xFace = sx[ix] * (Width * 0.5f + 0.004f);
                for (int ib = 0; ib < boltZs.Length; ib++)
                {
                    CreateVisualCylinder(bolts, $"ApronBolt_LR_{ix}_{ib}",
                        new Vector3(xFace, apronCenterY, boltZs[ib]),
                        new Vector3(0.016f, 0.005f, 0.016f), mats.Bolts, new Vector3(0f, 0f, 90f));
                }
            }

            // --- 3. 4 Heavy Square Steel Legs, Footplates & Diagonal Industrial Braces ---
            Transform legs = CreateChild(visuals, "Steel_Legs");
            float legSize = 0.050f;
            float footHeight = 0.014f;
            float legTopY = TableTopHeight - PlankThickness;
            float legHeight = legTopY - footHeight;
            float legCenterY = footHeight + legHeight * 0.5f;

            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    float lx = sx[ix] * legOffX;
                    float lz = sz[iz] * legOffZ;
                    string tag = $"{ix}_{iz}";

                    // Main vertical square leg post
                    CreateVisualBox(legs, "Leg_" + tag, new Vector3(lx, legCenterY, lz), new Vector3(legSize, legHeight, legSize), mats.Metal);

                    // Welded heavy steel floor footplate
                    CreateVisualBox(legs, "FootPlate_" + tag, new Vector3(lx, footHeight * 0.5f, lz), new Vector3(0.094f, footHeight, 0.094f), mats.Metal);

                    // Corner anchor bolts on footplate
                    CreateVisualCylinder(bolts, "FootBolt_A_" + tag, new Vector3(lx + sx[ix] * 0.032f, footHeight + 0.004f, lz + sz[iz] * 0.032f), new Vector3(0.012f, 0.004f, 0.012f), mats.Bolts);
                    CreateVisualCylinder(bolts, "FootBolt_B_" + tag, new Vector3(lx - sx[ix] * 0.032f, footHeight + 0.004f, lz - sz[iz] * 0.032f), new Vector3(0.012f, 0.004f, 0.012f), mats.Bolts);

                    // Reinforced corner collar at top of leg
                    CreateVisualBox(frame, "CornerBracket_" + tag,
                        new Vector3(sx[ix] * (Width * 0.5f - 0.012f), apronCenterY, sz[iz] * (Depth * 0.5f - 0.012f)),
                        new Vector3(0.032f, apronHeight + 0.006f, 0.032f), mats.Metal);

                    // Diagonal steel gusset strut along X under the apron
                    CreateVisualBox(legs, "DiagBraceX_" + tag,
                        new Vector3(lx - sx[ix] * 0.085f, legTopY - 0.095f, lz),
                        new Vector3(0.024f, 0.19f, 0.024f), mats.Metal,
                        new Vector3(0f, 0f, sx[ix] * 45f));
                }
            }

            // --- 4. Lower Steel Stretcher Frame + Slatted Weathered Wood Utility Shelf ---
            Transform shelf = CreateChild(visuals, "Lower_Shelf");
            float shelfFrameY = 0.20f;
            float stretcherSize = 0.030f;

            CreateVisualBox(shelf, "Stretcher_Front", new Vector3(0f, shelfFrameY, -legOffZ), new Vector3(legOffX * 2f - legSize, stretcherSize, stretcherSize), mats.Metal);
            CreateVisualBox(shelf, "Stretcher_Back",  new Vector3(0f, shelfFrameY,  legOffZ), new Vector3(legOffX * 2f - legSize, stretcherSize, stretcherSize), mats.Metal);
            CreateVisualBox(shelf, "Stretcher_Left",  new Vector3(-legOffX, shelfFrameY, 0f), new Vector3(stretcherSize, stretcherSize, legOffZ * 2f - legSize), mats.Metal);
            CreateVisualBox(shelf, "Stretcher_Right", new Vector3( legOffX, shelfFrameY, 0f), new Vector3(stretcherSize, stretcherSize, legOffZ * 2f - legSize), mats.Metal);

            // 4 slatted timber shelf boards resting on the lower steel stretchers
            float shelfPlankLenX = legOffX * 2f - legSize - 0.01f;
            float shelfPlankDepthZ = 0.115f;
            float shelfGapZ = 0.014f;
            float shelfSpanZ = 4 * shelfPlankDepthZ + 3 * shelfGapZ;
            float shelfStartZ = -shelfSpanZ * 0.5f + shelfPlankDepthZ * 0.5f;
            float shelfPlankY = shelfFrameY + stretcherSize * 0.5f + 0.014f;

            for (int i = 0; i < 4; i++)
            {
                float szPos = shelfStartZ + i * (shelfPlankDepthZ + shelfGapZ);
                GameObject sPlank = new GameObject("ShelfPlank_" + i);
                sPlank.transform.SetParent(shelf, false);
                sPlank.transform.localPosition = new Vector3(0f, shelfPlankY, szPos);
                sPlank.transform.localScale = new Vector3(shelfPlankLenX, 0.028f, shelfPlankDepthZ);
                sPlank.AddComponent<MeshFilter>().sharedMesh = plankMeshes[(i + 2) % 5];
                sPlank.AddComponent<MeshRenderer>().sharedMaterial = mats.Wood;
            }

            // --- 5. Clean Dedicated Physics Colliders (rock-solid tabletop at EXACTLY Y = 0.820m) ---
            Transform colliders = CreateChild(root.transform, "Colliders");

            AddBoxColliderChild(colliders, "Col_Tabletop",
                new Vector3(0f, TableTopHeight - 0.035f, 0f),
                new Vector3(Width, 0.070f, Depth));

            AddBoxColliderChild(colliders, "Col_LowerShelf",
                new Vector3(0f, shelfFrameY + 0.015f, 0f),
                new Vector3(Width - 0.08f, 0.055f, Depth - 0.08f));

            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    AddBoxColliderChild(colliders, $"Col_Leg_{ix}_{iz}",
                        new Vector3(sx[ix] * legOffX, TableTopHeight * 0.5f, sz[iz] * legOffZ),
                        new Vector3(0.070f, TableTopHeight, 0.070f));
                }
            }

            bool success;
            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, TablePrefabPath, out success);
            if (!success || savedPrefab == null)
                throw new IOException("Failed to save prefab at " + TablePrefabPath);

            return savedPrefab;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static void PlaceTablesInScene(Scene scene, GameObject tablePrefab)
    {
        GameObject puzzleGroup = null;
        GameObject flashlightGo = null;
        GameObject existingFlashlightTable = null;

        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (rootGo.name == PuzzleGroupName)
                puzzleGroup = rootGo;
            else if (rootGo.name == "TacticalFlashlight")
                flashlightGo = rootGo;
            else if (rootGo.name == FlashlightTableName)
                existingFlashlightTable = rootGo;
        }

        if (puzzleGroup == null)
        {
            puzzleGroup = new GameObject(PuzzleGroupName);
            SceneManager.MoveGameObjectToScene(puzzleGroup, scene);
        }

        // Remove any previous Flashlight_Table (at root or inside puzzleGroup)
        if (existingFlashlightTable != null)
            UnityEngine.Object.DestroyImmediate(existingFlashlightTable);
        Transform oldFlashTableChild = puzzleGroup.transform.Find(FlashlightTableName);
        if (oldFlashTableChild != null)
            UnityEngine.Object.DestroyImmediate(oldFlashTableChild.gameObject);

        // 1. Place Flashlight_Table in South Alcove & place TacticalFlashlight cleanly on top
        GameObject flashTable = PrefabUtility.InstantiatePrefab(tablePrefab, scene) as GameObject;
        if (flashTable != null)
        {
            flashTable.name = FlashlightTableName;
            flashTable.transform.SetParent(puzzleGroup.transform, false);
            flashTable.transform.position = FlashlightTablePos;
            flashTable.transform.rotation = Quaternion.identity;
            PrefabUtility.RecordPrefabInstancePropertyModifications(flashTable.transform);
        }

        if (flashlightGo != null)
        {
            flashlightGo.transform.position = FlashlightOnTablePos;
            flashlightGo.transform.rotation = FlashlightOnTableRot;
            PrefabUtility.RecordPrefabInstancePropertyModifications(flashlightGo.transform);
            EditorUtility.SetDirty(flashlightGo.transform);
        }

        // 2. Replace MiddleRoom_Table (old masa.fbx) with RoomThree_Table & seat ClueBox_Root flush on top
        Transform oldMiddleTable = puzzleGroup.transform.Find(MiddleRoomTableName);
        if (oldMiddleTable != null)
            UnityEngine.Object.DestroyImmediate(oldMiddleTable.gameObject);

        GameObject middleTable = PrefabUtility.InstantiatePrefab(tablePrefab, scene) as GameObject;
        if (middleTable != null)
        {
            middleTable.name = MiddleRoomTableName;
            middleTable.transform.SetParent(puzzleGroup.transform, false);
            middleTable.transform.position = MiddleRoomTablePos;
            middleTable.transform.rotation = Quaternion.identity;
            PrefabUtility.RecordPrefabInstancePropertyModifications(middleTable.transform);
        }

        Transform clueBox = puzzleGroup.transform.Find("ClueBox_Root");
        if (clueBox != null)
        {
            clueBox.position = ClueBoxOnTablePos;
            clueBox.rotation = ClueBoxOnTableRot;
            PrefabUtility.RecordPrefabInstancePropertyModifications(clueBox);
            EditorUtility.SetDirty(clueBox);
        }

        if (flashTable != null)
            Selection.activeGameObject = flashTable;
    }

    private static Mesh BuildPlankMesh(string meshName, float u0, float u1, float v0, float v1)
    {
        Vector3[] verts = new Vector3[24];
        Vector3[] norms = new Vector3[24];
        Vector2[] uvs = new Vector2[24];
        int[] tris = new int[36];

        float vMid0 = v0 + (v1 - v0) * 0.25f;
        float vMid1 = v0 + (v1 - v0) * 0.75f;

        // Top (+Y): full plank length along X (U), plank width along Z (V)
        SetQuad(0, verts, norms, uvs, tris,
            new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f,  0.5f),
            new Vector3( 0.5f, 0.5f,  0.5f), new Vector3( 0.5f, 0.5f, -0.5f),
            Vector3.up,
            new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));

        // Bottom (-Y)
        SetQuad(1, verts, norms, uvs, tris,
            new Vector3(-0.5f, -0.5f,  0.5f), new Vector3(-0.5f, -0.5f, -0.5f),
            new Vector3( 0.5f, -0.5f, -0.5f), new Vector3( 0.5f, -0.5f,  0.5f),
            Vector3.down,
            new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));

        // Front (-Z)
        SetQuad(2, verts, norms, uvs, tris,
            new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f,  0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f, -0.5f), new Vector3( 0.5f, -0.5f, -0.5f),
            Vector3.back,
            new Vector2(u0, vMid0), new Vector2(u0, vMid1), new Vector2(u1, vMid1), new Vector2(u1, vMid0));

        // Back (+Z)
        SetQuad(3, verts, norms, uvs, tris,
            new Vector3( 0.5f, -0.5f,  0.5f), new Vector3( 0.5f,  0.5f,  0.5f),
            new Vector3(-0.5f,  0.5f,  0.5f), new Vector3(-0.5f, -0.5f,  0.5f),
            Vector3.forward,
            new Vector2(u0, vMid0), new Vector2(u0, vMid1), new Vector2(u1, vMid1), new Vector2(u1, vMid0));

        // Left end-grain (-X)
        SetQuad(4, verts, norms, uvs, tris,
            new Vector3(-0.5f, -0.5f,  0.5f), new Vector3(-0.5f,  0.5f,  0.5f),
            new Vector3(-0.5f,  0.5f, -0.5f), new Vector3(-0.5f, -0.5f, -0.5f),
            Vector3.left,
            new Vector2(u0, v0), new Vector2(u0 + 0.08f, v0), new Vector2(u0 + 0.08f, v1), new Vector2(u0, v1));

        // Right end-grain (+X)
        SetQuad(5, verts, norms, uvs, tris,
            new Vector3( 0.5f, -0.5f, -0.5f), new Vector3( 0.5f,  0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f,  0.5f), new Vector3( 0.5f, -0.5f,  0.5f),
            Vector3.right,
            new Vector2(u1 - 0.08f, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u1 - 0.08f, v1));

        Mesh m = new Mesh
        {
            name = meshName,
            vertices = verts,
            normals = norms,
            uv = uvs,
            triangles = tris
        };
        m.RecalculateTangents();
        m.RecalculateBounds();
        return m;
    }

    private static void SetQuad(
        int face, Vector3[] verts, Vector3[] norms, Vector2[] uvs, int[] tris,
        Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 n,
        Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
    {
        int v = face * 4, t = face * 6;
        verts[v + 0] = v0; verts[v + 1] = v1; verts[v + 2] = v2; verts[v + 3] = v3;
        norms[v + 0] = n;  norms[v + 1] = n;  norms[v + 2] = n;  norms[v + 3] = n;
        uvs[v + 0] = uv0;  uvs[v + 1] = uv1;  uvs[v + 2] = uv2;  uvs[v + 3] = uv3;
        tris[t + 0] = v + 0; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
        tris[t + 3] = v + 0; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
    }

    private static Transform CreateChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void CreateVisualBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = euler.HasValue ? Quaternion.Euler(euler.Value) : Quaternion.identity;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static void CreateVisualCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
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

    private static void AddBoxColliderChild(Transform parent, string name, Vector3 center, Vector3 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        BoxCollider col = go.AddComponent<BoxCollider>();
        col.center = Vector3.zero;
        col.size = size;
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
