using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public class ItemIdentityTests
{
    private static readonly ItemIdentity CopperLantern =
        new(301, "block", "game:lantern-small-up", "Copper Lantern");

    private static readonly ItemIdentity BrassLantern =
        new(301, "block", "game:lantern-small-up", "Brass Lantern");

    [Fact]
    public void ItemIdentity_WithDifferentDisplayName_IsNotEqual()
    {
        Assert.NotEqual(CopperLantern, BrassLantern);
    }

    [Fact]
    public void ItemIdentity_WithSameDisplayName_IsEqual()
    {
        var sameLantern = new ItemIdentity(301, "block", "game:lantern-small-up", "Copper Lantern");

        Assert.Equal(CopperLantern, sameLantern);
    }
}
