using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// Dressing for the existing routes outside the painting. Only the approach over
/// the island's rock shelf contributes a walkable surface.
// PlayerVisualAnimator finishes hip height and foot IK at 100. The sole, contact
// shade and footprint must all be sampled from that same final pose.
[DefaultExecutionOrder(460),DisallowMultipleComponent]
public sealed partial class Wayside : MonoBehaviour
{
    const string Art="FinalChapter/Ink/";
    const string Dojo="DojoArena_ArchitecturePreview";
    InkFolio book;
    Shader finish;
    Texture2D stone, timber;
    Material natural, distance;
    readonly List<Material> owned=new();
    readonly System.Random seed=new(7281);
    float Range(float low,float high)=>Mathf.Lerp(low,high,(float)seed.NextDouble());

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        SceneManager.sceneLoaded-=Enter;
        SceneManager.sceneLoaded+=Enter;
        Enter(SceneManager.GetActiveScene(),LoadSceneMode.Single);
    }

    static void Enter(Scene scene,LoadSceneMode mode)
    {
        if(mode!=LoadSceneMode.Single || !scene.isLoaded) return;
        switch(scene.name)
        {
            case Dojo:case "ForestIsland":case "JapaneseVillage":break;
            default:return;
        }
        foreach(var root in scene.GetRootGameObjects())
            if(root.TryGetComponent<Wayside>(out _))return;
        var group=new GameObject("旅途 • 山門與風物");
        SceneManager.MoveGameObjectToScene(group,scene);
        group.AddComponent<Wayside>().Build(scene);
    }

    void Build(Scene scene)
    {
        finish=Resources.Load<Shader>(Art+"Weathered");
        stone=Resources.Load<Texture2D>(Art+"Porphyry");
        timber=Resources.Load<Texture2D>(Art+"Cypress");
        book=InkFolio.Read("Courtyard");
        if(!finish||!finish.isSupported||!book||!stone||!timber)return;
        Weather(scene);
        natural=Surface("Wood, copper and roof tiles",0);
        distance=Surface("Pale ridges",0);
        distance.SetColor("_Sun",scene.name=="ForestIsland"?new Color(.64f,.706f,.714f):new Color(.706f,.757f,.806f));
        distance.SetFloat("_Far",scene.name==Dojo?.00265f:.00646f);
        switch(scene.name)
        {
            case Dojo: Approach();GatePulls();Crossing();break;
            case "ForestIsland": Ravine();break;
            case "JapaneseVillage": Estuary();VillageCloth(scene);break;
        }
    }

    Material Surface(string label,int kind,int rgb=0xffffff)
    {
        var m=new Material(finish){name=label,enableInstancing=true};
        m.SetTexture("_Masonry",stone);
        m.SetTexture("_Lumber",timber);
        m.SetFloat("_Kind",kind);
        m.SetColor("_Tint",(Color)new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255));
        owned.Add(m);
        return m;
    }

    MeshRenderer Place(string key,Vector3 at,float yaw,Vector3 scale,Material material=null,InkFolio source=null)
    {
        var mesh=(source?source:book)[key];
        if(!mesh)return null;
        var go=new GameObject(key);
        var t=go.transform;
        t.SetParent(transform,false);
        t.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
        t.localScale=scale;
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=go.AddComponent<MeshRenderer>();
        r.sharedMaterial=material?material:natural;
        r.lightProbeUsage=LightProbeUsage.Off;
        r.reflectionProbeUsage=ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
        if(material==distance)
        {
            r.meshLodSelectionBias=2;
            r.shadowCastingMode=ShadowCastingMode.Off;
        }
        if(key=="Sedge"||key=="Shale"||key=="Apron") r.shadowCastingMode=ShadowCastingMode.Off;
        return r;
    }

    // Reuse the long, continuous eroded ridge profiles, with blue slate here instead of ink.
    void Mountains(Vector3 centre,float radius,float height)
    {
        var range=InkFolio.Read("Landscape");
        if(!range)return;
        for(int i=0;i<3;i++)
        {
            var ridge=Surface("Mountain light "+i,6);
            ridge.SetColor("_Sun",new Color(.726f,.79f,.863f));
            ridge.SetFloat("_Far",(.00245f+i*.000185f)/radius);
            var r=Place("Fold"+i,centre,43+47*i,new Vector3(radius,height,radius),ridge,range);
            if(r)r.shadowCastingMode=ShadowCastingMode.Off;
        }
    }

    void Approach()
    {
        var soil=Surface("Road to the temple",3);
        var green=GameObject.Find("ContinuousGreenTurf");
        if(green && green.TryGetComponent<MeshRenderer>(out var path))path.sharedMaterial=Surface("Raked gravel",9);
        var strip=GameObject.Find("ExtendedWalkableGround");
        if(strip && strip.TryGetComponent<MeshRenderer>(out var outside))outside.sharedMaterial=soil;
        // The existing canopy sits behind the hinged pair. Leave the whole sweep clear.
        Place("HallCrown",new Vector3(0,0,4.973f),0,Vector3.one);
        Place("Apron",new Vector3(0,.02f,4.752f),0,new Vector3(1,1,1.19f),soil);
        for(int side=-1;side<=1;side+=2)
        {
            for(int i=0;i<8;i++)
                Place("GardenWall",new Vector3((9.16f+i*6)*side,0,4.49f),0,new Vector3(1,.804f,.75f));
            var hill=InkFolio.Read("Lanes");
            for(int j=0;j<16;j++)
            {
                float z=Range(-47,.1f);
                float x=side*Range(9.27f,47.64f);
                var at=new Vector3(x,-.04f,z);
                bool evergreen=hill&&(j%2==0||j>11);
                Place(evergreen?"LayeredPine"+(j%4<2?0:1):"AmberMaple",at,Range(0,360),
                    Vector3.one*Range(.62f,evergreen?2.02f:1.44f),null,evergreen?hill:null);
                if(j%3==0)Place("Sedge",at,Range(0,360),Vector3.one*Range(1.8f,3.3f));
            }
            for(int j=0;j<26;j++)
            {
                float z=Range(-29,4.21f);
                float x=side*Range(4.24f,9.73f)+Mathf.Sin(z*.072f)*-1.72f;
                Place(j%7==0?"Shale":"Sedge",new Vector3(x,.006f,z),Range(0,360),Vector3.one*Range(.51f,1.15f));
            }
            Place("SilkPennant",new Vector3(side*7.71f,0,2.47f),side*31,Vector3.one*1.03f);
        }
        Mountains(new Vector3(0,-.98f,80),2.687f,2.963f);
    }

    void Ravine()
    {
        var bedrock=Surface("Lichen and slate",6);
        bedrock.SetTexture("_Joints",Resources.Load<Texture2D>(Art+"Slate"));
        var ocean=Surface("霧海 • 漫山",10);
        var horizon=new Color(.66f,.71f,.72f);
        ocean.SetColor("_Sun",horizon);
        bedrock.SetColor("_Sun",horizon);
        var bark=Surface("Fissured pine",11,0x8a6d50);
        var drift=Surface("Wind stripped cedar",11,0x826c59);
        var hemp=Surface("Weathered hemp",7,0x89673d);
        var planks=Surface("Fir planks",8,0x985f38);
        foreach(var root in gameObject.scene.GetRootGameObjects())
        {
            if(root.name!="ForestIsland_Environment")continue;
            var bridge=root.transform.Find("SuspensionBridge");
            if(bridge)
            {
                var ridge=InkFolio.Read("Summit");
                if(ridge)
                {
                    var brow=new Vector3(0,0,-63);
                    Place("Escarpment",brow,0,Vector3.one,bedrock,ridge);
                    Place("CliffGrass",brow,0,Vector3.one,natural,ridge);
                }
                Gangway(bridge);
                Rigging(bridge.Find("Ropes"));
                Moorings(bridge,bridge.Find("Ropes"));
            }
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                switch(r.sharedMaterial?.name)
                {
                    case "M_FI_Bark":r.sharedMaterial=bark;break;
                    case "M_FI_OldBark":r.sharedMaterial=drift;break;
                    case "M_FI_CliffRock":r.sharedMaterial=bedrock;break;
                    case "M_FI_MistFloor":r.sharedMaterial=ocean;break;
                    case "M_FI_BridgePlank":r.sharedMaterial=planks;break;
                    case "M_FI_Rope":r.sharedMaterial=hemp;break;
                }
            }
        }

    }

    void OnDestroy()
    {
        foreach(var r in covered)if(r)r.enabled=true;
        wind?.Dispose();
        if(shore)Destroy(shore);
        foreach(var m in owned)if(m)Destroy(m);
        owned.Clear();
    }
}
