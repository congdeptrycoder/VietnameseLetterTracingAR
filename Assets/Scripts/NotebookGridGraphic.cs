using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
[RequireComponent(typeof(CanvasRenderer))]
public class NotebookGridGraphic : MaskableGraphic
{
    [Header("Màu giấy & lưới vở ô ly")]
    public Color paperColor = new Color(1f, 0.992f, 0.968f, 1f);
    public Color minorLineColor = new Color(0.65f, 0.82f, 0.94f, 0.55f);
    public Color majorLineColor = new Color(0.36f, 0.64f, 0.86f, 0.92f);

    [Header("Cấu trúc ô ly (chuẩn vở 4 ô ly tiểu học)")]
    [Min(1)]
    public int majorRows = 3;
    [Min(1)]
    public int subDivisions = 4;
    [Min(0.5f)]
    public float minorLineThickness = 1.5f;
    [Min(1f)]
    public float majorLineThickness = 3.2f;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = rectTransform.rect;
        if (rect.width <= 0f || rect.height <= 0f)
            return;

        float alphaMul = color.a;

        // 1. Nền giấy vở
        Color bg = paperColor;
        bg.a *= alphaMul;
        AddQuad(vh, rect.xMin, rect.yMin, rect.xMax, rect.yMax, bg);

        int rows = Mathf.Max(1, majorRows);
        int sub = Mathf.Max(1, subDivisions);
        int totalMinorRows = rows * sub;
        float cellSize = rect.height / totalMinorRows;
        if (cellSize < 4f)
            return;

        Color minorCol = minorLineColor;
        minorCol.a *= alphaMul;
        Color majorCol = majorLineColor;
        majorCol.a *= alphaMul;

        // 2. Đường kẻ ngang (từ dưới lên)
        for (int r = 0; r <= totalMinorRows; r++)
        {
            float y = rect.yMin + r * cellSize;
            bool isMajor = (r % sub == 0);
            float halfThick = (isMajor ? majorLineThickness : minorLineThickness) * 0.5f;
            Color lineCol = isMajor ? majorCol : minorCol;

            float y0 = Mathf.Max(rect.yMin, y - halfThick);
            float y1 = Mathf.Min(rect.yMax, y + halfThick);
            AddQuad(vh, rect.xMin, y0, rect.xMax, y1, lineCol);
        }

        // 3. Đường kẻ dọc (căn đối xứng quanh trục giữa để ô ly luôn là hình vuông chuẩn)
        float centerX = rect.center.x;
        int halfCols = Mathf.CeilToInt((rect.width * 0.5f) / cellSize);

        for (int c = -halfCols; c <= halfCols; c++)
        {
            float x = centerX + c * cellSize;
            if (x < rect.xMin - majorLineThickness || x > rect.xMax + majorLineThickness)
                continue;

            bool isMajor = (Mathf.Abs(c) % sub == 0);
            float halfThick = (isMajor ? majorLineThickness : minorLineThickness) * 0.5f;
            Color lineCol = isMajor ? majorCol : minorCol;

            float x0 = Mathf.Max(rect.xMin, x - halfThick);
            float x1 = Mathf.Min(rect.xMax, x + halfThick);
            if (x1 > x0)
            {
                AddQuad(vh, x0, rect.yMin, x1, rect.yMax, lineCol);
            }
        }
    }

    private static void AddQuad(VertexHelper vh, float xMin, float yMin, float xMax, float yMax, Color col)
    {
        int startIndex = vh.currentVertCount;

        UIVertex v = UIVertex.simpleVert;
        v.color = col;

        v.position = new Vector3(xMin, yMin, 0f);
        vh.AddVert(v);

        v.position = new Vector3(xMin, yMax, 0f);
        vh.AddVert(v);

        v.position = new Vector3(xMax, yMax, 0f);
        vh.AddVert(v);

        v.position = new Vector3(xMax, yMin, 0f);
        vh.AddVert(v);

        vh.AddTriangle(startIndex, startIndex + 1, startIndex + 2);
        vh.AddTriangle(startIndex, startIndex + 2, startIndex + 3);
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        SetVerticesDirty();
    }
#endif
}
