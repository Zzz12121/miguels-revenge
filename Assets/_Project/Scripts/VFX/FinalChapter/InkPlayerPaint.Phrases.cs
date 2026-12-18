using UnityEngine;
using static InkGesture;
using Form=PlayerInkArts.Form;

public sealed partial class InkPlayerPaint
{
    void Signals(Vector3 hand,Vector3 tip)
    {
        if(motion==Form.Lotus)
        {
            if(Pass(3))Play(Key.Gather,floor,.313f,1.26f);
            if(Pass(15))Play(Key.Petal,tip,.546f,.915f);
            if(Pass(27))Play(Key.Chime,floor,.18f,1.184f);
            if(Pass(34))Play(Key.Petal,tip,.644f,1.19f);
            if(Pass(44))Play(Key.Windstep,floor+face*4.69f,.441f,1.06f);
        }
        else if(motion==Form.Cascade)
        {
            if(Pass(3))Play(Key.Gather,floor,.42f,.768f);
            if(Pass(23))Play(Key.Chime,tip,.232f,.748f);
            if(Pass(35))Play(Key.Fall,hand,.589f,1.07f);
        }
        else
        {
            bool back=motion==Form.Return;
            if(!back)
            {
                if(Pass(13))silhouettes?.Stamp(0,now);
                if(Pass(20))silhouettes?.Stamp(1,now);
                if(Pass(26))silhouettes?.Stamp(2,now);
            }
            if(Pass(4))Play(Key.Windstep,player.Birth,.592f,back?1.327f:.947f);
            if(Pass(back?13:18))
            {
                Play(Key.Tear,tip,.497f,back?.956f:1.214f);
                InkboundSumi.Current?.Swirl(floor+up*.32f,face*(back?-5.58f:6f)+up*.82f,.664f,.26f);
            }
            if(Pass(33))
            {
                InkboundSumi.Current?.Pool(floor,face,.413f,.779f,.798f,2.88f);
                Play(Key.Chime,tip,.175f,back?1.23f:1.06f);
            }
        }
    }

    // A small fan at toe-off, the slipstream to either side of the stride, then
    // a much wider, oblique gust attached to the moving edge. Return changes the handedness.
    void Dash(float t,Vector3 sole,Vector3 palm,Vector3 blade,bool back)
    {
        float h=back?-1:1;
        Vector3 run=back?-face*.816f+side*.578f:face;
        if(back&&t>=15&&t<=32)
        {
            var centre=player.ReturnSpray(t);
            for(int i=0;i<7;i++)
            {
                float lateral=Signed();
                var p=centre+side*lateral+up*(lateral*.46f+Signed()*.15f)-face*(lateral*lateral*.31f);
                var v=face*(2.7f+3.8f*R())+side*(lateral*3-1.7f)+up*Signed()*2.3f;
                if(i==0)Flake(Kind.Willow,p,v,.11f+R()*.078f,.26f,sole.y);
                else Drop(p,v,i%3==0?jade:Soot(.88f),.019f+R()*.043f,.13f+.12f*R(),7);
            }
        }
        if(t==7||t==32)
        {
            bool land=t==32;
            Vector3 push=land?run:-run;
            Air(sole,2.27f,push*4+up*2,4.1f);
            for(int i=0;i<(land?67:105);i++)
            {
                Vector3 fan=Rotate(push,side,Signed()*1.44f);
                Vector3 p=sole+fan*(.11f+.41f*R());
                Vector3 v=fan*(3.71f+R()*9.1f)+up*(R()*4.88f);
                if(i%13==0)Cloud(p,v*.57f,Soot(.61f),.415f+R()*.44f,.36f+R()*.25f);
                if(i%8==1)Flake(Kind.Willow,p,v+up*2.31f,.077f+.112f*R(),.47f+R()*.48f,sole.y);
                Drop(p,v,i%6==0?mist:Soot(),.012f+R()*.037f,.18f+.319f*R());
            }
        }
        if(t>=9&&t<=31)
        {
            for(int i=0;i<6;i++)
            {
                float sign=Signed()<0?-1:1;
                var p=sole+side*(sign*(.157f+.23f*R()))+up*(.094f+R()*R()*1.33f);
                var v=side*(sign*(2+R()*4.1f))+up*(.44f+R()*3.62f)-run*(4.58f+R()*4.77f);
                if(i==0&&t%1==0)Cloud(p,v*.476f,t%3==0?Fade(jade,.47f):Soot(.528f),.394f+.474f*R(),.31f+.227f*R(),t%2==0);
                if(i==1&&t%1.5f==0)Flake(Kind.Willow,p,v+up*1.57f,.124f+R()*.188f,.344f+.251f*R(),sole.y);
                Drop(p,v,i%3==0?jade:Soot(.77f),.009f+.029f*R(),.156f+.231f*R());
            }
        }
        float u=(t-(back?12:18))/(back?20:18);
        if(u<0||u>1)return;
        float arc=Mathf.Sin(u*Mathf.PI);
        Vector3 pushEdge=h*(side*Mathf.Cos((u-.5f)*2.88f)+up*.51f)+face*(1.03f-2.06f*u);
        var rim=sole+up*1.088f;
        if(t==(back?20:27))Air(rim+face*1.14f,3.13f,pushEdge*5.53f,3,h*3.17f);
        for(int i=0;i<15;i++)
        {
            var local=(i==0&&!back?lift:veil).At(Mathf.Clamp01(u+.04f*Signed()),R());
            var pos=rim+side*(h*local.x*2.37f)+up*(h*local.y*1.78f)+face*(local.z*2.22f);
            if(i<5)pos=Vector3.Lerp(palm,blade,.49f+.578f*R());
            pos+=Scatter()*(.046f+.126f*arc*R());
            Vector3 v=pushEdge*(4.59f+R()*8.91f)+Scatter()*(1.37f+R()*3.618f);
            float r=R();
            if(i==0||i==7)Cloud(pos,v*.42f,i==0?Fade(jade,.47f):Soot(.881f),.383f+.49f*r,.196f+.16f*R(),i==7);
            else if(i%8==1)Spark(pos,v,frost,.032f+.052f*r,.086f+.144f*R());
            else if(i==9&&r>.39f)Flake(Kind.Willow,pos,v,.143f+.214f*r,.39f+.28f*R(),sole.y);
            else Drop(pos,v,i%4==0?mist:i%3==0?jade:Soot(),.011f+.046f*r*r,.137f+.224f*R(),6);
        }
    }

    void Blades()
    {
        for(int i=0;i<PlayerInkArts.Petals;i++)
        {
            float size=Pulse(f-i*1.47f,1,11,46,55);
            if(size<.025f)continue;
            Vector3 p=player.Petal(i,f);
            var v=player.Petal(i,f+.19f)-player.Petal(i,f-.19f);
            var spin=InkBladeBatch.Banking(v,up,34*i+f*5);
            var at=p-spin*Vector3.forward*(size*.562f);
            Graphics.RenderMesh(Setup(silver),sepal,0,Matrix4x4.TRS(at,spin,new Vector3(1.23f,1.07f,1.03f)*size));
            if(previous<f&&f>=16&&f<=46)
                CalligraphyVisualContact.Publish(player.transform,at,p,.317f,spin*Vector3.forward*9);
        }
    }

    Kind Bloom()
    {
        float r=R();
        return r<.29f?Kind.Snow:r<.75f?Kind.Rouge:Kind.Aubergine;
    }

    // The first vortex opens near the ankles. A wake from each physical petal
    // carries the colour through the turn and into the second, forward pass.
    void Lotus(float t,Vector3 sole,Vector3 edge)
    {
        if(t<2||t>55)return;
        Vector3 centre=player.Birth+face*.27f+up*.054f;
        if(t==15||t==27||t==34||t==44)
        {
            bool late=t>=34;
            Air(centre+(late?face*(t==44?4.41f:1.29f):Vector3.zero)+up*.888f,late?4.15f:3.75f,
                late?face*(t==44?1.87f:6.96f)+up*1.32f:up*1.97f,t==27?-4.16f:3.4f,t==44?-3.4f:6.76f);
        }
        if(t<30)
        {
            float u=Gate(t,2,27);
            float a=u*5.78f-2.04f;
            for(int j=0;j<5;j++)
            {
                Vector3 d=Radial(a+Signed()*.21f);
                Vector3 cross=Vector3.Cross(up,d);
                float r=(.34f+u*2.47f)*(.818f+R()*.39f);
                Vector3 p=centre+d*r+up*(.15f*R());
                Vector3 v=cross*(2.5f+R()*5.41f)+d*(1+R()*2.84f)+up*(.46f+R()*3.59f);
                if(j==0)Cloud(p,v*.67f,t%3==0?Fade(mulberry,.55f):Soot(.56f),.486f+.36f*R(),.53f+.193f*R());
                if(j==1)Flake(Bloom(),p,v+up*1.72f,.113f+R()*.19f,.628f+R()*.49f,sole.y);
                else Drop(p,v,j%2==0?Soot():mulberry,.011f+.037f*R(),.217f+.279f*R());
            }
        }
        if(t>=8&&t<45)
        {
            var v=(t<32?1:-1)*side*(1.4f+R()*4.71f)+up*(1.25f+Signed()*2.142f)+face*1.4f;
            Cloud(edge+Scatter()*.076f,v*.53f,t%2==0?Fade(iris,.41f):Soot(.671f),.365f+.325f*R(),.14f+R()*.167f,t%1!=0);
            if(t%2==0)Flake(Bloom(),edge,v,.1f+.15f*R(),.377f+.34f*R(),sole.y);
        }
        for(int i=0;i<PlayerInkArts.Petals;i++)
        {
            if(t<6+i*1.45f)continue;
            var p=player.Petal(i,t);
            var d=p-centre;d.y=0;d.Normalize();
            var n=Vector3.Cross(up,d);
            Vector3 drift=(player.Petal(i,t+.19f)-player.Petal(i,t-.19f)).normalized;
            bool throwing=t>=34&&t<46;
            bool sweep=t>=16&&t<29;
            bool fast=sweep||throwing;
            Vector3 source=p-drift*.386f;
            if(t==24)InkboundSumi.Current?.Swirl(centre+3*d+up*.174f,n*3+up,.74f,.136f);
            if(t==16||t==34||t==45)
            {
                Air(source,1.59f,drift*6,3,t==34?-3:2);
                for(int j=0;j<4;j++)
                    Flake(Bloom(),source+Scatter()*.133f,drift*(1.85f+R()*6.82f)+Scatter()*3.47f,
                        .094f+.21f*R(),.438f+R()*.413f,sole.y);
            }
            var flow=drift*(fast?2.39f:-1)+n*(throwing?-1.68f:2.965f)+up*.527f;
            if(t%1==0||fast&&i%2==0)
                Cloud(source+Scatter()*.127f,flow*.733f+Scatter()*.94f,
                    i%2==0?Fade(iris,.47f):Soot(.569f),.283f+.34f*R(),.163f+R()*.21f,t%1!=0||i==2);
            if(R()<(fast?.291f:.134f))
                Flake(Bloom(),source+Scatter()*.163f,flow*1.45f+up*1.43f+Scatter()*2.76f,
                    .105f+R()*(fast?.253f:.108f),.318f+R()*.416f,sole.y);
            for(int j=0;j<(fast?4:1);j++)
            {
                Vector3 v=flow+Scatter()*(1.98f+R()*3.26f)+(fast?drift*(1+R()*6):Vector3.zero);
                Vector3 pos=source+Scatter()*(.061f+.146f*R());
                float r=R();
                if(r<.144f)Spark(pos,v,pink,.028f+.062f*R(),.138f+R()*.173f);
                else Drop(pos,v,r<.48f?mulberry:Soot(),.009f+.049f*R()*R(),.186f+R()*.246f,7);
            }
        }
    }

    // The eleven cloth surfaces now act as a spatial distribution only.
    // A reversed fall of ash gathers high behind the shoulder, folds and then drops.
    void Torrent(float t,Vector3 sole,Vector3 palm,Vector3 edge)
    {
        if(t>3&&t<=32)
        {
            float charge=Gate(t,3,26);
            var root=player.Birth-face*.573f+up*.066f;
            var neck=Vector3.Lerp(sole+up*1.52f,edge,.82f)+up*(.51f+.47f*charge);
            for(int i=0;i<13;i++)
            {
                float u=R();
                var q=curtain.At(u,R());
                float v=Signed();
                var p=root+side*(q.x*2.56f+.231f*v)+face*(q.z*.82f)+up*q.y*(.65f+3.74f*charge);
                var target=Vector3.Lerp(p+up*(1.11f+u*2.05f),neck,Mathf.Clamp01(.12f+u*.738f+Gate(t,23,32)*.181f));
                var speed=(target-p)*(2.6f+R()*3.12f)+up*(1.52f+charge*3)+Scatter()*1.19f;
                if(i==0||i==1||i==5)
                {
                    float a=(.193f+charge*.462f)*(.42f+R()*.708f);
                    Cloud(p,speed*.731f,i==1?new Color(.093f,.073f,.054f,a):Soot(a),.42f+R()*.866f,.266f+.332f*R(),i==0);
                }
                if(i%5==0)Spark(p,speed,new Color(1.86f,.901f,.34f),.02f+R()*.046f,.21f+R()*.38f);
                else Drop(p,speed,i%5==1?new Color(.191f,.12f,.055f):Soot(),.012f+R()*R()*.053f,.24f+.41f*R(),1);
            }
            for(int i=0;i<3;i++)
            {
                var d=Radial(R()*6.283f);
                var p=sole+d*(.53f+R()*1.94f)+up*.046f;
                var v=-d*(.97f+R()*2.13f)+up*(2.88f+R()*6.47f);
                if(i==0&&t>=8&&Ground(ref p))
                    Shed(R()<.62f?Kind.Shale:Kind.Flint,p,v*.688f,default,.049f+.162f*R(),.42f+.36f*R(),1.16f,5.246f,p.y);
                else Drop(p,v,Soot(.94f),.014f+R()*.045f,.24f+.309f*R(),1.8f);
            }
            if(t==30)Air(neck,4.327f,up*.644f,-6.27f,3.85f);
        }
        if(t==33)Air(sole+up*2.491f,4.47f,face*8.18f-up*4.98f,-2.826f,-3.71f);
        if(t>=33&&t<=41)
        {
            // Hold the high point, then cross through the blade into a narrowing wedge.
            float u=Gate(t,32.3f,41);
            float reach=Mathf.Min(3.04f,player.Reach*.838f);
            var source=sole+up*1.121f;
            var slant=side*((1-u)*1.436f);
            var dir=(face*(1-u)-up*u-side*.317f).normalized;
            for(int j=0;j<43;j++)
            {
                var q=deluge.At(u+.058f*Signed(),R());
                var p=source+slant+side*q.x*2.86f+up*(q.y*3.91f)+face*(q.z*reach);
                if(j<10)p=Vector3.LerpUnclamped(palm,edge,.58f+R()*.94f);
                p+=Scatter()*(.088f+R()*.318f);
                var v=dir*(9.3f+R()*17.1f)+Scatter()*(1.42f+R()*4.48f);
                if(j%7==0)Cloud(p,v*.617f,j==0?new Color(.151f,.112f,.058f,.46f):Soot(.879f),.512f+R()*.703f,.183f+R()*.157f,j%14==0);
                if(j%6==1)Spark(p,v,ochre,.029f+.053f*R(),.136f+.218f*R());
                else Drop(p,v,j%7==0?ember:Soot(),.014f+.084f*R()*R(),.16f+.238f*R(),14,6);
            }
        }
        if(t==40)
        {
            var epicentre=sole+face*Mathf.Min(2.26f,player.Reach);
            InkFoley.Play(InkFoley.Sound.Breaker,epicentre,.336f,.777f);
            InkboundSumi.Current?.Swirl(epicentre+up*.188f,up*4.19f+face*2.61f,1.387f,.33f);
            CalligraphyVisualContact.Publish(player.transform,sole,epicentre,1.17f,up*2.17f+face*7);
            Air(epicentre,4.14f,face*4.2f-up*1.68f,11.21f);
            if(Ground(ref epicentre))Fracture(epicentre,true);
        }
        if(t<41||t>50)return;
        float from=player.Wave(t-.5f),to=player.Wave(t);
        // Emit on the actual secondary damage front. Stop at a wall or unsupported span.
        for(int i=0;i<13;i++)
        {
            float d=.52f+i*.601f;
            if(d<=from||d>to)continue;
            Vector3 p=sole+face*d+side*(.143f*Signed());
            if(!Ground(ref p))continue;
            InkboundSumi.Current?.Pool(p,face,.473f+.187f*R(),.86f,.87f,3.72f);
            CalligraphyVisualContact.Publish(player.transform,p-face*.3f,p+up*.594f,1.1f,up*6+face*4.4f);
            Fracture(p,false);
        }
    }
    void Fracture(Vector3 p,bool main)
    {
        int sprays=main?19:5;
        float sideSign=Signed()<0?-1:1;
        for(int j=0;j<sprays;j++)
        {
            Vector3 d=main?Radial((j+.49f*Signed())*(6.283f/sprays)):
                Rotate(side*((j%2==0?-1:1)*sideSign),face,.363f+.596f*Signed());
            float height=R();
            float power=(main?1.57f:1.04f)*(.846f+R()*.43f);
            Vector3 v=(d*(4.91f+R()*6.174f)+up*(2.08f+11.88f*height))*power;
            Vector3 root=p+d*(.043f+R()*.31f);
            var dirt=new Color(.182f,.137f,.086f,.71f);
            Cloud(root+up*.091f,v*.593f,j%2==1?dirt:Soot(.891f),.79f+R()*.992f,.43f+R()*.41f,j%2==0);
            Cloud(root+d*.141f,d*(main?16.51f:10.71f)+up*.64f,new Color(.497f,.399f,.302f,.52f),.884f+R()*.961f,.387f+R()*.338f);
            for(int i=0;i<2;i++)
                Flake(i==0?Kind.Shale:Kind.Flint,root,v*(.562f+R()*.365f)+Scatter()*2.44f,
                    (.063f+.313f*R()*R())*power,.438f+R()*.569f,p.y);
            for(int i=0;i<(main?17:11);i++)
            {
                var speed=(v+Scatter()*(R()*6.43f))*(.721f+.56f*R());
                var start=root+Scatter()*.083f;
                if(i%4==0)Spark(start,speed*1.26f,ochre,.038f+.059f*R(),.182f+.39f*R());
                else Drop(start,speed,i%7==0?ember:Soot(),.016f+.082f*R()*R(),.249f+.446f*R(),19,3.65f);
            }
        }
    }

    float nextScatter;
    public void ScatterAt(Vector3 point)
    {
        bool bloom=motion==Form.Lotus;
        var color=bloom?pink:frost;
        if(Time.time>=nextScatter)
        {
            Play(bloom?Key.Silk:Key.Hit,point,.51f,bloom?1.24f:1.145f);
            nextScatter=Time.time+.071f;
        }
        var fan=player.Side;
        for(int i=0;i<40;i++)
        {
            var flow=fan*(Signed()*10f)+up*(1.6f+Signed()*4.6f)+Scatter()*3.42f;
            var p=point+Scatter()*.121f;
            if(i<3)Cloud(p,flow*.62f,Soot(.71f),.28f+.22f*R(),.171f+.116f*R(),i==1);
            else if(i%3==0)Spark(p,flow,color,.046f+.069f*R(),.13f+.127f*R());
            else if(bloom&&i%5==0)Flake(Bloom(),p,flow,.133f,.31f,player.Floor.y);
            else Drop(p,flow,Soot(),.028f+.049f*R(),.21f+.155f*R(),9,4.3f);
        }
    }

    void Impact(Vector3 point,bool heavy,float at)
    {
        bool lotus=motion==Form.Lotus;
        bool down=motion==Form.Cascade;
        bool reverse=motion==Form.Return||lotus&&at>=34;
        Vector3 axis=down?(-up+side*.272f).normalized:
            ((reverse?-side:side)+up*(lotus?-.48f:.32f)).normalized;
        Vector3 cross=Vector3.Cross(axis,face);
        Color hot=down?ochre:lotus?pink:frost;
        Color hue=down?ember:lotus?mulberry:jade;
        float strength=heavy?1.211f:.932f;
        var centre=point-face*.147f;
        if(lotus&&reverse)
        {
            // Petals follow the same inward direction as the finishing hit.
            var draw=Vector3.ProjectOnPlane(player.Floor-point,up).normalized;
            for(int i=0;i<23;i++)
            {
                var origin=point+Scatter()*.37f;
                var flow=draw*(11.7f+R()*6.4f)+up*1.2f+Scatter()*2.45f;
                Flake(Bloom(),origin,flow,.086f+.12f*R(),.26f+.12f*R(),floor.y);
            }
        }
        else if(!lotus&&!down)
        {
            for(int i=0;i<30;i++)
            {
                var flow=face*(7.7f+R()*5.6f)+up*(3.3f+R()*5.2f)+Scatter()*3.1f;
                Drop(point+Scatter()*.19f,flow,i%4==0?jade:Soot(),.023f+R()*.04f,.24f+.14f*R(),20,2.6f);
            }
        }
        Air(centre,heavy?2.38f:1.86f,axis*6.237f+face*1.731f,4.86f);
        for(int j=0;j<(heavy?13:8);j++)
        {
            float turn=(j<3?-1:1)*(.617f+R()*.593f);
            Vector3 v=axis*(turn*(8.14f+R()*8.08f))+cross*(Signed()*6.17f)-face*(R()*4.24f);
            v*=strength;
            var root=centre+axis*(turn*(.083f+R()*.328f));
            Cloud(root,v*.51f,j%4==0?Fade(hue,.629f):Soot(.842f),(.304f+R()*.476f)*strength,.19f+R()*.173f,j%2==0);
            for(int i=0;i<17;i++)
            {
                var p=root+Scatter()*.114f;
                var speed=v*(.521f+R()*.773f)+Scatter()*(1.31f+R()*5.87f);
                if(i%4==0)Spark(p,speed*1.35f,hot,.038f+.061f*R(),.084f+.167f*R());
                else Drop(p,speed,i%4==2?hue:Soot(),(.013f+.052f*R()*R())*strength,.116f+.238f*R(),12,5.7f);
            }
            if(lotus)Flake(Bloom(),root,v*.923f,.104f+.174f*R(),.328f+.312f*R(),floor.y);
        }
        // A local cluster of short incandescent grains, extinguished within a few frames.
        for(int j=0;j<14;j++)
            Spark(centre+Scatter()*.146f,Scatter()*6.81f,hot,.14f+.154f*R(),.047f+.036f*R());
    }
}
