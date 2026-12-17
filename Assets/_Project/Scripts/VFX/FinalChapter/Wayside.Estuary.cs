using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class Wayside
{
    struct InFlight
    {
        internal Transform bird,port,starboard;
    }

    struct Boat
    {
        internal Transform boat;
        internal Vector3 mooring;
        internal float yaw;
    }

    Mesh shore;
    InFlight[] gulls;
    Boat[] boats;

    // Same coastline as JapaneseVillageBuilder. Sample the final terrain for the
    // actual foot of the beach, including height-map quantisation and painted slopes.
    static float MeanShore(float x)=>-70+9*Mathf.Sin(x*.018f+.6f)+4*Mathf.Sin(x*.05f+1.1f);

    void Beach(Terrain land)
    {
        Shader shader=Resources.Load<Shader>(Art+"Swash");
        if(!shader||!shader.isSupported)return;
        var m=new Material(shader){name="潮汐 • 灘痕"};
        owned.Add(m);
        m.SetTexture("_Erosion",stone);
        const int columns=413,rows=13;
        var p=new Vector3[columns*rows];
        var uv=new Vector2[p.Length];
        var triangles=new int[(columns-1)*(rows-1)*6];
        int idx=0;
        for(int i=0;i<columns;i++)
        {
            float x=(i-(columns-1)*.5f)*.64f;
            float z=MeanShore(x);
            for(int j=0;j<rows;j++)
            {
                int n=i*rows+j;
                var q=new Vector3(x,0,z-5.13f+.78f*j);
                q.y=land.SampleHeight(q)+land.transform.position.y;
                uv[n]=new Vector2(x,q.y);
                q.y=Mathf.Max(.107f,q.y+.036f);
                p[n]=q;
                if(i==0||j==0)continue;
                triangles[idx++]=n-rows-1;triangles[idx++]=n-rows;triangles[idx++]=n;
                triangles[idx++]=n-rows-1;triangles[idx++]=n;triangles[idx++]=n-1;
            }
        }
        shore=new Mesh{name="Wrack line",vertices=p,uv=uv,triangles=triangles};
        shore.RecalculateBounds();
        shore.UploadMeshData(true);
        var go=new GameObject("灘 • 逐浪");
        go.transform.SetParent(transform,false);
        go.AddComponent<MeshFilter>().sharedMesh=shore;
        var renderer=go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=m;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
    }

    void Estuary()
    {
        var pack=InkFolio.Read("Estuary");
        var coast=GameObject.Find("Coast");
        if(!pack||!coast||!Terrain.activeTerrain)return;
        var land=Terrain.activeTerrain;
        Beach(land);

        Transform Detail(string key,Vector3 p,float yaw=0,float size=1,bool cast=false,Material pigment=null)
        {
            var renderer=Place(key,p,yaw,Vector3.one*size,pigment,pack);
            if(!cast)renderer.shadowCastingMode=ShadowCastingMode.Off;
            return renderer.transform;
        }
        Vector3 Above(float x,float z)
        {
            var p=new Vector3(x,0,z);
            p.y=land.SampleHeight(p)+land.transform.position.y;
            return p;
        }

        var pier=coast.transform.Find("Pier");
        if(pier)
        {
            for(int s=-1;s<=1;s+=2)
            for(int i=0;i<11;i++)
            {
                var p=pier.position+new Vector3(1.7f*s,.576f,-2-4*i);
                Detail("Knots",p,s<0?0:180,1,true);
                if(i==10||i==0 || (s<0&&i==9))continue;
                Detail("Bight",p,0,1,true);
                if((i+2*s+3)%4==0)Detail("Floats",p);
            }
            foreach(int i in new[]{1,4,8})
            {
                var q=pier.position+new Vector3(i==4?-1.08f:1.08f,.034f,-1.72f-4*i);
                Detail("Hank",q,i==4?0:180,.84f,true);
            }
        }
        foreach(Transform child in coast.transform)
        {
            bool moored=child.name=="Boat_Moored";
            if(!moored && child.name!="Boat_Beached")continue;
            var roof=Detail("Stern",child.position,0,1,true);
            roof.SetParent(child,false);
            roof.localPosition=Vector3.zero;
            roof.localRotation=Quaternion.identity;
            if(!moored) roof.localScale=new Vector3(.936f,.912f,.875f);
        }

        for(int j=0;j<52;j++)
        {
            float x=Range(-115,118);
            if(Mathf.Abs(x-22)<4.6f||Mathf.Abs(x)<3.5f)continue;
            var q=Above(x,MeanShore(x)+Range(13.53f,21.81f));
            if(q.y<1.34f||q.z>-42.7f)continue;
            Detail("Spinifex",q-Vector3.up*.024f,Range(0,360),Range(.64f,1.31f),true);
            if(j%3==0)Place("Shale",q,Range(0,360),Vector3.one*Range(.63f,1.25f));
        }
        for(int i=-37;i<=37;i++)
        {
            float x=i*2.94f+Range(-.83f,.83f);
            if(Mathf.Abs(x-22)<3.31f)continue;
            float yaw=-Mathf.Atan2(MeanShore(x+1)-MeanShore(x-1),2)*Mathf.Rad2Deg;
            var p=Above(x,MeanShore(x)+Range(3.11f,7.82f));
            var shells=Detail("Shells",p,yaw+Range(-5,5),Range(.58f,1.2f));
            var normal=land.terrainData.GetInterpolatedNormal((x-land.transform.position.x)/land.terrainData.size.x,
                (p.z-land.transform.position.z)/land.terrainData.size.z);
            shells.rotation=Quaternion.FromToRotation(Vector3.up,normal)*shells.rotation;
        }

        var haze=Surface("Coastal light",0);
        haze.SetColor("_Sun",new Color(.664f,.76f,.857f));
        haze.SetFloat("_Far",.00314f);
        void Bluff(int k,float x,float z,float a,float h,float w)
        {
            var cliff=Detail("Headland"+k,new Vector3(x,-1.1f,z),a,1,false,haze);
            cliff.localScale=new Vector3(w,h,w);
            cliff.GetComponent<MeshRenderer>().meshLodSelectionBias=0;
        }
        Bluff(1,-189,-119,147,1.19f,1.64f);
        Bluff(0,-126,-164,-32,.526f,.811f);
        Bluff(1,-133,-207,-12,.655f,1.41f);
        Bluff(0,-72,-236,16,.617f,.942f);
        Bluff(1,-21,-292,32,.456f,1.56f);
        Bluff(0,112,-227,-16,.94f,1.71f);
        Bluff(1,139,-162,-18,.4f,.749f);
        Bluff(0,208,-152,46,1.027f,1.63f);

        boats=new Boat[4];
        void Sail(int id,float x,float z,float yaw,float scale)
        {
            var p=new Vector3(x,0,z);
            boats[id]=new Boat{boat=Detail("FairWind",p,yaw,scale,false,haze),mooring=p,yaw=yaw};
        }
        Sail(0,-55,-131,68,.878f);
        Sail(1,-39,-165,73,.731f);
        Sail(2,57,-144,-64,1.037f);
        Sail(3,88,-198,-82,.684f);
        gulls=new InFlight[9];
        for(int k=0;k<gulls.Length;k++)
        {
            var body=Detail("Gull",Vector3.zero,0,Range(.84f,1.27f));
            Transform Wing(int side)
            {
                var f=Detail("GullWing",Vector3.zero);
                f.SetParent(body,false);
                f.localPosition=new Vector3(side*.034f,0,0);
                f.localScale=new Vector3(side,1,1);
                return f;
            }
            gulls[k]=new InFlight{bird=body,port=Wing(-1),starboard=Wing(1)};
        }
        Sails();
    }

    void Sails()
    {
        if(boats==null)return;
        for(int i=0;i<boats.Length;i++)
        {
            var s=boats[i];
            float a=i*7.13f+age;
            Vector3 motion=new Vector3(Mathf.Sin(a*.0236f)*13,.077f*Mathf.Sin(a*1.15f),Mathf.Sin(a*.031f)*4);
            s.boat.SetPositionAndRotation(s.mooring+motion,Quaternion.Euler(.72f*Mathf.Sin(a*.93f),s.yaw+Mathf.Sin(a*.048f)*7,
                3.62f+1.45f*Mathf.Sin(a*.83f)));
        }
        for(int i=0;i<gulls.Length;i++)
        {
            var g=gulls[i];
            float radius=16.34f+i*3.48f;
            float t=age*(.22f+.007f*i)+i*3.59f;
            float d=2.1f*Mathf.Sin(t*1.71f+i*2.74f);
            float glide=Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Cos(t*5.73f+.64f*i)*2.4f));
            var p=new Vector3((i<4?-16:39)+radius*Mathf.Cos(t),
                6.88f+d+.44f*i,-90+radius*.47f*Mathf.Sin(t));
            var f=new Vector3(-Mathf.Sin(t),.13f*Mathf.Cos(t*1.71f+i*2.74f),.47f*Mathf.Cos(t));
            float bank=15f+7.3f*Mathf.Sin(3*t);
            g.bird.SetPositionAndRotation(p,Quaternion.LookRotation(f)*Quaternion.AngleAxis(bank,Vector3.forward));
            float tilt=14+glide*36*Mathf.Sin(age*18.7f+i*5.33f);
            g.port.localRotation=Quaternion.AngleAxis(-tilt,Vector3.forward);
            g.starboard.localRotation=Quaternion.AngleAxis(tilt,Vector3.forward);
        }
    }
}
