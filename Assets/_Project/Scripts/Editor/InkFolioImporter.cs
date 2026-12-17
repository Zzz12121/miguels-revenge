using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine.Rendering;

/// Source: Art/FinalChapter/inktool.py. Unity axis conversion and winding happen once in Blender.
/// A stable string identifier keeps prefab mesh references intact if other shapes are added.
[ScriptedImporter(4,"inkfolio")]
public sealed class InkFolioImporter : ScriptedImporter
{
    static readonly string[] Channel={
        "localPosition.x","localPosition.y","localPosition.z",
        "localRotation.x","localRotation.y","localRotation.z","localRotation.w",
        "localScale.x","localScale.y","localScale.z"
    };
    static int Length(BinaryReader stream,int limit)
    {
        int n=stream.ReadInt32();
        if(n<0||n>limit)throw new InvalidDataException("Folio entry out of range");
        return n;
    }
    static string Label(BinaryReader stream)=>Encoding.UTF8.GetString(stream.ReadBytes(Length(stream,256)));
    static Vector3 Point(BinaryReader stream)=>new(stream.ReadSingle(),stream.ReadSingle(),stream.ReadSingle());
    static Mesh Shape(BinaryReader r)
    {
        string name=Label(r);
        int count=Length(r,1500000);
        int length=Length(r,4500000);
        if(length%3!=0||length==0||count==0)throw new InvalidDataException(name);
        var vertices=new Vector3[count];
        var normals=new Vector3[count];
        var uv=new Vector2[count];
        var color=new Color32[count];
        int[] indices=new int[length];
        for(int j=0;j<count;j++)
        {
            vertices[j]=Point(r);
            normals[j]=Point(r).normalized;
            uv[j]=new Vector2(r.ReadSingle(),r.ReadSingle());
            color[j]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
        }
        for(int j=0;j<length;j++)indices[j]=Length(r,count-1);
        var result=new Mesh
        {
            name=name,indexFormat=count>=65535?IndexFormat.UInt32:IndexFormat.UInt16,
            vertices=vertices,normals=normals,uv=uv,colors32=color,triangles=indices
        };
        result.RecalculateBounds();result.RecalculateTangents();
        if(!float.IsFinite(result.bounds.size.sqrMagnitude))throw new InvalidDataException(name);
        return result;
    }
    static AnimationClip Action(BinaryReader r)
    {
        var clip=new AnimationClip{name=Label(r),legacy=true,wrapMode=WrapMode.ClampForever};
        int tracks=Length(r,128),frames=Length(r,1800),fps=Length(r,120);
        if(fps<=0||frames==0)throw new InvalidDataException("Invalid motion sample rate");
        clip.frameRate=fps;
        var paths=new string[tracks];
        var data=new Keyframe[tracks*10][];
        for(int i=0;i<tracks;i++)paths[i]=Label(r);
        for(int i=0;i<data.Length;i++)data[i]=new Keyframe[frames];
        for(int j=0;j<frames;j++)
            for(int i=0;i<data.Length;i++) data[i][j]=new Keyframe(j/(float)fps,r.ReadSingle());
        for(int i=0;i<data.Length;i++)
        {
            var curve=new AnimationCurve(data[i]);
            for(int k=0;k<frames;k++)curve.SmoothTangents(k,0);
            clip.SetCurve(paths[i/10],typeof(Transform),Channel[i%10],curve);
        }
        clip.EnsureQuaternionContinuity();
        return clip;
    }
    public override void OnImportAsset(AssetImportContext context)
    {
        using var stream=File.OpenRead(context.assetPath);
        using var reader=new BinaryReader(stream);
        if(reader.ReadUInt32()!=0x464B4E49)throw new InvalidDataException("Invalid inkfolio header");
        var library=ScriptableObject.CreateInstance<InkFolio>();
        library.name=Path.GetFileNameWithoutExtension(context.assetPath);
        var meshes=new Mesh[Length(reader,1024)];
        for(int j=0;j<meshes.Length;j++)
        {
            meshes[j]=Shape(reader);
            // Only ornamental meshes. Keep the exact primary triangles for passage
            // queries and wet ink anchors. Do not simplify deforming rigs or action props.
            bool scenery=library.name is "Riverfront" or "Canopy" or "Wares" or "Landscape" or "Lanes" or "Quays" or "Courtyard" or "Estuary" or "Weavers";
            var mesh=meshes[j];
            // Neighbours are hand-made silhouette LODs. Collapsing their separate shutter,
            // window and lintel planes produces diagonal holes seen from the river.
            if(scenery && mesh.vertexCount>2400 && !mesh.name.StartsWith("Neighbour",StringComparison.Ordinal)
                && !mesh.name.StartsWith("LayeredPine",StringComparison.Ordinal)
                && !mesh.name.StartsWith("Fold",StringComparison.Ordinal)
                && !mesh.name.StartsWith("Headland",StringComparison.Ordinal))
                MeshLodUtility.GenerateMeshLods(mesh,mesh.vertexCount>=12000?3:2);
            context.AddObjectToAsset("mesh-"+meshes[j].name,meshes[j]);
        }
        var clips=new AnimationClip[Length(reader,32)];
        for(int j=0;j<clips.Length;j++)
        {
            clips[j]=Action(reader);
            context.AddObjectToAsset("motion-"+clips[j].name,clips[j]);
        }
        if(stream.Position!=stream.Length)throw new InvalidDataException("Unconsumed data");
        library.Fill(meshes,clips);
        context.AddObjectToAsset("book",library);context.SetMainObject(library);
    }
}
