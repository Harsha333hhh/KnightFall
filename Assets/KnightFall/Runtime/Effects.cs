using System.Collections;
using System.Collections.Generic;
using KnightFall.Core;
using UnityEngine;

namespace KnightFall
{
    /// <summary>Particles, lightning arcs and synthesised sounds. Each enchantment moves and sounds differently.</summary>
    public class Effects : MonoBehaviour
    {
        struct Style
        {
            public Color A, B; public float Speed, Size, Life, Gravity, Rate; public int Burst;
        }

        static Style Of(EnchantmentType t)
        {
            switch (t)
            {
                case EnchantmentType.Fire:      return new Style { A = new Color(1, .35f, 0), B = new Color(1, .8f, .1f), Speed = 1.2f, Size = .09f, Life = .7f, Gravity = -.8f, Rate = 40, Burst = 60 };
                case EnchantmentType.Ice:       return new Style { A = new Color(.3f, .7f, 1), B = Color.white, Speed = .4f, Size = .05f, Life = 1.2f, Gravity = .25f, Rate = 25, Burst = 45 };
                case EnchantmentType.Lightning: return new Style { A = new Color(.45f, .55f, 1), B = new Color(.8f, .5f, 1), Speed = 6f, Size = .025f, Life = .15f, Gravity = 0, Rate = 35, Burst = 40 };
                case EnchantmentType.Poison:    return new Style { A = new Color(.2f, .9f, .1f), B = new Color(.6f, .8f, 0), Speed = .3f, Size = .08f, Life = 1.4f, Gravity = .5f, Rate = 18, Burst = 30 };
                case EnchantmentType.Dark:      return new Style { A = new Color(.25f, 0, .4f), B = Color.black, Speed = .25f, Size = .18f, Life = 1.1f, Gravity = -.15f, Rate = 22, Burst = 35 };
                default:                        return new Style { A = new Color(1, .85f, .35f), B = new Color(1, 1, .8f), Speed = 2.2f, Size = .045f, Life = .9f, Gravity = -.3f, Rate = 20, Burst = 80 };
            }
        }

        public static Color ColorOf(EnchantmentType t) => Of(t).A;
        public static float SoundVolume = 0.8f;
        public static int Blood = 1;

        static Effects instance;
        static Effects I => instance ? instance : instance = new GameObject("Effects").AddComponent<Effects>();
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        static ParticleSystem Make(Transform parent, Vector3 pos, Color a, Color b, float speed, float size, float life, float gravity)
        {
            var go = new GameObject("fx");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.startColor = new ParticleSystem.MinMaxGradient(a, b);
            m.startSpeed = speed; m.startSize = size; m.startLifetime = life; m.gravityModifier = gravity;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 120;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.05f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Visuals.ParticleMaterial;
            go.SetActive(true);
            return ps;
        }

        /// <summary>Aura along a blade, or a status effect clinging to a victim.</summary>
        public static ParticleSystem Aura(EnchantmentType t, Transform parent, Vector3 localCentre, Vector3 box, float rateScale = 1)
        {
            var s = Of(t);
            var ps = Make(parent, parent.TransformPoint(localCentre), s.A, s.B, s.Speed * 0.3f, s.Size * 0.7f, s.Life * 0.6f, s.Gravity);
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = box;
            var e = ps.emission; e.rateOverTime = s.Rate * rateScale;
            return ps;
        }

        static void Burst(Vector3 at, Color a, Color b, int count, float speed, float size, float life, float gravity)
        {
            var ps = Make(null, at, a, b, speed, size, life, gravity);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.loop = false; m.stopAction = ParticleSystemStopAction.Destroy;
            var e = ps.emission; e.rateOverTime = 0;
            e.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
            ps.Play();
        }

        public static void Impact(EnchantmentType enchant, Vector3 at, HitResult r)
        {
            if (r.Outcome == HitOutcome.Blocked || r.Outcome == HitOutcome.Parried || r.Outcome == HitOutcome.Glance
                || r.Outcome == HitOutcome.GuardBroken)
            {
                bool parry = r.Outcome == HitOutcome.Parried;
                Burst(at, new Color(1, .9f, .5f), Color.white, parry ? 40 : 18, parry ? 6 : 3.5f, .025f, .25f, 1);
                Play(parry ? "parry" : "clang", at);
                return;
            }
            int blood = (int)((8 + r.Damage * 0.6f) * (Blood == 0 ? 0.3f : Blood == 1 ? 1f : 2f));
            Burst(at, new Color(.35f, 0, 0), new Color(.55f, .02f, .02f), blood, 2.2f, .04f, .5f, 1.5f);
            Play("flesh", at);
            if (enchant == EnchantmentType.None) return;
            var s = Of(enchant);
            Burst(at, s.A, s.B, s.Burst, s.Speed * 2.5f, s.Size, s.Life, s.Gravity);
            Play(enchant.ToString(), at);
            if (enchant == EnchantmentType.Lightning) I.StartCoroutine(I.Arcs(at, s.A));
            else I.StartCoroutine(I.Flash(at, s.A));
        }

        public static void Clash(Vector3 at)
        {
            Burst(at, new Color(1, .8f, .3f), Color.white, 30, 5, .02f, .3f, 1.2f);
            Play("clang", at);
        }

        IEnumerator Flash(Vector3 at, Color c)
        {
            var l = new GameObject("flash").AddComponent<Light>();
            l.transform.position = at; l.color = c; l.range = 4;
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { l.intensity = 4 * (1 - t / 0.3f); yield return null; }
            Destroy(l.gameObject);
        }

        IEnumerator Arcs(Vector3 at, Color c)
        {
            var lines = new LineRenderer[4];
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = new GameObject("arc").AddComponent<LineRenderer>();
                lines[i].sharedMaterial = Visuals.ParticleMaterial;
                lines[i].startColor = Color.white; lines[i].endColor = c;
                lines[i].widthMultiplier = 0.025f; lines[i].positionCount = 7;
            }
            var flash = StartCoroutine(Flash(at, c));
            for (int frame = 0; frame < 9; frame++)
            {
                foreach (var line in lines)
                {
                    var dir = Random.onUnitSphere * 0.13f;
                    for (int k = 0; k < 7; k++) line.SetPosition(k, at + dir * k + Random.insideUnitSphere * 0.07f);
                }
                yield return new WaitForSeconds(0.03f);
            }
            yield return flash;
            foreach (var line in lines) Destroy(line.gameObject);
        }

        public static void Play(string name, Vector3 at)
        {
            if (!clips.TryGetValue(name, out var clip)) clips[name] = clip = Synth(name);
            AudioSource.PlayClipAtPoint(clip, at, SoundVolume);
        }

        // Placeholder sound design, synthesised so no audio files are needed. Replace with recordings.
        static AudioClip Synth(string name)
        {
            const int rate = 22050;
            float length = name == "swing" || name == "flesh" ? 0.25f : name == "Holy" || name == "Dark" ? 0.9f : 0.5f;
            var data = new float[(int)(rate * length)];
            var rng = new System.Random(name.Length * 31);
            float low = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate, p = t / length, n = (float)rng.NextDouble() * 2 - 1;
                low += (n - low) * 0.12f;
                float Sine(float hz) => Mathf.Sin(2 * Mathf.PI * hz * t);
                float v;
                switch (name)
                {
                    case "swing":     v = low * Mathf.Sin(Mathf.PI * p) * 1.2f; break;
                    case "flesh":     v = (low * 1.5f + Sine(90) * 0.6f) * Mathf.Exp(-t * 18); break;
                    case "parry":     v = (Sine(2100) + Sine(3170) + Sine(4410) * .6f) * .3f * Mathf.Exp(-t * 7); break;
                    case "clang":     v = (Sine(830) + Sine(1370) + n * .4f) * .35f * Mathf.Exp(-t * 11); break;
                    case "Fire":      v = (low * 1.4f + (rng.NextDouble() > .995 ? n * 2 : 0)) * (1 - p); break;
                    case "Ice":       v = (Sine(2600) + Sine(3900) + (rng.NextDouble() > .99 ? n * 2 : 0)) * .25f * Mathf.Exp(-t * 6); break;
                    case "Lightning": v = Mathf.Sign(Sine(110 + 400 * n)) * n * .7f * Mathf.Exp(-t * 8); break;
                    case "Poison":    v = (n - low) * .25f * (1 - p) + Sine(220 + 180 * Mathf.Sin(t * 45)) * .3f * (1 - p); break;
                    case "Dark":      v = (Sine(55) + Sine(58) + low) * .4f * Mathf.Sin(Mathf.PI * p); break;
                    default:          v = (Sine(523) + Sine(659) + Sine(784) + Sine(1047)) * .2f * Mathf.Exp(-t * 3); break;
                }
                data[i] = Mathf.Clamp(v, -1, 1);
            }
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
