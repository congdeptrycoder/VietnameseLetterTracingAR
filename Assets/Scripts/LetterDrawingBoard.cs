using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class LetterDrawingBoard : MaskableGraphic, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("Cấu hình nét viết")]
    public Color strokeColor = new Color(0.10f, 0.22f, 0.56f, 1f);
    [Min(2f)]
    public float strokeWidth = 14f;
    [Min(1f)]
    public float minPointDistance = 6f;
    [Range(4, 16)]
    public int capSegments = 8;

    public event Action<int> OnStrokeCompleted;

    private readonly List<List<Vector2>> strokes = new List<List<Vector2>>();
    private List<Vector2> currentStroke;
    private int activePointerId = -1;

    private const int MaxMeshVertices = 60000;

    public IReadOnlyList<List<Vector2>> Strokes => strokes;
    public int StrokeCount => strokes.Count;

    /// <summary>
    /// Trả về danh sách các nét đã viết ở hệ tọa độ chuẩn hóa [0..1]
    /// (gốc dưới-trái, trục y hướng lên) để phục vụ bước chấm điểm/kiểm tra thứ tự nét.
    /// </summary>
    public List<List<Vector2>> GetNormalizedStrokes()
    {
        Rect rect = rectTransform.rect;
        float w = Mathf.Max(rect.width, 1e-4f);
        float h = Mathf.Max(rect.height, 1e-4f);

        List<List<Vector2>> result = new List<List<Vector2>>(strokes.Count);
        for (int s = 0; s < strokes.Count; s++)
        {
            List<Vector2> src = strokes[s];
            List<Vector2> norm = new List<Vector2>(src.Count);
            for (int i = 0; i < src.Count; i++)
            {
                float nx = (src[i].x - rect.xMin) / w;
                float ny = (src[i].y - rect.yMin) / h;
                norm.Add(new Vector2(nx, ny));
            }
            result.Add(norm);
        }
        return result;
    }

    public void ClearStrokes()
    {
        strokes.Clear();
        currentStroke = null;
        activePointerId = -1;
        SetVerticesDirty();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        currentStroke = null;
        activePointerId = -1;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (activePointerId != -1)
            return;

        if (!TryGetClampedLocalPoint(eventData, out Vector2 localPos))
            return;

        activePointerId = eventData.pointerId;
        currentStroke = new List<Vector2> { localPos };
        strokes.Add(currentStroke);
        SetVerticesDirty();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != activePointerId || currentStroke == null)
            return;

        if (!TryGetClampedLocalPoint(eventData, out Vector2 localPos))
            return;

        Vector2 last = currentStroke[currentStroke.Count - 1];
        if ((localPos - last).sqrMagnitude >= minPointDistance * minPointDistance)
        {
            currentStroke.Add(localPos);
            SetVerticesDirty();
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId != activePointerId)
            return;

        if (currentStroke != null && TryGetClampedLocalPoint(eventData, out Vector2 localPos))
        {
            Vector2 last = currentStroke[currentStroke.Count - 1];
            if ((localPos - last).sqrMagnitude >= 1f)
            {
                currentStroke.Add(localPos);
                SetVerticesDirty();
            }
        }

        currentStroke = null;
        activePointerId = -1;
        OnStrokeCompleted?.Invoke(strokes.Count);
    }

    private bool TryGetClampedLocalPoint(PointerEventData eventData, out Vector2 localPos)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rectTransform,
                eventData.position,
                eventData.pressEventCamera,
                out localPos))
        {
            return false;
        }

        Rect rect = rectTransform.rect;
        localPos.x = Mathf.Clamp(localPos.x, rect.xMin, rect.xMax);
        localPos.y = Mathf.Clamp(localPos.y, rect.yMin, rect.yMax);
        return true;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        if (strokes.Count == 0)
            return;

        float halfWidth = strokeWidth * 0.5f;
        int segments = Mathf.Max(4, capSegments);
        Color col = strokeColor;
        col.a *= color.a;

        for (int s = 0; s < strokes.Count; s++)
        {
            List<Vector2> pts = strokes[s];
            if (pts == null || pts.Count == 0)
                continue;

            if (vh.currentVertCount >= MaxMeshVertices)
                break;

            AddCircle(vh, pts[0], halfWidth, col, segments);

            for (int i = 1; i < pts.Count; i++)
            {
                if (vh.currentVertCount >= MaxMeshVertices)
                    break;

                AddSegmentQuad(vh, pts[i - 1], pts[i], halfWidth, col);
                AddCircle(vh, pts[i], halfWidth, col, segments);
            }
        }
    }

    private static void AddSegmentQuad(VertexHelper vh, Vector2 a, Vector2 b, float halfWidth, Color col)
    {
        Vector2 dir = b - a;
        float len = dir.magnitude;
        if (len < 1e-4f)
            return;

        Vector2 normal = new Vector2(-dir.y / len, dir.x / len) * halfWidth;
        int startIndex = vh.currentVertCount;

        UIVertex v = UIVertex.simpleVert;
        v.color = col;

        v.position = new Vector3(a.x - normal.x, a.y - normal.y, 0f);
        vh.AddVert(v);

        v.position = new Vector3(a.x + normal.x, a.y + normal.y, 0f);
        vh.AddVert(v);

        v.position = new Vector3(b.x + normal.x, b.y + normal.y, 0f);
        vh.AddVert(v);

        v.position = new Vector3(b.x - normal.x, b.y - normal.y, 0f);
        vh.AddVert(v);

        vh.AddTriangle(startIndex, startIndex + 1, startIndex + 2);
        vh.AddTriangle(startIndex, startIndex + 2, startIndex + 3);
    }

    private static void AddCircle(VertexHelper vh, Vector2 center, float radius, Color col, int segments)
    {
        int centerIndex = vh.currentVertCount;

        UIVertex v = UIVertex.simpleVert;
        v.color = col;
        v.position = new Vector3(center.x, center.y, 0f);
        vh.AddVert(v);

        float step = (Mathf.PI * 2f) / segments;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * step;
            v.position = new Vector3(
                center.x + Mathf.Cos(angle) * radius,
                center.y + Mathf.Sin(angle) * radius,
                0f
            );
            vh.AddVert(v);
        }

        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            vh.AddTriangle(centerIndex, centerIndex + 1 + i, centerIndex + 1 + next);
        }
    }
}
