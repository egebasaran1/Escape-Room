using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Sahneye obje koymaya gerek kalmadan çalışan kalıcı VR oyun kayıt (Save / Checkpoint) yöneticisi.
/// - Oyuncunun XR Origin konumunu, baktığı yönü, geçen süreyi ve odalardaki bulmaca/kapı durumlarını
///   PlayerPrefs (JSON) içine kaydeder.
/// - Ana Menü'den "Devam Et" seçildiğinde GameScene açılırken 1 kare sonra tüm ilerlemeyi geri yükler.
/// - "Yeniden Başlat" seçildiğinde kaydı temizleyip oyunu en baştan başlatır.
/// </summary>
public static class VRGameSaveManager
{
    private const string SaveJsonKey = "EscapeRoom_SaveData_v2";

    [Serializable]
    private class SaveData
    {
        public string sceneName;
        public float elapsedSeconds;
        public Vector3 playerPosition;
        public float playerYaw;

        public List<string> openedSlidingDoors = new List<string>();
        public List<string> solvedButtonPuzzles = new List<string>();
        public List<HingedDoorState> hingedDoors = new List<HingedDoorState>();
        public List<string> solvedKeypads = new List<string>();
        public List<string> dispensedLevers = new List<string>();
        public List<string> unlockedCabinets = new List<string>();
        public List<string> unlockedKeyLocks = new List<string>();
        public List<BasketStageState> basketChallenges = new List<BasketStageState>();
        public List<string> openedExitDoors = new List<string>();
        public List<string> brokenCrates = new List<string>();
    }

    [Serializable]
    private class HingedDoorState
    {
        public string path;
        public bool isUnlocked;
        public bool isOpen;
    }

    [Serializable]
    private class BasketStageState
    {
        public string path;
        public int stage;
    }

    private const string MainMenuSceneName = "MainMenu";

    private static bool _initialized;
    private static bool _pendingRestore;
    private static bool _isTimerPaused;
    private static float _runStartRealtime = -1f;
    private static float _savedElapsedOffset;
    private static readonly List<string> InitialCratePaths = new List<string>();
    private static SaveRunner _runner;

    /// <summary>Kayıtlı bir oyun ilerlemesi var mı?</summary>
    public static bool HasSave => PlayerPrefs.HasKey(SaveJsonKey) && !string.IsNullOrEmpty(PlayerPrefs.GetString(SaveJsonKey, ""));

    /// <summary>Kayıtlı sahnenin adı (yoksa boş string).</summary>
    public static string SavedSceneName
    {
        get
        {
            SaveData data = ReadSaveData();
            return data != null ? data.sceneName : string.Empty;
        }
    }

    /// <summary>Kayıtlı geçen süre (saniye).</summary>
    public static float SavedElapsedSeconds
    {
        get
        {
            SaveData data = ReadSaveData();
            return data != null ? data.elapsedSeconds : 0f;
        }
    }

    /// <summary>
    /// Aktif oyundaki toplam geçen süre.
    /// Ana Menü sahnesindeyken ve Pause Menüsü açıkken artmaz.
    /// </summary>
    public static float CurrentElapsedSeconds
    {
        get
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.name == MainMenuSceneName)
                return HasSave ? SavedElapsedSeconds : 0f;

            if (_isTimerPaused)
                return _savedElapsedOffset;

            if (_runStartRealtime < 0f)
                return _savedElapsedOffset + Time.timeSinceLevelLoad;

            return _savedElapsedOffset + Mathf.Max(0f, Time.realtimeSinceStartup - _runStartRealtime);
        }
    }

    /// <summary>Pause menüsü açılıp kapandığında sayacı dondurur / devam ettirir.</summary>
    public static void SetTimerPaused(bool paused)
    {
        if (_isTimerPaused == paused)
            return;

        Scene active = SceneManager.GetActiveScene();
        bool inMainMenu = active.IsValid() && active.name == MainMenuSceneName;

        if (paused)
        {
            if (!inMainMenu)
                _savedElapsedOffset = CurrentElapsedSeconds;
            _isTimerPaused = true;
        }
        else
        {
            _isTimerPaused = false;
            if (!inMainMenu)
                _runStartRealtime = Time.realtimeSinceStartup;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitOnLoad()
    {
        if (_initialized)
            return;

        _initialized = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SnapshotInitialCrates();
    }

    /// <summary>Yeni bir oyuna başlarken çağrılır: eski kaydı temizler, süreyi sıfırlar.</summary>
    public static void StartNewGame()
    {
        ClearSave();
        _pendingRestore = false;
        _isTimerPaused = false;
        _savedElapsedOffset = 0f;
        _runStartRealtime = Time.realtimeSinceStartup;
    }

    /// <summary>Ana Menü'den "Devam Et" seçildiğinde çağrılır: sonraki sahne yüklenince kaydı uygular.</summary>
    public static void RequestLoadOnNextScene()
    {
        _pendingRestore = HasSave;
        if (!_pendingRestore)
        {
            _savedElapsedOffset = 0f;
            _runStartRealtime = Time.realtimeSinceStartup;
        }
    }

    /// <summary>Mevcut kaydı tamamen siler.</summary>
    public static void ClearSave()
    {
        PlayerPrefs.DeleteKey(SaveJsonKey);
        PlayerPrefs.Save();
        _pendingRestore = false;
    }

    /// <summary>Aktif sahnedeki tüm ilerlemeyi (konum, süre, kapılar, bulmacalar) kaydeder.</summary>
    public static void SaveCurrentGame()
    {
        Scene active = SceneManager.GetActiveScene();
        if (!active.IsValid() || active.name == MainMenuSceneName)
            return;

        SaveData data = new SaveData
        {
            sceneName = active.name,
            elapsedSeconds = CurrentElapsedSeconds
        };

        // 1) Oyuncu konumu ve yönü (gerçek kamera XZ konumu + ayak altındaki sağlam zemin Y)
        XROrigin xrOrigin = UnityEngine.Object.FindFirstObjectByType<XROrigin>();
        Transform playerRoot = xrOrigin != null ? xrOrigin.transform : FindPlayerRoot();
        Camera cam = (xrOrigin != null && xrOrigin.Camera != null) ? xrOrigin.Camera : Camera.main;

        if (cam != null && playerRoot != null)
        {
            Vector3 camPos = cam.transform.position;
            float floorY = TryFindWalkableFloorY(
                new Vector3(camPos.x, camPos.y + 0.25f, camPos.z),
                playerRoot,
                out float hitY)
                ? hitY
                : playerRoot.position.y;

            data.playerPosition = new Vector3(camPos.x, floorY, camPos.z);

            Vector3 flatFwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            data.playerYaw = flatFwd.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(flatFwd.normalized, Vector3.up).eulerAngles.y
                : playerRoot.eulerAngles.y;
        }
        else if (playerRoot != null)
        {
            data.playerPosition = playerRoot.position;
            data.playerYaw = playerRoot.eulerAngles.y;
        }

        // 2) Oda 1 sürgülü kapılar
        foreach (SlidingDoorController door in UnityEngine.Object.FindObjectsByType<SlidingDoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (door != null && door.IsOpen)
                data.openedSlidingDoors.Add(GetHierarchyPath(door.transform));
        }

        // 3) Oda 1 buton bulmacası
        foreach (ButtonPuzzleManager puzzle in UnityEngine.Object.FindObjectsByType<ButtonPuzzleManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (puzzle != null && puzzle.IsSolved)
                data.solvedButtonPuzzles.Add(GetHierarchyPath(puzzle.transform));
        }

        // 4) Oda 3 menteşeli çıkış kapısı
        foreach (HingedExitDoorController door in UnityEngine.Object.FindObjectsByType<HingedExitDoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (door == null) continue;
            bool unlocked = !door.IsLocked;
            bool open = door.CurrentOpenAngle > 15f;
            if (unlocked || open)
            {
                data.hingedDoors.Add(new HingedDoorState
                {
                    path = GetHierarchyPath(door.transform),
                    isUnlocked = unlocked,
                    isOpen = open
                });
            }
        }

        // 5) Oda 3 Keypad
        foreach (KeypadController keypad in UnityEngine.Object.FindObjectsByType<KeypadController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (keypad != null && GetPrivateField<bool>(keypad, "_isSolved"))
                data.solvedKeypads.Add(GetHierarchyPath(keypad.transform));
        }

        // 6) Oda 3 ipucu kolları
        foreach (ClueLeverBox lever in UnityEngine.Object.FindObjectsByType<ClueLeverBox>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (lever != null && GetPrivateField<bool>(lever, "_dispensed"))
                data.dispensedLevers.Add(GetHierarchyPath(lever.transform));
        }

        // 7) Kilitli dolaplar (Oda 2 basketbol topu dolabı dahil)
        foreach (CabinetLockController cab in UnityEngine.Object.FindObjectsByType<CabinetLockController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (cab != null && GetPrivateField<bool>(cab, "_isDoorUnlocked"))
                data.unlockedCabinets.Add(GetHierarchyPath(cab.transform));
        }

        foreach (KeyLockController keyLock in UnityEngine.Object.FindObjectsByType<KeyLockController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (keyLock != null && GetPrivateField<bool>(keyLock, "_isUnlocked"))
                data.unlockedKeyLocks.Add(GetHierarchyPath(keyLock.transform));
        }

        // 8) Oda 2 3 aşamalı basketbol meydan okuması
        foreach (Room2BasketChallenge basket in UnityEngine.Object.FindObjectsByType<Room2BasketChallenge>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (basket == null) continue;
            int stage = GetPrivateField<int>(basket, "_currentStage");
            if (stage > 0)
            {
                data.basketChallenges.Add(new BasketStageState
                {
                    path = GetHierarchyPath(basket.transform),
                    stage = stage
                });
            }
        }

        // 9) Oda 2 otomatik çıkış kapısı
        foreach (SlidingExitDoor exitDoor in UnityEngine.Object.FindObjectsByType<SlidingExitDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (exitDoor != null && GetPrivateField<bool>(exitDoor, "_isOpening"))
                data.openedExitDoors.Add(GetHierarchyPath(exitDoor.transform));
        }

        // 10) Kırılan sandıklar (sahne açıldığında var olup artık yok olanlar)
        HashSet<string> aliveCrates = new HashSet<string>();
        foreach (BreakableCrate crate in UnityEngine.Object.FindObjectsByType<BreakableCrate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (crate != null)
                aliveCrates.Add(GetHierarchyPath(crate.transform));
        }
        for (int i = 0; i < InitialCratePaths.Count; i++)
        {
            string cratePath = InitialCratePaths[i];
            if (!aliveCrates.Contains(cratePath))
                data.brokenCrates.Add(cratePath);
        }

        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(SaveJsonKey, json);
        PlayerPrefs.Save();
        Debug.Log($"[VRGameSaveManager] Oyun kaydedildi (Sahne: {data.sceneName}, Süre: {data.elapsedSeconds:F1}s).");
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SnapshotInitialCrates();
        _isTimerPaused = false;

        if (scene.name == MainMenuSceneName)
        {
            _savedElapsedOffset = 0f;
            _runStartRealtime = -1f;
            return;
        }

        if (!_pendingRestore)
        {
            // Normal taze sahne yüklemesi (Oyuna Başla, Yeniden Başlat veya EndGame Restart)
            _savedElapsedOffset = 0f;
            _runStartRealtime = Time.realtimeSinceStartup;
            return;
        }

        SaveData data = ReadSaveData();
        if (data == null || data.sceneName != scene.name)
        {
            _pendingRestore = false;
            _savedElapsedOffset = 0f;
            _runStartRealtime = Time.realtimeSinceStartup;
            return;
        }

        _pendingRestore = false;
        EnsureRunner();
        _runner.StartCoroutine(RestoreAfterSceneStartRoutine(data));
    }

    private static IEnumerator RestoreAfterSceneStartRoutine(SaveData data)
    {
        // Tüm oda scriptlerinin Awake + Start aşamalarını tamamlamasını bekle
        yield return null;

        // Geri yükleme anında kapı/kilit seslerinin aynı anda patlamasını önle
        AudioListener.volume = 0f;

        // 1) Süreyi kaldığı yerden devam ettir
        _savedElapsedOffset = Mathf.Max(0f, data.elapsedSeconds);
        _runStartRealtime = Time.realtimeSinceStartup;

        // 2) Kırılan sandıkları temizle
        foreach (string path in data.brokenCrates)
        {
            Transform tr = FindByHierarchyPath(path);
            if (tr != null)
                UnityEngine.Object.Destroy(tr.gameObject);
        }

        // 3) Oda 1 sürgülü kapıları animasyonsuz ve sessiz şekilde anında açık konuma getir
        foreach (string path in data.openedSlidingDoors)
        {
            Transform tr = FindByHierarchyPath(path);
            if (tr != null && tr.TryGetComponent<SlidingDoorController>(out var door))
            {
                float origDur = GetPrivateField<float>(door, "openDuration");
                AudioClip origClip = GetPrivateField<AudioClip>(door, "openClip");
                SetPrivateField(door, "openDuration", 0f);
                SetPrivateField(door, "openClip", null);
                door.OpenDoor();
                SetPrivateField(door, "openDuration", origDur);
                SetPrivateField(door, "openClip", origClip);
            }
        }

        // 4) Oda 1 buton bulmacasını çözülmüş yap
        foreach (string path in data.solvedButtonPuzzles)
        {
            Transform tr = FindByHierarchyPath(path);
            if (tr != null && tr.TryGetComponent<ButtonPuzzleManager>(out var puzzle))
            {
                SetPrivateField(puzzle, "_isSolved", true);
                Color solvedColor = GetPrivateField<Color>(puzzle, "solvedColor");
                PuzzleButton[] buttons = GetPrivateField<PuzzleButton[]>(puzzle, "buttons");
                if (buttons != null)
                {
                    foreach (PuzzleButton b in buttons)
                    {
                        if (b == null) continue;
                        b.SetOverrideColor(solvedColor);
                        b.SetLocked(true, true);
                    }
                }
            }
        }

        // 5) Oda 3 Keypad
        foreach (string path in data.solvedKeypads)
        {
            Transform tr = FindByHierarchyPath(path);
            if (tr != null && tr.TryGetComponent<KeypadController>(out var keypad))
            {
                SetPrivateField(keypad, "_isSolved", true);
                TMP_Text lcd = GetPrivateField<TMP_Text>(keypad, "lcdText");
                Color okCol = GetPrivateField<Color>(keypad, "successColor");
                if (lcd != null)
                {
                    lcd.text = "OPEN";
                    lcd.color = okCol;
                }
            }
        }

        // 6) Oda 3 menteşeli kapı (sessiz)
        foreach (HingedDoorState st in data.hingedDoors)
        {
            Transform tr = FindByHierarchyPath(st.path);
            if (tr != null && tr.TryGetComponent<HingedExitDoorController>(out var door))
            {
                if (st.isOpen)
                {
                    door.OpenDoorForTest();
                }
                else if (st.isUnlocked)
                {
                    AudioClip origClip = GetPrivateField<AudioClip>(door, "unlockClip");
                    SetPrivateField(door, "unlockClip", null);
                    door.UnlockDoor();
                    SetPrivateField(door, "unlockClip", origClip);
                }
            }
        }

        // 7) Oda 3 ipucu kolları
        foreach (string path in data.dispensedLevers)
        {
            Transform tr = FindByHierarchyPath(path);
            if (tr != null && tr.TryGetComponent<ClueLeverBox>(out var lever))
            {
                SetPrivateField(lever, "_dispensed", true);
                float endAngle = GetPrivateField<float>(lever, "endAngleRight");
                SetPrivateField(lever, "_currentAngle", endAngle);
                lever.transform.localRotation = Quaternion.Euler(0f, 0f, endAngle);

                Transform paper = GetPrivateField<Transform>(lever, "cluePaper");
                Vector3 dispensedPos = GetPrivateField<Vector3>(lever, "paperDispensedLocalPos");
                if (paper != null)
                {
                    paper.gameObject.SetActive(true);
                    paper.localPosition = dispensedPos;
                    XRGrabInteractable grab = paper.GetComponent<XRGrabInteractable>();
                    if (grab != null) grab.enabled = true;
                }
            }
        }

        // 8) Kilitli dolaplar (sessiz)
        foreach (string path in data.unlockedCabinets)
        {
            Transform tr = FindByHierarchyPath(path);
            if (tr != null && tr.TryGetComponent<CabinetLockController>(out var cab))
            {
                AudioClip origClip = GetPrivateField<AudioClip>(cab, "unlockClip");
                SetPrivateField(cab, "unlockClip", null);
                cab.UnlockDoorNow();
                SetPrivateField(cab, "unlockClip", origClip);

                XRGrabInteractable itemGrab = GetPrivateField<XRGrabInteractable>(cab, "interiorItemGrab");
                if (itemGrab != null)
                    itemGrab.enabled = true;
                SetPrivateField(cab, "_interiorRevealed", true);
            }
        }

        foreach (string path in data.unlockedKeyLocks)
        {
            Transform tr = FindByHierarchyPath(path);
            if (tr != null && tr.TryGetComponent<KeyLockController>(out var keyLock))
            {
                SetPrivateField(keyLock, "_isUnlocked", true);
                MethodInfo setLocked = typeof(KeyLockController).GetMethod("SetDoorLocked", BindingFlags.NonPublic | BindingFlags.Instance);
                setLocked?.Invoke(keyLock, new object[] { false });
            }
        }

        // 9) Oda 2 basketbol aşamaları (pota konumu, LED, bariyer, köprü ve çıkış kapısı — animasyonsuz anında)
        foreach (BasketStageState st in data.basketChallenges)
        {
            Transform tr = FindByHierarchyPath(st.path);
            if (tr != null && tr.TryGetComponent<Room2BasketChallenge>(out var basket))
                RestoreBasketChallengeImmediate(basket, st.stage);
        }

        // 10) Oda 2 çıkış kapısı (animasyonsuz anında açık konuma getir)
        foreach (string path in data.openedExitDoors)
        {
            Transform tr = FindByHierarchyPath(path);
            if (tr != null && tr.TryGetComponent<SlidingExitDoor>(out var exitDoor))
                OpenExitDoorImmediate(exitDoor);
        }

        // Köprü/kapı collider dönüşümleri fizik motoruna işlensin ki oyuncu köprü üstündeyse bile zemin bulunsun
        Physics.SyncTransforms();

        // 11) Oyuncuyu kaydettiği konuma güvenli şekilde taşı (zemin doğrulamalı + XR Origin uyumlu)
        yield return new WaitForFixedUpdate();
        yield return TeleportPlayerSafelyRoutine(data.playerPosition, data.playerYaw);

        // Kısa bir an sonra kullanıcı ses seviyesini geri aç
        yield return new WaitForSecondsRealtime(0.25f);
        AudioListener.volume = VRGameSettings.MasterVolume;

        Debug.Log($"[VRGameSaveManager] Kayıt geri yüklendi (Süre: {data.elapsedSeconds:F1}s, Konum: {data.playerPosition}).");
    }

    private static void RestoreBasketChallengeImmediate(Room2BasketChallenge basket, int stage)
    {
        if (basket == null || stage <= 0)
            return;

        Transform[] hoopPositions = GetPrivateField<Transform[]>(basket, "hoopPositions");
        int totalStages = (hoopPositions != null && hoopPositions.Length > 0) ? hoopPositions.Length : 3;
        int clampedStage = Mathf.Clamp(stage, 0, totalStages);

        SetPrivateField(basket, "_currentStage", clampedStage);

        MethodInfo updateLeds = typeof(Room2BasketChallenge).GetMethod("UpdateLeds", BindingFlags.NonPublic | BindingFlags.Instance);
        updateLeds?.Invoke(basket, null);

        // Potayı animasyonsuz doğrudan hedef noktaya koy
        Transform hoopTr = GetPrivateField<Transform>(basket, "hoopTransform");
        if (hoopTr != null && hoopPositions != null && hoopPositions.Length > 0)
        {
            int posIdx = Mathf.Clamp(clampedStage, 0, hoopPositions.Length - 1);
            if (hoopPositions[posIdx] != null)
            {
                Vector3 targetPos = hoopPositions[posIdx].position;
                hoopTr.position = targetPos;
                SetPrivateField(basket, "_hoopTargetPos", targetPos);
                SetPrivateField(basket, "_moveHoop", false);
            }
        }

        if (clampedStage >= totalStages)
        {
            SetPrivateField(basket, "_isCompleted", true);

            GameObject safetyBarrier = GetPrivateField<GameObject>(basket, "safetyBarrier");
            if (safetyBarrier != null)
                safetyBarrier.SetActive(false);

            // Köprüyü animasyonsuz %100 açık hale getir
            Transform bridgeTr = GetPrivateField<Transform>(basket, "bridgeTransform");
            bool telescopic = GetPrivateField<bool>(basket, "telescopicBridge");
            if (bridgeTr != null)
            {
                bridgeTr.gameObject.SetActive(true);
                if (telescopic)
                {
                    Vector3 fullScale = GetPrivateField<Vector3>(basket, "_bridgeFullScale");
                    Vector3 nearEdge = GetPrivateField<Vector3>(basket, "_bridgeNearEdge");
                    Vector3 extendDir = GetPrivateField<Vector3>(basket, "_bridgeExtendDir");
                    float halfLen = GetPrivateField<float>(basket, "_bridgeHalfLength");

                    SetPrivateField(basket, "_bridgeProgress", 1f);
                    bridgeTr.localScale = fullScale;
                    bridgeTr.position = nearEdge + extendDir * halfLen;
                }
                else
                {
                    Transform openTarget = GetPrivateField<Transform>(basket, "bridgeOpenTarget");
                    if (openTarget != null)
                        bridgeTr.position = openTarget.position;
                }
            }

            // Çıkış kapısını animasyonsuz anında aç
            SlidingExitDoor exitDoor = GetPrivateField<SlidingExitDoor>(basket, "slidingExitDoor");
            if (exitDoor != null)
                OpenExitDoorImmediate(exitDoor);

            Transform exitDoorTr = GetPrivateField<Transform>(basket, "exitDoorTransform");
            Transform exitDoorOpenTarget = GetPrivateField<Transform>(basket, "exitDoorOpenTarget");
            if (exitDoorTr != null && exitDoorOpenTarget != null)
                exitDoorTr.position = exitDoorOpenTarget.position;
        }
    }

    private static void OpenExitDoorImmediate(SlidingExitDoor exitDoor)
    {
        if (exitDoor == null)
            return;

        SetPrivateField(exitDoor, "_isOpening", true);
        SetPrivateField(exitDoor, "_progress", 1f);

        OcclusionPortal portal = GetPrivateField<OcclusionPortal>(exitDoor, "occlusionPortal");
        if (portal != null)
            portal.open = true;

        MethodInfo setLed = typeof(SlidingExitDoor).GetMethod("SetStatusLed", BindingFlags.NonPublic | BindingFlags.Instance);
        setLed?.Invoke(exitDoor, new object[] { true });

        Transform leftLeaf = GetPrivateField<Transform>(exitDoor, "leftLeaf");
        Transform rightLeaf = GetPrivateField<Transform>(exitDoor, "rightLeaf");
        Vector3 leftClosed = GetPrivateField<Vector3>(exitDoor, "_leftClosedLocalPos");
        Vector3 rightClosed = GetPrivateField<Vector3>(exitDoor, "_rightClosedLocalPos");
        float slideDist = GetPrivateField<float>(exitDoor, "slideDistance");

        if (leftLeaf != null)
            leftLeaf.localPosition = leftClosed + Vector3.right * slideDist;
        if (rightLeaf != null)
            rightLeaf.localPosition = rightClosed + Vector3.left * slideDist;
    }

    private static IEnumerator TeleportPlayerSafelyRoutine(Vector3 savedFeetPos, float savedYaw)
    {
        XROrigin xrOrigin = UnityEngine.Object.FindFirstObjectByType<XROrigin>();
        Transform playerRoot = xrOrigin != null ? xrOrigin.transform : FindPlayerRoot();
        if (playerRoot == null)
            yield break;

        // Kayıtlı XZ altında gerçekten yürünebilir zemin var mı kontrol et (boşluğa düşmeyi önle)
        if (!TryFindWalkableFloorY(new Vector3(savedFeetPos.x, savedFeetPos.y + 1.6f, savedFeetPos.z), playerRoot, out float floorY))
        {
            Debug.LogWarning($"[VRGameSaveManager] Kayıtlı konumun ({savedFeetPos}) altında zemin bulunamadı; varsayılan başlangıç konumunda kalındı.");
            yield break;
        }

        float safeFloorY = floorY + 0.08f;

        // CharacterController ve GravityProvider'ı ışınlama süresince kapat (hız birikmesini ve zemin içine girmeyi önle)
        CharacterController cc = playerRoot.GetComponentInChildren<CharacterController>();
        bool ccWasEnabled = cc != null && cc.enabled;
        if (ccWasEnabled) cc.enabled = false;

        List<Behaviour> disabledGravityProviders = new List<Behaviour>();
        foreach (Behaviour b in playerRoot.GetComponentsInChildren<Behaviour>(true))
        {
            if (b != null && b.enabled && b.GetType().Name.Contains("GravityProvider"))
            {
                b.enabled = false;
                disabledGravityProviders.Add(b);
            }
        }

        if (xrOrigin != null && xrOrigin.Camera != null)
        {
            // 1) Önce kameranın baktığı yönü ayarla
            Vector3 targetForward = Quaternion.Euler(0f, savedYaw, 0f) * Vector3.forward;
            xrOrigin.MatchOriginUpCameraForward(Vector3.up, targetForward);

            // 2) Ardından kameranın dünya XZ konumunu ve ayak yüksekliğini tam olarak hedefin üstüne oturt
            float camHeight = Mathf.Max(0.4f, xrOrigin.CameraInOriginSpaceHeight);
            Vector3 desiredCamWorldPos = new Vector3(savedFeetPos.x, safeFloorY + camHeight, savedFeetPos.z);
            xrOrigin.MoveCameraToWorldLocation(desiredCamWorldPos);

            // Origin Y yüksekliğinin zeminin altına inmemesini garantiye al
            if (xrOrigin.transform.position.y < safeFloorY)
            {
                Vector3 p = xrOrigin.transform.position;
                p.y = safeFloorY;
                xrOrigin.transform.position = p;
            }
        }
        else
        {
            playerRoot.position = new Vector3(savedFeetPos.x, safeFloorY, savedFeetPos.z);
            playerRoot.rotation = Quaternion.Euler(0f, savedYaw, 0f);
        }

        Physics.SyncTransforms();
        yield return new WaitForFixedUpdate();

        if (ccWasEnabled) cc.enabled = true;
        Physics.SyncTransforms();

        yield return new WaitForFixedUpdate();
        for (int i = 0; i < disabledGravityProviders.Count; i++)
        {
            if (disabledGravityProviders[i] != null)
                disabledGravityProviders[i].enabled = true;
        }
    }

    private static bool TryFindWalkableFloorY(Vector3 rayOrigin, Transform ignoreRoot, out float floorY)
    {
        floorY = 0f;
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 4.5f, ~0, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0)
            return false;

        bool found = false;
        float bestY = float.NegativeInfinity;

        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit h = hits[i];
            if (h.collider == null)
                continue;
            if (ignoreRoot != null && h.collider.transform.IsChildOf(ignoreRoot))
                continue;
            if (h.collider.name.IndexOf("PitLiquid", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            if (h.normal.y < 0.5f)
                continue;

            if (h.point.y > bestY)
            {
                bestY = h.point.y;
                found = true;
            }
        }

        if (found)
            floorY = bestY;
        return found;
    }

    private static void SnapshotInitialCrates()
    {
        InitialCratePaths.Clear();
        foreach (BreakableCrate crate in UnityEngine.Object.FindObjectsByType<BreakableCrate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (crate != null)
                InitialCratePaths.Add(GetHierarchyPath(crate.transform));
        }
    }

    private static SaveData ReadSaveData()
    {
        string json = PlayerPrefs.GetString(SaveJsonKey, string.Empty);
        if (string.IsNullOrEmpty(json))
            return null;

        try
        {
            return JsonUtility.FromJson<SaveData>(json);
        }
        catch
        {
            return null;
        }
    }

    private static Transform FindPlayerRoot()
    {
        XROrigin origin = UnityEngine.Object.FindFirstObjectByType<XROrigin>();
        if (origin != null)
            return origin.transform;

        Camera cam = Camera.main;
        return cam != null ? cam.transform.root : null;
    }

    private static string GetHierarchyPath(Transform tr)
    {
        if (tr == null) return string.Empty;
        string path = tr.name;
        while (tr.parent != null)
        {
            tr = tr.parent;
            path = tr.name + "/" + path;
        }
        return path;
    }

    private static Transform FindByHierarchyPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;

        string[] parts = path.Split('/');
        Scene active = SceneManager.GetActiveScene();
        GameObject[] roots = active.GetRootGameObjects();

        Transform current = null;
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].name == parts[0])
            {
                current = roots[i].transform;
                break;
            }
        }

        for (int i = 1; i < parts.Length && current != null; i++)
            current = current.Find(parts[i]);

        return current;
    }

    private static T GetPrivateField<T>(object target, string fieldName)
    {
        if (target == null) return default;
        FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        if (fi == null) return default;
        object val = fi.GetValue(target);
        return val is T typed ? typed : default;
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        if (target == null) return;
        FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        fi?.SetValue(target, value);
    }

    private static void EnsureRunner()
    {
        if (_runner != null)
            return;

        GameObject go = new GameObject("VRGameSaveRunner");
        UnityEngine.Object.DontDestroyOnLoad(go);
        _runner = go.AddComponent<SaveRunner>();
    }

    private sealed class SaveRunner : MonoBehaviour { }
}
