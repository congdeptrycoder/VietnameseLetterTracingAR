using System.Collections;
using UnityEngine;

public class StrokeMeshAnimator : MonoBehaviour
{
    [Header("Gắn 2 MeshRenderer của chữ A")]
    public MeshRenderer stroke1; // Nét 1 (bụng chữ)
    public MeshRenderer stroke2; // Nét 2 (nét móc)

    [Header("Thời gian vẽ (giây)")]
    public float stroke1Duration = 2.0f; // Thời gian vẽ nét 1
    public float pauseBetweenStrokes = 0.3f; // Thời gian nghỉ giữa 2 nét
    public float stroke2Duration = 0.8f; // Thời gian vẽ nét 2

    private Material mat1;
    private Material mat2;

    void Awake()
    {
        // Tạo bản sao Material riêng biệt cho từng nét để điều khiển tiến độ độc lập
        if (stroke1 != null) mat1 = stroke1.material;
        if (stroke2 != null) mat2 = stroke2.material;
        Clear();
    }

    // Hàm gọi khi muốn xem lại / bắt đầu vẽ
    public void Play()
    {
        Clear();
        StartCoroutine(RunAnimation());
    }

    // Hàm dọn dẹp / ẩn nét vẽ
    public void Clear()
    {
        StopAllCoroutines();
        if (mat1 != null) mat1.SetFloat("_Progress", 0f);
        if (mat2 != null) mat2.SetFloat("_Progress", 0f);
    }

    IEnumerator RunAnimation()
    {
        // 1. Vẽ nét 1 (bụng chữ)
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / stroke1Duration;
            if (mat1 != null) mat1.SetFloat("_Progress", Mathf.Clamp01(t));
            yield return null;
        }

        // Nghỉ giữa 2 nét
        yield return new WaitForSeconds(pauseBetweenStrokes);

        // 2. Vẽ nét 2 (nét móc)
        t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / stroke2Duration;
            if (mat2 != null) mat2.SetFloat("_Progress", Mathf.Clamp01(t));
            yield return null;
        }
    }
}