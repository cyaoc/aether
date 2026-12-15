// The same scripted arrivals are used for playback, seeking and the receipt list.
// spend is already the batch total in batteries. qty is for display only.
function mixedGifts(){
  const gifts=[];
  function send(at,uid,name,gift,price,qty=1){
    gifts.push({at,uid,name,gift,qty,spend:price*qty,tid:gifts.length+1});
  }
  ['听风','小满','雾岛','晴川','夏茶','暮雪','小鹿','白露','洛笙','余音'].forEach((name,i)=>
    send(0,i+1,name,'玫瑰',100));
  for(let i=0;i<10;i++) send(.2+i*.2,11,'栗子','星星',10);
  send(.65,12,'云海','月光',500);
  send(1.2,13,'星眠','玫瑰',100,2);
  send(1.4,14,'清霜','玫瑰',100);
  send(1.8,15,'潮汐','鲸歌',2000);
  send(2.2,16,'远山','月光',500,4);
  send(2.6,12,'云海','星舟',1500);
  send(4.25,17,'月落星河','星愿',10000);
  send(5.4,18,'南风','星星',10,50);
  ['初雪','晚霞','青禾','听雨','夏夜'].forEach((name,i)=>send(5.5+i*.1,19+i,name,'月光',500));
  return gifts.sort((a,b)=>a.at-b.at);
}

function settle(gifts){
  const seen=new Set(), current=new Map(), rounds=[];
  for(const gift of gifts){
    if(gift.tid!=null && seen.has(gift.tid))continue;
    if(gift.tid!=null)seen.add(gift.tid);
    let round=current.get(gift.uid);
    if(!round || gift.at>=round.ready){
      round={uid:gift.uid,name:gift.name,first:gift.at,spend:0};
      current.set(gift.uid,round);
      rounds.push(round);
    }
    round.ready=gift.at+3;
    round.spend+=gift.spend;
    round.tier=round.spend>=10000?60:round.spend>=2000?50:round.spend>=500?40:round.spend>=100?30:0;
    gift.running=round.spend;
    gift.tier=round.tier;
  }
  return rounds.filter(r=>r.tier).sort((a,b)=>a.ready-b.ready);
}

const extraTime={30:1.3,40:1,50:.5,60:0};

function audition(lengths,mode){
  if(mode==='original')return mixedGifts();
  const order=mode==='peaks'?[60,60,60,30]:mode==='pause'?[40,50,30,60]:[30,40,50,60,30];
  if(mode==='shuffle')for(let i=order.length-1;i>0;i--){
    const j=Math.floor(Math.random()*(i+1));
    [order[i],order[j]]=[order[j],order[i]];
  }
  const cost={30:100,40:500,50:2000,60:10000};
  let at=0;
  return order.map((tier,i)=>{
    if(mode==='pause')at+=[0,1.2,5,0][i];
    const gift={at,uid:i+1,name:['听风','小满','雾岛','晴川','夏茶'][i],
      gift:{30:'玫瑰',40:'月光',50:'鲸歌',60:'星愿'}[tier],qty:1,spend:cost[tier]};
    at+=lengths[tier]+extraTime[tier];
    return gift;
  });
}

function mixedShow(lengths,reveals,mode='original'){
  const gifts=audition(lengths,mode), rounds=settle(gifts), pending=rounds.slice(), groups=[];
  const cap={30:10,40:6,50:3,60:1};
  let start=0;
  while(pending.length){
    start=Math.max(start,pending[0].ready);
    const ready=pending.filter(r=>r.ready<=start);
    const oldest=ready[0], highest=Math.max(...ready.map(r=>r.tier));
    const aged=start-oldest.ready>=15 && oldest.tier<highest;
    const tier=aged?oldest.tier:highest;
    const batch=ready.filter(r=>r.tier===tier).slice(0,cap[tier]);
    const hold=reveals[tier]+1.23;
    const extra=extraTime[tier];
    const shown=start+hold, end=start+lengths[tier]+extra;
    for(const r of batch){
      r.shown=shown;
      pending.splice(pending.indexOf(r),1);
    }
    const reason=aged?'久候优先':ready.some(r=>r.tier<tier)?'高档优先':'按序致谢';
    groups.push({tier,start,hold,extra,shown,end,reason,names:batch.map(r=>r.name)});
    start=end;
  }
  return {mixed:true,gifts,rounds,groups,count:rounds.length,total:start};
}

function mixedProgress(test,at){
  const {groups,rounds}=test;
  const i=Math.max(0,groups.findLastIndex(g=>g.start<=at));
  const group=groups[i];
  const age=at-group.start;
  const drift=Math.min(group.extra,Math.max(0,age-group.hold));
  const local=Math.min(group.end-group.start,Math.max(0,age))-drift;
  let thanked=0,waiting=0,longest=0;
  for(const r of rounds){
    if(r.first>at) continue;
    if(at>=r.shown) thanked++;
    else if(at>=r.ready) waiting++;
    longest=Math.max(longest,Math.min(at,r.shown)-r.first);
  }
  const linked=i+1<groups.length && groups[i+1].start-group.end<.001;
  const resumed=i>0 && group.start-groups[i-1].end>.001;
  const phase=linked && group.end-at<1.7 ? at-group.end : resumed?10:age;
  const idle=at>=group.end && i+1<groups.length;
  return {group,local,drift,phase,idle,thanked,waiting,longest,until:Infinity};
}

function setupMixed(show){
  $('#stops').replaceChildren(...show.groups.map(g=>{
    const button=document.createElement('button');
    button.innerHTML='<span>'+g.start.toFixed(1)+'s</span><b>'+g.tier+' 档 · '+g.names.length+' 人</b><span>'+g.reason+'</span>';
    button.onclick=()=>{paint(g.start);run(true);};
    return button;
  }));
  $('#receipts').replaceChildren(...show.gifts.slice().reverse().map(g=>{
    const row=document.createElement('div');
    row.className='receipt';
    row.innerHTML='<span>'+g.at.toFixed(2)+'s</span><span>'+g.name+'</span><span>'+g.gift+' ×'+g.qty+'</span><strong>'+g.running+' · '+(g.tier?g.tier+' 档':'累计中')+'</strong>';
    return row;
  }));
}

function updateMixed(show,at,current){
  const count=show.gifts.filter(g=>g.at<=at).length;
  if(show.received!==count){
    show.received=count;
    const list=$('#receipts');
    for(let i=0;i<list.children.length;i++){
      const row=list.children[i];
      row.hidden=i<list.children.length-count;
    }
    list.scrollTop=0;
  }
  if(current!==show.current){
    show.current=current;
    show.groups.forEach((g,i)=>$('#stops').children[i].ariaPressed=String(current===g));
    document.querySelectorAll('[data-tier]').forEach(b=>b.ariaPressed=String(+b.dataset.tier===current?.tier));
    $('#points').textContent=scenes[tier].points.toLocaleString('en-US');
  }
}
