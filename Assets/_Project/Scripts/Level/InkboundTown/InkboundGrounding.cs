using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// Projects a soft wash along thresholds, roots and moving feet. A single town-space map
/// prevents sliding and lets steps, uneven paving and the curved bridge receive the same strokes.
[DefaultExecutionOrder(14000)]
public sealed class InkboundGrounding : MonoBehaviour
{
    const int Resolution=2048;
    static readonly int Map=Shader.PropertyToID("_IT_ContactMap");
    static readonly int Weight=Shader.PropertyToID("_IT_ContactWeight");
    readonly List<Vector3> points=new(8192);
    readonly List<Vector2> uv=new(8192);
    readonly List<Color32> wash=new(8192);
    readonly List<int> indices=new(12288);
    readonly List<Walker> moving=new(120);
    struct Walker
    {
        public Transform root,left,right;
        public Renderer skin;
        public float scale;
    }
    Mesh fixedInk,footprints;
    Material material;
    CommandBuffer strokes;
    RenderTexture atlas;

    void Start()
    {
        var shader=Resources.Load<Shader>("FinalChapter/Ink/Underglaze");
        if(!shader || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)){enabled=false;return;}
        material=new Material(shader);
        atlas=new RenderTexture(Resolution,Resolution,0,RenderTextureFormat.R8,RenderTextureReadWrite.Linear)
        {name="墨中故城 • 物下積墨",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        atlas.Create();
        strokes=new CommandBuffer{name="墨中故城 • 牆根與腳下"};
        fixedInk=new Mesh{name="柱礎與攤架"};
        footprints=new Mesh{name="足影"};
        footprints.MarkDynamic();
        foreach(var r in transform.root.GetComponentsInChildren<MeshRenderer>())
        {
            if(!r.sharedMaterial || r.sharedMaterial.shader.name!="Project/InkboundTown/Painted Surface")continue;
            var b=r.bounds;
            var dim=b.size;
            if(b.min.y<-.25f||b.min.y>.34f||dim.y<.09f||dim.x>6.1f||dim.z>6.1f)continue;
            if(r.GetComponentInParent<NpcRoutine>()||r.GetComponentInParent<InkboundBoat>())continue;
            bool trunk=dim.y>2.4f;
            if(!trunk && dim.y<.25f&&dim.x*dim.z>.65f)continue;
            var at=trunk?r.transform.position:b.center;
            if(trunk && (at.x<b.min.x-.14f||at.x>b.max.x+.14f||at.z<b.min.z-.14f||at.z>b.max.z+.14f))
                at=b.center;
            float w=trunk?.55f:Mathf.Clamp(dim.x*.72f+.14f,.22f,1.55f);
            float h=trunk?.55f:Mathf.Clamp(dim.z*.72f+.14f,.22f,1.55f);
            float opacity=trunk?.49f:Mathf.Clamp(.26f+dim.y*.32f,.25f,.57f);
            Lay(at,w,h,opacity,.21f);
            if(dim.y>.6f)
                Lay(at+new Vector3(-.12f,0,.19f),w*1.48f,h*1.49f,opacity*.54f,.17f);
        }
        var row=transform.root.Find("02 Inhabited town architecture");
        if(row)foreach(Transform unit in row)
        {
            if(!unit.name.StartsWith("PF_IT_V3_Shop") && unit.name!="Riverside open tea house")continue;
            float w=4.22f,h=4.92f;
            bool east=Mathf.Abs(unit.forward.x)>.6f;
            var p=unit.position;
            Lay(p-unit.forward*.41f,east?h:w,east?w:h,.56f,.89f,.89f);
            Lay(p-unit.forward*2.34f,east?h:w*1.24f,east?w*1.24f:h,.47f,.75f,.62f);
            Lay(p+new Vector3(-.86f,0,1.04f),5.96f,6.17f,.25f,.58f,.9f);
        }
        Upload(fixedInk);
        foreach(var npc in FindObjectsByType<NpcRoutine>())Follow(npc.transform,npc.animator,1);
        var player=PlayerHealth.Find();
        if(player)Follow(player.transform,player.GetComponentInChildren<Animator>(),1.13f);
        var town=FindAnyObjectByType<InkboundTownEncounter>();
        if(town && town.elder)Follow(town.elder.transform,town.elder.GetComponentInChildren<Animator>(),1.24f);
    }

    void Follow(Transform root,Animator rig,float scale)
    {
        Transform Foot(HumanBodyBones side)=>rig&&rig.isHuman?rig.GetBoneTransform(side):null;
        moving.Add(new Walker{root=root,scale=scale,skin=root.GetComponentInChildren<SkinnedMeshRenderer>(),
            left=Foot(HumanBodyBones.LeftFoot),right=Foot(HumanBodyBones.RightFoot)});
    }

    void Lay(Vector3 p,float w,float h,float amount,float square=0,float flat=0)
    {
        int i=points.Count;
        points.Add(new Vector3(p.x-w,0,p.z-h));points.Add(new Vector3(p.x-w,0,p.z+h));
        points.Add(new Vector3(p.x+w,0,p.z-h));points.Add(new Vector3(p.x+w,0,p.z+h));
        uv.Add(new Vector2(-1,-1));uv.Add(new Vector2(-1,1));uv.Add(new Vector2(1,-1));uv.Add(Vector2.one);
        Color32 c=new Color(amount,square,flat,1);
        wash.Add(c);wash.Add(c);wash.Add(c);wash.Add(c);
        indices.Add(i);indices.Add(i+1);indices.Add(i+2);
        indices.Add(i+2);indices.Add(i+1);indices.Add(i+3);
    }

    void Upload(Mesh mesh)
    {
        mesh.Clear(false);
        mesh.SetVertices(points);
        mesh.SetUVs(0,uv);mesh.SetColors(wash);
        mesh.SetTriangles(indices,0,false);
        mesh.bounds=new Bounds(Vector3.zero,Vector3.one*310);
        indices.Clear();points.Clear();uv.Clear();wash.Clear();
    }
    void LateUpdate()
    {
        if(!atlas||!material)return;
        foreach(var walker in moving)
        {
            if(!walker.root || !walker.root.gameObject.activeInHierarchy || (walker.skin&&!walker.skin.enabled))continue;
            float size=walker.scale;
            var p=walker.root.position;
            Lay(p,.55f*size,.47f*size,.54f);
            Lay(p+new Vector3(-.12f,0,.21f),.74f*size,.95f*size,.27f);
            if(walker.left)Lay(walker.left.position,.207f,.245f,.46f);
            if(walker.right)Lay(walker.right.position,.207f,.245f,.46f);
        }
        Upload(footprints);
        strokes.Clear();
        strokes.SetRenderTarget(atlas);
        strokes.ClearRenderTarget(false,true,Color.black);
        strokes.DrawMesh(fixedInk,Matrix4x4.identity,material);
        if(footprints.vertexCount>0)strokes.DrawMesh(footprints,Matrix4x4.identity,material);
        strokes.SetGlobalTexture(Map,atlas);
        strokes.SetGlobalFloat(Weight,1);
        Graphics.ExecuteCommandBuffer(strokes);
    }
    void OnDisable()
    {
        Shader.SetGlobalFloat(Weight,0);
        Shader.SetGlobalTexture(Map,null);
    }
    void OnDestroy()
    {
        strokes?.Release();
        if(atlas){atlas.Release();Destroy(atlas);}
        if(fixedInk)Destroy(fixedInk);
        if(footprints)Destroy(footprints);
        if(material)Destroy(material);
    }
}
