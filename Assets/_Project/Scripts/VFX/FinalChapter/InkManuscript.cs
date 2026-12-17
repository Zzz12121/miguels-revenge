using UnityEngine;

/// Shared item presentation. Sampling the Blender clip lets pauses, slow motion and cuts
/// use the director's clock without another animator running independently.
[DisallowMultipleComponent]
public sealed class InkManuscript : MonoBehaviour
{
    public AnimationClip unfurl;
    public Transform west,east,seal,page;
    MaterialPropertyBlock ink;
    Renderer[] pieces;
    float sampled=-1;
    public float Opened=>Vector3.Distance(west.localPosition,east.localPosition);
    public void Sample(float seconds,float shine=0,float reveal=1)
    {
        float t=Mathf.Clamp(seconds,0,unfurl.length);
        if(t!=sampled){unfurl.SampleAnimation(gameObject,t);sampled=t;}
        pieces??=GetComponentsInChildren<Renderer>();
        ink??=new MaterialPropertyBlock();
        ink.SetFloat(InkCraft.Show,reveal);
        ink.SetFloat(InkCraft.Glow,.04f+shine);
        for(int i=0;i<pieces.Length;i++)
            if(pieces[i])pieces[i].SetPropertyBlock(ink);
    }
}
