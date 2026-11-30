using System.Collections.Generic;
using Hkmp.Game.Client.Entity;
using Xunit;

namespace HKMP.Tests;

public class SpawnIdsTests {
    [Fact]
    public void TwoEpochsNeverShareAnId() {
        var first = SpawnIds.Next(7, _ => false);
        var second = SpawnIds.Next(8, _ => false);

        Assert.NotEqual(first, second);
        Assert.True(second - first >= SpawnIds.PerEpoch);
    }

    [Fact]
    public void SpawnedIdsLieAboveTheRoomsOwn() {
        Assert.True(SpawnIds.Next(0, _ => false) >= SpawnIds.First);
        Assert.True(SpawnIds.Next(uint.MaxValue, _ => false) >= SpawnIds.First);
    }

    [Fact]
    public void TakenIdsAreSkipped() {
        var taken = new HashSet<ushort>();
        var first = SpawnIds.Next(3, taken.Contains)!.Value;
        taken.Add(first);

        Assert.Equal((ushort) (first + 1), SpawnIds.Next(3, taken.Contains)!.Value);
    }

    [Fact]
    public void AFullPartGivesNoId() {
        Assert.Null(SpawnIds.Next(3, _ => true));
    }
}
