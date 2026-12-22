using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Shared colours for the hand-drawn UI.
public static class DoodleTheme
{
    public static readonly Color Card   = new Color32(0xFF, 0xE7, 0xA0, 0xFF);
    public static readonly Color Title  = new Color32(0xFF, 0x8A, 0x00, 0xFF);
    public static readonly Color Text   = new Color32(0x3A, 0x26, 0x14, 0xFF);
    public static readonly Color Value  = new Color32(0xD9, 0x5F, 0x00, 0xFF);
    public static readonly Color Field  = new Color32(0xFF, 0xF7, 0xE3, 0xFF);
    public static readonly Color Button = new Color32(0xFF, 0x9A, 0x1F, 0xFF);
    public static readonly Color Alert  = new Color32(0xFF, 0x6A, 0x3D, 0xFF);
    public static readonly Color Ink    = new Color32(0x14, 0x10, 0x0C, 0xFF);
}

// Hand-drawn style frames, generated at the exact size they're shown at.
public static class DoodleSprite
{
    // Set by the editor bake step to save generated sprites as assets.
    public static System.Func<Texture2D, Sprite> Baker;

    // Adds a doodle frame as a child of target, spilling `pad` past its edges.
    public static Image AddFrame(RectTransform target, int pad, float radius, float stroke,
                                 Color fill, int seed, bool raycast, bool behind = true)
    {
        var go = new GameObject("Doodle", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(target, false);
        if (behind) rt.SetAsFirstSibling(); else rt.SetAsLastSibling();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(-pad, -pad); rt.offsetMax = new Vector2(pad, pad);
        go.AddComponent<LayoutElement>().ignoreLayout = true;

        var canvas = target.GetComponentInParent<Canvas>();
        float sf   = canvas && Baker == null ? canvas.scaleFactor : 1f;
        Vector2 size = target.rect.size * sf;

        var img = go.AddComponent<Image>();
        img.raycastTarget = raycast;
        img.sprite = Frame(Mathf.Max(4, Mathf.RoundToInt(size.x)), Mathf.Max(4, Mathf.RoundToInt(size.y)),
                           Mathf.RoundToInt(pad * sf), radius * sf, stroke * sf, fill, DoodleTheme.Ink, seed);
        return img;
    }

    // Wobbly rounded box with a crayon outline and a loose second stroke.
    // The sprite is larger than w x h by `pad` on each side so the strokes can spill out.
    public static Sprite Frame(int w, int h, int pad, float radius, float stroke,
                               Color fill, Color ink, int seed)
    {
        int tw = w + pad * 2, th = h + pad * 2;
        var px = new Color[tw * th];

        var rng = new System.Random(seed);
        float P() => (float)rng.NextDouble() * Mathf.PI * 2f;
        float p1 = P(), p2 = P(), p3 = P(), p4 = P(), q1 = P(), q2 = P(), q3 = P();

        float cx = tw * 0.5f, cy = th * 0.5f;
        float hw = w * 0.5f, hh = h * 0.5f;
        float r  = Mathf.Min(radius, Mathf.Min(hw, hh));
        float wobble = Mathf.Clamp(stroke * 0.45f, 1f, 3.5f);
        float loose  = pad * 0.6f;
        float lineW  = Mathf.Max(1.3f, stroke * 0.2f);

        for (int y = 0; y < th; y++)
        for (int x = 0; x < tw; x++)
        {
            float lx = x + 0.5f - cx, ly = y + 0.5f - cy;
            float a  = Mathf.Atan2(ly / hh, lx / hw);
            float sd = RoundRect(lx, ly, hw, hh, r);

            float d1   = sd + wobble * (Mathf.Sin(3f * a + p1) * 0.5f + Mathf.Sin(7f * a + p2) * 0.3f
                                       + Mathf.Sin(13f * a + p3) * 0.2f);
            float half = stroke * 0.5f * (1f + 0.18f * Mathf.Sin(5f * a + p4));

            float fillA = Mathf.Clamp01(0.5f - d1);
            float g     = Hash(x, y, seed);

            float edge  = Mathf.Clamp01((half - Mathf.Abs(d1)) / 1.2f);
            float core  = 1f - Mathf.Abs(d1) / Mathf.Max(half, 0.01f);
            float inkA  = edge * (g < 0.55f + 0.45f * core ? 1f : 0.3f);
            if (Mathf.Abs(d1) < half + 2.5f && g < 0.12f) inkA = Mathf.Max(inkA, 0.75f);

            float d2 = sd - loose * 0.35f + loose * (Mathf.Sin(4f * a + q1) * 0.55f
                                                    + Mathf.Sin(9f * a + q2) * 0.3f
                                                    + Mathf.Sin(17f * a + q3) * 0.15f);
            float lineA = Mathf.Clamp01(lineW * 0.5f - Mathf.Abs(d2) + 0.5f) * (g < 0.9f ? 1f : 0.4f);
            inkA = Mathf.Max(inkA, lineA);

            Color f = fill * (0.97f + 0.03f * Hash(x / 2, y / 2, seed + 7));
            f.a = fill.a * fillA;
            Color c = Color.Lerp(f, ink, inkA);
            c.a = Mathf.Max(f.a, inkA * ink.a);
            px[y * tw + x] = c;
        }

        return ToSprite(px, tw, th);
    }

    // A loose hand-drawn wave, for underlines.
    public static Sprite Squiggle(int w, int h, float thickness, Color ink, int seed)
    {
        var px  = new Color[w * h];
        var rng = new System.Random(seed);
        float ph = (float)rng.NextDouble() * 6.28f;
        float amp = h * 0.5f - thickness - 1f;
        float waves = w / 34f;

        for (int x = 0; x < w; x++)
        {
            float t     = (float)x / (w - 1);
            float taper = Mathf.Clamp01(Mathf.Min(t, 1f - t) * 12f);
            float cyv   = h * 0.5f + amp * Mathf.Sin(t * waves * Mathf.PI * 2f + ph);
            float half  = thickness * 0.5f * (0.6f + 0.4f * taper);
            for (int y = 0; y < h; y++)
            {
                float d = Mathf.Abs(y + 0.5f - cyv);
                float a = Mathf.Clamp01(half - d + 0.5f);
                if (a > 0f && Hash(x, y, seed) > 0.85f) a *= 0.4f;
                Color c = ink; c.a *= a;
                px[y * w + x] = c;
            }
        }
        return ToSprite(px, w, h);
    }

    static Sprite ToSprite(Color[] px, int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode   = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.SetPixels(px);
        tex.Apply();
        if (Baker != null) return Baker(tex);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    static float RoundRect(float x, float y, float hw, float hh, float r)
    {
        float qx = Mathf.Abs(x) - hw + r, qy = Mathf.Abs(y) - hh + r;
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / 4294967295f;
        }
    }
}

// Restyles existing UI pieces in the doodle look.
public static class DoodleStyle
{
    static int _seed = 40;
    public static int NextSeed() => _seed++;

    public static Image Card(RectTransform target)
    {
        var own = target.GetComponent<Image>();
        if (own) own.enabled = false;
        return DoodleSprite.AddFrame(target, 12, 24f, 9f, DoodleTheme.Card, NextSeed(), true);
    }

    // Orange title with an ink outline (legacy Text).
    public static void StyleTitle(Transform t)
    {
        var title = t ? t.GetComponent<Text>() : null;
        if (!title) return;
        title.color     = DoodleTheme.Title;
        title.fontSize  = 18;
        title.fontStyle = FontStyle.Bold;
        var outline = title.GetComponent<UnityEngine.UI.Outline>();
        if (!outline) outline = title.gameObject.AddComponent<UnityEngine.UI.Outline>();
        outline.effectColor    = DoodleTheme.Ink;
        outline.effectDistance = new Vector2(1.5f, -1.5f);
    }

    public static void Squiggle(Transform divider, float width, float alpha)
    {
        if (!divider) return;
        var own = divider.GetComponent<Image>();
        if (own) own.enabled = false;

        var rt = new GameObject("Squiggle", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(divider, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(width, 10f);
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        img.sprite = DoodleSprite.Squiggle(Mathf.RoundToInt(width), 10, 2.6f, WithAlpha(DoodleTheme.Ink, alpha), NextSeed());
    }

    // Ink outline drawn over a coloured element.
    public static Image Outline(RectTransform target, float radius, float stroke)
        => DoodleSprite.AddFrame(target, 4, radius, stroke, Color.clear, NextSeed(), false, false);

    static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    static Material _thick;

    // Set by the editor bake step to save the bold material as an asset.
    public static System.Func<Material, Material> MaterialBaker;

    public static void ResetCache() { _thick = null; _seed = 40; }

    // Removes doodle pieces made by an earlier pass, so restyling doesn't stack.
    public static void Clear(Transform root)
    {
        var old = new System.Collections.Generic.List<GameObject>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != root && (t.name == "Doodle" || t.name == "Squiggle")) old.Add(t.gameObject);
        foreach (var go in old)
        {
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }
    }

    // Bold plus slightly fatter strokes, so TMP text reads as properly bold.
    public static void Thicken(TMP_Text t)
    {
        if (!t) return;
        t.fontStyle |= FontStyles.Bold;
        if (!t.font) t.font = TMP_Settings.defaultFontAsset;
        Material baseMat = t.font ? t.font.material : null;
        if (!baseMat) return;
        if (_thick == null || _thick.mainTexture != baseMat.mainTexture)
        {
            _thick = new Material(baseMat) { name = "Doodle Thick" };
            _thick.SetFloat(ShaderUtilities.ID_FaceDilate, 0.12f);
            if (MaterialBaker != null) _thick = MaterialBaker(_thick);
        }
        t.fontSharedMaterial = _thick;
    }

    // Bolds every label under root (inactive ones too), keeping italics.
    public static void BoldAll(Transform root)
    {
        if (!root) return;
        foreach (var t in root.GetComponentsInChildren<Text>(true))
            t.fontStyle = (t.fontStyle == FontStyle.Italic || t.fontStyle == FontStyle.BoldAndItalic)
                ? FontStyle.BoldAndItalic : FontStyle.Bold;
        foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            Thicken(t);
    }

    static T Find<T>(Transform parent, string name) where T : Component
    {
        var t = parent.Find(name);
        return t ? t.GetComponent<T>() : null;
    }

    public static Image Frame(RectTransform target, float radius, float stroke, Color fill)
    {
        var own = target.GetComponent<Image>();
        if (own) own.enabled = false;
        return DoodleSprite.AddFrame(target, 5, radius, stroke, fill, NextSeed(), true);
    }

    public static void StyleButton(Button b, Color fill, float radius, bool bold = true)
    {
        if (!b) return;
        b.targetGraphic = Frame((RectTransform)b.transform, radius, 3.5f, fill);
        var c = b.colors;
        c.normalColor      = Color.white;
        c.highlightedColor = new Color(1f, 0.92f, 0.8f, 1f);
        c.pressedColor     = new Color(0.85f, 0.8f, 0.75f, 1f);
        c.selectedColor    = Color.white;
        b.colors = c;

        foreach (var t in b.GetComponentsInChildren<Text>(true))
        { t.color = DoodleTheme.Ink; t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; }
        foreach (var t in b.GetComponentsInChildren<TMP_Text>(true))
        { t.color = DoodleTheme.Ink; Thicken(t); }
    }

    public static void StyleSlider(Slider s)
    {
        var bg = s.transform.Find("Background") as RectTransform;
        if (bg)
        {
            bg.anchorMin = new Vector2(0f, 0.12f); bg.anchorMax = new Vector2(1f, 0.88f);
            Frame(bg, 6f, 2.2f, DoodleTheme.Field);
        }
        var fillArea = s.transform.Find("Fill Area") as RectTransform;
        if (fillArea) { fillArea.anchorMin = new Vector2(0f, 0.34f); fillArea.anchorMax = new Vector2(1f, 0.66f); }
        if (s.fillRect)
        {
            var fill = s.fillRect.GetComponent<Image>();
            if (fill) fill.color = DoodleTheme.Button;
        }
        if (s.handleRect)
        {
            var h = s.handleRect.GetComponent<Image>();
            const int knob = 18, pad = 2;
            float areaH = ((RectTransform)s.handleRect.parent).rect.height;
            s.handleRect.sizeDelta = new Vector2(knob, knob - areaH);
            h.sprite = DoodleSprite.Frame(knob - pad * 2, knob - pad * 2, pad, knob, 2.6f,
                                          DoodleTheme.Button, DoodleTheme.Ink, NextSeed());
            h.type  = Image.Type.Simple;
            h.color = Color.white;
            var c = s.colors;
            c.normalColor = Color.white; c.highlightedColor = new Color(1f, 0.92f, 0.8f, 1f);
            c.pressedColor = new Color(0.85f, 0.8f, 0.75f, 1f); c.selectedColor = Color.white;
            s.colors = c;
        }
    }

    public static void StyleDropdown(TMP_Dropdown d)
    {
        d.targetGraphic = Frame((RectTransform)d.transform, 12f, 3.5f, DoodleTheme.Field);
        if (d.captionText)
        {
            d.captionText.color     = DoodleTheme.Text;
            Thicken(d.captionText);
            d.captionText.enableAutoSizing = true;
            d.captionText.fontSizeMin = 8f;
            d.captionText.fontSizeMax = d.captionText.fontSize;
        }
        var arrow = Find<Image>(d.transform, "Arrow");
        if (arrow) arrow.color = DoodleTheme.Ink;

        if (!d.template) return;
        var tImg = d.template.GetComponent<Image>();
        if (tImg) tImg.color = DoodleTheme.Field;
        if (d.itemText) { d.itemText.color = DoodleTheme.Text; Thicken(d.itemText); }
        var item = d.template.GetComponentInChildren<Toggle>(true);
        if (item)
        {
            if (item.targetGraphic) item.targetGraphic.color = DoodleTheme.Field;
            if (item.graphic) item.graphic.color = DoodleTheme.Title;
            var c = item.colors;
            c.highlightedColor = new Color(1f, 0.85f, 0.6f, 1f);
            c.selectedColor    = new Color(1f, 0.92f, 0.75f, 1f);
            item.colors = c;
        }
    }

}
