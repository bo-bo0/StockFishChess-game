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
        [SerializeField] private Text whitePlayer, blackPlayer;
        [SerializeField] private Image whiteTurn, blackTurn;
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
            match = ChessUi.Label("Match details", Root, "", 21, ChessUi.Muted); matchup = match.rectTransform;
            clocks = ChessUi.Rect("Clocks", Root);
            Image whiteCard = ChessUi.Art("White clock", clocks, "button_ivory", true), blackCard = ChessUi.Surface("Black clock", clocks);
            whiteCard.rectTransform.anchorMin = Vector2.zero; whiteCard.rectTransform.anchorMax = new Vector2(.49f, 1); whiteCard.rectTransform.offsetMin = whiteCard.rectTransform.offsetMax = Vector2.zero;
            blackCard.rectTransform.anchorMin = new Vector2(.51f, 0); blackCard.rectTransform.anchorMax = Vector2.one; blackCard.rectTransform.offsetMin = blackCard.rectTransform.offsetMax = Vector2.zero;
            whitePlayer = ChessUi.Label("Player", whiteCard.transform, "WHITE", 15, ChessUi.Background);
            blackPlayer = ChessUi.Label("Player", blackCard.transform, "BLACK", 15, ChessUi.Muted);
            whiteClock = ChessUi.Label("Time", whiteCard.transform, "", 32, ChessUi.Background);
            blackClock = ChessUi.Label("Time", blackCard.transform, "", 32);
            whiteClock.fontStyle = blackClock.fontStyle = FontStyle.Bold;
            whiteTurn = ChessUi.Art("Active turn", whiteCard.transform, "inlay_diamond"); blackTurn = ChessUi.Art("Active turn", blackCard.transform, "inlay_diamond");
            LayoutClocks();
            boardRect = ChessUi.Rect("Chessboard", Root); Board = boardRect.gameObject.AddComponent<ChessBoardView>(); Board.BuildSceneObjects(config, prefs);
            Image statusPanel = ChessUi.Surface("Turn notice", Root, true); statusRect = statusPanel.rectTransform;
            Status = ChessUi.Label("Turn status", statusPanel.transform, "", 22, ChessUi.Accent); ChessUi.Stretch(Status.rectTransform, 18);
            controls = ChessUi.Column("Match actions", Root, 0, 8);
            RectTransform row = ChessUi.Row("Actions", controls, 54);
            Undo = ChessUi.Button("Undo", row, "Undo", () => undo());
            Claim = ChessUi.Button("Claim draw", row, "Claim draw", () => claim());
            Copy = ChessUi.Button("Copy PGN", row, "Copy match", () => copy());
            row = ChessUi.Row("Game actions", controls, 54);
            Restart = ChessUi.Button("New game", row, "New game", () => restart());
            Settings = ChessUi.Button("Settings", row, "Settings", () => settings());
            Resign = ChessUi.Button("Resign", row, "Resign", () => resign());
            Image historyPanel = ChessUi.Surface("Move history panel", Root); historyRect = historyPanel.rectTransform;
            Text historyTitle = ChessUi.Label("History title", historyPanel.transform, "THE MATCH RECORD", 16, ChessUi.Accent); ChessUi.Place(historyTitle.rectTransform, 28, 16, 300, 30);
            captured = ChessUi.Label("Captured pieces", historyPanel.transform, "", 17, ChessUi.Muted);
            captured.rectTransform.anchorMin = new Vector2(0, 1); captured.rectTransform.anchorMax = Vector2.one; captured.rectTransform.pivot = new Vector2(.5f, 1);
            captured.rectTransform.anchoredPosition = new Vector2(0, -44); captured.rectTransform.sizeDelta = new Vector2(-40, 48);
            historyScroll = ChessUi.Scroll("Move history", historyPanel.transform, out RectTransform content);
            RectTransform history = historyScroll.GetComponent<RectTransform>(); ChessUi.Stretch(history, 12); history.offsetMax = new Vector2(-12, -104);
            moves = ChessUi.Label("SAN moves", content, "Your moves will appear here.", 21);
            var fit = moves.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
#endif

        private void LayoutClocks()
        {
            foreach (Text player in new[] { whitePlayer, blackPlayer })
            {
                player.rectTransform.anchorMin = new Vector2(0, 1); player.rectTransform.anchorMax = Vector2.one; player.rectTransform.pivot = new Vector2(0, 1);
                player.rectTransform.anchoredPosition = new Vector2(48, -24); player.rectTransform.sizeDelta = new Vector2(-96, 22);
                player.resizeTextForBestFit = true; player.resizeTextMinSize = 10; player.resizeTextMaxSize = 15;
            }
            foreach (Text clock in new[] { whiteClock, blackClock })
            {
                ChessUi.Stretch(clock.rectTransform, 24);
                clock.rectTransform.offsetMin = new Vector2(24, 12); clock.rectTransform.offsetMax = new Vector2(-24, -48);
            }
            foreach (Image turn in new[] { whiteTurn, blackTurn })
            {
                turn.rectTransform.anchorMin = turn.rectTransform.anchorMax = Vector2.one; turn.rectTransform.pivot = Vector2.one;
                turn.rectTransform.anchoredPosition = new Vector2(-20, -26); turn.rectTransform.sizeDelta = new Vector2(18, 18);
            }
        }

        internal void Layout(float width, float height)
        {
            LayoutClocks();
            bool wide = width > height * 1.15f;
            title.gameObject.SetActive(!wide);
            if (wide)
            {
                float sidebar = Mathf.Clamp(width * .30f, 360, 440), leftWidth = width - sidebar - 72;
                float boardSize = Mathf.Min(leftWidth, height - 64);
                ChessUi.Place(boardRect, 24 + (leftWidth - boardSize) / 2, (height - boardSize) / 2, boardSize, boardSize);
                float right = width - sidebar - 28;
                ChessUi.Place(matchup, right, 28, sidebar, 58); ChessUi.Place(clocks, right, 100, sidebar, 108);
                ChessUi.Place(statusRect, right, 224, sidebar, 90);
                ChessUi.Place(controls, right, height - 152, sidebar, 120);
                ChessUi.Place(historyRect, right, 330, sidebar, Mathf.Max(150, height - 500));
            }
            else
            {
                float boardSize = Mathf.Min(width - 40, Mathf.Max(240, height - 700));
                ChessUi.Place(title, 24, 16, width - 48, 28); ChessUi.Place(matchup, 24, 50, width - 48, 58);
                ChessUi.Place(clocks, 20, 110, width - 40, 100);
                ChessUi.Place(boardRect, (width - boardSize) / 2, 228, boardSize, boardSize);
                float below = 244 + boardSize;
                ChessUi.Place(statusRect, 20, below, width - 40, 76);
                ChessUi.Place(controls, 20, below + 92, width - 40, 120);
                ChessUi.Place(historyRect, 20, below + 228, width - 40, Mathf.Max(144, height - below - 248));
            }
        }

        internal void Refresh(GameSession session, string status, bool claimMode, bool animate = false)
        {
            Status.text = status;
            if (session.Game == null || session.Settings == null) return;
            ChessGame game = session.Game;
            bool active = !game.Result.IsOver;
            match.text = session.Settings.Difficulty.Name + " opponent";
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
            whitePlayer.text = session.Settings.HumanSide == Side.White ? "WHITE / YOU" : "WHITE / Stockfish";
            blackPlayer.text = session.Settings.HumanSide == Side.Black ? "BLACK / YOU" : "BLACK / Stockfish";
            whiteClock.text = ClockText(session.Clock, Side.White); blackClock.text = ClockText(session.Clock, Side.Black);
            whiteTurn.gameObject.SetActive(session.Clock.Active == Side.White && session.Clock.Running);
            blackTurn.gameObject.SetActive(session.Clock.Active == Side.Black && session.Clock.Running);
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
