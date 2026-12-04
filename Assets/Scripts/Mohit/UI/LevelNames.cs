namespace Mohit.MetaSystems
{
    public static class LevelNames
    {
        public static readonly string[] All =
        {
            "Vault Entry", "Containment Pit", "Ghost Gate", "Gantry Ambush", "Sweep Protocol",
            "Twin Vault", "Grid Blackout", "Laser Conduit", "Convergence Hall", "Vault Breakout",
            "The Snare", "The Conveyor", "The Breaker", "Razor Ribbon", "Protocol Zero"
        };

        public static string Get(int levelId) =>
            levelId >= 1 && levelId <= All.Length ? All[levelId - 1] : "Unknown";
    }
}