using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Anchored on the actual shop and doorways. No changes to role, placement, prompt or collider.
public sealed partial class Wayside
{
    readonly List<Renderer> covered=new();
    void VillageCloth(Scene scene)
    {
        var cloth=InkFolio.Read("Weavers");
        if(!cloth)return;
        var dyed=Surface("門簾 • 海風",-1);
        var cuts=new[]{"ReedDye","BeanDye","IrisDye","PineDye"};
        int number=0;
        foreach(var root in scene.GetRootGameObjects())
        {
            if(root.name=="NPCs")
            {
                var stall=root.transform.Find("MerchantStall");
                if(stall && stall.TryGetComponent<MeshRenderer>(out var original)&&original.enabled)
                {
                    var shop=Place("Dyer",stall.position,stall.eulerAngles.y+180,Vector3.one,natural,cloth);
                    if(shop){original.enabled=false;covered.Add(original);}
                }
            }
            if(root.name!="Village")continue;
            foreach(Transform row in root.transform)
            {
                if(!row.name.StartsWith("Row_"))continue;
                foreach(Transform house in row)
                {
                    int k=number++;
                    var walls=house.Find("Walls");
                    if(!walls)continue;
                    bool deck=false;
                    foreach(Transform bay in walls)
                    {
                        if(bay.name.StartsWith("Wooden_Platform_400x100"))deck=true;
                        if(!bay.name.StartsWith("Window_Upper_400x170_03"))continue;
                        Vector3 panel=bay.position-bay.right*2+Vector3.up*.833f+bay.forward*.097f;
                        Place("Ranma",panel,bay.eulerAngles.y+180,Vector3.one,natural,cloth);
                    }
                    float side=k%3==1?1:-1;
                    float yaw=house.eulerAngles.y+180;
                    Vector3 At(float x,float y,float z)=>house.TransformPoint(x,y,z);
                    var sign=house.Find("Noren");
                    float header=3.32f;
                    if(sign && sign.TryGetComponent<MeshRenderer>(out var old)&&old.enabled)
                    {
                        var name=cuts[(k*3+k/5)%4];
                        var at=sign.localPosition;
                        side=at.x>0?-1:1;
                        bool entry=house.name=="Smithy"||house.name=="Residence";
                        var textile=Place(name,At(at.x,entry?3.559f:3.166f,at.z+.078f),yaw,
                            new Vector3(1,entry?.67f:1,1),dyed,cloth);
                        if(textile){old.enabled=false;covered.Add(old);}
                        if(k%3!=1)
                            Place("Votive",At(at.x+side*1.983f,3.447f,6.112f),yaw,Vector3.one,natural,cloth);
                    }
                    if(k%4!=2)
                        Place(k%3==1?"Sudare":"Rolled",At(side*4.985f,header,6.133f),yaw,Vector3.one,natural,cloth);
                    if(deck && house.name!="Smithy")
                        Place(k%2==0?"Hortensia":"Camellia",At(side*3.158f,.816f,6.543f),
                            yaw+Range(-8,8),Vector3.one*Range(.848f,1.05f),natural,cloth);
                    if(k%4==0)
                        Place("Sudare",At(side*(k==4?10.108f:6.116f),header,2.975f),yaw+side*90,
                            Vector3.one,natural,cloth);
                }
            }
        }
    }
}
