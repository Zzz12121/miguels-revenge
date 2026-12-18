using System;
using UnityEngine;
using UnityEngine.Rendering;
using static InkGesture;
using Object=UnityEngine.Object;

/// A continuous two-weight skin. Transport the frame along the centre line rather than using
/// a new world up at every sample (the snout can point straight down).
public sealed class InkDragonRig : IDisposable
{
    const int Links=52;
    const float Interval=.244f;
    readonly Transform[] joints=new Transform[Links];
    readonly Vector3[] jointPoints=new Vector3[Links];
    readonly Transform[] limbs=new Transform[4];
    readonly Transform model,head,jaw,left,right;
    readonly Mesh skin;
    readonly Material paint;
    Vector3 eyeUp,z;
    float breath;
    static readonly Color celadon=new(.719f,1.293f,1.081f);
    public Vector3 Snout=>head.TransformPoint(Vector3.forward*.78f);
    public Vector3 Back(int index)=>jointPoints[index];
    public float Size {get;set;}=1;
    public float Stretch {get;set;}=1;
    public float Bank {get;set;}
    public float Girth {get;set;}=1;
    public float Shoulder {get;set;}=1;
    public float Shine {set=>paint.SetFloat(InkCraft.Glow,value);}
    public void Protect(Vector4 focus)=>paint.SetVector(InkCraft.Sight,focus);
    public void SetInk(Color pigment,Color reflection)
    {
        paint.SetColor(InkCraft.Body,pigment);
        paint.SetColor(InkCraft.Light,reflection);
    }
    public bool Visible=>model&&model.gameObject.activeSelf;

    public InkDragonRig(Transform parent)
    {
        var art=InkFolio.Read("Dragon");
        paint=InkCraft.Make("墨蛟 • 珠白與焦墨",.019f,.76f);
        model=InkCraft.Nest(parent,"游龍取勢");
        head=InkCraft.Part(model,art["Crown"],paint);
        jaw=InkCraft.Part(head,art["Jaw"],paint);
        left=InkCraft.Part(head,art["BeardL"],paint);
        right=InkCraft.Part(head,art["BeardR"],paint);
        for(int i=0;i<4;i++)limbs[i]=InkCraft.Part(model,art["Claw"],paint);
        var torso=InkCraft.Nest(model,"墨脈");
        var sk=torso.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin=Object.Instantiate(art["Spine"]);
        skin.name="龍鱗脊身";
        var poses=new Matrix4x4[Links];
        var points=skin.vertices;
        var weights=new BoneWeight[points.Length];
        for(int i=0;i<Links;i++)
        {
            joints[i]=InkCraft.Nest(model,"節 "+i);
            joints[i].localPosition=Vector3.back*(i*Interval);
            poses[i]=Matrix4x4.Translate(-joints[i].localPosition);
        }
        for(int i=0;i<points.Length;i++)
        {
            float id=Mathf.Clamp(-points[i].z/Interval,0,Links-1);
            int low=Mathf.Min((int)id,Links-2);
            weights[i]=new BoneWeight{boneIndex0=low,boneIndex1=low+1,weight0=1-(id-low),weight1=id-low};
        }
        skin.bindposes=poses;skin.boneWeights=weights;
        sk.sharedMesh=skin;sk.sharedMaterial=paint;sk.bones=joints;sk.rootBone=joints[0];
        sk.localBounds=new Bounds(Vector3.zero,Vector3.one*29);
        sk.shadowCastingMode=ShadowCastingMode.Off;sk.updateWhenOffscreen=true;
        sk.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        sk.lightProbeUsage=LightProbeUsage.Off;sk.reflectionProbeUsage=ReflectionProbeUsage.Off;
        Hide();
    }
    public void Begin(Vector3 origin,Vector3 tangent)
    {
        model.gameObject.SetActive(true);
        model.position=origin;
        z=tangent.normalized;
        eyeUp=Vector3.ProjectOnPlane(Vector3.up,z).normalized;
        if(eyeUp.sqrMagnitude<.001f)eyeUp=Vector3.forward;
        for(int i=0;i<Links;i++)jointPoints[i]=origin-z*(.012f*i);
        Pose(origin,z,0,.03f,0);
    }
    public void Pose(Vector3 snout,Vector3 direction,float clock,float amount,float open)
    {
        var to=direction.sqrMagnitude>.00001f?direction.normalized:z;
        eyeUp=Quaternion.FromToRotation(z,to)*eyeUp;
        z=to;
        var face=Quaternion.LookRotation(z,eyeUp)*Quaternion.AngleAxis(Bank,Vector3.forward);
        var up=face*Vector3.up;
        float scale=(.67f+.58f*Gate(clock,0,.79f))*Size;
        breath=open;
        paint.SetFloat(InkCraft.Show,amount);
        head.SetPositionAndRotation(snout,face*Quaternion.Euler(0,0,10*Mathf.Sin(clock*5)));
        // Separate cross-section from link spacing. The charge path, length and muzzle stay aligned.
        float cheek=Mathf.Lerp(1,Girth,.53f);
        head.localScale=new Vector3(cheek,cheek,1)*scale;
        jaw.localRotation=Quaternion.Euler(open*23+5+Mathf.Cos(clock*7)*4,0,0);
        left.localRotation=Quaternion.Euler(4*Mathf.Cos(clock*8),6*Mathf.Sin(clock*6),0);
        right.localRotation=Quaternion.Euler(-5*Mathf.Cos(clock*7),-6*Mathf.Sin(clock*6),0);
        joints[0].SetPositionAndRotation(snout,face);
        joints[0].localScale=head.localScale;
        jointPoints[0]=snout;
        Vector3 last=z;
        for(int i=1;i<Links;i++)
        {
            var here=jointPoints[i-1];
            float u=i/(Links-1f);
            float deployed=Gate(clock,.59f*u,.59f*u+.29f);
            float size=scale*(.066f+.934f*deployed);
            var d=here-jointPoints[i];
            var right=Vector3.Cross(up,last);
            // Relax the neck more tightly than the tip of the tail.
            var wiggle=right*(Mathf.Sin(clock*7-i*.41f)*.53f)+up*(Mathf.Sin(clock*6-i*.29f)*.237f);
            var wish=d.sqrMagnitude>.000001f?d.normalized:last;
            wish=(wish+wiggle*(Mathf.Min(Time.deltaTime,.05f)*(.53f+3.6f*u))).normalized;
            var bend=Vector3.RotateTowards(last,wish,.116f+.177f*u,0);
            up=Quaternion.FromToRotation(last,bend)*up;
            var q=Quaternion.LookRotation(bend,up);
            jointPoints[i]=here-bend*(Interval*size*Stretch);
            joints[i].SetPositionAndRotation(jointPoints[i],q);
            float waist=Mathf.Lerp(cheek,Girth,Gate(i,0,6));
            joints[i].localScale=new Vector3(waist,waist,1)*size;
            last=bend;
        }
        for(int i=0;i<limbs.Length;i++)
        {
            int k=i<2?6:23;
            float s=i%2==0?-1:1;
            var q=joints[k].rotation*Quaternion.Euler(19*Mathf.Sin(clock*5+i),s*(17-35*open),s*(15-27*open));
            limbs[i].SetPositionAndRotation(jointPoints[k],q);
            limbs[i].localScale=Vector3.Scale(joints[k].localScale,new Vector3(s,1,Mathf.Lerp(1,Girth,.68f)))*Shoulder;
        }
    }
    public void Fringe(InkStripBatch b,float clock,float opacity,int detail=13)
    {
        if(!Visible||opacity<.004f)return;
        float pressure=breath*breath;
        float intensity=opacity*(.656f+.344f*Gate(clock,.24f,.757f));
        // After passing the mane the boundary breaks into independently rolling eddies.
        // Phase, scale and position vary along the body. Keep the upper plates readable.
        for(int i=0;i<detail*4;i++)
        {
            float seed=Mathf.Repeat(i*.6180339f+.222f,1);
            float age=Mathf.Repeat(clock*(.61f+.53f*seed)+i*.328173f,1);
            float occ=Mathf.Sin(age*Mathf.PI);
            float at=4.08f+Mathf.Repeat(i*.137411f,1)*33.1f+age*11.44f;
            int k=(int)at;
            var node=joints[k];
            float size=node.localScale.x;
            if(size<.16f)continue;
            Vector3 centre=Vector3.Lerp(jointPoints[k],jointPoints[k+1],at-k);
            float whirl=(i%2==0?1:-1)*(.4f+.78f*seed+age*(1.28f+pressure*.67f));
            var outward=Rotate(-node.up,node.right,whirl);
            var width=(.49f+seed*.204f+pressure*.136f)*size;
            float radius=1-.67f*Gate(at,19,45);
            var spot=centre+outward*size*(.283f*radius+age*(.53f+.36f*seed+.37f*pressure));
            float alpha=occ*intensity;
            bool thin=i%5==1;
            float spread=width*(.42f+.927f*age)*radius;
            var tint=thin?Chalk(alpha*.455f):Soot(alpha*(.864f-.198f*seed));
            b.Drift(spot,spread*1.38f,spread*.96f,whirl*1.148f+seed*4.41f,
                tint,seed,age,clock,i%3==0);
            if(i%3==1)
            {
                var drop=spot+outward*(size*.367f*age);
                b.Card(drop,outward*(.036f*width),node.forward*((.093f+.114f*age)*size),
                    Soot(.886f*alpha),new Vector4(InkStripBatch.Mote,seed,age,clock));
            }
        }
        if(detail<=4)return;

        // A travelling glint ignites only the leading edges of successive scale rows.
        for(int k=4;k<40;k++)
        {
            var t=joints[k];
            float p=Mathf.Repeat(clock*1.124f-k*.0347f,1);
            float light=Pulse(p,0,.076f,.108f,.348f)*intensity;
            if(light<.023f)continue;
            float size=t.localScale.x;
            for(int s=-1;s<=1;s+=2)
            {
                float r=(.383f-.116f*Gate(k,18,37))*size;
                Vector3 edge=t.position+t.up*(r*.613f)+t.right*(s*.82f*r);
                Vector3 flick=(t.forward+t.up*.6f+t.right*(s*.39f))*size;
                b.Card(edge,flick*(.108f+.117f*pressure),b.Normal(edge,flick)*(.031f*size),
                    Fade(celadon,light*(.62f+.28f*pressure)),new Vector4(InkStripBatch.Blade,k*.117f,p,clock));
            }
        }

        // Separate short wakes from the claw joints. They follow the bend of the forearm.
        for(int i=0;i<4;i++)
        {
            var paw=limbs[i];
            var toe=paw.TransformPoint(new Vector3(1.076f,-.563f,.11f));
            float size=Mathf.Abs(paw.localScale.x);
            if(size<.21f)continue;
            for(int j=0;j<6;j++)
            {
                float u=Mathf.Repeat(clock*(1.47f+.23f*j)+j*.635f+i*.136f,1);
                float alpha=intensity*Mathf.Sin(u*Mathf.PI);
                var direction=paw.forward*(-u*(.73f+.86f*pressure))+paw.up*(u*u*.512f);
                var p=toe+(direction+paw.right*((j-2.5f)*(.063f+.041f*u)))*size;
                float spread=(.182f+.214f*u)*size;
                b.Drift(p,spread,spread*.77f,u*1.87f+i,
                    j==0?Chalk(alpha*.67f):Soot(alpha*.734f),j*.17f,u,clock,j%2==1);
            }
        }
        if(pressure<.032f)return;
        // Break the breath off the two sides of the snout. Nothing crosses the eyes.
        for(int s=-1;s<=1;s+=2)
        {
            var origin=head.TransformPoint(new Vector3(s*.197f,.092f,.858f));
            float size=head.localScale.x;
            for(int i=0;i<9;i++)
            {
                float u=Mathf.Repeat(clock*(1.841f+i*.072f)+.31f*s+i*.681f,1);
                var away=head.right*(s*(.142f+.618f*u))+head.up*(.027f+.501f*u*u);
                var p=origin+size*(away+z*(u*(1.047f-1.449f*u)));
                float w=size*(.049f+u*.336f);
                float alpha=intensity*pressure*Mathf.Sin(u*Mathf.PI);
                b.Drift(p,w*1.23f,w,s*(.64f+u*.951f),i%3==0?Soot(alpha*.478f):Fade(celadon,alpha*.663f),
                    .14f*i,u,clock,true);
            }
        }
    }
    public void Hide(){if(model)model.gameObject.SetActive(false);}
    public void Dispose()
    {
        if(model)Object.Destroy(model.gameObject);
        if(paint)Object.Destroy(paint);
        if(skin)Object.Destroy(skin);
    }
}
