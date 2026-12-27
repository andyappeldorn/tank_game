using System.Numerics;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class EnemyMindTests
{
    private const float Tick = 0.1f;
    private static readonly Vector2 Seen = new(3f, 4f);
    private static readonly Vector2 Elsewhere = new(-5f, 1f);

    private readonly EnemyMind _mind = new(reactionSeconds: 0.5f, chaseSeconds: 0f, lookSeconds: 2f, searchSeconds: 6f);

    /// <summary>Chases on for one second without sight.</summary>
    private readonly EnemyMind _stubborn = new(reactionSeconds: 0.5f, chaseSeconds: 1f, lookSeconds: 2f, searchSeconds: 6f);

    [Fact]
    public void AShorterChaseTimeCountsInTheMiddleOfAChase()
    {
        EnemyMind mind = ChasingBlind(chaseSeconds: 5f, blindTicks: 30);
        mind.ChaseSeconds = 1f;
        mind.Update(null, Tick);
        Assert.Equal(EnemyState.Search, mind.State);
        Assert.Equal(Seen, mind.LastKnown);
    }

    [Fact]
    public void ALongerChaseTimeCountsInTheMiddleOfAChase()
    {
        EnemyMind mind = ChasingBlind(chaseSeconds: 1f, blindTicks: 9);
        mind.ChaseSeconds = 20f;
        Repeat(mind, null, 190);
        Assert.Equal(EnemyState.Chase, mind.State);
        mind.Update(null, Tick);
        Assert.Equal(EnemyState.Search, mind.State);
    }

    [Fact]
    public void TheShortestChaseSurvivesAPlayerWhoKeepsDisappearing()
    {
        EnemyMind mind = ChasingBlind(chaseSeconds: 1f, blindTicks: 0);
        for (int i = 0; i < 50; i++)
        {
            Repeat(mind, null, 1 + i % 9);
            Assert.Equal(EnemyState.Chase, mind.State);
            mind.Update(Seen, Tick);
        }
    }

    private static EnemyMind ChasingBlind(float chaseSeconds, int blindTicks)
    {
        var mind = new EnemyMind(reactionSeconds: 0.5f, chaseSeconds, lookSeconds: 2f, searchSeconds: 6f);
        Repeat(mind, Seen, 5);
        Repeat(mind, null, blindTicks);
        Assert.Equal(EnemyState.Chase, mind.State);
        return mind;
    }

    private static void Repeat(EnemyMind mind, Vector2? player, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            mind.Update(player, Tick);
        }
    }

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

    [Fact]
    public void ChasesOnWithoutSightForTheWholeTime()
    {
        StartStubbornChase();
        Assert.False(_stubborn.IsBlind);
        UpdateStubborn(null, ticks: 1);
        Assert.True(_stubborn.IsBlind);
        UpdateStubborn(null, ticks: 8);
        Assert.Equal(EnemyState.Chase, _stubborn.State);
        Assert.Equal(Seen, _stubborn.LastKnown);

        UpdateStubborn(null, ticks: 1);
        Assert.Equal(EnemyState.Search, _stubborn.State);
        Assert.Equal(Seen, _stubborn.LastKnown);
        Assert.False(_stubborn.IsBlind);
        Assert.False(_stubborn.IsLookingAround);
    }

    [Theory]
    [InlineData(new[] { 0.35f, 0.05f, 0.6f }, 3)]
    [InlineData(new[] { 0.016f, 0.9f, 0.08f, 0.01f }, 4)]
    [InlineData(new[] { 5f }, 1)]
    public void UnevenTicksAddUpToTheChaseTime(float[] ticks, int searchesAt)
    {
        StartStubbornChase();
        for (int i = 0; i < ticks.Length; i++)
        {
            _stubborn.Update(null, ticks[i]);
            Assert.Equal(i + 1 < searchesAt ? EnemyState.Chase : EnemyState.Search, _stubborn.State);
        }
    }

    [Fact]
    public void TheChaseTimeCanChangeDuringAChase()
    {
        StartStubbornChase();
        UpdateStubborn(null, ticks: 5);
        _stubborn.ChaseSeconds = 2f;
        UpdateStubborn(null, ticks: 14);
        Assert.Equal(EnemyState.Chase, _stubborn.State);

        _stubborn.ChaseSeconds = 0.5f;
        UpdateStubborn(null, ticks: 1);
        Assert.Equal(EnemyState.Search, _stubborn.State);
    }

    [Fact]
    public void AGlimpseContinuesTheChaseAtOnceAndRestartsTheTime()
    {
        StartStubbornChase();
        UpdateStubborn(null, ticks: 9);
        UpdateStubborn(Elsewhere, ticks: 1);
        Assert.Equal(EnemyState.Chase, _stubborn.State);
        Assert.False(_stubborn.IsBlind);
        Assert.Equal(Elsewhere, _stubborn.LastKnown);

        UpdateStubborn(null, ticks: 9);
        Assert.True(_stubborn.IsBlind);
        UpdateStubborn(null, ticks: 1);
        Assert.Equal(EnemyState.Search, _stubborn.State);
        Assert.Equal(Elsewhere, _stubborn.LastKnown);
    }

    [Fact]
    public void NeedsTheReactionTimeAgainOnceItSearches()
    {
        StartStubbornChase();
        UpdateStubborn(null, ticks: 10);
        UpdateStubborn(Seen, ticks: 4);
        Assert.Equal(EnemyState.Search, _stubborn.State);
        UpdateStubborn(Seen, ticks: 1);
        Assert.Equal(EnemyState.Chase, _stubborn.State);
    }

    [Fact]
    public void AHitWithoutSightShowsWhereTheShotCameFromButGivesNoMoreTime()
    {
        StartStubbornChase();
        UpdateStubborn(null, ticks: 9);
        _stubborn.FeelHit(Elsewhere);
        Assert.True(_stubborn.IsBlind);
        Assert.Equal(Elsewhere, _stubborn.LastKnown);

        UpdateStubborn(null, ticks: 1);
        Assert.Equal(EnemyState.Search, _stubborn.State);
        Assert.Equal(Elsewhere, _stubborn.LastKnown);
    }

    [Fact]
    public void AHitWhileItSeesThePlayerChangesNothing()
    {
        StartStubbornChase();
        UpdateStubborn(null, ticks: 5);
        UpdateStubborn(Seen, ticks: 1);
        _stubborn.FeelHit(Elsewhere);
        Assert.Equal(EnemyState.Chase, _stubborn.State);
        Assert.False(_stubborn.IsBlind);
        Assert.Equal(Seen, _stubborn.LastKnown);
    }

    [Fact]
    public void TheChaseWithoutSightDoesNotCountTowardTheSearch()
    {
        StartStubbornChase();
        UpdateStubborn(null, ticks: 10);
        UpdateStubborn(null, ticks: 59);
        Assert.Equal(EnemyState.Search, _stubborn.State);
        UpdateStubborn(null, ticks: 1);
        Assert.Equal(EnemyState.Patrol, _stubborn.State);
    }

    [Fact]
    public void LooksAroundForTheFullTimeWhenItArrivedDuringTheChase()
    {
        StartStubbornChase();
        UpdateStubborn(null, ticks: 5);
        _stubborn.ArriveAtLastKnown();
        Assert.False(_stubborn.IsLookingAround);

        UpdateStubborn(null, ticks: 5);
        _stubborn.ArriveAtLastKnown();
        Assert.True(_stubborn.IsLookingAround);
        UpdateStubborn(null, ticks: 19);
        Assert.Equal(EnemyState.Search, _stubborn.State);
        UpdateStubborn(null, ticks: 1);
        Assert.Equal(EnemyState.Patrol, _stubborn.State);
    }

    [Fact]
    public void IsOnlyBlindInAChase()
    {
        Update(null, ticks: 1);
        Assert.False(_mind.IsBlind);
        StartSearch();
        Assert.Equal(EnemyState.Search, _mind.State);
        Assert.False(_mind.IsBlind);
    }

    [Fact]
    public void IsReadyToFireAsSoonAsTheFirstSightingStartsAChase()
    {
        _stubborn.ReturnSeconds = 3f;
        UpdateStubborn(Seen, ticks: 4);
        Assert.False(_stubborn.IsReadyToFire);
        UpdateStubborn(Seen, ticks: 1);
        Assert.Equal(EnemyState.Chase, _stubborn.State);
        Assert.True(_stubborn.IsReadyToFire);
        UpdateStubborn(Seen, ticks: 50);
        Assert.True(_stubborn.IsReadyToFire);
    }

    [Fact]
    public void WaitsTheWholeTimeWhenThePlayerComesBack()
    {
        ReturnAfter(blindTicks: 5);
        Assert.False(_stubborn.IsReadyToFire);
        Assert.Equal(EnemyState.Chase, _stubborn.State);
        Assert.False(_stubborn.IsBlind);
        UpdateStubborn(Seen, ticks: 1);
        Assert.False(_stubborn.IsReadyToFire);
        UpdateStubborn(Seen, ticks: 1);
        Assert.True(_stubborn.IsReadyToFire);
    }

    [Fact]
    public void ABreakOfASingleTickStartsTheWaitAgain()
    {
        StartStubbornChase();
        ReturnAfter(blindTicks: 1);
        Assert.False(_stubborn.IsReadyToFire);
        UpdateStubborn(Seen, ticks: 1);

        ReturnAfter(blindTicks: 1);
        UpdateStubborn(Seen, ticks: 1);
        Assert.False(_stubborn.IsReadyToFire);
        UpdateStubborn(Seen, ticks: 1);
        Assert.True(_stubborn.IsReadyToFire);
    }

    [Fact]
    public void IsNeverReadyToFireWithoutSightOrOutsideAChase()
    {
        Assert.False(_stubborn.IsReadyToFire);
        StartStubbornChase();
        UpdateStubborn(null, ticks: 1);
        Assert.False(_stubborn.IsReadyToFire);
        UpdateStubborn(null, ticks: 9);
        Assert.Equal(EnemyState.Search, _stubborn.State);
        UpdateStubborn(Seen, ticks: 4);
        Assert.False(_stubborn.IsReadyToFire);
    }

    [Fact]
    public void ASearchThatFindsThePlayerNeedsOnlyTheReactionTime()
    {
        ReturnAfter(blindTicks: 5);
        UpdateStubborn(null, ticks: 10);
        Assert.Equal(EnemyState.Search, _stubborn.State);
        _stubborn.ReturnSeconds = 3f;
        UpdateStubborn(Seen, ticks: 5);
        Assert.True(_stubborn.IsReadyToFire);
    }

    [Fact]
    public void TheReturnTimeMayChangeDuringTheWait()
    {
        ReturnAfter(blindTicks: 5);
        _stubborn.ReturnSeconds = 0.4f;
        UpdateStubborn(Seen, ticks: 3);
        Assert.False(_stubborn.IsReadyToFire);
        _stubborn.ReturnSeconds = 0.3f;
        Assert.True(_stubborn.IsReadyToFire);
    }

    [Fact]
    public void WithoutAReturnTimeItIsReadyAtOnce()
    {
        ReturnAfter(blindTicks: 5);
        _stubborn.ReturnSeconds = 0f;
        Assert.True(_stubborn.IsReadyToFire);
    }

    /// <summary>Chases, loses the player and sees it again for one tick, with two more ticks to wait.</summary>
    private void ReturnAfter(int blindTicks)
    {
        _stubborn.ReturnSeconds = 0.2f;
        if (_stubborn.State != EnemyState.Chase)
        {
            StartStubbornChase();
        }

        UpdateStubborn(null, blindTicks);
        UpdateStubborn(Seen, ticks: 1);
    }

    private void StartStubbornChase() => UpdateStubborn(Seen, ticks: 5);

    private void UpdateStubborn(Vector2? player, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            _stubborn.Update(player, Tick);
        }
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

    [Fact]
    public void ForgettingEndsAChaseAndNeedsTheReactionTimeAgain()
    {
        var mind = new EnemyMind(0.5f, 5f, 6f, 20f);
        mind.Update(new Vector2(1f, 2f), 0.5f);
        Assert.Equal(EnemyState.Chase, mind.State);

        mind.Forget();
        Assert.Equal(EnemyState.Patrol, mind.State);
        Assert.False(mind.IsBlind);
        mind.Update(new Vector2(1f, 2f), 0.4f);
        Assert.Equal(EnemyState.Patrol, mind.State);
        mind.Update(new Vector2(1f, 2f), 0.1f);
        Assert.Equal(EnemyState.Chase, mind.State);
    }
}
