using System;
using System.Collections.Generic;
using UnityEngine;

public static class LetterGradingCore
{
    public struct BinaryImage
    {
        public int Width;
        public int Height;
        public byte[] Data; // 0 = black, 1 = white; row 0 = TOP, row Height-1 = BOTTOM

        public BinaryImage(int width, int height)
        {
            Width = width;
            Height = height;
            Data = new byte[width * height];
        }

        public bool IsValid => Width > 0 && Height > 0 && Data != null && Data.Length == Width * Height;

        public int CountForeground()
        {
            if (!IsValid) return 0;
            int count = 0;
            for (int i = 0; i < Data.Length; i++)
                if (Data[i] != 0) count++;
            return count;
        }
    }

    public struct BoundingBox
    {
        public int MinX;
        public int MinY;
        public int MaxX;
        public int MaxY;
        public bool Valid;

        public int Width => Valid ? (MaxX - MinX + 1) : 0;
        public int Height => Valid ? (MaxY - MinY + 1) : 0;
    }

    public class GradeResult
    {
        public bool Success;
        public string ErrorMessage;
        public string LetterId;

        public float DilatedIoU;
        public float AccuracyPercent => DilatedIoU * 100f;
        public float SkeletonPrecision;
        public float SkeletonRecall;

        public int IntersectionPixels;
        public int UnionPixels;
        public int DilationRadius;
        public int StrokeCount;

        public int UserRawPixelCount;
        public int UserFilteredPixelCount;
        public int RemovedNoisePixelCount;
        public BoundingBox DominantRegionBox;

        public BinaryImage UserRawMask;
        public BinaryImage UserFilteredMask;
        public BinaryImage UserNormalized;
        public BinaryImage UserSkeleton;
        public BinaryImage RefNormalized;
        public BinaryImage RefSkeleton;
        public BinaryImage UserDilated;
        public BinaryImage RefDilated;

        public bool HasStrokeOrderCheck;
        public bool IsStrokeOrderCorrect = true;
        public string StrokeOrderFeedback;
        public int EarnedStars;

        public string SavedProofPath;
    }

    private struct ComponentInfo
    {
        public int MinX, MinY, MaxX, MaxY;
        public List<int> Pixels;
    }

    /// <summary>
    /// Rasterize nét vẽ người dùng thành ảnh nhị phân chữ trắng nền đen (MNIST-style),
    /// giữ đúng tỉ lệ khung hình thực tế của bảng vở ô ly.
    /// </summary>
    public static BinaryImage RasterizeStrokesToBinary(
        IReadOnlyList<List<Vector2>> strokes,
        Rect boardRect,
        float strokeWidth,
        int rasterHeight = 256)
    {
        float bw = Mathf.Max(boardRect.width, 1f);
        float bh = Mathf.Max(boardRect.height, 1f);
        int h = Mathf.Max(64, rasterHeight);
        int w = Mathf.Max(64, Mathf.RoundToInt(h * (bw / bh)));

        BinaryImage img = new BinaryImage(w, h);
        if (strokes == null || strokes.Count == 0)
            return img;

        float scaleX = (w - 1f) / bw;
        float scaleY = (h - 1f) / bh;
        float radiusPx = Mathf.Max(4f, (strokeWidth * 0.5f) * (h / bh));
        float r2 = radiusPx * radiusPx;
        int rCeil = Mathf.CeilToInt(radiusPx);

        for (int s = 0; s < strokes.Count; s++)
        {
            List<Vector2> pts = strokes[s];
            if (pts == null || pts.Count == 0)
                continue;

            if (pts.Count == 1)
            {
                Vector2 p = BoardToImage(pts[0], boardRect, scaleX, scaleY, h);
                DrawDisk(ref img, p.x, p.y, rCeil, r2);
                continue;
            }

            for (int i = 1; i < pts.Count; i++)
            {
                Vector2 a = BoardToImage(pts[i - 1], boardRect, scaleX, scaleY, h);
                Vector2 b = BoardToImage(pts[i], boardRect, scaleX, scaleY, h);
                DrawCapsule(ref img, a, b, rCeil, r2);
            }
        }

        return img;
    }

    private static Vector2 BoardToImage(Vector2 localPt, Rect boardRect, float scaleX, float scaleY, int imgHeight)
    {
        float x = (localPt.x - boardRect.xMin) * scaleX;
        // Unity UI y tăng lên trên -> lật sang ảnh y = 0 ở trên cùng
        float y = (imgHeight - 1f) - (localPt.y - boardRect.yMin) * scaleY;
        return new Vector2(x, y);
    }

    private static void DrawDisk(ref BinaryImage img, float cx, float cy, int rCeil, float r2)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(cx) - rCeil);
        int x1 = Mathf.Min(img.Width - 1, Mathf.CeilToInt(cx) + rCeil);
        int y0 = Mathf.Max(0, Mathf.FloorToInt(cy) - rCeil);
        int y1 = Mathf.Min(img.Height - 1, Mathf.CeilToInt(cy) + rCeil);

        for (int y = y0; y <= y1; y++)
        {
            float dy = y - cy;
            int row = y * img.Width;
            for (int x = x0; x <= x1; x++)
            {
                float dx = x - cx;
                if (dx * dx + dy * dy <= r2)
                    img.Data[row + x] = 1;
            }
        }
    }

    private static void DrawCapsule(ref BinaryImage img, Vector2 a, Vector2 b, int rCeil, float r2)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x)) - rCeil);
        int x1 = Mathf.Min(img.Width - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x)) + rCeil);
        int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y)) - rCeil);
        int y1 = Mathf.Min(img.Height - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y)) + rCeil);

        Vector2 ab = b - a;
        float abLen2 = ab.x * ab.x + ab.y * ab.y;

        for (int y = y0; y <= y1; y++)
        {
            int row = y * img.Width;
            for (int x = x0; x <= x1; x++)
            {
                float dist2;
                if (abLen2 < 1e-6f)
                {
                    float dx = x - a.x;
                    float dy = y - a.y;
                    dist2 = dx * dx + dy * dy;
                }
                else
                {
                    float t = Mathf.Clamp01(((x - a.x) * ab.x + (y - a.y) * ab.y) / abLen2);
                    float px = a.x + t * ab.x;
                    float py = a.y + t * ab.y;
                    float dx = x - px;
                    float dy = y - py;
                    dist2 = dx * dx + dy * dy;
                }

                if (dist2 <= r2)
                    img.Data[row + x] = 1;
            }
        }
    }

    /// <summary>
    /// Chuyển ảnh màu (top-to-bottom) sang nhị phân chữ trắng nền đen.
    /// Tự động xử lý cả trường hợp nền đen chữ trắng (word_a.jpg) lẫn nền trắng chữ đen.
    /// </summary>
    public static BinaryImage ExtractBinaryFromPixels(
        Color32[] pixelsTopToBottom,
        int width,
        int height,
        float luminanceThreshold = 0.55f)
    {
        BinaryImage img = new BinaryImage(width, height);
        if (pixelsTopToBottom == null || pixelsTopToBottom.Length != width * height)
            return img;

        // Ước lượng độ sáng nền từ viền ảnh để tự nhận biết nền đen hay nền trắng
        float borderSum = 0f;
        int borderCount = 0;
        for (int x = 0; x < width; x++)
        {
            borderSum += Luminance(pixelsTopToBottom[x]);
            borderSum += Luminance(pixelsTopToBottom[(height - 1) * width + x]);
            borderCount += 2;
        }
        for (int y = 1; y < height - 1; y++)
        {
            borderSum += Luminance(pixelsTopToBottom[y * width]);
            borderSum += Luminance(pixelsTopToBottom[y * width + (width - 1)]);
            borderCount += 2;
        }

        bool isWhiteBackground = (borderCount > 0) && (borderSum / borderCount > 0.5f);

        for (int i = 0; i < pixelsTopToBottom.Length; i++)
        {
            float lum = Luminance(pixelsTopToBottom[i]);
            bool isForeground = isWhiteBackground ? (lum < (1f - luminanceThreshold)) : (lum >= luminanceThreshold);
            img.Data[i] = isForeground ? (byte)1 : (byte)0;
        }

        return img;
    }

    private static float Luminance(Color32 c)
    {
        return (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
    }

    /// <summary>
    /// Lọc nét nhiễu ngoài khu vực chữ:
    /// Tìm các thành phần liên thông (8-connected components), gom nhóm các nét gần nhau
    /// (để giữ nguyên nét tách nhẹ hoặc dấu chữ tiếng Việt như ă, â, i),
    /// sau đó chọn cụm khu vực có tổng diện tích nét viết lớn nhất.
    /// </summary>
    public static BinaryImage ExtractDominantRegion(
        BinaryImage src,
        float mergeGapRatio,
        out BoundingBox chosenBox,
        out int removedNoisePixels)
    {
        chosenBox = default;
        removedNoisePixels = 0;

        BinaryImage dst = new BinaryImage(src.Width, src.Height);
        if (!src.IsValid)
            return dst;

        List<ComponentInfo> components = FindConnectedComponents(src);
        if (components.Count == 0)
            return dst;

        int totalForeground = 0;
        int largestIdx = 0;
        for (int i = 0; i < components.Count; i++)
        {
            totalForeground += components[i].Pixels.Count;
            if (components[i].Pixels.Count > components[largestIdx].Pixels.Count)
                largestIdx = i;
        }

        ComponentInfo largest = components[largestIdx];
        float largestW = largest.MaxX - largest.MinX + 1;
        float largestH = largest.MaxY - largest.MinY + 1;
        float diagMax = Mathf.Sqrt(largestW * largestW + largestH * largestH);
        float mergeGap = Mathf.Clamp(diagMax * mergeGapRatio, 16f, Mathf.Max(src.Width, src.Height) * 0.25f);

        // Union-Find gom các thành phần nằm gần nhau thành các cụm vùng viết
        int n = components.Count;
        int[] parent = new int[n];
        for (int i = 0; i < n; i++) parent[i] = i;

        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                float dist = BoxDistance(components[i], components[j]);
                if (dist <= mergeGap)
                    Union(parent, i, j);
            }
        }

        // Tính tổng số pixel nét mực của từng cụm vùng viết
        Dictionary<int, int> clusterPixelTotals = new Dictionary<int, int>();
        int bestRoot = -1;
        int bestPixels = -1;

        for (int i = 0; i < n; i++)
        {
            int root = Find(parent, i);
            int cur = clusterPixelTotals.TryGetValue(root, out int existing) ? existing : 0;
            cur += components[i].Pixels.Count;
            clusterPixelTotals[root] = cur;

            if (cur > bestPixels)
            {
                bestPixels = cur;
                bestRoot = root;
            }
        }

        // Giữ lại duy nhất cụm có nhiều nét viết nhất
        int minX = src.Width, minY = src.Height, maxX = -1, maxY = -1;
        int keptPixels = 0;

        for (int i = 0; i < n; i++)
        {
            if (Find(parent, i) != bestRoot)
                continue;

            ComponentInfo c = components[i];
            if (c.MinX < minX) minX = c.MinX;
            if (c.MinY < minY) minY = c.MinY;
            if (c.MaxX > maxX) maxX = c.MaxX;
            if (c.MaxY > maxY) maxY = c.MaxY;

            for (int k = 0; k < c.Pixels.Count; k++)
                dst.Data[c.Pixels[k]] = 1;

            keptPixels += c.Pixels.Count;
        }

        if (keptPixels > 0)
        {
            chosenBox = new BoundingBox
            {
                MinX = minX,
                MinY = minY,
                MaxX = maxX,
                MaxY = maxY,
                Valid = true
            };
        }

        removedNoisePixels = Mathf.Max(0, totalForeground - keptPixels);
        return dst;
    }

    private static List<ComponentInfo> FindConnectedComponents(BinaryImage img)
    {
        int w = img.Width;
        int h = img.Height;
        bool[] visited = new bool[w * h];
        List<ComponentInfo> result = new List<ComponentInfo>();
        Queue<int> queue = new Queue<int>();

        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int idx = row + x;
                if (img.Data[idx] == 0 || visited[idx])
                    continue;

                visited[idx] = true;
                queue.Enqueue(idx);

                ComponentInfo comp = new ComponentInfo
                {
                    MinX = x,
                    MaxX = x,
                    MinY = y,
                    MaxY = y,
                    Pixels = new List<int>()
                };

                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    comp.Pixels.Add(cur);

                    int cx = cur % w;
                    int cy = cur / w;
                    if (cx < comp.MinX) comp.MinX = cx;
                    if (cx > comp.MaxX) comp.MaxX = cx;
                    if (cy < comp.MinY) comp.MinY = cy;
                    if (cy > comp.MaxY) comp.MaxY = cy;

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

                result.Add(comp);
            }
        }

        return result;
    }

    private static float BoxDistance(ComponentInfo a, ComponentInfo b)
    {
        float dx = 0f;
        if (a.MaxX < b.MinX) dx = b.MinX - a.MaxX;
        else if (b.MaxX < a.MinX) dx = a.MinX - b.MaxX;

        float dy = 0f;
        if (a.MaxY < b.MinY) dy = b.MinY - a.MaxY;
        else if (b.MaxY < a.MinY) dy = a.MinY - b.MaxY;

        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private static int Find(int[] parent, int x)
    {
        while (parent[x] != x)
        {
            parent[x] = parent[parent[x]];
            x = parent[x];
        }
        return x;
    }

    private static void Union(int[] parent, int a, int b)
    {
        int ra = Find(parent, a);
        int rb = Find(parent, b);
        if (ra != rb) parent[rb] = ra;
    }

    public static BoundingBox GetBoundingBox(BinaryImage img)
    {
        int minX = img.Width, minY = img.Height, maxX = -1, maxY = -1;
        for (int y = 0; y < img.Height; y++)
        {
            int row = y * img.Width;
            for (int x = 0; x < img.Width; x++)
            {
                if (img.Data[row + x] != 0)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        return new BoundingBox
        {
            MinX = minX,
            MinY = minY,
            MaxX = maxX,
            MaxY = maxY,
            Valid = maxX >= minX && maxY >= minY
        };
    }

    /// <summary>
    /// Cắt sát khung chữ, giữ nguyên tỉ lệ khung hình và căn giữa vào ảnh vuông (MNIST-style).
    /// </summary>
    public static BinaryImage NormalizeToSquare(BinaryImage src, int targetSize = 128, int padding = 16)
    {
        BinaryImage dst = new BinaryImage(targetSize, targetSize);
        if (!src.IsValid)
            return dst;

        BoundingBox box = GetBoundingBox(src);
        if (!box.Valid)
            return dst;

        int inner = Mathf.Max(8, targetSize - 2 * padding);
        float srcW = box.Width;
        float srcH = box.Height;
        float scale = inner / Mathf.Max(srcW, srcH);

        float dstW = srcW * scale;
        float dstH = srcH * scale;
        float offsetX = (targetSize - dstW) * 0.5f;
        float offsetY = (targetSize - dstH) * 0.5f;

        for (int y = 0; y < targetSize; y++)
        {
            float sy = (y + 0.5f - offsetY) / scale + box.MinY - 0.5f;
            if (sy < box.MinY - 0.5f || sy > box.MaxY + 0.5f)
                continue;

            int y0 = Mathf.Clamp(Mathf.FloorToInt(sy), 0, src.Height - 1);
            int y1 = Mathf.Clamp(y0 + 1, 0, src.Height - 1);
            float fy = Mathf.Clamp01(sy - y0);

            int row0 = y0 * src.Width;
            int row1 = y1 * src.Width;
            int dstRow = y * targetSize;

            for (int x = 0; x < targetSize; x++)
            {
                float sx = (x + 0.5f - offsetX) / scale + box.MinX - 0.5f;
                if (sx < box.MinX - 0.5f || sx > box.MaxX + 0.5f)
                    continue;

                int x0 = Mathf.Clamp(Mathf.FloorToInt(sx), 0, src.Width - 1);
                int x1 = Mathf.Clamp(x0 + 1, 0, src.Width - 1);
                float fx = Mathf.Clamp01(sx - x0);

                float v00 = src.Data[row0 + x0];
                float v10 = src.Data[row0 + x1];
                float v01 = src.Data[row1 + x0];
                float v11 = src.Data[row1 + x1];

                float val = (v00 * (1f - fx) + v10 * fx) * (1f - fy) +
                            (v01 * (1f - fx) + v11 * fx) * fy;

                if (val >= 0.5f)
                    dst.Data[dstRow + x] = 1;
            }
        }

        return dst;
    }

    /// <summary>
    /// Thuật toán Zhang-Suen Thinning rút gọn nét chữ về bộ xương (skeleton) dày 1 pixel.
    /// </summary>
    public static BinaryImage SkeletonizeZhangSuen(BinaryImage src)
    {
        BinaryImage img = new BinaryImage(src.Width, src.Height);
        if (!src.IsValid)
            return img;

        Array.Copy(src.Data, img.Data, src.Data.Length);

        int w = img.Width;
        int h = img.Height;
        byte[] marker = new byte[w * h];

        bool changed = true;
        int maxIter = Mathf.Max(w, h);
        int iter = 0;

        while (changed && iter < maxIter)
        {
            changed = false;
            iter++;

            // Sub-iteration 1
            Array.Clear(marker, 0, marker.Length);
            for (int y = 1; y < h - 1; y++)
            {
                int row = y * w;
                int rowUp = row - w;
                int rowDn = row + w;

                for (int x = 1; x < w - 1; x++)
                {
                    if (img.Data[row + x] == 0) continue;

                    int p2 = img.Data[rowUp + x];
                    int p3 = img.Data[rowUp + x + 1];
                    int p4 = img.Data[row + x + 1];
                    int p5 = img.Data[rowDn + x + 1];
                    int p6 = img.Data[rowDn + x];
                    int p7 = img.Data[rowDn + x - 1];
                    int p8 = img.Data[row + x - 1];
                    int p9 = img.Data[rowUp + x - 1];

                    int B = p2 + p3 + p4 + p5 + p6 + p7 + p8 + p9;
                    if (B < 2 || B > 6) continue;

                    int A = ((p2 == 0 && p3 == 1) ? 1 : 0) +
                            ((p3 == 0 && p4 == 1) ? 1 : 0) +
                            ((p4 == 0 && p5 == 1) ? 1 : 0) +
                            ((p5 == 0 && p6 == 1) ? 1 : 0) +
                            ((p6 == 0 && p7 == 1) ? 1 : 0) +
                            ((p7 == 0 && p8 == 1) ? 1 : 0) +
                            ((p8 == 0 && p9 == 1) ? 1 : 0) +
                            ((p9 == 0 && p2 == 1) ? 1 : 0);

                    if (A != 1) continue;

                    if (p2 * p4 * p6 == 0 && p4 * p6 * p8 == 0)
                    {
                        marker[row + x] = 1;
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                for (int i = 0; i < img.Data.Length; i++)
                    if (marker[i] != 0) img.Data[i] = 0;
            }

            // Sub-iteration 2
            Array.Clear(marker, 0, marker.Length);
            bool changed2 = false;
            for (int y = 1; y < h - 1; y++)
            {
                int row = y * w;
                int rowUp = row - w;
                int rowDn = row + w;

                for (int x = 1; x < w - 1; x++)
                {
                    if (img.Data[row + x] == 0) continue;

                    int p2 = img.Data[rowUp + x];
                    int p3 = img.Data[rowUp + x + 1];
                    int p4 = img.Data[row + x + 1];
                    int p5 = img.Data[rowDn + x + 1];
                    int p6 = img.Data[rowDn + x];
                    int p7 = img.Data[rowDn + x - 1];
                    int p8 = img.Data[row + x - 1];
                    int p9 = img.Data[rowUp + x - 1];

                    int B = p2 + p3 + p4 + p5 + p6 + p7 + p8 + p9;
                    if (B < 2 || B > 6) continue;

                    int A = ((p2 == 0 && p3 == 1) ? 1 : 0) +
                            ((p3 == 0 && p4 == 1) ? 1 : 0) +
                            ((p4 == 0 && p5 == 1) ? 1 : 0) +
                            ((p5 == 0 && p6 == 1) ? 1 : 0) +
                            ((p6 == 0 && p7 == 1) ? 1 : 0) +
                            ((p7 == 0 && p8 == 1) ? 1 : 0) +
                            ((p8 == 0 && p9 == 1) ? 1 : 0) +
                            ((p9 == 0 && p2 == 1) ? 1 : 0);

                    if (A != 1) continue;

                    if (p2 * p4 * p8 == 0 && p2 * p6 * p8 == 0)
                    {
                        marker[row + x] = 1;
                        changed2 = true;
                    }
                }
            }

            if (changed2)
            {
                changed = true;
                for (int i = 0; i < img.Data.Length; i++)
                    if (marker[i] != 0) img.Data[i] = 0;
            }
        }

        return img;
    }

    /// <summary>
    /// Giãn nở hình thái (Morphological Dilation) với phần tử cấu trúc hình tròn bán kính radius.
    /// </summary>
    public static BinaryImage DilateCircular(BinaryImage src, int radius)
    {
        BinaryImage dst = new BinaryImage(src.Width, src.Height);
        if (!src.IsValid)
            return dst;

        if (radius <= 0)
        {
            Array.Copy(src.Data, dst.Data, src.Data.Length);
            return dst;
        }

        List<Vector2Int> offsets = new List<Vector2Int>();
        int r2 = radius * radius;
        for (int dy = -radius; dy <= radius; dy++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                if (dx * dx + dy * dy <= r2)
                    offsets.Add(new Vector2Int(dx, dy));
            }
        }

        int w = src.Width;
        int h = src.Height;
        int offCount = offsets.Count;

        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                if (src.Data[row + x] == 0)
                    continue;

                for (int k = 0; k < offCount; k++)
                {
                    int nx = x + offsets[k].x;
                    int ny = y + offsets[k].y;
                    if (nx >= 0 && nx < w && ny >= 0 && ny < h)
                        dst.Data[ny * w + nx] = 1;
                }
            }
        }

        return dst;
    }

    /// <summary>
    /// Chạy toàn bộ pipeline: Lọc nhiễu -> Chuẩn hóa 128x128 -> Skeletonization -> Dilated IoU.
    /// </summary>
    public static GradeResult EvaluateMasks(
        string letterId,
        BinaryImage userRaw,
        BinaryImage refRaw,
        int strokeCount,
        int canonicalSize = 128,
        int padding = 16,
        int dilationRadius = 7,
        float mergeGapRatio = 0.35f)
    {
        GradeResult result = new GradeResult
        {
            LetterId = string.IsNullOrEmpty(letterId) ? "unknown" : letterId,
            StrokeCount = strokeCount,
            DilationRadius = dilationRadius,
            UserRawMask = userRaw
        };

        result.UserRawPixelCount = userRaw.CountForeground();
        if (result.UserRawPixelCount == 0)
        {
            result.Success = false;
            result.ErrorMessage = "Bạn chưa viết nét nào trên bảng!";
            return result;
        }

        if (!refRaw.IsValid || refRaw.CountForeground() == 0)
        {
            result.Success = false;
            result.ErrorMessage = $"Không đọc được nội dung chữ mẫu '{result.LetterId}'.";
            return result;
        }

        // 1. Lọc nét nhiễu (chọn khu vực viết nhiều nhất) cho người dùng và ảnh mẫu (loại bỏ cả watermark nhỏ nếu có)
        result.UserFilteredMask = ExtractDominantRegion(userRaw, mergeGapRatio, out BoundingBox userBox, out int userRemoved);
        result.DominantRegionBox = userBox;
        result.RemovedNoisePixelCount = userRemoved;
        result.UserFilteredPixelCount = result.UserFilteredMask.CountForeground();

        BinaryImage refFiltered = ExtractDominantRegion(refRaw, mergeGapRatio, out _, out _);

        // 2. Chuẩn hóa chữ trắng nền đen về ảnh vuông canonicalSize x canonicalSize (MNIST-style)
        result.UserNormalized = NormalizeToSquare(result.UserFilteredMask, canonicalSize, padding);
        result.RefNormalized = NormalizeToSquare(refFiltered, canonicalSize, padding);

        // 3. Skeletonization (Zhang-Suen) cho cả ảnh mẫu và ảnh người dùng
        result.UserSkeleton = SkeletonizeZhangSuen(result.UserNormalized);
        result.RefSkeleton = SkeletonizeZhangSuen(result.RefNormalized);

        // 4. Dilated IoU trên bộ xương
        result.UserDilated = DilateCircular(result.UserSkeleton, dilationRadius);
        result.RefDilated = DilateCircular(result.RefSkeleton, dilationRadius);

        int intersection = 0;
        int union = 0;
        int userSkelTotal = 0;
        int userSkelHit = 0;
        int refSkelTotal = 0;
        int refSkelHit = 0;

        int total = canonicalSize * canonicalSize;
        for (int i = 0; i < total; i++)
        {
            bool uDil = result.UserDilated.Data[i] != 0;
            bool rDil = result.RefDilated.Data[i] != 0;
            if (uDil && rDil) intersection++;
            if (uDil || rDil) union++;

            if (result.UserSkeleton.Data[i] != 0)
            {
                userSkelTotal++;
                if (rDil) userSkelHit++;
            }
            if (result.RefSkeleton.Data[i] != 0)
            {
                refSkelTotal++;
                if (uDil) refSkelHit++;
            }
        }

        result.IntersectionPixels = intersection;
        result.UnionPixels = union;
        result.DilatedIoU = union > 0 ? (float)intersection / union : 0f;
        result.SkeletonPrecision = userSkelTotal > 0 ? (float)userSkelHit / userSkelTotal : 0f;
        result.SkeletonRecall = refSkelTotal > 0 ? (float)refSkelHit / refSkelTotal : 0f;
        result.EarnedStars = ComputeStars(result.AccuracyPercent, true);
        result.Success = true;
        return result;
    }

    public static int ComputeStars(float accuracyPercent, bool strokeOrderOk)
    {
        if (accuracyPercent <= 0.1f)
            return 0;

        int stars = accuracyPercent >= 78f ? 3 : (accuracyPercent >= 48f ? 2 : 1);
        if (!strokeOrderOk && stars == 3)
            stars = 2; // Khuyến khích bé đạt 2 sao nếu chữ đẹp nhưng viết ngược/sai thứ tự nét, để lần sau viết đúng nét lấy 3 sao!
        return stars;
    }

    /// <summary>
    /// Kiểm tra thứ tự và hướng kéo nét cơ bản cho học sinh lớp 1 khi luyện viết trên máy (chữ 'a' và 'ă').
    /// Tọa độ đầu vào có trục X tăng từ trái sang phải, trục Y tăng từ dưới lên trên (chuẩn RectTransform).
    /// </summary>
    public static void EvaluateStrokeOrderAndDirection(
        string letterId,
        IReadOnlyList<List<Vector2>> rawStrokes,
        GradeResult result)
    {
        if (result == null || !result.Success || rawStrokes == null || rawStrokes.Count == 0)
            return;

        string normId = (letterId ?? "a").Trim().ToLowerInvariant();
        if (normId == "ă" || normId == "a2") normId = "aw";
        else if (normId == "â" || normId == "a3") normId = "aa";
        else if (normId == "ơ" || normId == "o3") normId = "ow";

        // Tính khung bao tổng thể để lọc bỏ các chấm chạm tay vô tình rất nhỏ
        float gMinX = float.MaxValue, gMaxX = float.MinValue;
        float gMinY = float.MaxValue, gMaxY = float.MinValue;
        for (int s = 0; s < rawStrokes.Count; s++)
        {
            List<Vector2> pts = rawStrokes[s];
            if (pts == null) continue;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 p = pts[i];
                if (p.x < gMinX) gMinX = p.x;
                if (p.x > gMaxX) gMaxX = p.x;
                if (p.y < gMinY) gMinY = p.y;
                if (p.y > gMaxY) gMaxY = p.y;
            }
        }

        float totalW = Mathf.Max(1f, gMaxX - gMinX);
        float totalH = Mathf.Max(1f, gMaxY - gMinY);
        float minValidArcLen = Mathf.Max(totalW, totalH) * 0.08f;

        List<List<Vector2>> mainStrokes = new List<List<Vector2>>();
        for (int s = 0; s < rawStrokes.Count; s++)
        {
            List<Vector2> pts = rawStrokes[s];
            if (pts == null || pts.Count < 3)
                continue;

            float arc = 0f;
            for (int i = 1; i < pts.Count; i++)
                arc += Vector2.Distance(pts[i - 1], pts[i]);

            if (arc >= minValidArcLen)
                mainStrokes.Add(pts);
        }

        if (mainStrokes.Count == 0)
            return;

        result.HasStrokeOrderCheck = true;
        result.StrokeCount = mainStrokes.Count;

        // ---- Nhánh 1 nét: chữ 'c' ----
        if (normId == "c")
        {
            List<Vector2> s1c = mainStrokes[0];
            GetStrokeStats(s1c, out Vector2 c1c, out _, out float w1c, out float h1c);
            float areaC = ComputeSignedArea(s1c, c1c);
            if (areaC < -0.045f * Mathf.Max(1f, w1c * h1c))
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Khi viết chữ c, bé đặt bút phía trên bên phải rồi vòng cong sang trái (ngược chiều kim đồng hồ) nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            result.IsStrokeOrderCorrect = true;
            result.StrokeOrderFeedback = mainStrokes.Count > 1
                ? "Bé viết đúng hướng nét chữ c rồi! Lần sau bé viết liền mạch trong 1 nét cong sẽ càng đẹp hơn nhé!"
                : "Bé viết chữ c đúng hướng trong 1 nét liền mạch! Giỏi quá!";
            result.EarnedStars = ComputeStars(result.AccuracyPercent, true);
            return;
        }

        // ---- Nhánh 1 nét: chữ 'b' ----
        if (normId == "b")
        {
            List<Vector2> s1b = mainStrokes[0];
            Vector2 startB = s1b[0];
            if (startB.x > gMinX + totalW * 0.60f && startB.y > gMinY + totalH * 0.65f)
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Khi viết chữ b, bé bắt đầu từ nét hất bên trái đi lên vòng khuyết trên rồi mới kéo xuống nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            result.IsStrokeOrderCorrect = true;
            result.StrokeOrderFeedback = mainStrokes.Count > 1
                ? "Bé viết đúng hướng chữ b rồi! Lần sau bé cố gắng kéo liền mạch 1 nét không nhấc bút nhé!"
                : "Bé viết chữ b liền mạch 1 nét thật khéo! Giỏi quá!";
            result.EarnedStars = ComputeStars(result.AccuracyPercent, true);
            return;
        }

        // ---- Nhánh 2 nét: chữ 'ơ' (ow) ----
        if (normId == "ow")
        {
            if (mainStrokes.Count < 2)
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Chữ ơ gồm 2 nét (nét 1: vòng tròn o, nét 2: dấu râu nhỏ bên phải phía trên), bé viết đủ 2 nét nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            List<Vector2> o1 = mainStrokes[0];
            List<Vector2> o2 = mainStrokes[1];
            GetStrokeStats(o1, out Vector2 co1, out _, out float wo1, out float ho1);
            GetStrokeStats(o2, out Vector2 co2, out _, out _, out _);

            if (co1.x > co2.x + totalW * 0.08f)
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Bé viết nét 1 (vòng tròn chữ o) trước, rồi mới thêm nét 2 (dấu râu bên phải) nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            float areaO = ComputeSignedArea(o1, co1);
            if (areaO < -0.045f * Mathf.Max(1f, wo1 * ho1))
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Ở nét 1 (chữ o), bé vòng bút sang bên trái trước (ngược chiều kim đồng hồ) nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            result.IsStrokeOrderCorrect = true;
            result.StrokeOrderFeedback = mainStrokes.Count > 3
                ? "Bé viết đúng hướng nét chữ ơ rồi! Lần sau bé viết gọn trong 2 nét sẽ càng đẹp hơn nhé!"
                : "Bé viết chữ ơ đúng thứ tự và hướng kéo cả 2 nét! Giỏi quá!";
            result.EarnedStars = ComputeStars(result.AccuracyPercent, true);
            return;
        }

        // ---- Nhánh chữ 'â' (aa: 4 nét chuẩn, chấp nhận nhẹ 3 nét nếu viết liền dấu mũ ^) ----
        if (normId == "aa")
        {
            bool hasTopHat = false;
            for (int i = 0; i < mainStrokes.Count; i++)
            {
                GetStrokeStats(mainStrokes[i], out Vector2 c, out _, out _, out float sh);
                if (c.y > gMinY + totalH * 0.70f && sh < totalH * 0.40f)
                    hasTopHat = true;
            }

            if (mainStrokes.Count < 3)
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = !hasTopHat
                    ? "Mẹo nhỏ: Bé nhớ thêm dấu mũ (nét 3 và nét 4) ở trên đầu chữ â nhé!"
                    : "Mẹo nhỏ: Chữ â gồm thân chữ (nét 1 bụng tròn, nét 2 nét móc) và dấu mũ (nét 3, 4), bé viết đủ nét nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            List<Vector2> a1 = mainStrokes[0];
            List<Vector2> a2 = mainStrokes[1];
            GetStrokeStats(a1, out Vector2 ca1, out _, out float wa1, out float ha1);
            GetStrokeStats(a2, out Vector2 ca2, out float minYa2, out _, out float ha2);

            if (ca1.y > ca2.y && ca1.y > gMinY + totalH * 0.68f && ha1 < totalH * 0.42f)
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Bé viết thân chữ ở dưới trước (nét 1, nét 2), rồi mới viết dấu mũ (nét 3, 4) cuối cùng nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            if (ca1.x > ca2.x + totalW * 0.08f)
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Bé viết nét 1 (bụng tròn bên trái) trước, rồi đến nét 2 (nét móc), cuối cùng là dấu mũ nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            float areaA1 = ComputeSignedArea(a1, ca1);
            if (areaA1 < -0.045f * Mathf.Max(1f, wa1 * ha1))
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Ở nét 1 (bụng tròn), bé vòng bút sang bên trái trước (ngược chiều kim đồng hồ) nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            if (a2[0].y < minYa2 + ha2 * 0.40f && a2[a2.Count - 1].y > minYa2 + ha2 * 0.62f)
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Ở nét 2 (nét móc), bé kéo thẳng từ trên xuống dưới rồi mới hất móc lên nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            result.IsStrokeOrderCorrect = true;
            result.StrokeOrderFeedback = mainStrokes.Count == 3
                ? "Bé viết chữ â rất tốt! Lần sau bé có thể tách dấu mũ thành nét 3 (lên) và nét 4 (xuống) đúng chuẩn nhé!"
                : (mainStrokes.Count > 5
                    ? "Bé viết đúng hướng nét chữ â rồi! Lần sau bé viết gọn trong 4 nét sẽ càng đẹp hơn nhé!"
                    : "Bé viết chữ â đúng thứ tự và hướng kéo cả 4 nét! Giỏi quá!");
            result.EarnedStars = ComputeStars(result.AccuracyPercent, true);
            return;
        }

        bool isAW = (normId == "aw");
        int expectedStrokes = isAW ? 3 : 2;

        // 1. Kiểm tra thiếu nét
        if (mainStrokes.Count < expectedStrokes)
        {
            result.IsStrokeOrderCorrect = false;
            if (isAW)
            {
                bool hasTopBreve = false;
                for (int i = 0; i < mainStrokes.Count; i++)
                {
                    GetStrokeStats(mainStrokes[i], out Vector2 c, out _, out _, out float sh);
                    if (c.y > gMinY + totalH * 0.70f && sh < totalH * 0.42f)
                        hasTopBreve = true;
                }

                result.StrokeOrderFeedback = !hasTopBreve
                    ? "Mẹo nhỏ: Bé nhớ thêm nét 3 (dấu trăng nhỏ xinh) ở trên đầu chữ ă nhé!"
                    : "Mẹo nhỏ: Chữ ă có 3 nét tách rời (1: bụng tròn, 2: nét móc, 3: dấu trăng), bé nhớ nhấc tay đúng nét nhé!";
            }
            else
            {
                result.StrokeOrderFeedback = (totalW < totalH * 0.62f)
                    ? "Mẹo nhỏ: Chữ a gồm 2 nét (1: bụng tròn, 2: nét móc bên phải), bé viết đủ 2 nét nhé!"
                    : "Mẹo nhỏ: Viết xong nét 1 (bụng tròn), bé nhớ nhấc ngón tay rồi kéo nét 2 (nét móc) từ trên xuống nhé!";
            }

            result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
            return;
        }

        // 2. Kiểm tra thứ tự & hướng kéo của các nét chính
        List<Vector2> s1 = mainStrokes[0];
        List<Vector2> s2 = mainStrokes[1];
        GetStrokeStats(s1, out Vector2 c1, out float minY1, out float w1, out float h1);
        GetStrokeStats(s2, out Vector2 c2, out float minY2, out float w2, out float h2);

        if (isAW)
        {
            List<Vector2> sLast = mainStrokes[mainStrokes.Count - 1];
            GetStrokeStats(sLast, out Vector2 cLast, out _, out float wLast, out _);

            // Nếu bé viết dấu trăng ở ngay nét đầu tiên
            if (c1.y > c2.y && c1.y > gMinY + totalH * 0.68f && h1 < totalH * 0.42f)
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Bé viết thân chữ ở dưới trước (nét 1, nét 2), rồi mới viết dấu trăng (nét 3) cuối cùng nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            // Nếu bé viết nét móc bên phải trước nét bụng tròn bên trái
            if (c1.x > c2.x + totalW * 0.08f)
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Bé viết nét 1 (bụng tròn bên trái) trước, rồi đến nét 2 (nét móc), cuối cùng là dấu trăng nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            // Kiểm tra chiều ngược kim đồng hồ của Nét 1 (bụng tròn)
            float signedArea1 = ComputeSignedArea(s1, c1);
            if (signedArea1 < -0.045f * Mathf.Max(1f, w1 * h1))
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Ở nét 1 (bụng tròn), bé vòng bút sang bên trái trước (ngược chiều kim đồng hồ) nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            // Kiểm tra chiều từ trên xuống của Nét 2 (nét móc)
            if (s2[0].y < minY2 + h2 * 0.40f && s2[s2.Count - 1].y > minY2 + h2 * 0.62f)
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Ở nét 2 (nét móc), bé kéo thẳng từ trên xuống dưới rồi mới hất móc lên nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            // Kiểm tra chiều từ trái sang phải của Nét 3 (dấu trăng)
            if (sLast[0].x > sLast[sLast.Count - 1].x + Mathf.Max(8f, wLast * 0.15f))
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Ở nét 3 (dấu trăng), bé đưa ngón tay từ trái sang phải nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }
        }
        else
        {
            // Chữ 'a' (2 nét)
            if (c1.x > c2.x + totalW * 0.08f)
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Bé nhớ viết nét 1 (bụng tròn bên trái) trước, rồi mới viết nét 2 (nét móc bên phải) nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            float signedArea1 = ComputeSignedArea(s1, c1);
            if (signedArea1 < -0.045f * Mathf.Max(1f, w1 * h1))
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Ở nét 1 (bụng tròn), bé vòng bút sang bên trái trước (ngược chiều kim đồng hồ) nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }

            if (s2[0].y < minY2 + h2 * 0.40f && s2[s2.Count - 1].y > minY2 + h2 * 0.62f)
            {
                result.IsStrokeOrderCorrect = false;
                result.StrokeOrderFeedback = "Mẹo nhỏ: Ở nét 2 (nét móc), bé kéo thẳng từ trên xuống dưới rồi mới hất móc lên nhé!";
                result.EarnedStars = ComputeStars(result.AccuracyPercent, false);
                return;
            }
        }

        result.IsStrokeOrderCorrect = true;
        result.StrokeOrderFeedback = mainStrokes.Count > expectedStrokes + 1
            ? $"Bé viết đúng hướng nét rồi! Lần sau bé viết liền mạch gọn trong {expectedStrokes} nét sẽ càng đẹp hơn nhé!"
            : $"Bé viết đúng thứ tự và hướng kéo cả {expectedStrokes} nét! Giỏi quá!";
        result.EarnedStars = ComputeStars(result.AccuracyPercent, true);
    }

    private static void GetStrokeStats(List<Vector2> pts, out Vector2 centroid, out float minY, out float width, out float height)
    {
        float minX = float.MaxValue, maxX = float.MinValue;
        minY = float.MaxValue;
        float maxY = float.MinValue;
        Vector2 sum = Vector2.zero;

        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 p = pts[i];
            sum += p;
            if (p.x < minX) minX = p.x;
            if (p.x > maxX) maxX = p.x;
            if (p.y < minY) minY = p.y;
            if (p.y > maxY) maxY = p.y;
        }

        centroid = pts.Count > 0 ? (sum / pts.Count) : Vector2.zero;
        width = Mathf.Max(1f, maxX - minX);
        height = Mathf.Max(1f, maxY - minY);
    }

    private static float ComputeSignedArea(List<Vector2> pts, Vector2 center)
    {
        float sum = 0f;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector2 a = pts[i] - center;
            Vector2 b = pts[i + 1] - center;
            sum += (a.x * b.y - b.x * a.y) * 0.5f;
        }
        return sum;
    }

    /// <summary>
    /// Tạo ảnh trực quan hóa Dilated IoU (256x256, bottom-to-top cho Unity Texture2D).
    /// Xanh lá = khớp, Xanh dương = nét người dùng lệch, Đỏ = nét mẫu thiếu, Trắng/Vàng = bộ xương.
    /// </summary>
    public static Color32[] RenderDilatedIoUOverlayBottomToTop(GradeResult r, out int outSize)
    {
        int srcSize = r.UserDilated.IsValid ? r.UserDilated.Width : 128;
        int scale = 2;
        outSize = srcSize * scale;

        Color32[] topDown = new Color32[outSize * outSize];
        FillDilatedIoUPanel(topDown, outSize, 0, 0, outSize, r);
        return FlipVertical(topDown, outSize, outSize);
    }

    /// <summary>
    /// Tạo ảnh minh chứng đầy đủ 6 bước (2 hàng x 3 cột) kèm nhãn và số liệu Dilated IoU.
    /// Trả về mảng Color32 theo thứ tự bottom-to-top sẵn sàng cho Texture2D.SetPixels32().
    /// </summary>
    public static Color32[] RenderProofImageBottomToTop(GradeResult r, out int outWidth, out int outHeight)
    {
        const int panelSize = 256;
        const int gap = 20;
        const int labelHeight = 28;
        const int headerHeight = 64;
        const int footerHeight = 40;

        outWidth = gap * 4 + panelSize * 3;
        outHeight = headerHeight + gap + (labelHeight + panelSize) * 2 + gap + footerHeight + gap;

        Color32[] canvas = new Color32[outWidth * outHeight];
        Color32 bgDark = new Color32(18, 24, 38, 255);
        Color32 headerBg = new Color32(30, 41, 59, 255);
        Color32 borderCol = new Color32(71, 85, 105, 255);
        Color32 white = new Color32(248, 250, 252, 255);
        Color32 accent = new Color32(56, 189, 248, 255);
        Color32 scoreCol = r.AccuracyPercent >= 80f
            ? new Color32(74, 222, 128, 255)
            : (r.AccuracyPercent >= 50f ? new Color32(251, 191, 36, 255) : new Color32(248, 113, 113, 255));

        FillRect(canvas, outWidth, outHeight, 0, 0, outWidth, outHeight, bgDark);
        FillRect(canvas, outWidth, outHeight, 0, 0, outWidth, headerHeight, headerBg);

        // Header text
        string title = $"DILATED IOU REPORT - LETTER: {(r.LetterId ?? "?").ToUpperInvariant()}";
        DrawText(canvas, outWidth, outHeight, gap, 12, title, 2, white);

        string metrics = $"IOU: {r.AccuracyPercent:F1}% | R={r.DilationRadius} | INTER={r.IntersectionPixels}/UNION={r.UnionPixels} | NOISE:-{r.RemovedNoisePixelCount}PX";
        DrawText(canvas, outWidth, outHeight, gap, 38, metrics, 2, scoreCol);

        int col0 = gap;
        int col1 = gap * 2 + panelSize;
        int col2 = gap * 3 + panelSize * 2;

        int row0LabelY = headerHeight + gap;
        int row0PanelY = row0LabelY + labelHeight;

        int row1LabelY = row0PanelY + panelSize + gap;
        int row1PanelY = row1LabelY + labelHeight;

        // Labels (tối đa 20 ký tự / cột để không bao giờ bị tràn chữ)
        DrawText(canvas, outWidth, outHeight, col0, row0LabelY + 4, "1. USER RAW + ROI", 2, accent);
        DrawText(canvas, outWidth, outHeight, col1, row0LabelY + 4, "2. DOMINANT 128X128", 2, accent);
        DrawText(canvas, outWidth, outHeight, col2, row0LabelY + 4, "3. USER SKELETON", 2, accent);

        DrawText(canvas, outWidth, outHeight, col0, row1LabelY + 4, "4. REF 128X128", 2, accent);
        DrawText(canvas, outWidth, outHeight, col1, row1LabelY + 4, "5. REF SKELETON", 2, accent);
        DrawText(canvas, outWidth, outHeight, col2, row1LabelY + 4, "6. DILATED IOU", 2, accent);

        // Borders
        DrawRectOutline(canvas, outWidth, outHeight, col0 - 2, row0PanelY - 2, panelSize + 4, panelSize + 4, borderCol);
        DrawRectOutline(canvas, outWidth, outHeight, col1 - 2, row0PanelY - 2, panelSize + 4, panelSize + 4, borderCol);
        DrawRectOutline(canvas, outWidth, outHeight, col2 - 2, row0PanelY - 2, panelSize + 4, panelSize + 4, borderCol);
        DrawRectOutline(canvas, outWidth, outHeight, col0 - 2, row1PanelY - 2, panelSize + 4, panelSize + 4, borderCol);
        DrawRectOutline(canvas, outWidth, outHeight, col1 - 2, row1PanelY - 2, panelSize + 4, panelSize + 4, borderCol);
        DrawRectOutline(canvas, outWidth, outHeight, col2 - 2, row1PanelY - 2, panelSize + 4, panelSize + 4, borderCol);

        // Panel 1: User Raw (MNIST) + green ROI rectangle around dominant region
        DrawRawWithRoiPanel(canvas, outWidth, col0, row0PanelY, panelSize, r.UserRawMask, r.DominantRegionBox);

        // Panel 2: User Normalized (white on black)
        DrawBinaryPanel(canvas, outWidth, col1, row0PanelY, panelSize, r.UserNormalized, new Color32(255, 255, 255, 255));

        // Panel 3: User Skeleton (bright cyan)
        DrawBinaryPanel(canvas, outWidth, col2, row0PanelY, panelSize, r.UserSkeleton, new Color32(56, 235, 255, 255));

        // Panel 4: Ref Normalized (white on black)
        DrawBinaryPanel(canvas, outWidth, col0, row1PanelY, panelSize, r.RefNormalized, new Color32(255, 255, 255, 255));

        // Panel 5: Ref Skeleton (bright yellow)
        DrawBinaryPanel(canvas, outWidth, col1, row1PanelY, panelSize, r.RefSkeleton, new Color32(253, 224, 71, 255));

        // Panel 6: Dilated IoU Overlay
        FillDilatedIoUPanel(canvas, outWidth, col2, row1PanelY, panelSize, r);

        // Footer legend
        int footerY = row1PanelY + panelSize + gap;
        FillRect(canvas, outWidth, outHeight, 0, footerY, outWidth, footerHeight, headerBg);
        string legend = $"GREEN:MATCH | BLUE:USER | RED:REF | P:{r.SkeletonPrecision * 100f:F1}% R:{r.SkeletonRecall * 100f:F1}%";
        DrawText(canvas, outWidth, outHeight, gap, footerY + 12, legend, 2, white);

        return FlipVertical(canvas, outWidth, outHeight);
    }

    private static void DrawRawWithRoiPanel(
        Color32[] canvas,
        int canvasWidth,
        int ox,
        int oy,
        int panelSize,
        BinaryImage raw,
        BoundingBox roi)
    {
        Color32 black = new Color32(0, 0, 0, 255);
        Color32 white = new Color32(255, 255, 255, 255);
        Color32 noiseTint = new Color32(239, 68, 68, 255);
        Color32 green = new Color32(34, 197, 94, 255);

        for (int y = 0; y < panelSize; y++)
        {
            int row = (oy + y) * canvasWidth;
            for (int x = 0; x < panelSize; x++)
                canvas[row + ox + x] = black;
        }

        if (!raw.IsValid) return;

        float scale = Mathf.Min((float)panelSize / raw.Width, (float)panelSize / raw.Height);
        int drawW = Mathf.Max(1, Mathf.RoundToInt(raw.Width * scale));
        int drawH = Mathf.Max(1, Mathf.RoundToInt(raw.Height * scale));
        int padX = (panelSize - drawW) / 2;
        int padY = (panelSize - drawH) / 2;

        for (int y = 0; y < drawH; y++)
        {
            int sy = Mathf.Clamp(Mathf.FloorToInt(y / scale), 0, raw.Height - 1);
            int dstRow = (oy + padY + y) * canvasWidth;
            int srcRow = sy * raw.Width;

            for (int x = 0; x < drawW; x++)
            {
                int sx = Mathf.Clamp(Mathf.FloorToInt(x / scale), 0, raw.Width - 1);
                if (raw.Data[srcRow + sx] != 0)
                {
                    bool insideRoi = roi.Valid && sx >= roi.MinX && sx <= roi.MaxX && sy >= roi.MinY && sy <= roi.MaxY;
                    canvas[dstRow + ox + padX + x] = insideRoi ? white : noiseTint;
                }
            }
        }

        if (roi.Valid)
        {
            int rx0 = ox + padX + Mathf.RoundToInt(roi.MinX * scale);
            int ry0 = oy + padY + Mathf.RoundToInt(roi.MinY * scale);
            int rw = Mathf.Max(2, Mathf.RoundToInt(roi.Width * scale));
            int rh = Mathf.Max(2, Mathf.RoundToInt(roi.Height * scale));
            DrawRectOutline(canvas, canvasWidth, canvas.Length / canvasWidth, rx0, ry0, rw, rh, green);
        }
    }

    private static void DrawBinaryPanel(
        Color32[] canvas,
        int canvasWidth,
        int ox,
        int oy,
        int panelSize,
        BinaryImage img,
        Color32 fgColor)
    {
        Color32 black = new Color32(0, 0, 0, 255);
        for (int y = 0; y < panelSize; y++)
        {
            int dstRow = (oy + y) * canvasWidth;
            int sy = img.IsValid ? Mathf.Clamp((y * img.Height) / panelSize, 0, img.Height - 1) : 0;
            int srcRow = sy * img.Width;

            for (int x = 0; x < panelSize; x++)
            {
                if (!img.IsValid)
                {
                    canvas[dstRow + ox + x] = black;
                    continue;
                }

                int sx = Mathf.Clamp((x * img.Width) / panelSize, 0, img.Width - 1);
                canvas[dstRow + ox + x] = img.Data[srcRow + sx] != 0 ? fgColor : black;
            }
        }
    }

    private static void FillDilatedIoUPanel(
        Color32[] canvas,
        int canvasWidth,
        int ox,
        int oy,
        int panelSize,
        GradeResult r)
    {
        Color32 black = new Color32(10, 14, 24, 255);
        Color32 matchGreen = new Color32(34, 197, 94, 255);
        Color32 userBlue = new Color32(59, 130, 246, 255);
        Color32 refRed = new Color32(239, 68, 68, 255);
        Color32 userSkelWhite = new Color32(255, 255, 255, 255);
        Color32 refSkelYellow = new Color32(253, 224, 71, 255);

        bool valid = r.UserDilated.IsValid && r.RefDilated.IsValid;
        int srcW = valid ? r.UserDilated.Width : 1;
        int srcH = valid ? r.UserDilated.Height : 1;

        for (int y = 0; y < panelSize; y++)
        {
            int dstRow = (oy + y) * canvasWidth;
            int sy = valid ? Mathf.Clamp((y * srcH) / panelSize, 0, srcH - 1) : 0;
            int srcRow = sy * srcW;

            for (int x = 0; x < panelSize; x++)
            {
                if (!valid)
                {
                    canvas[dstRow + ox + x] = black;
                    continue;
                }

                int sx = Mathf.Clamp((x * srcW) / panelSize, 0, srcW - 1);
                int idx = srcRow + sx;

                bool uSkel = r.UserSkeleton.IsValid && r.UserSkeleton.Data[idx] != 0;
                bool rSkel = r.RefSkeleton.IsValid && r.RefSkeleton.Data[idx] != 0;
                bool uDil = r.UserDilated.Data[idx] != 0;
                bool rDil = r.RefDilated.Data[idx] != 0;

                Color32 c = black;
                if (uDil && rDil) c = matchGreen;
                else if (uDil) c = userBlue;
                else if (rDil) c = refRed;

                if (rSkel) c = refSkelYellow;
                if (uSkel) c = userSkelWhite;

                canvas[dstRow + ox + x] = c;
            }
        }
    }

    private static Color32[] FlipVertical(Color32[] topDown, int w, int h)
    {
        Color32[] bottomUp = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            Array.Copy(topDown, y * w, bottomUp, (h - 1 - y) * w, w);
        }
        return bottomUp;
    }

    private static void FillRect(Color32[] buf, int w, int h, int x0, int y0, int rw, int rh, Color32 c)
    {
        int xs = Mathf.Max(0, x0);
        int ys = Mathf.Max(0, y0);
        int xe = Mathf.Min(w, x0 + rw);
        int ye = Mathf.Min(h, y0 + rh);
        for (int y = ys; y < ye; y++)
        {
            int row = y * w;
            for (int x = xs; x < xe; x++)
                buf[row + x] = c;
        }
    }

    private static void DrawRectOutline(Color32[] buf, int w, int h, int x0, int y0, int rw, int rh, Color32 c)
    {
        FillRect(buf, w, h, x0, y0, rw, 2, c);
        FillRect(buf, w, h, x0, y0 + rh - 2, rw, 2, c);
        FillRect(buf, w, h, x0, y0, 2, rh, c);
        FillRect(buf, w, h, x0 + rw - 2, y0, 2, rh, c);
    }

    // Minimal 5x7 ASCII bitmap font để ghi nhãn trực tiếp lên ảnh minh chứng PNG (không phụ thuộc OS/font ngoài)
    private static void DrawText(Color32[] buf, int w, int h, int startX, int startY, string text, int scale, Color32 c)
    {
        if (string.IsNullOrEmpty(text)) return;
        int cursorX = startX;
        string upper = text.ToUpperInvariant();

        for (int i = 0; i < upper.Length; i++)
        {
            byte[] glyph = GetGlyph5x7(upper[i]);
            if (glyph != null)
            {
                for (int gy = 0; gy < 7; gy++)
                {
                    byte bits = glyph[gy];
                    for (int gx = 0; gx < 5; gx++)
                    {
                        if ((bits & (1 << (4 - gx))) != 0)
                            FillRect(buf, w, h, cursorX + gx * scale, startY + gy * scale, scale, scale, c);
                    }
                }
            }
            cursorX += 6 * scale;
        }
    }

    private static byte[] GetGlyph5x7(char ch)
    {
        switch (ch)
        {
            case 'A': return new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
            case 'B': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E };
            case 'C': return new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E };
            case 'D': return new byte[] { 0x1E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1E };
            case 'E': return new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F };
            case 'F': return new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 };
            case 'G': return new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F };
            case 'H': return new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
            case 'I': return new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E };
            case 'J': return new byte[] { 0x07, 0x02, 0x02, 0x02, 0x12, 0x12, 0x0C };
            case 'K': return new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 };
            case 'L': return new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F };
            case 'M': return new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 };
            case 'N': return new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 };
            case 'O': return new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
            case 'P': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 };
            case 'Q': return new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D };
            case 'R': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 };
            case 'S': return new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E };
            case 'T': return new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 };
            case 'U': return new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
            case 'V': return new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 };
            case 'W': return new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 };
            case 'X': return new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 };
            case 'Y': return new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 };
            case 'Z': return new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F };
            case '0': return new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E };
            case '1': return new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E };
            case '2': return new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F };
            case '3': return new byte[] { 0x1E, 0x01, 0x01, 0x0E, 0x01, 0x01, 0x1E };
            case '4': return new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 };
            case '5': return new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E };
            case '6': return new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E };
            case '7': return new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 };
            case '8': return new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E };
            case '9': return new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C };
            case '.': return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C };
            case ':': return new byte[] { 0x00, 0x0C, 0x0C, 0x00, 0x0C, 0x0C, 0x00 };
            case '-': return new byte[] { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 };
            case '+': return new byte[] { 0x00, 0x04, 0x04, 0x1F, 0x04, 0x04, 0x00 };
            case '=': return new byte[] { 0x00, 0x00, 0x1F, 0x00, 0x1F, 0x00, 0x00 };
            case '/': return new byte[] { 0x01, 0x02, 0x02, 0x04, 0x08, 0x08, 0x10 };
            case '%': return new byte[] { 0x19, 0x19, 0x02, 0x04, 0x08, 0x13, 0x13 };
            case '|': return new byte[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 };
            case '(': return new byte[] { 0x02, 0x04, 0x08, 0x08, 0x08, 0x04, 0x02 };
            case ')': return new byte[] { 0x08, 0x04, 0x02, 0x02, 0x02, 0x04, 0x08 };
            case '_': return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x1F };
            case '?': return new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x00, 0x04 };
            default: return null;
        }
    }
}
