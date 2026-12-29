using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace StockFishChess.Chess
{
    [Serializable]
    internal sealed class ChessGameplayView
    {
        [SerializeField] internal RectTransform Root;
        [SerializeField] internal ChessBoardView Board;
        [SerializeField] internal Button Undo, Claim, Restart, Settings, Resign, Copy;
        [SerializeField] internal Text Status;
        [SerializeField] private Text match, whiteClock, blackClock, captured, moves;
        [SerializeField] private RectTransform title, matchup, clocks, boardRect, statusRect, controls, historyRect;
        [SerializeField] private ScrollRect historyScroll;
        private int displayedRevision = -1;
        private ChessGame displayedGame;
        private float lastClockRefresh;

        internal void Initialize(ChessConfiguration config, PlayerPreferences prefs,
            Action undo, Action claim, Action restart, Action settings, Action resign, Action copy)
        {
            Board.Initialize(config, prefs);
            Bind(Undo, undo); Bind(Claim, claim); Bind(Restart, restart); Bind(Settings, settings); Bind(Resign, resign); Bind(Copy, copy);
            displayedRevision = -1; displayedGame = null;
        }
        private static void Bind(Button button, Action action) { button.onClick.RemoveAllListeners(); button.onClick.AddListener(() => action()); }

#if UNITY_EDITOR
        internal ChessGameplayView(Transform parent, ChessConfiguration config, PlayerPreferences prefs,
            Action undo, Action claim, Action restart, Action settings, Action resign, Action copy)
        {
            Root = ChessUi.Rect("Match", parent); ChessUi.Stretch(Root);
            Text heading = ChessUi.Label("Brand", Root, "STOCKFISH  /  CHESS", 19, ChessUi.Accent); title = heading.rectTransform;
            match = ChessUi.Label("Match details", Root, "", 22); matchup = match.rectTransform;
            clocks = ChessUi.Rect("Clocks", Root);
            Image whiteCard = ChessUi.Panel("White clock", clocks, ChessUi.Card), blackCard = ChessUi.Panel("Black clock", clocks, ChessUi.Card);
            whiteCard.rectTransform.anchorMin = Vector2.zero; whiteCard.rectTransform.anchorMax = new Vector2(.49f, 1); whiteCard.rectTransform.offsetMin = whiteCard.rectTransform.offsetMax = Vector2.zero;
            blackCard.rectTransform.anchorMin = new Vector2(.51f, 0); blackCard.rectTransform.anchorMax = Vector2.one; blackCard.rectTransform.offsetMin = blackCard.rectTransform.offsetMax = Vector2.zero;
            whiteClock = ChessUi.Label("Time", whiteCard.transform, "", 22); ChessUi.Stretch(whiteClock.rectTransform, 6);
            blackClock = ChessUi.Label("Time", blackCard.transform, "", 22); ChessUi.Stretch(blackClock.rectTransform, 6);
            boardRect = ChessUi.Rect("Chessboard", Root); Board = boardRect.gameObject.AddComponent<ChessBoardView>(); Board.BuildSceneObjects(config, prefs);
            Status = ChessUi.Label("Turn status", Root, "", 24); statusRect = Status.rectTransform;
            controls = ChessUi.Column("Match actions", Root, 0, 8);
            RectTransform row = ChessUi.Row("Actions", controls, 54);
            Undo = ChessUi.Button("Undo", row, "Undo", () => undo());
            Claim = ChessUi.Button("Claim draw", row, "Claim draw", () => claim());
            Copy = ChessUi.Button("Copy PGN", row, "Copy match", () => copy());
            row = ChessUi.Row("Game actions", controls, 54);
            Restart = ChessUi.Button("New game", row, "New game", () => restart());
            Settings = ChessUi.Button("Settings", row, "Settings", () => settings());
            Resign = ChessUi.Button("Resign", row, "Resign", () => resign());
            Image historyPanel = ChessUi.Panel("Move history panel", Root, ChessUi.Card); historyRect = historyPanel.rectTransform;
            Text historyTitle = ChessUi.Label("History title", historyPanel.transform, "MOVES", 17, ChessUi.Accent); ChessUi.Place(historyTitle.rectTransform, 14, 2, 200, 30);
            captured = ChessUi.Label("Captured pieces", historyPanel.transform, "", 18, ChessUi.Muted);
            captured.rectTransform.anchorMin = new Vector2(0, 1); captured.rectTransform.anchorMax = Vector2.one; captured.rectTransform.pivot = new Vector2(.5f, 1);
            captured.rectTransform.anchoredPosition = new Vector2(0, -32); captured.rectTransform.sizeDelta = new Vector2(-28, 48);
            historyScroll = ChessUi.Scroll("Move history", historyPanel.transform, out RectTransform content);
            RectTransform history = historyScroll.GetComponent<RectTransform>(); ChessUi.Stretch(history, 6); history.offsetMax = new Vector2(-6, -86);
            moves = ChessUi.Label("SAN moves", content, "Your moves will appear here.", 23);
            var fit = moves.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
#endif

        internal void Layout(float width, float height)
        {
            if (width > height * 1.15f)
            {
                float sidebar = Mathf.Clamp(width * .32f, 340, 460), leftWidth = width - sidebar - 40;
                float boardSize = Mathf.Min(leftWidth - 24, height - 76);
                ChessUi.Place(title, 24, 12, leftWidth, 32);
                ChessUi.Place(boardRect, 12 + (leftWidth - boardSize) / 2, 56 + (height - 68 - boardSize) / 2, boardSize, boardSize);
                float right = width - sidebar - 16;
                ChessUi.Place(matchup, right, 14, sidebar, 48); ChessUi.Place(clocks, right, 74, sidebar, 74);
                ChessUi.Place(statusRect, right, 157, sidebar, 70);
                ChessUi.Place(controls, right, height - 134, sidebar, 116);
                ChessUi.Place(historyRect, right, 235, sidebar, Mathf.Max(100, height - 385));
            }
            else
            {
                float boardSize = Mathf.Min(width - 24, Mathf.Max(240, height - 530));
                ChessUi.Place(title, 18, 5, width - 36, 28); ChessUi.Place(matchup, 18, 36, width - 36, 36);
                ChessUi.Place(clocks, 14, 80, width - 28, 66);
                ChessUi.Place(boardRect, (width - boardSize) / 2, 158, boardSize, boardSize);
                float below = 166 + boardSize;
                ChessUi.Place(statusRect, 18, below, width - 36, 60);
                ChessUi.Place(controls, 14, below + 66, width - 28, 116);
                ChessUi.Place(historyRect, 14, below + 192, width - 28, Mathf.Max(120, height - below - 206));
            }
        }

        internal void Refresh(GameSession session, string status, bool claimMode, bool animate = false)
        {
            Status.text = status;
            if (session.Game == null || session.Settings == null) return;
            ChessGame game = session.Game;
            bool active = !game.Result.IsOver;
            match.text = "You: " + session.Settings.HumanSide + "  •  Opponent: " + session.Settings.HumanSide.Opposite() + "  •  " + session.Settings.Difficulty.Name;
            bool ready = session.State != SessionState.Initializing && session.State != SessionState.Configuration && session.State != SessionState.Paused;
            Undo.gameObject.SetActive(session.Settings.AllowUndo);
            Undo.interactable = ready && game.History.Count > 0;
            Resign.interactable = active && ready;
            Restart.interactable = session.State != SessionState.Initializing;
            Claim.interactable = session.CanInteract && AnyClaim(game);
            Claim.GetComponentInChildren<Text>().text = claimMode ? "Cancel claim" : "Claim draw";
            Board.Render(game.Position, session.Settings.HumanSide, game.History.Count > 0 ? game.History[game.History.Count - 1] : null, animate);
            if (game != displayedGame || game.Revision != displayedRevision)
            {
                moves.text = game.History.Count == 0 ? "Your moves will appear here." : game.MoveText();
                captured.text = Captures(game);
                displayedRevision = game.Revision; displayedGame = game;
                Canvas.ForceUpdateCanvases(); historyScroll.verticalNormalizedPosition = 0;
            }
            UpdateClocks(session, true);
        }

        private static string Captures(ChessGame game)
        {
            var counts = new int[2, 6];
            foreach (MoveRecord record in game.History)
                if (record.Captured != 0) counts[(int)record.Side, (int)ChessMath.Type(record.Captured)]++;
            string Pieces(Side side)
            {
                var text = new StringBuilder();
                for (int type = 1; type <= 5; type++)
                {
                    int count = counts[(int)side, type]; if (count == 0) continue;
                    text.Append(ChessMath.Letter((PieceType)type)); if (count > 1) text.Append('×').Append(count); text.Append(' ');
                }
                return text.Length == 0 ? "—" : text.ToString();
            }
            return "White took: " + Pieces(Side.White) + "\nBlack took: " + Pieces(Side.Black);
        }
        internal static bool AnyClaim(ChessGame game)
        {
            if (game.ClaimAvailable() != EndReason.None) return true;
            if (game.Position.HalfmoveClock < 99 && game.RepetitionCount < 2 && game.History.Count < 7) return false;
            foreach (Move move in game.Position.LegalMoves()) if (game.ClaimAvailable(move) != EndReason.None) return true;
            return false;
        }
        internal void UpdateClocks(GameSession session, bool force = false)
        {
            if (session.Clock == null || (!force && Time.unscaledTime < lastClockRefresh + .1f)) return;
            lastClockRefresh = Time.unscaledTime;
            whiteClock.text = "White" + (session.Settings.HumanSide == Side.White ? " · You" : " · AI") + "\n" + ClockText(session.Clock, Side.White);
            blackClock.text = "Black" + (session.Settings.HumanSide == Side.Black ? " · You" : " · AI") + "\n" + ClockText(session.Clock, Side.Black);
            whiteClock.color = session.Clock.Active == Side.White && session.Clock.Running ? ChessUi.Accent : ChessUi.TextColor;
            blackClock.color = session.Clock.Active == Side.Black && session.Clock.Running ? ChessUi.Accent : ChessUi.TextColor;
        }
        private static string ClockText(ChessClock clock, Side side)
        {
            if (clock.Unlimited) return "Unlimited";
            double seconds = clock.Remaining(side);
            if (seconds < 10) return seconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            int total = (int)Math.Ceiling(seconds); return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }
    }
}
