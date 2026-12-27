using System.Runtime.CompilerServices;
using HarmonyLib;
using SeaPower;

namespace UNREP;

internal class SupplyBin(string key, string name, double capacity, double amount)
{
    internal string Key { get; } = key;
    internal string Name { get; } = name;
    internal double Capacity { get; } = capacity;
    internal bool IsFuelCargo => Key == "CargoFuel";
    internal bool IsAviationFuel => Key == "AviationFuel";
    internal string StockKey => IsAviationFuel ? "aviation-fuel" : Key == "Fuel" || IsFuelCargo ? "fuel" : "unrep/" + Key;
    internal string Location => Key switch
    {
        "Fuel" => "Fuel Tanks",
        "CargoFuel" => "Cargo Fuel Tanks",
        "AviationFuel" => "Aviation Fuel Tanks",
        "Water" => "Freshwater Tanks",
        _ => "Cargo Hold"
    };
    internal bool Enabled => SupplyTuning.ReserveEnabled(Key);
    private double storedAmount = Math.Clamp(amount, 0, capacity);
    internal double Amount { get => storedAmount; set => storedAmount = Math.Clamp(value, 0, Capacity); }
    internal void Change(double delta) => Amount += delta;
}

[HarmonyPatch]
internal static class SupplyInventory
{
    private static readonly ConditionalWeakTable<ObjectBase, List<SupplyBin>> Bins = new();
    private sealed record Hull(bool Vanilla);
    private static readonly ConditionalWeakTable<ObjectBase, Hull> StockHull = new();
    private static readonly ConditionalWeakTable<WeaponMagazineSystem, HashSet<string>> ExcludedRounds = new();

    private static HashSet<string> ReadExcludedRounds(WeaponMagazineSystem magazine)
    {
        var ini = magazine._baseObject?._obp.Simple?._ini;
        if (ini?.readValue("UNREP", "HypotheticalReloads", false) == true) return [];
        string excluded = ini?.readValue(magazine._sectionName, "UNREPExcludedAmmo", "") ?? "";
        return new(excluded.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()), StringComparer.OrdinalIgnoreCase);
    }

    internal static List<SupplyBin> Additional(ObjectBase ship) => Bins.GetValue(ship, unit =>
    {
        List<SupplyBin> bins = [];
        foreach (var (key, name) in new[]
        {
            ("Fuel", "Fuel reserve"), ("Food", "Food"),
            ("Water", "Fresh water"), ("SpareParts", "Spare parts"),
        })
        {
            // Submarines keep their own power model. Only fit a fuel store on explicit request.
            if (unit is Submarine && key == "Fuel" && SupplyTuning.ShipQuantity(unit, "FuelCapacityKg") == null) continue;
            bins.Add(new(key, name, SupplyTuning.Value(unit, key + "Capacity"), SupplyTuning.Value(unit, key)));
        }
        if (unit is not Vessel surface) return bins;
        double capacity = SupplyTuning.ShipQuantity(surface, "CargoFuelCapacityKg") ?? 0;
        if (capacity > 0 && !unit._obp._supplySystems.Any(system => system.FuelCargoCapacity > 0))
            bins.Add(new("CargoFuel", "Replenishment fuel", capacity, SupplyTuning.ShipQuantity(surface, "CargoFuelKg") ?? capacity));
        double aviationFuel = SupplyTuning.AviationFuelCapacity(surface);
        if (aviationFuel > 0) bins.Add(new("AviationFuel", "Aviation fuel", aviationFuel, SupplyTuning.Value(unit, "AviationFuel")));
        return bins;
    });

    internal static List<SupplyStock> Read(ObjectBase ship, bool includeDisabled = false)
    {
        List<SupplyStock> stocks = [];
        foreach (var bin in Additional(ship))
        {
            if (!includeDisabled && !bin.Enabled) continue;
            stocks.Add(new(bin.StockKey, bin.StockKey is "fuel" or "aviation-fuel" ? "Fuel" : "Provisions and spares",
                bin.Name, bin.Location, "kg",
                () => bin.Amount, () => bin.Capacity, bin.Change, showWhenEmpty: true)
            {
                IsFuelCargo = bin.IsFuelCargo,
                RatePerHour = bin.IsFuelCargo || bin.IsAviationFuel ? null : () => SupplyConsumption.For(ship).Rate(bin),
                IsEnabled = () => bin.Enabled
            });
        }

        foreach (var magazine in ship._obp._magazineSystems.Concat(ship._obp._campaignMagazineSystems).Distinct())
        foreach (var ammo in magazine._ammunitionList.Distinct())
        {
            string nativeName = ammo._ap._ammunitionFileName;
            string reference = DecoyRounds.Authored(nativeName);
            bool restricted = ExcludedRounds.GetValue(magazine, ReadExcludedRounds).Contains(reference);
            stocks.Add(new("ammo/" + reference, "Ship ammunition", SupplyLabels.Ammunition(reference), SupplyLabels.Location(magazine._systemName), "units",
                () => ammo._ap._magazineAmmoCount, () => magazine._initialAmmoCount.GetValueOrDefault(ammo), restricted ? null : delta =>
                {
                    ammo._ap._magazineAmmoCount += (int)delta;
                    if (!magazine._isCampaignMagazine) ship.changeAmmunitionAmount(nativeName, (int)delta);
                }, () => !magazine.Inoperable.Value, showWhenEmpty: true) { RoundPrice = ammo._ap._ammoPoints, Access = restricted ? ReloadAccess.Excluded : ReloadAccess.Magazine });
        }
        foreach (var chaff in ship._obp._weaponSystems.OfType<WeaponSystemChaff>())
        foreach (var round in DecoyRounds.Of(chaff))
        {
            stocks.Add(new("ammo/" + round.Reference, "Mounted weapons", SupplyLabels.Ammunition(round.Reference),
                SupplyLabels.Location(chaff._systemName), "units", () => round.Loaded, () => round.Capacity,
                delta => round.Load((int)delta), () => !chaff.Inoperable.Value && !chaff._isReloading, showWhenEmpty: true)
                { ReceiveOnly = true, RoundPrice = round.RoundPrice, Access = ReloadAccess.Decoy });
        }
        var ini = ship._obp.Simple?._ini;
        var options = SupplyTuning.Launchers;
        bool allow = ini?.readValue("UNREP", "AutoEnableLauncherReloads", options.AutoEnable, performLogging: false) ?? options.AutoEnable;
        options = options with { AutoEnable = allow };
        // Both surface ships and submarines live under original/vessels.
        bool vanilla = allow && !options.IncludeVanilla && StockHull.GetValue(ship, unit =>
            new(File.Exists(Path.Combine(UnityEngine.Application.streamingAssetsPath, "original", "vessels",
                unit._obp._objectIniName + ".ini")))).Vanilla;
        foreach (var weapon in ship._obp._weaponSystems)
        foreach (var container in weapon._containers)
        {
            var ammo = container._loadedAmmunition ?? container._initialAmmunition;
            if (ammo == null) continue;
            string reference = ammo._ap._ammunitionFileName;
            var access = options.Access(weapon._reloadableWithoutMagazine,
                weapon.hasAMagazine() || (!weapon._reloadableWithoutMagazine && ini?.doesKeyExist(weapon._sectionName, "AssociatedMagazine") == true),
                container._initialAmmunition == ammo, weapon is WeaponSystemLauncher && ini != null && container._initialAmmoCount > 0,
                ini?.doesKeyExist(weapon._sectionName, "ReloadableWithoutMagazine") == true, vanilla);
            bool reloadable = access is ReloadAccess.Native or ReloadAccess.Automatic;
            stocks.Add(new((reloadable ? "ammo/" : "mounted/") + reference, "Mounted weapons", SupplyLabels.Ammunition(reference),
                SupplyLabels.Location(weapon._systemName), "units", () => container._weapons.Count, () => container._initialAmmoCount,
                reloadable ? delta => container.LoadAmmo((int)delta) : null,
                () => !weapon.Inoperable.Value && !weapon._isReloading && !weapon._executingEngageTask,
                showWhenEmpty: container._initialAmmoCount > 0) { Access = access, ReceiveOnly = reloadable, RoundPrice = ammo._ap._ammoPoints });
        }

        if (ship is not Vessel vessel) return stocks;
        if (ship._obp._flightDeck is { } deck)
        {
            stocks.Add(new("ammo-points", "Aviation stores", "General ordnance", "Aviation Magazine", "points",
                () => deck._currentAmmo, () => deck._ammoCapacity, delta =>
                { deck._currentAmmo += (float)delta; deck.UpdateLoadoutsAvailability(); }, () => !deck.Inoperable.Value,
                showWhenEmpty: deck._ammoCapacity > 0));
            AddCategories(stocks, deck._accountableAmmunition, deck._accountableAmmunitionCapacity,
                "Aviation stores", "Aviation Magazine", () => deck.UpdateLoadoutsAvailability(), () => !deck.Inoperable.Value);
            foreach (var vehicle in deck._vehiclesOnBoard)
            foreach (var squadron in vehicle.Squadrons)
                stocks.Add(new("aircraft/" + vehicle._fileName, "Aircraft", vehicle.DisplayName,
                    squadron.DisplayName ?? squadron._name, "units", () => squadron.Numbers, () => double.NaN));
            foreach (var task in deck.FlightDeckTasks.OfType<PendingLaunchTask>())
                stocks.Add(new("preparing-aircraft", "Aircraft", task.AircraftType, "Preparing / ready", "units",
                    () => task.LaunchCount, () => double.NaN));
            foreach (var task in deck.FlightDeckTasks.Where(task => task is CoolDownTask))
                stocks.Add(new("servicing-aircraft", "Aircraft", task.AircraftType, "Recovery servicing", "units", () => 1, () => double.NaN));
        }
        foreach (var system in ship._obp._supplySystems)
        {
            string location = SupplyLabels.Storage(system._systemName);
            if (system.FuelCargoCapacity > 0 || system.FuelCargoCurrent > 0)
                stocks.Add(new("fuel", "Fuel", "Replenishment fuel", "Cargo Fuel Tanks", "kg",
                    () => system.FuelCargoCurrent, () => system.FuelCargoCapacity,
                    system._useLoadoutFuelAsCargo ? null : delta => system._currentFuel += (float)delta,
                    () => !system.Inoperable.Value, showWhenEmpty: true) { IsFuelCargo = true });
            stocks.Add(new("ammo-points", "Replenishment cargo", "General ordnance", location, "points",
                () => system._currentAmmo, () => system._ammoCapacity, delta => system._currentAmmo += (float)delta,
                () => !system.Inoperable.Value));
            AddCategories(stocks, system._accountableAmmunition, system._accountableAmmunitionCapacity,
                "Replenishment cargo", location, () => { }, () => !system.Inoperable.Value,
                byReference: vessel.VP.Simple?._ini?.readValue(system._sectionName, "UNREPAmmoByReference", false) == true);
        }
        stocks.AddRange(AmmunitionPools.For(vessel));
        return stocks;
    }

    internal static string Structure(Vessel ship) => string.Join("|", ship._obp._flightDeck?.FlightDeckTasks
        .Select(task => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(task).ToString()) ?? []);

    internal static IEnumerable<SupplyStock> Transferable(ObjectBase ship, string key) =>
        Read(ship).Where(stock => stock.Key == key && stock.Transferable);

    internal static List<SupplyStock> Stacked(Vessel ship, bool includeDisabled = false, bool byLocation = false) => Read(ship, includeDisabled)
        .GroupBy(stock => new { stock.Key, stock.Category, stock.Name, stock.Unit, stock.CanChange, Location = byLocation ? stock.Location : null })
        .Select(group =>
        {
            var stock = SupplyStock.Stack(group.ToArray());
            if (stock.CanChange) stock.Minimum = () => SupplyPolicy.For(ship).Minimum(stock.Key);
            return stock;
        }).ToList();

    private static void AddCategories(List<SupplyStock> stocks, Dictionary<string, int> current,
        Dictionary<string, int> capacities, string category, string location, Action refresh, Func<bool> usable, bool byReference = false)
    {
        foreach (string key in current.Keys.Union(capacities.Keys).ToArray())
            stocks.Add(new((byReference ? "ammo/" : "category/") + key, category, byReference ? SupplyLabels.Ammunition(key) : SupplyLabels.Category(key), location, "units",
                () => current.GetValueOrDefault(key), () => capacities.GetValueOrDefault(key), delta =>
                { current[key] = current.GetValueOrDefault(key) + (int)delta; refresh(); }, usable,
                showWhenEmpty: byReference || category == "Aviation stores" && capacities.GetValueOrDefault(key) > 0)
                { IsFixedCargo = byReference });
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Vessel), nameof(Vessel.SaveStateToFile))]
    private static void Save(Vessel __instance, IniHandler ini, string sectionName)
    {
        SupplyPolicy.For(__instance).Save(ini, sectionName);
        AmmunitionPools.Persist(__instance, ini, sectionName, load: false);
        SaveBins(__instance, ini, sectionName);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Submarine), nameof(Submarine.SaveStateToFile))]
    private static void SaveBins(ObjectBase __instance, IniHandler ini, string sectionName)
    {
        if (Bins.TryGetValue(__instance, out var bins))
            foreach (var bin in bins)
            {
                double cargo = __instance is Vessel ship ? VertrepOperation.AirborneCargo(ship, "unrep/" + bin.Key) : 0;
                ini.writeValue(sectionName, "UNREP_" + bin.Key, (float)(bin.Amount + cargo));
            }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Vessel), nameof(Vessel.LoadStateFromFile))]
    private static void Load(Vessel __instance, IniHandler ini, string sectionName)
    {
        SupplyPolicy.For(__instance).Load(ini, sectionName);
        AmmunitionPools.Persist(__instance, ini, sectionName, load: true);
        LoadBins(__instance, ini, sectionName);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Submarine), nameof(Submarine.LoadStateFromFile))]
    private static void LoadBins(ObjectBase __instance, IniHandler ini, string sectionName)
    {
        foreach (var bin in Additional(__instance))
        {
            double amount = ini.readValue(sectionName, "UNREP_" + bin.Key, (float)bin.Amount);
            if (double.IsFinite(amount)) bin.Amount = Math.Clamp(amount, 0, bin.Capacity);
        }
    }
}
