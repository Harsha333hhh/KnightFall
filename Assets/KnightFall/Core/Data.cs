using System;
using System.Collections.Generic;

namespace KnightFall.Core
{
    public enum AttackDirection { Left, Right, Overhead, Thrust }
    public enum DamageType { Slash, Pierce, Blunt }
    public enum HitLocation { Head, Chest, Abdomen, Arms, Legs }
    public enum ArmourClass { None, Light, Medium, Heavy }
    public enum EnchantmentType { None, Fire, Ice, Lightning, Poison, Dark, Holy }

    public sealed class WeaponStats
    {
        public string Name;
        public DamageType Type;
        public float Damage;          // at nominal tip speed
        public float Reach;           // metres from grip to tip
        public float Mass;            // kg
        public float Windup, Active, Recovery; // seconds, light attack
        public float StaminaCost;
        public float BlockEfficiency; // 0..1, higher = cheaper blocks
        public float ArmourPenetration; // 0..1
        public float CritChance, CritMultiplier;

        public WeaponStats(string name, DamageType type, float damage, float reach, float mass,
            float windup, float active, float recovery, float stamina, float block, float pen,
            float critChance = 0.08f, float critMul = 1.5f)
        {
            Name = name; Type = type; Damage = damage; Reach = reach; Mass = mass;
            Windup = windup; Active = active; Recovery = recovery; StaminaCost = stamina;
            BlockEfficiency = block; ArmourPenetration = pen; CritChance = critChance; CritMultiplier = critMul;
        }

        /// <summary>Peak tip speed (m/s) of a clean swing. Heavy and long weapons are harder to whip.</summary>
        public float NominalTipSpeed => 14f / (float)Math.Sqrt(0.6f + Mass * 0.35f);
    }

    /// <summary>Melee catalogue. Only the longsword is playable in prototype 1; the rest is tuning data.</summary>
    public static class Weapons
    {
        static WeaponStats W(string n, DamageType t, float d, float r, float m, float wu, float ac, float rc,
            float st, float bl, float pen) => new WeaponStats(n, t, d, r, m, wu, ac, rc, st, bl, pen);

        public static readonly IReadOnlyList<WeaponStats> All = new[]
        {
            W("Arming Sword", DamageType.Slash, 32, 0.90f, 1.1f, .40f,.22f,.42f, 11, .60f, .15f),
            W("Longsword",    DamageType.Slash, 40, 1.15f, 1.5f, .48f,.25f,.50f, 14, .70f, .20f),
            W("Bastard Sword",DamageType.Slash, 42, 1.10f, 1.7f, .50f,.26f,.52f, 15, .70f, .22f),
            W("Greatsword",   DamageType.Slash, 55, 1.45f, 2.8f, .66f,.32f,.70f, 22, .78f, .28f),
            W("Falchion",     DamageType.Slash, 38, 0.85f, 1.3f, .42f,.22f,.46f, 12, .55f, .18f),
            W("Shortsword",   DamageType.Slash, 26, 0.70f, 0.8f, .32f,.18f,.34f,  8, .45f, .12f),
            W("Rapier",       DamageType.Pierce,30, 1.20f, 1.0f, .34f,.16f,.38f,  9, .40f, .25f),
            W("Hand Axe",     DamageType.Slash, 34, 0.70f, 1.0f, .42f,.22f,.46f, 12, .40f, .30f),
            W("Battle Axe",   DamageType.Slash, 46, 1.00f, 2.0f, .58f,.28f,.62f, 18, .50f, .40f),
            W("Great Axe",    DamageType.Slash, 62, 1.35f, 3.2f, .76f,.34f,.82f, 26, .55f, .48f),
            W("Dane Axe",     DamageType.Slash, 54, 1.50f, 2.2f, .64f,.30f,.68f, 21, .55f, .38f),
            W("Spear",        DamageType.Pierce,38, 1.80f, 1.8f, .48f,.22f,.54f, 13, .45f, .35f),
            W("Long Spear",   DamageType.Pierce,40, 2.40f, 2.5f, .62f,.24f,.70f, 16, .35f, .35f),
            W("Halberd",      DamageType.Slash, 56, 1.90f, 3.0f, .72f,.32f,.78f, 24, .60f, .45f),
            W("Glaive",       DamageType.Slash, 48, 1.80f, 2.4f, .62f,.30f,.66f, 20, .58f, .25f),
            W("Mace",         DamageType.Blunt, 36, 0.75f, 1.6f, .46f,.22f,.52f, 14, .45f, .55f),
            W("Warhammer",    DamageType.Blunt, 44, 0.95f, 2.0f, .56f,.26f,.62f, 17, .45f, .70f),
            W("Morning Star", DamageType.Blunt, 42, 0.85f, 1.8f, .52f,.26f,.60f, 16, .40f, .58f),
            W("Maul",         DamageType.Blunt, 66, 1.20f, 5.0f, .92f,.36f,1.0f, 32, .50f, .65f),
            W("Dagger",       DamageType.Pierce,22, 0.45f, 0.5f, .26f,.14f,.28f,  6, .20f, .40f),
            W("Knife",        DamageType.Slash, 18, 0.35f, 0.3f, .22f,.14f,.24f,  5, .15f, .08f),
        };

        public static WeaponStats Get(string name)
        {
            foreach (var w in All) if (w.Name == name) return w;
            throw new ArgumentException("Unknown weapon: " + name);
        }
    }

    public struct ArmourPiece
    {
        public float Slash, Pierce, Blunt; // fraction of damage absorbed, 0..1
        public float Mass;                 // kg
        public ArmourClass Class;

        public float Protection(DamageType t) =>
            t == DamageType.Slash ? Slash : t == DamageType.Pierce ? Pierce : Blunt;
    }

    /// <summary>One piece per hit location, so pieces can be mixed freely.</summary>
    public sealed class ArmourSet
    {
        readonly ArmourPiece[] pieces = new ArmourPiece[5];
        public ArmourPiece this[HitLocation l] { get => pieces[(int)l]; set => pieces[(int)l] = value; }

        public float Mass { get { float m = 0; foreach (var p in pieces) m += p.Mass; return m; } }
        public float MoveMultiplier => 1f - Math.Min(0.3f, Mass * 0.008f);
        public float StaminaCostMultiplier => 1f + Mass * 0.012f;

        public static ArmourPiece Piece(ArmourClass c, HitLocation l)
        {
            float share = l == HitLocation.Chest ? .35f : l == HitLocation.Legs ? .25f
                        : l == HitLocation.Arms ? .18f : l == HitLocation.Head ? .12f : .10f;
            switch (c)
            {
                case ArmourClass.Light:  return new ArmourPiece { Class = c, Slash = .25f, Pierce = .15f, Blunt = .10f, Mass = 8 * share };
                case ArmourClass.Medium: return new ArmourPiece { Class = c, Slash = .50f, Pierce = .35f, Blunt = .20f, Mass = 17 * share };
                case ArmourClass.Heavy:  return new ArmourPiece { Class = c, Slash = .75f, Pierce = .60f, Blunt = .30f, Mass = 30 * share };
                default: return new ArmourPiece { Class = ArmourClass.None };
            }
        }

        public static ArmourSet Uniform(ArmourClass c)
        {
            var s = new ArmourSet();
            foreach (HitLocation l in Enum.GetValues(typeof(HitLocation))) s[l] = Piece(c, l);
            return s;
        }
    }

    [Serializable]
    public class CombatSettings
    {
        public float PlayerHealth = 100, OpponentHealth = 100;
        public float PlayerDamage = 1, OpponentDamage = 1;
        public float WeaponDamage = 1, ArmourProtection = 1;
        public float Stamina = 100, StaminaRegen = 22, MoveSpeed = 1;
        public float Knockback = 1, CriticalDamage = 1, EnchantmentStrength = 1, EnchantmentDuration = 1;
        public int Blood = 1; // 0 low, 1 medium, 2 high

        public static CombatSettings Realistic() => new CombatSettings
        { WeaponDamage = 1.6f, ArmourProtection = 1.1f, StaminaRegen = 18, Knockback = .8f };
        public static CombatSettings Balanced() => new CombatSettings();
        public static CombatSettings Arcade() => new CombatSettings
        { PlayerHealth = 150, PlayerDamage = 1.4f, StaminaRegen = 40, MoveSpeed = 1.2f, Knockback = 1.6f, EnchantmentStrength = 1.5f };
    }
}
