using UnityEngine;
using static InkGesture;
using static InkBladeBatch;

public sealed partial class InkSwordRiver
{
    Vector3 stop,eyeOfCurrent,brushExit;
    readonly InkTrail wave=new(72){MaxStep=.275f,Interval=.016f};
    bool counter,broken,swept;
    public int Counterstrokes{get;private set;}
    public int Shattered{get;private set;}

    void Retort(float t,float dt)
    {
        if(t<25.15f||t>29.04f)return;
        // The player may be on another street. The wave meets the answering formation
        // before it reaches the hero in either case, never becoming a gameplay projectile.
        var p=space.Pin.Foot+Up*1.391f;
        float clearance=Vector3.Dot(space.User.Foot-space.Pin.Foot,axis);
        float reach=space.Together?Mathf.Clamp(clearance*.683f,2.51f,4.951f):4.723f;
        stop=p+axis*reach;
        float roll=Pulse(t,25.34f,26.578f,26.994f,27.294f);
        float spin=Gate(t,25.32f,26.81f);
        for(int i=0;i<13&&roll>0;i++)
        {
            float a=i*2.4f+t*5.019f;
            Vector3 radius=Rotate(right,Up,a);
            Vector3 c=quill+radius*1.21f;
            var start=space.Pin.Foot+Rotate(axis,right,a)*2.137f+Up*.119f;
            var middle=Vector3.Lerp(start,c,.5f)+radius*1.458f;
            var hue=i%4==1?Chalk(.627f*roll):Soot(.811f*roll);
            float head=Mathf.Repeat(t*1.51f+i*.386f,1);
            Filament(plumes,start,middle,c,quill,head*.483f,.51f+head*.487f,.171f,hue,
                i%3==0?InkStripBatch.Wet:InkStripBatch.Hair,i*.135f,23,.118f,t*12);
        }
        if(!counter&&t>=26.848f)
        {
            counter=true;Counterstrokes++;
            brushExit=eyeOfCurrent=quill;
            InkFoley.Play(InkFoley.Sound.Divide,brushExit,.622f,.84f);
        }
        if(!counter)return;
        float flight=Gate(t,26.848f,27.386f);
        float repel=Gate(t,27.493f,28.53f);
        float ebb=1-Gate(t,27.843f,28.671f);
        var point=Curve(brushExit,brushExit+axis*1.73f+Up*.277f,stop-Up*.18f-axis,stop,flight);
        point=Vector3.Lerp(point,p+axis*.553f,repel);
        if(dt>0)
        {
            var velocity=(point-eyeOfCurrent)/dt;
            if(velocity.sqrMagnitude>.1f)
                CalligraphyVisualContact.Publish(actor.transform,eyeOfCurrent,point,.746f,velocity);
            eyeOfCurrent=point;
            wave.Follow(t,point);
        }
        wave.Draw(plumes,t,.638f,6.391f,.661f,Soot(ebb*.926f),InkStripBatch.Wet,.41f,45);
        wave.Draw(plumes,t,.572f,6.321f,.391f,Chalk(ebb*.711f),InkStripBatch.Hair,.51f,44,-.461f);
        float size=spin*.322f+flight*.936f;
        for(int n=0;n<12;n++)
        {
            float k=Salt(n);
            var radial=Rotate(Up,right,t*7.42f+n*2.4f);
            var edge=point+radial*size*(.5f+k*.5f);
            Vector3 source=Vector3.Lerp(brushExit,point,.107f)+radial*(.637f*size);
            var bend1=source-axis*.263f+Up*.712f;
            var bend2=edge+axis*.712f+right*.216f*Mathf.Sin(n+t*3);
            Filament(plumes,source,bend1,bend2,edge,0,1,(.109f+.226f*k)*ebb,
                n%4==0?Chalk(ebb*.821f):Soot(ebb),n%4==1?InkStripBatch.Hair:InkStripBatch.Wet,k,17,.078f,t*11);
            plumes.Billow(edge,.186f+.324f*k,.463f,t+n*.36f,Soot(ebb*.971f),new Vector4(InkStripBatch.Cloud,k,flight*.7f,t));
        }
        if(!swept&&t>=27.965f)
        {
            swept=true;
            ink.Swirl(stop,-axis*7,1.946f,.54f);
            ink.Burst(stop,1.429f,13);
            foreach(var c in cuts)
                if(c.action==Event.Counter)
                    ink.Emit(c.spot,-axis*7.411f+right*(c.side*3.54f),.191f,.6f,false,false,true);
        }
    }
    void Scatter(float age)
    {
        if(!broken)
        {
            broken=true;Shattered++;
            ink.Swirl(wall,-direction*7.35f,2.727f,.82f);
            InkFoley.Play(InkFoley.Sound.Breaker,wall,.412f,1.24f);
            for(int j=0;j<29;j++)
            {
                float h=Golden(j);
                var dir=Rotate(Up,right,j*2.391f);
                ink.Emit(wall+dir*.612f,dir*(1.218f+5.321f*h)-direction*3,.071f+.047f*h,1.029f+h*.714f,false,false,true);
            }
        }
        float show=1-Gate(age,.316f,1.49f);
        for(int j=0;j<62;j++)
        {
            float h=Golden(j),s=Salt(j);
            Vector3 ray=Rotate(Up,right,j*2.399f);
            Vector3 origin=wall+ray*(.418f+1.322f*h);
            Vector3 air=ray*(1.51f+h*3.228f)-direction*(.721f+4.221f*s)+Up*2;
            Vector3 point=origin+air*age-Up*(5.871f*age*age);
            if(point.y<space.Pin.Foot.y+.07f)continue;
            var n=Rotate(plumes.Side,plumes.Up,j*.18f+age*(4*s+2.681f));
            var size=(.071f+.193f*s)*show;
            var opacity=j%4==0?Chalk(.713f*show):Soot(show);
            plumes.Card(point,n*size,Vector3.Cross(plumes.View,n)*size*.416f,opacity,new Vector4(InkStripBatch.Foil,s,age,j));
            if(j%3!=1)
            {
                var behind=point-(air-Up*(age*7.83f))*Mathf.Min(.27f,age);
                Line(plumes,behind,point,n,.066f*(1-s)+.028f,opacity,s,InkStripBatch.Hair);
            }
        }
    }
}
