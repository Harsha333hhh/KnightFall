using System;

namespace KnightFall.Core
{
    public enum HitOutcome { Miss, Hit, Glance, Blocked, Parried, GuardBroken }

    public struct HitInfo
    {
        public HitLocation Location;
        public float TipSpeed;     // m/s measured from actual weapon motion
        public float ContactPoint; // 0 = grip, 1 = tip
        public bool FromFront;     // attacker is inside the defender's guard arc
        public float CritRoll;     // uniform 0..1, supplied by caller so results are testable
    }

    public struct HitResult
    {
        public HitOutcome Outcome;
        public float Damage, Knockback, StaggerTime; // Knockback = velocity change in m/s
        public bool Critical, Frozen;
    }

    public static class HitResolver
    {
        public static HitResult Resolve(Fighter attacker, Fighter defender, HitInfo hit,
            float attackerDamageMultiplier = 1f)
        {
            var result = new HitResult();
            if (!attacker.Alive || !defender.Alive || attacker.State != FighterState.Active || defender.Invulnerable)
                return result;

            var w = attacker.Weapon;
            var s = attacker.Settings;
            // A thrust drives a short straight line, so it needs far less tip speed than an arc.
            float nominal = attacker.Direction == AttackDirection.Thrust ? w.NominalTipSpeed * 0.3f : w.NominalTipSpeed;
            float speed = Clamp(hit.TipSpeed / nominal, 0.15f, 1.35f);
            float momentum = w.Mass * hit.TipSpeed * (attacker.Heavy ? 1.3f : 1f); // kg·m/s

            if (defender.State == FighterState.Blocking && hit.FromFront)
            {
                if (defender.Parrying)
                {
                    attacker.Deflect(0.75f);
                    defender.GrantRiposte();
                    defender.StopBlock();
                    result.Outcome = HitOutcome.Parried;
                    return result;
                }
                // Heavier, faster weapons cost more to stop; good guards cost less.
                float cost = (8 + momentum * 1.5f) * (1.3f - defender.Weapon.BlockEfficiency);
                bool broken = cost >= defender.Stamina;
                defender.DrainStamina(cost);
                result.Knockback = momentum / defender.TotalMass * 2f * s.Knockback;
                if (broken)
                {
                    defender.Stagger(1.1f);
                    result.Outcome = HitOutcome.GuardBroken;
                }
                else result.Outcome = HitOutcome.Blocked;
                attacker.Deflect(w.Recovery * 0.8f);
                return result;
            }

            // Cuts work best a little below the tip; hitting with the haft does little.
            float sweet = attacker.Direction == AttackDirection.Thrust
                ? 1f : Clamp(0.25f + hit.ContactPoint, 0.3f, 1f);
            var type = attacker.Direction == AttackDirection.Thrust && w.Type == DamageType.Slash
                ? DamageType.Pierce : w.Type;

            float raw = w.Damage * s.WeaponDamage * speed * sweet
                        * (attacker.Heavy ? 1.45f : 1f) * LocationMultiplier(hit.Location);
            result.Critical = hit.CritRoll < w.CritChance * (hit.Location == HitLocation.Head ? 2f : 1f);
            if (result.Critical) raw *= Math.Max(1f, w.CritMultiplier * s.CriticalDamage);

            var piece = defender.Armour[hit.Location];
            float protection = Clamp(piece.Protection(type) * s.ArmourProtection * (1f - w.ArmourPenetration), 0, 0.9f);
            float damage = raw * (1f - protection) * attackerDamageMultiplier;

            // A slow edge on plate skids off.
            bool glance = piece.Class == ArmourClass.Heavy && type == DamageType.Slash && speed < 0.6f;
            if (glance)
            {
                damage *= 0.3f;
                attacker.Deflect(0.6f);
            }

            result.Outcome = glance ? HitOutcome.Glance : HitOutcome.Hit;
            float impulse = momentum * (type == DamageType.Blunt ? 1.4f : 1f);
            result.Knockback = impulse / defender.TotalMass * 3f * s.Knockback;

            // Armoured (heavier) defenders are harder to rock off their feet.
            bool staggers = !glance && (impulse / defender.TotalMass > 0.23f || damage > 25f || result.Critical);

            var type2 = attacker.Enchantment;
            var magic = new EnchantResult();
            if (type2 != EnchantmentType.None && !glance)
                magic = Enchantments.Apply(type2, attacker, defender, hit.Location, damage, s);

            result.Damage = damage + magic.BonusDamage * attackerDamageMultiplier;
            result.Knockback += magic.ExtraKnockback;
            result.Frozen = magic.Freeze;
            if (magic.StaminaDrain > 0) defender.DrainStamina(magic.StaminaDrain);
            if (magic.MaxStaminaLoss > 0) defender.ReduceMaxStamina(magic.MaxStaminaLoss);
            attacker.Heal(magic.Heal);

            if (magic.Freeze) result.StaggerTime = 1.2f;
            else if (staggers) result.StaggerTime = Clamp(0.25f + impulse * 0.012f, 0.3f, 0.9f);
            else if (magic.Interrupt) result.StaggerTime = 0.35f;

            defender.TakeDamage(result.Damage);
            if (result.StaggerTime > 0) defender.Stagger(result.StaggerTime);
            return result;
        }

        /// <summary>Two live blades meet: both bounce, the lighter one recovers more slowly.</summary>
        public static bool Clash(Fighter a, Fighter b)
        {
            if (a.State != FighterState.Active || b.State != FighterState.Active) return false;
            float total = a.Weapon.Mass + b.Weapon.Mass;
            a.Deflect(0.25f + 0.5f * b.Weapon.Mass / total);
            b.Deflect(0.25f + 0.5f * a.Weapon.Mass / total);
            return true;
        }

        public static float LocationMultiplier(HitLocation l) =>
            l == HitLocation.Head ? 1.6f : l == HitLocation.Chest ? 1f : l == HitLocation.Abdomen ? 1.1f
            : l == HitLocation.Arms ? 0.7f : 0.75f;

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
