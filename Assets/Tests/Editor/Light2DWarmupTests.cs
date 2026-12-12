using System;
using System.Reflection;
using NUnit.Framework;

namespace ProjectLC.Battle.Tests
{
    // Light2DWarmup calls URP internals by name; a URP update that renames them must not go unnoticed.
    public sealed class Light2DWarmupTests
    {
        [Test] public void UrpLightLookupGettersStillExist()
        {
            var warmup=Type.GetType("ProjectLC.Light2DWarmup, Assembly-CSharp",true);
            var getter=warmup.GetMethod("Getter",BindingFlags.NonPublic|BindingFlags.Static);
            foreach(var name in (string[])warmup.GetField("Getters",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null))
            {
                var method=(MethodInfo)getter.Invoke(null,new object[]{name});
                Assert.IsNotNull(method,"URP no longer has "+name+"; update Light2DWarmup.");
                Assert.AreEqual(0,method.GetParameters().Length,name);
            }
        }
    }
}
