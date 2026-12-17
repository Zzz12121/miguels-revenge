using UnityEngine;
using static InkGesture;

// The original painting keeps its paper enclosure and reactive hanging strokes.
// Broken washes gather where the streams meet the plane, a quieter layer behind the dragons.
public sealed partial class CalligraphyPaintingWorld
{
    InkStripBatch fallingInk;

    void PaintCurtains(float fade)
    {
        if(fallingInk==null||!worldCamera)return;
        var mist=fallingInk;
        mist.Begin(worldCamera);
        var body=player.transform.position;
        mist.Protect(new Vector4(body.x,body.y,body.z,.934f));
        for(int i=0;i<curtains.Count;i+=3)
        {
            var stroke=curtains[i];
            var lower=stroke.line.transform.TransformPoint(stroke.points[34]);
            var gap=(lower-body).magnitude;
            if(Vector3.Dot(mist.View,lower-mist.Eye)<-19)continue;
            float shade=fade*(1-.66f*Gate(gap,28,122))*(.78f+.196f*Mathf.Cos(i*.821f));
            // The channels carry material downwards. Disturbance is already in the three animated paths.
            for(int j=0;j<16;j++)
            {
                var branch=curtains[i+j%3];
                float seed=Mathf.Repeat(stroke.seed+j*.71636f,1);
                float f=Mathf.Repeat(seed+age*(.102f+.023f*Mathf.Cos(j*1.73f)),1);
                float h=f*31+2;
                int k=(int)h;
                Vector3 p=branch.line.transform.TransformPoint(Vector3.Lerp(branch.points[k],branch.points[k+1],h-k));
                float a=seed*6.28f+age*.281f;
                float w=Mathf.Sin(f*Mathf.PI);
                float size=1.15f+2.13f*seed;
                var offset=Rotate(Vector3.forward,Vector3.right,a)*((.32f+seed)*w*1.36f);
                bool white=j%5==2;
                var tone=white?Chalk(shade*w*.671f):Soot(shade*w*.564f);
                mist.Drift(p+offset,size,size*(2.02f-.47f*seed),.41f*Mathf.Cos(a),tone,seed,f,age,j%4==1);
                if(j%3==0)
                    mist.Card(p+offset*2,worldCamera.transform.right*(.115f*size),Vector3.up*(size*.461f),
                        Soot(w*shade*.68f),new Vector4(InkStripBatch.Mote,seed,f,age));
            }
            // Broken horizontal echoes close the silhouettes at their base.
            Vector3 contact=lower;
            contact.y=transform.position.y+.067f;
            for(int q=0;q<4;q++)
            {
                float seed=Mathf.Repeat(q*.715f+i*.7516f,1);
                float f=Mathf.Repeat(seed+age*.276f,1);
                float r=1.14f+f*5.42f;
                float weight=shade*(1-Gate(f,.2f,1))*Gate(f,0,.134f);
                var begin=seed*360+f*39;
                Arc(mist,contact,Vector3.forward,Vector3.right,begin,246,r,
                    .374f*(1-f),Soot(weight*.736f),seed,.237f,.063f,InkStripBatch.Hair,23);
                var puff=contact+Vector3.up*f*3.69f+Rotate(Vector3.forward,Vector3.right,6.28f*seed)*r;
                mist.Drift(puff,4.78f,2.076f,f*.3f,Soot(.362f*weight),seed,f,age);
            }
        }
        mist.Submit();
    }
}
