using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace StockFishChess.Chess
{
    internal static class ChessUi
    {
        internal static readonly Color Background = new Color(.14f, .10f, .07f);
        internal static readonly Color TextColor = new Color(.95f, .91f, .81f);
        internal static readonly Color Muted = new Color(.76f, .68f, .55f);
        internal static readonly Color Accent = new Color(.91f, .78f, .57f);
        internal static readonly Color ButtonTint = new Color(.45f, .37f, .28f);
        internal static Font Font => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

#if UNITY_EDITOR
        internal static RectTransform Rect(string name, Transform parent)
        {
            if (Application.isPlaying) throw new System.InvalidOperationException("Static chess UI must be baked into the scene in Edit Mode.");
            var item = new GameObject(name, typeof(RectTransform)); item.transform.SetParent(parent, false); return (RectTransform)item.transform;
        }
#endif
        internal static void Stretch(RectTransform rect, float inset = 0)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.one * inset; rect.offsetMax = -Vector2.one * inset;
        }
        internal static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height);
        }
#if UNITY_EDITOR
        internal static Image Panel(string name, Transform parent, Color color)
        {
            var rect = Rect(name, parent); var image = rect.gameObject.AddComponent<Image>(); image.color = color; return image;
        }
        internal static Image Art(string name, Transform parent, string asset, bool sliced = false)
        {
            Image image = Panel(name, parent, Color.white);
            image.sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Chess/Art/UI/" + asset + ".png");
            if (image.sprite == null) throw new System.InvalidOperationException("Missing chess UI art: " + asset);
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }
        internal static Image Surface(string name, Transform parent, bool inset = false)
            => Art(name, parent, inset ? "panel_inset" : "panel_walnut", true);
        internal static LayoutElement Size(Component component, float height, float width = -1)
        {
            var size = component.GetComponent<LayoutElement>() ?? component.gameObject.AddComponent<LayoutElement>(); size.minHeight = height; size.preferredHeight = height;
            if (width >= 0) { size.minWidth = width; size.preferredWidth = width; }
            return size;
        }
        internal static Text Label(string name, Transform parent, string value, int fontSize = 24, Color? color = null)
        {
            RectTransform rect = Rect(name, parent); var text = rect.gameObject.AddComponent<Text>();
            text.font = Font; text.fontSize = fontSize; text.color = color ?? TextColor; text.text = value;
            text.alignment = TextAnchor.MiddleLeft; text.raycastTarget = false; text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }
        internal static Button Button(string name, Transform parent, string value, UnityAction action, bool primary = false)
        {
            Image panel = Art(name, parent, primary ? "button_tan" : "button_ivory", true);
            panel.color = primary ? Color.white : ButtonTint; panel.raycastTarget = true;
            var button = panel.gameObject.AddComponent<Button>(); button.targetGraphic = panel;
            var colors = button.colors; colors.highlightedColor = new Color(1.18f, 1.14f, 1.06f); colors.selectedColor = colors.highlightedColor; colors.pressedColor = new Color(.8f, .76f, .66f); colors.disabledColor = new Color(.7f, .65f, .55f, .5f); button.colors = colors;
            if (action != null) button.onClick.AddListener(action);
            Text text = Label("Label", panel.transform, value, 20, primary ? Background : TextColor); text.alignment = TextAnchor.MiddleCenter; Stretch(text.rectTransform, 10);
            text.fontStyle = FontStyle.Bold;
            Size(button, 56);
            return button;
        }
        internal static RectTransform Column(string name, Transform parent, int padding = 0, float spacing = 12)
        {
            RectTransform rect = Rect(name, parent); var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(padding, padding, padding, padding); layout.spacing = spacing;
            layout.childControlHeight = true; layout.childControlWidth = true; layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            return rect;
        }
        internal static RectTransform Row(string name, Transform parent, float height = 56)
        {
            RectTransform rect = Rect(name, parent); var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10; layout.childControlHeight = true; layout.childControlWidth = true; layout.childForceExpandWidth = true;
            Size(rect, height); return rect;
        }
        internal static ScrollRect Scroll(string name, Transform parent, out RectTransform content)
        {
            Image background = Surface(name, parent, true); background.raycastTarget = true; var scroll = background.gameObject.AddComponent<ScrollRect>();
            Image viewport = Panel("Viewport", background.transform, Color.white); Stretch(viewport.rectTransform, 12);
            var mask = viewport.gameObject.AddComponent<Mask>(); mask.showMaskGraphic = false;
            content = Column("Content", viewport.transform, 16, 10);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(.5f, 1);
            content.offsetMin = Vector2.zero; content.offsetMax = Vector2.zero;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>(); fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport.rectTransform; scroll.content = content; scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 32;
            return scroll;
        }
        internal static Toggle Toggle(Transform parent, string label, bool value, UnityAction<bool> changed)
        {
            RectTransform rect = Rect(label, parent); Size(rect, 54);
            var toggle = rect.gameObject.AddComponent<Toggle>();
            Image box = Art("Box", rect, "button_ivory", true); box.color = ButtonTint; box.raycastTarget = true; Place(box.rectTransform, 0, 7, 38, 38);
            Image check = Art("Check", box.transform, "inlay_diamond"); Stretch(check.rectTransform, 7);
            Text text = Label("Label", rect, label, 22); Stretch(text.rectTransform); text.rectTransform.offsetMin = new Vector2(54, 0);
            toggle.targetGraphic = box; toggle.graphic = check; toggle.isOn = value; toggle.onValueChanged.AddListener(changed);
            return toggle;
        }
        internal static InputField NumberInput(Transform parent, string label, int value, UnityAction<string> changed)
        {
            RectTransform row = Row(label, parent);
            Text caption = Label("Caption", row, label, 22); Size(caption, 56).flexibleWidth = 3;
            Image panel = Surface("Input", row, true); panel.raycastTarget = true; Size(panel, 56, 100).flexibleWidth = 1;
            var input = panel.gameObject.AddComponent<InputField>(); input.targetGraphic = panel; input.contentType = InputField.ContentType.IntegerNumber;
            Text text = Label("Value", panel.transform, value.ToString(), 24); Stretch(text.rectTransform, 10); text.alignment = TextAnchor.MiddleCenter;
            input.textComponent = text; input.text = value.ToString(); input.characterLimit = 3; input.onEndEdit.AddListener(changed);
            return input;
        }
#endif
    }
}
