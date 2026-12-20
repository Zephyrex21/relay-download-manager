'use strict';
const $ = selector => document.querySelector(selector);
const all = selector => [...document.querySelectorAll(selector)];
const onClick = (selector, fn) => all(selector).forEach(el => el.addEventListener('click', () => fn(el)));
const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
const imageAnimations = new WeakMap();
function animateImage(image) {
  imageAnimations.get(image)?.cancel();
  if (reducedMotion.matches || document.documentElement.hasAttribute('data-paused') || !image.animate) return;
  const animation = image.animate([
    {opacity: .3, transform: 'translateY(5px) scale(.99)'},
    {opacity: 1, transform: 'translateY(0) scale(1)'}
  ], {duration: 370, easing: 'cubic-bezier(.2,.8,.2,1)'});
  imageAnimations.set(image, animation);
}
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
onClick('[data-open]', el => show(document.getElementById(el.dataset.open)));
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
let view = 'dark', feature = 'details', index = 0;
const lookup = key => shots.find(row => row[0] === key);
function selectView(key) {
  view = key;
  const img = $('#frame img'), small = $('#frame source');
  small.srcset = 'assets/'+(key==='active'?'narrow':key)+'.png';
  img.src = 'assets/'+key+'.png';
  img.alt = lookup(key)[1]+' in Relay with example data';
  $('#caption-text').textContent = lookup(key)[2];
  animateImage(img);
  $('#frame').setAttribute('aria-label', 'Enlarge '+lookup(key)[1]);
  all('[data-view]').forEach(button => button.setAttribute('aria-pressed', String(button.dataset.view === key)));
}
onClick('[data-view]', el => selectView(el.dataset.view));
function setTheme(dark) {
  document.documentElement.dataset.theme = dark ? 'dark' : 'light';
  $('.theme use').setAttribute('href', dark ? '#i-sun' : '#i-moon');
  $('.theme').setAttribute('aria-label',dark ? 'Switch to light theme' : 'Switch to dark theme');
  if(view==='dark' || view==='active') selectView(dark?'dark':'active');
}
try { if (localStorage.getItem('relay-theme') === 'light') setTheme(false) } catch {}
onClick('.theme', () => {
  setTheme(document.documentElement.dataset.theme!=='dark');
  try { localStorage.setItem('relay-theme',document.documentElement.dataset.theme) } catch {}
});
onClick('[data-feature]', el => {
  const wasOpen = el.getAttribute('aria-expanded') === 'true';
  all('[data-feature]').forEach(button => {
    const active = button===el && !wasOpen;
    button.setAttribute('aria-expanded',String(active));
    document.getElementById(button.getAttribute('aria-controls')).hidden = !active;
  });
  feature = el.dataset.feature;
  $('.showcase img').src = 'assets/'+feature+'.png';
  $('.showcase img').alt = lookup(feature)[1]+' in Relay';
  animateImage($('.showcase img'));
  $('.showcase').setAttribute('aria-label','Enlarge '+lookup(feature)[1]);
});
const viewer = $('#viewer');
const timeline = $('#timeline');
const playback = $('#playback');
let advance;
for (const shot of shots) timeline.append(document.createElement('i'));
function playTour(playing) {
  clearTimeout(advance);
  viewer.classList.toggle('playing',playing);
  const label = playing ? 'Pause tour' : 'Play tour';
  playback.title = label;
  playback.setAttribute('aria-label',label);
  playback.querySelector('use').setAttribute('href',playing?'#i-pause':'#i-play');
  if (playing) {
    advance = setTimeout(()=>{
      if (index === shots.length-1) playTour(false);
      else slide(index+1, true);
    },6500);
  }
}
playback.addEventListener('click',()=>{
  if(viewer.classList.contains('playing')) playTour(false);
  else slide(index === shots.length-1 ? 0 : index,true);
});
viewer.addEventListener('close',()=>playTour(false));
document.addEventListener('visibilitychange',()=>{if(document.hidden) playTour(false)});
function slide(i, autoplay=false) {
  index = (i + shots.length) % shots.length;
  const [key, title, description] = shots[index];
  $('.slide').scrollTo(0,0);
  const picture = $('.slide img');
  picture.classList.remove('zoom');
  picture.src = 'assets/'+key+'.png';
  picture.alt = title + ' in Relay';
  $('#view-title').textContent = title;
  $('.description').textContent = description;
  $('#position').textContent = (index+1)+' / '+shots.length;
  Array.from(timeline.children).forEach((segment,n)=>{
    segment.className = n===index ? 'current' : n<index ? 'past' : '';
  });
  show(viewer);
  playTour(autoplay);
  animateImage(picture);
}
onClick('.actions [data-tour]',()=>slide(0,motionAllowed()));
onClick('.caption [data-tour]',()=>slide(0));
onClick('#frame',()=>slide(shots.indexOf(lookup(view))));
onClick('.showcase',()=>slide(shots.indexOf(lookup(feature))));
onClick('#prev',()=>slide(index-1));
onClick('#next',()=>slide(index+1));
onClick('.slide img', el => {playTour(false);el.classList.toggle('zoom')});
document.addEventListener('keydown',event => {
  if(event.key==='Escape') closeMenu();
  if(!viewer.open) return;
  if(event.key==='ArrowRight') slide(index+1);
  if(event.key==='ArrowLeft') slide(index-1);
});
let start;
$('.slide').addEventListener('touchstart',e=>{start=e.touches[0].clientX},{passive:true});
$('.slide').addEventListener('touchend', e=>{
  if($('.slide .zoom')) return;
  const delta = e.changedTouches[0].clientX-start;
  if(Math.abs(delta)>65) slide(index+(delta<0?1:-1));
},{passive:true});

// Scroll effects only update on an animation frame. All page content is usable
// when scripting or motion are disabled.
const stage = $('#frame');
const root = document.documentElement;
const motionButton = $('.motion');
let paused = false;
try { paused = localStorage.getItem('relay-paused') === 'true'; } catch {}
const motionAllowed = () => !paused && !reducedMotion.matches;
function updateMotion() {
  root.toggleAttribute('data-paused',paused);
  const label = paused ? 'Play animation' : 'Pause animation';
  motionButton.title = label;
  motionButton.setAttribute('aria-label',label);
  motionButton.querySelector('use').setAttribute('href',paused?'#i-play':'#i-pause');
}
updateMotion();
const readLine = $('.read-line');
let pendingScroll = false;
function updateScroll() {
  pendingScroll = false;
  const scrollY = window.scrollY;
  const distance = Math.max(1, document.documentElement.scrollHeight - innerHeight);
  readLine.style.transform = 'scaleX('+Math.max(0, Math.min(1, scrollY / distance))+')';
  const top = stage.parentElement.getBoundingClientRect().top;
  const amount = motionAllowed() ? Math.max(0,Math.min(1,(top / innerHeight - .35)*1.35)) : 0;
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
updateScroll();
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
const toggle = $('#sim-toggle');
const reset = $('#sim-reset');
const progressTrack = $('#sim-track');
const progressFill = $('#sim-track > div');
const percentText = $('#sim-percent');
const rateText = $('#sim-rate');
const volumeText = $('#sim-volume');
const timeText = $('#sim-time');
const rangeMap = $('#sim-ranges');
const rangeCount = $('#sim-count');
const canvas = $('#sim-canvas');
const context = canvas.getContext('2d');
const fileSize = 128;
const samples = Array(61).fill(0);
let connections = 8;
let downloaded = 0;
let rate = 0;
let elapsed = 0;
let lastTick = 0;
let simState = 'ready';
let demoVisible = false;
let started = false;
let ticker = null;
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
  context.strokeStyle='#6bdbff';
  context.stroke();
  context.lineTo(width,bottom);
  context.lineTo(0,bottom);
  context.closePath();
  const gradient=context.createLinearGradient(0,0,0,height);
  gradient.addColorStop(0,'rgba(52,137,255,.36)');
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
  statusText.textContent={ready:'Ready',running:'Downloading',paused:'Paused',complete:'Complete'}[state];
  toggle.textContent={ready:'Start',running:'Pause',paused:'Resume',complete:'Replay'}[state];
  statusText.setAttribute('aria-live','polite');
  if(state!=='running') {
    rate=0;
    samples.push(0);
    samples.shift();
  }
  syncTicker();
  renderTransfer();
}
function tickTransfer() {
  const now=performance.now();
  const dt=Math.min(.4, Math.max(0,(now-lastTick)/1000));
  lastTick=now;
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
function syncTicker() {
  const shouldRun=simState==='running' && demoVisible && !document.hidden && !$('dialog[open]');
  if(shouldRun && ticker===null) {
    lastTick=performance.now();
    ticker=setInterval(tickTransfer,160);
  } else if(!shouldRun && ticker!==null) {
    clearInterval(ticker);
    ticker=null;
  }
}
function restartTransfer() {
  started=true;
  downloaded=0;
  elapsed=0;
  rate=0;
  samples.fill(0);
  setSimState('running');
}
onClick('[data-count]',button => {
  connections=Number(button.dataset.count);
  all('[data-count]').forEach(item => item.setAttribute('aria-pressed',String(item===button)));
  buildRangeMap();
  renderTransfer();
});
toggle.addEventListener('click',() => {
  started=true;
  if(simState==='running') setSimState('paused');
  else if(simState==='complete') restartTransfer();
  else setSimState('running');
});
reset.addEventListener('click',restartTransfer);
document.addEventListener('visibilitychange',syncTicker);
addEventListener('resize',drawChart,{passive:true});
buildRangeMap();
renderTransfer();
if('IntersectionObserver' in window) {
  const demoObserver = new IntersectionObserver(([entry]) => {
    demoVisible=entry.isIntersecting;
    if(demoVisible && !started && motionAllowed()) {
      started=true;
      setSimState('running');
    }
    syncTicker();
  },{threshold:.25});
  demoObserver.observe(consoleBox);
} else {
  demoVisible=true;
}

// Light trails follow the receiving plate, including when the hero stacks on phones.
function createStreams() {
  const surface = $('#streams');
  const ctx = surface.getContext('2d');
  if (!ctx) return;
  let frame, visible = true, last = 0, clock = 0;
  let width, height, x, y, size, trails;
  const random = n => Math.abs(Math.sin(n * 373.5) * 9328) % 1;
  const sparks = Array.from({length: 94}, (_, i) => ({
    x: (i%2 ? 1 : -1) * (.148 + random(i+4) * .57),
    end: .16 + random(i+24) * .53,
    length: .025 + random(i+6) * .17,
    speed: .11 + random(i+28) * .28,
    offset: random(i+34)
  }));
  function layout() {
    const bounds = surface.getBoundingClientRect();
    const art = $('.art').getBoundingClientRect();
    const ratio = Math.min(1.6, devicePixelRatio || 1);
    width = bounds.width;
    height = bounds.height;
    surface.width = Math.round(width * ratio);
    surface.height = Math.round(height * ratio);
    ctx.setTransform(ratio,0,0,ratio,0,0);
    size = art.width;
    x = art.left - bounds.left + size/2;
    y = (width > 740 ? (height - size)/2 : height - 16 - size);
    trails = [];
    for (let i=0; i<24; i++) {
      const line = new Path2D();
      const gap = i / 23;
      const start = y + size * (.71 + gap * .44);
      const dock = y + size * (.73 + gap * .115);
      const left = x - size * .33;
      const right = x + size * .33;
      const bend = Math.max(40,left*.25);
      const far = width + 100;
      line.moveTo(-10,start);
      line.bezierCurveTo(left*.38,start+size*.24,left-bend,dock+size*.11,left,dock);
      line.moveTo(right,dock);
      line.bezierCurveTo(right+size*.14,dock-size*.04,far-size*.1,dock-size*(.16+gap*.42),far,dock-size*(.24+gap*.42));
      trails.push(line);
    }
    draw();
  }
  function draw() {
    const light = root.dataset.theme==='light';
    ctx.clearRect(0,0,width,height);
    ctx.save();
    ctx.globalCompositeOperation=light?'source-over':'lighter';
    const fade = ctx.createLinearGradient(0,0,width,0);
    fade.addColorStop(0,'#417dff88');
    fade.addColorStop(.25,'#2664e420');
    fade.addColorStop(.64,'#356dfbba');
    fade.addColorStop(1,'#588cffa0');
    ctx.strokeStyle=fade;
    trails.forEach((line,i)=>{
      ctx.globalAlpha=.16+.26*random(i);
      ctx.lineWidth=i%9===0?1.5:.7;
      ctx.stroke(line);
      if (i%3===0) {
        ctx.globalAlpha= .75;
        ctx.setLineDash([size*.09, size*.52]);
        ctx.lineDashOffset=clock*size*(.12+random(i)*.18)+i*60;
        ctx.stroke(line);
        ctx.setLineDash([]);
      }
    });
    for (const spark of sparks) {
      const phase = (clock * spark.speed + spark.offset)%1;
      const dx = x + spark.x*size;
      if (width > 740 && dx < width*.48) continue;
      const end = Math.abs(spark.x) < .26 ? .34 : spark.end;
      const dy = y + end*size*phase;
      const len = size*spark.length;
      ctx.globalAlpha = Math.sin(phase*Math.PI)*.77;
      const gradient=ctx.createLinearGradient(dx,dy-len,dx,dy);
      gradient.addColorStop(0,'#2357ff00');
      gradient.addColorStop(1,light?'#1863ff99':'#417fffaa');
      ctx.fillStyle = gradient;
      ctx.fillRect(dx,dy-len,.9,len);
      ctx.fillStyle = light ? '#1547e0':'#81caff';
      ctx.beginPath();
      ctx.arc(dx,dy,Math.max(1,spark.length*7.5),0,Math.PI*2);
      ctx.fill();
    }
    ctx.restore();
  }
  function animate(now) {
    if(now-last>30) {
      clock += Math.min(60,now-last)/1000;
      draw();
      last=now;
    }
    frame=requestAnimationFrame(animate);
  }
  function sync() {
    cancelAnimationFrame(frame);
    requestScrollUpdate();
    if(!visible || document.hidden || $('dialog[open]')) return;
    layout();
    if(motionAllowed()) frame=requestAnimationFrame(animate);
  }
  motionButton.addEventListener('click',()=>{
    paused = !paused;
    try { localStorage.setItem('relay-paused', String(paused)) } catch {}
    updateMotion();
    sync();
  });
  if('IntersectionObserver' in window) {
    new IntersectionObserver(([entry])=>{visible=entry.isIntersecting;sync()}).observe(surface);
  }
  new MutationObserver(()=>{sync();syncTicker()}).observe(document.body,{subtree:true,attributes:true,attributeFilter:['open']});
  reducedMotion.addEventListener('change',sync);
  document.addEventListener('visibilitychange',sync);
  $('.theme').addEventListener('click',sync);
  addEventListener('resize',sync,{passive:true});
  document.fonts.ready.then(sync);
  sync();
}
createStreams();
