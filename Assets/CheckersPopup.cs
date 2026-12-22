using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Move  = CheckersRules.Move;
using Level = CheckersRules.Level;

public enum CheckersEvent { Start, MelFirst, MelCapture, MelMultiJump, YouCapture, MelKing, YouKing, MelWins, YouWin, Draw, MustJump }

// Checkers against Mel-Low. Click a piece, then click where it should go;
// for a multi-jump, click each landing square in turn.
public class CheckersPopup : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] RectTransform _board;
    [SerializeField] TMP_Text      _status;
    [SerializeField] TMP_Text      _record;
    [SerializeField] Button        _closeButton;
    [SerializeField] Button        _newGameButton;
    [SerializeField] Button        _levelButton;
    [SerializeField] AvatarSpeech  _speech;

    [Header("Art (SVG, Assets/UI/Checkers)")]
    [SerializeField] Sprite _youMan;
    [SerializeField] Sprite _youKing;
    [SerializeField] Sprite _melMan;
    [SerializeField] Sprite _melKing;
    [SerializeField] Sprite _hint;
    [SerializeField] Sprite _select;

    [Header("Feel")]
    [SerializeField] float _hopTime    = 0.16f;
    [SerializeField] Vector2 _thinkTime = new Vector2(0.6f, 1.3f);

    public static bool IsOpen { get; private set; }

    const string WinsKey   = "checkersWins";
    const string LossesKey = "checkersLosses";
    const string DrawsKey  = "checkersDraws";
    const string LevelKey  = "checkersLevel";
    const int    DrawPlies = 80;   // 40 moves each with no capture and no man moved

    // Game state
    sbyte[] _b;
    int     _turn;
    bool    _over;
    int     _quietPlies;
    Level   _level;
    int     _nextStarter = CheckersRules.You;   // loser of the last game starts the next

    // Your move in progress
    List<Move> _legal;
    List<Move> _candidates;   // moves that match the hops made so far
    sbyte[]    _view;         // board as shown during your multi-jump
    int        _selected = -1;
    int        _step;

    // Mel-Low's move
    Task<Move> _think;
    float      _thinkUntil;

    // Animation
    bool _animating;
    Move _animatingMel;       // finished instantly if the popup closes mid-move

    // Board visuals (built at runtime inside _board)
    readonly List<Image> _pool = new List<Image>();
    readonly Image[] _at    = new Image[64];
    readonly Image[] _hints = new Image[64];
    readonly List<Image> _mustRings = new List<Image>();   // pieces that have to jump
    Image _ring, _lastFrom, _lastTo, _mover;
    bool  _built, _wired;

    // ── Open / close ──────────────────────────────────────────────────────────

    public void Show(Vector2 position)
    {
        Wire();
        Build();
        var drag = GetComponent<DraggablePopup>();
        if (drag) drag.Place(position);
        else      ((RectTransform)transform).anchoredPosition = position;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        IsOpen = true;

        RefreshRecord();
        RefreshLevel();
        if (_b == null) NewGame();
        else            ResumeTurn();
    }

    public void Hide()
    {
        IsOpen = false;
        gameObject.SetActive(false);
    }

    void OnDisable()
    {
        IsOpen = false;
        StopAllCoroutines();
        if (_mover) _mover.gameObject.SetActive(false);
        _animating = false;

        // Mel-Low's move was already decided; just land it.
        if (_animatingMel != null) { var m = _animatingMel; _animatingMel = null; FinishMove(m, CheckersRules.Mel); }
        // A half-made multi-jump of yours starts over when you come back.
        ClearSelection();
    }

    // Forgets wins/losses (Clear Memory).
    public static void ClearRecord()
    {
        PlayerPrefs.DeleteKey(WinsKey);
        PlayerPrefs.DeleteKey(LossesKey);
        PlayerPrefs.DeleteKey(DrawsKey);
        PlayerPrefs.Save();
    }

    void Wire()
    {
        if (_wired) return;
        _wired = true;
        _level = (Level)Mathf.Clamp(PlayerPrefs.GetInt(LevelKey, (int)Level.Normal), 0, 2);
        if (_closeButton)   _closeButton.onClick.AddListener(Hide);
        if (_newGameButton) _newGameButton.onClick.AddListener(NewGame);
        if (_levelButton)   _levelButton.onClick.AddListener(CycleLevel);
    }

    // ── Game flow ─────────────────────────────────────────────────────────────

    void NewGame()
    {
        StopAllCoroutines();
        if (_mover) _mover.gameObject.SetActive(false);
        _animating    = false;
        _animatingMel = null;
        _think        = null;   // any search still running is ignored

        _b          = CheckersRules.NewBoard();
        _turn       = _nextStarter;
        _over       = false;
        _quietPlies = 0;
        SetLastMove(-1, -1);
        ClearSelection();
        Render(_b);
        StartTurn();
        Say(_turn == CheckersRules.Mel ? CheckersEvent.MelFirst : CheckersEvent.Start);
    }

    void ResumeTurn()
    {
        ClearSelection();
        Render(_b);
        if (!_over) StartTurn();
    }

    void StartTurn()
    {
        if (_turn == CheckersRules.You)
        {
            _legal = CheckersRules.LegalMoves(_b, CheckersRules.You);
            SetStatus(_legal.Count > 0 && _legal[0].IsJump ? "you have to jump!" : "your turn");
        }
        else SetStatus("Mel-Low is thinking...");
        ShowMustJump();
    }

    void Update()
    {
        // Gentle pulse on the pieces that have to jump.
        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f);
        foreach (var r in _mustRings)
            if (r.gameObject.activeSelf) r.color = new Color(1f, 0.45f, 0.3f, pulse);

        if (_over || _turn != CheckersRules.Mel || _animating || _b == null) return;

        if (_think == null)
        {
            var board = (sbyte[])_b.Clone();
            var level = _level;
            int seed  = Random.Range(int.MinValue, int.MaxValue);
            _think      = Task.Run(() => CheckersRules.ChooseMove(board, CheckersRules.Mel, level, seed));
            _thinkUntil = Time.time + Random.Range(_thinkTime.x, _thinkTime.y);
            return;
        }
        if (!_think.IsCompleted || Time.time < _thinkUntil) return;

        Move m;
        if (_think.IsFaulted)
        {
            Debug.LogException(_think.Exception);
            var moves = CheckersRules.LegalMoves(_b, CheckersRules.Mel);
            m = moves.Count > 0 ? moves[0] : null;
        }
        else m = _think.Result;
        _think = null;

        if (m == null) { EndGame(CheckersRules.You); return; }   // shouldn't happen: checked after your move
        StartCoroutine(PlayMel(m));
    }

    IEnumerator PlayMel(Move m)
    {
        _animating    = true;
        _animatingMel = m;
        var view = (sbyte[])_b.Clone();
        for (int i = 0; i + 1 < m.Path.Length; i++)
            yield return Hop(view, m.Path[i], m.Path[i + 1], m.IsJump ? m.Captured[i] : -1);
        _animatingMel = null;
        _animating    = false;
        FinishMove(m, CheckersRules.Mel);
    }

    void FinishMove(Move m, int side)
    {
        bool quiet   = !m.IsJump && CheckersRules.IsKing(_b[m.From]);
        bool crowned = CheckersRules.Apply(_b, m);
        _quietPlies  = quiet ? _quietPlies + 1 : 0;

        SetLastMove(m.From, m.To);
        ClearSelection();
        Render(_b);

        if (side == CheckersRules.Mel)
        {
            if (crowned)                     Say(CheckersEvent.MelKing);
            else if (m.Captured.Length >= 2) Say(CheckersEvent.MelMultiJump);
            else if (m.IsJump)               Say(CheckersEvent.MelCapture);
        }
        else
        {
            if (crowned)       Say(CheckersEvent.YouKing);
            else if (m.IsJump) Say(CheckersEvent.YouCapture);
        }

        _turn = -side;
        if (CheckersRules.LegalMoves(_b, _turn).Count == 0) { EndGame(side); return; }
        if (_quietPlies >= DrawPlies)                       { EndGame(0);    return; }
        StartTurn();
    }

    void EndGame(int winner)
    {
        _over = true;
        _nextStarter = winner != 0 ? -winner : -_nextStarter;
        ClearSelection();
        if (winner == CheckersRules.You)
        {
            Bump(WinsKey);
            SetStatus("you win!");
            Say(CheckersEvent.YouWin);
        }
        else if (winner == CheckersRules.Mel)
        {
            Bump(LossesKey);
            SetStatus("Mel-Low wins!");
            Say(CheckersEvent.MelWins);
        }
        else
        {
            Bump(DrawsKey);
            SetStatus("draw!");
            Say(CheckersEvent.Draw);
        }
        RefreshRecord();
    }

    static void Bump(string key)
    {
        PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + 1);
        PlayerPrefs.Save();
    }

    // ── Your input ────────────────────────────────────────────────────────────

    public void OnPointerClick(PointerEventData e)
    {
        if (!_board || e.button != PointerEventData.InputButton.Left) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_board, e.position, e.pressEventCamera, out var local))
            return;
        Rect r = _board.rect;
        int col = Mathf.FloorToInt((local.x - r.xMin) / (r.width  / 8f));
        int row = Mathf.FloorToInt((r.yMax - local.y) / (r.height / 8f));
        if (row < 0 || row > 7 || col < 0 || col > 7) return;
        ClickSquare(row * 8 + col);
    }

    void ClickSquare(int sq)
    {
        if (_over || _turn != CheckersRules.You || _animating || _legal == null) return;

        // Landing square of the selected piece
        if (_selected >= 0 && IsHint(sq)) { StartCoroutine(PlayerHop(sq)); return; }

        // Mid multi-jump: the piece has to keep going
        if (_step > 0) { SetStatus("keep jumping!"); return; }

        if (CheckersRules.Side(_b[sq]) == CheckersRules.You)
        {
            var mine = _legal.FindAll(m => m.From == sq);
            if (mine.Count == 0)
            {
                if (_legal.Count > 0 && _legal[0].IsJump) { SetStatus("you have to jump!"); Say(CheckersEvent.MustJump); }
                ClearSelection();
                return;
            }
            Select(sq, mine);
            return;
        }
        ClearSelection();
    }

    void Select(int sq, List<Move> moves)
    {
        _selected   = sq;
        _candidates = moves;
        _step       = 0;
        _view       = (sbyte[])_b.Clone();
        HideMustJump();
        ShowHints();
    }

    IEnumerator PlayerHop(int target)
    {
        _candidates = _candidates.FindAll(m => m.Path[_step + 1] == target);
        Move first  = _candidates[0];
        int  from   = first.Path[_step];
        int  cap    = first.IsJump ? first.Captured[_step] : -1;

        HideHints();
        _animating = true;
        yield return Hop(_view, from, target, cap);
        _animating = false;

        _step++;
        _selected = target;
        if (_candidates.Count == 1 && _candidates[0].Path.Length == _step + 1)
        {
            FinishMove(_candidates[0], CheckersRules.You);
            yield break;
        }
        SetStatus("keep jumping!");
        ShowHints();
    }

    bool IsHint(int sq) => _hints[sq] && _hints[sq].gameObject.activeSelf;

    void ShowHints()
    {
        HideHints();
        foreach (var m in _candidates)
        {
            int to = m.Path[_step + 1];
            if (_hints[to]) _hints[to].gameObject.SetActive(true);
        }
        if (_ring)
        {
            _ring.rectTransform.anchoredPosition = Cell(_selected);
            _ring.gameObject.SetActive(true);
        }
    }

    void HideHints()
    {
        foreach (var h in _hints) if (h) h.gameObject.SetActive(false);
        if (_ring) _ring.gameObject.SetActive(false);
    }

    void ClearSelection()
    {
        _selected   = -1;
        _step       = 0;
        _candidates = null;
        _view       = null;
        HideHints();
        ShowMustJump();
    }

    // Rings every piece that can make the forced jump, so it's easy to spot.
    void ShowMustJump()
    {
        HideMustJump();
        if (_over || _turn != CheckersRules.You || _selected >= 0 || _legal == null
            || _legal.Count == 0 || !_legal[0].IsJump) return;
        int used = 0;
        foreach (var m in _legal)
        {
            if (used >= _mustRings.Count) break;
            bool dup = false;
            for (int i = 0; i < used; i++)
                if (_mustRings[i].rectTransform.anchoredPosition == Cell(m.From)) dup = true;
            if (dup) continue;
            var r = _mustRings[used++];
            r.rectTransform.anchoredPosition = Cell(m.From);
            r.gameObject.SetActive(true);
        }
    }

    void HideMustJump()
    {
        foreach (var r in _mustRings) r.gameObject.SetActive(false);
    }

    // ── Board visuals ─────────────────────────────────────────────────────────

    void Build()
    {
        if (_built || !_board) return;
        _built = true;

        float cs = CellSize();
        _lastFrom = NewImage("LastFrom", null, cs, new Color(1f, 0.88f, 0.29f, 0.35f));
        _lastTo   = NewImage("LastTo",   null, cs, new Color(1f, 0.88f, 0.29f, 0.35f));
        for (int sq = 0; sq < 64; sq++)
        {
            if (!CheckersRules.IsDark(sq)) continue;
            _hints[sq] = NewImage("Hint", _hint, cs, Color.white);
            _hints[sq].rectTransform.anchoredPosition = Cell(sq);
        }
        for (int i = 0; i < 24; i++) _pool.Add(NewImage("Piece", null, cs, Color.white));
        for (int i = 0; i < 12; i++) _mustRings.Add(NewImage("MustJump", _select, cs * 1.18f, new Color(1f, 0.45f, 0.3f, 1f)));
        _ring  = NewImage("Selected", _select, cs * 1.18f, Color.white);
        _mover = NewImage("Mover",    null,    cs, Color.white);

        // Keep the crayon outline drawn over the squares.
        var outline = _board.Find("Doodle");
        if (outline) outline.SetAsLastSibling();
        SetLastMove(-1, -1);
    }

    Image NewImage(string name, Sprite sprite, float size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(_board, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        var img = go.GetComponent<Image>();
        img.sprite         = sprite;
        img.color          = color;
        img.preserveAspect = true;
        img.raycastTarget  = false;
        go.SetActive(false);
        return img;
    }

    float CellSize() => _board.rect.width / 8f;

    Vector2 Cell(int sq)
    {
        Rect r   = _board.rect;
        float cs = r.width / 8f;
        return new Vector2(r.xMin + (sq % 8 + 0.5f) * cs, r.yMax - (sq / 8 + 0.5f) * cs);
    }

    Sprite SpriteFor(sbyte p) => p ==  1 ? _youMan : p ==  2 ? _youKing
                               : p == -1 ? _melMan : p == -2 ? _melKing : null;

    void Render(sbyte[] board)
    {
        if (!_built) return;
        int used = 0;
        for (int sq = 0; sq < 64; sq++)
        {
            _at[sq] = null;
            if (board[sq] == 0 || used >= _pool.Count) continue;
            var img = _pool[used++];
            img.sprite = SpriteFor(board[sq]);
            img.color  = Color.white;
            img.rectTransform.anchoredPosition = Cell(sq);
            img.gameObject.SetActive(true);
            _at[sq] = img;
        }
        for (int i = used; i < _pool.Count; i++) _pool[i].gameObject.SetActive(false);
    }

    void SetLastMove(int from, int to)
    {
        if (!_lastFrom) return;
        _lastFrom.gameObject.SetActive(from >= 0);
        _lastTo.gameObject.SetActive(to >= 0);
        if (from >= 0) _lastFrom.rectTransform.anchoredPosition = Cell(from);
        if (to   >= 0) _lastTo.rectTransform.anchoredPosition   = Cell(to);
    }

    // Slides one piece a single hop, fading out the piece it jumps.
    IEnumerator Hop(sbyte[] view, int from, int to, int cap)
    {
        sbyte piece = view[from];
        view[from] = 0;
        Render(view);
        var captured = cap >= 0 ? _at[cap] : null;

        _mover.sprite = SpriteFor(piece);
        _mover.gameObject.SetActive(true);
        Vector2 a = Cell(from), b = Cell(to);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / _hopTime)
        {
            float e = t * t * (3f - 2f * t);
            // A little arc so it reads as a hop.
            _mover.rectTransform.anchoredPosition = Vector2.Lerp(a, b, e) + Vector2.up * Mathf.Sin(e * Mathf.PI) * CellSize() * 0.25f;
            if (captured && t > 0.5f) captured.color = new Color(1f, 1f, 1f, 1f - (t - 0.5f) * 2f);
            yield return null;
        }

        if (cap >= 0) view[cap] = 0;
        view[to] = piece;
        Render(view);
        _mover.gameObject.SetActive(false);
    }

    // ── Labels ────────────────────────────────────────────────────────────────

    void SetStatus(string s) { if (_status) _status.text = s; }

    void RefreshRecord()
    {
        if (!_record) return;
        int w = PlayerPrefs.GetInt(WinsKey, 0), l = PlayerPrefs.GetInt(LossesKey, 0), d = PlayerPrefs.GetInt(DrawsKey, 0);
        _record.text = d > 0 ? $"you {w}  ·  Mel-Low {l}  ·  draws {d}" : $"you {w}  ·  Mel-Low {l}";
    }

    void CycleLevel()
    {
        _level = (Level)(((int)_level + 1) % 3);
        PlayerPrefs.SetInt(LevelKey, (int)_level);
        PlayerPrefs.Save();
        RefreshLevel();
    }

    void RefreshLevel()
    {
        if (!_levelButton) return;
        string label = "Level: " + _level;
        foreach (var t in _levelButton.GetComponentsInChildren<TMP_Text>(true)) t.text = label;
        foreach (var t in _levelButton.GetComponentsInChildren<Text>(true))     t.text = label;
    }

    void Say(CheckersEvent e) { if (_speech) _speech.TriggerCheckers(e); }

    // ── Doodle style (run from Mel-Low > Bake Doodle UI) ─────────────────────

    public void ApplyDoodleStyle()
    {
        DoodleStyle.Clear(transform);
        DoodleStyle.Card((RectTransform)transform);
        DoodleStyle.StyleTitle(transform.Find("Title"));
        DoodleStyle.StyleButton(_closeButton,   DoodleTheme.Alert,  13f);
        DoodleStyle.StyleButton(_newGameButton, DoodleTheme.Button, 14f);
        DoodleStyle.StyleButton(_levelButton,   DoodleTheme.Field,  14f);
        if (_board) DoodleStyle.Outline(_board, 6f, 4.5f);
        if (_status) _status.color = DoodleTheme.Text;
        if (_record) _record.color = new Color(DoodleTheme.Text.r, DoodleTheme.Text.g, DoodleTheme.Text.b, 0.7f);
        DoodleStyle.BoldAll(transform);
    }
}
