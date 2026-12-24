using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class EnemyMindTests
{
    private const float Tick = 0.1f;
    private static readonly Vector2 Seen = new(3f, 4f);
    private static readonly Vector2 Elsewhere = new(-5f, 1f);

    private readonly EnemyMind _mind = new(reactionSeconds: 0.5f, lookSeconds: 2f, searchSeconds: 6f);

    [Fact]
    public void KeepsPatrollingWhenNothingIsSeen()
    {
        Update(null, ticks: 100);
        Assert.Equal(EnemyState.Patrol, _mind.State);
    }

    [Fact]
    public void ChasesOnceThePlayerWasSeenForTheReactionTime()
    {
        Update(Seen, ticks: 4);
        Assert.Equal(EnemyState.Patrol, _mind.State);
        Update(Seen, ticks: 1);
        Assert.Equal(EnemyState.Chase, _mind.State);
        Assert.Equal(Seen, _mind.LastKnown);
    }

    [Fact]
    public void AGlimpseShorterThanTheReactionTimeIsForgotten()
    {
        Update(Seen, ticks: 4);
        Update(null, ticks: 1);
        Update(Seen, ticks: 4);
        Assert.Equal(EnemyState.Patrol, _mind.State);
    }

    [Fact]
    public void SearchesWhereThePlayerWasLastSeen()
    {
        StartChase();
        Update(Elsewhere, ticks: 1);
        Update(null, ticks: 1);
        Assert.Equal(EnemyState.Search, _mind.State);
        Assert.Equal(Elsewhere, _mind.LastKnown);
        Assert.False(_mind.IsLookingAround);
    }

    [Fact]
    public void ReturnsToPatrolWhenNothingIsFoundAtTheLastKnownPosition()
    {
        StartSearch();
        Update(null, ticks: 20);
        Assert.Equal(EnemyState.Search, _mind.State);

        _mind.ArriveAtLastKnown();
        Assert.True(_mind.IsLookingAround);
        Update(null, ticks: 19);
        Assert.Equal(EnemyState.Search, _mind.State);
        Update(null, ticks: 1);
        Assert.Equal(EnemyState.Patrol, _mind.State);
    }

    [Fact]
    public void GivesUpASearchThatNeverArrives()
    {
        StartSearch();
        Update(null, ticks: 59);
        Assert.Equal(EnemyState.Search, _mind.State);
        Update(null, ticks: 1);
        Assert.Equal(EnemyState.Patrol, _mind.State);
    }

    [Fact]
    public void ChasesAgainWhenASearchFindsThePlayer()
    {
        StartSearch();
        _mind.ArriveAtLastKnown();
        Update(Elsewhere, ticks: 4);
        Assert.Equal(EnemyState.Search, _mind.State);
        Update(Elsewhere, ticks: 1);
        Assert.Equal(EnemyState.Chase, _mind.State);
        Assert.Equal(Elsewhere, _mind.LastKnown);
    }

    [Fact]
    public void AHitDuringPatrolStartsASearchWhereTheShotCameFrom()
    {
        _mind.FeelHit(Elsewhere);
        Assert.Equal(EnemyState.Search, _mind.State);
        Assert.Equal(Elsewhere, _mind.LastKnown);
    }

    [Fact]
    public void AHitDuringASearchStartsItAgainFromTheNewPlace()
    {
        StartSearch();
        _mind.ArriveAtLastKnown();
        Update(null, ticks: 19);
        _mind.FeelHit(Elsewhere);

        Assert.Equal(Elsewhere, _mind.LastKnown);
        Assert.False(_mind.IsLookingAround);
        Update(null, ticks: 59);
        Assert.Equal(EnemyState.Search, _mind.State);
    }

    [Fact]
    public void AHitDuringAChaseChangesNothing()
    {
        StartChase();
        _mind.FeelHit(Elsewhere);
        Assert.Equal(EnemyState.Chase, _mind.State);
        Assert.Equal(Seen, _mind.LastKnown);
    }

    [Fact]
    public void ArrivingOnlyCountsInASearch()
    {
        _mind.ArriveAtLastKnown();
        Assert.False(_mind.IsLookingAround);
    }

    private void StartChase() => Update(Seen, ticks: 5);

    private void StartSearch()
    {
        StartChase();
        Update(null, ticks: 1);
    }

    private void Update(Vector2? player, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            _mind.Update(player, Tick);
        }
    }
}
