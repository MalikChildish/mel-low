using UnityEngine;

// Drop = the bass falls away for a few seconds, then comes back in.
public class BeatReactions : MonoBehaviour
{
    [Header("References")]
    public BeatDetector  beatDetector;
    [SerializeField] AvatarSpeech _avatarSpeech;

    [Header("Drop Detection")]
    [Tooltip("The hit must reach this fraction of the bass level from before the breakdown.")]
    [Range(0.5f, 2f)]  public float hitLevel            = 0.9f;
    [Tooltip("Seconds the long-term bass level averages over.")]
    [Range(2f, 20f)]   public float baselineSeconds     = 8f;
    [Tooltip("During the breakdown, bass must sit below this fraction of the long-term level.")]
    [Range(0.1f, 0.9f)] public float breakdownRatio     = 0.5f;
    [Tooltip("Minimum length of the breakdown before a hit counts as a drop.")]
    [Range(0.5f, 10f)] public float minBreakdownSeconds = 3f;
    [Tooltip("The hit must land within this many seconds of the breakdown ending.")]
    [Range(0.2f, 3f)]  public float hitWindowSeconds    = 1f;
    [Tooltip("Minimum seconds between drop reactions.")]
    [Range(10f, 180f)] public float minDropInterval     = 45f;
    [Tooltip("The track must have been at least this energetic recently.")]
    [Range(0f, 1f)]    public float minVibeEnergy       = 0.55f;
    [Range(0f, 0.1f)]  public float minBassThreshold    = 0.05f;

    float _shortBass;
    float _baseline;
    float _recentVibe;
    float _breakdownRun;
    float _lastBreakdown;
    float _sinceBreakdownEnd = 999f;
    float _sinceDrop         = 999f;
    float _lastSound         = -999f;

    void Update()
    {
        if (!beatDetector) return;

        float dt   = Time.deltaTime;
        float bass = beatDetector.BassEnergy;

        _shortBass   = Mathf.Lerp(_shortBass, bass, dt * 8f);
        if (_breakdownRun <= 0f)
            _baseline = Mathf.Lerp(_baseline, bass, dt / baselineSeconds);
        _sinceDrop  += dt;

        float vibeDecay = _breakdownRun > 0f ? 0f : 0.01f;
        _recentVibe = Mathf.Max(beatDetector.VibeEnergy, _recentVibe - dt * vibeDecay);

        if (beatDetector.Energy >= 0.01f) _lastSound = Time.time;
        if (Time.time - _lastSound > 0.75f)
        {
            _breakdownRun      = 0f;
            _lastBreakdown     = 0f;
            _sinceBreakdownEnd = 999f;
            return;
        }

        if (_shortBass < _baseline * breakdownRatio)
        {
            _breakdownRun += dt;
        }
        else if (_breakdownRun > 0f)
        {
            _lastBreakdown     = _breakdownRun;
            _breakdownRun      = 0f;
            _sinceBreakdownEnd = 0f;
        }
        else
        {
            _sinceBreakdownEnd += dt;
        }

        bool afterBreakdown = _lastBreakdown >= minBreakdownSeconds
                           && _sinceBreakdownEnd <= hitWindowSeconds;

        if (afterBreakdown
            && _sinceDrop >= minDropInterval
            && _shortBass > _baseline * hitLevel
            && _shortBass > minBassThreshold
            && _recentVibe > minVibeEnergy)
        {
            _sinceDrop     = 0f;
            _lastBreakdown = 0f;
            _avatarSpeech?.TriggerDrop();
        }
    }
}
