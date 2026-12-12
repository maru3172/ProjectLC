using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace ProjectLC.Battle.Tests
{
    // Keeps the Player font warm-up list in step with the text the game can show.
    public sealed class FontWarmupTests
    {
        static string Characters()=>(string)Type.GetType("ProjectLC.FontWarmup, Assembly-CSharp",true)
            .GetField("Characters",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static).GetValue(null);
        static bool Runtime(string path){var p=path.Replace('\\','/');return !p.Contains("/Editor/")&&!p.Contains("/Tests/");}

        [Test] public void WarmupCoversEveryNonAsciiCharacterInRuntimeText()
        {
            string listed=Characters();
            var used=Directory.GetFiles(Application.dataPath,"*.cs",SearchOption.AllDirectories).Where(Runtime)
                .SelectMany(f=>Regex.Matches(File.ReadAllText(f),"\"(?:[^\"\\\\\\r\\n]|\\\\.)*\"").Cast<Match>().SelectMany(m=>m.Value))
                .Concat(new[]{"*.unity","*.prefab"}.SelectMany(p=>Directory.GetFiles(Application.dataPath,p,SearchOption.AllDirectories))
                    .SelectMany(f=>Regex.Matches(File.ReadAllText(f),@"\\(?:u([0-9A-Fa-f]{4})|x([0-9A-Fa-f]{2}))").Cast<Match>()
                    .Select(m=>(char)int.Parse(m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Value,NumberStyles.HexNumber))))
                .Where(c=>c>127).Distinct().ToArray();
            var missing=used.Where(c=>listed.IndexOf(c)<0).ToArray();
            Assert.IsEmpty(missing,"Add to FontWarmup.Characters: "+new string(missing));
            Assert.IsTrue(Enumerable.Range(32,95).All(c=>listed.IndexOf((char)c)>=0),"Printable ASCII must stay in the list.");
        }
    }
}
