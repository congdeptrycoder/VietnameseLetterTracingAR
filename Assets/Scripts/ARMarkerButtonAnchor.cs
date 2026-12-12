using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Vuforia;

/// <summary>
/// Tạo và neo cố định 2 nút AR 3D bo tròn chữ to kèm biểu tượng ngay bên cạnh thẻ chữ khi quét:
/// - Trạng thái MarkerActions: "XEM LẠI" và "TẬP VIẾT".
/// - Trạng thái PracticeChoices (khi người dùng đã bấm "ẨN NÚT" rồi chọn "TẬP VIẾT"):
///   thay thế 2 nút trên tại ĐÚNG vị trí đó bằng "TRÊN MÁY" và "TRÊN GIẤY".
/// </summary>
public class ARMarkerButtonAnchor : MonoBehaviour
{
    public enum MarkerButtonState
    {
        MarkerActions,
        PracticeChoices
    }

    [Header("Vị trí đặt 2 nút bên cạnh marker (mét)")]
    [Tooltip("Khoảng cách từ mép phải tờ marker tới tâm nút")]
    public float sideMarginMeters = 0.076f;
    [Tooltip("Độ cao nâng nhẹ trên mặt phẳng marker")]
    public float heightOffsetMeters = 0.004f;
    [Tooltip("Khoảng cách giữa nút trên và nút dưới")]
    public float verticalSpacingMeters = 0.064f;

    [Header("Kích thước nút AR cạnh marker (mét)")]
    public float buttonWidthMeters = 0.126f;
    public float buttonHeightMeters = 0.050f;
    public float buttonThicknessMeters = 0.007f;

    [Header("Cập nhật vị trí neo nếu tờ giấy marker bị dịch chuyển (mét)")]
    public float repositionThresholdMeters = 0.03f;

    public event Action<string> OnMarkerTracked;
    public event Action OnReplayButtonClicked;
    public event Action OnPracticeButtonClicked;
    public event Action OnChoosePhoneButtonClicked;
    public event Action OnChoosePaperButtonClicked;

    private readonly List<ImageTargetBehaviour> trackedTargets = new List<ImageTargetBehaviour>();
    private readonly Dictionary<ImageTargetBehaviour, string> targetLetterIds = new Dictionary<ImageTargetBehaviour, string>();

    private GameObject buttonsContainer;
    private GameObject markerActionsGroup;
    private GameObject practiceChoicesGroup;

    private ARWorldButton replayButton;
    private ARWorldButton practiceButton;
    private ARWorldButton choicePhoneButton;
    private ARWorldButton choicePaperButton;

    private AnchorBehaviour worldAnchor;

    private bool isModeActive;
    private bool hasAnchoredPosition;
    private string anchoredLetterId;
    private Vector3 lastAnchoredWorldPos;
    private TMP_FontAsset cachedFontAsset;
    private MarkerButtonState currentButtonState = MarkerButtonState.MarkerActions;

    public bool HasAnchoredButtons => hasAnchoredPosition && buttonsContainer != null && buttonsContainer.activeSelf;
    public string AnchoredLetterId => anchoredLetterId;
    public MarkerButtonState CurrentButtonState => currentButtonState;

    public void Initialize(TMP_FontAsset fontAsset)
    {
        cachedFontAsset = fontAsset;
        EnsureButtonsCreated();
        RegisterSceneImageTargets();
    }

    public void SetModeActive(bool active)
    {
        isModeActive = active;

        if (!active)
        {
            if (buttonsContainer != null)
                buttonsContainer.SetActive(false);
        }
        else if (hasAnchoredPosition && buttonsContainer != null)
        {
            buttonsContainer.SetActive(true);
            ApplyButtonStateVisuals();
        }
    }

    public void SetButtonState(MarkerButtonState state)
    {
        currentButtonState = state;
        ApplyButtonStateVisuals();
    }

    public void ClearAnchor()
    {
        hasAnchoredPosition = false;
        anchoredLetterId = null;
        currentButtonState = MarkerButtonState.MarkerActions;

        if (buttonsContainer != null)
        {
            buttonsContainer.transform.SetParent(null, true);
            buttonsContainer.SetActive(false);
        }

        ApplyButtonStateVisuals();
        DestroyCurrentVuforiaAnchor();
    }

    public void SetImageTargetsEnabled(bool enabled)
    {
        for (int i = 0; i < trackedTargets.Count; i++)
        {
            if (trackedTargets[i] != null)
                trackedTargets[i].enabled = enabled;
        }
    }

    void Update()
    {
        if (!isModeActive || currentButtonState != MarkerButtonState.MarkerActions)
            return;

        for (int i = 0; i < trackedTargets.Count; i++)
        {
            ImageTargetBehaviour target = trackedTargets[i];
            if (target == null || !target.enabled || !target.gameObject.activeInHierarchy)
                continue;

            Status status = target.TargetStatus.Status;
            if (status == Status.TRACKED)
            {
                string letterId = targetLetterIds.TryGetValue(target, out string id) ? id : target.TargetName;
                PlaceOrUpdateBesideMarker(target, letterId);
                break;
            }
        }
    }

    void OnDestroy()
    {
        worldAnchor = null;
        buttonsContainer = null;
    }

    private void RegisterSceneImageTargets()
    {
        trackedTargets.Clear();
        targetLetterIds.Clear();

        ImageTargetBehaviour[] found = FindObjectsByType<ImageTargetBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < found.Length; i++)
        {
            ImageTargetBehaviour itb = found[i];
            if (itb == null)
                continue;

            trackedTargets.Add(itb);
            string id = string.IsNullOrEmpty(itb.TargetName)
                ? itb.gameObject.name.ToLowerInvariant()
                : itb.TargetName.Trim().ToLowerInvariant();
            targetLetterIds[itb] = id;
        }
    }

    private void EnsureButtonsCreated()
    {
        if (buttonsContainer != null)
            return;

        buttonsContainer = new GameObject("ARMarkerButtons_WorldRoot");
        buttonsContainer.SetActive(false);

        Vector3 topPos = new Vector3(0f, 0f, verticalSpacingMeters * 0.5f);
        Vector3 bottomPos = new Vector3(0f, 0f, -verticalSpacingMeters * 0.5f);

        // --- Nhóm 1: 2 nút AR kẹo ngọt khi quét marker ("XEM LẠI" & "TẬP VIẾT") ---
        markerActionsGroup = new GameObject("MarkerActionsGroup");
        markerActionsGroup.transform.SetParent(buttonsContainer.transform, false);

        GameObject replayGo = new GameObject("ARButton_Replay");
        replayGo.transform.SetParent(markerActionsGroup.transform, false);
        replayGo.transform.localPosition = topPos;
        replayButton = replayGo.AddComponent<ARWorldButton>();
        replayButton.BuildVisual(
            "marker_replay",
            "XEM LẠI",
            KidsUITheme.CandyTeal,
            cachedFontAsset,
            buttonWidthMeters,
            buttonHeightMeters,
            buttonThicknessMeters,
            KidsIconType.Replay);
        replayButton.OnClicked += _ => OnReplayButtonClicked?.Invoke();

        GameObject practiceGo = new GameObject("ARButton_Practice");
        practiceGo.transform.SetParent(markerActionsGroup.transform, false);
        practiceGo.transform.localPosition = bottomPos;
        practiceButton = practiceGo.AddComponent<ARWorldButton>();
        practiceButton.BuildVisual(
            "marker_practice",
            "TẬP VIẾT",
            KidsUITheme.CandyGreen,
            cachedFontAsset,
            buttonWidthMeters,
            buttonHeightMeters,
            buttonThicknessMeters,
            KidsIconType.Pencil);
        practiceButton.OnClicked += _ => OnPracticeButtonClicked?.Invoke();

        // --- Nhóm 2: 2 nút thay thế khi đã bật "ẨN NÚT" và nhấn "TẬP VIẾT" ---
        practiceChoicesGroup = new GameObject("PracticeChoicesGroup");
        practiceChoicesGroup.transform.SetParent(buttonsContainer.transform, false);

        GameObject phoneGo = new GameObject("ARButton_ChoicePhone");
        phoneGo.transform.SetParent(practiceChoicesGroup.transform, false);
        phoneGo.transform.localPosition = topPos;
        choicePhoneButton = phoneGo.AddComponent<ARWorldButton>();
        choicePhoneButton.BuildVisual(
            "marker_choice_phone",
            "TRÊN MÁY",
            KidsUITheme.CandyBlue,
            cachedFontAsset,
            buttonWidthMeters,
            buttonHeightMeters,
            buttonThicknessMeters,
            KidsIconType.Phone);
        choicePhoneButton.OnClicked += _ => OnChoosePhoneButtonClicked?.Invoke();

        GameObject paperGo = new GameObject("ARButton_ChoicePaper");
        paperGo.transform.SetParent(practiceChoicesGroup.transform, false);
        paperGo.transform.localPosition = bottomPos;
        choicePaperButton = paperGo.AddComponent<ARWorldButton>();
        choicePaperButton.BuildVisual(
            "marker_choice_paper",
            "TRÊN GIẤY",
            KidsUITheme.CandyOrange,
            cachedFontAsset,
            buttonWidthMeters,
            buttonHeightMeters,
            buttonThicknessMeters,
            KidsIconType.Notebook);
        choicePaperButton.OnClicked += _ => OnChoosePaperButtonClicked?.Invoke();

        ApplyButtonStateVisuals();
    }

    private void ApplyButtonStateVisuals()
    {
        if (markerActionsGroup != null)
            markerActionsGroup.SetActive(currentButtonState == MarkerButtonState.MarkerActions);

        if (practiceChoicesGroup != null)
            practiceChoicesGroup.SetActive(currentButtonState == MarkerButtonState.PracticeChoices);
    }

    private void PlaceOrUpdateBesideMarker(ImageTargetBehaviour target, string letterId)
    {
        EnsureButtonsCreated();

        Vector2 targetSize = target.GetSize();
        float targetWidth = targetSize.x > 0.01f ? targetSize.x : 0.21f;

        Vector3 localOffset = new Vector3(targetWidth * 0.5f + sideMarginMeters, heightOffsetMeters, 0f);
        Vector3 desiredWorldPos = target.transform.TransformPoint(localOffset);
        Quaternion desiredWorldRot = target.transform.rotation;

        bool isNewLetter = !string.Equals(anchoredLetterId, letterId, StringComparison.OrdinalIgnoreCase);
        bool movedFarEnough = !hasAnchoredPosition || Vector3.Distance(lastAnchoredWorldPos, desiredWorldPos) >= repositionThresholdMeters;

        if (!isNewLetter && !movedFarEnough)
        {
            if (isModeActive && !buttonsContainer.activeSelf)
            {
                buttonsContainer.SetActive(true);
                ApplyButtonStateVisuals();
            }
            return;
        }

        anchoredLetterId = letterId;
        lastAnchoredWorldPos = desiredWorldPos;
        hasAnchoredPosition = true;

        TryAttachToVuforiaWorldAnchor($"MarkerButtons_{letterId}", desiredWorldPos, desiredWorldRot);

        if (isModeActive)
        {
            buttonsContainer.SetActive(true);
            ApplyButtonStateVisuals();
        }

        OnMarkerTracked?.Invoke(letterId);
    }

    private void TryAttachToVuforiaWorldAnchor(string anchorName, Vector3 worldPos, Quaternion worldRot)
    {
        buttonsContainer.transform.SetParent(null, false);
        DestroyCurrentVuforiaAnchor();

        bool anchoredByVuforia = false;
        try
        {
            if (VuforiaBehaviour.Instance != null && VuforiaBehaviour.Instance.ObserverFactory != null)
            {
                worldAnchor = VuforiaBehaviour.Instance.ObserverFactory.CreateAnchorBehaviour(anchorName, worldPos, worldRot);
                if (worldAnchor != null)
                {
                    buttonsContainer.transform.SetParent(worldAnchor.transform, false);
                    buttonsContainer.transform.localPosition = Vector3.zero;
                    buttonsContainer.transform.localRotation = Quaternion.identity;
                    anchoredByVuforia = true;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[ARMarkerButtonAnchor] Dùng neo World-Space dự phòng (Device Pose): {ex.Message}");
        }

        if (!anchoredByVuforia)
        {
            buttonsContainer.transform.SetParent(null, false);
            buttonsContainer.transform.SetPositionAndRotation(worldPos, worldRot);
        }
    }

    private void DestroyCurrentVuforiaAnchor()
    {
        if (worldAnchor != null)
        {
            try
            {
                worldAnchor.UnconfigureAnchor();
            }
            catch
            {
                // Bỏ qua nếu Vuforia đã dừng
            }
            Destroy(worldAnchor.gameObject);
            worldAnchor = null;
        }
    }
}
