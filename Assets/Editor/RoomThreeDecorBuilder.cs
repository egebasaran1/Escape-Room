using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds and installs the Room Three horror corridor & room atmospheric details:
/// 1. Adds LampFlickerController to PendantLamp_TopCorridorMid (faulty flickering corridor lamp).
/// 2. Mounts SecurityCamera.prefab on the East Wall directly above Keypad_Root (tracking the player).
/// 3. Builds a weathered half-open vintage nurse Medicine Cabinet on the Top Corridor North Wall
///    (across from the Middle Room doorway) with bottles & bandages inside.
/// 4. Runs overhead paired rusted industrial pipes with couplings, elbows, wall brackets, and a
///    rusted red valve wheel along the Entry, West, Top, and East Connector corridors.
/// </summary>
[InitializeOnLoad]
public static class RoomThreeDecorBuilder
{
    private const string ScenePath = "Assets/Scenes/RoomThree.unity";
    private const string SecurityCameraPrefabPath = "Assets/Prefabs/SecurityCamera.prefab";
    private const string DecorRootName = "RoomThree_Decor";
    private const string LampGroupName = "RoomThree_PendantLamps";
    private const string FlickerLampName = "PendantLamp_TopCorridorMid";

    private const string RootFolder = "Assets/Materials/RoomThreeDecor";
    private const string TexturesFolder = RootFolder + "/Textures";
    private const string MedDoorMatPath = RootFolder + "/M_RoomThree_MedCabinetDoor.mat";
    private const string MedBodyMatPath = RootFolder + "/M_RoomThree_MedCabinetBody.mat";
    private const string PipeMatPath = RootFolder + "/M_RoomThree_RustedPipe.mat";
    private const string ValveMatPath = RootFolder + "/M_RoomThree_ValveRed.mat";
    private const string AmberGlassMatPath = RootFolder + "/M_RoomThree_BottleAmber.mat";
    private const string GreenGlassMatPath = RootFolder + "/M_RoomThree_BottleGreen.mat";
    private const string GauzeMatPath = RootFolder + "/M_RoomThree_GauzeWhite.mat";

    private const string AppliedPrefKey = "EscapeRoom_RoomThree_Decor_v1";

    // SecurityCamera mounted flush on East Wall (X=21.20) right above Keypad_Root (21.172, 1.38, 3.08)
    // Local +Z of SecurityCamera is lens direction -> Y=-90° points West (-X) into East Square Room!
    private static readonly Vector3 SecurityCamPos = new Vector3(21.20f, 2.55f, 3.08f);
    private static readonly Quaternion SecurityCamRot = Quaternion.Euler(0f, -90f, 0f);

    // Vintage Medicine Cabinet mounted on Top Corridor North Wall (Z=13.60) right across from Middle Room doorway (X=6.2)
    private static readonly Vector3 MedCabinetPos = new Vector3(6.20f, 1.52f, 13.60f);
    private static readonly Quaternion MedCabinetRot = Quaternion.identity; // local -Z faces South (-Z) into Top Corridor!

    static RoomThreeDecorBuilder()
    {
        EditorApplication.delayCall += TryAutoBuildOnce;
    }

    private static void TryAutoBuildOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false))
            return;

        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), TexturesFolder + "/T_RoomThree_MedCabinet_Albedo.png")))
            return;

        Scene active = EditorSceneManager.GetActiveScene();
        bool isRoomThreeOpen = string.Equals(active.path, ScenePath, StringComparison.OrdinalIgnoreCase);

        if (!isRoomThreeOpen && active.isDirty)
        {
            Debug.Log("[RoomThreeDecorBuilder] Another scene has unsaved changes. Save it and click 'Tools/EscapeRoom/Build RoomThree Decor'.");
            return;
        }

        EditorPrefs.SetBool(AppliedPrefKey, true);
        BuildDecorInternal(promptIfOtherSceneDirty: false);
    }

    [MenuItem("Tools/EscapeRoom/Build RoomThree Decor")]
    public static void BuildRoomThreeDecor()
    {
        BuildDecorInternal(promptIfOtherSceneDirty: true);
        EditorPrefs.SetBool(AppliedPrefKey, true);
    }

    private static void BuildDecorInternal(bool promptIfOtherSceneDirty)
    {
        DecorMaterials mats = CreateOrUpdateMaterials();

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

        // Clean any prior RoomThree_Decor container before rebuilding
        Transform lampGroup = null;
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            if (rootGo.name == DecorRootName)
                UnityEngine.Object.DestroyImmediate(rootGo);
            else if (rootGo.name == LampGroupName)
                lampGroup = rootGo.transform;
        }

        GameObject decorRoot = new GameObject(DecorRootName);
        SceneManager.MoveGameObjectToScene(decorRoot, scene);

        // 1. Faulty flickering lamp on Top Corridor Mid PendantLamp
        AttachFlickerToCorridorLamp(lampGroup);

        // 2. Security camera mounted directly above Keypad_Root
        MountSecurityCameraAboveKeypad(scene, decorRoot.transform);

        // 3. Weathered half-open nurse Medicine Cabinet on Top Corridor North Wall
        BuildVintageMedicineCabinet(decorRoot.transform, mats);

        // 4. Overhead rusted industrial pipes along all corridors + side valve wheel
        BuildOverheadCorridorPipes(decorRoot.transform, mats);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
            throw new IOException("Failed to save scene: " + ScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.activeGameObject = decorRoot;
        Debug.Log("[RoomThreeDecorBuilder] Built flickering corridor lamp, Keypad security camera, vintage medicine cabinet, and overhead rusted pipes in RoomThree.unity.");
    }

    #region 1. Faulty Flickering Lamp

    private static void AttachFlickerToCorridorLamp(Transform lampGroup)
    {
        if (lampGroup == null)
        {
            Debug.LogWarning("[RoomThreeDecorBuilder] RoomThree_PendantLamps not found; skipping flicker setup.");
            return;
        }

        Transform flickerLamp = lampGroup.Find(FlickerLampName);
        if (flickerLamp == null)
        {
            Debug.LogWarning("[RoomThreeDecorBuilder] " + FlickerLampName + " not found under " + LampGroupName);
            return;
        }

        LampFlickerController flicker = flickerLamp.GetComponent<LampFlickerController>();
        if (flicker == null)
            flicker = flickerLamp.gameObject.AddComponent<LampFlickerController>();

        SerializedObject so = new SerializedObject(flicker);
        so.FindProperty("minCalmDuration").floatValue = 2.0f;
        so.FindProperty("maxCalmDuration").floatValue = 5.0f;
        so.FindProperty("minFlickerSteps").intValue = 3;
        so.FindProperty("maxFlickerSteps").intValue = 8;
        so.FindProperty("bulbColor").colorValue = new Color(1.0f, 0.84f, 0.62f, 1f);
        so.FindProperty("baseEmissionIntensity").floatValue = 0.65f;
        so.FindProperty("minDipMultiplier").floatValue = 0.04f;
        so.FindProperty("blackoutChance").floatValue = 0.30f;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(flicker);
    }

    #endregion

    #region 2. Security Camera Above Keypad

    private static void MountSecurityCameraAboveKeypad(Scene scene, Transform parent)
    {
        GameObject camPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SecurityCameraPrefabPath);
        if (camPrefab == null)
        {
            Debug.LogWarning("[RoomThreeDecorBuilder] SecurityCamera prefab not found at " + SecurityCameraPrefabPath);
            return;
        }

        GameObject camInstance = PrefabUtility.InstantiatePrefab(camPrefab, scene) as GameObject;
        if (camInstance == null)
            return;

        camInstance.name = "SecurityCamera_Keypad";
        camInstance.transform.SetParent(parent, false);
        camInstance.transform.position = SecurityCamPos;
        camInstance.transform.rotation = SecurityCamRot;
        PrefabUtility.RecordPrefabInstancePropertyModifications(camInstance.transform);

        SecurityCameraController ctrl = camInstance.GetComponent<SecurityCameraController>();
        if (ctrl != null)
        {
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("enableSweep").boolValue = true;
            so.FindProperty("trackPlayer").boolValue = true; // Slowly follows the player while entering the PIN!
            so.FindProperty("trackSmoothSpeed").floatValue = 1.8f;
            so.FindProperty("blinkRecLed").boolValue = true;
            so.FindProperty("blinkInterval").floatValue = 0.75f;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.RecordPrefabInstancePropertyModifications(ctrl);
            EditorUtility.SetDirty(ctrl);
        }
    }

    #endregion

    #region 3. Vintage Nurse Medicine Cabinet

    private static void BuildVintageMedicineCabinet(Transform parent, DecorMaterials mats)
    {
        Transform cab = CreateGroup(parent, "Vintage_MedicineCabinet");
        cab.position = MedCabinetPos;
        cab.rotation = MedCabinetRot;

        // Dimensions: W=0.56m, H=0.68m, D=0.20m. Back flush at local Z=0, extends to local Z=-0.20 (South into corridor)
        float w = 0.56f, h = 0.68f, d = 0.20f, wallT = 0.020f;

        // Hollow enamel cabinet chassis
        CreateBox(cab, "BackPanel",   new Vector3(0f, 0f, -wallT * 0.5f),             new Vector3(w, h, wallT), mats.MedBody);
        CreateBox(cab, "TopPanel",    new Vector3(0f,  h * 0.5f - wallT * 0.5f, -d * 0.5f), new Vector3(w, wallT, d), mats.MedBody);
        CreateBox(cab, "BottomPanel", new Vector3(0f, -h * 0.5f + wallT * 0.5f, -d * 0.5f), new Vector3(w, wallT, d), mats.MedBody);
        CreateBox(cab, "LeftSide",    new Vector3(-w * 0.5f + wallT * 0.5f, 0f, -d * 0.5f), new Vector3(wallT, h - wallT * 2f, d), mats.MedBody);
        CreateBox(cab, "RightSide",   new Vector3( w * 0.5f - wallT * 0.5f, 0f, -d * 0.5f), new Vector3(wallT, h - wallT * 2f, d), mats.MedBody);

        // Two interior shelves
        float shelfY1 = -0.10f;
        float shelfY2 =  0.12f;
        CreateBox(cab, "InteriorShelf_Lower", new Vector3(0f, shelfY1, -d * 0.48f), new Vector3(w - wallT * 2f, 0.014f, d - 0.03f), mats.MedBody);
        CreateBox(cab, "InteriorShelf_Upper", new Vector3(0f, shelfY2, -d * 0.48f), new Vector3(w - wallT * 2f, 0.014f, d - 0.03f), mats.MedBody);

        // Interior vintage medical supplies (visible through the slightly ajar door!)
        Transform supplies = CreateGroup(cab, "MedicalSupplies");
        // Bottom shelf: rolled gauze bandages + tin box
        CreateCylinder(supplies, "GauzeRoll_1", new Vector3(-0.14f, -h * 0.5f + wallT + 0.038f, -0.095f), new Vector3(0.068f, 0.038f, 0.068f), mats.Gauze);
        CreateCylinder(supplies, "GauzeRoll_2", new Vector3(-0.06f, -h * 0.5f + wallT + 0.032f, -0.105f), new Vector3(0.058f, 0.032f, 0.058f), mats.Gauze);
        CreateBox(supplies, "FirstAidTin",      new Vector3( 0.10f, -h * 0.5f + wallT + 0.035f, -0.100f), new Vector3(0.16f, 0.070f, 0.11f), mats.PipeMetal);

        // Middle shelf: amber & green vintage glass medicine bottles
        BuildBottle(supplies, "Bottle_Amber_1", new Vector3(-0.12f, shelfY1 + 0.007f, -0.095f), 0.048f, 0.115f, mats.AmberGlass, mats.MedBody);
        BuildBottle(supplies, "Bottle_Amber_2", new Vector3(-0.04f, shelfY1 + 0.007f, -0.110f), 0.038f, 0.090f, mats.AmberGlass, mats.MedBody);
        BuildBottle(supplies, "Bottle_Green_1", new Vector3( 0.08f, shelfY1 + 0.007f, -0.095f), 0.046f, 0.125f, mats.GreenGlass, mats.MedBody);

        // Upper shelf: bottle + knocked-over bottle + gauze
        BuildBottle(supplies, "Bottle_Amber_3", new Vector3(-0.10f, shelfY2 + 0.007f, -0.100f), 0.042f, 0.105f, mats.AmberGlass, mats.MedBody);
        CreateCylinder(supplies, "FallenBottle", new Vector3(0.07f, shelfY2 + 0.028f, -0.105f), new Vector3(0.040f, 0.055f, 0.040f), mats.GreenGlass, new Vector3(0f, 22f, 90f));

        // Left-hinged cabinet door slightly ajar (~24° open toward viewer for creepy atmosphere!)
        Transform doorPivot = CreateGroup(cab, "CabinetDoor_HingePivot");
        doorPivot.localPosition = new Vector3(-w * 0.5f + 0.005f, 0f, -d);
        doorPivot.localRotation = Quaternion.Euler(0f, 24f, 0f);

        float doorThick = 0.022f;
        CreateBox(doorPivot, "DoorBody", new Vector3(w * 0.5f - 0.005f, 0f, -doorThick * 0.5f), new Vector3(w, h, doorThick), mats.MedBody);

        // Weathered Red Cross front face Quad (faces local -Z -> out into Top Corridor)
        GameObject faceQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        faceQuad.name = "DoorFront_RedCross";
        faceQuad.transform.SetParent(doorPivot, false);
        faceQuad.transform.localPosition = new Vector3(w * 0.5f - 0.005f, 0f, -doorThick - 0.0015f);
        faceQuad.transform.localRotation = Quaternion.identity;
        faceQuad.transform.localScale = new Vector3(w - 0.01f, h - 0.01f, 1f);
        faceQuad.GetComponent<MeshRenderer>().sharedMaterial = mats.MedDoor;
        UnityEngine.Object.DestroyImmediate(faceQuad.GetComponent<Collider>());

        // Vintage metal door pull handle & 2 small hinges
        CreateBox(doorPivot, "Handle_Base", new Vector3(w - 0.055f, 0f, -doorThick - 0.014f), new Vector3(0.018f, 0.11f, 0.026f), mats.PipeMetal);
        CreateCylinder(doorPivot, "Hinge_Top", new Vector3(0f,  0.22f, -0.006f), new Vector3(0.016f, 0.032f, 0.016f), mats.PipeMetal);
        CreateCylinder(doorPivot, "Hinge_Bot", new Vector3(0f, -0.22f, -0.006f), new Vector3(0.016f, 0.032f, 0.016f), mats.PipeMetal);

        // Single clean BoxCollider on the cabinet
        BoxCollider col = cab.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0f, -d * 0.55f);
        col.size = new Vector3(w + 0.04f, h + 0.02f, d + 0.08f);
    }

    private static void BuildBottle(Transform parent, string name, Vector3 basePos, float diameter, float height, Material glassMat, Material capMat)
    {
        Transform g = CreateGroup(parent, name);
        g.localPosition = basePos;
        float bodyH = height * 0.72f;
        CreateCylinder(g, "Body", new Vector3(0f, bodyH * 0.5f, 0f), new Vector3(diameter, bodyH * 0.5f, diameter), glassMat);
        CreateCylinder(g, "Neck", new Vector3(0f, bodyH + height * 0.10f, 0f), new Vector3(diameter * 0.48f, height * 0.10f, diameter * 0.48f), glassMat);
        CreateCylinder(g, "Cap",  new Vector3(0f, bodyH + height * 0.23f, 0f), new Vector3(diameter * 0.55f, height * 0.06f, diameter * 0.55f), capMat);
    }

    #endregion

    #region 4. Overhead Rusted Industrial Corridor Pipes

    private static void BuildOverheadCorridorPipes(Transform parent, DecorMaterials mats)
    {
        Transform pipesRoot = CreateGroup(parent, "Overhead_RustedPipes");

        // Two paired horizontal pipe elevations tucked high along upper wall corners (ceiling = 3.60m)
        float mainY = 3.38f, mainDiam = 0.115f;
        float subY  = 3.19f, subDiam  = 0.058f;

        // --- Run A: Entry Corridor North Wall (Z = 6.20, X: -3.60 -> +0.20) ---
        BuildPipeRun(pipesRoot, "Entry_Main", new Vector3(-3.60f, mainY, 6.20f), new Vector3(0.20f, mainY, 6.20f), mainDiam, wallDir: Vector3.forward, mats);
        BuildPipeRun(pipesRoot, "Entry_Sub",  new Vector3(-3.60f, subY,  6.20f), new Vector3(0.20f, subY,  6.20f), subDiam,  wallDir: Vector3.forward, mats);

        // --- Run B: West Vertical Corridor West Wall (X = 0.20, Z: 0.00 -> 13.40) ---
        BuildPipeRun(pipesRoot, "WestCorr_Main", new Vector3(0.20f, mainY, 0.00f), new Vector3(0.20f, mainY, 13.40f), mainDiam, wallDir: Vector3.left, mats);
        BuildPipeRun(pipesRoot, "WestCorr_Sub",  new Vector3(0.20f, subY,  0.00f), new Vector3(0.20f, subY,  13.40f), subDiam,  wallDir: Vector3.left, mats);

        // --- Run C: Top Horizontal Corridor North Wall (Z = 13.40, X: 0.20 -> 16.20) ---
        BuildPipeRun(pipesRoot, "TopCorr_Main", new Vector3(0.20f, mainY, 13.40f), new Vector3(16.20f, mainY, 13.40f), mainDiam, wallDir: Vector3.forward, mats);
        BuildPipeRun(pipesRoot, "TopCorr_Sub",  new Vector3(0.20f, subY,  13.40f), new Vector3(16.20f, subY,  13.40f), subDiam,  wallDir: Vector3.forward, mats);

        // --- Run D: East Connector East Wall (X = 16.20, Z: 8.60 -> 13.40) ---
        BuildPipeRun(pipesRoot, "EastConn_Main", new Vector3(16.20f, mainY, 13.40f), new Vector3(16.20f, mainY, 8.60f), mainDiam, wallDir: Vector3.right, mats);
        BuildPipeRun(pipesRoot, "EastConn_Sub",  new Vector3(16.20f, subY,  13.40f), new Vector3(16.20f, subY,  8.60f), subDiam,  wallDir: Vector3.right, mats);

        // --- Corner Elbows & T-Junctions (watertight rounded joints) ---
        Vector3[] jointPoints =
        {
            new Vector3( 0.20f, mainY,  6.20f), new Vector3( 0.20f, subY,  6.20f), // Entry -> West T-junction
            new Vector3( 0.20f, mainY, 13.40f), new Vector3( 0.20f, subY, 13.40f), // NW 90° elbow
            new Vector3(16.20f, mainY, 13.40f), new Vector3(16.20f, subY, 13.40f), // NE 90° elbow
        };
        for (int i = 0; i < jointPoints.Length; i++)
        {
            float d = (i % 2 == 0) ? mainDiam * 1.32f : subDiam * 1.40f;
            CreateSphere(pipesRoot, "PipeJoint_" + i, jointPoints[i], Vector3.one * d, mats.PipeFlange);
        }

        // --- Wall Entry/Exit Collar Flanges where pipes penetrate walls ---
        BuildWallFlange(pipesRoot, "WallFlange_EntryStart",  new Vector3(-3.58f, mainY,  6.20f), mainDiam, Vector3.right,   mats.PipeFlange);
        BuildWallFlange(pipesRoot, "WallFlange_WestSouth",   new Vector3( 0.20f, mainY,  0.02f), mainDiam, Vector3.forward, mats.PipeFlange);
        BuildWallFlange(pipesRoot, "WallFlange_EastRoomEnd", new Vector3(16.20f, mainY,  8.62f), mainDiam, Vector3.forward, mats.PipeFlange);

        // --- Vertical Side Branch Pipe + Classic Rusted Red Industrial Valve Wheel (West Corridor wall at Z=8.4) ---
        Transform valveBranch = CreateGroup(pipesRoot, "WestCorr_ValveDrop");
        BuildPipeRun(valveBranch, "VerticalDrop", new Vector3(0.20f, mainY, 8.40f), new Vector3(0.20f, 1.48f, 8.40f), 0.068f, wallDir: Vector3.left, mats);
        CreateSphere(valveBranch, "ValveTJoint", new Vector3(0.20f, mainY, 8.40f), Vector3.one * (mainDiam * 1.30f), mats.PipeFlange);
        CreateSphere(valveBranch, "ValveBody",   new Vector3(0.20f, 1.48f, 8.40f), Vector3.one * 0.115f, mats.PipeFlange);
        // Short pipe returning into the west wall below the valve
        BuildPipeRun(valveBranch, "WallReturn", new Vector3(0.20f, 1.48f, 8.40f), new Vector3(0.00f, 1.48f, 8.40f), 0.064f, wallDir: Vector3.zero, mats);
        BuildValveWheel(valveBranch, new Vector3(0.32f, 1.48f, 8.40f), mats);
    }

    private static void BuildPipeRun(
        Transform parent,
        string name,
        Vector3 start,
        Vector3 end,
        float diameter,
        Vector3 wallDir,
        DecorMaterials mats)
    {
        Vector3 delta = end - start;
        float length = delta.magnitude;
        if (length < 0.01f)
            return;

        Transform group = CreateGroup(parent, name);
        Vector3 mid = (start + end) * 0.5f;
        Quaternion alignUp = Quaternion.FromToRotation(Vector3.up, delta.normalized);

        // Main cylinder shaft
        GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shaft.name = "Shaft";
        shaft.transform.SetParent(group, false);
        shaft.transform.position = mid;
        shaft.transform.rotation = alignUp;
        shaft.transform.localScale = new Vector3(diameter, length * 0.5f, diameter);
        shaft.GetComponent<MeshRenderer>().sharedMaterial = mats.PipeMetal;
        UnityEngine.Object.DestroyImmediate(shaft.GetComponent<Collider>());

        // Periodic flange couplings & wall support brackets every ~2.4m
        int segments = Mathf.Max(1, Mathf.FloorToInt(length / 2.4f));
        for (int i = 1; i < segments; i++)
        {
            float t = (float)i / segments;
            Vector3 pt = Vector3.Lerp(start, end, t);

            // Coupling collar ring
            GameObject collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            collar.name = "Coupling_" + i;
            collar.transform.SetParent(group, false);
            collar.transform.position = pt;
            collar.transform.rotation = alignUp;
            collar.transform.localScale = new Vector3(diameter * 1.38f, 0.032f, diameter * 1.38f);
            collar.GetComponent<MeshRenderer>().sharedMaterial = mats.PipeFlange;
            UnityEngine.Object.DestroyImmediate(collar.GetComponent<Collider>());

            // Iron support bracket connecting pipe to adjacent wall
            if (wallDir.sqrMagnitude > 0.5f)
            {
                Vector3 bracketMid = pt + wallDir * 0.10f;
                Vector3 bracketScale = new Vector3(
                    Mathf.Abs(wallDir.x) > 0.5f ? 0.20f : 0.028f,
                    0.028f,
                    Mathf.Abs(wallDir.z) > 0.5f ? 0.20f : 0.028f);

                GameObject bracket = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bracket.name = "Bracket_" + i;
                bracket.transform.SetParent(group, false);
                bracket.transform.position = bracketMid;
                bracket.transform.localScale = bracketScale;
                bracket.GetComponent<MeshRenderer>().sharedMaterial = mats.PipeFlange;
                UnityEngine.Object.DestroyImmediate(bracket.GetComponent<Collider>());
            }
        }
    }

    private static void BuildWallFlange(Transform parent, string name, Vector3 pos, float pipeDiam, Vector3 axis, Material mat)
    {
        GameObject flange = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        flange.name = name;
        flange.transform.SetParent(parent, false);
        flange.transform.position = pos;
        flange.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis);
        flange.transform.localScale = new Vector3(pipeDiam * 1.75f, 0.022f, pipeDiam * 1.75f);
        flange.GetComponent<MeshRenderer>().sharedMaterial = mat;
        UnityEngine.Object.DestroyImmediate(flange.GetComponent<Collider>());
    }

    private static void BuildValveWheel(Transform parent, Vector3 worldPos, DecorMaterials mats)
    {
        Transform wheel = CreateGroup(parent, "RustedValveWheel");
        wheel.position = worldPos;
        wheel.rotation = Quaternion.identity; // Faces East (+X) into West Corridor!

        // Stem & center hub
        CreateCylinder(wheel, "ValveStem", new Vector3(-0.06f, 0f, 0f), new Vector3(0.024f, 0.06f, 0.024f), mats.PipeFlange, new Vector3(0f, 0f, 90f));
        CreateCylinder(wheel, "WheelHub",  Vector3.zero,                new Vector3(0.048f, 0.016f, 0.048f), mats.ValveRed, new Vector3(0f, 0f, 90f));

        // 4 spokes
        CreateBox(wheel, "Spoke_Vert",  Vector3.zero, new Vector3(0.016f, 0.22f, 0.018f), mats.ValveRed);
        CreateBox(wheel, "Spoke_Horiz", Vector3.zero, new Vector3(0.016f, 0.018f, 0.22f), mats.ValveRed);

        // Octagonal outer wheel rim built from 8 crisp segments (radius = 0.115m)
        int rimSegs = 8;
        float radius = 0.115f;
        float segLen = 2f * radius * Mathf.Sin(Mathf.PI / rimSegs) + 0.010f;
        for (int i = 0; i < rimSegs; i++)
        {
            float ang = (i + 0.5f) * (360f / rimSegs);
            float rad = ang * Mathf.Deg2Rad;
            Vector3 segPos = new Vector3(0f, Mathf.Sin(rad) * radius, Mathf.Cos(rad) * radius);
            CreateBox(wheel, "Rim_" + i, segPos, new Vector3(0.022f, segLen, 0.022f), mats.ValveRed, new Vector3(-ang, 0f, 0f));
        }
    }

    #endregion

    #region Materials & Helpers

    private struct DecorMaterials
    {
        public Material MedDoor;
        public Material MedBody;
        public Material PipeMetal;
        public Material PipeFlange;
        public Material ValveRed;
        public Material AmberGlass;
        public Material GreenGlass;
        public Material Gauze;
    }

    private static DecorMaterials CreateOrUpdateMaterials()
    {
        EnsureFolderPath(RootFolder);
        EnsureFolderPath(TexturesFolder);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            urpLit = Shader.Find("Standard");

        // 1. Vintage Medicine Cabinet Door (with Red Cross PBR textures)
        Texture2D medAlbedo = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_MedCabinet_Albedo.png", false, true, true);
        Texture2D medNormal = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_MedCabinet_Normal.png", true, false, true);
        Texture2D medMask   = ConfigureAndLoadTexture(TexturesFolder + "/T_RoomThree_MedCabinet_Mask.png",   false, false, true);

        Material medDoorMat = LoadOrCreateMaterial(MedDoorMatPath, urpLit);
        medDoorMat.SetFloat("_Surface", 0f);
        medDoorMat.SetFloat("_WorkflowMode", 1f);
        medDoorMat.SetColor("_BaseColor", Color.white);
        medDoorMat.SetColor("_Color", Color.white);
        medDoorMat.SetTexture("_BaseMap", medAlbedo);
        if (medNormal != null)
        {
            medDoorMat.SetTexture("_BumpMap", medNormal);
            medDoorMat.SetFloat("_BumpScale", 1.25f);
            medDoorMat.EnableKeyword("_NORMALMAP");
        }
        if (medMask != null)
        {
            medDoorMat.SetTexture("_MetallicGlossMap", medMask);
            medDoorMat.SetFloat("_Metallic", 1f);
            medDoorMat.SetFloat("_Smoothness", 1f);
            medDoorMat.SetFloat("_SmoothnessTextureChannel", 0f);
            medDoorMat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        EditorUtility.SetDirty(medDoorMat);

        // 2. Medicine Cabinet Chassis (aged grimy hospital off-white/mint enamel)
        Material medBodyMat = LoadOrCreateMaterial(MedBodyMatPath, urpLit);
        SetSimplePbr(medBodyMat, new Color(0.42f, 0.45f, 0.41f, 1f), metallic: 0.22f, smoothness: 0.34f);

        // 3. Rusted Overhead Pipes (reusing our custom rusted iron PBR textures with pipe tiling!)
        Material pipeMat = LoadOrCreateMaterial(PipeMatPath, urpLit);
        pipeMat.SetFloat("_Surface", 0f);
        pipeMat.SetFloat("_WorkflowMode", 1f);
        pipeMat.SetColor("_BaseColor", new Color(0.88f, 0.78f, 0.72f, 1f)); // Warm rustier tint
        pipeMat.SetColor("_Color", new Color(0.88f, 0.78f, 0.72f, 1f));
        Texture2D metalAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Materials/RoomThreeTable/Textures/T_RoomThree_TableMetal_Albedo.png");
        Texture2D metalNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Materials/RoomThreeTable/Textures/T_RoomThree_TableMetal_Normal.png");
        Texture2D metalMask   = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Materials/RoomThreeTable/Textures/T_RoomThree_TableMetal_Mask.png");
        if (metalAlbedo != null)
        {
            pipeMat.SetTexture("_BaseMap", metalAlbedo);
            pipeMat.SetTextureScale("_BaseMap", new Vector2(1f, 6f));
        }
        if (metalNormal != null)
        {
            pipeMat.SetTexture("_BumpMap", metalNormal);
            pipeMat.SetTextureScale("_BumpMap", new Vector2(1f, 6f));
            pipeMat.SetFloat("_BumpScale", 1.4f);
            pipeMat.EnableKeyword("_NORMALMAP");
        }
        if (metalMask != null)
        {
            pipeMat.SetTexture("_MetallicGlossMap", metalMask);
            pipeMat.SetTextureScale("_MetallicGlossMap", new Vector2(1f, 6f));
            pipeMat.SetFloat("_Metallic", 1f);
            pipeMat.SetFloat("_Smoothness", 1f);
            pipeMat.SetFloat("_SmoothnessTextureChannel", 0f);
            pipeMat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        EditorUtility.SetDirty(pipeMat);

        // 4. Pipe Flanges / Brackets (reuse dark rusted table metal or dark iron)
        Material flangeMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/RoomThreeTable/M_RoomThree_TableMetal.mat");
        if (flangeMat == null)
            flangeMat = pipeMat;

        // 5. Oxidized Red Cast-Iron Valve Wheel
        Material valveMat = LoadOrCreateMaterial(ValveMatPath, urpLit);
        SetSimplePbr(valveMat, new Color(0.36f, 0.11f, 0.09f, 1f), metallic: 0.45f, smoothness: 0.28f);

        // 6. Vintage Medicine Bottles & Gauze
        Material amberMat = LoadOrCreateMaterial(AmberGlassMatPath, urpLit);
        SetSimplePbr(amberMat, new Color(0.36f, 0.18f, 0.05f, 1f), metallic: 0.05f, smoothness: 0.86f);

        Material greenMat = LoadOrCreateMaterial(GreenGlassMatPath, urpLit);
        SetSimplePbr(greenMat, new Color(0.12f, 0.28f, 0.17f, 1f), metallic: 0.05f, smoothness: 0.86f);

        Material gauzeMat = LoadOrCreateMaterial(GauzeMatPath, urpLit);
        SetSimplePbr(gauzeMat, new Color(0.68f, 0.64f, 0.56f, 1f), metallic: 0f, smoothness: 0.08f);

        return new DecorMaterials
        {
            MedDoor = medDoorMat,
            MedBody = medBodyMat,
            PipeMetal = pipeMat,
            PipeFlange = flangeMat,
            ValveRed = valveMat,
            AmberGlass = amberMat,
            GreenGlass = greenMat,
            Gauze = gauzeMat
        };
    }

    private static void SetSimplePbr(Material mat, Color color, float metallic, float smoothness)
    {
        mat.SetFloat("_Surface", 0f);
        mat.SetFloat("_WorkflowMode", 1f);
        mat.SetColor("_BaseColor", color);
        mat.SetColor("_Color", color);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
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

    private static Texture2D ConfigureAndLoadTexture(string assetPath, bool isNormal, bool isSrgb, bool clamp)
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
            importer.maxTextureSize = 512;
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

    private static void CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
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

    private static void CreateSphere(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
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

    #endregion
}
