/* Local annotation interaction model. Data stays in memory, per original image. */
(function () {
  'use strict';
  const RY = { icon:(name,size)=>ic(({close:'x',edit:'pen',chevronLeft:'back',chevronRight:'right'})[name]||name,size), uid:prefix=>prefix+crypto.randomUUID(), toast, confirmDialog:k3AnnotationConfirm };
  const copy = value => JSON.parse(JSON.stringify(value));
  function bounds(mark) {
    if (mark.type === 'pen') {
      const xs = mark.points.map(p => p.x), ys = mark.points.map(p => p.y);
      return { x: Math.min(...xs), y: Math.min(...ys), w: Math.max(.012, Math.max(...xs) - Math.min(...xs)), h: Math.max(.012, Math.max(...ys) - Math.min(...ys)) };
    }
    const size = mark.size || .04;
    return { x: mark.x - size, y: mark.y - size, w: mark.type === 'text' ? Math.max(size * 2, mark.text.length * size * .7) : size * 2, h: size * 2 };
  }
  function draw(canvas, marks, selectedId) {
    const ctx = canvas.getContext('2d');
    const w = canvas.width, h = canvas.height;
    ctx.clearRect(0, 0, w, h);
    marks.forEach(mark => {
      ctx.strokeStyle = mark.color; ctx.fillStyle = mark.color;
      ctx.lineWidth = mark.width * w; ctx.lineCap = 'round'; ctx.lineJoin = 'round';
      if (mark.type === 'pen') {
        ctx.beginPath();
        mark.points.forEach((p, i) => { if (i) ctx.lineTo(p.x * w, p.y * h); else ctx.moveTo(p.x * w, p.y * h); });
        ctx.stroke();
      } else if (mark.type === 'check') {
        const x = mark.x * w, y = mark.y * h, size = mark.size * w;
        ctx.beginPath(); ctx.moveTo(x - size, y); ctx.lineTo(x - size * .3, y + size * .6); ctx.lineTo(x + size, y - size); ctx.stroke();
      } else {
        ctx.font = '600 ' + mark.size * w + 'px sans-serif';
        ctx.fillText(mark.text, mark.x * w, mark.y * h);
      }
      if (selectedId === mark.id) {
        const b = bounds(mark), pad = .012;
        ctx.save(); ctx.lineWidth = 1.5; ctx.strokeStyle = '#375d7c'; ctx.setLineDash([5, 4]);
        ctx.strokeRect((b.x - pad) * w, (b.y - pad) * h, (b.w + pad * 2) * w, (b.h + pad * 2) * h);
        ctx.setLineDash([]); ctx.fillStyle = '#fff';
        [[b.x-pad,b.y-pad],[b.x+b.w+pad,b.y-pad],[b.x-pad,b.y+b.h+pad],[b.x+b.w+pad,b.y+b.h+pad]].forEach(p => { ctx.fillRect(p[0]*w-5,p[1]*h-5,10,10); ctx.strokeRect(p[0]*w-5,p[1]*h-5,10,10); });
        ctx.restore();
      }
    });
  }
  function open(options) {
    const icon = RY.icon;
    let index = options.index || 0, tool = 'hand', color = '#b24e3d', width = .004;
    let marks = [], history = [], savedJson = '', selectedId = null, active = null;
    let zoom = 1, pan = { x: 0, y: 0 }, decoded = false;
    const pointers = new Map();
    let gesture = null;
    const layer = document.createElement('section');
    layer.className = 'studio-editor'; layer.setAttribute('role', 'dialog'); layer.setAttribute('aria-modal', 'true'); layer.setAttribute('aria-label', '在线批改'); layer.tabIndex = -1;
    layer.innerHTML = '<header class="editor-head"><span class="editor-name">在线批改</span><button class="editor-icon" data-undo aria-label="撤销">'+icon('undo',17)+'</button><button class="editor-icon" data-delete aria-label="删除所选批注" disabled>'+icon('trash',17)+'</button><button class="editor-save" data-save disabled>保存</button><button class="editor-icon" data-exit aria-label="关闭批改">'+icon('close',17)+'</button></header>' +
      '<div class="editor-tools" role="toolbar" aria-label="批注工具">' + [['hand','hand','拖动'],['select','cursor','选择批注'],['pen','pen','画笔'],['check','check','打勾'],['text','edit','文字']].map(t=>'<button class="editor-tool '+(t[0]==='hand'?'on':'')+'" data-tool="'+t[0]+'" aria-label="'+t[2]+'" title="'+t[2]+'" aria-pressed="'+(t[0]==='hand')+'">'+icon(t[1],18)+'</button>').join('') +
      ['#b24e3d','#305b42','#375d7c'].map((c,i)=>'<button class="editor-color '+(!i?'on':'')+'" data-color="'+c+'" style="--mark-color:'+c+'" aria-label="'+['红色','绿色','蓝色'][i]+'"></button>').join('')+'<input class="editor-width" aria-label="笔触粗细" type="range" min="2" max="12" value="4"></div>' +
      '<div class="editor-viewport"><div class="editor-paper"><img alt="作业原图"><canvas aria-label="在原图上批注"></canvas></div><div class="editor-zoom"><button data-zoom="out" aria-label="缩小">'+icon('zoomOut',17)+'</button><button data-zoom="in" aria-label="放大">'+icon('zoomIn',17)+'</button><button data-zoom="reset" aria-label="还原视图">'+icon('refresh',17)+'</button></div></div>'+
      '<footer class="editor-footer"><small class="editor-mode">拖动浏览 · 双指缩放</small><button class="editor-icon" data-prev aria-label="上一张">'+icon('chevronLeft',16)+'</button><span data-index></span><button class="editor-icon" data-next aria-label="下一张">'+icon('chevronRight',16)+'</button></footer>';
    const previousFocus = document.activeElement;
    document.body.append(layer); layer.focus();
    const image = layer.querySelector('img'), canvas = layer.querySelector('canvas'), paper = layer.querySelector('.editor-paper'), surface = layer.querySelector('.editor-viewport');
    const saveButton = layer.querySelector('[data-save]');
    const source = options.marksByImage || {};
    function dirty() { return JSON.stringify(marks) !== savedJson; }
    function redraw() { draw(canvas,marks,selectedId); saveButton.disabled = !dirty(); layer.querySelector('[data-undo]').disabled = !history.length; layer.querySelector('[data-delete]').disabled = !selectedId; }
    function snapshot() { history.push(copy(marks)); if(history.length > 60) history.shift(); }
    function transform() { paper.style.transform = 'translate('+pan.x+'px,'+pan.y+'px) scale('+zoom+')'; }
    function load() {
      decoded = false; selectedId = null; history = []; marks = copy(Array.isArray(source[index]) ? source[index] : []); savedJson = JSON.stringify(marks);
      zoom = 1; pan = {x:0,y:0}; transform();
      layer.querySelector('[data-index]').textContent = (index+1)+' / '+options.images.length;
      image.onload = function () {
        decoded = true; canvas.width = image.naturalWidth; canvas.height = image.naturalHeight;
        const maxHeight = surface.clientHeight - 36;
        const targetWidth = Math.min(surface.clientWidth - 44, 700, maxHeight * image.naturalWidth / image.naturalHeight);
        paper.style.width = Math.max(120,targetWidth)+'px'; redraw();
      };
      image.src = options.images[index]; redraw();
    }
    function point(e) { const r=canvas.getBoundingClientRect();return {x:(e.clientX-r.left)/r.width,y:(e.clientY-r.top)/r.height}; }
    function newMark(type,p) { return {id:RY.uid('mark'),createdAt:new Date().toISOString(),batchId:batchId,type:type,x:p.x,y:p.y,color:color,width:width,size:.035}; }
    const batchId = RY.uid('batch');
    function guard(action) {
      if (!dirty()) { action(); return; }
      RY.confirmDialog({title:'放弃未保存的批注？',message:'当前图片的修改还没有保存。',confirmText:'放弃修改',danger:true,onConfirm:action});
    }
    function exit() { layer.remove();document.removeEventListener('keydown',keys);if(previousFocus?.isConnected)previousFocus.focus();if(options.onClose)options.onClose(index); }
    layer.querySelector('[data-exit]').onclick = ()=>guard(exit);
    layer.querySelector('[data-prev]').onclick = ()=>guard(()=>{index=(index-1+options.images.length)%options.images.length;load();});
    layer.querySelector('[data-next]').onclick = ()=>guard(()=>{index=(index+1)%options.images.length;load();});
    saveButton.onclick = function () {
      source[index] = copy(marks); savedJson = JSON.stringify(marks); redraw();
      if(options.onSave)options.onSave(index,copy(marks)); RY.toast('当前图片的批注已保存','ok');
    };
    layer.querySelector('[data-undo]').onclick = ()=>{if(history.length){marks=history.pop();selectedId=null;redraw();}};
    layer.querySelector('[data-delete]').onclick = ()=>{if(selectedId){snapshot();marks=marks.filter(m=>m.id!==selectedId);selectedId=null;redraw();}};
    layer.querySelectorAll('[data-tool]').forEach(button=>button.onclick=()=>{
      tool=button.dataset.tool;selectedId=null;
      layer.querySelectorAll('[data-tool]').forEach(b=>{b.classList.toggle('on',b===button);b.setAttribute('aria-pressed',String(b===button));});
      layer.querySelector('.editor-mode').textContent = {hand:'拖动浏览 · 双指缩放',select:'点选批注 · 拖动或缩放',pen:'在原图上书写',check:'点击添加勾选',text:'点击添加文字'}[tool];redraw();
    });
    layer.querySelectorAll('[data-color]').forEach(button=>button.onclick=()=>{color=button.dataset.color;layer.querySelectorAll('[data-color]').forEach(b=>b.classList.toggle('on',b===button));});
    layer.querySelector('.editor-width').oninput=e=>{width=+e.target.value/1000;};
    layer.querySelectorAll('[data-zoom]').forEach(button=>button.onclick=()=>{const direction=button.dataset.zoom;if(direction==='reset'){zoom=1;pan={x:0,y:0};}else zoom=Math.max(.5,Math.min(4,zoom*(direction==='in'?1.2:1/1.2)));transform();});
    surface.addEventListener('wheel',e=>{e.preventDefault();zoom=Math.max(.5,Math.min(4,zoom*(e.deltaY<0?1.1:1/1.1)));transform();},{passive:false});
    canvas.addEventListener('pointerdown',e=>{
      if(!decoded)return;
      e.preventDefault();canvas.setPointerCapture(e.pointerId);pointers.set(e.pointerId,{x:e.clientX,y:e.clientY});
      const p=point(e);
      if(tool==='hand') {
        if(pointers.size===2){const a=Array.from(pointers.values());gesture={distance:Math.hypot(a[0].x-a[1].x,a[0].y-a[1].y),zoom:zoom};}
        active={type:'pan',x:e.clientX,y:e.clientY,pan:{...pan}};return;
      }
      if(tool==='select'){
        const chosen=marks.find(m=>m.id===selectedId);
        if(chosen){const b=bounds(chosen),r=canvas.getBoundingClientRect();const corners=[[b.x-.012,b.y-.012],[b.x+b.w+.012,b.y-.012],[b.x-.012,b.y+b.h+.012],[b.x+b.w+.012,b.y+b.h+.012]];const corner=corners.find(c=>Math.hypot((p.x-c[0])*r.width,(p.y-c[1])*r.height)<18);if(corner){snapshot();active={type:'scale',mark:chosen,original:copy(chosen),anchor:{x:b.x+b.w/2,y:b.y+b.h/2},point:p};return;}}
        selectedId=null;
        for(let i=marks.length-1;i>=0;i--){const b=bounds(marks[i]);if(p.x>=b.x-.02&&p.x<=b.x+b.w+.02&&p.y>=b.y-.02&&p.y<=b.y+b.h+.02){selectedId=marks[i].id;snapshot();active={type:'move',mark:marks[i],original:copy(marks[i]),point:p};break;}}
        redraw();return;
      }
      if(tool==='text'){
        const input=document.createElement('input');input.className='editor-text';input.placeholder='输入批注，回车保存';input.setAttribute('aria-label','批注文字');input.style.left=Math.min(e.clientX,innerWidth-290)+'px';input.style.top=Math.min(e.clientY,innerHeight-80)+'px';layer.append(input);input.focus();
        let committed=false;
        const commit=()=>{if(committed)return;committed=true;if(input.value.trim()){snapshot();const mark=newMark('text',p);mark.text=input.value.trim();marks.push(mark);redraw();}input.remove();};
        input.onkeydown=event=>{event.stopPropagation();if(event.key==='Enter')commit();if(event.key==='Escape'){committed=true;input.remove();}};input.onblur=commit;return;
      }
      snapshot();const mark=newMark(tool,p);if(tool==='pen'){mark.points=[p];active={type:'pen',mark:mark};}marks.push(mark);redraw();
    });
    canvas.addEventListener('pointermove',e=>{
      if(!pointers.has(e.pointerId))return;pointers.set(e.pointerId,{x:e.clientX,y:e.clientY});
      if(tool==='hand'&&pointers.size===2&&gesture){const a=Array.from(pointers.values());zoom=Math.max(.5,Math.min(4,gesture.zoom*Math.hypot(a[0].x-a[1].x,a[0].y-a[1].y)/gesture.distance));transform();return;}
      if(!active)return;
      if(active.type==='pan'){pan={x:active.pan.x+e.clientX-active.x,y:active.pan.y+e.clientY-active.y};transform();return;}
      const p=point(e);
      if(active.type==='pen')active.mark.points.push(p);
      if(active.type==='move'){
        const dx=p.x-active.point.x,dy=p.y-active.point.y;
        if(active.mark.type==='pen')active.mark.points=active.original.points.map(q=>({x:q.x+dx,y:q.y+dy}));else{active.mark.x=active.original.x+dx;active.mark.y=active.original.y+dy;}
      }
      if(active.type==='scale'){
        const anchor=active.anchor,ratio=Math.max(.2,Math.min(5,Math.hypot(p.x-anchor.x,p.y-anchor.y)/Math.hypot(active.point.x-anchor.x,active.point.y-anchor.y)));
        if(active.mark.type==='pen')active.mark.points=active.original.points.map(q=>({x:anchor.x+(q.x-anchor.x)*ratio,y:anchor.y+(q.y-anchor.y)*ratio}));else{active.mark.x=anchor.x+(active.original.x-anchor.x)*ratio;active.mark.y=anchor.y+(active.original.y-anchor.y)*ratio;active.mark.size=active.original.size*ratio;}active.mark.width=active.original.width*ratio;
      }
      redraw();
    });
    function pointerEnd(e){pointers.delete(e.pointerId);active=null;gesture=null;}
    canvas.addEventListener('pointerup',pointerEnd);canvas.addEventListener('pointercancel',pointerEnd);
    function keys(e){if(layer.querySelector('input.editor-text'))return;if(document.querySelector('.k3-confirm'))return;if(e.key==='Escape')guard(exit);if((e.ctrlKey||e.metaKey)&&e.key==='z'){e.preventDefault();layer.querySelector('[data-undo]').click();}if(e.key==='Tab'){const controls=Array.from(layer.querySelectorAll('button,input')).filter(b=>!b.disabled);if(e.shiftKey&&document.activeElement===controls[0]){e.preventDefault();controls.at(-1).focus();}else if(!e.shiftKey&&document.activeElement===controls.at(-1)){e.preventDefault();controls[0].focus();}}}
    document.addEventListener('keydown',keys);load();
  }
  window.K3Annotation={open:open,draw:draw};
})();

function k3AnnotationConfirm({title,message,confirmText,onConfirm}){
  if(document.querySelector('.k3-confirm'))return;
  const layer=document.createElement('div');layer.className='k3-confirm';layer.setAttribute('role','alertdialog');layer.setAttribute('aria-modal','true');
  layer.innerHTML=`<div class="card"><h3>${esc(title)}</h3><p>${esc(message)}</p><div class="k3-manage"><button class="btn btn-ghost" data-cancel>继续编辑</button><button class="btn btn-danger-soft" data-confirm>${esc(confirmText)}</button></div></div>`;
  document.body.append(layer);layer.querySelector('[data-cancel]').focus();
  layer.querySelector('[data-cancel]').onclick=()=>layer.remove();
  layer.querySelector('[data-confirm]').onclick=()=>{layer.remove();onConfirm();};
  layer.onkeydown=e=>{e.stopPropagation();if(e.key==='Escape')layer.remove();if(e.key==='Tab'){e.preventDefault();const buttons=Array.from(layer.querySelectorAll('button'));buttons[(buttons.indexOf(document.activeElement)+1)%buttons.length].focus();}};
}
