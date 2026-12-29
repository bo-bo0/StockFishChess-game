using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace StockFishChess.Chess
{
    internal static class ChessUi
    {
        internal static readonly Color Background = new Color(.045f, .075f, .09f);
        internal static readonly Color Card = new Color(.09f, .14f, .16f);
        internal static readonly Color TextColor = new Color(.93f, .95f, .91f);
        internal static readonly Color Muted = new Color(.62f, .71f, .71f);
        internal static readonly Color Accent = new Color(.80f, .69f, .40f);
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
            Image panel = Panel(name, parent, primary ? Accent : new Color(.16f, .24f, .26f));
            var button = panel.gameObject.AddComponent<Button>(); button.targetGraphic = panel;
            var colors = button.colors; colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f); colors.pressedColor = new Color(.8f, .8f, .8f); colors.disabledColor = new Color(.5f, .5f, .5f, .55f); button.colors = colors;
            if (action != null) button.onClick.AddListener(action);
            Text text = Label("Label", panel.transform, value, 22, primary ? Background : TextColor); text.alignment = TextAnchor.MiddleCenter; Stretch(text.rectTransform, 7);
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
            Image background = Panel(name, parent, Card); var scroll = background.gameObject.AddComponent<ScrollRect>();
            Image viewport = Panel("Viewport", background.transform, Color.white); Stretch(viewport.rectTransform, 4);
            var mask = viewport.gameObject.AddComponent<Mask>(); mask.showMaskGraphic = false;
            content = Column("Content", viewport.transform, 14, 10);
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
            Image box = Panel("Box", rect, new Color(.17f, .25f, .27f)); Place(box.rectTransform, 0, 7, 38, 38);
            Image check = Panel("Check", box.transform, Accent); Stretch(check.rectTransform, 8);
            Text text = Label("Label", rect, label, 22); Stretch(text.rectTransform); text.rectTransform.offsetMin = new Vector2(54, 0);
            toggle.targetGraphic = box; toggle.graphic = check; toggle.isOn = value; toggle.onValueChanged.AddListener(changed);
            return toggle;
        }
        internal static InputField NumberInput(Transform parent, string label, int value, UnityAction<string> changed)
        {
            RectTransform row = Row(label, parent);
            Text caption = Label("Caption", row, label, 22); Size(caption, 56).flexibleWidth = 3;
            Image panel = Panel("Input", row, new Color(.035f, .065f, .08f)); Size(panel, 56, 100).flexibleWidth = 1;
            var input = panel.gameObject.AddComponent<InputField>(); input.targetGraphic = panel; input.contentType = InputField.ContentType.IntegerNumber;
            Text text = Label("Value", panel.transform, value.ToString(), 24); Stretch(text.rectTransform, 10); text.alignment = TextAnchor.MiddleCenter;
            input.textComponent = text; input.text = value.ToString(); input.characterLimit = 3; input.onEndEdit.AddListener(changed);
            return input;
        }
#endif
    }
}
