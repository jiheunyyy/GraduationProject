using UnityEngine;

namespace ArHunt
{
    /// <summary>Model animation owns posing only; combat surfaces and damage stay in the view/core.</summary>
    public abstract class MonsterModelMotion
    {
        public abstract void Advance(float delta);

        public static MonsterModelMotion Create(Transform root, GameObject model, MonsterMotion settings)
        {
            if (settings.animation == MonsterModelAnimation.PrefabAnimator)
                return new PrefabAnimation(model, settings);
            foreach (var animator in model.GetComponentsInChildren<Animator>(true))
            {
                if (animator.enabled && animator.gameObject.activeInHierarchy)
                    animator.Update(0);
                animator.enabled = false;
            }
            if (settings.animation == MonsterModelAnimation.MolePrototype)
                PrepareMole(model, settings.useMoleRestPose);
            return new ProceduralMotion(root, model, settings);
        }

        static void PrepareMole(GameObject model, bool restPose)
        {
            // Only this adapter knows the hunt model. Other prefab behaviours remain enabled.
            foreach (var pose in model.GetComponentsInChildren<BurrowCharacterMotion>(true))
            {
                pose.enabled = false;
                if (!restPose || !pose.useGazeRestPose)
                    continue;
                if (pose.neck)
                    pose.neck.localRotation = pose.gazeNeckRest;
                if (pose.head)
                    pose.head.rotation = pose.transform.rotation * pose.gazeHeadRest;
            }
        }

        sealed class ProceduralMotion : MonsterModelMotion
        {
            readonly Transform root,
                leftArm,
                rightArm;
            readonly Vector3 home;
            readonly Quaternion homeRotation,
                leftRest,
                rightRest;
            readonly MonsterMotion settings;
            float time;

            public ProceduralMotion(Transform root, GameObject model, MonsterMotion settings)
            {
                this.root = root;
                this.settings = settings;
                // Local to the parent (the battle root): an anchored root may move under the boss without fighting the motion.
                home = root.localPosition;
                homeRotation = root.localRotation;
                leftArm = string.IsNullOrEmpty(settings.leftArmPath)
                    ? null
                    : model.transform.Find(settings.leftArmPath);
                rightArm = string.IsNullOrEmpty(settings.rightArmPath)
                    ? null
                    : model.transform.Find(settings.rightArmPath);
                if (leftArm)
                    leftRest = leftArm.localRotation;
                if (rightArm)
                    rightRest = rightArm.localRotation;
            }

            public override void Advance(float delta)
            {
                if (!settings.enabled)
                    return;
                time += Mathf.Max(0, delta);
                var phase = settings.translationSpeed * time;
                root.localPosition =
                    home
                    + homeRotation
                        * Vector3.Scale(
                            settings.translation,
                            new Vector3(Mathf.Sin(phase.x), 1 - Mathf.Cos(phase.y), Mathf.Sin(phase.z))
                        );
                root.localRotation = homeRotation * Quaternion.Euler(Wave(settings.rotation, settings.rotationSpeed));
                var arm = Wave(settings.armRotation, settings.armSpeed);
                if (leftArm)
                    leftArm.localRotation = leftRest * Quaternion.Euler(arm);
                if (rightArm)
                    rightArm.localRotation = rightRest * Quaternion.Euler(-arm);
            }

            Vector3 Wave(Vector3 amplitude, Vector3 speed) =>
                Vector3.Scale(
                    amplitude,
                    new Vector3(Mathf.Sin(time * speed.x), Mathf.Sin(time * speed.y), Mathf.Sin(time * speed.z))
                );
        }

        sealed class PrefabAnimation : MonsterModelMotion
        {
            readonly Animator[] animators;
            readonly MonsterMotion settings;

            // The pinned bone (the hips): where it stands relative to the model while waiting, and how far the model
            // is currently shifted to keep it there. Measured in the model's parent, whose up is the battle's up.
            readonly Transform model,
                pin;
            Vector3 pinRest,
                shift;
            bool pinMeasured;

            public PrefabAnimation(GameObject model, MonsterMotion settings)
            {
                this.settings = settings;
                this.model = model.transform;
                pin = string.IsNullOrEmpty(settings.pinPath) ? null : model.transform.Find(settings.pinPath);
                // Tick explicitly so tracking loss, captured encounters and battle pauses freeze animation too.
                animators = System.Array.FindAll(model.GetComponentsInChildren<Animator>(true), a => a.enabled);
                foreach (var animator in animators)
                {
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Update(0);
                    animator.enabled = false;
                }
            }

            Vector3 PinOffset => model.parent.InverseTransformPoint(pin.position) - model.localPosition;

            public override void Advance(float delta)
            {
                if (!settings.enabled || delta <= 0)
                    return;
                // Before the first step the model still stands in its waiting pose, already scaled and placed by the view.
                if (pin && !pinMeasured)
                {
                    pinRest = PinOffset;
                    pinMeasured = true;
                }
                foreach (var animator in animators)
                    if (animator && animator.gameObject.activeInHierarchy)
                        animator.Update(delta);
                if (!pin)
                    return;
                // A clip may walk, lunge or leap: the model is moved back by as much, so the body stays where it
                // stands. Sideways and forward travel is taken out whole; upward, anything past the allowed rise.
                var travel = PinOffset - pinRest;
                var wanted = new Vector3(
                    -travel.x,
                    -Mathf.Max(0, travel.y - Mathf.Max(0, settings.pinRise)),
                    -travel.z
                );
                model.localPosition += wanted - shift;
                shift = wanted;
            }
        }
    }
}
