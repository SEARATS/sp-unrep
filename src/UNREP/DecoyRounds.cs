// Adapted from SEST-DEV's Modern Naval Operations compatibility patch.
// One authored round can have separate chaff and flare counts on the launcher.
using System.Collections;
using System.Reflection;
using SeaPower;

namespace UNREP;

internal sealed class DecoyRounds(WeaponSystemChaff launcher, string reference, Ammunition ammo)
{
    // Optional fields differ between game builds. Never bind either layout
    // directly in the assembly or make the rest of Supplies depend on it.
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly FieldInfo? Rounds = typeof(WeaponSystemChaff).GetField("_rounds", Instance);
    private static readonly Type? Round = typeof(WeaponSystemChaff).GetNestedType("Round", BindingFlags.Public | BindingFlags.NonPublic);
    private static readonly FieldInfo? RoundAmmo = Round?.GetField("Ammo", Instance);
    private static readonly FieldInfo? RoundAttacher = Round?.GetField("Attacher", Instance);
    private static readonly FieldInfo? SingleAmmo = typeof(WeaponSystemChaff).GetField("_ammoInUse", Instance);
    private static readonly FieldInfo? SingleAttacher = typeof(WeaponSystemChaff).GetField("_chaff", Instance);

    private readonly List<(string Name, ChaffAttacher Attacher)> bands = [];
    internal string Reference { get; } = reference;
    internal float RoundPrice => ammo._ap._ammoPoints;
    internal int Capacity => launcher._vwp._internalAmmoCount;
    internal int Loaded => bands.Min(band => launcher.getLoadedAmmoCount(band.Name));

    internal void Load(int count)
    {
        if (count <= 0) return;
        foreach (var (name, attacher) in bands)
        {
            int add = Math.Min(count, Capacity - launcher.getLoadedAmmoCount(name));
            if (add <= 0) continue;
            for (int i = 0; i < add; i++) launcher.increaseLoadedAmmoCount(name);
            attacher.AddChaffAmmo(add);
            launcher._isEmpty = false;
        }
    }

    internal static List<DecoyRounds> Of(WeaponSystemChaff launcher)
    {
        List<DecoyRounds> result = [];
        if (launcher.hasAMagazine()) return result;
        if (RoundAmmo != null && RoundAttacher != null && Rounds?.GetValue(launcher) is IEnumerable rounds)
        {
            foreach (var item in rounds)
                if (Round?.IsInstanceOfType(item) == true)
                    Add(RoundAmmo.GetValue(item) as Ammunition, RoundAttacher.GetValue(item) as ChaffAttacher);
        }
        else
            Add(SingleAmmo?.GetValue(launcher) as Ammunition, SingleAttacher?.GetValue(launcher) as ChaffAttacher);
        return result;

        void Add(Ammunition? ammunition, ChaffAttacher? attacher)
        {
            if (ammunition == null || attacher == null) return;
            string name = ammunition._ap._ammunitionFileName;
            if (string.IsNullOrEmpty(name)) return;
            string key = Authored(name);
            var round = result.Find(r => string.Equals(r.Reference, key, StringComparison.OrdinalIgnoreCase));
            if (round == null) result.Add(round = new(launcher, key, ammunition));
            if (!round.bands.Any(band => band.Name == name)) round.bands.Add((name, attacher));
        }
    }

    internal static string Authored(string name) =>
        name.EndsWith("~chaff", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith("~flare", StringComparison.OrdinalIgnoreCase) ? name[..^6] : name;
}
