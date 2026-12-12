using System;
using TMPro;
using UnityEngine;
using Vuforia;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Quản lý chế độ "Viết trên giấy":
/// Sử dụng Vuforia Ground Plane (PlaneFinderBehaviour + AnchorBehaviour)
/// để nhận diện mặt bàn và neo cố định 3 nút AR 3D kẹo ngọt chữ to có biểu tượng:
/// "QUAY LẠI", "THỬ LẠI", "HOÀN THÀNH".
/// </summary>
public class PaperPlanePracticeController : MonoBehaviour
{
    [Header("Cấu hình nhận diện mặt bàn (Vuforia Ground Plane)")]
    public float estimatedCameraHeightMeters = 0.45f;
    public bool autoPlaceWhenPlaneStable = true;
    [Min(1)]
    public int requiredStableHits = 2;
    public float stableDistanceThreshold = 0.05f;
    public bool lockPlacementAfterFirstScan = true;

    [Header("Kích thước & Bố cục 3 nút AR trên mặt bàn (mét)")]
    public float buttonWidthMeters = 0.116f;
    public float buttonHeightMeters = 0.046f;
    public float buttonThicknessMeters = 0.007f;
    public float buttonGapMeters = 0.016f;
    public float heightAbovePlaneMeters = 0.003f;
    [Range(0f, 60f)]
    public float tableButtonTiltDegrees = 15f;

    [Header("Tùy chọn kiểm thử trên Unity Editor (Webcam / DroidCam)")]
    public bool allowEditorFallbackPlacement = true;
    public float editorFallbackDistanceMeters = 0.45f;

    public event Action OnCompleteClicked;
    public event Action OnRetryClicked;
    public event Action OnBackClicked;
    public event Action<string> OnStatusMessageChanged;
    public event Action<bool> OnPlanePlacementChanged;

    private TMP_FontAsset cachedFontAsset;
    private ARWorldButtonRaycaster buttonRaycaster;

    private GameObject planeFinderObject;
    private PlaneFinderBehaviour planeFinder;
    private GameObject planeIndicatorObject;

    private AnchorBehaviour tableAnchor;
    private GameObject buttonsContainer;
    private ARWorldButton completeButton;
    private ARWorldButton retryButton;
    private ARWorldButton backButton;

    private bool isSessionActive;
    private bool isPlaced;
    private bool hasLastHit;
    private Vector3 lastHitPosition;
    private int stableHitCount;
    private float sessionStartTime;

    public bool IsSessionActive => isSessionActive;
    public bool IsPlacedOnTable => isPlaced;

    public bool TryGetTablePlane(out Vector3 planePoint, out Vector3 planeNormal)
    {
        if (tableAnchor != null)
        {
            planePoint = tableAnchor.transform.position;
            planeNormal = tableAnchor.transform.up;
            return true;
        }

        if (isPlaced && buttonsContainer != null && buttonsContainer.activeInHierarchy)
        {
            planePoint = buttonsContainer.transform.position;
            planeNormal = Vector3.up;
            return true;
        }

        planePoint = Vector3.zero;
        planeNormal = Vector3.up;
        return false;
    }

    public void Initialize(TMP_FontAsset fontAsset, ARWorldButtonRaycaster raycaster)
    {
        cachedFontAsset = fontAsset;
        buttonRaycaster = raycaster;
        EnsureButtonsCreated();
    }

    public void BeginPaperSession()
    {
        EnsureButtonsCreated();
        isSessionActive = true;

        if (lockPlacementAfterFirstScan && isPlaced && buttonsContainer != null)
        {
            SetPlaneFinderActive(false);
            buttonsContainer.SetActive(true);
            OnPlanePlacementChanged?.Invoke(true);
            NotifyStatus("Bé hãy viết chữ vào vở ô ly, đưa vào khung giữa rồi bấm HOÀN THÀNH nhé!");
            return;
        }

        StartFreshPlaneScan();
    }

    public void RepositionButtonsOnTable()
    {
        if (!isSessionActive)
            return;

        StartFreshPlaneScan();
    }

    private void StartFreshPlaneScan()
    {
        EnsureButtonsCreated();
        EnsurePlaneFinderCreated();

        isPlaced = false;
        hasLastHit = false;
        stableHitCount = 0;
        sessionStartTime = Time.unscaledTime;

        if (buttonsContainer != null)
        {
            buttonsContainer.transform.SetParent(null, false);
            buttonsContainer.SetActive(false);
        }

        DestroyCurrentTableAnchor();
        SetPlaneFinderActive(true);

        OnPlanePlacementChanged?.Invoke(false);
#if UNITY_EDITOR
        NotifyStatus("Đang tìm mặt bàn... (Trên Editor: CLICK vào màn hình để đặt 3 nút AR)");
#else
        NotifyStatus("Hướng camera xuống mặt bàn để đặt 3 nút AR nhé...");
#endif
    }

    public void EndPaperSession()
    {
        isSessionActive = false;
        hasLastHit = false;
        stableHitCount = 0;

        SetPlaneFinderActive(false);

        if (buttonsContainer != null)
            buttonsContainer.SetActive(false);

        if (!lockPlacementAfterFirstScan)
        {
            isPlaced = false;
            if (buttonsContainer != null)
                buttonsContainer.transform.SetParent(null, false);
            DestroyCurrentTableAnchor();
            OnPlanePlacementChanged?.Invoke(false);
        }
    }

    void Update()
    {
        if (!isSessionActive || isPlaced)
            return;

        if (TryGetScreenTapDown(out Vector2 screenPos))
        {
            if (buttonRaycaster != null && (buttonRaycaster.ConsumedTapThisFrame || buttonRaycaster.IsScreenPointOverUI(screenPos)))
                return;

            if (planeFinder != null && planeFinder.enabled)
            {
                try
                {
                    planeFinder.PerformHitTest(screenPos);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[PaperPlanePracticeController] PerformHitTest: {ex.Message}");
                }
            }

#if UNITY_EDITOR
            if (allowEditorFallbackPlacement && !isPlaced && (Time.unscaledTime - sessionStartTime) > 0.25f)
            {
                PlaceFallbackAtScreenPoint(screenPos);
            }
#endif
        }
    }

    void OnDestroy()
    {
        if (planeFinder != null)
        {
            if (planeFinder.OnAutomaticHitTest != null)
                planeFinder.OnAutomaticHitTest.RemoveListener(HandleAutomaticHitTest);
            if (planeFinder.OnInteractiveHitTest != null)
                planeFinder.OnInteractiveHitTest.RemoveListener(HandleInteractiveHitTest);
        }

        tableAnchor = null;
        buttonsContainer = null;
        planeFinderObject = null;
    }

    private void EnsurePlaneFinderCreated()
    {
        if (planeFinder != null)
            return;

        planeFinderObject = new GameObject("VuforiaPaperPlaneFinder");
        planeFinderObject.SetActive(false);

        planeIndicatorObject = CreatePlaneReticleVisual();
        planeIndicatorObject.transform.SetParent(planeFinderObject.transform, false);

        planeFinder = planeFinderObject.AddComponent<PlaneFinderBehaviour>();
        planeFinder.PlaneIndicator = planeIndicatorObject;
        planeFinder.Height = estimatedCameraHeightMeters;
        planeFinder.HitTestMode = HitTestMode.AUTOMATIC;

        if (planeFinder.OnAutomaticHitTest == null)
            planeFinder.OnAutomaticHitTest = new HitTestEvent();
        if (planeFinder.OnInteractiveHitTest == null)
            planeFinder.OnInteractiveHitTest = new HitTestEvent();

        planeFinder.OnAutomaticHitTest.AddListener(HandleAutomaticHitTest);
        planeFinder.OnInteractiveHitTest.AddListener(HandleInteractiveHitTest);
    }

    private void SetPlaneFinderActive(bool active)
    {
        if (planeFinderObject != null)
            planeFinderObject.SetActive(active);

        if (planeFinder != null)
            planeFinder.enabled = active;

        if (planeIndicatorObject != null)
            planeIndicatorObject.SetActive(active);
    }

    private void HandleAutomaticHitTest(HitTestResult result)
    {
        if (!isSessionActive || isPlaced || result == null)
            return;

        if (!autoPlaceWhenPlaneStable)
        {
            NotifyStatus("Đã thấy mặt bàn! Chạm vào vị trí muốn đặt 3 nút AR.");
            return;
        }

        if (!hasLastHit)
        {
            hasLastHit = true;
            lastHitPosition = result.Position;
            stableHitCount = 1;
            NotifyStatus("Đang đặt 3 nút AR lên mặt bàn... Giữ yên máy một chút nhé!");
            return;
        }

        float delta = Vector3.Distance(lastHitPosition, result.Position);
        if (delta <= stableDistanceThreshold)
        {
            stableHitCount++;
            lastHitPosition = Vector3.Lerp(lastHitPosition, result.Position, 0.35f);
        }
        else
        {
            lastHitPosition = result.Position;
            stableHitCount = 1;
        }

        if (stableHitCount >= requiredStableHits)
        {
            PlaceButtonsAtHitResult(result);
        }
    }

    private void HandleInteractiveHitTest(HitTestResult result)
    {
        if (!isSessionActive || isPlaced || result == null)
            return;

        PlaceButtonsAtHitResult(result);
    }

    private void PlaceButtonsAtHitResult(HitTestResult hitResult)
    {
        EnsureButtonsCreated();
        buttonsContainer.transform.SetParent(null, false);
        DestroyCurrentTableAnchor();

        Quaternion userFacingRot = ComputeUserFacingHorizontalRotation(hitResult.Rotation) *
                                   Quaternion.Euler(-tableButtonTiltDegrees, 0f, 0f);
        bool anchored = false;

        try
        {
            if (VuforiaBehaviour.Instance != null && VuforiaBehaviour.Instance.ObserverFactory != null)
            {
                tableAnchor = VuforiaBehaviour.Instance.ObserverFactory.CreateAnchorBehaviour("PaperTableButtonsAnchor", hitResult);
                if (tableAnchor != null)
                {
                    buttonsContainer.transform.SetParent(tableAnchor.transform, false);
                    buttonsContainer.transform.localPosition = new Vector3(0f, heightAbovePlaneMeters, 0f);
                    buttonsContainer.transform.localRotation = Quaternion.Inverse(tableAnchor.transform.rotation) * userFacingRot;
                    anchored = true;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[PaperPlanePracticeController] Fallback đặt World Space: {ex.Message}");
        }

        if (!anchored)
        {
            buttonsContainer.transform.SetParent(null, false);
            buttonsContainer.transform.SetPositionAndRotation(
                hitResult.Position + Vector3.up * heightAbovePlaneMeters,
                userFacingRot);
        }

        isPlaced = true;
        SetPlaneFinderActive(false);
        buttonsContainer.SetActive(true);

        OnPlanePlacementChanged?.Invoke(true);
        NotifyStatus("Đã đặt 3 nút AR trên bàn! Bé viết chữ vào vở rồi bấm HOÀN THÀNH nhé!");
    }

    private void PlaceFallbackAtScreenPoint(Vector2 screenPos)
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;

        EnsureButtonsCreated();
        buttonsContainer.transform.SetParent(null, false);
        DestroyCurrentTableAnchor();

        Ray ray = cam.ScreenPointToRay(screenPos);
        Vector3 worldPos = ray.GetPoint(editorFallbackDistanceMeters);

        Vector3 desiredUp = (-cam.transform.forward + cam.transform.up * 0.45f).normalized;
        Vector3 desiredForward = Vector3.ProjectOnPlane(cam.transform.up, desiredUp);
        if (desiredForward.sqrMagnitude < 1e-4f)
            desiredForward = cam.transform.up;
        Quaternion editorFacingRot = Quaternion.LookRotation(desiredForward.normalized, desiredUp);

        buttonsContainer.transform.SetPositionAndRotation(worldPos, editorFacingRot);

        isPlaced = true;
        SetPlaneFinderActive(false);
        buttonsContainer.SetActive(true);

        OnPlanePlacementChanged?.Invoke(true);
        NotifyStatus("Đã đặt 3 nút AR! Bé đưa chữ trong vở vào khung rồi bấm HOÀN THÀNH nhé!");
    }

    private Quaternion ComputeUserFacingHorizontalRotation(Quaternion fallbackRot)
    {
        Camera cam = Camera.main;
        if (cam == null)
            return fallbackRot;

        Vector3 flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 1e-4f)
            return fallbackRot;

        return Quaternion.LookRotation(flatForward.normalized, Vector3.up);
    }

    private void EnsureButtonsCreated()
    {
        if (buttonsContainer != null)
            return;

        buttonsContainer = new GameObject("ARTableButtons_WorldRoot");
        buttonsContainer.SetActive(false);

        float stepX = buttonWidthMeters + buttonGapMeters;

        // Nút trái: QUAY LẠI
        backButton = CreateTableButton(
            "ARTableButton_Back",
            "table_back",
            "QUAY LẠI",
            KidsUITheme.CandySlate,
            KidsIconType.Back,
            new Vector3(-stepX, 0f, 0f));
        backButton.OnClicked += _ => OnBackClicked?.Invoke();

        // Nút giữa: THỬ LẠI
        retryButton = CreateTableButton(
            "ARTableButton_Retry",
            "table_retry",
            "THỬ LẠI",
            KidsUITheme.CandyOrange,
            KidsIconType.Replay,
            Vector3.zero);
        retryButton.OnClicked += _ => OnRetryClicked?.Invoke();

        // Nút phải: HOÀN THÀNH
        completeButton = CreateTableButton(
            "ARTableButton_Complete",
            "table_complete",
            "HOÀN THÀNH",
            KidsUITheme.CandyGreen,
            KidsIconType.Check,
            new Vector3(stepX, 0f, 0f));
        completeButton.OnClicked += _ => OnCompleteClicked?.Invoke();
    }

    private ARWorldButton CreateTableButton(string objectName, string id, string label, Color color, KidsIconType icon, Vector3 localPos)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(buttonsContainer.transform, false);
        go.transform.localPosition = localPos;

        ARWorldButton btn = go.AddComponent<ARWorldButton>();
        btn.BuildVisual(
            id,
            label,
            color,
            cachedFontAsset,
            buttonWidthMeters,
            buttonHeightMeters,
            buttonThicknessMeters,
            icon);
        return btn;
    }

    private GameObject CreatePlaneReticleVisual()
    {
        GameObject root = new GameObject("TablePlaneReticle");

        float totalW = buttonWidthMeters * 3f + buttonGapMeters * 2f + 0.02f;
        float totalH = buttonHeightMeters + 0.02f;

        GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Quad);
        plate.name = "ReticlePlate";
        plate.transform.SetParent(root.transform, false);
        plate.transform.localPosition = new Vector3(0f, 0.002f, 0f);
        plate.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        plate.transform.localScale = new Vector3(totalW, totalH, 1f);

        Collider col = plate.GetComponent<Collider>();
        if (col != null)
            Destroy(col);

        MeshRenderer mr = plate.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            Material mat = new Material(shader);
            Color tint = new Color(0.25f, 0.80f, 0.45f, 0.48f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            mr.sharedMaterial = mat;
        }

        return root;
    }

    private void DestroyCurrentTableAnchor()
    {
        if (tableAnchor != null)
        {
            try
            {
                tableAnchor.UnconfigureAnchor();
            }
            catch
            {
                // Bỏ qua nếu Vuforia đã dừng
            }
            Destroy(tableAnchor.gameObject);
            tableAnchor = null;
        }
    }

    private void NotifyStatus(string msg)
    {
        OnStatusMessageChanged?.Invoke(msg);
    }

    private static bool TryGetScreenTapDown(out Vector2 screenPos)
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            screenPos = Touchscreen.current.primaryTouch.position.ReadValue();
            return true;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            screenPos = Mouse.current.position.ReadValue();
            return true;
        }

        screenPos = default;
        return false;
#else
        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
        {
            screenPos = Input.GetTouch(0).position;
            return true;
        }

        if (Input.GetMouseButtonDown(0))
        {
            screenPos = Input.mousePosition;
            return true;
        }

        screenPos = default;
        return false;
#endif
    }
}
