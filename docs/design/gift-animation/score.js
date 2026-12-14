// Original cues. Each row holds its own chord and the notes that mark the visual beats.
const music={
  30: {chord:[57,64,69,73,76], notes:[[.09,81],[.36,85],[.69,88],[1.08,92],[1.42,81],[1.64,88],[1.89,92],[2.21,93],[2.72,88],[3.16,85],[3.54,81],[4.13,88]]},
  40: {chord:[50,57,62,69,74,78], notes:[[.15,78],[.36,83],[.84,88],[1.14,86],[1.55,76],[1.72,81],[2.01,86],[2.36,90],[2.91,78],[3.17,81],[3.44,86],[4.03,93],[4.75,88],[5.11,86]]},
  50: {chord:[38,45,50,57,61,64,66], notes:[[.15,74,.11],[.63,81,.073],[1.25,85,.057],[2.04,66,.14],[2.22,73,.07],
    [2.41,78,.081],[2.65,81,.063],[3.22,88,.038],[4.31,74,.13],[4.53,78,.10],[4.76,81,.072],
    [5.13,85,.052],[5.63,88,.043],[6.43,81,.061],[6.92,86,.032]]},
  60: {chord:[36,43,48,55,60,64,69,74], notes:[[.21,84],[.58,79],[1.05,60,.15],[1.45,67],[1.78,72],[2.11,76],[2.39,79],[2.61,83],[2.88,86],[3.34,60],[3.48,67],[3.64,72],[3.76,76],[3.89,79],[4.02,84],[4.13,88],[4.32,91],[4.87,76],[5.19,79],[5.49,86],[5.85,88],[6.36,84],[7.11,79],[7.91,84],[8.29,91]]}
};

function soundtrack(rate=44100) {
  const pcm = new Float32Array(rate*duration);
  const {sin, exp, PI} = Math;
  const frequency = note => 440 * 2 ** ((note - 69) / 12);
  function voice(start, length, wave) {
    const offset = Math.round(start * rate);
    for (let i = 0; i < length * rate && i + offset < pcm.length; i++) {
      const t = i / rate;
      pcm[offset + i] += wave(t) * Math.min(1, t * 80, (length - t) * 4);
    }
  }
  for (const [at,note,gain=note>86?.052:.094] of music[tier].notes) {
    const w = 2 * PI * frequency(note);
    voice(at, 2.7, t => gain * exp(-2.1*t) * (sin(w*t) + .32*sin(1.003*w*t) + .27*exp(-5*t)*sin(3.01*w*t)));
  }
  for (const note of music[tier].chord) {
    const hz=frequency(note);
    voice(0,duration,t=>.029*(sin(2*PI*hz*t)+sin(2*PI*(hz+.33)*t))*sin(PI*t/duration)**2);
    if(tier===60) voice(2.87,4.97,t=>.018*sin(4*PI*hz*t+.52*sin(28*t))*sin(PI*t/4.97)**2);
  }
  if(tier===50) voice(1.24, 3.9, t => .078 * sin(PI*t/3.9)**2 * sin(2*PI*(198*t+26*sin(1.26*t))+.42*sin(t*10)));
  let seed = 13, wash = 0;
  voice(0, duration, t => {
    seed = (Math.imul(seed,1664525) + 1013904223) >>> 0;
    wash = .944*wash + .056*(seed/2147483648-1);
    return wash*(.053+.26*exp(-3*(t-duration*.33)**2)+.14*exp(-2*(t-duration*.82)**2));
  });
  for (let i = 0; i < pcm.length; i++) {
    if (i > rate*.38) pcm[i] += pcm[i - Math.round(rate*.38)] * .27;
    pcm[i] *= Math.min(1,(pcm.length-i)/rate*1.8);
  }
  return pcm;
}

// Crossfade a phrase from the middle of the score, keeping its attack and ending intact.
function sustain(buffer,{hold,extra}) {
  const rate=buffer.sampleRate, pcm=buffer.getChannelData(0);
  const length=Math.round(rate*extra), start=Math.round(rate*hold);
  const track=new AudioBuffer({sampleRate:rate,length:pcm.length+length,numberOfChannels:1});
  const out=track.getChannelData(0);
  out.set(pcm.subarray(0,start));
  const phrase=Math.round(rate*2.5), fade=Math.round(rate*.38);
  for(let i=0;i<length+fade;i++){
    const phase=i%phrase;
    const mix=Math.min(1,phase/fade);
    const loop=pcm[start+Math.min(phase,fade)]*(1-mix)+pcm[start-phrase+phase]*mix;
    const end=Math.max(0,i-length);
    out[start+i]=loop+(pcm[start+end]-loop)*end/fade;
  }
  out.set(pcm.subarray(start+fade),start+length+fade);
  return track;
}
