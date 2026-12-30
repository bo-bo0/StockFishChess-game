using UnityEngine;

namespace StockFishChess.Chess
{
    [CreateAssetMenu(menuName = "Chess/Gameplay Configuration", fileName = "ChessConfiguration")]
    public sealed class ChessConfiguration : ScriptableObject
    {
        [Header("Opponent strength")]
        public DifficultyPreset[] Difficulties = DifficultyPreset.Defaults();
        [Header("Resource allocation (independent of strength)")]
        public EngineResources DesktopEngine = new EngineResources();
        public EngineResources AndroidEngine = new EngineResources { Threads = 1, HashMegabytes = 16, MaximumThinkMilliseconds = 1500, SafetyMilliseconds = 150 };
        [Header("New player defaults")]
        public PlayerPreferences DefaultPreferences = new PlayerPreferences();
        public TimePreset[] TimeControls = TimePreset.Defaults();
        [Header("Board")]
        public Sprite LightSquareSprite;
        public Sprite DarkSquareSprite;
        [Tooltip("Files a through h, then ranks 1 through 8.")]
        public Sprite[] Coordinates = new Sprite[16];
        public Color LightSquare = new Color(.84f, .87f, .82f);
        public Color DarkSquare = new Color(.27f, .43f, .39f);
        public Color SelectedSquare = new Color(.95f, .74f, .28f, .72f);
        public Color LastMoveSquare = new Color(.78f, .79f, .30f, .45f);
        public Color CheckSquare = new Color(.88f, .23f, .25f, .8f);
        public Color LegalMoveColor = new Color(.05f, .12f, .13f, .4f);
        [Tooltip("White pawn, knight, bishop, rook, queen, king; then Black in the same order.")]
        public Sprite[] Pieces = new Sprite[12];
        [Header("Presentation")]
        [Range(0, .5f)] public float MoveDuration = .44f;
        [Range(0, .5f)] public float CaptureDuration = .4f;
        [Range(0, .5f)] public float PanelDuration = .16f;
        [Tooltip("Minimum time before the opponent plays, including engine thinking time.")]
        [Range(0, 3)] public float MinimumOpponentResponseSeconds = 1;
        public AudioClip MoveSound;
        public AudioClip CaptureSound;
        public AudioClip CastleSound;
        public AudioClip CheckSound;
        public AudioClip PromotionSound;
        public AudioClip GameOverSound;
        [Range(0, 1)] public float SoundVolume = .35f;
        [Header("Developer diagnostics")]
        public bool LogSessionTransitions;
        [TextArea] public string StartingFen = Position.StartingFen;
        public Sprite Piece(int piece)
        {
            int index = System.Math.Abs(piece) - 1 + (piece < 0 ? 6 : 0);
            return index >= 0 && Pieces != null && index < Pieces.Length ? Pieces[index] : null;
        }
    }
}
