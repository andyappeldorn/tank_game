namespace TankGame.Core;

/// <summary>Notices when a tank on a route has stopped getting anywhere, whatever the reason.</summary>
public sealed class ProgressWatch(float patienceSeconds)
{
    // Smaller gains do not count, so creeping along an obstacle is noticed too.
    private const float LeastGain = 0.05f;

    private int _leg;
    private float _best = float.PositiveInfinity;
    private float _waited;

    /// <summary>
    /// Reports the current leg of the route and the time still needed to finish it. Returns whether
    /// nothing has improved for longer than the patience.
    /// </summary>
    public bool IsStuck(int leg, float secondsToNextPoint, float delta)
    {
        if (leg != _leg || secondsToNextPoint < _best - LeastGain)
        {
            _leg = leg;
            _best = secondsToNextPoint;
            _waited = 0f;
            return false;
        }

        _waited += delta;
        return _waited >= patienceSeconds;
    }
}
