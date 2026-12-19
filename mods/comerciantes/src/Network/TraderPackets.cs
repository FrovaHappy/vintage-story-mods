using ProtoBuf;

namespace Comerciantes;

[ProtoContract]
public sealed class WantedItemEntry
{
    [ProtoMember(1)] public string ItemCode { get; set; } = string.Empty;
    [ProtoMember(2)] public string DisplayName { get; set; } = string.Empty;
    [ProtoMember(3)] public int MinLotSize { get; set; }
    [ProtoMember(4)] public int LotGearPayout { get; set; }
    [ProtoMember(5)] public double DeltaPct { get; set; }
    [ProtoMember(6)] public double SaturationPct { get; set; }
    [ProtoMember(7)] public byte[]? StackBytes { get; set; }
    [ProtoMember(8)] public double Remaining { get; set; }
    [ProtoMember(9)] public double Until { get; set; }
}

[ProtoContract]
public sealed class StockOfferEntry
{
    [ProtoMember(1)] public int SellingSlotIndex { get; set; }
    [ProtoMember(2)] public string ItemCode { get; set; } = string.Empty;
    [ProtoMember(3)] public string DisplayName { get; set; } = string.Empty;
    [ProtoMember(4)] public int StackSize { get; set; }
    [ProtoMember(5)] public int Stock { get; set; }
    [ProtoMember(6)] public int PriceGears { get; set; }
    [ProtoMember(7)] public byte[]? StackBytes { get; set; }
    [ProtoMember(8)] public double RawUnitPrice { get; set; }
    [ProtoMember(9)] public int Total { get; set; }
    [ProtoMember(10)] public int Credit { get; set; }
    [ProtoMember(11)] public double Expires { get; set; }

    public long Subtotal(int packs, bool reviewed) => reviewed ? Total : (long)PriceGears * packs;
}

[ProtoContract]
public sealed class SellSlotValuationEntry
{
    [ProtoMember(1)] public int SellSlotIndex { get; set; }
    [ProtoMember(2)] public string ItemCode { get; set; } = string.Empty;
    [ProtoMember(3)] public string DisplayName { get; set; } = string.Empty;
    [ProtoMember(4)] public int QuantityInSlot { get; set; }
    [ProtoMember(5)] public int MinLotSize { get; set; }
    [ProtoMember(6)] public int LotGearPayout { get; set; }
    [ProtoMember(7)] public int ConsumedLots { get; set; }
    [ProtoMember(8)] public int TotalPayoutGears { get; set; }
    [ProtoMember(9)] public double DeltaPct { get; set; }
    [ProtoMember(10)] public bool IsTradeable { get; set; }
    [ProtoMember(11)] public double BaseValue { get; set; }
    [ProtoMember(12)] public double AffinityMod { get; set; }
    [ProtoMember(13)] public double DemandMod { get; set; }
    [ProtoMember(14)] public double SaturationMod { get; set; }
    [ProtoMember(15)] public int ConsumedUnits { get; set; }
    [ProtoMember(16)] public int CurrentLotSize { get; set; }
    [ProtoMember(17)] public bool IsOverstocked { get; set; }
    [ProtoMember(18)] public bool IsVolumeCapped { get; set; }
    [ProtoMember(19)] public string SaturationKey { get; set; } = string.Empty;
    [ProtoMember(20)] public double SaturationVolumeGev { get; set; }
    [ProtoMember(21)] public double VolumeCapGev { get; set; }
    [ProtoMember(22)] public double CapWindowDays { get; set; }
    [ProtoMember(23)] public int MaxUnits { get; set; }
    [ProtoMember(24)] public int SaturationUnits { get; set; }
    [ProtoMember(25)] public bool IsUnitCapped { get; set; }
    [ProtoMember(26)] public int Credit { get; set; }
    [ProtoMember(27)] public string Reason { get; set; } = "";
    [ProtoMember(28)] public double EquilibriumDays { get; set; }
    [ProtoMember(29)] public double NextSaleDays { get; set; }
    [ProtoMember(30)] public double EventDays { get; set; }
    [ProtoMember(31)] public string Source { get; set; } = "";
    [ProtoMember(32)] public string Confidence { get; set; } = "";
    [ProtoMember(33)] public int GroupQuantity { get; set; }
    [ProtoMember(34)] public string Rule { get; set; } = "";
}

[ProtoContract]
public sealed class MarketProgress
{
    [ProtoMember(1)] public int Level { get; set; }
    [ProtoMember(2)] public int Points { get; set; }
    [ProtoMember(3)] public int Qualified { get; set; }
    [ProtoMember(4)] public double Pending { get; set; }
    [ProtoMember(5)] public double Closes { get; set; }
    [ProtoMember(6)] public double Capacity { get; set; }
    [ProtoMember(7)] public double Capital { get; set; }
    [ProtoMember(8)] public int Required { get; set; }
}

[ProtoContract]
public sealed class TraderStateSyncPacket
{
    public bool NeedsRefresh(double day) => OperationId == 0 &&
        (Math.Floor(day) > Math.Floor(CurrentTotalDays) ||
         CurrentTotalDays < NextRefreshTotalDays && day >= NextRefreshTotalDays);

    [ProtoMember(1)] public long EntityId { get; set; }
    [ProtoMember(2)] public string TraderName { get; set; } = string.Empty;
    [ProtoMember(3)] public string Archetype { get; set; } = string.Empty;
    [ProtoMember(4)] public int TraderMoney { get; set; }
    [ProtoMember(5)] public double CurrentTotalDays { get; set; }
    [ProtoMember(6)] public double NextRefreshTotalDays { get; set; }
    [ProtoMember(7)] public List<WantedItemEntry> WantedItems { get; set; } = [];
    [ProtoMember(8)] public List<StockOfferEntry> SellingOffers { get; set; } = [];
    [ProtoMember(9)] public List<SellSlotValuationEntry> SellSlotQuotes { get; set; } = [];
    [ProtoMember(10)] public double TraderRewardBonusPct { get; set; }
    [ProtoMember(12)] public string EconomyModeCode { get; set; } = string.Empty;
    [ProtoMember(13)] public int Protocol { get; set; }
    [ProtoMember(14)] public long Revision { get; set; }
    [ProtoMember(15)] public long OperationId { get; set; }
    [ProtoMember(16)] public int TransportFee { get; set; }
    [ProtoMember(17)] public int PlayerDelta { get; set; }
    [ProtoMember(18)] public MarketProgress? Progress { get; set; }
}

[ProtoContract]
public sealed class BuyCartLine
{
    [ProtoMember(1)] public int SellingSlotIndex { get; set; }
    [ProtoMember(2)] public int PackCount { get; set; }
}

[ProtoContract]
public sealed class SellSlotQuoteRequestPacket
{
    [ProtoMember(1)] public long EntityId { get; set; }
    [ProtoMember(2)] public bool Refresh { get; set; }
}

[ProtoContract]
public sealed class SellSlotQuoteResponsePacket
{
    [ProtoMember(1)] public long EntityId { get; set; }
    [ProtoMember(2)] public List<SellSlotValuationEntry> SellSlotQuotes { get; set; } = [];
    [ProtoMember(3)] public TraderStateSyncPacket? State { get; set; }
}

[ProtoContract]
public sealed class OpenTraderRequestPacket
{
    [ProtoMember(1)] public long EntityId { get; set; }
}

[ProtoContract]
public sealed class InspectTraderRequestPacket
{
    [ProtoMember(1)] public long EntityId { get; set; }
}

[ProtoContract]
public sealed class CloseTradeSessionPacket
{
    [ProtoMember(1)] public long EntityId { get; set; }
}

[ProtoContract]
public sealed class TradeRequestPacket
{
    [ProtoMember(1)] public long EntityId { get; set; }
    [ProtoMember(2)] public List<BuyCartLine> BuyCart { get; set; } = [];
    [ProtoMember(3)] public int Protocol { get; set; }
    [ProtoMember(4)] public long Revision { get; set; }
    [ProtoMember(5)] public long OperationId { get; set; }
}

[ProtoContract]
public sealed class TradeResponsePacket
{
    [ProtoMember(1)] public bool Success { get; set; }
    [ProtoMember(3)] public TraderStateSyncPacket? UpdatedState { get; set; }
    [ProtoMember(4)] public string MessageKey { get; set; } = string.Empty;
    [ProtoMember(5)] public List<string> MessageArgs { get; set; } = [];
}

[ProtoContract]
public sealed class DirectoryOpenRequestPacket
{
}

[ProtoContract]
public sealed class KnownTraderDto
{
    [ProtoMember(1)] public long EntityId { get; set; }
    [ProtoMember(2)] public string TraderName { get; set; } = string.Empty;
    [ProtoMember(3)] public string Archetype { get; set; } = string.Empty;
    [ProtoMember(4)] public int PosX { get; set; }
    [ProtoMember(5)] public int PosY { get; set; }
    [ProtoMember(6)] public int PosZ { get; set; }
    [ProtoMember(7)] public double LastSeenTotalDays { get; set; }
    [ProtoMember(8)] public double NextRefreshTotalDays { get; set; }
    [ProtoMember(9)] public int TraderMoney { get; set; }
    [ProtoMember(10)] public List<WantedItemEntry> WantedItems { get; set; } = [];
    [ProtoMember(11)] public List<StockOfferEntry> SellingOffers { get; set; } = [];
    [ProtoMember(12)] public double TraderRewardBonusPct { get; set; }
    [ProtoMember(13)] public bool CanTrade { get; set; }
    [ProtoMember(14)] public double TransportRatePerUnit { get; set; }
    [ProtoMember(15)] public MarketProgress? Progress { get; set; }
}

[ProtoContract]
public sealed class KnownTradersSyncPacket
{
    [ProtoMember(1)] public bool IsLiveSyncMode { get; set; }
    [ProtoMember(2)] public List<KnownTraderDto> Traders { get; set; } = [];
    [ProtoMember(3)] public double CurrentTotalDays { get; set; }
    [ProtoMember(4)] public bool IsInstantTradeEnabled { get; set; }
}

[ProtoContract]
public sealed class ConfigReloadedNotifyPacket
{
}
