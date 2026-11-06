using System;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    [Serializable] public sealed class SpellPresentation
    {
        public Color color=new Color(.3f,.8f,1);
        [Min(0)] public float startWidth=.025f, endWidth=.05f;
        [Min(0)] public float seconds=.25f;
        public Vector3 cameraOffset=new Vector3(.1f,-.12f,.2f);
        public AudioClip castSound;
        [Range(0,1)] public float volume=1;
        public SpellPresentation Copy() => (SpellPresentation)MemberwiseClone();
    }
}
