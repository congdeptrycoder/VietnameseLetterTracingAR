using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Vuforia;

/// <summary>
/// Điều khiển hoạt ảnh theo vết 3D (StrokeReveal) kết hợp đổ bóng mềm thời gian thực (ARShadowCatcher)
/// cho cả chữ 'a' (2 nét 3D) và chữ 'ă' (3 nét 3D, tự động sinh thêm mesh ống 3D cho dấu trăng nếu thiếu).
/// Đồng thời tự động căn góc đèn Directional Light và cấu hình Shadow Distance sắc nét trên cả PC & Android.
/// </summary>
public class StrokeMeshAnimator : MonoBehaviour
{
    public event Action OnAnimationStarted;
    public event Action OnAnimationCompleted;
    public event Action OnAnimationCleared;

    [Header("Định danh chữ cái ('a' hoặc 'aw', tự nhận diện từ ImageTarget nếu để trống)")]
    public string letterId = "";
    [Tooltip("Bật tự động tạo nét 3D thứ 3 (dấu trăng) cho chữ 'ă' nếu model FBX mới chỉ có 2 nét")]
    public bool autoBuildBreveForAW = true;

    [Header("Các MeshRenderer nét chữ 3D")]
    public MeshRenderer stroke1; // Nét 1 (bụng chữ)
    public MeshRenderer stroke2; // Nét 2 (nét móc)
    public MeshRenderer stroke3; // Nét 3 (dấu trăng chữ ă - tự sinh nếu để trống với chữ ă)
    public List<MeshRenderer> extraStrokes = new List<MeshRenderer>();

    [Header("Tự động nhận diện nét & Material cho model FBX")]
    public bool autoCollectChildRenderers = true;
    [Tooltip("Thứ tự tên object con trong FBX cần vẽ lần lượt (ví dụ: NurbsPath, NurbsPath.001, NurbsCurve)")]
    public string[] strokeOrderNames;
    public Material strokeRevealMaterial;
    public Color strokeColor = new Color(1f, 0.1f, 0.12f, 1f);

    [Header("Thời gian vẽ từng nét (giây)")]
    public float stroke1Duration = 2.0f;
    public float pauseBetweenStrokes = 0.3f;
    public float stroke2Duration = 0.85f;
    public float stroke3Duration = 0.65f;

    [Header("Cấu hình đổ bóng AR xuống mặt thẻ")]
    public Material shadowCatcherMaterial;
    public Vector3 cardLightEulerOffset = new Vector3(75f, -25f, 0f);

    private readonly List<Material> strokeMaterials = new List<Material>();
    private readonly List<Material> shadowMaterials = new List<Material>();
    private readonly List<MeshRenderer> shadowRenderers = new List<MeshRenderer>();
    private readonly List<float> strokeDurations = new List<float>();
    private Mesh generatedBreveMesh;
    private Transform parentTargetTransform;
    private ImageTargetBehaviour parentImageTarget;
    private Light cachedDirectionalLight;
    private GameObject runtimeShadowPlane;
    private bool isPrepared;

    private static StrokeMeshAnimator activeLightOwner;

    void Awake()
    {
        EnsurePrepared();
        ResetStrokes();
    }

    void LateUpdate()
    {
        // Giữ hướng đèn chiếu theo mặt phẳng thẻ chữ đang hiển thị để bóng đổ luôn mềm và đúng góc trên mọi tư thế cầm thẻ
        if (activeLightOwner == this && parentTargetTransform != null)
        {
            Light dirLight = ResolveDirectionalLight();
            if (dirLight != null)
            {
                dirLight.transform.rotation = parentTargetTransform.rotation * Quaternion.Euler(cardLightEulerOffset);
            }
        }

        UpdateProjectedShadowTransforms();
    }

    void OnDestroy()
    {
        if (activeLightOwner == this)
            activeLightOwner = null;

        if (generatedBreveMesh != null)
        {
            Destroy(generatedBreveMesh);
            generatedBreveMesh = null;
        }
    }

    private void EnsurePrepared()
    {
        if (isPrepared)
            return;
        isPrepared = true;

        EnforceSharpARShadowSettings();

        parentImageTarget = GetComponentInParent<ImageTargetBehaviour>(true);
        parentTargetTransform = parentImageTarget != null ? parentImageTarget.transform : transform.parent;

        if (string.IsNullOrWhiteSpace(letterId) && parentImageTarget != null)
        {
            letterId = parentImageTarget.TargetName;
        }
        string normId = (letterId ?? string.Empty).Trim().ToLowerInvariant();

        // Thu thập danh sách nét theo thứ tự: ưu tiên gán tay, sau đó tự lấy từ FBX con theo strokeOrderNames
        List<MeshRenderer> resolvedStrokes = CollectAndOrderStrokeRenderers();
        bool builtProceduralA = false;

        // Chữ 'a' chưa có mesh FBX: dựng 2 nét ống 3D từ tọa độ nét của StrokeAnimator
        if (normId == "a" && resolvedStrokes.Count == 0)
        {
            BuildProceduralLetterFromStrokeAnimator();
            builtProceduralA = true;
            if (stroke1 != null) resolvedStrokes.Add(stroke1);
            if (stroke2 != null) resolvedStrokes.Add(stroke2);
        }

        // Nâng nhẹ stroke2 lên 0.4mm chỉ với ống 3D phẳng dựng bằng code để tránh z-fighting
        if (builtProceduralA && stroke1 != null && stroke2 != null && parentTargetTransform != null)
        {
            Vector3 worldOffset = parentTargetTransform.up * 0.0004f;
            stroke2.transform.position += worldOffset;
        }

        // Nếu là chữ 'ă' ('aw') mà chưa có mesh nét 3 (dấu trăng), tự động dựng mesh ống 3D bo tròn khớp tỉ lệ bụng chữ
        if ((normId == "aw" || normId == "ă") && autoBuildBreveForAW && stroke3 == null && stroke1 != null)
        {
            stroke3 = BuildProceduralBreveStroke3D();
            if (stroke3 != null && !resolvedStrokes.Contains(stroke3))
                resolvedStrokes.Add(stroke3);
        }

        // Đảm bảo mặt phẳng hứng bóng ARShadowCatcher tồn tại dưới chân model chữ
        EnsureShadowCatcherPlane();

        // Cấu hình Shader Custom/StrokeReveal + ShadowCasting + danh sách Material riêng biệt cho từng nét
        strokeMaterials.Clear();
        shadowMaterials.Clear();
        shadowRenderers.Clear();
        strokeDurations.Clear();

        for (int i = 0; i < resolvedStrokes.Count; i++)
        {
            MeshRenderer mr = resolvedStrokes[i];
            if (mr == null)
                continue;

            EnsureStrokeRevealMaterial(mr);
            ConfigureStrokeRenderer(mr);

            Material instanceMat = mr.material;
            instanceMat.SetColor("_Color", strokeColor);
            instanceMat.SetFloat("_Progress", 0f);

            strokeMaterials.Add(instanceMat);
            shadowMaterials.Add(CreateProjectedShadowMaterial(mr));
            strokeDurations.Add(GetStrokeDuration(i));
        }

        UpdateProjectedShadowTransforms();
    }

    private List<MeshRenderer> CollectAndOrderStrokeRenderers()
    {
        List<MeshRenderer> result = new List<MeshRenderer>();

        void AddUnique(MeshRenderer mr)
        {
            if (mr != null && !result.Contains(mr) && mr.gameObject.name != "ShadowPlane" && !mr.gameObject.name.EndsWith("_Shadow"))
                result.Add(mr);
        }

        AddUnique(stroke1);
        AddUnique(stroke2);
        AddUnique(stroke3);
        if (extraStrokes != null)
        {
            for (int i = 0; i < extraStrokes.Count; i++)
                AddUnique(extraStrokes[i]);
        }

        if (result.Count == 0 && autoCollectChildRenderers)
        {
            MeshRenderer[] childRenderers = GetComponentsInChildren<MeshRenderer>(true);
            if (strokeOrderNames != null && strokeOrderNames.Length > 0)
            {
                for (int n = 0; n < strokeOrderNames.Length; n++)
                {
                    string expected = (strokeOrderNames[n] ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(expected))
                        continue;

                    for (int c = 0; c < childRenderers.Length; c++)
                    {
                        MeshRenderer mr = childRenderers[c];
                        if (mr != null &&
                            mr.gameObject.name != "ShadowPlane" &&
                            !mr.gameObject.name.EndsWith("_Shadow") &&
                            string.Equals(mr.gameObject.name, expected, StringComparison.OrdinalIgnoreCase))
                        {
                            AddUnique(mr);
                        }
                    }
                }
            }

            for (int c = 0; c < childRenderers.Length; c++)
                AddUnique(childRenderers[c]);

            if (stroke1 == null && result.Count > 0) stroke1 = result[0];
            if (stroke2 == null && result.Count > 1) stroke2 = result[1];
            if (stroke3 == null && result.Count > 2) stroke3 = result[2];
        }

        return result;
    }

    private float GetStrokeDuration(int index)
    {
        switch (index)
        {
            case 0: return Mathf.Max(0.15f, stroke1Duration);
            case 1: return Mathf.Max(0.15f, stroke2Duration);
            default: return Mathf.Max(0.15f, stroke3Duration);
        }
    }

    private void EnsureStrokeRevealMaterial(MeshRenderer mr)
    {
        if (mr == null)
            return;

        Material current = mr.sharedMaterial;
        if (current != null && current.shader != null && current.shader.name == "Custom/StrokeReveal")
            return;

        Material template = strokeRevealMaterial;
        if (template == null)
            template = Resources.Load<Material>("Mat_StrokeReveal");

        if (template != null)
        {
            mr.sharedMaterial = new Material(template);
            return;
        }

        Shader revealShader = Shader.Find("Custom/StrokeReveal");
        if (revealShader != null)
        {
            Material mat = new Material(revealShader);
            mat.SetColor("_Color", strokeColor);
            mat.SetFloat("_Progress", 0f);
            mr.sharedMaterial = mat;
        }
        else
        {
            Debug.LogWarning($"[StrokeMeshAnimator] Không tìm thấy shader Custom/StrokeReveal cho '{mr.gameObject.name}'.");
        }
    }

    private readonly List<Mesh> proceduralMeshes = new List<Mesh>();

    private void BuildProceduralLetterFromStrokeAnimator()
    {
        StrokeAnimator src = parentTargetTransform != null
            ? parentTargetTransform.GetComponentInChildren<StrokeAnimator>(true)
            : FindAnyObjectByType<StrokeAnimator>(FindObjectsInactive.Include);
        Shader sh = Shader.Find("Custom/StrokeReveal");
        if (src == null || sh == null)
        {
            Debug.LogWarning("[StrokeMeshAnimator] Không dựng được nét 3D chữ a (thiếu StrokeAnimator hoặc shader).");
            return;
        }

        float bw = src.BoxWidthMeters;
        float bh = src.BoxHeightMeters;
        float y = 0.0032f;
        float radius = 0.0028f;
        Vector2[][] strokes = src.StrokesNormalized;
        MeshRenderer[] made = new MeshRenderer[strokes.Length];

        for (int s = 0; s < strokes.Length; s++)
        {
            Vector3[] pts = new Vector3[strokes[s].Length];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = new Vector3((strokes[s][i].x - 0.5f) * bw, y, (strokes[s][i].y - 0.5f) * bh);

            Mesh mesh = BuildRoundedTubeMesh(pts, radius, 14, 4);
            proceduralMeshes.Add(mesh);

            GameObject go = new GameObject("Stroke" + (s + 1) + "_Tube3D");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            Material m = new Material(sh);
            m.SetColor("_Color", new Color(1f, 0.1f, 0.12f, 1f));
            m.SetFloat("_Progress", 0f);
            mr.sharedMaterial = m;
            made[s] = mr;
        }

        if (made.Length > 0) stroke1 = made[0];
        if (made.Length > 1) stroke2 = made[1];
    }

    private static void ConfigureStrokeRenderer(MeshRenderer mr)
    {
        if (mr == null)
            return;

        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = false;
    }

    private void EnforceSharpARShadowSettings()
    {
        // Đảm bảo bóng đổ AR ở khoảng cách thẻ 20-50cm luôn bật và sắc nét trên cả Android lẫn PC Editor
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.shadowProjection = ShadowProjection.StableFit;
        QualitySettings.shadowCascades = 1;
        if (QualitySettings.shadowDistance > 1.2f || QualitySettings.shadowDistance < 0.6f)
        {
            QualitySettings.shadowDistance = 1.0f;
        }

        Light dirLight = ResolveDirectionalLight();
        if (dirLight != null)
        {
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 1f;
            // Nét chữ 3D chỉ dày 3-8mm nên bias/normalBias phải rất nhỏ để không làm mất bóng
            dirLight.shadowBias = 0.0008f;
            dirLight.shadowNormalBias = 0.001f;
            dirLight.shadowNearPlane = 0.05f;
            if (dirLight.intensity < 1.5f)
                dirLight.intensity = 2.0f;
        }
    }

    private Light ResolveDirectionalLight()
    {
        if (cachedDirectionalLight != null && cachedDirectionalLight.isActiveAndEnabled)
            return cachedDirectionalLight;

        Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
            {
                cachedDirectionalLight = lights[i];
                // Đưa đèn ra cấp gốc Scene nếu đang nằm dưới một ImageTarget bị ẩn để dùng chung ổn định cho cả chữ a và ă
                if (cachedDirectionalLight.transform.parent != null &&
                    cachedDirectionalLight.GetComponentInParent<ImageTargetBehaviour>(true) != null)
                {
                    cachedDirectionalLight.transform.SetParent(null, true);
                }
                if (!cachedDirectionalLight.gameObject.activeSelf)
                    cachedDirectionalLight.gameObject.SetActive(true);
                return cachedDirectionalLight;
            }
        }
        return null;
    }

    private void EnsureShadowCatcherPlane()
    {
        if (parentTargetTransform == null)
            return;

        // Tắt ShadowPlane để tránh màng đen trên nền AR; bóng nét chữ được vẽ trực tiếp bằng Custom/StrokeShadow
        Transform existing = parentTargetTransform.Find("ShadowPlane");
        if (existing != null)
        {
            existing.gameObject.SetActive(false);
        }
    }

    private Material CreateProjectedShadowMaterial(MeshRenderer sourceRenderer)
    {
        if (sourceRenderer == null)
            return null;

        MeshFilter sourceMf = sourceRenderer.GetComponent<MeshFilter>();
        if (sourceMf == null || sourceMf.sharedMesh == null)
            return null;

        Shader shadowShader = Shader.Find("Custom/StrokeShadow");
        if (shadowShader == null)
            return null;

        Transform existing = sourceRenderer.transform.Find(sourceRenderer.gameObject.name + "_Shadow");
        GameObject shadowGo = existing != null ? existing.gameObject : new GameObject(sourceRenderer.gameObject.name + "_Shadow");
        if (existing == null)
        {
            shadowGo.transform.SetParent(sourceRenderer.transform, false);
            shadowGo.transform.localPosition = Vector3.zero;
            shadowGo.transform.localRotation = Quaternion.identity;
            shadowGo.transform.localScale = Vector3.one;
        }

        MeshFilter shadowMf = shadowGo.GetComponent<MeshFilter>();
        if (shadowMf == null)
            shadowMf = shadowGo.AddComponent<MeshFilter>();
        shadowMf.sharedMesh = sourceMf.sharedMesh;

        MeshRenderer shadowMr = shadowGo.GetComponent<MeshRenderer>();
        if (shadowMr == null)
            shadowMr = shadowGo.AddComponent<MeshRenderer>();
        shadowMr.shadowCastingMode = ShadowCastingMode.Off;
        shadowMr.receiveShadows = false;

        Material shadowMat = new Material(shadowShader);
        shadowMat.SetColor("_Color", new Color(0f, 0f, 0f, 0.28f));
        shadowMat.SetFloat("_Progress", 0f);
        shadowMr.sharedMaterial = shadowMat;
        shadowMr.enabled = false;
        shadowRenderers.Add(shadowMr);
        return shadowMat;
    }

    private void UpdateProjectedShadowTransforms()
    {
        if (parentTargetTransform == null || shadowMaterials.Count == 0)
            return;

        Vector4 origin = parentTargetTransform.position;
        Vector4 up = parentTargetTransform.up;
        Vector3 offset = parentTargetTransform.right * -0.0045f + parentTargetTransform.forward * 0.002f;
        Vector4 offsetVec = new Vector4(offset.x, offset.y, offset.z, 0f);

        for (int i = 0; i < shadowMaterials.Count; i++)
        {
            Material sm = shadowMaterials[i];
            if (sm == null)
                continue;
            sm.SetVector("_CardOrigin", origin);
            sm.SetVector("_CardUp", up);
            sm.SetVector("_ShadowOffset", offsetVec);
        }
    }

    /// <summary>
    /// Sinh mesh ống 3D bo tròn đầu mút cho nét thứ 3 (dấu trăng) của chữ 'ă',
    /// tự động đo bounding box của stroke1 (bụng chữ) trong hệ tọa độ mặt thẻ để căn khít 100%.
    /// </summary>
    private MeshRenderer BuildProceduralBreveStroke3D()
    {
        MeshFilter mf1 = stroke1 != null ? stroke1.GetComponent<MeshFilter>() : null;
        if (mf1 == null || mf1.sharedMesh == null || parentTargetTransform == null)
            return null;

        Vector3[] verts1 = mf1.sharedMesh.vertices;
        if (verts1 == null || verts1.Length == 0)
            return null;

        Transform t1 = stroke1.transform;
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        float minZ = float.MaxValue, maxZ = float.MinValue;

        for (int i = 0; i < verts1.Length; i++)
        {
            Vector3 pTarget = parentTargetTransform.InverseTransformPoint(t1.TransformPoint(verts1[i]));
            if (pTarget.x < minX) minX = pTarget.x;
            if (pTarget.x > maxX) maxX = pTarget.x;
            if (pTarget.y < minY) minY = pTarget.y;
            if (pTarget.y > maxY) maxY = pTarget.y;
            if (pTarget.z < minZ) minZ = pTarget.z;
            if (pTarget.z > maxZ) maxZ = pTarget.z;
        }

        float bellyWidth = Mathf.Max(0.02f, maxX - minX);
        float bellyHeight = Mathf.Max(0.02f, maxZ - minZ);
        float bellyCenterX = (minX + maxX) * 0.5f;
        float bellyCenterY = Mathf.Max(0.006f, (minY + maxY) * 0.5f);
        float tubeRadius = Mathf.Clamp((maxY - minY) * 0.48f, 0.0020f, 0.0042f);

        // Tỉ lệ chuẩn dấu trăng tiểu học nằm ngay phía trên bụng chữ ă
        float breveWidth = bellyWidth * 0.48f;
        float breveBottomZ = maxZ + bellyHeight * 0.135f;
        float breveDepthZ = bellyHeight * 0.125f;

        const int curveSamples = 24;
        Vector3[] centerlineInTarget = new Vector3[curveSamples];
        for (int i = 0; i < curveSamples; i++)
        {
            float u = i / (float)(curveSamples - 1); // 0 (trái) -> 1 (phải)
            float angle = Mathf.Lerp(Mathf.PI, Mathf.PI * 2f, u); // Nửa dưới đường tròn: võng xuống mềm mại
            float x = bellyCenterX + Mathf.Cos(angle) * (breveWidth * 0.5f);
            float z = breveBottomZ + (1f + Mathf.Sin(angle)) * breveDepthZ;
            centerlineInTarget[i] = new Vector3(x, bellyCenterY, z);
        }

        GameObject breveGo = new GameObject("Stroke3_Breve3D");
        breveGo.transform.SetParent(transform, false);
        breveGo.transform.localPosition = Vector3.zero;
        breveGo.transform.localRotation = Quaternion.identity;
        breveGo.transform.localScale = Vector3.one;

        // Chuyển các điểm đường tâm sang local space của breveGo để gắn gọn bên trong cùng hierarchy của model chữ
        Vector3[] localCenterline = new Vector3[curveSamples];
        float parentScale = Mathf.Max(0.001f, breveGo.transform.lossyScale.x);
        for (int i = 0; i < curveSamples; i++)
        {
            Vector3 worldPt = parentTargetTransform.TransformPoint(centerlineInTarget[i]);
            localCenterline[i] = breveGo.transform.InverseTransformPoint(worldPt);
        }
        float localRadius = tubeRadius / parentScale;

        generatedBreveMesh = BuildRoundedTubeMesh(localCenterline, localRadius, radialSegments: 14, capRings: 4);

        MeshFilter mf = breveGo.AddComponent<MeshFilter>();
        mf.sharedMesh = generatedBreveMesh;

        MeshRenderer mr = breveGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = stroke1.sharedMaterial;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = false;

        return mr;
    }

    /// <summary>
    /// Tạo mesh ống 3D tròn mượt có nắp cầu 2 đầu và UV.x chuẩn hóa [0..1] theo chiều dài đường cong
    /// để tương thích tuyệt đối với shader Custom/StrokeReveal (cả màu nét lẫn bóng đổ ShadowCaster).
    /// </summary>
    public static Mesh BuildRoundedTubeMesh(Vector3[] points, float radius, int radialSegments = 14, int capRings = 4)
    {
        Mesh mesh = new Mesh { name = "ProceduralStroke3DTube" };
        if (points == null || points.Length < 2)
            return mesh;

        int n = points.Length;
        float[] cumLen = new float[n];
        float totalLen = 0f;
        for (int i = 1; i < n; i++)
        {
            totalLen += Vector3.Distance(points[i - 1], points[i]);
            cumLen[i] = totalLen;
        }
        float totalWithCaps = Mathf.Max(1e-5f, totalLen + 2f * radius);

        // Tính khung trực chuẩn song song (Parallel Transport Frame) chống xoắn ống
        Vector3[] tangents = new Vector3[n];
        Vector3[] normals = new Vector3[n];
        Vector3[] binormals = new Vector3[n];

        for (int i = 0; i < n; i++)
        {
            Vector3 dir;
            if (i == 0) dir = points[1] - points[0];
            else if (i == n - 1) dir = points[n - 1] - points[n - 2];
            else dir = points[i + 1] - points[i - 1];

            tangents[i] = dir.sqrMagnitude > 1e-10f ? dir.normalized : Vector3.right;
        }

        Vector3 upRef = Mathf.Abs(Vector3.Dot(tangents[0], Vector3.up)) < 0.92f ? Vector3.up : Vector3.forward;
        normals[0] = Vector3.Cross(upRef, tangents[0]).normalized;
        binormals[0] = Vector3.Cross(tangents[0], normals[0]).normalized;

        for (int i = 1; i < n; i++)
        {
            Vector3 prevN = normals[i - 1];
            Vector3 proj = prevN - tangents[i] * Vector3.Dot(prevN, tangents[i]);
            normals[i] = proj.sqrMagnitude > 1e-8f ? proj.normalized : normals[i - 1];
            binormals[i] = Vector3.Cross(tangents[i], normals[i]).normalized;
        }

        List<Vector3> verts = new List<Vector3>();
        List<Vector3> norms = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        int ringStride = radialSegments + 1;

        void AddRing(Vector3 center, Vector3 tAxis, Vector3 nAxis, Vector3 bAxis, float ringRadius, float axialOffset, float normalAxialMix, float uvX)
        {
            for (int s = 0; s <= radialSegments; s++)
            {
                float frac = s / (float)radialSegments;
                float phi = frac * Mathf.PI * 2f;
                float cosP = Mathf.Cos(phi);
                float sinP = Mathf.Sin(phi);

                Vector3 radialDir = nAxis * cosP + bAxis * sinP;
                Vector3 pos = center + tAxis * axialOffset + radialDir * ringRadius;
                Vector3 nrm = (radialDir * Mathf.Sqrt(Mathf.Max(0f, 1f - normalAxialMix * normalAxialMix)) + tAxis * normalAxialMix).normalized;

                verts.Add(pos);
                norms.Add(nrm);
                uvs.Add(new Vector2(Mathf.Clamp01(uvX), frac));
            }
        }

        int totalRings = 0;

        // 1. Nắp cầu đầu bắt đầu (Start Hemisphere Cap)
        for (int c = capRings; c >= 1; c--)
        {
            float theta = (c / (float)capRings) * (Mathf.PI * 0.5f); // pi/2 -> >0
            float rRing = Mathf.Cos(theta) * radius;
            float axOff = -Mathf.Sin(theta) * radius;
            float uvX = (radius + axOff) / totalWithCaps;
            AddRing(points[0], tangents[0], normals[0], binormals[0], rRing, axOff, -Mathf.Sin(theta), uvX);
            totalRings++;
        }

        // 2. Thân ống chính dọc theo đường tâm
        for (int i = 0; i < n; i++)
        {
            float uvX = (radius + cumLen[i]) / totalWithCaps;
            AddRing(points[i], tangents[i], normals[i], binormals[i], radius, 0f, 0f, uvX);
            totalRings++;
        }

        // 3. Nắp cầu đầu kết thúc (End Hemisphere Cap)
        for (int c = 1; c <= capRings; c++)
        {
            float theta = (c / (float)capRings) * (Mathf.PI * 0.5f);
            float rRing = Mathf.Cos(theta) * radius;
            float axOff = Mathf.Sin(theta) * radius;
            float uvX = (radius + totalLen + axOff) / totalWithCaps;
            AddRing(points[n - 1], tangents[n - 1], normals[n - 1], binormals[n - 1], rRing, axOff, Mathf.Sin(theta), uvX);
            totalRings++;
        }

        // Nối lưới tam giác giữa các vòng liên tiếp
        for (int r = 0; r < totalRings - 1; r++)
        {
            int rowA = r * ringStride;
            int rowB = (r + 1) * ringStride;
            for (int s = 0; s < radialSegments; s++)
            {
                int i0 = rowA + s;
                int i1 = rowB + s;
                int i2 = rowB + s + 1;
                int i3 = rowA + s + 1;

                tris.Add(i0);
                tris.Add(i1);
                tris.Add(i2);

                tris.Add(i0);
                tris.Add(i2);
                tris.Add(i3);
            }
        }

        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private void ResetStrokes()
    {
        EnsurePrepared();
        StopAllCoroutines();
        for (int i = 0; i < strokeMaterials.Count; i++)
        {
            if (strokeMaterials[i] != null)
                strokeMaterials[i].SetFloat("_Progress", 0f);
            if (i < shadowMaterials.Count && shadowMaterials[i] != null)
                shadowMaterials[i].SetFloat("_Progress", 0f);
        }
        for (int i = 0; i < shadowRenderers.Count; i++)
        {
            if (shadowRenderers[i] != null)
                shadowRenderers[i].enabled = false;
        }
    }

    public void Play()
    {
        EnsurePrepared();
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        ResetStrokes();
        for (int i = 0; i < shadowRenderers.Count; i++)
        {
            if (shadowRenderers[i] != null)
                shadowRenderers[i].enabled = true;
        }
        activeLightOwner = this;

        if (parentTargetTransform != null)
        {
            Light dirLight = ResolveDirectionalLight();
            if (dirLight != null)
                dirLight.transform.rotation = parentTargetTransform.rotation * Quaternion.Euler(cardLightEulerOffset);
        }

        OnAnimationStarted?.Invoke();
        StartCoroutine(RunAnimation());
    }

    public void Clear()
    {
        ResetStrokes();
        if (activeLightOwner == this)
            activeLightOwner = null;
        OnAnimationCleared?.Invoke();
    }

    private IEnumerator RunAnimation()
    {
        for (int s = 0; s < strokeMaterials.Count; s++)
        {
            Material mat = strokeMaterials[s];
            Material shadowMat = s < shadowMaterials.Count ? shadowMaterials[s] : null;
            float dur = strokeDurations[s];
            float t = 0f;

            while (t < 1f)
            {
                t += Time.deltaTime / dur;
                float clamped = Mathf.Clamp01(t);
                if (mat != null)
                    mat.SetFloat("_Progress", clamped);
                if (shadowMat != null)
                    shadowMat.SetFloat("_Progress", clamped);
                yield return null;
            }

            if (mat != null)
                mat.SetFloat("_Progress", 1f);
            if (shadowMat != null)
                shadowMat.SetFloat("_Progress", 1f);

            if (s < strokeMaterials.Count - 1)
                yield return new WaitForSeconds(pauseBetweenStrokes);
        }

        OnAnimationCompleted?.Invoke();
    }
}
