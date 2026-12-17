#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System.Collections;
using UnityEngine;

// Replay individual skills with normal game rendering and a second off-axis camera.
// Player and actor are positioned by the probe only. Casting, particles and time use live game state.
public sealed partial class FinalChapterProbe
{
    IEnumerator InspectBrush()
    {
        yield return PrepareTown(false);
        var t=Town;
        var boss=t.elder;
        var s=InkboundSumi.Current;
        inkWorld=FindAnyObjectByType<InkPigmentWorld>();
        Check(s!=null&&inkWorld!=null,"Sumi and world");
        P.SetPracticeProtection(this,true);
        var origin=new Vector3(-39.8f,.10f,-6);
        Move(P,origin,0,8);
        t.BeginFight();
        boss.CancelCast();
        t.enabled=false;
        boss.proximityWaveEnabled=false;
        t.agent.isStopped=true;
        yield return new WaitForSecondsRealtime(.3f);
        yield return Until(()=>!StoryDialogue.Active && FreeToUse,35,"elder story",true);
        OpenView();
        bool all=mode=="library"||mode=="forms", wet=false;
        if(all)BeginTake();
        int maxPatches=0;
        foreach(int index in mode is "shorts" or "brushSpike"?new[]{14,15,16}:mode=="giant"?new[]{9}:mode=="wyrm"?new[]{4}:mode=="forms"?new[]{2,10,11,12,6}:all?new[]{-1,14,15,16,0,1,2,4,5,6,7,8,10,11,12,9}:new[]{-1,1,6,2})
        {
            boss.CancelCast();
            if(index==9)origin=new Vector3(41,.1f,21);
            float distance=index==14?2.49f:index==15?3.59f:index==16?1.96f:index<0?2.45f:index==2?3:index is 7 or 10 or 11?4.4f:index==9?10:7.8f;
            Move(P,origin,0,8);
            var actor=origin+Vector3.forward*distance;
            t.agent.Warp(actor);boss.transform.SetPositionAndRotation(actor,Quaternion.Euler(0,180,0));
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.35f);
            bool spike=mode=="brushSpike";
            Time.timeScale=take!=null||spike?1:all?.78f:.46f;
            float savedStep=Time.captureDeltaTime;
            float beforeSkip=-1,afterSkip=-1;
            int oldTests=boss.TownArts.Tests;
            Check(boss.CastEncounterSkill(index<0?2:index,index<0),"start "+index);
            float time=Time.time, next=index<0?.16f:.28f;
            int frame=0;
            float step=index>=14?.084f:index<0?.109f:index==1?.128f:index==9?.431f:index==2?.153f:index==4?.193f:index==11?.067f:index==6?.154f:.138f;
            while((boss.IsCasting||Time.time-time<.88f)&&Time.time-time<(index==9?70f:24f))
            {
                float sec=Time.time-time;
                if(spike)
                {
                    if(beforeSkip<0 && sec>=InkboundBrushArts.Library[index].lead-.067f)
                    {
                        beforeSkip=sec;
                        Time.captureDeltaTime=.246f;
                    }
                    else if(beforeSkip>=0 && afterSkip<0)
                    {
                        afterSkip=sec;
                        Time.captureDeltaTime=savedStep;
                    }
                }
                wet|=inkWorld.VolumeActive;
                maxPatches=Mathf.Max(maxPatches,s.InkPatches);
                if(!spike&&sec>=next&&frame<18)
                {
                    string label=$"{index+1:00}-{frame++:00}";
                    var centre=origin+Vector3.forward*(distance*.53f)+Vector3.up*(index==9?3.5f:1.37f);
                    float far=index==9?16:distance*.932f+2;
                    var side=new Vector3(Mathf.Min(far*.77f,3.415f),far*.35f,-far*.71f);
                    if(index==4)
                    {
                        var rig=boss.TownArts.Dragon;
                        if(rig.Visible)
                        {
                            centre=rig.Snout;
                            side=new Vector3(2.83f,1.72f,-3.4f);
                        }
                    }
                    if(index==9)side=new Vector3(-10.2f,3.21f,-7.86f);
                    Plate(label+"a",centre,side,distance<5?42:55);
                    Note($"{label} t={sec:F2} live={s.Living} marks={s.InkPatches} tip={s.StrokeCount} volume={inkWorld.VolumeActive}");
                    yield return Shot(label+"b");
                    next+=step;
                }
                yield return null;
            }
            if(spike)
            {
                Time.captureDeltaTime=savedStep;
                Check(beforeSkip>0 && afterSkip-beforeSkip>.22f,$"forced step {beforeSkip:F3} -> {afterSkip:F3}");
            }
            if(index>=14)
            {
                var shortArt=boss.TownArts;
                float when=shortArt.LastContact;
                int touches=shortArt.Tests-oldTests;
                var data=InkboundBrushArts.Library[index];
                Note($"short {index} committed {shortArt.CommittedAt:F3}s touch {when:F3}s x{touches} reach {shortArt.LastReach:F2} speed {shortArt.LastSpeed:F2} turn {shortArt.LastTurn:F2} shift={(boss.transform.position-actor).magnitude:F3}");
                Check(shortArt.ShortFormReady&&when>=data.lead&&when<data.lead+data.active+.096f&&touches==1&&shortArt.LastTurn<.1f,"one contact in the drawn swing");
            }
            if(index==9)Check(Mathf.Abs(P.FeetY)<1&&s.InkPatches>0,"street intact after slam");
            Check(!boss.IsCasting,$"exit skill {index} duration {Time.time-time:F3}");
            Time.timeScale=1;
            yield return new WaitForSeconds(.45f);
            yield return Shot($"{index+1:00}-residue");
            Note($"marks={s.InkPatches} overflow={s.Overflows} strokes={s.StrokeCount} spills={s.SpillCount} drips={s.Drips} peakVerts={s.PeakVertices} trail={s.Longest:F3}");
        }
        var art=boss.TownArts;
        Check(art && art.Overflow==0,$"town attacks hits={art?.Receipts}/{art?.Tests} contactsThroughPaint={art?.ThroughPaint} signals={art?.Waves}, verts={art?.PeakVertices}");
        Check(s.StrokeCount>0&&s.SpillCount>0&&maxPatches>0&&s.Overflows==0,$"live ink maxMarks={maxPatches} wet={wet}");
        Check(s.Issued>0&&s.PeakDrops>0&&s.Overflows==0,$"free particles issued={s.Issued} peak={s.PeakDrops} lost={s.Overflows}");
        boss.CancelCast();
        yield return new WaitForSeconds(.18f);
        if(all)
        {
            Check(InkFoley.Played>=10&&InkFoley.Missing==0&&InkFoley.Peak<=7,
                $"foley {InkFoley.Played} strokes={InkFoley.Heard:X} small={InkFoley.Silk} exit={InkFoley.Paper} simultaneous={InkFoley.Peak} unavailable={InkFoley.Missing}");
        }
        Check(s.Living==0&&s.InkPatches==0,"spell cleanup");
        ReleaseView();
        P.SetPracticeProtection(this,false);
    }
}
#endif
