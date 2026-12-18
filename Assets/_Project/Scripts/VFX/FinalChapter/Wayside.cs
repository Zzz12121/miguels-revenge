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
    const string Art=DojoApproachScenery.Ink;
    const string Dojo=DojoGateArrival.DojoScene;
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
        =>Place((source?source:book)[key],at,yaw,scale,material);

    MeshRenderer Place(Mesh mesh,Vector3 at,float yaw,Vector3 scale,Material material)
    {
        if(!mesh)return null;
        var key=mesh.name;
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

    void Approach()
    {
        var soil=Surface("Road to the temple",3);
        var green=GameObject.Find("ContinuousGreenTurf");
        if(green && green.TryGetComponent<MeshRenderer>(out var path))path.sharedMaterial=Surface("Raked gravel",9);
        var strip=GameObject.Find("ExtendedWalkableGround");
        if(strip && strip.TryGetComponent<MeshRenderer>(out var outside))outside.sharedMaterial=soil;
        var materials=new[]{natural,soil,null,null,null};
        foreach(var piece in DojoApproachScenery.Layout(book,seed))
        {
            int index=piece.surface;
            if(!materials[index])
            {
                var ridge=Surface("Mountain light "+(index-2),6);
                ridge.SetColor("_Sun",DojoApproachScenery.RidgeSky);
                ridge.SetFloat("_Far",DojoApproachScenery.RidgeHaze(index-2));
                materials[index]=ridge;
            }
            var renderer=Place(piece.mesh,piece.position,piece.yaw,piece.scale,materials[index]);
            if(index>=2&&renderer)renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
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
