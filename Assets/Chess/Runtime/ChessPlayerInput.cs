using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StockFishChess.Chess
{
    public sealed class ChessPlayerInput : MonoBehaviour
    {
        private ChessBoardView board;
        private ChessConfiguration configuration;
        private int pointer = int.MinValue, pressed = -1;
        private bool pressedSelected, dragging;
        private Image ghost;
        [SerializeField] private Image ghostTemplate;
        public Func<bool> CanInteract;
        public Action<int, int> MoveRequested;
        internal void Initialize(ChessBoardView view, ChessConfiguration config) { board = view; configuration = config; }
#if UNITY_EDITOR
        internal void SetSceneTemplate(Image template) { ghostTemplate = template; }
#endif

        internal void Press(int square, PointerEventData data)
        {
            if (CanInteract?.Invoke() != true || pointer != int.MinValue || data.button != PointerEventData.InputButton.Left) return;
            pointer = data.pointerId; pressed = square; pressedSelected = board.SelectedSquare == square;
            if (board.Position[square] != 0 && ChessMath.Color(board.Position[square]) == board.Perspective) board.Select(square);
        }
        internal void Release(PointerEventData data)
        {
            if (data.pointerId != pointer || dragging) return;
            int square = board.SquareAt(data.position, data.pressEventCamera);
            if (CanInteract?.Invoke() == true && square == pressed)
            {
                if (board.SelectedSquare == square) { if (pressedSelected) board.Select(-1); }
                else if (board.SelectedSquare >= 0) Request(square);
            }
            pointer = int.MinValue; pressed = -1;
        }
        internal void BeginDrag(PointerEventData data)
        {
            if (data.pointerId != pointer || CanInteract?.Invoke() != true || pressed < 0 || board.Position[pressed] == 0 || ChessMath.Color(board.Position[pressed]) != board.Perspective) return;
            board.Select(pressed); dragging = true;
            ghost = Instantiate(ghostTemplate, board.Grid); ghost.name = "Dragged piece"; ghost.gameObject.SetActive(true); ghost.sprite = configuration.Piece(board.Position[pressed]);
            ghost.rectTransform.sizeDelta = Vector2.one * board.Grid.rect.width / 8; board.ShowPiece(pressed, false);
            Drag(data);
        }
        internal void Drag(PointerEventData data)
        {
            if (!dragging || data.pointerId != pointer || ghost == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(board.Grid, data.position, data.pressEventCamera, out Vector2 point);
            ghost.rectTransform.anchoredPosition = point;
        }
        internal void EndDrag(PointerEventData data)
        {
            if (!dragging || data.pointerId != pointer) return;
            int square = board.SquareAt(data.position, data.pressEventCamera);
            CancelDrag(); if (CanInteract?.Invoke() == true && square >= 0 && square != board.SelectedSquare) Request(square);
        }
        private void Request(int square)
        {
            if (square < 0 || board.SelectedSquare < 0) return;
            int from = board.SelectedSquare;
            MoveRequested?.Invoke(from, square); board.Select(-1);
        }
        internal void CancelDrag()
        {
            if (ghost != null) Destroy(ghost.gameObject); ghost = null;
            if (pressed >= 0 && board != null && board.Position != null) board.ShowPiece(pressed, true);
            dragging = false; pressed = -1; pointer = int.MinValue;
        }
        private void OnDisable() { CancelDrag(); }
    }

}
