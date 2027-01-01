'use strict';
const $ = selector => document.querySelector(selector);
const all = selector => [...document.querySelectorAll(selector)];
const onClick = (selector, fn) => all(selector).forEach(el => el.addEventListener('click', event => fn(el,event)));
const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
const shots = [
  ['active','Downloads dashboard','Follow transfer speeds, check available storage and select a file to see which parts have arrived.'],
  ['add','Add a download','Paste a direct URL, check whether it supports resume and choose a destination.'],
  ['details','Transfer details','Watch a single file’s transfer speed and inspect the progress of its individual connections.'],
  ['batch','Numbered batches','Preview the endpoints of a sequence before sending a group of links to your queue.'],
  ['queues','Weekly schedules','Set days, local start and end times, and a speed limit for each queue. Leave Relay running for schedules.'],
  ['cards','Card view','Switch from the table to a grid of downloads with individual progress bars.'],
  ['dark','Dark mode','Choose a light or dark theme, or let Relay match your desktop.'],
  ['settings15','Download statistics','Compare completed downloads across days and see which sites and categories use the most data.'],
  ['archive','Archive','Find an older download and bring it back into your library.'],
  ['settings9','Category folders','Automatically sort new downloads by file extension.'],
  ['settings3','Speed limits','Set a global cap or override it during a daily time window.'],
  ['settings1','Appearance','Choose an accent and adjust how much information each row shows.'],
  ['help','Offline guide','Press F1 in Relay to open the searchable illustrated guide.']
];
const closeMenu = () => {
  $('#nav').classList.remove('open');
  $('.mobile').setAttribute('aria-expanded', 'false');
};
onClick('.mobile', el => el.setAttribute('aria-expanded', String($('#nav').classList.toggle('open'))));
document.addEventListener('click',event => {if (!event.target.closest('.mobile')) closeMenu()});
function show(dialog) {
  if (!dialog.open) {
    const old = $('dialog[open]');
    if (old) old.close();
    dialog.showModal();
    dialog.scrollTop = 0;
  }
}
function chooseArch(arch) {
  all('[data-arch-build]').forEach(group => group.hidden = group.dataset.archBuild !== arch);
  all('[data-arch]').forEach(button => button.setAttribute('aria-pressed', String(button.dataset.arch === arch)));
  $('.status').textContent = '';
}
onClick('[data-arch]', el => chooseArch(el.dataset.arch));
function chooseChannel(channel, arch = 'x64') {
  chooseArch(arch);
  all('[data-build]').forEach(group => group.hidden = group.dataset.build !== channel);
  all('[data-channel]').forEach(button => button.setAttribute('aria-pressed', String(button.dataset.channel === channel)));
  $('.status').textContent = '';
}
onClick('[data-channel]', el => chooseChannel(el.dataset.channel));
onClick('[data-open]', (el,event) => {
  event.preventDefault();
  if (el.dataset.open === 'downloads') chooseChannel(el.dataset.version || 'stable', el.dataset.platform);
  show(document.getElementById(el.dataset.open));
  if (el.dataset.platform) $('[data-arch][aria-pressed="true"]').focus();
});
function openDownloadLink() {
  if (location.hash === '#experimental') {
    openReleaseArchive('9.0.0-dev.7');
  }
  if (location.hash === '#arm64') {
    chooseChannel('stable', 'arm64');
    show($('#downloads'));
  }
  if (location.hash === '#arm64-preview') {
    chooseChannel('arm64');
    show($('#downloads'));
  }
  if (['#stable', '#stable-x86', '#stable-x64'].includes(location.hash)) {
    chooseChannel('stable', location.hash === '#stable-x86' ? 'x86' : 'x64');
    show($('#downloads'));
  }
  if (['#beta', '#beta-x86', '#beta-x64'].includes(location.hash)) {
    openReleaseArchive('8.2.0-beta.1');
  }
  if (location.hash === '#development') openReleaseArchive('9.3.0-rc.1');
  if (location.hash === '#archive-arm64') openReleaseArchive('9.2.1-arm64.1');
}
window.addEventListener('hashchange',openDownloadLink);
onClick('[data-close]', el => el.closest('dialog').close());
all('dialog').forEach(el => el.addEventListener('click', e => {
  if(e.target !== el) return;
  const r = el.getBoundingClientRect();
  if(e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom) el.close();
}));
onClick('.copy', async el => {
  const code = el.previousElementSibling;
  try {
    await navigator.clipboard.writeText(code.textContent);
    $('.status').textContent = 'Checksum copied.';
    el.querySelector('use').setAttribute('href','#i-check');
    setTimeout(() => { el.querySelector('use').setAttribute('href','#i-copy'); $('.status').textContent=''; },2200);
  } catch {
    const range = document.createRange();
    range.selectNodeContents(code);
    const selection = window.getSelection();
    selection.removeAllRanges();
    selection.addRange(range);
    $('.status').textContent = 'Checksum selected. Use your device’s Copy command.';
  }
});
function setTheme(dark) {
  document.documentElement.dataset.theme = dark ? 'dark' : 'light';
  $('.theme use').setAttribute('href', dark ? '#i-sun' : '#i-moon');
  $('.theme').setAttribute('aria-label',dark ? 'Switch to light theme' : 'Switch to dark theme');
}
try { if (localStorage.getItem('relay-theme') === 'light') setTheme(false) } catch {}
onClick('.theme', () => {
  setTheme(document.documentElement.dataset.theme!=='dark');
  try { localStorage.setItem('relay-theme',document.documentElement.dataset.theme) } catch {}
});
document.addEventListener('keydown',e=>{if(e.key==='Escape')closeMenu()});
const stage = $('#frame');
const root = document.documentElement;
const motionAllowed = () => !reducedMotion.matches;

function whenNear(element, start) {
  if (!('IntersectionObserver' in window)) { start(); return; }
  const observer = new IntersectionObserver(([entry]) => {
    if (!entry.isIntersecting) return;
    observer.disconnect();
    start();
  }, {rootMargin:'120px'});
  observer.observe(element);
}

function loadScript(source) {
  return new Promise((resolve,reject)=>{
    const script=document.createElement('script');
    script.src=source;
    script.onload=resolve;
    script.onerror=()=>{script.remove();reject(new Error(source));};
    document.head.append(script);
  });
}

// Advance only while the scene is visible. Tapping the surface or pressing
// Space freezes its clock without overlaying controls on the artwork.
function scene(element, draw, interval=33, onState=()=>{}, initiallyHeld=false) {
  let time=0, previous=0, frame, visible=false, held=initiallyHeld;
  function step(now) {
    if(now-previous>=interval){
      const dt=Math.min(interval+80,now-previous);
      previous=now;
      time+=dt;
      draw(time,dt);
    }
    frame=requestAnimationFrame(step);
  }
  function sync() {
    cancelAnimationFrame(frame);
    const running=visible && !document.hidden && !$('dialog[open]') && !held && motionAllowed();
    element.dataset.running=String(running);
    onState(running,held);
    if(!running)return;
    previous=performance.now();
    frame=requestAnimationFrame(step);
  }
  function toggle() {
    if(!motionAllowed())return;
    held=!held;
    sync();
  }
  element.tabIndex=0;
  element.setAttribute('role','group');
  element.setAttribute('aria-description','Tap or press Space to pause or resume animation.');
  element.addEventListener('click',e=>{
    if(!e.target.closest('button, input, a, label, fieldset') && !getSelection()?.toString()) toggle();
  });
  element.addEventListener('keydown',e=>{
    if(e.target===element && (e.key===' ' || e.key==='Enter')){
      e.preventDefault();
      if(!e.repeat)toggle();
    }
  });
  if ('IntersectionObserver' in window) {
    new IntersectionObserver(([entry])=>{
      visible=entry.isIntersecting && entry.intersectionRatio>=.1;
      sync();
    },{threshold:[0,.1]}).observe(element);
  } else visible=true;
  new MutationObserver(sync).observe(document.body,{subtree:true,attributes:true,attributeFilter:['open']});
  document.addEventListener('visibilitychange',sync);
  reducedMotion.addEventListener('change',sync);
  sync();
}

function setupHeadline() {
  const lines=['under control.','on schedule.','in parallel.','sorted.'];
  const slot=$('.words');
  let current=0;
  return ms=>{
    const next=Math.floor(ms/3600)%lines.length;
    if(next===current)return;
    current=next;
    const old=slot.firstElementChild;
    const word=document.createElement('em');
    word.textContent=lines[next];
    slot.prepend(word);
    const timing={duration:560,easing:'cubic-bezier(.22,.75,.18,1)'};
    old.animate([{opacity:1},{opacity:0,transform:'translateY(-62%)',filter:'blur(5px)'}],timing).onfinish=()=>old.remove();
    word.animate([{opacity:0,transform:'translateY(68%)',filter:'blur(5px)'},{opacity:1,transform:'none',filter:'blur(0)'}],timing);
  };
}

function setupPreview() {
  const title=$('#screen-title');
  const track=$('.reel-track');
  const bars=shots.map(()=>track.appendChild(document.createElement('i')));
  let index=0, elapsed=0, request=0, loading=false, ahead;
  const duration=5400;
  function sequence(){
    const first=root.dataset.theme==='dark'?6:0;
    return [shots[first],...shots.filter((_,i)=>i!==first)];
  }
  function imageFor(key) {
    const img=new Image();
    img.src='assets/'+(key==='active' && innerWidth<650?'narrow':key)+'.png';
    return img;
  }
  async function showScreen() {
    loading=true;
    const id=++request;
    const list=sequence();
    const [key,name,description]=list[index];
    const old=stage.querySelector('img');
    const source='assets/'+(key==='active' && innerWidth<650?'narrow':key)+'.png';
    const same=old.getAttribute('src')===source;
    const img=same?old:ahead?.key===key ? ahead.img : imageFor(key);
    ahead=null;
    img.alt=name+' in Relay';
    try {
      if(!same)await img.decode();
    } catch {
      // Leave the last good frame visible and retry this slot next cycle.
      if(id===request) loading=false;
      return;
    }
    if(id!==request)return;
    loading=false;
    if(!same){
      stage.replaceChildren(img);
      if(motionAllowed())img.animate(
        [{opacity:0,transform:'scale(.972) translateY(10px)'},{opacity:1,transform:'none'}],
        {duration:530,easing:'cubic-bezier(.16,1,.3,1)'});
    }
    title.textContent=name;
    $('#caption-text').textContent=description;
    $('#screen-number').textContent=String(index+1).padStart(2,'0')+' / '+shots.length;
    bars.forEach((bar,i)=>bar.style.setProperty('--fill',i<index?1:0));
  }
  function move(n) {
    index=(n+shots.length)%shots.length;
    elapsed=0;
    showScreen();
  }
  stage.addEventListener('keydown',e=>{
    if(e.key==='ArrowRight'||e.key==='ArrowLeft'){
      e.preventDefault();
      move(index+(e.key==='ArrowRight'?1:-1));
    }
  });
  onClick('#prev-screen',()=>move(index-1));
  onClick('#next-screen',()=>move(index+1));
  $('.theme').addEventListener('click',()=>move(0));
  showScreen();
  scene(stage,(_,dt)=>{
    if(loading)return;
    if(!ahead){
      const key=sequence()[(index+1)%shots.length][0];
      ahead={key,img:imageFor(key)};
    }
    elapsed+=dt;
    if(elapsed>=duration)move(index+1);
    bars[index].style.setProperty('--fill',elapsed/duration);
  },50);
}

function setupSorting(){
  const paths=all('.paths path');
  const bins=all('.destination');
  const files=all('.sheet');
  const lengths=paths.map(path=>path.getTotalLength());
  function render(ms) {
    paths.forEach((path,i)=>{
      const phase=(ms/5800+i*.25)%1;
      const distance=Math.min(1,phase/.58);
      const pos=path.getPointAtLength(lengths[i]*distance);
      const file=files[i];
      file.style.left=pos.x/8+'%';
      file.style.top=pos.y/1.8+'%';
      const land=Math.max(0,Math.min(1,(phase-.58)*6));
      const size=Math.min(1,phase*9)*(1-land*.45);
      file.style.transform='translate(-50%,-50%) translateY('+land*110+'%) rotate('+(1-distance)*(i%2?10:-10)+'deg) scale('+size+')';
      file.style.opacity=String(Math.min(1,phase*10)*(1-land));
      const pulse=Math.sin(land*Math.PI);
      bins[i].style.setProperty('--bounce',pulse);
      path.style.strokeDashoffset=String(-phase*160);
    });
  }
  render(1300);
  scene($('.sort-scene'),ms=>render(ms+1300));
}

const readLine = $('.read-line');
let pendingScroll = false;
function updateScroll() {
  pendingScroll = false;
  const scrollY = window.scrollY;
  const distance = Math.max(1, document.documentElement.scrollHeight - innerHeight);
  const top = stage.parentElement.getBoundingClientRect().top;
  const amount = motionAllowed() ? Math.max(0,Math.min(1,(top / innerHeight - .35)*1.35)) : 0;
  readLine.style.transform = 'scaleX('+Math.max(0, Math.min(1, scrollY / distance))+')';
  stage.style.transform = amount ? 'rotateX('+amount*7+'deg) scale('+(1-amount*.035)+')' : '';
}
function requestScrollUpdate() {
  if (!pendingScroll) {
    pendingScroll = true;
    requestAnimationFrame(updateScroll);
  }
}
addEventListener('scroll',requestScrollUpdate,{passive:true});
addEventListener('resize',requestScrollUpdate,{passive:true});
if ('IntersectionObserver' in window) {
  if (!reducedMotion.matches) {
    document.documentElement.classList.add('motion-ready');
    const revealObserver = new IntersectionObserver(entries => {
      for (const entry of entries) {
        if (entry.isIntersecting) {
          entry.target.classList.add('visible');
          revealObserver.unobserve(entry.target);
        }
      }
    }, {rootMargin:'0px 0px -35px 0px',threshold:.06});
    all('[data-reveal]').forEach(element => revealObserver.observe(element));
  }
  const sectionLinks = all('#nav a[href^="#"]');
  const activeObserver = new IntersectionObserver(entries => {
    for (const entry of entries) {
      const link = sectionLinks.find(item => item.hash === '#'+entry.target.id);
      if (entry.isIntersecting) {
        sectionLinks.forEach(item => item.removeAttribute('aria-current'));
        link?.setAttribute('aria-current','location');
      } else {
        link?.removeAttribute('aria-current');
      }
    }
  }, {rootMargin:'-20% 0px -50% 0px'});
  sectionLinks.forEach(link => activeObserver.observe(document.getElementById(link.hash.slice(1))));
}

// Interactive educational simulation. No network request or file is created.
const consoleBox = $('.transfer-console');

const statusText = $('#sim-status');
const progressTrack = $('#sim-track');
const progressFill = $('#sim-track > div');
const percentText = $('#sim-percent');
const rateText = $('#sim-rate');
const volumeText = $('#sim-volume');
const timeText = $('#sim-time');
const rangeMap = $('#sim-ranges');
const rangeCount = $('#sim-count');
const canvas = $('#sim-canvas');
let context;
const fileSize = 128;
const samples = Array(61).fill(0);
let connections = 8;
let downloaded = 0;
let rate = 0;
let elapsed = 0;
let simState = 'ready';
let ranges = [];

// One animated SVG path per selected connection, independent of the chart clock.
function drawChannels() {
  const channels = $('#channels');
  channels.replaceChildren();
  for(let i=0;i<connections;i++) {
    const y = connections===1 ? 58 : 8 + i*100/(connections-1);
    const path = document.createElementNS(channels.namespaceURI,'path');
    path.setAttribute('d','M0 58 C60 58 54 '+y+' 115 '+y+' H205 C266 '+y+' 260 58 320 58');
    path.setAttribute('pathLength','100');
    const packet = path.cloneNode();
    packet.classList.add('packet');
    packet.style.animationDelay = -(i*1.83%2.4)+'s';
    channels.append(path,packet);
  }
}
function buildRangeMap() {
  drawChannels();
  rangeMap.replaceChildren();
  rangeMap.style.setProperty('--ranges',connections);
  ranges = Array.from({length:connections},() => {
    const track = document.createElement('div');
    const fill = document.createElement('i');
    track.append(fill);
    rangeMap.append(track);
    return fill;
  });
  rangeCount.textContent = connections+' '+(connections===1?'range':'ranges');
}
function drawChart() {
  if (!context) return;
  const {width,height} = canvas.getBoundingClientRect();
  const dpr = Math.min(window.devicePixelRatio || 1,2);
  const pixelWidth = Math.max(1,Math.round(width*dpr));
  const pixelHeight = Math.max(1,Math.round(height*dpr));
  if (canvas.width!==pixelWidth || canvas.height!==pixelHeight) {
    canvas.width=pixelWidth;
    canvas.height=pixelHeight;
  }
  context.setTransform(dpr,0,0,dpr,0,0);
  context.clearRect(0,0,width,height);
  const top = 8;
  const bottom = height-5;
  const peak = Math.max(20,...samples)*1.15;
  context.beginPath();
  samples.forEach((value,index) => {
    const x = index / (samples.length-1) * width;
    const y = bottom-value/peak*(bottom-top);
    if(index===0) context.moveTo(x,y);
    else context.lineTo(x,y);
  });
  context.lineJoin='round';
  context.lineWidth=2;
  const palette=getComputedStyle(canvas);
  context.strokeStyle=palette.getPropertyValue('--plot-line').trim();
  context.stroke();
  context.lineTo(width,bottom);
  context.lineTo(0,bottom);
  context.closePath();
  const gradient=context.createLinearGradient(0,0,0,height);
  gradient.addColorStop(0,palette.getPropertyValue('--plot-fill').trim());
  gradient.addColorStop(1,'rgba(52,137,255,.015)');
  context.fillStyle=gradient;
  context.fill();
}
function renderTransfer() {
  const progress = downloaded/fileSize;
  const percentage = Math.floor(Math.min(1,progress)*100);
  progressFill.style.transform='scaleX('+progress+')';
  progressTrack.setAttribute('aria-valuenow',String(percentage));
  percentText.textContent=percentage+'%';
  rateText.innerHTML=rate.toFixed(1)+' <sub>MB/s</sub>';
  volumeText.innerHTML=Math.min(fileSize,Math.floor(downloaded))+' <sub>MB</sub>';
  const remaining = rate>0 ? Math.ceil((fileSize-downloaded)/rate) : 0;
  timeText.textContent=simState==='complete' ? 'Done' : rate>0 ? remaining+'s' : '—';
  ranges.forEach((fill,index) => {
    const offset=connections===1?0:(index/(connections-1)*2-1)*.9;
    const written=progress+offset*progress*(1-progress);
    fill.style.transform='scaleX('+Math.max(0,Math.min(1,written))+')';
  });
  drawChart();
}
function setSimState(state) {
  simState=state;
  $('#channels').dataset.state=state;
  consoleBox.classList.toggle('running',state==='running');
  consoleBox.classList.toggle('finished',state==='complete');
  statusText.textContent={ready:'Preview',running:'Downloading',paused:'Paused',complete:'Complete'}[state];
  if(state!=='running') rate=0;
  renderTransfer();
}
let completedFor=0;
function tickTransfer(ms,delta) {
  if(simState==='complete'){
    completedFor+=delta;
    if(completedFor<1900)return;
    completedFor=downloaded=elapsed=0;
    samples.fill(0);
    setSimState('running');
  }
  const dt=delta/1000;
  elapsed+=dt;
  const base=1.5+2.2*Math.sqrt(connections);
  const fluctuation=1+.12*Math.sin(elapsed*2.3)+.06*Math.cos(elapsed*5.4);
  rate=base*fluctuation;
  downloaded=Math.min(fileSize,downloaded+rate*dt);
  samples.push(rate);
  samples.shift();
  if(downloaded>=fileSize) setSimState('complete');
  else renderTransfer();
}
function selectConnections(count) {
  connections=count;
  all('[data-count]').forEach(item => item.setAttribute('aria-pressed',String(Number(item.dataset.count)===count)));
  buildRangeMap();
  renderTransfer();
}
onClick('[data-count]',button => selectConnections(Number(button.dataset.count)));
$('#sim-engine').addEventListener('change',event => {
  const hyperion=event.target.value==='hyperion';
  all('[data-count]').forEach(button=>{button.hidden=hyperion && Number(button.dataset.count)>8;});
  if (hyperion && connections>8) selectConnections(8);
});
$('.theme').addEventListener('click',drawChart);
addEventListener('resize',drawChart,{passive:true});
whenNear(consoleBox,()=>{context=canvas.getContext('2d');drawChart();});
buildRangeMap();
if(reducedMotion.matches)downloaded=48;
renderTransfer();
scene(consoleBox,tickTransfer,150,(running,held)=>{
  if(simState!=='complete') setSimState(running?'running':held?'paused':'ready');
});

const surface=$('#globe');
const globeScene=$('.art');
const compactGlobe=matchMedia('(max-width: 880px)').matches;
let drawGlobe, globeLoading;
const updateHeadline=setupHeadline();
let clock=0;
function refreshGlobe() {
  drawGlobe?.(clock,root.dataset.theme==='light');
}
const initializeGlobe=()=>{
  if (drawGlobe || globeLoading) return;
  globeLoading=loadScript('land.js').then(()=>loadScript('globe.js')).then(()=>{
    drawGlobe=createGlobe(surface);
    refreshGlobe();
    if (drawGlobe) globeScene.classList.add('globe-ready');
  }).catch(()=>{}).finally(()=>{globeLoading=null;});
};
scene(globeScene,ms=>{
  clock=ms/1000;
  refreshGlobe();
  updateHeadline(ms);
},compactGlobe?100:66,running=>{if(compactGlobe && running)initializeGlobe();},compactGlobe);
if (!compactGlobe) {
  addEventListener('load',()=>{
    setTimeout(()=>{
      if ('requestIdleCallback' in window) requestIdleCallback(initializeGlobe,{timeout:1500});
      else initializeGlobe();
    },1000);
  },{once:true});
  globeScene.addEventListener('pointerenter',initializeGlobe,{once:true});
}
$('.theme').addEventListener('click',refreshGlobe);
addEventListener('resize',refreshGlobe,{passive:true});
whenNear(stage,setupPreview);
whenNear($('.sort-scene'),setupSorting);
const features=$('#features');
let examplesLoading, examplesReady=false, pendingFeature;
function loadExamples() {
  if (examplesLoading) return;
  examplesLoading=loadScript('examples.js').then(()=>{
    examplesReady=true;
    pendingFeature?.click();
  }).catch(()=>{examplesLoading=null;});
}
whenNear(features,loadExamples);
features.addEventListener('click',event=>{
  const button=event.target.closest('[data-feature]');
  if(!button || examplesReady)return;
  pendingFeature=button;
  loadExamples();
});

const companionSteps = {
  connect:['Check the desktop connection','Connect Chrome, Edge or Brave to your local Relay desktop.','In Relay, use Browser integration → Enable & open folder.'],
  capture:['Choose what Relay captures','Automatic capture is opt-in. Site permission enables direct-media discovery.','Select eligible links in batches or choose a format already offered by the page.'],
  transfer:['Field recording.wav','Hyperion · Simulated transfer','Companion shows progress, speed and controls for the latest accepted transfer.'],
  fallback:['Return to the browser','Automatic capture keeps a recoverable browser copy when available.','Use Resume in browser if you need to finish from the original browser transfer.']
};
const demoTransfer=$('#companion-demo-transfer');
const demoPause=$('#companion-demo-pause');
const demoCancel=$('#companion-demo-cancel');
const demoState=$('#companion-demo-state');
const demoSpeed=$('#companion-demo-speed');
const demoProgress=$('#companion-demo-progress');
onClick('[data-companion-step]',button=>{
  const key=button.dataset.companionStep;
  const [title,detail,note]=companionSteps[key];
  all('[data-companion-step]').forEach(item=>item.setAttribute('aria-pressed',String(item===button)));
  $('#companion-demo-title').textContent=title;
  $('#companion-demo-detail').textContent=detail;
  $('#companion-demo-note').textContent=note;
  demoTransfer.hidden=key!=='transfer';
  demoState.textContent='64% complete';
  demoSpeed.textContent='8.2 MiB/s';
  demoProgress.value=64;
  demoPause.textContent='Pause';
  demoPause.disabled=demoCancel.disabled=false;
});
demoPause.addEventListener('click',()=>{
  const paused=demoPause.textContent==='Pause';
  demoPause.textContent=paused?'Resume':'Pause';
  demoState.textContent=paused?'Paused at 64%':'64% complete';
  demoSpeed.textContent=paused?'0 MiB/s':'8.2 MiB/s';
});
demoCancel.addEventListener('click',()=>{
  demoState.textContent='Canceled';
  demoSpeed.textContent='0 MiB/s';
  demoProgress.value=0;
  demoPause.disabled=demoCancel.disabled=true;
  $('#companion-demo-note').textContent='The simulation kept the browser copy available.';
});

const releaseArchive = $('#release-archive');
const archiveRows = $('#archive-rows');
const recentReleases = $('#recent-releases');
const archiveLink = $('#view-releases');
const releaseSearch = $('#release-search');
const releaseFilters = all('#release-archive [data-track]');
const releaseEntries = [...recentReleases.querySelectorAll('details[data-version-id]')].map(row => ({
  row, text: [row.dataset.versionId, row.dataset.trackName, row.querySelector('summary').textContent].join(' ').toLowerCase()
}));
releaseEntries.forEach(({row}, index) => {
  if (index < 5) {
    const recent = row.cloneNode(true);
    recent.removeAttribute('id');
    recent.removeAttribute('data-version-id');
    recentReleases.insertBefore(recent, row);
  }
  archiveRows.append(row);
});
archiveLink.setAttribute('aria-haspopup', 'dialog');
let releaseTrack = 'All';
function filterReleases() {
  const terms = releaseSearch.value.toLowerCase().trim().split(/\s+/);
  let count = 0;
  releaseEntries.forEach(({row, text}) => {
    row.hidden = (releaseTrack !== 'All' && row.dataset.trackName !== releaseTrack) || !terms.every(term => text.includes(term));
    if (!row.hidden) count += 1;
  });
  $('#release-results').textContent = count === 0 ? 'No matching releases' : `${count} ${count === 1 ? 'release' : 'releases'}`;
  archiveRows.scrollTop = 0;
}
releaseSearch.addEventListener('input', filterReleases);
releaseSearch.addEventListener('keydown', event => {
  if (event.key === 'Escape' && releaseArchive.open) {
    event.preventDefault();
    releaseArchive.close();
  }
});
onClick('#release-archive [data-track]', button => {
  releaseTrack = button.dataset.track;
  releaseFilters.forEach(filter => filter.setAttribute('aria-pressed', String(filter === button)));
  filterReleases();
});
function openReleaseArchive(version) {
  if (version) {
    releaseSearch.value = '';
    releaseFilters[0].click();
  } else filterReleases();
  show(releaseArchive);
  const row = version && releaseEntries.find(entry => entry.row.dataset.versionId === version)?.row;
  if (row) {
    row.open = true;
    row.querySelector('summary').focus({preventScroll:true});
    row.scrollIntoView({block:'nearest'});
  } else releaseSearch.focus({preventScroll:true});
}
archiveLink.addEventListener('click', event => {
  event.preventDefault();
  openReleaseArchive();
});
releaseArchive.addEventListener('close', () => {
  if (!$('dialog[open]')) archiveLink.focus({preventScroll:true});
});
onClick('.history-jump', el => el.closest('dialog').close());

openDownloadLink();
