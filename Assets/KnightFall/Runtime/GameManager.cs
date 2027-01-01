using System;
using System.Collections.Generic;
using KnightFall.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KnightFall
{
    [Serializable]
    public class SaveData
    {
        public MatchConfig Match = new MatchConfig();
        public int Graphics = 1;
        public float Volume = 0.8f, Sensitivity = 1, FieldOfView = 65;
        public bool FirstPerson;
    }

    /// <summary>Creates the world, runs menu and match, saves settings. Starts itself in any scene.</summary>
    public class GameManager : MonoBehaviour
    {
        const string SaveKey = "knightfall.save.v1";
        SaveData save = new SaveData();
        readonly List<GameObject> fight = new List<GameObject>();
        FighterActor player;
        CameraRig rig;
        bool inMatch;
        Vector2 scroll;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!FindAnyObjectByType<GameManager>()) new GameObject("KnightFall").AddComponent<GameManager>();
        }

        void Awake()
        {
            Time.fixedDeltaTime = 1f / 60f;
            var json = PlayerPrefs.GetString(SaveKey, "");
            if (json.Length > 0) JsonUtility.FromJsonOverwrite(json, save);
            Courtyard.Build();

            var cam = Camera.main;
            if (!cam) cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.55f, .6f, .68f);
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            cam.transform.SetPositionAndRotation(new Vector3(0, 6, -13), Quaternion.Euler(20, 0, 0));
            rig = cam.gameObject.AddComponent<CameraRig>();

            // The build script saves this profile so the post-processing shaders are kept.
            var profile = Resources.Load<VolumeProfile>("KFPostFX");
            if (profile)
            {
                var volume = new GameObject("PostFX").AddComponent<Volume>();
                volume.isGlobal = true; volume.sharedProfile = profile;
            }
            ApplySettings();
        }

        void ApplySettings()
        {
            Effects.SoundVolume = save.Volume;
            Effects.Blood = save.Match.Settings.Blood;
            rig.Sensitivity = save.Sensitivity;
            rig.FieldOfView = save.FieldOfView;
            Application.targetFrameRate = save.Graphics == 0 ? 30 : 60;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp)
            {
                urp.renderScale = save.Graphics == 0 ? 0.7f : save.Graphics == 1 ? 0.85f : 1f;
                urp.shadowDistance = save.Graphics == 0 ? 15 : save.Graphics == 1 ? 30 : 45;
                urp.msaaSampleCount = save.Graphics == 2 ? 4 : 1;
            }
        }

        void Persist()
        {
            if (rig) save.FirstPerson = inMatch ? rig.FirstPerson : save.FirstPerson;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(save));
            PlayerPrefs.Save();
        }

        void StartMatch()
        {
            ClearMatch();
            ApplySettings();
            var m = save.Match;
            var s = m.Settings;
            var p = new Fighter(Weapons.Get("Longsword"), ArmourSet.Uniform(m.PlayerArmour), s, s.PlayerHealth)
            { Enchantment = m.PlayerEnchantment };
            player = Spawn("Player", new Vector3(0, 0, -4), 0, p, new Color(.08f, .2f, .5f));
            player.IsPlayer = true;
            player.DamageMultiplier = s.PlayerDamage;
            var pc = player.gameObject.AddComponent<PlayerController>();
            pc.Self = player; pc.Rig = rig;
            rig.Target = player; rig.Yaw = 0; rig.Pitch = 12; rig.FirstPerson = save.FirstPerson;

            var crowd = new AttackCoordinator { MaxAttackers = 2 };
            for (int i = 0; i < m.OpponentCount; i++)
            {
                var o = m.Opponents[i];
                var f = new Fighter(Weapons.Get(o.Weapon), ArmourSet.Uniform(o.Armour), s, s.OpponentHealth * o.HealthMultiplier)
                { Enchantment = o.Enchantment };
                float x = (i - (m.OpponentCount - 1) / 2f) * 2.2f;
                var a = Spawn("Enemy " + (i + 1), new Vector3(Mathf.Clamp(x, -12, 12), 0, 4 + (i % 2) * 2), 180, f, new Color(.5f, .06f, .05f));
                a.DamageMultiplier = s.OpponentDamage * o.DamageMultiplier;
                a.SpeedMultiplier = o.SpeedMultiplier;
                var ai = a.gameObject.AddComponent<AIController>();
                ai.Self = a; ai.Target = player; ai.Crowd = crowd; ai.Slot = i; ai.SlotCount = m.OpponentCount;
                ai.Brain = new AIBrain(i, AIProfile.For(o.Difficulty), Environment.TickCount + i);
            }
            inMatch = true;
        }

        FighterActor Spawn(string name, Vector3 pos, float yaw, Fighter f, Color colour)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            var actor = go.AddComponent<FighterActor>();
            actor.Init(f, colour);
            fight.Add(go);
            return actor;
        }

        void ClearMatch()
        {
            foreach (var go in fight) if (go) { go.SetActive(false); Destroy(go); }
            fight.Clear();
            player = null; rig.Target = null; inMatch = false;
        }

        int Remaining()
        {
            int n = 0;
            foreach (var a in FighterActor.All) if (!a.IsPlayer && a.Fighter != null && a.Fighter.Alive) n++;
            return n;
        }

        // ---------- UI (functional, not yet themed) ----------

        void OnGUI()
        {
            float u = Screen.height / 20f;
            GUI.skin.label.fontSize = GUI.skin.button.fontSize = (int)(u * 0.7f);
            if (inMatch) Hud(u); else Menu(u);
        }

        void Bar(Rect r, float fill, Color c)
        {
            GUI.color = new Color(0, 0, 0, .6f); GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = c; GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fill), r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Hud(float u)
        {
            var p = player.Fighter;
            Bar(new Rect(u, u, 10 * u, .7f * u), p.Health / p.MaxHealth, new Color(.75f, .1f, .08f));
            Bar(new Rect(u, 1.9f * u, 10 * u, .45f * u), p.Stamina / p.Settings.Stamina, new Color(.85f, .7f, .15f));
            string enchant = p.Enchantment == EnchantmentType.None ? "" : p.Enchantment + " ";
            GUI.Label(new Rect(u, 2.5f * u, 14 * u, u), $"{enchant}{p.Weapon.Name}   {player.LastEvent}");
            int left = Remaining();
            GUI.Label(new Rect(Screen.width / 2f - 3 * u, .6f * u, 8 * u, u), $"Enemies: {left} / {save.Match.OpponentCount}");

            foreach (var a in FighterActor.All)
            {
                if (a.IsPlayer || !a.Fighter.Alive) continue;
                var sp = Camera.main.WorldToScreenPoint(a.Head + Vector3.up * .35f);
                if (sp.z > 0) Bar(new Rect(sp.x - 1.5f * u, Screen.height - sp.y, 3 * u, .25f * u),
                    a.Fighter.Health / a.Fighter.MaxHealth, new Color(.8f, .15f, .1f));
            }

            if (GUI.Button(new Rect(Screen.width - 4 * u, .5f * u, 3 * u, 1.4f * u), "Menu")) { Persist(); ClearMatch(); return; }
            if (p.Alive && left > 0) return;
            float cx = Screen.width / 2f, cy = Screen.height / 2f;
            GUI.Box(new Rect(cx - 5 * u, cy - 3 * u, 10 * u, 6 * u), p.Alive ? "VICTORY" : "YOU HAVE FALLEN");
            if (GUI.Button(new Rect(cx - 4 * u, cy - 1.4f * u, 8 * u, 1.6f * u), "Fight again")) StartMatch();
            if (GUI.Button(new Rect(cx - 4 * u, cy + .6f * u, 8 * u, 1.6f * u), "Main menu")) { Persist(); ClearMatch(); }
        }

        static T Next<T>(T v) where T : Enum
        {
            var all = (T[])Enum.GetValues(typeof(T));
            return all[(Array.IndexOf(all, v) + 1) % all.Length];
        }

        // IMGUI has no touch scrolling; drag on the left side of the menu to scroll.
        void Update()
        {
            if (inMatch || Input.touchCount != 1) return;
            var t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Moved && t.position.x < Screen.width * 0.4f) scroll.y += t.deltaPosition.y;
        }

        void Menu(float u)
        {
            GUI.skin.horizontalSlider.fixedHeight = GUI.skin.horizontalSliderThumb.fixedHeight = u;
            GUI.skin.horizontalSliderThumb.fixedWidth = 1.2f * u;
            GUI.skin.verticalScrollbar.fixedWidth = GUI.skin.verticalScrollbarThumb.fixedWidth = u;
            var m = save.Match;
            var h = GUILayout.Height(1.5f * u);
            GUILayout.BeginArea(new Rect(2 * u, u, Screen.width - 4 * u, Screen.height - 2 * u), GUI.skin.box);
            GUILayout.Label("KNIGHTFALL — Custom Combat (prototype)");
            scroll = GUILayout.BeginScrollView(scroll);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("−", h)) m.OpponentCount = Mathf.Max(1, m.OpponentCount - 1);
            GUILayout.Label($"1 vs {m.OpponentCount}");
            if (GUILayout.Button("+", h)) m.OpponentCount = Mathf.Min(MatchConfig.MaxOpponents, m.OpponentCount + 1);
            GUILayout.EndHorizontal();

            for (int i = 0; i < m.OpponentCount; i++)
            {
                var o = m.Opponents[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Enemy {i + 1}", GUILayout.Width(4 * u));
                if (GUILayout.Button(o.Difficulty.ToString(), h)) o.Difficulty = Next(o.Difficulty);
                if (GUILayout.Button(o.Armour + " armour", h)) o.Armour = Next(o.Armour);
                if (GUILayout.Button("Enchant: " + o.Enchantment, h)) o.Enchantment = Next(o.Enchantment);
                GUILayout.EndHorizontal();
            }

            if (GUILayout.Button("Your armour: " + m.PlayerArmour, h)) m.PlayerArmour = Next(m.PlayerArmour);
            if (GUILayout.Button("Your longsword: " + (m.PlayerEnchantment == EnchantmentType.None
                    ? "Historical" : m.PlayerEnchantment + " enchanted"), h))
                m.PlayerEnchantment = Next(m.PlayerEnchantment);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Preset");
            if (GUILayout.Button("Realistic", h)) m.Settings = CombatSettings.Realistic();
            if (GUILayout.Button("Balanced", h)) m.Settings = CombatSettings.Balanced();
            if (GUILayout.Button("Arcade", h)) m.Settings = CombatSettings.Arcade();
            GUILayout.EndHorizontal();

            var s = m.Settings;
            s.PlayerHealth = Slider("Your health", s.PlayerHealth, 25, 500);
            s.OpponentHealth = Slider("Enemy health", s.OpponentHealth, 25, 500);
            s.PlayerDamage = Slider("Your damage x", s.PlayerDamage, .25f, 4);
            s.OpponentDamage = Slider("Enemy damage x", s.OpponentDamage, .25f, 4);
            s.WeaponDamage = Slider("Weapon damage x", s.WeaponDamage, .25f, 3);
            s.ArmourProtection = Slider("Armour protection x", s.ArmourProtection, 0, 1.2f);
            s.Stamina = Slider("Stamina", s.Stamina, 50, 300);
            s.StaminaRegen = Slider("Stamina regen", s.StaminaRegen, 5, 80);
            s.MoveSpeed = Slider("Move speed x", s.MoveSpeed, .5f, 1.6f);
            s.Knockback = Slider("Knockback x", s.Knockback, 0, 3);
            s.CriticalDamage = Slider("Critical damage x", s.CriticalDamage, 1, 3);
            s.EnchantmentStrength = Slider("Enchant strength x", s.EnchantmentStrength, 0, 3);
            s.EnchantmentDuration = Slider("Enchant duration x", s.EnchantmentDuration, .25f, 3);
            s.Blood = Mathf.RoundToInt(Slider("Blood (0 low, 2 high)", s.Blood, 0, 2));
            save.Graphics = Mathf.RoundToInt(Slider("Graphics (0 low, 2 high)", save.Graphics, 0, 2));
            save.Volume = Slider("Sound volume", save.Volume, 0, 1);
            save.Sensitivity = Slider("Camera sensitivity", save.Sensitivity, .3f, 3);
            save.FieldOfView = Slider("Field of view", save.FieldOfView, 50, 90);
            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Fight", h)) { Persist(); StartMatch(); }
            if (GUILayout.Button("Exit", h)) { Persist(); Application.Quit(); }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        static float Slider(string label, float v, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label}: {v:0.##}", GUILayout.Width(Screen.width * 0.35f));
            v = GUILayout.HorizontalSlider(v, min, max);
            GUILayout.EndHorizontal();
            return v;
        }

        void OnApplicationPause(bool paused) { if (paused) Persist(); }
    }
}
