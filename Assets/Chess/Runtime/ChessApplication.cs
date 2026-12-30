using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace StockFishChess.Chess
{
    public sealed class ChessApplication : MonoBehaviour
    {
        [SerializeField] private ChessConfiguration configuration;
        private PlayerPreferences preferences;
        [SerializeField] private ChessMenuView menu;
        [SerializeField] private ChessGameplayView gameplay;
        [SerializeField] private ChessDialogView[] dialogs;
        [SerializeField] private AudioSource audioSource;
        [SerializeField, Tooltip("Production interstitial ad unit ID for builds. Leave empty to use test ads. The Editor always uses test ads.")]
        private string interstitialAdUnitId = "";
        [SerializeField] private Canvas canvas;
        private ChessFeedback feedback;
        private MatchInterstitialAds matchAds;
        [SerializeField] private RectTransform safeRoot, modalLayer;
        [SerializeField] private CanvasScaler scaler;
        [SerializeField] private CanvasGroup modalGroup;
        private float modalStart;
        private Vector2 layoutSize;
        private Rect safeArea;
        private bool claimMode, closing, finalBoard;
        private string dialogKind;
        private ChessGame resultShown;
        private int resultRevision;
        private string notification;
        private float notificationUntil;
        public GameSession Session { get; private set; }
        public ChessBoardView Board => gameplay?.Board;
        public ChessConfiguration Configuration => configuration;
        public PlayerPreferences Preferences => preferences;
        public Canvas Canvas => canvas;

        private void Awake()
        {
            ChessLocalizationRuntime.Initialize(transform);
            configuration = configuration != null ? configuration : Resources.Load<ChessConfiguration>("ChessConfiguration");
            if (configuration == null) configuration = ScriptableObject.CreateInstance<ChessConfiguration>();
            preferences = PreferencesStore.Load(configuration);
            var opponent = new StockfishOpponent(Application.platform == RuntimePlatform.Android ? configuration.AndroidEngine : configuration.DesktopEngine);
            Session = new GameSession(opponent, minimumOpponentResponseMilliseconds: Mathf.CeilToInt(configuration.MinimumOpponentResponseSeconds * 1000));
            if (canvas == null || menu == null || gameplay == null || modalLayer == null || dialogs == null || dialogs.Length != 4 || audioSource == null)
                throw new InvalidOperationException("Chess scene UI is missing. Use Chess > Rebuild Playable Scene in Edit Mode.");
            feedback = new ChessFeedback(audioSource, configuration, preferences);
            matchAds = new MatchInterstitialAds(feedback.Stop, interstitialAdUnitId);
            matchAds.Initialize();
            menu.Initialize(configuration, preferences, () => Run(() => StartMatchAsync()));
            gameplay.Initialize(configuration, preferences,
                () => Run(() => Session.UndoAsync()), ClaimDraw,
                () => ConfirmAbandon("Restart this game?", "The current board and clocks will be reset.", () => Run(() => RestartAsync())),
                () => ConfirmAbandon("Change game settings?", "Your current match will be left behind.", () => Run(() => Session.MenuAsync())),
                () => ConfirmAbandon("Resign this game?", "This will end the current match.", () => Session.Resign()), CopyPgn);
            gameplay.Board.CanInteract = () => Session.CanInteract && !modalLayer.gameObject.activeSelf;
            gameplay.Board.MoveRequested = MoveRequested;
            Session.Changed += SessionChanged; Session.MovePlayed += MovePlayed;
            SessionChanged(); UpdateLayout();
        }

#if UNITY_EDITOR
        public void BuildSceneObjects(ChessConfiguration config)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Bake the chess scene in Edit Mode.");
            configuration = config; preferences = config.DefaultPreferences.Copy();
            CreateCanvas();
            audioSource = gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake = false; audioSource.volume = config.SoundVolume;
            menu = new ChessMenuView(safeRoot, config, preferences, () => { });
            Action noop = () => { };
            gameplay = new ChessGameplayView(safeRoot, config, preferences, noop, noop, noop, noop, noop, noop);
            Image shade = ChessUi.Panel("Dialog overlay", safeRoot, new Color(.07f, .045f, .025f, .90f));
            modalLayer = shade.rectTransform; ChessUi.Stretch(modalLayer); modalGroup = shade.gameObject.AddComponent<CanvasGroup>();
            dialogs = new[]
            {
                ChessDialogView.Build(modalLayer, "confirm", "Confirmation dialog", "Restart this game?", "Both clocks are paused while you decide.",
                    new[] { "Confirm", "Cancel" }, new[] { "Continue", "Keep playing" }),
                ChessDialogView.Build(modalLayer, "promotion", "Promotion dialog", "Promote your pawn", "Choose its new piece. The move is completed after your choice.",
                    new[] { "Promote to Queen", "Promote to Rook", "Promote to Bishop", "Promote to Knight", "Cancel promotion" },
                    new[] { "Queen", "Rook", "Bishop", "Knight", "Choose a different move" }, true),
                ChessDialogView.Build(modalLayer, "result", "Result dialog", "Game over", "The final board and move history are yours to review.",
                    new[] { "Play again", "Change settings", "View final board", "Copy final match" }, new[] { "Play again", "Change settings", "View final board", "Copy match" }),
                ChessDialogView.Build(modalLayer, "error", "Engine error dialog", "Let's get you playing again", "Your position is safe and both clocks are paused.",
                    new[] { "Retry opponent", "Restart after error", "Settings after error" }, new[] { "Retry", "Restart game", "Change settings" })
            };
            gameplay.Root.gameObject.SetActive(false); modalLayer.gameObject.SetActive(false);
            Canvas.ForceUpdateCanvases(); UpdateLayout();
        }

        private void CreateCanvas()
        {
            if (Camera.main == null)
            {
                var cameraObject = new GameObject("Chess UI Camera", typeof(Camera)); cameraObject.transform.SetParent(transform, false); cameraObject.tag = "MainCamera";
                Camera camera = cameraObject.GetComponent<Camera>(); camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = ChessUi.Background; camera.orthographic = true;
            }
            if (FindAnyObjectByType<AudioListener>() == null) Camera.main.gameObject.AddComponent<AudioListener>();
            var canvasObject = new GameObject("Chess UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false); canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            if (EventSystem.current == null)
            {
                var events = new GameObject("Chess EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)); events.transform.SetParent(transform, false);
            }
            Image background = ChessUi.Art("Background", canvasObject.transform, "background_walnut"); ChessUi.Stretch(background.rectTransform);
            safeRoot = ChessUi.Rect("Safe area", background.transform); ChessUi.Stretch(safeRoot);
        }
#endif

        public Task StartMatchAsync()
        {
            if (matchAds.IsShowing) return Task.CompletedTask;
            PreferencesStore.Save(preferences); claimMode = false; finalBoard = false; resultShown = null; HideDialog(); feedback.Stop();
            Side side = preferences.Color == ColorChoice.Random ? (UnityEngine.Random.Range(0, 2) == 0 ? Side.White : Side.Black) : preferences.Color == ColorChoice.White ? Side.White : Side.Black;
            bool custom = preferences.TimeIndex == configuration.TimeControls.Length;
            TimePreset time = custom ? null : configuration.TimeControls[preferences.TimeIndex];
            double seconds = custom ? preferences.CustomMinutes * 60 : time.StartingSeconds;
            double increment = seconds == 0 ? 0 : preferences.IncrementSeconds;
            return Session.StartAsync(new MatchSettings(side, configuration.Difficulties[preferences.DifficultyIndex], seconds, increment, preferences.AllowUndo, configuration.StartingFen));
        }
        public Task RestartAsync(bool newMatch = false)
        {
            if (matchAds.IsShowing) return Task.CompletedTask;
            claimMode = false; finalBoard = false; resultShown = null; HideDialog(); feedback.Stop();
            MatchSettings settings = Session.Settings;
            if (newMatch && preferences.Color == ColorChoice.Random)
            {
                Side side = UnityEngine.Random.Range(0, 2) == 0 ? Side.White : Side.Black;
                settings = new MatchSettings(side, settings.Difficulty, settings.StartingSeconds, settings.IncrementSeconds, settings.AllowUndo, settings.StartingFen);
            }
            return Session.StartAsync(settings);
        }

        private async void Run(Func<Task> action)
        {
            if (closing) return;
            try { await action(); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Debug.LogException(ex); if (!closing) ShowError(ex); }
        }
        private void MovePlayed(MoveRecord record)
        {
            claimMode = false; feedback.Move(record);
            gameplay.Refresh(Session, StatusText(), false, true);
        }
        private void SessionChanged()
        {
            if (closing) return;
            if (configuration.LogSessionTransitions) Debug.Log("Chess session: " + Session.State);
            bool isMenu = Session.State == SessionState.Configuration;
            menu.Root.gameObject.SetActive(isMenu); gameplay.Root.gameObject.SetActive(!isMenu);
            if (isMenu) { HideDialog(); gameplay.Board.CancelEffects(); claimMode = false; matchAds.SessionChanged(Session); return; }
            if (Session.State != SessionState.PlayerTurn) claimMode = false;
            if (Session.State != SessionState.GameOver) finalBoard = false;
            if (Session.State == SessionState.Initializing) { HideDialog(); gameplay.Board.CancelEffects(); }
            if (Session.State == SessionState.Error) { Debug.LogException(Session.LastError); ShowError(Session.LastError); }
            else if (Session.State == SessionState.PromotionSelection && dialogKind != "promotion") ShowPromotion();
            else if (Session.State == SessionState.GameOver)
            {
                if ((resultShown != Session.Game || resultRevision != Session.Game.Revision) && !finalBoard)
                {
                    resultShown = Session.Game; resultRevision = Session.Game.Revision; feedback.End(); ShowResult();
                }
            }
            else if (dialogKind == "promotion" || dialogKind == "error" || (dialogKind == "result" && Session.State != SessionState.GameOver)) HideDialog();
            if (!Session.CanInteract) gameplay.Board.CancelSelection();
            gameplay.Refresh(Session, StatusText(), claimMode);
            matchAds.SessionChanged(Session);
        }

        private void MoveRequested(int from, int to)
        {
            if (!Session.CanInteract) return;
            if (claimMode)
            {
                Move intended = new Move(from, to);
                if (!Session.ClaimDraw(intended)) Notify("That move does not allow a draw claim. Choose another, or cancel the claim.");
                return;
            }
            Session.TryHumanMove(from, to, preferences.AutoQueen);
        }
        private void ClaimDraw()
        {
            if (!Session.CanInteract) return;
            if (Session.ClaimDraw()) return;
            claimMode = !claimMode; gameplay.Board.CancelSelection(); gameplay.Refresh(Session, StatusText(), claimMode);
        }

        private string StatusText()
        {
            if (Time.unscaledTime < notificationUntil) return notification;
            if (claimMode) return ChessLocalization.Text("Choose your intended move to claim a draw. Tap Cancel claim to continue playing.");
            string status;
            switch (Session.State)
            {
                case SessionState.Initializing: return ChessLocalization.Text("Preparing your game…");
                case SessionState.OpponentThinking: status = "Opponent is thinking…"; break;
                case SessionState.PlayerTurn: return ChessLocalization.Text("Your turn");
                case SessionState.PromotionSelection: return ChessLocalization.Text("Choose a piece for promotion. Your clock is running.");
                case SessionState.Paused: return ChessLocalization.Text("Game paused");
                case SessionState.GameOver: return ResultText(Session.Game.Result, Session.Settings.HumanSide);
                case SessionState.Error: return ChessLocalization.Text("Opponent unavailable. Retry or change settings.");
                default: return "";
            }
            status = ChessLocalization.Text(status);
            if (Session.Game.Position.IsInCheck(Session.Game.Position.Turn)) status += "  •  " + ChessLocalization.Text("Check!");
            return status;
        }

        private void ConfirmAbandon(string title, string explanation, Action confirmed)
        {
            if (Session.Game == null || Session.Game.Result.IsOver || Session.State == SessionState.Configuration) { HideDialog(); confirmed(); return; }
            Session.Pause();
            if (Session.Game.Result.IsOver) return;
            ChessDialogView content = Dialog("confirm", title, ChessLocalization.Text(explanation) + " " + ChessLocalization.Text("Both clocks are paused while you decide."));
            content.Bind(0, () => { HideDialog(); confirmed(); });
            content.Bind(1, () =>
            {
                HideDialog();
                if (Session.State == SessionState.Error) ShowError(Session.LastError);
                else Run(() => Session.ResumeAsync());
            });
        }

        private ChessDialogView Dialog(string kind, string title, string body)
        {
            HideDialog(); dialogKind = kind; modalLayer.gameObject.SetActive(true); modalLayer.SetAsLastSibling();
            modalStart = Time.unscaledTime; modalGroup.alpha = preferences.Animations && configuration.PanelDuration > 0 ? 0 : 1;
            foreach (ChessDialogView view in dialogs)
                if (view.Kind == kind) { view.Show(title, body); return view; }
            throw new InvalidOperationException("Missing baked chess dialog: " + kind);
        }
        private void HideDialog()
        {
            if (modalLayer == null) return;
            foreach (ChessDialogView view in dialogs) view.Root.gameObject.SetActive(false);
            modalLayer.gameObject.SetActive(false); dialogKind = null;
        }
        private void ShowPromotion()
        {
            ChessDialogView content = Dialog("promotion", "Promote your pawn", "Choose its new piece. The move is completed after your choice.");
            PieceType[] types = { PieceType.Queen, PieceType.Rook, PieceType.Bishop, PieceType.Knight };
            for (int i = 0; i < types.Length; i++)
            {
                PieceType type = types[i]; content.Bind(i, () => { HideDialog(); Session.Promote(type); });
            }
            content.Bind(4, () => { HideDialog(); Session.CancelPromotion(); });
        }
        private void ShowResult()
        {
            ChessDialogView content = Dialog("result", ResultText(Session.Game.Result, Session.Settings.HumanSide), "The final board and move history are yours to review.");
            content.Bind(0, () => Run(() => RestartAsync(true)));
            content.Bind(1, () => { HideDialog(); Run(() => Session.MenuAsync()); });
            content.Bind(2, () => { finalBoard = true; HideDialog(); });
            content.Bind(3, CopyPgn);
        }
        private void ShowError(Exception error)
        {
            string message = error is DllNotFoundException || error is BadImageFormatException ? "The chess engine could not be loaded on this device. Check that the correct game build is installed."
                : error is TimeoutException ? "The opponent took too long to respond. Your position is safe and both clocks are paused."
                : error is PlatformNotSupportedException ? "This game supports Windows and Android. The chess engine is unavailable on this platform."
                : "The opponent could not continue. Your position is safe and both clocks are paused. You can retry or start another match.";
            ChessDialogView content = Dialog("error", "Let's get you playing again", message);
            content.Bind(0, () => { HideDialog(); Run(() => Session.RetryAsync()); });
            content.Bind(1, () => Run(() => RestartAsync()));
            content.Bind(2, () => { HideDialog(); Run(() => Session.MenuAsync()); });
        }

        private void CopyPgn()
        {
            if (Session.Game == null) return;
            try
            {
                string white = Session.Settings.HumanSide == Side.White ? ChessLocalization.Text("Player") : "Stockfish", black = Session.Settings.HumanSide == Side.Black ? ChessLocalization.Text("Player") : "Stockfish";
                string time = Session.Clock.Unlimited ? "-" : ((int)Session.Settings.StartingSeconds) + "+" + ((int)Session.Settings.IncrementSeconds);
                string pgn = Session.Game.ExportPgn(white, black, time);
                GUIUtility.systemCopyBuffer = pgn;
                string directory = Path.Combine(Application.persistentDataPath, "Matches"); Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, "chess-" + Session.Game.StartedUtc.ToString("yyyyMMdd-HHmmss") + ".pgn");
                File.WriteAllText(path, pgn); Notify("Match copied and saved on this device.");
            }
            catch (Exception ex) { Debug.LogException(ex); Notify("The match could not be saved. Please try again."); }
        }
        private void Notify(string text) { notification = ChessLocalization.Text(text); notificationUntil = Time.unscaledTime + 4; gameplay.Status.text = notification; }

        public static string ResultText(GameResult result, Side human)
        {
            bool won = result.Winner == human;
            switch (result.Reason)
            {
                case EndReason.Checkmate: return ChessLocalization.Text(won ? "You won by checkmate!" : "You lost by checkmate.");
                case EndReason.Stalemate: return ChessLocalization.Text("Draw by stalemate.");
                case EndReason.DeadPosition: return ChessLocalization.Text("Draw — neither side can checkmate.");
                case EndReason.FivefoldRepetition: case EndReason.ThreefoldClaim: return ChessLocalization.Text("Draw by repetition.");
                case EndReason.SeventyFiveMoves: case EndReason.FiftyMoveClaim: return ChessLocalization.Text("Draw by the move-count rule.");
                case EndReason.Agreement: return ChessLocalization.Text("Draw by agreement.");
                case EndReason.Resignation: return ChessLocalization.Text(won ? "You won by resignation." : "You resigned. Your opponent won.");
                case EndReason.ResignationWithoutMatingMaterial: return ChessLocalization.Text("Draw after resignation — no possible checkmate.");
                case EndReason.Time: return ChessLocalization.Text(won ? "Your opponent ran out of time. You won!" : "You ran out of time.");
                case EndReason.TimeWithoutMatingMaterial: return ChessLocalization.Text("Draw on time — no possible checkmate.");
                default: return ChessLocalization.Text("Game over");
            }
        }

        private void Update()
        {
            matchAds.Tick();
            Session.Tick(); gameplay.UpdateClocks(Session); UpdateLayout();
            if (notificationUntil > 0 && Time.unscaledTime >= notificationUntil) { notificationUntil = 0; gameplay.Status.text = StatusText(); }
            if (modalLayer.gameObject.activeSelf && preferences.Animations && configuration.PanelDuration > 0)
                modalGroup.alpha = Mathf.Clamp01((Time.unscaledTime - modalStart) / configuration.PanelDuration);
        }
        internal void LayoutForCapture(int width, int height) => UpdateLayout(width, height);
        private void UpdateLayout(int width = 0, int height = 0)
        {
            bool capture = width > 0 && height > 0;
            if (!capture) { width = Screen.width; height = Screen.height; }
            bool landscape = width > height * 1.15f;
            Vector2 reference = landscape ? new Vector2(1440, 900) : new Vector2(900, 1500);
            if (scaler.referenceResolution != reference) { scaler.referenceResolution = reference; scaler.matchWidthOrHeight = landscape ? .5f : 0; }
            if (capture) { scaler.enabled = false; scaler.enabled = true; Canvas.ForceUpdateCanvases(); }
            Rect area = capture ? new Rect(0, 0, width, height) : Screen.safeArea;
            if (area != safeArea || safeRoot.anchorMax == Vector2.zero)
            {
                safeArea = area;
                safeRoot.anchorMin = new Vector2(area.xMin / width, area.yMin / height);
                safeRoot.anchorMax = new Vector2(area.xMax / width, area.yMax / height);
                safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
            }
            if (capture) Canvas.ForceUpdateCanvases();
            Vector2 size = safeRoot.rect.size;
            if ((size - layoutSize).sqrMagnitude < .1f) return;
            layoutSize = size; menu.Layout(size.x, size.y); gameplay.Layout(size.x, size.y); gameplay.Board.CancelEffects();
            foreach (ChessDialogView view in dialogs) view.Root.sizeDelta = new Vector2(Mathf.Min(650, size.x - 40), view.Root.sizeDelta.y);
        }
        private void OnApplicationPause(bool paused)
        {
            if (Session == null || closing) return;
            if (paused) { Session.Pause(); feedback.Stop(); }
            else if (dialogKind != "confirm") Run(() => Session.ResumeAsync());
        }
        private void OnApplicationFocus(bool focused)
        {
            if (!Application.isEditor && !Application.isBatchMode && Application.platform != RuntimePlatform.Android) OnApplicationPause(!focused);
        }
        private void OnApplicationQuit()
        {
            closing = true;
            matchAds?.Dispose();
        }
        private async void OnDestroy()
        {
            closing = true;
            matchAds?.Dispose();
            if (Session == null) return;
            Session.Changed -= SessionChanged; Session.MovePlayed -= MovePlayed;
            try { await Session.CloseAsync(); } catch (Exception ex) { Debug.LogException(ex); }
        }
    }
}
