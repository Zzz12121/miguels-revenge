#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// Rehearse crossings on the shipped town layout. Every pass starts outside the
/// target and crosses under actual keyboard locomotion, including the chess players.
public sealed partial class FinalChapterProbe
{
    readonly struct MarketPass
    {
        public readonly string id;
        public readonly Vector3 centre,direction,angle;
        public readonly string[] parts;
        public readonly float start,end;
        public MarketPass(string id,Vector3 centre,Vector3 direction,Vector3 angle,float start,float end,params string[] parts)
        {this.id=id;this.centre=centre;this.direction=direction;this.angle=angle;this.parts=parts;this.start=start;this.end=end;}
    }

    static IEnumerable<MarketPass> MarketStops()
    {
        var enter=Vector3.left;
        yield return new("drapery",new(-45.15f,1.21f,-10.35f),enter,new(1.583f,.373f,-.369f),
            2.42f,1.87f,"draped rack M_IT_Linen","draped rack M_IT_BrushTimber");
        yield return new("wares",new(-43.68f,.943f,-13.49f),enter,new(1.277f,.838f,1.24f),
            2.18f,2.368f,"Basket0","Counter0","PlantedVessel M_IT_Ceramic","fabric bolt M_IT_Linen");
        yield return new("leaf",new(-43.275f,1.27f,-8.85f),enter,new(2.096f,.87f,1.132f),
            1.86f,1.88f,"Bamboo","Planter");
        yield return new("bench",new(-42.67f,.719f,-5.28f),enter,new(1.437f,.597f,1.474f),
            2.04f,1.83f,"Seat","Tea");
        yield return new("stool",new(-46.883f,.783f,-6.34f),enter,new(1.31f,.821f,-1.858f),
            1.94f,3.655f,"Complete_stool","Complete_table");
        yield return new("shelf",new(-50.9f,1.28f,-10.4f),Vector3.forward,new(3.03f,.46f,-.616f),
            1.94f,1.077f,"Complete_shelf");
        yield return new("curtain",new(-48.50f,1.76f,14.7f),enter,new(-2.113f,-.107f,.437f),
            1.72f,1.594f,"Hanging_linen_and_crossbar M_IT_Linen");
        yield return new("steamer",new(-33.601f,1.024f,-9.47f),Vector3.forward,new(-2.88f,.912f,-.683f),
            2.136f,1.987f,"Complete_steamer M_IT_BrushTimber","Complete_steamer M_IT_Linen");
        yield return new("wine",new(-33.35f,.658f,-.1f),Vector3.forward,new(-2.24f,.796f,-.852f),
            2.07f,1.964f,"Covered_wine_vessel M_IT_Ceramic","Covered_wine_vessel M_IT_V3_Folded");
        yield return new("chess",new(53.664f,.964f,43),Vector3.forward,new(-3.136f,.729f,.906f),
            3.06f,3.088f,"ChessFurniture M_IT_BrushTimber","ChessFurniture M_IT_Paper",
            "ChessFurniture M_IT_Ceramic","ChessFurniture M_IT_ContourInk","Chess elder");
        yield return new("post",new(-45.35f,1.12f,-11.435f),enter,new(1.518f,.53f,.425f),
            2.12f,1.98f,"draped rack M_IT_BrushTimber","draped rack M_IT_Linen");
        yield return new("screen",new(23.96f,1.45f,-21.45f),Vector3.right,new(1.567f,.143f,.713f),
            1.879f,1.98f,"WindowWing");
        yield return new("counter",new(23.945f,.838f,-26.49f),Vector3.right,new(1.924f,.58f,-.949f),
            1.77f,1.956f,"CounterWing");
    }

    IEnumerator MarketContacts(InkboundEcho[] echoes)
    {
        var rows=new List<string>{"pass\tpart\tworld position\tmoved (m)\tlive samples\ttouched\treturned\tpose bakes"};
        var all=FindObjectsByType<Renderer>().Where(r=>r.GetComponentInParent<InkboundEcho>()).ToArray();
        // One path passes the elder while heading toward the drape. Isolate interaction
        // from the persistent introduction and combat for these prop-only measurements.
        var dialogue=FindAnyObjectByType<InkboundStoryBeats>();
        if(dialogue)dialogue.enabled=false;
        Town.enabled=false;
        int index=0;
        foreach(var test in MarketStops())
        {
            string label=$"{index++:00}-{test.id}";
            var focus=test.centre;
            var axis=test.direction;
            Vector3 origin=focus-axis*test.start;
            origin.y=.206f;
            Move(P,origin,Quaternion.LookRotation(axis).eulerAngles.y,9);
            SetDetail(focus,test.angle);
            yield return new WaitForSeconds(.666f);
            var targets=new List<InkboundEcho>();
            foreach(string key in test.parts)
            {
                if(key=="Chess elder")
                {
                    var live=echoes.Where(e=>e.name==key).ToArray();
                    Check(live.Length==2,"two living chess players");
                    targets.AddRange(live);continue;
                }
                var closest=all.Where(r=>r.name.Contains(key)&&(r.bounds.center-focus).sqrMagnitude<4)
                    .OrderBy(r=>(r.bounds.center-focus).sqrMagnitude).FirstOrDefault();
                Check(closest,$"{label} expected target {key}");
                if(closest)targets.Add(closest.GetComponentInParent<InkboundEcho>());
            }
            var affected=targets.Distinct().ToArray();
            var contact=affected.Select(t=>t.Contacts).ToArray();
            var returned=affected.Select(t=>t.Returned).ToArray();
            var bakes=affected.Select(t=>t.SkinBakes).ToArray();
            var positions=affected.Select(t=>t.transform.position).ToArray();
            var maximum=new float[affected.Length];
            var samples=new int[affected.Length];
            InkShot(label+"-a",focus,test.angle);
            float when=Time.time;
            float progress=-test.start;
            int next=0,concurrent=0,overflow=0;
            int left=0,right=0;
            var chessCup=test.id=="chess"?affected.FirstOrDefault(e=>e.name.Contains("Ceramic")):null;
            var west=new Bounds(new Vector3(53.30f,.946f,42.7f),Vector3.one*.186f);
            var east=new Bounds(new Vector3(54.70f,.946f,43.2f),Vector3.one*.186f);
            var stops=test.id=="chess"?new[]{-1.05f,-.36f,.18f,.925f,1.56f}:new[]{-.36f,.097f,.474f,1.04f};
            Time.timeScale=.45f;
            Press(Key.W);
            while(Time.time-when<2.63f)
            {
                progress=Vector3.Dot(P.transform.position-focus,axis);
                if(progress>test.end)Press();
                if(next<stops.Length&&progress>=stops[next])
                {
                    InkShot(label+"-"+(char)('b'+next),focus,test.angle);
                    next++;
                }
                int current=0;
                for(int k=0;k<affected.Length;k++)
                {
                    var t=affected[k];
                    maximum[k]=Mathf.Max(maximum[k],t.Offset);
                    samples[k]=Mathf.Max(samples[k],t.LiveSamples);
                    if(t.Offset>.015f)current++;
                }
                if(chessCup)
                {
                    left=Math.Max(left,chessCup.MovedIn(west));
                    right=Math.Max(right,chessCup.MovedIn(east));
                }
                concurrent=Math.Max(concurrent,current);
                overflow=Math.Max(overflow,inkWorld.CapacityDrops);
                if(progress>=test.end && Controller.CurrentSpeed<.01f)break;
                yield return null;
            }
            Press();
            yield return new WaitForSeconds(.235f);
            InkShot(label+"-g",focus,test.angle);
            if(test.id=="shelf")
            {
                // The solid end wall meets the last plank. Leave the shelf sideways,
                // still under movement controls, then measure the recovered wood.
                Press(Key.D);
                float until=Time.time+.67f;
                while(P.transform.position.x<focus.x+1.961f&&Time.time<until)yield return null;
                Press();
                Check(P.transform.position.x>focus.x+1.65f,"emerged at the open side of the shelf");
            }
            Time.timeScale=1;
            Check(progress>test.end-.12f&&next==stops.Length,$"{label} through {progress+test.start:F2}m");
            if(chessCup)Check(left>0&&right==0,$"individual cups near={left} far={right}");
            Check(concurrent>=(test.id=="chess"?4:1)&&overflow==0,$"{label} simultaneous dispersals {concurrent}, overflows={overflow}");
            yield return new WaitForSeconds(.51f);
            InkShot(label+"-h",focus,test.angle);
            yield return new WaitForSeconds(2.18f);
            InkShot(label+"-i",focus,test.angle);
            for(int k=0;k<affected.Length;k++)
            {
                var t=affected[k];
                bool skin=t.name=="Chess elder";
                int painted=t.Contacts-contact[k],gone=t.Returned-returned[k],poses=t.SkinBakes-bakes[k];
                rows.Add($"{label}\t{t.name}\t{t.Bounds.center}\t{maximum[k]:F4}\t{samples[k]}\t{painted}\t{gone}\t{poses}");
                if(test.id=="drapery"&&t.name.Contains("BrushTimber"))
                {
                    Check(maximum[k]<.003f&&samples[k]==0&&!t.Active,"unaffected posts outside fabric contact");
                    continue;
                }
                Check(maximum[k]>.018f && samples[k]>0 && painted>0 && gone>0 && !t.Active && t.Offset<.01f &&
                    (skin?poses>3:Vector3.Distance(positions[k],t.transform.position)<.015f),
                    $"{label} {t.name} {maximum[k]:F3}m live={samples[k]} hit={painted} returned={gone} wet={t.Active} bakes={poses}");
            }
            File.WriteAllLines(Path.Combine(folder,"market.tsv"),rows);
        }
        Town.enabled=true;
        if(dialogue)dialogue.enabled=true;
    }

    // Render an unaltered second URP camera in the recorded Game View. Never compiled into release.
    void SetDetail(Vector3 at,Vector3 offset,float angle=39)
    {
        if(take==null||!inspection)return;
        inspection.fieldOfView=angle;
        inspection.transform.SetPositionAndRotation(at+offset,Quaternion.LookRotation(-offset));
        inspection.enabled=true;
    }
    void OnGUI()
    {
        if(take==null||!inspection||!inspection.enabled||!paper||Event.current.type!=EventType.Repaint)return;
        float w=Screen.width*.393f;
        Rect r=new(Screen.width-w-23,22,w,w*9/16);
        GUI.depth=-10000;
        var old=GUI.color;
        GUI.color=new Color(.08f,.072f,.063f,.866f);
        GUI.DrawTexture(new Rect(r.x-4,r.y-4,r.width+8,r.height+8),Texture2D.whiteTexture);
        GUI.color=Color.white;
        GUI.DrawTexture(r,paper);
        GUI.color=old;
    }
}
#endif
