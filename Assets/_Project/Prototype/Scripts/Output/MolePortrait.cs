using MoleHunt.TrackA;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// The game's animated mole model rendered off-screen into a transparent texture for the UI
    /// (opening, preparation and the play status bar). Only renders while some UI drew it recently.
    /// </summary>
    public sealed class MolePortrait : MonoBehaviour
    {
        const int Layer = 29, Size = 384;
        public static MolePortrait Instance { get; private set; }
        public RenderTexture Texture { get; private set; }
        /// <summary>Startled: in the play HUD the mole freezes (no flapping, no breathing).</summary>
        public bool Startled { get; set; }
        /// <summary>Play HUD: upright pose held, body steady and centred in the picture.</summary>
        public bool Calm { get; set; }
        /// <summary>Play HUD: the mole is travelling underground, so its arms flap (digging).</summary>
        public bool Moving { get; set; }
        public bool Still { get; set; }
        bool calmApplied; float uprightTime = -1;
        Animator animator;
        Camera portraitCamera;
        Transform root, model;
        BurrowCharacterMotion motion;
        int lastUsedFrame = -1000;

        public void Initialize(GameObject prefab)
        {
            Instance = this;
            if (!prefab) return;
            root = new GameObject("UI mole portrait").transform;
            root.SetParent(transform, false);
            root.position = new Vector3(0, -500, 0);
            model = Instantiate(prefab, root, false).transform;
            model.localPosition = Vector3.zero; model.localRotation = Quaternion.identity;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            motion = model.GetComponent<BurrowCharacterMotion>();
            animator = model.GetComponentInChildren<Animator>();
            // Fixed framing: the whole animation (waving arms, startled shake) fits inside, so the size never changes.
            foreach (var skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>()) skinned.updateWhenOffscreen = true;
            var bounds = Bounds();
            frameCentre = bounds.center; BodyHalf = Mathf.Max(bounds.extents.x, bounds.extents.y);

            Texture = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { name = "UI mole portrait", antiAliasing = 4 };
            portraitCamera = new GameObject("UI mole camera").AddComponent<Camera>();
            portraitCamera.transform.SetParent(root, false);
            // Straight in front (the model faces +Z); orthographic so the fit is exact.
            portraitCamera.orthographic = true;
            portraitCamera.transform.rotation = Quaternion.LookRotation(Vector3.back);
            portraitCamera.nearClipPlane = .01f; portraitCamera.farClipPlane = 50;
            portraitCamera.cullingMask = 1 << Layer;
            portraitCamera.clearFlags = CameraClearFlags.SolidColor; portraitCamera.backgroundColor = new Color(0, 0, 0, 0);
            portraitCamera.targetTexture = Texture; portraitCamera.depth = -50; portraitCamera.allowHDR = false;
            Fit();
            var light = new GameObject("UI mole light").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.rotation = Quaternion.Euler(35, 200, 0);
            light.type = LightType.Directional; light.intensity = 1.2f; light.cullingMask = 1 << Layer;
            if (motion) motion.SetState(null, Surfaced);
        }
        // Same pose value the board uses for a mole standing out of its hole (arms out, not tucked in).
        const float Surfaced = .5f, Digging = .12f;
        /// <summary>The picture covers this many body half-sizes; UI draws it enlarged by the same factor so the body fills its slot.</summary>
        public const float Spread = 1.85f; // measured: arms and shake reach 1.76 body half-sizes
        /// <summary>Half-size of the body at rest (bind pose); MaxReach is the furthest any part has reached (diagnostics).</summary>
        public float BodyHalf { get; private set; }
        public float MaxReach { get; private set; }
        Vector3 frameCentre, calmCentre;
        Bounds Bounds()
        {
            bool any = false; var b = new Bounds(model.position, Vector3.zero);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            return b;
        }
        void Fit()
        {
            portraitCamera.orthographicSize = BodyHalf * Spread;
            // Preparation can switch from the animated pose after the first bounds sample.
            // Re-centre the current pose while retaining a fixed size, including after breathing/rig updates.
            if (Calm && calmApplied) calmCentre = Bounds().center;
            // Calm: centred on the held upright pose so the body sits in the middle of its slot.
            var centre = Calm && calmApplied ? calmCentre : frameCentre;
            portraitCamera.transform.position = centre + Vector3.forward * BodyHalf * 10;
        }
        void Measure()
        {
            var b = Bounds();
            var c = Calm && calmApplied ? calmCentre : frameCentre;
            MaxReach = Mathf.Max(MaxReach, Mathf.Abs(b.max.x - c.x), Mathf.Abs(b.min.x - c.x),
                Mathf.Abs(b.max.y - c.y), Mathf.Abs(b.min.y - c.y));
        }

        /// <summary>Called by UI code each time the portrait is drawn; keeps the camera rendering.</summary>
        public Texture Use() { lastUsedFrame = Time.frameCount; return Texture; }

        void LateUpdate()
        {
            if (!portraitCamera) return;
            bool used = Time.frameCount - lastUsedFrame < 30;
            if (portraitCamera.enabled != used) portraitCamera.enabled = used;
            if (!used) return;
            // Play HUD: arms flap (the board's digging cycle) only while travelling; startled freezes everything.
            bool frozen = Calm && (Startled || Still), flap = Calm && Moving && !Startled && !Still;
            if (motion)
            {
                if (Still && motion.enabled) { motion.ResetMotion(); motion.enabled = false; }
                else if (!Still && !motion.enabled) motion.enabled = true;
                motion.SetState(null, flap ? Digging : Surfaced);
            }
            if (animator)
            {
                if (Calm && !calmApplied) HoldUprightPose();
                else if (!Calm && calmApplied) { animator.speed = 1; calmApplied = false; }
            }
            model.localScale = Calm && !frozen ? new Vector3(1, 1 + .008f * Mathf.Sin(Time.unscaledTime * 2.4f), 1) : Vector3.one;
            model.localRotation = Calm && !frozen ? Quaternion.Euler(0, 1.5f * Mathf.Sin(Time.unscaledTime * 1.3f), .7f * Mathf.Sin(Time.unscaledTime * 1.7f)) : Quaternion.identity;
            Fit();
            Measure();
        }

        // Samples the clip once and freezes it where the spine leans least.
        void HoldUprightPose()
        {
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (uprightTime < 0)
            {
                float best = float.PositiveInfinity; uprightTime = 0;
                for (int i = 0; i < 24; i++)
                {
                    float t = i / 24f;
                    animator.Play(state.fullPathHash, 0, t); animator.Update(0);
                    // Lean of the spine-to-head line (0 when the rig has no such bones).
                    float lean = motion && motion.spine && motion.head ? Vector3.Angle(motion.head.position - motion.spine.position, Vector3.up) : 0;
                    if (lean < best) { best = lean; uprightTime = t; }
                }
            }
            animator.Play(state.fullPathHash, 0, uprightTime); animator.Update(0);
            animator.speed = 0; calmApplied = true;
            calmCentre = Bounds().center;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Texture) { Texture.Release(); Destroy(Texture); }
        }
    }
}
