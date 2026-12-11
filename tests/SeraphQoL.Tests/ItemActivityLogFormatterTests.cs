using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ItemActivityLogFormatterTests
{
    [Fact]
    public void FormatHistory_ReportsActionEventAndRecords()
    {
        Assert.Equal(
            "action=capacity-drop event=#7 records=50",
            ItemActivityLogFormatter.FormatHistory("capacity-drop", 7, 50));
    }
}
