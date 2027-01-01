using System;
using KnightFall.Core;

int passed = 0, failed = 0;
void Check(string name, bool ok)
{
    if (ok) passed++; else { failed++; Console.WriteLine("FAIL: " + name); }
}

Fighter Make(string weapon = "Longsword", ArmourClass a = ArmourClass.Medium, CombatSettings s = null) =>
    new Fighter(Weapons.Get(weapon), ArmourSet.Uniform(a), s ?? new CombatSettings(), 1000);

void Advance(Fighter f, float t) { for (float x = 0; x < t; x += 0.01f) f.Tick(0.01f); }
void ToActive(Fighter f, AttackDirection d = AttackDirection.Right, bool heavy = false)
{
    f.TryAttack(d, heavy);
    for (int i = 0; i < 300 && f.State != FighterState.Active; i++) f.Tick(0.01f);
}
HitInfo Hit(Fighter a, HitLocation l = HitLocation.Chest, float speedScale = 1) => new HitInfo
{ Location = l, TipSpeed = a.Weapon.NominalTipSpeed * speedScale, ContactPoint = 0.8f, FromFront = true, CritRoll = 0.99f };
HitResult Strike(Fighter a, Fighter d, HitLocation l = HitLocation.Chest, float speed = 1)
{ ToActive(a); return HitResolver.Resolve(a, d, Hit(a, l, speed)); }

// Phases
{
    var a = Make(); Check("attack starts", a.TryAttack(AttackDirection.Left, false) && a.State == FighterState.Windup);
    Check("no hit during windup", HitResolver.Resolve(a, Make(), Hit(a)).Outcome == HitOutcome.Miss);
    Check("cannot attack mid-swing", !a.TryAttack(AttackDirection.Right, false));
    Advance(a, 3); Check("returns to idle", a.State == FighterState.Idle && a.Stamina == a.MaxStamina);
}
{
    var a = Make(); a.TryAttack(AttackDirection.Left, false);
    Check("early feint", a.TryFeint() && a.State == FighterState.Idle);
    a.TryAttack(AttackDirection.Left, false); Advance(a, a.StateDuration * 0.85f);
    Check("late feint refused", !a.TryFeint());
}

// Physics
{
    float fast = Strike(Make(), Make(), speed: 1).Damage, slow = Strike(Make(), Make(), speed: 0.4f).Damage;
    Check("speed raises damage", fast > slow * 2);
    var light = Strike(Make("Shortsword"), Make()); var heavy = Strike(Make("Great Axe"), Make());
    Check("mass raises knockback", heavy.Knockback > light.Knockback);
    Check("great axe staggers", heavy.StaggerTime > 0);
    Check("shortsword tap does not stagger", light.StaggerTime == 0);
    Check("heavy weapon slower", Weapons.Get("Great Axe").NominalTipSpeed < Weapons.Get("Shortsword").NominalTipSpeed);
}
{
    var a = Make(); var d = Make(); ToActive(a, AttackDirection.Thrust);
    var h = Hit(a); h.TipSpeed = a.Weapon.NominalTipSpeed * 0.3f;
    Check("full-speed thrust does real damage", HitResolver.Resolve(a, d, h).Damage > 20);
}
// Armour
{
    var none = Strike(Make(), Make(a: ArmourClass.None)).Damage;
    var plate = Strike(Make(), Make(a: ArmourClass.Heavy)).Damage;
    Check("plate reduces cuts", plate < none * 0.6f);
    var g = Strike(Make(), Make(a: ArmourClass.Heavy), speed: 0.4f);
    Check("slow cut glances off plate", g.Outcome == HitOutcome.Glance);
    Check("hammer beats sword on plate",
        Strike(Make("Warhammer"), Make(a: ArmourClass.Heavy)).Damage > plate);
    Check("head hurts more than arm",
        Strike(Make(), Make(), HitLocation.Head).Damage > Strike(Make(), Make(), HitLocation.Arms).Damage);
    var h = Make(a: ArmourClass.Heavy); var l = Make(a: ArmourClass.Light);
    Check("heavy slower to move", Locomotion.TopSpeed(h, true) < Locomotion.TopSpeed(l, true));
    Check("heavy slower to turn", Locomotion.TurnRate(h) < Locomotion.TurnRate(l));
    float vx = 0, vz = 0; Locomotion.Step(ref vx, ref vz, 4, 0, Locomotion.Acceleration(h), 0.05f);
    Check("momentum: no instant top speed", vx > 0 && vx < 4);
}
// Defence
{
    var a = Make(); var d = Make(); ToActive(a); d.StartBlock();
    var r = HitResolver.Resolve(a, d, Hit(a));
    Check("fresh block parries", r.Outcome == HitOutcome.Parried && r.Damage == 0 && d.RiposteReady);
    Check("parried attacker recovers", a.State == FighterState.Recovery);
}
{
    var a = Make(); var d = Make(); d.StartBlock(); Advance(d, 0.5f); ToActive(a);
    var r = HitResolver.Resolve(a, d, Hit(a));
    Check("held block costs stamina", r.Outcome == HitOutcome.Blocked && d.Stamina < d.MaxStamina);
    var a2 = Make("Maul"); ToActive(a2); d.DrainStamina(d.Stamina - 1);
    Check("guard break", HitResolver.Resolve(a2, d, Hit(a2)).Outcome == HitOutcome.GuardBroken && d.State == FighterState.Staggered);
}
{
    var a = Make(); var d = Make(); d.StartBlock(); ToActive(a);
    var h = Hit(a); h.FromFront = false;
    Check("block does not cover the back", HitResolver.Resolve(a, d, h).Outcome == HitOutcome.Hit);
    var d2 = Make(); ToActive(a = Make()); d2.TryDodge();
    Check("dodge avoids", HitResolver.Resolve(a, d2, Hit(a)).Outcome == HitOutcome.Miss);
}
{
    var a = Make("Longsword"); var b = Make("Dagger"); ToActive(a); ToActive(b);
    Check("clash", HitResolver.Clash(a, b) && b.StateDuration > a.StateDuration);
}
{
    var d = Make(); d.StartBlock(); d.StopBlock(); d.StartBlock();
    Check("tapping block cannot spam parry", d.State == FighterState.Blocking && !d.Parrying);
}
int Parries(Difficulty diff)
{
    int n = 0;
    for (int seed = 0; seed < 300; seed++)
    {
        var a = Make(); var d = Make(); var brain = new AIBrain(1, AIProfile.For(diff), seed); var crowd = new AttackCoordinator { MaxAttackers = 0 };
        a.TryAttack(AttackDirection.Right, false);
        for (int i = 0; i < 100; i++)
        {
            var dec = brain.Decide(d, a, 1.5f, crowd, 0.01f);
            if (dec.Action == AIAction.Block) d.StartBlock(dec.Parry); else d.StopBlock();
            a.Tick(0.01f); d.Tick(0.01f);
            if (a.State == FighterState.Active && a.Progress > 0.4f)
            { if (HitResolver.Resolve(a, d, Hit(a)).Outcome == HitOutcome.Parried) n++; break; }
        }
    }
    return n;
}
{
    int b = Parries(Difficulty.Beginner), e = Parries(Difficulty.Expert);
    Console.WriteLine($"parries in 300 swings: beginner {b}, expert {e}");
    Check("expert parries far more", e > 100 && e > b * 5 + 20);
}
// Enchantments behave differently
Fighter Magic(EnchantmentType t) { var f = Make(); f.Enchantment = t; return f; }
{
    var d = Make(); Strike(Magic(EnchantmentType.Fire), d); float hp = d.Health; Advance(d, 5);
    Check("fire burns over time then stops", hp - d.Health > 15 && !d.Effects.Burning);
    d = Make(); Strike(Magic(EnchantmentType.Fire), d); float t = d.Effects.BurnTime; Advance(d, 2); d.TryDodge();
    Check("dodge smothers fire", d.Effects.BurnTime < t * 0.35f);
}
{
    var d = Make(); var a = Magic(EnchantmentType.Ice);
    Strike(a, d); Check("ice slows", d.Effects.SpeedMultiplier < 1);
    Advance(a, 2); Strike(a, d); Advance(a, 2); var third = Strike(a, d);
    Check("third ice hit freezes", third.Frozen && d.State == FighterState.Staggered);
}
{
    var onPlate = Make(a: ArmourClass.Heavy); var r = Strike(Magic(EnchantmentType.Lightning), onPlate);
    var onLeather = Make(a: ArmourClass.Light); var r2 = Strike(Magic(EnchantmentType.Lightning), onLeather);
    Check("lightning arcs through metal", r.Damage - Strike(Make(), Make(a: ArmourClass.Heavy)).Damage
        > r2.Damage - Strike(Make(), Make(a: ArmourClass.Light)).Damage);
    Check("lightning interrupts and drains", r.StaggerTime > 0 && onPlate.Stamina < onPlate.MaxStamina);
}
{
    var d = Make(); var a = Magic(EnchantmentType.Poison);
    for (int i = 0; i < 4; i++) { Strike(a, d); Advance(a, 2); }
    Check("poison stacks to 3", d.Effects.PoisonStacks == 3 && d.Effects.StaminaRegenMultiplier < 1);
}
{
    var a = Magic(EnchantmentType.Dark); a.TakeDamage(200); float hp = a.Health; var d = Make(); Strike(a, d);
    Check("dark steals life and stamina", a.Health > hp && d.MaxStamina < 100);
}
{
    var a = Magic(EnchantmentType.Holy); a.Effects.PoisonTime = 5; var d = Make(); d.TakeDamage(700);
    var weak = Strike(a, d); var fresh = Strike(Magic(EnchantmentType.Holy), Make());
    Check("holy punishes the wounded", weak.Damage > fresh.Damage && !a.Effects.Poisoned);
}
// Settings and death
{
    var s = new CombatSettings { PlayerDamage = 2 };
    var a = Make(s: s); ToActive(a);
    var dbl = HitResolver.Resolve(a, Make(), Hit(a), s.PlayerDamage).Damage;
    Check("damage multiplier applies", Math.Abs(dbl - Strike(Make(), Make()).Damage * 2) < 0.01f);
    var d = Make(); d.TakeDamage(5000); Check("death", !d.Alive && !d.TryAttack(AttackDirection.Left, false));
}
// AI crowd control and a whole fight
{
    var crowd = new AttackCoordinator(); int got = 0;
    for (int i = 0; i < 10; i++) if (crowd.TryAcquire(i)) got++;
    Check("only two of ten attack", got == 2);
}
foreach (Difficulty diff in Enum.GetValues(typeof(Difficulty)))
{
    var a = new Fighter(Weapons.Get("Longsword"), ArmourSet.Uniform(ArmourClass.Medium), new CombatSettings(), 100);
    var b = new Fighter(Weapons.Get("Longsword"), ArmourSet.Uniform(ArmourClass.Medium), new CombatSettings(), 100);
    var f = new[] { a, b };
    var brains = new[] { new AIBrain(1, AIProfile.For(diff), 3), new AIBrain(2, AIProfile.For(diff), 7) };
    var crowd = new AttackCoordinator(); var lastSwing = new int[2]; float time = 0;
    while (a.Alive && b.Alive && time < 600)
    {
        for (int i = 0; i < 2; i++)
        {
            Fighter me = f[i], him = f[1 - i];
            var dec = brains[i].Decide(me, him, 1.5f, crowd, 0.02f);
            if (dec.Action == AIAction.Block) me.StartBlock(dec.Parry); else me.StopBlock();
            if (dec.Action == AIAction.Attack) me.TryAttack(dec.Direction, dec.Heavy);
            if (dec.Action == AIAction.Dodge) me.TryDodge();
            me.Tick(0.02f);
            if (me.State == FighterState.Active && me.Progress > 0.4f && lastSwing[i] != me.SwingId)
            { lastSwing[i] = me.SwingId; HitResolver.Resolve(me, him, Hit(me)); }
        }
        time += 0.02f;
    }
    Console.WriteLine($"duel {diff}: {time:0.0}s");
    Check("duel ends " + diff, !a.Alive || !b.Alive);
}

Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
