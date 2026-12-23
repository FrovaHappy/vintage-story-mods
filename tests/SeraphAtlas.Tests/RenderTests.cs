using Xunit;

namespace SeraphAtlas.Tests;

public class RenderTests
{
    [Fact]
    public void OverviewScanPublishesOnlyLocalGapsAndKeepsConcurrentWrites()
    {
        var gaps = new KnownGaps();
        var scan = new OverviewScan(default);
        scan.Include(new(-1, -1));
        scan.Include(new(-8, -8));
        Assert.Equal(ulong.MaxValue, gaps.ToRead(-8, -8, ulong.MaxValue));
        scan.Publish(gaps);
        Assert.Equal(1UL | (1UL << 63), gaps.ToRead(-8, -8, ulong.MaxValue));
        Assert.Equal(0UL, gaps.ToRead(0, 0, ulong.MaxValue));
        Assert.Equal(ulong.MaxValue, gaps.ToRead(8000, 0, ulong.MaxValue));
    }

    [Theory]
    [InlineData(256)]
    [InlineData(512)]
    [InlineData(1024)]
    public void SectionCoverageMatchesIndividualChecksAcrossZoomLevels(int span)
    {
        var page = new AtlasPage(256, span / 256);
        var address = new ChunkAddress(-1, -2);
        page.Apply(address, new Surface().Draw());
        var view = new TerrainView(address, address, span);
        var jobs = view.SectionsToLoad(page.Covered).ToArray();
        Assert.Equal(span / 256 * (span / 256), jobs.Length);
        foreach (var job in jobs)
        for (int i = 0; i < 64; i++)
            Assert.Equal(address != new ChunkAddress(job.X + i % 8, job.Z + i / 8), (job.Missing & (1UL << i)) != 0);
        Assert.Equal(1UL << 55, page.Covered(-8, -8));
    }

    [Fact]
    public void ZoomCacheSharesLimitAndProtectsVisiblePagesAcrossScales()
    {
        var removed = new List<AtlasPage>();
        var cache = new ZoomCache<AtlasPage>(2, (_, _, size) => new(256, size / 256), removed.Add);
        var small = new TerrainView(default, default, 256);
        var large = small with { Size = 1024 };
        cache.SetView(small);
        var detail = cache.Get(default);
        cache.SetView(large);
        var overview = cache.Get(default);
        Assert.NotSame(detail, overview);
        cache.SetView(small);
        Assert.Same(detail, cache.Get(default));
        cache.SetView(large with { Max = new(32, 0) });
        Assert.NotNull(cache.Get(new(32, 0)));
        Assert.Same(detail, Assert.Single(removed));
        Assert.Same(overview, cache.Get(default));
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void EmptySectionsSkipRepeatedReadsUntilTerrainArrives()
    {
        var gaps = new KnownGaps();
        gaps.Remember(-8, -8, ulong.MaxValue);
        Assert.Equal(0UL, gaps.ToRead(-8, -8, ulong.MaxValue));
        gaps.Filled(new(-1, -1));
        Assert.Equal(1UL << 63, gaps.ToRead(-8, -8, ulong.MaxValue));
        Assert.Equal(0UL, gaps.ToRead(-8, -8, 1));
        Assert.Equal(1UL, gaps.ToRead(0, 0, 1));
    }

    [Fact]
    public void NinetyPercentRequires922ColumnsAndFillIsOnlyVisual()
    {
        var surface = new Surface();
        for (int i = 0; i < 102; i++) surface.Skip(i);
        var image = surface.Draw();
        Assert.True(image.Usable);
        foreach (int scale in new[] { 1, 2, 4 })
        {
            var page = new AtlasPage(256, scale);
            page.Apply(default, image);
            Assert.Equal(AtlasPage.MissingColor, page.Pixels[0]);
            Assert.Equal(0, image.Pixels.Span[0]);
            page.Apply(default, new Surface().Draw());
            Assert.NotEqual(AtlasPage.MissingColor, page.Pixels[0]);
        }
        surface.Skip(102);
        Assert.False(surface.Draw().Usable);
    }

    [Fact]
    public void MissingHeightsBecomeEligibleOnNextPollWithoutSpendingCaptureAttempts()
    {
        var waiting = new HeightWait(2);
        var second = new ChunkAddress(1, 0);
        waiting.Add(default, 0);
        waiting.Add(default, 10);
        waiting.Add(second, 10);
        var ready = new ChunkQueue(2);
        int checks = 0;
        waiting.Poll(20, key => { checks++; return key == second; }, ready);
        Assert.Equal(2, checks);
        Assert.True(ready.Take(out var address));
        Assert.Equal(second, address);
        waiting.Poll(40, _ => true, ready);
        Assert.True(ready.Take(out address));
        Assert.Equal(default, address);
        waiting.Add(second, 50);
        waiting.Poll(46000, _ => false, ready);
        waiting.Poll(46020, _ => throw new Exception(), ready);
        Assert.True(ready.Empty);
    }

    [Fact]
    public void FiveAttemptsIncludeInitialCaptureAndRespectBackoff()
    {
        var retries = new CaptureRetries(2);
        long now = 100;
        Assert.False(retries.Blocked(default));
        foreach (var delay in new[] { 3000, 6000, 12000, 24000 })
        {
            retries.Failed(default, now);
            Assert.True(retries.Blocked(default));
            now += delay;
            Assert.False(retries.Take(now - 1, out _));
            Assert.True(retries.Take(now, out var key));
            Assert.Equal(default, key);
        }
        retries.Failed(default, now);
        Assert.True(retries.Blocked(default));
        Assert.False(retries.Take(long.MaxValue, out _));
        retries.ForgetUnloaded(_ => false);
        Assert.True(retries.Blocked(default));
        retries.ForgetUnloaded(_ => true);
        Assert.False(retries.Blocked(default));
    }

    [Fact]
    public void EarlierRetryOfAnotherChunkRunsBeforeLongerWait()
    {
        var retries = new CaptureRetries(2);
        retries.Failed(default, 0);
        Assert.True(retries.Take(3000, out _));
        retries.Failed(default, 3000);
        var other = new ChunkAddress(1, 1);
        retries.Failed(other, 4000);
        Assert.True(retries.Take(7000, out var key));
        Assert.Equal(other, key);
        retries.Reset(key);
        Assert.False(retries.Blocked(key));
        Assert.True(retries.Take(9000, out key));
        Assert.Equal(default, key);
    }

    [Fact]
    public void MissingColumnDoesNotEraseChunkAndLaterObservationCompletesIt()
    {
        var first = new Surface();
        first.Skip(7);
        var partial = first.Draw();
        Assert.True(partial.Incomplete);
        Assert.Equal(0, partial.Pixels.Span[7]);
        Assert.Equal(1023, partial.Pixels.ToArray().Count(p => p != 0));
        var next = new Surface();
        next.Skip(8);
        next.Colors[7] = 123;
        next.Materials[7] = Deposit.Peat;
        var merged = next.Draw().PreserveKnown(partial);
        Assert.False(merged.Incomplete);
        Assert.Equal(123, merged.Pixels.Span[7] & 255);
        Assert.Equal(Deposit.Peat, merged.Deposits.Span[7]);
        Assert.Equal(partial.Pixels.Span[8], merged.Pixels.Span[8]);
        var original = ChunkImage.Import(new int[1024]);
        Assert.Same(original, partial.PreserveKnown(original));
    }

    [Fact]
    public void MinimumZoomCoversEveryChunkIncludingFractionalEdges()
    {
        var view = TerrainView.From(-2400.5, -1600.5, 2399.5, 1599.5);
        var pages = view.Pages().ToHashSet();
        Assert.True(pages.Count <= 128);
        var cached = new ChunkAddress(-1, -1);
        var requests = new HashSet<ChunkAddress>();
        foreach (var section in view.SectionsToLoad((x, z) => x == -8 && z == -8 ? 1UL << 63 : 0))
        for (int i = 0; i < 64; i++)
            if ((section.Missing & (1UL << i)) != 0)
                Assert.True(requests.Add(new(section.X + i % 8, section.Z + i / 8)));
        Assert.DoesNotContain(cached, requests);
        int count = 0;
        for (int z = -51; z <= 49; z++)
        for (int x = -76; x <= 74; x++)
        {
            var address = new ChunkAddress(x, z);
            Assert.True(view.Contains(address));
            Assert.Contains(address.Page(view.Size), pages);
            if (address != cached) Assert.Contains(address, requests);
            count++;
        }
        Assert.True(count > 8192);
        Assert.False(view.Contains(new(75, 0)));
        Assert.False(view.Contains(new(0, 50)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void OverviewPreservesEdgesAndLeavesUnknownChunksTransparent(int scale)
    {
        var page = new AtlasPage(256, scale);
        var pixels = Enumerable.Repeat(-1, 1024).ToArray();
        page.Apply(new(-1, -1), ChunkImage.Import(pixels));
        int side = 32 / scale;
        Assert.Equal(side * side, page.Pixels.Count(p => p == -1));
        Assert.Equal(-1, page.Pixels[^1]);
        Assert.Equal(0, page.Pixels[^(side + 1)]);
        Assert.Equal(Coverage.Imported, page.At(255, 255));
        Assert.Equal(Coverage.Unknown, page.At(255 - side, 255));
    }

    [Fact]
    public void ReliefUsesWestAndNorthWithoutChangingCoverage()
    {
        var surface = new Surface();
        Array.Fill(surface.Heights, (ushort)100);
        Array.Fill(surface.North, (ushort)100);
        Array.Fill(surface.West, (ushort)100);
        Array.Fill(surface.Colors, 0x808080);
        surface.West[0] = 99;
        surface.North[0] = 99;
        surface.Materials[1] = Deposit.Clay;
        var image = surface.Draw();
        surface.Materials[1] = Deposit.None;
        Assert.True((image.Pixels.Span[0] & 255) > 128);
        Assert.Equal(128, image.Pixels.Span[1] & 255);
        Assert.Equal(Deposit.Clay, image.Deposits.Span[1]);
    }

    [Theory]
    [InlineData(256)]
    [InlineData(512)]
    [InlineData(1024)]
    public void LayerTogglesRestoreOriginalPixels(int size)
    {
        var page = new AtlasPage(size);
        var deposits = new Deposit[1024];
        deposits[0] = Deposit.Clay;
        deposits[1] = Deposit.Peat;
        var image = ChunkImage.Observe(Enumerable.Repeat(-1, 1024).ToArray(), deposits);
        var address = new ChunkAddress(-1, -1);
        int index = (size-32)*(size+1);
        page.Apply(address, image, new(true, false, 40));
        Assert.NotEqual(-1, page.Pixels[index]);
        Assert.Equal(-1, page.Pixels[index+1]);
        page.Apply(address, image, new(false, true, 40));
        Assert.Equal(-1, page.Pixels[index]);
        Assert.NotEqual(-1, page.Pixels[index+1]);
        page.Apply(address, image);
        Assert.Equal(-1, page.Pixels[index+1]);
        Assert.Equal(0, page.Pixels[index-1]);
    }

    [Fact]
    public void QueueCoalescesAndBoundsWork()
    {
        var work = new ChunkQueue(2);
        var first = new ChunkAddress(1, 1);
        Assert.True(work.Add(first));
        Assert.True(work.Add(first));
        Assert.True(work.Add(new(2,2)));
        Assert.False(work.Add(new(3,3)));
        Assert.True(work.Take(out var item));
        Assert.Equal(first, item);
        Assert.True(work.Take(out _));
        Assert.False(work.Take(out _));
    }
}
