using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class LetterGradingEvaluator : MonoBehaviour
{
    [Serializable]
    public class LetterReferenceEntry
    {
        public string letterId;
        public Texture2D referenceTexture;
    }

    [Header("Danh sách ảnh mẫu chấm điểm (Assets/DataLetter/Chamdiem)")]
    public List<LetterReferenceEntry> referenceLetters = new List<LetterReferenceEntry>();

    [Header("Tham số xử lý ảnh & Dilated IoU")]
    [Min(64)]
    public int rasterHeight = 256;
    [Min(64)]
    public int canonicalSize = 128;
    [Min(4)]
    public int canonicalPadding = 16;
    [Range(1, 20)]
    public int dilationRadius = 7;
    [Range(0.1f, 0.8f)]
    public float regionMergeGapRatio = 0.35f;
    [Range(0.1f, 0.9f)]
    public float referenceThreshold = 0.55f;

    [Header("Xuất ảnh minh chứng")]
    public bool saveProofImage = true;
    public string proofOutputDirectory = @"D:\BTVN\AR\final_project\VietnameseLetterTracing_Android\test_output_grade";

    private Texture2D lastOverlayTexture;

    void OnDestroy()
    {
        if (lastOverlayTexture != null)
        {
            Destroy(lastOverlayTexture);
            lastOverlayTexture = null;
        }
    }

    public LetterGradingCore.GradeResult EvaluateAndSaveProof(
        string letterId,
        LetterDrawingBoard drawingBoard,
        out Texture2D overlayPreviewTexture)
    {
        overlayPreviewTexture = null;

        if (drawingBoard == null || drawingBoard.StrokeCount == 0)
        {
            return new LetterGradingCore.GradeResult
            {
                Success = false,
                LetterId = letterId,
                ErrorMessage = "Bạn chưa viết nét nào trên bảng!"
            };
        }

        string normalizedId = NormalizeGradingLetterId(letterId);
        if (!TryLoadReferenceBinary(normalizedId, out LetterGradingCore.BinaryImage refBinary, out string loadError))
        {
            return new LetterGradingCore.GradeResult
            {
                Success = false,
                LetterId = normalizedId,
                StrokeCount = drawingBoard.StrokeCount,
                ErrorMessage = loadError
            };
        }

        // 1. Chuyển nét vẽ người dùng thành ảnh chữ trắng nền đen (MNIST-style)
        LetterGradingCore.BinaryImage userRaw = LetterGradingCore.RasterizeStrokesToBinary(
            drawingBoard.Strokes,
            drawingBoard.rectTransform.rect,
            drawingBoard.strokeWidth,
            rasterHeight);

        // 2. Chạy lọc nhiễu + chuẩn hóa + Zhang-Suen Skeletonization + Dilated IoU
        LetterGradingCore.GradeResult result = LetterGradingCore.EvaluateMasks(
            normalizedId,
            userRaw,
            refBinary,
            drawingBoard.StrokeCount,
            canonicalSize,
            canonicalPadding,
            dilationRadius,
            regionMergeGapRatio);

        if (!result.Success)
            return result;

        // 2b. Kiểm tra thứ tự & hướng kéo nét cho học sinh lớp 1 khi tập viết trên máy
        LetterGradingCore.EvaluateStrokeOrderAndDirection(normalizedId, drawingBoard.Strokes, result);

        // 3. Tạo texture xem trước Dilated IoU cho UI kết quả
        overlayPreviewTexture = CreateOverlayPreviewTexture(result);

        // 4. Lưu ảnh minh chứng đầy đủ 6 bước vào thư mục test_output_grade
        if (saveProofImage)
        {
            result.SavedProofPath = SaveProofPng(result);
        }

        Debug.Log(
            $"[LetterGradingEvaluator] Chữ '{result.LetterId}': Dilated IoU = {result.AccuracyPercent:F1}% " +
            $"(Inter={result.IntersectionPixels}, Union={result.UnionPixels}, " +
            $"Prec={result.SkeletonPrecision * 100f:F1}%, Rec={result.SkeletonRecall * 100f:F1}%, " +
            $"NoiseRemoved={result.RemovedNoisePixelCount}px)" +
            (string.IsNullOrEmpty(result.SavedProofPath) ? "" : $" | Proof: {result.SavedProofPath}"));

        return result;
    }

    /// <summary>
    /// Chấm điểm chữ viết tay trên giấy ô ly từ ảnh chụp camera:
    /// 1) Chuyển ảnh về góc 90° (Homography 3x3 nếu góc chụp < 85°).
    /// 2) Chuyển Grayscale (triệt tiêu đường kẻ ô ly) & trích xuất vùng nét chữ.
    /// 3) Chạy đúng pipeline lọc nhiễu -> Chuẩn hóa 128x128 -> Zhang-Suen -> Dilated IoU như viết trên điện thoại.
    /// </summary>
    public LetterGradingCore.GradeResult EvaluateCapturedPaperAndSaveProof(
        string letterId,
        Color32[] cameraPixelsTopToBottom,
        int cameraWidth,
        int cameraHeight,
        Camera arCamera,
        bool hasTablePlane,
        Vector3 tablePoint,
        Vector3 tableNormal,
        Rect videoBackgroundNormViewport,
        out Texture2D overlayPreviewTexture,
        out PaperHandwritingProcessor.PaperProcessOutput paperProcess)
    {
        overlayPreviewTexture = null;
        paperProcess = null;

        string normalizedId = NormalizeGradingLetterId(letterId);
        if (!TryLoadReferenceBinary(normalizedId, out LetterGradingCore.BinaryImage refBinary, out string loadError))
        {
            return new LetterGradingCore.GradeResult
            {
                Success = false,
                LetterId = normalizedId,
                ErrorMessage = loadError
            };
        }

        PaperHandwritingProcessor.PaperProcessConfig cfg = PaperHandwritingProcessor.PaperProcessConfig.Default;
        paperProcess = PaperHandwritingProcessor.ProcessCapturedPaperImage(
            cameraPixelsTopToBottom,
            cameraWidth,
            cameraHeight,
            arCamera,
            hasTablePlane,
            tablePoint,
            tableNormal,
            videoBackgroundNormViewport,
            cfg);

        if (saveProofImage && paperProcess != null && paperProcess.RectifiedColorTopToBottom != null)
        {
            SavePaperPreprocessProofPng(normalizedId, paperProcess);
        }

        if (paperProcess == null || !paperProcess.Success)
        {
            return new LetterGradingCore.GradeResult
            {
                Success = false,
                LetterId = normalizedId,
                ErrorMessage = paperProcess != null && !string.IsNullOrEmpty(paperProcess.ErrorMessage)
                    ? paperProcess.ErrorMessage
                    : "Không tách được nét chữ viết tay trên giấy."
            };
        }

        LetterGradingCore.GradeResult result = LetterGradingCore.EvaluateMasks(
            normalizedId,
            paperProcess.ExtractedInkMask,
            refBinary,
            strokeCount: 1,
            canonicalSize,
            canonicalPadding,
            dilationRadius,
            regionMergeGapRatio);

        if (!result.Success)
            return result;

        overlayPreviewTexture = CreateOverlayPreviewTexture(result);

        if (saveProofImage)
        {
            result.SavedProofPath = SaveProofPng(result, "grade_paper");
        }

        Debug.Log(
            $"[LetterGradingEvaluator][Paper] Chữ '{result.LetterId}': Dilated IoU = {result.AccuracyPercent:F1}% | " +
            $"Angle={paperProcess.MeasuredDownAngleDegrees:F1}° | Rectify={paperProcess.RectificationMethod} | " +
            $"Prec={result.SkeletonPrecision * 100f:F1}%, Rec={result.SkeletonRecall * 100f:F1}%" +
            (string.IsNullOrEmpty(result.SavedProofPath) ? "" : $" | Proof: {result.SavedProofPath}"));

        return result;
    }

    private static string NormalizeGradingLetterId(string letterId)
    {
        string norm = string.IsNullOrEmpty(letterId) ? "a" : letterId.Trim().ToLowerInvariant();
        if (norm == "ă" || norm == "a2") return "aw";
        if (norm == "â" || norm == "a3") return "aa";
        if (norm == "ơ" || norm == "o3") return "ow";
        return norm;
    }

    private bool TryLoadReferenceBinary(string letterId, out LetterGradingCore.BinaryImage refBinary, out string error)
    {
        refBinary = default;
        error = null;

        Texture2D refTex = null;
        bool createdTempTex = false;

        // Ưu tiên 1: Tìm trong danh sách đã gắn trên Inspector (hoạt động trên cả Android và Editor)
        if (referenceLetters != null)
        {
            for (int i = 0; i < referenceLetters.Count; i++)
            {
                LetterReferenceEntry entry = referenceLetters[i];
                if (entry != null &&
                    entry.referenceTexture != null &&
                    string.Equals(entry.letterId, letterId, StringComparison.OrdinalIgnoreCase))
                {
                    refTex = entry.referenceTexture;
                    break;
                }
            }
        }

        // Ưu tiên 1b (Android & Editor): Tự động nạp từ Resources/Chamdiem/word_<letterId> (đảm bảo luôn chạy trên APK)
        if (refTex == null)
        {
            string resKey = (letterId == "ă") ? "aw" : letterId;
            refTex = Resources.Load<Texture2D>($"Chamdiem/word_{resKey}");
        }

        // Ưu tiên 2 (Editor / PC): Tự động đọc trực tiếp từ Assets/DataLetter/Chamdiem/word_<letterId>.jpg|.png
        if (refTex == null)
        {
            string chamdiemDir = Path.Combine(Application.dataPath, "DataLetter", "Chamdiem");
            string[] candidates = new string[]
            {
                Path.Combine(chamdiemDir, $"word_{letterId}.jpg"),
                Path.Combine(chamdiemDir, $"word_{letterId}.jpeg"),
                Path.Combine(chamdiemDir, $"word_{letterId}.png")
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]))
                {
                    byte[] bytes = File.ReadAllBytes(candidates[i]);
                    refTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (refTex.LoadImage(bytes))
                    {
                        createdTempTex = true;
                        break;
                    }
                    Destroy(refTex);
                    refTex = null;
                }
            }
        }

        if (refTex == null)
        {
            error = $"Chưa có ảnh mẫu chấm điểm cho chữ '{letterId}' (Assets/DataLetter/Chamdiem/word_{letterId}.jpg).";
            return false;
        }

        try
        {
            Color32[] pixelsTopToBottom = ReadTextureTopToBottom(refTex, out int w, out int h);
            refBinary = LetterGradingCore.ExtractBinaryFromPixels(pixelsTopToBottom, w, h, referenceThreshold);
            return refBinary.IsValid && refBinary.CountForeground() > 0;
        }
        finally
        {
            if (createdTempTex && refTex != null)
                Destroy(refTex);
        }
    }

    private static Color32[] ReadTextureTopToBottom(Texture2D source, out int width, out int height)
    {
        width = source.width;
        height = source.height;
        Color32[] bottomUp;

        if (source.isReadable)
        {
            bottomUp = source.GetPixels32();
        }
        else
        {
            // Fallback an toàn nếu ảnh mẫu chưa bật Read/Write Enabled trong Import Settings
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;

            Texture2D readable = new Texture2D(width, height, TextureFormat.RGBA32, false);
            readable.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            readable.Apply(false, false);
            bottomUp = readable.GetPixels32();

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(readable);
        }

        Color32[] topDown = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            Array.Copy(bottomUp, (height - 1 - y) * width, topDown, y * width, width);
        }
        return topDown;
    }

    private Texture2D CreateOverlayPreviewTexture(LetterGradingCore.GradeResult result)
    {
        if (lastOverlayTexture != null)
        {
            Destroy(lastOverlayTexture);
            lastOverlayTexture = null;
        }

        Color32[] pixels = LetterGradingCore.RenderDilatedIoUOverlayBottomToTop(result, out int size);
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(pixels);
        tex.Apply(false, false);

        lastOverlayTexture = tex;
        return tex;
    }

    private string SaveProofPng(LetterGradingCore.GradeResult result, string prefix = "grade")
    {
        string targetDir = ResolveProofOutputDirectory();
        if (string.IsNullOrEmpty(targetDir))
            return null;

        Texture2D proofTex = null;
        try
        {
            Directory.CreateDirectory(targetDir);

            Color32[] pixels = LetterGradingCore.RenderProofImageBottomToTop(result, out int w, out int h);
            proofTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            proofTex.SetPixels32(pixels);
            proofTex.Apply(false, false);

            byte[] pngBytes = proofTex.EncodeToPNG();
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string fileName = $"{prefix}_{result.LetterId}_{stamp}.png";
            string fullPath = Path.Combine(targetDir, fileName);

            File.WriteAllBytes(fullPath, pngBytes);
            return fullPath;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[LetterGradingEvaluator] Không thể lưu ảnh minh chứng vào '{targetDir}': {ex.Message}");
            return null;
        }
        finally
        {
            if (proofTex != null)
                Destroy(proofTex);
        }
    }

    private void SavePaperPreprocessProofPng(string letterId, PaperHandwritingProcessor.PaperProcessOutput paperProcess)
    {
        string targetDir = ResolveProofOutputDirectory();
        if (string.IsNullOrEmpty(targetDir))
            return;

        Texture2D tex = null;
        try
        {
            Directory.CreateDirectory(targetDir);
            Color32[] pixels = PaperHandwritingProcessor.RenderPaperPreprocessProofBottomToTop(paperProcess, out int w, out int h);
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string fullPath = Path.Combine(targetDir, $"paper_rectified_{letterId}_{stamp}.png");
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[LetterGradingEvaluator] Không thể lưu ảnh tiền xử lý giấy ô ly: {ex.Message}");
        }
        finally
        {
            if (tex != null)
                Destroy(tex);
        }
    }

    private string ResolveProofOutputDirectory()
    {
#if UNITY_EDITOR || UNITY_STANDALONE_WIN
        if (!string.IsNullOrWhiteSpace(proofOutputDirectory))
            return proofOutputDirectory;
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "test_output_grade"));
#else
        return Path.Combine(Application.persistentDataPath, "test_output_grade");
#endif
    }
}
