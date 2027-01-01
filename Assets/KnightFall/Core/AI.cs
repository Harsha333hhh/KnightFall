using System;
using System.Collections.Generic;

namespace KnightFall.Core
{
    public enum Difficulty { Beginner, Easy, Normal, Hard, Expert }
    public enum AIAction { Wait, Approach, Circle, Retreat, Attack, Feint, Block, Dodge }

    public sealed class AIProfile
    {
        public float ReactionDelay, DefendChance, ParryChance, Aggression, FeintChance, ThinkInterval;

        public static AIProfile For(Difficulty d)
        {
            switch (d)
            {
                case Difficulty.Beginner: return new AIProfile { ReactionDelay = .55f, DefendChance = .15f, ParryChance = .02f, Aggression = .35f, FeintChance = 0, ThinkInterval = .40f };
                case Difficulty.Easy:     return new AIProfile { ReactionDelay = .42f, DefendChance = .35f, ParryChance = .10f, Aggression = .45f, FeintChance = .03f, ThinkInterval = .32f };
                case Difficulty.Hard:     return new AIProfile { ReactionDelay = .22f, DefendChance = .75f, ParryChance = .40f, Aggression = .70f, FeintChance = .18f, ThinkInterval = .18f };
                case Difficulty.Expert:   return new AIProfile { ReactionDelay = .16f, DefendChance = .90f, ParryChance = .60f, Aggression = .80f, FeintChance = .28f, ThinkInterval = .12f };
                default:                  return new AIProfile { ReactionDelay = .32f, DefendChance = .55f, ParryChance = .22f, Aggression = .58f, FeintChance = .08f, ThinkInterval = .25f };
            }
        }
    }

    /// <summary>Limits how many enemies may press the attack at once, so crowds stay fair.</summary>
    public sealed class AttackCoordinator
    {
        readonly HashSet<int> holders = new HashSet<int>();
        public int MaxAttackers = 2;
        public bool TryAcquire(int id)
        {
            if (holders.Contains(id)) return true;
            if (holders.Count >= MaxAttackers) return false;
            holders.Add(id); return true;
        }
        public void Release(int id) => holders.Remove(id);
        public int Count => holders.Count;
    }

    public struct AIDecision { public AIAction Action; public AttackDirection Direction; public bool Heavy, Parry; }

    public sealed class AIBrain
    {
        public readonly AIProfile Profile;
        readonly Random rng;
        readonly int id;
        float think, seenFor;
        int reactedSwing = -1;
        bool parryPending;
        AIDecision current;

        public AIBrain(int id, AIProfile profile, int seed) { this.id = id; Profile = profile; rng = new Random(seed); }

        /// <param name="distance">metres between body centres</param>
        public AIDecision Decide(Fighter self, Fighter target, float distance, AttackCoordinator crowd, float dt)
        {
            if (!self.Alive || !target.Alive) { crowd.Release(id); return current = default; }

            float reach = self.Weapon.Reach + 0.7f;
            float threat = target.Weapon.Reach + 1.0f;

            // Defence comes first, but only after the reaction delay has passed.
            bool incoming = (target.State == FighterState.Windup || target.State == FighterState.Active) && distance <= threat;
            seenFor = incoming ? seenFor + dt : 0;
            if (incoming && seenFor >= Profile.ReactionDelay && target.SwingId != reactedSwing)
            {
                reactedSwing = target.SwingId;
                if (rng.NextDouble() < Profile.DefendChance)
                {
                    bool canParry = rng.NextDouble() < Profile.ParryChance / Math.Max(0.01f, Profile.DefendChance);
                    parryPending = canParry;
                    var a = canParry ? AIAction.Wait : self.Stamina < 20 ? AIAction.Dodge : AIAction.Block;
                    think = canParry ? 1.2f : 0.45f;
                    return current = new AIDecision { Action = a };
                }
            }

            // A parry means raising the guard just as the blow arrives.
            if (parryPending)
            {
                if (target.State == FighterState.Active || (target.State == FighterState.Windup && target.Progress > 0.85f))
                {
                    parryPending = false; think = 0.35f;
                    return current = new AIDecision { Action = AIAction.Block, Parry = true };
                }
                if (target.State != FighterState.Windup) { parryPending = false; think = 0; }
            }

            think -= dt;
            if (think > 0)
            {
                if (current.Action == AIAction.Feint && self.State == FighterState.Windup && self.Progress < 0.45f)
                    return new AIDecision { Action = AIAction.Wait };
                return current;
            }
            think = Profile.ThinkInterval * (0.7f + (float)rng.NextDouble() * 0.6f);

            if (self.Stamina < self.MaxStamina * 0.25f)
            {
                crowd.Release(id);
                return current = new AIDecision { Action = distance < threat + 1 ? AIAction.Retreat : AIAction.Wait };
            }

            if (!crowd.TryAcquire(id))
                return current = new AIDecision
                { Action = distance > 4f ? AIAction.Approach : distance < 2.6f ? AIAction.Retreat : AIAction.Circle };

            if (distance > reach) return current = new AIDecision { Action = AIAction.Approach };

            bool opening = target.State == FighterState.Recovery || target.State == FighterState.Staggered;
            if (opening || self.RiposteReady || rng.NextDouble() < Profile.Aggression)
            {
                var d = new AIDecision
                {
                    Action = rng.NextDouble() < Profile.FeintChance ? AIAction.Feint : AIAction.Attack,
                    Direction = (AttackDirection)rng.Next(4),
                    Heavy = opening && self.Stamina > self.MaxStamina * 0.6f
                };
                return current = d;
            }

            // Hand the attack slot to someone else now and then.
            if (rng.NextDouble() < 0.3) crowd.Release(id);
            return current = new AIDecision { Action = AIAction.Circle };
        }
    }
}
