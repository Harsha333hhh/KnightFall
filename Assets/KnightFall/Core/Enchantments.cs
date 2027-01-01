using System;

namespace KnightFall.Core
{
    /// <summary>Timed effects on one fighter. Each enchantment has its own rule, not just its own colour.</summary>
    public sealed class StatusEffects
    {
        public float BurnTime, BurnDps;
        public float PoisonTime, PoisonDps; public int PoisonStacks;
        public float ChillTime; public int ChillStacks;

        public bool Burning => BurnTime > 0;
        public bool Poisoned => PoisonTime > 0;
        public bool Chilled => ChillTime > 0;
        public float SpeedMultiplier => Chilled ? 1f - 0.2f * ChillStacks : 1f;
        public float StaminaRegenMultiplier => Poisoned ? 0.5f : 1f;

        /// <summary>Returns damage over time dealt during this step.</summary>
        public float Tick(float dt)
        {
            float damage = 0;
            if (BurnTime > 0) { float s = Math.Min(dt, BurnTime); damage += BurnDps * s; BurnTime -= s; }
            if (PoisonTime > 0)
            {
                float s = Math.Min(dt, PoisonTime); damage += PoisonDps * PoisonStacks * s; PoisonTime -= s;
                if (PoisonTime <= 0) PoisonStacks = 0;
            }
            if (ChillTime > 0) { ChillTime -= dt; if (ChillTime <= 0) ChillStacks = 0; }
            return damage;
        }

        /// <summary>A dodge roll smothers most of a fire.</summary>
        public void Smother() => BurnTime *= 0.35f;
        public void Cleanse() { BurnTime = PoisonTime = ChillTime = 0; PoisonStacks = ChillStacks = 0; }
    }

    public struct EnchantResult
    {
        public float BonusDamage, StaminaDrain, Heal, MaxStaminaLoss, ExtraKnockback;
        public bool Interrupt, Freeze;
    }

    public static class Enchantments
    {
        public static EnchantResult Apply(EnchantmentType type, Fighter attacker, Fighter victim,
            HitLocation location, float physicalDamage, CombatSettings s)
        {
            var r = new EnchantResult();
            float k = s.EnchantmentStrength, d = s.EnchantmentDuration;
            var fx = victim.Effects;
            switch (type)
            {
                case EnchantmentType.Fire: // strong short burn; refreshes, never stacks
                    r.BonusDamage = 4 * k;
                    fx.BurnDps = 6 * k; fx.BurnTime = 3 * d;
                    break;
                case EnchantmentType.Ice: // slows; third hit freezes solid for a moment
                    r.BonusDamage = 3 * k;
                    fx.ChillTime = 4 * d;
                    fx.ChillStacks = Math.Min(3, fx.ChillStacks + 1);
                    if (fx.ChillStacks == 3) { r.Freeze = true; fx.ChillStacks = 0; fx.ChillTime = 0; }
                    break;
                case EnchantmentType.Lightning: // instant; arcs through metal, breaks attacks
                    bool metal = victim.Armour[location].Class >= ArmourClass.Medium;
                    r.BonusDamage = (metal ? 14 : 7) * k;
                    r.StaminaDrain = 20 * k;
                    r.Interrupt = true;
                    break;
                case EnchantmentType.Poison: // weak but stacking and long; hampers stamina
                    fx.PoisonDps = 2 * k; fx.PoisonTime = 8 * d;
                    fx.PoisonStacks = Math.Min(3, fx.PoisonStacks + 1);
                    break;
                case EnchantmentType.Dark: // life steal and lasting exhaustion
                    r.BonusDamage = 6 * k;
                    r.Heal = (physicalDamage + r.BonusDamage) * 0.25f * k;
                    r.MaxStaminaLoss = 8 * k;
                    break;
                case EnchantmentType.Holy: // punishes the wounded, cleanses the wielder, blasts back
                    r.BonusDamage = (victim.Health < victim.MaxHealth * 0.4f ? 18 : 6) * k;
                    r.ExtraKnockback = 2.5f * k;
                    attacker.Effects.Cleanse();
                    break;
            }
            return r;
        }
    }
}
