using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Basic four-function calculator. Keys are buttons named "Key <id>"; Mel-Low chimes in now and then.
public class CalculatorPopup : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] TMP_Text     _display;
    [SerializeField] TMP_Text     _history;
    [SerializeField] Button       _closeButton;
    [SerializeField] AvatarSpeech _speech;

    public static bool IsOpen { get; private set; }

    const int MaxDigits = 12;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    string _entry   = "0";
    string _past    = "";
    double _acc;
    char   _op;
    bool   _fresh   = true;
    bool   _error;
    bool   _wired;

    public void Show(Vector2 position)
    {
        Wire();
        // Once dragged somewhere, it reopens there for the rest of the session.
        ((RectTransform)transform).anchoredPosition = _moved ? Clamp(_lastPos) : position;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        IsOpen = true;
        if (_speech) _speech.TriggerCalculatorOpen();
        Refresh();
    }

    public void Hide()
    {
        IsOpen = false;
        gameObject.SetActive(false);
    }

    void OnDisable()
    {
        IsOpen = false;
        _dragging = IsDragging = false;
        if (_kb != null) _kb.onTextInput -= OnChar;
        _kb = null;
    }

    void Wire()
    {
        if (_wired) return;
        _wired = true;
        if (_closeButton) _closeButton.onClick.AddListener(Hide);
        foreach (var b in GetComponentsInChildren<Button>(true))
        {
            if (!b.name.StartsWith("Key ")) continue;
            string key = b.name.Substring(4);
            // Deselect after a click so Enter/Space don't re-fire the last clicked key.
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() =>
            {
                Press(key);
                if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            });
        }
    }

    // ── Keyboard (only while the app has focus) ───────────────────────────────
    // Typed characters, not physical keys, so symbols follow the user's layout.
    // Conventions match the Windows calculator: Esc/Delete clear, Backspace deletes, F9 flips sign.

    Keyboard _kb;

    void OnEnable()
    {
        _kb = Keyboard.current;
        if (_kb != null) _kb.onTextInput += OnChar;
    }

    void OnChar(char c)
    {
        switch (c)
        {
            case '+':                       Press("+");   break;
            case '-':                       Press("-");   break;
            case '*': case 'x': case 'X':   Press("x");   break;
            case '/':                       Press("/");   break;
            case '.': case ',':             Press(".");   break;
            case '%':                       Press("%");   break;
            case '=':                       Press("=");   break;
            case 'c': case 'C':             Press("C");   break;
            default:
                if (c >= '0' && c <= '9') Press(c.ToString());
                break;
        }
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Press("=");
        if (kb.backspaceKey.wasPressedThisFrame)                                      Press("DEL");
        if (kb.escapeKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame)     Press("C");
        if (kb.f9Key.wasPressedThisFrame)                                             Press("+/-");
    }

    // ── Dragging (grab the card anywhere except on a key) ────────────────────

    public static bool IsDragging { get; private set; }
    bool    _dragging;
    bool    _moved;
    Vector2 _lastPos;

    public void OnBeginDrag(PointerEventData e)
    {
        var hit = e.pointerPressRaycast.gameObject;
        _dragging  = !(hit && hit.GetComponentInParent<Button>());
        IsDragging = _dragging;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!_dragging) return;
        var rt     = (RectTransform)transform;
        var canvas = GetComponentInParent<Canvas>();
        float scale = canvas ? canvas.scaleFactor : 1f;
        rt.anchoredPosition = Clamp(rt.anchoredPosition + e.delta / scale);
        _lastPos = rt.anchoredPosition;
        _moved   = true;
    }

    public void OnEndDrag(PointerEventData e)
    {
        _dragging  = false;
        IsDragging = false;
    }

    Vector2 Clamp(Vector2 p)
    {
        var rt = (RectTransform)transform;
        var canvas = GetComponentInParent<Canvas>();
        float scale = canvas ? canvas.scaleFactor : 1f;
        float halfW = Screen.width  * 0.5f / scale - rt.sizeDelta.x * 0.5f - 10f;
        float halfH = Screen.height * 0.5f / scale - rt.sizeDelta.y * 0.5f - 10f;
        return new Vector2(Mathf.Clamp(p.x, -halfW, halfW), Mathf.Clamp(p.y, -halfH, halfH));
    }

    // ── Logic ─────────────────────────────────────────────────────────────────

    public void Press(string key)
    {
        if (_error && key != "C") ClearAll();

        switch (key)
        {
            case "C":   ClearAll();   break;
            case "DEL": Backspace();  break;
            case "+/-": Negate();     break;
            case "%":   Percent();    break;
            case ".":   Dot();        break;
            case "=":   Equals();     break;
            case "+": case "-": case "x": case "/": Operator(key[0]); break;
            default:    Digit(key);   break;
        }
        Refresh();
    }

    double Value => double.Parse(_entry, Inv);

    void ClearAll()
    {
        _entry = "0"; _past = ""; _acc = 0; _op = '\0'; _fresh = true; _error = false;
    }

    void Digit(string d)
    {
        if (_fresh)            { _entry = d; _fresh = false; }
        else if (_entry == "0")  _entry = d;
        else if (DigitCount(_entry) < MaxDigits) _entry += d;
    }

    void Dot()
    {
        if (_fresh)                     { _entry = "0."; _fresh = false; }
        else if (!_entry.Contains("."))   _entry += ".";
    }

    void Backspace()
    {
        if (_fresh) return;
        _entry = _entry.Substring(0, _entry.Length - 1);
        if (_entry.Length == 0 || _entry == "-") _entry = "0";
    }

    void Negate()
    {
        if (_entry == "0") return;
        _entry = _entry.StartsWith("-") ? _entry.Substring(1) : "-" + _entry;
    }

    void Percent()
    {
        double v = Value;
        v = _op == '+' || _op == '-' ? _acc * v / 100.0 : v / 100.0;
        _entry = Format(v);
        _fresh = true;
    }

    void Operator(char op)
    {
        if (_op != '\0' && !_fresh) { if (!Compute()) return; }
        else if (_op == '\0')        _acc = Value;
        _op    = op;
        _fresh = true;
        _past  = $"{Format(_acc)} {Symbol(op)}";
    }

    void Equals()
    {
        if (_op == '\0')
        {
            if (_speech) _speech.TriggerCalculatorResult(Value);
            return;
        }
        string expr = $"{Format(_acc)} {Symbol(_op)} {Format(Value)} =";
        if (!Compute()) return;
        _past  = expr;
        _op    = '\0';
        _fresh = true;
        if (_speech) _speech.TriggerCalculatorResult(_acc);
    }

    bool Compute()
    {
        double b = Value;
        double r;
        switch (_op)
        {
            case '+': r = _acc + b; break;
            case '-': r = _acc - b; break;
            case 'x': r = _acc * b; break;
            case '/':
                if (b == 0) { ShowError(); return false; }
                r = _acc / b;
                break;
            default:  r = b; break;
        }
        if (double.IsNaN(r) || double.IsInfinity(r)) { ShowError(); return false; }
        _acc   = r;
        _entry = Format(r);
        return true;
    }

    void ShowError()
    {
        _error = true;
        _entry = "nope";
        _past  = "";
        _op    = '\0';
        _fresh = true;
        if (_speech) _speech.TriggerCalculatorDivideByZero();
    }

    // ── Display ───────────────────────────────────────────────────────────────

    void Refresh()
    {
        if (_display) _display.text = _entry;
        if (_history) _history.text = _past;
    }

    static string Format(double v)
    {
        double a = Math.Abs(v);
        if (a >= 1e12 || (a > 0 && a < 1e-9)) return v.ToString("0.#####E+0", Inv);
        int whole    = a < 1 ? 1 : (int)Math.Floor(Math.Log10(a)) + 1;
        int decimals = Mathf.Clamp(MaxDigits - whole, 0, 10);
        return Math.Round(v, decimals).ToString("0.##########", Inv);
    }

    static int DigitCount(string s)
    {
        int n = 0;
        foreach (char c in s) if (char.IsDigit(c)) n++;
        return n;
    }

    static string Symbol(char op) => op == 'x' ? "×" : op == '/' ? "÷" : op.ToString();

    // ── Doodle style (run from Mel-Low > Bake Doodle UI) ─────────────────────

    public void ApplyDoodleStyle()
    {
        DoodleStyle.Clear(transform);
        DoodleStyle.Card((RectTransform)transform);
        DoodleStyle.StyleTitle(transform.Find("Title"));
        DoodleStyle.StyleButton(_closeButton, DoodleTheme.Alert, 13f);

        var screen = transform.Find("Screen") as RectTransform;
        if (screen) DoodleStyle.Frame(screen, 10f, 3.5f, DoodleTheme.Field);
        if (_display) { _display.color = DoodleTheme.Ink; DoodleStyle.Thicken(_display); }
        if (_history) { _history.color = new Color(DoodleTheme.Text.r, DoodleTheme.Text.g, DoodleTheme.Text.b, 0.6f); DoodleStyle.Thicken(_history); }

        foreach (var b in GetComponentsInChildren<Button>(true))
        {
            if (!b.name.StartsWith("Key ")) continue;
            string k = b.name.Substring(4);
            Color fill = k == "C" ? DoodleTheme.Alert
                       : k.Length == 1 && char.IsDigit(k[0]) || k == "." ? DoodleTheme.Field
                       : DoodleTheme.Button;
            DoodleStyle.StyleButton(b, fill, 10f);
        }
        DoodleStyle.BoldAll(transform);
    }
}
