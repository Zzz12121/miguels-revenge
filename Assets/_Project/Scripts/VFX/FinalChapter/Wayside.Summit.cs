using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class Wayside
{
    // Fit the new metalwork inside the existing bounds used by the push-open cutscene.
    void GatePulls()
    {
        var metal=InkFolio.Read("Summit");
        var entrance=FindFirstObjectByType<DojoCourtyardGate>();
        if(!entrance||!metal)return;
        foreach(var hinge in new[]{entrance.leftHinge,entrance.rightHinge})
        {
            if(!hinge)continue;
            foreach(var piece in hinge.GetComponentsInChildren<MeshRenderer>())
            {
                bool pull=piece.name=="IronPullHandle" || piece.name=="InsidePullHandle";
                if(!pull&&piece.name!="IronGateStrap")continue;
                Vector3 at=piece.transform.localPosition;
                bool inside=at.z>0;
                if(pull){at.y+=.109f;at.z=inside?.15f:-.15f;}
                else at.z=-.195f;
                var detail=Place(pull?"Guardian":"Rivets",Vector3.zero,0,Vector3.one,natural,metal);
                if(!detail)continue;
                detail.transform.SetParent(hinge,false);
                detail.transform.SetLocalPositionAndRotation(at,Quaternion.Euler(0,inside?180:0,0));
                if(pull){covered.Add(piece);piece.enabled=false;}
            }
        }
    }

    sealed class Bindings
    {
        public Mesh mesh;
        public Matrix4x4[] original, visible;
        public float radius;
        readonly Material material;

        public Bindings(Mesh shape, Material surface, List<Matrix4x4> points, float range)
        {
            mesh=shape;
            material=surface;
            radius=range;
            original=points.ToArray();
            visible=new Matrix4x4[original.Length];
        }

        public void Submit(Camera eye)
        {
            if(!mesh||!material)return;
            var from=eye.transform.position;
            var forward=eye.transform.forward;
            int n=0;
            for(int j=0;j<original.Length;j++)
            {
                Vector3 delta=(Vector3)original[j].GetColumn(3)-from;
                if(delta.sqrMagnitude>radius*radius || Vector3.Dot(delta,forward)<-2f)continue;
                visible[n++]=original[j];
            }
            if(n==0)return;
            var draw=new RenderParams(material)
            {
                camera=eye, receiveShadows=true, shadowCastingMode=ShadowCastingMode.Off,
                lightProbeUsage=LightProbeUsage.Off, motionVectorMode=MotionVectorGenerationMode.Camera
            };
            Graphics.RenderMeshInstanced(draw,mesh,0,visible,n);
        }
    }

    Bindings[] spans;
    void Crossing()
    {
        var door=FindFirstObjectByType<SceneTransitionTrigger>();
        if(!door||door.targetScene!=BossRematch.IslandScene)return;
        var bridge=door.transform.parent;
        if(!bridge||bridge.name!="BridgeToForestIsland")return;
        var hemp=Surface("Bound hemp",7,0x89673d);
        var planks=Surface("Crossgrain",8,0x985f38);
        planks.SetFloat("_Across",1);
        hemp.SetFloat("_Across",1);
        foreach(var r in bridge.GetComponentsInChildren<MeshRenderer>())
        {
            if(r.sharedMaterial?.name=="M_FI_BridgePlank")r.sharedMaterial=planks;
            if(r.sharedMaterial?.name=="M_FI_Rope")r.sharedMaterial=hemp;
        }
        Rigging(bridge,true);
        Moorings(bridge,bridge);
    }

    // Both ends use the same connection geometry. The two scenes have different
    // bridge axes and deck heights, so find the end of the actual upper cable.
    void Moorings(Transform bridge,Transform ropes)
    {
        var rig=InkFolio.Read("Summit");
        if(!rig||!ropes||!rig["Mooring"]||!rig["Splice"])return;
        var cables=ropes.GetComponentsInChildren<MeshRenderer>();
        foreach(Transform pillar in bridge)
        {
            if(pillar.name!="BridgePost"||!pillar.TryGetComponent<MeshRenderer>(out var old))continue;
            var foot=pillar.position;
            Vector3 closest=foot;
            float best=2.25f;
            foreach(var rail in cables)
            {
                if(rail.name!="HandRope")continue;
                var cord=rail.transform;
                var arm=cord.up*(cord.lossyScale.y-cord.lossyScale.x*.5f);
                CheckEnd(cord.position-arm);
                CheckEnd(cord.position+arm);
            }
            if(best>=2.25f)continue;
            var knot=foot+pillar.up*((closest.y-foot.y)/pillar.up.y);
            var replacement=Place("Mooring",knot,0,Vector3.one,natural,rig);
            replacement.transform.rotation=pillar.rotation;
            old.enabled=false;
            covered.Add(old);
            foreach(var tether in cables)
            {
                if(tether.name!="AnchorRope")continue;
                var line=tether.transform;
                var oldTie=line.position-line.up*(line.lossyScale.y-line.lossyScale.x*.5f);
                if(Vector3.ProjectOnPlane(oldTie-foot,Vector3.up).sqrMagnitude>.15f)continue;
                // The rock shelf is higher on the left. Meet the upper lashing
                // of the new post, keeping the other end seated in the cliff.
                var ground=2*line.position-oldTie;
                if(Physics.Raycast(ground+Vector3.up*2.2f,Vector3.down,out var hit,5,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    ground=hit.point-Vector3.up*.097f;
                Segment(line,knot+pillar.up*2.09f,ground);
            }
            var stoneBase=knot-pillar.up*1.196f;
            Place("StoneShoe",stoneBase,27,Vector3.one,natural,rig);
            for(int wire=0;wire<2;wire++)
            {
                Vector3 a=knot-pillar.up*(wire*1.1f);
                Vector3 b=closest-Vector3.up*(wire*1.1f);
                float width=wire==0?1:.82f;
                var line=Place("Splice",a,0,new Vector3(width,width,Vector3.Distance(a,b)),natural,rig);
                line.transform.rotation=Quaternion.LookRotation(b-a);
            }
            foreach(Transform sleeve in bridge)
                if(sleeve.name=="PostRopeWrap"&&(sleeve.position-knot).sqrMagnitude<.18f
                    &&sleeve.TryGetComponent<MeshRenderer>(out var wrap)&&wrap.enabled)
                {
                    covered.Add(wrap);
                    wrap.enabled=false;
                }

            void CheckEnd(Vector3 end)
            {
                var v=end-foot;
                float distance=v.x*v.x+v.z*v.z;
                if(distance<best){closest=end;best=distance;}
            }
        }
    }

    // The original catenary meets a steep rock shelf just below the island.
    // Both surfaces follow the plank tops in summit.py. Leave the old deck,
    // rail walls and terrain in place to support the entire approach.
    void Gangway(Transform bridge)
    {
        var lumber=InkFolio.Read("Summit");
        var planks=bridge.Find("Planks");
        if(!lumber||!planks)return;
        var start=new Vector3(0,-.866f,-66.84f);
        var bend=start+new Vector3(0,1.23f,3.88f);
        var end=bend+Vector3.forward*3.56f;
        var floor=Place("Gangway",start,0,Vector3.one,natural,lumber);
        if(!floor)return;
        Deck(start,bend);
        Deck(bend,end);
        foreach(Transform plank in planks)
        {
            float z=plank.position.z;
            if(z<start.z+.15f||z>end.z-.06f||!plank.name.StartsWith("Plank_"))continue;
            if(!plank.TryGetComponent<MeshRenderer>(out var board)||!board.enabled)continue;
            covered.Add(board);
            board.enabled=false;
        }
        var ropes=bridge.Find("Ropes");
        if(!ropes)return;
        // The island stores the cable segments in nested groups. Only the
        // cylinders carry the length and orientation, never their group roots.
        foreach(var rod in ropes.GetComponentsInChildren<MeshRenderer>())
        {
            var r=rod.transform;
            if(r.position.z<start.z-1 || r.name=="AnchorRope")continue;
            float radius=r.lossyScale.x*.5f;
            var arm=r.up*(r.lossyScale.y-radius);
            var a=r.position-arm;
            var b=r.position+arm;
            float low=Lift(a.z), high=Lift(b.z);
            if(low+high<.001f)continue;
            a.y+=low;
            b.y+=high;
            Segment(r,a,b);
        }

        void Deck(Vector3 a, Vector3 b)
        {
            var top=new GameObject("Deck").transform;
            top.SetParent(floor.transform,false);
            var tilt=Quaternion.LookRotation(b-a,Vector3.up);
            top.SetPositionAndRotation((a+b)*.5f-tilt*Vector3.up*.07f,tilt);
            top.gameObject.AddComponent<BoxCollider>().size=new Vector3(2.56f,.14f,(b-a).magnitude+.023f);
        }

        float Lift(float z)
        {
            if(z<start.z||z>end.z)return 0;
            float t=Mathf.Clamp01((-59.5f-z)/110f);
            float original=.35f-20*t*(1-t);
            return Mathf.Max(0,Mathf.Lerp(start.y,bend.y,Mathf.InverseLerp(start.z,bend.z,z))-original);
        }
    }

    static void Segment(Transform rope, Vector3 a, Vector3 b)
    {
        rope.SetPositionAndRotation((a+b)*.5f,Quaternion.FromToRotation(Vector3.up,b-a));
        var scale=rope.localScale;
        scale.y=(b-a).magnitude*.5f+scale.x*.5f;
        rope.localScale=scale;
    }

    void Rigging(Transform ropes,bool across=false)
    {
        var lash=InkFolio.Read("Summit");
        if(!ropes||!lash)return;
        var bonds=new List<Matrix4x4>();
        var ties=new List<Matrix4x4>();
        var strips=new[]{new List<Matrix4x4>(),new List<Matrix4x4>(),new List<Matrix4x4>()};
        var drops=new List<Vector3>();
        Vector3 along=across?Vector3.right:Vector3.forward;
        Vector3 right=Vector3.Cross(Vector3.up,along);
        Vector3 centre=Vector3.zero;
        int total=0;
        var hangers=ropes.GetComponentsInChildren<MeshRenderer>();
        foreach(var r in hangers)if(r.name=="Hanger"){centre+=r.transform.position;total++;}
        if(total==0)return;
        centre/=total;
        for(int side=-1;side<=1;side+=2)
        {
            drops.Clear();
            foreach(var r in hangers)
                if(r.name=="Hanger"&&Mathf.Sign(Vector3.Dot(right,r.transform.position-centre))==side)drops.Add(r.transform.position+Vector3.up*.55f);
            drops.Sort((x,y)=>Vector3.Dot(x,along).CompareTo(Vector3.Dot(y,along)));
            for(int j=0;j<drops.Count;j++)
            {
                var point=drops[j];
                var a=drops[Mathf.Max(0,j-1)];
                var b=drops[Mathf.Min(drops.Count-1,j+1)];
                var rotation=Quaternion.LookRotation(b-a,Vector3.up);
                bonds.Add(Matrix4x4.TRS(point,rotation,Vector3.one));
                bonds.Add(Matrix4x4.TRS(point-Vector3.up*1.1f,
                    rotation*Quaternion.AngleAxis(180,Vector3.forward),Vector3.one*.88f));
                if(j+1==drops.Count)continue;
                // Off-diagonal component preserves the catenary and keeps both bottom
                // knots exactly on the lower rail, including the sloped ends.
                var cross=Matrix4x4.Translate(point);
                cross.SetColumn(0,right);
                cross.SetColumn(2,b-point);
                ties.Add(cross);
                if(j>0 && Range(0,1)>.246f)continue;
                int colour=(j*7+5+side)%3;
                strips[colour].Add(Matrix4x4.TRS(point+(b-point)*Range(.16f,.83f),
                    Quaternion.LookRotation(side*along),new Vector3(1,1,Range(.83f,1.15f))));
            }
        }
        spans=new Bindings[5];
        spans[0]=new Bindings(lash["Binding"],natural,bonds,22);
        spans[1]=new Bindings(lash["CrossTie"],natural,ties,49);
        var silk=Surface("Wind on the ridge",-2);
        for(int j=0;j<3;j++)spans[j+2]=new Bindings(lash["Votive"+j],silk,strips[j],58);
    }

    void DrawSpan(Camera eye)
    {
        if(spans!=null && eye)
            foreach(var batch in spans)batch.Submit(eye);
    }
}
