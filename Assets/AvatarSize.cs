using UnityEngine;

public static class AvatarSize
{
    public const float Min = 0.5f;
    public const float Max = 1.5f;
    const string Key = "avatarSize";

    static float _value = -1f;

    public static float Value
    {
        get
        {
            if (_value < 0f) _value = Mathf.Clamp(PlayerPrefs.GetFloat(Key, 1f), Min, Max);
            return _value;
        }
        set
        {
            _value = Mathf.Clamp(value, Min, Max);
            PlayerPrefs.SetFloat(Key, _value);
        }
    }
}
