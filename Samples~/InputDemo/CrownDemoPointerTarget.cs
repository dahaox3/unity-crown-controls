using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UnityCrown.Samples
{
    public sealed class CrownDemoPointerTarget : MonoBehaviour, IPointerClickHandler, IBeginDragHandler,
        IDragHandler, IEndDragHandler, IScrollHandler
    {
        internal Action<string> Report;

        public void OnPointerClick(PointerEventData e) { Report?.Invoke(e.button + " click at " + e.position); }
        public void OnBeginDrag(PointerEventData e) { Report?.Invoke(e.button + " drag began"); }
        public void OnDrag(PointerEventData e) { }
        public void OnEndDrag(PointerEventData e) { Report?.Invoke(e.button + " drag ended"); }
        public void OnScroll(PointerEventData e) { Report?.Invoke("uGUI scroll " + e.scrollDelta); }
    }
}
