using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum KidsIconType
{
    None,
    Play,
    Replay,
    Pencil,
    Phone,
    Notebook,
    Check,
    Back,
    Home,
    EyeOpen,
    EyeClosed,
    Eraser,
    Camera,
    Pin,
    Star
}

/// <summary>
/// Hiệu ứng nảy mềm mại (bouncy scale) khi bé chạm vào nút bấm, giúp giao diện sinh động như đồ chơi.
/// </summary>
public class KidsBouncyButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public float pressedScale = 0.93f;
    public float smoothSpeed = 18f;

    private bool isPressed;
    private Vector3 baseScale = Vector3.one;
    private bool capturedScale;

    void OnEnable()
    {
        if (!capturedScale)
        {
            baseScale = transform.localScale;
            if (baseScale.sqrMagnitude < 0.01f)
                baseScale = Vector3.one;
            capturedScale = true;
        }
        isPressed = false;
        transform.localScale = baseScale;
    }

    void Update()
    {
        Vector3 target = isPressed ? (baseScale * pressedScale) : baseScale;
        transform.localScale = Vector3.Lerp(transform.localScale, target, Mathf.Clamp01(Time.unscaledDeltaTime * smoothSpeed));
    }

    public void OnPointerDown(PointerEventData eventData) => isPressed = true;
    public void OnPointerUp(PointerEventData eventData) => isPressed = false;
    public void OnPointerExit(PointerEventData eventData) => isPressed = false;
}

/// <summary>
/// Bộ thư viện chủ đề giao diện học sinh Lớp 1:
/// - Tự động nạp font Montserrat-Bold & Montserrat-Medium hỗ trợ đầy đủ tiếng Việt.
/// - Sinh Sprite nút bo tròn kiểu kẹo ngọt 3D (9-slice candy pill) và thẻ bo góc mượt.
/// - Sinh bộ biểu tượng trực quan sắc nét (Play, Xem lại, Bút chì, Mắt, Tẩy, Ngôi sao, Máy ảnh...) cho cả nút 2D và nút AR 3D.
/// </summary>
public static class KidsUITheme
{
    // Bảng màu Pastel & Kẹo ngọt tươi sáng cho học sinh Lớp 1
    public static readonly Color SkyBg = new Color(0.918f, 0.965f, 1.000f, 1f);      // #EAF6FF
    public static readonly Color CreamBg = new Color(1.000f, 0.973f, 0.910f, 1f);    // #FFF8E8
    public static readonly Color LavenderBg = new Color(0.949f, 0.929f, 1.000f, 1f); // #F2EDFF

    public static readonly Color CandyGreen = new Color(0.255f, 0.765f, 0.365f, 1f); // #41C35D
    public static readonly Color CandyBlue = new Color(0.259f, 0.584f, 0.933f, 1f);  // #4295EE
    public static readonly Color CandyTeal = new Color(0.098f, 0.686f, 0.678f, 1f);  // #19AFAD
    public static readonly Color CandyOrange = new Color(0.969f, 0.588f, 0.184f, 1f);// #F7962F
    public static readonly Color CandyPink = new Color(0.949f, 0.447f, 0.557f, 1f);  // #F2728E
    public static readonly Color CandyPurple = new Color(0.569f, 0.439f, 0.918f, 1f);// #9170EA
    public static readonly Color CandySlate = new Color(0.412f, 0.525f, 0.655f, 1f); // #6986A7
    public static readonly Color StarGold = new Color(1.000f, 0.776f, 0.165f, 1f);   // #FFC62A
    public static readonly Color StarMuted = new Color(0.843f, 0.875f, 0.918f, 1f);  // #D7DFEA

    public static readonly Color NavyText = new Color(0.165f, 0.239f, 0.345f, 1f);   // #2A3D58
    public static readonly Color SubText = new Color(0.349f, 0.447f, 0.561f, 1f);    // #59728F

    private static TMP_FontAsset boldFontAsset;
    private static TMP_FontAsset mediumFontAsset;
    private static Sprite candyButtonSprite;
    private static Sprite roundedCardSprite;
    private static Sprite softPillFlatSprite;
    private static Sprite circleSprite;
    private static readonly Dictionary<KidsIconType, Sprite> iconCache = new Dictionary<KidsIconType, Sprite>();

    public static TMP_FontAsset BoldFont
    {
        get
        {
            if (boldFontAsset == null)
                boldFontAsset = LoadOrCreateMontserratFont("Fonts/Montserrat-Bold", TMP_Settings.defaultFontAsset);
            return boldFontAsset;
        }
    }

    public static TMP_FontAsset MediumFont
    {
        get
        {
            if (mediumFontAsset == null)
                mediumFontAsset = LoadOrCreateMontserratFont("Fonts/Montserrat-Medium", BoldFont);
            return mediumFontAsset;
        }
    }

    private static TMP_FontAsset LoadOrCreateMontserratFont(string resourcePath, TMP_FontAsset fallback)
    {
        Font ttf = Resources.Load<Font>(resourcePath);
        if (ttf == null)
            ttf = Resources.Load<Font>("Fonts/Montserrat-Regular");

        if (ttf != null)
        {
            try
            {
                TMP_FontAsset dynamicAsset = TMP_FontAsset.CreateFontAsset(ttf);
                if (dynamicAsset != null)
                {
                    dynamicAsset.name = ttf.name + " (Dynamic SDF)";
                    dynamicAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                    if (TMP_Settings.defaultFontAsset != null)
                    {
                        if (dynamicAsset.fallbackFontAssetTable == null)
                            dynamicAsset.fallbackFontAssetTable = new List<TMP_FontAsset>();
                        if (!dynamicAsset.fallbackFontAssetTable.Contains(TMP_Settings.defaultFontAsset))
                            dynamicAsset.fallbackFontAssetTable.Add(TMP_Settings.defaultFontAsset);
                    }
                    return dynamicAsset;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[KidsUITheme] Không tạo được Dynamic TMP_FontAsset từ '{resourcePath}': {ex.Message}");
            }
        }

        return fallback != null ? fallback : TMP_Settings.defaultFontAsset;
    }

    public static void ApplyFontToHierarchy(Transform root, bool forceBold = false)
    {
        if (root == null) return;
        TMP_FontAsset font = BoldFont;
        if (font == null) return;

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] == null) continue;
            texts[i].font = font;
            if (forceBold)
                texts[i].fontStyle |= FontStyles.Bold;
        }
    }

    public static Sprite LoadIllustration(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName))
            return null;
        return Resources.Load<Sprite>($"UISprites/{spriteName}");
    }

    /// <summary>
    /// Sprite nút bo tròn kẹo ngọt 9-slice có gờ nổi 3D bên dưới và viền sáng bóng nhẹ phía trên.
    /// </summary>
    public static Sprite GetCandyButtonSprite()
    {
        if (candyButtonSprite != null)
            return candyButtonSprite;

        const int size = 128;
        const float radius = 44f;
        const float lipHeight = 10f;

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "KidsCandyButton9Slice",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color32[] cols = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;

                // Khoảng cách SDF tới toàn bộ viên thuốc (outer pill)
                float outerDist = RoundedBoxSdf(px, py, 2f, 2f, size - 4f, size - 4f, radius);
                float outerAlpha = Mathf.Clamp01(0.5f - outerDist);
                if (outerAlpha <= 0.001f)
                {
                    cols[y * size + x] = new Color32(255, 255, 255, 0);
                    continue;
                }

                // Mặt trên của nút cao hơn đáy lipHeight để tạo cạnh khối 3D dày dặn
                float topDist = RoundedBoxSdf(px, py, 2f, 2f + lipHeight, size - 4f, size - 4f - lipHeight, radius);
                float topMask = Mathf.Clamp01(0.5f - topDist);

                // Đế 3D tối hơn màu nền ~24%
                float shade = Mathf.Lerp(0.76f, 1.0f, topMask);

                // Ánh sáng bóng nhẹ ở dải mép trên cùng của nút
                float highlightDist = RoundedBoxSdf(px, py, 8f, size - 28f, size - 16f, 16f, 8f);
                float gloss = Mathf.Clamp01(0.5f - highlightDist) * topMask * 0.12f;

                byte cVal = (byte)Mathf.Clamp(Mathf.RoundToInt(shade * 255f), 0, 255);
                byte r = (byte)Mathf.Clamp(cVal + Mathf.RoundToInt(gloss * 255f), 0, 255);
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(outerAlpha * 255f), 0, 255);
                cols[y * size + x] = new Color32(r, r, r, a);
            }
        }

        tex.SetPixels32(cols);
        tex.Apply(false, false);

        candyButtonSprite = Sprite.Create(
            tex,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(48f, 48f, 48f, 48f));
        return candyButtonSprite;
    }

    /// <summary>
    /// Sprite thẻ bo góc tròn mượt 9-slice có viền đổ bóng dịu bên dưới.
    /// </summary>
    public static Sprite GetRoundedCardSprite()
    {
        if (roundedCardSprite != null)
            return roundedCardSprite;

        const int size = 128;
        const float radius = 34f;
        const float rim = 7f;

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "KidsRoundedCard9Slice",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color32[] cols = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;

                float outerDist = RoundedBoxSdf(px, py, 2f, 2f, size - 4f, size - 4f, radius);
                float outerAlpha = Mathf.Clamp01(0.5f - outerDist);
                if (outerAlpha <= 0.001f)
                {
                    cols[y * size + x] = new Color32(255, 255, 255, 0);
                    continue;
                }

                float faceDist = RoundedBoxSdf(px, py, 2f, 2f + rim, size - 4f, size - 4f - rim, radius);
                float faceMask = Mathf.Clamp01(0.5f - faceDist);
                float shade = Mathf.Lerp(0.89f, 1.0f, faceMask);

                byte v = (byte)Mathf.Clamp(Mathf.RoundToInt(shade * 255f), 0, 255);
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(outerAlpha * 255f), 0, 255);
                cols[y * size + x] = new Color32(v, v, v, a);
            }
        }

        tex.SetPixels32(cols);
        tex.Apply(false, false);

        roundedCardSprite = Sprite.Create(
            tex,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(40f, 40f, 40f, 40f));
        return roundedCardSprite;
    }

    public static Sprite GetSoftPillFlatSprite()
    {
        if (softPillFlatSprite != null)
            return softPillFlatSprite;

        const int size = 96;
        const float radius = 32f;

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "KidsSoftPillFlat",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color32[] cols = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = RoundedBoxSdf(x + 0.5f, y + 0.5f, 2f, 2f, size - 4f, size - 4f, radius);
                float a = Mathf.Clamp01(0.5f - d);
                cols[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }

        tex.SetPixels32(cols);
        tex.Apply(false, false);

        softPillFlatSprite = Sprite.Create(
            tex,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(34f, 34f, 34f, 34f));
        return softPillFlatSprite;
    }

    public static Sprite GetCircleSprite()
    {
        if (circleSprite != null)
            return circleSprite;

        const int size = 96;
        float center = size * 0.5f;
        float radius = center - 2f;

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "KidsCircleSprite",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color32[] cols = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(center, center)) - radius;
                float a = Mathf.Clamp01(0.5f - d);
                cols[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }

        tex.SetPixels32(cols);
        tex.Apply(false, false);
        circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return circleSprite;
    }

    /// <summary>
    /// Tạo nút kẹo ngọt bo tròn chữ to kèm biểu tượng tròn xinh bên trái cho học sinh lớp 1.
    /// </summary>
    public static Button CreateCandyButton(
        string name,
        Transform parent,
        string labelText,
        Color bgColor,
        Color textColor,
        Vector2 size,
        float fontSize,
        KidsIconType iconType,
        Action onClick)
    {
        GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(KidsBouncyButton));
        btnGo.transform.SetParent(parent, false);

        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.sizeDelta = size;

        Image bgImg = btnGo.GetComponent<Image>();
        bgImg.sprite = GetCandyButtonSprite();
        bgImg.type = Image.Type.Sliced;
        bgImg.color = bgColor;
        bgImg.raycastTarget = true;

        Button btn = btnGo.GetComponent<Button>();
        btn.targetGraphic = bgImg;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1f, 1f, 1f, 1f);
        cb.pressedColor = new Color(0.92f, 0.94f, 0.98f, 1f);
        cb.selectedColor = Color.white;
        btn.colors = cb;

        if (onClick != null)
            btn.onClick.AddListener(() => onClick.Invoke());

        bool hasIcon = iconType != KidsIconType.None;
        float badgeDiameter = Mathf.Clamp(size.y * 0.58f, 40f, 64f);
        float leftTextPad = hasIcon ? (badgeDiameter + 24f) : 18f;

        if (hasIcon)
        {
            // Đĩa tròn mờ xinh xắn bao quanh icon giúp icon cực kỳ nổi bật
            GameObject badgeGo = new GameObject("IconBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(btnGo.transform, false);
            RectTransform badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 0.5f);
            badgeRt.anchorMax = new Vector2(0f, 0.5f);
            badgeRt.pivot = new Vector2(0f, 0.5f);
            badgeRt.anchoredPosition = new Vector2(16f, 3f);
            badgeRt.sizeDelta = new Vector2(badgeDiameter, badgeDiameter);

            Image badgeImg = badgeGo.GetComponent<Image>();
            badgeImg.sprite = GetCircleSprite();
            badgeImg.color = new Color(1f, 1f, 1f, 0.24f);
            badgeImg.raycastTarget = false;

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(badgeGo.transform, false);
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.16f, 0.16f);
            iconRt.anchorMax = new Vector2(0.84f, 0.84f);
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;

            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = GetIconSprite(iconType);
            iconImg.color = textColor;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
        }

        GameObject txtGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(btnGo.transform, false);
        RectTransform txtRt = txtGo.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(leftTextPad, 10f);
        txtRt.offsetMax = new Vector2(-16f, -4f);

        TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
        tmp.font = BoldFont;
        tmp.text = labelText;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = textColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = Mathf.Max(22f, fontSize * 0.68f);
        tmp.fontSizeMax = fontSize;
        tmp.raycastTarget = false;

        return btn;
    }

    /// <summary>
    /// Nâng cấp một Button có sẵn trong Scene sang giao diện kẹo ngọt bo tròn + chữ to Montserrat + Icon.
    /// </summary>
    public static void RestyleExistingButton(
        Button btn,
        string newLabel,
        Color bgColor,
        Color textColor,
        Vector2 size,
        float fontSize,
        KidsIconType iconType)
    {
        if (btn == null) return;

        RectTransform rt = btn.GetComponent<RectTransform>();
        if (rt != null)
            rt.sizeDelta = size;

        if (btn.GetComponent<KidsBouncyButton>() == null)
            btn.gameObject.AddComponent<KidsBouncyButton>();

        Image bgImg = btn.GetComponent<Image>();
        if (bgImg != null)
        {
            bgImg.sprite = GetCandyButtonSprite();
            bgImg.type = Image.Type.Sliced;
            bgImg.color = bgColor;
            btn.targetGraphic = bgImg;
        }

        Transform oldBadge = btn.transform.Find("IconBadge");
        if (oldBadge != null)
            UnityEngine.Object.Destroy(oldBadge.gameObject);

        bool hasIcon = iconType != KidsIconType.None;
        float badgeDiameter = Mathf.Clamp(size.y * 0.58f, 40f, 64f);
        float leftTextPad = hasIcon ? (badgeDiameter + 24f) : 18f;

        if (hasIcon)
        {
            GameObject badgeGo = new GameObject("IconBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(btn.transform, false);
            badgeGo.transform.SetAsFirstSibling();
            RectTransform badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 0.5f);
            badgeRt.anchorMax = new Vector2(0f, 0.5f);
            badgeRt.pivot = new Vector2(0f, 0.5f);
            badgeRt.anchoredPosition = new Vector2(16f, 3f);
            badgeRt.sizeDelta = new Vector2(badgeDiameter, badgeDiameter);

            Image badgeImg = badgeGo.GetComponent<Image>();
            badgeImg.sprite = GetCircleSprite();
            badgeImg.color = new Color(1f, 1f, 1f, 0.24f);
            badgeImg.raycastTarget = false;

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(badgeGo.transform, false);
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.16f, 0.16f);
            iconRt.anchorMax = new Vector2(0.84f, 0.84f);
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;

            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = GetIconSprite(iconType);
            iconImg.color = textColor;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
        }

        TMP_Text tmp = btn.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null)
        {
            tmp.font = BoldFont;
            tmp.text = newLabel;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = textColor;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = Mathf.Max(22f, fontSize * 0.68f);
            tmp.fontSizeMax = fontSize;
            tmp.raycastTarget = false;

            RectTransform txtRt = tmp.GetComponent<RectTransform>();
            if (txtRt != null)
            {
                txtRt.anchorMin = Vector2.zero;
                txtRt.anchorMax = Vector2.one;
                txtRt.offsetMin = new Vector2(leftTextPad, 10f);
                txtRt.offsetMax = new Vector2(-16f, -4f);
            }
        }
    }

    public static void UpdateButtonIconAndLabel(Button btn, string label, KidsIconType iconType, Color? bgColor = null)
    {
        if (btn == null) return;

        if (bgColor.HasValue)
        {
            Image bg = btn.GetComponent<Image>();
            if (bg != null) bg.color = bgColor.Value;
        }

        TMP_Text tmp = btn.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null)
            tmp.text = label;

        Transform iconT = btn.transform.Find("IconBadge/Icon");
        if (iconT != null)
        {
            Image iconImg = iconT.GetComponent<Image>();
            if (iconImg != null)
                iconImg.sprite = GetIconSprite(iconType);
        }
    }

    public static TMP_Text CreateText(
        string name,
        Transform parent,
        string content,
        float fontSize,
        FontStyles style,
        Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center,
        bool useMedium = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = useMedium ? MediumFont : BoldFont;
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        return tmp;
    }

    public static void AddPlayfulBubbles(Transform panelTransform)
    {
        // Các bong bóng tròn pastel trang trí 4 góc cho giao diện nhí nhảnh lớp 1
        CreateDecoBubble(panelTransform, "Bubble_TL1", new Vector2(0f, 1f), new Vector2(70f, -65f), 150f, new Color(1f, 1f, 1f, 0.42f));
        CreateDecoBubble(panelTransform, "Bubble_TL2", new Vector2(0f, 1f), new Vector2(180f, -130f), 76f, new Color(1f, 0.85f, 0.35f, 0.25f));
        CreateDecoBubble(panelTransform, "Bubble_TR1", new Vector2(1f, 1f), new Vector2(-80f, -70f), 165f, new Color(1f, 1f, 1f, 0.42f));
        CreateDecoBubble(panelTransform, "Bubble_BL1", new Vector2(0f, 0f), new Vector2(95f, 80f), 130f, new Color(0.45f, 0.78f, 1f, 0.20f));
        CreateDecoBubble(panelTransform, "Bubble_BR1", new Vector2(1f, 0f), new Vector2(-95f, 85f), 145f, new Color(1f, 0.65f, 0.76f, 0.22f));
    }

    private static void CreateDecoBubble(Transform parent, string name, Vector2 anchor, Vector2 pos, float diameter, Color col)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(diameter, diameter);

        Image img = go.GetComponent<Image>();
        img.sprite = GetCircleSprite();
        img.color = col;
        img.raycastTarget = false;
    }

    // =========================================================================
    // VẼ BIỂU TƯỢNG VECTOR ANTI-ALIASED SẮC NÉT CHO CẢ NÚT 2D & NÚT AR 3D
    // =========================================================================

    public static Sprite GetIconSprite(KidsIconType type)
    {
        if (type == KidsIconType.None)
            return null;

        if (iconCache.TryGetValue(type, out Sprite cached) && cached != null)
            return cached;

        const int s = 96;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            name = $"KidsIcon_{type}",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color32[] pixels = new Color32[s * s];
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                // Chuẩn hóa tọa độ [-1 .. 1], tâm tại (0, 0), trục Y hướng lên
                Vector2 p = new Vector2(((x + 0.5f) / s) * 2f - 1f, ((y + 0.5f) / s) * 2f - 1f);
                float sdf = EvaluateIconSdf(type, p);
                float pixelWidth = 2.2f / s;
                float alpha = Mathf.Clamp01(0.5f - sdf / pixelWidth);
                pixels[y * s + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);

        Sprite sp = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        iconCache[type] = sp;
        return sp;
    }

    private static float EvaluateIconSdf(KidsIconType type, Vector2 p)
    {
        switch (type)
        {
            case KidsIconType.Play:
            {
                // Tam giác Play bo tròn mũm mĩm
                Vector2 a = new Vector2(-0.42f, -0.56f);
                Vector2 b = new Vector2(-0.42f, 0.56f);
                Vector2 c = new Vector2(0.56f, 0.0f);
                return TriangleSdf(p, a, b, c) - 0.10f;
            }

            case KidsIconType.Check:
            {
                float d1 = SegmentSdf(p, new Vector2(-0.56f, -0.02f), new Vector2(-0.14f, -0.44f)) - 0.16f;
                float d2 = SegmentSdf(p, new Vector2(-0.14f, -0.44f), new Vector2(0.60f, 0.42f)) - 0.16f;
                return Mathf.Min(d1, d2);
            }

            case KidsIconType.Back:
            {
                float shaft = SegmentSdf(p, new Vector2(-0.52f, 0f), new Vector2(0.56f, 0f)) - 0.14f;
                float headTop = SegmentSdf(p, new Vector2(-0.56f, 0f), new Vector2(-0.08f, 0.46f)) - 0.14f;
                float headBot = SegmentSdf(p, new Vector2(-0.56f, 0f), new Vector2(-0.08f, -0.46f)) - 0.14f;
                return Mathf.Min(shaft, Mathf.Min(headTop, headBot));
            }

            case KidsIconType.Home:
            {
                float roof = TriangleSdf(p, new Vector2(-0.70f, 0.05f), new Vector2(0.70f, 0.05f), new Vector2(0f, 0.72f)) - 0.05f;
                float body = BoxSdf(p - new Vector2(0f, -0.28f), new Vector2(0.46f, 0.36f)) - 0.05f;
                float house = Mathf.Min(roof, body);
                float door = BoxSdf(p - new Vector2(0f, -0.40f), new Vector2(0.15f, 0.26f));
                return Mathf.Max(house, -door);
            }

            case KidsIconType.Replay:
            {
                float r = p.magnitude;
                float ring = Mathf.Abs(r - 0.54f) - 0.13f;
                float angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg; // [-180..180]
                // Cắt 1 khe nhỏ ở góc trên phải (25..75 độ)
                if (angle > 22f && angle < 74f)
                    ring = 1f;
                Vector2 tip = new Vector2(0.52f, 0.22f);
                float arrow = TriangleSdf(p, tip + new Vector2(0.22f, 0.04f), tip + new Vector2(-0.22f, 0.08f), tip + new Vector2(0.02f, -0.28f)) - 0.04f;
                return Mathf.Min(ring, arrow);
            }

            case KidsIconType.Pencil:
            {
                // Xoay bút chì nghiêng 45 độ
                float cos = 0.7071f, sin = 0.7071f;
                Vector2 q = new Vector2(p.x * cos + p.y * sin, -p.x * sin + p.y * cos);
                float body = BoxSdf(q - new Vector2(0f, 0.08f), new Vector2(0.20f, 0.42f)) - 0.03f;
                float eraser = BoxSdf(q - new Vector2(0f, 0.62f), new Vector2(0.20f, 0.10f)) - 0.04f;
                float tip = TriangleSdf(q, new Vector2(-0.22f, -0.38f), new Vector2(0.22f, -0.38f), new Vector2(0f, -0.76f)) - 0.02f;
                return Mathf.Min(body, Mathf.Min(eraser, tip));
            }

            case KidsIconType.Phone:
            {
                float outer = BoxSdf(p, new Vector2(0.42f, 0.64f)) - 0.10f;
                float screen = BoxSdf(p - new Vector2(0f, 0.06f), new Vector2(0.30f, 0.42f)) - 0.03f;
                float homeDot = p.magnitude < 2f ? (Vector2.Distance(p, new Vector2(0f, -0.51f)) - 0.07f) : 1f;
                float frame = Mathf.Max(outer, -screen);
                return Mathf.Max(frame, -homeDot);
            }

            case KidsIconType.Notebook:
            {
                float page = BoxSdf(p - new Vector2(0.04f, 0f), new Vector2(0.46f, 0.60f)) - 0.08f;
                float line1 = SegmentSdf(p, new Vector2(-0.22f, 0.26f), new Vector2(0.32f, 0.26f)) - 0.055f;
                float line2 = SegmentSdf(p, new Vector2(-0.22f, 0.00f), new Vector2(0.32f, 0.00f)) - 0.055f;
                float line3 = SegmentSdf(p, new Vector2(-0.22f, -0.26f), new Vector2(0.22f, -0.26f)) - 0.055f;
                float lines = Mathf.Min(line1, Mathf.Min(line2, line3));
                float rings = Mathf.Min(
                    SegmentSdf(p, new Vector2(-0.54f, 0.30f), new Vector2(-0.34f, 0.30f)) - 0.06f,
                    SegmentSdf(p, new Vector2(-0.54f, -0.30f), new Vector2(-0.34f, -0.30f)) - 0.06f);
                return Mathf.Min(Mathf.Max(page, -lines), rings);
            }

            case KidsIconType.EyeOpen:
            case KidsIconType.EyeClosed:
            {
                // Con mắt hạnh nhân: giao của 2 hình tròn lớn lệch trên/dưới
                float cTop = Vector2.Distance(p, new Vector2(0f, -0.58f)) - 0.88f;
                float cBot = Vector2.Distance(p, new Vector2(0f, 0.58f)) - 0.88f;
                float almond = Mathf.Max(cTop, cBot);
                float hole = Vector2.Distance(p, Vector2.zero) - 0.27f;
                float pupil = Vector2.Distance(p, Vector2.zero) - 0.13f;
                float eye = Mathf.Min(Mathf.Max(almond, -hole), pupil);

                if (type == KidsIconType.EyeClosed)
                {
                    float slash = SegmentSdf(p, new Vector2(-0.62f, -0.54f), new Vector2(0.62f, 0.54f)) - 0.10f;
                    float slashGap = SegmentSdf(p, new Vector2(-0.62f, -0.54f), new Vector2(0.62f, 0.54f)) - 0.19f;
                    eye = Mathf.Min(Mathf.Max(eye, -slashGap), slash);
                }
                return eye;
            }

            case KidsIconType.Eraser:
            {
                float cos = 0.766f, sin = 0.643f;
                Vector2 q = new Vector2(p.x * cos + p.y * sin, -p.x * sin + p.y * cos);
                float topHalf = BoxSdf(q - new Vector2(0f, 0.18f), new Vector2(0.30f, 0.24f)) - 0.06f;
                float botHalf = BoxSdf(q - new Vector2(0f, -0.24f), new Vector2(0.30f, 0.14f)) - 0.06f;
                float gap = BoxSdf(q - new Vector2(0f, -0.05f), new Vector2(0.40f, 0.035f));
                float ground = SegmentSdf(p, new Vector2(-0.56f, -0.62f), new Vector2(0.58f, -0.62f)) - 0.06f;
                return Mathf.Min(Mathf.Max(Mathf.Min(topHalf, botHalf), -gap), ground);
            }

            case KidsIconType.Camera:
            {
                float body = BoxSdf(p - new Vector2(0f, -0.06f), new Vector2(0.62f, 0.42f)) - 0.10f;
                float bump = BoxSdf(p - new Vector2(0f, 0.40f), new Vector2(0.24f, 0.12f)) - 0.06f;
                float cam = Mathf.Min(body, bump);
                float lensOuter = Vector2.Distance(p, new Vector2(0f, -0.06f)) - 0.28f;
                float lensInner = Vector2.Distance(p, new Vector2(0f, -0.06f)) - 0.15f;
                return Mathf.Min(Mathf.Max(cam, -lensOuter), lensInner);
            }

            case KidsIconType.Pin:
            {
                float head = Vector2.Distance(p, new Vector2(0f, 0.22f)) - 0.42f;
                float tip = TriangleSdf(p, new Vector2(-0.37f, 0.05f), new Vector2(0.37f, 0.05f), new Vector2(0f, -0.72f)) - 0.04f;
                float hole = Vector2.Distance(p, new Vector2(0f, 0.22f)) - 0.16f;
                return Mathf.Max(Mathf.Min(head, tip), -hole);
            }

            case KidsIconType.Star:
            default:
            {
                return Star5Sdf(p, 0.66f, 0.50f) - 0.08f;
            }
        }
    }

    // --- Các hàm Signed Distance Field 2D cơ bản ---

    private static float RoundedBoxSdf(float px, float py, float x, float y, float w, float h, float r)
    {
        float cx = x + w * 0.5f;
        float cy = y + h * 0.5f;
        float hx = Mathf.Max(0f, w * 0.5f - r);
        float hy = Mathf.Max(0f, h * 0.5f - r);
        float dx = Mathf.Abs(px - cx) - hx;
        float dy = Mathf.Abs(py - cy) - hy;
        float outside = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude;
        float inside = Mathf.Min(Mathf.Max(dx, dy), 0f);
        return outside + inside - r;
    }

    private static float BoxSdf(Vector2 p, Vector2 halfExtents)
    {
        Vector2 d = new Vector2(Mathf.Abs(p.x) - halfExtents.x, Mathf.Abs(p.y) - halfExtents.y);
        return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
    }

    private static float SegmentSdf(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
        return (pa - ba * h).magnitude;
    }

    private static float TriangleSdf(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
    {
        Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
        Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
        Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
        Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
        Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
        float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
        Vector2 d = Vector2.Min(
            Vector2.Min(
                new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
            new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
        return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
    }

    private static float Star5Sdf(Vector2 p, float r, float rf)
    {
        Vector2 k1 = new Vector2(0.809016994375f, -0.587785252292f);
        Vector2 k2 = new Vector2(-k1.x, k1.y);
        p.x = Mathf.Abs(p.x);
        p -= 2.0f * Mathf.Max(Vector2.Dot(k1, p), 0.0f) * k1;
        p -= 2.0f * Mathf.Max(Vector2.Dot(k2, p), 0.0f) * k2;
        p.x = Mathf.Abs(p.x);
        p.y -= r;
        Vector2 ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
        float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0.0f, r);
        return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
    }
}
