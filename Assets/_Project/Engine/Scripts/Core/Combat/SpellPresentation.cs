using System;
using UnityEngine;

namespace ArHunt.Core
{
    [Serializable]
    public sealed class SpellPresentation
    {
        public Color color = new Color(.3f, .8f, 1);

        [Min(0)]
        public float startWidth = .025f,
            endWidth = .05f;

        [Min(0)]
        public float seconds = .25f;
        public Vector3 cameraOffset = new Vector3(.1f, -.12f, .2f);
        public AudioClip castSound;

        [Range(0, 1)]
        public float volume = 1;

        [Header("Flipbook played once over the target (without a sheet the ray is drawn)")]
        public Texture2D effectSheet;

        [Tooltip("Unlit transparent material the flipbook is drawn with; the sheet is set on a copy.")]
        public Material effectMaterial;

        [Min(1)]
        public int effectColumns = 1,
            effectRows = 1,
            effectFrames = 1;

        [Min(.05f)]
        public float effectSeconds = .8f;

        [Tooltip("Height of one frame in multiples of the target's height.")]
        [Min(.05f)]
        public float effectSize = 1.5f;

        [Tooltip("Where the anchor sits in the frame, from its bottom-left (0..1).")]
        public Vector2 effectPivot = new Vector2(.5f, .5f);

        [Tooltip("Anchored at the target's feet (strikes, spikes, pillars) instead of its middle.")]
        public bool effectOnGround;
        public bool HasEffect => effectSheet && effectMaterial;

        public SpellPresentation Copy() => (SpellPresentation)MemberwiseClone();
    }
}
