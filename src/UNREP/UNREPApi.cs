using SeaPower;

namespace UNREP;

public enum ReloadStatus
{
    Ready, InventoryOnly, Full, ReceiverBusy, NoPool, NoMatchingStock,
    InvalidPrice, SourceUnavailable, Reserved, InsufficientStock, Disabled
}

public sealed record ReloadCheck(string Reference, string Location, ReloadAccess Access, ReloadStatus Status,
    string Pool, string Source, double Loaded, double Capacity, double PointsPerRound, double AvailableRounds);

/// <summary>Read-only queries for other mods. Call from the game thread after units have loaded.</summary>
public static class UNREPApi
{
    public static bool IsActive { get; internal set; }

    /// <summary>Has dedicated replenishment stores, or was explicitly enabled as a supplier.</summary>
    public static bool IsSupplier(Vessel? ship) => IsActive && ship != null && ship._obp != null && !ship.IsDestroyed &&
        (ManagesSupply(ship) || ship._obp._supplySystems.Count > 0);

    /// <summary>Has UNREP-specific cargo or an active supplier policy, even if its hold is empty.</summary>
    public static bool ManagesSupply(Vessel? ship)
    {
        if (!IsActive || ship == null || ship._obp == null || ship.IsDestroyed) return false;
        var policy = SupplyPolicy.For(ship);
        if (policy.Unrep || policy.Vertrep || SupplyTuning.ShipQuantity(ship, "CargoFuelCapacityKg") > 0
            || AmmunitionPools.For(ship).Count > 0) return true;
        var ini = ship._obp.Simple?._ini;
        return ship._obp._supplySystems.Any(system =>
            ini?.readValue(system._sectionName, "UNREPAmmoByReference", false, performLogging: false) == true);
    }

    /// <summary>Can an alongside visit be queued now? Range and speed are checked during approach.</summary>
    public static bool CanReplenish(Vessel? supplier, ObjectBase? receiver) => QueueStatus(supplier, receiver).Length == 0;

    public static string QueueStatus(Vessel? supplier, ObjectBase? receiver)
    {
        if (!IsActive) return "UNREP inactive";
        if (supplier == null || receiver == null || !SupplyTransfers.Available(supplier)
            || !SupplyTransfers.Available(receiver) || supplier == receiver || supplier._taskforce != receiver._taskforce)
            return "Ship unavailable";
        var existing = SupplyTransfers.Jobs.FirstOrDefault(j => j.Source == supplier && j.Target == receiver);
        if (existing is { Finished: false }) return "Visit already queued";
        var preview = new SupplyTransfer(supplier, receiver);
        preview.SyncSupplies();
        if (existing != null)
            foreach (var plan in preview.Supplies)
                plan.Enabled = existing.Supplies.FirstOrDefault(p => p.Delivery.Key == plan.Delivery.Key)?.Enabled ?? true;
        return SupplyTransfers.QueueBlocked(preview);
    }

    /// <summary>Per-location ammunition compatibility, independent of orders, range and speed.</summary>
    public static IReadOnlyList<ReloadCheck> CheckReloads(Vessel supplier, ObjectBase receiver)
    {
        if (!IsActive || supplier == null || receiver == null || receiver is not (Vessel or Submarine)
            || supplier._obp == null || receiver._obp == null || supplier.IsDestroyed || receiver.IsDestroyed) return [];
        var sources = SupplyInventory.Read(supplier);
        var targets = SupplyInventory.Read(receiver);
        var offers = SupplyOffer.Match(sources, targets, AmmunitionPools.Category)
            .ToDictionary(o => o.Delivery.Key, StringComparer.OrdinalIgnoreCase);
        var visit = SupplyTransfers.Jobs.FirstOrDefault(j => j.Source == supplier && j.Target == receiver);
        List<ReloadCheck> checks = [];
        foreach (var stock in targets)
        {
            if (stock.IsFixedCargo || !(stock.Key.StartsWith("ammo/") || stock.Key.StartsWith("mounted/"))) continue;
            string reference = stock.Key[(stock.Key.IndexOf('/') + 1)..];
            string pool = AmmunitionPools.Category(reference);
            offers.TryGetValue(stock.Key, out var offer);
            double available = !stock.CanChange || offer == null ? 0
                : Math.Floor(offer.UnitsAvailable(SupplyPolicy.Available(supplier, offer.Source)));
            double price = stock.RoundPrice is >= 1e-9f and <= int.MaxValue ? (double)(decimal)stock.RoundPrice : 0;
            ReloadStatus status;
            if (!stock.CanChange) status = ReloadStatus.InventoryOnly;
            else if (!stock.Transferable) status = ReloadStatus.ReceiverBusy;
            else if (stock.Free < 1) status = ReloadStatus.Full;
            else if (offer == null) status = pool.Length == 0 ? ReloadStatus.NoPool
                : price == 0 ? ReloadStatus.InvalidPrice : ReloadStatus.NoMatchingStock;
            else if (visit?.Supplies.Any(p => p.Delivery.Key == stock.Key && !p.Enabled) == true) status = ReloadStatus.Disabled;
            else if (!offer.Source.Transferable) status = ReloadStatus.SourceUnavailable;
            else if (available < 1) status = offer.UnitsAvailable(offer.Source.Withdrawable) >= 1
                ? ReloadStatus.Reserved : ReloadStatus.InsufficientStock;
            else status = ReloadStatus.Ready;
            checks.Add(new(reference, stock.Location, stock.Access, status, pool, offer?.Source.Key ?? "",
                stock.Current, stock.Capacity, price, available));
        }
        return checks;
    }
}
