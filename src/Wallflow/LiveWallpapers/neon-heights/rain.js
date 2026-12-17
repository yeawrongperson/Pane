/* Original glass rain simulation. The height field drives optical refraction. */
(function(root){
  'use strict';
  const clamp=(n,a,b)=>Math.max(a,Math.min(b,n));
  class RainField {
    constructor(seed=120713){this.seed=seed>>>0;this.drops=[];this.time=0;this.nextId=1;this.aspect=16/9;this.mergeTimer=0;this.emission=0;this.segments=[];}
    random(){this.seed=(Math.imul(1664525,this.seed)+1013904223)>>>0;return this.seed/4294967296;}
    makeDrop(moving,settings,atTop=false){
      const scale=.45+settings.dropSize/65;
      const r=(moving?.0034+Math.pow(this.random(),1.8)*.0078:.0007+Math.pow(this.random(),2)*.0028)*scale;
      return {id:this.nextId++,x:this.random(),y:atTop?-.05:this.random()*1.1-.08,r,
        moving,vy:moving?.015+this.random()*.06:0,vx:0,age:0,
        phase:this.random()*Math.PI*2,rate:.7+this.random()*2.8,
        hold:moving?this.random()*2.4:2+this.random()*22,
        stretch:1,strength:.65+this.random()*.35,dead:false};
    }
    reset(aspect,settings){
      this.aspect=aspect;this.drops=[];this.segments=[];this.time=0;this.emission=0;this.mergeTimer=0;
      if(settings.glassAmount<=0)return;
      const amount=settings.glassAmount/100;
      const count=Math.round((65+amount*190)*Math.sqrt(aspect/(16/9)));
      for(let i=0;i<count;i++){const drop=this.makeDrop(i<Math.round(10+amount*27),settings);drop.age=1+this.random()*8;this.drops.push(drop);}
    }
    update(dt,settings){
      this.segments=[];
      if(settings.glassAmount<=0||dt<=0||settings.rainSpeed<=0||settings.reducedMotion)return;
      dt=Math.min(.06,dt)*settings.rainSpeed/40;
      this.time+=dt;this.mergeTimer+=dt;
      const amount=settings.glassAmount/100;
      const maxDrops=Math.round(65+amount*255);
      this.emission+=dt*(3+amount*15);
      while(this.emission>=1){
        this.emission--;
        if(this.drops.length<maxDrops)this.drops.push(this.makeDrop(this.random()<.28,settings,this.random()<.65));
      }
      for(const d of this.drops){
        d.age+=dt;d.hold-=dt;
        if(!d.moving){
          if(d.hold<0){if(d.r>.0023&&this.random()<1-Math.exp(-dt*.6)){d.moving=true;d.vy=.008;d.hold=.4;}else if(d.age>28){d.dead=true;}}
          continue;
        }
        if(d.hold>0){d.stretch=1.03;continue;}
        const oldX=d.x,oldY=d.y;
        const surfaceDrag=.6+.4*Math.sin(d.phase+this.time*d.rate);
        const terminal=.025+d.r*12;
        d.vy+=(terminal-d.vy)*(1-Math.exp(-dt*(.5+d.r*90)));
        d.vx=Math.sin(this.time*d.rate+d.phase)*d.r*.7;
        d.x+=d.vx*dt/this.aspect;
        d.y+=d.vy*dt*(.25+.75*surfaceDrag);
        d.stretch=1.05+Math.min(.8,d.vy*3.5);
        if(d.y>1.08||d.x<-.05||d.x>1.05)d.dead=true;
        if(!d.dead)this.segments.push({x0:oldX,y0:oldY,x1:d.x,y1:d.y,r:d.r*.20,strength:d.strength});
        // Surface tension occasionally pins a runner, then lets it accelerate again.
        if(this.random()<dt*.12){d.hold=.18+this.random()*.9;d.vy*=.5;}
      }
      if(this.mergeTimer>.12){this.mergeTimer=0;this.merge();}
      this.drops=this.drops.filter(d=>!d.dead);
    }
    merge(){
      const cell=.035,grid=new Map();
      const key=(x,y)=>x+':'+y;
      for(const d of this.drops){
        if(d.dead)continue;
        const gx=Math.floor(d.x*this.aspect/cell),gy=Math.floor(d.y/cell);
        for(let oy=-1;oy<=1;oy++)for(let ox=-1;ox<=1;ox++){
          const list=grid.get(key(gx+ox,gy+oy));if(!list)continue;
          for(const other of list){
            if(other.dead||(!d.moving&&!other.moving))continue;
            const dx=(d.x-other.x)*this.aspect,dy=d.y-other.y;
            if(dx*dx+dy*dy<Math.pow((d.r+other.r)*.78,2)){
              const area=d.r*d.r,otherArea=other.r*other.r,total=area+otherArea;
              d.x=(d.x*area+other.x*otherArea)/total;d.y=(d.y*area+other.y*otherArea)/total;
              d.r=Math.min(.019,Math.sqrt(total));d.moving=true;d.vy=Math.max(d.vy,other.vy,.02);
              d.hold=0;d.strength=Math.max(d.strength,other.strength);other.dead=true;
            }
          }
        }
        const list=grid.get(key(gx,gy))||[];list.push(d);grid.set(key(gx,gy),list);
      }
    }
  }
  class GlassSurface {
    constructor(createCanvas=()=>document.createElement('canvas')){
      this.field=new RainField();this.map=createCanvas();this.trails=createCanvas();this.sprite=createCanvas();
      this.ctx=this.map.getContext('2d',{alpha:false});this.trailCtx=this.trails.getContext('2d');
      this.sprite.width=this.sprite.height=96;
      const ctx=this.sprite.getContext('2d');
      const gradient=ctx.createRadialGradient(48,48,1,48,48,47);
      gradient.addColorStop(0,'rgba(255,255,255,1)');gradient.addColorStop(.35,'rgba(255,255,255,.91)');
      gradient.addColorStop(.72,'rgba(255,255,255,.54)');gradient.addColorStop(.94,'rgba(255,255,255,.08)');gradient.addColorStop(1,'rgba(255,255,255,0)');
      ctx.fillStyle=gradient;ctx.fillRect(0,0,96,96);
      this.settingsKey='';this.width=0;this.height=0;
    }
    resize(aspect,settings){
      const h=settings.quality===0?384:576;
      const w=Math.round(h*aspect);
      if(w===this.width&&h===this.height)return false;
      this.width=w;this.height=h;this.map.width=this.trails.width=w;this.map.height=this.trails.height=h;
      this.field.reset(aspect,settings);this.settingsKey=settings.glassAmount+':'+settings.dropSize;
      this.render(0,settings);return true;
    }
    render(dt,settings){
      const key=settings.glassAmount+':'+settings.dropSize;
      if(key!==this.settingsKey){this.field.reset(this.width/this.height,settings);this.trailCtx.clearRect(0,0,this.width,this.height);this.settingsKey=key;}
      this.field.update(dt,settings);
      const trail=this.trailCtx,w=this.width,h=this.height;
      if(dt>0&&!settings.reducedMotion&&settings.rainSpeed>0){
        trail.globalCompositeOperation='destination-out';trail.globalAlpha=1-Math.exp(-dt/(1.5+settings.trailPersistence/11));
        trail.fillStyle='#000';trail.fillRect(0,0,w,h);trail.globalCompositeOperation='source-over';
      }
      trail.lineCap='round';
      for(const s of this.field.segments){
        trail.globalAlpha=.16*s.strength;trail.strokeStyle='#fff';trail.lineWidth=Math.max(.65,s.r*h);
        trail.beginPath();trail.moveTo(s.x0*w,s.y0*h);trail.lineTo(s.x1*w,s.y1*h);trail.stroke();
      }
      trail.globalAlpha=1;
      const ctx=this.ctx;ctx.globalAlpha=1;ctx.fillStyle='#000';ctx.fillRect(0,0,w,h);
      if(settings.glassAmount<=0)return;
      ctx.drawImage(this.trails,0,0);
      for(const d of this.field.drops){
        const birth=.35+.65*clamp(d.age/.22,0,1);
        const r=d.r*h*birth,stretch=d.stretch||1;
        ctx.globalAlpha=d.strength;
        ctx.drawImage(this.sprite,d.x*w-r,d.y*h-r*stretch,r*2,r*2*stretch);
      }
      ctx.globalAlpha=1;
    }
  }
  root.RainField=RainField;root.GlassSurface=GlassSurface;
  if(typeof module!=='undefined')module.exports={RainField,GlassSurface};
})(typeof window!=='undefined'?window:globalThis);
