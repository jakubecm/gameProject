using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>How the right hand holds a thing. All in the thing's own directions; the offset in metres.</summary>
    public readonly struct GripShape
    {
        public GripShape(Vector3 point, Vector3 wrist, Vector3 fingers, Vector3 across)
        {
            Point = point;
            Wrist = wrist;
            Fingers = fingers;
            Across = across;
        }

        /// <summary>The middle of what the hand closes round, in the thing's local space.</summary>
        public Vector3 Point { get; }

        /// <summary>From that point to the wrist.</summary>
        public Vector3 Wrist { get; }

        /// <summary>The way the fingers point from the wrist.</summary>
        public Vector3 Fingers { get; }

        /// <summary>The line of the knuckles, from the little finger to the index.</summary>
        public Vector3 Across { get; }
    }

    /// <summary>
    /// The thing in the character's right hand. The thing always sits in the hand: carried, the arm moves as the walk animates it and the
    /// thing goes along; lifted, the arm is bent after the animation so that the thing comes to a given place in front of the camera. The
    /// fingers are curled round it either way. Sits next to <see cref="PlayerCharacterAnimator"/> (needs a Humanoid with fingers).
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class HandGrip : MonoBehaviour
    {
        // How far the shoulder may follow when the place is farther than the arm is long (looking up).
        private const float ShoulderGive = 0.2f;

        // Extra bend of each finger joint, degrees: the index is by the trigger.
        private static readonly float[] IndexCurl = { 30f, 45f, 30f };
        private static readonly float[] FingerCurl = { 55f, 65f, 40f };

        private Animator animator;
        private Transform upper;
        private Transform lower;
        private Transform hand;
        private Transform[][] fingers;
        private Vector3 upperPlace;
        private Vector3 fingersLocal;
        private Vector3 acrossLocal;
        private bool hasStillArm;
        private Quaternion stillUpper;
        private Quaternion stillLower;

        private Transform item;
        private GripShape shape;
        private Vector3 liftedPosition;
        private Quaternion liftedRotation;
        private float lift;

        /// <summary>True when the character has the bones for it.</summary>
        public bool CanHold => hand != null;

        /// <summary>The hand's bone, for the tests; null without a suitable character.</summary>
        public Transform Hand => hand;

        private void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return;

            upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var wrist = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var index = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var little = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            if (upper == null || lower == null || wrist == null || index == null || middle == null || little == null) return;

            hand = wrist;
            upperPlace = upper.localPosition;
            // Which way the hand's own axes point, read once from the bones.
            fingersLocal = hand.InverseTransformDirection(middle.position - hand.position).normalized;
            acrossLocal = hand.InverseTransformDirection(index.position - little.position).normalized;

            fingers = new[]
            {
                Chain(HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal),
                Chain(HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal),
                Chain(HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal),
                Chain(HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal),
            };
        }

        private Transform[] Chain(HumanBodyBones first, HumanBodyBones second, HumanBodyBones third) =>
            new[] { animator.GetBoneTransform(first), animator.GetBoneTransform(second), animator.GetBoneTransform(third) };

        /// <summary>
        /// Puts <paramref name="thing"/> in the hand. <paramref name="lifted"/> and <paramref name="rotation"/> say where it is when lifted,
        /// in the space of the thing's parent; <paramref name="amount"/> goes from 0 (carried) to 1 (lifted).
        /// </summary>
        public void Hold(Transform thing, GripShape grip, Vector3 lifted, Quaternion rotation, float amount)
        {
            item = thing;
            shape = grip;
            liftedPosition = lifted;
            liftedRotation = rotation;
            lift = Mathf.Clamp01(amount);
        }

        public void Release() => item = null;

        private void OnDisable() => Release();

        private void LateUpdate()
        {
            // While time stands still the animation does not pose the bones anew, so nothing may be added to them.
            if (hand == null || Time.deltaTime <= 0f) return;

            upper.localPosition = upperPlace;
            RememberStillArm();
            if (item == null || !item.gameObject.activeInHierarchy) return;

            // From a direction of the thing to the same direction of the hand bone.
            var handToThing = Quaternion.LookRotation(fingersLocal, acrossLocal) * Quaternion.Inverse(Quaternion.LookRotation(shape.Fingers, shape.Across));
            var offset = shape.Wrist + Vector3.Scale(item.localScale, shape.Point);

            if (lift > 0f) Lift(handToThing, offset);
            CurlFingers();

            var turn = hand.rotation * handToThing;
            item.SetPositionAndRotation(hand.position - turn * offset, turn);
        }

        // The arm is moved from what the animation says towards the pose that brings the thing to its lifted place.
        private void Lift(Quaternion handToThing, Vector3 offset)
        {
            var parent = item.parent;
            var turn = parent.rotation * liftedRotation;
            var target = parent.TransformPoint(liftedPosition) + turn * offset;

            var upperAnimated = upper.localRotation;
            var lowerAnimated = lower.localRotation;
            var handAnimated = hand.localRotation;

            // Solved from a still arm, so the swing of the walk does not twist the lifted one.
            if (hasStillArm)
            {
                upper.rotation = transform.rotation * stillUpper;
                lower.rotation = transform.rotation * stillLower;
            }
            Reach(target);
            hand.rotation = turn * Quaternion.Inverse(handToThing);

            upper.localRotation = Quaternion.Slerp(upperAnimated, upper.localRotation, lift);
            lower.localRotation = Quaternion.Slerp(lowerAnimated, lower.localRotation, lift);
            hand.localRotation = Quaternion.Slerp(handAnimated, hand.localRotation, lift);
        }

        // How the arm hangs when the character stands idle, in the body's own directions.
        private void RememberStillArm()
        {
            if (hasStillArm || animator.runtimeAnimatorController == null || animator.IsInTransition(0)
                || !animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"))
            {
                return;
            }
            stillUpper = Quaternion.Inverse(transform.rotation) * upper.rotation;
            stillLower = Quaternion.Inverse(transform.rotation) * lower.rotation;
            hasStillArm = true;
        }

        // Two bones: the elbow goes out to the right and down.
        private void Reach(Vector3 target)
        {
            float upperLength = Vector3.Distance(upper.position, lower.position);
            float lowerLength = Vector3.Distance(lower.position, hand.position);
            float longest = upperLength + lowerLength - 0.001f;

            var toTarget = target - upper.position;
            if (toTarget.magnitude > longest)
            {
                upper.position += toTarget.normalized * Mathf.Min(ShoulderGive, toTarget.magnitude - longest) * lift;
                toTarget = target - upper.position;
            }

            float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.001f, longest);
            var direction = toTarget.normalized;
            var body = transform.parent != null ? transform.parent : transform;
            var outward = Vector3.ProjectOnPlane(body.right * 0.6f - body.up - body.forward * 0.3f, direction).normalized;

            float cos = Mathf.Clamp((upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2f * upperLength * distance), -1f, 1f);
            var elbow = upper.position + direction * (upperLength * cos) + outward * (upperLength * Mathf.Sqrt(1f - cos * cos));

            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, elbow - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, upper.position + direction * distance - lower.position) * lower.rotation;
        }

        private void CurlFingers()
        {
            var along = hand.TransformDirection(fingersLocal);
            var palm = hand.TransformDirection(Vector3.Cross(fingersLocal, acrossLocal));
            var axis = Vector3.Cross(along, palm).normalized;
            for (int i = 0; i < fingers.Length; i++)
            {
                var curl = i == 0 ? IndexCurl : FingerCurl;
                for (int joint = 0; joint < fingers[i].Length; joint++)
                {
                    var bone = fingers[i][joint];
                    if (bone != null) bone.rotation = Quaternion.AngleAxis(curl[joint], axis) * bone.rotation;
                }
            }
        }
    }
}
