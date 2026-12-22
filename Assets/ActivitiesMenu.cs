using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Small menu beside the settings panel for games and tools.
public class ActivitiesMenu : MonoBehaviour
{
    [SerializeField] SettingsUI      _settings;
    [SerializeField] Button          _checkersButton;
    [SerializeField] Button          _calculatorButton;
    [SerializeField] Button          _closeButton;
    [SerializeField] CalculatorPopup _calculator;
    [SerializeField] CheckersPopup   _checkers;

    public static bool IsOpen { get; private set; }

    bool _wired;

    public void Show()
    {
        Wire();
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        IsOpen = true;
        if (_settings) PopupPlacement.PlaceBeside((RectTransform)transform, _settings.PanelRect);
    }

    public void Hide()
    {
        IsOpen = false;
        gameObject.SetActive(false);
    }

    void Wire()
    {
        if (_wired) return;
        _wired = true;
        _closeButton?.onClick.AddListener(Hide);
        _calculatorButton?.onClick.AddListener(OpenCalculator);
        _checkersButton?.onClick.AddListener(OpenCheckers);
        PopupPlacement.AddBackdrop(transform, Hide);
    }

    void OpenCalculator()
    {
        Vector2 at = ((RectTransform)transform).anchoredPosition;
        Hide();
        if (_settings) _settings.ClosePanel();
        if (_calculator) _calculator.Show(at);
    }

    void OpenCheckers()
    {
        Vector2 at = ((RectTransform)transform).anchoredPosition;
        Hide();
        if (_settings) _settings.ClosePanel();
        if (_checkers) _checkers.Show(at);
    }

    // Run from Mel-Low > Bake Doodle UI; the result is saved in the scene.
    public void ApplyDoodleStyle()
    {
        DoodleStyle.Clear(transform);
        DoodleStyle.Card((RectTransform)transform);
        DoodleStyle.StyleTitle(transform.Find("Title"));
        DoodleStyle.Squiggle(transform.Find("Divider"), 120f, 0.9f);
        DoodleStyle.StyleButton(_checkersButton,   DoodleTheme.Button, 14f);
        DoodleStyle.StyleButton(_calculatorButton, DoodleTheme.Button, 14f);
        DoodleStyle.StyleButton(_closeButton,      DoodleTheme.Alert,  13f);
        DoodleStyle.BoldAll(transform);
    }
}

// Shared placement for popups that open beside the settings panel.
public static class PopupPlacement
{
    // Both rects are expected to be centre-anchored children of the same canvas.
    public static void PlaceBeside(RectTransform box, RectTransform panel, float gap = 16f)
    {
        if (!box || !panel) return;
        float halfW = Screen.width  * 0.5f;
        float halfH = Screen.height * 0.5f;
        Vector2 p   = panel.anchoredPosition;
        float pw    = panel.sizeDelta.x;
        float w     = box.sizeDelta.x;
        float h     = box.sizeDelta.y;

        float right = p.x + pw * 0.5f;
        float left  = p.x - pw * 0.5f;
        float x = (halfW - right) >= (left + halfW) ? right + w * 0.5f + gap : left - w * 0.5f - gap;
        x = Mathf.Clamp(x, -halfW + w * 0.5f + 10f, halfW - w * 0.5f - 10f);
        float y = Mathf.Clamp(p.y, -halfH + h * 0.5f + 10f, halfH - h * 0.5f - 10f);
        box.anchoredPosition = new Vector2(x, y);
    }

    // Invisible full-screen catcher behind the popup: clicking outside closes it.
    public static GameObject AddBackdrop(Transform popup, UnityAction onClick)
    {
        var go = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(popup, false);
        go.transform.SetAsFirstSibling();
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(-4000f, -4000f);
        rt.offsetMax = new Vector2( 4000f,  4000f);
        go.GetComponent<Image>().color = Color.clear;
        go.GetComponent<Button>().onClick.AddListener(onClick);
        return go;
    }
}
