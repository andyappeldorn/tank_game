using System.Numerics;

namespace TankGame.Core;

public enum EnemyState
{
    /// <summary>Drives around the map and knows nothing about the player.</summary>
    Patrol,

    /// <summary>Sees the player, or saw it a short while ago.</summary>
    Chase,

    /// <summary>Lost the player or was hit, and looks around the last known position.</summary>
    Search,
}

/// <summary>
/// Decides what an enemy does from what it has seen and felt. X and Y stand for the world's X and Z.
/// </summary>
/// <param name="reactionSeconds">How long the player must stay in sight before the enemy reacts.</param>
/// <param name="chaseSeconds">See <see cref="ChaseSeconds"/>.</param>
/// <param name="lookSeconds">How long it looks around once it is at the last known position.</param>
/// <param name="searchSeconds">The longest a search takes, including the way there.</param>
public sealed class EnemyMind(float reactionSeconds, float chaseSeconds, float lookSeconds, float searchSeconds)
{
    // Tick lengths do not add up exactly.
    private const float Tolerance = 0.0001f;

    private float _seen;
    private float _blind;

    /// <summary>How long ago the player came back into sight during this chase. Endless when it never left.</summary>
    private float _back;

    private float _looked;
    private float _searched;

    /// <summary>How long a chase goes on without sight of the player. May change at any time, also during a chase.</summary>
    public float ChaseSeconds { get; set; } = chaseSeconds;

    /// <summary>How long the player must be back in sight, without a break, before the enemy may fire. May change at any time.</summary>
    public float ReturnSeconds { get; set; }

    public EnemyState State { get; private set; }

    /// <summary>Where the player was last seen, or where the last shot came from. Only meaningful outside patrol.</summary>
    public Vector2 LastKnown { get; private set; }

    /// <summary>Whether the enemy chases without seeing the player.</summary>
    public bool IsBlind => State == EnemyState.Chase && _seen == 0f;

    /// <summary>
    /// Whether the enemy is ready to fire at the player it sees. The first sighting has had its reaction time and
    /// needs no more. Losing sight for a single tick already starts the wait again.
    /// </summary>
    public bool IsReadyToFire => State == EnemyState.Chase && !IsBlind && _back >= ReturnSeconds - Tolerance;

    /// <summary>Whether a search has got to the last known position, or as near as it can.</summary>
    public bool IsLookingAround { get; private set; }

    /// <summary>Call every tick with the player's position, or null when the player is not in sight.</summary>
    public void Update(Vector2? player, float delta)
    {
        bool wasBlind = IsBlind;
        _seen = player is null ? 0f : _seen + delta;

        if (player is { } position && (State == EnemyState.Chase || _seen >= reactionSeconds - Tolerance))
        {
            _back = State != EnemyState.Chase ? float.PositiveInfinity : wasBlind ? 0f : _back + delta;
            State = EnemyState.Chase;
            _blind = 0f;
            LastKnown = position;
        }
        else if (State == EnemyState.Chase)
        {
            _blind += delta;
            if (_blind >= ChaseSeconds - Tolerance)
            {
                Search(LastKnown);
            }
        }
        else if (State == EnemyState.Search)
        {
            _searched += delta;
            _looked += IsLookingAround ? delta : 0f;
            if (_looked >= lookSeconds - Tolerance || _searched >= searchSeconds - Tolerance)
            {
                State = EnemyState.Patrol;
            }
        }
    }

    /// <summary>
    /// A shot from the player hit. An enemy that already sees the player learns nothing from it. One that chases
    /// without sight learns where the shot came from, but gets no more time.
    /// </summary>
    public void FeelHit(Vector2 origin)
    {
        if (IsBlind)
        {
            LastKnown = origin;
        }
        else if (State != EnemyState.Chase)
        {
            Search(origin);
        }
    }

    /// <summary>Gives up on the player at once. It takes the reaction time again to notice it.</summary>
    public void Forget()
    {
        State = EnemyState.Patrol;
        _seen = 0f;
    }

    /// <summary>Call when a search has got as near to the last known position as it can.</summary>
    public void ArriveAtLastKnown() => IsLookingAround = State == EnemyState.Search;

    private void Search(Vector2 position)
    {
        State = EnemyState.Search;
        LastKnown = position;
        IsLookingAround = false;
        _looked = 0f;
        _searched = 0f;
    }
}
