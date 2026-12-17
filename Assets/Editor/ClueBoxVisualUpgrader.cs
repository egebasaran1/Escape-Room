using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Safely upgrades Assets/Prefabs/ClueBox_Root.prefab into a detailed industrial
/// escape-room mechanical lever and receipt dispenser using PrefabUtility and URP materials.
/// Preserves all ClueLeverBox mechanics, pivot, paper trajectory, and essential colliders.
/// </summary>
[InitializeOnLoad]
public static class ClueBoxVisualUpgrader
{
    private const string PrefabPath = "Assets/Prefabs/ClueBox_Root.prefab";
    private const string MaterialsFolder = "Assets/Materials/ClueBox";
    private const string TexturesFolder = "Assets/Materials/ClueBox/Textures";
    private const string SentinelMaterialPath = MaterialsFolder + "/M_ClueBox_BodyMetal.mat";

    private const string BodyDetailsName = "Box_Details";
    private const string LeverVisualsName = "Lever_Visuals";
    private const string PaperSlotFrameName = "Paper_Slot_Frame";
    private const string StatusLedRootName = "Status_LED";

    static ClueBoxVisualUpgrader()
    {
        EditorApplication.delayCall += TryAutoUpgradeOnce;
    }

    private static void TryAutoUpgradeOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (AssetDatabase.LoadAssetAtPath<Material>(SentinelMaterialPath) != null)
            return;

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            return;

        Debug.Log("[ClueBoxVisualUpgrader] First-time auto-upgrade triggered.");
        UpgradeClueBox();
    }

    [MenuItem("Tools/EscapeRoom/Upgrade ClueBox Visuals")]
    public static void UpgradeClueBox()
    {
        try
        {
            EnsureFolders();
            ClueBoxTextures textures = CreateOrUpdateTextures();
            ClueBoxMaterials mats = CreateOrUpdateMaterials(textures);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            ApplyVisualUpgradeToPrefab(mats);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[ClueBoxVisualUpgrader] Successfully upgraded ClueBox_Root prefab and saved URP materials under " + MaterialsFolder);
        }
        catch (Exception ex)
        {
            Debug.LogError("[ClueBoxVisualUpgrader] Failed to upgrade ClueBox_Root: " + ex);
            throw;
        }
    }

    #region Folders & Procedural Textures

    private static void EnsureFolders()
    {
        EnsureAssetFolder("Assets", "Materials");
        EnsureAssetFolder("Assets/Materials", "ClueBox");
        EnsureAssetFolder(MaterialsFolder, "Textures");
    }

    private static void EnsureAssetFolder(string parent, string child)
    {
        string full = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parent, child);
    }

    private struct ClueBoxTextures
    {
        public Texture2D BrushedAlbedo;
        public Texture2D BrushedNormal;
        public Texture2D KnurledNormal;
        public Texture2D ReceiptPaperAlbedo;
    }

    private static ClueBoxTextures CreateOrUpdateTextures()
    {
        ClueBoxTextures tex = new ClueBoxTextures();

        tex.BrushedAlbedo = SaveProceduralTexture(
            TexturesFolder + "/T_ClueBox_BrushedMetal_Albedo.png",
            GenerateBrushedMetalAlbedo(256, 256),
            isNormalMap: false,
            wrapMode: TextureWrapMode.Repeat);

        tex.BrushedNormal = SaveProceduralTexture(
            TexturesFolder + "/T_ClueBox_BrushedMetal_Normal.png",
            GenerateBrushedMetalNormal(256, 256),
            isNormalMap: true,
            wrapMode: TextureWrapMode.Repeat);

        tex.KnurledNormal = SaveProceduralTexture(
            TexturesFolder + "/T_ClueBox_KnurledRubber_Normal.png",
            GenerateKnurledRubberNormal(256, 256),
            isNormalMap: true,
            wrapMode: TextureWrapMode.Repeat);

        tex.ReceiptPaperAlbedo = SaveProceduralTexture(
            TexturesFolder + "/T_ClueBox_ReceiptPaper_Albedo.png",
            GenerateReceiptPaperAlbedo(512, 320),
            isNormalMap: false,
            wrapMode: TextureWrapMode.Clamp);

        return tex;
    }

    private static Texture2D SaveProceduralTexture(string assetPath, Texture2D source, bool isNormalMap, TextureWrapMode wrapMode)
    {
        byte[] png = source.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(source);

        string diskPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
        File.WriteAllBytes(diskPath, png);

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !isNormalMap;
            importer.wrapMode = wrapMode;
            importer.filterMode = FilterMode.Bilinear;
            importer.anisoLevel = 4;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static Texture2D GenerateBrushedMetalAlbedo(int width, int height)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        System.Random rng = new System.Random(1337);

        float[] rowBias = new float[height];
        for (int y = 0; y < height; y++)
            rowBias[y] = (float)(rng.NextDouble() * 0.14 - 0.07);

        for (int y = 0; y < height; y++)
        {
            float streak = 0f;
            for (int x = 0; x < width; x++)
            {
                streak = streak * 0.88f + (float)(rng.NextDouble() * 0.12 - 0.06);
                float v = Mathf.Clamp01(0.86f + rowBias[y] + streak);
                tex.SetPixel(x, y, new Color(v, v, v * 1.02f, 1f));
            }
        }

        tex.Apply();
        return tex;
    }

    private static Texture2D GenerateBrushedMetalNormal(int width, int height)
    {
        System.Random rng = new System.Random(4242);
        float[,] h = new float[width, height];

        for (int y = 0; y < height; y++)
        {
            float rowVal = (float)(rng.NextDouble() * 0.55);
            float run = 0f;
            for (int x = 0; x < width; x++)
            {
                run = run * 0.90f + (float)(rng.NextDouble() * 0.20 - 0.10);
                h[x, y] = rowVal + run;
            }
        }

        return HeightToNormalTexture(h, width, height, strength: 1.6f);
    }

    private static Texture2D GenerateKnurledRubberNormal(int width, int height)
    {
        float[,] h = new float[width, height];
        const float freq = 14f;

        for (int y = 0; y < height; y++)
        {
            float v = (float)y / height;
            for (int x = 0; x < width; x++)
            {
                float u = (float)x / width;
                float d1 = Mathf.Abs(Mathf.Sin((u + v) * Mathf.PI * freq));
                float d2 = Mathf.Abs(Mathf.Sin((u - v) * Mathf.PI * freq));
                float diamond = Mathf.Min(d1, d2);
                h[x, y] = Mathf.Pow(diamond, 0.75f);
            }
        }

        return HeightToNormalTexture(h, width, height, strength: 3.2f);
    }

    private static Texture2D HeightToNormalTexture(float[,] h, int width, int height, float strength)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        for (int y = 0; y < height; y++)
        {
            int ym = (y - 1 + height) % height;
            int yp = (y + 1) % height;
            for (int x = 0; x < width; x++)
            {
                int xm = (x - 1 + width) % width;
                int xp = (x + 1) % width;

                float dx = (h[xp, y] - h[xm, y]) * strength;
                float dy = (h[x, yp] - h[x, ym]) * strength;

                Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                tex.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
            }
        }

        tex.Apply();
        return tex;
    }

    private static Texture2D GenerateReceiptPaperAlbedo(int width, int height)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        System.Random rng = new System.Random(9001);

        Color baseCream = new Color(0.955f, 0.930f, 0.875f, 1f);
        Color inkFaint = new Color(0.70f, 0.66f, 0.59f, 1f);
        Color edgeShade = new Color(0.89f, 0.855f, 0.79f, 1f);

        for (int y = 0; y < height; y++)
        {
            float vy = (float)y / height;
            for (int x = 0; x < width; x++)
            {
                float vx = (float)x / width;

                // Subtle warm paper grain
                float grain = (float)(rng.NextDouble() * 0.024 - 0.012);
                Color c = new Color(
                    Mathf.Clamp01(baseCream.r + grain),
                    Mathf.Clamp01(baseCream.g + grain * 0.95f),
                    Mathf.Clamp01(baseCream.b + grain * 0.90f),
                    1f);

                // Subtle vignette near paper edges
                float edgeDist = Mathf.Min(Mathf.Min(vx, 1f - vx), Mathf.Min(vy, 1f - vy));
                if (edgeDist < 0.05f)
                {
                    float t = 1f - (edgeDist / 0.05f);
                    c = Color.Lerp(c, edgeShade, t * 0.45f);
                }

                // Clean dashed inner border frame (keeps center 100% clean for TMP code)
                bool inHorizBorder = (y >= 22 && y <= 24) || (y >= height - 25 && y <= height - 23);
                bool inVertBorder = (x >= 24 && x <= 26) || (x >= width - 27 && x <= width - 25);
                bool withinX = x >= 24 && x <= width - 25;
                bool withinY = y >= 22 && y <= height - 23;

                if (inHorizBorder && withinX && ((x / 10) % 2 == 0))
                    c = Color.Lerp(c, inkFaint, 0.65f);
                else if (inVertBorder && withinY && ((y / 10) % 2 == 0))
                    c = Color.Lerp(c, inkFaint, 0.65f);

                // Subtle header/footer rule lines inside top & bottom margins
                if (((y >= 40 && y <= 41) || (y >= height - 42 && y <= height - 41)) && x >= 44 && x <= width - 45)
                    c = Color.Lerp(c, inkFaint, 0.40f);

                tex.SetPixel(x, y, c);
            }
        }

        tex.Apply();
        return tex;
    }

    #endregion

    #region URP Materials

    private struct ClueBoxMaterials
    {
        public Material BodyMetal;
        public Material TopPlate;
        public Material RubberBase;
        public Material ChromeSteel;
        public Material DarkRecess;
        public Material GripRed;
        public Material LedRed;
        public Material LedGreen;
        public Material BrassAccent;
        public Material Paper;
    }

    private static ClueBoxMaterials CreateOrUpdateMaterials(ClueBoxTextures tex)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            throw new InvalidOperationException("Could not find shader 'Universal Render Pipeline/Lit'.");

        ClueBoxMaterials m = new ClueBoxMaterials();

        // 1. Main chassis: dark brushed anthracite steel
        m.BodyMetal = CreateOrUpdateUrpLitMaterial(
            MaterialsFolder + "/M_ClueBox_BodyMetal.mat",
            urpLit,
            baseColor: new Color(0.145f, 0.160f, 0.180f, 1f),
            metallic: 0.78f,
            smoothness: 0.45f,
            baseMap: tex.BrushedAlbedo,
            normalMap: tex.BrushedNormal,
            bumpScale: 0.35f,
            tiling: new Vector2(2f, 2f));

        // 2. Stepped top cover plate & bezels: slightly lighter brushed gunmetal steel
        m.TopPlate = CreateOrUpdateUrpLitMaterial(
            MaterialsFolder + "/M_ClueBox_TopPlate.mat",
            urpLit,
            baseColor: new Color(0.245f, 0.270f, 0.300f, 1f),
            metallic: 0.82f,
            smoothness: 0.54f,
            baseMap: tex.BrushedAlbedo,
            normalMap: tex.BrushedNormal,
            bumpScale: 0.25f,
            tiling: new Vector2(2f, 2f));

        // 3. Heavy rubber base frame & grip rings: dark matte industrial rubber
        m.RubberBase = CreateOrUpdateUrpLitMaterial(
            MaterialsFolder + "/M_ClueBox_RubberBase.mat",
            urpLit,
            baseColor: new Color(0.085f, 0.090f, 0.098f, 1f),
            metallic: 0.04f,
            smoothness: 0.18f);

        // 4. Machined chrome/steel: hinge hub, lever rod, bolts, slot trim, paper tray lip
        m.ChromeSteel = CreateOrUpdateUrpLitMaterial(
            MaterialsFolder + "/M_ClueBox_ChromeSteel.mat",
            urpLit,
            baseColor: new Color(0.80f, 0.83f, 0.86f, 1f),
            metallic: 0.94f,
            smoothness: 0.84f,
            normalMap: tex.BrushedNormal,
            bumpScale: 0.08f,
            tiling: new Vector2(2f, 2f));

        // 5. Dark interior slot recess & cooling louvers
        m.DarkRecess = CreateOrUpdateUrpLitMaterial(
            MaterialsFolder + "/M_ClueBox_DarkRecess.mat",
            urpLit,
            baseColor: new Color(0.025f, 0.027f, 0.032f, 1f),
            metallic: 0.10f,
            smoothness: 0.10f);

        // 6. Red knurled rubber T-handle
        m.GripRed = CreateOrUpdateUrpLitMaterial(
            MaterialsFolder + "/M_ClueBox_GripRed.mat",
            urpLit,
            baseColor: new Color(0.68f, 0.11f, 0.11f, 1f),
            metallic: 0.04f,
            smoothness: 0.28f,
            normalMap: tex.KnurledNormal,
            bumpScale: 0.85f,
            tiling: new Vector2(3f, 2f));

        // 7. Emissive ruby red LED / left indicator
        m.LedRed = CreateOrUpdateUrpLitMaterial(
            MaterialsFolder + "/M_ClueBox_LedRed.mat",
            urpLit,
            baseColor: new Color(0.85f, 0.10f, 0.10f, 1f),
            metallic: 0.05f,
            smoothness: 0.90f,
            emissionColor: new Color(2.4f, 0.16f, 0.10f, 1f));

        // 8. Emissive emerald green LED / right indicator
        m.LedGreen = CreateOrUpdateUrpLitMaterial(
            MaterialsFolder + "/M_ClueBox_LedGreen.mat",
            urpLit,
            baseColor: new Color(0.10f, 0.82f, 0.24f, 1f),
            metallic: 0.05f,
            smoothness: 0.90f,
            emissionColor: new Color(0.14f, 2.2f, 0.34f, 1f));

        // 9. Industrial brushed brass for direction chevrons and accents
        m.BrassAccent = CreateOrUpdateUrpLitMaterial(
            MaterialsFolder + "/M_ClueBox_BrassAccent.mat",
            urpLit,
            baseColor: new Color(0.76f, 0.58f, 0.24f, 1f),
            metallic: 0.84f,
            smoothness: 0.58f);

        // 10. Warm off-white/cream receipt paper
        m.Paper = CreateOrUpdateUrpLitMaterial(
            MaterialsFolder + "/M_ClueBox_Paper.mat",
            urpLit,
            baseColor: Color.white,
            metallic: 0.0f,
            smoothness: 0.10f,
            baseMap: tex.ReceiptPaperAlbedo,
            tiling: Vector2.one);

        return m;
    }

    private static Material CreateOrUpdateUrpLitMaterial(
        string assetPath,
        Shader urpLit,
        Color baseColor,
        float metallic,
        float smoothness,
        Texture2D baseMap = null,
        Texture2D normalMap = null,
        float bumpScale = 1f,
        Vector2? tiling = null,
        Color? emissionColor = null)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        bool isNew = mat == null;
        if (isNew)
            mat = new Material(urpLit);
        else
            mat.shader = urpLit;

        mat.name = Path.GetFileNameWithoutExtension(assetPath);

        mat.SetFloat("_Surface", 0f);      // Opaque
        mat.SetFloat("_WorkflowMode", 1f); // Metallic
        mat.SetColor("_BaseColor", baseColor);
        mat.SetColor("_Color", baseColor);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_SpecularHighlights", 1f);
        mat.SetFloat("_EnvironmentReflections", 1f);

        Vector2 scale = tiling ?? Vector2.one;
        mat.SetTexture("_BaseMap", baseMap);
        mat.SetTextureScale("_BaseMap", scale);
        mat.SetTextureOffset("_BaseMap", Vector2.zero);

        if (normalMap != null)
        {
            mat.SetTexture("_BumpMap", normalMap);
            mat.SetTextureScale("_BumpMap", scale);
            mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
        }
        else
        {
            mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
        }

        if (emissionColor.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor.Value);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }

        if (isNew)
            AssetDatabase.CreateAsset(mat, assetPath);
        else
            EditorUtility.SetDirty(mat);

        return mat;
    }

    #endregion

    #region Prefab Visual Construction

    private static void ApplyVisualUpgradeToPrefab(ClueBoxMaterials mats)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root == null)
            throw new FileNotFoundException("Could not load prefab at " + PrefabPath);

        try
        {
            // 1. Main Body (preserve existing Box_body/Box_Body and its BoxCollider)
            Transform boxBody = FindChildAny(root.transform, "Box_Body", "Box_body");
            if (boxBody == null)
                throw new InvalidOperationException("Box_body / Box_Body not found in ClueBox_Root.");

            boxBody.name = "Box_Body";
            boxBody.localPosition = new Vector3(0f, 0.08f, 0f);
            boxBody.localRotation = Quaternion.identity;
            boxBody.localScale = new Vector3(0.36f, 0.16f, 0.24f);
            SetRendererMaterial(boxBody.gameObject, mats.BodyMetal);
            EnsureBoxCollider(boxBody.gameObject);

            // Build decorative housing details under a uniform-scale container (no colliders)
            Transform boxDetails = RecreateContainer(root.transform, BodyDetailsName, Vector3.zero);
            BuildBoxDetails(boxDetails, mats);

            // 2. Lever Base (slotted rail, left red / right green indicators, direction arrows)
            Transform leverBase = root.transform.Find("Lever_Base");
            if (leverBase == null)
                throw new InvalidOperationException("Lever_Base not found in ClueBox_Root.");

            BuildLeverBase(leverBase, mats);

            // 3. Lever Pivot (preserve localPosition (0, 0.165, 0), rotation, ClueLeverBox settings & refs)
            Transform leverPivot = root.transform.Find("Lever_Pivot");
            if (leverPivot == null)
                throw new InvalidOperationException("Lever_Pivot not found in ClueBox_Root.");

            BuildLeverAssembly(leverPivot, mats);

            // 4. Paper Exit Slot (+X face cavity, metal bezel frame, angled bottom lip below paper path)
            Transform paperSlot = root.transform.Find("Paper_Slot");
            if (paperSlot == null)
                throw new InvalidOperationException("Paper_Slot not found in ClueBox_Root.");

            BuildPaperSlotAssembly(root.transform, paperSlot, mats);

            // 5. Clue Paper (preserve size, Rigidbody, XRGrabInteractable, Paper_Mesh collider, text value)
            Transform cluePaper = root.transform.Find("Clue_Paper");
            if (cluePaper == null)
                throw new InvalidOperationException("Clue_Paper not found in ClueBox_Root.");

            UpgradeCluePaper(cluePaper, mats);

            // 6. Bonus: Front Status LED wired to ClueLeverBox.onPaperDispensed
            BuildAndWireStatusLed(root.transform, leverPivot, mats);

            // 7. Strict safety & collider verification
            ValidatePrefabIntegrity(root);

            bool saved;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out saved);
            if (!saved)
                throw new IOException("PrefabUtility.SaveAsPrefabAsset returned false for " + PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void BuildBoxDetails(Transform parent, ClueBoxMaterials mats)
    {
        // --- Heavy rubber base skirt frame (Y: 0.000 -> 0.022, wraps ±0.188 X, ±0.128 Z) ---
        Transform baseGroup = CreateEmpty(parent, "Base_Frame", Vector3.zero);
        CreateBox(baseGroup, "Rubber_Skirt_Front", new Vector3(0f, 0.011f, -0.124f), new Vector3(0.376f, 0.022f, 0.008f), mats.RubberBase);
        CreateBox(baseGroup, "Rubber_Skirt_Back",  new Vector3(0f, 0.011f,  0.124f), new Vector3(0.376f, 0.022f, 0.008f), mats.RubberBase);
        CreateBox(baseGroup, "Rubber_Skirt_Left",  new Vector3(-0.184f, 0.011f, 0f), new Vector3(0.008f, 0.022f, 0.240f), mats.RubberBase);
        CreateBox(baseGroup, "Rubber_Skirt_Right", new Vector3( 0.184f, 0.011f, 0f), new Vector3(0.008f, 0.022f, 0.240f), mats.RubberBase);

        // Reinforced corner bumper pads at the 4 bottom corners
        float[] sx = { -0.181f, 0.181f };
        float[] sz = { -0.121f, 0.121f };
        for (int ix = 0; ix < 2; ix++)
        {
            for (int iz = 0; iz < 2; iz++)
            {
                CreateBox(
                    baseGroup,
                    $"Rubber_Corner_{ix}_{iz}",
                    new Vector3(sx[ix], 0.013f, sz[iz]),
                    new Vector3(0.022f, 0.026f, 0.022f),
                    mats.RubberBase);
            }
        }

        // Steel trim collar band just above the rubber skirt (Y: 0.022 -> 0.028)
        CreateBox(baseGroup, "Base_MetalTrim_Front", new Vector3(0f, 0.025f, -0.122f), new Vector3(0.368f, 0.006f, 0.004f), mats.TopPlate);
        CreateBox(baseGroup, "Base_MetalTrim_Back",  new Vector3(0f, 0.025f,  0.122f), new Vector3(0.368f, 0.006f, 0.004f), mats.TopPlate);
        CreateBox(baseGroup, "Base_MetalTrim_Left",  new Vector3(-0.182f, 0.025f, 0f), new Vector3(0.004f, 0.006f, 0.240f), mats.TopPlate);
        CreateBox(baseGroup, "Base_MetalTrim_Right", new Vector3( 0.182f, 0.025f, 0f), new Vector3(0.004f, 0.006f, 0.240f), mats.TopPlate);

        // --- Layered & slightly beveled top cover plate (Y: 0.160 -> 0.168) ---
        Transform topGroup = CreateEmpty(parent, "Top_Cover_Plate", Vector3.zero);
        CreateBox(topGroup, "Top_Plate_Main", new Vector3(0f, 0.164f, 0f), new Vector3(0.342f, 0.008f, 0.222f), mats.TopPlate);

        // Subtle sloped bevel trims around top plate perimeter
        CreateBox(topGroup, "Top_Bevel_Front", new Vector3(0f, 0.1625f, -0.1145f), new Vector3(0.348f, 0.005f, 0.010f), mats.BodyMetal, new Vector3(24f, 0f, 0f));
        CreateBox(topGroup, "Top_Bevel_Back",  new Vector3(0f, 0.1625f,  0.1145f), new Vector3(0.348f, 0.005f, 0.010f), mats.BodyMetal, new Vector3(-24f, 0f, 0f));
        CreateBox(topGroup, "Top_Bevel_Left",  new Vector3(-0.1745f, 0.1625f, 0f), new Vector3(0.010f, 0.005f, 0.228f), mats.BodyMetal, new Vector3(0f, 0f, -24f));
        CreateBox(topGroup, "Top_Bevel_Right", new Vector3( 0.1745f, 0.1625f, 0f), new Vector3(0.010f, 0.005f, 0.228f), mats.BodyMetal, new Vector3(0f, 0f, 24f));

        // 4 machined corner hex-bolts + washers on the top cover plate
        float[] tx = { -0.155f, 0.155f };
        float[] tz = { -0.095f, 0.095f };
        for (int ix = 0; ix < 2; ix++)
        {
            for (int iz = 0; iz < 2; iz++)
            {
                Vector3 pos = new Vector3(tx[ix], 0.1685f, tz[iz]);
                CreateCylinder(topGroup, $"Top_Washer_{ix}_{iz}", pos, new Vector3(0.016f, 0.0012f, 0.016f), mats.RubberBase);
                CreateCylinder(topGroup, $"Top_Bolt_{ix}_{iz}", pos + new Vector3(0f, 0.0018f, 0f), new Vector3(0.010f, 0.0022f, 0.010f), mats.ChromeSteel);
            }
        }

        // Vertical corner reinforcement edge strips on chassis corners
        for (int ix = 0; ix < 2; ix++)
        {
            for (int iz = 0; iz < 2; iz++)
            {
                CreateBox(
                    parent,
                    $"Corner_Guard_{ix}_{iz}",
                    new Vector3(ix == 0 ? -0.179f : 0.179f, 0.092f, iz == 0 ? -0.119f : 0.119f),
                    new Vector3(0.007f, 0.132f, 0.007f),
                    mats.TopPlate);
            }
        }

        // --- Front control faceplate (-Z face, facing player) ---
        Transform frontGroup = CreateEmpty(parent, "Front_Faceplate", Vector3.zero);
        CreateBox(frontGroup, "Front_Panel_Backing", new Vector3(0f, 0.092f, -0.122f), new Vector3(0.304f, 0.104f, 0.004f), mats.TopPlate);

        // 4 corner screws on front faceplate
        float[] fx = { -0.139f, 0.139f };
        float[] fy = { 0.050f, 0.134f };
        for (int ix = 0; ix < 2; ix++)
        {
            for (int iy = 0; iy < 2; iy++)
            {
                CreateCylinder(
                    frontGroup,
                    $"Front_Screw_{ix}_{iy}",
                    new Vector3(fx[ix], fy[iy], -0.125f),
                    new Vector3(0.009f, 0.0018f, 0.009f),
                    mats.ChromeSteel,
                    new Vector3(90f, 0f, 0f));
            }
        }

        // Left cooling louvers on front panel
        CreateBox(frontGroup, "Front_Vent_Frame", new Vector3(-0.068f, 0.092f, -0.1245f), new Vector3(0.122f, 0.072f, 0.002f), mats.BodyMetal);
        for (int i = 0; i < 4; i++)
        {
            float vy = 0.068f + i * 0.016f;
            CreateBox(frontGroup, $"Front_Vent_Slot_{i}", new Vector3(-0.068f, vy, -0.1260f), new Vector3(0.104f, 0.0065f, 0.0022f), mats.DarkRecess);
        }

        // Right status badge plate on front panel (houses the Bonus Status LED)
        CreateBox(frontGroup, "Front_Status_Badge", new Vector3(0.082f, 0.092f, -0.1250f), new Vector3(0.096f, 0.072f, 0.003f), mats.BodyMetal);
        CreateBox(frontGroup, "Front_Badge_AccentTop", new Vector3(0.082f, 0.122f, -0.1270f), new Vector3(0.076f, 0.003f, 0.0015f), mats.BrassAccent);
        CreateBox(frontGroup, "Front_Badge_AccentBot", new Vector3(0.082f, 0.064f, -0.1270f), new Vector3(0.076f, 0.003f, 0.0015f), mats.BrassAccent);

        // --- Left side (-X) industrial inspection panel & rivets ---
        Transform leftGroup = CreateEmpty(parent, "Left_Side_Panel", Vector3.zero);
        CreateBox(leftGroup, "Left_Plate", new Vector3(-0.1815f, 0.092f, 0f), new Vector3(0.003f, 0.098f, 0.172f), mats.TopPlate);
        for (int iz = 0; iz < 2; iz++)
        {
            for (int iy = 0; iy < 2; iy++)
            {
                CreateCylinder(
                    leftGroup,
                    $"Left_Rivet_{iz}_{iy}",
                    new Vector3(-0.184f, iy == 0 ? 0.054f : 0.130f, iz == 0 ? -0.074f : 0.074f),
                    new Vector3(0.008f, 0.0016f, 0.008f),
                    mats.ChromeSteel,
                    new Vector3(0f, 0f, 90f));
            }
        }

        // --- Back side (+Z) maintenance hatch & rivets ---
        Transform backGroup = CreateEmpty(parent, "Back_Maintenance_Panel", Vector3.zero);
        CreateBox(backGroup, "Back_Plate", new Vector3(0f, 0.092f, 0.1215f), new Vector3(0.280f, 0.098f, 0.003f), mats.TopPlate);
        for (int ix = 0; ix < 2; ix++)
        {
            for (int iy = 0; iy < 2; iy++)
            {
                CreateCylinder(
                    backGroup,
                    $"Back_Rivet_{ix}_{iy}",
                    new Vector3(ix == 0 ? -0.126f : 0.126f, iy == 0 ? 0.054f : 0.130f, 0.124f),
                    new Vector3(0.008f, 0.0016f, 0.008f),
                    mats.ChromeSteel,
                    new Vector3(90f, 0f, 0f));
            }
        }
    }

    private static void BuildLeverBase(Transform leverBase, ClueBoxMaterials mats)
    {
        // Keep Lever_Base at the exact pivot height (0, 0.165, 0) with uniform scale
        leverBase.localPosition = new Vector3(0f, 0.165f, 0f);
        leverBase.localRotation = Quaternion.identity;
        leverBase.localScale = Vector3.one;

        // Remove legacy solid cube mesh/collider from Lever_Base so the slot channel is truly open
        RemoveComponentIfPresent<Collider>(leverBase.gameObject);
        RemoveComponentIfPresent<MeshRenderer>(leverBase.gameObject);
        RemoveComponentIfPresent<MeshFilter>(leverBase.gameObject);
        DestroyAllChildren(leverBase);

        // Slotted rail geometry in Lever_Base local space (Y=0 is Y_root=0.165, TopCover top is Y_local=0.003)
        // Open center channel spans X in [-0.072, +0.072] (14.4cm), Z in [-0.019, +0.019] (3.8cm)
        // Lever shaft radius is 0.010m -> at ±45° and Y_local=0.026, shaft edge reaches X=±0.040m -> plenty of clearance!
        CreateBox(leverBase, "Rail_Wall_Front", new Vector3(0f, 0.014f, -0.0375f), new Vector3(0.252f, 0.024f, 0.037f), mats.BodyMetal);
        CreateBox(leverBase, "Rail_Wall_Back",  new Vector3(0f, 0.014f,  0.0375f), new Vector3(0.252f, 0.024f, 0.037f), mats.BodyMetal);
        CreateBox(leverBase, "Rail_End_Left",   new Vector3(-0.099f, 0.014f, 0f),  new Vector3(0.054f, 0.024f, 0.038f), mats.BodyMetal);
        CreateBox(leverBase, "Rail_End_Right",  new Vector3( 0.099f, 0.014f, 0f),  new Vector3(0.054f, 0.024f, 0.038f), mats.BodyMetal);

        // Deep matte dark floor inside the open channel
        CreateBox(leverBase, "Slot_Recess_Floor", new Vector3(0f, 0.0045f, 0f), new Vector3(0.146f, 0.003f, 0.040f), mats.DarkRecess);

        // Machined chrome inner rim bordering the lever slot
        CreateBox(leverBase, "Slot_Trim_Front", new Vector3(0f, 0.0268f, -0.0215f), new Vector3(0.156f, 0.0032f, 0.0055f), mats.ChromeSteel);
        CreateBox(leverBase, "Slot_Trim_Back",  new Vector3(0f, 0.0268f,  0.0215f), new Vector3(0.156f, 0.0032f, 0.0055f), mats.ChromeSteel);
        CreateBox(leverBase, "Slot_Trim_Left",  new Vector3(-0.075f, 0.0268f, 0f),  new Vector3(0.006f, 0.0032f, 0.0485f), mats.ChromeSteel);
        CreateBox(leverBase, "Slot_Trim_Right", new Vector3( 0.075f, 0.0268f, 0f),  new Vector3(0.006f, 0.0032f, 0.0485f), mats.ChromeSteel);

        // 4 mounting bolts at corners of Lever_Base
        float[] bx = { -0.114f, 0.114f };
        float[] bz = { -0.044f, 0.044f };
        for (int ix = 0; ix < 2; ix++)
        {
            for (int iz = 0; iz < 2; iz++)
            {
                CreateCylinder(
                    leverBase,
                    $"Rail_Bolt_{ix}_{iz}",
                    new Vector3(bx[ix], 0.0272f, bz[iz]),
                    new Vector3(0.009f, 0.0018f, 0.009f),
                    mats.ChromeSteel);
            }
        }

        // Left (Red) & Right (Green) endpoint indicators on the rail shoulders
        BuildEndpointIndicator(leverBase, "Indicator_Left_Red",   new Vector3(-0.098f, 0.0265f, 0f), mats.ChromeSteel, mats.LedRed);
        BuildEndpointIndicator(leverBase, "Indicator_Right_Green", new Vector3( 0.098f, 0.0265f, 0f), mats.ChromeSteel, mats.LedGreen);

        // Directional chevron arrows (>>>) along front and back rail rims pointing left-to-right (+X)
        Transform arrows = CreateEmpty(leverBase, "Direction_Arrows", Vector3.zero);
        float[] arrowXs = { -0.036f, 0.000f, 0.036f };
        for (int i = 0; i < arrowXs.Length; i++)
        {
            BuildChevronRight(arrows, $"Chevron_Front_{i}", new Vector3(arrowXs[i], 0.0268f, -0.0385f), mats.BrassAccent);
            BuildChevronRight(arrows, $"Chevron_Back_{i}",  new Vector3(arrowXs[i], 0.0268f,  0.0385f), mats.BrassAccent);
        }

        // Subtle red & green end-zone paint bars beside the front rail ends
        CreateBox(arrows, "ZoneBar_Left_Red",    new Vector3(-0.098f, 0.0266f, -0.0385f), new Vector3(0.024f, 0.0016f, 0.004f), mats.LedRed);
        CreateBox(arrows, "ZoneBar_Right_Green", new Vector3( 0.098f, 0.0266f, -0.0385f), new Vector3(0.024f, 0.0016f, 0.004f), mats.LedGreen);
    }

    private static void BuildEndpointIndicator(Transform parent, string name, Vector3 pos, Material bezelMat, Material lensMat)
    {
        Transform group = CreateEmpty(parent, name, pos);
        CreateCylinder(group, "Bezel", new Vector3(0f, 0.0012f, 0f), new Vector3(0.022f, 0.0020f, 0.022f), bezelMat);
        CreateSphere(group, "Lens", new Vector3(0f, 0.0026f, 0f), new Vector3(0.015f, 0.008f, 0.015f), lensMat);
    }

    private static void BuildChevronRight(Transform parent, string name, Vector3 center, Material mat)
    {
        Transform chevron = CreateEmpty(parent, name, center);
        // Two angled legs meeting at (+0.0043, 0, 0) pointing cleanly toward +X
        CreateBox(chevron, "Leg_Upper", new Vector3(0f, 0f,  0.0034f), new Vector3(0.011f, 0.0016f, 0.0028f), mat, new Vector3(0f,  38f, 0f));
        CreateBox(chevron, "Leg_Lower", new Vector3(0f, 0f, -0.0034f), new Vector3(0.011f, 0.0016f, 0.0028f), mat, new Vector3(0f, -38f, 0f));
    }

    private static void BuildLeverAssembly(Transform leverPivot, ClueBoxMaterials mats)
    {
        // STRICT RULE: preserve Lever_Pivot localPosition (0, 0.165, 0) & ClueLeverBox settings!
        leverPivot.localPosition = new Vector3(0f, 0.165f, 0f);
        leverPivot.localRotation = Quaternion.Euler(0f, 0f, 45f);
        leverPivot.localScale = Vector3.one; // Normalize from distorted (3,2,3) to true meters

        // Preserve existing Lever_Stick (visual only, no collider)
        Transform leverStick = leverPivot.Find("Lever_Stick");
        if (leverStick == null)
        {
            GameObject stickObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stickObj.name = "Lever_Stick";
            stickObj.transform.SetParent(leverPivot, false);
            leverStick = stickObj.transform;
        }
        RemoveAllColliders(leverStick.gameObject);
        leverStick.localPosition = new Vector3(0f, 0.106f, 0f);
        leverStick.localRotation = Quaternion.identity;
        leverStick.localScale = new Vector3(0.020f, 0.088f, 0.020f); // Spans Y=0.018..0.194
        SetRendererMaterial(leverStick.gameObject, mats.ChromeSteel);

        // Preserve existing Cylinder -> rename to Lever_Grip (KEEPS its CapsuleCollider!)
        Transform leverGrip = FindChildAny(leverPivot, "Lever_Grip", "Cylinder");
        if (leverGrip == null)
        {
            GameObject gripObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            gripObj.name = "Lever_Grip";
            gripObj.transform.SetParent(leverPivot, false);
            leverGrip = gripObj.transform;
        }
        leverGrip.name = "Lever_Grip";
        leverGrip.localPosition = new Vector3(0f, 0.200f, 0f);
        leverGrip.localRotation = Quaternion.Euler(90f, 0f, 0f);
        leverGrip.localScale = new Vector3(0.036f, 0.075f, 0.036f); // 15cm wide along Z, 3.6cm diameter
        SetRendererMaterial(leverGrip.gameObject, mats.GripRed);

        CapsuleCollider gripCol = leverGrip.GetComponent<CapsuleCollider>();
        if (gripCol == null)
            gripCol = leverGrip.gameObject.AddComponent<CapsuleCollider>();
        gripCol.center = Vector3.zero;
        gripCol.radius = 0.65f; // Comfortable VR grab envelope around the T-handle
        gripCol.height = 2.15f;
        gripCol.direction = 1;
        gripCol.isTrigger = false;

        // Decorative lever parts under uniform-scale child container (NO colliders!)
        Transform visuals = RecreateContainer(leverPivot, LeverVisualsName, Vector3.zero);

        // Bright chrome hinge drum right at the pivot axis (Z-aligned)
        CreateCylinder(visuals, "Hinge_Drum", new Vector3(0f, 0.002f, 0f), new Vector3(0.034f, 0.0165f, 0.034f), mats.ChromeSteel, new Vector3(90f, 0f, 0f));
        CreateCylinder(visuals, "Hinge_Axle_Pin", new Vector3(0f, 0.002f, 0f), new Vector3(0.014f, 0.0185f, 0.014f), mats.TopPlate, new Vector3(90f, 0f, 0f));
        CreateCylinder(visuals, "Hinge_Base_Collar", new Vector3(0f, 0.022f, 0f), new Vector3(0.028f, 0.008f, 0.028f), mats.TopPlate);

        // Industrial T-junction collar & yoke where shaft meets the red T-handle
        CreateCylinder(visuals, "Neck_Collar", new Vector3(0f, 0.180f, 0f), new Vector3(0.029f, 0.013f, 0.029f), mats.TopPlate);
        CreateCylinder(visuals, "T_Yoke_Sleeve", new Vector3(0f, 0.200f, 0f), new Vector3(0.041f, 0.019f, 0.041f), mats.ChromeSteel, new Vector3(90f, 0f, 0f));

        // Tactile dark rubber grip rings along the red T-handle
        float[] ringZ = { -0.056f, -0.034f, 0.034f, 0.056f };
        for (int i = 0; i < ringZ.Length; i++)
        {
            CreateCylinder(
                visuals,
                $"Grip_Ring_{i}",
                new Vector3(0f, 0.200f, ringZ[i]),
                new Vector3(0.0395f, 0.0038f, 0.0395f),
                mats.RubberBase,
                new Vector3(90f, 0f, 0f));
        }

        // Machined chrome end-caps at both ends of the T-handle
        CreateCylinder(visuals, "Grip_EndCap_Front", new Vector3(0f, 0.200f, -0.077f), new Vector3(0.035f, 0.0045f, 0.035f), mats.ChromeSteel, new Vector3(90f, 0f, 0f));
        CreateCylinder(visuals, "Grip_EndCap_Back",  new Vector3(0f, 0.200f,  0.077f), new Vector3(0.035f, 0.0045f, 0.035f), mats.ChromeSteel, new Vector3(90f, 0f, 0f));
    }

    private static void BuildPaperSlotAssembly(Transform root, Transform paperSlot, ClueBoxMaterials mats)
    {
        // Keep Paper_Slot as the dark recessed interior right on the +X face (Y=0.08, Z=0)
        // Paper exits along +X at Y=0.08 (height 0.004 -> Y: 0.078..0.082, Z: -0.05..+0.05)
        paperSlot.localPosition = new Vector3(0.181f, 0.080f, 0f);
        paperSlot.localRotation = Quaternion.identity;
        paperSlot.localScale = new Vector3(0.004f, 0.014f, 0.120f);
        SetRendererMaterial(paperSlot.gameObject, mats.DarkRecess);
        RemoveAllColliders(paperSlot.gameObject);

        Transform frame = RecreateContainer(root, PaperSlotFrameName, Vector3.zero);

        // 4-piece framed metal bezel leaving a clean 1.6cm x 12cm open aperture for the paper
        CreateBox(frame, "Slot_Bezel_Top",   new Vector3(0.186f, 0.092f,  0f),      new Vector3(0.014f, 0.008f, 0.146f), mats.TopPlate);
        CreateBox(frame, "Slot_Bezel_Bot",   new Vector3(0.186f, 0.068f,  0f),      new Vector3(0.014f, 0.008f, 0.146f), mats.TopPlate);
        CreateBox(frame, "Slot_Bezel_Front", new Vector3(0.186f, 0.080f, -0.067f),  new Vector3(0.014f, 0.032f, 0.012f), mats.TopPlate);
        CreateBox(frame, "Slot_Bezel_Back",  new Vector3(0.186f, 0.080f,  0.067f),  new Vector3(0.014f, 0.032f, 0.012f), mats.TopPlate);

        // Thin chrome inner mouth trim around the exit aperture
        CreateBox(frame, "Slot_InnerTrim_Top",   new Vector3(0.1932f, 0.0885f,  0f),      new Vector3(0.0018f, 0.0022f, 0.126f), mats.ChromeSteel);
        CreateBox(frame, "Slot_InnerTrim_Bot",   new Vector3(0.1932f, 0.0715f,  0f),      new Vector3(0.0018f, 0.0022f, 0.126f), mats.ChromeSteel);
        CreateBox(frame, "Slot_InnerTrim_Front", new Vector3(0.1932f, 0.0800f, -0.0615f), new Vector3(0.0018f, 0.0190f, 0.0022f), mats.ChromeSteel);
        CreateBox(frame, "Slot_InnerTrim_Back",  new Vector3(0.1932f, 0.0800f,  0.0615f), new Vector3(0.0018f, 0.0190f, 0.0022f), mats.ChromeSteel);

        // 4 corner bezel rivets
        float[] ry = { 0.092f, 0.068f };
        float[] rz = { -0.067f, 0.067f };
        for (int iy = 0; iy < 2; iy++)
        {
            for (int iz = 0; iz < 2; iz++)
            {
                CreateCylinder(
                    frame,
                    $"Slot_Rivet_{iy}_{iz}",
                    new Vector3(0.1938f, ry[iy], rz[iz]),
                    new Vector3(0.0055f, 0.0014f, 0.0055f),
                    mats.ChromeSteel,
                    new Vector3(0f, 0f, 90f));
            }
        }

        // Small angled metal catch lip/tray strictly BELOW the paper exit path (highest Y <= 0.070 < paper bottom 0.078)
        CreateBox(frame, "Output_Tray_Lip",         new Vector3(0.209f, 0.063f,  0f),      new Vector3(0.042f, 0.003f, 0.126f), mats.ChromeSteel, new Vector3(0f, 0f, -14f));
        CreateBox(frame, "Output_Tray_Side_Front",  new Vector3(0.209f, 0.0655f, -0.062f), new Vector3(0.040f, 0.0055f, 0.003f), mats.TopPlate,    new Vector3(0f, 0f, -14f));
        CreateBox(frame, "Output_Tray_Side_Back",   new Vector3(0.209f, 0.0655f,  0.062f), new Vector3(0.040f, 0.0055f, 0.003f), mats.TopPlate,    new Vector3(0f, 0f, -14f));
    }

    private static void UpgradeCluePaper(Transform cluePaper, ClueBoxMaterials mats)
    {
        // Do NOT alter Clue_Paper transform, Rigidbody, or XRGrabInteractable!
        Transform paperMesh = cluePaper.Find("Paper_Mesh");
        if (paperMesh != null)
        {
            // Keep Paper_Mesh exact scale (0.16, 0.004, 0.10) and BoxCollider intact
            SetRendererMaterial(paperMesh.gameObject, mats.Paper);
        }

        Transform paperCanvas = cluePaper.Find("Paper_Canvas");
        if (paperCanvas != null)
        {
            RectTransform canvasRect = paperCanvas as RectTransform;
            if (canvasRect != null)
            {
                // Facing UP (+Y), text reading left-to-right (+X) for a player standing in front (-Z)
                canvasRect.localRotation = Quaternion.Euler(90f, 0f, 0f);
                canvasRect.localScale = new Vector3(0.001f, 0.001f, 0.001f);
                canvasRect.sizeDelta = new Vector2(160f, 100f);
                canvasRect.localPosition = new Vector3(0f, 0.003f, 0f);
            }

            TMP_Text tmp = paperCanvas.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null)
            {
                // Preserve existing clue text (e.g. "1234"), refine contrast & centering
                RectTransform textRect = tmp.rectTransform;
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = new Vector2(12f, 10f);
                textRect.offsetMax = new Vector2(-12f, -10f);
                textRect.localRotation = Quaternion.identity;
                textRect.localScale = Vector3.one;

                tmp.color = new Color(0.08f, 0.09f, 0.11f, 1f);
                tmp.fontSize = 46f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.characterSpacing = 14f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.enableAutoSizing = false;
                EditorUtility.SetDirty(tmp);
            }
        }
    }

    private static void BuildAndWireStatusLed(Transform root, Transform leverPivot, ClueBoxMaterials mats)
    {
        Transform statusLedRoot = root.Find(StatusLedRootName);
        if (statusLedRoot == null)
        {
            GameObject go = new GameObject(StatusLedRootName);
            go.transform.SetParent(root, false);
            statusLedRoot = go.transform;
        }

        statusLedRoot.localPosition = new Vector3(0.082f, 0.094f, -0.127f);
        statusLedRoot.localRotation = Quaternion.identity;
        statusLedRoot.localScale = Vector3.one;
        DestroyAllChildren(statusLedRoot);

        // Machined bezel ring + protective top hood visor + glowing LED glass dome
        CreateCylinder(statusLedRoot, "Status_LED_Bezel", new Vector3(0f, 0f, -0.001f), new Vector3(0.026f, 0.0035f, 0.026f), mats.ChromeSteel, new Vector3(90f, 0f, 0f));
        CreateBox(statusLedRoot, "Status_LED_Hood", new Vector3(0f, 0.0135f, -0.0055f), new Vector3(0.026f, 0.0025f, 0.012f), mats.TopPlate, new Vector3(-12f, 0f, 0f));
        GameObject lens = CreateSphere(statusLedRoot, "Status_LED_Lens", new Vector3(0f, 0f, -0.0038f), new Vector3(0.018f, 0.018f, 0.011f), mats.LedRed);

        ClueBoxStatusLed statusLed = statusLedRoot.GetComponent<ClueBoxStatusLed>();
        if (statusLed == null)
            statusLed = statusLedRoot.gameObject.AddComponent<ClueBoxStatusLed>();

        SerializedObject ledSo = new SerializedObject(statusLed);
        ledSo.FindProperty("ledRenderer").objectReferenceValue = lens.GetComponent<MeshRenderer>();
        ledSo.FindProperty("redMaterial").objectReferenceValue = mats.LedRed;
        ledSo.FindProperty("greenMaterial").objectReferenceValue = mats.LedGreen;
        ledSo.ApplyModifiedPropertiesWithoutUndo();

        // Bind to existing ClueLeverBox.onPaperDispensed without duplicating or removing other listeners
        ClueLeverBox leverBox = leverPivot.GetComponent<ClueLeverBox>();
        if (leverBox != null)
        {
            if (leverBox.onPaperDispensed == null)
                leverBox.onPaperDispensed = new UnityEvent();

            bool alreadyBound = false;
            int count = leverBox.onPaperDispensed.GetPersistentEventCount();
            for (int i = 0; i < count; i++)
            {
                if (leverBox.onPaperDispensed.GetPersistentTarget(i) == statusLed &&
                    leverBox.onPaperDispensed.GetPersistentMethodName(i) == nameof(ClueBoxStatusLed.SetDispensedGreen))
                {
                    alreadyBound = true;
                    break;
                }
            }

            if (!alreadyBound)
                UnityEventTools.AddPersistentListener(leverBox.onPaperDispensed, statusLed.SetDispensedGreen);

            EditorUtility.SetDirty(leverBox);
        }
    }

    #endregion

    #region Validation & Helpers

    private static void ValidatePrefabIntegrity(GameObject root)
    {
        HashSet<string> allowedColliderOwners = new HashSet<string>
        {
            "Box_Body",
            "Lever_Grip",
            "Paper_Mesh"
        };

        Collider[] allColliders = root.GetComponentsInChildren<Collider>(true);
        List<string> keptColliders = new List<string>();

        foreach (Collider col in allColliders)
        {
            if (!allowedColliderOwners.Contains(col.gameObject.name))
            {
                Debug.LogWarning("[ClueBoxVisualUpgrader] Stripping unexpected collider from decorative object: " + col.gameObject.name);
                UnityEngine.Object.DestroyImmediate(col);
            }
            else
            {
                keptColliders.Add($"{col.gameObject.name} ({col.GetType().Name})");
            }
        }

        Transform leverPivot = root.transform.Find("Lever_Pivot");
        ClueLeverBox leverBox = leverPivot != null ? leverPivot.GetComponent<ClueLeverBox>() : null;
        if (leverBox == null)
            throw new InvalidOperationException("ClueLeverBox component missing on Lever_Pivot!");

        SerializedObject leverSo = new SerializedObject(leverBox);
        UnityEngine.Object paperRef = leverSo.FindProperty("cluePaper").objectReferenceValue;
        if (paperRef == null)
            throw new InvalidOperationException("ClueLeverBox.cluePaper reference was lost!");

        Debug.Log(
            $"[ClueBoxVisualUpgrader] Validation passed. " +
            $"Pivot={leverPivot.localPosition}, " +
            $"Colliders=[{string.Join(", ", keptColliders)}], " +
            $"onPaperDispensed listeners={leverBox.onPaperDispensed.GetPersistentEventCount()}.");
    }

    private static Transform FindChildAny(Transform parent, params string[] names)
    {
        foreach (string n in names)
        {
            Transform t = parent.Find(n);
            if (t != null) return t;
        }
        return null;
    }

    private static Transform RecreateContainer(Transform parent, string name, Vector3 localPos)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing.gameObject);

        return CreateEmpty(parent, name, localPos);
    }

    private static Transform CreateEmpty(Transform parent, string name, Vector3 localPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
    {
        return CreateVisualPrimitive(PrimitiveType.Cube, parent, name, pos, scale, mat, euler);
    }

    private static GameObject CreateCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
    {
        return CreateVisualPrimitive(PrimitiveType.Cylinder, parent, name, pos, scale, mat, euler);
    }

    private static GameObject CreateSphere(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
    {
        return CreateVisualPrimitive(PrimitiveType.Sphere, parent, name, pos, scale, mat, euler);
    }

    private static GameObject CreateVisualPrimitive(
        PrimitiveType type,
        Transform parent,
        string name,
        Vector3 pos,
        Vector3 scale,
        Material mat,
        Vector3? euler)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = euler.HasValue ? Quaternion.Euler(euler.Value) : Quaternion.identity;
        go.transform.localScale = scale;

        RemoveAllColliders(go);
        SetRendererMaterial(go, mat);
        return go;
    }

    private static void SetRendererMaterial(GameObject go, Material mat)
    {
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null)
            mr.sharedMaterial = mat;
    }

    private static void EnsureBoxCollider(GameObject go)
    {
        BoxCollider col = go.GetComponent<BoxCollider>();
        if (col == null)
            col = go.AddComponent<BoxCollider>();
        col.center = Vector3.zero;
        col.size = Vector3.one;
        col.isTrigger = false;
    }

    private static void RemoveAllColliders(GameObject go)
    {
        Collider[] cols = go.GetComponents<Collider>();
        for (int i = 0; i < cols.Length; i++)
            UnityEngine.Object.DestroyImmediate(cols[i]);
    }

    private static void RemoveComponentIfPresent<T>(GameObject go) where T : Component
    {
        T comp = go.GetComponent<T>();
        if (comp != null)
            UnityEngine.Object.DestroyImmediate(comp);
    }

    private static void DestroyAllChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
            UnityEngine.Object.DestroyImmediate(parent.GetChild(i).gameObject);
    }

    #endregion
}
