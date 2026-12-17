using UnityEngine;

/// Shared brush vocabulary. All input points are world coordinates and all widths are half widths.
/// Outer wash, broken dry core and paper glint remain separate so the attack can end before its echo.
public static class InkGesture
{
    public static Color Soot(float a=1)=>new(.006f,.009f,.014f,a);
    public static Color Mist(float a=1)=>new(.16f,.19f,.20f,a);
    public static Color Chalk(float a=1)=>new(1.38f,1.29f,1.13f,a);
    public static Color Vermilion(float a=1)=>new(.756f,.248f,.062f,a);
    public static Color Fade(Color ink,float t){ink.a*=t;return ink;}
    public static float Ease(float t)=>Mathf.SmoothStep(0,1,t);
    public static float Gate(float t,float a,float b)=>Ease(Mathf.InverseLerp(a,b,t));
    public static float Pulse(float t,float a,float b,float c,float d)=>Gate(t,a,b)*(1-Gate(t,c,d));
    public static Vector3 Curve(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float u)
    {
        float v=1-u;
        return a*(v*v*v)+b*(3*u*v*v)+c*(3*u*u*v)+d*(u*u*u);
    }
    public static Vector3 Tangent(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float u)
    {
        float v=1-u;
        return (b-a)*(v*v)+(c-b)*(2*v*u)+(d-c)*(u*u);
    }
    public static Vector3 Rotate(Vector3 straight,Vector3 side,float rad)=>straight*Mathf.Cos(rad)+side*Mathf.Sin(rad);

    public static void Arc(InkStripBatch batch,Vector3 p,Vector3 at,Vector3 cross,float start,float span,
        float radius,float width,Color color,float seed=0,float flutter=.01f,float ridge=0,int kind=InkStripBatch.Ring,int steps=56)
    {
        if(radius<.006f||color.a<=.002f||width<=.001f||!batch.Reserve(steps+1))return;
        Vector4 brush=new(kind,seed,0,Time.time);
        var normal=Vector3.Cross(at,cross).normalized;
        for(int j=0;j<=steps;j++)
        {
            float u=(float)j/steps;
            float a=(start+u*span)*Mathf.Deg2Rad;
            Vector3 ray=Rotate(at,cross,a);
            float wobble=Mathf.Sin(a*5+seed*11)+Mathf.Cos(a*9+seed*13)*.41f;
            float h=width*(.84f+.16f*Mathf.Cos(a*7+seed));
            Vector3 w=ray*h+normal*ridge;
            batch.Pair(p+ray*(radius+wobble*flutter),w,u,color,brush);
        }
    }
    public static void Pool(InkStripBatch batch,Vector3 foot,float radius,float fill,float alpha=1)
    {
        if(alpha<.003f||radius<.06f)return;
        Vector3 p=foot+Vector3.up*.059f;
        float w=Mathf.Clamp(radius*.064f,.085f,.228f);
        Arc(batch,p,Vector3.forward,Vector3.right,0,360,radius,w*1.16f,Soot(alpha*.94f),.71f);
        Arc(batch,p,Vector3.forward,Vector3.right,0,360,radius-w*.72f,.041f,Chalk(alpha*.89f),.41f);
        Arc(batch,p,Vector3.forward,Vector3.right,79,-360*Mathf.Clamp01(fill),radius,w*.62f,Vermilion(alpha*.95f));
        for(int i=0;i<3;i++)
        {
            float x=(.17f+fill*.64f)*radius;
            Arc(batch,p,Vector3.forward,Vector3.right,i*120+fill*115,92,x,w*(.26f+.21f*fill),Soot(alpha*.74f),i,.026f,0,InkStripBatch.Stroke,14);
        }
    }
    public static void Ring(InkStripBatch batch,Vector3 p,float radius,float w,float alpha,float seed=0)
    {
        p+=Vector3.up*.05f;
        Arc(batch,p,Vector3.forward,Vector3.right,0,360,radius,w*1.17f,Soot(alpha),seed,.067f,w*.236f);
        Arc(batch,p,Vector3.forward,Vector3.right,0,360,radius+w*.46f,w*.27f,Chalk(alpha*.94f),seed,.064f,w*.222f);
        Arc(batch,p,Vector3.forward,Vector3.right,0,360,radius-w*.38f,w*.34f,Soot(alpha*.93f),seed+.3f,.086f);
    }
    public static void Line(InkStripBatch b,Vector3 from,Vector3 to,Vector3 side,float width,Color tone,float seed=0,int kind=InkStripBatch.Stroke)
    {
        if(tone.a<.003f||width<.001f||!b.Reserve(15))return;
        Vector4 stamp=new(kind,seed,0,Time.time);
        for(int i=0;i<=14;i++)
        {
            float u=i/14f;
            float wave=Mathf.Sin(u*Mathf.PI);
            var q=Vector3.Lerp(from,to,u)+side*(.16f*width*wave*Mathf.Cos(17*u+seed*9));
            b.Pair(q,side*(width*(.5f+.57f*wave)),u,tone,stamp);
        }
    }
    public static void Filament(InkStripBatch b,Vector3 a,Vector3 mid1,Vector3 mid2,Vector3 d,float start,float end,
        float width,Color color,int kind,float seed,int steps=21,float jitter=0,float phase=0)
    {
        if(color.a<.002f||width<.001f||Mathf.Abs(end-start)<.001f||!b.Reserve(steps+1))return;
        Vector4 brush=new(kind,seed,0,Time.time);
        Vector3 prev=Vector3.zero;
        for(int j=0;j<=steps;j++)
        {
            float u=j/(float)steps;
            float f=Mathf.Lerp(start,end,u);
            var p=Curve(a,mid1,mid2,d,f);
            var t=Tangent(a,mid1,mid2,d,f);
            var n=b.Normal(p,t);
            if(Vector3.Dot(prev,n)<0)n=-n;
            prev=n;
            float span=Mathf.Sin(Mathf.PI*u);
            float r=width*(.23f+span*.81f)*(1-.41f*u);
            p+=n*(jitter*span*Mathf.Sin(f*13+phase+seed*19));
            b.Pair(p,n*r,u,color,brush);
        }
    }
}
