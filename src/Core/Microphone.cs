namespace Spire2Voice;

internal enum TalkMode { Hold, Toggle, Listen }

/// <summary>Consumes physical edges. Losing any prerequisite invalidates the prior press.</summary>
internal sealed class Microphone
{
    public TalkMode Mode { get; private set; }
    public bool Live { get; private set; }
    public int Generation { get; private set; }
    private bool held;
    private bool requireRelease;

    public void RequireRelease()
    {
        Stop();
        requireRelease = true;
    }

    public void SetMode(TalkMode mode)
    {
        Stop();
        Mode = mode;
    }

    public void Stop()
    {
        if (Live) Generation++;
        Live = false;
    }

    public void Update(bool pressed, bool permitted)
    {
        // Some window managers synthesize a key-up while unfocused, then
        // reassert the held key on focus return. Only trust a focused release.
        if (requireRelease)
        {
            if (permitted && !pressed) requireRelease = held = false;
            return;
        }
        bool rising = pressed && !held;
        held = pressed;
        if (!permitted || Mode == TalkMode.Listen || (!pressed && Mode == TalkMode.Hold))
            Stop();
        else if (rising)
        {
            if (Live) Stop();
            else Live = true;
        }
    }
}
