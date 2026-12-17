using UnityEngine;

public sealed partial class InkboundRiverfront
{
    // The stone pillars, coping wall, threshold steps and lintel collider belong to
    // the level. Mount the double-sided woodwork on the original post centres.
    void RiverGate()
    {
        var book=InkFolio.Read("Threshold");
        var site=transform.root.Find("01 Stone streets and winding river/Entering the completed painting");
        if(!book||!site||!book["Gable"]||!book["BracketHall"]||!book["MoonPanels"]||!houses["PaifangTitle"])return;
        foreach(var r in site.GetComponentsInChildren<MeshRenderer>())
        {
            if(r.name is "Entrance M_IT_InkRoofTiles" or "Entrance M_IT_BrushTimber" or "Entrance M_IT_Paper")
                r.enabled=false;
        }
        var gate=Root(site,"入畫 • 飛簷",Vector3.zero);
        var tiles=Family("簷角 • 筒瓦",2);
        Add(gate,book["Gable"],tiles,Vector3.zero,0,Vector3.one);
        Add(gate,book["BracketHall"],timber,Vector3.zero,0,Vector3.one);
        Add(gate,book["MoonPanels"],timber,new Vector3(-10,0,0),0,Vector3.one);
        Range(gate,150);
        var writing=Root(site,"橋頭題字",Vector3.zero);
        for(int face=-1;face<=1;face+=2)
        {
            float yaw=face<0?0:180;
            Add(writing,houses["PaifangTitle"],timber,new Vector3(0,4.413f,.493f*face),yaw,
                new Vector3(1.11f,1.09f,1),false,false);
            Add(writing,book["Distich"],timber,Vector3.zero,yaw,Vector3.one,false,false);
        }
        Range(writing,82);
        var court=Root(site,"迎客 • 燈籠與花階",Vector3.zero);
        for(int side=-1;side<=1;side+=2)
        {
            for(int face=-1;face<=1;face+=2)
            {
                var lamp=Add(court,houses["SilkLantern"],lantern,
                    new Vector3(side*2.468f,3.723f,face*.724f),31*side,
                    new Vector3(1.04f,1.217f,1.04f),true,false);
                Swing(lamp,side+face*.447f,.753f,3.612f);
            }
            LanternPost(court,new Vector3(side*3.57f,.05f,-5.18f),90);
            Flowers(site,new Vector3(side*4.02f,.031f,-1.16f),side,1.08f);
            Sprig(court,"Sedge",new Vector3(side*4.618f,.019f,-.66f),61,1.521f);
            Sprig(court,"Sedge",new Vector3(side*3.719f,.067f,-4.73f),36,1.13f);
        }
        Range(court,58);
        var garden=Root(site,"曳枝 • 粉牆花影",new Vector3(-10,.017f,0));
        for(int j=0;j<5;j++)
        {
            float x=2.697f*(j-2);
            Sprig(garden,"Ivy",new Vector3(x-.243f,3.224f,-.374f),3*j,.74f+.31f*Mathf.Cos(j*2.34f));
            Sprig(garden,"Sedge",new Vector3(x+.697f,0,-.614f),j*62,1.16f);
            Goods(garden,"Pebbles",new Vector3(x-.24f,.039f,-.542f),17*j,1.36f,stone);
            if(j<4)Sprig(garden,j%2==0?"Bamboo":"Plantain",new Vector3(x+1.22f,0,-.672f),j*83,.668f+.141f*j);
        }
        Sprig(garden,"Plum1",new Vector3(-.34f,0,-1.596f),26,1.132f);
        Range(garden,59);
        var turn=Root(site,"溪口 • 枝下",new Vector3(-3.63f,.038f,-12.112f));
        Sprig(turn,"Plum0",Vector3.zero,45,.953f);
        Sprig(turn,"Bamboo",new Vector3(-1.381f,.01f,-1.96f),71,.792f);
        Sprig(turn,"Sedge",new Vector3(.594f,0,-.15f),113,1.27f);
        Goods(turn,"Pebbles",new Vector3(-.18f,.034f,.061f),74,2.06f,stone);
        Range(turn,65);
        Copse(site,new Vector3(-7.771f,.04f,-14.35f),"OldScholarTree",.87f,34,76);
        // The gate overlooks the river mouth. Break up the far bank behind
        // the steersman, keeping the open towpath around the bend.
        for(int i=0;i<3;i++)
        {
            float z=-68.44f+7.178f*i;
            var far=BankAt(1,9.426f+.66f*Mathf.Cos(4*i),z,.037f);
            if(i!=2)Grove(site,site.InverseTransformPoint(far),3+i,1.11f+.25f*i);
            var stand=AtBerth(transform,1,6.883f,z,"汀洲 • 春信");
            Sprig(stand,"Sedge",new Vector3(-.18f,.006f,.16f),64,1.047f);
            if(i==1)
            {
                Wharf(stand,"CreelNet",new Vector3(.1f,0,.122f),91,.76f);
                Wharf(stand,"SaltFish",new Vector3(-.035f,0,-2.612f),82,.954f);
                Goods(stand,"Basket1",new Vector3(.251f,0,1.32f),11,1.024f);
            }
            else LanternPost(stand,new Vector3(0,0,1.328f),17);
            Range(stand,56);
        }
    }
}
