using UnityEngine;

// Drowsy, then asleep, after a while with no music; wakes on music or being picked up.
public class SleepController : MonoBehaviour
{
    public enum SleepState { Awake, Drowsy, Asleep }

    [Header("References")]
    public BeatDetector    beatDetector;
    public BlinkController face;
    public HeadTilt        headTilt;
    public IdleFloat       idleFloat;
    public AvatarSpeech    speech;
    [Tooltip("Scaled slightly during a yawn stretch.")]
    public Transform       body;

    [Header("Timing")]
    [Tooltip("Seconds with no music and no interaction before getting drowsy.")]
    [Range(10f, 900f)]  public float drowsyAfter     = 120f;
    [Tooltip("Seconds with no music and no interaction before falling asleep.")]
    [Range(20f, 1800f)] public float sleepAfter      = 300f;
    [Range(5f, 120f)]   public float minYawnGap      = 25f;
    [Range(5f, 180f)]   public float maxYawnGap      = 50f;
    [Range(10f, 300f)]  public float minSleepTalkGap = 40f;
    [Range(10f, 600f)]  public float maxSleepTalkGap = 90f;
    [Range(0f, 1f)]     public float wakeYawnChance  = 0.6f;

    [Header("Pose")]
    [Tooltip("Head pitch when fully asleep. Positive = chin down.")]
    [Range(-40f, 40f)]  public float droopPitch   = 7f;
    [Range(-20f, 20f)]  public float droopTilt    = 7f;
    [Tooltip("How far into the sleeping pose the head sinks while drowsy.")]
    [Range(0f, 1f)]     public float drowsyDroop  = 0.3f;
    [Tooltip("Head pitch at the peak of a yawn. Negative = looking up.")]
    [Range(-40f, 40f)]  public float yawnPitch    = -14f;
    [Range(0f, 0.15f)]  public float yawnStretch  = 0.04f;
    [Range(0.5f, 5f)]   public float yawnDuration = 2.4f;
    [Header("Happy Nod")]
    [Tooltip("Head nods after the welcome card is done.")]
    [Range(0f, 30f)]    public float nodAngle    = 12f;
    [Range(0.4f, 3f)]   public float nodDuration = 1.4f;
    [Range(1f, 5f)]     public float nodCount    = 2.5f;

    [Tooltip("Seconds to sink into the sleeping pose.")]
    [Range(0.5f, 10f)]  public float sinkTime     = 3f;
    [Tooltip("Seconds to snap back up when woken.")]
    [Range(0.1f, 3f)]   public float wakeTime     = 0.5f;

    public SleepState State => _state;
    public bool IsYawning   => _yawnT >= 0f;

    SleepState _state;
    float      _idleTime;
    float      _nextYawn;
    float      _nextSleepTalk;
    float      _droop;
    float      _yawnT = -1f;
    float      _nodT  = -1f;
    bool       _yawnOnWake;
    Vector3    _baseScale = Vector3.one;

    void Start()
    {
        if (body) _baseScale = body.localScale;
    }

    void Update()
    {
        float dt    = Time.deltaTime;
        bool  music = beatDetector && beatDetector.Energy > 0.01f;
        bool  busy  = AvatarDrag.IsDragging || SettingsUI.PanelOpen || WelcomeScreen.IsOpen
                   || ActivitiesMenu.IsOpen || CalculatorPopup.IsOpen || CheckersPopup.IsOpen;

        if (music || busy)
        {
            if (_state != SleepState.Awake) WakeUp(music);
            _idleTime = 0f;
        }
        else
        {
            _idleTime += dt;
        }

        switch (_state)
        {
            case SleepState.Awake:
                if (_idleTime >= drowsyAfter)
                {
                    _state    = SleepState.Drowsy;
                    _nextYawn = Random.Range(2f, 6f);
                }
                break;

            case SleepState.Drowsy:
                if (_idleTime >= sleepAfter) { FallAsleep(); break; }
                _nextYawn -= dt;
                if (_nextYawn <= 0f && !IsYawning)
                {
                    StartYawn();
                    _nextYawn = Random.Range(minYawnGap, maxYawnGap);
                }
                break;

            case SleepState.Asleep:
                _nextSleepTalk -= dt;
                if (_nextSleepTalk <= 0f)
                {
                    speech?.TriggerSleepTalk();
                    _nextSleepTalk = Random.Range(minSleepTalkGap, maxSleepTalkGap);
                }
                break;
        }

        if (_yawnOnWake && _droop < 0.15f)
        {
            _yawnOnWake = false;
            StartYawn();
        }

        UpdatePose(dt);
    }

    void OnEnable() => WelcomeScreen.Finished += OnWelcomeFinished;

    void OnDisable()
    {
        WelcomeScreen.Finished -= OnWelcomeFinished;
        _nodT = -1f;
        ApplyPose(0f, 0f, false);
    }

    void OnWelcomeFinished(string name) => Nod();

    // A few quick happy nods with eyes squeezed shut.
    public void Nod()
    {
        if (_state != SleepState.Awake) WakeUp(false);
        _nodT = 0f;
    }

    [ContextMenu("Debug: happy nod")]
    void DebugNod() => Nod();

    [ContextMenu("Debug: get drowsy now")]
    void DebugDrowsy() => _idleTime = Mathf.Max(_idleTime, drowsyAfter);

    [ContextMenu("Debug: fall asleep now")]
    void DebugSleep() => _idleTime = Mathf.Max(_idleTime, sleepAfter);

    [ContextMenu("Debug: yawn")]
    void DebugYawn() => StartYawn();

    // ── State changes ─────────────────────────────────────────────────────────

    void FallAsleep()
    {
        _state         = SleepState.Asleep;
        _yawnT         = -1f;
        _nextSleepTalk = Random.Range(6f, 12f);
    }

    void WakeUp(bool byMusic)
    {
        bool wasAsleep = _state == SleepState.Asleep;
        _state    = SleepState.Awake;
        _idleTime = 0f;

        if (!wasAsleep) return;
        speech?.TriggerWake(byMusic);
        _yawnOnWake = Random.value < wakeYawnChance;
    }

    void StartYawn()
    {
        _yawnT = 0f;
        speech?.TriggerYawn();
    }

    // ── Pose ──────────────────────────────────────────────────────────────────

    void UpdatePose(float dt)
    {
        float target = _state == SleepState.Asleep ? 1f
                     : _state == SleepState.Drowsy ? drowsyDroop
                     : 0f;
        float speed  = target < _droop ? 1f / wakeTime : 1f / sinkTime;
        _droop = Mathf.MoveTowards(_droop, target, dt * speed);

        float yawn = 0f;
        if (_yawnT >= 0f)
        {
            _yawnT += dt / yawnDuration;
            if (_yawnT >= 1f) _yawnT = -1f;
            else              yawn = YawnCurve(_yawnT);
        }

        ApplyPose(_droop, yawn, _state == SleepState.Asleep);
        ApplyNod(dt);
    }

    void ApplyNod(float dt)
    {
        if (_nodT < 0f) return;
        _nodT += dt / nodDuration;
        if (_nodT >= 1f) { _nodT = -1f; return; }

        float env   = Mathf.Sin(_nodT * Mathf.PI);
        float pitch = -nodAngle * Mathf.Sin(_nodT * nodCount * Mathf.PI * 2f) * (1f - _nodT * 0.6f);
        if (headTilt)
        {
            headTilt.poseOffset.x += pitch;
            headTilt.mouseInfluenceScale = Mathf.Min(headTilt.mouseInfluenceScale, 1f - env);
        }
        if (face) face.forceEyesClosed |= _nodT > 0.3f && _nodT < 0.6f;
    }

    static float YawnCurve(float t)
    {
        if (t < 0.3f) return Mathf.SmoothStep(0f, 1f, t / 0.3f);
        if (t < 0.6f) return 1f;
        return Mathf.SmoothStep(1f, 0f, (t - 0.6f) / 0.4f);
    }

    void ApplyPose(float droop, float yawn, bool asleep)
    {
        if (headTilt)
        {
            headTilt.poseOffset = new Vector3(
                droopPitch * droop * (1f - yawn) + yawnPitch * yawn,
                0f,
                droopTilt  * droop * (1f - yawn));
            headTilt.mouseInfluenceScale = 1f - Mathf.Clamp01(Mathf.Max(droop * 2.5f, yawn));
        }

        if (face)
        {
            face.forceEyesClosed    = asleep || yawn > 0.35f;
            face.blinkDurationScale = _state == SleepState.Drowsy ? 3f : 1f;
        }

        if (idleFloat)
        {
            idleFloat.speedScale     = Mathf.Lerp(1f, 0.45f, droop);
            idleFloat.amplitudeScale = Mathf.Lerp(1f, 1.4f,  droop);
        }

        if (body)
        {
            Vector3 s = _baseScale * AvatarSize.Value;
            body.localScale = new Vector3(
                s.x * (1f - yawnStretch * 0.4f * yawn),
                s.y * (1f + yawnStretch * yawn),
                s.z);
        }
    }
}
