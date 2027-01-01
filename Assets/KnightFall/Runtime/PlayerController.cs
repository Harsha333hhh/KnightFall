using System.Collections.Generic;
using KnightFall.Core;
using UnityEngine;

namespace KnightFall
{
    /// <summary>Touch controls (left stick, right-side look, gesture attacks). Keyboard works in the editor.</summary>
    public class PlayerController : MonoBehaviour
    {
        public FighterActor Self;
        public CameraRig Rig;

        enum Role { Stick, Look, Light, Heavy, Block, Dodge, Camera, Feint }
        struct Finger { public Role Role; public Vector2 Start; }
        readonly Dictionary<int, Finger> fingers = new Dictionary<int, Finger>();
        Vector2 stick;
        bool blocking, nextLeft;

        static float U => Screen.height / 10f; // layout unit

        // Screen coordinates, origin bottom-left.
        static Rect Button(Role r)
        {
            float w = Screen.width, u = U;
            switch (r)
            {
                case Role.Light:  return new Rect(w - 2.4f * u, 2.2f * u, 1.8f * u, 1.8f * u);
                case Role.Heavy:  return new Rect(w - 2.4f * u, 4.3f * u, 1.8f * u, 1.8f * u);
                case Role.Block:  return new Rect(w - 4.6f * u, 1.0f * u, 1.8f * u, 1.8f * u);
                case Role.Dodge:  return new Rect(w - 2.4f * u, 0.3f * u, 1.6f * u, 1.6f * u);
                case Role.Feint:  return new Rect(w - 4.4f * u, 3.2f * u, 1.3f * u, 1.3f * u);
                case Role.Camera: return new Rect(w - 1.5f * u, Screen.height - 2.6f * u, 1.2f * u, 1.2f * u);
                default:          return new Rect();
            }
        }

        static readonly Role[] Buttons = { Role.Light, Role.Heavy, Role.Block, Role.Dodge, Role.Feint, Role.Camera };

        void Update()
        {
            if (!Self || !Self.Fighter.Alive) return;
            stick = Vector2.zero;
            bool held = false;

            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began) Press(t.fingerId, t.position);
                if (!fingers.TryGetValue(t.fingerId, out var f)) continue;
                bool ended = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                if (f.Role == Role.Stick) stick = Vector2.ClampMagnitude((t.position - f.Start) / U, 1);
                if (f.Role == Role.Look) Rig.Look(t.deltaPosition);
                if (f.Role == Role.Block && !ended) held = true;
                if (ended)
                {
                    if (f.Role == Role.Light || f.Role == Role.Heavy) Swipe(t.position - f.Start, f.Role == Role.Heavy);
                    fingers.Remove(t.fingerId);
                }
            }

            // Editor / keyboard fallback
            if (Input.touchCount == 0)
            {
                stick = Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1);
                if (Input.GetMouseButton(1)) Rig.Look(new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 12);
                if (Input.GetKeyDown(KeyCode.J)) Self.Attack(AttackDirection.Left, false);
                if (Input.GetKeyDown(KeyCode.L)) Self.Attack(AttackDirection.Right, false);
                if (Input.GetKeyDown(KeyCode.I)) Self.Attack(AttackDirection.Overhead, false);
                if (Input.GetKeyDown(KeyCode.K)) Self.Attack(AttackDirection.Thrust, false);
                if (Input.GetKeyDown(KeyCode.H)) Self.Attack(AttackDirection.Right, true);
                if (Input.GetKeyDown(KeyCode.F)) Self.Fighter.TryFeint();
                if (Input.GetKeyDown(KeyCode.Space)) Self.Dodge();
                if (Input.GetKeyDown(KeyCode.V)) Rig.FirstPerson = !Rig.FirstPerson;
                held = Input.GetKey(KeyCode.LeftShift);
            }

            if (held) Self.Fighter.StartBlock();
            else if (blocking) Self.Fighter.StopBlock();
            blocking = held;

            var forward = Quaternion.Euler(0, Rig.Yaw, 0);
            Self.MoveIntent = forward * new Vector3(stick.x, 0, stick.y);
            Self.Run = stick.magnitude > 0.9f;
            Self.FaceDirection = forward * Vector3.forward;
        }

        void Press(int id, Vector2 p)
        {
            var role = p.x < Screen.width * 0.4f ? Role.Stick : Role.Look;
            foreach (var b in Buttons) if (Button(b).Contains(p)) role = b;
            fingers[id] = new Finger { Role = role, Start = p };
            if (role == Role.Dodge) Self.Dodge();
            if (role == Role.Feint) Self.Fighter.TryFeint();
            if (role == Role.Camera) Rig.FirstPerson = !Rig.FirstPerson;
        }

        // Swipe the attack button: sideways = cut, up = overhead, down = thrust. Tap alternates sides.
        void Swipe(Vector2 d, bool heavy)
        {
            AttackDirection dir;
            if (d.magnitude < U * 0.35f) { dir = nextLeft ? AttackDirection.Left : AttackDirection.Right; nextLeft = !nextLeft; }
            else if (Mathf.Abs(d.x) > Mathf.Abs(d.y)) dir = d.x < 0 ? AttackDirection.Right : AttackDirection.Left;
            else dir = d.y > 0 ? AttackDirection.Overhead : AttackDirection.Thrust;
            Self.Attack(dir, heavy);
        }

        void OnDisable() => fingers.Clear();

        void OnGUI()
        {
            if (!Self || !Self.Fighter.Alive) return;
            var style = new GUIStyle(GUI.skin.button) { fontSize = (int)(U * 0.33f) };
            GUI.color = new Color(1, 1, 1, 0.55f);
            foreach (var b in Buttons)
            {
                var r = Button(b);
                GUI.Box(new Rect(r.x, Screen.height - r.yMax, r.width, r.height), b.ToString(), style);
            }
            GUI.Box(new Rect(1.2f * U, Screen.height - 3.4f * U, 2.2f * U, 2.2f * U), "");
            GUI.Box(new Rect(1.95f * U + stick.x * U * 0.8f, Screen.height - 2.65f * U - stick.y * U * 0.8f, .7f * U, .7f * U), "");
            GUI.color = Color.white;
        }
    }
}
