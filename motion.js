// Rounded, bevelled bars built from connected stadium cross sections.
(() => {
  'use strict';
  const canvas = document.getElementById('emblem');
  const model = canvas.parentElement;
  const hero = document.querySelector('.hero');
  const toggle = document.getElementById('motion');
  const media = matchMedia('(prefers-reduced-motion: reduce)');
  const clamp = (v, low=0, high=1) => Math.max(low,Math.min(high,v));

  function bar(half) {
    const verts = [], sections = [];
    function ring(radius, z, slope, face) {
      const pts = [];
      for(let side=0; side<2; side++) {
        for(let j=0; j<=44; j++) {
          const angle = (side + j/44)*Math.PI;
          const x = Math.cos(angle), y = Math.sin(angle);
          pts.push([radius*x,radius*y+(side ? -half : half),z,
            x*Math.sin(slope),y*Math.sin(slope),Math.cos(slope),face]);
        }
      }
      sections.push(pts);
    }
    // Bake the soft edge and polished double chamfer into the mesh.
    for(const sign of [1,-1]) {
      const begin = sections.length;
      const angle = a => sign===1 ? a : Math.PI-a;
      ring(0,sign*.245,angle(0),1);
      ring(.193,sign*.24,angle(.06),1);
      for(let i=0; i<=12; i++){
        const a = i*Math.PI/24;
        ring(.195+.067*Math.sin(a),sign*(.173+.067*Math.cos(a)),angle(a),i ? 0 : 1);
      }
      ring(.262,sign*.13,Math.PI/2,0);
      ring(.257,sign*.122,angle(1.77),0);
      ring(.261,sign*.113,angle(1.32),0);
      ring(.262,sign*.105,Math.PI/2,0);
      if(sign<0){
        const second=sections.splice(begin).reverse();
        sections.push(...second);
      }
    }
    for(let i=1;i<sections.length;i++){
      const a=sections[i-1],b=sections[i];
      for(let j=0;j<a.length;j++){
        const k=(j+1)%a.length;
        verts.push(...a[j],...b[j],...b[k],...a[j],...b[k],...a[k]);
      }
    }
    return new Float32Array(verts);
  }

  const vertex = `
    attribute vec3 point, normal;
    attribute float face;
    uniform vec3 turn, offset;
    uniform float zoom;
    varying vec3 norm, pos, local;
    varying float front;
    mat2 rot(float a){return mat2(cos(a),sin(a),-sin(a),cos(a));}
    void main(){
      vec3 p=point,n=normal;
      p.xy=rot(-.331)*p.xy; n.xy=rot(-.331)*n.xy;
      p+=offset;
      p.xy=rot(turn.z)*p.xy; n.xy=rot(turn.z)*n.xy;
      p.xz=rot(turn.y)*p.xz; n.xz=rot(turn.y)*n.xz;
      p.yz=rot(turn.x)*p.yz; n.yz=rot(turn.x)*n.yz;
      norm=n; pos=p; local=point; front=face;
      float w=1.-.105*p.z;
      gl_Position=vec4(p.xy*zoom,-.18*p.z,w);
    }
  `;
  const fragment = `
    precision highp float;
    varying vec3 norm, pos, local;
    varying float front;
    uniform float light, tone;
    float band(float x,float c,float width){
      float u=(x-c)/width;
      return 1./(1.+u*u);
    }
    void main(){
      vec3 N=normalize(norm);
      vec3 V=normalize(vec3(0.,0.,9.52)-pos);
      vec3 R=reflect(-V,N);
      float edge=pow(1.-abs(dot(V,N)),3.);
      vec3 white=vec3(1.,1.,1.);
      vec3 ice=vec3(.6,.81,1.);
      float t=R.y+.36*R.x+.17*R.z+.11*pos.y;
      vec3 metal=vec3(.022,.055,.115)+vec3(.09,.18,.36)*(.5+.5*R.y);
      metal+=ice*.60*band(t,-.69,.21)+ice*.83*band(t,.91,.24);
      metal+=white*1.20*band(t,.83,.047)+white*.92*band(t,.32,.06);
      metal+=vec3(.30,.55,1.)*1.1*band(t,-.95,.045);
      metal+=ice*.86*band(R.x+.22*R.z,.88,.065);
      metal+=white*.62*band(R.x-.24*R.z,-.94,.10);
      metal*=.54+.46*smoothstep(-.17,.07,local.z);
      metal+=ice*.42*band(local.z,.131,.007);
      metal+=white*.76*band(local.z,-.157,.017);
      metal+=white*.9*band(local.z,.236,.004);
      metal+=ice*.77*edge;
      float y=pos.y-.72*pos.x+local.x*.35+light;
      float sheen=band(y,.71,.52)+band(y,-1.11,.37)*.66;
      vec3 glass=mix(vec3(.39,.56,.82),vec3(.75,.87,1.),smoothstep(-1.9,1.5,y));
      glass+=sheen*vec3(.46,.36,.24);
      glass-=vec3(.22,.18,.10)*band(y,-.38,.32);
      glass+=white*.16*band(y,.12,.09);
      glass+=white*.24*band(abs(local.x),.192,.016);
      glass+=ice*.12*band(local.x,-.156,.043);
      glass+=white*.17*band(y,1.46,.11);
      glass*=tone;
      float grain=fract(sin(dot(gl_FragCoord.xy,vec2(32.82,72.39)))*4768.28)-.5;
      vec3 color=mix(metal,glass,front);
      gl_FragColor=vec4(color+grain*.017,1.);
    }
  `;

  function renderer(gl){
    const program=gl.createProgram();
    for(const [type,src] of [[gl.VERTEX_SHADER,vertex],[gl.FRAGMENT_SHADER,fragment]]){
      const shader=gl.createShader(type);
      gl.shaderSource(shader,src);
      gl.compileShader(shader);
      if(!gl.getShaderParameter(shader,gl.COMPILE_STATUS)) throw Error(gl.getShaderInfoLog(shader));
      gl.attachShader(program,shader);
      gl.deleteShader(shader);
    }
    gl.linkProgram(program);
    if(!gl.getProgramParameter(program,gl.LINK_STATUS)) throw Error(gl.getProgramInfoLog(program));
    gl.useProgram(program);
    const attributes=['point','normal','face'].map(name=>gl.getAttribLocation(program,name));
    const [turn,offset,zoom,light,tone]=['turn','offset','zoom','light','tone'].map(k=>gl.getUniformLocation(program,k));
    const bars=[.56,1.10,.67].map(half=>{
      const data=bar(half);
      const buffer=gl.createBuffer();
      gl.bindBuffer(gl.ARRAY_BUFFER,buffer);
      gl.bufferData(gl.ARRAY_BUFFER,data,gl.STATIC_DRAW);
      return {buffer,count:data.length/7};
    });
    gl.enable(gl.DEPTH_TEST);
    gl.clearColor(0,0,0,0);
    return (time,x,y,progress,entry)=>{
      gl.viewport(0,0,canvas.width,canvas.height);
      gl.clear(gl.COLOR_BUFFER_BIT|gl.DEPTH_BUFFER_BIT);
      const pan=.33+Math.sin(time*.72)*.18+x*.36;
      const rise=.135+.085*Math.sin(time*.9)+y*.31;
      const spread=progress*progress;
      const loading=Math.pow(1-entry,3);
      gl.uniform1f(zoom,.415+.14*spread-.08*loading);
      gl.uniform1f(light,.32*Math.sin(.83*time)+.9*x+.5*y-.32+progress*1.7-2*loading);
      bars.forEach(({buffer,count},i)=>{
        const side=i-1;
        const stagger=loading*(1.1+.14*side);
        const sway=.054*Math.sin(1.38*time+.66*i);
        gl.uniform3f(turn,rise-.38*stagger+.36*spread*side,
          pan+progress*3.6+stagger*2.1+side*.11*spread,
          -.025+.046*Math.sin(time*.74)+.06*y+.54*spread-.27*stagger);
        gl.uniform3f(offset,side*(.852+stagger*.94+spread*1.36),
          .33*side-.045*Math.abs(side)+sway+stagger*(side-.53)+spread*(side*.55+.32),
          .075*side-.54*stagger+side*spread*.65);
        gl.uniform1f(tone,i===1?1.065:i===0?.87:.96);
        gl.bindBuffer(gl.ARRAY_BUFFER,buffer);
        attributes.forEach((loc,b)=>{
          gl.enableVertexAttribArray(loc);
          gl.vertexAttribPointer(loc,b===2?1:3,gl.FLOAT,false,28,b*12);
        });
        gl.drawArrays(gl.TRIANGLES,0,count);
      });
    };
  }

  let render, paused=media.matches, last=0, elapsed=0, entry=paused?1:0;
  let px=0, py=0, tx=0, ty=0, frame=0, dirty=true, visible=true, travel=0;
  const desk=document.querySelector('.desk');
  const cards=[...document.querySelectorAll('.preview,.end')];
  const reveal=[...document.querySelectorAll('.set,.stage,.guides h2,.gallery a,.faq>div,.end .wrap')];
  if('IntersectionObserver' in window){
    const observer=new IntersectionObserver(items=>{
      for(const item of items) if(item.isIntersecting){
        item.target.classList.add('in');
        observer.unobserve(item.target);
      }
    },{rootMargin:'0px 0px 2% 0px', threshold:.05});
    for(const el of reveal) {
      el.classList.add('enter');
      observer.observe(el);
    }
    document.body.classList.add('motion-on');
  }
  for(const card of cards){
    card.addEventListener('pointermove',event=>{
      if(paused || event.pointerType!=='mouse') return;
      const box=card.getBoundingClientRect();
      card.style.setProperty('--px',100*(event.clientX-box.left)/box.width+'%');
      card.style.setProperty('--py',100*(event.clientY-box.top)/box.height+'%');
    });
  }
  function size(){
    const side=Math.min(1100,Math.round(model.clientWidth*Math.min(devicePixelRatio,2)));
    if(side && side!==canvas.width) canvas.width=canvas.height=side;
    changed();
  }
  function scene(){
    const rect=hero.getBoundingClientRect();
    visible=rect.bottom>0 && rect.top<innerHeight;
    const mobile=innerWidth<=760;
    travel=paused ? 0 : clamp((-rect.top/rect.height-(mobile ? .26 : 0))*(mobile ? 1.37 : 1.55));
    const f=desk.getBoundingClientRect();
    const shift=paused ? 0 : clamp((f.top-innerHeight*.61)/(innerHeight*.42));
    const lifts=cards.map(el=>{
      const box=el.getBoundingClientRect();
      return paused ? 0 : clamp(2*(box.top+box.height*.5-innerHeight*.5)/(innerHeight+box.height),-1,1);
    });
    hero.style.setProperty('--scene',travel.toFixed(4));
    desk.style.setProperty('--shift',shift.toFixed(3));
    cards.forEach((card,i)=>card.style.setProperty('--lift',lifts[i].toFixed(3)));
    model.style.opacity=1-clamp((travel-.47)/.43);
    dirty=false;
  }
  function tick(now){
    frame=0;
    const delta=last?clamp((now-last)*.001,0,.045):0;
    last=now;
    if(dirty) scene();
    if(!visible || document.hidden || !render || travel>=.9){last=0;return;}
    if(delta>0 && delta<.014 && !paused && entry===1 && Math.abs(px-tx)+Math.abs(py-ty)<.02){
      last-=delta*1000;
      frame=requestAnimationFrame(tick);
      return;
    }
    if(!paused) {
      entry=clamp(entry+delta*.78);
      elapsed+=delta;
      const damp=1-Math.exp(-delta*5.6);
      px+=(tx-px)*damp;
      py+=(ty-py)*damp;
    }
    render(elapsed,px,py,travel,entry);
    model.classList.add('ready');
    if(!paused) frame=requestAnimationFrame(tick);
  }
  function changed(){
    dirty=true;
    if(!frame && !document.hidden) frame=requestAnimationFrame(tick);
  }
  function boot(){
    try{
      const gl=canvas.getContext('webgl',{alpha:true,antialias:true,powerPreference:'low-power'});
      if(gl) render=renderer(gl);
    } catch(error) {
      render=null;
      model.classList.remove('ready');
    }
    size();
  }
  function pause(value){
    paused=value;
    if(paused)entry=1;
    document.body.classList.toggle('paused',paused);
    toggle.title=paused?'Play motion':'Pause motion';
    toggle.setAttribute('aria-label',toggle.title);
    if(paused) reveal.forEach(el=>el.classList.add('in'));
    changed();
  }
  canvas.addEventListener('webglcontextlost',e=>{
    e.preventDefault();
    render=null;
    model.classList.remove('ready');
  });
  canvas.addEventListener('webglcontextrestored',boot);
  hero.addEventListener('pointermove',event=>{
    if(paused || event.pointerType!=='mouse') return;
    tx=clamp(2*event.clientX/innerWidth-1,-1,1);
    ty=clamp(1-2*event.clientY/innerHeight,-1,1);
  });
  hero.addEventListener('pointerleave',()=>{tx=ty=0;});
  addEventListener('resize',size,{passive:true});
  addEventListener('scroll',changed,{passive:true});
  document.addEventListener('visibilitychange',changed);
  toggle.addEventListener('click',()=>pause(!paused));
  media.addEventListener('change',()=>pause(media.matches));
  toggle.hidden=false;
  pause(paused);
  boot();
})();
