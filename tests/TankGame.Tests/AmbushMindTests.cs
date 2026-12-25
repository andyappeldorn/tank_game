using System;
using System.Collections.Generic;
using System.Linq;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class AmbushMindTests
{
    private const float Tick = 1f / 60f;
    private static readonly AmbushSenses Nothing = new();
    private static readonly AmbushSenses InSight = new(IsAlert: true, SeesPlayer: true, CanReach: true, IsNear: true, IsGone: false);
    private static readonly AmbushSenses OutOfSight = InSight with { SeesPlayer = false };
    private static readonly AmbushSenses LostFarAway = OutOfSight with { CanReach = false, IsNear = false };

    private static AmbushMind Create(float coverShare = 1f, int seed = 1) =>
        new(new AmbushValues { CoverShare = coverShare }, new Random(seed));

    private static AmbushMind At(AmbushStep step, float coverShare = 1f)
    {
        AmbushMind mind = Create(coverShare);
        mind.Update(InSight, Tick);
        if (step is AmbushStep.Firing or AmbushStep.GoingToCover or AmbushStep.InCover)
        {
            mind.Arrive();
        }

        if (step is AmbushStep.GoingToCover or AmbushStep.InCover)
        {
            mind.FeelHit();
            mind.Update(InSight, Tick);
        }

        if (step == AmbushStep.InCover)
        {
            mind.Arrive();
        }

        if (step == AmbushStep.Returning)
        {
            RunToReturn(mind, LostFarAway, 8f);
        }

        Assert.Equal(step, mind.Step);
        return mind;
    }

    /// <summary>Returns how often the tank noticed where the player is.</summary>
    private static int Run(AmbushMind mind, AmbushSenses senses, float seconds)
    {
        int noticed = 0;
        for (int i = 0; i < (int)MathF.Round(seconds / Tick); i++)
        {
            noticed += mind.Update(senses, Tick) ? 1 : 0;
        }

        return noticed;
    }

    /// <summary>The tank turns back once this much time has passed, not sooner.</summary>
    private static void RunToReturn(AmbushMind mind, AmbushSenses senses, float seconds)
    {
        Run(mind, senses, seconds - 0.1f);
        Assert.True(mind.IsFighting);
        for (int i = 0; i < 12 && mind.IsFighting; i++)
        {
            Assert.False(mind.Update(senses, Tick));
        }

        Assert.Equal(AmbushStep.Returning, mind.Step);
    }

    [Fact]
    public void StaysHiddenUntilSomethingWakesIt()
    {
        AmbushMind mind = Create();
        Assert.Equal(0, Run(mind, Nothing, 60f));
        Assert.Equal(AmbushStep.Hidden, mind.Step);
        Assert.False(mind.IsFighting);
    }

    [Fact]
    public void SightWakesItWithoutAnotherNotice()
    {
        AmbushMind mind = Create();
        Assert.False(mind.Update(InSight, Tick));
        Assert.Equal(AmbushStep.GoingToFire, mind.Step);
    }

    [Fact]
    public void NearnessWakesItAndIsNoticedOnce()
    {
        AmbushMind mind = Create();
        Assert.True(mind.Update(Nothing with { IsNear = true }, Tick));
        Assert.Equal(AmbushStep.GoingToFire, mind.Step);
        Assert.Equal(0, Run(mind, OutOfSight, 7.9f));
    }

    [Fact]
    public void AHitWakesItAndSendsItToCover()
    {
        AmbushMind mind = Create();
        mind.FeelHit();
        mind.Update(LostFarAway, Tick);
        Assert.Equal(AmbushStep.GoingToCover, mind.Step);
    }

    [Fact]
    public void MovesAfterOneOrTwoShots()
    {
        var needed = new HashSet<int>();
        for (int seed = 0; seed < 20; seed++)
        {
            AmbushMind mind = Create(seed: seed);
            mind.Update(InSight, Tick);
            mind.Arrive();
            int shots = 0;
            while (mind.Step == AmbushStep.Firing)
            {
                mind.CountShot();
                shots++;
                mind.Update(InSight, Tick);
            }

            Assert.Equal(AmbushStep.GoingToCover, mind.Step);
            needed.Add(shots);
        }

        Assert.Equal([1, 2], needed.Order());
    }

    [Fact]
    public void ShotsOnTheWayCountToo()
    {
        AmbushMind mind = At(AmbushStep.GoingToFire);
        mind.CountShot();
        mind.CountShot();
        mind.Update(InSight, Tick);
        Assert.Equal(AmbushStep.GoingToCover, mind.Step);
    }

    [Fact]
    public void GoesToCoverOrToAnotherFiringPlace()
    {
        AmbushMind toCover = At(AmbushStep.Firing, coverShare: 1f);
        toCover.FeelHit();
        toCover.Update(InSight, Tick);
        Assert.Equal(AmbushStep.GoingToCover, toCover.Step);

        AmbushMind onward = At(AmbushStep.Firing, coverShare: 0f);
        int moves = onward.Moves;
        onward.FeelHit();
        onward.Update(InSight, Tick);
        Assert.Equal(AmbushStep.GoingToFire, onward.Step);
        Assert.Equal(moves + 1, onward.Moves);
    }

    [Fact]
    public void WaitsLongerForAPlayerInReach()
    {
        AmbushMind mind = At(AmbushStep.Firing);
        Run(mind, InSight, 3.9f);
        Assert.Equal(AmbushStep.Firing, mind.Step);
        Run(mind, InSight, 0.2f);
        Assert.Equal(AmbushStep.GoingToCover, mind.Step);

        mind = At(AmbushStep.Firing);
        Run(mind, InSight with { CanReach = false }, 1.3f);
        Assert.Equal(AmbushStep.GoingToCover, mind.Step);
    }

    [Fact]
    public void AttacksAgainAfterAWhileInCover()
    {
        AmbushMind mind = At(AmbushStep.InCover);
        Run(mind, OutOfSight, 0.7f);
        Assert.Equal(AmbushStep.InCover, mind.Step);
        Run(mind, OutOfSight, 1.6f);
        Assert.Equal(AmbushStep.GoingToFire, mind.Step);
    }

    [Fact]
    public void DoesNotStayInCoverThatFails()
    {
        AmbushMind seen = At(AmbushStep.InCover);
        seen.Update(InSight, Tick);
        Assert.Equal(AmbushStep.Firing, seen.Step);

        AmbushMind hit = At(AmbushStep.InCover);
        int moves = hit.Moves;
        hit.FeelHit();
        hit.Update(OutOfSight, Tick);
        Assert.Equal(AmbushStep.GoingToCover, hit.Step);
        Assert.Equal(moves + 1, hit.Moves);
    }

    [Fact]
    public void WithoutAPlaceItWaitsAndTriesAgain()
    {
        AmbushMind mind = At(AmbushStep.GoingToFire);
        mind.GiveUpPlace();
        Assert.Equal(AmbushStep.InCover, mind.Step);

        mind = At(AmbushStep.GoingToCover);
        mind.GiveUpPlace();
        Assert.Equal(AmbushStep.Firing, mind.Step);
    }

    [Fact]
    public void ReturnsWhenThePlayerIsLostAndHidesAgain()
    {
        AmbushMind mind = At(AmbushStep.InCover);
        RunToReturn(mind, LostFarAway, 8f);
        Run(mind, Nothing, 30f);
        Assert.Equal(AmbushStep.Returning, mind.Step);
        mind.Arrive();
        Assert.Equal(AmbushStep.Hidden, mind.Step);
    }

    [Fact]
    public void ReturnsWhenItHasGivenUpOnThePlayer()
    {
        AmbushMind mind = At(AmbushStep.InCover);
        mind.Update(Nothing, Tick);
        Assert.Equal(AmbushStep.Returning, mind.Step);
    }

    [Fact]
    public void NoticesANearPlayerAgainOnlyAfterAWhile()
    {
        AmbushMind mind = At(AmbushStep.InCover);
        Assert.Equal(0, Run(mind, OutOfSight, 7.9f));
        Assert.Equal(1, Run(mind, OutOfSight, 0.2f));
        Assert.True(mind.IsFighting);
        Assert.Equal(2, Run(mind, OutOfSight, 16f));
    }

    [Fact]
    public void LetsThePlayerGoSoonAfterItHasPassed()
    {
        AmbushSenses gone = LostFarAway with { IsGone = true };
        AmbushMind mind = At(AmbushStep.InCover);
        RunToReturn(mind, gone, 2f);

        // A hit from there wakes it all the same.
        mind.FeelHit();
        mind.Update(gone, Tick);
        Assert.Equal(AmbushStep.GoingToCover, mind.Step);
        Run(mind, gone, 1.5f);
        Assert.True(mind.IsFighting);
    }

    [Fact]
    public void AnythingWakesItOnTheWayBack()
    {
        AmbushMind near = At(AmbushStep.Returning);
        Assert.True(near.Update(Nothing with { IsNear = true }, Tick));
        Assert.Equal(AmbushStep.GoingToFire, near.Step);

        AmbushMind seen = At(AmbushStep.Returning);
        Assert.False(seen.Update(InSight, Tick));
        Assert.Equal(AmbushStep.GoingToFire, seen.Step);

        AmbushMind hit = At(AmbushStep.Returning);
        hit.FeelHit();
        hit.Update(LostFarAway, Tick);
        Assert.Equal(AmbushStep.GoingToCover, hit.Step);
    }

    [Fact]
    public void ArrivingMeansNothingWhileItStands()
    {
        foreach (AmbushStep step in (AmbushStep[])[AmbushStep.Firing, AmbushStep.InCover])
        {
            AmbushMind mind = At(step);
            mind.Arrive();
            mind.GiveUpPlace();
            Assert.Equal(step, mind.Step);
        }
    }
}
