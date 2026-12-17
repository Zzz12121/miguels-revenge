using UnityEngine;

public sealed partial class InkboundRiverfront
{
    InkFolio quay;
    Material oiledSilk;
    readonly Transform[] boats=new Transform[4];
    readonly Vector3[] berths=new Vector3[4];
    readonly float[] yawAtMoor=new float[4];
    static readonly int MoorA=Shader.PropertyToID("_IT_MoorA"),MoorB=Shader.PropertyToID("_IT_MoorB");

    static float Along(float z)=>Mathf.Atan(.133f*Mathf.Cos((z+12)*.035f))*Mathf.Rad2Deg;
    static Vector3 BankAt(int side,float distance,float z,float height=.064f)=>new(River(z)+side*distance,height,z);
    Transform AtBerth(Transform parent,int side,float d,float z,string label,float height=.06f)
    {
        var tr=Root(parent,label,BankAt(side,d,z,height));
        tr.localRotation=Quaternion.Euler(0,Along(z)+(side<0?180:0),0);
        return tr;
    }
    Transform Wharf(Transform parent,string key,Vector3 p,float yaw=0,float size=1,Material dye=null)
    {
        if(key=="Oilpaper")dye=oiledSilk;
        var tr=Add(parent,quay[key],dye?dye:timber,p,yaw,Vector3.one*size,true,key!="CreelNet");
        if(tr)tr.GetComponent<InkboundEcho>().sampleCount=key=="ReedCabin"||key=="Pontoon"?320:162;
        return tr;
    }

    void Dock(Transform parent,int side,float z,int index)
    {
        var landing=AtBerth(parent,side,4.933f,z,"舟渡 • 棧橋與漁網",-1.252f);
        Wharf(landing,"Pontoon",Vector3.zero);
        Wharf(landing,"LandingSteps",new Vector3(.704f,.492f,.21f),0,1,stone);
        Wharf(landing,"CreelNet",new Vector3(-.849f,.489f,1.086f),88,.846f);
        Wharf(landing,"FishTrap",new Vector3(-.51f,.495f,-1.087f),34,.925f);
        Wharf(landing,"Catch",new Vector3(.16f,.497f,1.379f),3,.96f,china);
        Goods(landing,"Basket2",new Vector3(.838f,.50f,-1.54f),27,.77f);
        Range(landing,72);
        var stand=AtBerth(parent,side,7.489f,z,"補網與曬魚");
        Wharf(stand,"CreelNet",new Vector3(-.64f,0,0),89,.639f);
        Wharf(stand,"SaltFish",new Vector3(.61f,0,-2.267f),95,.94f);
        Wharf(stand,"Catch",new Vector3(-.17f,0,-2.205f),92,1.16f,china);
        Goods(stand,"Basket1",new Vector3(-.11f,0,1.28f),24,.97f);
        Goods(stand,"Seat",new Vector3(.62f,0,1.473f),86,1.09f);
        Wharf(stand,"Oilpaper",new Vector3(1.08f,0,.899f),28,1.018f);
        Sprig(stand,"Bamboo",new Vector3(.8f,0,2.57f),-12,.82f);
        Range(stand,45);
        float d=z+(index==0?-5.85f:5.81f);
        var mooring=AtBerth(parent,side,3.986f,d,"泊舟 • 竹篷烏艄",-1.243f);
        boats[index]=Wharf(mooring,"ReedCabin",Vector3.zero,0,1);
        yawAtMoor[index]=(index%2==0?180:0)+6.64f;
        if(boats[index])
        {
            boats[index].localRotation=Quaternion.Euler(0,yawAtMoor[index],0);
            berths[index]=boats[index].position;
        }
        Range(mooring,74);
        var clump=AtBerth(parent,side,5.47f,d-.44f,"泊岸荷葉",-1.254f);
        for(int i=0;i<6;i++)
        {
            var loc=new Vector3(-.44f-.26f*Mathf.Sin(2*i),0,-2.82f+1.094f*i);
            Sprig(clump,i%3==0?"Reed":"Lotus",loc,i*57+31,.87f+Mathf.Cos(i*2)*.18f);
        }
        Range(clump,39);
    }

    void LanternPost(Transform tr,Vector3 position,float yaw=0)
    {
        Wharf(tr,"WatchLight",position,yaw,1);
        for(int k=-1;k<=1;k+=2)
        {
            var pos=position+Quaternion.Euler(0,yaw,0)*new Vector3(0,1.676f,k*.441f);
            var light=Add(tr,houses["SilkLantern"],lantern,pos,66+k*11,Vector3.one*.597f,true);
            Swing(light,k+position.x,.79f,2.53f);
        }
    }
    void Bridge(Transform scenery,float z)
    {
        var bridge=Root(scenery,"拱橋 • 望柱與石券",new Vector3(River(z),0,z));
        // A stone facing on the original deck, not an extra walkable surface.
        Add(bridge,quay["CarvedParapet"],stone,Vector3.zero,0,Vector3.one,false,false);
        for(int side=-1;side<=1;side+=2)
        {
            var at=Root(bridge,"橋市 • 紙燈",Vector3.zero);
            LanternPost(at,new Vector3(side*10.441f,.061f,-2.577f));
            LanternPost(at,new Vector3(side*10.441f,.061f,2.577f));
            Goods(at,"Planter",new Vector3(side*10.47f,.071f,3.23f),18,1.235f);
            Sprig(at,side<0?"PottedPlum1":"Bamboo",new Vector3(side*10.47f,.66f,3.23f),93,.907f);
            Range(at,54);
            for(int k=-1;k<=1;k+=2)
            {
                var w=Root(bridge,"水關 • 石縫",new Vector3(side*7.811f,.035f,k*2.99f));
                Sprig(w,"Ivy",new Vector3(.26f,.244f,-k*.064f),k>0?180:0,.78f);
                Sprig(w,"Sedge",new Vector3(.11f,0,-k*.073f),71,1.13f);
                Goods(w,"Pebbles",new Vector3(.01f,.029f,0),5,1.14f,stone);
                Range(w,34);
            }
        }
        Range(bridge.GetChild(0),103);
    }

    void RiversideTable(Transform scenery,int side,float z,int variant)
    {
        var porch=AtBerth(scenery,side,7.28f,z,"沿河 • 素茶與點心");
        int style=variant%3;
        Goods(porch,style==1?"Counter4":style==2?"Counter6":"Counter1",new Vector3(.1f,0,.21f),90,.91f);
        if(variant%2==0)
        {
            Wharf(porch,"Oilpaper",new Vector3(-.56f,0,-.28f),7,.959f);
            Goods(porch,"Seat",new Vector3(.45f,0,1.7f),-3,1.087f,timber);
            Goods(porch,"Tea",new Vector3(.45f,.546f,1.7f),-3,.965f);
        }
        else
        {
            Wharf(porch,"SaltFish",new Vector3(-.48f,0,-.28f),90,1.028f);
            Goods(porch,"Basket0",new Vector3(.31f,0,-1.265f),16,.934f);
            Goods(porch,"Basket2",new Vector3(.47f,0,1.679f),-3,.827f);
        }
        Goods(porch,"Planter",new Vector3(-.254f,0,2.42f),13,.947f);
        Sprig(porch,style==1?"PottedPlum0":style==2?"Plantain":"Bamboo",new Vector3(-.254f,.452f,2.42f),28,.63f);
        Range(porch,49);
    }
    partial void OtherDistricts(Transform scenery)
    {
        quay=InkFolio.Read("Quays");
        if(!quay)return;
        oiledSilk=Family("傘下 • 紙緣",4);
        oiledSilk.SetFloat("_Canopy",1);
        Dock(scenery,-1,-39,0);
        Dock(scenery,1,28,1);
        Dock(scenery,1,-32.16f,2);
        Dock(scenery,-1,6.7f,3);
        Shader.SetGlobalVector(MoorA,new Vector4(berths[0].x,berths[0].z,berths[1].x,berths[1].z));
        Shader.SetGlobalVector(MoorB,new Vector4(berths[2].x,berths[2].z,berths[3].x,berths[3].z));
        Bridge(scenery,-22);
        Bridge(scenery,53);
        RiversideTable(scenery,-1,-30,0);
        RiversideTable(scenery,1,-49.63f,1);
        RiversideTable(scenery,1,-13,4);
        RiversideTable(scenery,-1,-6,2);
        RiversideTable(scenery,1,9,2);
        RiversideTable(scenery,-1,28.6f,3);
        RiversideTable(scenery,1,41.1f,0);
        RiversideTable(scenery,-1,61.8f,4);
        Hills(scenery);
    }
    partial void Hills(Transform scenery);
    partial void AnimateDistrict()
    {
        for(int i=0;i<boats.Length;i++)
        {
            var hull=boats[i];
            if(!hull)continue;
            float t=Time.time*.92f+1.63f*i;
            hull.localPosition=new Vector3(.024f*Mathf.Cos(t*.72f),.023f*Mathf.Sin(t),.046f*Mathf.Cos(t*.49f));
            hull.localRotation=Quaternion.Euler(.483f*Mathf.Sin(t),yawAtMoor[i]+Mathf.Sin(t*.44f),1.31f*Mathf.Cos(t));
        }
    }
    partial void ReleaseDistrict()
    {
        Shader.SetGlobalVector(MoorA,Vector4.zero);
        Shader.SetGlobalVector(MoorB,Vector4.zero);
    }
}
