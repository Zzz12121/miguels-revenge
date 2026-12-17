#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class FinalChapterProbe
{
    partial void ArtChecks(List<IEnumerator> extra)
    {
        if(mode=="wash" || mode=="paint")extra.Add(InspectPainting());
        if (mode=="places") extra.Add(Tour());
        if (mode=="shore") extra.Add(ShoreWalk());
        if (mode=="tide" || mode=="timber") extra.Add(Inlet());
        InkInteraction(extra);
        if(mode=="brush" || mode=="library" || mode=="giant" || mode=="wyrm" || mode=="forms" || mode=="shorts" || mode=="brushSpike")extra.Add(InspectBrush());
        if(mode=="cost")extra.Add(CompareDraws());
        if(mode=="lod")extra.Add(CompareLods());
        if(mode=="through")extra.Add(ThroughPainting());
    }
    partial void InkInteraction(List<IEnumerator> extra);
    IEnumerator InspectPainting()
    {
        yield return PrepareTown(false);
        foreach (var name in new[]{"Xuan","Swirls","Billow"})
        {
            var tex=Shader.GetGlobalTexture("_IT_"+name) as Texture2D;
            Check(tex&&tex.width==1024&&!tex.isDataSRGB,"linear mask "+name);
        }
        var palette=InkboundTownInkSettings.Current;
        Check(palette&&Shader.GetGlobalVector("_IT_Atmosphere").x>0,"active painting");
        var front=FindAnyObjectByType<InkboundRiverfront>();
        Check(front&&front.Frontages>=8&&front.OpenScreens==front.Frontages,$"screens={front?.OpenScreens} frontages={front?.Frontages} decor={front?.Decorations} new receivers={front?.NewReceivers}");
        var nav=Town.agent;
        Check(nav.enabled&&nav.isOnNavMesh,$"elder on navigation mesh {nav.enabled && nav.isOnNavMesh}");
        Audit();
        yield return Views();
        if(mode=="paint")
        {
            CountDraws("street");
            yield return Bench("street",240);
        }
    }
}
#endif
