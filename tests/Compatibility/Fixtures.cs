// Small in-memory game boundary. The queue, debit, matching and API are production code.
using SeaPower;
using UNREP;

namespace SeaPower
{
    internal class Property<T>(T initial) { internal T Value { get; set; } = initial; }
    internal class SupplySystem { internal string _sectionName => ""; }
    internal class Parameters
    {
        internal List<SupplySystem> _supplySystems { get; } = [];
        internal Parameters Simple => this;
        internal Parameters _ini => this;
        internal bool readValue(string section, string key, bool fallback, bool performLogging) => fallback;
    }
    public class ObjectBase
    {
        internal List<SupplyStock> Stocks { get; } = [];
        internal Parameters _obp { get; } = new();
        internal bool IsDestroyed => false;
        internal bool IsPlayerUnit => true;
        internal bool AcceptsOrdersFromPlayer => true;
        internal Property<bool> SupplyAllowed { get; } = new(true);
        internal int _taskforce => 1;
        internal float _velocityInKnots => 5;
        internal ObjectBase transform => this;
        internal int position => 0;
    }
    public class Vessel : ObjectBase { internal bool IsFormationWingman => false; }
    public class Submarine : ObjectBase
    {
        internal Property<bool> IsSubmerged { get; } = new(false);
        internal Property<float> DesiredAltitude { get; } = new(0);
        internal Submarine _geoPosition => this;
        internal Submarine SP => this;
        internal float _bowUnderWater => 0.09f;
        internal float _trimDepth => 0.01f;
        internal float _height { get; set; }
    }
    internal class ObjectsManager;
    internal static class Singleton<T> where T : new()
    {
        internal static bool InstanceExists() => true;
        internal static T Instance { get; } = new();
    }
    internal static class GameTime { internal static float missionSessionTime => 1; }
}
namespace UnityEngine
{
    internal static class Vector3 { internal static int Distance(int x, int y) => 0; }
}
namespace UNREP
{
    internal class InventorySummary() : SupplyStock("", "", "", "", "", () => 0, () => 0);
    internal static class SupplyInventory
    {
        internal static List<SupplyStock> Read(ObjectBase ship) => ship.Stocks;
        internal static IEnumerable<SupplyStock> Transferable(ObjectBase ship, string key) =>
            ship.Stocks.Where(s => s.Key == key && s.Transferable);
    }
    internal class SupplyPolicy
    {
        private static readonly SupplyPolicy Policy = new();
        internal bool Unrep { get; set; } = true;
        internal bool Vertrep => false;
        internal static SupplyPolicy For(Vessel ship) => Policy;
        internal static double Reserve { get; set; }
        internal static double Available(Vessel ship, SupplyStock stock) => Math.Max(0, stock.Withdrawable - Reserve);
    }
    internal static class SupplySettings
    {
        internal const int KgPerSecond = 1, ItemsPerSecond = 1, PointsPerSecond = 1, RangeNm = 1, MaxSpeed = 12;
        internal static bool AllowConcurrentUnrepAndVertrep => true;
    }
    internal static class SupplyTuning { internal static double? ShipQuantity(Vessel ship, string key) => null; }
    internal static class AmmunitionPools
    {
        internal static string Category(string reference) => reference == "test" ? "Heavyweight torpedoes" : "";
        internal static List<SupplyStock> For(Vessel ship) => ship.Stocks.Where(s => s.IsAmmoPool).ToList();
    }
    internal class AlongsideStation
    {
        internal AlongsideStation(SupplyTransfer job) { }
        internal bool Failed => false;
        internal bool Released { get; private set; }
        internal int Side => 1;
        internal string State => "Alongside";
        internal void Release() => Released = true;
        internal bool Update(bool leaving, double seconds) => true;
        internal AlongsideStation? Hose => null;
        internal bool BrokeAway => false;
        internal bool ReturnAlongGuide() => true;
        internal int Connect() => 1;
    }
    internal static class SupplySpeedLimits { internal static void Update() { } }
    internal static class MissionReplenishment
    {
        internal static void QueueOrders() { }
        internal static void Completed(SupplyTransfer job) { }
    }
    internal static class VertrepOperation
    {
        internal static void Clear() { }
        internal static void Update(double seconds) { }
        internal static bool Uses(ObjectBase ship) => false;
        internal static double IncomingCargo(ObjectBase ship, string key) => 0;
    }
}
