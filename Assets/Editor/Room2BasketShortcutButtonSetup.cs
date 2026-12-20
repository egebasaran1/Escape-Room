using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Oda 1'deki PuzzleButton prefab'ından bir kopyayı Assets/Prefabs/Room_2.prefab içinde
/// kuyunun (Well_StoneRim) arka duvara bakan (-Z) dış yüzeyine gizli şekilde yerleştirir
/// ve BasketShortcutButton bileşeniyle Room2BasketChallenge'a bağlar.
/// </summary>
[InitializeOnLoad]
public static class Room2BasketShortcutButtonSetup
{
    private const string Room2PrefabPath = "Assets/Prefabs/Room_2.prefab";
    private const string PuzzleButtonPrefabPath = "Assets/Prefabs/PuzzleButton.prefab";
    private const string ButtonRedMaterialPath = "Assets/Materials/button/buttonRed.mat";
    private const string PressClipPath = "Assets/Audio/button_press.wav";

    private const string ButtonObjectName = "HiddenBasketButton";
    private const string AppliedPrefKey = "EscapeRoom_Room2_HiddenBasketButton_v1";

    // Well_TopPlatform_And_Rim yerel koordinatları:
    // - Zemin üstü: y ≈ +0.09
    // - Well_StoneRim dış yarıçapı: r = 2.1388m, yükseklik: y = 0.001..0.701
    // - TopWallBack iç yüzü: z ≈ -3.46 (kuyunun arkasında ~1.32m yürüme koridoru)
    // Buton, taş çemberin arka (-Z) dış duvarına gömülmeden/havada kalmadan sıfır oturur
    // ve üst kenarı (y ≈ 0.54) taş çemberin tepesinden (0.701) aşağıda kaldığı için önden görünmez.
    private static readonly Vector3 ButtonLocalPosition = new Vector3(0f, 0.44f, -2.132f);
    private static readonly Vector3 ButtonLocalEuler = new Vector3(-90f, 0f, 0f);
    private static readonly Vector3 ButtonLocalScale = Vector3.one;

    static Room2BasketShortcutButtonSetup()
    {
        EditorApplication.delayCall += TryAutoApplyOnce;
    }

    internal static void TryAutoApplyOnce()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetBool(AppliedPrefKey, false))
            return;

        if (AssetDatabase.LoadAssetAtPath<GameObject>(Room2PrefabPath) == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(PuzzleButtonPrefabPath) == null)
        {
            return;
        }

        EditorPrefs.SetBool(AppliedPrefKey, true);

        try
        {
            ApplyHiddenButton(interactive: false);
        }
        catch (Exception ex)
        {
            EditorPrefs.SetBool(AppliedPrefKey, false);
            Debug.LogError("[Room2BasketShortcutButtonSetup] Gizli basket butonu eklenemedi: " + ex);
        }
    }

    [MenuItem("Tools/EscapeRoom/Setup Room 2 Hidden Basket Button")]
    public static void MenuApplyHiddenButton()
    {
        EditorPrefs.SetBool(AppliedPrefKey, true);
        ApplyHiddenButton(interactive: true);
    }

    public static void BatchApply()
    {
        ApplyHiddenButton(interactive: false);
    }

    private static void ApplyHiddenButton(bool interactive)
    {
        GameObject buttonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PuzzleButtonPrefabPath);
        if (buttonPrefab == null)
            throw new InvalidOperationException("PuzzleButton prefab bulunamadı: " + PuzzleButtonPrefabPath);

        Material redMat = AssetDatabase.LoadAssetAtPath<Material>(ButtonRedMaterialPath);
        AudioClip pressClip = AssetDatabase.LoadAssetAtPath<AudioClip>(PressClipPath);

        GameObject roomRoot = PrefabUtility.LoadPrefabContents(Room2PrefabPath);
        if (roomRoot == null)
            throw new InvalidOperationException("Room_2 prefab yüklenemedi: " + Room2PrefabPath);

        try
        {
            Transform rimParent = FindDeepChild(roomRoot.transform, "Well_TopPlatform_And_Rim");
            if (rimParent == null)
                throw new InvalidOperationException("Room_2.prefab içinde 'Well_TopPlatform_And_Rim' bulunamadı.");

            Room2BasketChallenge basketChallenge = roomRoot.GetComponentInChildren<Room2BasketChallenge>(true);
            if (basketChallenge == null)
                throw new InvalidOperationException("Room_2.prefab içinde 'Room2BasketChallenge' bulunamadı.");

            Transform existing = rimParent.Find(ButtonObjectName);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);

            GameObject buttonGo = PrefabUtility.InstantiatePrefab(buttonPrefab, rimParent) as GameObject;
            if (buttonGo == null)
                throw new InvalidOperationException("PuzzleButton prefab instantiate edilemedi.");

            buttonGo.name = ButtonObjectName;
            buttonGo.transform.localPosition = ButtonLocalPosition;
            buttonGo.transform.localRotation = Quaternion.Euler(ButtonLocalEuler);
            buttonGo.transform.localScale = ButtonLocalScale;
            PrefabUtility.RecordPrefabInstancePropertyModifications(buttonGo);
            PrefabUtility.RecordPrefabInstancePropertyModifications(buttonGo.transform);

            // Oda 1 butonlarındaki gibi üst kubbe rengini kırmızı yap ve basma sesini bağla
            PuzzleButton puzzleButton = buttonGo.GetComponent<PuzzleButton>();
            if (puzzleButton != null)
            {
                SerializedObject pbSo = new SerializedObject(puzzleButton);
                SerializedProperty buttonIdProp = pbSo.FindProperty("buttonId");
                if (buttonIdProp != null)
                    buttonIdProp.intValue = 99;

                SerializedProperty pressClipProp = pbSo.FindProperty("pressClip");
                if (pressClipProp != null && pressClip != null)
                    pressClipProp.objectReferenceValue = pressClip;

                if (redMat != null)
                {
                    SerializedProperty colorRenderersProp = pbSo.FindProperty("colorRenderers");
                    if (colorRenderersProp != null && colorRenderersProp.isArray)
                    {
                        for (int i = 0; i < colorRenderersProp.arraySize; i++)
                        {
                            Renderer r = colorRenderersProp.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                            if (r != null)
                            {
                                r.sharedMaterial = redMat;
                                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                                EditorUtility.SetDirty(r);
                            }
                        }
                    }
                }

                pbSo.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(puzzleButton);
                EditorUtility.SetDirty(puzzleButton);
            }

            // Her basışta 1 basket sayan kontrolcü bileşenini ekle ve Room2BasketChallenge'a bağla
            BasketShortcutButton shortcut = buttonGo.GetComponent<BasketShortcutButton>();
            if (shortcut == null)
                shortcut = buttonGo.AddComponent<BasketShortcutButton>();

            SerializedObject scSo = new SerializedObject(shortcut);
            scSo.FindProperty("basketChallenge").objectReferenceValue = basketChallenge;
            scSo.FindProperty("resetDelay").floatValue = 0.45f;
            scSo.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(shortcut);
            EditorUtility.SetDirty(shortcut);
            EditorUtility.SetDirty(buttonGo);

            PrefabUtility.SaveAsPrefabAsset(roomRoot, Room2PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(roomRoot);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        SceneView.RepaintAll();

        Debug.Log("[Room2BasketShortcutButtonSetup] Oda 2 kuyusunun duvara bakan arka yüzüne gizli basket butonu (HiddenBasketButton) eklendi.");

        if (interactive)
        {
            EditorUtility.DisplayDialog(
                "Gizli Basket Butonu Eklendi",
                "• Oda 1'deki PuzzleButton prefab'ı Room_2.prefab içinde kuyunun (Well_StoneRim) arka duvara bakan yüzüne yerleştirildi.\n" +
                "• Her basışta 1 basket sayar (pota ilerler, LED yanar; 3. basışta köprü açılır ve kapı açılır).\n" +
                "• 3/3 tamamlandığında yeşile dönüp kilitlenir.",
                "Tamam");
        }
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
}
