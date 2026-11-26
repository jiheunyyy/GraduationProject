using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// What a cast spell looks and sounds like. A spell with a flipbook plays it once over the target, on a quad
    /// that faces the camera (the fight is seen from the front, so effects have no direction of travel). A spell
    /// without one draws the plain ray from the hand to the hit point.
    /// </summary>
    public sealed class SpellEffects : System.IDisposable
    {
        readonly GameObject owner;
        AudioSource castAudio;
        LineRenderer beam;
        Material beamMaterial;
        float beamTime;

        // Flipbook: one quad, reused. The sheet's frames run left to right, top to bottom.
        static Mesh quad;
        Transform flip;
        Material flipMaterial,
            flipSource;
        SpellPresentation playing;
        float flipTime,
            flipDepth;
        Vector3 flipAnchor;
        Vector2 flipSize;

        public SpellEffects(GameObject owner)
        {
            this.owner = owner;
        }

        /// <summary>Frame of the flipbook on screen now, or -1 when none is playing.</summary>
        public int EffectFrame =>
            playing == null
                ? -1
                : Mathf.Min(playing.effectFrames - 1, (int)(flipTime / playing.effectSeconds * playing.effectFrames));

        public void Tick(float deltaTime, Transform camera = null)
        {
            if (beam && (beamTime -= deltaTime) <= 0)
                beam.enabled = false;
            if (playing == null)
                return;
            flipTime += deltaTime;
            if (flipTime >= playing.effectSeconds || !flip)
            {
                StopFlipbook();
                return;
            }
            Place(camera);
        }

        void StopFlipbook()
        {
            playing = null;
            if (flip)
                flip.gameObject.SetActive(false);
        }

        public void Clear()
        {
            if (castAudio)
                castAudio.Stop();
            if (beam)
                Object.Destroy(beam.gameObject);
            if (beamMaterial)
                Object.Destroy(beamMaterial);
            beam = null;
            beamMaterial = null;
            beamTime = 0;
            playing = null;
            if (flip)
                Object.Destroy(flip.gameObject);
            if (flipMaterial)
                Object.Destroy(flipMaterial);
            flip = null;
            flipMaterial = null;
            flipSource = null;
        }

        public void Dispose()
        {
            Clear();
            if (castAudio)
                Object.Destroy(castAudio);
            castAudio = null;
        }

        public void Show(
            Vector3 start,
            Vector3 end,
            SpellPresentation presentation,
            Bounds target = default,
            Transform camera = null
        )
        {
            if (presentation.castSound)
            {
                if (!castAudio)
                {
                    castAudio = owner.AddComponent<AudioSource>();
                    castAudio.playOnAwake = false;
                }
                castAudio.PlayOneShot(presentation.castSound, presentation.volume);
            }
            if (presentation.HasEffect && camera)
            {
                if (beam)
                    beam.enabled = false;
                ShowFlipbook(presentation, target, camera);
                return;
            }
            StopFlipbook();
            if (!beam)
            {
                beam = new GameObject("Test spell ray").AddComponent<LineRenderer>();
                beam.positionCount = 2;
                beamMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                beam.sharedMaterial = beamMaterial;
                beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            beamMaterial.SetColor("_BaseColor", presentation.color);
            beam.startWidth = presentation.startWidth;
            beam.endWidth = presentation.endWidth;
            beam.SetPosition(0, start);
            beam.SetPosition(1, end);
            beam.enabled = true;
            beamTime = presentation.seconds;
        }

        void ShowFlipbook(SpellPresentation presentation, Bounds target, Transform camera)
        {
            if (!flip)
            {
                if (!quad)
                {
                    quad = new Mesh { name = "Spell flipbook quad", hideFlags = HideFlags.HideAndDontSave };
                    quad.vertices = new[]
                    {
                        new Vector3(-.5f, -.5f),
                        new Vector3(.5f, -.5f),
                        new Vector3(-.5f, .5f),
                        new Vector3(.5f, .5f),
                    };
                    quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
                    quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                    quad.bounds = new Bounds(Vector3.zero, Vector3.one);
                }
                var go = new GameObject("Spell flipbook");
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                flip = go.transform;
            }
            if (flipSource != presentation.effectMaterial)
            {
                if (flipMaterial)
                    Object.Destroy(flipMaterial);
                flipSource = presentation.effectMaterial;
                flipMaterial = new Material(flipSource);
                flip.GetComponent<MeshRenderer>().sharedMaterial = flipMaterial;
            }
            flipMaterial.mainTexture = presentation.effectSheet;
            playing = presentation;
            flipTime = 0;
            // One frame is effectSize target-heights tall; its width follows the frame's own shape.
            float frameWidth = presentation.effectSheet.width / (float)presentation.effectColumns,
                frameHeight = presentation.effectSheet.height / (float)presentation.effectRows;
            float height = Mathf.Max(.01f, target.size.y) * presentation.effectSize;
            flipSize = new Vector2(height * frameWidth / frameHeight, height);
            flipAnchor = presentation.effectOnGround
                ? new Vector3(target.center.x, target.min.y, target.center.z)
                : target.center;
            // In front of the target, so the model does not cut through the picture.
            flipDepth = target.extents.magnitude;
            flip.gameObject.SetActive(true);
            Place(camera);
        }

        void Place(Transform camera)
        {
            int frame = EffectFrame,
                column = frame % playing.effectColumns,
                row = frame / playing.effectColumns;
            var scale = new Vector2(1f / playing.effectColumns, 1f / playing.effectRows);
            flipMaterial.mainTextureScale = scale;
            flipMaterial.mainTextureOffset = new Vector2(column * scale.x, 1 - (row + 1) * scale.y);
            if (!camera)
                return;
            // The picture is laid out at the target's own distance and then brought towards the camera along the
            // line of sight, shrunk by the same ratio: it covers the target exactly as planned and is never cut by it.
            var planned =
                flipAnchor
                + camera.right * ((.5f - playing.effectPivot.x) * flipSize.x)
                + camera.up * ((.5f - playing.effectPivot.y) * flipSize.y);
            float distance = Vector3.Dot(planned - camera.position, camera.forward);
            float near = distance > flipDepth * 1.5f ? (distance - flipDepth) / distance : 1;
            flip.rotation = camera.rotation;
            flip.localScale = new Vector3(flipSize.x * near, flipSize.y * near, 1);
            flip.position = camera.position + (planned - camera.position) * near;
        }
    }
}
