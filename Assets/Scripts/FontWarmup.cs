using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ProjectLC
{
    // The Korean TMP font is Dynamic with "Clear Dynamic Data On Build", so a Player starts with an empty atlas
    // and rasterizes each glyph the first frame it is shown. Entering battle added ~30 glyphs in one frame.
    // Adding the game's own characters while the first scene loads moves that work before the first frame.
    // Characters missing from this list still render: the font stays Dynamic and adds them on demand.
    // The Editor keeps glyphs in the asset between sessions, so warming there would only dirty the asset.
    static class FontWarmup
    {
        // ASCII plus every non-ASCII character in runtime string literals and scene/prefab texts.
        // FontWarmupTests fails when a new string uses a character that is not listed here.
        public const string Characters =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "·×–←→−" +
            "가감갑강같개거검게격견결경계고공과관광교군그기꾼나냥너노늑는능니다단닫답당대덱도독동됩둠뒤드득든듬딜때라람래량러레력로료르른를리릭린림" +
            "마막만매맹면명모무문물미밀반받방배버번법베벽별병보복본부불브비빛사산살삼상새생서선성세소속손수순술숲스습승시식신실아안야약양어엄업없에엘" +
            "여역연열영예올옵옷완요용우운웅원위유율은을음응의이인일입자작잔장적전절점정제조존종주준중증지직진집찌차착찼창처철체총최추축출취치카캐커큐" +
            "클큼킨태택탱터턴통투티파패퍼편폐포폭표풍플피하한할합해했행향허호혼화확환황회획효후흡";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply()
        {
            if (Application.isEditor) return;
            var fonts = new HashSet<TMP_FontAsset>();
            foreach (var text in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
                if (text.font != null && text.font.atlasPopulationMode == AtlasPopulationMode.Dynamic && fonts.Add(text.font))
                    text.font.TryAddCharacters(Characters, out _);
        }
    }
}
