'use strict';

// A short, local simulation for each feature. No file transfers or remote searches.
(function () {
  const stage = $('.showcase');
  const buttons = all('[data-feature]');
  const panels = all('[data-panel]');
  const meter = all('.story-meter i');
  const query = $('#example-query');
  const toggle = $('#example-pause');
  const parts = all('.parts i');
  const frames = all('.frames i');
  const days = all('.week span');
  const files = [['Design-kit.zip','256 MB'], ['Design-notes.pdf','3 MB'], ['Forest.wav','42 MB']];
  const clamp = x => Math.max(0, Math.min(1,x));
  const duration = 10000;
  let index = 0, elapsed = 0, previous = 0;
  let timer, inView = false, manual = false, frozen = false, editing = false;

  function transfer(p) {
    const done = clamp(.08+p*1.03);
    const values = [];
    const speed = t => 27+5*Math.sin(t*2.9)+4*Math.sin(t*5.84)+3*Math.cos(t*12)+1.6*Math.cos(t*21);
    for (let i=0;i<=100;i++) {
      const t = p*10+(i-100)/15;
      const y = 97-speed(t)*2.14*clamp((9.08-t)*6);
      values.push([3+i*3.95,y.toFixed(2)]);
    }
    const path='M'+values.join(' L');
    $('#curve').setAttribute('d',path);
    $('#area').setAttribute('d',path+' V94 H3 Z');
    $('#cursor').setAttribute('cy',values.at(-1)[1]);
    $('#speed').textContent=done===1 ? 'Complete' : speed(p*10).toFixed(1)+' MB/s';
    $('#file-progress').textContent = Math.floor(done*100)+'%';
    $('#amount').textContent = Math.floor(done*256)+' / 256 MB';
    parts.forEach((part,i)=>{
      const fraction = done+Math.sin(i*Math.PI/4)*.9*done*(1-done);
      part.style.setProperty('--portion',fraction);
    });
  }

  function schedule(p) {
    const time = Math.floor(p*480);
    const hour = (22+Math.floor(time/60))%24;
    $('#queue-clock').textContent = (hour%12||12)+':'+String(time%60).padStart(2,'0')+(hour>=12?' PM':' AM');
    days.forEach((day,i)=>day.classList.toggle('active',i<5 && p*55>=i));
    $('.night-track i').style.left = p*99+'%';
    $('#queue-state').textContent = time<60 ? 'Starts at 11 PM' : time<420 ? 'Downloading until 5 AM' : 'Queue paused';
  }

  function batch(p) {
    const n = Math.min(24,1+Math.floor(p*31));
    frames.forEach((cell,i)=>cell.classList.toggle('active',i<n));
    $('#batch-total').textContent = n+' / 24';
  }

  function search() {
    const term = query.value.toLowerCase().trim();
    const list = $('#results');
    list.replaceChildren();
    for (const [name,size] of files) {
      const at = name.toLowerCase().indexOf(term);
      if (at<0) continue;
      const row = document.createElement('div');
      row.className='result';
      const title = document.createElement('span');
      const highlight = document.createElement('mark');
      highlight.textContent = name.slice(at,at+term.length);
      title.append(name.slice(0,at),highlight,name.slice(at+term.length));
      const info = document.createElement('small');
      info.textContent = size;
      row.append($('.example .ic').cloneNode(true),title,info);
      list.append(row);
    }
    $('#matches').textContent = list.childElementCount+' found';
    if (!list.childElementCount) list.textContent='No matching files';
  }

  function archive(p) {
    if (editing) return;
    const term = 'design-kit'.slice(0, Math.floor(clamp((p-.08)*1.5)*10));
    if (term!==query.value || !$('#matches').textContent) {
      query.value=term;
      search();
    }
  }

  function render() {
    const p = elapsed/duration;
    [transfer,schedule,batch,archive][index](p);
    meter.forEach((item,i)=>item.style.setProperty('--portion',i===index ? p : Number(i<index)));
  }
  function select(n) {
    index = (n+buttons.length)%buttons.length;
    elapsed = motionAllowed() && !frozen ? 0 : duration*.56;
    stage.dataset.scene=buttons[index].dataset.feature;
    buttons.forEach((button,i)=>{
      button.setAttribute('aria-expanded',String(i===index));
      document.getElementById(button.getAttribute('aria-controls')).hidden=i!==index;
      panels[i].hidden=i!==index;
    });
    render();
  }
  function tick() {
    const now=performance.now();
    elapsed+=Math.min(180,now-previous);
    previous=now;
    if (elapsed>=duration) {
      if(manual || buttons.includes(document.activeElement)) elapsed=0;
      else {select(index+1);return}
    }
    render();
  }
  function sync() {
    clearInterval(timer);
    const playing=motionAllowed() && !frozen && !editing;
    toggle.hidden=!motionAllowed();
    toggle.title=playing?'Pause examples':'Play examples';
    toggle.setAttribute('aria-label',toggle.title);
    toggle.querySelector('use').setAttribute('href',playing?'#i-pause':'#i-play');
    if(!playing || !inView || document.hidden || $('dialog[open]')) return;
    previous=performance.now();
    timer=setInterval(tick,50);
  }
  function visit(n) {
    manual=true;
    editing=false;
    select(n);
    sync();
  }
  buttons.forEach((button,i)=>button.addEventListener('click',()=>{
    visit(i);
    if (innerWidth <= 880 && stage.getBoundingClientRect().bottom > innerHeight) {
      stage.scrollIntoView({block:'nearest',behavior:motionAllowed()?'smooth':'instant'});
    }
  }));
  onClick('#example-back',()=>visit(index-1));
  onClick('#example-next',()=>visit(index+1));
  toggle.addEventListener('click',()=>{
    if(editing) {
      editing=false;
      frozen=false;
      elapsed=0;
    } else frozen=!frozen;
    if(!frozen) manual=false;
    sync();
  });
  query.addEventListener('focus',()=>{
    manual=true;
    if(!editing) query.value='';
    editing=true;
    search();
    sync();
  });
  query.addEventListener('input',search);
  document.addEventListener('relay-motion',sync);
  document.addEventListener('visibilitychange',sync);
  reducedMotion.addEventListener('change',sync);
  new MutationObserver(sync).observe(document.body,{subtree:true,attributes:true,attributeFilter:['open']});
  select(0);
  if ('IntersectionObserver' in window) {
    new IntersectionObserver(([entry])=>{
      inView=entry.isIntersecting;
      sync();
    },{threshold:.15}).observe(stage);
  } else {
    inView=true;
    sync();
  }
})();
