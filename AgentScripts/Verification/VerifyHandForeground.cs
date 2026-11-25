using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class VerifyHandForeground
{
    static List<string> checks;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks.Add(message); }
    public static async Task<object> Run()
    {
        checks = new List<string>();
        var segmenter = new HandForegroundMask();
        int w = 96, h = 96;
        var points = new[] { new Vector2(48,78),new Vector2(35,65),new Vector2(30,53),new Vector2(21,48),new Vector2(15,43),
            new Vector2(34,40),new Vector2(34,28),new Vector2(34,18),new Vector2(34,10),
            new Vector2(48,38),new Vector2(48,25),new Vector2(48,14),new Vector2(48,5),
            new Vector2(61,40),new Vector2(61,29),new Vector2(61,20),new Vector2(61,12),
            new Vector2(68,48),new Vector2(72,38),new Vector2(74,30),new Vector2(77,24) };
        var rgb = new byte[w*h*3];
        for (int i=0; i<w*h;i++) { rgb[i*3]=15; rgb[i*3+1]=150; rgb[i*3+2]=30; }
        for(int y=0;y<h;y++) for(int x=0;x<w;x++)
        {
            bool hand = x>=31 && x<=67 && y>=39 && y<=78;
            for(int f=0;f<5;f++)
            {
                int start=f==0?1:5+(f-1)*4;
                for(int k=start;k<start+3;k++)
                {
                    var a=points[k];var d=points[k+1]-a;var q=new Vector2(x,y);
                    float t=Mathf.Clamp01(Vector2.Dot(q-a,d)/d.sqrMagnitude);
                    hand |= Vector2.Distance(q,a+d*t)<=3.2f;
                }
            }
            if(hand) { int i=(y*w+x)*3; rgb[i]=185;rgb[i+1]=110;rgb[i+2]=80; }
        }
        var before=(byte[])rgb.Clone();
        for(int i=0;i<points.Length;i++) points[i]/=96;
        var mask=segmenter.Build(rgb,w,h,points);
        Check(mask[60*w+48]==255,"Palm foreground retained");
        Check(mask[15*w+41]==0,"Gap between extended fingers remains visible");
        Check(mask[2*w+2]==0,"Background outside hand envelope is never masked");
        Check(System.Linq.Enumerable.SequenceEqual(before,rgb),"Source camera RGB remains byte-for-byte unchanged");
        // The forearm: skin below the wrist is followed, a patch of the same colour that does not touch the hand is not.
        var arm=(byte[])rgb.Clone();
        void Skin(int x,int y){int i=(y*w+x)*3;arm[i]=185;arm[i+1]=110;arm[i+2]=80;}
        for(int y=79;y<h;y++)for(int x=40;x<=56;x++)Skin(x,y);
        for(int y=86;y<=92;y++)for(int x=62;x<=66;x++)Skin(x,y);
        var armMask=segmenter.Build(arm,w,h,points);
        Check(armMask[90*w+48]==255,"Forearm below the wrist is masked with the hand");
        Check(armMask[89*w+64]==0,"Hand-coloured patch beside the forearm that does not touch it stays visible");
        Check(armMask[2*w+2]==0&&armMask[15*w+41]==0,"Forearm leaves the rest of the mask as it was");
        segmenter.Forearm=false;
        Check(segmenter.Build(arm,w,h,points)[90*w+48]==0,"Forearm can be switched off");
        segmenter.Forearm=true;
        Check(Array.TrueForAll(segmenter.Build(rgb,w,h,null),v=>v==0),"Missing hand clears mask; no color history leaks");
        var invalid=(Vector2[])points.Clone();invalid[0]=new Vector2(float.NaN,0);
        Check(Array.TrueForAll(segmenter.Build(rgb,w,h,invalid),v=>v==0),"Invalid landmark cannot create full-screen occlusion");
        Check(ArHandForeground.Fresh(1,1.1,.2) && !ArHandForeground.Fresh(1,1.3,.2)
            && !ArHandForeground.Fresh(double.NegativeInfinity,1,.2) && !ArHandForeground.Fresh(2,1,.2),"Mask age rejects stale/missing/future frames");
        using(var pixels=new NativeArray<byte>(new byte[]{1,2,3,4,5,6,7,8,9,10,11,12},Allocator.Temp))
        {
            var upright=ArHandForeground.Resample(pixels,2,2,2,2,Vector2.zero,Vector2.right,Vector2.up);
            Check(upright[0]==7 && upright[3]==10 && upright[6]==1,"Viewport is resampled top-down for MediaPipe");
            var rotated=ArHandForeground.Resample(pixels,2,2,2,2,Vector2.up,Vector2.down,Vector2.right);
            Check(rotated[0]==10 && rotated[3]==4 && rotated[6]==7,"Rotated camera affine mapping preserves corner order");
        }
        Render();
        var source=AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.github.homuler.mediapipe/Tests/Resources/thumb-up.jpg");
        var colors=source.GetPixels32();
        float resize=320f/Mathf.Max(source.width,source.height);
        int iw=Mathf.RoundToInt(source.width*resize),ih=Mathf.RoundToInt(source.height*resize);var input=new byte[iw*ih*3];
        for(int y=0;y<ih;y++)for(int x=0;x<iw;x++)
        { var c=colors[(source.height-1-y*source.height/ih)*source.width+x*source.width/iw];int i=(y*iw+x)*3;input[i]=c.r;input[i+1]=c.g;input[i+2]=c.b; }
        var model=Resources.Load<TextAsset>(MediaPipeGestureDetector.ModelResource).bytes;
        var native=await Task.Run(()=>{
            using var detector=new MediaPipeGestureDetector(model);
            using var data=new NativeArray<byte>(input,Allocator.Persistent);
            var r=detector.Recognize(data,iw,ih,3,1);
            if(r.handLandmarks==null || r.handLandmarks.Count==0)throw new Exception("Native worker failed to detect test hand");
            var p=new Vector2[21];for(int i=0;i<21;i++)p[i]=new Vector2(r.handLandmarks[0].landmarks[i].x,r.handLandmarks[0].landmarks[i].y);
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var m=new HandForegroundMask().Build(input,iw,ih,p);int count=0;foreach(var v in m)if(v>0)count++;
            return new { fraction=count/(double)m.Length, milliseconds=clock.Elapsed.TotalMilliseconds, mask=m };
        });
        Check(native.fraction>.01 && native.fraction<.85,"Real MediaPipe CPU worker result produces a bounded hand mask");
        var preview=new Texture2D(iw*2,ih,TextureFormat.RGB24,false);
        try
        {
            for(int y=0;y<ih;y++)for(int x=0;x<iw;x++)
            {
                int i=y*iw+x;var color=new Color32(input[i*3],input[i*3+1],input[i*3+2],255);
                preview.SetPixel(x,ih-1-y,color);
                preview.SetPixel(x+iw,ih-1-y,native.mask[i]>0?Color.Lerp(color,Color.cyan,.6f):color);
            }
            preview.Apply();System.IO.Directory.CreateDirectory("Temp/HandForeground");
            System.IO.File.WriteAllBytes("Temp/HandForeground/native-mask.png",preview.EncodeToPNG());
        }
        finally {Object.DestroyImmediate(preview);}
        return new { passed=checks.Count,checks,native.fraction,native.milliseconds };
    }

    static void Render()
    {
        var root=new GameObject("Hand foreground render test");root.transform.position=new Vector3(1500,1500,1500);
        var rt=new RenderTexture(128,128,24);var readback=new Texture2D(128,128,TextureFormat.RGB24,false);
        var mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var previous=RenderTexture.active;
        try
        {
            var camera=root.AddComponent<Camera>();camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.black;camera.nearClipPlane=.1f;camera.farClipPlane=10;camera.targetTexture=rt;
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);quad.transform.SetParent(root.transform,false);
            quad.transform.localPosition=new Vector3(0,0,2);quad.transform.localScale=Vector3.one*5;
            mat.SetColor("_BaseColor",Color.red);quad.GetComponent<Renderer>().sharedMaterial=mat;
            var mask=new GameObject("Hand mask test").AddComponent<HandForegroundView>();mask.Initialize(camera);
            byte[] pixels=new byte[128*128];for(int y=0;y<64;y++)for(int x=0;x<64;x++)pixels[y*128+x]=255;
            Read();Check(readback.GetPixel(24,104).r>.8f,"Baseline opaque AR object is visible");
            mask.Show(pixels,128,128);Read();
            Check(readback.GetPixel(24,104).r<.05f,"Hand mask reveals background in top-left (correct Y orientation)");
            Check(readback.GetPixel(104,104).r>.8f && readback.GetPixel(24,24).r>.8f,"AR model remains visible outside hand pixels");
            mat.SetFloat("_Surface",1);mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite",0);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.renderQueue=3000;
            Read();Check(readback.GetPixel(24,104).r<.05f && readback.GetPixel(104,104).r>.8f,"Transparent AR objects also stay behind the hand");
            mask.Hide();Read();Check(readback.GetPixel(24,104).r>.8f,"Clearing hand mask restores model visibility");
            void Read(){camera.Render();RenderTexture.active=rt;readback.ReadPixels(new Rect(0,0,128,128),0,0);readback.Apply();RenderTexture.active=previous;}
        }
        finally { RenderTexture.active=previous;Object.DestroyImmediate(root);Object.DestroyImmediate(mat);Object.DestroyImmediate(readback);rt.Release();Object.DestroyImmediate(rt); }
    }
}
