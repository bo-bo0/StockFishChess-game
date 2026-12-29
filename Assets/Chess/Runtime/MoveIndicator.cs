using UnityEngine;
using UnityEngine.UI;

namespace StockFishChess.Chess
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MoveIndicator : Graphic
    {
        public bool Capture;
        protected override void OnEnable()
        {
            if (GetComponent<CanvasRenderer>() == null) gameObject.AddComponent<CanvasRenderer>();
            base.OnEnable();
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear(); Rect rect = rectTransform.rect; Vector2 center = rect.center;
            float outer = Mathf.Min(rect.width, rect.height) * (Capture ? .46f : .13f), inner = Capture ? outer - Mathf.Max(3, outer * .12f) : 0;
            const int segments = 40;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments, b = (i + 1) * Mathf.PI * 2 / segments;
                Vector2 va = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), vb = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                int start = helper.currentVertCount;
                helper.AddVert(center + va * outer, color, Vector2.zero); helper.AddVert(center + vb * outer, color, Vector2.zero);
                helper.AddVert(center + vb * inner, color, Vector2.zero); helper.AddVert(center + va * inner, color, Vector2.zero);
                helper.AddTriangle(start, start + 1, start + 2); helper.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
