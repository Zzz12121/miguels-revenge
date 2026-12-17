#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System.Collections;
using UnityEngine;

public sealed partial class FinalChapterProbe
{
    IEnumerator ThroughPainting()
    {
        yield return PrepareTown(false);
        var t=Town;
        var actor=t.elder;
        var brush=actor.TownArts;
        var hub=InkPerforations.Current;
        var street=brush.Street;
        Check(hub&&hub.Surfaces>100,$"surface index count={hub.Surfaces}, triangles={hub.Triangles} unreadable={hub.ReadErrors} load={hub.LoadMs:F1}ms");
        P.SetPracticeProtection(this,true);
        Move(P,new Vector3(28,.25f,-17),180,4);
        t.BeginFight();
        actor.CancelCast();
        t.enabled=false;
        t.agent.isStopped=true;
        yield return new WaitForSecondsRealtime(.34f);
        yield return Until(()=>!StoryDialogue.Active && FreeToUse,32,"elder story",true);
        Vector3 start=default,dest=default;
        bool found=false;
        foreach(var dir in new[]{Vector3.right,Vector3.forward,Vector3.back,Vector3.left})
        {
            for(int k=-2;k<=2;k++)
            {
                var p=new Vector3(28,.24f,-24)+Vector3.Cross(Vector3.up,dir)*(k*.874f);
                if(!InkboundSpace.Ground(p-dir*1.74f,out start,.76f)||
                   !InkboundSpace.Ground(p+dir*6.117f,out dest,.76f))continue;
                if(street.Clear(start+Vector3.up*1.37f,dest+Vector3.up,.086f))continue;
                found=true;break;
            }
            if(found)break;
        }
        Check(found,$"solid barrier from {start} to {dest}");
        var axis=(dest-start).normalized;
        var lateral=Vector3.Cross(Vector3.up,axis);
        var centre=Vector3.Lerp(start,dest,.77f)+Vector3.up*1.26f;
        OpenView();
        int hits=0;
        void Receipt(float damage){if(damage>0)hits++;}
        P.OnDamaged+=Receipt;
        int solid=0;
        foreach(var r in FindObjectsByType<Collider>())if(r.enabled&&!r.isTrigger&&r.transform.IsChildOf(hub.transform.root))solid++;
        foreach(int index in new[]{0,1,5,4,7,8,6,12,9})
        {
            actor.CancelCast();
            t.agent.Warp(start);
            actor.transform.SetPositionAndRotation(start,Quaternion.LookRotation(Vector3.ProjectOnPlane(axis,Vector3.up)));
            Move(P,dest,Quaternion.LookRotation(-axis).eulerAngles.y,3);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.539f);
            int before=hub.Crossings,prior=hits;
            float next=.21f;
            Time.timeScale=index==5?.398f:.812f;
            Check(actor.CastEncounterSkill(index,false),"cast "+index);
            float startAt=Time.time;
            int j=0;
            while((actor.IsCasting||Time.time-startAt<1.67f)&&Time.time-startAt<12)
            {
                float clock=Time.time-startAt;
                if(clock>=next&&j<17)
                {
                    if(j%3==0||index is 5 or 4)
                        Plate($"paint{index:00}-{j:00}",centre,axis*3.45f+lateral*3.74f+Vector3.up*.43f,49);
                    yield return Shot($"cross{index:00}-{j:00}");
                    next+=index==5?(clock<.822f?.25f:.053f):index==9?.484f:index==4?.171f:.203f;
                    j++;
                }
                yield return null;
            }
            Time.timeScale=1;
            bool required=index is 0 or 1 or 5 or 7 or 6 or 12;
            Check(!actor.IsCasting&&(!required||hub.Crossings>before),$"through={index} strokes={hub.Crossings-before} hits={hits-prior} end={actor.transform.position} body={P.transform.position}");
            yield return new WaitForSeconds(.56f);
        }
        P.OnDamaged-=Receipt;
        actor.CancelCast();
        Move(P,dest,Quaternion.LookRotation(-axis).eulerAngles.y,3);
        int rips=hub.Crossings;
        using(var batch=new InkBladeBatch())
        using(var trails=new InkStripBatch(transform,"驗證 • 破紙",8192,10))
        {
            var one=new InkBladeBatch.Flight(1,.286f);
            float clock=0,next=.146f;
            while(clock<1.42f)
            {
                float dt=Mathf.Min(.034f,Time.deltaTime*.55f);
                clock+=dt;
                batch.Begin();trails.Begin(Camera.main);
                var p=Vector3.LerpUnclamped(start,dest,clock*1.517f)+Vector3.up*1.32f;
                one.Sail(batch,trails,clock,p,axis,1.442f,37,1.02f,1,false,true);
                batch.Submit();trails.Submit();
                if(clock>=next&&clock<.93f)
                {
                    Plate($"flying-{Mathf.RoundToInt(100*clock):000}",centre,axis*3.14f+lateral*2.886f+Vector3.up*.768f,48);
                    next+=.05f;
                }
                yield return null;
            }
        }
        Check(hub.Crossings>rips,$"blade pierced {hub.Crossings-rips} times");
        int foliage=hub.Leaves;
        int property=Shader.PropertyToID("_Pattern");
        foreach(var mr in hub.transform.root.GetComponentsInChildren<MeshRenderer>())
        {
            if(!mr.sharedMaterial||!mr.sharedMaterial.HasProperty(property)||mr.sharedMaterial.GetFloat(property)!=6)continue;
            if((mr.bounds.center-P.transform.position).sqrMagnitude>21*21||mr.bounds.size.sqrMagnitude<.64f)continue;
            var m=mr.GetComponent<MeshFilter>();
            if(!m||!m.sharedMesh.isReadable)continue;
            var mesh=m.sharedMesh;
            var v=mesh.vertices;var tri=mesh.triangles;
            int i=tri.Length/6*3;
            var p=mr.transform.TransformPoint((v[tri[i]]+v[tri[i+1]]+v[tri[i+2]])/3);
            Vector3 d=new Vector3(.45f,.75f,.31f);
            hub.Trace(p-d,p+d,.453f,30);
            if(hub.Leaves>foliage)
            {
                Note($"leaf={mr.name} centre={p}");
                yield return new WaitForSeconds(.117f);
                Plate("leaf",p,d*3.35f+Vector3.left*.66f,49);break;
            }
        }
        Check(hub.Leaves>foliage,"leaf face without collider");
        yield return new WaitForSeconds(1.31f);
        int intact=0;
        foreach(var r in FindObjectsByType<Collider>())if(r.enabled&&!r.isTrigger&&r.transform.IsChildOf(hub.transform.root))intact++;
        Check(!street.Clear(start+Vector3.up*1.37f,dest+Vector3.up,.086f)&&solid==intact&&hub.Active==0&&hub.Overflow==0,
          $"standing walls {solid}/{intact}, crossings={hub.Crossings} foliage={hub.Leaves} walls={hub.Walls} other={hub.Other} warnings={hub.Warnings} max={hub.TopSpeed:F2}m/s peak={hub.Peak} dropped={hub.Overflow} active={hub.Active} visits={hub.Visits}");
        Check(InkFoley.Paper>0&&InkFoley.Peak<=7&&InkFoley.Missing==0,
            $"sound exit cues={InkFoley.Paper} simultaneous={InkFoley.Peak} missing={InkFoley.Missing}");
        Check(hits>=2&&brush.ThroughPaint>0,$"receipts={hits} without sight={brush.ThroughPaint}");
        Plate("closed",centre,axis*3.45f+lateral*3.74f+Vector3.up*.43f,49);
        ReleaseView();
        P.SetPracticeProtection(this,false);
    }
}
#endif
