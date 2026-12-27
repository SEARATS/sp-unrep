namespace UNREP;

// Hull mappings, launcher rule and profile weights adapted from SocRefleX27's MNO.
// See MNO-LICENSE.txt. No MNO vessel definition or cargo quantity is installed.
internal enum AmmoProfile { Fleet, Limited, Oiler }

public enum ReloadAccess
{
    Magazine, Excluded, Decoy, Native, Automatic, MagazineFed, WrongRound,
    NotLauncher, ExplicitlyDisabled, AutomaticDisabled, VanillaExcluded
}

internal readonly record struct LauncherOptions(bool AutoEnable, bool RespectExplicit, bool IncludeVanilla)
{
    internal ReloadAccess Access(bool native, bool magazine, bool originalRound, bool launcher,
        bool explicitSetting, bool vanilla)
    {
        if (magazine) return ReloadAccess.MagazineFed;
        if (!originalRound) return ReloadAccess.WrongRound;
        if (native) return ReloadAccess.Native;
        if (!launcher) return ReloadAccess.NotLauncher;
        if (explicitSetting && RespectExplicit) return ReloadAccess.ExplicitlyDisabled;
        if (!AutoEnable) return ReloadAccess.AutomaticDisabled;
        return vanilla && !IncludeVanilla ? ReloadAccess.VanillaExcluded : ReloadAccess.Automatic;
    }
}

internal static class CompatibilityRules
{
    // Match the game's hull-specific surface transition. Both quantities are in Unity units.
    internal static bool Surfaced(bool submerged, double desiredAltitude, double height, double bowDepth) =>
        !submerged && desiredAltitude >= 0 && height >= -Math.Max(0, bowDepth);

    internal static string Rigging(string id, string? requested)
    {
        if (string.IsNullOrWhiteSpace(requested))
            return id.ToLowerInvariant() switch
            {
                "usn_taoe_supply" or "jmsdf_aoe_mashuu" or "rn_aor_tide" or "plan_aor_type901" => "usn_aoe_sacramento",
                "usn_take_lewis_clark" => "usn_ae_kilauea",
                "usn_tao_kaiser" => "ae_ao_teide",
                "plan_aor_type903a" => "wp_vt_boris_chilikin",
                "rfn_aor_pashin" => "wp_vt_kazbek",
                _ => ""
            };
        var name = requested.Trim();
        return !name.Equals("None", StringComparison.OrdinalIgnoreCase)
            && name.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-') ? name : "";
    }

    private static readonly string[] Pools =
    [
        "Area-defense missiles", "Point-defense missiles", "Anti-ship missiles", "Heavy anti-ship missiles",
        "Land-attack missiles", "Lightweight torpedoes", "Heavyweight torpedoes", "ASW rockets and depth charges",
        "Naval gun ammunition", "Autocannon and CIWS", "Countermeasures"
    ];

    // Explicit pools (including zero) win. Spend only unassigned points on the remaining pools.
    internal static void Allocate(AmmoProfile profile, int budget, Dictionary<string, int> capacities)
    {
        (int[] weights, int decoys) = profile switch
        {
            AmmoProfile.Fleet => (new[] { 28, 10, 10, 5, 15, 6, 3, 4, 15, 4 }, 1000),
            AmmoProfile.Limited => (new[] { 30, 12, 12, 2, 8, 8, 3, 5, 15, 5 }, 600),
            AmmoProfile.Oiler => (new[] { 20, 15, 10, 0, 0, 10, 0, 5, 30, 10 }, 300),
            _ => throw new ArgumentOutOfRangeException(nameof(profile))
        };
        long remaining = budget - capacities.Values.Sum(n => (long)n);
        if (remaining <= 0) return;
        // Keep a small hold useful even when the entire budget is less than the decoy allowance.
        int allowance = Math.Min(decoys, budget / 10);
        if (allowance > 0 && !capacities.ContainsKey(Pools[^1]))
        {
            int assigned = (int)Math.Min(remaining, allowance);
            capacities.Add(Pools[^1], assigned);
            remaining -= assigned;
        }
        int total = 0;
        for (int i = 0; i < weights.Length; i++)
            if (!capacities.ContainsKey(Pools[i])) total += weights[i];
        for (int i = 0; i < weights.Length && total > 0; i++)
        {
            if (weights[i] == 0 || capacities.ContainsKey(Pools[i])) continue;
            int amount = (int)((remaining * weights[i] + total / 2) / total);
            if (amount > 0) capacities.Add(Pools[i], amount);
            remaining -= amount;
            total -= weights[i];
        }
    }

    // Conservative fallback for uncatalogued ship rounds. Never guess a price.
    internal static string Infer(string type, string target, string landAttack, float massKg, float price)
    {
        bool knownMass = massKg > 0 && float.IsFinite(massKg);
        return type.Trim().ToUpperInvariant() switch
        {
            "CHAFF" or "NOISEMAKER" or "MOSS" => Pools[10],
            "RBU" or "ASROC" or "DEPTHCHARGE" => Pools[7],
            "TORPEDO" when knownMass => Pools[massKg >= 800 ? 6 : 5],
            "PROJECTILE" when knownMass => Pools[massKg >= 2 ? 8 : 9],
            "MISSILE" => target.Trim().ToUpperInvariant() switch
            {
                "ASW" => Pools[7],
                "AAW" when knownMass => Pools[massKg >= 300 ? 0 : 1],
                "ASUW" when landAttack.Trim().ToUpperInvariant() is "INSTALLATION" or "MOBILE" => Pools[4],
                "ASUW" when price > 0 && float.IsFinite(price) => Pools[price > 2000 ? 3 : 2],
                _ => ""
            },
            _ => ""
        };
    }
}
