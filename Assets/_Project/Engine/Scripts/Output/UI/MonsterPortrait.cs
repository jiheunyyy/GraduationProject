using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// The game's animated mole model rendered off-screen into a transparent texture for the UI
    /// (opening, preparation and the play status bar). Only renders while some UI drew it recently.
    /// </summary>
    public enum PortraitMood
    {
        None,
        Caught,
        Escaped,
    }

    public sealed class MonsterPortrait : MonoBehaviour
    {
        /// <summary>Render layer of the portrait model; the field light (FieldLighting) excludes it.</summary>
        public const int Layer = 29;
        const int Size = 384;
        public RenderTexture Texture { get; private set; }

        /// <summary>Startled: in the play HUD the mole freezes (no flapping, no breathing).</summary>
        public bool Startled { get; set; }

        /// <summary>Play HUD: upright pose held, body steady and centred in the picture.</summary>
        public bool Calm { get; set; }

        /// <summary>Play HUD: the mole is travelling underground, so its arms flap (digging).</summary>
        public bool Moving { get; set; }
        public bool Still { get; set; }

        /// <summary>Result screen: caught mole sways dizzily; escaped mole hops and waves. Lasts while UI keeps setting it.</summary>
        public void SetMood(PortraitMood value)
        {
            mood = value;
            moodFrame = Time.frameCount;
        }

        PortraitMood mood;
        int moodFrame = -1000;
        bool moodActive;
        bool calmApplied;
        float uprightTime = -1;
        Animator animator;
        internal Camera portraitCamera;
        Transform root;
        internal Transform model;
        BurrowCharacterMotion motion;
        int lastUsedFrame = -1000;
        const int PortraitFrameStep = 3;

        MonsterPortraitSettings framing;
        Transform faceAnchor;
        Vector3 originalScale;
        public float DisplaySpread => framing != null && framing.customFraming ? 1 : Spread;

        /// <param name="hud">
        /// The hunt's own portrait (HuntSession.Portrait): its model stands far under the field and brings the
        /// portrait layer's light. Any other (a row of a product's codex) stands where its object is and is lit by
        /// that light.
        /// </param>
        public void Initialize(GameObject prefab, MonsterPortraitSettings configuration = null, bool hud = true)
        {
            if (root)
            {
                root.gameObject.SetActive(false);
                Destroy(root.gameObject);
            }
            if (Texture)
            {
                Texture.Release();
                Destroy(Texture);
            }
            calmApplied = false;
            uprightTime = -1;
            mood = PortraitMood.None;
            moodFrame = -1000;
            MaxReach = 0;
            framing = configuration == null ? new MonsterPortraitSettings() : configuration.Copy();
            framing.Validate(prefab);
            if (!prefab)
                return;
            root = new GameObject("UI mole portrait").transform;
            root.SetParent(transform, false);
            root.position = hud ? new Vector3(0, -500, 0) : transform.position;
            model = Instantiate(prefab, root, false).transform;
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            originalScale = model.localScale;
            faceAnchor = string.IsNullOrEmpty(framing.anchorPath) ? model : model.Find(framing.anchorPath);
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = Layer;
            motion = model.GetComponent<BurrowCharacterMotion>();
            animator = model.GetComponentInChildren<Animator>();
            // Fixed framing: the whole animation (waving arms, startled shake) fits inside, so the size never changes.
            foreach (var skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                skinned.updateWhenOffscreen = true;
            var bounds = Bounds();
            frameCentre = bounds.center;
            BodyHalf = Mathf.Max(bounds.extents.x, bounds.extents.y);

            // No MSAA and a reduced refresh (below): the portrait is a small HUD element, and this second camera ran
            // every frame at 4× MSAA for the whole round (heat review 2026-10-31).
            Texture = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32)
            {
                name = "UI mole portrait",
                antiAliasing = 1,
            };
            portraitCamera = new GameObject("UI mole camera").AddComponent<Camera>();
            portraitCamera.transform.SetParent(root, false);
            // Straight in front (the model faces +Z); orthographic so the fit is exact.
            portraitCamera.orthographic = true;
            portraitCamera.transform.rotation = Quaternion.LookRotation(Vector3.back);
            portraitCamera.nearClipPlane = .01f;
            portraitCamera.farClipPlane = 50;
            portraitCamera.cullingMask = 1 << Layer;
            portraitCamera.clearFlags = CameraClearFlags.SolidColor;
            portraitCamera.backgroundColor = Color.clear;
            portraitCamera.targetTexture = Texture;
            portraitCamera.depth = -50;
            portraitCamera.allowHDR = false;
            Fit();
            // Codex previews reuse the hunt portrait's light. Directional lights affect
            // every portrait on this layer, so adding one per row would multiply their brightness.
            if (hud)
            {
                var light = new GameObject("UI mole light").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.rotation = Quaternion.Euler(35, 200, 0);
                light.type = LightType.Directional;
                light.intensity = 1.2f;
                light.cullingMask = 1 << Layer;
            }
            if (motion)
                motion.SetState(null, Surfaced);
        }

        // Same pose value the board uses for a mole standing out of its hole (arms out, not tucked in).
        const float Surfaced = .5f,
            Digging = .12f;

        /// <summary>The picture covers this many body half-sizes; UI draws it enlarged by the same factor so the body fills its slot.</summary>
        public const float Spread = 1.85f; // measured: arms and shake reach 1.76 body half-sizes

        /// <summary>Half-size of the body at rest (bind pose); MaxReach is the furthest any part has reached (diagnostics).</summary>
        public float BodyHalf { get; private set; }
        public float MaxReach { get; private set; }
        Vector3 frameCentre,
            calmCentre;

        Bounds Bounds()
        {
            bool any = false;
            var b = new Bounds(model.position, Vector3.zero);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (!any)
                {
                    b = r.bounds;
                    any = true;
                }
                else
                    b.Encapsulate(r.bounds);
            }
            return b;
        }

        void Fit()
        {
            if (framing.customFraming)
            {
                var faceCentre = faceAnchor.TransformPoint(framing.localOffset);
                var rotation = Quaternion.Euler(framing.cameraEuler);
                portraitCamera.orthographicSize = framing.halfHeight;
                portraitCamera.transform.SetPositionAndRotation(
                    faceCentre - rotation * Vector3.forward * framing.distance,
                    rotation
                );
                portraitCamera.farClipPlane = Mathf.Max(50, framing.distance + BodyHalf * 4);
                return;
            }
            portraitCamera.orthographicSize = BodyHalf * Spread;
            // Preparation can switch from the animated pose after the first bounds sample.
            // Re-centre the current pose while retaining a fixed size, including after breathing/rig updates.
            // Not while a result mood moves the body: the hop must show against a fixed frame.
            if (Calm && calmApplied && !moodActive)
                calmCentre = Bounds().center;
            // Calm: centred on the held upright pose so the body sits in the middle of its slot.
            var centre = Calm && calmApplied ? calmCentre : frameCentre;
            portraitCamera.transform.position = centre + Vector3.forward * BodyHalf * 10;
        }

        void Measure()
        {
            var b = Bounds();
            var c = Calm && calmApplied ? calmCentre : frameCentre;
            MaxReach = Mathf.Max(
                MaxReach,
                Mathf.Abs(b.max.x - c.x),
                Mathf.Abs(b.min.x - c.x),
                Mathf.Abs(b.max.y - c.y),
                Mathf.Abs(b.min.y - c.y)
            );
        }

        /// <summary>Called by UI code each time the portrait is drawn; keeps the camera rendering.</summary>
        public Texture Use()
        {
            lastUsedFrame = Time.frameCount;
            return Texture;
        }

        internal void LateUpdate()
        {
            if (!portraitCamera)
                return;
            bool used = Time.frameCount - lastUsedFrame < 30;
            // Renders every third frame (10 Hz at 30 fps): enough for a face that only flaps its arms.
            bool render = used && Time.frameCount % PortraitFrameStep == 0;
            if (portraitCamera.enabled != render)
                portraitCamera.enabled = render;
            if (!used)
                return;
            var current = Time.frameCount - moodFrame < 3 ? mood : PortraitMood.None;
            moodActive = current != PortraitMood.None;
            // Result moods use the free animation (arms moving as on the opening screen), not the held play pose.
            bool calm = Calm && !moodActive;
            // Play HUD: arms flap (the board's digging cycle) only while travelling; startled freezes everything.
            bool frozen = calm && (Startled || Still),
                flap = calm && Moving && !Startled && !Still;
            if (motion)
            {
                if (Still && motion.enabled)
                {
                    motion.ResetMotion();
                    motion.enabled = false;
                }
                else if (!Still && !motion.enabled)
                    motion.enabled = true;
                motion.SetState(null, flap ? Digging : Surfaced);
            }
            if (animator)
            {
                if (calm && !calmApplied)
                    HoldUprightPose();
                else if (!calm && calmApplied)
                    calmApplied = false;
                // Caught: slow, groggy arms; escaped: lively arms; otherwise the normal speed.
                if (!calm)
                    animator.speed =
                        current == PortraitMood.Caught ? .35f
                        : current == PortraitMood.Escaped ? 1.6f
                        : 1;
            }
            float time = Time.unscaledTime;
            model.localScale = Vector3.Scale(
                originalScale,
                calm && !frozen ? new Vector3(1, 1 + .008f * Mathf.Sin(time * 2.4f), 1) : Vector3.one
            );
            model.localRotation =
                calm && !frozen
                    ? Quaternion.Euler(0, 1.5f * Mathf.Sin(time * 1.3f), .7f * Mathf.Sin(time * 1.7f))
                    : Quaternion.identity;
            model.localPosition = Vector3.zero;
            // Small amplitudes: with the arms' own reach (1.76 body half-sizes) everything stays inside the 1.85 framing.
            if (current == PortraitMood.Caught)
                model.localRotation = Quaternion.Euler(0, 0, 6 * Mathf.Sin(time * 2.2f)); // dizzy sway
            else if (current == PortraitMood.Escaped)
                model.localPosition = Vector3.up * (BodyHalf * .04f * Mathf.Sin(time * 6)); // little hops
            Fit();
            Measure();
        }

        // Samples the clip once and freezes it where the spine leans least.
        void HoldUprightPose()
        {
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (uprightTime < 0)
            {
                float best = float.PositiveInfinity;
                uprightTime = 0;
                for (int i = 0; i < 24; i++)
                {
                    float t = i / 24f;
                    animator.Play(state.fullPathHash, 0, t);
                    animator.Update(0);
                    // Lean of the spine-to-head line (0 when the rig has no such bones).
                    float lean =
                        motion && motion.spine && motion.head
                            ? Vector3.Angle(motion.head.position - motion.spine.position, Vector3.up)
                            : 0;
                    if (lean < best)
                    {
                        best = lean;
                        uprightTime = t;
                    }
                }
            }
            animator.Play(state.fullPathHash, 0, uprightTime);
            animator.Update(0);
            animator.speed = 0;
            calmApplied = true;
            calmCentre = Bounds().center;
        }

        void OnDestroy()
        {
            if (Texture)
            {
                Texture.Release();
                Destroy(Texture);
            }
        }
    }
}
