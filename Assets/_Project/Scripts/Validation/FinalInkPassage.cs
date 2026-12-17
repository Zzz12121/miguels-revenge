#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public sealed partial class FinalChapterProbe
{
    InkPigmentWorld inkWorld;
    Camera inspection;
    Texture2D proofPlate;
    RenderTexture paper;
    partial void InkInteraction(List<IEnumerator> extra)
    {
        if(mode is "ink" or "sweep" or "teapot" or "suspension" or "echoes" or "inkFilm" or "market" or "marketFilm")extra.Add(ThroughThePainting());
    }
    void OpenView()
    {
        inspection=new GameObject("QA detail lens").AddComponent<Camera>();
        inspection.CopyFrom(Camera.main);inspection.enabled=false;
        inspection.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
        paper=RenderTexture.GetTemporary(1600,900,24);
        proofPlate=new Texture2D(1600,900,TextureFormat.RGB24,false);
        inspection.targetTexture=paper;
    }
    void ReleaseView()
    {
        inspection.enabled=false;inspection.targetTexture=null;RenderTexture.ReleaseTemporary(paper);Destroy(proofPlate);Destroy(inspection.gameObject);
    }
    void Plate(string label,Vector3 centre,Vector3 offset,float fov=39)
    {
        inspection.fieldOfView=fov;
        inspection.transform.SetPositionAndRotation(centre+offset,Quaternion.LookRotation(-offset));
        var rt=RenderTexture.active;
        inspection.Render();RenderTexture.active=paper;
        proofPlate.ReadPixels(new Rect(0,0,1600,900),0,0);proofPlate.Apply();
        RenderTexture.active=rt;
        File.WriteAllBytes(Path.Combine(folder,label+".jpg"),proofPlate.EncodeToJPG(95));
    }
    void InkShot(string label,Vector3 target,Vector3 offset)
    {
        Plate(label,target,offset);
        Note($"{label} p={P.transform.position} speed={Controller.CurrentSpeed:F2} roll={Controller.IsRolling} wet={inkWorld.WetCount}, live={inkWorld.LiveParcels}, vertices={inkWorld.Vertices}, volume={inkWorld.VolumeActive}, drops={inkWorld.CapacityDrops} queries={inkWorld.LastQueries}");
    }

    IEnumerator Soak(InkboundEcho table,InkboundEcho cup,Vector3 tea,Vector3 side)
    {
        Vector3 centre=tea;centre.y=.2f;
        Vector3 home=table.transform.position;
        Move(P,centre,90,7);
        yield return new WaitForSeconds(.39f);
        float drift=0;int samples=0;
        for(int i=0;i<16;i++)
        {
            if((i&3)==0)InkShot($"soak-{i:00}",tea,side);
            drift+=table.WetSpeed();
            if(table.LiveSamples>0&&cup.LiveSamples>0)samples++;
            yield return new WaitForSeconds(.133f);
        }
        Check(samples==16&&drift/16>.041f&&Controller.CurrentSpeed<.01f&&table.transform.position==home,
            $"still within table suspended={samples}/16 mean movement={drift/16:F3}m/s members={table.LiveSamples}");
        int completed=table.Returned;
        for(int i=0;i<3;i++)
        {
            Press(Key.W);
            yield return Until(()=>P.transform.position.x>tea.x+.98f,2,"cross rim");
            Press(Key.S);
            yield return Until(()=>P.transform.position.x<tea.x+.16f,2,"double back");
            InkShot($"repeat-{i}",tea,side);
        }
        Check(completed==table.Returned&&table.LiveSamples>0&&table.transform.position==home,"overlapping returns without reset");
        Press(Key.S);
        yield return Until(()=>P.transform.position.x<tea.x-2.48f,2,"withdraw");
        Press();
        for(int i=0;i<5;i++)
        {
            InkShot($"restore-{i}",tea,side);
            yield return new WaitForSeconds(.243f);
        }
        yield return new WaitForSeconds(1.32f);
        Check(table.Returned==completed+1&&cup.Offset==0&&!table.Active,"resettles once after leaving");
        inkWorld.Settings.volumeInk=false;
        Move(P,centre-Vector3.right*.273f,90,10);
        yield return new WaitForSeconds(.378f);
        InkShot("wash-fallback",tea,side);
        Check(table.Offset>.076f&&inkWorld.Vertices>8&&!inkWorld.VolumeActive,"non-compute path");
        Move(P,centre-Vector3.right*2.75f,90,10);
        yield return new WaitForSeconds(2.841f);
        inkWorld.Settings.volumeInk=true;
    }
    IEnumerator ThroughThePainting()
    {
        yield return PrepareTown(false);
        inkWorld=FindAnyObjectByType<InkPigmentWorld>();
        var echoes=FindObjectsByType<InkboundEcho>();
        int actual=echoes.Sum(e=>e.SurfaceCount);
        Check(inkWorld&&inkWorld.Receivers==echoes.Length,$"receivers={inkWorld?.Receivers} enabled={echoes.Length} surfaces={actual}");
        var details=echoes.Where(e=>e.SurfaceCount==0).Select(e=>PathOf(e.transform)).ToArray();
        File.WriteAllLines(Path.Combine(folder,"emptyReceivers.txt"),details);
        var permeable=FindObjectsByType<Renderer>().Where(r=>r.GetComponentInParent<InkboundPassableGroup>()).ToArray();
        var missed=permeable.Where(r=>!r.GetComponentInParent<InkboundEcho>()||!r.sharedMaterial||!r.sharedMaterial.HasProperty("_EchoStrength")).Select(r=>PathOf(r.transform)).ToArray();
        File.WriteAllLines(Path.Combine(folder,"missingSurfaces.txt"),missed);
        Check(missed.Length==0,$"passable meshes={permeable.Length} missing receiver or shader={missed.Length}");
        var cast=InkboundDisturbanceSource.Active;
        foreach(var s in cast)Note($"Source {s.name} {s.shape} r={s.radius}");
        OpenView();
        if(mode is "market" or "marketFilm")
        {
            BeginTake();
            yield return MarketContacts(echoes);
            FinishTake();
            ReleaseView();
            yield break;
        }
        Vector3 tea=new(26.9f,1.03f,-21.45f),side=new(-1.51f,.71f,-2.16f);
        Vector3 start=new(24.41f,.19f,tea.z);
        var set=echoes.Where(e=>(e.Bounds.center-tea).sqrMagnitude<.8f).ToArray();
        var table=set.First(e=>e.name.Contains("Complete_table"));
        var cup=set.First(e=>e.name.Contains("Ceramic"));
        var home=table.transform.position;
        Move(P,start,90,9);
        yield return new WaitForSeconds(.43f);
        BeginTake();
        SetDetail(tea,side);
        InkShot("00-before",tea,side);
        if(mode is "suspension" or "echoes" or "inkFilm")
        {
            Press();
            yield return Soak(table,cup,tea,side);
            if(mode=="suspension"){ReleaseView();yield break;}
            Move(P,start,90,9);
            yield return new WaitForSeconds(.72f);
        }
        int repeat=table.Contacts;
        bool sawVolume=false;
        for(int k=0;k<(mode=="teapot"?1:3);k++)
        {
            Move(P,start+Vector3.forward*(k==1?.18f:0),90,8);
            yield return new WaitForSeconds(.18f);
            float t0=Time.time;
            Time.timeScale=.38f;
            int phase=0;
            var suffix=k==0?"walk":k==1?"run":"roll";
            if(k==0)Press(Key.W);
            if(k==1)Press(Key.W,Binding(GameAction.Sprint));
            if(k==2){Press(Key.W,Binding(GameAction.Roll));yield return null;Press(Key.W);}
            float max=0;
            bool rolled=false;
            while(Time.time-t0<2.34f)
            {
                var distance=P.transform.position.x-tea.x;
                rolled|=Controller.IsRolling;
                sawVolume|=inkWorld.VolumeActive;
                max=Mathf.Max(max,Controller.CurrentSpeed);
                if(phase<4&&distance>new[]{-.63f,-.04f,.58f,1.18f}[phase])
                {
                    InkShot($"{k+1}{phase}-{suffix}",tea,side);
                    phase++;
                }
                if(distance>1.48f&&(!Controller.IsRolling||k!=2))break;
                yield return null;
            }
            Press();
            yield return new WaitForSeconds(.15f);
            InkShot($"{k+1}4-return-{suffix}",tea,side);
            if(k==0)yield return Shot("15-gameplay");
            Time.timeScale=1;
            yield return new WaitForSeconds(.49f);
            InkShot($"{k+1}6-return-{suffix}",tea,side);
            yield return new WaitForSeconds(1.94f);
            InkShot($"{k+1}7-after-{suffix}",tea,side);
            foreach(var e in set)Note($"{e.name} max={e.MaximumOffset:F3} contacts={e.Contacts} returns={e.Returned} offset={e.Offset:F4} fallbacks={e.Fallbacks}");
            Check(table.MaximumOffset>.05f&&cup.MaximumOffset>.03f&&table.Contacts>repeat&&phase>=3,$"{suffix} table and china advected speed={max:F2} startedRoll={rolled}");
            if(k==2)Check(rolled,"roll input verified");
            repeat=table.Contacts;
            Check(table.Offset<.025f&&table.Disturbance<.02f&&table.transform.position==home&&cup.Disturbance<.02f,"restored to fixed furniture");
        }
        Check(sawVolume,"3D ink active on contact");

        if(mode is "ink" or "echoes" or "inkFilm")
        {
            Move(P,new Vector3(-40,.16f,-11),0,10);
            yield return new WaitForSeconds(.53f);
            var citizen=FindObjectsByType<NpcRoutine>().Where(r=>r.Walking&&r.GetComponent<InkboundEcho>()&&r.transform.position.x<-36&&r.transform.position.x>-44)
                .OrderBy(r=>Vector3.Distance(r.transform.position,P.transform.position)).First();
            var e=citizen.GetComponent<InkboundEcho>();
            Vector3 path=citizen.transform.forward;path.y=0;path.Normalize();
            Vector3 axis=Vector3.Cross(Vector3.up,path).normalized;
            Vector3 ahead=citizen.transform.position+path*.43f;
            var before=citizen.transform.position;
            Move(P,ahead-axis*1.87f,Quaternion.LookRotation(axis).eulerAngles.y,8);
            Time.timeScale=.35f;
            float zero=Time.time;
            int seen=0;
            Press(Key.W);
            while(Time.time-zero<1.13f)
            {
                SetDetail(citizen.transform.position+Vector3.up*.95f,-path*2.92f+axis*.66f+Vector3.up*.32f);
                if(Time.time-zero>.83f)Press();
                if(seen<6&&Time.time-zero>.16f+seen*.136f)
                {
                    InkShot("4"+seen+"-walking",citizen.transform.position+Vector3.up*.95f,-path*2.92f+axis*.66f+Vector3.up*.32f);
                    seen++;
                }
                yield return null;
            }
            Press();Time.timeScale=1;
            yield return new WaitForSeconds(.35f);
            InkShot("46-regain",citizen.transform.position+Vector3.up*.95f,-path*2.92f+axis*.66f+Vector3.up*.32f);
            yield return new WaitForSeconds(2.14f);
            InkShot("47-returned",citizen.transform.position+Vector3.up*.95f,-path*2.92f+axis*.66f+Vector3.up*.32f);
            Check(e.MaximumOffset>.06f&&e.SkinBakes>3&&e.Returned>0&&e.Offset<.026f&&Vector3.Distance(citizen.transform.position,before)>.4f,
                $"current walking pose {citizen.name} max={e.MaximumOffset:F3} bakes={e.SkinBakes} returned={e.Returned} delta={citizen.transform.position-before}");
        }
        if(mode!="teapot")
        {
            Move(P,new Vector3(-40,.16f,-12),0,8);
            yield return new WaitForSeconds(.4f);
            var fan=Town.GetComponent<InkboundTownSweepDissolve>();
            var colliders=FindObjectsByType<Collider>().Where(c=>c.enabled&&!c.isTrigger&&!(c is CharacterController)&&
                  !c.GetComponentInParent<Animator>()&&!c.GetComponentInParent<PlayerHealth>()&&!c.GetComponentInParent<CalligraphyBossCombat>()).ToArray();
            int contacts=echoes.Sum(item=>item.Contacts);
            int peak=0,peakDrops=0;
            float prev=-82;
            var eye=new Vector3(-7.6f,2,-5);
            var point=new Vector3(-33,1.35f,-8);
            SetDetail(point,eye);
            Time.timeScale=.64f;
            float when=Time.time;
            int captured=0;
            while(prev<81.99f)
            {
                float to=Mathf.Lerp(-82,82,(Time.time-when)/1.61f);
                fan.Sweep(new Vector3(-40,.15f,-12),Vector3.right,prev,to,19,4.5f,3.5f);
                peak=Mathf.Max(inkWorld.WetCount,peak);
                peakDrops=Mathf.Max(peakDrops,inkWorld.CapacityDrops);
                if(to>captured*36-70)
                {
                    InkShot("5"+captured+"-fan",point,eye);captured++;
                }
                prev=to;
                yield return null;
            }
            Time.timeScale=1;
            yield return new WaitForSeconds(3.15f);
            InkShot("59-after",point,eye);
            Check(colliders.Length>10&&colliders.All(c=>c&&c.enabled&&c.gameObject.activeInHierarchy)&&echoes.All(a=>a&&a.gameObject.activeInHierarchy),$"retained {colliders.Length} solid objects and all receivers");
            int total=echoes.Sum(item=>item.Contacts)-contacts;
            Check(total>3&&peak>2,$"fan across street contacts={total}, peak={peak}, overflows={peakDrops}");
        }
        FinishTake();
        Note($"fallbacks={echoes.Sum(r=>r.Fallbacks)} skin bakes={echoes.Sum(r=>r.SkinBakes)}");
        File.WriteAllLines(Path.Combine(folder,"touched.tsv"),echoes.Where(r=>r.Contacts>0)
            .Select(e=>$"{PathOf(e.transform)}\t{e.Contacts}\t{e.MaximumOffset:F4}\t{e.Returned}\t{e.Fallbacks}"));
        ReleaseView();
    }
}
#endif
