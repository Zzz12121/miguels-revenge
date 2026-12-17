using UnityEngine;

public sealed partial class InkboundRiverfront
{
    InkFolio plants,wares;
    partial void LoadBooks()
    {
        plants=InkFolio.Read("Canopy");
        wares=InkFolio.Read("Wares");
    }
    partial void Finial(Transform tr)
    {
        Add(tr,wares["Paifang"],timber,Vector3.zero,0,Vector3.one);
        Add(tr,houses["SilkLantern"],lantern,new Vector3(-2.27f,4.06f,0),0,new Vector3(.73f,1.02f,1),true);
        Add(tr,houses["SilkLantern"],lantern,new Vector3(2.27f,4.06f,0),0,new Vector3(.73f,1.02f,1),true);
    }
    partial void SignBracket(Transform tr,float w,float d,int type,int serial)
    {
        if(type==7)return;
        float side=tr.right.z<0?-1:1;
        float x=side*(type==1?-1:1)*w*.317f;
        Add(tr,wares["SignHook"],timber,new Vector3(x,3.124f,-1.193f),0,Vector3.one,true);
    }

    Transform Sprig(Transform parent,string key,Vector3 p,float yaw,float size)
    {
        var tr=Add(parent,plants[key],green,p,yaw,Vector3.one*size,true,key!="Sedge"&&key!="Lotus");
        if(tr&&tr.TryGetComponent<InkboundEcho>(out var echo))
        {
            echo.flowStrength=.76f;
            echo.maximumDisplacement=1.19f;
            echo.sampleCount=key=="Sedge"?19:key=="Ivy"?84:key.Contains("Plum")?212:112;
        }
        return tr;
    }
    Transform Goods(Transform parent,string key,Vector3 p,float yaw,float size,Material dye=null)
    {
        var tr=Add(parent,wares[key],dye?dye:china,p,yaw,Vector3.one*size,true);
        if(tr&&key.StartsWith("Counter"))tr.GetComponent<InkboundEcho>().sampleCount=248;
        return tr;
    }
    partial void Showcase(Transform tr,int type,int serial,float w,float d,bool high,bool close)
    {
        var ledge=Root(tr,"窗下花枝",Vector3.zero);
        int side=serial%2==0?-1:1;
        bool balcony=type==1||type==2;
        float y=high?(balcony?4.27f:4.02f):3.24f;
        float depth=high?(balcony?-1.35f:-.43f):-1.19f;
        Sprig(ledge,"Ivy",new Vector3(side*w*.31f,y,depth),0,.67f);
        if(high&&type!=4)
        {
            Sprig(ledge,"Ivy",new Vector3(-side*w*.24f,y,depth),11,1.02f);
            if(balcony)
            {
                Goods(ledge,"Planter",new Vector3(w*.26f,3.48f,-.98f),0,.82f);
                Sprig(ledge,(serial%3==0?"PottedPlum0":"Plantain"),new Vector3(w*.26f,3.83f,-.98f),61,.452f);
            }
        }
        Range(ledge,32);
        var trade=Root(tr,"當街生意",Vector3.zero);
        float curb=close?.123f:.077f;
        if(type!=7)
        {
            float x=(type==1?1:-1)*w*.173f;
            var stand=Goods(trade,"Counter"+type,new Vector3(x,curb,-2.274f),type%3*3-3,1);
            if(type==1)
            {
                Goods(trade,"Seat",new Vector3(-1.477f,curb,-2.43f),-4,1,timber);
                Goods(trade,"Tea",new Vector3(-1.46f,curb+.512f,-2.42f),-4,.97f);
            }
            else
            {
                Goods(trade,"Basket"+(type==4?0:type==6?2:1),new Vector3(x+.715f,curb,-2.979f),27,.88f);
                Goods(trade,"Basket"+(type%3),new Vector3(x-.54f,curb,-2.982f),52,.96f);
                if(type==0 || type==3 || type==5)
                    Goods(trade,"Basket2",new Vector3(1.559f,curb,-2.258f),41,1);
            }
        }
        else
        {
            Goods(trade,"Seat",new Vector3(2.07f,curb,-2.06f),-26,1,timber);
            Goods(trade,"Tea",new Vector3(2.07f,curb+.514f,-2.06f),-26,1);
        }
        if(close||serial%3==1)
        {
            float x=w*.413f;
            bool tall=type==1||type==4||type==5;
            Goods(trade,"Planter",new Vector3(x,curb,-2.194f),0,1.04f);
            Sprig(trade,tall?"PottedPlum"+(serial%2):type==3?"Plantain":"Bamboo",new Vector3(x,curb+.479f,-2.194f),
                  type*61f,tall?.83f:.537f);
            Goods(trade,"Pebbles",new Vector3(x,curb,-2.179f),17,.98f,stone);
        }
        for(int i=0;i<3;i++)
        {
            float x=i==0?-2.42f:i==1?2.41f:.15f;
            Sprig(trade,"Sedge",new Vector3(x,curb-.023f,-1.587f),i*76+serial,.83f+.27f*Mathf.Sin(serial));
        }
        Range(trade,26);
        if(type==1)
        {
            var tearoom=Root(tr,"茶館 • 竹窗與案几",Vector3.zero);
            for(int k=-1;k<=1;k+=2)
            {
                Add(tearoom,houses["Blind"],timber,new Vector3(k*(w*.5f-.263f),2.606f,2.88f),90*k,
                    new Vector3(1.26f,.56f,1),true);
                Add(tearoom,houses["Blind"],timber,new Vector3(k*(w*.5f-.263f),2.545f,6.99f),90*k,
                    new Vector3(1.22f,.64f,1),true);
                for(int i=0;i<3;i++)
                    Add(tearoom,houses["SilkLantern"],lantern,new Vector3(k*2.63f,2.788f,1.135f+2.29f*i),
                        serial*35,Vector3.one*.66f,true);
                var p=new Vector3(k*3.811f,.19f,7.11f);
                Goods(tearoom,"Planter",p,0,.81f);
                Sprig(tearoom,"Bamboo",p+Vector3.up*.36f,53,.448f);
            }
            Range(tearoom,28);
        }
    }

    static float River(float z)=>Mathf.Sin((z+12)*.035f)*3.8f;
    static bool Landing(float z)=>Mathf.Abs(z+22)<4.7f||Mathf.Abs(z-53)<4.7f||
        Mathf.Abs(z+39)<3.78f||Mathf.Abs(z-28)<3.78f||Mathf.Abs(z+32.16f)<3.67f||Mathf.Abs(z-6.7f)<3.7f;
    partial void District()
    {
        var scenery=Root(transform,"江上暮春 • 植栽與水岸",Vector3.zero);
        for(int side=-1;side<=1;side+=2)
        {
            for(int j=0;j<32;j++)
            {
                float z=-66.4f+j*4.57f+side*1.56f;
                if(Landing(z))continue;
                float edge=River(z)+side*5.58f;
                var bank=Root(scenery,"蘆花與水草",new Vector3(edge,-1.247f,z));
                float seed=j*33.19f+side;
                Sprig(bank,"Reed",new Vector3(side*.039f,0,.46f),seed,1.23f+.4f*Mathf.Sin(seed));
                Sprig(bank,"Reed",new Vector3(-side*.13f,0,-.21f),seed+48,.89f);
                if(j%3!=1)Sprig(bank,"Lotus",new Vector3(-side*.82f,0,-.67f),seed,.87f);
                Sprig(bank,"Sedge",new Vector3(.65f*side,1.317f,.19f),seed,.91f);
                Range(bank,43);
                if(j%3==2 && !(side<0&&j==2))
                {
                    var p=Root(scenery,"岸樹",new Vector3(River(z)+side*8.05f,.034f,z));
                    var key=(j/3+side+1)%4;
                    string species=key==0?"CloudPine":key==1?"Plum0":key==2?"Plantain":"Bamboo";
                    Sprig(p,species,Vector3.zero,j*59.1f,1.16f+.26f*Mathf.Cos(seed));
                    for(int k=0;k<3;k++)Sprig(p,"Sedge",new Vector3(k*.29f-.33f,.02f,.47f),seed+43*k,.83f+k*.27f);
                    Goods(p,"Pebbles",new Vector3(.05f,.063f,.056f),13,1.69f,stone);
                    Range(p,54);
                }
            }
            for(int j=0;j<3;j++)
            {
                float z=-15.19f+j*15.84f;
                var tr=Root(scenery,"街口 • 探花",new Vector3(-39.386f+side*(3.691f+.23f*j),.125f,z+.52f*side));
                Sprig(tr,j==1?"CloudPine":"Plum"+(side==1?1:0),Vector3.zero,side*34+j*53,1.08f+j*.069f);
                Sprig(tr,"Sedge",new Vector3(-side*.15f,0,.35f),19,1.3f);
                Goods(tr,"Pebbles",new Vector3(.036f,0,0),36,1.73f,stone);
                Range(tr,62);
            }
        }
        OtherDistricts(scenery);
    }
    partial void OtherDistricts(Transform scenery);
}
