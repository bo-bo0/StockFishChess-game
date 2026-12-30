using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace StockFishChess.Chess
{
    [Serializable]
    internal sealed class ChessDialogView
    {
        [SerializeField] internal string Kind;
        [SerializeField] internal RectTransform Root;
        [SerializeField] private Text heading, body;
        [SerializeField] private Button[] actions;

        internal void Show(string title, string message)
        {
            heading.text = ChessLocalization.Text(title);
            if (body == null) body = Root.Find("Dialog message")?.GetComponent<Text>();
            if (body != null) { body.text = ChessLocalization.Text(message); body.gameObject.SetActive(!string.IsNullOrEmpty(message)); }
            Root.gameObject.SetActive(true); Root.SetAsLastSibling();
        }
        internal void Bind(int index, UnityAction action)
        {
            actions[index].onClick.RemoveAllListeners(); actions[index].onClick.AddListener(action);
        }

#if UNITY_EDITOR
        internal static ChessDialogView Build(Transform parent, string kind, string name, string title, string message, string[] names, string[] labels, bool promotion = false)
        {
            Image card = ChessUi.Surface(name, parent); card.raycastTarget = true;
            var view = new ChessDialogView { Kind = kind, Root = card.rectTransform, actions = new Button[names.Length] };
            RectTransform rect = view.Root; rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.pivot = new Vector2(.5f, .5f); rect.sizeDelta = new Vector2(650, 0);
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>(); layout.padding = new RectOffset(32, 32, 32, 32); layout.spacing = 14;
            layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandHeight = false;
            rect.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            view.heading = ChessUi.Label("Dialog title", rect, title, 32, ChessUi.Accent); ChessUi.Size(view.heading, 70);
            view.body = ChessUi.Label("Dialog message", rect, message, 22); ChessUi.Size(view.body, 100);
            RectTransform row = null;
            for (int i = 0; i < names.Length; i++)
            {
                if (promotion && i < 4 && i % 2 == 0) row = ChessUi.Row("Promotion choices", rect, 70);
                view.actions[i] = ChessUi.Button(names[i], promotion && i < 4 ? row : rect, labels[i], null, promotion ? i < 4 : i == 0);
            }
            rect.gameObject.SetActive(false); return view;
        }
#endif
    }
}
