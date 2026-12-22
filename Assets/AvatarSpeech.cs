using UnityEngine;

public class AvatarSpeech : MonoBehaviour
{
    // ── Per-mood configuration ────────────────────────────────────────────────

    [System.Serializable]
    public class MoodConfig
    {
        public string     label;
        public string[]   phrases;
        public BubbleType bubbleType;
    }

    // ── Inspector ─────────────────────────────────────────────────────────────

    [Header("References")]
    public BeatDetector    beatDetector;
    public Transform       avatarHead;
    [SerializeField] CustomBubble  _bubble;
    [SerializeField] MoodHistory   _moodHistory;
    [SerializeField] VolumeWatcher _volumeWatcher;

    [Header("Moods")]
    public MoodConfig[] moods =
    {
        new()
        {
            label      = "Silence",
            bubbleType = BubbleType.Thought,
            phrases    = new[]
            {
                "hm...", "...", "what's next?", "zoning out...", "just vibing",
                "needs more music", "the silence is loud", "put something on",
                "waiting...", "ears hungry", "pick a vibe", "loading...",
                "where's the beat?", "queue something", "thinking...",
            },
        },
        new()
        {
            label      = "Quiet",
            bubbleType = BubbleType.Normal,
            phrases    = new[]
            {
                "nice and easy", "soft vibes", "chill", "mellow", "low key",
                "late night energy", "smooth", "sunday morning feel", "no rush",
                "float with it", "real gentle", "good for the soul",
                "bedroom vibes", "this calms me", "mmm",
            },
        },
        new()
        {
            label      = "Vibing",
            bubbleType = BubbleType.Normal,
            phrases    = new[]
            {
                "ok I feel this", "this slaps", "vibing rn", "good groove", "head bobbin'",
                "oh this is nice", "the groove is real", "this is that one",
                "rhythm is everything", "yep yep yep", "locked in",
                "the vibe is immaculate", "this producer ate", "chef's kiss",
                "in my element", "{name} has taste",
            },
        },
        new()
        {
            label      = "Hype",
            bubbleType = BubbleType.Hype,
            phrases    = new[]
            {
                "LET'S GO!", "this is a BOP", "!!!", "FIRE", "ok ok ok",
                "YO", "ABSOLUTE BANGER", "BOP BOP BOP",
                "I am NOT okay", "losing my mind rn",
                "pure energy", "ok I need to sit down", "TOO GOOD",
            },
        },
        new()
        {
            label      = "Intense",
            bubbleType = BubbleType.Hype,
            phrases    = new[]
            {
                "OHHHHH!!", "INTENSE", "can't stop", "MAX POWER", "WOOOO",
                "TOO MUCH", "my neck hurts", "THE BPM", "going too fast",
                "this is unhinged", "absolutely unreal", "I can't",
                "SEND HELP", "maximum overdrive", "ears on fire",
            },
        },
    };

    [Header("Session End")]
    [Tooltip("Seconds of silence before a session counts as over. Short pauses and gaps between songs don't end it.")]
    [Range(10f, 300f)] public float sessionEndSilence  = 45f;
    [Range(10f, 120f)] public float minPlayTimeForEnd  = 30f;
    public string[] sessionEndPhrases =
    {
        "that was a vibe", "good session", "nice jam", "that was it right there",
        "needed that", "ok that was good", "solid session",
        "that playlist did not miss", "well played", "coming back to that one",
        "ok I fw that", "that one fed my soul", "chef's kiss session", "good session {name}",
    };

    [Header("Drop Reaction")]
    public string[] dropPhrases =
    {
        "THE DROP!!", "OH WOW", "THERE IT IS", "yooo", "that's the one!!",
        "felt that", "ok ok OK", "bro...", "THE BASS", "I felt my soul leave",
    };

    [Header("Opening")]
    [Range(0f, 5f)] public float openingDelay = 1.5f;
    public string[] openingPhrases =
    {
        "what's up", "hey", "oh hey!", "sup", "yo",
        "hey there", "ready when you are", "oh, you opened me",
    };

    [Header("Mood Thresholds")]
    [Range(0f, 1f)]    public float vibeIntense       = 0.75f;
    [Range(50f, 300f)] public float bpmIntense        = 128f;
    [Range(0f, 1f)]    public float vibeEscapeIntense = 0.85f;
    [Range(0f, 1f)]    public float vibeHype          = 0.45f;
    [Range(0f, 1f)]    public float vibeVibing        = 0.20f;
    [Range(0f, 0.1f)]  public float energySilence     = 0.001f;
    [Tooltip("How far vibe must cross a threshold before the mood flips, so tracks sitting on a boundary don't flicker.")]
    [Range(0f, 0.2f)]  public float moodHysteresis    = 0.05f;
    [Tooltip("Seconds a mood must hold before it counts as the current mood.")]
    [Range(1f, 15f)]   public float moodSettleTime    = 5f;
    [Tooltip("Seconds at the start of each song before its mood is read. The detector's energy level takes a moment to build back up after a gap.")]
    [Range(0f, 10f)]   public float moodWarmup        = 4f;
    [Tooltip("Silence longer than this, followed by music, counts as a new song.")]
    [Range(0.5f, 10f)] public float songGapSeconds    = 2f;

    [Header("Timing")]
    [Range(1f, 10f)]   public float showDuration       = 3.5f;
    [Range(1f, 15f)]   public float greetingDuration   = 6f;
    [Tooltip("Minimum seconds between ambient comments.")]
    [Range(5f, 120f)]  public float minCooldown        = 20f;
    [Tooltip("If nothing has prompted a comment for about this long, say something anyway.")]
    [Range(10f, 300f)] public float maxCooldown        = 60f;
    [Range(5f, 30f)]   public float silenceGracePeriod = 15f;
    [Range(0f, 1f)]    public float silenceProbability = 0.1f;
    [Range(1f, 24f)]   public float newSessionHours    = 6f;

    [Header("Positioning")]
    [Range(0f, 300f)] public float topDistance    = 60f;
    [Range(0f, 300f)] public float bottomDistance = 120f;
    [Range(0.1f, 3f)] public float bubbleScale    = 1f;

    float BubbleScale => bubbleScale * Mathf.Lerp(1f, AvatarSize.Value, 0.6f);

    [Header("Been a While")]
    [Range(1, 30)] public int beenAWhileDays = 3;
    public string[] beenAWhilePhrases =
    {
        "oh you're back!", "thought you forgot about me", "it's been a minute!",
        "where have you been??", "finally! I missed the music", "you came back",
        "long time no vibe", "was starting to worry ngl", "{name}! you're back!",
    };

    [Header("Holidays")]
    public string[] halloweenPhrases =
    {
        "spooky season energy~", "happy halloween!!", "october 31st hits different",
        "all hallows eve~", "trick or treat??", "this playlist is scary good",
    };
    public string[] christmasPhrases =
    {
        "happy holidays!", "it's giving christmas energy", "festive vibes",
        "tis the season!!", "christmas playlist activated", "holiday mode on",
    };
    public string[] newYearPhrases =
    {
        "HAPPY NEW YEAR!!", "new year new vibes", "we made it!!",
        "new year energy hits different", "fresh start fresh playlist",
        "365 days of music ahead",
    };
    public string[] valentinePhrases =
    {
        "happy valentine's day!", "love is in the air",
        "valentines day vibes", "spreading love through music",
        "the most romantic playlist",
    };

    [Header("Long Session")]
    [Range(30f, 300f)] public float longSessionMinutes = 120f;
    public string[] longSessionPhrases =
    {
        "we've been at this for a while", "hours of music fr", "still going strong",
        "dedication", "we don't stop", "this is a marathon session",
        "still here still vibing", "no skip button today huh",
    };

    [Header("Volume Reactions")]
    [Range(0.1f, 0.5f)] public float volumeJumpThreshold = 0.2f;
    public string[] mutedPhrases =
    {
        "did you just mute me??", "hello??", "rude.", "excuse me???", "I can't hear anything",
    };
    public string[] unmutedPhrases =
    {
        "that's better", "ok we're back", "there we go", "finally", "thank you",
    };
    public string[] volumeJumpPhrases =
    {
        "ok we're going LOUD", "MY EARS", "oh we turning UP", "HERE WE GO", "WE SAID LOUDER",
    };
    public string[] volumeDropPhrases =
    {
        "yeah turn that down", "my ears thank you", "little loud back there",
        "ahh that's better", "we were going a bit hard",
    };

    [Header("Interactions")]
    public string[] spinFirstPhrases =
    {
        "wheee!", "woooah", "ok then", "we're spinning?", "weeee!",
    };
    public string[] spinRepeatPhrases =
    {
        "again??", "getting dizzy...", "please stop", "I said STOP", "STOOOP",
    };
    public string[] pokeAnnoyedPhrases =
    {
        "hey!", "stop that", "excuse me??", "quit it", "I felt that",
    };
    public string[] pokeMadPhrases =
    {
        "I SAID STOP", "that's it.", "YOU'RE ON MY LAST NERVE", "I will remember this", "ok SERIOUSLY",
        "{name}. stop.",
    };
    public string[] pokeRememberedPhrases =
    {
        "I remember what you did", "don't even think about it",
        "we need to talk about yesterday", "still not over it", "behave yourself today",
    };
    public string[] holdPhrases =
    {
        "okay you can put me down now", "I'm not a backpack",
        "where are we going??", "hey! put me down", "this is kidnapping",
        "I did not consent to this", "hello?? the floor exists",
        "I'm getting dizzy up here", "put me DOWN",
    };
    public string[] holdRememberedPhrases =
    {
        "please don't pick me up again", "I remember the incident",
        "still not over being carried", "last time was traumatic",
        "keep your hands to yourself",
    };

    [Header("History Reactions")]
    public string[] streakChillPhrases =
    {
        "back for more chill sessions", "you always keep it mellow", "consistent chill energy",
        "same calm vibe as usual", "low-key as always",
    };
    public string[] streakVibingPhrases =
    {
        "you've been vibing a lot lately", "your playlists never miss", "consistent taste fr",
        "same great groove as always", "you always bring the vibe",
    };
    public string[] streakHypePhrases =
    {
        "always going hard huh", "you always bring the energy", "consistent hype as always",
        "you don't do low energy", "always on 100",
    };
    public string[] longerThanUsualPhrases =
    {
        "longer session than usual today", "staying later than normal", "you're really into it today",
        "extra long session energy", "going past your usual time",
    };

    [Header("Time Awareness")]
    public string[] morningPhrases =
    {
        "morning vibes", "rise and grind I guess", "good morning",
        "starting the day right", "morning session let's go", "early bird energy", "morning {name}",
    };
    public string[] afternoonPhrases =
    {
        "afternoon session", "midday mood", "keeping the energy up",
        "good afternoon", "perfect time for music", "afternoon reset",
    };
    public string[] eveningPhrases =
    {
        "evening vibes", "winding down nicely", "evening session",
        "the evening playlist hits different", "good evening", "end of day energy", "evening {name}",
    };
    public string[] lateNightPhrases =
    {
        "late night session", "it's giving midnight energy", "who else is up rn",
        "the late night playlist hits different", "night owl hours",
        "past my bedtime but the music is too good", "late night mood", "up late again {name}?",
    };
    public string[] fridayPhrases =
    {
        "HAPPY FRIDAY!!", "it's fridayyy!", "friday energy is unmatched",
        "weekend is almost here!!", "TGIF fr", "friday playlist activated",
    };
    public string[] saturdayPhrases =
    {
        "saturdays are for the music", "weekend mode activated", "no alarms today",
        "saturday energy", "this is the life", "living my best life rn",
    };
    public string[] sundayPhrases =
    {
        "sunday funday!", "sunday reset", "last day of freedom",
        "sunday playlist hits different", "slow morning energy", "no alarms today",
    };
    public string[] mondayPhrases =
    {
        "monday... at least there's music", "music makes mondays survivable",
        "it's giving monday but make it bearable", "monday reset",
        "new week new playlist", "mondays hit different with good music",
    };

    [Header("Face & Sleep")]
    [SerializeField] BlinkController _face;
    [SerializeField] SleepController _sleep;

    // Phrase placeholders: {name}, {count} (songs this session), {hour}

    [Header("Welcome (after first-launch card)")]
    public string[] welcomePhrases =
    {
        "nice to meet you, {name}!", "{name}! love that", "ok {name}, put something on",
        "hi {name} :)",
    };
    public string[] welcomeNoNamePhrases =
    {
        "nice to meet you!", "ok, put something on", "let's see what you've got",
    };

    [Header("Mood Shifts")]
    public string[] moodJumpUpPhrases =
    {
        "whoa, big switch", "from chill to THIS??", "ok we're waking up now",
        "energy shift!!", "didn't see that coming", "ok we're going UP",
    };
    public string[] moodJumpDownPhrases =
    {
        "ok cooling down", "bringing it down a notch", "breather time",
        "from that to this huh", "slowing it down", "taking it easy now",
    };
    [Tooltip("Songs in a row at about the same tempo before commenting on it.")]
    [Range(2, 6)]    public int   sameTempoSongs     = 3;
    [Range(1f, 10f)] public float sameTempoTolerance = 4f;
    public string[] sameTempoPhrases =
    {
        "you've got a type tonight", "same tempo again huh", "these all hit the same bpm lol",
        "consistent. I respect it", "this playlist has a heartbeat",
    };

    [Header("Session Arc")]
    public int[]    songMilestones = { 10, 25, 50 };
    public string[] songCountPhrases =
    {
        "song {count}, we're deep in it", "{count} songs in", "that's {count} songs this session",
        "{count} songs and counting",
    };
    public string[] midnightPhrases =
    {
        "it's officially tomorrow", "midnight. we're still going", "and just like that it's a new day",
    };
    public string[] lateHourPhrases =
    {
        "it's {hour} btw", "{hour}... and we're still here", "you know it's {hour} right",
        "{hour} hits different",
    };
    [Tooltip("Seconds of silence mid-session before a '...was that it?' line.")]
    [Range(5f, 40f)] public float pauseCommentSeconds = 15f;
    public string[] pausePhrases =
    {
        "...was that it?", "hello?", "queue empty?", "more?", "don't leave me hanging",
    };

    [Header("Moods That Linger")]
    [Tooltip("Minutes of sulking after being poked until mad.")]
    [Range(0.5f, 15f)] public float sulkMinutes = 3f;
    public string[] sulkPhrases =
    {
        "hmph", "still mad", "fine, this one's ok", "not talking to you",
        "...this song's good though", "I'm choosing to ignore you",
    };
    [Range(0f, 1f)] public float afterDropChance = 0.5f;
    public string[] afterDropPhrases =
    {
        "...I need a minute", "ok I'm good. I'm good.", "still recovering", "that was crazy",
    };

    [Header("Calculator")]
    public string[] calculatorOpenPhrases =
    {
        "math time? ok", "need help counting?", "I'll just watch", "calculator mode activated",
        "what are we solving", "{name}, doing taxes?", "numbers. cool cool cool",
    };
    public string[] calculatorZeroPhrases =
    {
        "you can't divide by zero lol", "nope. not happening", "the universe said no",
        "even I know that one's illegal", "nice try",
    };
    public string[] calculatorFunnyPhrases =
    {
        "nice", "heh", "lol", "I see what you did there",
    };
    public string[] calculatorBigPhrases =
    {
        "that's a lot of zeros", "big money?", "whoa, that's huge", "my brain hurts",
    };
    [Tooltip("Seconds between calculator comments.")]
    [Range(0f, 120f)] public float calculatorCooldown = 20f;

    [Header("Checkers")]
    public string[] checkersStartPhrases =
    {
        "ok let's play", "go easy on me", "{name}, you're going down", "I've been practicing",
        "best of luck. you'll need it", "loser picks the next song", "ready when you are",
        "you go first, I'll be nice",
    };
    [Tooltip("When Mel-Low starts (it lost the last game).")]
    public string[] checkersMelFirstPhrases =
    {
        "I lost so I go first", "my turn to start", "revenge time", "ok this one's mine",
        "rematch. I'm serious now",
    };
    public string[] checkersMelCapturePhrases =
    {
        "gotcha", "yoink", "mine now", "sorry not sorry", "that one's mine", "hehe",
    };
    public string[] checkersMelMultiJumpPhrases =
    {
        "double jump!!", "combo!", "did you see that??", "hop hop hop",
    };
    public string[] checkersYouCapturePhrases =
    {
        "hey!", "rude", "ok ok", "that hurt", "I needed that one", "noooo",
    };
    public string[] checkersMelKingPhrases =
    {
        "king me!", "crown time", "royalty now", "bow down",
    };
    public string[] checkersYouKingPhrases =
    {
        "uh oh", "a king? great", "that's not good for me", "fine. be a king",
    };
    public string[] checkersMelWinsPhrases =
    {
        "gg!", "I win! again?", "good game {name}", "easy... jk", "rematch?",
    };
    public string[] checkersYouWinPhrases =
    {
        "gg, you got me", "rematch?", "ok you're good", "I let you win. obviously", "teach me your ways",
    };
    public string[] checkersDrawPhrases =
    {
        "a draw? fine", "we're equally good", "call it even",
    };
    public string[] checkersMustJumpPhrases =
    {
        "you have to jump!", "jumps are mandatory", "rules are rules", "look closer",
    };
    [Tooltip("Seconds between capture/king comments (game start and end always speak).")]
    [Range(0f, 60f)] public float checkersCooldown = 8f;

    // Mood lines can be built up from parts: an opener and/or a context tag
    // around a line from the mood pools, e.g. "this slaps" -> "ngl this slaps tonight".
    // Tags only appear when their info is known; shouted (ALL CAPS) lines get shouted parts.
    // Tag placeholders: {name}, {weekday}, {part} (morning/afternoon/evening/night),
    // {thispart} (this morning / tonight), {latehour} (only late at night),
    // {count} (3+ songs this session), {session} (10+ minutes of music).
    [Header("Phrase Building")]
    [Tooltip("Chance a mood line gets built up instead of said as is.")]
    [Range(0f, 1f)] public float buildChance = 0.35f;
    public string[] calmOpeners =
    {
        "ok", "ngl", "honestly", "lowkey", "oh", "mm", "yo",
    };
    public string[] hypeOpeners =
    {
        "YO", "OK", "BRO", "NAH",
    };
    public string[] contextTags =
    {
        ", {name}", "for a {weekday} {part}", "on a {weekday}", "{thispart}",
        "at {latehour}", "{count} songs in", "{session} in",
    };
    [Tooltip("Tags for lines said while nothing is playing.")]
    public string[] silenceTags =
    {
        ", {name}", "{thispart}", "at {latehour}",
    };
    [Tooltip("Built lines longer than this fall back to the plain line.")]
    [Range(20, 80)] public int maxBuiltLength = 40;

    [Header("Sleep")]
    public string[] yawnPhrases =
    {
        "*yaaawn*", "*yawn*", "mmh... sleepy", "*yaaaaawn*", "so... sleepy...",
    };
    public string[] sleepTalkPhrases =
    {
        "zzz", "zzz...", "z z z", "mmm... bass...", "five more songs...",
    };
    public string[] wakeByMusicPhrases =
    {
        "oh! we're back", "huh? music!", "I'm up I'm up", "ooh what's this",
    };
    public string[] wakeStartledPhrases =
    {
        "huh?? I'm up", "I wasn't sleeping", "five more minutes...", "hey! I was napping",
    };

    // ── State ─────────────────────────────────────────────────────────────────

    enum Mood     { Silence, Quiet, Vibing, Hype, Intense }

    enum Priority { Ambient, Reaction, Interaction, Event }

    RectTransform _bubbleRect;
    float         _showTimer;
    bool          _isShowing;
    Priority      _currentPriority;
    float         _sinceSpeech;
    float         _idleLimit;

    bool          _hasOpened;
    float         _openingTimer;
    bool          _hasGreeted;
    float         _musicStartTimer;
    bool          _beenAWhile;
    bool          _remembersPoked;
    bool          _remembersHeld;

    Mood          _rawMood;
    Mood          _candidateMood;
    float         _candidateTime;
    Mood          _settledMood;
    bool          _moodChanged;

    bool          _musicWasPlaying;
    bool          _prevMusicPlaying;
    float         _quietTimer;
    float         _totalPlayTime;
    float         _songPlayTime;
    bool          _songStartPending;
    bool          _longSessionNotified;
    bool          _historyReactionFired;
    readonly float[] _sessionMoodTime = new float[5];

    bool          _prevMuted;
    float         _prevVolume      = -1f;
    float         _volumeSnapshot  = -1f;
    float         _volumeStableTime;
    bool          _hadMuteReaction;

    readonly System.Collections.Generic.Dictionary<string[], System.Collections.Generic.List<string>> _bags = new();
    string        _lastPhrase;

    int           _moodShift;
    readonly System.Collections.Generic.List<float> _songBpms = new();
    bool          _songBpmRecorded;
    bool          _tempoStreakPending;
    bool          _tempoStreakAnnounced;

    int           _songCount;
    int           _songMilestoneIdx;
    int           _lastHour = -1;
    string[]      _pendingTimePool;
    bool          _pauseCommented;

    float         _sulkUntil = -1f;
    string[]      _followUpPool;
    float         _followUpTimer;

    public bool IsSulking => Time.time < _sulkUntil;

    // Loudness dips between kicks; hold briefly so music doesn't flicker off
    const float MusicHold = 0.75f;
    float _lastSoundTime = -999f;
    bool IsMusicPlaying => Time.time - _lastSoundTime < MusicHold;

    // ── Unity ─────────────────────────────────────────────────────────────────

    void Awake()
    {
        if (_bubble)
        {
            _bubbleRect = _bubble.GetComponent<RectTransform>();
            _bubble.Hide();
        }
    }

    void OnEnable()  => WelcomeScreen.Finished += OnWelcomeFinished;
    void OnDisable() => WelcomeScreen.Finished -= OnWelcomeFinished;

    void Start()
    {
        ResetIdleLimit();
        _lastHour = System.DateTime.Now.Hour;

        string lastDate = PlayerPrefs.GetString("lastLaunchDate", "");
        if (!string.IsNullOrEmpty(lastDate) &&
            System.DateTime.TryParse(lastDate, out System.DateTime last))
            _beenAWhile = (System.DateTime.Now - last).TotalDays >= beenAWhileDays;

        PlayerPrefs.SetString("lastLaunchDate", System.DateTime.Now.ToString("yyyy-MM-dd"));
        _remembersPoked = PlayerPrefs.GetInt("pokedMad",    0) == 1;
        _remembersHeld  = PlayerPrefs.GetInt("heldTooLong", 0) == 1;
        PlayerPrefs.Save();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (beatDetector && beatDetector.Energy > 0.01f) _lastSoundTime = Time.time;
        bool musicPlaying = IsMusicPlaying;

        _sinceSpeech += dt;
        UpdatePosition();
        UpdateShowTimer(dt);
        if (_face) _face.sulking = IsSulking;

        if (WelcomeScreen.IsOpen)
        {
            if (_isShowing) HideBubble();
            return;
        }

        TrackMood(dt, musicPlaying);
        TrackSession(dt, musicPlaying);

        UpdateOpening(dt);
        UpdateTimeGreeting(dt, musicPlaying);
        if (!_hasGreeted) return;

        UpdateVolumeReactions(musicPlaying);
        UpdateFollowUp(dt);
        UpdateMilestones(musicPlaying);
        UpdateAmbient(musicPlaying);
    }

    void OnWelcomeFinished(string name)
    {
        _hasOpened    = true;
        _openingTimer = 0f;
        if (!Say(welcomePhrases, BubbleType.Thought, greetingDuration, Priority.Event))
            Say(welcomeNoNamePhrases, BubbleType.Thought, greetingDuration, Priority.Event);
    }

    void OnApplicationQuit()
    {
        if (_totalPlayTime >= minPlayTimeForEnd)
            _moodHistory?.RecordSession(_totalPlayTime, _sessionMoodTime);
    }

    // ── Speaking ──────────────────────────────────────────────────────────────

    bool Say(string[] pool, BubbleType type, float duration, Priority priority)
    {
        if (!_bubble || pool == null || pool.Length == 0) return false;

        if (_isShowing)
        {
            if (priority < _currentPriority) return false;
            if (priority == Priority.Event && _currentPriority == Priority.Event) return false;
        }

        string phrase = PickPhrase(pool);
        if (phrase == null) return false;
        if (IsMoodPool(pool) && Random.value < buildChance)
            phrase = Build(phrase, pool == moods[(int)Mood.Silence].phrases ? silenceTags : contextTags);

        if (_isShowing) HideBubble();
        _bubble.Show(type, Fill(phrase));
        _bubble.transform.localScale = Vector3.one * BubbleScale;

        _showTimer       = duration;
        _isShowing       = true;
        _currentPriority = priority;
        _sinceSpeech     = 0f;
        ResetIdleLimit();
        return true;
    }

    bool SayMood(Mood mood, Priority priority = Priority.Ambient)
    {
        int        idx    = (int)mood;
        MoodConfig config = idx < moods.Length ? moods[idx] : moods[0];
        return Say(config.phrases, config.bubbleType, showDuration, priority);
    }

    void ResetIdleLimit() => _idleLimit = maxCooldown * Random.Range(0.8f, 1.2f);

    void UpdateShowTimer(float dt)
    {
        if (!_isShowing) return;
        _showTimer -= dt;
        if (_showTimer <= 0f) HideBubble();
    }

    void HideBubble()
    {
        if (_bubble) _bubble.Hide();
        _isShowing = false;
    }

    // Shuffle bag: no repeats until a pool is used up. Skips {name} lines when no name is set.
    string PickPhrase(string[] phrases)
    {
        if (phrases == null || phrases.Length == 0) return null;
        bool hasName = WelcomeScreen.HasName;

        for (int tries = 0; tries < phrases.Length * 2; tries++)
        {
            if (!_bags.TryGetValue(phrases, out var bag) || bag.Count == 0)
            {
                bag = new System.Collections.Generic.List<string>(phrases);
                for (int i = bag.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (bag[i], bag[j]) = (bag[j], bag[i]);
                }
                if (bag.Count > 1 && bag[bag.Count - 1] == _lastPhrase)
                    (bag[0], bag[bag.Count - 1]) = (bag[bag.Count - 1], bag[0]);
                _bags[phrases] = bag;
            }

            string pick = bag[bag.Count - 1];
            bag.RemoveAt(bag.Count - 1);
            if (string.IsNullOrEmpty(pick)) continue;
            if (!hasName && pick.Contains("{name}")) continue;

            _lastPhrase = pick;
            return pick;
        }
        return null;
    }

    string Fill(string phrase)
    {
        if (phrase.IndexOf('{') < 0) return phrase;
        var now = System.DateTime.Now;
        int h   = now.Hour;
        return phrase
            .Replace("{name}",     WelcomeScreen.ListenerName)
            .Replace("{count}",    _songCount.ToString())
            .Replace("{hour}",     HourLabel(h))
            .Replace("{latehour}", HourLabel(h))
            .Replace("{weekday}",  now.DayOfWeek.ToString().ToLowerInvariant())
            .Replace("{part}",     PartOfDay(h))
            .Replace("{thispart}", PartOfDay(h) == "night" ? "tonight" : "this " + PartOfDay(h))
            .Replace("{session}",  SessionLabel(_totalPlayTime));
    }

    static string PartOfDay(int h) =>
        h >= 5  && h < 12 ? "morning"   :
        h >= 12 && h < 17 ? "afternoon" :
        h >= 17 && h < 21 ? "evening"   : "night";

    static string SessionLabel(float seconds)
    {
        float m = seconds / 60f;
        if (m < 55f) return Mathf.Max(5, Mathf.RoundToInt(m / 5f) * 5) + " minutes";
        if (m < 90f) return "an hour";
        return Mathf.RoundToInt(m / 60f) + " hours";
    }

    // ── Phrase building ───────────────────────────────────────────────────────

    bool IsMoodPool(string[] pool)
    {
        foreach (var m in moods) if (m.phrases == pool) return true;
        return false;
    }

    // Wraps a pool line with an opener and/or a context tag. Returns it unchanged
    // when nothing fits, so the existing lines always still work on their own.
    string Build(string core, string[] tags)
    {
        if (!HasLetters(core)) return core;   // "!!!", "..."

        // Keep trailing punctuation at the very end: "what's next?" -> "what's next, Malik?"
        int end = core.Length;
        while (end > 0 && "!?.…".IndexOf(core[end - 1]) >= 0) end--;
        string body  = core.Substring(0, end).TrimEnd();
        string punct = core.Substring(end);
        if (body.Length == 0) return core;

        bool shout = IsShout(body);

        string tag = null;
        for (int i = 0; tags != null && i < tags.Length && tag == null; i++)
        {
            string t = Draw(tags);
            if (t != null && TagFits(t, core)) tag = t;
        }

        string[] openers = shout ? hypeOpeners : calmOpeners;
        string opener = Draw(openers);
        if (opener != null && StartsWithAny(body, calmOpeners, hypeOpeners)) opener = null;   // no "ok ok I feel this"

        // tag only / opener + tag / opener only
        float r = Random.value;
        bool useTag    = tag != null    && (r < 0.7f || opener == null);
        bool useOpener = opener != null && (r >= 0.45f || tag == null);
        if (!useTag && !useOpener) return core;

        string tagText = useTag ? Fill(tag) : "";
        if (useTag && !tagText.StartsWith(",")) tagText = " " + tagText;
        // Filled here so shouting doesn't turn {name} into {NAME}.
        string built = Fill((useOpener ? opener + " " : "") + body + tagText + punct);
        if (shout) built = built.ToUpperInvariant();

        return built.Length <= maxBuiltLength ? built : core;
    }

    bool TagFits(string tag, string core)
    {
        string lower = core.ToLowerInvariant();
        if (tag.Contains("{name}")    && (!WelcomeScreen.HasName || lower.Contains("{name}"))) return false;
        if (tag.Contains("{count}")   && _songCount < 3)        return false;
        if (tag.Contains("{session}") && _totalPlayTime < 600f) return false;

        bool timeTag = tag.Contains("{part}") || tag.Contains("{thispart}")
                    || tag.Contains("{weekday}") || tag.Contains("{latehour}");
        if (timeTag)
        {
            // Don't contradict a line that already has a time in it ("sunday morning feel").
            foreach (var w in new[] { "morning", "night", "evening", "sunday", "late", "day" })
                if (lower.Contains(w)) return false;
        }
        if (tag.Contains("{latehour}"))
        {
            int h = System.DateTime.Now.Hour;
            if (h >= 5 && h < 23) return false;
        }
        return true;
    }

    // Shuffle-bag draw for parts (doesn't count as the last spoken line).
    string Draw(string[] parts)
    {
        if (parts == null || parts.Length == 0) return null;
        if (!_bags.TryGetValue(parts, out var bag) || bag.Count == 0)
        {
            bag = new System.Collections.Generic.List<string>(parts);
            for (int i = bag.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (bag[i], bag[j]) = (bag[j], bag[i]);
            }
            _bags[parts] = bag;
        }
        string pick = bag[bag.Count - 1];
        bag.RemoveAt(bag.Count - 1);
        return string.IsNullOrEmpty(pick) ? null : pick;
    }

    static bool HasLetters(string s)
    {
        foreach (char c in s) if (char.IsLetter(c)) return true;
        return false;
    }

    static bool IsShout(string s)
    {
        int letters = 0;
        foreach (char c in s)
        {
            if (!char.IsLetter(c)) continue;
            if (char.IsLower(c)) return false;
            letters++;
        }
        return letters >= 2;
    }

    static bool StartsWithAny(string body, params string[][] lists)
    {
        string first = body.Split(' ')[0].ToLowerInvariant();
        foreach (var list in lists)
            foreach (var w in list)
                if (w != null && first == w.ToLowerInvariant()) return true;
        return false;
    }

    [ContextMenu("Preview built phrases")]
    void PreviewBuiltPhrases()
    {
        var sb = new System.Text.StringBuilder("Built phrase samples:\n");
        foreach (var m in moods)
            for (int i = 0; i < 4; i++)
            {
                string core  = PickPhrase(m.phrases);
                if (core == null) continue;
                string built = Build(core, m == moods[(int)Mood.Silence] ? silenceTags : contextTags);
                sb.Append($"[{m.label}] {Fill(core)}  ->  {Fill(built)}\n");
            }
        Debug.Log(sb.ToString());
    }

    static string HourLabel(int h) =>
        h == 0  ? "midnight" :
        h < 12  ? h + "am"   :
        h == 12 ? "noon"     :
                  (h - 12) + "pm";

    // ── Mood ──────────────────────────────────────────────────────────────────

    void TrackMood(float dt, bool musicPlaying)
    {
        Mood raw = GetCurrentMood();
        if (musicPlaying) _sessionMoodTime[(int)raw] += dt;

        if (!musicPlaying || _songPlayTime < moodWarmup) return;

        if (raw == _candidateMood) _candidateTime += dt;
        else { _candidateMood = raw; _candidateTime = 0f; }

        if (_candidateTime >= moodSettleTime && _candidateMood != _settledMood)
        {
            Mood previous = _settledMood;
            _settledMood = _candidateMood;
            _moodChanged = _settledMood != Mood.Silence;
            _moodShift   = previous != Mood.Silence && _settledMood != Mood.Silence
                         ? (int)_settledMood - (int)previous : 0;
        }
    }

    Mood GetCurrentMood()
    {
        if (!beatDetector)                       return _rawMood = Mood.Silence;
        if (!beatDetector.reactToMusic)          return _rawMood = Mood.Quiet;
        if (beatDetector.Energy < energySilence) return _rawMood = Mood.Silence;

        float vibe = beatDetector.VibeEnergy;
        float bpm  = beatDetector.BPM;

        Mood mood;
        if      (Above(vibe, vibeEscapeIntense, Mood.Intense))                   mood = Mood.Intense;
        else if (Above(vibe, vibeIntense, Mood.Intense) && bpm > bpmIntense)     mood = Mood.Intense;
        else if (Above(vibe, vibeHype, Mood.Hype))                               mood = Mood.Hype;
        else if (Above(vibe, vibeVibing, Mood.Vibing))                           mood = Mood.Vibing;
        else                                                                     mood = Mood.Quiet;

        return _rawMood = mood;
    }

    bool Above(float value, float threshold, Mood level) =>
        value > (_rawMood >= level ? threshold - moodHysteresis : threshold + moodHysteresis);

    // ── Session ───────────────────────────────────────────────────────────────

    void TrackSession(float dt, bool musicPlaying)
    {
        if (musicPlaying)
        {
            if (!_prevMusicPlaying)
            {
                CheckNewSession();
                if (!_musicWasPlaying || _quietTimer + MusicHold >= songGapSeconds)
                {
                    _songStartPending = true;
                    _songPlayTime     = 0f;
                    _songBpmRecorded  = false;
                    _songCount++;
                }
            }

            _quietTimer      = 0f;
            _pauseCommented  = false;
            _musicWasPlaying = true;
            _totalPlayTime  += dt;
            _songPlayTime   += dt;

            if (!_songBpmRecorded && _songPlayTime >= 30f && beatDetector && beatDetector.BPM > 0f)
            {
                _songBpmRecorded = true;
                RecordSongTempo(beatDetector.BPM);
            }
        }
        else
        {
            _quietTimer += dt;
            if (_musicWasPlaying && _quietTimer >= sessionEndSilence)
                EndSession();
        }

        _prevMusicPlaying = musicPlaying;
    }

    void EndSession()
    {
        if (_totalPlayTime >= minPlayTimeForEnd)
        {
            _moodHistory?.RecordSession(_totalPlayTime, _sessionMoodTime);
            if (_hasGreeted)
                Say(sessionEndPhrases, moods[(int)Mood.Vibing].bubbleType, greetingDuration, Priority.Event);
        }

        _musicWasPlaying      = false;
        _totalPlayTime        = 0f;
        _longSessionNotified  = false;
        _songStartPending     = false;
        _songCount            = 0;
        _songMilestoneIdx     = 0;
        _songBpms.Clear();
        _tempoStreakPending   = false;
        _tempoStreakAnnounced = false;
        _settledMood          = Mood.Silence;
        _candidateMood        = Mood.Silence;
        _candidateTime        = 0f;
        _moodChanged          = false;
        _moodShift            = 0;
        System.Array.Clear(_sessionMoodTime, 0, _sessionMoodTime.Length);
    }

    void RecordSongTempo(float bpm)
    {
        _songBpms.Add(bpm);
        if (_songBpms.Count > sameTempoSongs) _songBpms.RemoveAt(0);

        bool streak = _songBpms.Count >= sameTempoSongs;
        for (int i = 1; streak && i < _songBpms.Count; i++)
            if (Mathf.Abs(_songBpms[i] - _songBpms[0]) > sameTempoTolerance) streak = false;

        if (!streak) { _tempoStreakAnnounced = false; return; }
        if (!_tempoStreakAnnounced) _tempoStreakPending = true;
    }

    void CheckNewSession()
    {
        if (!_hasGreeted) return;

        string saved = PlayerPrefs.GetString("lastGreetingTime", "");
        if (string.IsNullOrEmpty(saved)) return;
        if (!System.DateTime.TryParse(saved, out System.DateTime last)) return;

        if ((System.DateTime.Now - last).TotalHours >= newSessionHours)
        {
            _hasGreeted           = false;
            _musicStartTimer      = 0f;
            _historyReactionFired = false;
        }
    }

    void UpdateMilestones(bool musicPlaying)
    {
        int hour = System.DateTime.Now.Hour;
        if (hour != _lastHour)
        {
            _lastHour = hour;
            if (_musicWasPlaying && _totalPlayTime > 60f)
                _pendingTimePool = hour == 0 ? midnightPhrases
                                 : hour >= 2 && hour <= 4 ? lateHourPhrases
                                 : null;
        }

        if (!musicPlaying || _isShowing) return;

        if (_pendingTimePool != null)
        {
            if (Say(_pendingTimePool, BubbleType.Thought, greetingDuration, Priority.Event)
                || _pendingTimePool.Length == 0)
                _pendingTimePool = null;
            return;
        }

        if (songMilestones != null && _songMilestoneIdx < songMilestones.Length
            && _songCount >= songMilestones[_songMilestoneIdx] && _songPlayTime >= 10f)
        {
            while (_songMilestoneIdx < songMilestones.Length && _songCount >= songMilestones[_songMilestoneIdx])
                _songMilestoneIdx++;
            Say(songCountPhrases, moods[(int)Mood.Vibing].bubbleType, greetingDuration, Priority.Event);
            return;
        }

        if (!_longSessionNotified && _totalPlayTime >= longSessionMinutes * 60f)
        {
            bool longer = _moodHistory != null
                       && _moodHistory.IsLongerThanUsual(_totalPlayTime)
                       && longerThanUsualPhrases.Length > 0;
            string[] pool = longer ? longerThanUsualPhrases : longSessionPhrases;
            _longSessionNotified = pool.Length == 0
                || Say(pool, moods[(int)Mood.Quiet].bubbleType, greetingDuration, Priority.Event);
            return;
        }

        if (!_historyReactionFired && _totalPlayTime >= 30f
            && _moodHistory != null && _moodHistory.HasHistory())
        {
            int      streak = _moodHistory.GetRecentStreak();
            string[] pool   = GetHistoryPhrasePool(streak);
            if (pool == null || pool.Length == 0) { _historyReactionFired = true; return; }

            int idx = Mathf.Clamp(streak, 0, moods.Length - 1);
            _historyReactionFired = Say(pool, moods[idx].bubbleType, greetingDuration, Priority.Event);
        }
    }

    string[] GetHistoryPhrasePool(int moodIndex) => (Mood)moodIndex switch
    {
        Mood.Quiet   => streakChillPhrases,
        Mood.Vibing  => streakVibingPhrases,
        Mood.Hype    => streakHypePhrases,
        Mood.Intense => streakHypePhrases,
        _            => null,
    };

    // ── Ambient talk ──────────────────────────────────────────────────────────

    void UpdateAmbient(bool musicPlaying)
    {
        if (_isShowing) return;

        if (musicPlaying)
        {
            if (_songStartPending && _songPlayTime > moodWarmup + moodSettleTime + 30f)
                _songStartPending = false;

            if (_sinceSpeech < minCooldown || _settledMood == Mood.Silence) return;

            bool songCue = _songStartPending && _songPlayTime >= moodWarmup + moodSettleTime
                        && _candidateMood == _settledMood;
            if (!(songCue || _moodChanged || _tempoStreakPending || _sinceSpeech >= _idleLimit)) return;

            MoodConfig config = moods[Mathf.Min((int)_settledMood, moods.Length - 1)];
            string[]   pool   = config.phrases;
            BubbleType type   = config.bubbleType;
            bool       tempo  = false;

            if (IsSulking)                              { pool = sulkPhrases; type = BubbleType.Normal; }
            else if (_tempoStreakPending)               { pool = sameTempoPhrases; tempo = true; }
            else if (_moodChanged && _moodShift >=  2)  pool = moodJumpUpPhrases;
            else if (_moodChanged && _moodShift <= -2)  pool = moodJumpDownPhrases;

            if (Say(pool, type, showDuration, Priority.Ambient))
            {
                _songStartPending = false;
                _moodChanged      = false;
                _moodShift        = 0;
                if (tempo) { _tempoStreakPending = false; _tempoStreakAnnounced = true; }
            }
            return;
        }

        if (_sleep && _sleep.State != SleepController.SleepState.Awake) return;

        if (!_pauseCommented && _musicWasPlaying && _totalPlayTime >= minPlayTimeForEnd
            && _quietTimer >= pauseCommentSeconds && _quietTimer < sessionEndSilence)
        {
            _pauseCommented = true;
            Say(pausePhrases, BubbleType.Thought, showDuration, Priority.Ambient);
            return;
        }

        if (_quietTimer >= silenceGracePeriod && _sinceSpeech >= _idleLimit)
        {
            if (Random.value <= silenceProbability) SayMood(Mood.Silence);
            else { _sinceSpeech = 0f; ResetIdleLimit(); }
        }
    }

    // ── Opening and greeting ──────────────────────────────────────────────────

    void UpdateOpening(float dt)
    {
        if (_hasOpened || !_bubble || openingPhrases.Length == 0) return;

        _openingTimer += dt;
        if (_openingTimer < openingDelay) return;

        _hasOpened = true;
        Say(openingPhrases, BubbleType.Thought, showDuration, Priority.Event);
    }

    void UpdateTimeGreeting(float dt, bool musicPlaying)
    {
        if (_hasGreeted || !_bubble) return;
        if (!_hasOpened || _isShowing) return;

        if (!musicPlaying) { _musicStartTimer = 0f; return; }

        _musicStartTimer += dt;
        if (_musicStartTimer < 1.5f) return;

        _hasGreeted = true;
        string[] phrases = GetTimePhrases();
        if (Say(phrases, moods[(int)Mood.Quiet].bubbleType, greetingDuration, Priority.Event))
        {
            PlayerPrefs.SetString("lastGreetingTime", System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            PlayerPrefs.Save();
        }
    }

    string[] GetTimePhrases()
    {
        var now  = System.DateTime.Now;
        int hour = now.Hour;

        if (_beenAWhile)     { _beenAWhile = false; return beenAWhilePhrases; }
        if (_remembersPoked) { _remembersPoked = false; PlayerPrefs.DeleteKey("pokedMad");    PlayerPrefs.Save(); return pokeRememberedPhrases; }
        if (_remembersHeld)  { _remembersHeld  = false; PlayerPrefs.DeleteKey("heldTooLong"); PlayerPrefs.Save(); return holdRememberedPhrases; }

        string[] holiday = GetHolidayPhrases(now);
        if (holiday != null) return holiday;

        if (now.DayOfWeek == System.DayOfWeek.Friday)   return fridayPhrases;
        if (now.DayOfWeek == System.DayOfWeek.Saturday) return saturdayPhrases;
        if (now.DayOfWeek == System.DayOfWeek.Sunday)   return sundayPhrases;
        if (now.DayOfWeek == System.DayOfWeek.Monday)   return mondayPhrases;

        if (hour >= 5  && hour < 12) return morningPhrases;
        if (hour >= 12 && hour < 18) return afternoonPhrases;
        if (hour >= 18 && hour < 22) return eveningPhrases;
        return lateNightPhrases;
    }

    string[] GetHolidayPhrases(System.DateTime now)
    {
        int m = now.Month, d = now.Day;
        if (m == 10 && d == 31)              return halloweenPhrases;
        if (m == 12 && (d == 24 || d == 25)) return christmasPhrases;
        if ((m == 12 && d == 31) || (m == 1 && d == 1)) return newYearPhrases;
        if (m == 2  && d == 14)              return valentinePhrases;
        return null;
    }

    // ── Reactions ─────────────────────────────────────────────────────────────

    public void TriggerDrop()
    {
        if (!enabled || !_hasGreeted || !IsMusicPlaying) return;
        if (Say(dropPhrases, moods[(int)Mood.Hype].bubbleType, showDuration, Priority.Reaction)
            && Random.value < afterDropChance)
        {
            _followUpPool  = afterDropPhrases;
            _followUpTimer = showDuration + Random.Range(1f, 2.5f);
        }
    }

    void UpdateFollowUp(float dt)
    {
        if (_followUpPool == null) return;
        _followUpTimer -= dt;
        if (_followUpTimer > 0f) return;

        if (_isShowing)
        {
            if (_followUpTimer < -5f) _followUpPool = null;
            return;
        }

        Say(_followUpPool, BubbleType.Normal, showDuration, Priority.Reaction);
        _followUpPool = null;
    }

    void UpdateVolumeReactions(bool musicPlaying)
    {
        if (_volumeWatcher == null) return;

        float vol   = _volumeWatcher.Volume;
        bool  muted = _volumeWatcher.IsMuted;

        // System mute toggled
        if (muted != _prevMuted)
        {
            _prevMuted = muted;
            if (muted && _musicWasPlaying)
                _hadMuteReaction = Say(mutedPhrases, BubbleType.Normal, showDuration, Priority.Reaction);
            else if (!muted && _hadMuteReaction)
            {
                _hadMuteReaction = false;
                Say(unmutedPhrases, BubbleType.Normal, showDuration, Priority.Reaction);
            }
        }

        // Volume change detection against a stable snapshot
        if (!muted)
        {
            bool moving = _prevVolume >= 0f && Mathf.Abs(vol - _prevVolume) > 0.005f;
            _volumeStableTime = moving ? 0f : _volumeStableTime + Time.deltaTime;

            if (_volumeSnapshot < 0f || _volumeStableTime >= 2f)
                _volumeSnapshot = vol;

            if (Mathf.Abs(vol - _volumeSnapshot) >= volumeJumpThreshold)
            {
                if (musicPlaying)
                    Say(vol > _volumeSnapshot ? volumeJumpPhrases : volumeDropPhrases,
                        BubbleType.Normal, showDuration, Priority.Reaction);
                _volumeSnapshot = vol;
            }
        }

        _prevVolume = vol;
    }

    // ── Interactions ──────────────────────────────────────────────────────────

    public void TriggerSpin(int spinCount)
    {
        if (!enabled) return;
        string[] pool = spinCount <= 1 ? spinFirstPhrases : spinRepeatPhrases;
        Say(pool, moods[(int)Mood.Hype].bubbleType, showDuration, Priority.Interaction);
    }

    public void TriggerHold()
    {
        if (!enabled) return;
        Say(holdPhrases, BubbleType.Normal, showDuration, Priority.Interaction);
    }

    public void TriggerPoke(int tier)
    {
        if (!enabled) return;
        string[]   pool    = tier >= 2 ? pokeMadPhrases : pokeAnnoyedPhrases;
        BubbleType bubType = tier >= 2 ? BubbleType.Hype : BubbleType.Normal;
        Say(pool, bubType, showDuration, Priority.Interaction);
        if (tier >= 2) _sulkUntil = Time.time + sulkMinutes * 60f;
    }

    // ── Calculator ────────────────────────────────────────────────────────────

    float _lastCalcComment = -999f;

    public void TriggerCalculatorOpen()
    {
        if (enabled) Say(calculatorOpenPhrases, BubbleType.Normal, showDuration, Priority.Interaction);
    }

    public void TriggerCalculatorDivideByZero()
    {
        if (enabled) Say(calculatorZeroPhrases, BubbleType.Hype, showDuration, Priority.Interaction);
    }

    public void TriggerCalculatorResult(double value)
    {
        if (!enabled || Time.time - _lastCalcComment < calculatorCooldown) return;

        double a = System.Math.Abs(value);
        string[] pool = value == 69 || value == 420 || value == 80085 ? calculatorFunnyPhrases
                      : a >= 1e9 ? calculatorBigPhrases
                      : null;
        if (pool != null && Say(pool, BubbleType.Normal, showDuration, Priority.Interaction))
            _lastCalcComment = Time.time;
    }

    // ── Checkers ──────────────────────────────────────────────────────────────

    float _lastCheckersComment = -999f;

    public void TriggerCheckers(CheckersEvent e)
    {
        if (!enabled) return;

        string[] pool;
        bool always = false;
        switch (e)
        {
            case CheckersEvent.Start:        pool = checkersStartPhrases;        always = true; break;
            case CheckersEvent.MelFirst:     pool = checkersMelFirstPhrases;     always = true; break;
            case CheckersEvent.MelWins:      pool = checkersMelWinsPhrases;      always = true; break;
            case CheckersEvent.YouWin:       pool = checkersYouWinPhrases;       always = true; break;
            case CheckersEvent.Draw:         pool = checkersDrawPhrases;         always = true; break;
            case CheckersEvent.MelCapture:   pool = checkersMelCapturePhrases;   break;
            case CheckersEvent.MelMultiJump: pool = checkersMelMultiJumpPhrases; break;
            case CheckersEvent.YouCapture:   pool = checkersYouCapturePhrases;   break;
            case CheckersEvent.MelKing:      pool = checkersMelKingPhrases;      break;
            case CheckersEvent.YouKing:      pool = checkersYouKingPhrases;      break;
            case CheckersEvent.MustJump:     pool = checkersMustJumpPhrases;     break;
            default: return;
        }
        if (!always && Time.time - _lastCheckersComment < checkersCooldown) return;

        var type = e == CheckersEvent.MelMultiJump || e == CheckersEvent.MelWins ? BubbleType.Hype : BubbleType.Normal;
        if (Say(pool, type, showDuration, Priority.Interaction))
            _lastCheckersComment = Time.time;
    }

    // ── Sleep ─────────────────────────────────────────────────────────────────

    public void TriggerYawn()
    {
        if (enabled) Say(yawnPhrases, BubbleType.Thought, showDuration, Priority.Ambient);
    }

    public void TriggerSleepTalk()
    {
        if (enabled) Say(sleepTalkPhrases, BubbleType.Thought, showDuration, Priority.Ambient);
    }

    public void TriggerWake(bool byMusic)
    {
        if (!enabled) return;
        if (!byMusic)          Say(wakeStartledPhrases, BubbleType.Normal, showDuration, Priority.Interaction);
        else if (_hasGreeted)  Say(wakeByMusicPhrases,  BubbleType.Normal, showDuration, Priority.Reaction);
    }

    // ── Positioning ───────────────────────────────────────────────────────────

    void UpdatePosition()
    {
        if (!_bubbleRect || !avatarHead || !Camera.main) return;

        Vector3 sp    = Camera.main.WorldToScreenPoint(avatarHead.position);
        float   halfW = Screen.width  * 0.5f;
        float   halfH = Screen.height * 0.5f;
        float   halfBH = 150f * BubbleScale;
        float   halfBW = 570f * BubbleScale;
        float   yDir  = (Screen.height - sp.y) >= sp.y ? 1f : -1f;
        float   dist  = yDir > 0f ? topDistance : bottomDistance;
        float   baseH = 150f * bubbleScale;
        float   reach = (baseH + dist) * AvatarSize.Value + (halfBH - baseH);
        _bubbleRect.localScale = Vector3.one * BubbleScale;

        float x = Mathf.Clamp(sp.x - halfW, -halfW + halfBW, halfW - halfBW);
        float y = Mathf.Clamp(
            sp.y - halfH + reach * yDir,
            -halfH + halfBH + 10f,
             halfH - halfBH - 10f);

        _bubbleRect.anchoredPosition = new Vector2(x, y);
    }
}
