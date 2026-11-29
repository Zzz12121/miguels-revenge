using System;
using System.Linq;
using UnityEngine;
public static class DojoGateInspect
{
    static string Mesh(Transform t){var f=t.GetComponent<MeshFilter>();return f&&f.sharedMesh?f.sharedMesh.name:null;}
    static string Mat(Transform t){var r=t.GetComponent<MeshRenderer>();return r&&r.sharedMaterial?r.sharedMaterial.name:null;}
    static string Box(Transform t){var b=t.GetComponent<BoxCollider>();return b?b.size.ToString():null;}
    public static object Run()
    {
        var a=GameObject.Find("FinalDojoArena/Architecture").transform;
        return new {
            boundary=a.Find("OuterWallsAndGate").GetComponentsInChildren<Transform>(true).Select(t=>new {name=t.name,pos=t.position.ToString(),scale=t.localScale.ToString(),active=t.gameObject.activeSelf,mesh=Mesh(t),material=Mat(t),box=Box(t)}).ToArray(),
            pines=a.Find("LivingGarden").Cast<Transform>().Where(t=>t.name.StartsWith("BlackPine")).Take(2).Select(t=>new {name=t.name,pos=t.position.ToString(),filters=t.GetComponentsInChildren<MeshFilter>(true).Select(f=>new {name=f.name,active=f.gameObject.activeInHierarchy,bounds=f.GetComponent<Renderer>().bounds.ToString(),mesh=f.sharedMesh.name,readable=f.sharedMesh.isReadable,vertices=f.sharedMesh.vertexCount,local=f.transform.localPosition.ToString()}).ToArray()}).ToArray()
        };
    }
}
