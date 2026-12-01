using Modules.Utils.Inventory;
using Xunit;

namespace Utils.Tests;

public class ItemStackResolverTests
{
    [Fact]
    public void Resolve_WhenWorldIsNull_ReturnsNull()
    {
        Assert.Null(ItemStackResolver.Resolve(null, "block", 301, "game:lantern-small-up"));
    }

    [Fact]
    public void ResolveDisplayName_WhenWorldIsNull_ReturnsFallback()
    {
        string value = ItemStackResolver.ResolveDisplayName(null, "block", 301, "game:lantern-small-up", "Fallback");

        Assert.Equal("Fallback", value);
    }

    [Fact]
    public void ResolveDisplayName_WhenWorldIsNullWithoutFallback_UsesCode()
    {
        string value = ItemStackResolver.ResolveDisplayName(null, "block", 301, "game:lantern-small-up");

        Assert.Equal("game:lantern-small-up", value);
    }
}
