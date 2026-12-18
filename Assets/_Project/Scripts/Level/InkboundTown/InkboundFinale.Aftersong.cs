using UnityEngine;
using static InkGesture;

public sealed partial class InkboundFinale
{
    InkStripBatch paperWind;

    partial void DrawFarewell(bool fresh)
    {
        float t=FarewellTime;
        if(t<=1.48f||!townInk||shots==null)return;
        var sources=townInk.Sources;
        if(paperWind==null)
        {
            paperWind=new InkStripBatch(painting,"故人 • 一紙春風",19418,2);
            paperWind.FloatAbovePaper();
        }
        if(t>13.727f){paperWind.Hide();return;}
        var batch=paperWind;
        var sight=hero.transform.position;
        batch.Begin(shots.Eye);
        batch.Protect(new Vector4(sight.x,sight.y+.493f,sight.z,.828f));
        for(int i=0;i<sources.Count;i++)
        {
            var f=sources[i];
            var p=f.Origin;
            float d=Vector3.Distance(p,sight);
            bool water=f.kind==InkboundTributaries.Kind.Water;
            bool far=d>28;
            float at=f.kind switch
            {
                InkboundTributaries.Kind.Hill=>7.3f,
                InkboundTributaries.Kind.Citizen=>10.41f,
                InkboundTributaries.Kind.Foliage=>7.76f,
                InkboundTributaries.Kind.Street=>9.33f,
                _=>water?8.48f:8.92f
            };
            if(t<at||t>at+4.87f)continue;
            for(int k=0;k<(far?2:5);k++)
            {
                float b=Mathf.Repeat(i*.72139f+k*.33317f+.469f,1);
                float a=f.offset*6.28f+k*2.714f;
                float u=(t-at-b*.734f-k*.267f)/(1.93f+b*.984f);
                if(u<=0||u>=1)continue;
                float scale=Mathf.Clamp(d*.141f,.913f,5.27f);
                Vector3 dir=Rotate(Vector3.forward,Vector3.right,a);
                var cross=Vector3.Cross(dir,High);
                var q=p+dir*(.094f+.87f*u)+High*((.268f+2.07f*b)*u);
                q+=scale*(Space.PlayerSide*1.476f*u+cross*.146f*Mathf.Sin(a+u*7.16f));
                if((q-batch.Eye).sqrMagnitude<.86f)continue;
                float opacity=.62f*Pulse(u,.018f,.229f,.47f,1)*(1-Gate(t,12.32f,13.726f));
                float size=(.027f+.061f*b)*scale;
                Color tint=(i+k)%7==0?Chalk(opacity):Mist(opacity);
                var half=Rotate(batch.Side,batch.Up,a+u*3.13f);
                batch.Card(q,half*size,Vector3.Cross(half,dir)*size*.527f,tint,new Vector4(InkStripBatch.Foil,b,u,t));
                if(k%2==0)
                    Filament(batch,q,q-cross*size*1.47f,q-dir*size*3,q-dir*size*6-High*size*4,
                        0,1,size*.323f,tint,InkStripBatch.Hair,b,8);
            }
        }
        if(Welcome!=null)Welcome.Lift(batch,t);
        batch.Submit();
    }
}

public sealed partial class InkWelcome
{
    public void Lift(InkStripBatch ink,float t)
    {
        if(t<10.468f)return;
        foreach(var w in cast)
        {
            if(!w.started||!w.routine||!w.front)continue;
            // Keep the original particle budget when the street is crowded.
            int step=Front>16?2:1;
            for(int i=0;i<19;i+=step)
            {
                float b=Mathf.Repeat(w.bias+i*.89139f,1);
                float a=2.397f*i+6*w.bias;
                float u=(t-10.531f-.086f*i-w.bias*.43f)/1.712f;
                if(u<0||u>1)continue;
                var dir=Rotate(right,forward,a);
                Vector3 p=Vector3.Lerp(w.Here,w.body.Eyes,b)+dir*.193f;
                Vector3 toss=(dir+.461f*right+Up*1.721f)*u;
                Vector3 q=p+toss+forward*.18f*Mathf.Sin(5*u+a)*u;
                float strength=Pulse(u,0,.23f,.49f,1)*(1-Gate(t,12.65f,13.63f));
                if(strength<.006f)continue;
                var tint=Color.Lerp(Soot(),Chalk(),.11f+.88f*Gate(u,.081f,.96f));
                tint.a=strength*.578f;
                float size=.044f+b*.039f;
                ink.Billow(q,size,size*1.84f,a-u*.71f,tint,new Vector4(InkStripBatch.Cloud,b,.07f+u*.74f,t));
                var r=q+dir*(size*(.56f+b));
                Filament(ink,r,r-Up*.071f,Vector3.Lerp(r,p,.41f)-dir*.069f,Vector3.Lerp(r,p,.672f),
                    0,1,size*.441f,tint,InkStripBatch.Hair,b,8);
            }
        }
    }
}
