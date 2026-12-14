using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Vuforia;

/// <summary>
/// Bộ điều phối trung tâm hợp nhất toàn bộ luồng học tập chữ cái Lớp 1:
/// 1) Màn hình Chờ (Home - Bé Vui Học Chữ Cái).
/// 2) Quét thẻ AR trực tiếp (không qua menu chọn chữ): tự động phát model chữ 3D nổi theo vết + đổ bóng mềm (chữ a 2 nét & chữ ă 3 nét),
///    hiện nút AR 3D ngoài đời cạnh thẻ + Hand Tracking Pinch-to-Click (#8 + #4) + nút "Ẩn nút".
/// 3) Chọn chế độ tập viết (Viết trên máy / Viết trên giấy) bằng màn hình minh họa Pastel hoặc cặp nút AR 3D cạnh thẻ.
/// 4) Viết trên máy: Vở 4 ô ly + nét mẫu mờ có số thứ tự nét + Bật/Tắt mẫu + Xóa viết lại + Chấm điểm Dilated IoU & Thứ tự nét.
/// 5) Viết trên giấy: Vuforia Ground Plane neo 3 nút AR 3D trên bàn + Homography 3x3 nắn góc 90 độ + Lọc giấy trắng/ô ly + Chấm điểm.
/// 6) Kết quả khen thưởng: Cúp vàng + 1-3 Ngôi sao động + Ảnh đối chiếu nét viết + Mẹo thứ tự nét + Viết lại / Chọn chữ khác.
/// </summary>
public class PracticeFlowController : MonoBehaviour
{
    public enum AppMode
    {
        Home,
        ARScan,
        PracticeChoice,
        PhonePractice,
        PaperPractice
    }

    [Header("Stroke Animators 3D & Legacy (AR Markers)")]
    public StrokeMeshAnimator strokeMeshAnimatorA;
    public StrokeMeshAnimator strokeMeshAnimatorAW;
    public StrokeAnimator strokeAnimatorA;
    public AW strokeAnimatorAWLegacy;

    [Header("Giao diện AR & Tập vẽ trên điện thoại")]
    public GameObject arHudRoot;
    public GameObject practiceButtonObject;
    public GameObject practicePanel;
    public LetterDrawingBoard drawingBoard;

    [Header("Chấm điểm Dilated IoU & Hiển thị kết quả")]
    public LetterGradingEvaluator gradingEvaluator;
    public GradeResultUI gradeResultUI;

    [Header("Mô-đun AR ngoài đời, Hand Tracking & UI Lớp 1 (tự tạo nếu để trống)")]
    public PracticeUIBuilder uiBuilder;
    public ARWorldButtonRaycaster arButtonRaycaster;
    public MediaPipeVuforiaHandTracker handTracker;
    public ARMarkerButtonAnchor markerButtonAnchor;
    public PaperPlanePracticeController paperPlaneController;

    [Header("Sự kiện nút Hoàn thành (mở rộng sau)")]
    public UnityEvent<string> onCompleteButtonClicked;
    public UnityEvent<string> onPaperCompleteButtonClicked;
    public UnityEvent<string> onPaperRetryButtonClicked;

    public string CurrentLetterId { get; private set; }
    public AppMode CurrentMode { get; private set; } = AppMode.Home;
    public bool IsInPracticeMode => CurrentMode == AppMode.PhonePractice || CurrentMode == AppMode.PaperPractice;
    public bool AreScreenButtonsHidden { get; private set; }
    public LetterGradingCore.GradeResult LastGradeResult { get; private set; }

    private string activeTrackingLetter;
    private bool hasScannedAnyLetter;
    private bool isResultPopupOpen;

    private readonly List<StrokeMeshAnimator> registeredMeshAnimators = new List<StrokeMeshAnimator>();
    private readonly Dictionary<string, StrokeMeshAnimator> meshAnimatorsByKey = new Dictionary<string, StrokeMeshAnimator>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<StrokeMeshAnimator, (Action started, Action completed, Action cleared)> meshAnimatorHandlers =
        new Dictionary<StrokeMeshAnimator, (Action, Action, Action)>();

    void Awake()
    {
        ApplyLandscapeOrientation();
        AutoResolve3DStrokeAnimators();

        CurrentMode = AppMode.Home;
        activeTrackingLetter = null;
        hasScannedAnyLetter = false;
        AreScreenButtonsHidden = false;
        isResultPopupOpen = false;

        if (practicePanel != null)
            practicePanel.SetActive(false);

        if (gradeResultUI != null)
            gradeResultUI.Hide();

        InitializeARAndUIModules();
        EnsureGradeResultOnRootCanvas();
        ClearAllLetterAnimations();

        // Tắt nhận diện thẻ khi đang ở màn hình Chờ (Home) để model/nút không tự bật ngầm
        if (markerButtonAnchor != null)
        {
            markerButtonAnchor.ClearAnchor();
            markerButtonAnchor.SetImageTargetsEnabled(false);
            markerButtonAnchor.SetModeActive(false);
        }

        ApplyUiVisibilityForCurrentMode();
    }

    private void AutoResolve3DStrokeAnimators()
    {
        registeredMeshAnimators.Clear();
        meshAnimatorsByKey.Clear();

        void RegisterMeshAnimator(StrokeMeshAnimator anim)
        {
            if (anim == null)
                return;

            if (!registeredMeshAnimators.Contains(anim))
                registeredMeshAnimators.Add(anim);

            string id = ResolveAnimatorLetterId(anim);
            if (!string.IsNullOrEmpty(id))
            {
                meshAnimatorsByKey[id] = anim;
                string canonical = GetCanonicalLetterAlias(id);
                if (!string.IsNullOrEmpty(canonical) && !meshAnimatorsByKey.ContainsKey(canonical))
                    meshAnimatorsByKey[canonical] = anim;
            }

            if ((id == "a") && strokeMeshAnimatorA == null)
                strokeMeshAnimatorA = anim;
            else if ((id == "aw" || id == "ă" || id == "a2") && strokeMeshAnimatorAW == null)
                strokeMeshAnimatorAW = anim;
        }

        RegisterMeshAnimator(strokeMeshAnimatorA);
        RegisterMeshAnimator(strokeMeshAnimatorAW);

        StrokeMeshAnimator[] allMeshAnims = FindObjectsByType<StrokeMeshAnimator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allMeshAnims.Length; i++)
        {
            RegisterMeshAnimator(allMeshAnims[i]);
        }
    }

    private static string ResolveAnimatorLetterId(StrokeMeshAnimator anim)
    {
        if (anim == null)
            return string.Empty;

        if (!string.IsNullOrWhiteSpace(anim.letterId))
            return anim.letterId.Trim().ToLowerInvariant();

        ImageTargetBehaviour parentTarget = anim.GetComponentInParent<ImageTargetBehaviour>(true);
        return parentTarget != null ? (parentTarget.TargetName ?? string.Empty).Trim().ToLowerInvariant() : string.Empty;
    }

    private static string GetCanonicalLetterAlias(string rawId)
    {
        string norm = (rawId ?? string.Empty).Trim().ToLowerInvariant();
        switch (norm)
        {
            case "a2":
            case "ă":
                return "aw";
            case "a3":
            case "â":
                return "aa";
            case "o3":
            case "ơ":
                return "ow";
            default:
                return norm;
        }
    }

    private StrokeMeshAnimator FindMeshAnimatorForLetter(string letterId)
    {
        string norm = (letterId ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(norm))
            norm = "a";

        if (meshAnimatorsByKey.TryGetValue(norm, out StrokeMeshAnimator exact) && exact != null)
            return exact;

        string canonical = GetCanonicalLetterAlias(norm);
        if (meshAnimatorsByKey.TryGetValue(canonical, out StrokeMeshAnimator aliased) && aliased != null)
            return aliased;

        if (canonical == "a") return strokeMeshAnimatorA;
        if (canonical == "aw") return strokeMeshAnimatorAW;
        return null;
    }

    void OnEnable()
    {
        AutoResolve3DStrokeAnimators();

        for (int i = 0; i < registeredMeshAnimators.Count; i++)
        {
            StrokeMeshAnimator anim = registeredMeshAnimators[i];
            if (anim == null || meshAnimatorHandlers.ContainsKey(anim))
                continue;

            string letterKey = ResolveAnimatorLetterId(anim);
            Action onStart = () => HandleAnimationStarted(letterKey);
            Action onDone = () => HandleAnimationCompleted(letterKey);
            Action onClr = () => HandleAnimationCleared(letterKey);

            anim.OnAnimationStarted += onStart;
            anim.OnAnimationCompleted += onDone;
            anim.OnAnimationCleared += onClr;
            meshAnimatorHandlers[anim] = (onStart, onDone, onClr);
        }

        if (strokeAnimatorA != null)
        {
            strokeAnimatorA.OnAnimationStarted += HandleLetterAStarted;
            strokeAnimatorA.OnAnimationCompleted += HandleLetterACompleted;
            strokeAnimatorA.OnAnimationCleared += HandleLetterACleared;
        }

        if (strokeAnimatorAWLegacy != null)
        {
            strokeAnimatorAWLegacy.OnAnimationStarted += HandleLetterAWStarted;
            strokeAnimatorAWLegacy.OnAnimationCompleted += HandleLetterAWCompleted;
            strokeAnimatorAWLegacy.OnAnimationCleared += HandleLetterAWCleared;
        }
    }

    void OnDisable()
    {
        foreach (var kvp in meshAnimatorHandlers)
        {
            StrokeMeshAnimator anim = kvp.Key;
            if (anim == null)
                continue;

            anim.OnAnimationStarted -= kvp.Value.started;
            anim.OnAnimationCompleted -= kvp.Value.completed;
            anim.OnAnimationCleared -= kvp.Value.cleared;
        }
        meshAnimatorHandlers.Clear();

        if (strokeAnimatorA != null)
        {
            strokeAnimatorA.OnAnimationStarted -= HandleLetterAStarted;
            strokeAnimatorA.OnAnimationCompleted -= HandleLetterACompleted;
            strokeAnimatorA.OnAnimationCleared -= HandleLetterACleared;
        }

        if (strokeAnimatorAWLegacy != null)
        {
            strokeAnimatorAWLegacy.OnAnimationStarted -= HandleLetterAWStarted;
            strokeAnimatorAWLegacy.OnAnimationCompleted -= HandleLetterAWCompleted;
            strokeAnimatorAWLegacy.OnAnimationCleared -= HandleLetterAWCleared;
        }
    }

    private void InitializeARAndUIModules()
    {
        if (uiBuilder == null)
            uiBuilder = GetComponent<PracticeUIBuilder>() ?? gameObject.AddComponent<PracticeUIBuilder>();

        uiBuilder.Initialize(
            arHudRoot,
            practiceButtonObject,
            practicePanel,
            drawingBoard,
            StartARScanFromHome,
            ReturnToHome,
            ReplayCurrentLetter,
            OpenPracticeMode,
            ToggleScreenButtonsVisibility,
            StartPhonePracticeMode,
            StartPaperPracticeMode,
            ClosePracticeChoicePanel,
            ExitPracticeMode,
            ClearPhoneDrawingBoard,
            OnCompleteButtonClicked,
            OnPaperCompleteClicked,
            OnPaperRetryClicked,
            ExitPracticeMode,
            RepositionPaperTableButtons);

        if (gradeResultUI != null)
        {
            gradeResultUI.ConfigureKidsCallbacks(RetryPractice, ExitPracticeMode);
        }

        if (arButtonRaycaster == null)
            arButtonRaycaster = GetComponent<ARWorldButtonRaycaster>() ?? gameObject.AddComponent<ARWorldButtonRaycaster>();

        Canvas rootCanvas = arHudRoot != null
            ? arHudRoot.GetComponentInParent<Canvas>(true)?.rootCanvas
            : FindAnyObjectByType<Canvas>();

        if (handTracker == null)
            handTracker = GetComponent<MediaPipeVuforiaHandTracker>() ?? gameObject.AddComponent<MediaPipeVuforiaHandTracker>();

        handTracker.Initialize(arButtonRaycaster, rootCanvas);

        if (markerButtonAnchor == null)
            markerButtonAnchor = GetComponent<ARMarkerButtonAnchor>() ?? gameObject.AddComponent<ARMarkerButtonAnchor>();

        markerButtonAnchor.Initialize(uiBuilder.ResolvedFontAsset);
        markerButtonAnchor.OnMarkerTracked += HandleMarkerTrackedDirectly;
        markerButtonAnchor.OnReplayButtonClicked += ReplayCurrentLetter;
        markerButtonAnchor.OnPracticeButtonClicked += OpenPracticeMode;
        markerButtonAnchor.OnChoosePhoneButtonClicked += StartPhonePracticeMode;
        markerButtonAnchor.OnChoosePaperButtonClicked += StartPaperPracticeMode;

        if (paperPlaneController == null)
            paperPlaneController = GetComponent<PaperPlanePracticeController>() ?? gameObject.AddComponent<PaperPlanePracticeController>();

        paperPlaneController.Initialize(uiBuilder.ResolvedFontAsset, arButtonRaycaster);
        paperPlaneController.OnCompleteClicked += OnPaperCompleteClicked;
        paperPlaneController.OnRetryClicked += OnPaperRetryClicked;
        paperPlaneController.OnBackClicked += ExitPracticeMode;
        paperPlaneController.OnStatusMessageChanged += HandlePaperStatusChanged;
        paperPlaneController.OnPlanePlacementChanged += HandlePaperPlacementChanged;
    }

    private void EnsureGradeResultOnRootCanvas()
    {
        if (gradeResultUI == null || gradeResultUI.panelRoot == null)
            return;

        Canvas rootCanvas = arHudRoot != null
            ? arHudRoot.GetComponentInParent<Canvas>(true)?.rootCanvas
            : FindAnyObjectByType<Canvas>();

        if (rootCanvas != null && gradeResultUI.panelRoot.transform.parent != rootCanvas.transform)
        {
            gradeResultUI.panelRoot.transform.SetParent(rootCanvas.transform, false);
        }

        gradeResultUI.panelRoot.transform.SetAsLastSibling();
    }

    private void ApplyLandscapeOrientation()
    {
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.AutoRotation;
    }

    // =========================================================================
    // ĐIỀU HƯỚNG TỪ MÀN HÌNH CHỜ (HOME) <-> QUÉT THẺ AR
    // =========================================================================

    public void StartARScanFromHome()
    {
        ExitPracticeMode();
    }

    public void ReturnToHome()
    {
        CurrentMode = AppMode.Home;
        activeTrackingLetter = null;
        hasScannedAnyLetter = false;
        isResultPopupOpen = false;
        AreScreenButtonsHidden = false;

        if (paperPlaneController != null)
            paperPlaneController.EndPaperSession();

        if (gradeResultUI != null)
            gradeResultUI.Hide();

        ClearAllLetterAnimations();

        if (markerButtonAnchor != null)
        {
            markerButtonAnchor.ClearAnchor();
            markerButtonAnchor.SetImageTargetsEnabled(false);
            markerButtonAnchor.SetModeActive(false);
        }

        ApplyUiVisibilityForCurrentMode();
    }

    // =========================================================================
    // SỰ KIỆN QUÉT MARKER & PHÁT MODEL 3D THEO VẾT ĐỔ BÓNG
    // =========================================================================

    private void HandleLetterAStarted() => HandleAnimationStarted("a");
    private void HandleLetterACompleted() => HandleAnimationCompleted("a");
    private void HandleLetterACleared() => HandleAnimationCleared("a");

    private void HandleLetterAWStarted() => HandleAnimationStarted("aw");
    private void HandleLetterAWCompleted() => HandleAnimationCompleted("aw");
    private void HandleLetterAWCleared() => HandleAnimationCleared("aw");

    private void HandleMarkerTrackedDirectly(string letterId)
    {
        if (CurrentMode != AppMode.ARScan || string.IsNullOrEmpty(letterId))
            return;

        activeTrackingLetter = letterId;
        CurrentLetterId = letterId;
        hasScannedAnyLetter = true;

        ApplyUiVisibilityForCurrentMode();
    }

    private void HandleAnimationStarted(string letterId)
    {
        if (CurrentMode != AppMode.ARScan)
            return;

        activeTrackingLetter = letterId;
        CurrentLetterId = letterId;
        hasScannedAnyLetter = true;

        ApplyUiVisibilityForCurrentMode();
    }

    private void HandleAnimationCompleted(string letterId)
    {
        if (CurrentMode != AppMode.ARScan)
            return;

        activeTrackingLetter = letterId;
        CurrentLetterId = letterId;
        hasScannedAnyLetter = true;

        ApplyUiVisibilityForCurrentMode();
    }

    private void HandleAnimationCleared(string letterId)
    {
        if (CurrentMode != AppMode.ARScan)
            return;

        if (activeTrackingLetter == letterId)
            activeTrackingLetter = null;
    }

    public void ReplayCurrentLetter()
    {
        if (CurrentMode != AppMode.ARScan)
            return;

        string id = string.IsNullOrEmpty(CurrentLetterId) ? "a" : CurrentLetterId.Trim().ToLowerInvariant();
        StrokeMeshAnimator targetAnim = FindMeshAnimatorForLetter(id);
        if (targetAnim != null)
        {
            for (int i = 0; i < registeredMeshAnimators.Count; i++)
            {
                if (registeredMeshAnimators[i] != null && registeredMeshAnimators[i] != targetAnim)
                    registeredMeshAnimators[i].Clear();
            }
            targetAnim.Play();
            return;
        }

        if (id == "a")
        {
            if (strokeAnimatorA != null && strokeAnimatorA.gameObject.activeInHierarchy)
                strokeAnimatorA.Play();
        }
        else if (id == "aw" || id == "ă" || id == "a2")
        {
            if (strokeAnimatorAWLegacy != null && strokeAnimatorAWLegacy.gameObject.activeInHierarchy)
                strokeAnimatorAWLegacy.Play();
        }
    }

    private void ClearAllLetterAnimations()
    {
        for (int i = 0; i < registeredMeshAnimators.Count; i++)
        {
            if (registeredMeshAnimators[i] != null)
                registeredMeshAnimators[i].Clear();
        }
        if (strokeMeshAnimatorA != null) strokeMeshAnimatorA.Clear();
        if (strokeMeshAnimatorAW != null) strokeMeshAnimatorAW.Clear();
        if (strokeAnimatorA != null) strokeAnimatorA.Clear();
        if (strokeAnimatorAWLegacy != null) strokeAnimatorAWLegacy.Clear();
    }

    // =========================================================================
    // CHỌN CHẾ ĐỘ TẬP VIẾT & LUYỆN VIẾT TRÊN MÁY / TRÊN GIẤY
    // =========================================================================

    public void OpenPracticeMode()
    {
        if (CurrentMode == AppMode.PhonePractice || CurrentMode == AppMode.PaperPractice || CurrentMode == AppMode.Home)
            return;

        if (string.IsNullOrEmpty(CurrentLetterId))
            CurrentLetterId = "a";

        CurrentMode = AppMode.PracticeChoice;
        isResultPopupOpen = false;

        if (uiBuilder != null)
            uiBuilder.SetActiveLetterForScreens(CurrentLetterId);

        ApplyUiVisibilityForCurrentMode();
    }

    public void ClosePracticeChoicePanel()
    {
        if (CurrentMode != AppMode.PracticeChoice)
            return;

        CurrentMode = AppMode.ARScan;

        if (markerButtonAnchor != null)
            markerButtonAnchor.SetButtonState(ARMarkerButtonAnchor.MarkerButtonState.MarkerActions);

        ApplyUiVisibilityForCurrentMode();
    }

    public void StartPhonePracticeMode()
    {
        if (string.IsNullOrEmpty(CurrentLetterId))
            CurrentLetterId = "a";

        CurrentMode = AppMode.PhonePractice;
        isResultPopupOpen = false;

        if (paperPlaneController != null)
            paperPlaneController.EndPaperSession();

        if (markerButtonAnchor != null)
        {
            markerButtonAnchor.SetButtonState(ARMarkerButtonAnchor.MarkerButtonState.MarkerActions);
            markerButtonAnchor.SetModeActive(false);
            markerButtonAnchor.SetImageTargetsEnabled(false);
        }

        ClearAllLetterAnimations();

        if (drawingBoard != null)
            drawingBoard.ClearStrokes();

        if (uiBuilder != null)
        {
            uiBuilder.SetTraceGuideVisible(true);
            uiBuilder.SetActiveLetterForScreens(CurrentLetterId);
        }

        if (gradeResultUI != null)
            gradeResultUI.Hide();

        ApplyUiVisibilityForCurrentMode();
    }

    public void ClearPhoneDrawingBoard()
    {
        if (drawingBoard != null)
            drawingBoard.ClearStrokes();
    }

    public void StartPaperPracticeMode()
    {
        if (string.IsNullOrEmpty(CurrentLetterId))
            CurrentLetterId = "a";

        CurrentMode = AppMode.PaperPractice;
        isResultPopupOpen = false;

        if (markerButtonAnchor != null)
        {
            markerButtonAnchor.SetButtonState(ARMarkerButtonAnchor.MarkerButtonState.MarkerActions);
            markerButtonAnchor.SetModeActive(false);
            markerButtonAnchor.SetImageTargetsEnabled(false);
        }

        ClearAllLetterAnimations();

        if (gradeResultUI != null)
            gradeResultUI.Hide();

        ApplyUiVisibilityForCurrentMode();

        if (paperPlaneController != null)
            paperPlaneController.BeginPaperSession();
    }

    public void ToggleScreenButtonsVisibility()
    {
        AreScreenButtonsHidden = !AreScreenButtonsHidden;
        ApplyUiVisibilityForCurrentMode();
    }

    public void RetryPractice()
    {
        isResultPopupOpen = false;

        if (gradeResultUI != null)
            gradeResultUI.Hide();

        if (CurrentMode == AppMode.PaperPractice)
        {
            OnPaperRetryClicked();
            ApplyUiVisibilityForCurrentMode();
            return;
        }

        if (drawingBoard != null)
            drawingBoard.ClearStrokes();

        ApplyUiVisibilityForCurrentMode();
    }

    /// <summary>
    /// Quay lại màn hình Camera AR để quét thẻ chữ cái (không cần menu chọn chữ):
    /// xóa 2 nút ở vị trí cũ và đợi bé đưa thẻ vào camera để hiện model chữ + cặp nút mới.
    /// </summary>
    public void ExitPracticeMode()
    {
        CurrentMode = AppMode.ARScan;
        activeTrackingLetter = null;
        hasScannedAnyLetter = false;
        isResultPopupOpen = false;

        if (paperPlaneController != null)
            paperPlaneController.EndPaperSession();

        if (gradeResultUI != null)
            gradeResultUI.Hide();

        ClearAllLetterAnimations();

        if (markerButtonAnchor != null)
        {
            markerButtonAnchor.ClearAnchor();
            markerButtonAnchor.SetImageTargetsEnabled(true);
            markerButtonAnchor.SetModeActive(true);
        }

        ApplyUiVisibilityForCurrentMode();
    }

    // =========================================================================
    // CHẤM ĐIỂM CHỮ VIẾT TRÊN MÁY & TRÊN GIẤY Ô LY
    // =========================================================================

    public void OnCompleteButtonClicked()
    {
        if (gradingEvaluator != null)
        {
            LastGradeResult = gradingEvaluator.EvaluateAndSaveProof(
                CurrentLetterId,
                drawingBoard,
                out Texture2D overlayTex);

            if (gradeResultUI != null)
            {
                EnsureGradeResultOnRootCanvas();
                gradeResultUI.ShowResult(LastGradeResult, overlayTex);
                isResultPopupOpen = true;
                ApplyUiVisibilityForCurrentMode();
            }
        }
        else
        {
            int strokeCount = drawingBoard != null ? drawingBoard.StrokeCount : 0;
            Debug.LogWarning($"[PracticeFlowController] Chưa gắn LetterGradingEvaluator (chữ '{CurrentLetterId}', {strokeCount} nét).");
        }

        onCompleteButtonClicked?.Invoke(CurrentLetterId);
    }

    public void OnPaperCompleteClicked()
    {
        if (CurrentMode != AppMode.PaperPractice)
            return;

        if (gradingEvaluator == null)
        {
            Debug.LogWarning("[PracticeFlowController] Chưa gắn LetterGradingEvaluator để chấm điểm chữ viết trên giấy.");
            return;
        }

        if (handTracker == null || !handTracker.TryCaptureVuforiaCameraPixels(out Color32[] camPixels, out int camW, out int camH))
        {
            LetterGradingCore.GradeResult errResult = new LetterGradingCore.GradeResult
            {
                Success = false,
                LetterId = CurrentLetterId,
                ErrorMessage = "Chưa chụp được ảnh từ camera. Bé giữ yên máy một chút rồi thử lại nhé!"
            };

            if (gradeResultUI != null)
            {
                EnsureGradeResultOnRootCanvas();
                gradeResultUI.ShowResult(errResult, null);
                isResultPopupOpen = true;
                ApplyUiVisibilityForCurrentMode();
            }
            return;
        }

        Vector3 tablePoint = Vector3.zero;
        Vector3 tableNormal = Vector3.up;
        bool hasTable = paperPlaneController != null &&
                        paperPlaneController.TryGetTablePlane(out tablePoint, out tableNormal);

        Rect vbNorm = GetVuforiaVideoBackgroundNormViewport();

        LastGradeResult = gradingEvaluator.EvaluateCapturedPaperAndSaveProof(
            CurrentLetterId,
            camPixels,
            camW,
            camH,
            Camera.main,
            hasTable,
            tablePoint,
            tableNormal,
            vbNorm,
            out Texture2D overlayTex,
            out PaperHandwritingProcessor.PaperProcessOutput paperProcess);

        if (gradeResultUI != null)
        {
            EnsureGradeResultOnRootCanvas();
            gradeResultUI.ShowResult(LastGradeResult, overlayTex);

            if (LastGradeResult != null && LastGradeResult.Success && paperProcess != null && gradeResultUI.detailText != null)
            {
                string angleTag = paperProcess.WasPerspectiveRectified
                    ? $"Đã tự nắn thẳng góc chụp ({paperProcess.MeasuredDownAngleDegrees:F0}° → 90°)"
                    : $"Góc chụp thẳng đẹp ({paperProcess.MeasuredDownAngleDegrees:F0}°)";
                gradeResultUI.detailText.text = $"Chấm chữ trên vở ô ly: {LastGradeResult.AccuracyPercent:F0}%\n{angleTag}";
            }

            isResultPopupOpen = true;
            ApplyUiVisibilityForCurrentMode();
        }

        onPaperCompleteButtonClicked?.Invoke(CurrentLetterId);
    }

    public void OnPaperRetryClicked()
    {
        if (CurrentMode != AppMode.PaperPractice)
            return;

        isResultPopupOpen = false;
        if (gradeResultUI != null)
            gradeResultUI.Hide();

        if (uiBuilder != null)
        {
            string msg = (paperPlaneController != null && paperPlaneController.IsPlacedOnTable)
                ? "Lượt viết mới: Bé viết chữ vào vở ô ly rồi bấm HOÀN THÀNH nhé!"
                : "Hướng camera xuống mặt bàn để đặt 3 nút AR nhé...";
            uiBuilder.SetPaperStatus(msg);
        }

        ApplyUiVisibilityForCurrentMode();
        onPaperRetryButtonClicked?.Invoke(CurrentLetterId);
    }

    public void RepositionPaperTableButtons()
    {
        if (CurrentMode != AppMode.PaperPractice)
            return;

        if (paperPlaneController != null)
            paperPlaneController.RepositionButtonsOnTable();
    }

    private Rect GetVuforiaVideoBackgroundNormViewport()
    {
        if (VuforiaBehaviour.Instance != null && VuforiaBehaviour.Instance.CameraDevice != null && Screen.width > 0 && Screen.height > 0)
        {
            Rect vb = VuforiaBehaviour.Instance.CameraDevice.GetVideoBackgroundRectInViewPort();
            if (vb.width > 0.01f && vb.height > 0.01f)
            {
                if (vb.width > 2f || vb.height > 2f)
                    return new Rect(vb.x / Screen.width, vb.y / Screen.height, vb.width / Screen.width, vb.height / Screen.height);
                return vb;
            }
        }
        return new Rect(0f, 0f, 1f, 1f);
    }

    private void HandlePaperStatusChanged(string message)
    {
        if (uiBuilder != null && CurrentMode == AppMode.PaperPractice)
            uiBuilder.SetPaperStatus(message);
    }

    private void HandlePaperPlacementChanged(bool placed)
    {
        if (uiBuilder != null && uiBuilder.PaperRepositionButtonObject != null)
            uiBuilder.PaperRepositionButtonObject.SetActive(placed && !AreScreenButtonsHidden);
    }

    private void ApplyUiVisibilityForCurrentMode()
    {
        bool isHome = CurrentMode == AppMode.Home;
        bool isARScan = CurrentMode == AppMode.ARScan;
        bool isChoice = CurrentMode == AppMode.PracticeChoice;
        bool isPhone = CurrentMode == AppMode.PhonePractice;
        bool isPaper = CurrentMode == AppMode.PaperPractice;

        bool showChoiceInWorldAR = isChoice && AreScreenButtonsHidden;
        bool showChoice2DPanel = isChoice && !AreScreenButtonsHidden;

        if (arHudRoot != null)
            arHudRoot.SetActive(isARScan);

        if (practicePanel != null)
            practicePanel.SetActive(isPhone);

        if (markerButtonAnchor != null)
        {
            if (isARScan)
            {
                markerButtonAnchor.SetButtonState(ARMarkerButtonAnchor.MarkerButtonState.MarkerActions);
                markerButtonAnchor.SetModeActive(true);
            }
            else if (showChoiceInWorldAR)
            {
                markerButtonAnchor.SetButtonState(ARMarkerButtonAnchor.MarkerButtonState.PracticeChoices);
                markerButtonAnchor.SetModeActive(true);
            }
            else
            {
                markerButtonAnchor.SetModeActive(false);
            }
        }

        if (handTracker != null)
        {
            bool enableHands = (isARScan || showChoiceInWorldAR || isPaper) && !isResultPopupOpen;
            handTracker.SetTrackingEnabled(enableHands);
        }

        if (uiBuilder != null)
        {
            if (uiBuilder.HomePanel != null)
            {
                uiBuilder.HomePanel.SetActive(isHome);
                if (isHome)
                    uiBuilder.HomePanel.transform.SetAsLastSibling();
            }

            uiBuilder.UpdateARScanHeader(CurrentLetterId, hasScannedAnyLetter);

            if (uiBuilder.ARScanTopHomeGroup != null)
                uiBuilder.ARScanTopHomeGroup.SetActive(isARScan && !AreScreenButtonsHidden);

            if (uiBuilder.ARScanScreenButtonsGroup != null)
                uiBuilder.ARScanScreenButtonsGroup.SetActive(isARScan && hasScannedAnyLetter && !AreScreenButtonsHidden);

            if (uiBuilder.PracticeChoicePanel != null)
                uiBuilder.PracticeChoicePanel.SetActive(showChoice2DPanel);

            if (uiBuilder.PaperPracticeHudPanel != null)
                uiBuilder.PaperPracticeHudPanel.SetActive(isPaper);

            if (uiBuilder.PaperScreenButtonsGroup != null)
                uiBuilder.PaperScreenButtonsGroup.SetActive(isPaper && !AreScreenButtonsHidden);

            if (uiBuilder.PaperRepositionButtonObject != null)
            {
                bool placed = paperPlaneController != null && paperPlaneController.IsPlacedOnTable;
                uiBuilder.PaperRepositionButtonObject.SetActive(isPaper && placed && !AreScreenButtonsHidden);
            }

            if (uiBuilder.ToggleUiButtonsRoot != null)
            {
                bool showToggle = (isARScan || showChoiceInWorldAR || isPaper) && !isResultPopupOpen;
                uiBuilder.ToggleUiButtonsRoot.SetActive(showToggle);
                if (showToggle)
                    uiBuilder.ToggleUiButtonsRoot.transform.SetAsLastSibling();
            }

            uiBuilder.UpdateToggleUiButtonsVisual(AreScreenButtonsHidden);
        }

        if (isResultPopupOpen && gradeResultUI != null && gradeResultUI.panelRoot != null)
        {
            gradeResultUI.panelRoot.transform.SetAsLastSibling();
        }
    }
}
