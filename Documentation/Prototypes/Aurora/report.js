const $ = selector => document.querySelector(selector);
const tabs = ['Match Stats','Top Performers','Pitch','Luck','Ratings'];
const teams = ['Both teams','Inverness','Aurora'];
const metrics = ['Distance','Recoveries','Passes','Duels','Goals','Assists'];
const stats = [
  ['Attacking',['Total Shots / xG','12 / 2.64','9 / 1.87'],['On Target / Corners','7 / 4','5 / 3'],['Blocked / Off Target','2 / 3','1 / 3']],
  ['Passing',['Assists',3,2],['Ground (Att./Made)','48 / 39','43 / 35'],['Aerial (Att./Trg./Made)','8 / 6 / 4','9 / 6 / 5']],
  ['Game Play',['Distance Covered',358,331],['Possession','54%','46%']],
  ['Duels',['Ground Att. / Won','17 / 10','17 / 7'],['Air Att. / Won','11 / 5','11 / 6']],
  ['Discipline',['Yellow / Red Cards','2 / 0','1 / 0'],['Injuries / Subs Used','0 / 2','1 / 3']],
  ['Opta Stats',['xRecoveries / Made','8.36 / 9','9.14 / 8'],['xDribbles / Made','5.24 / 6','4.12 / 3'],['xTackles / Made','6.47 / 7','5.28 / 5']]
];
const players = ['Fraser','Vega','Ross','Silva','Grant','Luna','McKay','Reyes','Boyd','Santos','Kerr','Dias','Scott','Cruz','Murray','Ortiz','Bell','Costa','Burns','Perez','Clark','Garcia'].map((name,i)=>({
  name, side:i%2+1, rating:(9.3-i*.18).toFixed(1), jersey:[9,10,7,11,8,6,5,4,3,2,1][Math.floor(i/2)],
  values:[Math.floor(i/2)===10?5+i%2:39-i%7,Number(i>=4&&i<21),[6,5,5,4,5,5,4,4,4,4,4,4,3,3,3,3,2,2,2,1,1,0][i],i<6?2:1,[2,1,1,1][i]||0,Number(i>=2&&i<=6)]
}));
let tab=0, team=0, metric=0, page=0, penalties=false;
const main=$('main');
function buttons(labels,current,fn,colors=false){
  return labels.map((label,j)=>`<button aria-pressed="${j===current}" onclick="${fn}(${j})" style="${colors&&j?'--accent:var(--'+(j===1?'home':'away')+');border-color:var(--accent)':''}">${label}</button>`).join('');
}
function changeTab(i){
  tab=i; page=team=0;
  $('nav').innerHTML=buttons(tabs,tab,'changeTab');
  [matchStats,leaderboard,pitch,luck,leaderboard][tab]();
}
function comparison([name,a,b]){
  const x=parseFloat(a),y=parseFloat(b);
  const fraction=x+y?100*x/(x+y):0;
  return `<div class="line" title="Bars compare the first value"><b class="home">${a}</b><i style="--w:${fraction}%"></i>${name}<i style="--w:${x+y?100-fraction:0}%"></i><b class="away">${b}</b></div>`;
}
function matchStats(){
  const groups=stats.map(([name,...lines])=>'<h2>'+name+'</h2>'+lines.map(comparison).join(''));
  main.innerHTML='<div class="columns"><article>'+groups.slice(0,3).join('')+'</article><article>'+groups.slice(3).join('')+'</article></div>';
}
function setTeam(i){team=i;page=0;leaderboard()}
function setMetric(i){metric=i;page=0;leaderboard()}
function turn(delta){page+=delta;leaderboard()}
function detail(i){
  const p=players[i];
  $('#detail').textContent=p.name+' · '+p.rating+'   |   '+metrics.map((m,k)=>m+' '+p.values[k]).join(' · ');
}
function leaderboard(){
  const ratings=tab===4;
  const value=p=>ratings?p.rating:p.values[metric];
  const sorted=players.filter(p=>!team||p.side===team).sort((a,b)=>value(b)-value(a));
  const pages=Math.ceil(sorted.length/7), visible=sorted.slice(page*7,page*7+7);
  const rows=visible.map((p,j)=>{
    const tag=ratings?'button':'div';
    return `<${tag} class="rank" ${ratings?'onclick="detail('+players.indexOf(p)+')"':''}><span>${page*7+j+1}</span><b>${p.jersey} · ${p.name}</b><span class="${p.side===1?'home':'away'}">${teams[p.side]}</span><b>${value(p)}</b></${tag}>`;
  });
  main.innerHTML=`<section>${buttons(teams,team,'setTeam',true)}</section>`+
    (ratings?'':'<section>'+buttons(metrics,metric,'setMetric')+'</section>')+
    `<div class="board"><small class="rank"><span>#</span><span>PLAYER</span><span>TEAM</span><span>${ratings?'RATING':metrics[metric].toUpperCase()}</span></small>${rows.join('')}</div>
    <section><button onclick="turn(-1)" ${page?'':'disabled'}>Previous</button>${sorted.length} players · Page ${page+1}/${pages}<button onclick="turn(1)" ${page+1===pages?'disabled':''}>Next</button></section><p id="detail"></p>`;
  if(ratings)detail(players.indexOf(visible[0]));
}
function luck(){
  const categories=['Passing','Recoveries','Duels & control','Shooting','Goalkeeping','Discipline & fitness'];
  const checks=[16,12,14,10,6,6], swings=[1,-1,2,1,-1,1];
  main.innerHTML=`<div class="board"><section><b class="home">Inverness +4.69 pp · 35 won / 32 expected</b><b class="away">Aurora −4.69 pp · 29 won / 32 expected</b></section>`+
    categories.map((name,i)=>comparison([name+' ('+checks[i]+')',checks[i]/2+swings[i],checks[i]/2-swings[i]])).join('')+
    '<p>Checks won by team · 64 assessed checks from 78/90 recorded rolls</p><p>4 forced rolls excluded · 8 other rolls unassessed</p></div>';
}
function pitch(){
  const choices=[teams,['Heatmap','Recovery spots'],['All periods','First half','Second half'],['All game','Attacking','Defending'],['Position','Movement'],['All players',...players.map(p=>p.name)]];
  main.innerHTML='<section>'+choices.map((list,i)=>`<select aria-label="${['Team','View','Period','Possession','Heatmap','Player'][i]}" onchange="plot()">${list.map(v=>'<option>'+v+'</option>').join('')}</select>`).join('')+'</section><div id="field"></div>';
  plot();
}
function plot(){
  const controls=[...main.querySelectorAll('select')];
  const [side,recovery,half,phase,motion]=controls.map(c=>c.selectedIndex);
  const player=controls[5];
  for(let i=1;i<player.options.length;i++) player.options[i].hidden=!!side&&players[i-1].side!==side;
  if(player.selectedOptions[0].hidden)player.selectedIndex=0;
  controls[4].hidden=!!recovery;
  let dots='';
  players.forEach((p,i)=>{
    if((side&&p.side!==side)||(player.selectedIndex&&player.selectedIndex!==i+1))return;
    const color=p.side===1?'#60dcff':'#ff906c';
    for(let n=0;n<(recovery?p.values[1]:12);n++){
      if((half&&half!==1+(n+i)%2)||(phase&&phase!==1+(i+Math.floor(n/2))%2))continue;
      const x=50+(i*89+n*37)%530, y=30+(i*43+n*53)%280;
      dots+=`<circle cx="${p.side===1?x:720-x}" cy="${y}" r="${recovery?6:motion?15:24}" fill="${color}" opacity="${recovery?1:.19}"><title>${p.name}</title></circle>`;
    }
  });
  $('#field').innerHTML=`<svg viewBox="0 0 720 340" aria-label="Sample pitch"><rect width="720" height="340" fill="#113633"/><g stroke="#c4ffee88" fill="none"><path d="M6 6H714V334H6Z M360 6V334 M6 62H110V278H6 M714 62H610V278H714"/><circle cx="360" cy="170" r="52"/></g>${dots}</svg><p>${dots?'<span class="home">● Inverness</span>　<span class="away">● Aurora</span>':'No events for these filters'}</p>`;
}
$('#scenario').onclick=()=>{
  penalties=!penalties;
  $('#phase').textContent=penalties?'PENALTIES':'FULL TIME';
  $('#score').textContent=penalties?'3 – 3':'3 – 2';
  $('#result').textContent=penalties?'Inverness win 5–4 on pens':'Inverness win';
  $('#away').textContent='Vega 27′ · Silva 64′'+(penalties?' · Luna 88′':'');
  $('#scenario').textContent=penalties?'Regular time':'Shootout demo';
  players[5].values[4]=Number(penalties);
  players[7].values[5]=Number(penalties);
  stats[1][1][2]=penalties?3:2;
  changeTab(tab);
};
$('#replay').onclick=()=>{
  document.body.classList.add('reset');
  void document.body.offsetWidth;
  document.body.classList.remove('reset');
};
$('#menu').onclick=()=>$('dialog').showModal();
changeTab(0);
