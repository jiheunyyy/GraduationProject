using UnityEngine;
using MoleHunt.Prototype.Core;
namespace MoleHunt.Prototype
{
    public sealed class SpellEffects : System.IDisposable
    {
        readonly GameObject owner;
        AudioSource castAudio;
        LineRenderer beam;
        Material beamMaterial;
        float beamTime;
        public SpellEffects(GameObject owner) { this.owner = owner; }
        public void Tick(float deltaTime) { if (beam && (beamTime -= deltaTime) <= 0) beam.enabled = false; }
        public void Clear()
        {
            if (castAudio) castAudio.Stop();
            if (beam) Object.Destroy(beam.gameObject);
            if (beamMaterial) Object.Destroy(beamMaterial);
            beam = null; beamMaterial = null; beamTime = 0;
        }
        public void Dispose() { Clear(); if (castAudio) Object.Destroy(castAudio); castAudio = null; }
        public void Show(Vector3 start,Vector3 end,SpellPresentation presentation)
        {
            if(!beam)
            {
                beam=new GameObject("Test spell ray").AddComponent<LineRenderer>(); beam.positionCount=2;
                beamMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                beam.sharedMaterial=beamMaterial;
                beam.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            beamMaterial.SetColor("_BaseColor",presentation.color);
            beam.startWidth=presentation.startWidth; beam.endWidth=presentation.endWidth;
            if(presentation.castSound)
            {
                if(!castAudio) { castAudio=owner.AddComponent<AudioSource>(); castAudio.playOnAwake=false; }
                castAudio.PlayOneShot(presentation.castSound,presentation.volume);
            }
            beam.SetPosition(0,start); beam.SetPosition(1,end); beam.enabled=true; beamTime=presentation.seconds;
        }
    }
}
