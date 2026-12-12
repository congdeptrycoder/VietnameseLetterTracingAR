using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Mediapipe;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.HandLandmarker;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using Vuforia;
using Debug = UnityEngine.Debug;
using Color = UnityEngine.Color;
using Rect = UnityEngine.Rect;
using MpImage = Mediapipe.Image;
using MpImageFormat = Mediapipe.ImageFormat;
using UiImage = UnityEngine.UI.Image;
using VuforiaImage = Vuforia.Image;

/// <summary>
/// Nhận diện bàn tay bằng MediaPipeUnityPlugin (HandLandmarker) trực tiếp từ luồng camera của Vuforia
/// (không xung đột camera trên Android & Editor/DroidCam).
/// Hỗ trợ Pinch-to-Click: đưa đầu ngón trỏ (#8) vào nút AR 3D rồi chụm ngón trỏ (#8) + ngón cái (#4) để bấm nút,
/// đồng thời cung cấp ảnh camera gốc của Vuforia cho bước chụp & chấm điểm viết trên giấy.
/// </summary>
public class MediaPipeVuforiaHandTracker : MonoBehaviour
{
    [Header("Cấu hình model MediaPipe")]
    public string modelFileName = "hand_landmarker.task";
    public int maxHands = 1;
    [Range(0.1f, 0.95f)]
    public float minDetectionConfidence = 0.5f;
    [Range(0.1f, 0.95f)]
    public float minPresenceConfidence = 0.5f;
    [Range(0.1f, 0.95f)]
    public float minTrackingConfidence = 0.5f;

    [Header("Tối ưu hiệu năng & Làm mượt con trỏ ngón tay")]
    [Tooltip("Khoảng thời gian giữa 2 lần chạy MediaPipe (0.045s ~ 22 FPS)")]
    [Range(0.02f, 0.2f)]
    public float inferenceIntervalSeconds = 0.045f;
    [Tooltip("Giảm kích thước ảnh đầu vào MediaPipe để chạy mượt trên cả Android & PC")]
    [Range(192, 640)]
    public int maxInferenceWidth = 384;
    [Range(0.05f, 1f)]
    public float pointerSmoothing = 0.45f;
    [Tooltip("Bật nếu camera bị lật ngang (ví dụ webcam gương)")]
    public bool mirrorHorizontal = false;
    [Tooltip("Bật nếu ảnh camera bị lật dọc")]
    public bool flipVertical = false;

    [Header("Hiển thị con trỏ ngón trỏ (#8) & ngón cái (#4) trên màn hình")]
    public bool showHandCursorOverlay = true;

    public bool IsInitialized { get; private set; }
    public bool IsTrackingEnabled { get; private set; } = true;
    public bool IsHandDetected { get; private set; }
    public Vector2 IndexTipViewport { get; private set; }
    public Vector2 ThumbTipViewport { get; private set; }
    public float CurrentPinchRatio { get; private set; } = 1f;

    private ARWorldButtonRaycaster raycaster;
    private HandLandmarker handLandmarker;
    private HandLandmarkerResult reusableResult;
    private readonly Stopwatch timestampClock = new Stopwatch();
    private long lastTimestampMs = -1;
    private float nextInferenceTime;

    private PixelFormat activeVuforiaFormat = PixelFormat.UNKNOWN_FORMAT;
    private bool vuforiaFormatRegistered;
    private bool isInitializingModel;

    private NativeArray<byte> mpRgbBuffer;
    private int mpBufferWidth;
    private int mpBufferHeight;
    private bool hasSmoothedPointer;

    // UI Overlay hiển thị đầu ngón trỏ (#8) và đầu ngón cái (#4)
    private GameObject cursorOverlayRoot;
    private RectTransform indexCursorRect;
    private UiImage indexCursorImage;
    private RectTransform thumbCursorRect;
    private UiImage thumbCursorImage;

    private const int LandmarkWrist = 0;
    private const int LandmarkThumbTip = 4;
    private const int LandmarkIndexTip = 8;
    private const int LandmarkMiddleMcp = 9;

    public void Initialize(ARWorldButtonRaycaster buttonRaycaster, Canvas rootCanvas)
    {
        raycaster = buttonRaycaster;

        if (showHandCursorOverlay && rootCanvas != null)
            EnsureCursorOverlayCreated(rootCanvas);

        VuforiaApplication.Instance.OnVuforiaStarted += HandleVuforiaStarted;
        if (VuforiaApplication.Instance.IsRunning)
            HandleVuforiaStarted();

        if (!IsInitialized && !isInitializingModel)
            StartCoroutine(InitializeMediaPipeCoroutine());
    }

    public void SetTrackingEnabled(bool enabled)
    {
        IsTrackingEnabled = enabled;
        if (!enabled)
        {
            IsHandDetected = false;
            hasSmoothedPointer = false;
            SetCursorVisible(false);
            if (raycaster != null)
                raycaster.ClearHandPointer();
        }
    }

    /// <summary>
    /// Chụp frame ảnh màu đầy đủ (top-to-bottom Color32[]) từ Vuforia Camera tại thời điểm hiện tại
    /// để phục vụ chức năng chụp & chấm điểm chữ viết trên giấy ô ly.
    /// </summary>
    public bool TryCaptureVuforiaCameraPixels(out Color32[] pixelsTopToBottom, out int width, out int height)
    {
        pixelsTopToBottom = null;
        width = 0;
        height = 0;

        EnsureVuforiaFrameFormat();
        VuforiaImage vuforiaImg = GetLatestVuforiaImage();
        if (vuforiaImg == null || vuforiaImg.Pixels == null || vuforiaImg.Width <= 0 || vuforiaImg.Height <= 0)
            return false;

        width = vuforiaImg.Width;
        height = vuforiaImg.Height;
        int stride = vuforiaImg.Stride;
        byte[] src = vuforiaImg.Pixels;
        pixelsTopToBottom = new Color32[width * height];

        if (vuforiaImg.PixelFormat == PixelFormat.RGB888)
        {
            if (stride < width * 3) stride = width * 3;
            for (int y = 0; y < height; y++)
            {
                int srcRow = y * stride;
                int dstRow = y * width;
                for (int x = 0; x < width; x++)
                {
                    int s = srcRow + x * 3;
                    if (s + 2 >= src.Length) break;
                    pixelsTopToBottom[dstRow + x] = new Color32(src[s], src[s + 1], src[s + 2], 255);
                }
            }
            return true;
        }

        if (vuforiaImg.PixelFormat == PixelFormat.RGBA8888)
        {
            if (stride < width * 4) stride = width * 4;
            for (int y = 0; y < height; y++)
            {
                int srcRow = y * stride;
                int dstRow = y * width;
                for (int x = 0; x < width; x++)
                {
                    int s = srcRow + x * 4;
                    if (s + 3 >= src.Length) break;
                    pixelsTopToBottom[dstRow + x] = new Color32(src[s], src[s + 1], src[s + 2], 255);
                }
            }
            return true;
        }

        return false;
    }

    private void HandleVuforiaStarted()
    {
        vuforiaFormatRegistered = false;
        EnsureVuforiaFrameFormat();
    }

    private void EnsureVuforiaFrameFormat()
    {
        if (vuforiaFormatRegistered)
            return;

        if (VuforiaBehaviour.Instance == null || VuforiaBehaviour.Instance.CameraDevice == null)
            return;

        CameraDevice camDev = VuforiaBehaviour.Instance.CameraDevice;
        if (camDev.SetFrameFormat(PixelFormat.RGB888, true))
        {
            activeVuforiaFormat = PixelFormat.RGB888;
            vuforiaFormatRegistered = true;
            Debug.Log("[MediaPipeVuforiaHandTracker] Đã bật Vuforia Camera format RGB888.");
        }
        else if (camDev.SetFrameFormat(PixelFormat.RGBA8888, true))
        {
            activeVuforiaFormat = PixelFormat.RGBA8888;
            vuforiaFormatRegistered = true;
            Debug.Log("[MediaPipeVuforiaHandTracker] Đã bật Vuforia Camera format RGBA8888.");
        }
    }

    private IEnumerator InitializeMediaPipeCoroutine()
    {
        isInitializingModel = true;

        string modelPath = Path.Combine(Application.streamingAssetsPath, modelFileName);
        byte[] modelBytes = null;

#if UNITY_ANDROID && !UNITY_EDITOR
        using (UnityWebRequest req = UnityWebRequest.Get(modelPath))
        {
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                modelBytes = req.downloadHandler.data;
            }
            else
            {
                Debug.LogError($"[MediaPipeVuforiaHandTracker] Không đọc được model '{modelPath}' trên Android: {req.error}");
            }
        }
#else
        if (File.Exists(modelPath))
        {
            modelBytes = File.ReadAllBytes(modelPath);
        }
        else
        {
            Debug.LogError($"[MediaPipeVuforiaHandTracker] Không tìm thấy file model MediaPipe tại '{modelPath}'.");
        }
        yield return null;
#endif

        if (modelBytes == null || modelBytes.Length == 0)
        {
            isInitializingModel = false;
            yield break;
        }

        try
        {
            var baseOptions = new BaseOptions(
                delegateCase: BaseOptions.Delegate.CPU,
                modelAssetBuffer: modelBytes);

            var options = new HandLandmarkerOptions(
                baseOptions: baseOptions,
                runningMode: RunningMode.VIDEO,
                numHands: Mathf.Max(1, maxHands),
                minHandDetectionConfidence: minDetectionConfidence,
                minHandPresenceConfidence: minPresenceConfidence,
                minTrackingConfidence: minTrackingConfidence);

            handLandmarker = HandLandmarker.CreateFromOptions(options);
            reusableResult = HandLandmarkerResult.Alloc(Mathf.Max(1, maxHands));
            timestampClock.Restart();
            lastTimestampMs = -1;
            IsInitialized = true;
            Debug.Log("[MediaPipeVuforiaHandTracker] Khởi tạo MediaPipe HandLandmarker (Pinch-to-Click) thành công.");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[MediaPipeVuforiaHandTracker] Lỗi khởi tạo MediaPipe HandLandmarker: {ex.Message}\n{ex.StackTrace}");
            IsInitialized = false;
        }
        finally
        {
            isInitializingModel = false;
        }
    }

    void Update()
    {
        if (!IsInitialized || !IsTrackingEnabled || handLandmarker == null)
            return;

        if (Time.unscaledTime < nextInferenceTime)
            return;
        nextInferenceTime = Time.unscaledTime + inferenceIntervalSeconds;

        EnsureVuforiaFrameFormat();
        VuforiaImage vuforiaImg = GetLatestVuforiaImage();
        if (vuforiaImg == null || vuforiaImg.Pixels == null || vuforiaImg.Width <= 0 || vuforiaImg.Height <= 0)
            return;

        if (!FillMediaPipeRgbBuffer(vuforiaImg, out int dstW, out int dstH))
            return;

        long timestampMs = timestampClock.ElapsedMilliseconds;
        if (timestampMs <= lastTimestampMs)
            timestampMs = lastTimestampMs + 1;
        lastTimestampMs = timestampMs;

        bool detected = false;
        try
        {
            using (MpImage mpImg = new MpImage(MpImageFormat.Types.Format.Srgb, dstW, dstH, dstW * 3, mpRgbBuffer))
            {
                detected = handLandmarker.TryDetectForVideo(mpImg, timestampMs, null, ref reusableResult);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[MediaPipeVuforiaHandTracker] Lỗi nhận diện khung hình: {ex.Message}");
            return;
        }

        if (!detected || reusableResult.handLandmarks == null || reusableResult.handLandmarks.Count == 0)
        {
            IsHandDetected = false;
            hasSmoothedPointer = false;
            SetCursorVisible(false);
            if (raycaster != null)
                raycaster.ClearHandPointer();
            return;
        }

        var landmarks = reusableResult.handLandmarks[0].landmarks;
        if (landmarks == null || landmarks.Count <= LandmarkMiddleMcp)
        {
            IsHandDetected = false;
            SetCursorVisible(false);
            if (raycaster != null)
                raycaster.ClearHandPointer();
            return;
        }

        var wrist = landmarks[LandmarkWrist];
        var thumbTip = landmarks[LandmarkThumbTip];
        var indexTip = landmarks[LandmarkIndexTip];
        var middleMcp = landmarks[LandmarkMiddleMcp];

        Vector2 rawIndexVp = CameraNormalizedToViewport(indexTip.x, indexTip.y);
        Vector2 rawThumbVp = CameraNormalizedToViewport(thumbTip.x, thumbTip.y);

        if (!hasSmoothedPointer)
        {
            IndexTipViewport = rawIndexVp;
            ThumbTipViewport = rawThumbVp;
            hasSmoothedPointer = true;
        }
        else
        {
            IndexTipViewport = Vector2.Lerp(IndexTipViewport, rawIndexVp, pointerSmoothing);
            ThumbTipViewport = Vector2.Lerp(ThumbTipViewport, rawThumbVp, pointerSmoothing);
        }

        // Tính tỉ lệ khoảng cách chụm (#8 - #4) chuẩn hóa theo kích thước bàn tay (#9 - #0)
        // Nhân tỉ lệ khung hình để khoảng cách theo trục X và Y đồng nhất
        float aspect = (dstH > 0) ? ((float)dstW / dstH) : 1.777f;
        float handScale = Vector2.Distance(
            new Vector2(wrist.x * aspect, wrist.y),
            new Vector2(middleMcp.x * aspect, middleMcp.y));
        float pinchDist = Vector2.Distance(
            new Vector2(indexTip.x * aspect, indexTip.y),
            new Vector2(thumbTip.x * aspect, thumbTip.y));

        CurrentPinchRatio = pinchDist / Mathf.Max(handScale, 0.04f);
        IsHandDetected = true;

        bool clicked = false;
        if (raycaster != null)
            clicked = raycaster.UpdateHandPinchPointer(IndexTipViewport, CurrentPinchRatio, true);

        UpdateCursorOverlay(clicked);
    }

    void OnDisable()
    {
        if (mpRgbBuffer.IsCreated)
            mpRgbBuffer.Dispose();
    }

    void OnDestroy()
    {
        if (VuforiaApplication.Instance != null)
            VuforiaApplication.Instance.OnVuforiaStarted -= HandleVuforiaStarted;

        if (handLandmarker != null)
        {
            try
            {
                handLandmarker.Close();
            }
            catch
            {
                // Bỏ qua khi đóng ứng dụng
            }
            handLandmarker = null;
        }

        if (mpRgbBuffer.IsCreated)
            mpRgbBuffer.Dispose();
    }

    private VuforiaImage GetLatestVuforiaImage()
    {
        if (!vuforiaFormatRegistered || activeVuforiaFormat == PixelFormat.UNKNOWN_FORMAT)
            return null;

        if (VuforiaBehaviour.Instance == null || VuforiaBehaviour.Instance.CameraDevice == null)
            return null;

        return VuforiaBehaviour.Instance.CameraDevice.GetCameraImage(activeVuforiaFormat);
    }

    private bool FillMediaPipeRgbBuffer(VuforiaImage img, out int dstW, out int dstH)
    {
        int srcW = img.Width;
        int srcH = img.Height;
        int stride = img.Stride;
        byte[] src = img.Pixels;
        int channels = (img.PixelFormat == PixelFormat.RGBA8888) ? 4 : 3;
        if (stride < srcW * channels)
            stride = srcW * channels;

        if (srcW > maxInferenceWidth)
        {
            dstW = maxInferenceWidth;
            dstH = Mathf.Max(64, Mathf.RoundToInt((float)srcH * dstW / srcW));
        }
        else
        {
            dstW = srcW;
            dstH = srcH;
        }

        int requiredBytes = dstW * dstH * 3;
        if (!mpRgbBuffer.IsCreated || mpBufferWidth != dstW || mpBufferHeight != dstH)
        {
            if (mpRgbBuffer.IsCreated)
                mpRgbBuffer.Dispose();

            mpRgbBuffer = new NativeArray<byte>(requiredBytes, Allocator.Persistent);
            mpBufferWidth = dstW;
            mpBufferHeight = dstH;
        }

        float scaleX = (float)srcW / dstW;
        float scaleY = (float)srcH / dstH;

        for (int y = 0; y < dstH; y++)
        {
            int sy = Mathf.Clamp((int)(y * scaleY), 0, srcH - 1);
            int srcRow = sy * stride;
            int dstRow = y * dstW * 3;

            for (int x = 0; x < dstW; x++)
            {
                int sx = Mathf.Clamp((int)(x * scaleX), 0, srcW - 1);
                int sIdx = srcRow + sx * channels;
                int dIdx = dstRow + x * 3;
                if (sIdx + 2 >= src.Length)
                    continue;

                mpRgbBuffer[dIdx] = src[sIdx];
                mpRgbBuffer[dIdx + 1] = src[sIdx + 1];
                mpRgbBuffer[dIdx + 2] = src[sIdx + 2];
            }
        }

        return true;
    }

    private Vector2 CameraNormalizedToViewport(float lmX, float lmY)
    {
        float nx = mirrorHorizontal ? (1f - lmX) : lmX;
        float ny = flipVertical ? lmY : (1f - lmY); // MediaPipe y=0 ở trên -> Unity Viewport y=0 ở dưới

        // Ánh xạ đúng vào hình chữ nhật VideoBackground của Vuforia để con trỏ ngón tay khớp khít trên mọi tỉ lệ màn hình
        if (VuforiaBehaviour.Instance != null && VuforiaBehaviour.Instance.CameraDevice != null && Screen.width > 0 && Screen.height > 0)
        {
            Rect vb = VuforiaBehaviour.Instance.CameraDevice.GetVideoBackgroundRectInViewPort();
            if (vb.width > 0.01f && vb.height > 0.01f)
            {
                float vx0, vy0, vw, vh;
                if (vb.width > 2f || vb.height > 2f)
                {
                    vx0 = vb.x / Screen.width;
                    vy0 = vb.y / Screen.height;
                    vw = vb.width / Screen.width;
                    vh = vb.height / Screen.height;
                }
                else
                {
                    vx0 = vb.x;
                    vy0 = vb.y;
                    vw = vb.width;
                    vh = vb.height;
                }

                return new Vector2(
                    Mathf.Clamp01(vx0 + nx * vw),
                    Mathf.Clamp01(vy0 + ny * vh));
            }
        }

        return new Vector2(Mathf.Clamp01(nx), Mathf.Clamp01(ny));
    }

    private void EnsureCursorOverlayCreated(Canvas rootCanvas)
    {
        if (cursorOverlayRoot != null)
            return;

        cursorOverlayRoot = new GameObject("HandTrackingCursorOverlay", typeof(RectTransform));
        cursorOverlayRoot.transform.SetParent(rootCanvas.transform, false);
        RectTransform rootRt = cursorOverlayRoot.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        Sprite circleSprite = CreateCircleSprite(64);

        // Chấm nhỏ đánh dấu ngón cái (#4)
        GameObject thumbGo = new GameObject("ThumbTipDot", typeof(RectTransform), typeof(UiImage));
        thumbGo.transform.SetParent(cursorOverlayRoot.transform, false);
        thumbCursorRect = thumbGo.GetComponent<RectTransform>();
        thumbCursorRect.sizeDelta = new Vector2(22f, 22f);
        thumbCursorImage = thumbGo.GetComponent<UiImage>();
        thumbCursorImage.sprite = circleSprite;
        thumbCursorImage.color = new Color(1f, 0.84f, 0.25f, 0.85f);
        thumbCursorImage.raycastTarget = false;

        // Vòng tròn con trỏ chính tại đầu ngón trỏ (#8)
        GameObject indexGo = new GameObject("IndexTipCursor", typeof(RectTransform), typeof(UiImage));
        indexGo.transform.SetParent(cursorOverlayRoot.transform, false);
        indexCursorRect = indexGo.GetComponent<RectTransform>();
        indexCursorRect.sizeDelta = new Vector2(36f, 36f);
        indexCursorImage = indexGo.GetComponent<UiImage>();
        indexCursorImage.sprite = circleSprite;
        indexCursorImage.color = new Color(0.22f, 0.82f, 0.98f, 0.92f);
        indexCursorImage.raycastTarget = false;

        SetCursorVisible(false);
    }

    private void UpdateCursorOverlay(bool justClicked)
    {
        if (!showHandCursorOverlay || cursorOverlayRoot == null)
            return;

        SetCursorVisible(true);

        if (indexCursorRect != null)
        {
            indexCursorRect.anchorMin = IndexTipViewport;
            indexCursorRect.anchorMax = IndexTipViewport;
            indexCursorRect.anchoredPosition = Vector2.zero;
        }

        if (thumbCursorRect != null)
        {
            thumbCursorRect.anchorMin = ThumbTipViewport;
            thumbCursorRect.anchorMax = ThumbTipViewport;
            thumbCursorRect.anchoredPosition = Vector2.zero;
        }

        if (indexCursorImage != null)
        {
            bool hovering = raycaster != null && raycaster.IsHoveringARButton;
            bool pinching = raycaster != null && raycaster.IsPinching;

            if (justClicked || pinching)
            {
                indexCursorImage.color = new Color(0.133f, 0.773f, 0.369f, 0.98f); // Xanh lá khi chụm bấm
                indexCursorRect.sizeDelta = new Vector2(44f, 44f);
            }
            else if (hovering)
            {
                indexCursorImage.color = new Color(0.980f, 0.800f, 0.082f, 0.96f); // Vàng khi đưa ngón trỏ vào nút
                indexCursorRect.sizeDelta = new Vector2(40f, 40f);
            }
            else
            {
                indexCursorImage.color = new Color(0.22f, 0.82f, 0.98f, 0.88f); // Xanh dương khi di chuyển tự do
                indexCursorRect.sizeDelta = new Vector2(32f, 32f);
            }
        }
    }

    private void SetCursorVisible(bool visible)
    {
        if (cursorOverlayRoot != null)
            cursorOverlayRoot.SetActive(visible);
    }

    private static Sprite CreateCircleSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float r = size * 0.5f;
        float rOuter = r - 1f;
        float rInner = r * 0.55f;

        Color32[] cols = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float dy = y + 0.5f - r;
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d <= rOuter)
                {
                    byte a = (d >= rInner) ? (byte)255 : (byte)110;
                    cols[y * size + x] = new Color32(255, 255, 255, a);
                }
                else
                {
                    cols[y * size + x] = new Color32(255, 255, 255, 0);
                }
            }
        }

        tex.SetPixels32(cols);
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}
