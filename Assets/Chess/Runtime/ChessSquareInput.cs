using UnityEngine;
using UnityEngine.EventSystems;

namespace StockFishChess.Chess
{
    public sealed class ChessSquareInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public ChessPlayerInput Input;
        public int Square;
        public void OnPointerDown(PointerEventData data) => Input.Press(Square, data);
        public void OnPointerUp(PointerEventData data) => Input.Release(data);
        public void OnBeginDrag(PointerEventData data) => Input.BeginDrag(data);
        public void OnDrag(PointerEventData data) => Input.Drag(data);
        public void OnEndDrag(PointerEventData data) => Input.EndDrag(data);
    }
}
