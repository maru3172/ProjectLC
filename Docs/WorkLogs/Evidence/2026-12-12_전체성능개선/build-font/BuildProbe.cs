using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildProbe
{
    public static object Run(string outDir)
    {
        var options=new BuildPlayerOptions{
            scenes=new[]{"Assets/Scenes/PartySetup.unity","Assets/Scenes/SampleScene.unity"},
            locationPathName=outDir+"/ProjectLC.exe",target=BuildTarget.StandaloneWindows64,
            options=BuildOptions.Development};
        var report=BuildPipeline.BuildPlayer(options);
        return report.summary.result+" errors="+report.summary.totalErrors+" size="+report.summary.totalSize+" time="+report.summary.totalTime;
    }
}
