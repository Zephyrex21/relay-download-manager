'use strict';

// All points and routes share one rotating unit sphere. Draw the back half
// of the orbital paths first so the globe naturally occludes them.
function createGlobe(surface) {
  const ctx = surface.getContext('2d');
  if (!ctx) return;
  const pi = Math.PI, tau = pi*2, rad = pi/180;
  const {sin,cos,sqrt} = Math;
  const radius = 196;
  const random = i => Math.abs(sin(i*713.5)*2143)%1;
  const point = (lat,lon) => [cos(lat)*sin(lon),-sin(lat),cos(lat)*cos(lon)];
  const land = [], ocean = [];
  const compact=surface.clientWidth<560;
  const bands=compact?76:108;
  const density=compact?138:214;
  for(let band=0; band<bands; band++) {
    const lat = (band+.5)*180/bands-90;
    const row = landBands[Math.floor(lat+90)];
    const count = Math.round(density*cos(lat*rad));
    for(let i=0;i<count;i++) {
      const lon = (i+.5)*360/count-180;
      let solid=false;
      for(const edge of row){
        if(edge>=lon*10)break;
        solid=!solid;
      }
      if (!solid && (i%2 || band%2)) continue;
      (solid ? land : ocean).push(point(lat*rad,lon*rad));
    }
  }
  const hubs = [
    [51,-1],[41,-74],[38,-122],[-23,-46],[6,3],[-26,28],[25,55],[19,73],
    [1,104],[36,140],[-34,151],[39,116],[60,25],[20,-99],[30,31],[22,114],[49,-123]
  ].map(([lat,lon])=>point(lat*rad,lon*rad));
  const pairs = [[0,1],[1,2],[1,3],[3,4],[0,4],[0,6],[4,5],[6,7],[7,8],[8,10],[9,10],
    [9,16],[2,13],[1,13],[0,12],[12,11],[11,15],[8,15],[15,9],[5,14],[14,0],[14,7],[6,8],[3,13],[2,9]];
  const routes = pairs.map(([from,to],i)=>{
    const a=hubs[from], b=hubs[to];
    const distance = Math.hypot(...a.map((v,j)=>v-b[j]));
    return Array.from({length:57},(_,n)=>{
      const u=n/56;
      const p=a.map((v,j)=>v*(1-u)+b[j]*u);
      const lift=(1+sin(pi*u)*(.12+distance*.17+random(i)*.06))/Math.hypot(...p);
      return p.map(v=>v*lift);
    });
  });
  let yaw=0, pitch=0, targetYaw=0, targetPitch=0;
  const hero = $('.intro');
  hero.addEventListener('pointermove',e=>{
    if(e.pointerType!=='mouse')return;
    const box=surface.getBoundingClientRect();
    targetYaw = Math.max(-.23,Math.min(.23,((e.clientX-box.left)/box.width-.5)*.55));
    targetPitch = ((e.clientY-box.top)/box.height-.5)*.32;
  },{passive:true});
  hero.addEventListener('pointerleave',()=>{targetYaw=targetPitch=0});
  const drawDot=(x,y,r,color)=>{
    ctx.fillStyle=color;
    ctx.beginPath();ctx.arc(x,y,r,0,tau);ctx.fill();
  };
  function glow(x,y,r,color) {
    const g=ctx.createRadialGradient(x,y,0,x,y,r);
    g.addColorStop(0,color);
    g.addColorStop(1,color.slice(0,7)+'00');
    ctx.fillStyle=g;ctx.fillRect(x-r,y-r,r*2,r*2);
  }
  function stroke(color,width) {
    ctx.lineWidth=width;
    ctx.strokeStyle=color;
    ctx.stroke();
  }
  function trail(points,at,length,light) {
    const head = points[at];
    if(!head) return;
    const start=Math.max(0,at-length);
    const tail=points[start];
    const gradient=ctx.createLinearGradient(tail[0],tail[1],head[0],head[1]);
    gradient.addColorStop(0,'#377aff00');
    gradient.addColorStop(.64,light?'#3a66ff':'#32abff');
    gradient.addColorStop(1,light?'#1242e5':'#edffff');
    ctx.beginPath();
    for(let i=start;i<=at;i++) ctx.lineTo(points[i][0],points[i][1]);
    stroke(gradient,1.9);
    glow(head[0],head[1],14,light?'#2372ff88':'#32b5ffcc');
    drawDot(head[0],head[1],2.25,light?'#0437d4':'white');
  }
  function orbit(t,front,light) {
    const tilt=-.37+.045*sin(t*.63);
    ctx.save();
    ctx.rotate(tilt);
    for(let i=0;i<6;i++){
      const r=266+8*i;
      const h=62+2.7*i+7*sin(t*.43+i*.15);
      const start=front ? 0 : pi;
      ctx.beginPath();ctx.ellipse(0,0,r,h,0,start,start+pi);
      stroke(light?'#316bfd44':'#609bff59',i===2?1.45:.65);
      if (i%2===1) {
        const angle=(t*(.73+i*.04)+i*2.1)%tau;
        if ((angle<pi)===front) {
          const path=Array.from({length:46},(_,j)=>{
            const a=angle-(45-j)*.019;
            return [cos(a)*r,sin(a)*h];
          });
          trail(path,45,45,light);
        }
      }
    }
    ctx.restore();
  }
  return function render(t,light) {
    const dpr=Math.min(compact?1:1.5,devicePixelRatio||1);
    const width=Math.round(surface.clientWidth*dpr);
    const height=Math.round(surface.clientHeight*dpr);
    if(!width || !height) return;
    if(surface.width!==width || surface.height!==height){
      surface.width=width;surface.height=height;
    }
    ctx.resetTransform();
    ctx.clearRect(0,0,width,height);
    ctx.translate(width/2,height/2);
    ctx.scale(height/600,height/600);
    ctx.lineCap='round';
    yaw+=(targetYaw-yaw)*.055;
    pitch+=(targetPitch-pitch)*.055;
    const angle=-.26-t*.135+yaw, lean=.38+.052*sin(t*.47)+pitch;
    const a=cos(angle), b=sin(angle), u=cos(lean), v=sin(lean);
    const project=([x,y,z])=>{
      const depth=z*a-x*b;
      return [radius*(x*a+z*b),radius*(y*u+depth*v),depth*u-y*v];
    };
    ctx.save();
    ctx.rotate(.145);
    glow(0,0,299,light?'#487aff76':'#174fff95');
    glow(108,-105,170,light?'#429bff90':'#006cffe3');
    glow(-125,105,163,light?'#a06bff53':'#512dff9a');
    for(let i=0;i<(compact?60:100);i++){
      const r=211+random(i)*120;
      const x=r*cos(i*13+t*.025), y=r*sin(i*13+t*.025);
      ctx.globalAlpha=.4+.33*sin(i*274+t*2);
      drawDot(x,y,.45+random(i+16),light?'#2363ff':'#77d8ff');
    }
    ctx.globalAlpha=1;
    orbit(t,false,light);
    const sea=ctx.createRadialGradient(-38,33,0,0,0,radius);
    const tones=light?['#f9fdff','#d9eeff','#a3cbff','#498efe','#d2faff']:['#020920','#06133a','#0b2f87','#115ee7','#8be7ff'];
    [0,.65,.93,.989,1].forEach((stop,i)=>sea.addColorStop(stop,tones[i]));
    drawDot(0,0,radius,sea);
    ctx.save();
    ctx.clip();
    glow(127,-131,141,light?'#84f3ffcc':'#1aeaffbf');
    glow(-109,156,149,light?'#ae91ff8c':'#823cffac');
    function grid(fn) {
      ctx.beginPath();
      let pen=false;
      for(let i=0;i<=100;i++){
        const [x,y,z]=project(fn(i/100));
        if(z>0) {
          if(pen)ctx.lineTo(x,y);
          else ctx.moveTo(x,y);
        }
        pen=z>0;
      }
      stroke(light?'#1665bf37':'#468dff59',.55);
    }
    for(let i=0;i<24;i++)grid(f=>point(f*pi-pi/2,i*pi/12));
    for(let i=-5;i<=5;i++)grid(f=>point(i*pi/12,f*tau));
    ctx.fillStyle=light?'#2873ed55':'#348bff70';
    for(const dot of ocean) {
      const [x,y,z]=project(dot);
      if(z>0)ctx.fillRect(x-.62,y-.62,1.24,1.24);
    }
    const colors=ctx.createLinearGradient(-110,185,135,-169);
    colors.addColorStop(0,light?'#5933cb':'#a999ff');
    colors.addColorStop(.42,light?'#0948cd':'#377fff');
    colors.addColorStop(.8,light?'#146ae6':'#60ccff');
    colors.addColorStop(1,light?'#1b71bd':'#c3ffff');
    ctx.fillStyle=colors;
    ctx.beginPath();
    for(const dot of land) {
      const [x,y,z]=project(dot);
      if(z<=0) continue;
      const r=.55+.98*sqrt(z);
      ctx.moveTo(x+r,y);ctx.arc(x,y,r,0,tau);
    }
    ctx.fill();
    ctx.restore();
    // A lifted great-circle path is visible over the horizon only outside the disk.
    routes.forEach((path,i)=>{
      const points=path.map(project);
      const visible=([x,y,z])=>z>0||x*x+y*y>radius*radius;
      let pen=false;
      ctx.beginPath();
      for(const p of points) {
        if(visible(p)){
          if(pen)ctx.lineTo(p[0],p[1]);
          else ctx.moveTo(p[0],p[1]);
        }
        pen=visible(p);
      }
      stroke(light?'#144ae08a':'#79d9ff88',1);
      const n=Math.floor(((t*(.23+random(i)*.18)+random(i+27))%1)*57);
      if(!visible(points[n]))return;
      let len=0;
      while(len<19 && n>len && visible(points[n-len-1]))len++;
      trail(points,n,len,light);
    });
    hubs.forEach((hub,i)=>{
      const [x,y,z]=project(hub);
      if(z<=0)return;
      const phase=(i*.31+t*.53)%1;
      glow(x,y,17,light?'#175bffb0':'#169fffef');
      ctx.globalAlpha=1-phase;
      ctx.beginPath();ctx.arc(x,y,4+phase*11,0,tau);
      stroke(light?'#144fdb':'#9df6ff',1.1);
      ctx.globalAlpha=1;
      drawDot(x,y,3.5,light?'#175bff':'#97faff');
      drawDot(x,y,2.2,'#ffffff');
    });
    orbit(t,true,light);
    ctx.restore();
  };
}
