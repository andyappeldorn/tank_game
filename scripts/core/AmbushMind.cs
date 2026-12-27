using System;

namespace TankGame.Core;

public enum AmbushStep
{
    /// <summary>Stands still at its hiding place and waits.</summary>
    Hidden,

    /// <summary>Drives to a place from where it can fire at the player.</summary>
    GoingToFire,

    /// <summary>Stands at such a place.</summary>
    Firing,

    /// <summary>Drives to a place that the player does not see.</summary>
    GoingToCover,

    /// <summary>Waits there.</summary>
    InCover,

    /// <summary>Drives back to its hiding place.</summary>
    Returning,
}

/// <summary>What a hiding enemy notices in one tick.</summary>
/// <param name="IsAlert">Whether it has seen the player or was hit, and has not given up on it since.</param>
/// <param name="SeesPlayer">Whether the player is in sight.</param>
/// <param name="CanReach">Whether the player is near enough to fire at, or soon will be when it drives on.</param>
/// <param name="IsNear">Whether the player is near enough to be noticed without sight.</param>
/// <param name="IsGone">Whether the player has driven past and away.</param>
public readonly record struct AmbushSenses(bool IsAlert, bool SeesPlayer, bool CanReach, bool IsNear, bool IsGone);

/// <summary>How a hiding enemy fights. Times are in seconds.</summary>
public sealed record AmbushValues
{
    /// <summary>How long it waits in cover, at random between the two.</summary>
    public float LeastCover { get; init; } = 0.8f;
    public float MostCover { get; init; } = 2.2f;

    /// <summary>How long it fights on without sight of the player before it returns, or notices again where a near one is.</summary>
    public float Quiet { get; init; } = 8f;

    /// <summary>How long it waits for a shot at a player in reach.</summary>
    public float ShotPatience { get; init; } = 4f;

    /// <summary>How long it waits at a firing place from where it cannot fire.</summary>
    public float EmptyPatience { get; init; } = 1.2f;

    /// <summary>How often it goes to cover after its shots, from 0 to 1. Otherwise it goes to another firing place.</summary>
    public float CoverShare { get; init; } = 0.75f;
}

/// <summary>
/// Decides what a hiding enemy does next: wait until something wakes it, then fire a shot or two, move, and fire again,
/// until the player is gone. Where it goes is up to <see cref="AmbushPlaces"/>, what it knows up to <see cref="EnemyMind"/>.
/// </summary>
public sealed class AmbushMind(AmbushValues values, Random random)
{
    // Tick lengths do not add up exactly.
    private const float Tolerance = 0.0001f;

    /// <summary>How long it keeps looking for a player that has driven past, such as after a hit from there.</summary>
    private const float GoneSeconds = 2f;

    private float _unseen;
    private float _waited;
    private float _cover;
    private int _shotsLeft;
    private bool _wasHit;

    public AmbushStep Step { get; private set; }

    public bool IsFighting => Step is not (AmbushStep.Hidden or AmbushStep.Returning);

    /// <summary>Counts the choices of a new place, so that the tank notices when it needs one for the same step again.</summary>
    public int Moves { get; private set; }

    /// <summary>Call every tick. Returns whether the tank notices at this moment where the player is, without seeing it.</summary>
    public bool Update(AmbushSenses senses, float delta)
    {
        bool wasHit = _wasHit;
        _wasHit = false;
        _unseen = senses.SeesPlayer ? 0f : _unseen + delta;
        if (!IsFighting)
        {
            if (!senses.IsAlert && !senses.IsNear)
            {
                return false;
            }

            _unseen = 0f;
            Go(wasHit ? AmbushStep.GoingToCover : AmbushStep.GoingToFire);
            return !senses.IsAlert;
        }

        bool isQuiet = _unseen >= values.Quiet - Tolerance;
        if ((senses.IsGone && _unseen >= GoneSeconds - Tolerance) || (!senses.IsNear && (isQuiet || !senses.IsAlert)))
        {
            Go(AmbushStep.Returning);
            return false;
        }

        _waited += delta;
        if (Step == AmbushStep.Firing)
        {
            float patience = senses.SeesPlayer && senses.CanReach ? values.ShotPatience : values.EmptyPatience;
            if (wasHit || _shotsLeft <= 0 || _waited >= patience - Tolerance)
            {
                Go(random.NextSingle() < values.CoverShare ? AmbushStep.GoingToCover : AmbushStep.GoingToFire);
            }
        }
        else if (Step == AmbushStep.GoingToFire && _shotsLeft <= 0)
        {
            Go(AmbushStep.GoingToCover);
        }
        else if (Step == AmbushStep.InCover)
        {
            if (wasHit)
            {
                Go(AmbushStep.GoingToCover);
            }
            else if (senses.SeesPlayer)
            {
                // The player has come around the corner.
                Fire();
            }
            else if (_waited >= _cover - Tolerance)
            {
                Go(AmbushStep.GoingToFire);
            }
        }

        if (isQuiet || !senses.IsAlert)
        {
            _unseen = 0f;
            return true;
        }

        return false;
    }

    public void CountShot()
    {
        _shotsLeft--;
        _waited = 0f;
    }

    public void FeelHit() => _wasHit = true;

    /// <summary>Call when the tank is where it was going.</summary>
    public void Arrive()
    {
        switch (Step)
        {
            case AmbushStep.GoingToFire:
                Fire();
                break;
            case AmbushStep.GoingToCover:
                TakeCover();
                break;
            case AmbushStep.Returning:
                Step = AmbushStep.Hidden;
                break;
        }
    }

    /// <summary>
    /// Call when there is no place to go to, or something is in the way there. The tank stays for a moment, and does
    /// what it can from where it is.
    /// </summary>
    public void GiveUpPlace()
    {
        if (Step == AmbushStep.GoingToFire)
        {
            TakeCover();
        }
        else if (Step == AmbushStep.GoingToCover)
        {
            Fire();
        }
    }

    private void Go(AmbushStep step)
    {
        Step = step;
        Moves++;
        if (step == AmbushStep.GoingToFire)
        {
            _shotsLeft = random.Next(1, 3);
        }
    }

    private void Fire()
    {
        // Shots on the way to cover were not counted against the next ones.
        _shotsLeft = Step == AmbushStep.GoingToFire ? _shotsLeft : random.Next(1, 3);
        Step = AmbushStep.Firing;
        _waited = 0f;
    }

    private void TakeCover()
    {
        Step = AmbushStep.InCover;
        _waited = 0f;
        _cover = float.Lerp(values.LeastCover, values.MostCover, random.NextSingle());
    }
}
