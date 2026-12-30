using UnityEngine;
using UnityEngine.UI;

namespace StockFishChess.Chess
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CheckDangerEffect : Graphic
    {
        private Vector2 focus;
        private Color warning;
        private float elapsed;
        private bool animated;

        internal static float Heartbeat(float time)
        {
            float phase = Mathf.Repeat(time, 1.15f);
            float first = (phase - .1f) / .065f, second = (phase - .29f) / .075f;
            return Mathf.Clamp01(Mathf.Exp(-first * first) + .65f * Mathf.Exp(-second * second));
        }

        internal void Refresh(Vector2 center, Color tint, float age, bool animate)
        {
            age = animate ? Mathf.Max(0, age) : 0;
            if (focus == center && warning == tint && elapsed == age && animated == animate) return;
            focus = center; warning = tint; elapsed = age; animated = animate;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            Rect rect = rectTransform.rect;
            float cell = Mathf.Min(rect.width, rect.height) / 8;
            if (cell <= 0) return;
            Vector2 center = rect.min + Vector2.Scale(focus, rect.size);
            float beat = animated ? Heartbeat(elapsed) : .35f;
            Color red = warning; red.a = 1;
            Color hot = Color.Lerp(red, new Color(1, .42f, .08f), .45f);
            Ring(helper, center, 0, cell * (1.05f + beat * .15f), Alpha(red, .32f + beat * .2f), Alpha(red, 0));

            for (int i = 0; i < 2; i++)
            {
                float phase = animated ? Mathf.Repeat(elapsed / 1.15f + i * .5f, 1) : i * .35f;
                float radius = cell * Mathf.Lerp(.57f, 1.45f, phase);
                float opacity = (1 - phase) * (.5f + beat * .35f);
                Ring(helper, center, radius - cell * .045f, radius, Alpha(red, opacity), Alpha(hot, opacity));
            }

            float extent = cell * (.46f + beat * .035f), length = cell * .22f, thickness = cell * .055f;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                {
                    Vector2 corner = center + new Vector2(x, y) * extent;
                    Box(helper, new Rect(x < 0 ? corner.x : corner.x - length, corner.y - thickness * .5f, length, thickness), Alpha(hot, .9f));
                    Box(helper, new Rect(corner.x - thickness * .5f, y < 0 ? corner.y : corner.y - length, thickness, length), Alpha(hot, .9f));
                }

            if (animated)
            {
                for (int i = 0; i < 6; i++)
                {
                    float phase = Mathf.Repeat(elapsed * .7f + i / 6f, 1);
                    float angle = i * Mathf.PI / 3 + elapsed * .25f;
                    Vector2 point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (cell * (.65f + phase * .55f));
                    Diamond(helper, point, cell * .035f * (1 - phase), Alpha(hot, (1 - phase) * .8f));
                }
                float arrival = elapsed / .65f;
                if (arrival < 1)
                {
                    float radius = cell * Mathf.Lerp(.5f, 2.2f, arrival);
                    Ring(helper, center, radius - cell * .045f, radius, Alpha(red, (1 - arrival) * .8f), Alpha(hot, (1 - arrival) * .5f));
                }
            }

            Color edge = Alpha(red, .12f + beat * .14f), clear = Alpha(red, 0);
            float width = cell * .42f;
            Quad(helper, new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMin, rect.yMax),
                new Vector2(rect.xMin + width, rect.yMax), new Vector2(rect.xMin + width, rect.yMin), edge, edge, clear, clear);
            Quad(helper, new Vector2(rect.xMax, rect.yMin), new Vector2(rect.xMax, rect.yMax),
                new Vector2(rect.xMax - width, rect.yMax), new Vector2(rect.xMax - width, rect.yMin), edge, edge, clear, clear);
            Quad(helper, new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMax, rect.yMin),
                new Vector2(rect.xMax, rect.yMin + width), new Vector2(rect.xMin, rect.yMin + width), edge, edge, clear, clear);
            Quad(helper, new Vector2(rect.xMin, rect.yMax), new Vector2(rect.xMax, rect.yMax),
                new Vector2(rect.xMax, rect.yMax - width), new Vector2(rect.xMin, rect.yMax - width), edge, edge, clear, clear);
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                {
                    float left = x < 0 ? rect.xMin : rect.xMax - cell * .8f;
                    float bottom = y < 0 ? rect.yMin : rect.yMax - cell * .8f;
                    Color corner = Alpha(red, .55f + beat * .35f);
                    Box(helper, new Rect(left, y < 0 ? rect.yMin : rect.yMax - cell * .055f, cell * .8f, cell * .055f), corner);
                    Box(helper, new Rect(x < 0 ? rect.xMin : rect.xMax - cell * .055f, bottom, cell * .055f, cell * .8f), corner);
                }
        }

        private static Color Alpha(Color color, float alpha) { color.a = alpha; return color; }
        private static void Ring(VertexHelper helper, Vector2 center, float inner, float outer, Color inside, Color outside)
        {
            const int segments = 64;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments, b = (i + 1) * Mathf.PI * 2 / segments;
                Vector2 first = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), second = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                Quad(helper, center + first * inner, center + second * inner, center + second * outer, center + first * outer,
                    inside, inside, outside, outside);
            }
        }
        private static void Box(VertexHelper helper, Rect rect, Color color) => Quad(helper,
            rect.min, new Vector2(rect.xMin, rect.yMax), rect.max, new Vector2(rect.xMax, rect.yMin), color, color, color, color);
        private static void Diamond(VertexHelper helper, Vector2 center, float size, Color color) => Quad(helper,
            center + Vector2.up * size, center + Vector2.right * size, center - Vector2.up * size, center - Vector2.right * size,
            color, color, color, color);
        private static void Quad(VertexHelper helper, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            int start = helper.currentVertCount;
            helper.AddVert(a, ca, Vector2.zero); helper.AddVert(b, cb, Vector2.zero);
            helper.AddVert(c, cc, Vector2.zero); helper.AddVert(d, cd, Vector2.zero);
            helper.AddTriangle(start, start + 1, start + 2); helper.AddTriangle(start, start + 2, start + 3);
        }
    }
}
