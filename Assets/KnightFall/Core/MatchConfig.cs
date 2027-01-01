using System;

namespace KnightFall.Core
{
    [Serializable]
    public class OpponentConfig
    {
        public string Weapon = "Longsword";
        public ArmourClass Armour = ArmourClass.Medium;
        public Difficulty Difficulty = Difficulty.Normal;
        public EnchantmentType Enchantment = EnchantmentType.None;
        public float HealthMultiplier = 1, DamageMultiplier = 1, SpeedMultiplier = 1;
    }

    [Serializable]
    public class MatchConfig
    {
        public const int MaxOpponents = 10;
        public int OpponentCount = 1;
        public OpponentConfig[] Opponents = NewOpponents();
        public ArmourClass PlayerArmour = ArmourClass.Medium;
        public EnchantmentType PlayerEnchantment = EnchantmentType.None;
        public CombatSettings Settings = new CombatSettings();

        static OpponentConfig[] NewOpponents()
        {
            var a = new OpponentConfig[MaxOpponents];
            for (int i = 0; i < a.Length; i++) a[i] = new OpponentConfig();
            return a;
        }
    }
}
