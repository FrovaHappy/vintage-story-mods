using SeraphQoL.Client;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ContainerTitleTests
{
    [Fact]
    public void ContainerTitleFormatter_ShortensSpanishAndEnglishPrefixes()
    {
        Assert.Equal("Cofre", ContainerTitleFormatter.ShortenTitle("Contenidos del cofre"));
        Assert.Equal("Caja", ContainerTitleFormatter.ShortenTitle("Contenidos de la caja"));
        Assert.Equal("Vasija", ContainerTitleFormatter.ShortenTitle("Contenidos de la vasija"));
        Assert.Equal("Chest", ContainerTitleFormatter.ShortenTitle("Chest Contents"));
        Assert.Equal("Cofre etiquetado", ContainerTitleFormatter.ShortenTitle("Cofre etiquetado"));
    }
}
