const $ = s => document.querySelector(s);
const canvas = $('canvas'), screenBox = $('#screen');
const nickname = () => $('#name').value.trim() || '月落星河';
const flip = () => playing ? giftPlayer.stop() : giftPlayer.play();

let sampleAt=0, samples=0, cpu=0;
// The readouts follow every frame the player draws.
function showFrame(at,state,begin) {
  if(test?.gifts) updateMixed(test,at,at<state.group.start || state.idle?null:state.group);
  const now=performance.now();
  if(playing){
    if(!sampleAt) sampleAt=now;
    else {samples++;cpu+=now-begin;}
    if(now-sampleAt>=500){
      $('#fps').textContent=(1000*samples/(now-sampleAt)).toFixed(1);
      $('#cost').textContent=(cpu/samples).toFixed(2)+' ms';
      sampleAt=now;samples=cpu=0;
    }
  }
  $('#seek').value=at;
  $('output').value=at.toFixed(2)+' / '+(test?.total??duration).toFixed(2);
  if(state){
    $('#done').textContent=state.thanked+' / '+test.count;
    $('#waiting').textContent=state.waiting+' 人';
    $('#wait').textContent=state.longest.toFixed(1)+' 秒';
    $('#wait').classList.toggle('late',state.longest>30);
  }
}
function showRun(on) {
  sampleAt=samples=cpu=0;
  $('#fps').textContent=$('#cost').textContent='—';
  $('#play').textContent=on?'暂停':'播放';
}

function choose(value,count=test?.gifts ? 0 : test?.count) {
  const mode=$('[data-mode][aria-pressed=true]').dataset.mode;
  const mix=count==='mix';
  // The mixed replay and 智能感谢 hand the player their batches as Core does; the other modes arrange their plays ahead.
  if(mix || count && mode==='smart'){
    const run=mix ? mixedShow(lengths,reveals,$('#scenario').value,giftPlayer) : smartShow(count,value,giftPlayer);
    Object.assign(test,run);
  }else giftPlayer.show(value,count ? simulation(count,mode,lengths[value],reveals[value]) : null,progress);
  $('main').classList.toggle('mixing',mix);
  $('#mix').ariaPressed=String(mix);
  if(mix){
    $('#shuffle').hidden=$('#scenario').value!=='shuffle';
    setupMixed(test);
  }
  $('#small').value=count && (count<10 || count===13) ? count : '';
  $('#seek').max=test?.total??duration;
  $('#name').hidden=!!test;$('#stop').disabled=!test;
  $('#who').textContent=test ? '模拟送礼人 · '+test.count+' 人' : '送礼人';
  $('#points').textContent=scenes[tier].points.toLocaleString('en-US');
  $('#done').textContent='—';$('#waiting').textContent='0 人';
  $('#wait').textContent='0.0 秒';$('#wait').classList.remove('late');
  const rhythm=test?.interval ? '，每 '+Math.round(test.interval*1000)+' ms 到达 1 人' : '同时到达';
  const plan=test && (test.smart ? '一场演出 · '+test.groups.length+' 批' : test.groups.length+' 场');
  const rhythmHint=mode==='smart' ? '按人数排版，多批时每 2.5 秒换一批' : mode==='joint' ? '每场最多 10 人' : '每场 1 人';
  $('#hint').textContent=mix ? '混送演示 · 30 / 40 / 50 / 60 档每批最多 10 / 6 / 3 / 1 人 · 排队仅计已结算，最长等待从首笔送礼算起 · 点击上方单档可退出' : (test ? count+' 人'+rhythm+' · '+plan : '选择人数，模拟当前档位送礼')+
    ' · '+rhythmHint+' · 测试保留全部昵称，等待超过 30 秒标橙';
  document.querySelectorAll('[data-tier]').forEach(b=>b.ariaPressed=String(+b.dataset.tier===tier));
  document.querySelectorAll('[data-count]').forEach(b=>b.ariaPressed=String(+b.dataset.count===count));
  giftPlayer.paint(0);giftPlayer.play();
}

function markView(tall) {
  $('main').classList.toggle('portrait',tall);
  for(const b of document.querySelectorAll('[data-view]'))b.ariaPressed=String((b.dataset.view==='tall')===tall);
}
function setOrientation(tall) {
  markView(tall);
  giftPlayer.setPortrait(tall);
}

async function init() {
  const orientation=matchMedia('(orientation: portrait)');
  const params=new URLSearchParams(location.search);
  const tall=params.has('portrait') || orientation.matches;
  markView(tall);
  // ?thanksSingle=…&thanksJoint=…&blessing=… try other wording; the demo has no controls for it.
  giftPlayer.setWords(Object.fromEntries(params));
  giftPlayer.setBackground(screenBox.className);
  giftPlayer.rename(nickname());
  await giftPlayer.load(canvas,tall,{
    step:value=>$('#status').textContent=value ? '正在准备 '+value+' 档…' : '正在准备乐器…',
    frame:showFrame,
    run:showRun,
  });
  document.querySelectorAll('[data-mode]').forEach(b=>b.onclick=()=>{
    if(b.ariaPressed==='true')return;
    document.querySelectorAll('[data-mode]').forEach(x=>x.ariaPressed=String(x===b));
    choose(tier);
  });
  document.querySelectorAll('[data-count]').forEach(b=>b.onclick=()=>choose(tier,+b.dataset.count));
  $('#small').onchange=e=>choose(tier,+e.target.value);
  $('#stop').onclick=()=>choose(tier,0);
  document.querySelectorAll('[data-tier]').forEach(b=>b.onclick=()=>choose(+b.dataset.tier));
  $('#mix').onclick=$('#scenario').onchange=$('#shuffle').onclick=()=>choose(30,'mix');
  if(location.hash==='#mix') choose(30,'mix');
  else choose(Number(location.hash.slice(1)) in lengths ? Number(location.hash.slice(1)) : 60);
  orientation.onchange=()=>setOrientation(orientation.matches);
  for(const b of document.querySelectorAll('[data-view]'))b.onclick=()=>{
    orientation.onchange=null;
    setOrientation(b.dataset.view==='tall');
  };
  $('#status').remove();
  $('#play').onclick=canvas.onclick=flip;
  $('#replay').onclick=()=>{giftPlayer.stop();giftPlayer.paint(0);giftPlayer.play();};
  const rate=$('#frameRate');
  // A local file can still play when the browser blocks storage.
  try { if(localStorage.getItem('giftDemoFPS')==='60')rate.value='60'; } catch {}
  giftPlayer.setFps(Number(rate.value));
  rate.onchange=()=>{
    giftPlayer.setFps(Number(rate.value));
    sampleAt=samples=cpu=0;
    try { localStorage.setItem('giftDemoFPS',rate.value); } catch {}
  };
  $('#speed').onchange=()=>giftPlayer.setSpeed(Number($('#speed').value));
  $('#seek').oninput=e=>{giftPlayer.stop();giftPlayer.paint(+e.target.value);};
  $('#name').oninput=()=>{giftPlayer.rename(nickname());giftPlayer.refresh();};
  $('#sound').onclick=()=>{
    const on=$('#sound').ariaPressed!=='true';
    $('#sound').ariaPressed=String(on);$('#sound').textContent=on?'声音开':'声音关';
    giftPlayer.setSound(on);
  };
  $('#full').onclick=()=>document.fullscreenElement?document.exitFullscreen():screenBox.requestFullscreen();
  document.querySelectorAll('[data-bg]').forEach(b=>b.onclick=()=>{
    screenBox.className=b.dataset.bg;giftPlayer.setBackground(b.dataset.bg);
    document.querySelectorAll('[data-bg]').forEach(x=>x.ariaPressed=String(x===b));
    giftPlayer.refresh();
  });
  document.addEventListener('keydown',e=>{
    if(e.target.matches('input,button,select'))return;
    if(e.code==='Space'){e.preventDefault();flip();}
    if(['ArrowLeft','ArrowRight'].includes(e.code)){giftPlayer.stop();giftPlayer.paint(Math.max(0,Math.min(test?.total??duration,elapsed+(e.code==='ArrowLeft'?-1:1)/fps)));}
  });
}
init().catch(e=>{$('#status').textContent='渲染失败 · '+e.message;console.error(e);});
