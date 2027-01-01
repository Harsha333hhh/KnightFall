using KnightFall.Core;
using UnityEngine;

namespace KnightFall
{
    public class AIController : MonoBehaviour
    {
        public FighterActor Self, Target;
        public AIBrain Brain;
        public AttackCoordinator Crowd;
        public int Slot, SlotCount;

        void FixedUpdate()
        {
            if (!Self || !Target) return;
            var to = Target.transform.position - transform.position; to.y = 0;
            float distance = to.magnitude;
            var forward = distance > 0.01f ? to / distance : transform.forward;
            var d = Brain.Decide(Self.Fighter, Target.Fighter, distance, Crowd, Time.fixedDeltaTime);

            // Waiting enemies spread around the player instead of queueing up.
            float angle = Slot * 360f / Mathf.Max(1, SlotCount);
            var slot = Target.transform.position + Quaternion.Euler(0, angle, 0) * Vector3.forward * 3.2f - transform.position;
            slot.y = 0;

            var move = Vector3.zero;
            Self.Run = false;
            switch (d.Action)
            {
                case AIAction.Approach: move = forward; Self.Run = distance > 5; break;
                case AIAction.Retreat: move = -forward; break;
                case AIAction.Circle: move = Vector3.ClampMagnitude(slot, 1); break;
            }
            foreach (var other in FighterActor.All)
            {
                if (other == Self || !other.Fighter.Alive) continue;
                var away = transform.position - other.transform.position; away.y = 0;
                if (away.magnitude < 1.1f) move += away.normalized * (1.1f - away.magnitude);
            }
            Self.MoveIntent = move;
            Self.FaceDirection = forward;

            if (d.Action == AIAction.Block) Self.Fighter.StartBlock(d.Parry); else Self.Fighter.StopBlock();
            if (d.Action == AIAction.Attack || d.Action == AIAction.Feint)
            {
                Self.Attack(d.Direction, d.Heavy);
                if (d.Action == AIAction.Feint && Self.Fighter.Progress > 0.45f) Self.Fighter.TryFeint();
            }
            if (d.Action == AIAction.Wait && Self.Fighter.State == FighterState.Windup && Self.Fighter.Progress > 0.45f)
                Self.Fighter.TryFeint();
            if (d.Action == AIAction.Dodge) Self.Dodge();
        }
    }

    /// <summary>Third and first person camera. Runs after movement.</summary>
    public class CameraRig : MonoBehaviour
    {
        public FighterActor Target;
        public bool FirstPerson;
        public float Yaw, Pitch = 12, Sensitivity = 1, FieldOfView = 65;
        Camera cam;
        Vector3 smooth;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.nearClipPlane = 0.08f;
        }

        public void Look(Vector2 delta)
        {
            Yaw += delta.x * Sensitivity * 180f / Screen.height;
            Pitch = Mathf.Clamp(Pitch - delta.y * Sensitivity * 120f / Screen.height, -35, 60);
        }

        void LateUpdate()
        {
            if (!Target) return;
            cam.fieldOfView = FieldOfView + (FirstPerson ? 10 : 0);
            var rot = Quaternion.Euler(Pitch, Yaw, 0);
            Target.ShowHead(!FirstPerson);
            if (FirstPerson)
            {
                transform.SetPositionAndRotation(Target.Head + Target.transform.forward * 0.08f, rot);
                return;
            }
            var pivot = Target.transform.position + Vector3.up * 1.6f;
            smooth = Vector3.Lerp(smooth == Vector3.zero ? pivot : smooth, pivot, 1 - Mathf.Exp(-14 * Time.deltaTime));
            var offset = rot * new Vector3(0.55f, 0.25f, -3.4f);
            float dist = offset.magnitude;
            foreach (var hit in Physics.SphereCastAll(smooth, 0.2f, offset / dist, dist, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.GetComponentInParent<FighterActor>() && hit.distance > 0)
                    dist = Mathf.Min(dist, hit.distance);
            transform.SetPositionAndRotation(smooth + offset.normalized * dist, rot);
        }
    }
}
