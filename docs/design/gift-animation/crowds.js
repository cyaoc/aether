// For a fair comparison all modes see the same stream, including the same nicknames.
function simulation(count, mode, seconds, reveal) {
  const interval={50:.2,100:.04}[count]??0;
  const names=Array.from({length:count},(_,i)=>
    ['月落','星野','夏夜','浅梦','北岛','初雪','青空','暮色','南风','云上'][i%10]+
    ['星河','花海','微光','小鹿','晴岚','听雨','白鲸','飞鸟','晚风','流萤'][(i+Math.floor(i/10))%10]);
  const smart=mode==='smart', groups=[];
  // The opening title writes for 1.23 s. Later pages only need a short glint.
  const hold=reveal+1.23;
  for(let i=0;i<count;){
    const page=groups.length;
    const shown=hold+page*(smart?2.5:seconds);
    const start=smart && page ? shown-.4 : page*seconds;
    const cutoff=smart && page ? start : start+reveal;
    let end=i+1;
    while(mode!=='single' && end<count && end-i<10 && end*interval<=cutoff) end++;
    groups.push({first:i,names:names.slice(i,end),start,shown});
    i=end;
  }
  const last=groups.at(-1);
  const extra=smart && count>1 ? last.shown-hold+(last.names.length<=6?2:1.25) : 0;
  const total=smart ? seconds+extra : groups.length*seconds;
  return {groups,count,interval,seconds,total,smart,hold,extra};
}

function progress(test,at) {
  const {groups,seconds,count,interval,smart,hold,extra}=test;
  const index=groups.findLastIndex(g=>g.start<=at);
  const group=groups[index], shown=at>=group.shown;
  const arrived=interval ? Math.min(count,1+Math.floor(at/interval+1e-8)) : count;
  const thanked=group.first+(shown ? group.names.length : 0);
  const last=groups[shown ? index : index-1];
  const longest=Math.max(last ? last.shown-last.first*interval : 0,arrived>thanked ? at-thanked*interval : 0);
  const drift=Math.min(extra,Math.max(0,at-hold));
  const local=smart ? at-drift : at-index*seconds;
  const until=smart && groups[index+1] ? groups[index+1].start-at : Infinity;
  const turn=smart && index ? at-group.start : 10;
  return {group,local,thanked,waiting:arrived-thanked,drift,turn,until,longest};
}
