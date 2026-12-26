namespace QingTie.Services;

public enum TapDecision
{
    Pass,
    Swallow,
    Trigger
}

/// <summary>
/// Pure state machine for detecting two consecutive taps of one key.
/// Keeping this separate from the Win32 hook makes the edge cases easy to test.
/// </summary>
public sealed class DoubleTapDetector
{
    private int _triggerVk;
    private int _thresholdMs;
    private bool _triggerIsDown;
    private bool _awaitingSecondDown;
    private bool _suppressTriggerUp;
    private bool _firstTapInvalidated;
    private long _firstDownAt;

    public DoubleTapDetector(int triggerVk, int thresholdMs)
    {
        Configure(triggerVk, thresholdMs);
    }

    public void Configure(int triggerVk, int thresholdMs)
    {
        _triggerVk = triggerVk;
        _thresholdMs = Math.Clamp(thresholdMs, 100, 2000);
        Reset();
    }

    public void Reset()
    {
        _triggerIsDown = false;
        _awaitingSecondDown = false;
        _suppressTriggerUp = false;
        _firstTapInvalidated = false;
        _firstDownAt = 0;
    }

    public TapDecision OnKeyDown(int virtualKey, bool injected, long nowMs)
    {
        if (injected)
        {
            return TapDecision.Pass;
        }

        if (virtualKey == _triggerVk)
        {
            if (_triggerIsDown)
            {
                // Windows auto-repeat. Swallow repeats of the second tap only.
                if (_suppressTriggerUp)
                {
                    return TapDecision.Swallow;
                }

                // A held key is not a deliberate tap, even if Windows is set
                // to a very short repeat delay.
                _firstTapInvalidated = true;
                return TapDecision.Pass;
            }

            if (_awaitingSecondDown && nowMs - _firstDownAt <= _thresholdMs)
            {
                _awaitingSecondDown = false;
                _triggerIsDown = true;
                _suppressTriggerUp = true;
                _firstTapInvalidated = false;
                return TapDecision.Trigger;
            }

            _triggerIsDown = true;
            _firstDownAt = nowMs;
            _awaitingSecondDown = false;
            _suppressTriggerUp = false;
            _firstTapInvalidated = false;
            return TapDecision.Pass;
        }

        if (_awaitingSecondDown)
        {
            _awaitingSecondDown = false;
        }

        if (_triggerIsDown)
        {
            _firstTapInvalidated = true;
        }

        return TapDecision.Pass;
    }

    public TapDecision OnKeyUp(int virtualKey, bool injected, long nowMs)
    {
        if (injected || virtualKey != _triggerVk || !_triggerIsDown)
        {
            return TapDecision.Pass;
        }

        _triggerIsDown = false;

        if (_suppressTriggerUp)
        {
            _suppressTriggerUp = false;
            _awaitingSecondDown = false;
            return TapDecision.Swallow;
        }

        _awaitingSecondDown = !_firstTapInvalidated && nowMs - _firstDownAt <= _thresholdMs;
        _firstTapInvalidated = false;
        return TapDecision.Pass;
    }
}
