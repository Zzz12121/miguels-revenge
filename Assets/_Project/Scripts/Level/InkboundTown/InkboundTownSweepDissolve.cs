using UnityEngine;

/// The avatar rides across the paper, never removing a supporting structure or a person.
/// Fan angles are supplied by the same animation that moves the brush and tests player damage.
[DefaultExecutionOrder(10950)]
public sealed class InkboundTownSweepDissolve : MonoBehaviour
{
    readonly InkboundDisturbanceSource[] fan=new InkboundDisturbanceSource[5];
    float last=-100;
    Vector4 size;
    public int DissolvedObjects=>0;
    public int PendingObjects=>Time.time-last<.11f?active:0;
    public int Sweeps {get;private set;}
    int active;

    public void Sweep(Vector3 origin,Vector3 forward,float from,float to,float radius,float width,float height)
    {
        if(!isActiveAndEnabled || radius<=0)return;
        forward=Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
        float travel=radius*Mathf.Abs(to-from)*Mathf.Deg2Rad;
        Vector3 a0=Quaternion.AngleAxis(from,Vector3.up)*forward;
        Vector3 a1=Quaternion.AngleAxis(to,Vector3.up)*forward;
        var pierce=InkPerforations.Current;
        if(pierce&&travel>.0002f)for(int i=1;i<=13;i++)
        {
            var level=origin+Vector3.up*(i%2==0?.811f:1.562f);
            float r=radius*i/13f;
            pierce.Trace(level+a0*r,level+a1*r,1.084f,travel/Mathf.Max(.005f,Time.deltaTime));
        }
        float footprint=Mathf.Clamp(width*.33f,.57f,1.65f);
        active=Mathf.Clamp(Mathf.CeilToInt(travel/(footprint*1.11f)),1,fan.Length);
        for(int j=0;j<active;j++)
        {
            if(!fan[j])
            {
                var holder=new GameObject("法相流墨 "+j);
                holder.transform.SetParent(transform,false);
                fan[j]=holder.AddComponent<InkboundDisturbanceSource>();
            }
            float a=Mathf.Lerp(from,to,(j+.5f)/active);
            Vector3 axis=Quaternion.AngleAxis(a,Vector3.up)*forward;
            var start=origin+Vector3.up*Mathf.Min(1.39f,height*.38f);
            var tangent=Vector3.Cross(Vector3.up,axis)*Mathf.Sign(to-from);
            fan[j].enabled=true;
            fan[j].SetVisualSweep(start,start+axis*radius,footprint,tangent*11);
        }
        for(int j=active;j<fan.Length;j++)if(fan[j])fan[j].enabled=false;
        if(Time.time-last>.13f)Sweeps++;
        last=Time.time;
        size=new Vector4(radius,width*.68f,height,1);
        Shader.SetGlobalVector("_IT_Rake",origin);
        Shader.SetGlobalVector("_IT_Undertow",new Vector4(forward.x,forward.z,from*Mathf.Deg2Rad,to*Mathf.Deg2Rad));
        Shader.SetGlobalVector("_IT_RakeSize",size);
    }

    void LateUpdate()
    {
        if(size.w<=0)return;
        float age=Time.time-last;
        if(age>.09f&&active!=0)
        {
            foreach(var src in fan)if(src)src.enabled=false;
            active=0;
        }
        size.w=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.94f));
        Shader.SetGlobalVector("_IT_RakeSize",size);
    }
    void OnDisable()
    {
        size=Vector4.zero;
        Shader.SetGlobalVector("_IT_RakeSize",size);
        foreach(var src in fan)if(src)src.enabled=false;
        active=0;
    }
}
