using System;
using System.Collections.Generic;
using UnityEngine;
using static InkGesture;

/// Swap only the visual material while the elder sheds ink. The original rig, hit targets,
/// animation, brush constraints and colliders continue to move. Also used by the last stand.
public sealed class InkSlip : IDisposable
{
    sealed class Skin
    {
        public Renderer surface;
        public Material[] original,dye;
    }
    readonly List<Skin> skins=new();
    readonly Transform actor;
    bool masking;
    static readonly int Anchor=Shader.PropertyToID("_Anchor"),Slip=Shader.PropertyToID("_Slip"),Change=Shader.PropertyToID("_Change");
    public InkSlip(CalligraphyBrushPresentation pose)
    {
        actor=pose.transform;
        var shader=Resources.Load<Shader>("FinalChapter/Ink/ShedSkin");
        foreach(var r in actor.GetComponentsInChildren<Renderer>(true))
        {
            if(!(r is SkinnedMeshRenderer||r is MeshRenderer))continue;
            if(!r.transform.IsChildOf(pose.animator.transform)&&!r.transform.IsChildOf(pose.brushPivot))continue;
            var original=r.sharedMaterials;
            var list=new Material[original.Length];
            for(int i=0;i<list.Length;i++)
            {
                var part=new Material(shader){name="雲煙折身 • "+i};
                if(original[i])
                {
                    var src=original[i];
                    if(src.HasProperty("_BaseMap"))
                    {
                        part.SetTexture("_BaseMap",src.GetTexture("_BaseMap"));
                        part.SetTextureOffset("_BaseMap",src.GetTextureOffset("_BaseMap"));
                        part.SetTextureScale("_BaseMap",src.GetTextureScale("_BaseMap"));
                    }
                    if(src.HasProperty("_BaseColor"))part.SetColor("_BaseColor",src.GetColor("_BaseColor"));
                }
                list[i]=part;
            }
            skins.Add(new Skin{surface=r,original=original,dye=list});
        }
    }
    public void Restore()
    {
        if(!masking)return;
        masking=false;
        foreach(var s in skins)if(s.surface)s.surface.sharedMaterials=s.original;
    }
    public void Paint(InkStripBatch batch,Vector3 from,Vector3 to,float t,float change)
    {
        if(change<.005f){Restore();return;}
        var centre=actor.position+Vector3.up*1.217f;
        Vector3 delta=to-from;
        Vector3 forward=delta.normalized;
        var side=Vector3.Cross(Vector3.up,forward);
        foreach(var skin in skins)
        {
            if(!skin.surface)continue;
            if(!masking)skin.surface.sharedMaterials=skin.dye;
            foreach(var m in skin.dye)
            {
                m.SetVector(Anchor,centre);
                m.SetVector(Slip,-forward);
                m.SetFloat(Change,change);
            }
        }
        masking=true;
        float fade=Pulse(t,0,.261f,.768f,1);
        for(int i=0;i<39;i++)
        {
            float a=i*2.4f;
            float z=.11f+Mathf.Repeat(i*.311f,1)*1.98f;
            var ray=Rotate(Vector3.up,side,a+t*3.84f);
            float phase=i*.587f;
            float u=Mathf.Repeat(t*.81f+i*.47f,1);
            float wind=Mathf.Sin(u*Mathf.PI);
            Vector3 body=centre+ray*(.39f+.29f*wind)-Vector3.up*.175f;
            var drift=centre+Vector3.up*(z-1.037f)+ray*(.21f+.44f*u)-forward*(u*1.474f);
            float size=.132f+.37f*wind;
            batch.Drift(drift,size,size*.84f,phase+u*3,Soot(fade*wind*.89f),
                Mathf.Repeat(phase,1),u,t,true);
            Vector3 plume=Vector3.Lerp(centre,body,.71f)-forward*(u*1.14f);
            batch.Billow(plume,.233f+.624f*wind,.665f+wind*.25f,a+t,
                Soot(wind*change*.64f),new Vector4(InkStripBatch.Cloud,phase,u,t));
        }
    }
    public void Dispose()
    {
        Restore();
        foreach(var s in skins)foreach(var m in s.dye)if(m)UnityEngine.Object.Destroy(m);
        skins.Clear();
    }
}
