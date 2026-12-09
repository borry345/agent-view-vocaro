using AgentView.Core.Time;

namespace AgentView.TestKit;

/// <summary>Manually driven IClockSource for deterministic tests (R6).</summary>
public sealed class FakeClock : IClockSource
{
    /// <summary>Creates a clock at the given wall (epoch ms) and monotonic (ms) values.</summary>
    public FakeClock(long wallMs = 0, long monoMs = 0)
    {
        Wall = wallMs;
        Mono = monoMs;
    }

    /// <summary>Current wall value returned by WallMs.</summary>
    public long Wall { get; set; }

    /// <summary>Current monotonic value returned by MonoMs.</summary>
    public long Mono { get; set; }

    /// <summary>Returns Wall.</summary>
    public long WallMs() => Wall;

    /// <summary>Returns Mono.</summary>
    public long MonoMs() => Mono;

    /// <summary>Advances both clocks by ms.</summary>
    public void Advance(long ms)
    {
        Wall += ms;
        Mono += ms;
    }
}
