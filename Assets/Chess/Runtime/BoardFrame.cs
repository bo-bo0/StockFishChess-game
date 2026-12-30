using UnityEngine;
using UnityEngine.UI;

namespace StockFishChess.Chess
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BoardFrame : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            Rect rect = rectTransform.rect;
            Ring(helper, rect, 0, .003f, new Color(.20f, .15f, .09f), new Color(.20f, .15f, .09f));
            Ring(helper, rect, .003f, .009f, new Color(.67f, .55f, .38f), new Color(.27f, .20f, .12f));
            Ring(helper, rect, .009f, .034f, new Color(.40f, .31f, .21f), new Color(.35f, .26f, .17f));
            Ring(helper, rect, .034f, .036f, new Color(.68f, .56f, .39f), new Color(.56f, .44f, .29f));
            Ring(helper, rect, .036f, .045f, new Color(.24f, .18f, .11f), new Color(.55f, .43f, .29f));
        }

        private void Ring(VertexHelper helper, Rect rect, float outside, float inside, Color light, Color shade)
        {
            Vector2 size = rect.size;
            Vector2 outerMin = rect.min + size * outside, outerMax = rect.max - size * outside;
            Vector2 innerMin = rect.min + size * inside, innerMax = rect.max - size * inside;
            Quad(helper, outerMin, new Vector2(outerMin.x, outerMax.y), new Vector2(innerMin.x, innerMax.y), innerMin, light);
            Quad(helper, new Vector2(outerMin.x, outerMax.y), outerMax, innerMax, new Vector2(innerMin.x, innerMax.y), light);
            Quad(helper, outerMax, new Vector2(outerMax.x, outerMin.y), new Vector2(innerMax.x, innerMin.y), innerMax, shade);
            Quad(helper, new Vector2(outerMax.x, outerMin.y), outerMin, innerMin, new Vector2(innerMax.x, innerMin.y), shade);
        }

        private void Quad(VertexHelper helper, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            int start = helper.currentVertCount;
            tint *= color;
            helper.AddVert(a, tint, Vector2.zero); helper.AddVert(b, tint, Vector2.zero);
            helper.AddVert(c, tint, Vector2.zero); helper.AddVert(d, tint, Vector2.zero);
            helper.AddTriangle(start, start + 1, start + 2); helper.AddTriangle(start, start + 2, start + 3);
        }
    }
}
