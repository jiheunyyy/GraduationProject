using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    /// <summary>Moving test boss. Surface snapshots follow animated bones and refresh exactly at attack time.</summary>
    public sealed class BossMoleView : MonoBehaviour
    {
        sealed class Surface { public MeshCollider collider; public Mesh mesh; public BossPart part; public SkinnedMeshRenderer skin; public bool splitHead; public bool ownsMesh; }
        readonly List<Surface> surfaces = new List<Surface>();
        readonly List<Renderer> renderers = new List<Renderer>();
        MaterialPropertyBlock tint;
        MonsterCombatProfile definition;
        Vector3 home; Quaternion homeRotation;
        Transform leftArm, rightArm; Quaternion leftRest, rightRest;
        float motionTime, nextSurface;
        public Bounds Bounds { get; private set; }
        float flash;
        public void Initialize(MonsterCombatProfile configuration)
        {
            definition=configuration;
            var prefab=definition.prefab; float height=definition.height;
            tint=new MaterialPropertyBlock();
            home=transform.position; homeRotation=transform.rotation;
            var model=Instantiate(prefab,transform,false);
            foreach(var behaviour in model.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled=false;
            foreach(var animator in model.GetComponentsInChildren<Animator>()) { animator.Update(0); animator.enabled=false; }
            var motion=model.GetComponent<BurrowCharacterMotion>();
            if(definition.movement.useMoleRestPose && motion && motion.useGazeRestPose)
            {
                motion.neck.localRotation=motion.gazeNeckRest;
                motion.head.rotation=model.transform.rotation*motion.gazeHeadRest;
            }
            leftArm=string.IsNullOrEmpty(definition.movement.leftArmPath) ? null : model.transform.Find(definition.movement.leftArmPath);
            rightArm=string.IsNullOrEmpty(definition.movement.rightArmPath) ? null : model.transform.Find(definition.movement.rightArmPath);
            if(leftArm) leftRest=leftArm.localRotation;
            if(rightArm) rightRest=rightArm.localRotation;
            foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.updateWhenOffscreen=true;
            foreach(var collider in model.GetComponentsInChildren<Collider>()) collider.enabled=false;
            var rs=model.GetComponentsInChildren<Renderer>();
            foreach(var binding in definition.surfaces)
            {
                var target=string.IsNullOrEmpty(binding.rendererPath) ? model.transform : model.transform.Find(binding.rendererPath);
                var skin=target.GetComponent<SkinnedMeshRenderer>();
                Mesh mesh;
                if(skin) { mesh=new Mesh { name="Boss surface "+skin.name }; skin.BakeMesh(mesh,true); }
                else mesh=target.GetComponent<MeshFilter>().sharedMesh;
                var collider=target.gameObject.AddComponent<MeshCollider>(); collider.sharedMesh=mesh;
                surfaces.Add(new Surface { collider=collider, mesh=mesh, part=binding.part, skin=skin, splitHead=binding.splitHead, ownsMesh=skin!=null });
            }
            renderers.AddRange(rs);
            // Imported animation bounds can be much larger than the visible mesh.
            // Scale and ground the exact resting surface, not the renderer's culling bounds.
            RefreshSurfaces(true);
            model.transform.localScale*=height/Mathf.Max(.01f,Bounds.size.y);
            RefreshSurfaces(true);
            model.transform.position+=new Vector3(transform.position.x-Bounds.center.x,transform.position.y-Bounds.min.y,transform.position.z-Bounds.center.z);
            RefreshSurfaces(true);
        }
        public void Advance(float delta)
        {
            var m=definition.movement;
            if(!m.enabled) return;
            motionTime+=Mathf.Max(0,delta);
            var phase=m.translationSpeed*motionTime;
            transform.position=home+homeRotation*Vector3.Scale(m.translation,new Vector3(Mathf.Sin(phase.x),1-Mathf.Cos(phase.y),Mathf.Sin(phase.z)));
            transform.rotation=homeRotation*Quaternion.Euler(Wave(m.rotation,m.rotationSpeed));
            var arm=Wave(m.armRotation,m.armSpeed);
            if(leftArm) leftArm.localRotation=leftRest*Quaternion.Euler(arm);
            if(rightArm) rightArm.localRotation=rightRest*Quaternion.Euler(-arm);
        }
        Vector3 Wave(Vector3 amplitude,Vector3 speed) => Vector3.Scale(amplitude,new Vector3(Mathf.Sin(motionTime*speed.x),Mathf.Sin(motionTime*speed.y),Mathf.Sin(motionTime*speed.z)));

        void RefreshSurfaces(bool exact)
        {
            // Aim feedback uses a 10 Hz pose snapshot; firing always bakes the current pose.
            if(exact || Time.unscaledTime>=nextSurface)
            {
                nextSurface=Time.unscaledTime+definition.surfaceRefreshSeconds;
                foreach(var s in surfaces) { if(!s.skin) continue; s.skin.BakeMesh(s.mesh,true); s.collider.sharedMesh=null; s.collider.sharedMesh=s.mesh; }
            }
            Physics.SyncTransforms();
            if(surfaces.Count>0)
            {
                var bounds=surfaces[0].collider.bounds;
                foreach(var s in surfaces) bounds.Encapsulate(s.collider.bounds);
                Bounds=bounds;
            }
        }
        public BossPart Pick(Ray ray, out Vector3 point, bool exact=false)
        {
            RefreshSurfaces(exact);
            point=ray.GetPoint(5); float nearest=100; Surface selected=null; RaycastHit picked=default;
            foreach(var s in surfaces) if(s.collider.Raycast(ray,out var hit,nearest)) { nearest=hit.distance; selected=s; picked=hit; }
            if(selected==null) return BossPart.Miss;
            point=picked.point;
            if(!selected.splitHead) return selected.part;
            // The imported torso and head share one mesh. Split only after an exact surface hit.
            return point.y>=Bounds.min.y+Bounds.size.y*definition.headHeightFraction ? BossPart.Head : selected.part;
        }
        public void Flash() { flash=definition.hitFlashSeconds; }
        void Update()
        {
            if(flash<=0) return;
            flash-=Time.deltaTime; tint.Clear(); if(flash>0) tint.SetColor("_BaseColor",definition.hitColor);
            foreach(var r in renderers) r.SetPropertyBlock(tint);
        }
        void OnDestroy() { foreach(var s in surfaces) if(s.ownsMesh && s.mesh) Destroy(s.mesh); }
    }
}
