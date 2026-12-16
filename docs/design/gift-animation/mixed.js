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

// One 30 gathers thirteen names, the tree cuts in, eight 40s turn a page, then one 50 is joined after its scene has begun.
function relayGifts(){
  const gifts=[];
  const send=(at,name,gift,spend)=>gifts.push({at,uid:gifts.length+1,name,gift,qty:1,spend});
  ['听风','小满','雾岛','晴川','夏茶','暮雪','小鹿','白露','洛笙','余音','星眠','清霜','栗子'].forEach(name=>send(0,name,'玫瑰',100));
  send(4.5,'月落星河','星愿',10000);
  ['初雪','晚霞','青禾','听雨','夏夜','南风','远山','潮汐'].forEach((name,i)=>send(12+i*.1,name,'月光',500));
  send(31,'云海','鲸歌',2000);
  send(33,'北岛','鲸歌',2000);
  send(35,'浅梦','鲸歌',2000);
  return gifts;
}

// Seconds a linked scene holds its names before the stardust takes over.
const extraTime={30:1.3,40:1,50:.5,60:0};

function audition(lengths,reveals,mode){
  if(mode==='original')return mixedGifts();
  if(mode==='relay')return relayGifts();
  const order=mode==='peaks'?[60,60,60,30]:mode==='pause'?[40,50,30,60]:[30,40,50,60,30];
  if(mode==='shuffle')for(let i=order.length-1;i>0;i--){
    const j=Math.floor(Math.random()*(i+1));
    [order[i],order[j]]=[order[j],order[i]];
  }
  const cost={30:100,40:500,50:2000,60:10000}, gaps=mode==='pause'?[,1.2,5]:[];
  // A round joins the run only when it has settled before the names in front of it are lit.
  let start=3, ready=3, lit, turns=0;
  return order.map((tier,i)=>{
    const last=order[i-1], gap=gaps[i];
    if(i && gap==null && tier===last && tier!==60){
      ready=lit-.5;lit+=2.5;turns++;
    }else{
      if(i){
        const tail=gap==null?extraTime[last]:turns?2:0;
        ready=gap==null?lit-.5:start+lengths[last]+turns*2.5+tail+gap;
        start=gap==null?start+lengths[last]+turns*2.5+tail:ready;
      }
      lit=start+reveals[tier]+1.23;turns=0;
    }
    return {at:ready-3,uid:i+1,name:['听风','小满','雾岛','晴川','夏茶'][i],
      gift:{30:'玫瑰',40:'月光',50:'鲸歌',60:'星愿'}[tier],qty:1,spend:cost[tier]};
  });
}

function mixedShow(lengths,reveals,mode='original'){
  const gifts=audition(lengths,reveals,mode), rounds=settle(gifts), pending=rounds.slice(), scenes=[], groups=[];
  const cap={30:10,40:6,50:3,60:1};
  // The next batch is chosen the moment the current one is lit, from the rounds settled by then.
  function pick(at){
    const ready=pending.filter(r=>r.ready<=at);
    if(!ready.length)return;
    const oldest=ready[0], highest=Math.max(...ready.map(r=>r.tier));
    const aged=at-oldest.ready>=15 && oldest.tier<highest;
    const tier=aged?oldest.tier:highest;
    const batch=ready.filter(r=>r.tier===tier).slice(0,cap[tier]);
    for(const r of batch)pending.splice(pending.indexOf(r),1);
    return {tier,batch,picked:at,reason:aged?'久候优先':ready.some(r=>r.tier<tier)?'高档优先':'按序致谢'};
  }
  let free=0, next;
  while(next || pending.length){
    const start=next?free:Math.max(free,pending[0].ready);
    next??=pick(start);
    const {tier}=next, hold=reveals[tier]+1.23;
    const scene={tier,start,hold,shown:start+hold,pages:[]};
    for(let shown=scene.shown;;shown+=2.5){
      const first=scene.pages.reduce((n,p)=>n+p.names.length,0);
      const page={tier,scene,first,shown,start:first?shown-.4:start,picked:next.picked,
        reason:first?'同档换批':next.reason,names:next.batch.map(r=>r.name)};
      for(const r of next.batch)r.shown=shown;
      scene.pages.push(page);
      groups.push(page);
      next=pick(shown);
      // The tree always plays whole. The other scenes stay and turn the page.
      if(!next || next.tier!==tier || tier===60)break;
    }
    const last=scene.pages.at(-1), people=last.first+last.names.length;
    scene.linked=!!next;
    // A lone name leaves as in the solo. Several names stay as long as the last smart page.
    const tail=next?extraTime[tier]:people===1?0:last.names.length<=6?2:1.25;
    scene.extra=last.shown-scene.shown+tail;
    scene.end=free=start+lengths[tier]+scene.extra;
    scenes.push(scene);
  }
  return {mixed:true,gifts,rounds,scenes,groups,count:rounds.length,total:free};
}

function mixedProgress(test,at){
  const {scenes,rounds}=test;
  const i=Math.max(0,scenes.findLastIndex(s=>s.start<=at));
  const scene=scenes[i], age=at-scene.start;
  const k=Math.max(0,scene.pages.findLastIndex(p=>p.start<=at));
  const group=scene.pages[k], later=scene.pages[k+1];
  const drift=Math.min(scene.extra,Math.max(0,age-scene.hold));
  const local=Math.min(scene.end-scene.start,Math.max(0,age))-drift;
  let thanked=0,waiting=0,longest=0;
  for(const r of rounds){
    if(r.first>at) continue;
    if(at>=r.shown) thanked++;
    else if(at>=r.ready) waiting++;
    longest=Math.max(longest,Math.min(at,r.shown)-r.first);
  }
  // Only a scene picked while the last one was lit gathers from its stardust. Any other opens on its own.
  const phase=scene.linked && scene.end-at<1.7 ? at-scene.end : scenes[i-1]?.linked?age:10;
  const idle=at<scene.start || at>=scene.end && i+1<scenes.length;
  return {group,local,drift,phase,idle,thanked,waiting,longest,
    turn:k?at-group.start:10,until:later?later.start-at:Infinity};
}

function setupMixed(show){
  $('#stops').replaceChildren(...show.groups.map(g=>{
    const button=document.createElement('button');
    button.innerHTML='<span>'+g.start.toFixed(1)+'s</span><b>'+g.tier+' 档 · '+g.names.length+' 人</b><span>'+g.reason+'</span>';
    button.onclick=()=>{giftPlayer.paint(g.start);giftPlayer.play();};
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
