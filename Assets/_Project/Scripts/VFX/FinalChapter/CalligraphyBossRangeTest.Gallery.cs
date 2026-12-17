using UnityEngine;
using UnityEngine.InputSystem;

// The existing range is the only entry point. No mock boss, town, inventory or victory state.
public sealed partial class CalligraphyBossRangeTest
{
    static readonly int[] Order={2,14,15,16,10,11,12,4,5,6,7,8,9,13,0,1};
    int page=-1;
    GameObject studio;
    InkboundBrushArts arts;
    InkboundFinale projection;
    InkboundSumi pigment;
    Quaternion homeRotation=Quaternion.identity;
    bool proximity,external;
    float evasiveness,hintUntil;
    public int PracticeStroke=>page>=0?Order[page]:Order[0];
    public bool CitySelected=>studio;
    public InkboundFinale Projection=>projection;

    bool StudioKeys(Keyboard k)
    {
        if(projection&&!projection.Playing){StopTest();return true;}
        if(k==null||GameUI.OverlayOpen||Time.timeScale<=0)return studio;
        if(k.f10Key.wasPressedThisFrame){if(Running)StopTest();return true;}
        if(studio&&k.f8Key.wasPressedThisFrame)StopTest();
        if(SkillAimCancellation.IsAiming)return studio;
        if(k.f9Key.wasPressedThisFrame||k.f5Key.wasPressedThisFrame)
        {
            Project(k.f9Key.wasPressedThisFrame);return true;
        }
        bool next=k.f6Key.wasPressedThisFrame||(studio&&k.downArrowKey.wasPressedThisFrame);
        bool again=k.f7Key.wasPressedThisFrame||(studio&&k.upArrowKey.wasPressedThisFrame);
        if(next||again)
        {
            int move=k.shiftKey.isPressed?-1:1;
            Pick(next?(page<0?(move<0?Order.Length-1:0):(page+move+Order.Length)%Order.Length):Mathf.Max(0,page));
            return true;
        }
        if(!studio)return false;
        if(!projection&&player&&Time.time-lastDamage>=healAfterSeconds)player.HealFull();
        if(!projection&&Boss&&Boss.Vanished&&Time.time-Boss.VanishedAt>=5)Pick(page);
        return true;
    }

    bool OpenStudio()
    {
        if(projection)
        {
            // A replay can be requested on any frame. Keep the sole brush rig on the
            // actor until we actually leave this mode (Destroy is deferred to frame end).
            projection.CloseProjection();
            projection.enabled=false;
            Destroy(projection);
            projection=null;
        }
        if(!studio)
        {
            StartTest();
            if(!Running||!Boss||!player)return false;
            external=Boss.externallySequenced;
            proximity=Boss.proximityWaveEnabled;
            evasiveness=Boss.dodgeChance;
            Boss.externallySequenced=true;
            Boss.dodgeChance=0;
            studio=new GameObject("試筆 • 故城");
            studio.transform.SetParent(transform,false);
            studio.AddComponent<InkboundTownInkSettings>();
            studio.AddComponent<InkboundTownSweepDissolve>();
            pigment=studio.AddComponent<InkboundSumi>();
            pigment.Observe(Boss,player);
            arts=Boss.gameObject.AddComponent<InkboundBrushArts>();
            arts.Bind(Boss,player,studio.transform);
        }
        if(!player||!Boss||player.IsDead){StopTest();return false;}
        CancelPlayerSkills();
        Boss.GetComponent<TetherThrownMotion>()?.Interrupt();
        Boss.CancelCast();
        Boss.ResetPracticeActor();
        Boss.StartBattle(player,true);
        player.HealFull();
        pigment.Clear();
        pendingNext=pendingReplay=false;
        return true;
    }

    // Place the demonstrator inside the selected move's band, in view even from a remote dummy.
    // Leave the player's current position and camera bearing untouched.
    void SetMark(float distance)
    {
        var origin=player.transform.position;
        origin.y=player.FeetY;
        var face=InkboundStage.Planar(Camera.main?Camera.main.transform.forward:player.transform.forward,Vector3.forward);
        // A slight diagonal keeps the player's back from masking the tip and both hands.
        face=Quaternion.AngleAxis(Mathf.Lerp(-29,-14,Mathf.InverseLerp(2,8,distance)),Vector3.up)*face;
        for(int j=0;j<9;j++)
        {
            var dir=Quaternion.AngleAxis(45*((j+1)/2)*(j%2==0?1:-1),Vector3.up)*face;
            if(!InkboundSpace.Ground(origin+dir*distance,out var foot,.35f))continue;
            Boss.transform.SetPositionAndRotation(foot,Quaternion.LookRotation(-dir));
            return;
        }
        Boss.transform.SetPositionAndRotation(spawnPosition,homeRotation);
    }

    void Pick(int index)
    {
        if(!OpenStudio())return;
        page=Mathf.Clamp(index,0,Order.Length-1);
        int id=PracticeStroke;
        var art=InkboundBrushArts.Library[id];
        SetMark(Mathf.Clamp((art.near+art.far)*.51f,2.42f,8.2f));
        if(!Boss.CastEncounterSkill(id))StopTest();
    }
    void Project(bool fromBurst)
    {
        if(!OpenStudio())return;
        SetMark(5.64f);
        projection=studio.AddComponent<InkboundFinale>();
        hintUntil=Time.unscaledTime+3.1f;
        if(!projection.Project(player,Boss,fromBurst))StopTest();
    }
    void CloseStudio()
    {
        if(!studio)return;
        if(projection)projection.CloseProjection();
        projection=null;
        if(Boss)
        {
            Boss.CancelCast();
            Boss.TownArts=null;
            Boss.externallySequenced=external;
            Boss.proximityWaveEnabled=proximity;
            Boss.dodgeChance=evasiveness;
        }
        if(arts){arts.enabled=false;Destroy(arts);}
        arts=null;
        studio.SetActive(false);
        Destroy(studio);
        studio=null;
        pigment=null;
    }

    void StudioPanel()
    {
        if(projection)
        {
            if(Time.unscaledTime<hintUntil)
                GameUI.Shadowed(new Rect(8,Screen.height-61,Screen.width-40,32),
                    "靶場試映　 F9 從破卷重播　 F10 停止",GameUI.SmallRight,Color.white);
            return;
        }
        float x=Screen.width-322,top=78;
        float h=menuOpen?232:190;
        var rect=new Rect(x,top,305,h);
        GameUI.Panel(rect);
        var label=studio?$"故城筆法   {page+1:00} / {Order.Length}   {InkboundBrushArts.Library[PracticeStroke].title}":"遊墨行者　／　靶場";
        GUI.Label(new Rect(x,top+9,305,28),label,GameUI.Center);
        GUI.Label(new Rect(x+15,top+43,285,24),"F6  下一招　　 Shift + F6  上一招",GameUI.Small);
        GUI.Label(new Rect(x+15,top+69,285,24),"F7  重播本招　  F10  停止測試",GameUI.Small);
        GUI.Label(new Rect(x+15,top+95,285,24),"F5  展卷全段　  F9  破卷起播",GameUI.Small);
        GUI.Label(new Rect(x+15,top+121,285,24),Running&&!studio?"F8  測試選單　 ↑ 重播　↓ 換招":"F8  第一階段與畫中世界",GameUI.Small);
        GUI.Label(new Rect(x+15,top+147,285,24),"K    靶場按鍵設定",GameUI.Small);
        if(!menuOpen)return;
        if(GUI.Button(new Rect(x+13,top+179,139,34),"第一階段重置"))StartTest();
        if(GUI.Button(new Rect(x+157,top+179,135,34),"停止測試"))StopTest();
    }
}
