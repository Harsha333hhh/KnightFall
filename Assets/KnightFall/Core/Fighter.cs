using System;

namespace KnightFall.Core
{
    public enum FighterState { Idle, Windup, Active, Recovery, Blocking, Dodging, Staggered, Dead }

    /// <summary>Authoritative combat state. Engine code reads it; only this class changes it.</summary>
    public sealed class Fighter
    {
        public const float ParryWindow = 0.2f, FeintCutoff = 0.7f, RiposteWindow = 0.6f,
            DodgeTime = 0.45f, DodgeInvulnerable = 0.3f, DodgeCost = 18, FeintCost = 8,
            RegenDelay = 0.9f, PoiseBase = 45, BodyMass = 80;

        public readonly WeaponStats Weapon;
        public readonly ArmourSet Armour;
        public readonly CombatSettings Settings;
        public readonly StatusEffects Effects = new StatusEffects();
        public EnchantmentType Enchantment;

        public float Health, MaxHealth, Stamina, MaxStamina;
        public FighterState State { get; private set; } = FighterState.Idle;
        public float StateTime { get; private set; }
        public float StateDuration { get; private set; }
        public AttackDirection Direction { get; private set; }
        public bool Heavy { get; private set; }
        /// <summary>Increments on every swing so engine code can hit each target once per swing.</summary>
        public int SwingId { get; private set; }

        float regenWait, riposte, blockAge, reblock;

        public Fighter(WeaponStats weapon, ArmourSet armour, CombatSettings settings, float health)
        {
            Weapon = weapon; Armour = armour; Settings = settings;
            Health = MaxHealth = health;
            Stamina = MaxStamina = settings.Stamina;
        }

        public bool Alive => State != FighterState.Dead;
        public float Progress => StateDuration > 0 ? Math.Min(1, StateTime / StateDuration) : 0;
        public float TotalMass => BodyMass + Armour.Mass + Weapon.Mass;
        public bool RiposteReady => riposte > 0;
        bool Free => State == FighterState.Idle || State == FighterState.Blocking;

        void Enter(FighterState s, float duration = 0)
        {
            State = s; StateTime = 0; StateDuration = duration;
        }

        float AttackScale => (Heavy ? 1.35f : 1f) / Effects.SpeedMultiplier;

        bool Spend(float amount)
        {
            if (Stamina <= 0) return false;
            Stamina = Math.Max(0, Stamina - amount);
            regenWait = RegenDelay;
            return true;
        }

        public bool TryAttack(AttackDirection dir, bool heavy)
        {
            if (!Free) return false;
            if (!Spend(Weapon.StaminaCost * (heavy ? 1.6f : 1f) * Armour.StaminaCostMultiplier)) return false;
            Direction = dir; Heavy = heavy; SwingId++;
            float windup = Weapon.Windup * AttackScale * (riposte > 0 ? 0.6f : 1f);
            if (dir == AttackDirection.Thrust) windup *= 0.9f;
            riposte = 0;
            Enter(FighterState.Windup, windup);
            return true;
        }

        public bool TryFeint()
        {
            if (State != FighterState.Windup || Progress > FeintCutoff || !Spend(FeintCost)) return false;
            Enter(FighterState.Idle);
            return true;
        }

        public bool StartBlock(bool timed = true)
        {
            if (State == FighterState.Blocking) return true;
            if (State != FighterState.Idle || Stamina <= 0) return false;
            // Re-raising the guard at once gives a plain block, so tapping cannot spam parries.
            blockAge = !timed || reblock > 0 ? ParryWindow + 1 : 0;
            Enter(FighterState.Blocking);
            return true;
        }

        public void StopBlock()
        {
            if (State != FighterState.Blocking) return;
            reblock = 0.35f;
            Enter(FighterState.Idle);
        }

        public bool TryDodge()
        {
            if (!Free || !Spend(DodgeCost * Armour.StaminaCostMultiplier)) return false;
            Effects.Smother();
            Enter(FighterState.Dodging, DodgeTime * (1f + Armour.Mass * 0.006f));
            return true;
        }

        public bool Invulnerable => State == FighterState.Dodging && StateTime < DodgeInvulnerable;
        public bool Parrying => State == FighterState.Blocking && blockAge <= ParryWindow;
        public void GrantRiposte() => riposte = RiposteWindow;

        public void Stagger(float seconds)
        {
            if (Alive) Enter(FighterState.Staggered, seconds);
        }

        /// <summary>The swing bounced off a parry, weapon or wall.</summary>
        public void Deflect(float seconds)
        {
            if (State == FighterState.Active || State == FighterState.Windup) Enter(FighterState.Recovery, seconds);
        }

        public void TakeDamage(float amount)
        {
            if (!Alive) return;
            Health = Math.Max(0, Health - amount);
            if (Health <= 0) Enter(FighterState.Dead);
        }

        public void Heal(float amount) { if (Alive) Health = Math.Min(MaxHealth, Health + amount); }
        public void DrainStamina(float amount)
        {
            Stamina = Math.Max(0, Stamina - amount);
            regenWait = RegenDelay;
        }
        public void ReduceMaxStamina(float amount)
        {
            MaxStamina = Math.Max(Settings.Stamina * 0.4f, MaxStamina - amount);
            Stamina = Math.Min(Stamina, MaxStamina);
        }

        public void Tick(float dt)
        {
            if (!Alive) return;
            TakeDamage(Effects.Tick(dt));
            if (!Alive) return;

            StateTime += dt;
            if (riposte > 0) riposte -= dt;
            if (reblock > 0) reblock -= dt;
            if (State == FighterState.Blocking) blockAge += dt;

            if (regenWait > 0) regenWait -= dt;
            else if (State == FighterState.Idle)
                Stamina = Math.Min(MaxStamina, Stamina + Settings.StaminaRegen * Effects.StaminaRegenMultiplier * dt);

            if (StateDuration <= 0 || StateTime < StateDuration) return;
            switch (State)
            {
                case FighterState.Windup: Enter(FighterState.Active, Weapon.Active * AttackScale); break;
                case FighterState.Active: Enter(FighterState.Recovery, Weapon.Recovery * AttackScale); break;
                case FighterState.Recovery:
                case FighterState.Dodging:
                case FighterState.Staggered: Enter(FighterState.Idle); break;
            }
        }
    }
}
