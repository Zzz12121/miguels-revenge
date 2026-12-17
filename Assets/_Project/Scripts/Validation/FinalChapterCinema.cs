#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static InkboundFinale;

public sealed partial class FinalChapterProbe
{
    partial void PresentationChecks(List<IEnumerator> extra)
    {
        if(mode.StartsWith("relay")||mode is "cinema" or "takeTest" or "bridge" or "tea" or "vista" or "far" or "finale" or "boards")extra.Add(Cinema());
    }

    IEnumerator Relay(InkboundFinale film,Camera eye)
    {
        var s=film.Space;
        var rail=s.Relay;
        var sign=film.Sign;
        Note($"rail axis={rail.Axis} low={rail.LowStart} exit={rail.LowExit} roof={rail.Clearance:F3}");
        Check(sign.Mapped,"both fingers and thumb on skeleton");
        float closest=10,angle=0,speed=0,path=0,minSpeed=100;
        int walls=0;
        for(int j=1;j<367;j++)
        {
            float t=InkSwordRelay.Launch+j/120f;
            var p=rail.At(t);
            var back=rail.At(t-1/120f);
            angle=Mathf.Max(angle,Vector3.Angle(rail.Heading(t),rail.Heading(t-1/120f))*120);
            float d=(p-back).magnitude;
            path+=d;
            speed=Mathf.Max(speed,d*120);
            minSpeed=Mathf.Min(minSpeed,d*120);
            if(!s.Street.Clear(back,p,.108f))walls++;
            int a=t<14.811f?0:1;
            closest=Mathf.Min(closest,Vector3.Distance(rail.Tip(a,t),rail.Tip(a+1,t)));
        }
        Note($"speed {minSpeed:F2}–{speed:F2}m/s distance {path:F2} closest blades {closest:F3} rotation {angle:F2}deg/s solids={walls}");
        Check(walls==0&&minSpeed>6&&angle<345&&rail.Clearance>.8f,"clear continuous aerial photography");
        float[] opening={9.874f,10.144f,10.362f,10.51f,10.673f,10.836f,10.989f,11.129f,11.24f,11.64f,11.96f,12.05f,12.37f,12.68f,12.83f,12.93f,12.981f,13.041f,13.129f,13.191f};
        int i=0;
        float maxFinger=0,closure=0;
        bool verify=false;
        while(film&&film.Playing&&film.Clock<17.53f)
        {
            float t=film.Clock;
            if(t>12.25f&&t<12.85f)
            {
                maxFinger=Mathf.Max(maxFinger,sign.Gap);
                closure=Mathf.Max(closure,sign.Curl);
                verify=true;
            }
            if(t>9.71f&&t>=(i<opening.Length?opening[i]:13.23f+(i-opening.Length)*.0927f))
            {
                var pos=eye.transform.position;
                var tip=eye.WorldToViewportPoint(sign.Tip);
                Note($"{i:00} {t:F3} cut={film.Shot} pos={pos} fov={eye.fieldOfView:F1} signal={tip:F3} in={sign.Gap:F3} curl={sign.Curl:F3}");
                yield return Shot($"relay{i:00}-{film.Shot}");
                i++;
            }
            yield return null;
        }
        FinishTake();
        Check(verify&&maxFinger<.032f&&closure<.066f,$"finger sign separation={maxFinger:F3} ring curled={closure:F3}");
        Check(film&&s.RetreatLength>.5f&&film.River.Shadows==3&&s.Street.Clear(s.Start+Vector3.up,s.Step+Vector3.up,.365f),
            $"retreat {s.RetreatLength:F2}m, {film.River.Shadows} exposures");
        Check(film&&film.River.Parried>=3&&film.River.DeflectGap<.025f&&film.VisualOverflows==0,
            "handoff ends at three actual contacts without overflow");
    }

    IEnumerator Cinema()
    {
        yield return PrepareTown();
        Vector3 player,actor;
        switch(mode)
        {
            case "relayBridge":
            case "bridge":player=new(-2.7f,2.54f,-22);actor=new(2.04f,2.55f,-22);break;
            case "relayTea":
            case "tea":player=new(26.48f,.233f,-25.94f);actor=new(29.23f,.241f,-22.36f);break;
            case "relayVista":
            case "vista":player=new(40,.112f,21);actor=new(40,.112f,28.72f);break;
            case "relayFar":
            case "far":player=new(29.72f,.243f,-22.41f);actor=new(-50,.214f,-7.24f);break;
            default:player=new(-39.8f,.14f,-9);actor=new(-39.8f,.14f,-2);break;
        }
        Check(InkboundSpace.Ground(player,out var here,1.77f)&&InkboundSpace.Ground(actor,out _,1.77f),"navigation supports test points");
        InkboundSpace.Ground(actor,out var there,1.77f);
        yield return Gate(here,there);
        var t=Town;var h=t.Health;
        var elder=t.elder;
        var brush=elder.brush;
        int died=0;h.OnDied+=()=>died++;
        var film=t.Finale;
        yield return Until(()=>FreeToUse,9,"not busy");
        BeginTake();
        using var trace=Track();
        yield return Tap(Binding(GameAction.UseScroll));
        yield return Until(()=>film.Playing,1,"scroll starts on player command");
        if(!film.Playing)yield break;
        var m=film.Space;
        var eye=Camera.main;
        Note($"U {m.User.Foot} width={m.User.Width:F2} height={m.User.Ceiling:F2} orb={m.Orb:F2} axis={m.PlayerFace} focus={m.Focus}");
        Note($"B {m.Start} step={m.Step} width={m.Guard.Width:F2} height={m.Guard.Ceiling:F2} side={m.Slip} pin={m.Pin.Foot} depth={m.Depth:F3} height={m.Pin.Ceiling:F2} axis={m.Face} together={m.Together}");
        Check(film.HasSound,"music and foley");
        Check(film.JoinedHands&&film.Directing,"human arms and live camera");
        Check(InkboundSpace.Ground(m.Pin.Foot,out var foot,.37f)&&Vector3.Distance(foot,m.Pin.Foot)<.31f&&m.Depth<.26f,"legal pin");
        if(mode.StartsWith("relay"))
        {
            yield return Relay(film,eye);
            yield break;
        }
        if(mode=="takeTest")
        {
            while(film.Clock<3.4f)yield return null;
            Note($"capture ends at {film.Clock:F3}, corrections={film.AudioCorrections} sfx={GameAudio.SfxVolume} bgm={GameAudio.MusicVolume}");
            FinishTake();
            yield return Shot("reference");
            yield break;
        }
        float[] marks={.28f,.81f,1.38f,1.93f,2.64f,3.34f,4.32f,5.31f,6.38f,7.21f,8.39f,9.21f,9.62f,9.846f,10.15f,10.95f,11.71f,
            12.23f,13.4f,14.21f,14.88f,15.93f,16.48f,16.91f,17.18f,17.67f,18.18f,18.81f,19.46f,20.13f,20.94f,21.58f,22.31f,22.94f,
            23.37f,23.91f,24.47f,25.22f,26.48f,26.97f,27.42f,28.05f,28.83f,29.47f,30.07f,30.28f,31.13f,32.03f,
            32.92f,33.75f,34.54f,35.42f,36.13f,37.11f,37.78f,38.51f,39.13f,39.31f,39.47f,39.62f,40.11f,40.96f,41.58f,
            42.08f,42.52f,42.84f,43.16f,43.83f,44.64f,45.27f,45.66f,46.25f,47.32f,48.41f,50.76f,51.87f,52.82f,53.91f,54.67f,
            55.36f,56.08f,57.19f,58.61f,59.71f,60.52f,61.46f,62.48f,63.22f,64.38f,65.01f,65.86f,66.39f,67.33f};
        int index=0,cuts=0,old=-1,unlocked=0;
        float minimum=100,clock=0,worstGrip=0,axisGap=0;
        int handFrames=0;
        float priorShot=0,retreatTicks=0,retreatSeconds=0,duelTicks=0,duelSeconds=0;
        float peakRecoil=0,releaseClock=0;
        Vector3 releaseStart=default;
        float early=0,earlyAt=0,final=0,finalAt=0,poseClock=0;
        Vector3 priorMouth=default;
        // The normal probe coroutine also sees transient poses, after Update resets
        // the combat rig but before the Animator and final two-hand constraints.
        poseSample=()=>
        {
            if(!brush||!film)return;
            float t=film.Clock;
            if(t<=45.13f||t>=46.28f||poseClock>=t)return;
            if(poseClock>0)
            {
                float speed=Vector3.Distance(brush.Mouth,priorMouth)/Mathf.Max(.0167f,t-poseClock);
                if(speed>final){final=speed;finalAt=t;}
            }
            poseClock=t;
            priorMouth=brush.Mouth;
        };
        float lowChest=99,highChest=0,bristleError=0,restGap=99,buried=0,drift=0;
        Vector3 firstRest=default;
        Vector3 handoff=default;
        int walk=0;
        var map=InkPerforations.Current;
        while(film&&film.Playing&&!film.ReadyForVillage&&film.Clock<77)
        {
            clock=film.Clock;
            float seconds=Time.captureDeltaTime>0?Time.captureDeltaTime:Time.unscaledDeltaTime;
            if(priorShot>=10.18f&&clock<=11.64f){retreatTicks+=clock-priorShot;retreatSeconds+=seconds;}
            if(priorShot>=InkSwordRelay.Exit&&clock<=30.67f){duelTicks+=clock-priorShot;duelSeconds+=seconds;}
            priorShot=clock;
            if(clock>.3f&&clock<45&&brush.HandsBound)
            {
                worstGrip=Mathf.Max(worstGrip,brush.GripGap);
                handFrames++;
            }
            if(clock>39.5f&&clock<45.46f)
            {
                var closest=InkboundDisturbanceSource.Closest(brush.Heart,m.Impact,m.Impact+m.ForgeAxis*m.BladeSize);
                axisGap=Mathf.Max(axisGap,Vector3.Distance(closest,brush.Heart));
                var at=brush.Heart-m.Pin.Foot;
                lowChest=Mathf.Min(lowChest,at.y);
                highChest=Mathf.Max(highChest,at.y);
                if(clock>40.35f&&brush.brushTip)
                {
                    var point=brush.brushTip.position;
                    float floor=m.Pin.Foot.y;
                    var from=new Vector3(point.x,floor+.84f,point.z);
                    if(Physics.Raycast(from,Vector3.down,out var face,1.67f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                        face.normal.y>.45f&&face.collider.gameObject.isStatic)floor=face.point.y;
                    else if(InkboundSpace.Ground(new(point.x,floor,point.z),out var sample,1.16f))floor=sample.y;
                    float gap=Mathf.Abs(point.y-floor-.044f);
                    if(gap>bristleError){bristleError=gap;handoff=point;}
                }
            }
            if(clock>46.56f&&clock<50.22f&&brush.brushPivot)
            {
                var pivot=brush.brushPivot;
                var shaft=pivot.position+pivot.right*.0146f+pivot.up*.0124f;
                var hair=shaft+pivot.forward*1.29f;var heel=shaft-pivot.forward*.79f;
                float DistanceToDeck(Vector3 p,float radius)
                {
                    var sample=new Vector3(p.x,m.Pin.Foot.y,p.z);
                    float floor=sample.y;
                    if(Physics.Raycast(sample+Vector3.up*.84f,Vector3.down,out var surface,1.67f,Physics.DefaultRaycastLayers,
                       QueryTriggerInteraction.Ignore)&&surface.normal.y>.45f&&surface.collider.gameObject.isStatic)floor=surface.point.y;
                    else if(InkboundSpace.Ground(sample,out var point,1.16f))floor=point.y;
                    return p.y-floor-radius;
                }
                var x=DistanceToDeck(hair,.142f);var y=DistanceToDeck(heel,.078f);
                buried=Mathf.Max(buried,-Mathf.Min(x,y));
                if(clock>48.55f)
                {
                    if(restGap==99){firstRest=hair;restGap=0;}
                    restGap=Mathf.Max(restGap,Mathf.Max(Mathf.Abs(x),Mathf.Abs(y)));
                    drift=Mathf.Max(drift,(firstRest-hair).magnitude);
                }
            }
            if(clock>45.13f&&clock<46.28f&&clock>releaseClock)
            {
                if(releaseClock>0)
                {
                    peakRecoil=Vector3.Distance(brush.Mouth,releaseStart)/Mathf.Max(.0167f,clock-releaseClock);
                    if(peakRecoil>early){early=peakRecoil;earlyAt=clock;}
                }
                releaseClock=clock;
                releaseStart=brush.Mouth;
            }
            if(Controller.inputEnabled||elder.Active||(!h.IsDead&&Stock!=1))unlocked++;
            if(film.Shot!=old){old=film.Shot;cuts++;}
            float range=Vector3.Distance(film.Framing,eye.transform.position);
            if(clock>.1f)minimum=Mathf.Min(minimum,range);
            if(clock>13&&clock<39&&film.Shot!=5&&film.Shot!=14&&film.Shot!=16)
            {
                if(!InkboundSpace.Ground(elder.transform.position,out _,1.37f))walk++;
            }
            trace?.Read(clock,film.Shot);
            if(trace==null&&index<marks.Length&&clock>=marks[index])
            {
                if(index>=59&&index<=68)
                {
                    Vector3 fromAxis=brush.Heart-InkboundDisturbanceSource.Closest(brush.Heart,m.Impact,m.Impact+m.ForgeAxis*m.BladeSize);
                    Note($"at pin {brush.Heart-m.Pin.Foot} off={fromAxis.magnitude:F3} forward={Vector3.Dot(fromAxis,m.Face):F3}");
                }
                Note($"frame t={clock:F3} shot={film.Shot} at={film.Framing} range={range:F2} root={elder.transform.position} tip={brush.brushTip.position} mouth={brush.Mouth}");
                if(index==89)
                {
                    int doubles=0;
                    var planes=GeometryUtility.CalculateFrustumPlanes(eye);
                    foreach(var r in FindObjectsByType<Renderer>())
                    {
                        if(!r.enabled||!r.sharedMaterial||r.forceRenderingOff||!GeometryUtility.TestPlanesAABB(planes,r.bounds))continue;
                        var material=r.sharedMaterial;
                        string shader=material.shader.name;
                        if(shader.StartsWith("Project/InkboundTown/")||shader.Contains("Capillary"))continue;
                        var screen=eye.WorldToViewportPoint(r.bounds.center);
                        if(r.GetComponentInParent<DialoguePortraits>())doubles++;
                        Note($"remaining {r.transform.root.name}/{r.name} {material.name} {shader} at={r.bounds.center} viewport={screen}");
                    }
                    Check(doubles==0,"no dialogue stand-in in gameplay");
                }
                yield return Shot($"beat{index:00}-{film.Shot:00}");
                index++;
            }
            yield return null;
        }
        if(film)
        {
            Note($"clock={clock:F2}, arm departures={walk}, audioCues={film.AudioCorrections}, minDistance={minimum:F2}, cuts={cuts}, inkPeak={film.AbsorptionPeak}, spill={film.VisualOverflows}, crossings={map.Crossings}, tearPeak={map.Peak}, tearsLost={map.Overflow}");
            Check(retreatTicks>1.01f&&duelTicks>13.5f&&retreatTicks>=retreatSeconds*2&&duelTicks>=duelSeconds*2,
                $"measured retreat x{retreatTicks/retreatSeconds:F3}, resistance x{duelTicks/duelSeconds:F3}, audio corrections={film.AudioCorrections}");
            var crowd=film.Welcome;
            Check(crowd!=null,"responding townspeople");
            if(crowd!=null)
            {
                for(int i=0;i<crowd.People;i++)Note("person "+crowd.Who(i));
                Note($"gather {crowd.Front} arrived={crowd.Joined} atSite={crowd.Reached} maxError={crowd.SiteError:F2} moved={crowd.Walking} beat={crowd.FirstPair:F2} time={crowd.LatestArrival:F2} distance={crowd.Furthest:F2} step={crowd.LargestStep:F3} gap={crowd.ClosestPair:F2} fouls={crowd.Fouls} clap={crowd.Clapping} palms={crowd.PalmGap:F2} sounds={crowd.Sounds} smile={crowd.Expressions} voiced={crowd.VoiceAt:F2}");
                Check(crowd.Front>=3&&crowd.Joined>=3&&crowd.Reached>=3&&crowd.Walking>=2&&crowd.ClosestPair>.58f&&crowd.LargestStep<.396f&&crowd.Fouls==0,"walk-in paths");
                Note($"Clap samples {crowd.PalmSamples} palm opposition {crowd.Opposed:F3} facing in {crowd.Inward:F3} centres {crowd.CushionGap:F3} m bows {crowd.Saluting}");
                Check(crowd.PalmSamples>8&&crowd.Inward>.92f&&crowd.Opposed>.87f&&crowd.CushionGap<.14f,"palms meet, knuckles outward");
                Check(crowd.Sounds>=17&&crowd.Clapping>=4&&crowd.Expressions>=2&&crowd.PalmGap<.152f&&crowd.VoiceAt>0,"applause and response");
            }
            var river=film.River;
            Check(river.SwordForms==511&&river.Total>=140&&river.Joined==river.Currents&&river.Longest>4,
                $"formation forms={river.SwordForms} visible={river.Total} near={river.Close} joined={river.Joined}/{river.Currents} peak={river.Strips} draw={river.Draws} span={river.Longest:F2} rips={river.Pierced}");
            Check(river.Parried==8&&river.DeflectGap<.021f&&river.Blocked==18&&river.Missed==9&&river.Counterstrokes==1&&
                river.Reversed==6&&river.Shattered==1&&river.Returned==41,
                $"duel parry={river.Parried} offset={river.DeflectGap:F4} shield={river.Blocked} miss={river.Missed} counter={river.Counterstrokes} stop={river.Reversed} break={river.Shattered} out={river.Returned}");
            poseSample=null;
            Check(final>0&&final<9,$"continuous release rendered={final:F3}m/s at {finalAt:F3}s, coroutine={early:F3}m/s at {earlyAt:F3}s");
            Check(highChest-lowChest>.21f&&bristleError<.045f,$"chest {highChest:F3}→{lowChest:F3}, bristles {bristleError:F3}m at {handoff}");
            Check(restGap<.051f&&buried<.057f&&drift<.067f,$"fallen brush clearance={restGap:F3}, sink={buried:F3}, drift={drift:F3}");
            Check(axisGap>0&&axisGap<.275f,$"pinned torso through recoil and bow {axisGap:F3}m");
            Check(river.PinEvents==1&&river.PinError<.025f&&river.SkinGap<.41f&&river.BreathEvents==1,
                $"pin={river.PinEvents} tip={river.PinError:F3} torso gap={river.SkinGap:F3} cough={river.BreathEvents}");
            Check(film.Activations==1&&died==1&&Stock==0&&film.ReadyForVillage&&!film.Skipped,"single continuous ending without extra keys");
            Check(handFrames>40&&worstGrip<.028f,$"wrapped hands {handFrames} frames, worst phalanx error {worstGrip:F4}m");
            Check(river.PeakRain>=1100 && river.LostRain==0,$"suspended droplets {river.PeakRain}, lost {river.LostRain}");
            Check(unlocked==0&&film.VisualOverflows==0&&map.Overflow==0&&cuts>=22&&minimum>.29f,"controlled shot handoffs");
        }
        else Check(false,"sequence disappeared before observation");
        yield return Until(()=>Scene==VillageReturn.VillageScene&&!GM.IsLoading,55,"village return");
        yield return new WaitForSeconds(1.77f);
        yield return Shot("return");
        Check(FindObjectsByType<AudioListener>().Length==1&&!InkPerforations.Current&&FindObjectsByType<PlayerHealth>().Length==1,"scene cleanup");
    }
}
#endif
