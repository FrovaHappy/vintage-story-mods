using Modules.Utils.Inventory;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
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

    [Fact]
    public void SerializeIdentityAttributes_WhenNullOrEmpty_ReturnsNull()
    {
        Assert.Null(ItemStackResolver.SerializeIdentityAttributes(null));
        Assert.Null(ItemStackResolver.SerializeIdentityAttributes(new TreeAttribute()));
    }

    [Fact]
    public void SerializeIdentityAttributes_IgnoresTransientAttributes()
    {
        var attrs = new TreeAttribute();
        attrs.SetInt("durability", 120);
        attrs.SetFloat("temperature", 450f);
        attrs.SetBytes("transitionstate", [1, 2, 3]);

        Assert.Null(ItemStackResolver.SerializeIdentityAttributes(attrs));
    }

    [Fact]
    public void SerializeIdentityAttributes_IgnoresMutableStorageAttributes()
    {
        var attrs = new TreeAttribute();
        attrs.SetString("type", "wood-oak");
        attrs.SetBytes("backpack", [1]);
        attrs.SetBytes("contents", [2]);
        attrs.SetBytes("inventory", [3]);
        attrs.SetBytes("placed_addons", [4]);

        string? serialized = ItemStackResolver.SerializeIdentityAttributes(attrs);

        Assert.False(string.IsNullOrEmpty(serialized));
        var restored = new TreeAttribute();
        restored.FromBytes(Convert.FromBase64String(serialized!));
        Assert.Equal("wood-oak", restored.GetString("type"));
        Assert.False(restored.HasAttribute("backpack"));
        Assert.False(restored.HasAttribute("contents"));
        Assert.False(restored.HasAttribute("inventory"));
        Assert.False(restored.HasAttribute("placed_addons"));
    }

    [Fact]
    public void SerializeAttributes_UsesProvidedIgnoredKeys()
    {
        var attrs = new TreeAttribute();
        attrs.SetString("type", "wood-oak");
        attrs.SetBytes("transitionstate", [1, 2, 3]);
        attrs.SetInt("durability", 80);

        string? serialized = ItemStackResolver.SerializeAttributes(
            attrs,
            new HashSet<string>(StringComparer.Ordinal) { "transitionstate" });

        Assert.False(string.IsNullOrEmpty(serialized));

        var restored = new TreeAttribute();
        restored.FromBytes(Convert.FromBase64String(serialized!));
        Assert.Equal("wood-oak", restored.GetString("type"));
        Assert.Equal(80, restored.GetInt("durability"));
        Assert.False(restored.HasAttribute("transitionstate"));
    }

    [Fact]
    public void SerializeAttributes_WhenAllKeysIgnored_ReturnsNull()
    {
        var attrs = new TreeAttribute();
        attrs.SetBytes("transitionstate", [1, 2, 3]);

        Assert.Null(ItemStackResolver.SerializeAttributes(
            attrs,
            new HashSet<string>(StringComparer.Ordinal) { "transitionstate" }));
    }

    [Fact]
    public void SerializeIdentityAttributes_PreservesVariantAttributesDeterministically()
    {
        var attrsA = new TreeAttribute();
        attrsA.SetString("material", "tinbronze");
        attrsA.SetString("lining", "plain");
        attrsA.SetInt("durability", 10);

        var attrsB = new TreeAttribute();
        attrsB.SetString("lining", "plain");
        attrsB.SetString("material", "tinbronze");
        attrsB.SetFloat("temperature", 25f);

        string? serializedA = ItemStackResolver.SerializeIdentityAttributes(attrsA);
        string? serializedB = ItemStackResolver.SerializeIdentityAttributes(attrsB);

        Assert.False(string.IsNullOrEmpty(serializedA));
        Assert.Equal(serializedA, serializedB);

        var restored = new TreeAttribute();
        restored.FromBytes(Convert.FromBase64String(serializedA!));
        Assert.Equal("tinbronze", restored.GetString("material"));
        Assert.Equal("plain", restored.GetString("lining"));
        Assert.False(restored.HasAttribute("durability"));
    }
}
