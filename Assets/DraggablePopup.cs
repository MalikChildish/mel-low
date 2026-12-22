using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Lets a centre-anchored popup be dragged by its card. Drags that start on a
// button (or inside one of noDragAreas) are ignored so they don't move it by accident.
public class DraggablePopup : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Tooltip("Regions that handle their own clicks, e.g. a game board.")]
    public RectTransform[] noDragAreas;

    // True while any popup is being dragged (keeps the overlay from going click-through).
    public static bool IsDragging { get; private set; }

    public bool    Moved   { get; private set; }
    public Vector2 LastPos { get; private set; }

    bool _dragging;

    RectTransform Rect => (RectTransform)transform;

    // Shows the popup at `fallback`, or where the user last dragged it this session.
    public void Place(Vector2 fallback) => Rect.anchoredPosition = Clamp(Moved ? LastPos : fallback);

    public void OnBeginDrag(PointerEventData e)
    {
        var hit = e.pointerPressRaycast.gameObject;
        _dragging = !(hit && hit.GetComponentInParent<Selectable>()) && !InNoDragArea(e);
        IsDragging = _dragging;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!_dragging) return;
        Rect.anchoredPosition = Clamp(Rect.anchoredPosition + e.delta / Scale());
        LastPos = Rect.anchoredPosition;
        Moved   = true;
    }

    public void OnEndDrag(PointerEventData e) => StopDrag();

    void OnDisable() => StopDrag();

    void StopDrag()
    {
        if (_dragging) IsDragging = false;
        _dragging = false;
    }

    bool InNoDragArea(PointerEventData e)
    {
        if (noDragAreas == null) return false;
        foreach (var r in noDragAreas)
            if (r && RectTransformUtility.RectangleContainsScreenPoint(r, e.pressPosition, e.pressEventCamera))
                return true;
        return false;
    }

    float Scale()
    {
        var canvas = GetComponentInParent<Canvas>();
        return canvas ? canvas.scaleFactor : 1f;
    }

    // Keeps the whole popup on screen.
    Vector2 Clamp(Vector2 p)
    {
        float s     = Scale();
        float halfW = Screen.width  * 0.5f / s - Rect.sizeDelta.x * 0.5f - 10f;
        float halfH = Screen.height * 0.5f / s - Rect.sizeDelta.y * 0.5f - 10f;
        return new Vector2(Mathf.Clamp(p.x, -halfW, halfW), Mathf.Clamp(p.y, -halfH, halfH));
    }
}
