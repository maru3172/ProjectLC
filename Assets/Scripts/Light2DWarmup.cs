using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectLC
{
    // URP's 2D renderer builds two light lookup textures on the CPU (~460k SetPixel calls, ~110 ms in a
    // Mono Player) the first time a camera renders a Light2D. Only the battle scene has lights, so that
    // cost landed on the battle entry frame. Building them on the first rendered frame (app start, or
    // Play Mode start) moves it into loading. URP keeps them in static fields, so they survive scene changes.
    // The getters are internal to URP: if a URP update renames them this does nothing (the original
    // first-use cost returns) and Light2DWarmupTests fails.
    static class Light2DWarmup
    {
        internal const string TypeName = "UnityEngine.Rendering.Universal.Light2DLookupTexture";
        internal static readonly string[] Getters = { "GetLightLookupTexture_Rendergraph", "GetFallOffLookupTexture_Rendergraph" };
        internal static MethodInfo Getter(string name) =>
            typeof(Renderer2DData).Assembly.GetType(TypeName)?.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            RenderPipelineManager.beginContextRendering -= Warm;
            RenderPipelineManager.beginContextRendering += Warm;
        }

        // First frame, after every load-time initializer (in the Editor URP releases these textures on
        // Play Mode start, so warming earlier would be thrown away).
        static void Warm(ScriptableRenderContext context, List<Camera> cameras)
        {
            RenderPipelineManager.beginContextRendering -= Warm;
            foreach (var name in Getters) Getter(name)?.Invoke(null, null);
        }
    }
}
