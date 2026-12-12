using UnityEditor;
using UnityEditor.Build;

public static class BuildProbeBackend
{
    // Builds with the given backend, then always restores the project's backend.
    public static object Run(string outDir,string backend)
    {
        var target=NamedBuildTarget.Standalone;var original=PlayerSettings.GetScriptingBackend(target);
        try
        {
            PlayerSettings.SetScriptingBackend(target,backend=="il2cpp"?ScriptingImplementation.IL2CPP:ScriptingImplementation.Mono2x);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{"Assets/Scenes/PartySetup.unity","Assets/Scenes/SampleScene.unity"},
                locationPathName=outDir+"/ProjectLC.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
            return backend+" "+report.summary.result+" errors="+report.summary.totalErrors+" size="+report.summary.totalSize+" time="+report.summary.totalTime;
        }
        finally{PlayerSettings.SetScriptingBackend(target,original);AssetDatabase.SaveAssets();}
    }
}
