namespace PetCore;

/// <summary>
/// Moves the pet after the cursor like a dog on a loose lead: it sets off only once the cursor is far away, stops
/// beside it, and never backs off, so it can always be clicked.
/// </summary>
public sealed class Follower
{
    private const double Quickness = 6; // higher closes the gap faster

    public double X { get; private set; }
    public double Y { get; private set; }
    public bool Moving { get; private set; }

    public void Place(double x, double y) => (X, Y, Moving) = (x, y, false);

    /// <param name="near">Distance to stop at.</param>
    /// <param name="far">Distance that makes it set off.</param>
    /// <param name="area">Where the pet's centre may come to rest: the cursor's screen, less half the pet.</param>
    /// <returns>True if it moved.</returns>
    public bool Step(double cursorX, double cursorY, double near, double far,
        (double Left, double Top, double Right, double Bottom) area, double seconds)
    {
        double dx = X - cursorX, dy = Y - cursorY, distance = Math.Sqrt(dx * dx + dy * dy);
        if (!Moving && distance <= far) return false;

        var pull = distance <= near ? 1 : near / distance;
        var targetX = Math.Clamp(cursorX + dx * pull, area.Left, Math.Max(area.Left, area.Right));
        var targetY = Math.Clamp(cursorY + dy * pull, area.Top, Math.Max(area.Top, area.Bottom));
        double gapX = targetX - X, gapY = targetY - Y;
        Moving = gapX * gapX + gapY * gapY > 1;
        if (!Moving) return false;

        var share = 1 - Math.Exp(-Quickness * Math.Min(seconds, .1));
        X += gapX * share;
        Y += gapY * share;
        return true;
    }
}
