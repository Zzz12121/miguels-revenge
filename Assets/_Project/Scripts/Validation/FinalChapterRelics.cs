#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System.Collections;
using UnityEngine;

/// Optical checks use the real town lighting, player camera and a second close lens.
public sealed partial class FinalChapterProbe
{
    IEnumerator Relics()
    {
        yield return PrepareTown(false);
        OpenView();
        var drop=UnknownScrollPickup.Current;
        yield return new WaitForSecondsRealtime(1);
        var model=drop?drop.GetComponentInChildren<InkManuscript>():null;
        Check(model&&model.unfurl&&Mathf.Abs(model.Opened-.078f)<.003f,"physical folded manuscript");
        if(!model)yield break;
        Plate("item-00",drop.transform.position,new Vector3(.29f,.63f,-.37f),39);
        yield return Pickup();
        var platform=new Vector3(-39.86f,2.45f,2.67f);
        Move(P,new Vector3(-39.86f,.15f,.32f),0,8);
        var prefab=Resources.Load<GameObject>("FinalChapter/BoundScroll");
        var scroll=Instantiate(prefab).GetComponent<InkManuscript>();
        scroll.transform.SetPositionAndRotation(platform,Quaternion.Euler(-63,0,0));
        for(int j=0;j<17;j++)
        {
            scroll.Sample(j*.125f,j*.019f);
            yield return null;
            if(j%2==0)Plate("item-"+(j+1).ToString("00"),platform,new Vector3(.164f,.416f,-.986f),36);
        }
        Check(scroll.Opened>.795f&&scroll.seal.localScale.x<.01f,$"clip duration {scroll.unfurl.length:F3} open {scroll.Opened:F3}");
        Destroy(scroll.gameObject);
        yield return null;
        using var fleet=new InkBladeBatch();
        using var trails=new InkStripBatch(transform,"QA • wet and dry",42153,7);
        var eye=Camera.main;
        int valid=0;
        for(int i=0;i<9;i++)
        {
            var solid=fleet.ShapeAt(i);
            var distant=fleet.ShapeAt(i,true);
            if(!solid||!distant)continue;
            if(Mathf.Abs(solid.bounds.max.z-1)<.011f&&Mathf.Abs(distant.bounds.max.z-1)<.011f&&
                solid.bounds.min.z<-.11f&&solid.triangles.Length>10000&&distant.triangles.Length<1100)valid++;
        }
        Check(valid==9,$"nine distinct high and low forms {valid}");
        for(int k=0;k<2;k++)
        {
            fleet.Begin();
            for(int i=0;i<9;i++)
                fleet.Present(i,platform+Vector3.up*.676f+Vector3.right*((i-4)*.452f),
                    InkBladeBatch.Banking(Vector3.up,Vector3.back,21),i==8?1.207f:1,k!=0);
            fleet.Submit();
            Plate("blade-set-"+k,platform,new Vector3(.13f,.094f,-3.417f),41);
            yield return null;
        }
        for(int i=0;i<9;i++)
        {
            fleet.Begin(.126f);
            fleet.Present(i,platform+Vector3.right*.309f,(InkBladeBatch.Banking(Vector3.right+Vector3.up*.38f,Vector3.back,32)),1.33f);
            fleet.Submit();
            Plate("blade-"+i,platform-Vector3.right*.112f-Vector3.up*.129f,new Vector3(.223f,.107f,-1.92f),39);
            yield return null;
        }
        InkBladeBatch.Flight[] pair={new(0,.2881f),new(4,.671f)};
        float span=0;
        int max=0,over=0;
        float now=0,next=0;
        int shot=0;
        while(now<5.53f)
        {
            fleet.Begin();
            trails.Begin(eye);
            for(int i=0;i<2;i++)
            {
                float t=now*(i==0?2.27f:1.91f)+Mathf.PI*i;
                Vector3 tip=platform+new Vector3(2.254f*Mathf.Sin(t),.23f+1.237f*Mathf.Sin(t*1.783f),2.4f*Mathf.Cos(t));
                Vector3 heading=new Vector3(2.254f*Mathf.Cos(t),2.21f*Mathf.Cos(t*1.783f),-2.4f*Mathf.Sin(t));
                pair[i].Sail(fleet,trails,now,tip,heading,1.327f,63+29*Mathf.Sin(t*3),1.25f);
                span=Mathf.Max(span,pair[i].Span);
            }
            trails.Submit();
            fleet.Submit();
            over+=trails.Overflow+fleet.Overflow;
            max=Mathf.Max(max,trails.Count);
            if(now>=next)
            {
                Plate($"track-{shot:00}",platform,new Vector3(-.783f,.63f,-4.572f),56);
                yield return Shot($"game-{shot++:00}");
                next+=.321f;
            }
            yield return null;
            now+=Mathf.Min(Time.deltaTime,.093f);
        }
        Check(span>3.5f&&over==0&&max>212,$"two blades, span={span:F2}, peak={max}, overflow={over}");
        ReleaseView();
    }
}
#endif
