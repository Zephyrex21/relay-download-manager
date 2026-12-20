'use strict';
const $ = selector => document.querySelector(selector);
const all = selector => [...document.querySelectorAll(selector)];
const onClick = (selector, fn) => all(selector).forEach(el => el.addEventListener('click', () => fn(el)));
const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
const imageAnimations = new WeakMap();
function animateImage(image) {
  imageAnimations.get(image)?.cancel();
  if (reducedMotion.matches || !image.animate) return;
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
let view = 'active', feature = 'details', index = 0;
const lookup = key => shots.find(row => row[0] === key);
function selectView(key) {
  view = key;
  const img = $('#frame img'), small = $('#frame source');
  small.srcset = 'assets/'+(key==='active'?'narrow':key)+'.png';
  img.src = 'assets/'+key+'.png';
  img.alt = lookup(key)[1]+' in Relay with example data';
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
try { if (localStorage.getItem('relay-theme') === 'dark') setTheme(true) } catch {}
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
function slide(i) {
  index = (i + shots.length) % shots.length;
  const [key, title, description] = shots[index];
  const picture = $('.slide img');
  picture.classList.remove('zoom');
  picture.src = 'assets/'+key+'.png';
  picture.alt = title + ' in Relay';
  $('#view-title').textContent = title;
  $('.description').textContent = description;
  $('#position').textContent = (index+1)+' / '+shots.length;
  show(viewer);
  animateImage(picture);
}
onClick('[data-tour]',()=>slide(0));
onClick('#frame',()=>slide(shots.indexOf(lookup(view))));
onClick('.showcase',()=>slide(shots.indexOf(lookup(feature))));
onClick('#prev',()=>slide(index-1));
onClick('#next',()=>slide(index+1));
onClick('.slide img', el => el.classList.toggle('zoom'));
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
const header = $('header');
const readLine = $('.read-line');
let pendingScroll = false;
function updateScroll() {
  pendingScroll = false;
  const scrollY = window.scrollY;
  const distance = Math.max(1, document.documentElement.scrollHeight - innerHeight);
  readLine.style.transform = 'scaleX('+Math.max(0, Math.min(1, scrollY / distance))+')';
  header.classList.toggle('scrolled',scrollY > 24);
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
const demo = $('#demo');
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
const history = Array(61).fill(0);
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

function buildRangeMap() {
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
  const peak = Math.max(20,...history)*1.15;
  context.beginPath();
  history.forEach((value,index) => {
    const x = index / (history.length-1) * width;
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
  consoleBox.classList.toggle('running',state==='running');
  consoleBox.classList.toggle('finished',state==='complete');
  statusText.textContent={ready:'Ready',running:'Downloading',paused:'Paused',complete:'Complete'}[state];
  toggle.textContent={ready:'Start',running:'Pause',paused:'Resume',complete:'Replay'}[state];
  statusText.setAttribute('aria-live','polite');
  if(state!=='running') {
    rate=0;
    history.push(0);
    history.shift();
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
  history.push(rate);
  history.shift();
  if(downloaded>=fileSize) setSimState('complete');
  else renderTransfer();
}
function syncTicker() {
  const shouldRun=simState==='running' && demoVisible && !document.hidden;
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
  history.fill(0);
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
    if(demoVisible && !started && !reducedMotion.matches) {
      started=true;
      setSimState('running');
    }
    syncTicker();
  },{threshold:.25});
  demoObserver.observe(consoleBox);
} else {
  demoVisible=true;
}
