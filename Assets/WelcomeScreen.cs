using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// First-launch card: intro text and a name box.
public class WelcomeScreen : MonoBehaviour
{
    const string NameKey = "listenerName";
    const string DoneKey = "welcomeDone";

    // ── Listener name ─────────────────────────────────────────────────────────

    public static string ListenerName => PlayerPrefs.GetString(NameKey, "").Trim();
    public static bool   HasName      => ListenerName.Length > 0;

    public static void SetListenerName(string name)
    {
        PlayerPrefs.SetString(NameKey, (name ?? "").Trim());
        PlayerPrefs.Save();
    }

    public static bool IsOpen { get; private set; }

    public static event Action<string> Finished;

    // ── Inspector ─────────────────────────────────────────────────────────────

    [Header("Text")]
    public string title       = "hey, I'm Mel-Low";
    [TextArea(3, 6)]
    public string description =
        "I hang out on your screen and listen to whatever you're playing. " +
        "I'll bob along, react to the vibe, and tell you what I think.\n\n" +
        "Drag me anywhere you like. Everything stays on your computer.";
    public string nameQuestion = "what should I call you?";
    public string placeholder  = "your name";
    public string buttonLabel  = "let's vibe";

    [Header("Look")]
    public Color cardColor   = DoodleTheme.Card;
    public Color titleColor  = DoodleTheme.Title;
    public Color textColor   = DoodleTheme.Text;
    public Color fieldColor  = DoodleTheme.Field;
    public Color buttonColor = DoodleTheme.Button;
    public Color inkColor    = DoodleTheme.Ink;
    [Range(300f, 900f)] public float width = 520f;
    [Range(1, 24)]      public int   maxNameLength = 16;

    const int Pad = 12;

    CanvasGroup    _group;
    TMP_InputField _input;
    bool           _closing;

    void Awake()
    {
        IsOpen = PlayerPrefs.GetInt(DoneKey, 0) == 0;
        if (!IsOpen) enabled = false;
    }

    void Start()
    {
        if (!IsOpen) return;
        Build();
        StartCoroutine(Fade(0f, 1f, 0.4f, null));
        _input.ActivateInputField();
    }

    void OnDestroy() => IsOpen = false;

    // Forgets the name and shows the card again.
    public void Restart()
    {
        SetListenerName("");
        PlayerPrefs.DeleteKey(DoneKey);
        PlayerPrefs.Save();
        if (IsOpen && _group) return;

        IsOpen   = true;
        enabled  = true;
        _closing = false;
        _doodles.Clear();
        Build();
        StartCoroutine(Fade(0f, 1f, 0.4f, null));
        _input.ActivateInputField();
    }

    [ContextMenu("Show welcome again on next launch")]
    void ResetWelcome()
    {
        PlayerPrefs.DeleteKey(DoneKey);
        PlayerPrefs.Save();
    }

    // ── Submit ────────────────────────────────────────────────────────────────

    void Submit()
    {
        if (_closing) return;
        _closing = true;

        string name = _input ? _input.text.Trim() : "";
        SetListenerName(name);
        PlayerPrefs.SetInt(DoneKey, 1);
        PlayerPrefs.Save();

        StartCoroutine(Fade(1f, 0f, 0.3f, () =>
        {
            IsOpen = false;
            Destroy(_group.gameObject);
            Finished?.Invoke(name);
        }));
    }

    IEnumerator Fade(float from, float to, float duration, Action done)
    {
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            _group.alpha = Mathf.Lerp(from, to, k);
            _group.transform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, to > from ? k : 1f - k);
            yield return null;
        }
        _group.alpha = to;
        _group.transform.localScale = Vector3.one;
        done?.Invoke();
    }

    // ── UI construction ───────────────────────────────────────────────────────

    struct DoodleJob { public Image img; public RectTransform rect; public float radius, stroke; public Color fill; }
    readonly System.Collections.Generic.List<DoodleJob> _doodles = new System.Collections.Generic.List<DoodleJob>();

    void Build()
    {
        var card = NewUI("WelcomeCard", transform);
        card.SetAsLastSibling();
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(width, 0f);
        _group = card.gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;

        AddDoodle(card, 26f, 11f, cardColor, false);

        var layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(40, 40, 34, 36);
        layout.spacing = 14f;
        layout.childAlignment        = TextAnchor.UpperCenter;
        layout.childControlWidth     = true;
        layout.childControlHeight    = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var titleText = AddText(card, title, 34, titleColor, FontStyles.Bold, TextAlignmentOptions.Center);
        var mat = new Material(titleText.fontSharedMaterial);
        mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
        mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
        mat.SetColor(ShaderUtilities.ID_OutlineColor, inkColor);
        mat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.15f);
        titleText.fontMaterial = mat;
        AddSquiggle(card);
        AddText(card, description, 18, textColor, FontStyles.Bold, TextAlignmentOptions.Center);
        AddSpacer(card, 4f);
        AddText(card, nameQuestion, 19, textColor, FontStyles.Bold, TextAlignmentOptions.Center);
        _input = AddInput(card);
        AddSpacer(card, 4f);
        AddButton(card);

        LayoutRebuilder.ForceRebuildLayoutImmediate(card);
        float scale = GetComponentInParent<Canvas>().scaleFactor;
        int seed = 11;
        foreach (var d in _doodles)
        {
            Vector2 size = d.rect.rect.size * scale;
            int pad = Mathf.RoundToInt(Pad * scale);
            d.img.sprite = DoodleSprite.Frame(Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y), pad,
                                              d.radius * scale, d.stroke * scale, d.fill, inkColor, seed++);
        }
    }

    Image AddDoodle(RectTransform target, float radius, float stroke, Color fill, bool raycast)
    {
        var rt = NewUI("Doodle", target);
        rt.SetAsFirstSibling();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(-Pad, -Pad); rt.offsetMax = new Vector2(Pad, Pad);
        rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = raycast;
        _doodles.Add(new DoodleJob { img = img, rect = target, radius = radius, stroke = stroke, fill = fill });
        return img;
    }

    void AddSquiggle(RectTransform parent)
    {
        var holder = NewUI("Squiggle", parent);
        var le = holder.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 12f;

        var rt = NewUI("Line", holder);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(190f, 12f);
        rt.anchoredPosition = new Vector2(0f, 6f);
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        img.sprite = DoodleSprite.Squiggle(190, 12, 3.2f, inkColor, 5);
    }

    static RectTransform NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    TextMeshProUGUI AddText(RectTransform parent, string text, float size, Color color,
                            FontStyles style, TextAlignmentOptions align)
    {
        var rt  = NewUI("Text", parent);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text      = text;
        tmp.fontSize  = size;
        tmp.color     = color;
        tmp.fontStyle = style;
        DoodleStyle.Thicken(tmp);
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        return tmp;
    }

    static void AddSpacer(RectTransform parent, float height)
    {
        var rt = NewUI("Spacer", parent);
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
    }

    TMP_InputField AddInput(RectTransform parent)
    {
        var rt = NewUI("NameField", parent);
        rt.gameObject.SetActive(false);
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;

        var bg = AddDoodle(rt, 16f, 5.5f, fieldColor, true);

        var area = NewUI("Text Area", rt);
        area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(18f, 6f); area.offsetMax = new Vector2(-18f, -6f);
        area.gameObject.AddComponent<RectMask2D>();

        var ph = NewUI("Placeholder", area).gameObject.AddComponent<TextMeshProUGUI>();
        var tx = NewUI("Text",        area).gameObject.AddComponent<TextMeshProUGUI>();
        foreach (var t in new[] { ph, tx })
        {
            var r = t.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            t.fontSize  = 20f;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }
        ph.text      = placeholder;
        ph.color     = new Color(textColor.r, textColor.g, textColor.b, 0.4f);
        DoodleStyle.Thicken(ph);
        DoodleStyle.Thicken(tx);
        ph.fontStyle |= FontStyles.Italic;
        tx.color     = textColor;

        var input = rt.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic  = bg;
        input.textViewport   = area;
        input.textComponent  = tx;
        input.placeholder    = ph;
        input.characterLimit = maxNameLength;
        input.lineType       = TMP_InputField.LineType.SingleLine;
        input.caretColor     = titleColor;
        input.caretWidth     = 2;
        input.customCaretColor = true;
        input.selectionColor = new Color(titleColor.r, titleColor.g, titleColor.b, 0.35f);
        input.onSubmit.AddListener(_ => Submit());

        rt.gameObject.SetActive(true);
        return input;
    }

    void AddButton(RectTransform parent)
    {
        var rt = NewUI("Button", parent);
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;

        var img = AddDoodle(rt, 25f, 6.5f, buttonColor, true);

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.highlightedColor = new Color(1f, 0.92f, 0.8f, 1f);
        colors.pressedColor     = new Color(0.85f, 0.8f, 0.75f, 1f);
        colors.selectedColor    = Color.white;
        btn.colors = colors;
        btn.onClick.AddListener(Submit);

        var label = NewUI("Label", rt).gameObject.AddComponent<TextMeshProUGUI>();
        var lr = label.rectTransform;
        lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
        lr.offsetMin = lr.offsetMax = Vector2.zero;
        label.text      = buttonLabel;
        label.fontSize  = 22f;
        DoodleStyle.Thicken(label);
        label.color     = inkColor;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
    }
}
