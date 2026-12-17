#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed partial class FinalChapterProbe
{
    void CountDraws(string label)
    {
        var rows=new List<string>{"path\tgeom\tvertices\ttris\tenabled\tseen\tinCone\tskin\tcasts\tmetres\tmaterial\tlod\torigin\tsize"};
        var eye=Camera.main;
        var planes=GeometryUtility.CalculateFrustumPlanes(eye);
        foreach(var r in FindObjectsByType<Renderer>())
        {
            var skin=r as SkinnedMeshRenderer;
            var mesh=skin?skin.sharedMesh:r.TryGetComponent<MeshFilter>(out var filter)?filter.sharedMesh:null;
            if(!mesh)continue;
            long tris=0;
            for(int i=0;i<mesh.subMeshCount;i++)tris+=mesh.GetIndexCount(i)/3;
            var b=r.bounds;
            rows.Add(string.Join("\t",PathOf(r.transform),mesh.name,mesh.vertexCount,tris,r.enabled&&!r.forceRenderingOff,
                r.isVisible,GeometryUtility.TestPlanesAABB(planes,b),skin!=null,r.shadowCastingMode,
                Vector3.Distance(b.center,eye.transform.position).ToString("F1"),r.sharedMaterial?.name,r.GetComponentInParent<LODGroup>()?.name,b.center,b.size));
        }
        File.WriteAllLines(Path.Combine(folder,label+"Meshes.tsv"),rows);
        var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if(pipeline)Note($"render MSAA={pipeline.msaaSampleCount} scale={pipeline.renderScale} shadows={pipeline.shadowDistance}/{pipeline.shadowCascadeCount}, batching={pipeline.useSRPBatcher} lod={QualitySettings.lodBias}");
        foreach(var sun in FindObjectsByType<Light>().Where(x=>x.type==LightType.Directional))
            Note($"{sun.name} {sun.shadows}, {sun.shadowStrength:F3} forward={sun.transform.forward}");
#if UNITY_EDITOR
        Note($"GameView counters {UnityEditor.UnityStats.drawCalls} draws, {UnityEditor.UnityStats.setPassCalls} passes, {UnityEditor.UnityStats.triangles} tris, {UnityEditor.UnityStats.visibleSkinnedMeshes} skin, {UnityEditor.UnityStats.shadowCasters} cast, {UnityEditor.UnityStats.usedTextureMemorySize/1048576}MiB textures");
#endif
    }

    IEnumerator CompareLods()
    {
        yield return PrepareTown(false);
        Move(P,new Vector3(-40,.16f,-12),0,9);
        yield return new WaitForSeconds(1.4f);
        var details=FindObjectsByType<MeshRenderer>().Where(r=>r.TryGetComponent<MeshFilter>(out var f)&&
            f.sharedMesh && f.sharedMesh.lodCount>1 && r.sharedMaterial && r.sharedMaterial.name.StartsWith("故城")).ToArray();
        Check(details.Length>120,$"adjustable detail={details.Length}, main threshold={QualitySettings.meshLodThreshold}");
        int index=0;
        foreach(float effort in new[]{0f,1f,2f,3f,-1f})
        {
            foreach(var r in details)r.meshLodSelectionBias=effort;
            string label=$"street{index++}";
            yield return new WaitForSeconds(.4f);
            yield return Shot(label);
            yield return Bench(label,96);
        }
        foreach(var r in details)r.meshLodSelectionBias=0;
    }

    IEnumerator CompareDraws()
    {
        yield return PrepareTown(false);
        Move(P,new Vector3(-40,.16f,-12),0,9);
        yield return new WaitForSecondsRealtime(1.6f);
        CountDraws("street");
        yield return Bench("street",120);
        var river=FindAnyObjectByType<InkboundWaterReflection>();
        if(river)river.enabled=false;
        yield return Bench("noRiver",100);
        var lights=FindObjectsByType<Light>().Where(x=>x.type==LightType.Directional).ToArray();
        var shadows=lights.Select(x=>x.shadows).ToArray();
        foreach(var sun in lights)sun.shadows=LightShadows.None;
        yield return Bench("noShadows",100);
        for(int i=0;i<lights.Length;i++)lights[i].shadows=shadows[i];
        var hidden=new List<Renderer>();
        foreach(var r in FindObjectsByType<Renderer>())
            if(!r.forceRenderingOff&&r.GetComponentInParent<NpcRoutine>()){r.forceRenderingOff=true;hidden.Add(r);}
        yield return Bench("noCrowd",100);
        foreach(var r in hidden)r.forceRenderingOff=false;
        hidden.Clear();
        var p=Camera.main.transform.position;
        foreach(var r in FindObjectsByType<Renderer>())
            if(!r.forceRenderingOff && r.bounds.SqrDistance(p)>20*20 && r.sharedMaterial &&
                r.sharedMaterial.shader.name=="Project/InkboundTown/Painted Surface")
            {r.forceRenderingOff=true;hidden.Add(r);}
        yield return Bench("nearOnly",120);
        foreach(var r in hidden)r.forceRenderingOff=false;
        if(river)river.enabled=true;
    }
}
#endif
