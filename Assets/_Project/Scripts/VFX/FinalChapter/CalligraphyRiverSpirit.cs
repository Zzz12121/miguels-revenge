using UnityEngine;
using static InkGesture;

public sealed partial class CalligraphyInkDragon
{
    // Visual-only domain extension. ChargeStep, aim, coil, speed, charge ownership,
    // swept head hit volume and grace period all remain in CalligraphyInkDragon.
    InkDragonRig spirit;
    InkStripBatch mist;
    internal float Silhouette=>spirit?.Girth??1;
    int lastVisual=-1;
    float accent,whoosh=-100;
    Camera eye;
    Vector3 ripplePoint;
    float crossedAt=-20,launchHeight;
    bool passedMark;
    public bool Articulated=>spirit!=null;
    public Vector3 CrownPosition=>centers[0];
    public Vector3 FlightHeading=>pursuitDirection;
    public int ChargePhase=>chargeState;
    public float ChargeAge=>chargeT;
    public int TrailOverflow {get;private set;}
    public static void ClearPainting(CalligraphyPaintingWorld owner)
    {
        if(owner==null)return;
        chargeSlot.Remove(owner);
        lunging.Remove(owner);
    }
    bool MakeRiverSpirit(Vector3 from)
    {
        if(!InkFolio.Read("Dragon"))return false;
        spirit=new InkDragonRig(transform)
        {
            Size=.716f*scale,
            Stretch=.713f, // match original ~18 m body even for the larger head
            Girth=.701f, Shoulder=1.108f
        };
        spirit.Begin(from,pursuitDirection);
        mist=new InkStripBatch(transform,"畫中世界 • 龍鬚、雲氣、飛白",7072,3);
        mist.PrepareDrift();
        eye=Camera.main;
        accent=Mathf.Repeat(transform.GetSiblingIndex()*.387631f,1);
        lastVisual=-1;
        return true;
    }

    void DrawRiverSpirit()
    {
        if(!paintingWorld)return;
        if(Time.deltaTime<=0&&lastVisual>=0)return;
        if(!eye)eye=Camera.main;
        float fade=Gate(age,0,.841f)*Gate(paintingWorld.RemainingSeconds,.238f,2.47f);
        bool preparing=chargeState==1||chargeState==3;
        bool cutting=chargeState==2;
        bool lead=preparing||cutting;
        if(lastVisual!=chargeState)
        {
            if(cutting){whoosh=age;passedMark=false;}
            if(chargeState==3)launchHeight=player.FeetY;
            lastVisual=chargeState;
        }
        float call=chargeState switch
        {
            1=>Gate(chargeT,0,AimSeconds),
            3=>1,
            2=>1-Gate(chargeT,0,.47f),
            _=>0
        };
        var front=centers[0];
        Vector3 d=pursuitDirection;
        float opening=preparing?.48f+.52f*call:cutting?1:.143f;
        spirit.Bank=roll;
        spirit.Shine=.013f+call*.206f;
        Vector3 watch=player.transform.position;
        Vector4 guard=new(watch.x,watch.y,watch.z,.903f);
        spirit.Protect(guard);
        mist.Protect(guard);
        spirit.Pose(front,d,age,fade,opening);
        if(!eye)return;
        var batch=mist;
        batch.Begin(eye);
        bool distant=(front-eye.transform.position).sqrMagnitude>31*31;
        float darkness=lead?1:distant?.32f:.525f;
        float dim=darkness*fade;
        float bodySize=spirit.Size*spirit.Girth;
        spirit.Fringe(batch,age,dim,distant?4:lead?13:8);
        var left=Vector3.Cross(d,Vector3.up);
        if(left.sqrMagnitude<.01f)left=Vector3.right;
        left.Normalize();
        var high=Vector3.Cross(d,left);
        // Ink released off the tail is carried in separate eddies. Nothing points at the player.
        var wake=spirit.Back(49);
        var stream=(wake-spirit.Back(45)).normalized;
        for(int i=0;i<(distant?9:24);i++)
        {
            float seed=Mathf.Repeat(i*.618034f+accent,1);
            float f=Mathf.Repeat(i*.371f+age*(.97f+.38f*seed),1);
            float a=i*2.4f+f*5;
            var curl=Rotate(left,high,a);
            var p=wake+(stream*(f*(2.6f+seed*2.3f))+curl*(.128f+f*.327f))*bodySize;
            float r=bodySize*(.109f+.31f*seed+.084f*f);
            batch.Drift(p,r,r*.88f,a,Soot(dim*.69f*(1-f)),seed,f,age,i%3!=1);
        }
        // Large eddies catch on the dorsal ridge and drift from shoulder to tail.
        int wisps=distant?12:lead?45:23;
        for(int j=0;j<wisps;j++)
        {
            float f=j*.71828f+accent;
            float u=Mathf.Repeat(f+age*(.381f+.044f*Mathf.Sin(f)),1);
            float w=Mathf.Sin(u*Mathf.PI);
            int k=Mathf.Min(47,(int)(u*43)+4);
            Vector3 at=Vector3.Lerp(spirit.Back(k),spirit.Back(k+1),Mathf.Repeat(u*43,1));
            Vector3 along=(spirit.Back(k-1)-spirit.Back(k+1)).normalized;
            Vector3 normal=batch.Normal(at,along);
            float arc=f*21+age*1.53f;
            Vector3 outward=Rotate(normal,Vector3.Cross(along,normal),arc);
            float size=(.291f+Mathf.Abs(Mathf.Sin(f*24))*.603f)*bodySize;
            var p=at+outward*(size*(.46f+.66f*u));
            w*=Mathf.Lerp(.29f,1,Gate((p-watch).magnitude,1.36f,4.29f));
            batch.Drift(p,size*(.76f+.43f*w),size*1.121f,arc,
                j%7==0?Chalk(w*dim*.359f):Soot(w*dim*.546f),
                Mathf.Repeat(f,1),u,age,j%3!=1);
            if(!distant&&j%2==0)
                batch.Card(p+outward*u,normal*(size*.032f),along*(.141f+u*.143f),
                    Soot(dim*w),new Vector4(InkStripBatch.Mote,f,0,age));
        }
        if(lead)
        {
            Vector3 targetNow=chargeState==1?target:chargeTarget;
            if(cutting&&!passedMark&&Vector3.Dot(front-targetNow,chargeDir)>=0)
            {
                passedMark=true;
                crossedAt=age;
                ripplePoint=new Vector3(targetNow.x,launchHeight+.054f,targetNow.z);
            }
            for(int k=0;k<17;k++)
            {
                float f=Mathf.Repeat(age*(cutting?1.98f:1.07f)+k*.381f,1);
                float theta=k*2.39996f+age*.72f;
                var radial=Rotate(left,high,theta);
                var p=front+bodySize*(radial*(.55f+.78f*f)-d*(.55f+f*(cutting?3.65f:1.52f)));
                float r=(.062f+.117f*Mathf.Abs(Mathf.Sin(k*2.13f)))*bodySize;
                batch.Drift(p,r,r*1.31f,theta,Soot(dim*Mathf.Sin(f*Mathf.PI)*.84f),
                    Mathf.Repeat(k*.784f,1),f,age,true);
            }
        }
        float hit=age-whoosh;
        if(hit<.63f)
        {
            float echo=(1-Gate(hit,.143f,.602f))*fade;
            for(int k=0;k<26;k++)
            {
                float theta=k*2.4f+accent;
                var drift=Rotate(left,high,theta);
                float seed=Mathf.Repeat(k*.4271f,1);
                var p=front+bodySize*(drift*(.51f+hit*(1.64f+seed))-chargeDir*(hit*(5.41f+seed*6)));
                float r=bodySize*(.065f+.27f*seed);
                batch.Drift(p,r,r*.76f,theta,Soot(echo*.65f),seed,hit*1.52f,age,true);
            }
        }
        float time=age-crossedAt;
        if(time<1.3f)
        {
            float alpha=fade*(1-Gate(time,.16f,1.19f));

            // Non-damaging fragments continue along the locked line even if the hero rolls clear.
            for(int i=0;i<21;i++)
            {
                float theta=i*2.4f;
                float speed=3.7f+2.186f*Mathf.Sin(theta);
                var sweep=Rotate(Vector3.forward,Vector3.right,theta)+Vector3.ProjectOnPlane(chargeDir,Vector3.up);
                float height=time*(speed-6*time);
                if(height<0)continue;
                var p=ripplePoint+sweep*(.62f+3.78f*time)+Vector3.up*height;
                var v=sweep*3.78f+Vector3.up*(speed-12*time);
                batch.Card(p,batch.Normal(p,v)*(.042f+.032f*Mathf.Cos(theta)),v*.027f,
                    Soot(alpha),new Vector4(InkStripBatch.Mote,i*.154f,time,age));
            }
        }
        batch.Submit();TrailOverflow+=batch.Overflow;
    }

    void OnDestroy()
    {
        mist?.Dispose();spirit?.Dispose();
    }
}
