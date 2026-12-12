using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn hình Kết quả chấm điểm dành cho học sinh Lớp 1:
/// Kết hợp giao diện khen thưởng Cúp vàng + 1-3 Ngôi sao động + Điểm % to rõ (từ LetterTracingAR)
/// với khung ảnh đối chiếu nét viết Dilated IoU + nhận xét thứ tự nét + 2 nút kẹo ngọt lớn (Viết lại & Chọn chữ khác).
/// </summary>
public class GradeResultUI : MonoBehaviour
{
    [Header("Thành phần hiển thị kết quả chấm điểm")]
    public GameObject panelRoot;
    public TMP_Text titleText;
    public TMP_Text scoreText;
    public TMP_Text feedbackText;
    public TMP_Text detailText;
    public RawImage previewImage;

    [Header("Màu theo mức độ chính xác")]
    public Color highScoreColor = new Color(0.20f, 0.72f, 0.34f, 1f);
    public Color mediumScoreColor = new Color(0.95f, 0.56f, 0.14f, 1f);
    public Color lowScoreColor = new Color(0.92f, 0.34f, 0.42f, 1f);

    private Image trophyImage;
    private readonly Image[] starImages = new Image[3];
    private Image tipBadgeBg;
    private bool isStyledForKids;

    public void ConfigureKidsCallbacks(Action onRetry, Action onScanOtherLetter)
    {
        EnsureCuteKidsLayout(onRetry, onScanOtherLetter);
    }

    private void EnsureCuteKidsLayout(Action onRetry = null, Action onScanOtherLetter = null)
    {
        if (isStyledForKids)
            return;

        if (panelRoot == null)
            panelRoot = gameObject;

        isStyledForKids = true;

        // Nền màn hình khen thưởng màu kem ấm áp phủ kín + bong bóng trang trí
        Image rootBg = panelRoot.GetComponent<Image>();
        if (rootBg != null)
        {
            rootBg.color = new Color(1.00f, 0.973f, 0.910f, 0.97f);
            rootBg.raycastTarget = true;
        }
        KidsUITheme.AddPlayfulBubbles(panelRoot.transform);

        Transform cardT = panelRoot.transform.Find("ResultCard");
        if (cardT == null)
            return;

        RectTransform cardRt = cardT.GetComponent<RectTransform>();
        if (cardRt != null)
        {
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = new Vector2(1480f, 880f);
        }

        Image cardImg = cardT.GetComponent<Image>();
        if (cardImg != null)
        {
            cardImg.sprite = KidsUITheme.GetRoundedCardSprite();
            cardImg.type = Image.Type.Sliced;
            cardImg.color = Color.white;
        }

        // 1. Tiêu đề trên cùng
        if (titleText != null)
        {
            titleText.font = KidsUITheme.BoldFont;
            titleText.fontSize = 50f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = new Color(0.89f, 0.58f, 0.14f, 1f);
            titleText.alignment = TextAlignmentOptions.Center;

            RectTransform tRt = titleText.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.05f, 1f);
            tRt.anchorMax = new Vector2(0.95f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -24f);
            tRt.sizeDelta = new Vector2(0f, 74f);
        }

        // 2. Cột trái: Cúp vàng + 3 Ngôi sao + Điểm % thật to
        Sprite trophySprite = KidsUITheme.LoadIllustration("trophy");
        GameObject trophyGo = new GameObject("KidsTrophy", typeof(RectTransform), typeof(Image));
        trophyGo.transform.SetParent(cardT, false);
        RectTransform trophyRt = trophyGo.GetComponent<RectTransform>();
        trophyRt.anchorMin = new Vector2(0.5f, 0.5f);
        trophyRt.anchorMax = new Vector2(0.5f, 0.5f);
        trophyRt.pivot = new Vector2(0.5f, 0.5f);
        trophyRt.anchoredPosition = new Vector2(-430f, 195f);
        trophyRt.sizeDelta = new Vector2(210f, 195f);

        trophyImage = trophyGo.GetComponent<Image>();
        trophyImage.sprite = trophySprite != null ? trophySprite : KidsUITheme.GetIconSprite(KidsIconType.Star);
        trophyImage.color = trophySprite != null ? Color.white : KidsUITheme.StarGold;
        trophyImage.preserveAspect = true;
        trophyImage.raycastTarget = false;

        // 3 Ngôi sao lớn
        Sprite starSp = KidsUITheme.GetIconSprite(KidsIconType.Star);
        for (int i = 0; i < 3; i++)
        {
            GameObject starGo = new GameObject($"KidsStar_{i}", typeof(RectTransform), typeof(Image));
            starGo.transform.SetParent(cardT, false);
            RectTransform sRt = starGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.5f, 0.5f);
            sRt.anchorMax = new Vector2(0.5f, 0.5f);
            sRt.pivot = new Vector2(0.5f, 0.5f);
            float yLift = (i == 1) ? 14f : 0f;
            sRt.anchoredPosition = new Vector2(-430f + (i - 1) * 108f, 38f + yLift);
            float sz = (i == 1) ? 98f : 86f;
            sRt.sizeDelta = new Vector2(sz, sz);

            Image sImg = starGo.GetComponent<Image>();
            sImg.sprite = starSp;
            sImg.color = KidsUITheme.StarGold;
            sImg.preserveAspect = true;
            sImg.raycastTarget = false;
            starImages[i] = sImg;
        }

        if (scoreText != null)
        {
            scoreText.font = KidsUITheme.BoldFont;
            scoreText.fontSize = 112f;
            scoreText.fontStyle = FontStyles.Bold;
            scoreText.alignment = TextAlignmentOptions.Center;

            RectTransform scRt = scoreText.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0.5f, 0.5f);
            scRt.anchorMax = new Vector2(0.5f, 0.5f);
            scRt.pivot = new Vector2(0.5f, 0.5f);
            scRt.anchoredPosition = new Vector2(-430f, -105f);
            scRt.sizeDelta = new Vector2(460f, 145f);
        }

        // 3. Cột giữa-phải: Khung ảnh đối chiếu nét chữ + Lời khen + Mẹo thứ tự nét
        Transform previewFrameT = cardT.Find("PreviewFrame");
        if (previewFrameT != null)
        {
            RectTransform pfRt = previewFrameT.GetComponent<RectTransform>();
            pfRt.anchorMin = new Vector2(0.5f, 0.5f);
            pfRt.anchorMax = new Vector2(0.5f, 0.5f);
            pfRt.pivot = new Vector2(0.5f, 0.5f);
            pfRt.anchoredPosition = new Vector2(20f, 85f);
            pfRt.sizeDelta = new Vector2(340f, 340f);

            Image pfImg = previewFrameT.GetComponent<Image>();
            if (pfImg != null)
            {
                pfImg.sprite = KidsUITheme.GetRoundedCardSprite();
                pfImg.type = Image.Type.Sliced;
                pfImg.color = new Color(0.76f, 0.85f, 0.95f, 1f);
            }
        }

        Transform legendT = cardT.Find("PreviewLegendText");
        if (legendT != null)
        {
            RectTransform lgRt = legendT.GetComponent<RectTransform>();
            lgRt.anchorMin = new Vector2(0.5f, 0.5f);
            lgRt.anchorMax = new Vector2(0.5f, 0.5f);
            lgRt.pivot = new Vector2(0.5f, 0.5f);
            lgRt.anchoredPosition = new Vector2(20f, -112f);
            lgRt.sizeDelta = new Vector2(440f, 54f);

            TMP_Text lgTmp = legendT.GetComponent<TMP_Text>();
            if (lgTmp != null)
            {
                lgTmp.font = KidsUITheme.BoldFont;
                lgTmp.fontSize = 22f;
                lgTmp.color = KidsUITheme.SubText;
                lgTmp.text = "Xanh lá: Đúng nét  •  Đỏ: Mẫu chữ";
            }
        }

        // Lời khen to bên phải
        if (feedbackText != null)
        {
            feedbackText.font = KidsUITheme.BoldFont;
            feedbackText.fontSize = 38f;
            feedbackText.fontStyle = FontStyles.Bold;
            feedbackText.color = KidsUITheme.NavyText;
            feedbackText.alignment = TextAlignmentOptions.Center;
            feedbackText.enableAutoSizing = true;
            feedbackText.fontSizeMin = 26f;
            feedbackText.fontSizeMax = 38f;

            RectTransform fbRt = feedbackText.GetComponent<RectTransform>();
            fbRt.anchorMin = new Vector2(0.5f, 0.5f);
            fbRt.anchorMax = new Vector2(0.5f, 0.5f);
            fbRt.pivot = new Vector2(0.5f, 0.5f);
            fbRt.anchoredPosition = new Vector2(455f, 145f);
            fbRt.sizeDelta = new Vector2(470f, 150f);
        }

        // Thẻ bo tròn đựng lời nhắc thứ tự nét / chi tiết điểm
        GameObject badgeGo = new GameObject("StrokeTipBadge", typeof(RectTransform), typeof(Image));
        badgeGo.transform.SetParent(cardT, false);
        RectTransform badgeRt = badgeGo.GetComponent<RectTransform>();
        badgeRt.anchorMin = new Vector2(0.5f, 0.5f);
        badgeRt.anchorMax = new Vector2(0.5f, 0.5f);
        badgeRt.pivot = new Vector2(0.5f, 0.5f);
        badgeRt.anchoredPosition = new Vector2(455f, -35f);
        badgeRt.sizeDelta = new Vector2(470f, 175f);

        tipBadgeBg = badgeGo.GetComponent<Image>();
        tipBadgeBg.sprite = KidsUITheme.GetSoftPillFlatSprite();
        tipBadgeBg.type = Image.Type.Sliced;
        tipBadgeBg.color = new Color(0.92f, 0.97f, 1.00f, 1f);
        tipBadgeBg.raycastTarget = false;

        if (detailText != null)
        {
            detailText.transform.SetParent(badgeGo.transform, false);
            detailText.font = KidsUITheme.BoldFont;
            detailText.fontSize = 27f;
            detailText.fontStyle = FontStyles.Bold;
            detailText.color = KidsUITheme.NavyText;
            detailText.alignment = TextAlignmentOptions.Center;
            detailText.enableAutoSizing = true;
            detailText.fontSizeMin = 20f;
            detailText.fontSizeMax = 28f;

            RectTransform dtRt = detailText.GetComponent<RectTransform>();
            dtRt.anchorMin = new Vector2(0.06f, 0.08f);
            dtRt.anchorMax = new Vector2(0.94f, 0.92f);
            dtRt.offsetMin = Vector2.zero;
            dtRt.offsetMax = Vector2.zero;
        }

        // 4. Hai nút bấm kẹo ngọt thật to ở đáy thẻ: "VIẾT LẠI" & "CHỌN CHỮ KHÁC"
        Transform retryBtnT = cardT.Find("Button_Retry");
        if (retryBtnT != null)
        {
            Button retryBtn = retryBtnT.GetComponent<Button>();
            KidsUITheme.RestyleExistingButton(
                retryBtn,
                "VIẾT LẠI",
                KidsUITheme.CandyOrange,
                Color.white,
                new Vector2(410f, 108f),
                36f,
                KidsIconType.Replay);

            RectTransform rbRt = retryBtnT.GetComponent<RectTransform>();
            rbRt.anchorMin = new Vector2(0.5f, 0f);
            rbRt.anchorMax = new Vector2(0.5f, 0f);
            rbRt.pivot = new Vector2(0.5f, 0f);
            rbRt.anchoredPosition = new Vector2(-235f, 36f);

            if (onRetry != null && retryBtn != null)
            {
                retryBtn.onClick.RemoveAllListeners();
                retryBtn.onClick.AddListener(() => onRetry.Invoke());
            }
        }

        Transform backBtnT = cardT.Find("Button_BackAR");
        if (backBtnT != null)
        {
            Button backBtn = backBtnT.GetComponent<Button>();
            KidsUITheme.RestyleExistingButton(
                backBtn,
                "CHỌN CHỮ KHÁC",
                KidsUITheme.CandyBlue,
                Color.white,
                new Vector2(460f, 108f),
                36f,
                KidsIconType.Camera);

            RectTransform bbRt = backBtnT.GetComponent<RectTransform>();
            bbRt.anchorMin = new Vector2(0.5f, 0f);
            bbRt.anchorMax = new Vector2(0.5f, 0f);
            bbRt.pivot = new Vector2(0.5f, 0f);
            bbRt.anchoredPosition = new Vector2(235f, 36f);

            if (onScanOtherLetter != null && backBtn != null)
            {
                backBtn.onClick.RemoveAllListeners();
                backBtn.onClick.AddListener(() => onScanOtherLetter.Invoke());
            }
        }
    }

    public void ShowResult(LetterGradingCore.GradeResult result, Texture2D overlayTexture)
    {
        EnsureCuteKidsLayout();

        if (panelRoot != null)
        {
            panelRoot.SetActive(true);
            panelRoot.transform.SetAsLastSibling();
        }

        if (result == null || !result.Success)
        {
            if (titleText != null)
                titleText.text = "BÉ THỬ LẠI NHÉ!";

            if (scoreText != null)
            {
                scoreText.text = "--%";
                scoreText.color = lowScoreColor;
            }

            SetStarsVisual(0);

            if (feedbackText != null)
            {
                feedbackText.text = result != null && !string.IsNullOrEmpty(result.ErrorMessage)
                    ? result.ErrorMessage
                    : "Chưa đọc được chữ viết của bé.";
            }

            if (detailText != null)
                detailText.text = "Bé hãy viết chữ thật rõ rồi bấm Hoàn thành nhé!";

            if (tipBadgeBg != null)
                tipBadgeBg.color = new Color(1.00f, 0.93f, 0.93f, 1f);

            if (previewImage != null)
            {
                previewImage.texture = null;
                previewImage.color = new Color(0.92f, 0.94f, 0.97f, 1f);
            }
            return;
        }

        float pct = result.AccuracyPercent;
        int stars = result.EarnedStars > 0
            ? result.EarnedStars
            : LetterGradingCore.ComputeStars(pct, !result.HasStrokeOrderCheck || result.IsStrokeOrderCorrect);

        if (titleText != null)
            titleText.text = "ĐÁNH GIÁ ĐỘ CHÍNH XÁC";

        if (scoreText != null)
        {
            scoreText.text = $"{pct:F0}%";
            scoreText.color = pct >= 78f ? highScoreColor : (pct >= 48f ? mediumScoreColor : lowScoreColor);
        }

        SetStarsVisual(stars);

        if (feedbackText != null)
        {
            if (pct >= 80f && (!result.HasStrokeOrderCheck || result.IsStrokeOrderCorrect))
                feedbackText.text = "Xuất sắc quá!\nBé viết chữ rất tròn và đẹp!";
            else if (pct >= 80f)
                feedbackText.text = "Dáng chữ rất đẹp rồi!\nBé lưu ý thêm thứ tự nét nhé!";
            else if (pct >= 55f)
                feedbackText.text = "Giỏi lắm!\nBé luyện thêm chút nữa là tuyệt vời!";
            else
                feedbackText.text = "Bé cố lên nhé!\nHãy nhìn nét mẫu rồi thử viết lại nào!";
        }

        if (detailText != null)
        {
            if (result.HasStrokeOrderCheck && !string.IsNullOrEmpty(result.StrokeOrderFeedback))
            {
                detailText.text = result.StrokeOrderFeedback;
                if (tipBadgeBg != null)
                {
                    tipBadgeBg.color = result.IsStrokeOrderCorrect
                        ? new Color(0.89f, 0.98f, 0.91f, 1f)
                        : new Color(1.00f, 0.95f, 0.85f, 1f);
                }
            }
            else
            {
                detailText.text = $"Độ khớp nét chữ: {pct:F1}%";
                if (tipBadgeBg != null)
                    tipBadgeBg.color = new Color(0.92f, 0.97f, 1.00f, 1f);
            }
        }

        if (previewImage != null)
        {
            previewImage.texture = overlayTexture;
            previewImage.color = Color.white;
        }
    }

    private void SetStarsVisual(int earnedCount)
    {
        for (int i = 0; i < starImages.Length; i++)
        {
            if (starImages[i] == null) continue;
            bool earned = i < earnedCount;
            starImages[i].color = earned ? KidsUITheme.StarGold : KidsUITheme.StarMuted;
            starImages[i].transform.localScale = earned ? Vector3.one : (Vector3.one * 0.88f);
        }
    }

    public void Hide()
    {
        if (panelRoot != null)
            panelRoot.SetActive(false);
    }
}
