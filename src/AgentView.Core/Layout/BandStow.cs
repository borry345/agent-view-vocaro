using System;
using AgentView.Core.Types;

namespace AgentView.Core.Layout;

/// <summary>R56: what a press-and-drag does. The axis is fixed once by the first movement past the drag threshold.</summary>
public static class BandStow
{
    /// <summary>
    /// Out: horizontal right stows, vertical moves unless locked, a click does nothing. In: a click on the handle or a leftward
    /// drag brings it back, vertical moves the handle unless locked. The peek alert only brings it back by a leftward drag.
    /// Equal distances count as vertical.
    /// </summary>
    public static StowAction Decide(BandStowInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        bool horizontal = Math.Abs(input.Dx) > Math.Abs(input.Dy);

        if (!input.Stowed)
        {
            if (input.IsClick)
            {
                return StowAction.None;
            }

            if (horizontal)
            {
                return input.Dx > 0 ? StowAction.Stow : StowAction.None;
            }

            return input.Locked ? StowAction.None : StowAction.Move;
        }

        if (input.OnPeek)
        {
            return !input.IsClick && horizontal && input.Dx < 0 ? StowAction.Unstow : StowAction.None;
        }

        if (input.IsClick)
        {
            return StowAction.Unstow;
        }

        if (horizontal)
        {
            return input.Dx < 0 ? StowAction.Unstow : StowAction.None;
        }

        return input.Locked ? StowAction.None : StowAction.Move;
    }
}
