using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Xây dựng và quản lý toàn bộ giao diện 2D phong cách nhí nhảnh, chữ to rõ (font Montserrat)
/// dành riêng cho học sinh Lớp 1:
/// 1) Màn hình Chờ (Home - Bé Vui Học Chữ Cái).
/// 2) HUD Quét thẻ AR & Xem model 3D theo vết đổ bóng (không cần menu chọn chữ: đưa thẻ vào là hiện ngay!).
/// 3) Màn hình Chọn chế độ tập viết (Viết trên máy / Viết trên giấy) kèm minh họa thẻ chữ, máy tính bảng, vở ô ly.
/// 4) Nâng cấp Màn hình Viết trên máy: Vở 4 ô ly + Lót nét chữ mẫu mờ có số thứ tự nét + Bật/Tắt mẫu + Xóa viết lại + Hoàn thành.
/// 5) HUD Viết trên giấy: Khung ngắm vở ô ly + Thẻ Mascot hướng dẫn + Thanh trạng thái mặt bàn + 3 nút kẹo ngọt lớn.
/// </summary>
public class PracticeUIBuilder : MonoBehaviour
{
    // 1. Màn hình Chờ (Home)
    public GameObject HomePanel { get; private set; }
    public Button HomeStartButton { get; private set; }

    // 2. HUD Quét thẻ AR
    public TMP_Text ARScanHeaderText { get; private set; }
    public GameObject ARScanTopHomeGroup { get; private set; }
    public Button ARScanHomeButton { get; private set; }
    public GameObject ARScanScreenButtonsGroup { get; private set; }
    public Button ARScanReplayButton { get; private set; }
    public Button ARScanPracticeButton { get; private set; }

    // Nút góc trên phải "Ẩn nút" / "Hiện nút"
    public GameObject ToggleUiButtonsRoot { get; private set; }
    public Button ToggleUiButtonsButton { get; private set; }

    // 3. Màn hình Chọn chế độ viết
    public GameObject PracticeChoicePanel { get; private set; }
    public TMP_Text ChoiceSubtitleText { get; private set; }
    public Image ChoiceCenterCardImage { get; private set; }
    public Button ChoicePhoneButton { get; private set; }
    public Button ChoicePaperButton { get; private set; }
    public Button ChoiceCancelButton { get; private set; }

    // 4. Màn hình Viết trên máy (PhonePractice)
    public TMP_Text PhoneTitleText { get; private set; }
    public Image PhoneTraceGuideImage { get; private set; }
    public Button PhoneBackButton { get; private set; }
    public Button PhoneToggleGuideButton { get; private set; }
    public Button PhoneClearButton { get; private set; }
    public Button PhoneCompleteButton { get; private set; }
    public bool IsTraceGuideVisible { get; private set; } = true;

    // 5. HUD Viết trên giấy (PaperPractice)
    public GameObject PaperPracticeHudPanel { get; private set; }
    public GameObject PaperScreenButtonsGroup { get; private set; }
    public Button PaperCompleteButton { get; private set; }
    public Button PaperRetryButton { get; private set; }
    public Button PaperBackButton { get; private set; }
    public TMP_Text PaperStatusText { get; private set; }
    public GameObject PaperRepositionButtonObject { get; private set; }
    public Button PaperRepositionButton { get; private set; }

    public TMP_FontAsset ResolvedFontAsset => KidsUITheme.BoldFont;

    private static readonly string[] SupportedLetterKeys = { "a", "aw", "aa", "b", "c", "ow" };
    private readonly Dictionary<string, Sprite> cardSpritesByKey = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Sprite> traceGuideSpritesByKey = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
    private bool isInitialized;

    public void Initialize(
        GameObject arHudRoot,
        GameObject existingPracticeButton,
        GameObject existingPhonePracticePanel,
        LetterDrawingBoard drawingBoard,
        Action onStartFromHomeClicked,
        Action onBackToHomeClicked,
        Action onReplayClicked,
        Action onPracticeClicked,
        Action onToggleUiButtonsClicked,
        Action onChoosePhoneClicked,
        Action onChoosePaperClicked,
        Action onCancelChoiceClicked,
        Action onPhoneBackClicked,
        Action onPhoneClearClicked,
        Action onPhoneCompleteClicked,
        Action onPaperCompleteClicked,
        Action onPaperRetryClicked,
        Action onPaperBackClicked,
        Action onPaperRepositionClicked)
    {
        if (isInitialized)
            return;
        isInitialized = true;

        Canvas rootCanvas = ResolveRootCanvas(arHudRoot, existingPracticeButton);
        if (rootCanvas == null)
        {
            Debug.LogError("[PracticeUIBuilder] Không tìm thấy Canvas trong scene!");
            return;
        }

        LoadLetterSprites();
        KidsUITheme.ApplyFontToHierarchy(rootCanvas.transform);

        Transform arHudTransform = arHudRoot != null ? arHudRoot.transform : rootCanvas.transform;

        // 1. HUD Quét thẻ AR ("Trang chủ", tiêu đề hướng dẫn, "Xem lại", "Tập viết")
        BuildARScanHud(arHudTransform, existingPracticeButton, onBackToHomeClicked, onReplayClicked, onPracticeClicked);

        // 2. Nâng cấp Màn hình Viết trên máy (vở 4 ô ly + nét mẫu mờ có số thứ tự nét + 4 nút lớn)
        UpgradePhonePracticePanel(
            existingPhonePracticePanel,
            drawingBoard,
            onPhoneBackClicked,
            onPhoneClearClicked,
            onPhoneCompleteClicked);

        // 3. Màn hình Chọn chế độ tập viết (Viết trên máy / Viết trên giấy)
        BuildPracticeChoicePanel(rootCanvas.transform, onChoosePhoneClicked, onChoosePaperClicked, onCancelChoiceClicked);

        // 4. HUD Viết trên giấy (Khung ngắm vở ô ly + Thẻ Mascot + 3 nút lớn)
        BuildPaperPracticeHudPanel(
            rootCanvas.transform,
            onPaperCompleteClicked,
            onPaperRetryClicked,
            onPaperBackClicked,
            onPaperRepositionClicked);

        // 5. Nút góc trên phải "Ẩn nút" / "Hiện nút"
        BuildTopRightToggleButton(rootCanvas.transform, onToggleUiButtonsClicked);

        // 6. Màn hình Chờ (Home - Bé Vui Học Chữ Cái) đặt trên cùng khi mới mở app
        BuildHomePanel(rootCanvas.transform, onStartFromHomeClicked);
    }

    private void LoadLetterSprites()
    {
        cardSpritesByKey.Clear();
        traceGuideSpritesByKey.Clear();

        for (int i = 0; i < SupportedLetterKeys.Length; i++)
        {
            string key = SupportedLetterKeys[i];
            Sprite traceSp = KidsUITheme.LoadIllustration($"trace_guide_{key}") ?? KidsUITheme.LoadIllustration($"guide_{key}");
            Sprite cardSp = KidsUITheme.LoadIllustration($"card_{key}") ?? KidsUITheme.LoadIllustration($"guide_{key}") ?? traceSp;
            traceGuideSpritesByKey[key] = traceSp;
            cardSpritesByKey[key] = cardSp;
        }
    }

    private static string NormalizeLetterKey(string letterId)
    {
        string norm = string.IsNullOrEmpty(letterId) ? "a" : letterId.Trim().ToLowerInvariant();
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

    private Sprite ResolveCardSprite(string letterId)
    {
        string key = NormalizeLetterKey(letterId);
        if (cardSpritesByKey.TryGetValue(key, out Sprite sp) && sp != null)
            return sp;

        Sprite dynamicSp = KidsUITheme.LoadIllustration($"card_{key}")
            ?? KidsUITheme.LoadIllustration($"guide_{key}")
            ?? KidsUITheme.LoadIllustration($"trace_guide_{key}");
        if (dynamicSp != null)
        {
            cardSpritesByKey[key] = dynamicSp;
            return dynamicSp;
        }

        return cardSpritesByKey.TryGetValue("a", out Sprite fallback) ? fallback : null;
    }

    private Sprite ResolveTraceGuideSprite(string letterId)
    {
        string key = NormalizeLetterKey(letterId);
        if (traceGuideSpritesByKey.TryGetValue(key, out Sprite sp) && sp != null)
            return sp;

        Sprite dynamicSp = KidsUITheme.LoadIllustration($"trace_guide_{key}")
            ?? KidsUITheme.LoadIllustration($"guide_{key}");
        if (dynamicSp != null)
        {
            traceGuideSpritesByKey[key] = dynamicSp;
            return dynamicSp;
        }

        return traceGuideSpritesByKey.TryGetValue("a", out Sprite fallback) ? fallback : null;
    }

    public void UpdateARScanHeader(string letterId, bool hasScanned)
    {
        if (ARScanHeaderText == null)
            return;

        if (!hasScanned || string.IsNullOrEmpty(letterId))
        {
            ARScanHeaderText.text = "Bé hãy đưa thẻ chữ vào camera nhé!";
            return;
        }

        string display = FormatLetterShort(letterId);
        ARScanHeaderText.text = $"Bé quan sát cách viết {display} nhé!";
    }

    public void UpdateToggleUiButtonsVisual(bool areScreenButtonsHidden)
    {
        if (ToggleUiButtonsButton == null)
            return;

        KidsUITheme.UpdateButtonIconAndLabel(
            ToggleUiButtonsButton,
            areScreenButtonsHidden ? "HIỆN NÚT" : "ẨN NÚT",
            areScreenButtonsHidden ? KidsIconType.EyeOpen : KidsIconType.EyeClosed,
            areScreenButtonsHidden ? KidsUITheme.CandyBlue : KidsUITheme.CandySlate);
    }

    public void SetActiveLetterForScreens(string letterId)
    {
        string norm = string.IsNullOrEmpty(letterId) ? "a" : letterId.Trim().ToLowerInvariant();
        string displayUpper = FormatLetterShort(norm).ToUpperInvariant();

        // Cập nhật màn hình chọn chế độ (Màn 4)
        if (ChoiceSubtitleText != null)
            ChoiceSubtitleText.text = $"ĐANG HỌC: {displayUpper}";

        if (ChoiceCenterCardImage != null)
        {
            Sprite cardSp = ResolveCardSprite(norm);
            ChoiceCenterCardImage.sprite = cardSp;
            ChoiceCenterCardImage.enabled = cardSp != null;
        }

        // Cập nhật màn hình viết trên máy (Màn 5)
        if (PhoneTitleText != null)
            PhoneTitleText.text = $"TẬP VIẾT {displayUpper} THEO ĐÚNG THỨ TỰ NÉT";

        if (PhoneTraceGuideImage != null)
        {
            Sprite guideSp = ResolveTraceGuideSprite(norm);
            PhoneTraceGuideImage.sprite = guideSp;
            PhoneTraceGuideImage.gameObject.SetActive(IsTraceGuideVisible && guideSp != null);
        }
    }

    public void SetTraceGuideVisible(bool visible)
    {
        IsTraceGuideVisible = visible;
        if (PhoneTraceGuideImage != null)
            PhoneTraceGuideImage.gameObject.SetActive(visible && PhoneTraceGuideImage.sprite != null);

        if (PhoneToggleGuideButton != null)
        {
            KidsUITheme.UpdateButtonIconAndLabel(
                PhoneToggleGuideButton,
                visible ? "ẨN MẪU" : "HIỆN MẪU",
                visible ? KidsIconType.EyeClosed : KidsIconType.EyeOpen,
                visible ? KidsUITheme.CandyPurple : KidsUITheme.CandyTeal);
        }
    }

    public void ToggleTraceGuide()
    {
        SetTraceGuideVisible(!IsTraceGuideVisible);
    }

    public void SetPaperStatus(string message)
    {
        if (PaperStatusText != null)
            PaperStatusText.text = message ?? string.Empty;
    }

    // =========================================================================
    // 1. MÀN HÌNH CHỜ (HOME - BÉ VUI HỌC CHỮ CÁI)
    // =========================================================================

    private void BuildHomePanel(Transform canvasRoot, Action onStartClicked)
    {
        HomePanel = CreateStretchRect("Panel_1_Home", canvasRoot);
        Image bg = HomePanel.AddComponent<Image>();
        bg.color = KidsUITheme.SkyBg;
        bg.raycastTarget = true;

        KidsUITheme.AddPlayfulBubbles(HomePanel.transform);

        GameObject safeRoot = CreateStretchRect("HomeSafeRoot", HomePanel.transform);
        safeRoot.AddComponent<SafeAreaFitter>();

        // Khung tiêu đề nổi bật phía trên
        GameObject headerCard = CreateRoundedCard("HomeHeaderCard", safeRoot.transform, new Vector2(1180f, 132f), Color.white);
        SetAnchor(headerCard.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f));

        TMP_Text title = KidsUITheme.CreateText(
            "TXT_HomeTitle",
            headerCard.transform,
            "BÉ VUI HỌC CHỮ CÁI LỚP 1",
            58f,
            FontStyles.Bold,
            KidsUITheme.NavyText);
        StretchInside(title.GetComponent<RectTransform>(), 24f, 12f, 24f, 6f);
        title.enableAutoSizing = true;
        title.fontSizeMin = 38f;
        title.fontSizeMax = 58f;

        // Mascot bút chì dễ thương ở chính giữa
        Sprite mascotSp = KidsUITheme.LoadIllustration("mascot");
        if (mascotSp != null)
        {
            GameObject mascotCircle = new GameObject("MascotBackdrop", typeof(RectTransform), typeof(Image));
            mascotCircle.transform.SetParent(safeRoot.transform, false);
            RectTransform mcRt = mascotCircle.GetComponent<RectTransform>();
            mcRt.sizeDelta = new Vector2(370f, 370f);
            mcRt.anchoredPosition = new Vector2(0f, 52f);
            Image mcImg = mascotCircle.GetComponent<Image>();
            mcImg.sprite = KidsUITheme.GetCircleSprite();
            mcImg.color = Color.white;
            mcImg.raycastTarget = false;

            GameObject mascotGo = CreateSpriteImage("MascotHero", safeRoot.transform, mascotSp, new Vector2(330f, 330f));
            mascotGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 56f);
        }

        // Hai thẻ trang trí 2 bên (Chữ A - Con cá & Chữ Ă - Khăn tắm) tạo không khí lớp 1 vui nhộn
        BuildHomeSideBadge(
            safeRoot.transform,
            "Badge_LetterA",
            new Vector2(-500f, 45f),
            new Color(0.87f, 0.95f, 1f, 1f),
            "A a",
            KidsUITheme.CandyBlue,
            KidsUITheme.LoadIllustration("fish"));

        BuildHomeSideBadge(
            safeRoot.transform,
            "Badge_LetterAW",
            new Vector2(500f, 45f),
            new Color(1f, 0.94f, 0.85f, 1f),
            "Ă ă",
            KidsUITheme.CandyOrange,
            KidsUITheme.LoadIllustration("towel"));

        // Phụ đề hướng dẫn ngắn gọn dễ hiểu
        TMP_Text sub = KidsUITheme.CreateText(
            "TXT_HomeSubtitle",
            safeRoot.transform,
            "Quét thẻ chữ AR và cùng tập viết chữ đẹp nhé!",
            34f,
            FontStyles.Bold,
            KidsUITheme.SubText);
        RectTransform subRt = sub.GetComponent<RectTransform>();
        subRt.sizeDelta = new Vector2(1200f, 64f);
        subRt.anchoredPosition = new Vector2(0f, -172f);

        // Nút BẮT ĐẦU thật to ở dưới
        HomeStartButton = KidsUITheme.CreateCandyButton(
            "Btn_StartLearning",
            safeRoot.transform,
            "BẮT ĐẦU TẬP VIẾT",
            KidsUITheme.CandyGreen,
            Color.white,
            new Vector2(560f, 124f),
            42f,
            KidsIconType.Play,
            onStartClicked);
        RectTransform startRt = HomeStartButton.GetComponent<RectTransform>();
        startRt.anchoredPosition = new Vector2(0f, -295f);
    }

    private void BuildHomeSideBadge(
        Transform parent,
        string name,
        Vector2 pos,
        Color cardColor,
        string letterLabel,
        Color textColor,
        Sprite illustration)
    {
        GameObject card = CreateRoundedCard(name, parent, new Vector2(290f, 330f), cardColor);
        card.GetComponent<RectTransform>().anchoredPosition = pos;

        TMP_Text txt = KidsUITheme.CreateText("LetterText", card.transform, letterLabel, 76f, FontStyles.Bold, textColor);
        RectTransform txtRt = txt.GetComponent<RectTransform>();
        txtRt.anchoredPosition = new Vector2(0f, 78f);
        txtRt.sizeDelta = new Vector2(250f, 100f);

        if (illustration != null)
        {
            GameObject illGo = CreateSpriteImage("Illustration", card.transform, illustration, new Vector2(175f, 145f));
            illGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -58f);
        }
    }

    // =========================================================================
    // 2. HUD QUÉT THẺ AR & XEM MODEL 3D THEO VẾT ĐỔ BÓNG
    // =========================================================================

    private void BuildARScanHud(
        Transform arHudTransform,
        GameObject existingPracticeButton,
        Action onBackToHomeClicked,
        Action onReplayClicked,
        Action onPracticeClicked)
    {
        // Ẩn các nút Button_A / Button_AW cũ của Vuforia DefaultObserverEventHandler
        GameObject legacyHolder = new GameObject("LegacyMarkerButtonsHolder", typeof(RectTransform));
        legacyHolder.transform.SetParent(arHudTransform, false);
        legacyHolder.SetActive(false);

        Transform oldBtnA = arHudTransform.Find("Button_A");
        if (oldBtnA != null) oldBtnA.SetParent(legacyHolder.transform, false);

        Transform oldBtnAW = arHudTransform.Find("Button_AW");
        if (oldBtnAW != null) oldBtnAW.SetParent(legacyHolder.transform, false);

        // Thanh tiêu đề hướng dẫn nhỏ gọn dễ thương ở cạnh trên giữa
        GameObject headerBanner = CreateRoundedCard("ARScanHeaderBanner", arHudTransform, new Vector2(920f, 92f), new Color(1f, 1f, 1f, 0.94f));
        SetAnchor(headerBanner.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f));

        ARScanHeaderText = KidsUITheme.CreateText(
            "TXT_ARScanHeader",
            headerBanner.transform,
            "Bé hãy đưa thẻ chữ vào camera nhé!",
            34f,
            FontStyles.Bold,
            KidsUITheme.NavyText);
        StretchInside(ARScanHeaderText.GetComponent<RectTransform>(), 24f, 10f, 24f, 6f);
        ARScanHeaderText.enableAutoSizing = true;
        ARScanHeaderText.fontSizeMin = 24f;
        ARScanHeaderText.fontSizeMax = 35f;

        // Nút góc trên trái: Về Trang chủ
        ARScanTopHomeGroup = CreateStretchRect("ARScanTopHomeGroup", arHudTransform);
        ARScanHomeButton = KidsUITheme.CreateCandyButton(
            "Button_BackHome",
            ARScanTopHomeGroup.transform,
            "TRANG CHỦ",
            KidsUITheme.CandySlate,
            Color.white,
            new Vector2(275f, 92f),
            30f,
            KidsIconType.Home,
            onBackToHomeClicked);
        SetAnchor(ARScanHomeButton.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -20f));

        // Nhóm 2 nút hành động lớn ở đáy màn hình khi đã quét thẻ ("XEM LẠI" & "TẬP VIẾT")
        ARScanScreenButtonsGroup = CreateStretchRect("ARScanScreenButtonsGroup", arHudTransform);

        ARScanReplayButton = KidsUITheme.CreateCandyButton(
            "Button_ReplayUnified",
            ARScanScreenButtonsGroup.transform,
            "XEM LẠI",
            KidsUITheme.CandyTeal,
            Color.white,
            new Vector2(400f, 108f),
            38f,
            KidsIconType.Replay,
            onReplayClicked);
        SetAnchor(ARScanReplayButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-225f, 28f));

        if (existingPracticeButton != null)
        {
            existingPracticeButton.transform.SetParent(ARScanScreenButtonsGroup.transform, false);
            existingPracticeButton.SetActive(true);

            ARScanPracticeButton = existingPracticeButton.GetComponent<Button>();
            KidsUITheme.RestyleExistingButton(
                ARScanPracticeButton,
                "TẬP VIẾT",
                KidsUITheme.CandyGreen,
                Color.white,
                new Vector2(400f, 108f),
                38f,
                KidsIconType.Pencil);

            SetAnchor(existingPracticeButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(225f, 28f));

            if (ARScanPracticeButton != null)
                ARScanPracticeButton.onClick.RemoveAllListeners(); // Giữ persistent event OpenPracticeMode
        }
        else
        {
            ARScanPracticeButton = KidsUITheme.CreateCandyButton(
                "Button_Practice",
                ARScanScreenButtonsGroup.transform,
                "TẬP VIẾT",
                KidsUITheme.CandyGreen,
                Color.white,
                new Vector2(400f, 108f),
                38f,
                KidsIconType.Pencil,
                onPracticeClicked);
            SetAnchor(ARScanPracticeButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(225f, 28f));
        }

        ARScanScreenButtonsGroup.SetActive(false);
    }

    private void BuildTopRightToggleButton(Transform canvasRoot, Action onToggleClicked)
    {
        ToggleUiButtonsRoot = CreateStretchRect("ToggleUiButtonsSafeRoot", canvasRoot);
        ToggleUiButtonsRoot.AddComponent<SafeAreaFitter>();

        ToggleUiButtonsButton = KidsUITheme.CreateCandyButton(
            "Button_ToggleUiButtons",
            ToggleUiButtonsRoot.transform,
            "ẨN NÚT",
            KidsUITheme.CandySlate,
            Color.white,
            new Vector2(255f, 92f),
            30f,
            KidsIconType.EyeClosed,
            onToggleClicked);

        SetAnchor(ToggleUiButtonsButton.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f));
        ToggleUiButtonsRoot.SetActive(false);
    }

    // =========================================================================
    // 3. MÀN HÌNH CHỌN CHẾ ĐỘ VIẾT (MÁY / GIẤY - PHONG CÁCH LETTERTRACINGAR)
    // =========================================================================

    private void BuildPracticeChoicePanel(
        Transform canvasRoot,
        Action onChoosePhoneClicked,
        Action onChoosePaperClicked,
        Action onCancelChoiceClicked)
    {
        PracticeChoicePanel = CreateStretchRect("PracticeChoicePanel", canvasRoot);

        Image backdrop = PracticeChoicePanel.AddComponent<Image>();
        backdrop.color = KidsUITheme.LavenderBg;
        backdrop.raycastTarget = true;

        KidsUITheme.AddPlayfulBubbles(PracticeChoicePanel.transform);

        GameObject safeRoot = CreateStretchRect("ChoiceSafeAreaRoot", PracticeChoicePanel.transform);
        safeRoot.AddComponent<SafeAreaFitter>();

        // Tiêu đề trên cùng
        GameObject headerCard = CreateRoundedCard("ChoiceHeader", safeRoot.transform, new Vector2(1240f, 108f), Color.white);
        SetAnchor(headerCard.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f));

        TMP_Text title = KidsUITheme.CreateText(
            "ChoiceTitleText",
            headerCard.transform,
            "BÉ MUỐN TẬP VIẾT BẰNG CÁCH NÀO?",
            44f,
            FontStyles.Bold,
            KidsUITheme.NavyText);
        StretchInside(title.GetComponent<RectTransform>(), 24f, 10f, 24f, 6f);
        title.enableAutoSizing = true;
        title.fontSizeMin = 30f;
        title.fontSizeMax = 44f;

        // Thẻ chữ đang học ở chính giữa
        GameObject centerCard = CreateRoundedCard("CenterLetterCard", safeRoot.transform, new Vector2(330f, 470f), Color.white);
        centerCard.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -18f);

        ChoiceSubtitleText = KidsUITheme.CreateText(
            "ChoiceSubtitleText",
            centerCard.transform,
            "ĐANG HỌC: CHỮ A",
            23f, // Giảm từ 30f xuống 23f
            FontStyles.Bold,
            KidsUITheme.CandyPurple);
        SetAnchor(ChoiceSubtitleText.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f));
        ChoiceSubtitleText.GetComponent<RectTransform>().sizeDelta = new Vector2(316f, 44f);
        ChoiceSubtitleText.enableAutoSizing = true;
        ChoiceSubtitleText.fontSizeMin = 18f;
        ChoiceSubtitleText.fontSizeMax = 24f;

        GameObject cardImgGo = CreateSpriteImage("Img_CurrentLetterCard", centerCard.transform, ResolveCardSprite("a"), new Vector2(280f, 375f));
        cardImgGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -24f);
        ChoiceCenterCardImage = cardImgGo.GetComponent<Image>();
        ChoiceCenterCardImage.preserveAspect = true;

        // Thẻ bên trái: VIẾT TRÊN MÁY
        ChoicePhoneButton = BuildLargeModeCard(
            safeRoot.transform,
            "Card_ModePhone",
            new Vector2(-530f, -18f),
            new Color(0.86f, 0.94f, 1.00f, 1f),
            KidsUITheme.LoadIllustration("tablet"),
            "VIẾT TRÊN MÁY",
            KidsUITheme.CandyBlue,
            KidsIconType.Phone,
            onChoosePhoneClicked);

        // Thẻ bên phải: VIẾT TRÊN GIẤY
        ChoicePaperButton = BuildLargeModeCard(
            safeRoot.transform,
            "Card_ModePaper",
            new Vector2(530f, -18f),
            new Color(1.00f, 0.94f, 0.84f, 1f),
            KidsUITheme.LoadIllustration("notebook"),
            "VIẾT TRÊN GIẤY",
            KidsUITheme.CandyOrange,
            KidsIconType.Notebook,
            onChoosePaperClicked);

        // Nút Quay lại lớn ở góc dưới trái
        ChoiceCancelButton = KidsUITheme.CreateCandyButton(
            "Button_CancelChoice",
            safeRoot.transform,
            "QUAY LẠI",
            KidsUITheme.CandySlate,
            Color.white,
            new Vector2(300f, 96f),
            34f,
            KidsIconType.Back,
            onCancelChoiceClicked);
        SetAnchor(ChoiceCancelButton.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(32f, 24f));

        PracticeChoicePanel.SetActive(false);
    }

    private Button BuildLargeModeCard(
        Transform parent,
        string name,
        Vector2 pos,
        Color cardBgColor,
        Sprite illustration,
        string modeTitle,
        Color buttonColor,
        KidsIconType iconType,
        Action onClick)
    {
        // Cả tấm thẻ lớn cũng bấm được để bé lớp 1 chạm vào hình hay nút đều nhận!
        GameObject card = CreateRoundedCard(name, parent, new Vector2(490f, 540f), cardBgColor);
        card.GetComponent<RectTransform>().anchoredPosition = pos;
        Image cardImg = card.GetComponent<Image>();
        cardImg.raycastTarget = true;
        Button cardClickBtn = card.AddComponent<Button>();
        cardClickBtn.targetGraphic = cardImg;
        if (onClick != null)
            cardClickBtn.onClick.AddListener(() => onClick.Invoke());

        if (illustration != null)
        {
            GameObject illGo = CreateSpriteImage("Illustration", card.transform, illustration, new Vector2(250f, 220f));
            illGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 115f);
        }

        TMP_Text lbl = KidsUITheme.CreateText("TXT_ModeTitle", card.transform, modeTitle, 40f, FontStyles.Bold, KidsUITheme.NavyText);
        RectTransform lblRt = lbl.GetComponent<RectTransform>();
        lblRt.anchoredPosition = new Vector2(0f, -40f);
        lblRt.sizeDelta = new Vector2(450f, 64f);

        Button actionBtn = KidsUITheme.CreateCandyButton(
            "Btn_SelectMode",
            card.transform,
            "CHỌN NGAY",
            buttonColor,
            Color.white,
            new Vector2(390f, 108f),
            38f,
            iconType,
            onClick);
        actionBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -172f);

        return actionBtn;
    }

    // =========================================================================
    // 4. MÀN HÌNH VIẾT TRÊN MÁY (VỞ 4 Ô LY + NÉT MẪU MỜ + 4 NÚT KẸO NGỌT LỚN)
    // =========================================================================

    private void UpgradePhonePracticePanel(
        GameObject practicePanel,
        LetterDrawingBoard drawingBoard,
        Action onPhoneBackClicked,
        Action onPhoneClearClicked,
        Action onPhoneCompleteClicked)
    {
        if (practicePanel == null)
            return;

        Image panelBg = practicePanel.GetComponent<Image>();
        if (panelBg != null)
            panelBg.color = KidsUITheme.SkyBg;

        KidsUITheme.AddPlayfulBubbles(practicePanel.transform);

        Transform safeRoot = practicePanel.transform.Find("SafeAreaRoot") ?? practicePanel.transform;

        // 1. Tiêu đề trên cùng đặt trong thẻ bo tròn trắng xinh xắn
        Transform titleT = safeRoot.Find("TitleText");
        if (titleT != null)
        {
            GameObject headerBg = CreateRoundedCard("PhoneHeaderCard", safeRoot, new Vector2(1240f, 92f), Color.white);
            headerBg.transform.SetSiblingIndex(0);
            SetAnchor(headerBg.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f));

            titleT.SetParent(headerBg.transform, false);
            PhoneTitleText = titleT.GetComponent<TMP_Text>();
            if (PhoneTitleText != null)
            {
                PhoneTitleText.font = KidsUITheme.BoldFont;
                PhoneTitleText.text = "TẬP VIẾT CHỮ A THEO ĐÚNG THỨ TỰ NÉT";
                PhoneTitleText.fontSize = 38f;
                PhoneTitleText.fontStyle = FontStyles.Bold;
                PhoneTitleText.color = KidsUITheme.NavyText;
                PhoneTitleText.enableAutoSizing = true;
                PhoneTitleText.fontSizeMin = 26f;
                PhoneTitleText.fontSizeMax = 38f;
                StretchInside(titleT.GetComponent<RectTransform>(), 24f, 10f, 24f, 6f);
            }
        }

        // 2. Khung vở 4 ô ly + Lớp nét chữ mẫu mờ có đánh số thứ tự nét
        Transform notebookFrameT = safeRoot.Find("NotebookFrame");
        if (notebookFrameT != null)
        {
            RectTransform nfRt = notebookFrameT.GetComponent<RectTransform>();
            nfRt.anchorMin = Vector2.zero;
            nfRt.anchorMax = Vector2.one;
            nfRt.offsetMin = new Vector2(72f, 138f);
            nfRt.offsetMax = new Vector2(-72f, -118f);

            Image nfImg = notebookFrameT.GetComponent<Image>();
            if (nfImg != null)
            {
                nfImg.sprite = KidsUITheme.GetRoundedCardSprite();
                nfImg.type = Image.Type.Sliced;
                nfImg.color = new Color(0.56f, 0.75f, 0.94f, 1f);
            }

            Transform maskT = notebookFrameT.Find("NotebookMask");
            if (maskT != null)
            {
                RectTransform maskRt = maskT.GetComponent<RectTransform>();
                maskRt.offsetMin = new Vector2(10f, 12f);
                maskRt.offsetMax = new Vector2(-10f, -10f);

                NotebookGridGraphic grid = maskT.GetComponentInChildren<NotebookGridGraphic>(true);
                if (grid != null)
                {
                    // majorRows = 4 giúp 2 đường kẻ đậm nằm đúng tại y = 0.25 và y = 0.75, khớp 100% với chiều cao thân chữ mẫu!
                    grid.majorRows = 4;
                    grid.subDivisions = 4;
                    grid.SetVerticesDirty();
                }

                // Chèn lớp ảnh nét chữ mẫu mờ ngay trên lưới ô ly và ngay dưới bảng vẽ cảm ứng DrawingBoard
                GameObject guideGo = new GameObject("TraceGuideOverlay", typeof(RectTransform), typeof(Image));
                guideGo.transform.SetParent(maskT, false);
                guideGo.transform.SetSiblingIndex(1);

                RectTransform guideRt = guideGo.GetComponent<RectTransform>();
                guideRt.anchorMin = Vector2.zero;
                guideRt.anchorMax = Vector2.one;
                guideRt.offsetMin = Vector2.zero;
                guideRt.offsetMax = Vector2.zero;

                PhoneTraceGuideImage = guideGo.GetComponent<Image>();
                PhoneTraceGuideImage.sprite = ResolveTraceGuideSprite("a");
                PhoneTraceGuideImage.preserveAspect = true;
                PhoneTraceGuideImage.color = Color.white;
                PhoneTraceGuideImage.raycastTarget = false;
            }
        }

        if (drawingBoard != null)
        {
            drawingBoard.strokeWidth = 22f;
            drawingBoard.strokeColor = new Color(0.11f, 0.27f, 0.68f, 1f);
        }

        // 3. Hàng 4 nút điều khiển lớn, bo tròn nhí nhảnh ở đáy màn hình:
        // [ <- QUAY LẠI ]   [ ẨN MẪU ]   [ XÓA VIẾT LẠI ]   [ HOÀN THÀNH ]
        PhoneBackButton = KidsUITheme.CreateCandyButton(
            "Button_PhoneBack",
            safeRoot,
            "QUAY LẠI",
            KidsUITheme.CandySlate,
            Color.white,
            new Vector2(310f, 102f),
            33f,
            KidsIconType.Back,
            onPhoneBackClicked);
        SetAnchor(PhoneBackButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-650f, 18f));

        PhoneToggleGuideButton = KidsUITheme.CreateCandyButton(
            "Button_ToggleGuide",
            safeRoot,
            "ẨN MẪU",
            KidsUITheme.CandyPurple,
            Color.white,
            new Vector2(330f, 102f),
            33f,
            KidsIconType.EyeClosed,
            ToggleTraceGuide);
        SetAnchor(PhoneToggleGuideButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-295f, 18f));

        PhoneClearButton = KidsUITheme.CreateCandyButton(
            "Button_ClearStrokes",
            safeRoot,
            "XÓA VIẾT LẠI",
            KidsUITheme.CandyPink,
            Color.white,
            new Vector2(385f, 102f),
            33f,
            KidsIconType.Eraser,
            onPhoneClearClicked);
        SetAnchor(PhoneClearButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(95f, 18f));

        Transform existingCompleteT = safeRoot.Find("Button_Complete");
        if (existingCompleteT != null)
        {
            PhoneCompleteButton = existingCompleteT.GetComponent<Button>();
            KidsUITheme.RestyleExistingButton(
                PhoneCompleteButton,
                "HOÀN THÀNH",
                KidsUITheme.CandyGreen,
                Color.white,
                new Vector2(420f, 106f),
                36f,
                KidsIconType.Check);
            SetAnchor(existingCompleteT.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(535f, 18f));
        }
        else
        {
            PhoneCompleteButton = KidsUITheme.CreateCandyButton(
                "Button_Complete",
                safeRoot,
                "HOÀN THÀNH",
                KidsUITheme.CandyGreen,
                Color.white,
                new Vector2(420f, 106f),
                36f,
                KidsIconType.Check,
                onPhoneCompleteClicked);
            SetAnchor(PhoneCompleteButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(535f, 18f));
        }
    }

    // =========================================================================
    // 5. HUD VIẾT TRÊN GIẤY (KHUNG NGẮM Ô LY + THẺ MASCOT + 3 NÚT KẸO NGỌT LỚN)
    // =========================================================================

    private void BuildPaperPracticeHudPanel(
        Transform canvasRoot,
        Action onPaperCompleteClicked,
        Action onPaperRetryClicked,
        Action onPaperBackClicked,
        Action onPaperRepositionClicked)
    {
        PaperPracticeHudPanel = CreateStretchRect("PaperPracticeHudPanel", canvasRoot);
        PaperPracticeHudPanel.AddComponent<SafeAreaFitter>();

        // 1. Khung ngắm vùng chữ viết ở giữa màn hình
        BuildPaperCaptureGuideFrame(PaperPracticeHudPanel.transform);

        // 2. Thanh trạng thái Ground Plane sáng rõ, thân thiện với bé lớp 1 ở cạnh trên giữa
        GameObject statusCard = CreateRoundedCard("PaperStatusBanner", PaperPracticeHudPanel.transform, new Vector2(1020f, 92f), new Color(1f, 1f, 1f, 0.94f));
        SetAnchor(statusCard.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f));

        PaperStatusText = KidsUITheme.CreateText(
            "PaperStatusText",
            statusCard.transform,
            "Hướng camera xuống mặt bàn để đặt 3 nút AR nhé...",
            28f,
            FontStyles.Bold,
            KidsUITheme.NavyText);
        StretchInside(PaperStatusText.GetComponent<RectTransform>(), 24f, 10f, 24f, 6f);
        PaperStatusText.enableAutoSizing = true;
        PaperStatusText.fontSizeMin = 20f;
        PaperStatusText.fontSizeMax = 30f;

        // 3. Nhóm các nút 2D và thẻ hướng dẫn (ẩn đi khi bấm "Ẩn nút" để trống thoáng cho Hand Tracking)
        PaperScreenButtonsGroup = CreateStretchRect("PaperScreenButtonsGroup", PaperPracticeHudPanel.transform);

        // Thẻ hướng dẫn Mascot nhỏ xinh bên phải (kế thừa từ Panel 6 của LetterTracingAR, gọn gàng không che khung ngắm)
        GameObject guideCard = CreateRoundedCard("PaperInstructionCard", PaperScreenButtonsGroup.transform, new Vector2(350f, 360f), new Color(1f, 0.98f, 0.93f, 0.94f));
        SetAnchor(guideCard.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, 20f));

        Sprite mascotSp = KidsUITheme.LoadIllustration("mascot");
        if (mascotSp != null)
        {
            GameObject mGo = CreateSpriteImage("MascotGuide", guideCard.transform, mascotSp, new Vector2(105f, 105f));
            mGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 105f);
        }

        TMP_Text guideTxt = KidsUITheme.CreateText(
            "TXT_PaperSteps",
            guideCard.transform,
            "HƯỚNG DẪN BÉ\n1. Viết chữ vào vở ô ly.\n2. Đưa chữ vào khung giữa.\n3. Bấm HOÀN THÀNH.",
            24f,
            FontStyles.Bold,
            KidsUITheme.NavyText,
            TextAlignmentOptions.Center);
        RectTransform gtRt = guideTxt.GetComponent<RectTransform>();
        gtRt.anchoredPosition = new Vector2(0f, -45f);
        gtRt.sizeDelta = new Vector2(315f, 200f);

        // Nút góc trên trái: Đặt lại vị trí 3 nút AR trên bàn
        PaperRepositionButton = KidsUITheme.CreateCandyButton(
            "Button_RepositionTableAR",
            PaperScreenButtonsGroup.transform,
            "ĐẶT LẠI NÚT AR",
            KidsUITheme.CandyPurple,
            Color.white,
            new Vector2(310f, 92f),
            27f,
            KidsIconType.Pin,
            onPaperRepositionClicked);
        SetAnchor(PaperRepositionButton.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -20f));
        PaperRepositionButtonObject = PaperRepositionButton.gameObject;
        PaperRepositionButtonObject.SetActive(false);

        // 3 nút hành động lớn ở đáy màn hình: QUAY LẠI | THỬ LẠI | HOÀN THÀNH
        PaperBackButton = KidsUITheme.CreateCandyButton(
            "Button_PaperBack",
            PaperScreenButtonsGroup.transform,
            "QUAY LẠI",
            KidsUITheme.CandySlate,
            Color.white,
            new Vector2(345f, 106f),
            35f,
            KidsIconType.Back,
            onPaperBackClicked);
        SetAnchor(PaperBackButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-415f, 24f));

        PaperRetryButton = KidsUITheme.CreateCandyButton(
            "Button_PaperRetry",
            PaperScreenButtonsGroup.transform,
            "THỬ LẠI",
            KidsUITheme.CandyOrange,
            Color.white,
            new Vector2(345f, 106f),
            35f,
            KidsIconType.Replay,
            onPaperRetryClicked);
        SetAnchor(PaperRetryButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-20f, 24f));

        PaperCompleteButton = KidsUITheme.CreateCandyButton(
            "Button_PaperComplete",
            PaperScreenButtonsGroup.transform,
            "HOÀN THÀNH",
            KidsUITheme.CandyGreen,
            Color.white,
            new Vector2(400f, 106f),
            36f,
            KidsIconType.Check,
            onPaperCompleteClicked);
        SetAnchor(PaperCompleteButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(405f, 24f));

        PaperPracticeHudPanel.SetActive(false);
    }

    private void BuildPaperCaptureGuideFrame(Transform parent)
    {
        GameObject frameRoot = new GameObject("PaperCaptureGuideFrame", typeof(RectTransform));
        frameRoot.transform.SetParent(parent, false);
        RectTransform rt = frameRoot.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(-40f, 18f);
        rt.sizeDelta = new Vector2(540f, 540f);

        Color bracketColor = new Color(0.24f, 0.88f, 0.48f, 0.95f);
        const float armLen = 68f;
        const float thick = 10f;

        CreateGuideBar(frameRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(armLen, thick), bracketColor);
        CreateGuideBar(frameRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(thick, armLen), bracketColor);

        CreateGuideBar(frameRoot.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(armLen, thick), bracketColor);
        CreateGuideBar(frameRoot.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(thick, armLen), bracketColor);

        CreateGuideBar(frameRoot.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(armLen, thick), bracketColor);
        CreateGuideBar(frameRoot.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(thick, armLen), bracketColor);

        CreateGuideBar(frameRoot.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(armLen, thick), bracketColor);
        CreateGuideBar(frameRoot.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(thick, armLen), bracketColor);

        // Nhãn nhắc nhẹ dưới đáy khung ngắm
        GameObject tagPill = new GameObject("FrameHintPill", typeof(RectTransform), typeof(Image));
        tagPill.transform.SetParent(frameRoot.transform, false);
        RectTransform tagRt = tagPill.GetComponent<RectTransform>();
        SetAnchor(tagRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f));
        tagRt.sizeDelta = new Vector2(480f, 52f);

        Image tagImg = tagPill.GetComponent<Image>();
        tagImg.sprite = KidsUITheme.GetSoftPillFlatSprite();
        tagImg.type = Image.Type.Sliced;
        tagImg.color = new Color(0.10f, 0.22f, 0.36f, 0.72f);
        tagImg.raycastTarget = false;

        TMP_Text hintTxt = KidsUITheme.CreateText("HintText", tagPill.transform, "Đặt vở ô ly vào khung này", 26f, FontStyles.Bold, Color.white);
        StretchInside(hintTxt.GetComponent<RectTransform>(), 12f, 4f, 12f, 4f);
    }

    private void CreateGuideBar(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color col)
    {
        GameObject bar = new GameObject("Bracket", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(parent, false);
        RectTransform rt = bar.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = bar.GetComponent<Image>();
        img.color = col;
        img.raycastTarget = false;
    }

    // =========================================================================
    // HÀM TIỆN ÍCH DỰNG UI
    // =========================================================================

    private Canvas ResolveRootCanvas(GameObject arHudRoot, GameObject existingPracticeButton)
    {
        if (arHudRoot != null)
        {
            Canvas c = arHudRoot.GetComponentInParent<Canvas>(true);
            if (c != null) return c.rootCanvas;
        }
        if (existingPracticeButton != null)
        {
            Canvas c = existingPracticeButton.GetComponentInParent<Canvas>(true);
            if (c != null) return c.rootCanvas;
        }
        return FindAnyObjectByType<Canvas>();
    }

    private static GameObject CreateStretchRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return go;
    }

    private static GameObject CreateRoundedCard(string name, Transform parent, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.sprite = KidsUITheme.GetRoundedCardSprite();
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        return go;
    }

    private static GameObject CreateSpriteImage(string name, Transform parent, Sprite sprite, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = Color.white;
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.enabled = sprite != null;
        return go;
    }

    private static void SetAnchor(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 anchoredPos)
    {
        if (rt == null) return;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
    }

    private static void StretchInside(RectTransform rt, float left, float bottom, float right, float top)
    {
        if (rt == null) return;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    private static string FormatLetterShort(string letterId)
    {
        if (string.IsNullOrEmpty(letterId)) return "chữ cái";
        switch (letterId.Trim().ToLowerInvariant())
        {
            case "a": return "chữ a";
            case "a2":
            case "aw":
            case "ă": return "chữ ă";
            case "a3":
            case "aa":
            case "â": return "chữ â";
            case "o3":
            case "ow":
            case "ơ": return "chữ ơ";
            case "b": return "chữ b";
            case "c": return "chữ c";
            default: return $"chữ {letterId}";
        }
    }
}
