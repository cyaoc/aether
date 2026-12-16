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

// 逐个播放 and 联合感谢: each page plays the whole scene, one after another.
function simulation(count, mode, seconds, reveal) {
  const {interval,names,take}=senders(count), groups=[];
  // The opening title writes for 1.23 s.
  const hold=reveal+1.23;
  for(let i=0;i<count;){
    const page=groups.length, start=page*seconds;
    const batch=mode==='single' ? [names[i]] : take(i,start+reveal);
    groups.push({first:i,names:batch,start,shown:hold+page*seconds});
    i+=batch.length;
  }
  return {groups,count,interval,seconds,total:groups.length*seconds};
}

function progress(test,at) {
  const {groups,seconds,count,interval}=test;
  const index=groups.findLastIndex(g=>g.start<=at);
  const group=groups[index], shown=at>=group.shown;
  const arrived=interval ? Math.min(count,1+Math.floor(at/interval+1e-8)) : count;
  const thanked=group.first+(shown ? group.names.length : 0);
  const last=groups[shown ? index : index-1];
  const longest=Math.max(last ? last.shown-last.first*interval : 0,arrived>thanked ? at-thanked*interval : 0);
  return {group,local:at-index*seconds,thanked,waiting:arrived-thanked,until:Infinity,longest};
}

// 智能感谢, told to the player batch by batch as Core tells a run: one scene turns a page of up to 10 names every 2.5 s, each
// with the names arrived by the time the page before starts to leave. Unlike Core's batches, 星愿之树's pages turn too.
function smartShow(count,tier,player) {
  const {interval,names,take}=senders(count);
  const rounds=names.map((name,i)=>({name,first:i*interval,ready:i*interval}));
  const thank=page=>{
    for(const round of rounds.slice(page.first,page.first+page.names.length)) round.shown=page.shown;
    return page;
  };
  let page=thank(player.begin(tier,take(0,reveals[tier])));
  while(page.first+page.names.length<count)
    page=thank(player.turn(take(page.first+page.names.length,page.shown+turnEvery-turnFor)));
  player.last();
  return {smart:true,rounds,count,interval};
}
