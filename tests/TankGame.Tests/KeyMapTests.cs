using System.Linq;
using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class KeyMapTests
{
    private const int W = 87;
    private const int Space = 32;
    private const int LeftButton = 1;
    private const int RightButton = 2;

    private static KeyMap Create() => new([("forward", W, KeyMap.None), ("fire", Space, LeftButton), ("restart", 82, KeyMap.None)]);

    [Fact]
    public void StartsWithTheNormalKeys()
    {
        KeyMap map = Create();

        Assert.Equal(["forward", "fire", "restart"], map.Actions);
        Assert.Equal(Space, map.Get("fire", InputSlot.Keyboard));
        Assert.Equal(LeftButton, map.Get("fire", InputSlot.Mouse));
        Assert.Empty(map.Changes);
    }

    [Fact]
    public void ChangingTheKeyKeepsTheMouseButton()
    {
        KeyMap map = Create();
        map.Set("fire", InputSlot.Keyboard, 70);

        Assert.Equal(70, map.Get("fire", InputSlot.Keyboard));
        Assert.Equal(LeftButton, map.Get("fire", InputSlot.Mouse));
        Assert.Equal([("fire", InputSlot.Keyboard, 70)], map.Changes);
    }

    [Fact]
    public void AnEmptiedSlotIsAChangeToo()
    {
        KeyMap map = Create();
        map.Set("fire", InputSlot.Mouse, KeyMap.None);

        Assert.Equal([("fire", InputSlot.Mouse, KeyMap.None)], map.Changes);
        Assert.False(map.IsEmpty("fire"));

        map.Set("fire", InputSlot.Keyboard, KeyMap.None);
        Assert.True(map.IsEmpty("fire"));
    }

    [Fact]
    public void SettingTheNormalKeyAgainIsNoChange()
    {
        KeyMap map = Create();
        map.Set("forward", InputSlot.Keyboard, 70);
        map.Set("forward", InputSlot.Keyboard, W);

        Assert.Empty(map.Changes);
    }

    [Fact]
    public void ResetBringsBackEveryNormalKey()
    {
        KeyMap map = Create();
        map.Set("forward", InputSlot.Keyboard, KeyMap.None);
        map.Set("fire", InputSlot.Mouse, RightButton);
        map.Reset();

        Assert.Empty(map.Changes);
        Assert.Equal(W, map.Get("forward", InputSlot.Keyboard));
    }

    [Fact]
    public void FindsActionsThatShareAKeyOrAButton()
    {
        KeyMap map = Create();
        map.Set("forward", InputSlot.Keyboard, Space);
        map.Set("restart", InputSlot.Mouse, LeftButton);

        Assert.Equal(["forward", "restart"], map.SharedWith("fire"));
        Assert.Equal(["fire"], map.SharedWith("forward"));
        Assert.Equal(["fire"], map.SharedWith("restart"));
    }

    [Fact]
    public void TheKeyCanBeSharedWithoutTheMouseButton()
    {
        KeyMap map = Create();
        map.Set("restart", InputSlot.Keyboard, Space);
        map.Set("restart", InputSlot.Mouse, RightButton);

        Assert.True(map.IsShared("fire", "restart", InputSlot.Keyboard));
        Assert.False(map.IsShared("fire", "restart", InputSlot.Mouse));

        map.Set("fire", InputSlot.Mouse, KeyMap.None);
        map.Set("restart", InputSlot.Mouse, KeyMap.None);
        Assert.False(map.IsShared("fire", "restart", InputSlot.Mouse));
    }

    [Fact]
    public void EmptySlotsAndEqualNumbersInDifferentSlotsAreNotShared()
    {
        KeyMap map = Create();
        map.Set("forward", InputSlot.Keyboard, LeftButton);

        Assert.All(map.Actions, action => Assert.Empty(map.SharedWith(action)));
    }

    [Fact]
    public void ANewActionGivesWayToAKeyThePlayerAlreadyUses()
    {
        KeyMap map = Create();
        map.Set("forward", InputSlot.Keyboard, 82);
        map.GiveWay(["restart"]);

        Assert.Equal(82, map.Get("forward", InputSlot.Keyboard));
        Assert.Equal(KeyMap.None, map.Get("restart", InputSlot.Keyboard));
        Assert.Equal([("forward", InputSlot.Keyboard, 82), ("restart", InputSlot.Keyboard, KeyMap.None)], map.Changes);

        map.Reset();
        Assert.Equal(82, map.Get("restart", InputSlot.Keyboard));
    }

    [Fact]
    public void ANewActionKeepsAFreeKey()
    {
        KeyMap map = Create();
        map.Set("forward", InputSlot.Keyboard, 70);
        map.GiveWay(["restart"]);

        Assert.Equal(82, map.Get("restart", InputSlot.Keyboard));
    }

    [Fact]
    public void ANewActionGivesWayInEachSlotOnItsOwn()
    {
        KeyMap map = Create();
        map.Set("restart", InputSlot.Mouse, LeftButton);
        map.GiveWay(["fire"]);

        Assert.Equal(Space, map.Get("fire", InputSlot.Keyboard));
        Assert.Equal(KeyMap.None, map.Get("fire", InputSlot.Mouse));
        Assert.Equal(LeftButton, map.Get("restart", InputSlot.Mouse));
    }

    [Fact]
    public void OnlyNewActionsGiveWayAndOnlyWithTheirNormalKey()
    {
        KeyMap map = Create();
        map.Set("forward", InputSlot.Keyboard, Space);
        map.Set("restart", InputSlot.Keyboard, Space);
        map.GiveWay(["restart", "fly"]);

        Assert.All(map.Actions, action => Assert.Equal(Space, map.Get(action, InputSlot.Keyboard)));
    }

    [Fact]
    public void IgnoresUnknownActions()
    {
        KeyMap map = Create();
        map.Set("fly", InputSlot.Keyboard, W);

        Assert.Equal(KeyMap.None, map.Get("fly", InputSlot.Keyboard));
        Assert.Empty(map.Changes);
        Assert.Equal(3, map.Actions.Count());
    }
}
