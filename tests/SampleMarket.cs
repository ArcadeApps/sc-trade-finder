namespace TradeFinder.Tests;

internal static class SampleMarket
{
    internal static Market Create() => new([
        new(1, "TDD", "Stanton", PlanetName: "ArcCorp", IdPlanet: 4, OrbitName: "ArcCorp", IdOrbit: 4, CityName: "Area 18"),
        new(2, "Admin", "Stanton", PlanetName: "ArcCorp", IdPlanet: 4, OrbitName: "ArcCorp Lagrange Point 1", IdOrbit: 326, SpaceStationName: "Area18"),
        new(3, "Far away", "Pyro", OrbitName: "ArcCorp", IdOrbit: 4),
        new(4, "Unavailable", "Stanton", IsAvailableLive: 0),
        new(5, "Closed", "Stanton", IsAvailable: 0)
    ], [
        new(1, 1, "Gold", 100, 300, 30, null, 100),
        new(2, 1, "Gold", 0, 150, null, 20, 200),
        new(3, 1, "Gold", 0, 200, null, 40, 100),
        new(4, 1, "Gold", 0, 900),
        new(5, 1, "Gold", 0, 1000)
    ], 1000);
}
