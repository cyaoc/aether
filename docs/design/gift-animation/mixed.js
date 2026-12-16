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
      lit=start+reveals[tier]+titleTime;turns=0;
    }
    return {at:ready-3,uid:i+1,name:['听风','小满','雾岛','晴川','夏茶'][i],
      gift:{30:'玫瑰',40:'月光',50:'鲸歌',60:'星愿'}[tier],qty:1,spend:cost[tier]};
  });
}

// Plays Core for the player: hands it each batch the moment the one before is lit, and once a run has closed, opens the next
// with the rounds settled after it, on the same timeline. The player is giftPlayer, or in check.mjs the arrangement alone.
function mixedShow(lengths,reveals,mode,player){
  const gifts=audition(lengths,reveals,mode), rounds=settle(gifts), pending=rounds.slice();
  // Core's GiftTier.BatchLimit.
  const cap={30:10,40:6,50:3,60:1};
  // The next batch is chosen the moment the current one is lit, from the rounds settled by then.
  function pick(at){
    const ready=pending.filter(r=>r.ready<=at);
    if(!ready.length)return;
    const oldest=ready[0], highest=Math.max(...ready.map(r=>r.tier));
    // 15 s is Core's GiftAnimation.LongWait.
    const aged=at-oldest.ready>=15 && oldest.tier<highest;
    const tier=aged?oldest.tier:highest;
    const batch=ready.filter(r=>r.tier===tier).slice(0,cap[tier]);
    for(const r of batch)pending.splice(pending.indexOf(r),1);
    return {tier,batch,picked:at,reason:aged?'久候优先':ready.some(r=>r.tier<tier)?'高档优先':'按序致谢'};
  }
  const names=next=>next.batch.map(r=>r.name);
  let page;
  while(pending.length){
    const free=page?.scene.end??0, start=Math.max(free,pending[0].ready);
    let next=pick(start);
    page=page ? player.follow(next.tier,names(next),start-free) : player.begin(next.tier,names(next),start);
    for(;;){
      Object.assign(page,{picked:next.picked,reason:page.first?'同档换批':next.reason});
      for(const r of next.batch)r.shown=page.shown;
      next=pick(page.shown);
      if(!next)break;
      page=player.batch(next.tier,names(next));
    }
    player.last();
  }
  return {gifts,rounds,count:rounds.length};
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
