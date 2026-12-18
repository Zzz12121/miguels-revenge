using UnityEngine;

// A compact row below the existing two combo badges. Each stroke uses the scale of the ten-pip bar.
public sealed partial class PlayerInkArts
{
    float refusedAt=-10;
    Form refused;
    GUIStyle symbol,caption;
    readonly string[] keys=new string[3];
    readonly string[] seconds=new string[3];
    readonly int[] lastTick=new int[3];
    float labelsAt;
    bool lastPad;
    static readonly Form[] order={Form.Dash,Form.Lotus,Form.Cascade};
    static readonly Color[] paper={
        new(.66f,.956f,.955f),new(.871f,.785f,1),new(1,.868f,.613f)
    };
    void Denied(Form form)
    {
        if(!SkillGauge.CanAfford(form)&&Time.unscaledTime-refusedAt>.25f)PadRumble.Pulse(.15f,.25f,.08f);
        refused=form;refusedAt=Time.unscaledTime;
    }
    float keyWidth;
    void OnGUI()
    {
        if(!hero||hero.IsDead||GameUI.OverlayOpen||VitalsHud.Hidden||StoryDialogue.Active||
            InkboundFinale.InSequence||RangeInputSettings.InputBlocked||CalligraphyPaintingWorld.BlocksTether||
            !WeaponSkillGate.SwordArtsAllowed(melee)||!motor||!motor.inputEnabled||Event.current.type!=EventType.Repaint)return;
        bool pad=InputBindings.PadEnabled && InputBindings.Scheme!=InputScheme.KeyboardMouse &&
            (InputBindings.Scheme==InputScheme.Gamepad || PadInput.UsingPadRecently);
        if(symbol==null)
        {
            symbol=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=13,fontStyle=FontStyle.Bold,padding=new RectOffset(),wordWrap=false,clipping=TextClipping.Clip};
            caption=new GUIStyle(symbol){fontStyle=FontStyle.Normal,fontSize=14};
        }
        if(lastPad!=pad||Time.unscaledTime>=labelsAt||keys[0]==null)
        {
            keyWidth=19;
            for(int i=0;i<3;i++)
            {
                var key=(GameAction)((int)GameAction.Skill2+i);
                bool assigned=pad&&!string.IsNullOrEmpty(InputBindings.PadPath(key));
                keys[i]=InkKeyGuide.Short(InputBindings.DisplayName(key,assigned));
                keyWidth=Mathf.Clamp(Mathf.Max(keyWidth,Mathf.Ceil(symbol.CalcSize(new GUIContent(keys[i])).x)+5),19,79);
            }
            labelsAt=Time.unscaledTime+.57f;lastPad=pad;
        }
        if(PaperHud){DrawPaperHud();return;}   // 跟道具格、卷軸同一套破紙（PlayerInkArts.PaperHud.cs）
        Color old=GUI.color;int depth=GUI.depth;
        GUI.depth=-52;
        float y=range?60:Mathf.Max(104,MoveCooldownHud.ScreenBottom+6);   // 放在武器招式（刺、釘…）的圓下面，不疊在一起
        var sheet=InkKeyGuide.Sheet;
        float width=89+keyWidth;
        void Box(float x,float top,float w,float h,Color tint)
        {
            GUI.color=tint;GUI.DrawTexture(new Rect(x,top,w,h),Texture2D.whiteTexture);
        }
        void Letter(float x,float width,string text,GUIStyle face,Color color)
        {
            GUI.color=Color.black;GUI.Label(new Rect(x+1,y+6,width,22),text,face);
            GUI.color=color;GUI.Label(new Rect(x,y+5,width,22),text,face);
        }
        for(int i=0;i<3;i++)
        {
            var which=order[i];
            var form=Forms[(int)which];
            bool again=i==0&&Returning;
            float cd=again||range?0:Remaining(which);
            int stored=range?SkillGauge.HitsToFill:SkillGauge.Pips(which);
            bool lit=again||cd==0&&stored>=form.cost;
            bool flashing=refused==which&&Time.unscaledTime-refusedAt<.38f;
            Color col=flashing?new(1,.51f,.33f):lit?paper[i]:new(.743f,.767f,.785f,.82f);
            float x=16+i*(width+2);
            GUI.color=new Color(1,1,1,lit?1:.89f);
            if(sheet)GUI.DrawTextureWithTexCoords(new Rect(x,y,width,36),sheet,new Rect(0,.5f,1,.5f));
            else Box(x,y+2,width,32,new(.039f,.048f,.073f,.86f));
            if(again||flashing)
                Box(x+7,y+5,width-14,26,again?new(.043f,.394f,.401f,.62f):new(.729f,.154f,.027f,.46f));
            Box(x+9,y+8,keyWidth,16,new(.011f,.009f,.013f,.73f));
            Box(x+10+keyWidth,y+10,1,13,new(.787f,.618f,.39f,.66f));
            GUI.color=lit?col:new(col.r,col.g,col.b,.71f);
            if(sheet)GUI.DrawTextureWithTexCoords(new Rect(x+14+keyWidth,y+6,21,21),sheet,
                new Rect((again?3:i)*.25f,0,.25f,.5f));
            string text=again?"回斬":form.title;
            if(cd>0)
            {
                int tick=Mathf.CeilToInt(cd*10);
                if(tick!=lastTick[i])
                {
                    lastTick[i]=tick;
                    seconds[i]=(tick*.1f).ToString("0.0")+"s";
                }
                text=seconds[i];
            }
            Letter(x+9,keyWidth,keys[i],symbol,col);
            Letter(x+36+keyWidth,44,text,caption,col);
            // Keep all ten reserves visible through recovery. The gold divider marks one cast.
            float pitch=(width-24)/SkillGauge.HitsToFill;
            for(int j=0;j<SkillGauge.HitsToFill;j++)
                Box(x+12+j*pitch,y+27,pitch-1.5f,3,j<stored?paper[i]:new(.57f,.6f,.64f,.41f));
            if(form.cost<SkillGauge.HitsToFill)
                Box(x+12+form.cost*pitch-1.5f,y+25,1.5f,6,new(1,.84f,.48f));
            if(again||cd>0)
            {
                float fraction=again?Mathf.InverseLerp(53,31,Frame):1-cd/form.cooldown;
                Box(x+12,y+32,(width-24)*fraction,1.5f,paper[i]);
            }
        }
        GUI.depth=depth;GUI.color=old;
    }
}

internal static class InkKeyGuide
{
    static Texture2D sheet;
    internal static Texture2D Sheet=>sheet?sheet:sheet=Resources.Load<Texture2D>("FinalChapter/Seals");
    internal static string Short(string key)=>key switch
    {
        "滑鼠左鍵"=>"左鍵", "滑鼠右鍵"=>"右鍵", "滑鼠中鍵"=>"中鍵",
        "滑鼠側鍵 1"=>"側鍵1", "滑鼠側鍵 2"=>"側鍵2",
        "Left Shift"=>"左Shift","Right Shift"=>"右Shift",
        "Left Ctrl"=>"左Ctrl","Right Ctrl"=>"右Ctrl",
        "Left Alt"=>"左Alt","Right Alt"=>"右Alt",
        "Space"=>"空白","Left Arrow"=>"←","Right Arrow"=>"→",
        "Up Arrow"=>"↑","Down Arrow"=>"↓",
        "Page Down"=>"PgDn","Page Up"=>"PgUp","Backspace"=>"退格",
        _=>key
    };
}
