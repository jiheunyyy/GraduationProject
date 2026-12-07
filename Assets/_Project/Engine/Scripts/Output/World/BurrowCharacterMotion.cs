using UnityEngine;

namespace ArHunt
{
    /// <summary>Which way a burrowing creature is going through the ground.</summary>
    public enum BurrowPassage
    {
        /// <summary>Digging its way up.</summary>
        Rising,

        /// <summary>Standing out of the hole, arms out.</summary>
        Out,

        /// <summary>Digging its way back down.</summary>
        Descending,
    }

    /// <summary>Camera gaze and digging poses, optionally layered over an imported animation.</summary>
    public sealed class BurrowCharacterMotion : MonoBehaviour
    {
        public Transform head;
        public Transform neck;
        public Transform spine;
        public Transform leftUpperArm;
        public Transform leftForearm;
        public Transform leftHand;
        public Transform rightUpperArm;
        public Transform rightForearm;
        public Transform rightHand;
        public Animator authoredAnimator;
        public bool useGazeRestPose;
        public Quaternion gazeHeadRest = Quaternion.identity;
        public Quaternion gazeNeckRest = Quaternion.identity;
        public float bodyTurnSpeed = 100;
        public float gazeResponse = 9;
        public float maxHeadYaw = 65;
        public float maxHeadPitch = 35;
        public float diggingCyclesPerSecond = 3;

        Transform viewer;
        Transform facingRoot;

        /// <summary>The board owns model-axis correction; this pivot owns accumulated facing only.</summary>
        public void SetFacingRoot(Transform root) => facingRoot = root;

        BonePose headPose,
            neckPose,
            spinePose;
        ArmPose leftArm,
            rightArm;
        float gazeYaw,
            gazePitch,
            diggingBlend,
            diggingTime;
        bool digging,
            descending;
        bool initialized;
        Transform[] animatedBones;
        Quaternion[] animatedRotations;
        bool hasAnimatedPose;

        public float DiggingBlend => diggingBlend;
        public Vector2 GazeAngles => new Vector2(gazeYaw, gazePitch);

        sealed class BonePose
        {
            public Transform bone;
            public Quaternion localRest;
            public Quaternion rootRest;
            public Vector3 direction;

            public BonePose(Transform bone, Transform root, Transform tip = null)
            {
                this.bone = bone;
                localRest = bone.localRotation;
                rootRest = Quaternion.Inverse(root.rotation) * bone.rotation;
                if (tip)
                    direction = root.InverseTransformDirection(tip.position - bone.position).normalized;
            }

            public void Reset()
            {
                bone.localRotation = localRest;
            }

            public void Aim(Transform root, Vector3 target)
            {
                bone.rotation =
                    Quaternion.FromToRotation(
                        root.TransformDirection(direction),
                        root.TransformDirection(target.normalized)
                    )
                    * root.rotation
                    * rootRest;
            }

            public void Offset(Transform root, Quaternion offset)
            {
                // Express offsets in character axes, independent of imported bone axes.
                Quaternion worldOffset = root.rotation * offset * Quaternion.Inverse(root.rotation);
                bone.rotation = worldOffset * bone.rotation;
            }
        }

        sealed class ArmPose
        {
            public BonePose upper,
                lower,
                hand;
            public float side;

            public ArmPose(Transform root, Transform upper, Transform lower, Transform hand)
            {
                this.upper = new BonePose(upper, root, lower);
                this.lower = new BonePose(lower, root, hand);
                this.hand = new BonePose(hand, root);
                side = Mathf.Sign(root.InverseTransformPoint(upper.position).x);
                if (side == 0)
                    side = 1;
            }

            public void Reset()
            {
                upper.Reset();
                lower.Reset();
                hand.Reset();
            }

            public void Pose(Transform root, float cycle, float blend, bool sinking)
            {
                // Hands reach into the soil then pull it back. Alternate the two arms.
                float reach = Mathf.Sin(cycle);
                float scoop = Mathf.Cos(cycle);
                float direction = sinking ? -1 : 1;
                Vector3 upperTarget = new Vector3(
                    side * (0.28f + blend * 0.12f),
                    -0.82f + blend * reach * 0.36f,
                    0.23f + blend * (0.25f + direction * scoop * 0.23f)
                );
                Vector3 lowerTarget = new Vector3(
                    side * 0.08f,
                    -0.3f + blend * direction * scoop * 0.38f,
                    0.85f + blend * reach * 0.16f
                );
                if (sinking)
                {
                    // Tuck the arms down alongside the body before sinking past the rim.
                    // Keep a small alternating stroke without sweeping across the burrow wall.
                    upperTarget = new Vector3(side * .08f, -.95f + blend * reach * .08f, .12f);
                    lowerTarget = new Vector3(-side * .12f, -.7f + blend * scoop * .08f, .25f + blend * reach * .06f);
                }
                upper.Aim(root, upperTarget);
                lower.Aim(root, lowerTarget);
                hand.Offset(root, Quaternion.Euler(blend * (15 + reach * 22), 0, 0));
            }
        }

        void Awake()
        {
            Initialize();
        }

        void Initialize()
        {
            if (
                initialized
                || !head
                || !neck
                || !spine
                || !leftUpperArm
                || !leftForearm
                || !leftHand
                || !rightUpperArm
                || !rightForearm
                || !rightHand
            )
                return;
            headPose = new BonePose(head, transform);
            neckPose = new BonePose(neck, transform);
            spinePose = new BonePose(spine, transform);
            leftArm = new ArmPose(transform, leftUpperArm, leftForearm, leftHand);
            rightArm = new ArmPose(transform, rightUpperArm, rightForearm, rightHand);
            animatedBones = new[]
            {
                spine,
                neck,
                head,
                leftUpperArm,
                leftForearm,
                leftHand,
                rightUpperArm,
                rightForearm,
                rightHand,
            };
            animatedRotations = new Quaternion[animatedBones.Length];
            initialized = true;
        }

        public void SetState(Transform cameraTransform, BurrowPassage passage)
        {
            viewer = cameraTransform;
            digging = passage != BurrowPassage.Out;
            descending = passage == BurrowPassage.Descending;
        }

        public void ResetMotion()
        {
            Initialize();
            gazeYaw = gazePitch = diggingBlend = diggingTime = 0;
            digging = descending = false;
            RestorePose();
        }

        void RestorePose()
        {
            if (!initialized)
                return;
            if (authoredAnimator)
            {
                RestoreAnimatedPose();
                return;
            }
            spinePose.Reset();
            neckPose.Reset();
            headPose.Reset();
            leftArm.Reset();
            rightArm.Reset();
        }

        void RestoreAnimatedPose()
        {
            if (!hasAnimatedPose)
                return;
            for (int i = 0; i < animatedBones.Length; i++)
                animatedBones[i].localRotation = animatedRotations[i];
            hasAnimatedPose = false;
        }

        void Update()
        {
            // Constant animation curves may not be rewritten by Animator every frame.
            // Remove last frame's procedural offsets before animation evaluation.
            if (authoredAnimator)
                RestoreAnimatedPose();
        }

        void LateUpdate()
        {
            Initialize();
            float dt = Time.deltaTime;
            if (dt <= 0)
                return;
            // A creature without the mole's head and arm bones still turns to the viewer; it only skips the poses.
            if (!initialized)
            {
                TurnToViewer(transform.position, dt);
                return;
            }
            RestorePose();
            if (authoredAnimator && authoredAnimator.isActiveAndEnabled)
            {
                for (int i = 0; i < animatedBones.Length; i++)
                    animatedRotations[i] = animatedBones[i].localRotation;
                hasAnimatedPose = true;
            }

            if (viewer)
            {
                Vector3 towardViewer = TurnToViewer(head.position, dt);
                Vector3 local = transform.InverseTransformDirection(towardViewer);
                float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                float pitch = -Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
                float response = 1 - Mathf.Exp(-gazeResponse * dt);
                gazeYaw = Mathf.Lerp(gazeYaw, Mathf.Clamp(yaw, -maxHeadYaw, maxHeadYaw), response);
                gazePitch = Mathf.Lerp(gazePitch, Mathf.Clamp(pitch, -maxHeadPitch, maxHeadPitch), response);
            }

            diggingBlend = Mathf.MoveTowards(diggingBlend, digging ? 1 : 0, dt * 8);
            diggingTime += dt;
            float cycle = diggingTime * diggingCyclesPerSecond * Mathf.PI * 2;
            spinePose.Offset(transform, Quaternion.Euler(diggingBlend * (8 + 3 * Mathf.Sin(cycle * 2)), 0, 0));
            if (useGazeRestPose)
            {
                neck.localRotation = gazeNeckRest;
            }
            neckPose.Offset(transform, Quaternion.Euler(gazePitch * 0.3f, gazeYaw * 0.3f, 0));
            headPose.Offset(transform, Quaternion.Euler(gazePitch * 0.7f, gazeYaw * 0.7f, 0));
            if (useGazeRestPose)
                head.rotation = transform.rotation * Quaternion.Euler(gazePitch, gazeYaw, 0) * gazeHeadRest;
            if (authoredAnimator && authoredAnimator.isActiveAndEnabled)
            {
                LayerDigging(leftArm, cycle);
                LayerDigging(rightArm, cycle + Mathf.PI);
            }
            else
            {
                leftArm.Pose(transform, cycle, diggingBlend, descending);
                rightArm.Pose(transform, cycle + Mathf.PI, diggingBlend, descending);
            }
        }

        /// <summary>Turns the facing pivot towards the viewer around the vertical axis. Returns the direction to the viewer.</summary>
        Vector3 TurnToViewer(Vector3 from, float dt)
        {
            if (!viewer)
                return Vector3.zero;
            Vector3 towardViewer = viewer.position - from;
            Vector3 horizontal = Vector3.ProjectOnPlane(towardViewer, Vector3.up);
            var facing = facingRoot ? facingRoot : transform;
            if (horizontal.sqrMagnitude > 0.0001f)
                facing.rotation = Quaternion.RotateTowards(
                    facing.rotation,
                    Quaternion.LookRotation(horizontal, Vector3.up),
                    bodyTurnSpeed * dt
                );
            return towardViewer;
        }

        void LayerDigging(ArmPose arm, float cycle)
        {
            if (diggingBlend <= 0)
                return;
            var upper = arm.upper.bone.localRotation;
            var lower = arm.lower.bone.localRotation;
            var hand = arm.hand.bone.localRotation;
            arm.Pose(transform, cycle, diggingBlend, descending);
            arm.upper.bone.localRotation = Quaternion.Slerp(upper, arm.upper.bone.localRotation, diggingBlend);
            arm.lower.bone.localRotation = Quaternion.Slerp(lower, arm.lower.bone.localRotation, diggingBlend);
            arm.hand.bone.localRotation = Quaternion.Slerp(hand, arm.hand.bone.localRotation, diggingBlend);
        }

        void OnDisable()
        {
            ResetMotion();
        }
    }
}
