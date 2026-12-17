#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed partial class FinalChapterProbe
{
    IEnumerator ShoreWalk()
    {
        yield return Load(VillageReturn.VillageScene);
        Move(P,new Vector3(-28f,3f,-53f),90,18);
        yield return new WaitForSecondsRealtime(.83f);
        var environment=FindAnyObjectByType<Wayside>();
        Check(environment && P && Orbit,"village and camera");
        if(!environment||!P||!Orbit)yield break;
        var left=Read<Transform>(environment,"left");
        var right=Read<Transform>(environment,"right");
        if(!left||!right){Check(false,"rig feet");yield break;}
        var a=P.GetComponent<CharacterController>();
        var log=new List<string>{"time\ty\tground\tfeet\tleft\tright\tyaw\tspeed\tstroke\tsteps\tsandy\tlast"};
        Field(Orbit,"pitch",24f); Orbit.SnapToTarget();
        Note($"animator {PathOf(left)}, player {P.transform.position} cc={a.height}/{a.center}/{a.radius}");
        var w=UnityEngine.InputSystem.Key.W;
        var hold=UnityEngine.InputSystem.Key.LeftShift;
        yield return new WaitForSeconds(.5f);
        int rest=environment.Steps;
        BeginTake();
        float start=Time.time;
        float deadline=Time.realtimeSinceStartup+36;
        int capture=0;
        float[] frames={.77f,1.64f,2.66f,3.45f,4.42f,5.02f};
        var end=new WaitForEndOfFrame();
        var last=P.transform.position;
        Press(w);
        while(Time.time-start<5.3f && Time.realtimeSinceStartup<deadline)
        {
            float t=Time.time-start;
            if(t>4.44f)Press();
            else if(t>2.32f)Press(w,hold);
            yield return end;
            var p=P.transform.position;
            log.Add($"{t:F4}\t{p.y:F3}\t{a.isGrounded}\t{P.FeetY:F3}\t{left.position.y:F4}\t{right.position.y:F4}\t{P.transform.eulerAngles.y:F1}\t{Vector3.Distance(last,p)/Time.deltaTime:F3}\t{environment.Plants}\t{environment.Steps}\t{environment.Sandy}\t{environment.LastPlant}");
            last=p;
            if(capture<frames.Length&&t>=frames[capture])yield return Shot("step"+capture++);
            yield return null;
        }
        Press();
        FinishTake();
        File.WriteAllLines(Path.Combine(folder,"plant.tsv"),log);
        Check(rest==0 && environment.Steps>=8 && environment.Sandy>=8 && environment.Overdrawn==0,
            $"walk and sprint idle {rest} plants {environment.Plants}, stamps {environment.Steps} sandy {environment.Sandy} standing {environment.Standing}");
    }

    IEnumerator Inlet()
    {
        yield return Load(VillageReturn.VillageScene);
        yield return new WaitForSecondsRealtime(.71f);
        var environment=FindAnyObjectByType<Wayside>();
        var coast=GameObject.Find("Coast");
        var terrain=Terrain.activeTerrain;
        Check(environment && coast && P && Orbit && terrain,"village coast");
        if(!environment||!P||!Orbit||!coast||!terrain)yield break;
        Vector3 wake=P.transform.position;
        int start=environment.Steps;
        if(mode=="timber")
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                var groups=root.GetComponentsInChildren<LODGroup>();
                if(groups.Length<4)continue;
                var g=groups[0];
                Note($"groups {root.name} {groups.Length}, {PathOf(g.transform)} {g.size} {string.Join(" ",g.GetLODs().Select(a=>a.screenRelativeTransitionHeight))}");
            }
            CountDraws("wake");
            yield return Shot("wake");
            yield return Bench("wake",200);
        }
        var spots=mode=="timber"
            ? new (float x,float z,float yaw,float pitch,string tag)[]{
            (1,-43,0,8,"south"),(2,-8,0,9,"gate"),(-11,-32,-18,15,"merchant"),(-61,20,90,7,"baker"),
            (0,60,180,8,"stairs"),(6,132,167,5,"hill"),(80,-39,-68,5,"west"),(102,6,90,14,"chief")}
            :new (float x,float z,float yaw,float pitch,string tag)[]{
            (-6,-35,152,6,"village"),(22,-43,180,7,"pier"),(22,-61,180,9,"quay"),(22,-70,123,16,"moor"),
            (22,-82,190,2,"fisher"),(22,-86,5,4,"home"),(8,-58,-127,6,"shore"),
            (8,-63,-126,13,"tide"),(-19,-58,116,9,"net"),(-40,-64,-101,9,"boat"),(-85,-72,99,7,"cape"),
            (49,-56,-112,10,"boat2"),(0,-49,15,8,"street"),(0,-41,180,-4,"dusk")};
        foreach(var stop in spots)
        {
            var pt=new Vector3(stop.x,0,stop.z);
            pt.y=(stop.x==22&&stop.z<-44?1.6f:terrain.SampleHeight(pt)+terrain.transform.position.y)+.12f;
            Move(P,pt,stop.yaw,stop.pitch);
            yield return new WaitForSecondsRealtime(.69f);
            yield return Shot(stop.tag);
            if(environment.Steps>start)Note($"unexpected footprint {stop.tag} x{environment.Steps-start} {environment.LastPlant}");
            if(mode=="timber" || stop.tag=="quay"||stop.tag=="shore"||stop.tag=="home")
            {
#if UNITY_EDITOR
                Note($"{stop.tag} {UnityEditor.UnityStats.drawCalls} draws {UnityEditor.UnityStats.triangles} tris {UnityEditor.UnityStats.shadowCasters} casts");
#endif
                yield return Bench(stop.tag,100);
            }
        }
        Check(start==environment.Steps&&environment.Overdrawn==0,$"no steps during preview {environment.Steps} overflow={environment.Overdrawn}");
    }

    IEnumerator Tour()
    {
        string[] locations={VillageReturn.VillageScene,BossRematch.DojoScene,"ForestIsland",InkboundTownJourney.Scene};
        var trouble = new List<string> { "place\tissue\tactive\tpath\tdetail" };
        var surfaces = new List<string> { "place\tobjects\tactive\tshader\tmaterial" };
        var skins = new List<string> { "place\tpath\tmesh\tbones\tmaterials" };
        foreach(string title in locations)
        {
            Check(Application.CanStreamedLevelBeLoaded(title),"built scene "+title);
            if(!Application.CanStreamedLevelBeLoaded(title))continue;
            if(Scene != title) yield return Load(title);
            string tag = SceneManager.GetActiveScene().buildIndex.ToString("D2") + "-" + title;
            Check(title == Scene, $"entered {Scene}");
            yield return new WaitForSecondsRealtime(.75f);
            var player = P;
            if (player) player.SetPracticeProtection(this,true);
            var eye = Camera.main;
            foreach(var terrain in Terrain.activeTerrains)
            {
                Note($"ground {terrain.terrainData?.name} layers={terrain.terrainData?.alphamapLayers} shader={terrain.materialTemplate?.shader?.name}");
            }
            yield return Shot(tag + "-a");
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            var components = new List<Component>(16);
            var shared = new List<Material>(8);
            var seen = new Dictionary<Material,(int all,int visible)>();
            int absent = 0, unsupported = 0, empty = 0, nullMesh = 0;
            foreach (var root in roots)
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            {
                node.GetComponents(components);
                bool live = node.gameObject.activeInHierarchy;
                foreach (var part in components)
                {
                    if (!part)
                    {
                        trouble.Add($"{title}\tscript\t{live}\t{PathOf(node)}\t-");
                        absent++;
                        continue;
                    }
                    if (!(part is Renderer display)) continue;
                    bool geometry = display is MeshRenderer || display is SkinnedMeshRenderer;
                    bool active = live && display.enabled && !display.forceRenderingOff;
                    if (part is SkinnedMeshRenderer skin && skin.sharedMesh)
                        skins.Add($"{title}\t{PathOf(node)}\t{skin.sharedMesh.name}\t{skin.bones.Length}\t{string.Join("|",skin.sharedMaterials.Select(x=>x?x.name:"-"))}");
                    if (active && geometry && (display is SkinnedMeshRenderer s ? !s.sharedMesh :
                        node.TryGetComponent<MeshFilter>(out var f) && !f.sharedMesh))
                    {
                        nullMesh++;
                        trouble.Add($"{title}\tmesh\t{active}\t{PathOf(node)}\t-");
                    }
                    display.GetSharedMaterials(shared);
                    foreach (var m in shared)
                    {
                        if (!m)
                        {
                            if (!geometry) continue;
                            if (active) empty++;
                            trouble.Add($"{title}\tmaterial\t{active}\t{PathOf(node)}\t-");
                            continue;
                        }
                        seen.TryGetValue(m, out var v);
                        seen[m] = (v.all+1,v.visible+(active?1:0));
                        if (m.shader && m.shader.isSupported && m.shader.name != "Hidden/InternalErrorShader") continue;
                        if (active) unsupported++;
                        trouble.Add($"{title}\tshader\t{active}\t{PathOf(node)}\t{m.name} {m.shader?.name}");
                    }
                }
            }
            foreach (var item in seen.OrderByDescending(x=>x.Value.visible))
                surfaces.Add($"{title}\t{item.Value.all}\t{item.Value.visible}\t{item.Key.shader?.name}\t{item.Key.name}");
            File.WriteAllLines(Path.Combine(folder,"problems.tsv"),trouble);
            File.WriteAllLines(Path.Combine(folder,"materials.tsv"),surfaces);
            File.WriteAllLines(Path.Combine(folder,"skins.tsv"),skins);
            Note($"audit scripts={absent} activeMissingMaterials={empty} activeBadShaders={unsupported} activeNoMesh={nullMesh} materials={seen.Count} audio={FindObjectsByType<AudioListener>().Count(x=>x.enabled)}");
            Note($"space fog={RenderSettings.fog} {RenderSettings.fogMode} {RenderSettings.fogDensity:F4} {RenderSettings.fogStartDistance}-{RenderSettings.fogEndDistance} {RenderSettings.fogColor} sky={RenderSettings.skybox?.name} ambient={RenderSettings.ambientMode} {RenderSettings.ambientLight} {RenderSettings.ambientIntensity:F3} volumes={FindObjectsByType<Volume>().Length}");
            if (eye)
            {
                CountDraws(tag);
                yield return new WaitForSecondsRealtime(.45f);
                yield return Bench(tag,120);
                if (player && Orbit)
                {
                    float yaw = Read<float>(Orbit,"yaw");
                    float pitch = Read<float>(Orbit,"pitch");
                    for (int i = 1; i <= 2; i++)
                    {
                        Field(Orbit,"yaw",yaw+(i==1?93f:176f));
                        Field(Orbit,"pitch",i==1?18f:6f);
                        Orbit.SnapToTarget();
                        yield return new WaitForSecondsRealtime(.55f);
                        yield return Shot(tag+(i==1?"-b":"-c"));
                    }
                    Field(Orbit,"yaw",yaw);
                    Field(Orbit,"pitch",pitch);
                    Orbit.SnapToTarget();
                    var world=FindAnyObjectByType<Wayside>();
                    if (world)
                    {
                        Note($"feet contacts {world.Standing}");
                        if(title is "JapaneseVillage" or "ForestIsland")
                        {
                            // From WakePoint, straight ahead runs into the greeter after 1.34m.
                            // Aim down the open village street so the walk covers several strides.
                            bool village=title=="JapaneseVillage";
                            if(village)
                            {
                                Field(Orbit,"yaw",yaw+54f);
                                Orbit.SnapToTarget();
                                yield return null;
                            }
                            Vector3 departure=player.transform.position;
                            int last=world.Steps;
                            int soles=world.Plants;
                            int plants=0;
                            Press(UnityEngine.InputSystem.Key.W);
                            float start=Time.time;
                            float cap=Time.realtimeSinceStartup+5;
                            while(Time.time-start<1.62f&&Time.realtimeSinceStartup<cap)
                            {
                                plants+=world.Standing;
                                yield return null;
                            }
                            Press();
                            yield return Shot(tag+"-d");
                            float walked=Vector3.Distance(player.transform.position,departure);
                            Note($"paced {world.Steps-last}, grounded {plants}, overflow {world.Overdrawn}, plants {world.Plants-soles}, travel {walked:F2}m, last {world.LastPlant}");
                            Check(world.Steps>last && plants>0 && world.Overdrawn==0 && (!village || walked>3f),"foot contacts");
                            if(village)
                            {
                                Field(Orbit,"yaw",yaw);
                                Orbit.SnapToTarget();
                            }
                        }
                    }
                }
            }
            if (player) player.SetPracticeProtection(this,false);
        }
    }
}
#endif
