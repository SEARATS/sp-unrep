using SeaPower;
using UNREP;
using static UNREP.CompatibilityRules;

int checks = 0;
void Check(bool result, string description)
{
    if (!result) throw new Exception(description);
    checks++;
}

foreach (string id in new[] { "usn_taoe_supply", "jmsdf_aoe_mashuu", "rn_aor_tide", "plan_aor_type901",
    "usn_take_lewis_clark", "usn_tao_kaiser", "plan_aor_type903a", "rfn_aor_pashin" })
{
    var file = Path.Combine(AppContext.BaseDirectory, "rigging", Rigging(id, null) + "_unrep_rigging.ini");
    string data = File.ReadAllText(file);
    Check(data.Contains("[UNREPStarboard]") && data.Contains("[UNREPPort]"), id);
    Check(Rigging(id, "None") == "", "opt-out");
}
Check(Rigging("usn_taoe_supply", "custom") == "custom" && Rigging("", "../x") == "", "override");
foreach (var profile in Enum.GetValues<AmmoProfile>())
foreach (int budget in new[] { 1, 134, 100000, int.MaxValue })
{
    Dictionary<string, int> bins = new(StringComparer.OrdinalIgnoreCase);
    Allocate(profile, budget, bins);
    Check(bins.Values.Sum() == budget, "point conservation");
    Check(profile != AmmoProfile.Oiler || !bins.ContainsKey("Heavyweight torpedoes"), "oiler scope");
}
Dictionary<string, int> overrides = new(StringComparer.OrdinalIgnoreCase)
    { ["countermeasures"] = 0, ["Naval gun ammunition"] = 501 };
Allocate(AmmoProfile.Fleet, 12000, overrides);
Check(overrides.Values.Sum() == 12000 && overrides["Countermeasures"] == 0 && overrides["Naval gun ammunition"] == 501, "overrides");
Check(Infer("Missile", "AAW", "", 350, 800) == "Area-defense missiles", "SAM");
Check(Infer("Missile", "ASuW", "Installation", 350, 800) == "Land-attack missiles", "land");
Check(Infer("Projectile", "AAW", "", 0.3f, 1) == "Autocannon and CIWS", "CIWS");
Check(Infer("Torpedo", "", "", 900, 45) == "Heavyweight torpedoes", "torpedo");
Check(Infer("Unknown", "", "", 500, 50) == "" && Infer("Torpedo", "", "", float.NaN, 5) == "", "unknown");
var auto = new LauncherOptions(true, true, false);
Check(auto.Access(false, false, true, true, false, false) == ReloadAccess.Automatic, "automatic");
Check(auto.Access(false, false, true, true, false, true) == ReloadAccess.VanillaExcluded, "stock");
Check(auto.Access(false, false, true, true, true, false) == ReloadAccess.ExplicitlyDisabled, "explicit");
Check(auto.Access(false, true, true, true, false, false) == ReloadAccess.MagazineFed, "magazine");
Check(auto.Access(false, false, false, true, false, false) == ReloadAccess.WrongRound, "alternate round");
Check(default(LauncherOptions).Access(false, false, true, true, false, false) == ReloadAccess.AutomaticDisabled, "opt-in");
Check(default(LauncherOptions).Access(true, false, true, true, true, true) == ReloadAccess.Native, "native");

Vessel ship = new();
Submarine sub = new();
double points = 300, rounds = 0, fixedRounds = 1;
ship.Stocks.Add(new("pool/Heavyweight torpedoes", "", "Heavyweight torpedoes", "", "points",
    () => points, () => 300, delta => points += delta) { IsAmmoPool = true });
sub.Stocks.Add(new("ammo/test", "", "test", "magazine", "units",
    () => rounds, () => 6, delta => rounds += delta) { RoundPrice = 100 });
Check(!UNREPApi.IsSupplier(ship), "inactive");
UNREPApi.IsActive = true;
Check(UNREPApi.ManagesSupply(ship) && UNREPApi.IsSupplier(ship), "supplier recognized");
Check(UNREPApi.CanReplenish(ship, sub) && SupplyTransfers.Jobs.Count == 0, "preview without queuing");
SupplyPolicy.Reserve = 250;
Check(UNREPApi.CheckReloads(ship, sub).Single().Status == ReloadStatus.Reserved, "reserve");
SupplyPolicy.Reserve = 0;
sub.IsSubmerged.Value = true;
Check(!UNREPApi.CanReplenish(ship, sub), "underwater");
sub.IsSubmerged.Value = false;
sub._height = -0.081f;
Check(!UNREPApi.CanReplenish(ship, sub), "sail alone insufficient");
sub._height = -0.079f;
Check(UNREPApi.CanReplenish(ship, sub), "bow afloat with trim");
var visit = SupplyTransfers.Plan(ship, sub);
Check(SupplyTransfers.Queue(visit) == "Ship queued", "surface");
visit.Update(1);
Check(rounds == 1 && points == 200 && visit.Current != null, "debit");
sub.DesiredAltitude.Value = -1;
visit.Update(10);
Check(rounds == 1 && points == 200 && visit.Finished && visit.Station?.Released == true, "dive abort");
Check(!UNREPApi.CanReplenish(ship, sub), "no requeue on dive");
ship.Stocks.Add(new("ammo/test", "", "test", "", "units",
    () => fixedRounds, () => 1, delta => fixedRounds += delta) { IsFixedCargo = true });
var result = UNREPApi.CheckReloads(ship, sub).Single();
Check(result.Source == "ammo/test" && result.AvailableRounds == 1 && fixedRounds == 1, "fixed cargo precedence");
Vessel other = new();
other.Stocks.Add(new("ammo/unknown", "", "", "", "units", () => 0, () => 6, delta => { }));
other.Stocks.Add(new("mounted/test", "", "", "", "units", () => 0, () => 6)
    { Access = ReloadAccess.ExplicitlyDisabled });
other.Stocks.Add(new("ammo/test", "", "", "", "units", () => 0, () => 6, delta => { }));
var missing = UNREPApi.CheckReloads(new Vessel(), other);
Check(missing[0].Status == ReloadStatus.NoPool, "unclassified");
Check(missing[1].Status == ReloadStatus.InventoryOnly && missing[1].Access == ReloadAccess.ExplicitlyDisabled, "authored exclusion");
Check(missing[2].Status == ReloadStatus.InvalidPrice, "missing price");
other.Stocks[2].RoundPrice = 4;
Check(UNREPApi.CheckReloads(new Vessel(), other)[2].Status == ReloadStatus.NoMatchingStock, "unstocked");
other.Stocks[2].ReceiveOnly = true;
Check(UNREPApi.CheckReloads(other, sub).Single().Status == ReloadStatus.NoMatchingStock, "launcher cannot supply");
Check((auto with { IncludeVanilla = true }).Access(false, false, true, true, false, true) == ReloadAccess.Automatic, "stock opt-in");
Check((auto with { RespectExplicit = false }).Access(false, false, true, true, true, false) == ReloadAccess.Automatic, "explicit opt-in");
Console.WriteLine($"{checks} compatibility checks passed.");
