#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System.Collections;
using UnityEngine;

public sealed partial class FinalChapterProbe
{
    IEnumerator Breath()
    {
        yield return PrepareTown(false);
        var town=Town;
        town.enabled=false;
        var settings=InkboundTownInkSettings.Current;
        Check(settings&&settings.Sources!=null,"town surfaces sampled");
        var map=settings.Sources;
        var eye=Camera.main;
        var orbit=Orbit;
        var prefab=Resources.Load<GameObject>("FinalChapter/BoundScroll");
        var manuscript=Instantiate(prefab).GetComponent<InkManuscript>();
        OpenView();
        int j=-1;
        foreach(var station in new[]{new Vector3(-39.8f,.14f,-9),new Vector3(-1.3f,2.555f,-22),new Vector3(28,.23f,-24)})
        {
            j++;
            float yaw=j==0?0:j==1?180:90;
            Move(P,station,yaw,9);
            yield return new WaitForSecondsRealtime(.56f);
            yield return Until(()=>!StoryDialogue.Active&&FreeToUse,16,"camera clear",true);
            Vector3 from=P.transform.position-Vector3.up;
            Vector3 face=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            Vector3 target=from+face*.72f+Vector3.up*1.58f;
            manuscript.transform.SetPositionAndRotation(target,Quaternion.LookRotation(face)*Quaternion.Euler(-61,0,0));
            using var breath=new InkConfluence(transform,from);
            bool full=true;
            string census="";
            foreach(InkboundTributaries.Kind source in System.Enum.GetValues(typeof(InkboundTributaries.Kind)))
            {
                int n=map.Sources(source);
                census+=$"{source}={n} ";
                full&=n>0;
            }
            Check(full,$"sources {breath.Feeds}/{map.Known} {census}");
            float h=j==2?1.065f:2.15f;
            breath.MaximumSize=j==2?.613f:1.46f;
            int shot=0;
            var marks=new[]{.16f,1.02f,1.88f,2.41f,3.47f,4.25f,5.47f,6.24f,7.81f,8.62f,9.24f,9.611f,9.797f,9.87f,10.221f,10.91f};
            float t=0;
            while(t<11.4f)
            {
                t+=Mathf.Min(.081f,Time.deltaTime);
                float rise=InkGesture.Gate(t,1.81f,7);
                var p=target+Vector3.up*(h*rise);
                manuscript.transform.position=target;
                manuscript.Sample(t,.21f*rise,1-InkGesture.Gate(t,4.6f,6.14f));
                breath.Paint(eye,t,p);
                if(shot<marks.Length&&t>=marks[shot])
                {
                    Vector3 offset=j==0?new Vector3(.36f,.931f,-4.21f):j==1?new Vector3(3.08f,2.17f,5.37f):new Vector3(1.687f,.317f,1.57f);
                    if(shot==6&&j==1)offset=new(9.337f,7.54f,11.29f);
                    if(shot==7&&j==0)offset=new(18,23,31);
                    Plate($"at{j}-{shot:00}",p,offset,55);
                    yield return Shot($"play{j}-{shot:00}");
                    shot++;
                }
                yield return null;
            }
            Check(breath.Peak>1000&&breath.Overflow==0,$"birth overflow={breath.Overflow} peak={breath.Peak}");
            breath.Hide();
            settings.SetPainting(Vector3.zero,0,0);
        }
        if(orbit)orbit.enabled=true;
        ReleaseView();
        Destroy(manuscript.gameObject);
    }
}
#endif
