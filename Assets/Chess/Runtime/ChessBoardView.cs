using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StockFishChess.Chess
{
    public sealed class ChessBoardView : MonoBehaviour
    {
        [SerializeField] private Image[] squares = new Image[64], pieces = new Image[64], overlays = new Image[64];
        [SerializeField] private MoveIndicator[] markers = new MoveIndicator[64];
        [SerializeField] private Text[] fallbackLabels = new Text[64];
        [SerializeField] private List<Image> coordinates = new List<Image>();
        [SerializeField] private Image captureTemplate;
        private readonly List<Motion> motions = new List<Motion>();
        [SerializeField] private RectTransform grid;
        private ChessConfiguration configuration;
        private PlayerPreferences preferences;
        private Position position;
        private MoveRecord lastMove;
        private string displayedFen;
        private int selected = -1;
        [SerializeField] private ChessPlayerInput input;
        private Side perspective;
        private Vector2 gridRestPosition;
        private CheckDangerEffect checkEffect;
        private int checkedSquare = -1;
        private float checkStartedAt;
        private const float AnticipationFraction = .12f, ImpactFraction = .72f;
        public Func<bool> CanInteract { get => input.CanInteract; set => input.CanInteract = value; }
        public Action<int, int> MoveRequested { get => input.MoveRequested; set => input.MoveRequested = value; }
        public int SelectedSquare => selected;
        public RectTransform Grid => grid;
        internal Position Position => position;
        internal Side Perspective => perspective;

        private enum MotionKind { Move, Capture, Pulse, Trail, Shadow, Spark }

        private sealed class Motion
        {
            internal Graphic Visual;
            internal MotionKind Kind;
            internal Vector2 From, Drift;
            internal Vector3 Scale = Vector3.one;
            internal float Start, Duration;
            internal float Rotation, Lift, Tilt, Opacity, Radius;
            internal Sprite DepartureSprite, ArrivalSprite;
            internal Color Tint = Color.white;
            internal Motion Leader;
        }

        public void Initialize(ChessConfiguration config, PlayerPreferences prefs)
        {
            configuration = config; preferences = prefs;
            input.Initialize(this, config); displayedFen = null;
            gridRestPosition = grid.anchoredPosition;
            Reorient(Side.White);
        }

#if UNITY_EDITOR
        internal void BuildSceneObjects(ChessConfiguration config, PlayerPreferences prefs)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Bake the board in Edit Mode.");
            configuration = config; preferences = prefs;
            input = gameObject.AddComponent<ChessPlayerInput>(); input.Initialize(this, config);
            var frame = gameObject.AddComponent<BoardFrame>(); frame.raycastTarget = false;
            grid = ChessUi.Rect("Squares", transform);
            grid.anchorMin = new Vector2(.045f, .045f); grid.anchorMax = new Vector2(.955f, .955f); grid.offsetMin = grid.offsetMax = Vector2.zero;
            for (int i = 0; i < 64; i++)
            {
                squares[i] = ChessUi.Panel(ChessMath.SquareName(i), grid, Color.white);
                var squareInput = squares[i].gameObject.AddComponent<ChessSquareInput>(); squareInput.Input = input; squareInput.Square = i;
                overlays[i] = ChessUi.Panel("Highlight", squares[i].transform, Color.clear); ChessUi.Stretch(overlays[i].rectTransform); overlays[i].raycastTarget = false;
                markers[i] = ChessUi.Rect("Legal destination", squares[i].transform).gameObject.AddComponent<MoveIndicator>();
                ChessUi.Stretch(markers[i].rectTransform); markers[i].raycastTarget = false; markers[i].gameObject.SetActive(false);
            }
            for (int i = 0; i < 64; i++)
            {
                pieces[i] = ChessUi.Panel("Piece " + ChessMath.SquareName(i), grid, Color.white);
                pieces[i].preserveAspect = true; pieces[i].raycastTarget = false;
                fallbackLabels[i] = ChessUi.Label("Fallback", pieces[i].transform, "", 38);
                ChessUi.Stretch(fallbackLabels[i].rectTransform); fallbackLabels[i].alignment = TextAnchor.MiddleCenter;
            }
            for (int i = 0; i < 32; i++)
            {
                Image coordinate = ChessUi.Panel("Coordinate", transform, Color.white);
                coordinate.preserveAspect = true; coordinate.raycastTarget = false; coordinates.Add(coordinate);
            }
            captureTemplate = ChessUi.Panel("Capture visual template", grid, Color.white);
            captureTemplate.preserveAspect = true; captureTemplate.raycastTarget = false; captureTemplate.gameObject.SetActive(false);
            Image dragTemplate = ChessUi.Panel("Drag visual template", grid, Color.white);
            dragTemplate.preserveAspect = true; dragTemplate.raycastTarget = false; dragTemplate.gameObject.SetActive(false);
            input.SetSceneTemplate(dragTemplate);
            Reorient(Side.White); Render(Position.FromFen(config.StartingFen), Side.White, null);
        }
#endif

        private Vector2 Cell(int square) => perspective == Side.White ? new Vector2(square % 8, square / 8) : new Vector2(7 - square % 8, 7 - square / 8);
        private void Anchor(RectTransform rect, int square, float inset)
        {
            Vector2 cell = Cell(square);
            rect.anchorMin = cell / 8; rect.anchorMax = (cell + Vector2.one) / 8;
            rect.pivot = new Vector2(.5f, .5f); rect.offsetMin = Vector2.one * inset; rect.offsetMax = -Vector2.one * inset;
        }
        private void Reorient(Side side)
        {
            perspective = side;
            for (int i = 0; i < 64; i++)
            {
                Anchor(squares[i].rectTransform, i, 0); Anchor(pieces[i].rectTransform, i, 2);
                bool dark = (i % 8 + i / 8) % 2 == 0;
                squares[i].sprite = dark ? configuration.DarkSquareSprite : configuration.LightSquareSprite;
                squares[i].color = squares[i].sprite != null ? Color.white : dark ? configuration.DarkSquare : configuration.LightSquare;
            }
            for (int i = 0; i < 8; i++)
            {
                int file = side == Side.White ? i : 7 - i;
                int rank = file + 8;
                SetCoordinate(coordinates[i], file, new Vector2(.045f + .91f * (i + .5f) / 8, .0225f));
                SetCoordinate(coordinates[i + 8], file, new Vector2(.045f + .91f * (i + .5f) / 8, .9775f));
                SetCoordinate(coordinates[i + 16], rank, new Vector2(.0225f, .045f + .91f * (i + .5f) / 8));
                SetCoordinate(coordinates[i + 24], rank, new Vector2(.9775f, .045f + .91f * (i + .5f) / 8));
            }
        }
        private void SetCoordinate(Image image, int index, Vector2 anchor)
        {
            image.sprite = configuration.Coordinates != null && index < configuration.Coordinates.Length ? configuration.Coordinates[index] : null;
            image.enabled = image.sprite != null;
            Vector2 size = image.sprite != null ? image.sprite.rect.size * .00028f : Vector2.zero;
            image.rectTransform.anchorMin = anchor - size * .5f; image.rectTransform.anchorMax = anchor + size * .5f;
            image.rectTransform.pivot = new Vector2(.5f, .5f); image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
        }

        public void Render(Position authoritative, Side side, MoveRecord latest, bool animate = false)
        {
            string fen = authoritative.ToFen();
            bool changed = displayedFen != fen || side != perspective;
            bool continuous = animate && latest != null && preferences.Animations && isActiveAndEnabled
                && side == perspective && displayedFen == latest.BeforeFen && fen == latest.AfterFen;
            if (!preferences.Animations && motions.Count > 0) CancelEffects();
            position = authoritative; lastMove = latest;
            if (changed)
            {
                if (continuous) AnimateMove(latest);
                else CancelEffects();
                selected = -1; Reorient(side);
                for (int i = 0; i < 64; i++)
                {
                    pieces[i].sprite = configuration.Piece(position[i]); pieces[i].enabled = position[i] != 0;
                    pieces[i].color = Color.white;
                    Text fallback = fallbackLabels[i];
                    if (position[i] != 0 && pieces[i].sprite == null)
                    {
                        pieces[i].enabled = false;
                        fallback.text = ChessMath.Letter(ChessMath.Type(position[i])).ToString(); fallback.color = position[i] > 0 ? Color.white : Color.black;
                    }
                    else if (fallback != null) fallback.text = "";
                }
                displayedFen = fen;
                UpdateMotions();
            }
            if (CanInteract?.Invoke() != true) selected = -1;
            Highlight();
        }

        private void Highlight()
        {
            for (int i = 0; i < 64; i++) { overlays[i].color = Color.clear; markers[i].gameObject.SetActive(false); }
            if (preferences.HighlightLastMove && lastMove != null)
            {
                overlays[lastMove.Move.From].color = configuration.LastMoveSquare; overlays[lastMove.Move.To].color = configuration.LastMoveSquare;
            }
            if (selected >= 0)
            {
                if (preferences.HighlightSelection) overlays[selected].color = configuration.SelectedSquare;
                if (preferences.ShowMoves)
                    foreach (Move move in position.LegalMoves())
                        if (move.From == selected)
                        {
                            markers[move.To].gameObject.SetActive(true); markers[move.To].Capture = position[move.To] != 0 || (ChessMath.Type(position[selected]) == PieceType.Pawn && selected % 8 != move.To % 8);
                            markers[move.To].color = configuration.LegalMoveColor; markers[move.To].SetVerticesDirty();
                        }
            }
            int king = position != null && preferences.HighlightCheck && position.IsInCheck(position.Turn) ? position.KingSquare(position.Turn) : -1;
            if (king != checkedSquare) ClearCheckEffect();
            checkedSquare = king;
            UpdateCheckEffect();
        }

        private void UpdateCheckEffect()
        {
            if (checkedSquare < 0 || !preferences.HighlightCheck || !isActiveAndEnabled)
            {
                ClearCheckEffect(); return;
            }
            if (checkEffect == null && Application.isPlaying)
            {
                var effect = new GameObject("Check danger", typeof(RectTransform), typeof(CanvasRenderer), typeof(CheckDangerEffect));
                effect.layer = grid.gameObject.layer;
                effect.transform.SetParent(grid, false); effect.transform.SetSiblingIndex(64);
                checkEffect = effect.GetComponent<CheckDangerEffect>(); checkEffect.raycastTarget = false;
                ChessUi.Stretch(checkEffect.rectTransform); checkStartedAt = Time.unscaledTime;
            }
            float age = Time.unscaledTime - checkStartedAt;
            Color color = configuration.CheckSquare;
            if (preferences.Animations && Application.isPlaying) color.a *= .55f + CheckDangerEffect.Heartbeat(age) * .45f;
            overlays[checkedSquare].color = color;
            if (checkEffect != null) checkEffect.Refresh((Cell(checkedSquare) + Vector2.one * .5f) / 8,
                configuration.CheckSquare, age, preferences.Animations);
        }

        private void ClearCheckEffect()
        {
            if (checkEffect == null) return;
            checkEffect.gameObject.SetActive(false);
            Destroy(checkEffect.gameObject); checkEffect = null;
        }

        private void AnimateMove(MoveRecord record)
        {
            int from = record.Move.From, to = record.Move.To;
            float duration = configuration.MoveDuration * Mathf.Lerp(.85f, 1.25f, Vector2.Distance(Cell(from), Cell(to)) / 7f);
            float impact = duration * ImpactFraction;
            Color tint = record.Piece > 0 ? new Color(.3f, .9f, 1) : new Color(1, .6f, .2f);
            if (record.Captured != 0 && configuration.CaptureDuration > 0)
            {
                int capturedSquare = to;
                if (ChessMath.Type(record.Piece) == PieceType.Pawn && Position.FromFen(record.BeforeFen)[to] == 0)
                    capturedSquare -= record.Side.Sign() * 8;
                Image victim = pieces[capturedSquare];
                Image fading = Instantiate(captureTemplate, grid); fading.name = "Capture effect";
                fading.sprite = configuration.Piece(record.Captured); fading.color = Color.white;
                Anchor(fading.rectTransform, capturedSquare, 2);
                var capture = new Motion
                {
                    Visual = fading, Kind = MotionKind.Capture, From = CellOffset(victim.rectTransform),
                    Scale = victim.rectTransform.localScale, Rotation = victim.rectTransform.localEulerAngles.z,
                    Start = Time.unscaledTime + impact, Duration = configuration.CaptureDuration,
                    Drift = new Vector2(Cell(to).x >= Cell(from).x ? .85f : -.85f, 1.1f),
                    Tilt = Cell(to).x >= Cell(from).x ? -155 : 155
                };
                fading.gameObject.SetActive(true); fading.transform.SetSiblingIndex(64);
                motions.Add(capture); StopPieceMotion(victim);
                AddPulse(to, impact, configuration.CaptureDuration, 1, 2.8f, "Impact pulse", tint);
                AddPulse(to, impact + configuration.CaptureDuration * .12f, configuration.CaptureDuration, .8f, 2.1f, "Impact echo", Color.white);
                AddSparks(to, impact, configuration.CaptureDuration, tint);
            }
            AddMotion(to, from, record.Piece, duration);
            if (ChessMath.Type(record.Piece) == PieceType.King && Math.Abs(record.Move.To - record.Move.From) == 2)
                AddMotion((from + to) / 2, from + (to > from ? 3 : -4), record.Side.Sign() * (int)PieceType.Rook, duration);
            if (record.Move.Promotion != PieceType.None && duration > 0)
            {
                AddPulse(to, impact, duration, 1, 3.2f, "Promotion halo", ChessUi.Accent);
                AddSparks(to, impact, duration, ChessUi.Accent);
            }
        }

        private Vector2 CellSize => grid.rect.size / 8;
        private Vector2 CellOffset(RectTransform rect)
        {
            Vector2 size = CellSize;
            return new Vector2(size.x > 0 ? rect.anchoredPosition.x / size.x : 0, size.y > 0 ? rect.anchoredPosition.y / size.y : 0);
        }

        private void AddMotion(int to, int from, int piece, float duration)
        {
            Image source = pieces[from], target = pieces[to];
            Vector2 offset = Cell(from) - Cell(to) + CellOffset(source.rectTransform);
            Vector3 scale = source.rectTransform.localScale;
            float rotation = source.rectTransform.localEulerAngles.z;
            StopPieceMotion(source); StopPieceMotion(target);
            if (duration <= 0 || configuration.Piece(piece) == null) return;
            target.transform.SetAsLastSibling();
            PieceType type = ChessMath.Type(piece);
            Color tint = piece > 0 ? new Color(.3f, .9f, 1) : new Color(1, .6f, .2f);
            var movement = new Motion
            {
                Visual = target, Kind = MotionKind.Move, From = offset, Scale = scale, Rotation = rotation,
                Start = Time.unscaledTime, Duration = duration,
                Lift = type == PieceType.Knight ? 1.05f : type == PieceType.Rook ? .28f : type == PieceType.King ? .4f : .62f,
                Tilt = -Mathf.Sign(offset.x) * (type == PieceType.Rook ? 10 : 24),
                DepartureSprite = configuration.Piece(piece),
                ArrivalSprite = configuration.Piece(position[to]), Tint = tint
            };
            motions.Add(movement);
            for (int i = 3; i >= 1; i--)
            {
                Image trail = CreateEffect("Move afterimage", to, movement.DepartureSprite);
                motions.Add(new Motion
                {
                    Visual = trail, Kind = MotionKind.Trail, Leader = movement,
                    Start = movement.Start + duration * i * .065f, Duration = duration, Opacity = .36f - i * .065f, Tint = tint
                });
            }
            MoveIndicator shadow = Instantiate(markers[to], grid); shadow.name = "Jump shadow";
            shadow.Capture = false; shadow.raycastTarget = false;
            Anchor(shadow.rectTransform, to, 0); shadow.transform.SetSiblingIndex(64); shadow.gameObject.SetActive(true);
            motions.Add(new Motion { Visual = shadow, Kind = MotionKind.Shadow, Leader = movement, Start = movement.Start, Duration = duration });
            AddPulse(to, duration * ImpactFraction, duration * .55f, .7f, 1.9f, "Landing pulse", tint);
        }

        private Image CreateEffect(string name, int square, Sprite sprite)
        {
            Image effect = Instantiate(captureTemplate, grid); effect.name = name;
            effect.sprite = sprite; effect.raycastTarget = false; effect.color = Color.clear;
            Anchor(effect.rectTransform, square, 2); effect.transform.SetSiblingIndex(64); effect.gameObject.SetActive(true);
            return effect;
        }

        private void AddPulse(int square, float delay, float duration, float opacity, float radius, string name, Color tint)
        {
            MoveIndicator pulse = Instantiate(markers[square], grid); pulse.name = name;
            pulse.Capture = true; pulse.raycastTarget = false;
            pulse.color = Color.clear;
            Anchor(pulse.rectTransform, square, 0); pulse.transform.SetSiblingIndex(64); pulse.gameObject.SetActive(true);
            motions.Add(new Motion
            {
                Visual = pulse, Kind = MotionKind.Pulse, Start = Time.unscaledTime + delay, Duration = duration,
                Opacity = opacity, Radius = radius, Tint = tint
            });
        }

        private void AddSparks(int square, float delay, float duration, Color tint)
        {
            for (int i = 0; i < 10; i++)
            {
                float angle = (i + .25f) * Mathf.PI * 2 / 10;
                Image spark = CreateEffect("Capture spark", square, null);
                motions.Add(new Motion
                {
                    Visual = spark, Kind = MotionKind.Spark, Start = Time.unscaledTime + delay, Duration = duration,
                    Drift = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (i % 2 == 0 ? 1.4f : .9f),
                    Rotation = angle * Mathf.Rad2Deg - 90, Tint = i % 3 == 0 ? Color.white : tint
                });
            }
        }

        private void StopPieceMotion(Image image)
        {
            for (int i = motions.Count - 1; i >= 0; i--)
            {
                if (motions[i].Visual != image && motions[i].Leader?.Visual != image) continue;
                FinishMotion(motions[i]); motions.RemoveAt(i);
            }
        }

        private void Update()
        {
            UpdateMotions();
            UpdateCheckEffect();
        }
        private void SampleMove(Motion motion, float t, out Vector2 offset, out Vector3 scale, out float rotation)
        {
            float travel = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(AnticipationFraction, ImpactFraction, t));
            float lift = Mathf.Sin(travel * Mathf.PI);
            float crouch = t < AnticipationFraction ? Mathf.Sin(t / AnticipationFraction * Mathf.PI) : 0;
            float landingTime = Mathf.InverseLerp(ImpactFraction, 1, t);
            float landing = Mathf.Sin(landingTime * Mathf.PI);
            float bounce = Mathf.Sin(landingTime * Mathf.PI * 2) * (1 - landingTime) * .14f;
            offset = motion.From * (1 - travel) - motion.From.normalized * (crouch * .12f)
                + Vector2.up * (lift * motion.Lift + bounce);
            scale = Vector3.Lerp(motion.Scale, Vector3.one, t * t * (3 - 2 * t))
                + new Vector3(crouch * .18f + lift * .24f + landing * .25f, -crouch * .23f + lift * .24f - landing * .27f, 0);
            rotation = Mathf.LerpAngle(motion.Rotation, 0, t * t * (3 - 2 * t)) + motion.Tilt * lift;
        }

        private void UpdateMotions()
        {
            Vector2 shake = Vector2.zero;
            for (int i = motions.Count - 1; i >= 0; i--)
            {
                Motion motion = motions[i];
                if (motion.Visual == null) { motions.RemoveAt(i); continue; }
                float elapsed = Time.unscaledTime - motion.Start;
                float t = Mathf.Clamp01(elapsed / motion.Duration);
                RectTransform rect = motion.Visual.rectTransform;
                float eased = t * t * (3 - 2 * t);
                if (motion.Kind == MotionKind.Move)
                {
                    SampleMove(motion, t, out Vector2 offset, out Vector3 scale, out float rotation);
                    rect.anchoredPosition = Vector2.Scale(offset, CellSize);
                    rect.localScale = scale; rect.localRotation = Quaternion.Euler(0, 0, rotation);
                    ((Image)motion.Visual).sprite = t < ImpactFraction ? motion.DepartureSprite : motion.ArrivalSprite;
                }
                else if (motion.Kind == MotionKind.Capture)
                {
                    float launch = 1 - (1 - t) * (1 - t);
                    rect.anchoredPosition = Vector2.Scale(motion.From + motion.Drift * launch - Vector2.up * (t * t * .8f), CellSize);
                    float scale = Mathf.Lerp(1, .05f, eased) + Mathf.Sin(t * Mathf.PI) * .65f;
                    rect.localScale = motion.Scale * scale;
                    rect.localRotation = Quaternion.Euler(0, 0, motion.Rotation + motion.Tilt * launch);
                    motion.Visual.color = new Color(1, 1, 1, 1 - eased);
                    float kick = elapsed / .2f;
                    if (kick >= 0 && kick < 1)
                        shake += new Vector2(Mathf.Sin(kick * Mathf.PI * 6), Mathf.Sin(kick * Mathf.PI * 9)) * ((1 - kick) * .085f);
                }
                else if (motion.Kind == MotionKind.Trail)
                {
                    SampleMove(motion.Leader, t, out Vector2 offset, out Vector3 scale, out float rotation);
                    rect.anchoredPosition = Vector2.Scale(offset, CellSize);
                    rect.localScale = scale; rect.localRotation = Quaternion.Euler(0, 0, rotation);
                    Color color = motion.Tint; color.a = elapsed < 0 ? 0 : motion.Opacity * Mathf.Sin(t * Mathf.PI);
                    motion.Visual.color = color;
                }
                else if (motion.Kind == MotionKind.Shadow)
                {
                    float travel = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(AnticipationFraction, ImpactFraction, t));
                    float height = Mathf.Sin(travel * Mathf.PI);
                    rect.anchoredPosition = Vector2.Scale(motion.Leader.From * (1 - travel) - Vector2.up * .32f, CellSize);
                    rect.localScale = new Vector3(2.8f, .85f, 1) * (1 - height * .35f);
                    motion.Visual.color = new Color(0, 0, 0, (1 - height * .5f) * .35f);
                }
                else if (motion.Kind == MotionKind.Spark)
                {
                    rect.anchoredPosition = Vector2.Scale(motion.Drift * (1 - (1 - t) * (1 - t)) - Vector2.up * (t * t * .5f), CellSize);
                    rect.localScale = new Vector3(.075f, .22f, 1) * (1 - t);
                    rect.localRotation = Quaternion.Euler(0, 0, motion.Rotation + 90 * t);
                    Color color = motion.Tint; color.a = elapsed < 0 ? 0 : (1 - t) * (1 - t);
                    motion.Visual.color = color;
                }
                else
                {
                    rect.localScale = Vector3.one * Mathf.Lerp(.3f, motion.Radius, 1 - (1 - t) * (1 - t));
                    Color color = motion.Tint; color.a = elapsed < 0 ? 0 : motion.Opacity * (1 - eased);
                    motion.Visual.color = color;
                }
                if (t < 1) continue;
                FinishMotion(motion); motions.RemoveAt(i);
            }
            grid.anchoredPosition = gridRestPosition + Vector2.Scale(Vector2.ClampMagnitude(shake, .12f), CellSize);
        }

        private void FinishMotion(Motion motion)
        {
            if (motion.Visual == null) return;
            if (motion.Kind != MotionKind.Move)
            {
                motion.Visual.gameObject.SetActive(false); Destroy(motion.Visual.gameObject); return;
            }
            RectTransform rect = motion.Visual.rectTransform;
            rect.anchoredPosition = Vector2.zero; rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
            motion.Visual.color = Color.white; ((Image)motion.Visual).sprite = motion.ArrivalSprite;
        }

        public void CancelEffects()
        {
            ClearCheckEffect();
            foreach (Motion motion in motions) FinishMotion(motion);
            motions.Clear(); if (grid != null) grid.anchoredPosition = gridRestPosition;
            if (input != null) input.CancelDrag();
        }
        public void CancelSelection() { selected = -1; input.CancelDrag(); Highlight(); }
        internal void Select(int square) { selected = square; Highlight(); }
        internal void ShowPiece(int square, bool visible) => pieces[square].enabled = visible && position != null && position[square] != 0 && configuration.Piece(position[square]) != null;
        public int SquareAt(Vector2 screenPosition, Camera eventCamera = null)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(grid, screenPosition, eventCamera, out Vector2 point) || !grid.rect.Contains(point)) return -1;
            int file = Mathf.FloorToInt((point.x - grid.rect.xMin) / grid.rect.width * 8);
            int rank = Mathf.FloorToInt((point.y - grid.rect.yMin) / grid.rect.height * 8);
            if (file < 0 || file > 7 || rank < 0 || rank > 7) return -1;
            return perspective == Side.White ? rank * 8 + file : (7 - rank) * 8 + 7 - file;
        }
        private void OnDisable() { CancelEffects(); checkedSquare = -1; }
    }

}
