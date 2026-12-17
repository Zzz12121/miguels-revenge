using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class InkFolio : ScriptableObject
{
    [SerializeField] Mesh[] meshes;
    [SerializeField] AnimationClip[] clips;
    Dictionary<string,Mesh> byName;
    public Mesh[] Meshes=>meshes;
    public AnimationClip[] Clips=>clips;
    public Mesh this[string key]
    {
        get
        {
            if(byName==null)
            {
                byName=new Dictionary<string,Mesh>(meshes.Length,StringComparer.Ordinal);
                foreach(var mesh in meshes)if(mesh)byName[mesh.name]=mesh;
            }
            return byName.TryGetValue(key,out var item)?item:null;
        }
    }
    public static InkFolio Read(string name)=>Resources.Load<InkFolio>("FinalChapter/"+name);
    public AnimationClip Animation(string key)
    {
        foreach(var clip in clips)if(clip&&clip.name==key)return clip;
        return null;
    }
#if UNITY_EDITOR
    public void Fill(Mesh[] art,AnimationClip[] animation){meshes=art;clips=animation;byName=null;}
#endif
}
