using UnityEngine;
using UnityEngine.EventSystems;

namespace RadioArchipelago.UI
{
    // Both the portrait strip and podium delegate to the same carousel.
    // Child Buttons still receive a regular click when there was no drag.
    [DisallowMultipleComponent]
    public sealed class HomeCourierSwipe : MonoBehaviour, IInitializePotentialDragHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler, ICancelHandler
    {
        private RadioMenuPresenter menu;
        private int pointer;
        private bool active;

        internal void Bind(RadioMenuPresenter presenter) => menu=presenter;

        public void OnInitializePotentialDrag(PointerEventData data)
        {
            data.useDragThreshold=true;
        }

        public void OnBeginDrag(PointerEventData data)
        {
            data.eligibleForClick=false;
            if (active || !menu || data.button!=PointerEventData.InputButton.Left) return;
            var delta=data.position-data.pressPosition;
            if (Mathf.Abs(delta.x)<=Mathf.Abs(delta.y)) return;
            active=menu.BeginCourierSwipe(this);
            pointer=data.pointerId;
        }

        public void OnDrag(PointerEventData data)
        {
            if (!active || pointer!=data.pointerId) return;
            data.eligibleForClick=false;
            menu.DragCouriers(this,data.position.x-data.pressPosition.x);
        }

        public void OnEndDrag(PointerEventData data)
        {
            if (!active || pointer!=data.pointerId) return;
            data.eligibleForClick=false;
            active=false;
            menu.EndCourierSwipe(this,data.position.x-data.pressPosition.x);
        }

        private void Cancel()
        {
            active=false;
            if (menu) menu.CancelCourierSwipe(this);
        }

        public void OnCancel(BaseEventData data) => Cancel();
        private void OnApplicationFocus(bool focused) { if(!focused) Cancel(); }
        private void OnApplicationPause(bool paused) { if(paused) Cancel(); }
        private void OnDisable() => Cancel();
    }
}
