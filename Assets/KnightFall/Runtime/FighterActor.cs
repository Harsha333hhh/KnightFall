using System.Collections.Generic;
using KnightFall.Core;
using UnityEngine;

namespace KnightFall
{
    public class Hurtbox : MonoBehaviour
    {
        public FighterActor Owner;
        public HitLocation Location;
    }

    /// <summary>Body of one combatant: momentum movement, weapon motion and swept-blade hit detection.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class FighterActor : MonoBehaviour
    {
        const int Samples = 6;
        const float BladeStart = 0.14f, BladeRadius = 0.05f;

        public Fighter Fighter { get; private set; }
        public float DamageMultiplier = 1, SpeedMultiplier = 1;
        public bool IsPlayer;
        public string LastEvent { get; private set; } = "";

        // Set by the player or AI controller each step.
        [System.NonSerialized] public Vector3 MoveIntent;
        [System.NonSerialized] public Vector3 FaceDirection;
        [System.NonSerialized] public bool Run;

        CharacterController body;
        Transform model, weapon, head;
        Animator animator;
        Vector3 velocity, dodgeDirection;
        float fallSpeed, lean;
        readonly Vector3[] previous = new Vector3[Samples];
        readonly HashSet<FighterActor> struck = new HashSet<FighterActor>();
        int swing = -1;
        ParticleSystem statusFx;
        EnchantmentType statusShown;
        bool dead;

        public static readonly List<FighterActor> All = new List<FighterActor>();
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
        void OnDestroy() { if (statusFx) Destroy(statusFx.gameObject); }

        public void Init(Fighter fighter, Color tabard)
        {
            Fighter = fighter;
            body = GetComponent<CharacterController>();
            body.height = 1.8f; body.radius = 0.32f; body.center = new Vector3(0, 0.9f, 0);
            FaceDirection = transform.forward;
            BuildModel(tabard);

            var e = fighter.Enchantment;
            var pivot = new GameObject("WeaponPivot").transform;
            pivot.SetParent(transform, false);
            weapon = pivot;
            Visuals.Longsword(pivot, fighter.Weapon.Reach, Effects.ColorOf(e), e != EnchantmentType.None);
            if (e != EnchantmentType.None)
            {
                float mid = (BladeStart + fighter.Weapon.Reach) / 2;
                Effects.Aura(e, pivot, new Vector3(0, 0, mid), new Vector3(.05f, .05f, fighter.Weapon.Reach - BladeStart));
                var light = pivot.gameObject.AddComponent<Light>();
                light.color = Effects.ColorOf(e); light.range = 2.5f; light.intensity = 1.5f;
            }
            Pose(1);
        }

        // ---------- model ----------

        void BuildModel(Color tabard)
        {
            var prefab = Resources.Load<GameObject>("KnightModel");
            if (prefab)
            {
                model = Instantiate(prefab, transform).transform;
                animator = model.GetComponentInChildren<Animator>();
            }
            if (animator && animator.isHuman)
            {
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                Box(head, HitLocation.Head, 0.16f);
                Box(animator.GetBoneTransform(HumanBodyBones.Chest), HitLocation.Chest, 0.24f);
                Box(animator.GetBoneTransform(HumanBodyBones.Spine), HitLocation.Abdomen, 0.2f);
                foreach (var b in new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm })
                    Box(animator.GetBoneTransform(b), HitLocation.Arms, 0.1f);
                foreach (var b in new[] { HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg })
                    Box(animator.GetBoneTransform(b), HitLocation.Legs, 0.13f);
                return;
            }

            // TEMPORARY PLACEHOLDER: replace by adding a humanoid prefab at Resources/KnightModel.
            if (model) Destroy(model.gameObject);
            animator = null;
            model = new GameObject("PlaceholderKnight").transform;
            model.SetParent(transform, false);
            var steel = Visuals.Lit(new Color(.5f, .52f, .55f), 0.85f, 0.55f);
            var cloth = Visuals.Lit(tabard);
            var leather = Visuals.Lit(new Color(.2f, .12f, .07f));

            Part(PrimitiveType.Capsule, new Vector3(0, 1.27f, 0), new Vector3(.46f, .27f, .3f), steel, HitLocation.Chest);
            Part(PrimitiveType.Cylinder, new Vector3(0, .98f, 0), new Vector3(.38f, .11f, .28f), cloth, HitLocation.Abdomen);
            head = Part(PrimitiveType.Sphere, new Vector3(0, 1.68f, 0), new Vector3(.27f, .31f, .29f), steel, HitLocation.Head);
            Visuals.Shape(PrimitiveType.Cube, head, new Vector3(0, .05f, .47f), new Vector3(.75f, .09f, .12f), leather);
            Visuals.Shape(PrimitiveType.Cube, model, new Vector3(0, 1.15f, .16f), new Vector3(.26f, .55f, .02f), cloth);
            for (int side = -1; side <= 1; side += 2)
            {
                Part(PrimitiveType.Capsule, new Vector3(.31f * side, 1.2f, .06f), new Vector3(.13f, .3f, .13f), steel, HitLocation.Arms);
                Part(PrimitiveType.Capsule, new Vector3(.13f * side, .45f, 0), new Vector3(.17f, .45f, .17f), steel, HitLocation.Legs);
                Visuals.Shape(PrimitiveType.Sphere, model, new Vector3(.3f * side, 1.47f, 0), Vector3.one * .19f, steel);
                Visuals.Shape(PrimitiveType.Cube, model, new Vector3(.13f * side, .05f, .05f), new Vector3(.15f, .1f, .28f), leather);
            }
        }

        Transform Part(PrimitiveType type, Vector3 pos, Vector3 scale, Material m, HitLocation loc)
        {
            var go = Visuals.Shape(type, model, pos, scale, m, true);
            go.GetComponent<Collider>().isTrigger = true;
            var h = go.AddComponent<Hurtbox>(); h.Owner = this; h.Location = loc;
            return go.transform;
        }

        void Box(Transform bone, HitLocation loc, float radius)
        {
            if (!bone) return;
            var go = new GameObject("Hurtbox_" + loc);
            go.transform.SetParent(bone, false);
            var c = go.AddComponent<SphereCollider>();
            c.isTrigger = true; c.radius = radius / Mathf.Max(0.01f, bone.lossyScale.x);
            var h = go.AddComponent<Hurtbox>(); h.Owner = this; h.Location = loc;
        }

        public Vector3 Head => head ? head.position : transform.position + Vector3.up * 1.68f;
        public void ShowHead(bool show)
        {
            if (animator || !head) return;
            foreach (var r in head.GetComponentsInChildren<Renderer>()) r.enabled = show;
        }

        // ---------- commands ----------

        public void Attack(AttackDirection d, bool heavy)
        {
            if (Fighter.TryAttack(d, heavy)) Effects.Play("swing", transform.position + Vector3.up);
        }

        public void Dodge()
        {
            var dir = MoveIntent.sqrMagnitude > 0.1f ? MoveIntent.normalized : -transform.forward;
            if (Fighter.TryDodge()) dodgeDirection = dir;
        }

        // ---------- simulation (fixed step, so graphics settings never change combat) ----------

        void FixedUpdate()
        {
            if (Fighter == null) return;
            float dt = Time.fixedDeltaTime;
            Fighter.Tick(dt);
            UpdateStatusFx();
            if (!Fighter.Alive) { if (!dead) Die(); return; }
            Move(dt);
            Pose(dt);
            Trace(dt);
        }

        void Move(float dt)
        {
            var face = FaceDirection; face.y = 0;
            if (face.sqrMagnitude > 0.01f && Fighter.State != FighterState.Staggered)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(face), Locomotion.TurnRate(Fighter) * dt);

            var want = Vector3.ClampMagnitude(MoveIntent, 1) * Locomotion.TopSpeed(Fighter, Run) * SpeedMultiplier;
            float vx = velocity.x, vz = velocity.z;
            if (Fighter.State == FighterState.Dodging && Fighter.Invulnerable)
            {
                float burst = 6f * Fighter.Armour.MoveMultiplier;
                vx = dodgeDirection.x * burst; vz = dodgeDirection.z * burst;
            }
            else Locomotion.Step(ref vx, ref vz, want.x, want.z, Locomotion.Acceleration(Fighter), dt);

            fallSpeed = body.isGrounded ? -1 : fallSpeed - 9.81f * dt;
            body.Move(new Vector3(vx, fallSpeed, vz) * dt);
            velocity = new Vector3(vx, 0, vz);

            if (animator)
            {
                animator.SetFloat("Speed", velocity.magnitude);
            }
            float targetLean = Fighter.State == FighterState.Staggered ? -18 : Fighter.State == FighterState.Dodging ? 14 : 0;
            lean = Mathf.MoveTowards(lean, targetLean, 180 * dt);
            if (!animator) model.localRotation = Quaternion.Euler(lean, 0, 0);
        }

        /// <summary>Weapon arc for the current phase. Active frames accelerate like a real swing.</summary>
        void Pose(float dt)
        {
            var pos = new Vector3(.22f, 1.15f, .3f);
            var rot = Quaternion.Euler(-60, -12, 0);
            var f = Fighter;
            float p = f.Progress;
            GetArc(f.Direction, out var p0, out var r0, out var p1, out var r1);
            float blend = 1 - Mathf.Exp(-12 * dt * 1.5f / f.Weapon.Mass);
            switch (f.State)
            {
                case FighterState.Windup:
                    float w = Mathf.SmoothStep(0, 1, p);
                    weapon.localPosition = Vector3.Lerp(weapon.localPosition, p0, w);
                    weapon.localRotation = Quaternion.Slerp(weapon.localRotation, r0, w);
                    return;
                case FighterState.Active:
                    float a = p * p * (3 - 2 * p);
                    weapon.localPosition = Vector3.Lerp(p0, p1, a);
                    // Interpolate angles, not quaternions, so wide arcs sweep through the front.
                    weapon.localRotation = Quaternion.Euler(
                        Mathf.Lerp(Signed(r0.eulerAngles.x), Signed(r1.eulerAngles.x), a),
                        Mathf.Lerp(Signed(r0.eulerAngles.y), Signed(r1.eulerAngles.y), a), 0);
                    return;
                case FighterState.Blocking:
                    pos = new Vector3(.4f, 1.35f, .45f); rot = Quaternion.Euler(-12, -82, 0); blend = 0.35f;
                    break;
            }
            weapon.localPosition = Vector3.Lerp(weapon.localPosition, pos, blend);
            weapon.localRotation = Quaternion.Slerp(weapon.localRotation, rot, blend);
        }

        static float Signed(float a) => a > 180 ? a - 360 : a;

        static void GetArc(AttackDirection d, out Vector3 p0, out Quaternion r0, out Vector3 p1, out Quaternion r1)
        {
            switch (d)
            {
                case AttackDirection.Right:
                    p0 = new Vector3(.35f, 1.4f, .15f); r0 = Quaternion.Euler(-8, 85, 0);
                    p1 = new Vector3(-.2f, 1.2f, .3f);  r1 = Quaternion.Euler(10, -85, 0); break;
                case AttackDirection.Left:
                    p0 = new Vector3(-.3f, 1.4f, .2f);  r0 = Quaternion.Euler(-8, -85, 0);
                    p1 = new Vector3(.25f, 1.2f, .3f);  r1 = Quaternion.Euler(10, 85, 0); break;
                case AttackDirection.Overhead:
                    p0 = new Vector3(.12f, 1.75f, 0);   r0 = Quaternion.Euler(-85, 0, 0);
                    p1 = new Vector3(.1f, 1.15f, .45f); r1 = Quaternion.Euler(45, 0, 0); break;
                default:
                    p0 = new Vector3(.22f, 1.25f, -.3f); r0 = Quaternion.Euler(0, 0, 0);
                    p1 = new Vector3(.08f, 1.3f, .7f);   r1 = Quaternion.Euler(0, 0, 0); break;
            }
        }

        public Vector3 BladePoint(float t) =>
            weapon.TransformPoint(0, 0, Mathf.Lerp(BladeStart, Fighter.Weapon.Reach, t));

        void Trace(float dt)
        {
            bool live = Fighter.State == FighterState.Active;
            if (live && Fighter.SwingId != swing)
            {
                swing = Fighter.SwingId; struck.Clear();
                for (int i = 0; i < Samples; i++) previous[i] = BladePoint(i / (Samples - 1f));
            }
            if (!live) return;

            foreach (var other in All)
            {
                if (other == this || other.IsPlayer == IsPlayer || other.Fighter == null) continue;
                if (BladesTouch(other) && HitResolver.Clash(Fighter, other.Fighter))
                {
                    Effects.Clash(BladePoint(0.6f));
                    LastEvent = "Clash";
                    return;
                }
            }

            for (int i = 0; i < Samples && Fighter.State == FighterState.Active; i++)
            {
                float t = i / (Samples - 1f);
                var now = BladePoint(t);
                var step = now - previous[i];
                float speed = step.magnitude / dt;
                if (step.sqrMagnitude > 0.000001f)
                {
                    var hits = Physics.SphereCastAll(previous[i], BladeRadius, step.normalized, step.magnitude,
                        ~0, QueryTriggerInteraction.Collide);
                    System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
                    foreach (var hit in hits)
                    {
                        var box = hit.collider.GetComponent<Hurtbox>();
                        if (box) Strike(box, hit.distance > 0 ? hit.point : now, speed, t);
                        else if (!hit.collider.GetComponentInParent<FighterActor>() && !hit.collider.isTrigger && t > 0.5f)
                        {
                            Fighter.Deflect(0.6f); // swung into a wall or crate
                            Effects.Clash(hit.distance > 0 ? hit.point : now);
                        }
                        if (Fighter.State != FighterState.Active) break;
                    }
                }
                previous[i] = now;
            }
        }

        void Strike(Hurtbox box, Vector3 point, float tipSpeed, float contact)
        {
            var target = box.Owner;
            if (target == this || target.IsPlayer == IsPlayer || struck.Contains(target)) return;

            var toAttacker = transform.position - target.transform.position; toAttacker.y = 0;
            var result = HitResolver.Resolve(Fighter, target.Fighter, new HitInfo
            {
                Location = box.Location, TipSpeed = tipSpeed, ContactPoint = contact,
                FromFront = Vector3.Angle(target.transform.forward, toAttacker) < 70, CritRoll = Random.value
            }, DamageMultiplier);
            if (result.Outcome == HitOutcome.Miss) return;

            struck.Add(target);
            target.velocity += -toAttacker.normalized * result.Knockback;
            Effects.Impact(Fighter.Enchantment, point, result);
            LastEvent = target.LastEvent = result.Outcome == HitOutcome.Hit
                ? $"{(result.Critical ? "Critical " : "")}{box.Location} hit, {result.Damage:0}" +
                  (result.Frozen ? " (frozen)" : "")
                : result.Outcome.ToString();
        }

        bool BladesTouch(FighterActor other)
        {
            if (other.Fighter.State != FighterState.Active) return false;
            for (int i = 0; i < 10; i++)
                for (int j = 0; j < 10; j++)
                    if ((BladePoint(i / 9f) - other.BladePoint(j / 9f)).sqrMagnitude < 0.012f) return true;
            return false;
        }

        void UpdateStatusFx()
        {
            var fx = Fighter.Effects;
            var now = !Fighter.Alive ? EnchantmentType.None
                : fx.Burning ? EnchantmentType.Fire : fx.Chilled ? EnchantmentType.Ice
                : fx.Poisoned ? EnchantmentType.Poison : EnchantmentType.None;
            if (now == statusShown) return;
            if (statusFx) Destroy(statusFx.gameObject);
            statusShown = now;
            if (now != EnchantmentType.None)
                statusFx = Effects.Aura(now, transform, new Vector3(0, 1.1f, 0), new Vector3(.45f, 1.1f, .35f), 0.8f);
        }

        void Die()
        {
            dead = true;
            body.enabled = false;
            Effects.Play("flesh", transform.position);
            foreach (var h in GetComponentsInChildren<Hurtbox>()) h.GetComponent<Collider>().enabled = false;
            if (animator) animator.SetTrigger("Die");
            else
            {
                // Simple physical fall. A jointed ragdoll needs the rigged model.
                var capsule = model.gameObject.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0, 0.9f, 0); capsule.height = 1.8f; capsule.radius = 0.22f;
                var rb = model.gameObject.AddComponent<Rigidbody>();
                rb.mass = Fighter.TotalMass;
                rb.AddForceAtPosition(-transform.forward * rb.mass * 1.6f, Head, ForceMode.Impulse);
            }
            var sword = weapon.gameObject.AddComponent<Rigidbody>();
            sword.mass = Fighter.Weapon.Mass;
            var box = weapon.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 0, Fighter.Weapon.Reach / 2); box.size = new Vector3(.08f, .04f, Fighter.Weapon.Reach);
        }
    }
}
