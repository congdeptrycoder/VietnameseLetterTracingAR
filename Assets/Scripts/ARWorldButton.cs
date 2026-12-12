using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Nút bấm AR 3D đặt trong không gian thực (bên cạnh thẻ chữ hoặc trên mặt bàn).
/// Thiết kế riêng cho học sinh Lớp 1: thân nút 3D bo tròn góc mượt kiểu viên kẹo nổi (Extruded Rounded Pill),
/// viền đế trắng sáng nổi bật, biểu tượng trực quan và chữ tiếng Việt font Montserrat thật to rõ,
/// hỗ trợ cả chạm trực tiếp trên màn hình lẫn chụm tay Pinch-to-Click (MediaPipe Hand Tracking).
/// </summary>
public class ARWorldButton : MonoBehaviour
{
    [Header("Định danh & Hiển thị")]
    public string buttonId;
    public string label = "Button";
    public KidsIconType iconType = KidsIconType.None;
    public Color normalColor = new Color(0.259f, 0.584f, 0.933f, 1f);
    public Color hoverColor = new Color(0.38f, 0.68f, 0.98f, 1f);
    public Color pressedColor = new Color(0.20f, 0.72f, 0.35f, 1f);
    public Color textColor = Color.white;
    public Color progressBarColor = new Color(1.00f, 0.82f, 0.16f, 1f);

    [Header("Kích thước ngoài đời (mét)")]
    public float widthMeters = 0.120f;
    public float heightMeters = 0.048f;
    public float thicknessMeters = 0.007f;

    [Header("Chống bấm đúp")]
    public float clickCooldown = 0.6f;

    [Header("Sự kiện khi được bấm")]
    public UnityEvent onClicked;
    public event Action<ARWorldButton> OnClicked;

    private MeshRenderer bodyRenderer;
    private Material bodyMaterial;
    private Material borderMaterial;
    private Mesh generatedBodyMesh;
    private Mesh generatedBorderMesh;
    private TMP_Text labelText;
    private Image iconImage;
    private Image dwellFillImage;
    private RectTransform dwellFillRect;
    private Transform visualRoot;
    private BoxCollider hitCollider;

    private float lastClickTime = -10f;
    private float pressFeedbackTimer;
    private bool isHovered;
    private float hoverProgress;
    private bool isBuilt;

    public bool IsHovered => isHovered;
    public float HoverProgress => hoverProgress;

    public void BuildVisual(
        string id,
        string displayLabel,
        Color baseColor,
        TMP_FontAsset fontAsset,
        float widthM = 0.120f,
        float heightM = 0.048f,
        float thicknessM = 0.007f,
        KidsIconType icon = KidsIconType.None)
    {
        buttonId = id;
        label = displayLabel;
        iconType = icon;
        normalColor = baseColor;
        hoverColor = Color.Lerp(baseColor, Color.white, 0.22f);
        pressedColor = Color.Lerp(baseColor, Color.black, 0.18f);
        widthMeters = widthM;
        heightMeters = heightM;
        thicknessMeters = thicknessM;

        TMP_FontAsset resolvedFont = KidsUITheme.BoldFont != null ? KidsUITheme.BoldFont : fontAsset;
        RebuildInternal(resolvedFont);
    }

    public void SetLabel(string newLabel)
    {
        label = newLabel;
        if (labelText != null)
            labelText.text = newLabel;
    }

    public void SetHoverState(bool hovering, float progress01 = 0f)
    {
        isHovered = hovering;
        hoverProgress = hovering ? Mathf.Clamp01(progress01) : 0f;

        if (dwellFillImage != null && dwellFillRect != null)
        {
            dwellFillRect.anchorMax = new Vector2(Mathf.Lerp(0.08f, 0.92f, hoverProgress), 0.19f);
            dwellFillImage.enabled = hoverProgress > 0.001f;
        }

        UpdateVisualAppearance();
    }

    public bool TriggerClick()
    {
        if (!isActiveAndEnabled)
            return false;

        if (Time.unscaledTime - lastClickTime < clickCooldown)
            return false;

        lastClickTime = Time.unscaledTime;
        pressFeedbackTimer = 0.24f;
        SetHoverState(false, 0f);
        UpdateVisualAppearance();

        onClicked?.Invoke();
        OnClicked?.Invoke(this);
        return true;
    }

    void Update()
    {
        if (pressFeedbackTimer > 0f)
        {
            pressFeedbackTimer -= Time.unscaledDeltaTime;
            if (pressFeedbackTimer <= 0f)
            {
                pressFeedbackTimer = 0f;
                UpdateVisualAppearance();
            }
        }
    }

    void OnDisable()
    {
        isHovered = false;
        hoverProgress = 0f;
        pressFeedbackTimer = 0f;
        if (dwellFillImage != null)
        {
            if (dwellFillRect != null)
                dwellFillRect.anchorMax = new Vector2(0.08f, 0.19f);
            dwellFillImage.enabled = false;
        }
        UpdateVisualAppearance();
    }

    void OnDestroy()
    {
        if (bodyMaterial != null) { Destroy(bodyMaterial); bodyMaterial = null; }
        if (borderMaterial != null) { Destroy(borderMaterial); borderMaterial = null; }
        if (generatedBodyMesh != null) { Destroy(generatedBodyMesh); generatedBodyMesh = null; }
        if (generatedBorderMesh != null) { Destroy(generatedBorderMesh); generatedBorderMesh = null; }
    }

    private void RebuildInternal(TMP_FontAsset fontAsset)
    {
        if (isBuilt)
        {
            SetLabel(label);
            if (iconImage != null)
                iconImage.sprite = KidsUITheme.GetIconSprite(iconType);
            UpdateVisualAppearance();
            return;
        }

        isBuilt = true;

        // 1. VisualRoot cho hiệu ứng nảy / lún khi bấm
        GameObject vRoot = new GameObject("VisualRoot");
        vRoot.transform.SetParent(transform, false);
        visualRoot = vRoot.transform;

        float cornerR = Mathf.Min(widthMeters, heightMeters) * 0.44f;

        // 2. Viền đế trắng kem bo tròn nổi khối 3D giúp nút AR cực kỳ tươi sáng, dễ nhìn trên cả bàn gỗ lẫn giấy trắng
        GameObject borderGo = new GameObject("RoundedBorderPlate", typeof(MeshFilter), typeof(MeshRenderer));
        borderGo.transform.SetParent(visualRoot, false);
        borderGo.transform.localPosition = Vector3.zero;
        generatedBorderMesh = CreateExtrudedRoundedRectMesh(
            widthMeters + 0.006f,
            heightMeters + 0.006f,
            thicknessMeters * 0.72f,
            cornerR + 0.003f,
            10);
        borderGo.GetComponent<MeshFilter>().sharedMesh = generatedBorderMesh;

        MeshRenderer borderRenderer = borderGo.GetComponent<MeshRenderer>();
        borderMaterial = CreateUnlitMaterial(new Color(1f, 0.99f, 0.96f, 1f));
        borderRenderer.sharedMaterial = borderMaterial;
        borderRenderer.shadowCastingMode = ShadowCastingMode.Off;
        borderRenderer.receiveShadows = false;

        // 3. Thân kẹo 3D bo tròn màu tươi sáng nằm chồng lên đế trắng
        GameObject bodyGo = new GameObject("RoundedCandyBody", typeof(MeshFilter), typeof(MeshRenderer));
        bodyGo.transform.SetParent(visualRoot, false);
        bodyGo.transform.localPosition = new Vector3(0f, thicknessMeters * 0.25f, 0f);
        generatedBodyMesh = CreateExtrudedRoundedRectMesh(
            widthMeters,
            heightMeters,
            thicknessMeters * 0.85f,
            cornerR,
            10);
        bodyGo.GetComponent<MeshFilter>().sharedMesh = generatedBodyMesh;

        bodyRenderer = bodyGo.GetComponent<MeshRenderer>();
        bodyMaterial = CreateUnlitMaterial(normalColor);
        bodyRenderer.sharedMaterial = bodyMaterial;
        bodyRenderer.shadowCastingMode = ShadowCastingMode.Off;
        bodyRenderer.receiveShadows = false;

        float topSurfaceY = thicknessMeters * 1.10f + 0.0007f;

        // 4. World-Space Canvas hiển thị Icon tròn + Chữ Montserrat-Bold to rõ + Thanh tiến trình Pinch
        GameObject canvasGo = new GameObject("LabelCanvas");
        canvasGo.transform.SetParent(visualRoot, false);
        canvasGo.transform.localPosition = new Vector3(0f, topSurfaceY, 0f);
        canvasGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        Canvas worldCanvas = canvasGo.AddComponent<Canvas>();
        worldCanvas.renderMode = RenderMode.WorldSpace;

        RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
        const float pixelsPerMeter = 2800f;
        float canvasW = widthMeters * pixelsPerMeter;
        float canvasH = heightMeters * pixelsPerMeter;
        canvasRect.sizeDelta = new Vector2(canvasW, canvasH);
        canvasRect.localScale = Vector3.one / pixelsPerMeter;

        // Thanh tiến trình chụm ngón tay (Pinch progress) bo tròn
        GameObject progressGo = new GameObject("DwellProgressBar");
        progressGo.transform.SetParent(canvasGo.transform, false);
        dwellFillRect = progressGo.AddComponent<RectTransform>();
        dwellFillRect.anchorMin = new Vector2(0.08f, 0.06f);
        dwellFillRect.anchorMax = new Vector2(0.08f, 0.19f);
        dwellFillRect.offsetMin = Vector2.zero;
        dwellFillRect.offsetMax = Vector2.zero;

        dwellFillImage = progressGo.AddComponent<Image>();
        dwellFillImage.sprite = KidsUITheme.GetSoftPillFlatSprite();
        dwellFillImage.type = Image.Type.Sliced;
        dwellFillImage.color = progressBarColor;
        dwellFillImage.enabled = false;
        dwellFillImage.raycastTarget = false;

        bool hasIcon = iconType != KidsIconType.None;
        float iconBadgeSize = Mathf.Clamp(canvasH * 0.56f, 44f, 82f);

        if (hasIcon)
        {
            GameObject badgeGo = new GameObject("IconBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(canvasGo.transform, false);
            RectTransform badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 0.5f);
            badgeRt.anchorMax = new Vector2(0f, 0.5f);
            badgeRt.pivot = new Vector2(0f, 0.5f);
            badgeRt.anchoredPosition = new Vector2(18f, 2f);
            badgeRt.sizeDelta = new Vector2(iconBadgeSize, iconBadgeSize);

            Image badgeImg = badgeGo.GetComponent<Image>();
            badgeImg.sprite = KidsUITheme.GetCircleSprite();
            badgeImg.color = new Color(1f, 1f, 1f, 0.26f);
            badgeImg.raycastTarget = false;

            GameObject icGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(badgeGo.transform, false);
            RectTransform icRt = icGo.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.15f, 0.15f);
            icRt.anchorMax = new Vector2(0.85f, 0.85f);
            icRt.offsetMin = Vector2.zero;
            icRt.offsetMax = Vector2.zero;

            iconImage = icGo.GetComponent<Image>();
            iconImage.sprite = KidsUITheme.GetIconSprite(iconType);
            iconImage.color = textColor;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
        }

        // Nhãn chữ Montserrat-Bold thật to và rõ nét cho học sinh lớp 1
        GameObject textGo = new GameObject("Label");
        textGo.transform.SetParent(canvasGo.transform, false);
        RectTransform textRect = textGo.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        float leftOffset = hasIcon ? (iconBadgeSize + 26f) : 16f;
        textRect.offsetMin = new Vector2(leftOffset, 14f);
        textRect.offsetMax = new Vector2(-16f, -8f);

        TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
        if (fontAsset != null)
            tmp.font = fontAsset;
        tmp.text = label;
        tmp.color = textColor;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 20f;
        tmp.fontSizeMax = 62f;
        tmp.textWrappingMode = (!string.IsNullOrEmpty(label) && label.Contains("\n"))
            ? TextWrappingModes.Normal
            : TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        labelText = tmp;

        // 5. BoxCollider rộng rãi giúp bé dễ chạm màn hình hoặc Pinch-to-Click bằng tay
        hitCollider = gameObject.GetComponent<BoxCollider>();
        if (hitCollider == null)
            hitCollider = gameObject.AddComponent<BoxCollider>();

        hitCollider.center = new Vector3(0f, thicknessMeters * 0.65f, 0f);
        hitCollider.size = new Vector3(widthMeters + 0.014f, Mathf.Max(thicknessMeters * 3f, 0.024f), heightMeters + 0.014f);

        UpdateVisualAppearance();
    }

    private void UpdateVisualAppearance()
    {
        if (bodyMaterial != null)
        {
            Color targetCol = pressFeedbackTimer > 0f
                ? pressedColor
                : (isHovered ? hoverColor : normalColor);

            if (bodyMaterial.HasProperty("_BaseColor"))
                bodyMaterial.SetColor("_BaseColor", targetCol);
            if (bodyMaterial.HasProperty("_Color"))
                bodyMaterial.SetColor("_Color", targetCol);
        }

        if (visualRoot != null)
        {
            float yOffset = pressFeedbackTimer > 0f ? -thicknessMeters * 0.35f : 0f;
            float scale = pressFeedbackTimer > 0f ? 0.94f : (isHovered ? 1.07f : 1f);
            visualRoot.localPosition = new Vector3(0f, yOffset, 0f);
            visualRoot.localScale = new Vector3(scale, 1f, scale);
        }
    }

    /// <summary>
    /// Sinh khối hộp chữ nhật 3D bo tròn 4 góc mượt mà trong mặt phẳng XZ, đùn cao theo trục +Y.
    /// </summary>
    private static Mesh CreateExtrudedRoundedRectMesh(float width, float depth, float height, float cornerRadius, int arcSteps = 8)
    {
        Mesh mesh = new Mesh { name = "RoundedPillButton3D" };

        float r = Mathf.Clamp(cornerRadius, 0.001f, Mathf.Min(width, depth) * 0.49f);
        float hx = Mathf.Max(0f, width * 0.5f - r);
        float hz = Mathf.Max(0f, depth * 0.5f - r);
        int steps = Mathf.Max(3, arcSteps);

        // Chu vi 2D đi ngược chiều kim đồng hồ trong mặt phẳng (X, Z) khi nhìn từ +Y xuống
        List<Vector2> ring = new List<Vector2>((steps + 1) * 4);
        Vector2[] centers = new Vector2[]
        {
            new Vector2( hx,  hz), // Góc 0..90 độ
            new Vector2(-hx,  hz), // Góc 90..180 độ
            new Vector2(-hx, -hz), // Góc 180..270 độ
            new Vector2( hx, -hz)  // Góc 270..360 độ
        };

        for (int c = 0; c < 4; c++)
        {
            float startAng = c * Mathf.PI * 0.5f;
            for (int s = 0; s <= steps; s++)
            {
                if (c > 0 && s == 0 && (c == 1 ? hx <= 1e-5f : (c == 2 ? hz <= 1e-5f : hx <= 1e-5f)))
                    continue;

                float ang = startAng + (s / (float)steps) * (Mathf.PI * 0.5f);
                ring.Add(new Vector2(centers[c].x + Mathf.Cos(ang) * r, centers[c].y + Mathf.Sin(ang) * r));
            }
        }

        int m = ring.Count;
        List<Vector3> verts = new List<Vector3>(m * 4 + 2);
        List<Vector3> norms = new List<Vector3>(m * 4 + 2);
        List<int> tris = new List<int>(m * 12);

        // 1. Mặt trên (y = height, pháp tuyến +Y)
        int topCenterIdx = verts.Count;
        verts.Add(new Vector3(0f, height, 0f));
        norms.Add(Vector3.up);
        int topRingStart = verts.Count;
        for (int i = 0; i < m; i++)
        {
            verts.Add(new Vector3(ring[i].x, height, ring[i].y));
            norms.Add(Vector3.up);
        }
        for (int i = 0; i < m; i++)
        {
            int next = (i + 1) % m;
            // Nhìn từ +Y xuống: ring đi CCW nên thứ tự thuận chiều kim đồng hồ cho Unity (+Y normal) là (center, next, cur)
            tris.Add(topCenterIdx);
            tris.Add(topRingStart + next);
            tris.Add(topRingStart + i);
        }

        // 2. Mặt đáy (y = 0, pháp tuyến -Y)
        int botCenterIdx = verts.Count;
        verts.Add(new Vector3(0f, 0f, 0f));
        norms.Add(Vector3.down);
        int botRingStart = verts.Count;
        for (int i = 0; i < m; i++)
        {
            verts.Add(new Vector3(ring[i].x, 0f, ring[i].y));
            norms.Add(Vector3.down);
        }
        for (int i = 0; i < m; i++)
        {
            int next = (i + 1) % m;
            tris.Add(botCenterIdx);
            tris.Add(botRingStart + i);
            tris.Add(botRingStart + next);
        }

        // 3. Thành bên bo tròn mượt
        int sideStart = verts.Count;
        for (int i = 0; i < m; i++)
        {
            int prev = (i - 1 + m) % m;
            int next = (i + 1) % m;
            Vector2 tangent = (ring[next] - ring[prev]).normalized;
            Vector3 outward = new Vector3(tangent.y, 0f, -tangent.x).normalized;

            verts.Add(new Vector3(ring[i].x, 0f, ring[i].y));
            norms.Add(outward);

            verts.Add(new Vector3(ring[i].x, height, ring[i].y));
            norms.Add(outward);
        }
        for (int i = 0; i < m; i++)
        {
            int next = (i + 1) % m;
            int b0 = sideStart + i * 2;
            int t0 = b0 + 1;
            int b1 = sideStart + next * 2;
            int t1 = b1 + 1;

            tris.Add(b0);
            tris.Add(t0);
            tris.Add(t1);

            tris.Add(b0);
            tris.Add(t1);
            tris.Add(b1);
        }

        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Material CreateUnlitMaterial(Color color)
    {
        Shader shader = Shader.Find("Unlit/Color");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");

        Material mat = new Material(shader);
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", color);
        return mat;
    }
}
