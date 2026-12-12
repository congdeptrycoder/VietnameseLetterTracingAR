using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Xử lý ảnh chụp từ camera cho chức năng "Viết trên giấy ô ly" thuần C# (không cần OpenCV ngoài):
/// 1. Tính góc chụp so với mặt phẳng giấy; nếu góc < 85 độ thì dùng phép biến đổi Toán học Homography 3x3
///    (DLT + Khử Gauss) để chuyển ảnh về góc nhìn chuẩn 90 độ từ trên xuống.
/// 2. Tách vùng mặt trong tờ giấy trắng (Paper Interior Mask) để loại bỏ hoàn toàn nền bàn tối,
///    mép vở và ngón tay ở rìa ảnh.
/// 3. Chuyển sang Grayscale (có triệt tiêu đường kẻ ô ly xanh/tím nhạt) & khử bóng đổ bằng Integral Image,
///    bắt được cả nét bút chì / bút bi mảnh lẫn nét đậm.
/// 4. Lọc nhiễu, hàn liền nét mảnh và trích xuất BinaryImage đưa thẳng vào LetterGradingCore.
/// </summary>
public static class PaperHandwritingProcessor
{
    public struct PaperProcessConfig
    {
        public int RectifiedSize;
        public float MinTopDownAngleDegrees;    // 85 độ: từ 85-90 độ coi như đã thẳng góc 90 độ
        public float RelativeDarknessThreshold; // 0.065 = tối hơn nền giấy cục bộ >= 6.5% (bắt được cả bút chì mờ)
        public float MinAbsoluteContrast;       // 0.045 (~11.5 mức xám) tránh nhiễu cảm biến nhưng bắt rõ nét mảnh
        public bool SuppressBlueGridLines;
        public float GridBlueBias;              // B - R > 0.045 và sáng > 0.55 -> đường kẻ ô ly xanh nhạt
        public float GridMinLuminance;
        public float CentralCropMarginRatio;
        public bool TryQuadRectifyWhenFlatCamera;
        public bool RestrictToWhitePaperInterior;
        public int PaperEdgeErodePixels;        // Co vào trong mép tờ giấy để cắt hẳn bóng viền bàn & ngón tay

        public static PaperProcessConfig Default => new PaperProcessConfig
        {
            RectifiedSize = 384,
            MinTopDownAngleDegrees = 85f,
            RelativeDarknessThreshold = 0.065f,
            MinAbsoluteContrast = 0.045f,
            SuppressBlueGridLines = true,
            GridBlueBias = 0.045f,
            GridMinLuminance = 0.55f,
            CentralCropMarginRatio = 0.08f,
            TryQuadRectifyWhenFlatCamera = false, // Tránh cắt nhầm khi mép vở chỉ hiện 1 góc
            RestrictToWhitePaperInterior = true,
            PaperEdgeErodePixels = 12
        };
    }

    public class PaperProcessOutput
    {
        public bool Success;
        public string ErrorMessage;

        public float MeasuredDownAngleDegrees;
        public bool WasPerspectiveRectified;
        public string RectificationMethod;

        public int OutputWidth;
        public int OutputHeight;
        public Color32[] RectifiedColorTopToBottom;
        public byte[] GrayscaleTopToBottom;
        public LetterGradingCore.BinaryImage ExtractedInkMask;
    }

    /// <summary>
    /// Tính góc chụp từ trên xuống (độ, trong [0..90]):
    /// 90° = camera chĩa thẳng vuông góc từ trên xuống mặt phẳng bàn;
    /// 0° = camera nhìn song song với mặt bàn.
    /// </summary>
    public static float ComputeCameraDownAngleDegrees(Camera arCamera, Vector3 tableNormal)
    {
        if (arCamera == null)
            return 90f;

        Vector3 n = tableNormal.sqrMagnitude > 1e-6f ? tableNormal.normalized : Vector3.up;
        float dotDown = Mathf.Clamp(Vector3.Dot(arCamera.transform.forward.normalized, -n), -1f, 1f);
        float angleFromVertical = Mathf.Acos(Mathf.Abs(dotDown)) * Mathf.Rad2Deg;
        return Mathf.Clamp(90f - angleFromVertical, 0f, 90f);
    }

    /// <summary>
    /// Chạy toàn bộ pipeline cho ảnh chụp từ camera giấy ô ly:
    /// Chuyển góc 90° (nếu góc < 85°) -> Tách vùng giấy trắng -> Grayscale (lọc ô ly) -> Adaptive Threshold -> Làm sạch nét.
    /// </summary>
    public static PaperProcessOutput ProcessCapturedPaperImage(
        Color32[] srcPixelsTopToBottom,
        int srcWidth,
        int srcHeight,
        Camera arCamera,
        bool hasTablePlane,
        Vector3 tablePoint,
        Vector3 tableNormal,
        Rect videoBackgroundNormViewport,
        PaperProcessConfig config)
    {
        PaperProcessOutput output = new PaperProcessOutput();

        if (srcPixelsTopToBottom == null || srcWidth <= 0 || srcHeight <= 0 || srcPixelsTopToBottom.Length != srcWidth * srcHeight)
        {
            output.Success = false;
            output.ErrorMessage = "Không thu được khung hình hợp lệ từ camera.";
            return output;
        }

        int outSize = Mathf.Clamp(config.RectifiedSize, 128, 640);
        output.OutputWidth = outSize;
        output.OutputHeight = outSize;

        Vector3 n = (hasTablePlane && tableNormal.sqrMagnitude > 1e-6f) ? tableNormal.normalized : Vector3.up;
        float downAngle = ComputeCameraDownAngleDegrees(arCamera, n);
        output.MeasuredDownAngleDegrees = downAngle;

        Color32[] rectified = null;
        bool didRectify = false;
        string method = "DirectTopDown";

        // 1. Nếu góc chụp KHÔNG nằm trong [85°..90°], thực hiện nắn phối cảnh toán học Homography 3x3 về 90°
        if (arCamera != null && downAngle < config.MinTopDownAngleDegrees && downAngle >= 15f)
        {
            if (TryRectifyUsingCameraPlaneHomography(
                srcPixelsTopToBottom, srcWidth, srcHeight,
                arCamera, hasTablePlane, tablePoint, n,
                videoBackgroundNormViewport, outSize,
                out rectified))
            {
                didRectify = true;
                method = $"CameraPlaneHomography3x3 ({downAngle:F1}deg->90deg)";
            }
        }

        // 2. Dự phòng nắn tứ giác giấy nếu được bật
        if (rectified == null && config.TryQuadRectifyWhenFlatCamera)
        {
            if (TryDetectSlantedPaperQuad(srcPixelsTopToBottom, srcWidth, srcHeight, out Vector2[] srcQuad))
            {
                rectified = WarpQuadToSquareHomography(srcPixelsTopToBottom, srcWidth, srcHeight, srcQuad, outSize);
                didRectify = true;
                method = "PaperQuadHomography3x3 (AutoQuad->90deg)";
            }
        }

        // 3. Nếu ảnh đã nằm trong góc 85°–90°: cắt vuông trung tâm giữ nguyên tỉ lệ
        if (rectified == null)
        {
            rectified = CenterSquareCropAndResize(srcPixelsTopToBottom, srcWidth, srcHeight, outSize, config.CentralCropMarginRatio);
            didRectify = false;
            method = downAngle >= config.MinTopDownAngleDegrees
                ? $"AlreadyTopDown ({downAngle:F1}deg)"
                : "CenterCropFallback";
        }

        output.WasPerspectiveRectified = didRectify;
        output.RectificationMethod = method;
        output.RectifiedColorTopToBottom = rectified;

        // 4. Tách vùng mặt trong tờ giấy trắng để loại bỏ hoàn toàn nền bàn tối, viền vở và ngón tay ở mép ảnh
        byte[] paperInteriorMask = config.RestrictToWhitePaperInterior
            ? BuildWhitePaperInteriorMask(rectified, outSize, outSize, config.PaperEdgeErodePixels)
            : null;

        // 5. Chuyển về dạng Grayscale (đồng thời giảm cường độ đường kẻ ô ly xanh/tím nhạt)
        byte[] gray = ConvertToPaperGrayscale(rectified, outSize, outSize, config);
        output.GrayscaleTopToBottom = gray;

        // 6. Phân ngưỡng thích nghi cục bộ (chỉ tính nền trung bình từ các pixel thuộc tờ giấy!)
        LetterGradingCore.BinaryImage rawInk = AdaptiveExtractDarkInk(gray, paperInteriorMask, outSize, outSize, config);

        // 7. Loại bỏ đường kẻ ô ly thẳng dài mảnh, nhiễu chấm nhỏ & làm dày nhẹ nét mảnh để Skeletonize mượt
        LetterGradingCore.BinaryImage cleanedInk = CleanPaperInkMask(rawInk);
        output.ExtractedInkMask = cleanedInk;

        if (cleanedInk.CountForeground() < 25)
        {
            output.Success = false;
            output.ErrorMessage = "Không tìm thấy nét chữ rõ ràng trên giấy. Hãy đưa chữ viết vào giữa khung hình và đủ sáng hơn!";
            return output;
        }

        output.Success = true;
        return output;
    }

    /// <summary>
    /// Xây dựng mask vùng mặt trong tờ giấy trắng:
    /// 1) Chọn các pixel sáng, độ bão hòa màu thấp (loại nền bàn tối và da ngón tay màu cam/hồng).
    /// 2) Giữ thành phần liên thông lớn nhất (chính là trang vở).
    /// 3) Lấp đầy toàn bộ lỗ bên trong (để giữ nguyên chữ viết đậm nằm trên trang giấy).
    /// 4) Co viền vào trong erodePixels (cắt sạch bóng mép giấy, cạnh bàn và ngón tay bám rìa vở).
    /// </summary>
    public static byte[] BuildWhitePaperInteriorMask(Color32[] colorImg, int w, int h, int erodePixels)
    {
        int total = w * h;
        int[] hist = new int[256];
        byte[] lum = new byte[total];
        byte[] chroma = new byte[total];

        for (int i = 0; i < total; i++)
        {
            Color32 c = colorImg[i];
            byte l = (byte)Mathf.Clamp(Mathf.RoundToInt(0.299f * c.r + 0.587f * c.g + 0.114f * c.b), 0, 255);
            byte maxC = c.r > c.g ? (c.r > c.b ? c.r : c.b) : (c.g > c.b ? c.g : c.b);
            byte minC = c.r < c.g ? (c.r < c.b ? c.r : c.b) : (c.g < c.b ? c.g : c.b);
            lum[i] = l;
            chroma[i] = (byte)(maxC - minC);
            hist[l]++;
        }

        // Tìm mức sáng phân vị 80% (đại diện cho độ sáng giấy trắng trong điều kiện ánh sáng hiện tại)
        int targetCount = Mathf.RoundToInt(total * 0.80f);
        int accum = 0;
        int p80 = 220;
        for (int b = 0; b < 256; b++)
        {
            accum += hist[b];
            if (accum >= targetCount)
            {
                p80 = b;
                break;
            }
        }

        int paperLumThreshold = Mathf.Clamp(p80 - 52, 130, 215);
        byte[] rawPaper = new byte[total];
        int rawPaperCount = 0;

        for (int i = 0; i < total; i++)
        {
            Color32 c = colorImg[i];
            // Loại tông da ngón tay (R trội hơn B rõ rệt) và vùng màu sặc sỡ
            bool isSkinLike = (c.r - c.b) > 22 && c.r > c.g && lum[i] < 235;
            if (lum[i] >= paperLumThreshold && chroma[i] <= 46 && !isSkinLike)
            {
                rawPaper[i] = 1;
                rawPaperCount++;
            }
        }

        // Nếu không tách rõ được vùng giấy trắng (ví dụ ảnh thiếu sáng quá nặng), bỏ qua mask để tránh xóa hết
        if (rawPaperCount < total * 0.15f)
            return null;

        // Giữ lại vùng liên thông lớn nhất (tờ giấy vở)
        byte[] largestPaper = KeepLargestConnectedComponent(rawPaper, w, h);

        // Lấp các lỗ hổng bên trong tờ giấy (nét chữ viết tay trên giấy sẽ nằm trọn bên trong vùng paper)
        byte[] filledPaper = FillInteriorHoles(largestPaper, w, h);

        // Co vào trong một biên an toàn để cắt hoàn toàn mép vở, nền bàn đen và ngón tay chạm rìa giấy
        int margin = Mathf.Clamp(erodePixels, 4, Mathf.Min(w, h) / 10);
        byte[] erodedPaper = ErodeSquareFast(filledPaper, w, h, margin);

        int kept = 0;
        for (int i = 0; i < total; i++)
            if (erodedPaper[i] != 0) kept++;

        return kept >= total * 0.10f ? erodedPaper : filledPaper;
    }

    private static byte[] KeepLargestConnectedComponent(byte[] mask, int w, int h)
    {
        int total = w * h;
        bool[] visited = new bool[total];
        Queue<int> queue = new Queue<int>();
        List<int> bestComp = null;
        List<int> curComp = new List<int>();

        for (int i = 0; i < total; i++)
        {
            if (mask[i] == 0 || visited[i]) continue;

            curComp.Clear();
            visited[i] = true;
            queue.Enqueue(i);

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                curComp.Add(cur);
                int cx = cur % w;
                int cy = cur / w;

                if (cx > 0 && mask[cur - 1] != 0 && !visited[cur - 1]) { visited[cur - 1] = true; queue.Enqueue(cur - 1); }
                if (cx < w - 1 && mask[cur + 1] != 0 && !visited[cur + 1]) { visited[cur + 1] = true; queue.Enqueue(cur + 1); }
                if (cy > 0 && mask[cur - w] != 0 && !visited[cur - w]) { visited[cur - w] = true; queue.Enqueue(cur - w); }
                if (cy < h - 1 && mask[cur + w] != 0 && !visited[cur + w]) { visited[cur + w] = true; queue.Enqueue(cur + w); }
            }

            if (bestComp == null || curComp.Count > bestComp.Count)
                bestComp = new List<int>(curComp);
        }

        byte[] result = new byte[total];
        if (bestComp != null)
        {
            for (int k = 0; k < bestComp.Count; k++)
                result[bestComp[k]] = 1;
        }
        return result;
    }

    private static byte[] FillInteriorHoles(byte[] mask, int w, int h)
    {
        int total = w * h;
        byte[] outside = new byte[total];
        Queue<int> queue = new Queue<int>();

        // Bắt đầu flood-fill các pixel nền (=0) từ 4 cạnh viền ảnh
        for (int x = 0; x < w; x++)
        {
            int top = x;
            int bot = (h - 1) * w + x;
            if (mask[top] == 0 && outside[top] == 0) { outside[top] = 1; queue.Enqueue(top); }
            if (mask[bot] == 0 && outside[bot] == 0) { outside[bot] = 1; queue.Enqueue(bot); }
        }
        for (int y = 1; y < h - 1; y++)
        {
            int lt = y * w;
            int rt = y * w + (w - 1);
            if (mask[lt] == 0 && outside[lt] == 0) { outside[lt] = 1; queue.Enqueue(lt); }
            if (mask[rt] == 0 && outside[rt] == 0) { outside[rt] = 1; queue.Enqueue(rt); }
        }

        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            int cx = cur % w;
            int cy = cur / w;

            if (cx > 0 && mask[cur - 1] == 0 && outside[cur - 1] == 0) { outside[cur - 1] = 1; queue.Enqueue(cur - 1); }
            if (cx < w - 1 && mask[cur + 1] == 0 && outside[cur + 1] == 0) { outside[cur + 1] = 1; queue.Enqueue(cur + 1); }
            if (cy > 0 && mask[cur - w] == 0 && outside[cur - w] == 0) { outside[cur - w] = 1; queue.Enqueue(cur - w); }
            if (cy < h - 1 && mask[cur + w] == 0 && outside[cur + w] == 0) { outside[cur + w] = 1; queue.Enqueue(cur + w); }
        }

        byte[] filled = new byte[total];
        for (int i = 0; i < total; i++)
            filled[i] = (outside[i] == 0) ? (byte)1 : (byte)0;

        return filled;
    }

    private static byte[] ErodeSquareFast(byte[] mask, int w, int h, int radius)
    {
        // Dùng Summed-Area Table để erode hình vuông bán kính radius trong O(W*H)
        int stride = w + 1;
        int[] integral = new int[(w + 1) * (h + 1)];

        for (int y = 0; y < h; y++)
        {
            int rowSum = 0;
            int srcRow = y * w;
            int intRow = (y + 1) * stride;
            int prevRow = y * stride;
            for (int x = 0; x < w; x++)
            {
                rowSum += mask[srcRow + x];
                integral[intRow + x + 1] = integral[prevRow + x + 1] + rowSum;
            }
        }

        byte[] dst = new byte[w * h];
        for (int y = 0; y < h; y++)
        {
            int y0 = Mathf.Max(0, y - radius);
            int y1 = Mathf.Min(h - 1, y + radius);
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int x0 = Mathf.Max(0, x - radius);
                int x1 = Mathf.Min(w - 1, x + radius);
                int expectedArea = (x1 - x0 + 1) * (y1 - y0 + 1);
                int sum = integral[(y1 + 1) * stride + (x1 + 1)]
                        - integral[y0 * stride + (x1 + 1)]
                        - integral[(y1 + 1) * stride + x0]
                        + integral[y0 * stride + x0];

                if (sum == expectedArea)
                    dst[row + x] = 1;
            }
        }

        return dst;
    }

    /// <summary>
    /// Toán học Homography 3D->2D: chiếu hình vuông vật lý trên mặt phẳng bàn qua ARCamera để thu tứ giác ảnh nguồn,
    /// giải ma trận Homography 3x3 (DLT) và biến đổi ảnh về góc nhìn vuông góc 90° từ trên xuống.
    /// </summary>
    private static bool TryRectifyUsingCameraPlaneHomography(
        Color32[] src,
        int srcW,
        int srcH,
        Camera cam,
        bool hasTablePlane,
        Vector3 tablePoint,
        Vector3 tableNormal,
        Rect vbNormViewport,
        int outSize,
        out Color32[] rectified)
    {
        rectified = null;

        Vector3 camPos = cam.transform.position;
        Vector3 camFwd = cam.transform.forward.normalized;

        float denom = Vector3.Dot(camFwd, tableNormal);
        if (Mathf.Abs(denom) < 0.15f)
            return false;

        Vector3 planeOrigin = hasTablePlane ? tablePoint : (camPos + camFwd * 0.42f);
        float tHit = Vector3.Dot(planeOrigin - camPos, tableNormal) / denom;
        if (tHit <= 0.08f || tHit > 3.0f)
            tHit = 0.42f;

        Vector3 centerOnTable = camPos + camFwd * tHit;

        Vector3 vAxis = Vector3.ProjectOnPlane(camFwd, tableNormal);
        if (vAxis.sqrMagnitude < 1e-5f)
            vAxis = Vector3.ProjectOnPlane(cam.transform.up, tableNormal);
        if (vAxis.sqrMagnitude < 1e-5f)
            return false;
        vAxis.Normalize();

        Vector3 uAxis = Vector3.Cross(tableNormal, vAxis).normalized;

        float halfVerticalMeters = tHit * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfPatch = Mathf.Clamp(halfVerticalMeters * 0.62f, 0.06f, 0.22f);

        Vector3[] worldCorners = new Vector3[4]
        {
            centerOnTable - uAxis * halfPatch + vAxis * halfPatch,
            centerOnTable + uAxis * halfPatch + vAxis * halfPatch,
            centerOnTable + uAxis * halfPatch - vAxis * halfPatch,
            centerOnTable - uAxis * halfPatch - vAxis * halfPatch
        };

        Vector2[] srcQuad = new Vector2[4];
        for (int i = 0; i < 4; i++)
        {
            Vector3 vp = cam.WorldToViewportPoint(worldCorners[i]);
            if (vp.z <= 0.02f)
                return false;

            float camNormX = (vbNormViewport.width > 0.01f) ? (vp.x - vbNormViewport.x) / vbNormViewport.width : vp.x;
            float camNormYBottom = (vbNormViewport.height > 0.01f) ? (vp.y - vbNormViewport.y) / vbNormViewport.height : vp.y;

            float px = camNormX * (srcW - 1f);
            float py = (1f - camNormYBottom) * (srcH - 1f);

            if (px < -srcW * 0.35f || px > srcW * 1.35f || py < -srcH * 0.35f || py > srcH * 1.35f)
                return false;

            srcQuad[i] = new Vector2(px, py);
        }

        rectified = WarpQuadToSquareHomography(src, srcW, srcH, srcQuad, outSize);
        return rectified != null;
    }

    private static bool TryDetectSlantedPaperQuad(Color32[] src, int w, int h, out Vector2[] quadTopLeftCW)
    {
        quadTopLeftCW = null;

        int sw = 160;
        int sh = Mathf.Max(90, Mathf.RoundToInt((float)h * sw / w));
        float[] lum = new float[sw * sh];
        float sumLum = 0f;

        for (int y = 0; y < sh; y++)
        {
            int sy = Mathf.Clamp((y * h) / sh, 0, h - 1);
            int srcRow = sy * w;
            int dstRow = y * sw;
            for (int x = 0; x < sw; x++)
            {
                int sx = Mathf.Clamp((x * w) / sw, 0, w - 1);
                Color32 c = src[srcRow + sx];
                float l = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                lum[dstRow + x] = l;
                sumLum += l;
            }
        }

        float meanLum = sumLum / lum.Length;
        float brightThreshold = Mathf.Clamp(meanLum + 0.08f, 0.52f, 0.78f);

        int brightCount = 0;
        float minSum = float.MaxValue, maxSum = float.MinValue;
        float minDiff = float.MaxValue, maxDiff = float.MinValue;
        Vector2 tl = default, tr = default, br = default, bl = default;

        for (int y = 2; y < sh - 2; y++)
        {
            int row = y * sw;
            for (int x = 2; x < sw - 2; x++)
            {
                if (lum[row + x] < brightThreshold)
                    continue;

                brightCount++;
                float s = x + y;
                float d = x - y;

                if (s < minSum) { minSum = s; tl = new Vector2(x, y); }
                if (s > maxSum) { maxSum = s; br = new Vector2(x, y); }
                if (d > maxDiff) { maxDiff = d; tr = new Vector2(x, y); }
                if (d < minDiff) { minDiff = d; bl = new Vector2(x, y); }
            }
        }

        float coverage = (float)brightCount / (sw * sh);
        if (coverage < 0.18f || coverage > 0.88f)
            return false;

        float topW = Vector2.Distance(tl, tr);
        float botW = Vector2.Distance(bl, br);
        float leftH = Vector2.Distance(tl, bl);
        float rightH = Vector2.Distance(tr, br);

        if (Mathf.Min(topW, botW) < sw * 0.25f || Mathf.Min(leftH, rightH) < sh * 0.25f)
            return false;

        float widthSkew = Mathf.Abs(topW - botW) / Mathf.Max(topW, botW);
        float heightSkew = Mathf.Abs(leftH - rightH) / Mathf.Max(leftH, rightH);
        if (widthSkew < 0.08f && heightSkew < 0.08f)
            return false;

        float sxScale = (float)(w - 1) / (sw - 1);
        float syScale = (float)(h - 1) / (sh - 1);

        Vector2 center = (tl + tr + br + bl) * 0.25f;
        quadTopLeftCW = new Vector2[4]
        {
            ScalePoint(Vector2.Lerp(tl, center, 0.04f), sxScale, syScale),
            ScalePoint(Vector2.Lerp(tr, center, 0.04f), sxScale, syScale),
            ScalePoint(Vector2.Lerp(br, center, 0.04f), sxScale, syScale),
            ScalePoint(Vector2.Lerp(bl, center, 0.04f), sxScale, syScale)
        };

        return true;
    }

    private static Vector2 ScalePoint(Vector2 p, float sx, float sy)
    {
        return new Vector2(p.x * sx, p.y * sy);
    }

    public static Color32[] WarpQuadToSquareHomography(
        Color32[] src,
        int srcW,
        int srcH,
        Vector2[] srcQuadTopLeftCW,
        int outSize)
    {
        Vector2[] dstQuad = new Vector2[4]
        {
            new Vector2(0f, 0f),
            new Vector2(outSize - 1f, 0f),
            new Vector2(outSize - 1f, outSize - 1f),
            new Vector2(0f, outSize - 1f)
        };

        if (!TrySolveHomography3x3(dstQuad, srcQuadTopLeftCW, out double[] H))
            return null;

        Color32[] dst = new Color32[outSize * outSize];
        Color32 paperFallback = new Color32(235, 235, 235, 255);

        for (int y = 0; y < outSize; y++)
        {
            int dstRow = y * outSize;
            for (int x = 0; x < outSize; x++)
            {
                double denom = H[6] * x + H[7] * y + H[8];
                if (Math.Abs(denom) < 1e-9)
                {
                    dst[dstRow + x] = paperFallback;
                    continue;
                }

                float sx = (float)((H[0] * x + H[1] * y + H[2]) / denom);
                float sy = (float)((H[3] * x + H[4] * y + H[5]) / denom);

                if (sx < 0f || sx > srcW - 1f || sy < 0f || sy > srcH - 1f)
                {
                    dst[dstRow + x] = paperFallback;
                    continue;
                }

                dst[dstRow + x] = SampleBilinear(src, srcW, srcH, sx, sy);
            }
        }

        return dst;
    }

    public static bool TrySolveHomography3x3(Vector2[] p, Vector2[] q, out double[] h)
    {
        h = null;
        if (p == null || q == null || p.Length != 4 || q.Length != 4)
            return false;

        double[,] a = new double[8, 9];
        for (int i = 0; i < 4; i++)
        {
            double x = p[i].x;
            double y = p[i].y;
            double u = q[i].x;
            double v = q[i].y;

            int r0 = i * 2;
            a[r0, 0] = x; a[r0, 1] = y; a[r0, 2] = 1;
            a[r0, 3] = 0; a[r0, 4] = 0; a[r0, 5] = 0;
            a[r0, 6] = -u * x; a[r0, 7] = -u * y; a[r0, 8] = u;

            int r1 = r0 + 1;
            a[r1, 0] = 0; a[r1, 1] = 0; a[r1, 2] = 0;
            a[r1, 3] = x; a[r1, 4] = y; a[r1, 5] = 1;
            a[r1, 6] = -v * x; a[r1, 7] = -v * y; a[r1, 8] = v;
        }

        for (int col = 0; col < 8; col++)
        {
            int pivotRow = col;
            double maxVal = Math.Abs(a[col, col]);
            for (int r = col + 1; r < 8; r++)
            {
                double val = Math.Abs(a[r, col]);
                if (val > maxVal)
                {
                    maxVal = val;
                    pivotRow = r;
                }
            }

            if (maxVal < 1e-10)
                return false;

            if (pivotRow != col)
            {
                for (int c = col; c < 9; c++)
                {
                    double tmp = a[col, c];
                    a[col, c] = a[pivotRow, c];
                    a[pivotRow, c] = tmp;
                }
            }

            double diag = a[col, col];
            for (int c = col; c < 9; c++)
                a[col, c] /= diag;

            for (int r = 0; r < 8; r++)
            {
                if (r == col) continue;
                double factor = a[r, col];
                if (Math.Abs(factor) < 1e-12) continue;
                for (int c = col; c < 9; c++)
                    a[r, c] -= factor * a[col, c];
            }
        }

        h = new double[9];
        for (int i = 0; i < 8; i++)
            h[i] = a[i, 8];
        h[8] = 1.0;
        return true;
    }

    private static Color32[] CenterSquareCropAndResize(Color32[] src, int srcW, int srcH, int outSize, float marginRatio)
    {
        float minDim = Mathf.Min(srcW, srcH);
        float cropSize = minDim * Mathf.Clamp(1f - 2f * marginRatio, 0.5f, 1f);
        float startX = (srcW - cropSize) * 0.5f;
        float startY = (srcH - cropSize) * 0.5f;

        Color32[] dst = new Color32[outSize * outSize];
        float step = cropSize / Mathf.Max(1, outSize - 1);

        for (int y = 0; y < outSize; y++)
        {
            float sy = startY + y * step;
            int dstRow = y * outSize;
            for (int x = 0; x < outSize; x++)
            {
                float sx = startX + x * step;
                dst[dstRow + x] = SampleBilinear(src, srcW, srcH, sx, sy);
            }
        }

        return dst;
    }

    private static Color32 SampleBilinear(Color32[] src, int w, int h, float sx, float sy)
    {
        int x0 = Mathf.Clamp(Mathf.FloorToInt(sx), 0, w - 1);
        int y0 = Mathf.Clamp(Mathf.FloorToInt(sy), 0, h - 1);
        int x1 = Mathf.Clamp(x0 + 1, 0, w - 1);
        int y1 = Mathf.Clamp(y0 + 1, 0, h - 1);

        float fx = sx - x0;
        float fy = sy - y0;

        Color32 c00 = src[y0 * w + x0];
        Color32 c10 = src[y0 * w + x1];
        Color32 c01 = src[y1 * w + x0];
        Color32 c11 = src[y1 * w + x1];

        float r = (c00.r * (1f - fx) + c10.r * fx) * (1f - fy) + (c01.r * (1f - fx) + c11.r * fx) * fy;
        float g = (c00.g * (1f - fx) + c10.g * fx) * (1f - fy) + (c01.g * (1f - fx) + c11.g * fx) * fy;
        float b = (c00.b * (1f - fx) + c10.b * fx) * (1f - fy) + (c01.b * (1f - fx) + c11.b * fx) * fy;

        return new Color32(
            (byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255),
            255);
    }

    private static byte[] ConvertToPaperGrayscale(Color32[] colorImg, int w, int h, PaperProcessConfig config)
    {
        byte[] gray = new byte[w * h];

        for (int i = 0; i < colorImg.Length; i++)
        {
            Color32 c = colorImg[i];
            float r = c.r / 255f;
            float g = c.g / 255f;
            float b = c.b / 255f;

            float lum = 0.299f * r + 0.587f * g + 0.114f * b;

            if (config.SuppressBlueGridLines)
            {
                float blueExcess = b - r;
                if (blueExcess > config.GridBlueBias && lum >= config.GridMinLuminance)
                {
                    float suppressed = Mathf.Max(lum, b * 0.97f);
                    lum = Mathf.Lerp(lum, suppressed, 0.85f);
                }
            }

            gray[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(lum * 255f), 0, 255);
        }

        return gray;
    }

    /// <summary>
    /// Phân ngưỡng thích nghi cục bộ (Integral Image có trọng số theo paperInteriorMask)
    /// giúp nền trung bình cục bộ chỉ tính trên vùng giấy trắng, bắt nhạy cả nét bút chì mỏng lẫn bút bi đậm.
    /// </summary>
    private static LetterGradingCore.BinaryImage AdaptiveExtractDarkInk(
        byte[] gray,
        byte[] paperMask,
        int w,
        int h,
        PaperProcessConfig config)
    {
        int stride = w + 1;
        long[] valIntegral = new long[(w + 1) * (h + 1)];
        int[] cntIntegral = new int[(w + 1) * (h + 1)];

        for (int y = 0; y < h; y++)
        {
            long rowVal = 0;
            int rowCnt = 0;
            int srcRow = y * w;
            int intRow = (y + 1) * stride;
            int prevRow = y * stride;

            for (int x = 0; x < w; x++)
            {
                int idx = srcRow + x;
                bool valid = (paperMask == null) || (paperMask[idx] != 0);
                if (valid)
                {
                    rowVal += gray[idx];
                    rowCnt++;
                }
                valIntegral[intRow + x + 1] = valIntegral[prevRow + x + 1] + rowVal;
                cntIntegral[intRow + x + 1] = cntIntegral[prevRow + x + 1] + rowCnt;
            }
        }

        int halfWin = Mathf.Clamp(w / 14, 10, 30);
        float relFactor = 1f - Mathf.Clamp(config.RelativeDarknessThreshold, 0.03f, 0.45f);
        float minAbsDrop = Mathf.Clamp(config.MinAbsoluteContrast, 0.02f, 0.35f) * 255f;

        LetterGradingCore.BinaryImage mask = new LetterGradingCore.BinaryImage(w, h);
        int border = Mathf.Max(4, Mathf.RoundToInt(w * 0.03f));

        for (int y = border; y < h - border; y++)
        {
            int y0 = Mathf.Max(0, y - halfWin);
            int y1 = Mathf.Min(h - 1, y + halfWin);
            int row = y * w;

            for (int x = border; x < w - border; x++)
            {
                int idx = row + x;
                if (paperMask != null && paperMask[idx] == 0)
                    continue;

                int x0 = Mathf.Max(0, x - halfWin);
                int x1 = Mathf.Min(w - 1, x + halfWin);

                int count = cntIntegral[(y1 + 1) * stride + (x1 + 1)]
                          - cntIntegral[y0 * stride + (x1 + 1)]
                          - cntIntegral[(y1 + 1) * stride + x0]
                          + cntIntegral[y0 * stride + x0];

                if (count < 16)
                    continue;

                long sum = valIntegral[(y1 + 1) * stride + (x1 + 1)]
                         - valIntegral[y0 * stride + (x1 + 1)]
                         - valIntegral[(y1 + 1) * stride + x0]
                         + valIntegral[y0 * stride + x0];

                float localMean = (float)sum / count;
                float val = gray[idx];

                if (val < localMean * relFactor && (localMean - val) >= minAbsDrop)
                {
                    mask.Data[idx] = 1;
                }
            }
        }

        return mask;
    }

    /// <summary>
    /// Làm sạch mask nét chữ từ giấy ô ly:
    /// 1) Triệt tiêu đường kẻ thẳng rất dài mảnh còn sót (nếu có).
    /// 2) Hàn liền các khe đứt 1-2px TRƯỚC khi lọc nhiễu nhỏ (để không xóa nhầm nét bút chì mỏng).
    /// 3) Loại bỏ đốm nhiễu nhỏ & khối đặc quá lớn.
    /// 4) Làm dày nhẹ nét (R=2) để Skeletonization (Zhang-Suen) giữ trọn vẹn dáng chữ.
    /// </summary>
    private static LetterGradingCore.BinaryImage CleanPaperInkMask(LetterGradingCore.BinaryImage src)
    {
        int w = src.Width;
        int h = src.Height;
        LetterGradingCore.BinaryImage dst = new LetterGradingCore.BinaryImage(w, h);
        Array.Copy(src.Data, dst.Data, src.Data.Length);

        int longLineThreshold = Mathf.RoundToInt(w * 0.55f);

        // Khử đường kẻ ngang rất dài mảnh
        for (int y = 1; y < h - 1; y++)
        {
            int row = y * w;
            int run = 0;
            for (int x = 0; x <= w; x++)
            {
                bool fg = x < w && dst.Data[row + x] != 0;
                if (fg) run++;
                else
                {
                    if (run >= longLineThreshold)
                    {
                        for (int kx = x - run; kx < x; kx++)
                        {
                            bool up = dst.Data[(y - 1) * w + kx] != 0;
                            bool dn = dst.Data[(y + 1) * w + kx] != 0;
                            if (!(up && dn)) dst.Data[row + kx] = 0;
                        }
                    }
                    run = 0;
                }
            }
        }

        // Khử đường kẻ dọc rất dài mảnh
        for (int x = 1; x < w - 1; x++)
        {
            int run = 0;
            for (int y = 0; y <= h; y++)
            {
                bool fg = y < h && dst.Data[y * w + x] != 0;
                if (fg) run++;
                else
                {
                    if (run >= longLineThreshold)
                    {
                        for (int ky = y - run; ky < y; ky++)
                        {
                            bool lt = dst.Data[ky * w + (x - 1)] != 0;
                            bool rt = dst.Data[ky * w + (x + 1)] != 0;
                            if (!(lt && rt)) dst.Data[ky * w + x] = 0;
                        }
                    }
                    run = 0;
                }
            }
        }

        // Loại bỏ hạt nhiễu rời rạc cực nhỏ (1-4 pixel) trước khi giãn nở hàn nét
        dst = FilterComponentsBySize(dst, minPixels: 5, maxSolidPixels: Mathf.RoundToInt(w * h * 0.22f));

        // Hàn liền & làm dày nhẹ nét mảnh (bút chì / bút bi nét nhỏ) để giữ nguyên vòng kín chữ 'a'
        LetterGradingCore.BinaryImage thickened = LetterGradingCore.DilateCircular(dst, 2);

        // Lọc các cụm nhiễu nhỏ còn sót lại sau khi đã hàn liền nét chữ chính
        int minClusterPixels = Mathf.Max(28, Mathf.RoundToInt(w * h * 0.0004f));
        return FilterComponentsBySize(thickened, minClusterPixels, Mathf.RoundToInt(w * h * 0.28f));
    }

    private static LetterGradingCore.BinaryImage FilterComponentsBySize(LetterGradingCore.BinaryImage img, int minPixels, int maxSolidPixels)
    {
        int w = img.Width;
        int h = img.Height;
        bool[] visited = new bool[w * h];
        LetterGradingCore.BinaryImage dst = new LetterGradingCore.BinaryImage(w, h);
        Queue<int> queue = new Queue<int>();
        List<int> compPixels = new List<int>();

        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int idx = row + x;
                if (img.Data[idx] == 0 || visited[idx])
                    continue;

                compPixels.Clear();
                visited[idx] = true;
                queue.Enqueue(idx);

                int minX = x, maxX = x, minY = y, maxY = y;

                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    compPixels.Add(cur);
                    int cx = cur % w;
                    int cy = cur / w;
                    if (cx < minX) minX = cx;
                    if (cx > maxX) maxX = cx;
                    if (cy < minY) minY = cy;
                    if (cy > maxY) maxY = cy;

                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int ny = cy + dy;
                        if (ny < 0 || ny >= h) continue;
                        int nRow = ny * w;
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dy == 0) continue;
                            int nx = cx + dx;
                            if (nx < 0 || nx >= w) continue;
                            int nIdx = nRow + nx;
                            if (img.Data[nIdx] != 0 && !visited[nIdx])
                            {
                                visited[nIdx] = true;
                                queue.Enqueue(nIdx);
                            }
                        }
                    }
                }

                int count = compPixels.Count;
                int boxArea = Mathf.Max(1, (maxX - minX + 1) * (maxY - minY + 1));
                float fillRatio = (float)count / boxArea;

                bool isHugeSolidBlob = count > maxSolidPixels && fillRatio > 0.45f;
                if (count >= minPixels && !isHugeSolidBlob)
                {
                    for (int k = 0; k < count; k++)
                        dst.Data[compPixels[k]] = 1;
                }
            }
        }

        return dst;
    }

    public static Color32[] RenderPaperPreprocessProofBottomToTop(PaperProcessOutput p, out int outW, out int outH)
    {
        int panel = p.OutputWidth;
        const int gap = 16;
        outW = panel * 3 + gap * 4;
        outH = panel + gap * 2;

        Color32[] canvas = new Color32[outW * outH];
        Color32 bg = new Color32(18, 24, 38, 255);
        for (int i = 0; i < canvas.Length; i++) canvas[i] = bg;

        int col0 = gap;
        int col1 = gap * 2 + panel;
        int col2 = gap * 3 + panel * 2;

        for (int y = 0; y < panel; y++)
        {
            int srcRow = y * panel;
            int dstRow = (gap + y) * outW;

            for (int x = 0; x < panel; x++)
            {
                int idx = srcRow + x;
                canvas[dstRow + col0 + x] = p.RectifiedColorTopToBottom[idx];

                byte g = p.GrayscaleTopToBottom[idx];
                canvas[dstRow + col1 + x] = new Color32(g, g, g, 255);

                byte ink = p.ExtractedInkMask.Data[idx];
                canvas[dstRow + col2 + x] = ink != 0 ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255);
            }
        }

        Color32[] bottomUp = new Color32[outW * outH];
        for (int y = 0; y < outH; y++)
            Array.Copy(canvas, y * outW, bottomUp, (outH - 1 - y) * outW, outW);

        return bottomUp;
    }
}
