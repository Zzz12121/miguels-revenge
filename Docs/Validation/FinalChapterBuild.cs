// Body for unity command eval. Only the verification player contains scripted input.
if(UnityEditor.EditorApplication.isPlaying || UnityEditor.EditorApplication.isCompiling || UnityEditor.BuildPipeline.isBuildingPlayer)
    throw new InvalidOperationException("Editor is busy");
const bool checks=true;
string name=checks?"ChapterQA":"Inkbound";
var directory=System.IO.Path.GetFullPath("Builds/FinalChapter/"+name);
System.IO.Directory.CreateDirectory(directory);
var report=System.IO.Path.GetFullPath("output/final-update/logs/build-"+name+".txt");
System.IO.File.WriteAllText(report,"queued "+DateTime.Now.ToString("s"));
UnityEditor.EditorApplication.delayCall+=()=>{
    try {
        var options=new UnityEditor.BuildPlayerOptions{
            target=UnityEditor.BuildTarget.StandaloneWindows64,
            locationPathName=directory+"/"+name+".exe",
            scenes=UnityEditor.EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
            extraScriptingDefines=checks?new[]{"FINAL_CHAPTER_CHECKS"}:Array.Empty<string>(),
            options=UnityEditor.BuildOptions.None
        };
        var result=UnityEditor.BuildPipeline.BuildPlayer(options);
        var s=result.summary;
        System.IO.File.WriteAllText(report,$"{s.result} {s.totalSize} bytes, {s.totalTime.TotalSeconds:F1}s, errors {s.totalErrors}, warnings {s.totalWarnings}\n"+string.Join("\n",result.steps.SelectMany(step=>step.messages).Where(m=>m.type==LogType.Error||m.type==LogType.Exception).Select(m=>m.content)));
    } catch(Exception ex){ System.IO.File.WriteAllText(report,ex.ToString());}
};
return report;
