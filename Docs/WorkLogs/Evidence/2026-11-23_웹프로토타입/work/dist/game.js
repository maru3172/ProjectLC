(function(root){
'use strict';
const heroes=[{id:'blade',name:'카엘',role:'검사',hp:42,color:'#e8a780',sigil:'sword'},{id:'ranger',name:'린',role:'추적자',hp:32,color:'#81c9ac',sigil:'bow'},{id:'mage',name:'세라',role:'마도사',hp:30,color:'#b5a1e1',sigil:'star'}];
const cards=[
{id:'slash',hero:0,name:'가르는 검',cost:1,type:'공격',target:'enemy',damage:8,text:'피해 8. 표식 대상이면 피해 +6.',combo:'표식',icon:'sword'},
{id:'break',hero:0,name:'갑옷 부수기',cost:2,type:'약화',target:'enemy',damage:6,expose:2,text:'피해 6. 취약 2 부여. 이후 받는 공격 피해 +50%.',combo:'취약',icon:'shatter'},
{id:'guard',hero:0,name:'수호의 맹세',cost:1,type:'수호',target:'ally',block:12,text:'아군 하나에게 방어도 12 부여.',icon:'shield'},
{id:'cleave',hero:0,name:'폭풍 베기',cost:3,type:'광역',target:'allEnemies',damage:10,text:'모든 적에게 피해 10. 표식 대상이면 피해 +6.',combo:'표식',icon:'sword'},
{id:'counter',hero:0,name:'반격 태세',cost:2,type:'반격',target:'self',block:10,counter:8,text:'자신 방어도 10. 이번 적 턴에 피격 시 반격 피해 8.',icon:'shield'},
{id:'mark',hero:1,name:'사냥의 표식',cost:1,type:'준비',target:'enemy',damage:3,mark:1,text:'피해 3. 표식 부여. 검사의 공격과 관통 사격을 강화.',combo:'표식',icon:'eye'},
{id:'shot',hero:1,name:'관통 사격',cost:2,type:'공격',target:'enemy',damage:11,text:'피해 11. 표식 대상이면 피해 +7.',combo:'표식',icon:'bow'},
{id:'poison',hero:1,name:'맹독 화살',cost:1,type:'지속',target:'enemy',damage:3,poison:5,text:'피해 3. 독 5 부여. 매 적 턴 시작 시 독 피해, 이후 1 감소.',icon:'leaf'},
{id:'volley',hero:1,name:'화살비',cost:2,type:'광역',target:'allEnemies',damage:6,text:'모든 적에게 피해 6.',icon:'bow'},
{id:'evade',hero:1,name:'연막 지원',cost:1,type:'수호',target:'allAllies',block:5,text:'살아 있는 모든 아군에게 방어도 5 부여.',icon:'shield'},
{id:'spark',hero:2,name:'별의 불꽃',cost:1,type:'공격',target:'enemy',damage:9,text:'피해 9. 취약 대상에게 피해가 증폭됩니다.',combo:'취약',icon:'star'},
{id:'heal',hero:2,name:'회복의 빛',cost:2,type:'회복',target:'ally',heal:14,text:'아군 하나의 체력 14 회복. 쓰러진 아군에게는 사용 불가.',icon:'sun'},
{id:'nova',hero:2,name:'성운 폭발',cost:3,type:'광역',target:'allEnemies',damage:13,text:'모든 적에게 피해 13.',combo:'취약',icon:'star'},
{id:'focus',hero:2,name:'마력 순환',cost:0,type:'자원',target:'self',energy:2,text:'행동력 2 회복. 카드 교환이나 추가 행동에 사용.',icon:'star'},
{id:'barrier',hero:2,name:'별빛 장벽',cost:2,type:'수호',target:'allAllies',block:9,text:'살아 있는 모든 아군에게 방어도 9 부여.',icon:'shield'}];
const waves=[{name:'경계의 숲',subtitle:'첫 번째 조우',enemies:[['안개 늑대',24,7,'wolf'],['숲의 파수꾼',30,8,'sentinel']]},{name:'무너진 성문',subtitle:'두 번째 조우',enemies:[['그림자 추적자',30,9,'wolf'],['성문 수호병',42,10,'sentinel'],['어둠의 사제',25,6,'wraith']]},{name:'별을 삼킨 자',subtitle:'최종 조우 · 보스',enemies:[['황혼의 군주',108,14,'boss'],['공허의 잔향',24,6,'wraith']]}];
const shuffled=(a,rng)=>{a=[...a];for(let i=a.length-1;i>0;i--){const j=Math.floor(rng()*(i+1));[a[i],a[j]]=[a[j],a[i]];}return a;};
class Game{
constructor(rng=Math.random){this.rng=rng;this.turn=1;this.wave=0;this.energy=6;this.team=heroes.map(h=>({...h,max:h.hp,block:0,counter:0}));this.log=[];this.result=null;this.phase='player';this.used=[];this.spawn();this.deal();this.say('원정 시작. 표식과 취약을 연결해 보세요.');}
say(s){this.log.unshift(s);this.log=this.log.slice(0,35);}
spawn(){this.enemies=waves[this.wave].enemies.map((e,i)=>({id:'e'+i,name:e[0],hp:e[1],max:e[1],attack:e[2],kind:e[3],mark:false,expose:0,poison:0,block:0}));this.plan();}
plan(){this.enemies.forEach((e,i)=>{e.target=(this.turn+i+this.wave)%3;while(this.team[e.target].hp<=0&&this.team.some(h=>h.hp>0))e.target=(e.target+1)%3;e.intent=e.kind==='boss'&&this.turn%3===0?'all':'attack';});}
deal(){this.hands=heroes.map((h,i)=>this.team[i].hp>0?shuffled(cards.filter(c=>c.hero===i),this.rng).slice(0,3).map(c=>c.id):[]);this.used=[];}
card(id){return cards.find(c=>c.id===id);}
available(id){const c=this.card(id);return this.phase==='player'&&!this.result&&c&&this.team[c.hero].hp>0&&this.hands[c.hero].includes(id)&&this.energy>=c.cost;}
exchangeOptions(id){const c=this.card(id);return c?cards.filter(x=>x.hero===c.hero&&!this.hands[c.hero].includes(x.id)&&!this.used.includes(x.id)):[];}
exchange(id,next){const c=this.card(id);if(!c||this.phase!=='player'||this.result||this.energy<1||!this.hands[c.hero].includes(id)||!this.exchangeOptions(id).some(x=>x.id===next))return false;this.energy--;this.hands[c.hero][this.hands[c.hero].indexOf(id)]=next;this.say(`${heroes[c.hero].name}: ${c.name} → ${this.card(next).name} (교환 1)`);return true;}
hit(e,n){const blocked=Math.min(e.block,n);e.block-=blocked;e.hp=Math.max(0,e.hp-(n-blocked));return n-blocked;}
play(id,target){if(!this.available(id))return false;const c=this.card(id);let targets=[];if(c.target==='enemy'){const e=this.enemies[target];if(!e||e.hp<=0)return false;targets=[e];}else if(c.target==='ally'){const h=this.team[target];if(!h||h.hp<=0)return false;targets=[h];}else if(c.target==='self')targets=[this.team[c.hero]];else targets=(c.target==='allEnemies'?this.enemies:this.team).filter(t=>t.hp>0);
this.energy-=c.cost;this.hands[c.hero]=this.hands[c.hero].filter(x=>x!==id);this.used.push(id);let messages=[];
for(const t of targets){if(c.damage){let n=c.damage;let chain=[];if(t.mark&&['slash','cleave','shot'].includes(id)){n+=id==='shot'?7:6;chain.push('표식 연계');}if(t.expose>0){n=Math.floor(n*1.5);chain.push('취약 연계');}this.hit(t,n);messages.push(`${t.name} ${n} 피해${chain.length?' · '+chain.join(' + '):''}`);}if(c.mark)t.mark=true;if(c.expose)t.expose+=c.expose;if(c.poison)t.poison+=c.poison;if(c.block)t.block+=c.block;if(c.counter)t.counter+=c.counter;if(c.heal){const n=Math.min(c.heal,t.max-t.hp);t.hp+=n;messages.push(`${t.name} ${n} 회복`);}if(c.block)messages.push(`${t.name} 방어 +${c.block}`);}
if(c.energy){this.energy=Math.min(9,this.energy+c.energy);messages.push(`행동력 +${c.energy}`);}this.say(`${heroes[c.hero].name} · ${c.name}: ${messages.join(' / ')}`);this.check();return true;}
check(){if(this.team.every(h=>h.hp<=0)){this.result='defeat';this.phase='done';this.say('원정 실패. 다른 카드 순서와 방어를 시도해 보세요.');}else if(this.enemies.every(e=>e.hp<=0)){this.phase='reward';if(this.wave===waves.length-1){this.result='victory';this.phase='done';this.say('황혼의 군주 격파. 원정에 성공했습니다!');}else this.say('전투 승리. 다음 전투 전 모든 아군 체력 10 회복.');}}
nextWave(){if(this.phase!=='reward')return false;this.wave++;this.turn++;this.energy=6;this.team.forEach(h=>{h.hp=Math.min(h.max,Math.max(h.hp,1)+10);h.block=0;h.counter=0;});this.phase='player';this.spawn();this.deal();this.say(`${waves[this.wave].name} 진입. 쓰러진 아군도 복귀했습니다.`);return true;}
endTurn(){if(this.phase!=='player'||this.result)return false;this.phase='enemy';for(const e of this.enemies){if(e.hp<=0)continue;if(e.poison>0){e.hp=Math.max(0,e.hp-e.poison);this.say(`${e.name}: 독 ${e.poison} 피해`);e.poison--;}}
this.check();if(this.phase!=='enemy')return true;
for(const e of this.enemies){if(e.hp<=0)continue;let targets=e.intent==='all'?this.team.filter(h=>h.hp>0):[this.team[e.target].hp>0?this.team[e.target]:this.team.find(h=>h.hp>0)];for(const h of targets){if(!h)continue;const n=e.intent==='all'?Math.ceil(e.attack*.65):e.attack;const dealt=this.hit(h,n);this.say(`${e.name} → ${h.name}: 피해 ${dealt}${n-dealt?' (방어 '+(n-dealt)+')':''}`);if(h.counter&&h.hp>0){this.hit(e,h.counter);this.say(`${h.name} 반격: ${e.name} ${h.counter} 피해`);}}e.expose=Math.max(0,e.expose-1);if(this.team.every(h=>h.hp<=0))break;}
this.check();if(this.phase!=='enemy')return true;this.team.forEach(h=>{h.block=0;h.counter=0;});this.turn++;this.energy=6;this.phase='player';this.plan();this.deal();this.say(`${this.turn}턴 · 행동력 6, 새 손패를 받았습니다.`);return true;}
}
const api={Game,cards,heroes,waves};if(typeof module!=='undefined')module.exports=api;else root.CardGame=api;
})(typeof globalThis!=='undefined'?globalThis:this);
