using UnityEngine;
using static InkGesture;

public sealed partial class InkboundBrushArts
{
    readonly Vector3[] seals=new Vector3[7];
    readonly float[] times=new float[7];
    int drops,dissolved;
    readonly int[] brokenWave=new int[2];
    void AimRain()
    {
        drops=dissolved=0;
        for(int i=0;i<14&&drops<seals.Length;i++)
        {
            float angle=i*2.39996f;
            float d=i==0?0:2.36f+.37f*(i%5);
            Vector3 p=focus+Rotate(face,right,angle)*d;
            if(!InkboundSpace.Ground(p,out var hit,.82f))continue;
            bool tooClose=false;
            for(int k=0;k<drops;k++)if((seals[k]-hit).sqrMagnitude<3.41f)tooClose=true;
            if(tooClose)continue;
            seals[drops]=hit;
            times[drops]=.859f+.207f*drops;
            drops++;
        }
    }
    void Rain()
    {
        for(int i=0;i<drops;i++)
        {
            float f=clock-times[i];
            float radius=i==0?1.25f:1.054f;
            var p=seals[i];
            if(f<-.818f||f>.66f||(dissolved&(1<<i))!=0)continue;
            if(last<times[i]&&f>-.51f)
            {
                float height=4.78f+.4f*(i%3);
                var prior=p+up*(.13f+(1-Gate(last-times[i],-.4499f,0))*height);
                var now=p+up*(.13f+(1-Gate(f,-.4499f,0))*height);
                if(PlayerInkArts.ScatterIncoming(prior,now,.432f)){dissolved|=1<<i;continue;}
                InkPerforations.Current?.Trace(prior,now,.432f,16);
            }
            if(f<0)
            {
                float lead=1+f/.818f;

                var y=1-Gate(lead,.45f,1);
                var q=p+up*(.13f+y*(4.78f+.4f*(i%3)));
                var seed=i*.376f;
                var color=Soot(Gate(lead,.073f,.361f));
                marks.Billow(q,.41f,.54f,seed,color,new Vector4(InkStripBatch.Cloud,seed,.81f,clock));
                // A turbulent core, without the reflective spot on a smooth bead.
                for(int c=0;c<5;c++)
                {
                    float theta=c*2.4f+seed*5+lead;
                    var offset=Rotate(face,right,theta)*.103f+up*(.065f*(c-2));
                    marks.Drift(q+offset,.244f,.317f,theta,color,Mathf.Repeat(seed+c*.38f,1),
                        .167f+.36f*lead,clock,true);
                }
                for(int j=0;j<32;j++)
                {
                    float salt=Mathf.Repeat(j*.618f+seed,1);
                    float u=Mathf.Repeat(clock*(1.51f+.476f*salt)+j*.383f,1);
                    var ray=Rotate(face,right,j*2.4f+i+u*1.37f);
                    float r=.066f+.126f*salt;
                    var at=q+ray*(.084f+u*.37f)+up*(u*(.51f+1.86f*(1-y)));
                    marks.Drift(at,r,r*(1.03f+u),salt*3,Fade(color,Mathf.Sin(u*Mathf.PI)),salt,u,clock,true);
                }
            }
            if(Signal(i,times[i]))
            {
                bool inside=Vector3.ProjectOnPlane(Body-p,up).sqrMagnitude<=radius*radius&&hero.FeetY<p.y+1.37f;
                Contact(i,inside,p+up*.571f,p,boss.runeDamage*.71f,1.52f,.73f);
                CalligraphyVisualContact.Publish(transform,p,p+up,1.06f,up*4.7f);
                boss.ink.Burst(p,.813f,9);
                InkFoley.Play(InkFoley.Sound.Rain,p,.427f,.92f+.071f*i);
                ink.Pool(p,face,radius*.81f,radius,.847f,5.31f);
            }
            if(f>=0&&last<times[i])ReleaseInk(p+up*.12f,up*4.67f,.286f,89);
        }
    }
    void Tide()
    {
        const float maximum=8.56f;
        float prep=Pulse(clock,.02f,.439f,.61f,.73f);
        var p=start+up*.073f;
        LoadBrush(prep,1.74f);
        if(Signal(2,1.32f))InkFoley.Play(InkFoley.Sound.Surge,p,.512f,1.189f);
        for(int i=0;i<2;i++)
        {
            float launch=i==0?.65f:1.98f;
            float phase=clock-launch;
            float duration=i==0?.684f:.743f;
            float u=Mathf.Clamp01(phase/duration);
            if(Signal(i,launch))
            {
                brokenWave[i]=0;
                InkFoley.Play(InkFoley.Sound.Flood,p,i==0?.598f:.726f,i==0?1.342f:.877f);
                ink.Pool(p,face,.916f,.88f,.89f,4.1f);
                ink.Burst(p,.623f,5);
            }
            if(phase<0||phase>duration+.31f)continue;
            float fade=1-Gate(u,.83f,1);
            float radius=Mathf.Lerp(.37f,maximum,u);
            float before=Mathf.Lerp(.37f,maximum,Mathf.Clamp01((last-launch)/duration));
            var foot=Foot;
            float d=Vector3.ProjectOnPlane(foot-p,up).magnitude;
            float h=i==0?.433f:.591f;
            if(d<maximum+.42f&&Signal(4+i,launch+duration*Mathf.Clamp01(d/maximum)))
                InkFoley.Play(InkFoley.Sound.Pool,p+InkboundStage.Planar(foot-p,face)*radius,.38f,1.067f);
            // Cut only the sector that meets the blade or petal. Keep the other crest alive.
            if(last<launch+duration)
            {
                for(int j=0;j<18;j++)
                {
                    if((brokenWave[i]&(1<<j))!=0)continue;
                    var bearing=Rotate(face,right,(j+.5f)*Mathf.PI/9);
                    var centre=p+up*h;
                    if(PlayerInkArts.ScatterIncoming(centre+bearing*before,centre+bearing*radius,.43f))
                        brokenWave[i]|=1<<j;
                }
            }
            int sector=Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(Vector3.Dot(foot-p,right),Vector3.Dot(foot-p,face))*9/Mathf.PI,18))%18;
            if(last<launch+duration&&(brokenWave[i]&(1<<sector))==0)
                Contact(i,d>=before-.253f&&d<=radius+.253f&&foot.y-p.y<h&&foot.y>p.y-.81f,p+up*.81f,foot,boss.frontalPulses.damage*(i==0?1:1.3f),2.2f);
            if(fade<=0)continue;

            for(int j=0;j<18;j++)
            {
                if((brokenWave[i]&(1<<j))!=0)continue;
                var dir=Rotate(face,right,j*Mathf.PI/9);
                float l=(.51f+.47f*Mathf.Cos(j*13+clock*12));
                var q=p+dir*radius;
                float y=h*(.45f+.55f*l);
                InkPerforations.Current?.Trace(p+dir*before+up*.364f,q+up*.364f,.577f,12);
                // Irregular foaming front with an open trailing edge. It exists
                // only while the wave moves, with no separate hazard perimeter.
                for(int k=0;k<14;k++)
                {
                    float salt=Mathf.Repeat(k*.618f+j*.771f,1);
                    float t=Mathf.Repeat(clock*(1.831f+salt)+k*.419f,1);
                    var cast=Rotate(face,right,(j+salt)*Mathf.PI/9);
                    var at=p+cast*(radius-.89f*t*t)+up*(y*(.18f+Mathf.Sin(t*Mathf.PI)));
                    float width=.149f+.35f*Mathf.Repeat(k*.414f+j*.636f,1);
                    float alpha=fade*(1-t*t)*.918f;
                    marks.Drift(at,width,width*.882f,salt*6+t,k%7==1?Mist(alpha):Soot(alpha),salt,t,clock,k%3!=2);
                }
            }
            if(clock>=renderNext)
            {
                renderNext=clock+.084f;
                for(int j=0;j<9;j++)
                {
                    float angle=j*(Mathf.PI*2/9)+u*3.47f;
                    if((brokenWave[i]&(1<<(Mathf.FloorToInt(angle*9/Mathf.PI)%18)))!=0)continue;
                    var dir=Rotate(face,right,angle);
                    var q=p+dir*radius;
                    ink.Pool(q,dir,.19f,.577f,.623f,2.681f);
                    ink.Fling(q+up*.21f,dir*(4.3f+i)+up*2.889f,.347f,16,.46f);
                    CalligraphyVisualContact.Publish(transform,q-dir*.48f,q,.667f,dir*7.5f);
                }
            }
        }
        float retreat=Pulse(clock,1.236f,1.416f,1.917f,2.02f);
        if(retreat>0)
        {
            for(int k=0;k<86;k++)
            {
                float salt=Mathf.Repeat(.628f*k,1);
                float u=Gate(clock,1.287f+.13f*salt,1.94f+.07f*salt);
                var dir=Rotate(face,right,k*2.4f+u*.59f);
                var at=p+dir*(.51f+(1-u)*(4.53f+salt*3.47f))+up*(.142f+.392f*salt*u);
                marks.Drift(at,.32f,.248f,k,Mist(retreat*.58f),salt,u,clock,true);
            }
        }
    }
}
