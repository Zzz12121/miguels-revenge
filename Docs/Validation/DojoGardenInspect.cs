using System.Linq;
using UnityEngine;
using UnityEditor;
public static class DojoGardenInspect
{
 public static string Run(){var g=GameObject.Find("FinalDojoArena/Architecture/LivingGarden");return string.Join("\n",g.GetComponentsInChildren<LODGroup>().Where(l=>l.name.Contains("Cherry")||l.name.Contains("BlackPine")||l.name.Contains("Bamboo")).Take(5).Select(l=>l.name+"\n"+string.Join("\n",l.GetLODs().Select(x=>"LOD "+x.screenRelativeTransitionHeight+" "+string.Join(";",x.renderers.Where(r=>r).Select(r=>r.name+" vertices="+(r.GetComponent<MeshFilter>()?.sharedMesh?.vertexCount)+" "+string.Join(",",r.sharedMaterials.Select(m=>m.name+" tex="+m.mainTexture?.name))))))));}
}

