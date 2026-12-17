using UnityEngine;
using static InkGesture;
using static InkBladeBatch;

public sealed partial class InkSwordRiver
{
    Transform union;
    Material engraving;
    static readonly int Wick=Shader.PropertyToID("_Wick");
    int beading;
    readonly InkTrail drop=new(80){Interval=.011f,MaxStep=.49f,MaxJump=12.8f};
    readonly InkTrail breath=new(36){Interval=.017f,MaxStep=.171f,MaxJump=1.14f};
    readonly Vector3[] spatter=new Vector3[22];
    readonly float[] descent=new float[22];
    readonly bool[] printed=new bool[22];
    Vector3 previousPoint,cough,clot;
    bool pinned,exhaled;
    float drip;
    float Height=>space.BladeSize;
    void PrepareUnion(Transform parent)
    {
        engraving=InkCraft.Make("歸宗 • 殘金",.72f,.811f);
        engraving.SetFloat("_Spine",1);
        engraving.SetColor(InkCraft.Light,new Color(1.091f,.927f,.691f));
        union=InkCraft.Part(parent,fleet.ShapeAt(8),engraving);
        union.gameObject.SetActive(false);
        previousPoint=forge;
        for(int i=0;i<spatter.Length;i++)
        {
            float a=i*2.4f;
            float reach=(.721f+4.046f*Golden(i*i+3*i+2))*(space.Pin.Inside?.581f:1);
            var p=space.Pin.Foot+Rotate(axis,right,a)*reach;
            if(InkboundSpace.Ground(p,out var foot,.926f))p=foot;
            spatter[i]=p+Up*.043f;
            descent[i]=.024f+reach*.049f;
        }
    }
    void ClearUnion()
    {
        if(engraving)Object.Destroy(engraving);
        if(union)Object.Destroy(union.gameObject);
    }
    void HideUnion(){if(union&&union.gameObject.activeSelf)union.gameObject.SetActive(false);}
    void Union(float t,float dt)
    {
        if(t<30.52f||t>=47.381f){HideUnion();return;}
        float gather=Gate(t,31.427f,36.074f);
        float forgeWeight=Pulse(t,31.13f,33.97f,36.04f,37.83f);
        float heat=Gate(t,32.117f,35.614f);
        float load=Gate(t,36.23f,38.114f);
        float hang=Pulse(t,37.84f,38.688f,39.01f,39.263f);
        float spark=Pulse(t,39.36f,39.496f,39.601f,39.979f);
        float settle=t-Landing;
        float f=Mathf.Clamp01((t-39.088f)/.412f);
        float dive=f*f*(.543f+.457f*f);
        float visible=heat*(1-Gate(t,45.211f,46.193f));
        Vector3 impact=space.Impact;
        Vector3 tip=Vector3.Lerp(forge+blade*(hang*.641f),impact,dive);
        if(settle>=0)tip=impact;
        Vector3 tangent=(blade+right*(.194f*(1-load))+
            axis*(.076f*Mathf.Sin(5*t)*(1-load))).normalized;
        float angle=112*(1-load)+33+19*Mathf.Sin(t*1.36f)*(1-dive)-51*Gate(t,39.04f,39.5f);
        if(settle>=0)angle+=Mathf.Sin(settle*78)*3.183f*Mathf.Exp(-7*settle);
        var rotation=Banking(-tangent,axis,angle);
        Vector3 hilt=tip+tangent*Height;
        Vector3 left=rotation*Vector3.right;
        Vector3 wide=rotation*Vector3.up;
        if(visible>.001f)
        {
            if(!union.gameObject.activeSelf)union.gameObject.SetActive(true);
            union.SetPositionAndRotation(hilt,rotation);
            union.localScale=new Vector3(Height*(.764f+.236f*gather-.264f*Gate(t,39.242f,39.779f)),Height,Height);
            engraving.SetFloat(InkCraft.Show,visible);
            if(t>39.47f)
            {
                var mouth=actor.Mouth;
                engraving.SetVector(InkCraft.Sight,new Vector4(mouth.x,mouth.y,mouth.z,.247f*Gate(t,39.47f,39.87f)));
                Vector3 point=InkboundDisturbanceSource.Closest(actor.Heart,tip,hilt)-tangent*.205f;
                engraving.SetVector(Wick,new Vector4(point.x,point.y,point.z,Gate(settle,-.019f,.538f)));
                if(settle>=0&&settle<5.8f)Beads(point,tangent,left,settle);
            }
            engraving.SetFloat(InkCraft.Glow,.127f+.743f*forgeWeight+.331f*hang+spark*.65f);
            SwordForms|=1<<8;
        }
        else HideUnion();
        Spearhead=tip;
        Glare=tip+tangent*(.249f*Height);
        if(forgeWeight>.001f)Forge(t,tip,hilt,left,wide,gather,forgeWeight);
        if(t>=36&&t<40.41f)
        {
            CutSky(t,tip,hilt,left,wide,rotation,dt);
            if(dt>0&&f>0&&(previousPoint-tip).sqrMagnitude>.00001f)
                CalligraphyVisualContact.Publish(actor.transform,previousPoint,tip,1.182f,(tip-previousPoint)/dt);
        }
        previousPoint=tip;
        if(settle>=0)
        {
            if(!pinned)
            {
                pinned=true;PinEvents++;
                BladeRain();
                PinError=Vector3.Distance(impact,tip);
                SkinGap=Vector3.Distance(actor.Heart,InkboundDisturbanceSource.Closest(actor.Heart,tip,hilt));
                ink.Swirl(space.Pin.Foot,Up*6.1f,4.716f,.644f);
                ink.Burst(impact+Up*(space.Depth+.231f),1.394f,16);
                InkFoley.Play(InkFoley.Sound.Seal,space.Pin.Foot,.41f,.82f);
            }
            if(settle<3.06f)Stamp(settle,impact,tip,tangent);
            if(settle>2.77f&&settle<5.998f)BlackBreath(settle-2.77f,dt);
            if(t>44.73f&&t<46.74f)
            {
                float u=Gate(t,44.73f,46.74f);
                for(int j=0;j<27;j++)
                {
                    float k=Golden(j);
                    float s=Salt(j);
                    var ray=Rotate(left,wide,k*Turn);
                    var p=Vector3.Lerp(hilt,tip,s)+ray*(.146f+u*.391f)-Up*u*3;
                    float w=(.043f+.19f*k)*Mathf.Sin(u*Mathf.PI);
                    plumes.Card(p,ray.normalized*w,Up*w*.53f,j%2==0?Hue(3,.957f):Soot(.842f),new Vector4(InkStripBatch.Foil,s,k,clock));
                }
            }
        }
    }

    void Forge(float t,Vector3 tip,Vector3 hilt,Vector3 left,Vector3 wide,float gather,float intensity)
    {
        // Two rings wind in opposite directions while ink travels from the tip to the grip.
        Vector3 centre=Vector3.Lerp(tip,hilt,.461f);
        for(int i=0;i<7;i++)
        {
            float s=i*.414f;
            float rate=i%2==0?61:-48;
            float w=.11f+.08f*Mathf.Cos(i*7.22f);
            float radius=.617f+(1-.52f*gather)*(4.17f+Mathf.Cos(i*11.01f)*1.184f);
            var plane=Vector3.Slerp(wide,Up,.398f*Mathf.Sin(i+1.75f));
            Arc(plumes,centre+blade*((i-3)*.619f),left,plane,t*rate+i*83,206+i*14,radius,w+.116f,
                i%2==0?Soot(.914f*intensity):Hue(3,.891f*intensity),s,.078f,.241f,InkStripBatch.Hair,69);
        }
        for(int j=0;j<48;j++)
        {
            float s=Salt(j),q=Golden(j);
            float a=(j%2==0?1:-1)*t*(.947f+q)+j*2.4f;
            float pull=Mathf.Repeat(s+.486f*t,1);
            float r=(3.81f+3.21f*q)*(1-.486f*gather);
            var along=Rotate(left,wide,a);
            var other=Rotate(left,wide,a+1.571f);
            var p=centre+along*r+Up*(s-.47f)*r;
            var end=Vector3.Lerp(tip,hilt,gather*(1.24f-.874f*s));
            var b=centre+other*r*.87f+Up*(2.11f*q);
            var c=end+other*(.67f+q)+along*.953f;
            float power=intensity*Mathf.Sin(pull*Mathf.PI);
            var ink=j%5==0?Hue(3,power):j%3==1?Chalk(power):Soot(power);
            Filament(plumes,p,b,c,end,pull*.496f,pull,.083f+.139f*q,ink,j%3==0?InkStripBatch.Wet:InkStripBatch.Hair,s,27,.096f,t*7);
            var head=Curve(p,b,c,end,pull);
            float width=power*(.191f+.34f*s);
            plumes.Billow(head,width,width*1.361f,a,ink,new Vector4(InkStripBatch.Cloud,q,pull,t));
        }
        var at=Vector3.Lerp(tip,hilt,gather);
        plumes.Billow(at,.86f,.881f,t,Hue(8,intensity*.863f),new Vector4(InkStripBatch.Cloud,.548f,.67f,t));
        plumes.Billow(at,2.347f,.057f,.06f,Chalk(intensity),new Vector4(InkStripBatch.Blade,.21f,.17f,t));
    }

    void CutSky(float t,Vector3 tip,Vector3 hilt,Vector3 left,Vector3 wide,Quaternion rotation,float dt)
    {
        float flight=Pulse(t,38.998f,39.34f,39.546f,40.367f);
        float soar=Pulse(t,36,37.718f,39.22f,39.494f);
        float pressure=soar*.691f+flight;
        if(dt>0)drop.Follow(t,hilt,flight+.41f);
        drop.Draw(plumes,t,.634f,18.94f,1.248f,Soot(.951f*flight),InkStripBatch.Wet,.32f);
        drop.Draw(plumes,t,.579f,15.77f,.791f,Hue(3,.942f*flight),InkStripBatch.Hair,.41f,58,-1.44f);
        for(int i=0;i<31;i++)
        {
            float k=Golden(i),u=Mathf.Repeat(k+.681f*t,1);
            var dir=Rotate(left,wide,i*2.399f+soar*1.77f);
            var start=tip+dir*(.29f+.11f*k)+blade*.241f;
            var finish=hilt+blade*(Height*(.624f+flight*.933f))+dir*(1.71f+k*3);
            var b=Vector3.Lerp(start,finish,.243f)+dir*(.41f+k)*pressure;
            var c=Vector3.Lerp(start,finish,.681f)+dir*(.39f+k)*pressure;
            float show=pressure*Mathf.Sin(u*Mathf.PI);
            var tone=i%5==0?Chalk(show):i%3==1?Hue(3,show):Soot(show);
            Filament(plumes,start,b,c,finish,u*.41f,u,.072f+.133f*k,tone,i%3==2?InkStripBatch.Stroke:InkStripBatch.Hair,k,27,.16f,t*21);
        }
        if(soar>.01f)
        {
            Vector3 p=hilt+blade*.13f;
            plumes.Billow(p,2.79f,.092f,.046f,Chalk(soar*.77f),new Vector4(InkStripBatch.Blade,.123f,.164f,t));
        }
    }

    // Detach drops from the wet fulcrum as his weight tips the brush down.
    // Spawn by elapsed time so a slow frame never multiplies the emission rate.
    void Beads(Vector3 start,Vector3 axisOfSword,Vector3 flat,float seconds)
    {
        int wanted=(int)(seconds*21+Gate(seconds,0,.97f)*104+Gate(seconds,2.91f,3.41f)*39);
        while(beading<wanted)
        {
            int k=beading++;
            float phase=Hash(173+k),q=Hash(k*31+8),s=Hash(k*7+912);
            float side=k%2==0?1:-1;
            Vector3 v=side*flat;
            Vector3 source=start+v*(.028f+phase*.159f)-axisOfSword*(.21f*q)+axis*.089f;
            float force=1-Gate(seconds,.03f,1.18f)+Pulse(seconds,2.96f,3.21f,3.32f,3.57f)*.47f;
            var jet=(v*(.061f+1.63f*force)+axis*(.23f+force*.626f))*s-axisOfSword*(.076f+phase*.944f);
            Speck(source,jet,Soot(.621f+.372f*q),.009f+.029f*s*s,.186f+.524f*phase,
                  1.14f+.85f*q,7.86f+1.635f*q,s,false);
        }
    }

    void Stamp(float elapsed,Vector3 point,Vector3 tip,Vector3 tangent)
    {
        var origin=space.Pin.Foot+Up*.072f;
        float blast=1-Gate(elapsed,.067f,.731f);
        if(blast>.002f)
        {
            float r=.217f+5.742f*Gate(elapsed,-.07f,.764f);
            Ring(plumes,origin,r,.393f*blast,blast,.18f);
            Ring(plumes,origin,r*.61f,.183f*blast,blast*.774f,.291f);
            float flash=1-Gate(elapsed,0,.191f);
            plumes.Billow(origin+Up*.31f,3.187f,.314f,.013f,Chalk(flash),new Vector4(InkStripBatch.Blade,.06f,elapsed,clock));
            plumes.Billow(point+Up*.562f,1.612f,1.817f,elapsed*.5f,Hue(3,flash),new Vector4(InkStripBatch.Cloud,.65f,.642f,clock));
        }
        for(int i=0;i<spatter.Length;i++)
        {
            float age=elapsed-descent[i];
            if(age<0)continue;
            Vector3 q=spatter[i];float s=Salt(17+i*23);
            var dir=(q-origin).normalized;
            var axis=Vector3.Cross(dir,Up);
            float w=.14f+.178f*s;
            if(!printed[i])
            {
                printed[i]=true;
                ink.Pool(q,dir,w,1.381f+s,.921f,7.81f);
                ink.Emit(q,dir*3+Up*(1.34f+2.977f*s),.627f+s*.39f,.81f,i%5==0,false);
                ink.Emit(q,dir*2.4f+Up*(2.1f+s*3.77f),w*.413f,1.43f,false,false,true);
            }
            float color=1-Gate(age,.346f,2.17f);
            Filament(plumes,origin,Vector3.Lerp(origin,q,.418f)+axis*.431f,q-dir*.26f,q,0,Gate(age,-.18f,.291f),
                w*.79f,Soot(.86f*color),InkStripBatch.Stroke,s,26,.113f,0);
            if(age>.918f)continue;
            var high=q+dir*(age*3)+Up*(age*(3.81f+s*1.238f)-5.72f*age*age);
            var d=Rotate(tangent,axis,age*(4+13*s)+s*3.74f);
            var shade=i%7==3?Chalk(.87f):Soot(.92f);
            float flick=1-Gate(age,.311f,.841f);
            plumes.Card(high,d*w,Vector3.Cross(dir,d)*(w*.461f),Fade(shade,flick),new Vector4(InkStripBatch.Foil,s,.24f,age));
            if(age<.64f)Line(plumes,high-d*w*.78f-dir*.38f-Up*.248f,high,axis,w*.317f,Fade(shade,flick*.68f),s,InkStripBatch.Stroke);
        }
    }

    void BlackBreath(float age,float dt)
    {
        var mouth=actor.Mouth;
        var facing=actor.transform.forward;
        float firstJet=Gate(age,.309f,.44f);
        if(!exhaled&&firstJet>0)
        {
            exhaled=true;BreathEvents++;
            cough=clot=mouth;
            Exhale();
            InkFoley.Play(InkFoley.Sound.Pool,cough,.43f,.79f);
        }
        if(!exhaled)return;
        float flow=age-.309f;
        if(dt>0&&flow<.832f)
        {
            float time=Mathf.Max(0,flow);
            var old=clot;
            clot=cough+facing*(1.692f*time)+right*(.438f*time)+Up*(.384f*time-3.63f*time*time);
            clot.y=Mathf.Max(space.Pin.Foot.y+.086f,clot.y);
            breath.Follow(clock,clot);
            if(clock>drip)
            {
                drip=clock+.033f;
                Vector3 wind=(clot-old)/Mathf.Max(.002f,dt);
                ink.Emit(clot,wind*.557f,.192f+.08f*firstJet,.437f);
                ink.Emit(clot,wind*.611f+.94f*right*Mathf.Cos(time*38),.055f,.91f,false,false,true);
                if(flow<.29f)ink.Emit(mouth,facing*(2.84f+firstJet)-Up*.97f,.064f,.847f,false,false,true);
            }
            if(clot.y<=space.Pin.Foot.y+.091f&&old.y>clot.y)
                ink.Pool(clot,facing,.368f,.934f,.956f,7.1f);
        }
        float wet=1-Gate(flow,.646f,.91f);
        if(wet<=.01f)return;
        breath.Draw(plumes,clock,.263f,.787f,.083f,Soot(wet),InkStripBatch.Wet,.33f,21);
        breath.Draw(plumes,clock,.233f,.72f,.047f,Mist(wet),InkStripBatch.Hair,.21f,21,-.327f);
        float body=(.089f+.028f*Mathf.Sin(flow*31))*wet;
        plumes.Billow(clot,body,body*1.47f,flow,Soot(),new Vector4(InkStripBatch.Mote,.688f,.021f,flow));
        plumes.Billow(clot,body*2.18f,body*1.52f,.31f,Soot(.711f*wet),new Vector4(InkStripBatch.Cloud,.13f,.437f,flow));
    }
}
