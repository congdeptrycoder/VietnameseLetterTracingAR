using System;
using System.Collections;
using UnityEngine;

public class StrokeAnimator : MonoBehaviour
{
    public event Action OnAnimationStarted;
    public event Action OnAnimationCompleted;
    public event Action OnAnimationCleared;

    [Header("Nhập đúng Width của ImageTarget (Inspector)")]
    public float targetWidth = 0.2f;

    [Header("Hoạt ảnh")]
    public float speed = 1.2f;            // tốc độ: số "chiều dài ô viết" mỗi giây (nét dài thì chạy lâu hơn)
    public float pauseBetweenStrokes = 0.3f;
    public float lineWidthRatio = 0.03f;  // độ dày nét so với bề rộng ô viết
    public float height = 0.002f;         // nâng nét lên để không chìm vào mặt ảnh
    public Color strokeColor = Color.red;

    // Ô viết trên tờ giấy chiếm 1054x1060 px trong ảnh 1654 px bề rộng, nằm chính giữa ảnh
    const float BOX_W = 1054f / 1654f;
    const float BOX_H = 1060f / 1654f;

    // Tọa độ chuẩn hóa 0..1 theo ô viết, gốc ở góc dưới trái, y hướng lên
    Vector2[][] strokes = new Vector2[][]
    {
        // Nét 1: bụng chữ, ngược chiều kim đồng hồ, bắt đầu từ phía trên bên phải
        new Vector2[] {
            new(0.563f,0.700f), new(0.548f,0.714f), new(0.533f,0.727f), new(0.516f,0.738f), new(0.498f,0.749f),
            new(0.479f,0.757f), new(0.460f,0.764f), new(0.440f,0.769f), new(0.419f,0.772f), new(0.399f,0.773f),
            new(0.378f,0.773f), new(0.358f,0.770f), new(0.337f,0.764f), new(0.318f,0.758f), new(0.299f,0.749f),
            new(0.282f,0.739f), new(0.264f,0.727f), new(0.249f,0.714f), new(0.234f,0.700f), new(0.220f,0.684f),
            new(0.207f,0.668f), new(0.196f,0.651f), new(0.186f,0.633f), new(0.176f,0.615f), new(0.168f,0.596f),
            new(0.161f,0.577f), new(0.155f,0.557f), new(0.151f,0.537f), new(0.147f,0.516f), new(0.144f,0.496f),
            new(0.143f,0.476f), new(0.142f,0.455f), new(0.143f,0.435f), new(0.145f,0.415f), new(0.148f,0.393f),
            new(0.152f,0.374f), new(0.157f,0.354f), new(0.163f,0.334f), new(0.170f,0.315f), new(0.178f,0.296f),
            new(0.188f,0.278f), new(0.198f,0.261f), new(0.210f,0.243f), new(0.223f,0.227f), new(0.237f,0.212f),
            new(0.252f,0.198f), new(0.268f,0.186f), new(0.285f,0.174f), new(0.303f,0.164f), new(0.322f,0.156f),
            new(0.342f,0.149f), new(0.363f,0.145f), new(0.383f,0.142f), new(0.404f,0.142f), new(0.424f,0.143f),
            new(0.445f,0.147f), new(0.464f,0.152f), new(0.483f,0.159f), new(0.502f,0.169f), new(0.519f,0.179f),
            new(0.536f,0.191f), new(0.552f,0.205f), new(0.567f,0.219f), new(0.580f,0.235f), new(0.593f,0.251f),
            new(0.604f,0.268f), new(0.614f,0.286f), new(0.623f,0.305f), new(0.631f,0.324f), new(0.637f,0.344f),
            new(0.643f,0.363f), new(0.648f,0.384f), new(0.651f,0.404f), new(0.653f,0.424f), new(0.654f,0.444f),
            new(0.655f,0.465f), new(0.654f,0.485f), new(0.652f,0.506f), new(0.648f,0.526f), new(0.644f,0.546f),
            new(0.639f,0.567f), new(0.633f,0.585f), new(0.625f,0.604f), new(0.617f,0.623f), new(0.607f,0.641f),
            new(0.596f,0.659f), new(0.584f,0.676f), new(0.571f,0.692f), new(0.556f,0.707f), new(0.541f,0.720f),
            new(0.524f,0.733f), new(0.508f,0.743f)
        },
        // Nét 2: nét sổ thẳng xuống, rồi cong sang phải và hất lên
        new Vector2[] {
            new(0.655f,0.774f), new(0.655f,0.754f), new(0.655f,0.733f), new(0.655f,0.712f), new(0.655f,0.692f),
            new(0.655f,0.671f), new(0.655f,0.650f), new(0.655f,0.629f), new(0.655f,0.608f), new(0.655f,0.588f),
            new(0.655f,0.567f), new(0.655f,0.546f), new(0.655f,0.525f), new(0.655f,0.505f), new(0.655f,0.484f),
            new(0.655f,0.463f), new(0.655f,0.442f), new(0.655f,0.422f), new(0.655f,0.401f), new(0.655f,0.380f),
            new(0.655f,0.359f), new(0.655f,0.339f), new(0.655f,0.318f), new(0.655f,0.297f), new(0.655f,0.276f),
            new(0.655f,0.256f), new(0.656f,0.236f), new(0.659f,0.215f), new(0.665f,0.195f), new(0.673f,0.176f),
            new(0.684f,0.159f), new(0.701f,0.146f), new(0.720f,0.140f), new(0.741f,0.141f), new(0.760f,0.149f),
            new(0.777f,0.160f), new(0.793f,0.175f), new(0.807f,0.191f), new(0.819f,0.207f), new(0.830f,0.225f),
            new(0.841f,0.242f), new(0.850f,0.261f), new(0.859f,0.280f), new(0.867f,0.299f), new(0.875f,0.318f),
            new(0.882f,0.338f), new(0.888f,0.357f), new(0.894f,0.377f), new(0.900f,0.397f), new(0.906f,0.417f),
            new(0.910f,0.437f), new(0.915f,0.457f)
        }
    };

    public Vector2[][] StrokesNormalized => strokes;
    public float BoxWidthMeters => targetWidth * BOX_W;
    public float BoxHeightMeters => targetWidth * BOX_H;

    float boxW => targetWidth * BOX_W;
    float boxH => targetWidth * BOX_H;

    Vector3 ToWorld(Vector2 p)
    {
        // y của ảnh (hướng lên) ứng với trục Z của ImageTarget
        return new Vector3((p.x - 0.5f) * boxW, height, (p.y - 0.5f) * boxH);
    }

    float StrokeLength(Vector2[] pts)
    {
        float len = 0f;
        for (int i = 0; i < pts.Length - 1; i++) len += Vector2.Distance(pts[i], pts[i + 1]);
        return len;
    }

    public void Play()
    {
        StopAllCoroutines();
        foreach (Transform c in transform) Destroy(c.gameObject);
        OnAnimationStarted?.Invoke();
        StartCoroutine(Run());
    }

    public void Clear()
    {
        StopAllCoroutines();
        foreach (Transform c in transform)
        {
            Destroy(c.gameObject);
        }
        OnAnimationCleared?.Invoke();
    }

    IEnumerator Run()
    {
        for (int s = 0; s < strokes.Length; s++)
        {
            var go = new GameObject("stroke_" + (s + 1));
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.startWidth = lr.endWidth = boxW * lineWidthRatio;
            lr.numCapVertices = 8;
            lr.numCornerVertices = 4;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = lr.endColor = strokeColor;

            var pts = strokes[s];
            float duration = StrokeLength(pts) / speed;   // nét dài chạy lâu hơn, tốc độ đều giữa các nét
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / duration;
                float f = Mathf.Clamp01(t) * (pts.Length - 1);
                int i = Mathf.Min((int)f, pts.Length - 2);
                Vector2 p = Vector2.Lerp(pts[i], pts[i + 1], f - i);

                lr.positionCount = i + 2;
                for (int k = 0; k <= i; k++) lr.SetPosition(k, ToWorld(pts[k]));
                lr.SetPosition(i + 1, ToWorld(p));
                yield return null;
            }

            if (s < strokes.Length - 1)
                yield return new WaitForSeconds(pauseBetweenStrokes);
        }

        OnAnimationCompleted?.Invoke();
    }
}

