using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;

public static class ProfDump
{
    static void Walk(HierarchyFrameDataView v,int id,int depth,int maxDepth,double minMs,StringBuilder sb)
    {
        var children=new List<int>();v.GetItemChildren(id,children);
        foreach(var c in children.OrderByDescending(c=>v.GetItemColumnDataAsDouble(c,HierarchyFrameDataView.columnTotalTime)))
        {
            double t=v.GetItemColumnDataAsDouble(c,HierarchyFrameDataView.columnTotalTime);if(t<minMs)continue;
            double self=v.GetItemColumnDataAsDouble(c,HierarchyFrameDataView.columnSelfTime);
            double gc=v.GetItemColumnDataAsDouble(c,HierarchyFrameDataView.columnGcMemory);
            int calls=(int)v.GetItemColumnDataAsDouble(c,HierarchyFrameDataView.columnCalls);
            sb.Append(new string(' ',depth*2)).Append(v.GetItemName(c)).Append($"  total={t:F2} self={self:F2} calls={calls}").Append(gc>0?$" gc={gc/1024:F1}KB":"").Append('\n');
            if(depth<maxDepth)Walk(v,c,depth+1,maxDepth,minMs,sb);
        }
    }
    // frames: "top" picks the slowest N main-thread frames; maxDepth/minMs control detail.
    public static object Run(string rawPath,int topN,int maxDepth,double minMs)
    {
        ProfilerDriver.ClearAllFrames();
        if(!ProfilerDriver.LoadProfile(rawPath,false))return "load failed";
        int first=ProfilerDriver.firstFrameIndex,last=ProfilerDriver.lastFrameIndex;
        var times=new List<(int f,float ms)>();
        for(int f=first;f<=last;f++){using(var raw=ProfilerDriver.GetRawFrameDataView(f,0)){if(raw.valid)times.Add((f,raw.frameTimeMs));}}
        var sb=new StringBuilder($"frames {first}..{last} ({times.Count})\n");
        foreach(var (f,ms) in times.OrderByDescending(x=>x.ms).Take(topN).OrderBy(x=>x.f))
        {
            sb.Append($"\n=== frame {f} (offset {f-first}) {ms:F2} ms ===\n");
            using(var v=ProfilerDriver.GetHierarchyFrameDataView(f,0,HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,HierarchyFrameDataView.columnTotalTime,false))
                Walk(v,v.GetRootItemID(),0,maxDepth,minMs,sb);
        }
        return sb.ToString();
    }
}
