using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

/// The village uses modular construction. Its thousands of tiny LOD switches fragment static
/// batches even though adjacent panels share the same material. Work on the transient scene
/// provided for playing/building only. The authoring hierarchy and source prefabs stay intact.
[BuildCallbackVersion(2)]
internal sealed class VillageHouseBatches : IProcessSceneWithReport
{
    public int callbackOrder => -1000;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if(scene.path!="Assets/_Project/Scenes/JapaneseVillage.unity")return;
        var village=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Village");
        if(!village)return;
        var cache=new Dictionary<Hash128,Mesh>();
        var sources=new Dictionary<Mesh,Mesh>();
        int count=0;
        try
        {
            foreach(Transform row in village.transform)
            {
                if(!row.name.StartsWith("Row_"))continue;
                foreach(Transform house in row)
                {
                    count+=Pack(house.Find("Walls"),false,cache,sources);
                    count+=Pack(house.Find("Roof"),true,cache,sources);
                }
            }
        }
        finally
        {
            foreach(var copy in sources.Values)Object.DestroyImmediate(copy);
        }
        if(count>0)Debug.Log($"[JapaneseVillage] {count} static LOD groups batched into {cache.Count} shared surfaces.");
    }

    // Keep everything with a moving part, a baked lightmap, non-default lighting,
    // a reflected transform, custom per-renderer data or a script on the original path.
    static bool Safe(LODGroup group,LOD[] levels)
    {
        if(!group.enabled||levels.Length<2||group.name.Contains("Door"))return false;
        if(group.GetComponentInChildren<MonoBehaviour>(true)||group.GetComponentInParent<Animator>())return false;
        foreach(var level in levels)
        {
            if(level.renderers.Length!=1||!(level.renderers[0] is MeshRenderer r)||!r.enabled||
               !r.gameObject.activeInHierarchy||r.gameObject.layer!=0||r.renderingLayerMask!=1||
               r.lightmapIndex>=0||r.realtimeLightmapIndex>=0||r.probeAnchor||!r.receiveShadows||
               r.isPartOfStaticBatch||r.shadowCastingMode!=ShadowCastingMode.On||r.HasPropertyBlock()||
               r.transform.localToWorldMatrix.determinant<=0||!r.TryGetComponent<MeshFilter>(out var filter))return false;
            var mesh=filter.sharedMesh;
            var materials=r.sharedMaterials;
            if(!mesh||mesh.subMeshCount!=materials.Length||materials.Any(m=>!m||m.renderQueue>2500))return false;
        }
        return true;
    }

    // Accumulate local TRS instead of multiplying out the village placement. Repeated
    // house modules can then share one baked mesh, even on opposite ends of the map.
    static Matrix4x4 RelativeTo(Transform root,Transform t)
    {
        var result=Matrix4x4.identity;
        for(;t&&t!=root;t=t.parent)
            result=Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale)*result;
        return result;
    }

    // In Play mode the imported kit is GPU-only. Read each unique model once via
    // the editor snapshot API. Never turn on read/write for the original assets.
    static Mesh Source(Mesh mesh,Dictionary<Mesh,Mesh> copies)
    {
        if(mesh.isReadable)return mesh;
        if(copies.TryGetValue(mesh,out var copy))return copy;
        using var input=MeshUtility.AcquireReadOnlyMeshData(mesh);
        var src=input[0];
        var output=Mesh.AllocateWritableMeshData(1);
        var dest=output[0];
        dest.SetVertexBufferParams(src.vertexCount,mesh.GetVertexAttributes());
        for(int i=0;i<src.vertexBufferCount;i++)
            dest.GetVertexData<byte>(i).CopyFrom(src.GetVertexData<byte>(i));
        int width=src.indexFormat==IndexFormat.UInt32?4:2;
        var indices=src.GetIndexData<byte>();
        dest.SetIndexBufferParams(indices.Length/width,src.indexFormat);
        dest.GetIndexData<byte>().CopyFrom(indices);
        dest.subMeshCount=src.subMeshCount;
        const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
        for(int i=0;i<src.subMeshCount;i++)dest.SetSubMesh(i,src.GetSubMesh(i),flags);
        copy=new Mesh{name=mesh.name};
        copies.Add(mesh,copy);
        Mesh.ApplyAndDisposeWritableMeshData(output,copy,flags);
        copy.bounds=mesh.bounds;
        return copy;
    }

    static int Pack(Transform root,bool roof,Dictionary<Hash128,Mesh> cache,Dictionary<Mesh,Mesh> sources)
    {
        if(!root||root.Find("Shell"))return 0;
        var modules=new List<(LODGroup group,LOD[] lod)>();
        foreach(var group in root.GetComponentsInChildren<LODGroup>())
        {
            var levels=group.GetLODs();
            if(Safe(group,levels))modules.Add((group,levels));
        }
        if(modules.Count<5)return 0;
        var parent=new GameObject("Shell");
        parent.transform.SetParent(root,false);
        var lods=new LOD[3];
        for(int i=0;i<3;i++)
        {
            var parts=new Dictionary<Material,List<CombineInstance>>();
            foreach(var module in modules)
            {
                var levels=module.lod;
                var r=levels[i==0?0:i==2?levels.Length-1:levels.Length/2].renderers[0];
                var mesh=Source(r.GetComponent<MeshFilter>().sharedMesh,sources);
                var m=RelativeTo(root,r.transform);
                var mats=r.sharedMaterials;
                for(int sub=0;sub<mats.Length;sub++)
                {
                    if(!parts.TryGetValue(mats[sub],out var list))parts.Add(mats[sub],list=new List<CombineInstance>());
                    list.Add(new CombineInstance{mesh=mesh,subMeshIndex=sub,transform=m});
                }
            }

            var renderers=new List<Renderer>();
            foreach(var pair in parts)
            {
                var key=new Hash128();
                long indices=0;
                foreach(var item in pair.Value)
                {
                    var identity=item.mesh.GetEntityId();
                    key.Append(ref identity);
                    key.Append(item.subMeshIndex);
                    var matrix=item.transform;
                    key.Append(ref matrix);
                    indices+=item.mesh.GetIndexCount(item.subMeshIndex);
                }
                if(!cache.TryGetValue(key,out var batch))
                {
                    batch=new Mesh{name=root.name+" "+pair.Key.name+" L"+i,indexFormat=IndexFormat.UInt32};
                    batch.CombineMeshes(pair.Value.ToArray(),true,true);
                    if(batch.subMeshCount!=1||batch.GetIndexCount(0)!=indices)
                    {
                        // A changed or unsupported model must never make part of a house vanish.
                        Object.DestroyImmediate(batch);
                        Object.DestroyImmediate(parent);
                        Debug.LogWarning("Skipped combining "+root.parent.name+"/"+root.name,root);
                        return 0;
                    }
                    cache.Add(key,batch);
                }
                var part=new GameObject(batch.name);
                part.transform.SetParent(parent.transform,false);
                part.AddComponent<MeshFilter>().sharedMesh=batch;
                var renderer=part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=pair.Key;
                renderers.Add(renderer);
            }
            float threshold=i==2?.001f:i==0?(roof?.52f:.79f):(roof?.285f:.462f);
            lods[i]=new LOD(threshold,renderers.ToArray());
        }
        var shell=parent.AddComponent<LODGroup>();
        shell.SetLODs(lods);
        shell.RecalculateBounds();
        shell.size=10;

        // Only now retire the source renderers. Keep the original transforms, scripts and
        // every collider, including children used by the smithy and residence.
        foreach(var module in modules)
        {
            Object.DestroyImmediate(module.group);
            foreach(var level in module.lod)
            {
                var r=level.renderers[0];
                var filter=r.GetComponent<MeshFilter>();
                Object.DestroyImmediate(r);
                Object.DestroyImmediate(filter);
            }
        }
        return modules.Count;
    }
}
