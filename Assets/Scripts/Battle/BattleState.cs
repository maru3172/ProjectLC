using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectLC.Battle
{
    public enum BattlePhase { Player, Enemy, Reward, Victory, Defeat }
    public enum CardTarget { Enemy, Ally, Self, AllEnemies, AllAllies }
    public enum CardChainRole { FollowUp, Starter }

    public enum BattleEffect { Slash, Arrow, Magic, Shield, Buff, Poison, Counter, Energy }
    public sealed class BattleAction
    {
        public bool EnemyActor, EnemyTarget;
        public int ActorIndex, TargetIndex, Damage, Absorbed, Shield, HealthAfter, BlockAfter, AttackDamage, BonusDamage;
        public BattleEffect Effect;
        public string Name, Status, Combo, PassiveName, PassiveText;
        public bool AppliedMark, UsedMark;
        public bool OtherBuffAfter, DebuffAfter;
        public int AppliedPower, AppliedCounter, AppliedVulnerable, AppliedPoison;
        public int ChainLength;
        public float ChainBonusPercent;
        public bool ChainStarter, CommonCard;
    }
    public sealed class BattleUnit
    {
        public string Name;
        public string Role;
        public string CharacterId,CombatRole,ColorHex;
        public int Archetype;
        public BattlePassive Passive;
        public bool PassiveUsed;
        public int Threat = 100;
        public int Health, MaxHealth, Block, Counter, Power, Attack, Target, Vulnerable, Poison;
        public bool Marked, AttacksAll;
        public bool IsAlive => Health > 0;
    }

    public sealed class BattleCard
    {
        public string Id, DefinitionId, Name, Type, Description;
        public int Archetype;
        public bool IsCommon=>Archetype<0;
        public BattleCard ForOwner(int owner,string instanceId){var card=(BattleCard)MemberwiseClone();card.Hero=owner;card.Id=instanceId;return card;}
        public int Hero, Cost, Damage, Block, Power, Energy, Vulnerable, Poison, Counter;
        public bool Mark;
        public CardChainRole ChainRole;
        public bool StartsChain => ChainRole==CardChainRole.Starter;
        public string ChainRoleLabel => StartsChain?"연계 시작":"연계 카드";
        public CardTarget Target;
    }

    // Battle rules, independent of rendering and Unity object lifetime.
    // Preserve the existing static data across Play Mode sessions without domain reload.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class BattleState
    {
        public const int DeckSize = 10;
        public const int HandSize = 3;
        public static readonly string[] HeroNames = { "카엘", "린", "세라" };
        public static readonly string[] WaveNames = { "경계의 숲", "무너진 성문", "별을 삼킨 자" };
        public static readonly BattleCard[] Cards =
        {
            Card("brace", "방어 준비", -1, 1, "수호", CardTarget.Self, "자신에게 보호막 6", block: 6),
            Card("assist", "방호 지원", -1, 1, "수호", CardTarget.Ally, "아군 하나에게 보호막 5", block: 5),
            Card("encourage", "전술 지시", -1, 1, "강화", CardTarget.Ally, "아군의 다음 공격 피해 +2", power: 2, starts: true),
            Card("concentrate", "집중", -1, 0, "자원", CardTarget.Self, "행동력 1 획득", energy: 1, starts: true),
            Card("slash", "가르는 검", 0, 1, "공격", CardTarget.Enemy, "피해 8\n표식 대상에게 추가 피해 6", damage: 8),
            Card("break", "갑옷 부수기", 0, 2, "약화", CardTarget.Enemy, "피해 6 · 취약 2\n받는 공격 피해 50% 증가", damage: 6, vulnerable: 2, starts: true),
            Card("guard", "수호의 맹세", 0, 1, "수호", CardTarget.Ally, "아군 하나에게\n방어도 12 부여", block: 12),
            Card("cleave", "폭풍 베기", 0, 3, "광역", CardTarget.AllEnemies, "모든 적에게 피해 10\n표식 대상에게 추가 피해 6", damage: 10),
            Card("counter", "반격 태세", 0, 2, "반격", CardTarget.Self, "자신 방어도 10\n피격 후 생존 시 반격 8", block: 10, counter: 8),
            Card("strike", "집중 베기", 0, 2, "공격", CardTarget.Enemy, "피해 14", damage: 14),
            Card("fortify", "철벽 수비", 0, 2, "수호", CardTarget.Self, "자신에게 방어도 20", block: 20),
            Card("thrust", "찌르기", 0, 1, "공격", CardTarget.Enemy, "피해 6", damage: 6),
            Card("recover", "호흡 가다듬기", 0, 0, "수호", CardTarget.Self, "자신에게 보호막 5", block: 5, starts: true),
            Card("rally", "전열 정비", 0, 2, "수호", CardTarget.AllAllies, "모든 아군 방어도 7", block: 7),
            Card("mark", "사냥의 표식", 1, 1, "준비", CardTarget.Enemy, "피해 3 · 표식 부여\n검과 관통 사격 강화", damage: 3, mark: true, starts: true),
            Card("shot", "관통 사격", 1, 2, "공격", CardTarget.Enemy, "피해 11\n표식 대상에게 추가 피해 7", damage: 11),
            Card("poison", "맹독 화살", 1, 1, "지속", CardTarget.Enemy, "피해 3 · 독 5\n적 턴 시작 시 지속 피해", damage: 3, poison: 5),
            Card("volley", "화살비", 1, 2, "광역", CardTarget.AllEnemies, "모든 적에게\n피해 6", damage: 6),
            Card("evade", "연막 지원", 1, 1, "수호", CardTarget.AllAllies, "모든 아군에게\n방어도 5 부여", block: 5),
            Card("snipe", "정밀 사격", 1, 3, "공격", CardTarget.Enemy, "피해 18", damage: 18),
            Card("venom", "독 안개", 1, 2, "지속", CardTarget.AllEnemies, "모든 적에게 독 3", poison: 3),
            Card("quickshot", "연속 사격", 1, 1, "공격", CardTarget.Enemy, "피해 7", damage: 7),
            Card("cover", "엄폐", 1, 1, "수호", CardTarget.Self, "자신에게 방어도 10", block: 10),
            Card("weakpoint", "약점 포착", 1, 1, "약화", CardTarget.Enemy, "피해 2 · 취약 1", damage: 2, vulnerable: 1, starts: true),
            Card("spark", "별의 축복", 2, 1, "강화", CardTarget.Ally, "아군의 다음 공격 피해 +3", power: 3, starts: true),
            Card("heal", "수호의 빛", 2, 2, "수호", CardTarget.Ally, "아군 하나에게 보호막 14", block: 14),
            Card("nova", "성운 수호", 2, 3, "수호", CardTarget.AllAllies, "모든 아군에게 보호막 13", block: 13),
            Card("focus", "마력 순환", 2, 0, "자원", CardTarget.Self, "행동력 2 획득\n최대 행동력 9", energy: 2, starts: true),
            Card("barrier", "별빛 장벽", 2, 2, "수호", CardTarget.AllAllies, "모든 아군에게 보호막 9", block: 9),
            Card("mend", "사기 진작", 2, 1, "강화", CardTarget.AllAllies, "모든 아군의 다음 공격 피해 +1", power: 1),
            Card("flare", "전의 고양", 2, 2, "강화", CardTarget.AllAllies, "모든 아군의 다음 공격 피해 +2", power: 2),
            Card("missile", "반격 부여", 2, 1, "강화", CardTarget.Ally, "아군에게 이번 턴 반격 5", counter: 5),
            Card("renewal", "용기의 물결", 2, 3, "강화", CardTarget.AllAllies, "모든 아군의 다음 공격 피해 +4", power: 4),
            Card("ward", "마력 보호막", 2, 1, "수호", CardTarget.Ally, "아군 하나에게 보호막 8", block: 8)
        };

        readonly Random random;
        // Filled once by the public constructor and never mutated afterwards, so previews share them.
        readonly Dictionary<string,BattleCard> ownedCards;
        readonly List<BattleCard>[] decks;
        // Preview copies are discarded after BattleForecast reads their actions; nobody reads their log.
        readonly bool preview;
        public BattleCard ResolveCard(string id)=>id!=null&&ownedCards.TryGetValue(id,out var card)?card:FindCard(id);
        readonly List<BattleAction> actions = new List<BattleAction>();
        public BattleAction[] DrainActions() { var result = actions.ToArray(); actions.Clear(); return result; }
        readonly HashSet<string> used = new HashSet<string>();
        public BattleUnit[] Heroes { get; }
        public BattleUnit[] Enemies { get; private set; }
        public List<string>[] Hands { get; } = { new List<string>(), new List<string>(), new List<string>() };
        public List<string> Log { get; } = new List<string>();
        public int Turn { get; private set; } = 1;
        public int Wave { get; private set; }
        public int Energy { get; private set; } = 6;
        public int ChainLength { get; private set; }
        public BattlePhase Phase { get; private set; } = BattlePhase.Player;

        public BattleState(int? seed=null,BattleLoadout loadout=null)
        {
            ownedCards=new Dictionary<string,BattleCard>();decks=new[]{new List<BattleCard>(),new List<BattleCard>(),new List<BattleCard>()};
            loadout=(loadout??new BattleLoadout()).Clone();
            if(!loadout.Validate(out var reason))throw new ArgumentException(reason,nameof(loadout));
            random=seed.HasValue?new Random(seed.Value):new Random();Heroes=new BattleUnit[3];
            for(int hero=0;hero<3;hero++)
            {
                var character=BattleSetup.FindCharacter(loadout.Party[hero]);
                Heroes[hero]=new BattleUnit{Name=character.Name,Role=character.Job,CharacterId=character.Id,CombatRole=character.RoleName,ColorHex=character.Color,Archetype=character.Archetype,Passive=character.Passive.Id,Health=character.Health,MaxHealth=character.Health,Threat=character.Threat};
                var copies=new Dictionary<string,int>();
                foreach(var id in loadout.DeckFor(character.Id))
                {
                    int copy=copies.TryGetValue(id,out int count)?count:0;copies[id]=copy+1;
                    var definition=FindCard(id);string key=hero==definition.Archetype&&copy==0?id:hero+":"+id+":"+copy;
                    var card=definition.ForOwner(hero,key);ownedCards.Add(key,card);decks[hero].Add(card);
                }
            }
            Spawn();Deal();Say("경계의 숲에 진입했습니다.");
        }
        // Replay previews on an isolated copy so costs, defeat and target validity use the real rules.
        BattleState(BattleState source)
        {
            random = new Random(0); preview = true;
            Heroes = source.Heroes.Select(CloneUnit).ToArray();
            Enemies = source.Enemies.Select(CloneUnit).ToArray();
            Turn = source.Turn; Wave = source.Wave; Energy = source.Energy; Phase = source.Phase; ChainLength=source.ChainLength;
            ownedCards = source.ownedCards; decks = source.decks;
            for (int i = 0; i < Heroes.Length; i++) Hands[i].AddRange(source.Hands[i]);
            used.UnionWith(source.used);
        }
        static BattleUnit CloneUnit(BattleUnit unit) => new BattleUnit {
            Name=unit.Name, Role=unit.Role, CharacterId=unit.CharacterId, CombatRole=unit.CombatRole, ColorHex=unit.ColorHex,
            Archetype=unit.Archetype, Health=unit.Health, MaxHealth=unit.MaxHealth, Block=unit.Block, Counter=unit.Counter,
            Power=unit.Power, Attack=unit.Attack, Target=unit.Target, Vulnerable=unit.Vulnerable, Poison=unit.Poison,
            Marked=unit.Marked, AttacksAll=unit.AttacksAll, Passive=unit.Passive, PassiveUsed=unit.PassiveUsed, Threat=unit.Threat
        };
        internal BattleState CopyForPreview() => new BattleState(this);
        public static bool UsesMark(BattleCard card) => card.DefinitionId == "slash" || card.DefinitionId == "cleave" || card.DefinitionId == "shot";
        static BattleCard Card(string id, string name, int hero, int cost, string type, CardTarget target, string text,
            int damage = 0, int block = 0, int power = 0, int energy = 0, int vulnerable = 0, int poison = 0, int counter = 0, bool mark = false, bool starts = false)
            => new BattleCard { Id = id, DefinitionId = id, Archetype = hero, Name = name, Hero = hero, Cost = cost, Type = type, Target = target, Description = text,
                Damage = damage, Block = block, Power = power, Energy = energy, Vulnerable = vulnerable, Poison = poison, Counter = counter, Mark = mark, ChainRole=starts?CardChainRole.Starter:CardChainRole.FollowUp };
        public static BattleCard FindCard(string id)
        {
            if(id==null)return null;int colon=id.IndexOf((char)58);
            if(colon>=0){int end=id.IndexOf((char)58,colon+1);if(end<0)return null;id=id.Substring(colon+1,end-colon-1);}
            return Array.Find(Cards,c=>c.Id==id);
        }
        static BattleUnit Enemy(string name, int hp, int attack, string role) => new BattleUnit { Name = name, Health = hp, MaxHealth = hp, Attack = attack, Role = role };

        public static BattleUnit[] CreateEncounterEnemies(int round)
        {
            if(round<0||round>=WaveNames.Length)throw new ArgumentOutOfRangeException(nameof(round));
            return round==0?new[]{Enemy("안개 늑대",24,7,"wolf"),Enemy("숲의 파수꾼",30,8,"sentinel")}
                :round==1?new[]{Enemy("그림자 추적자",30,9,"wolf"),Enemy("성문 수호병",42,10,"sentinel"),Enemy("어둠의 사제",25,6,"wraith")}
                :new[]{Enemy("황혼의 군주",108,14,"boss"),Enemy("공허의 잔향",24,6,"wraith")};
        }
        void Spawn(){Enemies=CreateEncounterEnemies(Wave);Plan();}
        void Plan()
        {
            for (int i = 0; i < Enemies.Length; i++)
            {
                var e = Enemies[i]; e.Target = ChooseEnemyTarget();
                e.AttacksAll = e.Role == "boss" && Turn % 3 == 0;
            }
        }
        int ChooseEnemyTarget()
        {
            // Keep every living hero eligible, weighted by their current threat.
            double total = 0;
            foreach (var hero in Heroes) if (hero.IsAlive) total += Math.Max(1, hero.Threat);
            if (total == 0) return -1;
            double roll = random.NextDouble() * total;
            int last = -1;
            for (int i = 0; i < Heroes.Length; i++)
            {
                if (!Heroes[i].IsAlive) continue;
                last = i; roll -= Math.Max(1, Heroes[i].Threat);
                if (roll < 0) return i;
            }
            return last;
        }
        void Deal()
        {
            used.Clear();
            for (int hero = 0; hero < 3; hero++)
            {
                Hands[hero].Clear(); Heroes[hero].PassiveUsed=false;
                if (!Heroes[hero].IsAlive) continue;
                var pool = decks[hero].Select(c => c.Id).ToArray();
                for (int i = pool.Length - 1; i > 0; i--) { int j = random.Next(i + 1); var swap = pool[i]; pool[i] = pool[j]; pool[j] = swap; }
                Hands[hero].AddRange(pool.Take(HandSize));
            }
        }
        public bool CanPlay(string id)
        {
            var c = ResolveCard(id);
            return c != null && c.Hero>=0 && c.Hero<Heroes.Length && Phase == BattlePhase.Player && Heroes[c.Hero].IsAlive && Hands[c.Hero].Contains(id) && Energy >= c.Cost;
        }
        public BattleCard[] ExchangeOptions(string id)
        {
            var c = ResolveCard(id);
            return c == null || c.Hero<0 || c.Hero>=Heroes.Length ? Array.Empty<BattleCard>() : decks[c.Hero].Where(x => !Hands[c.Hero].Contains(x.Id) && !used.Contains(x.Id)).ToArray();
        }
        public bool Exchange(string id, string replacement)
        {
            var c = ResolveCard(id);
            if (c == null || c.Hero<0 || c.Hero>=Heroes.Length || Phase != BattlePhase.Player || Energy < 1 || !Heroes[c.Hero].IsAlive || !Hands[c.Hero].Contains(id)
                || !ExchangeOptions(id).Any(x => x.Id == replacement)) return false;
            Energy--; Hands[c.Hero][Hands[c.Hero].IndexOf(id)] = replacement;
            Say($"{Heroes[c.Hero].Name} · {c.Name} → {ResolveCard(replacement).Name}"); return true;
        }
        public bool Play(string id, int target = 0)
        {
            if (!CanPlay(id)) return false;
            var c = ResolveCard(id);
            BattleUnit[] targets;
            if (c.Target == CardTarget.Enemy || c.Target == CardTarget.Ally)
            {
                var units = c.Target == CardTarget.Enemy ? Enemies : Heroes;
                if (target < 0 || target >= units.Length || !units[target].IsAlive) return false;
                targets = new[] { units[target] };
            }
            else if (c.Target == CardTarget.Self) targets = new[] { Heroes[c.Hero] };
            else targets = (c.Target == CardTarget.AllEnemies ? Enemies : Heroes).Where(u => u.IsAlive).ToArray();
            if(targets.Length==0)return false;
            int chainLength=BattleChain.NextLength(ChainLength,c);ChainLength=chainLength;
            actions.Clear();
            Energy -= c.Cost; Hands[c.Hero].Remove(id); used.Add(id);
            var actor=Heroes[c.Hero]; var passive=BattlePassives.Get(actor.Passive);
            bool vanguardTriggered=false;
            foreach (var t in targets)
            {
                int healthBefore=t.Health,blockBefore=t.Block;
                int attackDamage=0,bonusDamage=0,block=BattleChain.Scale(c.Block,chainLength,c),power=BattleChain.Scale(c.Power,chainLength,c),counter=BattleChain.Scale(c.Counter,chainLength,c);
                int poison=BattleChain.Scale(c.Poison,chainLength,c);
                bool usedMark=false,appliedMark=c.Mark;
                string passiveName=null,passiveText=null;
                var combo=new List<string>();
                if(chainLength>1&&BattleChain.Strengthens(c))combo.Add(chainLength+"연계");
                if(c.Damage>0)
                {
                    bool prepared=t.Marked||t.Vulnerable>0;
                    int damage=BattleChain.Scale(c.Damage,chainLength,c)+actor.Power;
                    if(actor.Power>0)combo.Add("강화");
                    if(t.Marked&&UsesMark(c)){damage+=c.DefinitionId=="shot"?7:6;combo.Add("표식");usedMark=true;}
                    if(actor.Passive==BattlePassive.Precision&&t.Marked)
                    {
                        damage+=passive.Amount;usedMark=true;
                        if(!combo.Contains("표식"))combo.Add("표식");
                        combo.Add(passive.Name);passiveName=passive.Name;passiveText="표식 피해 +"+passive.Amount;
                    }
                    if(t.Vulnerable>0){damage=damage*3/2;combo.Add("취약");}
                    attackDamage=damage;bonusDamage=damage-c.Damage;Hit(t,damage);
                    if(actor.Passive==BattlePassive.Vanguard&&prepared)vanguardTriggered=true;
                }
                t.Marked|=c.Mark;t.Vulnerable+=c.Vulnerable;t.Poison+=poison;
                if(actor.Passive==BattlePassive.Trail&&!actor.PassiveUsed&&c.Damage>0&&c.Target==CardTarget.Enemy&&t.IsAlive&&!t.Marked)
                {
                    t.Marked=true;appliedMark=true;actor.PassiveUsed=true;
                    passiveName=passive.Name;passiveText="표식 부여 · 이번 턴 사용 완료";
                }
                if(actor.Passive==BattlePassive.Resonance&&power>0)
                {block+=passive.Amount;passiveName=passive.Name;passiveText="보호막 +"+passive.Amount;}
                if(actor.Passive==BattlePassive.Blessing&&power>0)
                {power+=passive.Amount;passiveName=passive.Name;passiveText="강화량 +"+passive.Amount;}
                if(actor.Passive==BattlePassive.Retaliation&&block>0)
                {counter+=passive.Amount;passiveName=passive.Name;passiveText="반격 +"+passive.Amount;}
                t.Block+=block;t.Counter+=counter;t.Power+=power;
                bool enemyTarget=c.Target==CardTarget.Enemy||c.Target==CardTarget.AllEnemies;
                AddAction(new BattleAction {
                    ActorIndex=c.Hero,TargetIndex=Array.IndexOf(enemyTarget?Enemies:Heroes,t),EnemyTarget=enemyTarget,
                    Damage=Math.Max(0,healthBefore-t.Health),Absorbed=Math.Max(0,blockBefore-t.Block+block),
                    Shield=block,HealthAfter=t.Health,BlockAfter=t.Block,AttackDamage=attackDamage,BonusDamage=bonusDamage,
                    Combo=string.Join(" + ",combo),AppliedMark=appliedMark,UsedMark=usedMark,AppliedPower=power,AppliedCounter=counter,
                    AppliedVulnerable=c.Vulnerable,AppliedPoison=poison,
                    ChainLength=chainLength,ChainBonusPercent=BattleChain.Strengthens(c)?BattleChain.BonusPercent(chainLength,c):0,ChainStarter=c.StartsChain,CommonCard=c.IsCommon,
                    PassiveName=passiveName,PassiveText=passiveText,
                    Effect=c.Block>0?BattleEffect.Shield:power>0||counter>0?BattleEffect.Buff:c.Energy>0?BattleEffect.Energy
                        :(c.IsCommon?actor.Archetype:c.Archetype)==0?BattleEffect.Slash:(c.IsCommon?actor.Archetype:c.Archetype)==1?BattleEffect.Arrow:BattleEffect.Magic,
                    Name=c.Name,Status=power>0?"공격 강화 +"+power:counter>0?"반격 "+counter:appliedMark?"표식":c.Vulnerable>0?"취약 "+c.Vulnerable:poison>0?"독 "+poison:c.Energy>0?"행동력 +"+c.Energy:null
                },t);
            }
            // Post-hit protection belongs to its own effect, and is unnecessary once combat ends.
            if(vanguardTriggered&&Enemies.Any(e=>e.IsAlive))
            {
                actor.Block+=passive.Amount;
                AddAction(new BattleAction{ActorIndex=c.Hero,TargetIndex=c.Hero,Shield=passive.Amount,
                    HealthAfter=actor.Health,BlockAfter=actor.Block,Effect=BattleEffect.Shield,ChainLength=chainLength,ChainStarter=c.StartsChain,CommonCard=c.IsCommon,
                    Name=passive.Name,PassiveName=passive.Name,PassiveText="자신 보호막 +"+passive.Amount},actor);
            }
            foreach(var name in actions.Where(a=>a.PassiveName!=null).Select(a=>a.PassiveName).Distinct())Say(actor.Name+" · 패시브 · "+name);
            if(c.Damage>0)Heroes[c.Hero].Power=0;
            Energy = Math.Min(9, Energy + c.Energy);
            Say($"{Heroes[c.Hero].Name} · {c.Name}"); Check(); return true;
        }
        void AddAction(BattleAction action, BattleUnit target)
        {
            action.OtherBuffAfter = target.IsAlive && (target.Power > 0 || target.Counter > 0);
            action.DebuffAfter = target.IsAlive && (target.Marked || target.Vulnerable > 0 || target.Poison > 0);
            actions.Add(action);
        }
        static void Hit(BattleUnit unit, int damage)
        {
            int absorbed = Math.Min(unit.Block, damage); unit.Block -= absorbed;
            unit.Health = Math.Max(0, unit.Health - damage + absorbed);
        }
        void Check()
        {
            if (Heroes.All(h => !h.IsAlive)) Phase = BattlePhase.Defeat;
            else if (Enemies.All(e => !e.IsAlive)) Phase = Wave == 2 ? BattlePhase.Victory : BattlePhase.Reward;
        }
        public bool EndTurn()
        {
            if (Phase != BattlePhase.Player) return false;
            actions.Clear(); Phase = BattlePhase.Enemy; ChainLength=0;
            foreach (var e in Enemies.Where(e => e.IsAlive && e.Poison > 0))
            {
                int before = e.Health; e.Health = Math.Max(0, e.Health - e.Poison); e.Poison--;
                AddAction(new BattleAction { ActorIndex = -1, EnemyTarget = true, TargetIndex = Array.IndexOf(Enemies,e),
                    Damage = before - e.Health, HealthAfter = e.Health, BlockAfter = e.Block, Effect = BattleEffect.Poison, Name = "독" },e);
            }
            Check(); if (Phase != BattlePhase.Enemy) return true;
            foreach (var e in Enemies.Where(e => e.IsAlive))
            {
                // Honor the announced intent unless its target has fallen earlier this turn.
                if (!e.AttacksAll && (e.Target < 0 || e.Target >= Heroes.Length || !Heroes[e.Target].IsAlive))
                    e.Target = ChooseEnemyTarget();
                var targets = e.AttacksAll ? Heroes.Where(h => h.IsAlive).ToArray()
                    : e.Target >= 0 ? new[] { Heroes[e.Target] } : Array.Empty<BattleUnit>();
                foreach (var h in targets)
                {
                    if (h == null) continue;
                    int damage = e.AttacksAll ? (int)Math.Ceiling(e.Attack * .65) : e.Attack;
                    int before = h.Health, blockBefore = h.Block;
                    Hit(h, damage); Say($"{e.Name} → {h.Name} · 피해 {before - h.Health}");
                    AddAction(new BattleAction { EnemyActor = true, ActorIndex = Array.IndexOf(Enemies,e), TargetIndex = Array.IndexOf(Heroes,h),
                        Damage = before - h.Health, Absorbed = blockBefore - h.Block, HealthAfter = h.Health, BlockAfter = h.Block,
                        Effect = e.Role == "wraith" ? BattleEffect.Magic : BattleEffect.Slash, Name = e.AttacksAll ? "전체 공격" : "공격" },h);
                    if (h.Counter > 0 && h.IsAlive)
                    {
                        int enemyBefore = e.Health, enemyBlockBefore = e.Block; Hit(e, h.Counter);
                        AddAction(new BattleAction { ActorIndex = Array.IndexOf(Heroes,h), EnemyTarget = true, TargetIndex = Array.IndexOf(Enemies,e),
                            Damage = enemyBefore - e.Health, Absorbed = enemyBlockBefore - e.Block, HealthAfter = e.Health, BlockAfter = e.Block, Effect = BattleEffect.Counter, Name = "반격" },e);
                    }
                    if(Enemies.All(enemy=>!enemy.IsAlive))break;
                }
                e.Vulnerable = Math.Max(0, e.Vulnerable - 1);
                if (Heroes.All(h => !h.IsAlive)) break;
            }
            Check(); if (Phase != BattlePhase.Enemy) return true;
            foreach (var h in Heroes) { h.Block = 0; h.Counter = 0; }
            Turn++; Energy = 6; Phase = BattlePhase.Player; Plan(); Deal(); return true;
        }
        public bool NextWave(int unusedCardCost = 0)
        {
            if (Phase != BattlePhase.Reward) return false;
            actions.Clear(); Wave++; Turn++; ChainLength=0; Energy = 6 + Math.Min(3, Math.Max(0, unusedCardCost));
            foreach (var h in Heroes) { h.Block = 0; h.Counter = 0; h.Power = 0; }
            Phase = BattlePhase.Player; Spawn(); Deal(); Say(WaveNames[Wave] + "에 진입했습니다."); return true;
        }
        void Say(string message) { if (preview) return; Log.Insert(0, message); if (Log.Count > 35) Log.RemoveAt(35); }
    }
}









