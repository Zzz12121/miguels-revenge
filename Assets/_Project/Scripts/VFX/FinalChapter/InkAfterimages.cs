using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using static InkGesture;

/// Three actual pose samples. The world matrices are frozen at exposure, independent
/// of the live skeleton. A travelling prop can be included without baking it.
public sealed class InkAfterimages:IDisposable
{
    sealed class Layer
    {
        public readonly Renderer source;
        public readonly SkinnedMeshRenderer skin;
        public readonly Mesh[] photos=new Mesh[3];
        public readonly Matrix4x4[] world=new Matrix4x4[3];
        public readonly bool[] exposed=new bool[3];
        public Layer(Renderer r,Mesh rigid=null)
        {
            source=r;
            skin=r as SkinnedMeshRenderer;
            for(int i=0;i<3;i++)
            {
                if(!skin){photos[i]=rigid;continue;}
                photos[i]=new Mesh{name="餘影 • "+skin.name};
                photos[i].MarkDynamic();
            }
        }
    }

    readonly Material dry;
    readonly MaterialPropertyBlock block=new();
    readonly List<Layer> layers=new(6);
    readonly float[] times={-20,-20,-20};
    static readonly int Beat=Shader.PropertyToID("_Beat"),Tone=Shader.PropertyToID("_Tone");
    public int Copies{get;private set;}
    public static Material Paper()
    {
        var m=new Material(Resources.Load<Shader>("FinalChapter/Ink/DryCut")){name="雨過回鋒"};
        m.SetTexture("_IT_Xuan",Resources.Load<Texture2D>("FinalChapter/Ink/Xuan"));
        m.SetTexture("_IT_Swirls",Resources.Load<Texture2D>("FinalChapter/Ink/Swirls"));
        return m;
    }
    readonly bool shared;
    public InkAfterimages(Animator body,Transform prop=null,Material ink=null)
    {
        shared=ink;
        dry=ink?ink:Paper();
        if(body)
        {
            var parts=body.GetComponentsInChildren<SkinnedMeshRenderer>();
            Array.Sort(parts,(a,b)=>b.bounds.size.sqrMagnitude.CompareTo(a.bounds.size.sqrMagnitude));
            foreach(var s in parts)
            {
                if(!s.sharedMesh||!s.enabled||s.bounds.size.sqrMagnitude<.187f||s.bones.Length==0)continue;
                layers.Add(new Layer(s));
                if(layers.Count>=5)break;
            }
        }
        if(prop)
        {
            foreach(var r in prop.GetComponentsInChildren<MeshRenderer>())
            {
                if(!r.enabled||!r.TryGetComponent<MeshFilter>(out var f)||!f.sharedMesh)continue;
                layers.Add(new Layer(r,f.sharedMesh));
                if(layers.Count>=12)break;
            }
        }
    }
    public void Clear()
    {
        Copies=0;
        for(int i=0;i<3;i++)times[i]=-20;
    }
    public void Stamp(int index,float now)
    {
        bool copied=false;
        foreach(var item in layers)
        {
            var r=item.source;
            item.exposed[index]=r&&r.enabled&&r.gameObject.activeInHierarchy;
            if(!item.exposed[index])continue;
            var t=r.transform;
            if(item.skin)
            {
                item.skin.BakeMesh(item.photos[index],true);
                item.world[index]=Matrix4x4.TRS(t.position,t.rotation,Vector3.one);
            }
            else item.world[index]=t.localToWorldMatrix;
            copied=true;
        }
        if(copied){times[index]=now;Copies++;}
    }
    public void Draw(float now,float duration,Color tint,float strength,Vector4 subject)
    {
        for(int i=0;i<3;i++)
        {
            float age=(now-times[i])/duration;
            if(age<0||age>1)continue;
            block.Clear();
            block.SetColor(Tone,tint);
            block.SetVector(InkCraft.Sight,subject);
            block.SetVector(Beat,new Vector4(1,age,2,strength*(1-Gate(age,.43f,1))));
            var p=new RenderParams(dry){shadowCastingMode=ShadowCastingMode.Off,
                lightProbeUsage=LightProbeUsage.Off,reflectionProbeUsage=ReflectionProbeUsage.Off,
                receiveShadows=false,matProps=block,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
            foreach(var item in layers)
            {
                var m=item.photos[i];
                if(!m||!item.exposed[i])continue;
                for(int j=0;j<m.subMeshCount;j++)Graphics.RenderMesh(p,m,j,item.world[i]);
            }
        }
    }
    public void Dispose()
    {
        if(!shared&&dry)Object.Destroy(dry);
        foreach(var item in layers)
            if(item.skin is not null)foreach(var m in item.photos)Object.Destroy(m);
        layers.Clear();
    }
}
