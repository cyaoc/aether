// For a fair comparison all modes see the same stream, including the same nicknames: count names, interval seconds apart, and
// take(i,cutoff) the names from the i-th on that have arrived by the cutoff, at least one and at most 10.
function senders(count) {
  const interval={50:.2,100:.04}[count]??0;
  const names=Array.from({length:count},(_,i)=>
    ['月落','星野','夏夜','浅梦','北岛','初雪','青空','暮色','南风','云上'][i%10]+
    ['星河','花海','微光','小鹿','晴岚','听雨','白鲸','飞鸟','晚风','流萤'][(i+Math.floor(i/10))%10]);
  const take=(i,cutoff)=>{
    let end=i+1;
    while(end<count && end-i<10 && end*interval<=cutoff) end++;
    return names.slice(i,end);
  };
  return {interval,names,take};
}

// 逐个播放, 联合感谢 and 智能感谢 (mode single, joint, smart), told to the player batch by batch as Core tells a run. 智能感谢 turns a
// page of up to 10 names every 2.5 s in one scene, each with the names arrived by the time the page before starts to leave; unlike
// Core's batches, 星愿之树's pages turn too. The other two play the whole scene again for each page, one after another, of one name
// or of the names arrived by its title's reveal, and without the reading time Core leaves several names.
function crowdShow(count,tier,mode,player) {
  const {interval,names,take}=senders(count);
  const rounds=names.map((name,i)=>({name,first:i*interval,ready:i*interval}));
  let done=0;
  const thank=page=>{
    for(const round of rounds.slice(done,done+=page.names.length)) round.shown=page.shown;
    return page;
  };
  const next=cutoff=>mode==='single'?[names[done]]:take(done,cutoff);
  let page=thank(player.begin(tier,next(reveals[tier])));
  while(done<count){
    if(mode==='smart')page=thank(player.turn(next(page.shown+turnEvery-turnFor)));
    else{
      player.last(0);
      page=thank(player.follow(tier,next(page.scene.end+reveals[tier]),0));
    }
  }
  player.last(mode==='smart'?undefined:0);
  return {smart:mode==='smart',rounds,count,interval};
}
