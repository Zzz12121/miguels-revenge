using System;
using UnityEngine;

internal sealed class InkWakeStream : IDisposable
{
    readonly InkStripBatch batch;
    readonly InkWakeVolume volume;
    InkboundTownInkSettings settings;
    public bool VolumeActive=>volume.Showing;
    public int Vertices=>batch.Count;
    public int CapacityDrops=>batch.Overflow;
    public InkWakeStream(Transform parent)
    {
        batch=new InkStripBatch(parent,"散墨 • 懸浮、洇散、落絮",65528);
        volume=new InkWakeVolume(parent);
    }

    public void Begin(Camera camera,Vector3 focus,InkboundTownInkSettings palette)
    {
        batch.Begin(camera);
        volume.Begin(focus);settings=palette;
    }

    // Submission deliberately takes no anchor. The only thing which still knows the
    // original mesh is the spring solver. A clump can leave a hole, drift free and
    // subsequently land on a sleeve that has moved during the intervening gesture.
    public void DrawWake(Vector3 p,Vector3 jet,Vector3 curl,float radius,float strength,float seed,float age,bool rich)
    {
        if(strength<.013f)return;
        float opacity=settings.inkDensity*strength;
        float spin=seed*83.62f;
        float rate=1.1f+.65f*Mathf.Repeat(seed*9.01f,1);
        float clock=age*rate;
        float turbulence=Mathf.Sin(clock*4.25f+spin);
        var axis=jet.sqrMagnitude<.037f?Vector3.up:jet.normalized;
        float stretch=Mathf.Clamp01(jet.magnitude*.346f);
        // Leave a tail in the advected density field, never as a segment or spline.
        volume.Splat(p,jet+curl*.27f,radius*1.061f,opacity*(.84f+.21f*turbulence));
        float angle=spin+(.27f+.31f*seed)*age+.217f*turbulence;
        if(!rich&&seed>.61f)return;
        float slip=clock*.76f+Mathf.Repeat(seed*5.27f,1)*.635f;
        float f=Mathf.Repeat(slip,1);
        float envelope=1-InkGesture.Gate(f,.71f,1);
        if(slip>=1)envelope*=InkGesture.Gate(f,0,.18f);
        if(seed<.726f||!rich)
        {
            // Loose dark islands embedded in a much paler turbulent wash.
            bool dark=seed<.247f;
            float r=radius*(dark?.701f:2.052f)*(.816f+.36f*f+.22f*turbulence);
            float alpha=opacity*(dark?.884f:.331f)*envelope;
            var ink=new Color(.0027f,.0041f,.0063f,alpha);
            batch.Drift(p,r,r*(.81f+.45f*stretch+.28f*turbulence),angle,ink,seed,.083f+.917f*f,clock,dark);
        }
        else
        {
            // Satellite droplets move independently. No connecting string, including
            // on the first/last frame or when the player stands in the middle of a table.
            var loose=p+radius*(curl*(.53f+.396f*turbulence)+axis*(.441f+stretch));
            float s=radius*(.034f+.128f*Mathf.Repeat(seed*39.31f,1));
            if(seed>.818f)
            {
                batch.Billow(loose,s,s*(1+stretch*.895f),angle,new Color(.003f,.004f,.006f,opacity*.831f),
                    new Vector4(InkStripBatch.Mote,seed,0,clock));
            }
            else
            {
                float r=radius*(.315f+.115f*turbulence);
                batch.Billow(loose,r,r*(.77f+.59f*stretch),angle,new Color(.004f,.006f,.009f,.768f*opacity),
                    new Vector4(11,seed,.21f+.76f*f,clock));
            }
        }
    }
    public void Inject(Vector3 p,Vector3 v,float width,float strength)=>volume.Splat(p,v,Mathf.Max(.031f,width),strength);
    public void End(float dt)
    {
        batch.Submit();
        volume.Step(dt,settings.volumeInk,settings.inkDensity);
    }
    public void Dispose(){batch.Dispose();volume.Dispose();}
}
