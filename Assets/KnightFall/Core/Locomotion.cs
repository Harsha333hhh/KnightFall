using System;

namespace KnightFall.Core
{
    /// <summary>Momentum-based ground movement on the XZ plane. Mass slows both starting and turning.</summary>
    public static class Locomotion
    {
        public const float WalkSpeed = 2.0f, RunSpeed = 4.8f;

        public static float TopSpeed(Fighter f, bool run)
        {
            float v = (run ? RunSpeed : WalkSpeed) * f.Armour.MoveMultiplier
                      * f.Settings.MoveSpeed * f.Effects.SpeedMultiplier;
            switch (f.State)
            {
                case FighterState.Windup:
                case FighterState.Active: return v * 0.55f;
                case FighterState.Recovery: return v * 0.45f;
                case FighterState.Blocking: return v * 0.5f;
                case FighterState.Staggered:
                case FighterState.Dead: return 0;
                default: return v;
            }
        }

        public static float Acceleration(Fighter f) => 14f * Fighter.BodyMass / f.TotalMass;
        public static float TurnRate(Fighter f) => // degrees per second
            540f * Fighter.BodyMass / f.TotalMass * (f.State == FighterState.Active ? 0.35f : 1f)
            * f.Effects.SpeedMultiplier;

        public static void Step(ref float vx, ref float vz, float wantX, float wantZ, float accel, float dt)
        {
            float dx = wantX - vx, dz = wantZ - vz;
            float len = (float)Math.Sqrt(dx * dx + dz * dz), max = accel * dt;
            if (len <= max) { vx = wantX; vz = wantZ; }
            else { vx += dx / len * max; vz += dz / len * max; }
        }
    }
}
