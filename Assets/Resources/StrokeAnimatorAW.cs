
using System;
using System.Collections;
using UnityEngine;

public class AW : MonoBehaviour
{
    public event Action OnAnimationStarted;
    public event Action OnAnimationCompleted;
    public event Action OnAnimationCleared;

    [Header("Nhập đúng Width của ImageTarget (Inspector)")]
    public float targetWidth = 0.21f;

    [Header("Hoạt ảnh")]
    public float speed = 1.2f;
    public float pauseBetweenStrokes = 0.3f;
    public float lineWidthRatio = 0.03f;
    public float height = 0.002f;
    public Color strokeColor = Color.red;

    // Ô viết chiếm 1054x1060 px trong ảnh 1654 px bề rộng
    const float BOX_W = 1054f / 1654f;
    const float BOX_H = 1060f / 1654f;

    // Tọa độ chuẩn hóa theo ô viết, gốc dưới trái
    Vector2[][] strokes = new Vector2[][]
    {
        // Nét 1: bụng chữ ă
        new Vector2[] {
            new(0.534f,0.700f), new(0.519f,0.714f), new(0.504f,0.727f), new(0.487f,0.738f), new(0.469f,0.749f),
            new(0.450f,0.757f), new(0.431f,0.764f), new(0.411f,0.769f), new(0.390f,0.772f), new(0.370f,0.773f),
            new(0.349f,0.773f), new(0.329f,0.770f), new(0.309f,0.764f), new(0.289f,0.758f), new(0.270f,0.749f),
            new(0.253f,0.739f), new(0.235f,0.727f), new(0.220f,0.714f), new(0.205f,0.700f), new(0.191f,0.684f),
            new(0.178f,0.668f), new(0.167f,0.651f), new(0.157f,0.633f), new(0.148f,0.615f), new(0.139f,0.596f),
            new(0.132f,0.577f), new(0.126f,0.557f), new(0.122f,0.537f), new(0.118f,0.516f), new(0.115f,0.496f),
            new(0.114f,0.476f), new(0.114f,0.455f), new(0.114f,0.435f), new(0.116f,0.415f), new(0.119f,0.393f),
            new(0.123f,0.374f), new(0.128f,0.354f), new(0.134f,0.334f), new(0.141f,0.315f), new(0.149f,0.296f),
            new(0.159f,0.278f), new(0.169f,0.261f), new(0.181f,0.243f), new(0.194f,0.227f), new(0.208f,0.212f),
            new(0.224f,0.198f), new(0.239f,0.186f), new(0.256f,0.174f), new(0.275f,0.164f), new(0.294f,0.156f),
            new(0.313f,0.149f), new(0.334f,0.145f), new(0.354f,0.142f), new(0.375f,0.142f), new(0.395f,0.143f),
            new(0.416f,0.147f), new(0.435f,0.152f), new(0.455f,0.159f), new(0.473f,0.169f), new(0.490f,0.179f),
            new(0.508f,0.191f), new(0.523f,0.205f), new(0.538f,0.219f), new(0.551f,0.235f), new(0.564f,0.251f),
            new(0.575f,0.268f), new(0.585f,0.286f), new(0.594f,0.305f), new(0.602f,0.324f), new(0.609f,0.344f),
            new(0.614f,0.363f), new(0.619f,0.384f), new(0.622f,0.404f), new(0.624f,0.424f), new(0.626f,0.444f),
            new(0.626f,0.465f), new(0.625f,0.485f), new(0.623f,0.506f), new(0.620f,0.526f), new(0.615f,0.546f),
            new(0.610f,0.567f), new(0.604f,0.585f), new(0.596f,0.604f), new(0.588f,0.623f), new(0.578f,0.641f),
            new(0.567f,0.659f), new(0.555f,0.676f), new(0.542f,0.692f), new(0.527f,0.707f), new(0.512f,0.720f),
            new(0.495f,0.733f), new(0.479f,0.743f)
        },

        // Nét 2: nét sổ và cong sang phải, hất lên
        new Vector2[] {
            new(0.626f,0.774f), new(0.626f,0.754f), new(0.626f,0.733f), new(0.626f,0.712f), new(0.626f,0.692f),
            new(0.626f,0.671f), new(0.626f,0.650f), new(0.626f,0.629f), new(0.626f,0.608f), new(0.626f,0.588f),
            new(0.626f,0.567f), new(0.626f,0.546f), new(0.626f,0.525f), new(0.626f,0.505f), new(0.626f,0.484f),
            new(0.626f,0.463f), new(0.626f,0.442f), new(0.626f,0.422f), new(0.626f,0.401f), new(0.626f,0.380f),
            new(0.626f,0.359f), new(0.626f,0.339f), new(0.626f,0.318f), new(0.626f,0.297f), new(0.626f,0.276f),
            new(0.626f,0.256f), new(0.627f,0.236f), new(0.630f,0.215f), new(0.636f,0.195f), new(0.644f,0.176f),
            new(0.655f,0.159f), new(0.672f,0.146f), new(0.691f,0.140f), new(0.712f,0.141f), new(0.732f,0.149f),
            new(0.748f,0.160f), new(0.764f,0.175f), new(0.778f,0.191f), new(0.790f,0.207f), new(0.802f,0.225f),
            new(0.812f,0.242f), new(0.822f,0.261f), new(0.830f,0.280f), new(0.838f,0.299f), new(0.846f,0.318f),
            new(0.853f,0.338f), new(0.860f,0.357f), new(0.866f,0.377f), new(0.871f,0.397f), new(0.877f,0.417f),
            new(0.882f,0.437f), new(0.886f,0.457f)
        },

        // Nét 3: dấu trăng của chữ ă
        new Vector2[] {
            new(0.249f,0.937f), new(0.255f,0.918f), new(0.267f,0.901f), new(0.282f,0.888f), new(0.300f,0.877f),
            new(0.319f,0.870f), new(0.338f,0.865f), new(0.359f,0.862f), new(0.379f,0.862f), new(0.400f,0.865f),
            new(0.419f,0.869f), new(0.439f,0.877f), new(0.457f,0.887f), new(0.472f,0.900f), new(0.484f,0.917f),
            new(0.490f,0.936f)
        }
    };

    float boxW => targetWidth * BOX_W;
    float boxH => targetWidth * BOX_H;

    Vector3 ToWorld(Vector2 p)
    {
        return new Vector3(
            (p.x - 0.5f) * boxW,
            height,
            (p.y - 0.5f) * boxH
        );
    }

    float StrokeLength(Vector2[] pts)
    {
        float len = 0f;

        for (int i = 0; i < pts.Length - 1; i++)
            len += Vector2.Distance(pts[i], pts[i + 1]);

        return len;
    }

    public void Play()
    {
        StopAllCoroutines();

        foreach (Transform c in transform)
            Destroy(c.gameObject);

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
            GameObject go = new GameObject("stroke_" + (s + 1));
            go.transform.SetParent(transform, false);

            LineRenderer lr = go.AddComponent<LineRenderer>();

            lr.useWorldSpace = false;
            lr.startWidth = lr.endWidth = boxW * lineWidthRatio;
            lr.numCapVertices = 8;
            lr.numCornerVertices = 4;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = lr.endColor = strokeColor;

            Vector2[] pts = strokes[s];

            float duration = StrokeLength(pts) / speed;
            float t = 0f;

            while (t < 1f)
            {
                t += Time.deltaTime / duration;

                float f = Mathf.Clamp01(t) * (pts.Length - 1);

                int i = Mathf.Min((int)f, pts.Length - 2);

                Vector2 p = Vector2.Lerp(
                    pts[i],
                    pts[i + 1],
                    f - i
                );

                lr.positionCount = i + 2;

                for (int k = 0; k <= i; k++)
                    lr.SetPosition(k, ToWorld(pts[k]));

                lr.SetPosition(i + 1, ToWorld(p));

                yield return null;
            }

            if (s < strokes.Length - 1)
                yield return new WaitForSeconds(pauseBetweenStrokes);
        }

        OnAnimationCompleted?.Invoke();
    }
}
