using UnityEngine;

/// The short forms use five baked Blender controls. Position and turn of the visual
/// rig are separate from supported travel. The live shaft is still held by the usual IK.
public sealed class InkBrushMotion
{
    public readonly Transform Root,Stride,Core,Brush,Step,Gaze;
    readonly AnimationClip clip;
    public InkBrushMotion(Transform parent,InkFolio score,string name)
    {
        Root=InkCraft.Nest(parent,"筆法 • "+name);
        clip=score.Animation(name);
        Stride=InkCraft.Nest(Root,name+"Stride");
        Core=InkCraft.Nest(Root,name+"Core");
        Brush=InkCraft.Nest(Root,name+"Brush");
        Step=InkCraft.Nest(Root,name+"Step");
        Gaze=InkCraft.Nest(Root,name+"Gaze");
    }
    // Only the hidden controls move during sub-frame sampling. The character, IK
    // and live brush are evaluated once and remain on the displayed pose.
    public void ReadArc(float fraction,out Vector3 displacement,out Quaternion heading)
    {
        Sample(fraction);
        heading=Stride.localRotation*Brush.localRotation;
        displacement=Stride.localRotation*(Brush.localPosition+Vector3.forward*.30f);
    }

    public float Sample(float fraction)
    {
        clip.SampleAnimation(Root.gameObject,clip.length*Mathf.Clamp01(fraction));
        return Stride.localPosition.z;
    }
}

public sealed partial class CalligraphyBrushPresentation
{
    const int ShortStroke=20;
    InkBrushMotion shortForm;
    internal void PaintStroke(InkBrushMotion m,float t)
    {
        shortForm=m;
        SetCombatPose(ShortStroke,t);
    }
    void ShortPosture(Vector3 neutral,ref Vector3 center,ref Quaternion shaft)
    {
        var move=shortForm;
        var pivot=move.Stride.localRotation;
        visual.localRotation=pivot*visualRotation;
        float sink=-move.Core.localPosition.y;
        visual.localPosition=visualPosition-Vector3.up*(sink*.756f);
        var frame=transform.rotation*pivot;
        void Turn(Transform part,Quaternion rest,Quaternion delta)
        {
            if(!part)return;
            part.localRotation=rest;
            part.rotation=frame*delta*Quaternion.Inverse(frame)*part.rotation;
        }
        Turn(chest,chestRest,move.Core.localRotation);
        var look=move.Gaze.localRotation;
        Turn(neck,neckRest,Quaternion.Slerp(Quaternion.identity,look,.45f));
        Turn(head,headRest,Quaternion.Slerp(Quaternion.identity,look,.55f));
        float l=move.Step.localPosition.x,r=move.Step.localPosition.z;
        Turn(leftThigh,leftThighRest,Quaternion.Euler(-sink*117-l*63,0,-sink*25));
        Turn(rightThigh,rightThighRest,Quaternion.Euler(-sink*99-r*63,0,sink*28));
        Turn(leftShin,leftShinRest,Quaternion.Euler(sink*192+l*81,0,0));
        Turn(rightShin,rightShinRest,Quaternion.Euler(sink*175+r*79,0,0));
        center=pivot*(neutral+move.Brush.localPosition);
        shaft=pivot*move.Brush.localRotation;
    }
}
