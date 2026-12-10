using System.Windows;

namespace AgentView.App.Desktop;

/// <summary>Size of one character's window and where the art and the feet are in it (DIP).</summary>
internal sealed record ActorLayout(double Width, double Height, double FootX, double FootY, Rect Art)
{
    /// <summary>
    /// The art canvas scaled to displayHeight with a margin on every side (hair swings out of the canvas); the foot is the
    /// root pivot of the character.
    /// </summary>
    internal static ActorLayout For(double canvasW, double canvasH, double rootX, double rootY, double displayHeight, double marginRatio)
    {
        double scale = displayHeight / canvasH;
        double margin = displayHeight * marginRatio;
        var art = new Rect(margin, margin, canvasW * scale, displayHeight);
        return new ActorLayout(art.Width + (2 * margin), displayHeight + (2 * margin), margin + (rootX * scale), margin + (rootY * scale), art);
    }
}
