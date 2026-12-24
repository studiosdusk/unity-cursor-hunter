namespace CursorHunter.Contracts
{
    // These are design-time HP deltas, not the current HP after world, dice or debug modifiers.
    // Keep fractional income through combat settlement and use the same rate in research previews.
    public static class MonsterEconomy
    {
        // From Mask Ghost onward the subsequent +50% HP pass pays 30% more than v7.
        public static decimal GemMultiplier(string species) => species switch
        {
            "monster.02" => Rate(23, 26) * 4m / 3m,
            "monster.03" => Rate(30, 34) * 4m / 3m,
            "monster.04" => Rate(45, 52) * 1.30m,
            "monster.05" => Rate(68, 78) * 1.30m,
            // Snow Fairy and Hive gain another 30% on both base and researched sapphire.
            "monster.06" => Rate(90, 99) * 1.30m * 1.30m,
            "monster.07" => Rate(128, 150) * 1.30m * 1.30m,
            "monster.08" => Rate(150, 165) * 1.30m,
            "monster.09" => Rate(180, 198) * 1.30m,
            "monster.10" => Rate(270, 297) * 1.30m,
            _ => 1m
        };

        private static decimal Rate(int previous, int health) => 1m + 2m * (health - previous) / previous;
    }
}
