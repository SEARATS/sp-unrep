using SeaPower;
using UNREP;

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

Check(DecoyRounds.Authored("mk~flare") == "mk", "Flare stock key");
Check(DecoyRounds.Authored("mk~chaff") == "mk", "Chaff stock key");
Check(DecoyRounds.Authored("mk~flare_test") == "mk~flare_test", "Preserve unrelated names");
var launcher = new WeaponSystemChaff();
Check(DecoyRounds.Of(launcher).Count == 0, "Uninitialized launcher");
#if SPLIT_ROUNDS
const string name = "mk~chaff";
var flare = launcher.Add("mk~flare", 4);
var separate = launcher.Add("other_flare", 1);
#else
const string name = "mk";
#endif
var chaff = launcher.Add(name, 2);
var stocks = DecoyRounds.Of(launcher);
var stock = stocks.Single(s => s.Reference == "mk");
Check(stock.Loaded == 2 && stock.Capacity == 5 && stock.RoundPrice == 3, "Authored stock");
stock.Load(0);
stock.Load(-1);
Check(launcher._isEmpty && chaff.Added == 0, "No change without delivery");
stock.Load(2);
Check(!launcher._isEmpty && stock.Loaded == 4 && chaff.Added == 2, "Partial refill");
stock.Load(9);
Check(stock.Loaded == 5 && chaff.Added == 3 && launcher.getLoadedAmmoCount(name) == 5, "Cap refill");
#if SPLIT_ROUNDS
Check(stocks.Count == 2 && flare.Added == 1 && launcher.getLoadedAmmoCount("mk~flare") == 5, "Cap each band independently");
Check(separate.Added == 0, "Independent flare unchanged");
stocks.Single(s => s.Reference == "other_flare").Load(1);
Check(separate.Added == 1 && stock.Loaded == 5, "Independent flare refill");
#endif
launcher.HasMagazine = true;
Check(DecoyRounds.Of(launcher).Count == 0, "No duplicate stock on magazine-backed launchers");
Console.WriteLine($"Passed decoy inventory checks for {name}");

// Deliberately compile two mutually exclusive layouts. Direct references to
// version-specific fields must fail on the opposite build.
namespace SeaPower
{
    internal sealed class Ammunition(string name)
    {
        public readonly (string _ammunitionFileName, float _ammoPoints) _ap = (name, 3);
    }

    internal sealed class ChaffAttacher
    {
        public int Added;
        public void AddChaffAmmo(int count) => Added += count;
    }

    internal sealed class WeaponSystemChaff
    {
        public sealed class Parameters { public int _internalAmmoCount = 5; }
        public readonly Parameters _vwp = new();
        public bool _isEmpty = true;
        public bool HasMagazine;
        public bool hasAMagazine() => HasMagazine;
        private readonly Dictionary<string, int> loaded = [];
        public int getLoadedAmmoCount(string name) => loaded[name];
        public void increaseLoadedAmmoCount(string name) => loaded[name]++;
#if SPLIT_ROUNDS
        private sealed class Round(Ammunition ammo, ChaffAttacher attacher)
        {
            public readonly Ammunition Ammo = ammo;
            public readonly ChaffAttacher Attacher = attacher;
        }
        private readonly List<Round> _rounds = [];
#else
        public Ammunition? _ammoInUse;
        private ChaffAttacher? _chaff;
#endif
        public ChaffAttacher Add(string name, int count)
        {
            loaded.Add(name, count);
            var attacher = new ChaffAttacher();
#if SPLIT_ROUNDS
            _rounds.Add(new(new(name), attacher));
#else
            _ammoInUse = new(name);
            _chaff = attacher;
#endif
            return attacher;
        }
    }
}
