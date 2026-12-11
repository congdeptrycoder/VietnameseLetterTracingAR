using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine.EventSystems;
using System.IO;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public class UIWorkflowBuilder : EditorWindow
{
    // =========================================================
    // 1. TÀI NGUYÊN HÌNH ẢNH VÀ FONT
    // =========================================================

    [Header("Hình minh họa")]
    [SerializeField] private Sprite mascot;
    [SerializeField] private Sprite fish;
    [SerializeField] private Sprite towel;
    [SerializeField] private Sprite tablet;
    [SerializeField] private Sprite notebook;
    [SerializeField] private Sprite pencil;
    [SerializeField] private Sprite trophy;
    [SerializeField] private Sprite star;

    [Header("Nét chữ và Thẻ chữ của ImageTarget")]
    [SerializeField] private Sprite guideA;
    [SerializeField] private Sprite guideAW;
    [SerializeField] private Sprite cardA;
    [SerializeField] private Sprite cardAW;

    [Header("Font chữ tùy chọn")]
    [SerializeField] private TMP_FontAsset customFont;

    // =========================================================
    // 2. BẢNG MÀU PASTEL DỄ THƯƠNG CHO HỌC SINH LỚP 1
    // =========================================================

    static readonly Color BlueBg = Hex("#EAF6FF");
    static readonly Color CreamBg = Hex("#FFF8E8");
    static readonly Color PurpleBg = Hex("#F2EDFF");

    static readonly Color Blue = Hex("#5CA4E8");
    static readonly Color Yellow = Hex("#F6CC68");
    static readonly Color Green = Hex("#75C96D");
    static readonly Color Pink = Hex("#F39BAB");

    static readonly Color DarkText = Hex("#3A4D63");
    static readonly Color LightText = Hex("#6C8299");
    static readonly Color White = Color.white;

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color color);
        return color;
    }

    // =========================================================
    // 3. MỞ CỬA SỔ BUILDER
    // =========================================================

    [MenuItem("Tools/ABC Kids/Build Cute UI")]
    public static void OpenWindow()
    {
        GetWindow<UIWorkflowBuilder>("ABC Kids UI Builder");
    }

    private void OnEnable()
    {
        LoadDefaultSprites();
    }

    void OnGUI()
    {
        GUILayout.Space(10);

        GUILayout.Label(
            "ABC KIDS - CUTE UI BUILDER",
            EditorStyles.boldLabel
        );

        EditorGUILayout.HelpBox(
            "Công cụ tạo giao diện 7 màn hình theo đúng quy trình học chữ cái A và Ă.\n" +
            "Nét chữ luyện viết ở Màn hình 5 được lấy trực tiếp từ nét chữ chuẩn ô ly của thẻ ImageTarget và ImageTarget2.",
            MessageType.Info
        );

        GUILayout.Space(10);

        GUILayout.Label("HÌNH MINH HỌA & NÉT CHỮ", EditorStyles.boldLabel);

        mascot = (Sprite)EditorGUILayout.ObjectField("Mascot (Bé vui học)", mascot, typeof(Sprite), false);
        fish = (Sprite)EditorGUILayout.ObjectField("Cá nhỏ - Chữ A", fish, typeof(Sprite), false);
        towel = (Sprite)EditorGUILayout.ObjectField("Khăn tắm - Chữ Ă", towel, typeof(Sprite), false);
        tablet = (Sprite)EditorGUILayout.ObjectField("Tablet (Viết trên máy)", tablet, typeof(Sprite), false);
        notebook = (Sprite)EditorGUILayout.ObjectField("Notebook (Viết trên giấy)", notebook, typeof(Sprite), false);
        trophy = (Sprite)EditorGUILayout.ObjectField("Cúp khen thưởng", trophy, typeof(Sprite), false);

        guideA = (Sprite)EditorGUILayout.ObjectField("Nét chữ chuẩn A (ImageTarget)", guideA, typeof(Sprite), false);
        guideAW = (Sprite)EditorGUILayout.ObjectField("Nét chữ chuẩn Ă (ImageTarget2)", guideAW, typeof(Sprite), false);

        GUILayout.Space(10);
        customFont = (TMP_FontAsset)EditorGUILayout.ObjectField("Font chữ (Tùy chọn)", customFont, typeof(TMP_FontAsset), false);

        GUILayout.Space(15);

        GUI.backgroundColor = Green;
        if (GUILayout.Button("TẠO GIAO DIỆN 7 MÀN HÌNH", GUILayout.Height(45)))
        {
            BuildUI();
        }
        GUI.backgroundColor = Color.white;
    }

    // =========================================================
    // 4. HÀM TẠO GIAO DIỆN CHÍNH
    // =========================================================

    void BuildUI()
    {
        LoadDefaultSprites();

        Canvas canvas = Object.FindAnyObjectByType<Canvas>();

        if (canvas == null)
        {
            GameObject canvasGO = new GameObject(
                "Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster)
            );

            canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            Undo.RegisterCreatedObjectUndo(canvasGO, "Create ABC Kids Canvas");
        }

        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null)
            scaler = Undo.AddComponent<CanvasScaler>(canvas.gameObject);

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (canvas.GetComponent<GraphicRaycaster>() == null)
            Undo.AddComponent<GraphicRaycaster>(canvas.gameObject);

        EnsureEventSystem();

        // Xóa các Panel cũ
        string[] oldPanels =
        {
            "Panel_1_Home",
            "Panel_2_SelectLetter",
            "Panel_3_Animation",
            "Panel_4_ModeSelect",
            "Panel_5_WriteOnScreen",
            "Panel_6_WriteOnPaper",
            "Panel_7_Result"
        };

        foreach (string panelName in oldPanels)
        {
            Transform old = canvas.transform.Find(panelName);
            if (old != null)
                Undo.DestroyObjectImmediate(old.gameObject);
        }

        // Tìm hoặc tạo AppUIManager
        AppUIManager manager = canvas.GetComponent<AppUIManager>();
        if (manager == null)
            manager = Undo.AddComponent<AppUIManager>(canvas.gameObject);

        // =====================================================
        // PANEL 1 - MÀN HÌNH CHỜ (HOME)
        // =====================================================
        manager.panelHome = CreatePanel(canvas.transform, "Panel_1_Home", BlueBg);
        AddDecorations(manager.panelHome.transform);

        CreateImage(
            manager.panelHome.transform,
            "Mascot",
            mascot,
            new Vector2(0, 65),
            new Vector2(340, 340),
            Color.white
        );

        CreateText(
            manager.panelHome.transform,
            "TXT_Title",
            "BÉ VUI HỌC CHỮ CÁI",
            new Vector2(0, 310),
            new Vector2(1000, 100),
            56,
            DarkText,
            FontStyles.Bold
        );

        CreateText(
            manager.panelHome.transform,
            "TXT_Subtitle",
            "Cùng bé khám phá thế giới chữ cái nhé!",
            new Vector2(0, -145),
            new Vector2(900, 60),
            27,
            LightText
        );

        CreateButton(
            manager.panelHome.transform,
            "Btn_Start",
            "BẮT ĐẦU TẬP VIẾT",
            new Vector2(0, -260),
            new Vector2(380, 90),
            Green,
            28
        );

        // =====================================================
        // PANEL 2 - MÀN HÌNH CHỌN CHỮ (QUÉT THẺ CHỮ CÁI)
        // =====================================================
        manager.panelSelectLetter = CreatePanel(canvas.transform, "Panel_2_SelectLetter", CreamBg);

        CreateHeader(manager.panelSelectLetter.transform, "QUÉT THẺ CHỮ CÁI");

        GameObject hint2 = CreateText(
            manager.panelSelectLetter.transform,
            "TXT_SelectHint",
            "Bé hãy hướng camera vào thẻ hoặc bấm chọn chữ bên dưới:",
            new Vector2(0, -135),
            new Vector2(1100, 45),
            25,
            LightText
        );
        SetAnchor(hint2.GetComponent<RectTransform>(), AnchorPosition.TopCenter);
        hint2.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -135);

        // Thẻ chữ A
        CreateCard(
            manager.panelSelectLetter.transform,
            "Card_A",
            new Vector2(-300, -25),
            new Vector2(430, 500),
            Hex("#E3F2FF")
        );

        CreateText(
            manager.panelSelectLetter.transform,
            "TXT_LetterA",
            "A a",
            new Vector2(-300, 150),
            new Vector2(350, 90),
            75,
            Blue,
            FontStyles.Bold
        );

        CreateImage(
            manager.panelSelectLetter.transform,
            "fish",
            fish != null ? fish : guideA,
            new Vector2(-300, 30),
            new Vector2(180, 150),
            Color.white
        );

        CreateButton(
            manager.panelSelectLetter.transform,
            "Btn_ScanA",
            "HỌC CHỮ A",
            new Vector2(-300, -170),
            new Vector2(300, 75),
            Blue,
            25
        );

        // Thẻ chữ Ă
        CreateCard(
            manager.panelSelectLetter.transform,
            "Card_AW",
            new Vector2(300, -25),
            new Vector2(430, 500),
            Hex("#FFF0DF")
        );

        CreateText(
            manager.panelSelectLetter.transform,
            "TXT_LetterAW",
            "Ă ă",
            new Vector2(300, 150),
            new Vector2(350, 90),
            75,
            Hex("#E6A34D"),
            FontStyles.Bold
        );

        CreateImage(
            manager.panelSelectLetter.transform,
            "towel",
            towel != null ? towel : guideAW,
            new Vector2(300, 30),
            new Vector2(180, 150),
            Color.white
        );

        CreateButton(
            manager.panelSelectLetter.transform,
            "Btn_ScanAW",
            "HỌC CHỮ Ă",
            new Vector2(300, -170),
            new Vector2(300, 75),
            Yellow,
            25
        );

        CreateBackButton(manager.panelSelectLetter.transform);

        // =====================================================
        // PANEL 3 - HIỂN THỊ ANIMATION AR (NÉT CHỮ 3D)
        // =====================================================
        manager.panelAnimation = CreatePanel(canvas.transform, "Panel_3_Animation", Color.clear, false);

        CreateHeader(manager.panelAnimation.transform, "BÉ QUAN SÁT CÁCH VIẾT NHÉ!");

        CreateButton(
            manager.panelAnimation.transform,
            "Btn_TapViet",
            "TẬP VIẾT NGAY →",
            new Vector2(-50, 45),
            new Vector2(310, 80),
            Green,
            27,
            TextAnchor.MiddleCenter,
            AnchorPosition.BottomRight
        );

        CreateBackButton(manager.panelAnimation.transform);

        // =====================================================
        // PANEL 4 - CHỌN CHẾ ĐỘ VIẾT (MÁY / GIẤY)
        // =====================================================
        manager.panelModeSelect = CreatePanel(canvas.transform, "Panel_4_ModeSelect", PurpleBg);

        CreateHeader(manager.panelModeSelect.transform, "BÉ MUỐN TẬP VIẾT BẰNG CÁCH NÀO?");

        CreateCard(
            manager.panelModeSelect.transform,
            "Card_Center",
            new Vector2(0, -25),
            new Vector2(280, 390),
            White
        );

        GameObject centerCardImg = CreateImage(
            manager.panelModeSelect.transform,
            "Img_CurrentCard",
            cardA != null ? cardA : guideA,
            new Vector2(0, -25),
            new Vector2(260, 360),
            Color.white
        );
        manager.imgModeSelectCard = centerCardImg.GetComponent<Image>();

        // Chế độ 1: Viết trên máy
        CreateCard(
            manager.panelModeSelect.transform,
            "Card_Tablet",
            new Vector2(-430, -25),
            new Vector2(380, 470),
            Hex("#E3F2FF")
        );

        CreateImage(
            manager.panelModeSelect.transform,
            "Tablet",
            tablet,
            new Vector2(-430, 60),
            new Vector2(220, 190),
            Color.white
        );

        CreateText(
            manager.panelModeSelect.transform,
            "TXT_Tablet",
            "VIẾT TRÊN MÁY",
            new Vector2(-430, -85),
            new Vector2(340, 60),
            28,
            Blue,
            FontStyles.Bold
        );

        CreateButton(
            manager.panelModeSelect.transform,
            "Btn_VietTrenMay",
            "CHỌN",
            new Vector2(-430, -170),
            new Vector2(260, 70),
            Blue,
            24
        );

        // Chế độ 2: Viết trên giấy
        CreateCard(
            manager.panelModeSelect.transform,
            "Card_Paper",
            new Vector2(430, -25),
            new Vector2(380, 470),
            Hex("#FFF0DF")
        );

        CreateImage(
            manager.panelModeSelect.transform,
            "Notebook",
            notebook,
            new Vector2(430, 60),
            new Vector2(220, 190),
            Color.white
        );

        CreateText(
            manager.panelModeSelect.transform,
            "TXT_Paper",
            "VIẾT TRÊN GIẤY",
            new Vector2(430, -85),
            new Vector2(340, 60),
            28,
            Hex("#D99B52"),
            FontStyles.Bold
        );

        CreateButton(
            manager.panelModeSelect.transform,
            "Btn_VietTrenGiay",
            "CHỌN",
            new Vector2(430, -170),
            new Vector2(260, 70),
            Yellow,
            24
        );

        CreateBackButton(manager.panelModeSelect.transform);

        // =====================================================
        // PANEL 5 - VIẾT TRÊN MÁY (HIỂN THỊ NÉT CHỮ TỪ IMAGETARGET)
        // =====================================================
        manager.panelWriteOnScreen = CreatePanel(canvas.transform, "Panel_5_WriteOnScreen", BlueBg);

        CreateHeader(manager.panelWriteOnScreen.transform, "VIẾT CHỮ CÁI THEO THỨ TỰ NÉT");

        CreateRoundedBox(
            manager.panelWriteOnScreen.transform,
            "WritingBoard",
            new Vector2(0, -25),
            new Vector2(1050, 610),
            White
        );

        // Ảnh nét chữ chuẩn trích xuất từ ImageTarget (A) hoặc ImageTarget2 (Ă)
        GameObject guideImgGO = CreateImage(
            manager.panelWriteOnScreen.transform,
            "Img_LetterGuide",
            guideA,
            new Vector2(0, -15),
            new Vector2(520, 520),
            Color.white
        );
        manager.imgLetterGuide = guideImgGO.GetComponent<Image>();

        // Text nét đứt dự phòng
        GameObject dotted = CreateText(
            manager.panelWriteOnScreen.transform,
            "Txt_DottedLetter",
            "a",
            new Vector2(0, -15),
            new Vector2(800, 440),
            240,
            Hex("#AFC5D6"),
            FontStyles.Bold
        );
        manager.txtDottedLetter = dotted.GetComponent<TextMeshProUGUI>();
        dotted.SetActive(guideA == null);

        CreateText(
            manager.panelWriteOnScreen.transform,
            "TXT_WritingHint",
            "Đồ theo nét chữ bằng ngón tay của bé",
            new Vector2(0, -345),
            new Vector2(900, 50),
            25,
            LightText
        );

        CreateButton(
            manager.panelWriteOnScreen.transform,
            "Btn_FinishScreen",
            "HOÀN THÀNH →",
            new Vector2(-50, 45),
            new Vector2(290, 75),
            Green,
            25,
            TextAnchor.MiddleCenter,
            AnchorPosition.BottomRight
        );

        CreateBackButton(manager.panelWriteOnScreen.transform);

        // =====================================================
        // PANEL 6 - VIẾT TRÊN GIẤY (CAMERA SO VỞ Ô LY)
        // =====================================================
        manager.panelWriteOnPaper = CreatePanel(canvas.transform, "Panel_6_WriteOnPaper", Color.clear, false);

        CreateHeader(manager.panelWriteOnPaper.transform, "VIẾT CHỮ CÁI THEO THỨ TỰ NÉT");

        // Khung hướng dẫn đặt vở ô ly
        CreateRoundedBox(
            manager.panelWriteOnPaper.transform,
            "CameraGuide",
            new Vector2(-260, -20),
            new Vector2(860, 620),
            new Color(1, 1, 1, 0.16f)
        );

        CreateText(
            manager.panelWriteOnPaper.transform,
            "TXT_CameraGuide",
            "Đặt vở ô ly vào khu vực này",
            new Vector2(-260, -300),
            new Vector2(750, 55),
            25,
            White
        );

        // Khung hướng dẫn bên phải
        CreateRoundedBox(
            manager.panelWriteOnPaper.transform,
            "InstructionCard",
            new Vector2(590, -20),
            new Vector2(440, 560),
            new Color(1, 1, 1, 0.94f)
        );

        CreateImage(
            manager.panelWriteOnPaper.transform,
            "Pencil",
            pencil != null ? pencil : mascot,
            new Vector2(590, 180),
            new Vector2(110, 110),
            Color.white
        );

        CreateText(
            manager.panelWriteOnPaper.transform,
            "TXT_PaperInstruction",
            "HƯỚNG DẪN VIẾT\n\n1. Đặt vở ngay ngắn trước camera.\n2. Viết chữ theo đúng thứ tự nét.\n3. Nếu đúng nét -> Hoàn thành.\n4. Nếu sai nét -> Thử lại.",
            new Vector2(590, 0),
            new Vector2(380, 220),
            22,
            DarkText
        );

        CreateButton(
            manager.panelWriteOnPaper.transform,
            "Btn_FinishPaper",
            "HOÀN THÀNH →",
            new Vector2(590, -170),
            new Vector2(280, 65),
            Green,
            23
        );

        CreateButton(
            manager.panelWriteOnPaper.transform,
            "Btn_RetryPaper",
            "THỬ LẠI",
            new Vector2(590, -245),
            new Vector2(280, 55),
            Pink,
            22
        );

        CreateBackButton(manager.panelWriteOnPaper.transform);

        // =====================================================
        // PANEL 7 - ĐÁNH GIÁ ĐỘ CHÍNH XÁC (KẾT QUẢ 99%)
        // =====================================================
        manager.panelResult = CreatePanel(canvas.transform, "Panel_7_Result", CreamBg);
        AddDecorations(manager.panelResult.transform);

        CreateImage(
            manager.panelResult.transform,
            "Trophy",
            trophy,
            new Vector2(0, 150),
            new Vector2(240, 220),
            Color.white
        );

        CreateText(
            manager.panelResult.transform,
            "TXT_ResultTitle",
            "ĐÁNH GIÁ ĐỘ CHÍNH XÁC",
            new Vector2(0, 360),
            new Vector2(900, 90),
            50,
            Hex("#E5A93B"),
            FontStyles.Bold
        );

        CreateText(
            manager.panelResult.transform,
            "TXT_Score",
            "99%",
            new Vector2(0, -5),
            new Vector2(600, 140),
            110,
            Green,
            FontStyles.Bold
        );

        CreateText(
            manager.panelResult.transform,
            "TXT_ResultDescription",
            "Em đã viết đúng thứ tự nét và chữ rất đẹp!!!\nThật tuyệt vời!",
            new Vector2(0, -100),
            new Vector2(1000, 90),
            28,
            DarkText
        );

        // 3 ngôi sao khen thưởng
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 110;
            CreateImage(
                manager.panelResult.transform,
                "Star_" + i,
                star,
                new Vector2(x, -190),
                new Vector2(80, 80),
                Yellow
            );
        }

        // NÚT DUY NHẤT Ở GIỮA: "QUAY LẠI CHỌN CHỮ" (Đã bỏ nút ở bên rìa theo yêu cầu)
        CreateButton(
            manager.panelResult.transform,
            "Btn_Back",
            "QUAY LẠI CHỌN CHỮ",
            new Vector2(0, 55),
            new Vector2(380, 80),
            Blue,
            26,
            TextAnchor.MiddleCenter,
            AnchorPosition.BottomCenter
        );

        // =====================================================
        // 5. GÁN DỮ LIỆU VÀ TẮT NÉT CHỮ 3D BAN ĐẦU
        // =====================================================
        manager.spriteGuideA = guideA;
        manager.spriteGuideAW = guideAW;
        manager.spriteCardA = cardA;
        manager.spriteCardAW = cardAW;

        // Tìm và liên kết các đối tượng nét chữ 3D trong Scene
        StrokeAnimator sa = Object.FindAnyObjectByType<StrokeAnimator>();
        if (sa != null)
        {
            manager.strokeAnimatorA = sa;
            manager.strokeRootA = sa.gameObject;
        }
        else
        {
            manager.strokeRootA = GameObject.Find("StrokeRoot");
        }

        StrokeMeshAnimator sma = Object.FindAnyObjectByType<StrokeMeshAnimator>();
        if (sma != null)
        {
            manager.strokeMeshAnimatorAW = sma;
            manager.strokeRootAW = sma.gameObject;
        }
        else
        {
            manager.strokeRootAW = GameObject.Find("StrokeRootAw") ?? GameObject.Find("aw");
        }

        // Ẩn tất cả nét 3D ngay lập tức để không hiện nét gạch đỏ
        manager.ClearAllAnimations();

        manager.currentLetter = "a";
        manager.ShowScreen(AppUIManager.ScreenType.Home);

        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);

        Debug.Log("[ABC KIDS] Đã cập nhật xong 7 màn hình hoàn chỉnh, đã tắt nét đỏ và bỏ nút rìa Màn hình 7!");
    }

    // =========================================================
    // 6. TẢI VÀ TẠO SPRITE NÉT CHỮ TỰ ĐỘNG
    // =========================================================

    void LoadDefaultSprites()
    {
        EnsureSpriteImporter("Assets/UI/Sprites/mascot.png");
        EnsureSpriteImporter("Assets/UI/Sprites/fish.png");
        EnsureSpriteImporter("Assets/UI/Sprites/towel.png");
        EnsureSpriteImporter("Assets/UI/Sprites/tablet.png");
        EnsureSpriteImporter("Assets/UI/Sprites/notebook.png");
        EnsureSpriteImporter("Assets/UI/Sprites/trophy.png");

        if (mascot == null) mascot = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/mascot.png");
        if (fish == null) fish = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/fish.png");
        if (towel == null) towel = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/towel.png");
        if (tablet == null) tablet = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/tablet.png");
        if (notebook == null) notebook = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/notebook.png");
        if (trophy == null) trophy = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/trophy.png");

        if (guideA == null) guideA = GetOrCropLetterSprite("a");
        if (guideAW == null) guideAW = GetOrCropLetterSprite("aw");
        if (cardA == null) cardA = GetOrCropCardSprite("a");
        if (cardAW == null) cardAW = GetOrCropCardSprite("aw");
    }

    Sprite GetOrCropLetterSprite(string letter)
    {
        string spritePath = $"Assets/UI/Sprites/guide_{letter}.png";
        EnsureSpriteImporter(spritePath);
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (existing != null) return existing;

        string sourcePath = letter == "a"
            ? "Assets/Editor/Vuforia/ImageTargetTextures/LetterDB/a_scaled.jpg"
            : "Assets/Editor/Vuforia/ImageTargetTextures/LetterDB/aw_scaled.jpg";

        if (!File.Exists(sourcePath))
        {
            sourcePath = letter == "a"
                ? "Assets/Editor/Vuforia/ImageTargetTextures/LetterA/a_scaled.jpg"
                : "Assets/Editor/Vuforia/ImageTargetTextures/LetterAW/aw_scaled.jpg";
        }

        if (!File.Exists(sourcePath)) return null;

        try
        {
            byte[] fileBytes = File.ReadAllBytes(sourcePath);
            Texture2D srcTex = new Texture2D(2, 2);
            if (!ImageConversion.LoadImage(srcTex, fileBytes)) return null;

            int x = 126;
            int width = 593 - 126;
            int height = 745 - 275;
            int y = srcTex.height - 745;

            Color[] pixels = srcTex.GetPixels(x, y, width, height);
            Texture2D croppedTex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            croppedTex.SetPixels(pixels);
            croppedTex.Apply();

            byte[] pngBytes = ImageConversion.EncodeToPNG(croppedTex);
            string dir = Path.GetDirectoryName(spritePath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(spritePath, pngBytes);

            AssetDatabase.ImportAsset(spritePath, ImportAssetOptions.ForceUpdate);
            EnsureSpriteImporter(spritePath);

            return AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[UIWorkflowBuilder] Không thể cắt nét chữ {letter}: {ex.Message}");
            return null;
        }
    }

    Sprite GetOrCropCardSprite(string letter)
    {
        string spritePath = $"Assets/UI/Sprites/card_{letter}.png";
        EnsureSpriteImporter(spritePath);
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (existing != null) return existing;

        string sourcePath = letter == "a"
            ? "Assets/Editor/Vuforia/ImageTargetTextures/LetterDB/a_scaled.jpg"
            : "Assets/Editor/Vuforia/ImageTargetTextures/LetterDB/aw_scaled.jpg";

        if (!File.Exists(sourcePath))
        {
            sourcePath = letter == "a"
                ? "Assets/Editor/Vuforia/ImageTargetTextures/LetterA/a_scaled.jpg"
                : "Assets/Editor/Vuforia/ImageTargetTextures/LetterAW/aw_scaled.jpg";
        }

        if (!File.Exists(sourcePath)) return null;

        try
        {
            byte[] fileBytes = File.ReadAllBytes(sourcePath);
            string dir = Path.GetDirectoryName(spritePath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(spritePath, fileBytes);

            AssetDatabase.ImportAsset(spritePath, ImportAssetOptions.ForceUpdate);
            EnsureSpriteImporter(spritePath);

            return AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[UIWorkflowBuilder] Không thể tải thẻ {letter}: {ex.Message}");
            return null;
        }
    }

    static void EnsureSpriteImporter(string path)
    {
        if (!File.Exists(path)) return;
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
        }
    }

    // =========================================================
    // 7. EVENT SYSTEM
    // =========================================================

    void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null)
            return;

        GameObject eventGO = new GameObject("EventSystem");
        Undo.RegisterCreatedObjectUndo(eventGO, "Create EventSystem");
        eventGO.AddComponent<EventSystem>();

#if ENABLE_INPUT_SYSTEM
        eventGO.AddComponent<InputSystemUIInputModule>();
#else
        eventGO.AddComponent<StandaloneInputModule>();
#endif
    }

    // =========================================================
    // 8. CÁC HÀM TẠO THÀNH PHẦN GIAO DIỆN UI
    // =========================================================

    GameObject CreatePanel(Transform parent, string name, Color color, bool raycastTarget = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = raycastTarget;

        return go;
    }

    GameObject CreateCard(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        return CreateRoundedBox(parent, name, pos, size, color);
    }

    GameObject CreateRoundedBox(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.sprite = GetDefaultUISprite();
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;

        return go;
    }

    GameObject CreateImage(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, Color tint)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = tint;
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.enabled = sprite != null;

        return go;
    }

    GameObject CreateText(
        Transform parent,
        string name,
        string content,
        Vector2 pos,
        Vector2 size,
        float fontSize,
        Color color,
        FontStyles style = FontStyles.Normal
    )
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;

        if (customFont != null)
            tmp.font = customFont;

        return go;
    }

    void CreateButton(
        Transform parent,
        string name,
        string text,
        Vector2 pos,
        Vector2 size,
        Color color,
        float fontSize,
        TextAnchor anchor = TextAnchor.MiddleCenter,
        AnchorPosition anchorPosition = AnchorPosition.Center
    )
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        SetAnchor(rt, anchorPosition);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.sprite = GetDefaultUISprite();
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = true;

        Button btn = go.GetComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = color;
        colors.highlightedColor = Color.Lerp(color, White, 0.18f);
        colors.pressedColor = Color.Lerp(color, DarkText, 0.12f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = Hex("#D9DDE3");
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.12f;
        btn.colors = colors;
        btn.transition = Selectable.Transition.ColorTint;

        // Text của Button
        GameObject textGO = CreateText(
            go.transform,
            "Text",
            text,
            Vector2.zero,
            size,
            fontSize,
            White,
            FontStyles.Bold
        );

        RectTransform textRT = textGO.GetComponent<RectTransform>();
        textRT.anchorMin = Vector2.zero;
        textRT.anchorMax = Vector2.one;
        textRT.offsetMin = new Vector2(10, 4);
        textRT.offsetMax = new Vector2(-10, -4);
    }

    void CreateHeader(Transform parent, string title)
    {
        GameObject bgGO = CreateRoundedBox(
            parent,
            "HeaderBackground",
            new Vector2(0, -30),
            new Vector2(1100, 100),
            new Color(1, 1, 1, 0.92f)
        );
        SetAnchor(bgGO.GetComponent<RectTransform>(), AnchorPosition.TopCenter);
        bgGO.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -30);

        GameObject textGO = CreateText(
            parent,
            "TXT_Header",
            title,
            new Vector2(0, -42),
            new Vector2(1050, 75),
            36,
            DarkText,
            FontStyles.Bold
        );
        SetAnchor(textGO.GetComponent<RectTransform>(), AnchorPosition.TopCenter);
        textGO.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -42);
    }

    void CreateBackButton(Transform parent)
    {
        CreateButton(
            parent,
            "Btn_Back",
            "← QUAY LẠI",
            new Vector2(50, 45),
            new Vector2(220, 65),
            Hex("#AFC6D8"),
            22,
            TextAnchor.MiddleCenter,
            AnchorPosition.BottomLeft
        );
    }

    void AddDecorations(Transform parent)
    {
        GameObject decoTL = CreateRoundedBox(
            parent,
            "Decoration_TopLeft",
            new Vector2(50, -50),
            new Vector2(90, 90),
            new Color(1, 1, 1, 0.25f)
        );
        SetAnchor(decoTL.GetComponent<RectTransform>(), AnchorPosition.TopLeft);
        decoTL.GetComponent<RectTransform>().anchoredPosition = new Vector2(50, -50);

        GameObject decoTR = CreateRoundedBox(
            parent,
            "Decoration_TopRight",
            new Vector2(-50, -50),
            new Vector2(90, 90),
            new Color(1, 1, 1, 0.25f)
        );
        SetAnchor(decoTR.GetComponent<RectTransform>(), AnchorPosition.TopRight);
        decoTR.GetComponent<RectTransform>().anchoredPosition = new Vector2(-50, -50);
    }

    // =========================================================
    // 9. CÁC HÀM TIỆN ÍCH
    // =========================================================

    enum AnchorPosition
    {
        Center,
        TopCenter,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
        BottomCenter
    }

    void SetAnchor(RectTransform rt, AnchorPosition position)
    {
        switch (position)
        {
            case AnchorPosition.TopCenter:
                rt.anchorMin = new Vector2(0.5f, 1f);
                rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                break;

            case AnchorPosition.TopLeft:
                rt.anchorMin = new Vector2(0, 1f);
                rt.anchorMax = new Vector2(0, 1f);
                rt.pivot = new Vector2(0, 1f);
                break;

            case AnchorPosition.TopRight:
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                break;

            case AnchorPosition.BottomLeft:
                rt.anchorMin = new Vector2(0, 0);
                rt.anchorMax = new Vector2(0, 0);
                rt.pivot = new Vector2(0, 0);
                break;

            case AnchorPosition.BottomRight:
                rt.anchorMin = new Vector2(1, 0);
                rt.anchorMax = new Vector2(1, 0);
                rt.pivot = new Vector2(1, 0);
                break;

            case AnchorPosition.BottomCenter:
                rt.anchorMin = new Vector2(0.5f, 0);
                rt.anchorMax = new Vector2(0.5f, 0);
                rt.pivot = new Vector2(0.5f, 0);
                break;

            default:
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                break;
        }
    }

    static Sprite GetDefaultUISprite()
    {
        return Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
    }
}
