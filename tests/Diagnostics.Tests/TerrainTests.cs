using Modules.Diagnostics;
using Xunit;

public class TerrainTests
{
    [Fact]
    public void TourCoversCircleWithLocalGroupsLargeEnoughToSave()
    {
        var visited = new HashSet<(int X, int Z)>();
        var tour = new TerrainPlan(50, 60, 100, 100).Tour();
        Assert.Equal(45, tour.Count);
        foreach (var stop in tour)
        {
            Assert.InRange(stop.Points.Distinct().Count(), 112, 121);
            foreach (var (x,z) in stop.Points)
            {
                Assert.True((x-50)*(x-50)+(z-60)*(z-60) <= 37.5*37.5);
                Assert.True((x-stop.X)*(x-stop.X)+(z-stop.Z)*(z-stop.Z) <= 64);
                visited.Add((x,z));
            }
        }
        Assert.Equal(4421, visited.Count);
    }

    [Fact]
    public void DiscoveryGroupsExceedVanillaFlushThresholdIncludingLastGroup()
    {
        var plan = new TerrainPlan(50, 50, 100, 100);
        int total = 0;
        while (!plan.Done)
        {
            var group = plan.DiscoveryGroup();
            Assert.InRange(group.Count, 101, 144);
            total += group.Count;
            while (plan.Completed < total) plan.Complete(plan.BatchIndex);
            Assert.Equal(total, plan.Completed);
        }
        Assert.Equal(4421, total);
    }

    [Fact]
    public void CircleIsDeterministicBoundedAndStartsAtPlayer()
    {
        var plan = new TerrainPlan(50, 70, 100, 110);
        Assert.Equal(4421, plan.Count);
        var points = new HashSet<(int, int)>();
        Assert.Equal(70, plan.Current.Z);
        Assert.InRange(50, plan.Current.Left, plan.Current.Right);
        int batches = 0;
        while (!plan.Done)
        {
            var (left,right,z) = plan.Current;
            Assert.InRange(right-left+1,1,16);
            for (int x=left; x<=right; x++)
            {
                Assert.True(points.Add((x,z)));
                Assert.True(((x-50)*(x-50)+(z-70)*(z-70)) * 32 * 32 <= 1200 * 1200);
            }
            plan.Complete(batches++);
            Assert.Equal(points.Count, plan.Completed);
        }
        Assert.Equal(311, batches);
        Assert.Equal(4421, points.Count);
        Assert.Contains((87,70), points);
        Assert.Contains((50,33), points);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainPlan(36, 50, 100, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TerrainPlan(50, 63, 100, 100));
    }

    [Fact]
    public void DuplicateOrLateCompletionCannotAdvanceTheNextColumn()
    {
        var plan = new TerrainPlan(37, 37, 75, 75);
        int first = plan.Current.Right - plan.Current.Left + 1;
        plan.Complete(0);
        plan.Complete(0);
        Assert.Equal(first, plan.Completed);
        Assert.Equal(1, plan.BatchIndex);
        Assert.False(plan.Done);
    }
}
