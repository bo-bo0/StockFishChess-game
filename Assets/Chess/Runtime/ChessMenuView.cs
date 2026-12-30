using System;
using UnityEngine;
using UnityEngine.UI;

namespace StockFishChess.Chess
{
    [Serializable]
    internal sealed class ChessMenuView
    {
        [SerializeField] internal RectTransform Root;
        [SerializeField] private RectTransform page;
        [SerializeField] private Text description, selectedTime;
        [SerializeField] private RectTransform custom, increment, advanced;
        [SerializeField] private Button[] difficulties, colors;
        [SerializeField] private Button advancedButton, previousTime, nextTime, play;
        [SerializeField] private InputField customMinutes, extraSeconds;
        [SerializeField] private Toggle[] toggles = new Toggle[8];
        private ChessConfiguration configuration;
        private PlayerPreferences preferences;
#if UNITY_EDITOR
        private int toggleIndex;
#endif
        private bool expanded;

        internal void Initialize(ChessConfiguration config, PlayerPreferences prefs, Action start)
        {
            configuration = config; preferences = prefs; expanded = false;
            if (difficulties.Length != config.Difficulties.Length) throw new InvalidOperationException("Rebuild the chess scene after changing the number of difficulty presets.");
            for (int i = 0; i < difficulties.Length; i++)
            {
                int index = i; Bind(difficulties[i], () => { preferences.DifficultyIndex = index; Refresh(); });
                difficulties[i].GetComponentInChildren<Text>().text = ChessLocalization.Text(config.Difficulties[i].Name);
            }
            for (int i = 0; i < colors.Length; i++)
            {
                int index = i; Bind(colors[i], () => { preferences.Color = (ColorChoice)index; Refresh(); });
            }
            Bind(previousTime, () => SelectTime((preferences.TimeIndex + config.TimeControls.Length) % (config.TimeControls.Length + 1)));
            Bind(nextTime, () => SelectTime((preferences.TimeIndex + 1) % (config.TimeControls.Length + 1)));
            Bind(advancedButton, () => { expanded = !expanded; Refresh(); });
            Bind(play, () => { PreferencesStore.Save(preferences); start(); });
            customMinutes.onEndEdit.RemoveAllListeners();
            customMinutes.onEndEdit.AddListener(text => { if (int.TryParse(text, out int number)) preferences.CustomMinutes = Mathf.Clamp(number, 1, 180); Refresh(); });
            extraSeconds.onEndEdit.RemoveAllListeners();
            extraSeconds.onEndEdit.AddListener(text => { if (int.TryParse(text, out int number)) preferences.IncrementSeconds = Mathf.Clamp(number, 0, 60); Refresh(); });
            bool[] values = { prefs.ShowMoves, prefs.HighlightLastMove, prefs.HighlightSelection, prefs.HighlightCheck, prefs.Animations, prefs.Sound, prefs.AllowUndo, prefs.AutoQueen };
            Action<bool>[] changes = { value => prefs.ShowMoves = value, value => prefs.HighlightLastMove = value,
                value => prefs.HighlightSelection = value, value => prefs.HighlightCheck = value, value => prefs.Animations = value,
                value => prefs.Sound = value, value => prefs.AllowUndo = value, value => prefs.AutoQueen = value };
            for (int i = 0; i < toggles.Length; i++)
            {
                int index = i; toggles[i].SetIsOnWithoutNotify(values[i]); toggles[i].onValueChanged.RemoveAllListeners();
                toggles[i].onValueChanged.AddListener(value => { changes[index](value); PreferencesStore.Save(preferences); });
            }
            Refresh();
        }
        private static void Bind(Button button, UnityEngine.Events.UnityAction action) { button.onClick.RemoveAllListeners(); button.onClick.AddListener(action); }

#if UNITY_EDITOR
        internal ChessMenuView(Transform parent, ChessConfiguration config, PlayerPreferences prefs, Action start)
        {
            configuration = config; preferences = prefs;
            Root = ChessUi.Rect("Configuration", parent); ChessUi.Stretch(Root);
            page = ChessUi.Rect("Setup", Root);
            Text brand = ChessUi.Label("Brand", page, "STOCKFISH   /   NEW MATCH", 17, ChessUi.Accent); ChessUi.Place(brand.rectTransform, 8, 0, 650, 32);
            Text title = ChessUi.Label("Title", page, "Make your next move.", 38); title.fontStyle = FontStyle.Bold; ChessUi.Place(title.rectTransform, 8, 37, 680, 65);
            ScrollRect scroll = ChessUi.Scroll("Game settings", page, out RectTransform content);
            RectTransform scrollRect = scroll.GetComponent<RectTransform>(); scrollRect.anchorMin = Vector2.zero; scrollRect.anchorMax = Vector2.one;
            scrollRect.offsetMin = new Vector2(0, 112); scrollRect.offsetMax = new Vector2(0, -120);
            Section(content, "01   CHOOSE YOUR OPPONENT");
            difficulties = new Button[config.Difficulties.Length];
            RectTransform row = null;
            for (int i = 0; i < difficulties.Length; i++)
            {
                if (i % 3 == 0) row = ChessUi.Row("Difficulty", content, 60);
                int index = i;
                difficulties[i] = ChessUi.Button("Difficulty " + i, row, config.Difficulties[i].Name, () => { preferences.DifficultyIndex = index; Refresh(); });
            }
            description = ChessUi.Label("Difficulty description", content, "", 22, ChessUi.Muted); ChessUi.Size(description, 64);
            Section(content, "02   YOUR PIECES"); row = ChessUi.Row("Your color", content, 60); colors = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                int index = i; colors[i] = ChessUi.Button("Color " + (ColorChoice)i, row, ((ColorChoice)i).ToString(), () => { preferences.Color = (ColorChoice)index; Refresh(); });
            }
            Section(content, "03   TIME TO THINK");
            row = ChessUi.Row("Time control", content, 64);
            previousTime = ChessUi.Button("Previous time", row, "<", null); ChessUi.Size(previousTime, 64, 58).flexibleWidth = 0;
            selectedTime = ChessUi.Label("Selected time", row, "", 24); selectedTime.alignment = TextAnchor.MiddleCenter; ChessUi.Size(selectedTime, 64).flexibleWidth = 4;
            nextTime = ChessUi.Button("Next time", row, ">", null); ChessUi.Size(nextTime, 64, 58).flexibleWidth = 0;
            custom = ChessUi.Column("Custom time", content);
            customMinutes = ChessUi.NumberInput(custom, "Starting minutes per player", prefs.CustomMinutes, text => { if (int.TryParse(text, out int number)) preferences.CustomMinutes = Mathf.Clamp(number, 1, 180); Refresh(); });
            increment = ChessUi.Column("Increment", content);
            extraSeconds = ChessUi.NumberInput(increment, "Extra seconds after each move", prefs.IncrementSeconds, text => { if (int.TryParse(text, out int number)) preferences.IncrementSeconds = Mathf.Clamp(number, 0, 60); Refresh(); });
            Text explanation = ChessUi.Label("Clock explanation", increment, "Each player gets the same starting time. Extra seconds are added after a completed move.", 19, ChessUi.Muted); ChessUi.Size(explanation, 56);
            advancedButton = ChessUi.Button("Gameplay preferences", content, "Gameplay preferences  +", () => { expanded = !expanded; Refresh(); });
            advanced = ChessUi.Column("Advanced preferences", content);
            Add("Show available moves", prefs.ShowMoves, value => preferences.ShowMoves = value);
            Add("Highlight the last move", prefs.HighlightLastMove, value => preferences.HighlightLastMove = value);
            Add("Highlight the selected piece", prefs.HighlightSelection, value => preferences.HighlightSelection = value);
            Add("Highlight a king in check", prefs.HighlightCheck, value => preferences.HighlightCheck = value);
            Add("Animate moves", prefs.Animations, value => preferences.Animations = value);
            Add("Sound effects", prefs.Sound, value => preferences.Sound = value);
            Add("Allow undo (casual play)", prefs.AllowUndo, value => preferences.AllowUndo = value);
            Add("Always promote to a queen", prefs.AutoQueen, value => preferences.AutoQueen = value);
            Text footer = ChessUi.Label("Offline note", page, "Offline play. No account or connection needed.", 16, ChessUi.Muted);
            footer.alignment = TextAnchor.MiddleCenter;
            footer.rectTransform.anchorMin = Vector2.zero; footer.rectTransform.anchorMax = new Vector2(1, 0); footer.rectTransform.pivot = new Vector2(.5f, 0);
            footer.rectTransform.anchoredPosition = Vector2.zero; footer.rectTransform.sizeDelta = new Vector2(0, 24);
            play = ChessUi.Button("Start game", page, "Play chess   >", null, true);
            RectTransform playRect = play.GetComponent<RectTransform>(); playRect.anchorMin = new Vector2(0, 0); playRect.anchorMax = new Vector2(1, 0);
            playRect.pivot = new Vector2(.5f, 0); playRect.anchoredPosition = new Vector2(0, 32); playRect.sizeDelta = new Vector2(0, 68);
            Refresh();
        }
        private void Add(string label, bool value, Action<bool> apply) => toggles[toggleIndex++] = ChessUi.Toggle(advanced, label, value, selected => apply(selected));
        private static void Section(Transform parent, string text)
        {
            Text label = ChessUi.Label(text, parent, text, 17, ChessUi.Accent); ChessUi.Size(label, 38); label.fontStyle = FontStyle.Bold;
        }
#endif
        private void SelectTime(int index)
        {
            preferences.TimeIndex = index;
            if (index < configuration.TimeControls.Length) preferences.IncrementSeconds = Mathf.Clamp(configuration.TimeControls[index].IncrementSeconds, 0, 60);
            Refresh();
        }
        private static void Selected(Button button, bool selected)
        {
            button.GetComponent<Image>().color = selected ? Color.white : ChessUi.ButtonTint;
            button.GetComponentInChildren<Text>().color = selected ? ChessUi.Background : ChessUi.TextColor;
        }
        private void Refresh()
        {
            for (int i = 0; i < difficulties.Length; i++) Selected(difficulties[i], i == preferences.DifficultyIndex);
            for (int i = 0; i < colors.Length; i++) Selected(colors[i], i == (int)preferences.Color);
            bool isCustom = preferences.TimeIndex == configuration.TimeControls.Length;
            selectedTime.text = ChessLocalization.Text(isCustom ? "Custom" : configuration.TimeControls[preferences.TimeIndex].Name);
            customMinutes.SetTextWithoutNotify(preferences.CustomMinutes.ToString()); extraSeconds.SetTextWithoutNotify(preferences.IncrementSeconds.ToString());
            custom.gameObject.SetActive(isCustom);
            increment.gameObject.SetActive(isCustom || configuration.TimeControls[preferences.TimeIndex].StartingSeconds > 0);
            advanced.gameObject.SetActive(expanded); advancedButton.GetComponentInChildren<Text>().text = ChessLocalization.Format("Advanced settings {0}", expanded ? "-" : "+");
            if (Application.isPlaying) PreferencesStore.Save(preferences);
        }
        internal void Layout(float width, float height)
        {
            float size = Mathf.Min(720, width - 48);
            ChessUi.Place(page, (width - size) / 2, 28, size, height - 56);
        }
    }
}
