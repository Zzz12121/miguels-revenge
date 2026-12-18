using UnityEngine;
using static InkGesture;

public sealed partial class InkboundFinale
{
    public InkWelcome Welcome {get;private set;}
    const string AlarmLine = "不好……這一筆，收不住了！", CheersLine = "恭　喜";
    const float AlarmStart = 10.174f, AlarmEnd = 11.978f;
    AudioSource speech;
    bool warned, congratulated;
    GUIStyle congratulation,meaning,alarm;
    Font captionFace;

    void Gather(float dt)
    {
        if (Skipped)
        {
            Welcome?.DismissCat();
            return;
        }
        float film = FilmSeconds(Clock);
        if (!warned && film >= AlarmStart && film < AlarmEnd)
        {
            warned = true;
            DialogueVoice.PlayCue(painting.gameObject, ref speech, AlarmLine);
        }
        if(practice||FarewellTime<=0)return;
        if(Welcome==null)
        {
            Welcome=new InkWelcome(Space,shots.Eye);
            if(townInk&&townInk.farewellCat)
                Welcome.BringCat(townInk.farewellCat,hero.transform,painting);
        }
        Welcome.Step(FarewellTime,dt);
        if (!congratulated && Welcome.VoiceAt >= 0f && FarewellTime >= Welcome.VoiceAt)
        {
            congratulated = true;
            DialogueVoice.PlayCue(painting.gameObject, ref speech, CheersLine);
        }
        shots.People=Welcome;
    }
    void FreeWelcome()
    {
        paperWind?.Dispose();paperWind=null;
        Welcome?.Dispose();
        Welcome=null;
        if(captionFace)Destroy(captionFace);
        congratulation=meaning=alarm=null;
    }
    void Caption()
    {
        if(Skipped)return;
        float captionTime=FilmSeconds(Clock);
        if(captionTime>AlarmStart&&captionTime<AlarmEnd)
        {
            alarm??=new GUIStyle(GameUI.Center){fontStyle=FontStyle.Normal};
            float fit=Mathf.Clamp(Screen.height/1080f,.69f,1.58f);
            alarm.fontSize=Mathf.RoundToInt(37*fit);
            var line=new Rect(0,Screen.height-141f*fit,Screen.width,53*fit);
            Text(line,AlarmLine,alarm,Pulse(captionTime,AlarmStart,10.346f,11.733f,AlarmEnd));
        }
        if(practice||Welcome==null||Welcome.VoiceAt<0)return;
        float age=FarewellTime-Welcome.VoiceAt;
        if(age<0||age>4.94f)return;
        if(congratulation==null)
        {
            // In Unity 6 TextCore cannot open a missing first face even when the list has fallbacks.
            var installed=Font.GetOSInstalledFontNames();
            foreach(string family in new[]{"Yu Mincho","游明朝","Noto Serif CJK JP","Hiragino Mincho ProN",
                "Yu Gothic","游ゴシック","MS Gothic","ＭＳ ゴシック","Noto Serif TC","DFKai-SB","標楷體","Microsoft JhengHei"})
            {
                if(System.Array.IndexOf(installed,family)<0)continue;
                var f=Font.CreateDynamicFontFromOSFont(family,48);
                if(!f)continue;
                if(f.HasCharacter('お')&&f.HasCharacter('で')&&f.HasCharacter('う'))
                {
                    captionFace=f;
                    break;
                }
                Destroy(f);
            }
            congratulation=new GUIStyle(GameUI.Center){font=captionFace,fontStyle=FontStyle.Normal};
            meaning=new GUIStyle(GameUI.Center){fontStyle=FontStyle.Normal};
        }
        float size=Mathf.Clamp(Screen.height/1080f,.69f,1.58f);
        string words="おめでとう";
        float alpha=Pulse(age,0,.42f,4.16f,4.91f);
        float y=Screen.height-(170f+6.7f*Gate(age,0,1.364f))*size;
        congratulation.fontSize=Mathf.RoundToInt(43*size);
        meaning.fontSize=Mathf.RoundToInt(26*size);
        var r=new Rect((Screen.width-384*size)*.5f,y,384*size,61*size);
        var below=new Rect(r.x,r.yMax+2*size,r.width,34*size);
        int old=GUI.depth;
        GUI.depth=-1171;
        Text(r,words,congratulation,alpha);
        Text(below,CheersLine,meaning,alpha*.947f);
        GUI.depth=old;
    }
    static void Text(Rect r,string words,GUIStyle style,float alpha)
    {
        Vector2 center=r.position;
        float gap=Mathf.Max(1,Screen.height/604f);
        for(int j=0;j<8;j++)
        {
            float a=j*Mathf.PI*.25f;
            r.position=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*gap;
            style.normal.textColor=new Color(.077f,.053f,.028f,alpha*.446f);
            GUI.Label(r,words,style);
        }
        r.position=center;
        style.normal.textColor=new Color(1,.971f,.864f,alpha);
        GUI.Label(r,words,style);
    }
}
