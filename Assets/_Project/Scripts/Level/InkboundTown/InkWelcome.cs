using UnityEngine;
using static InkGesture;

public sealed partial class InkWelcome
{
    // The existing villagers have baked colour mouths but no facial bones or expressions.
    // These are lip centre XY, corner width and eye height from their original bind poses
    // (positive Z, pre-rescale). The fisherman wears a mask and nods instead.
    public static Mesh Smile(Mesh original,string character)
    {
        Vector4 face=character switch
        {
            "Merchant" => new Vector4(-0.013850f,0.844382f,0.022160f,0.041550f),
            "VillagerWoman" => new Vector4(0.002078f,0.829840f,0.013850f,0.036010f),
            "ErrandBoy" => new Vector4(-0.032548f,0.833995f,0.021468f,0.047090f),
            "Scholar" => new Vector4(-0.008310f,0.818760f,0.013850f,0.037395f),
            "Granny" => new Vector4(0.000000f,0.823607f,0.015235f,0.037395f),
            "ChildGirl" => new Vector4(0.005540f,0.801447f,0.015235f,0.047090f),
            "Elder" => new Vector4(0.002078f,0.843690f,0.016620f,0.036703f),
            _ => Vector4.zero
        };
        if(!original||!original.isReadable||original.blendShapeCount!=0||face.z<=0)return null;
        var vertices=original.vertices;
        float front=-1;
        foreach(var v in vertices)
            if(Mathf.Abs(v.x-face.x)<face.z*1.3f&&Mathf.Abs(v.y-face.y)<face.z*.62f)front=Mathf.Max(front,v.z);
        if(front<-.05f)return null;
        var delta=new Vector3[vertices.Length];
        for(int i=0;i<delta.Length;i++)
        {
            var p=vertices[i];
            float depth=Gate(p.z,front-face.z*2,front-face.z*.64f);
            if(depth<=0)continue;
            float u=(p.x-face.x)/face.z;
            float height=(p.y-face.y)/face.w;
            float w=Mathf.Abs(u);
            if(w>3.6f||Mathf.Abs(height) >1.43f)continue;
            float corner=Mathf.Exp(-1.73f*(w-1.08f)*(w-1.08f)-19*height*height);
            float cheek=Mathf.Exp(-.86f*(w-1.38f)*(w-1.38f)-13*(height-.5f)*(height-.5f));
            float eyelid=Pulse(height,.64f,.86f,.91f,1.06f)*Pulse(w,.54f,.95f,1.61f,2.41f);
            float centre=Mathf.Exp(-3*w*w-11*height*height);
            delta[i]=new Vector3(Mathf.Sign(u)*(.126f*corner+.036f*cheek),
                .31f*corner+.121f*cheek+.091f*eyelid-.073f*centre,-.081f*corner+.087f*cheek)*face.z*depth;
        }
        var bent=Object.Instantiate(original);
        bent.name=character+" • 初見";
        bent.AddBlendShapeFrame("初見",100,delta,null,null);
        return bent;
    }
}
