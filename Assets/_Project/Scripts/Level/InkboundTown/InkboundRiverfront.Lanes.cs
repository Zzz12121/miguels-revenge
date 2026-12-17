using System.Collections.Generic;
using UnityEngine;

public sealed partial class InkboundRiverfront
{
    InkFolio lanes;
    readonly Dictionary<Mesh,Mesh> casements=new();
    public int OpenScreens {get; private set;}

    // The stored V3 doors and the upper windows share one mesh. Remove only the
    // original lower lattice and boards, once per shared house type. The source asset,
    // posts, floor, upstairs panes and all colliders remain untouched.
    void ReplaceShutters(Transform house,Transform module,float w,float d,int variant)
    {
        Mesh left=houses["WindowWing"+variant],right=houses["CounterWing"+variant];
        if(!left||!right)return;
        foreach(Transform part in house)
        {
            if(!part.name.StartsWith("V3_") ||
                !(part.name.Contains("DetailedLattice")||part.name.Contains("BrushTimber")) ||
                !part.TryGetComponent<MeshFilter>(out var filter))continue;
            Mesh mesh=filter.sharedMesh;
            if(!mesh || !mesh.isReadable || mesh.subMeshCount!=1)continue;
            if(!casements.TryGetValue(mesh,out var replacement))
            {
                var toHouse=house.worldToLocalMatrix*part.localToWorldMatrix;
                var triples=mesh.triangles;
                var points=mesh.vertices;
                int keep=0;
                for(int index=0;index<triples.Length;index+=3)
                {
                    Vector3 local=toHouse.MultiplyPoint3x4((points[triples[index]]+
                        points[triples[index+1]]+points[triples[index+2]])/3);
                    float x=local.x+w*.32f;
                    if(x>-.83f&&x<1.126f&&local.y<2.451f&&Mathf.Abs(local.z+d*.5f)<.174f)continue;
                    triples[keep++]=triples[index];
                    triples[keep++]=triples[index+1];
                    triples[keep++]=triples[index+2];
                }
                replacement=mesh;
                if(keep<triples.Length)
                {
                    replacement=Instantiate(mesh);
                    replacement.name=mesh.name+" • Fixed structure";
                    replacement.SetTriangles(triples,0,keep,0,false);
                }
                casements.Add(mesh,replacement);
            }
            filter.sharedMesh=replacement;
        }
        var panel=Root(module,"飛墨 • 花格與檯面",Vector3.zero);
        Vector3 size=new(w/7.2f,1,d/6.8f);
        var window=Add(panel,left,timber,Vector3.zero,0,size,true,false);
        var display=Add(panel,right,timber,Vector3.zero,0,size,true,false);
        window.GetComponent<InkboundEcho>().sampleCount=229;
        display.GetComponent<InkboundEcho>().sampleCount=193;
        OpenScreens++;
        Range(panel,38);
    }

    void DressSideWalls(Transform house,float w,float d,int type,int serial,bool upper)
    {
        if(!lanes)return;
        var less=Root(house,"窗下 • 石腳、木板、垂簷",Vector3.zero);
        var lodging=Root(house,"室內 • 靠牆屏風",Vector3.zero);
        var screen=lanes["HighWindows"];
        // Blocks fitted flush to real plaster. The thin inset matches the wall collider.
        // Tea house window openings and the open shop entrances must stay empty.
        Vector3 span=new(w/7.2f,1,1),depth=new(d/7.2f,1,1);
        Vector3 back=new(0,0,d*.5f);
        Add(less,lanes["Alcove"+((serial+type)%3)],timber,back,180,span,false,false);
        Add(lodging,lanes["Alcove4"],timber,back-Vector3.forward*.24f,0,span*.999f,false,false);
        if(upper)Add(less,screen,timber,back+Vector3.up*3.37f,180,span,false,false);

        for(int side=-1;side<=1;side+=2)
        {
            Vector3 at=Vector3.right*(side*w*.5f);
            float yaw=side*-90;
            int style=type==1?3:(type+serial+side+4)%3;
            Add(less,lanes["Alcove"+style],timber,at,yaw,depth,false,false);
            if(upper)Add(less,screen,timber,at+Vector3.up*3.376f,yaw,depth,false,false);
            if(type!=1 && type!=7)
                Add(lodging,lanes[side>0?"Alcove4":"Alcove2"],timber,at-Vector3.right*(.24f*side),
                    yaw+180,depth*.93f,false,false);
        }
        Range(less,42);
        Range(lodging,21);

        if(house.position.z>86)return;
        var goods=Root(house,"後巷家用 • 打水、柴米、苔草",back);
        int s=serial%2==0?1:-1;
        for(int j=0;j<3;j++)
        {
            float x=(j-1)*.38f+s*w*.366f;
            Sprig(goods,"Sedge",new Vector3(x,.009f,.191f+.059f*j),j*90+serial,1.7f-.38f*j);
        }
        if(type==1||serial%4==2)
        {
            Add(goods,lanes["Pails"],timber,new Vector3(s*1.416f,.014f,.548f),34,Vector3.one,true);
            Sprig(goods,"Bamboo",new Vector3(s*2.342f,.027f,.477f),17*serial,.676f);
            Goods(goods,"Pebbles",new Vector3(s*2.249f,.037f,.511f),11,1.34f,stone);
        }
        else if(serial%3==2)
        {
            Goods(goods,"Basket2",new Vector3(s*1.551f,0,.52f),26,1.214f);
            Goods(goods,"Seat",new Vector3(s*.563f,0,.47f),-6,.926f,timber);
            Goods(goods,"Planter",new Vector3(s*2.368f,0,.433f),37,1);
            Sprig(goods,"PottedPlum1",new Vector3(s*2.368f,.442f,.433f),74,.684f);
        }
        if(serial%2==1)Sprig(goods,"Ivy",new Vector3(-s*2.36f,upper?6.34f:3.542f,.218f),178,1.362f);
        Range(goods,32);
    }

    void Grove(Transform tr,Vector3 p,int index,float size)
    {
        var cluster=Root(tr,"松雲",p);
        int variant=index%2;
        var tree=Add(cluster,lanes["LayeredPine"+variant],green,Vector3.zero,143*index,Vector3.one*size,true,false);
        if(tree)tree.GetComponent<InkboundEcho>().sampleCount=344;
        Range(cluster,87);
        var floor=Root(tr,"松下疏影",p);
        for(int i=0;i<3;i++)
        {
            float angle=index+2.39f*i;
            Vector3 at=new(Mathf.Sin(angle)*.73f,.017f,Mathf.Cos(angle)*.69f);
            Sprig(floor,"Sedge",at,angle*31,1.27f+Mathf.Sin(2*angle)*.5f);
        }
        Goods(floor,"Pebbles",new Vector3(.1f,.06f,.118f),11*index,2.44f,stone);
        if(index%3==1)Sprig(floor,"Bamboo",new Vector3(1.48f,0,-.29f),index*84,.901f);
        Range(floor,37);
    }

    void Outskirts()
    {
        if(!lanes)return;
        // Distant buildings stand past the original exploration boundary. No invisible
        // buildings, camera blocks or navigation cuts are added in the playable streets.
        var fringe=Root(transform,"巷外 • 林稍與人家",Vector3.zero);
        var roofs=Family("山麓人家",1);
        roofs.SetFloat("_FadeNear",57);
        roofs.SetFloat("_FadeFar",149);
        for(int s=-1;s<=1;s+=2)
        {
            for(int k=0;k<8;k++)
            {
                var at=new Vector3(s*(85.05f+1.94f*Mathf.Sin(k*2.39f)),.036f,-65.8f+20.113f*k);
                var row=Root(fringe,"山腳屋脊",at);
                float yaw=s*90+Mathf.Cos(k*.96f)*6;
                int index=(k+(s<0?0:1))%4;
                float size=index%2==0?1.036f:.818f;
                Add(row,lanes["Neighbour"+index],roofs,Vector3.down*.136f,yaw,
                    new Vector3(size,1+.19f*Mathf.Cos(k*.719f),size),false,false);
                var shift=new Vector3(s*(11.15f+1.73f*Mathf.Sin(k*1.12f)),-.733f,6.81f);
                Add(row,lanes["Neighbour"+((index+2)%4)],roofs,shift,yaw+164,
                    new Vector3(size,.864f+.586f*Mathf.Abs(Mathf.Cos(k)),size),false,false);
                Range(row,124);

                float around=-66.55f+k*20.08f;
                Grove(fringe,new Vector3(s*(73.81f+1.48f*Mathf.Sin(k*2.634f)),.014f,around),k+2+s,
                    1+.395f*Mathf.Cos(1.86f*k));
                Copse(fringe,new Vector3(s*(71.67f+1.26f*Mathf.Cos(k)),.01f,around+4.431f),
                    k%2==0?"OldScholarTree":"SilkWillow",.98f+.31f*Mathf.Cos(3.1f*k),k*241,72);
            }
            for(int k=0;k<3;k++)
            {
                int index=s>0?(k+1)%4:k;
                var at=new Vector3(s*(19.94f+k*21.117f),-.06f,-80.961f-1.34f*Mathf.Cos(k));
                var row=Root(fringe,"山陰院落",at);
                Add(row,lanes["Neighbour"+index],roofs,Vector3.zero,179+s*k*5,new Vector3(.971f,.83f,.978f),false,false);
                Range(row,104);

                // Frame the village edge with open stretches between the trees so
                // the low arcades still read clearly from both ends of the quay.
                float z=-72.24f+1.17f*Mathf.Sin(2.142f*index);
                var court=new Vector3(at.x,.018f,z);
                var yard=Root(fringe,"岸南院前",court);
                var shade=new Vector3(s*(k==2?5.72f:6.65f),0,-.763f);
                if(index==0||index==2)Grove(fringe,court+shade,index+k,.884f);
                else Copse(fringe,court+shade,index==3?"SilkWillow":"OldScholarTree",.96f,index*103);
                Sprig(yard,"Bamboo",new Vector3(-7.91f*s,0,-1.48f),index*122,1.11f);
                Sprig(yard,k==1?"Plantain":"Sedge",new Vector3(-7.06f*s,0,-1.044f),188-index*73,1.31f);
                Goods(yard,"Pebbles",new Vector3(-7.37f*s,.041f,-.531f),index*77,2.048f,stone);
                Flowers(fringe,court+new Vector3(4.92f*s,0,-1.943f),k+index,1.105f);
                if(index%2==1)LanternPost(yard,new Vector3(-1.89f*s,0,.146f),s*81);
                Range(yard,81);
            }
            // These groves are painted and traversable, with mixed split silhouettes.
            for(int k=0;k<5;k++)
            {
                float z=-14.472f+9.663f*k;
                if(s>0&&k<3)continue;
                float x=s*(63.344f+3.24f*Mathf.Sin(1.842f*k));
                var root=new Vector3(x,.009f,z);
                Grove(fringe,root,2*k+2+s,.91f+.361f*Mathf.Sin(k*1.87f));
                Copse(fringe,root+new Vector3(s*2.067f,0,1.857f),"OldScholarTree",.789f+.19f*Mathf.Cos(k),k*135);
                var inner=Root(fringe,"野徑竹枝",root+new Vector3(-2.07f*s,0,-1.27f));
                Sprig(inner,"Bamboo",Vector3.zero,153*k,1.568f);
                Sprig(inner,"Bamboo",new Vector3(.674f*s,0,.193f),153*k+11,.976f);
                Sprig(inner,"Sedge",new Vector3(.256f,0,.554f),52*k,1.774f);
                Range(inner,54);
            }
        }
    }
}
