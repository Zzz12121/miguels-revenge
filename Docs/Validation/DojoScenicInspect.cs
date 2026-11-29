using System;
using System.Linq;
using UnityEngine;
public static class DojoScenicInspect
{
    public static string Run()
    {
        var cut=UnityEngine.Object.FindAnyObjectByType<DojoOpeningCutscene>();
        return "PATH\n"+string.Join("\n",cut.path.Select(p=>p.name+"="+p.position))+"\nSHOTS\n"+string.Join("\n",cut.shots.Select(s=>s.name+" "+s.kind+"="+s.transform.position+" start="+s.startMeters))+"\nTORII\n"+
        string.Join("\n",UnityEngine.Object.FindObjectsByType<Transform>().Where(t=>t.name=="WoodenTorii").Select(t=>t.position+" forward="+t.forward))+"\nHOUSE COLLIDERS\n"+
        string.Join("\n",Physics.OverlapBox(new Vector3(0,3,90),new Vector3(20,2,15)).Where(c=>!c.isTrigger).Select(c=>c.name+"="+c.bounds).Take(18));
    }
}
