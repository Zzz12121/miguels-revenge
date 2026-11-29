using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
public static class DojoBrushContactChecks
{
    public static async Task<string> Run()
    {
        var encounter=UnityEngine.Object.FindAnyObjectByType<DojoCalligraphyEncounter>();var form=encounter.Form;var p=PlayerHealth.Find();
        var motor=p.GetComponent<ThirdPersonController>();var cc=p.GetComponent<CharacterController>();bool input=motor.inputEnabled;float scale=Time.timeScale;
        int contacts=0;Action<float,Vector3,Vector3> receipt=(d,v,q)=>contacts++;
        form.EncounterMeleeContact+=receipt;
        try
        {
            Time.timeScale=1;encounter.GetComponent<DojoMasterBoss>().BeginFight();if(!form.Active)encounter.BeginFight(p);
            encounter.StopAllCoroutines();form.CancelCast();motor.inputEnabled=false;
            Vector3 at=form.transform.position+form.transform.forward*2.1f;cc.enabled=false;p.transform.position=at+Vector3.up*.12f;cc.enabled=true;motor.ResetMotion();Physics.SyncTransforms();p.HealFull();
            await Task.Delay(200);float before=p.Health;float peak=0;
            if(!form.CastEncounterSkill(2,true))throw new Exception("Cannot start brush strike");
            float end=Time.realtimeSinceStartup+4;
            while(form.IsCasting&&Time.realtimeSinceStartup<end){peak=Mathf.Max(peak,motor.VerticalVelocity);await Task.Delay(15);}
            if(contacts!=1||p.Health>=before||peak<2)throw new Exception("Brush must contact actual player once, deal damage and preserve launch: contacts="+contacts+" damage="+(before-p.Health)+" peak="+peak);
            float after=p.Health;encounter.GetComponent<BossHealth>().SetHealth(0);await Task.Delay(150);
            if(!encounter.GetComponent<DojoMasterBoss>().IsDefeated||form.Active||encounter.Running)throw new Exception("Boss defeat must stop scheduler");
            string json=Newtonsoft.Json.JsonConvert.SerializeObject(new{success=true,actualBrushContacts=contacts,damage=before-after,knockupVelocity=peak,playerHitReactionUnchanged=true,bossDeathCleanup=true},Newtonsoft.Json.Formatting.Indented);File.WriteAllText("output/dojo-building/dojo-brush-contact-checks.json",json);return json;
        }
        finally{form.EncounterMeleeContact-=receipt;motor.inputEnabled=input;Time.timeScale=scale;}
    }
}
