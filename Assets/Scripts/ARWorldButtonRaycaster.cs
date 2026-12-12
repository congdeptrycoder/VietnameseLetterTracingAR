using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Xử lý tương tác Raycast vào các nút ARWorldButton 3D trong không gian thực:
/// 1) Hỗ trợ chạm màn hình / click chuột trực tiếp vào nút AR 3D.
/// 2) Hỗ trợ Pinch-to-Click bằng MediaPipe Hand Tracking:
///    đưa đầu ngón trỏ (#8) vào nút AR rồi chụm ngón trỏ (#8) + ngón cái (#4) để bấm nút.
/// </summary>
public class ARWorldButtonRaycaster : MonoBehaviour
{
    [Header("Camera dùng để Raycast (mặc định ARCamera / Camera.main)")]
    public Camera targetCamera;

    [Header("Cấu hình bấm nút AR")]
    public bool allowDirectScreenTap = true;
    public float maxRaycastDistance = 10f;
    [Tooltip("Bán kính dung sai SphereCast (mét) khi trỏ ngón tay gần mép nút AR")]
    public float handSphereCastRadius = 0.014f;

    [Header("Cấu hình Pinch-to-Click (#8 ngón trỏ + #4 ngón cái)")]
    [Tooltip("Tỉ lệ khoảng cách (#8-#4)/(#9-#0) nhỏ hơn ngưỡng này sẽ kích hoạt Pinch Click")]
    [Range(0.15f, 0.65f)]
    public float pinchTriggerRatio = 0.35f;
    [Tooltip("Tỉ lệ lớn hơn ngưỡng này để mở khóa lần bấm tiếp theo (chống bấm lặp)")]
    [Range(0.25f, 0.85f)]
    public float pinchReleaseRatio = 0.48f;

    private ARWorldButton currentHandHoveredButton;
    private bool isPinchLatched;
    private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();

    public bool ConsumedTapThisFrame { get; private set; }
    public bool IsHoveringARButton => currentHandHoveredButton != null;
    public ARWorldButton CurrentHoveredButton => currentHandHoveredButton;
    public bool IsPinching => isPinchLatched;

    void Update()
    {
        ConsumedTapThisFrame = false;

        if (!allowDirectScreenTap)
            return;

        if (!TryGetScreenTapDown(out Vector2 screenPos))
            return;

        if (IsScreenPointOverUI(screenPos))
            return;

        Camera cam = ResolveCamera();
        if (cam == null)
            return;

        Ray ray = cam.ScreenPointToRay(screenPos);
        if (TryRaycastARButton(ray, false, out ARWorldButton arButton))
        {
            if (arButton.TriggerClick())
                ConsumedTapThisFrame = true;
        }
    }

    /// <summary>
    /// Gọi mỗi frame từ MediaPipeVuforiaHandTracker với vị trí ngón trỏ (#8) ở tọa độ Viewport [0..1]
    /// và tỉ lệ khoảng cách chụm giữa ngón trỏ (#8) & ngón cái (#4) đã chuẩn hóa theo kích thước bàn tay.
    /// Trả về true nếu vừa kích hoạt bấm 1 nút AR trong frame này.
    /// </summary>
    public bool UpdateHandPinchPointer(Vector2 indexTipViewport, float normalizedPinchRatio, bool isTracking)
    {
        if (!isTracking)
        {
            ClearHandPointer();
            return false;
        }

        Camera cam = ResolveCamera();
        if (cam == null)
        {
            ClearHandPointer();
            return false;
        }

        Ray ray = cam.ViewportPointToRay(new Vector3(indexTipViewport.x, indexTipViewport.y, 0f));
        TryRaycastARButton(ray, true, out ARWorldButton hitButton);

        if (hitButton != currentHandHoveredButton)
        {
            if (currentHandHoveredButton != null)
                currentHandHoveredButton.SetHoverState(false, 0f);

            currentHandHoveredButton = hitButton;
        }

        // Cập nhật trạng thái chụm tay có độ trễ (hysteresis) để tránh rung/nhảy bấm 2 lần
        bool wasPinched = isPinchLatched;
        if (!isPinchLatched && normalizedPinchRatio <= pinchTriggerRatio)
        {
            isPinchLatched = true;
        }
        else if (isPinchLatched && normalizedPinchRatio >= pinchReleaseRatio)
        {
            isPinchLatched = false;
        }

        // Độ tiến triển chụm tay [0..1] hiển thị trực quan lên thanh tiến trình của nút AR
        float pinchProgress = Mathf.InverseLerp(
            Mathf.Max(pinchReleaseRatio + 0.15f, pinchTriggerRatio + 0.1f),
            pinchTriggerRatio,
            normalizedPinchRatio);

        if (currentHandHoveredButton != null)
        {
            currentHandHoveredButton.SetHoverState(true, pinchProgress);

            // Chỉ bấm nút khi phát hiện sườn lên của hành động chụm (vừa chụm #8 + #4 trong khi đang trỏ vào nút)
            if (isPinchLatched && !wasPinched)
            {
                ARWorldButton clicked = currentHandHoveredButton;
                bool triggered = clicked.TriggerClick();
                if (triggered)
                    return true;
            }
        }

        return false;
    }

    public void ClearHandPointer()
    {
        if (currentHandHoveredButton != null)
        {
            currentHandHoveredButton.SetHoverState(false, 0f);
            currentHandHoveredButton = null;
        }
        isPinchLatched = false;
    }

    public bool IsScreenPointOverUI(Vector2 screenPos)
    {
        if (EventSystem.current == null)
            return false;

        PointerEventData pointerData = new PointerEventData(EventSystem.current)
        {
            position = screenPos
        };
        uiRaycastResults.Clear();
        EventSystem.current.RaycastAll(pointerData, uiRaycastResults);
        return uiRaycastResults.Count > 0;
    }

    private bool TryRaycastARButton(Ray ray, bool allowSphereFallback, out ARWorldButton arButton)
    {
        arButton = null;

        if (Physics.Raycast(ray, out RaycastHit hit, maxRaycastDistance))
        {
            ARWorldButton candidate = hit.collider.GetComponentInParent<ARWorldButton>();
            if (candidate != null && candidate.isActiveAndEnabled)
            {
                arButton = candidate;
                return true;
            }
        }

        if (allowSphereFallback && handSphereCastRadius > 0.001f)
        {
            if (Physics.SphereCast(ray, handSphereCastRadius, out RaycastHit sphereHit, maxRaycastDistance))
            {
                ARWorldButton candidate = sphereHit.collider.GetComponentInParent<ARWorldButton>();
                if (candidate != null && candidate.isActiveAndEnabled)
                {
                    arButton = candidate;
                    return true;
                }
            }
        }

        return false;
    }

    private Camera ResolveCamera()
    {
        if (targetCamera != null)
            return targetCamera;

        targetCamera = Camera.main;
        return targetCamera;
    }

    private static bool TryGetScreenTapDown(out Vector2 screenPos)
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current != null)
        {
            var primaryTouch = Touchscreen.current.primaryTouch;
            if (primaryTouch.press.wasPressedThisFrame)
            {
                screenPos = primaryTouch.position.ReadValue();
                return true;
            }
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
