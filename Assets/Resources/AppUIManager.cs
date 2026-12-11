using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class AppUIManager : MonoBehaviour
{
    public enum ScreenType
    {
        Home,           // 1. Màn hình chờ
        SelectLetter,   // 2. Màn hình chọn chữ
        Animation,      // 3. Hiển thị animation AR
        ModeSelect,     // 4. Chọn chế độ viết
        WriteOnScreen,  // 5. Viết trên máy
        WriteOnPaper,   // 6. Viết trên giấy
        Result          // 7. Đánh giá độ chính xác
    }

    [Header("7 Panel Màn Hình")]
    public GameObject panelHome;
    public GameObject panelSelectLetter;
    public GameObject panelAnimation;
    public GameObject panelModeSelect;
    public GameObject panelWriteOnScreen;
    public GameObject panelWriteOnPaper;
    public GameObject panelResult;

    [Header("Hai bộ điều khiển nét vẽ 3D của 2 ImageTarget")]
    public GameObject strokeRootA;                  // GameObject chứa nét chữ A (StrokeRoot)
    public GameObject strokeRootAW;                 // GameObject chứa nét chữ Ă (StrokeRootAw / aw)
    public StrokeAnimator strokeAnimatorA;          // Gắn từ ImageTarget (chữ A)
    public StrokeMeshAnimator strokeMeshAnimatorAW; // Gắn từ ImageTarget2 (chữ Ă)

    [Header("Chữ cái đang chọn hiện tại")]
    public string currentLetter = "a"; // "a" hoặc "ă"

    [Header("Nét chữ mẫu chuẩn từ ImageTarget (Màn hình 5)")]
    public Image imgLetterGuide;           // Ảnh hiển thị nét chữ chuẩn của thẻ để bé đồ theo
    public Sprite spriteGuideA;            // Nét chữ A trích xuất từ ImageTarget
    public Sprite spriteGuideAW;           // Nét chữ Ă trích xuất từ ImageTarget2
    public TextMeshProUGUI txtDottedLetter; // Text nét đứt dự phòng

    [Header("Ảnh thẻ chữ cái ở Màn hình 4")]
    public Image imgModeSelectCard;        // Hiển thị thẻ chữ ở Màn hình 4
    public Sprite spriteCardA;             // Thẻ chữ A
    public Sprite spriteCardAW;            // Thẻ chữ Ă

    public ScreenType currentScreen = ScreenType.Home;

    void Awake()
    {
        // Tự động tìm Panel nếu chưa kéo vào Inspector
        if (!panelHome) panelHome = transform.Find("Panel_1_Home")?.gameObject;
        if (!panelSelectLetter) panelSelectLetter = transform.Find("Panel_2_SelectLetter")?.gameObject;
        if (!panelAnimation) panelAnimation = transform.Find("Panel_3_Animation")?.gameObject;
        if (!panelModeSelect) panelModeSelect = transform.Find("Panel_4_ModeSelect")?.gameObject;
        if (!panelWriteOnScreen) panelWriteOnScreen = transform.Find("Panel_5_WriteOnScreen")?.gameObject;
        if (!panelWriteOnPaper) panelWriteOnPaper = transform.Find("Panel_6_WriteOnPaper")?.gameObject;
        if (!panelResult) panelResult = transform.Find("Panel_7_Result")?.gameObject;

        // Tự động tìm 2 bộ vẽ nét trong Scene
        if (!strokeAnimatorA) strokeAnimatorA = Object.FindAnyObjectByType<StrokeAnimator>();
        if (!strokeMeshAnimatorAW) strokeMeshAnimatorAW = Object.FindAnyObjectByType<StrokeMeshAnimator>();

        if (!strokeRootA && strokeAnimatorA) strokeRootA = strokeAnimatorA.gameObject;
        if (!strokeRootA) strokeRootA = GameObject.Find("StrokeRoot");

        if (!strokeRootAW && strokeMeshAnimatorAW) strokeRootAW = strokeMeshAnimatorAW.gameObject;
        if (!strokeRootAW) strokeRootAW = GameObject.Find("StrokeRootAw");
        if (!strokeRootAW) strokeRootAW = GameObject.Find("aw");

        // Tắt ngay các nét chữ 3D khi mới khởi động để không bị hiện nét gạch đỏ
        ClearAllAnimations();

        // Tự động tìm Image nét chữ và Text nét đứt ở Màn hình 5
        if (panelWriteOnScreen)
        {
            if (!imgLetterGuide)
            {
                Transform t = panelWriteOnScreen.transform.Find("WritingBoard/Img_LetterGuide");
                if (!t) t = panelWriteOnScreen.transform.Find("Img_LetterGuide");
                if (t) imgLetterGuide = t.GetComponent<Image>();
            }
            if (!txtDottedLetter)
            {
                Transform t = panelWriteOnScreen.transform.Find("WritingBoard/Txt_DottedLetter");
                if (!t) t = panelWriteOnScreen.transform.Find("Txt_DottedLetter");
                if (t) txtDottedLetter = t.GetComponent<TextMeshProUGUI>();
            }
        }

        // Tự động tìm Image thẻ chữ ở Màn hình 4
        if (!imgModeSelectCard && panelModeSelect)
        {
            Transform t = panelModeSelect.transform.Find("Card_Center/Img_CurrentCard");
            if (!t) t = panelModeSelect.transform.Find("Img_CurrentCard");
            if (t) imgModeSelectCard = t.GetComponent<Image>();
        }

        // Tự động gán sự kiện cho tất cả các nút khi Play
        // Màn hình 1: Chờ -> Bắt đầu học
        BindButton(panelHome, "Btn_Start", GoToSelectLetter);

        // Màn hình 2: Chọn chữ
        BindButton(panelSelectLetter, "Btn_ScanA", OnScanned_A);
        BindButton(panelSelectLetter, "Btn_ScanAW", OnScanned_AW);
        BindButton(panelSelectLetter, "Btn_Back", BackToHome);

        // Màn hình 3: Hiển thị hoạt ảnh nét chữ AR
        BindButton(panelAnimation, "Btn_TapViet", GoToModeSelect);
        BindButton(panelAnimation, "Btn_Back", BackToSelectLetter);

        // Màn hình 4: Chọn chế độ viết
        BindButton(panelModeSelect, "Btn_VietTrenMay", GoToWriteOnScreen);
        BindButton(panelModeSelect, "Btn_VietTrenGiay", GoToWriteOnPaper);
        BindButton(panelModeSelect, "Btn_Back", BackToSelectLetter);

        // Màn hình 5: Viết trên máy
        BindButton(panelWriteOnScreen, "Btn_FinishScreen", GoToResult);
        BindButton(panelWriteOnScreen, "Btn_Back", BackToSelectLetter);

        // Màn hình 6: Viết trên giấy
        BindButton(panelWriteOnPaper, "Btn_FinishPaper", GoToResult);
        BindButton(panelWriteOnPaper, "Btn_RetryPaper", GoToWriteOnPaper);
        BindButton(panelWriteOnPaper, "Btn_Back", BackToSelectLetter);

        // Màn hình 7: Đánh giá độ chính xác (Chỉ giữ duy nhất nút ở giữa)
        BindButton(panelResult, "Btn_Back", BackToSelectLetter);
    }

    void BindButton(GameObject panel, string btnName, UnityEngine.Events.UnityAction action)
    {
        if (panel == null) return;
        Transform btnT = panel.transform.Find(btnName);
        if (btnT == null)
        {
            Button[] allBtns = panel.GetComponentsInChildren<Button>(true);
            foreach (var b in allBtns)
            {
                if (b.gameObject.name == btnName)
                {
                    btnT = b.transform;
                    break;
                }
            }
        }
        if (btnT != null)
        {
            Button btn = btnT.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(action);
            }
        }
    }

    void Start()
    {
        ClearAllAnimations();
        ShowScreen(ScreenType.Home);
    }

    public void ShowScreen(ScreenType screen)
    {
        currentScreen = screen;

        if (panelHome) panelHome.SetActive(screen == ScreenType.Home);
        if (panelSelectLetter) panelSelectLetter.SetActive(screen == ScreenType.SelectLetter);
        if (panelAnimation) panelAnimation.SetActive(screen == ScreenType.Animation);
        if (panelModeSelect) panelModeSelect.SetActive(screen == ScreenType.ModeSelect);
        if (panelWriteOnScreen) panelWriteOnScreen.SetActive(screen == ScreenType.WriteOnScreen);
        if (panelWriteOnPaper) panelWriteOnPaper.SetActive(screen == ScreenType.WriteOnPaper);
        if (panelResult) panelResult.SetActive(screen == ScreenType.Result);

        // Cập nhật nét chữ luyện viết ở Màn hình 5
        if (screen == ScreenType.WriteOnScreen)
        {
            Sprite targetSprite = (currentLetter == "a") ? spriteGuideA : spriteGuideAW;
            if (imgLetterGuide != null)
            {
                imgLetterGuide.sprite = targetSprite;
                imgLetterGuide.gameObject.SetActive(targetSprite != null);
            }
            if (txtDottedLetter != null)
            {
                txtDottedLetter.gameObject.SetActive(targetSprite == null);
                txtDottedLetter.text = currentLetter;
            }
        }

        // Cập nhật thẻ chữ hiển thị ở Màn hình 4
        if (screen == ScreenType.ModeSelect && imgModeSelectCard != null)
        {
            Sprite cardSprite = (currentLetter == "a") ? spriteCardA : spriteCardAW;
            imgModeSelectCard.sprite = cardSprite;
            imgModeSelectCard.gameObject.SetActive(cardSprite != null);
        }

        // Điều khiển ẩn/hiện nét chữ AR tương ứng
        if (screen == ScreenType.Animation)
        {
            PlayCurrentLetterAnimation();
        }
        else
        {
            ClearAllAnimations();
        }
    }

    // --- HÀM GỌI KHI QUÉT TRÚNG THẺ (DÙNG CHO CẢ CAMERA VUFORIA VÀ NÚT BẤM) ---
    public void OnScanned_A()
    {
        currentLetter = "a";
        ShowScreen(ScreenType.Animation);
    }

    public void OnScanned_AW()
    {
        currentLetter = "ă";
        ShowScreen(ScreenType.Animation);
    }

    void PlayCurrentLetterAnimation()
    {
        ClearAllAnimations();
        if (currentLetter == "a")
        {
            if (strokeRootA != null) strokeRootA.SetActive(true);
            if (strokeAnimatorA != null)
            {
                strokeAnimatorA.gameObject.SetActive(true);
                strokeAnimatorA.Play();
            }
        }
        else if (currentLetter == "ă")
        {
            if (strokeRootAW != null) strokeRootAW.SetActive(true);
            if (strokeMeshAnimatorAW != null)
            {
                strokeMeshAnimatorAW.gameObject.SetActive(true);
                strokeMeshAnimatorAW.Play();
            }
            else
            {
                AW oldAW = Object.FindAnyObjectByType<AW>();
                if (oldAW != null)
                {
                    oldAW.gameObject.SetActive(true);
                    oldAW.Play();
                }
            }
        }
    }

    public void ClearAllAnimations()
    {
        if (strokeAnimatorA != null)
        {
            strokeAnimatorA.Clear();
            strokeAnimatorA.gameObject.SetActive(false);
        }
        if (strokeMeshAnimatorAW != null)
        {
            strokeMeshAnimatorAW.Clear();
            strokeMeshAnimatorAW.gameObject.SetActive(false);
        }
        if (strokeRootA != null) strokeRootA.SetActive(false);
        if (strokeRootAW != null) strokeRootAW.SetActive(false);

        AW oldAW = Object.FindAnyObjectByType<AW>();
        if (oldAW != null)
        {
            oldAW.Clear();
            oldAW.gameObject.SetActive(false);
        }
    }

    // --- CÁC HÀM CHUYỂN MÀN HÌNH ---
    public void GoToHome()             => ShowScreen(ScreenType.Home);
    public void GoToSelectLetter()     => ShowScreen(ScreenType.SelectLetter);
    public void GoToModeSelect()       => ShowScreen(ScreenType.ModeSelect);
    public void GoToWriteOnScreen()    => ShowScreen(ScreenType.WriteOnScreen);
    public void GoToWriteOnPaper()     => ShowScreen(ScreenType.WriteOnPaper);
    public void GoToResult()           => ShowScreen(ScreenType.Result);

    public void BackToHome()           => ShowScreen(ScreenType.Home);
    public void BackToSelectLetter()   => ShowScreen(ScreenType.SelectLetter);
}
