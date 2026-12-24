using System.Numerics;

namespace TankGame.Core;

public enum EnemyState
{
    /// <summary>Drives around the map and knows nothing about the player.</summary>
    Patrol,

    /// <summary>Sees the player.</summary>
    Chase,

    /// <summary>Lost the player or was hit, and looks around the last known position.</summary>
    Search,
}

/// <summary>
/// Decides what an enemy does from what it has seen and felt. X and Y stand for the world's X and Z.
/// </summary>
/// <param name="reactionSeconds">How long the player must stay in sight before the enemy reacts.</param>
/// <param name="lookSeconds">How long it looks around once it is at the last known position.</param>
/// <param name="searchSeconds">The longest a search takes, including the way there.</param>
public sealed class EnemyMind(float reactionSeconds, float lookSeconds, float searchSeconds)
{
    // Tick lengths do not add up exactly.
    private const float Tolerance = 0.0001f;

    private float _seen;
    private float _looked;
    private float _searched;

    public EnemyState State { get; private set; }

    /// <summary>Where the player was last seen, or where the last shot came from. Only meaningful outside patrol.</summary>
    public Vector2 LastKnown { get; private set; }

    /// <summary>Whether a search has got to the last known position, or as near as it can.</summary>
    public bool IsLookingAround { get; private set; }

    /// <summary>Call every tick with the player's position, or null when the player is not in sight.</summary>
    public void Update(Vector2? player, float delta)
    {
        _seen = player is null ? 0f : _seen + delta;

        if (player is { } position && (State == EnemyState.Chase || _seen >= reactionSeconds - Tolerance))
        {
            State = EnemyState.Chase;
            LastKnown = position;
        }
        else if (State == EnemyState.Chase)
        {
            Search(LastKnown);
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

    /// <summary>A shot from the player hit. An enemy that already sees the player learns nothing from it.</summary>
    public void FeelHit(Vector2 origin)
    {
        if (State != EnemyState.Chase)
        {
            Search(origin);
        }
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
