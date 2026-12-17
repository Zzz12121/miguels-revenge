using UnityEngine;

public sealed partial class InkboundRiverfront
{
    InkFolio landscape;

    void Copse(Transform tr,Vector3 at,string species,float size,float yaw,float distance=65)
    {
        var bed=Root(tr,"春樹",at);
        var tree=Add(bed,landscape[species],green,Vector3.zero,yaw,Vector3.one*size,true,false);
        if(tree)tree.GetComponent<InkboundEcho>().sampleCount=320;
        Range(bed,distance);
        var roots=Root(tr,"樹根積墨",at);
        Goods(roots,"Pebbles",new Vector3(.042f,.03f,0),yaw,1.67f,stone);
        for(int i=0;i<4;i++)
            Sprig(roots,"Sedge",new Vector3(.41f*Mathf.Cos(i*1.51f),.035f,.38f*Mathf.Sin(i*1.57f)),yaw+i*33,1.27f-.18f*i);
        Range(roots,29);
    }

    void Flowers(Transform tr,Vector3 p,int style,float scale)
    {
        var pot=Root(tr,"盆上花枝",p);
        Goods(pot,"Planter",Vector3.zero,style*34,scale);
        Add(pot,landscape["WhitePeony"],green,Vector3.up*(.472f*scale),style*37.562f,Vector3.one*scale,true,false);
        Range(pot,33);
    }

    void Courtyard(Transform scenery)
    {
        var garden=Root(scenery,"聽泉圍棋院",new Vector3(51,.08f,36));
        Copse(garden,new Vector3(-5.23f,0,-1.27f),"OldScholarTree",1.18f,-33);
        Copse(garden,new Vector3(5.79f,0,2.78f),"SilkWillow",1.073f,117);
        Copse(garden,new Vector3(12.11f,0,7.7f),"OldScholarTree",1.36f,39);
        Copse(garden,new Vector3(-2.89f,0,10.231f),"OldScholarTree",.79f,159);
        for(int side=-1;side<=1;side+=2)
        {
            var path=Root(garden,"月門 • 垂蘿",Vector3.zero);
            for(int i=0;i<4;i++)
            {
                float x=side*(2.369f+i*1.19f);
                Sprig(path,"Ivy",new Vector3(x,4.136f,-.294f),i*3,.61f+i*.247f);
                Sprig(path,"Sedge",new Vector3(x,0,-.638f),x*18,1.17f);
                if(i%2==0)
                {
                    Goods(path,"Pebbles",new Vector3(x,.03f,-.42f),-13,1.38f,stone);
                    Sprig(path,side<0?"Bamboo":"Plantain",new Vector3(x*1.14f,0,-.556f),x*62,.69f+.21f*i);
                }
            }
            LanternPost(path,new Vector3(side*2.082f,0,-.632f),90);
            Flowers(garden,new Vector3(side*2.59f,0,-1.14f),side,1.09f);
            Flowers(garden,new Vector3(side*3.14f,0,1.17f),side,1.31f);
            Add(path,wares["SignHook"],timber,new Vector3(side*3.625f,3.159f,-.134f),0,new Vector3(.92f,1,.34f),true);
            var sign=Add(path,houses[side<0?"Sign11":"Sign10"],timber,new Vector3(side*3.625f,1.985f,-.71f),0,Vector3.one*1.061f,true);
            Swing(sign,side*.14f,.94f,.1f);
            Range(path,45);
        }
        var people=Root(garden,"棋盤 • 門下餘蔭",Vector3.zero);
        Goods(people,"Seat",new Vector3(4.22f,0,3),67,1.22f,timber);
        Goods(people,"Tea",new Vector3(4.28f,.613f,2.97f),67,1);
        Goods(people,"Basket2",new Vector3(5.38f,0,3.565f),25,1.03f);
        Sprig(people,"Plantain",new Vector3(8.37f,.02f,8.25f),31,1.05f);
        Sprig(people,"Bamboo",new Vector3(9.9f,.01f,5.114f),81,1.14f);
        Range(people,36);
        Flowers(garden,new Vector3(3.51f,0,2.37f),8,1.123f);
        // Shade and market life around the edge leave all three crossing routes free.
        for(int j=0;j<5;j++)
        {
            float x=33.9f+j*5.059f;
            var p=new Vector3(x,.079f,j%2==0?17.94f:18.59f);
            if(j%2==0)Copse(scenery,p,"OldScholarTree",.73f+.13f*j,j*51);
            else
            {
                var small=Root(scenery,"飲茶歇腳",p);
                Wharf(small,"Oilpaper",Vector3.zero,-11,.95f);
                Goods(small,j==1?"Counter4":"Counter3",new Vector3(0,0,1),183,1.04f);
                Goods(small,"Seat",new Vector3(1.69f,0,.57f),89,1,timber);
                Flowers(scenery,p+new Vector3(-1.58f,0,.365f),j,.94f);
                Range(small,51);
            }
        }
        var fair=Root(scenery,"閒市 • 亭外",new Vector3(51.787f,.079f,25));
        for(int k=-1;k<=1;k++)
        {
            Goods(fair,"Counter"+(k+2),new Vector3(0,0,2.44f*k),93,1.074f);
            Wharf(fair,"Oilpaper",new Vector3(.83f,0,2.44f*k),k*25,.86f);
            Goods(fair,"Basket"+(k+1),new Vector3(-.77f,0,2.44f*k-.32f),12,.896f);
        }
        Range(fair,48);
    }
    partial void Hills(Transform scenery)
    {
        if(!landscape)return;
        foreach(var filter in transform.root.GetComponentsInChildren<MeshFilter>())
        {
            if(!filter.name.EndsWith("mountain rim"))continue;
            var r=filter.GetComponent<MeshRenderer>();
            if(!r || !r.sharedMaterial || !r.sharedMaterial.name.StartsWith("M_IT_BasinRidge"))continue;
            int layer=r.sharedMaterial.name.EndsWith("0")?0:r.sharedMaterial.name.EndsWith("1")?1:2;
            filter.sharedMesh=landscape["Fold"+layer];
            // Material and vertex streams are local to this scene, original scene assets stay intact.
            var mat=new Material(r.sharedMaterial){name="山水 • "+layer};
            float tone=layer==0?.47f:layer==1?.58f:.71f;
            mat.SetColor("_BaseColor",new Color(tone,tone,tone*.98f));
            mat.SetFloat("_MountainWorldSpace",0);
            mat.SetFloat("_FadeNear",111+34*layer);
            mat.SetFloat("_FadeFar",411+57*layer);
            paints.Add(mat);r.sharedMaterial=mat;
        }

        var bell=Family("遠寺高樓",1);
        bell.SetFloat("_FadeNear",99);
        bell.SetFloat("_FadeFar",212);
        Add(scenery,landscape["BellTower"],bell,new Vector3(-29.43f,0,93.82f),21,Vector3.one*1.15f,false,false);
        Add(scenery,landscape["BellTower"],bell,new Vector3(9.61f,-.27f,108.8f),36,Vector3.one*.939f,false,false);
        Add(scenery,landscape["BellTower"],bell,new Vector3(-26.12f,-.41f,-95.23f),-32,Vector3.one*.974f,false,false);
        for(int s=-1;s<=1;s+=2)
        {
            for(int i=0;i<7;i++)
            {
                float z=(s<0?-58:-51.87f)+i*20.08f;
                if(i==1)z=s<0?-34.995f:-27.63f;
                if(i==4&&s==1)z=22.926f;
                if(Mathf.Abs(z+22)<5||Mathf.Abs(z-53)<5)continue;
                // Keep the arch inscription and the way down the centre of the steps clear.
                if(s<0 && i==0)
                {
                    Copse(scenery,new Vector3(-10.37f,.055f,-59.3f),"SilkWillow",.87f,131,76);
                    continue;
                }
                Copse(scenery,BankAt(s,6.972f,z),i%3==1?"OldScholarTree":"SilkWillow",1.23f+.21f*Mathf.Sin(i*3.96f),
                    174*i+s*13,87);
                Flowers(scenery,BankAt(s,7.12f,z+1.21f),i,1.17f);
            }
        }

        Courtyard(scenery);
        Copse(scenery,BankAt(1,9.14f,-37.8f),"SilkWillow",1.17f,97,81);
        Copse(scenery,BankAt(-1,7.42f,-26.67f),"SilkWillow",1.37f,26,81);
        Copse(scenery,new Vector3(-43.16f,.059f,22.89f),"OldScholarTree",1.021f,124);
        Copse(scenery,new Vector3(-35.53f,.04f,25.97f),"SilkWillow",1.09f,26);
        for(int k=0;k<11;k++)
        {
            float z=-14.97f+k*2.762f;
            Flowers(scenery,new Vector3(k%2==0?-43.197f:-35.464f,.112f,z),k,.943f+.22f*Mathf.Sin(k));
        }
    }
}
