using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectLC.Battle
{
    public enum BattleRole { Tank, Buffer, Dealer }
    public sealed class BattleCharacter
    {
        public string Id { get; }
        public string Name { get; }
        public string Job { get; }
        public string Color { get; }
        public BattleRole Role { get; }
        public int Archetype { get; }
        public int Health { get; }
        public int Threat => Role == BattleRole.Tank ? 150 : 100;
        public BattlePassiveDefinition Passive { get; }
        public string RoleName=>Role==BattleRole.Tank?"탱커":Role==BattleRole.Buffer?"버퍼":"딜러";
        public BattleCharacter(string id,string name,string job,BattleRole role,int archetype,int health,string color,BattlePassive passive)
        {Id=id;Name=name;Job=job;Role=role;Archetype=archetype;Health=health;Color=color;Passive=BattlePassives.Get(passive);}
    }
    public sealed class BattleLoadout
    {
        public const int PartySize=3,MaxCopies=2;
        readonly string[] party;
        readonly Dictionary<string,List<string>> decks=new Dictionary<string,List<string>>();
        public IReadOnlyList<string> Party=>party;
        public BattleLoadout(){party=new[]{"kael","lin","sera"};}
        public List<string> DeckFor(string characterId)
        {
            if(!decks.TryGetValue(characterId,out var deck))
            {
                var character=BattleSetup.FindCharacter(characterId);
                if(character==null)throw new ArgumentException("Unknown character.",nameof(characterId));
                deck=BattleState.Cards.Where(c=>c.Archetype==character.Archetype).Take(BattleState.DeckSize).Select(c=>c.Id).ToList();decks.Add(characterId,deck);
            }
            return deck;
        }
        public bool ReplaceMember(int slot,string characterId)
        {
            if(slot<0||slot>=party.Length||BattleSetup.FindCharacter(characterId)==null)return false;
            int existing=Array.IndexOf(party,characterId);
            if(existing>=0){var swap=party[slot];party[slot]=characterId;party[existing]=swap;}else party[slot]=characterId;
            DeckFor(characterId);return true;
        }
        public bool MoveMember(int from,int to)
        {
            if(from<0||from>=party.Length||to<0||to>=party.Length)return false;
            var swap=party[from];party[from]=party[to];party[to]=swap;return true;
        }
        public bool ChangeCard(string characterId,string cardId,int delta)
        {
            var character=BattleSetup.FindCharacter(characterId);var card=BattleState.FindCard(cardId);
            if(character==null||card==null||(!card.IsCommon&&card.Archetype!=character.Archetype)||Math.Abs(delta)!=1)return false;
            var deck=DeckFor(characterId);int count=deck.Count(id=>id==card.Id);
            if(delta>0){if(deck.Count>=BattleState.DeckSize||count>=MaxCopies)return false;deck.Add(card.Id);}
            else{if(count==0)return false;deck.Remove(card.Id);}return true;
        }
        public bool Validate(out string reason)
        {
            if(party.Length!=PartySize||party.Distinct().Count()!=PartySize){reason="서로 다른 캐릭터 3명을 편성하세요.";return false;}
            foreach(var id in party)
            {
                var character=BattleSetup.FindCharacter(id);if(character==null){reason="캐릭터를 확인하세요.";return false;}
                var deck=DeckFor(id);
                if(deck.Count!=BattleState.DeckSize){reason=character.Name+"의 덱  "+deck.Count+" / "+BattleState.DeckSize;return false;}
                if(deck.GroupBy(c=>c).Any(g=>g.Count()>MaxCopies)||deck.Any(c=>BattleState.FindCard(c)==null||(!BattleState.FindCard(c).IsCommon&&BattleState.FindCard(c).Archetype!=character.Archetype)))
                {reason=character.Name+"의 카드를 확인하세요.";return false;}
            }
            reason="출전 준비 완료";return true;
        }
        public BattleLoadout Clone()
        {
            var copy=new BattleLoadout();Array.Copy(party,copy.party,party.Length);
            foreach(var item in decks)copy.decks.Add(item.Key,new List<string>(item.Value));return copy;
        }
    }
    // Preserve the existing static data across Play Mode sessions without domain reload.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class BattleSetup
    {
        public const string PreparationScene="PartySetup",BattleScene="SampleScene";
        public static readonly BattleCharacter[] Characters=
        {
            new BattleCharacter("kael","카엘","검사",BattleRole.Tank,0,42,"DAA07B",BattlePassive.Vanguard),
            new BattleCharacter("lin","린","추적자",BattleRole.Dealer,1,32,"8CC5AA",BattlePassive.Trail),
            new BattleCharacter("sera","세라","마도사",BattleRole.Buffer,2,30,"B7A4DD",BattlePassive.Resonance),
            new BattleCharacter("bram","브람","수호기사",BattleRole.Tank,0,48,"8AB4C4",BattlePassive.Retaliation),
            new BattleCharacter("noa","노아","신관",BattleRole.Buffer,2,34,"E1C682",BattlePassive.Blessing),
            new BattleCharacter("iris","이리스","사수",BattleRole.Dealer,1,30,"DB9DAE",BattlePassive.Precision)
        };
        static BattleLoadout selected;
        public static BattleLoadout Selected=>selected?.Clone()??new BattleLoadout();
        public static BattleCharacter FindCharacter(string id)=>Array.Find(Characters,c=>c.Id==id);
        public static bool Select(BattleLoadout loadout)
        {if(loadout==null||!loadout.Validate(out _))return false;selected=loadout.Clone();return true;}
    }
}

