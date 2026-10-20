/* Student-scoped upload lifecycle, used by family and assistant layouts. */
function procRow(p){
  const labels={run:'待系统处理',review:'待老师确认',err:'处理失败',ret:'已退回'};
  return `<div class="proc pressable" data-rec="${p.id}"><span class="proc-thumb">${ic(p.state==='ret'?'back':p.state==='err'?'alert':'image',18)}</span><div class="proc-main"><div class="proc-t">${esc(p.title)}</div><div class="proc-s">${labels[p.state]} · ${p.time||'刚刚'}</div>${p.state==='ret'?`<div class="proc-s ret">${esc(p.reason||p.text)}</div>`:''}</div><button class="btn btn-ghost btn-sm" data-act="record" data-id="${p.id}">详情</button></div>`;
}
function rHome(){
  const list=REC.list();
  return `<section class="sec">${PORTAL.key==='assistant'?k3StudentChips():''}<div class="sec-head"><span class="sec-title">上传记录</span><button class="btn btn-primary btn-sm" data-goto="upload">${ic('camera',14)} 拍照上传</button></div><div class="card">${list.length?list.map(procRow).join(''):emptyCard('image','当前学生暂无上传记录')}</div></section>`;
}
function k3Resubmit(id){
  const p=REC.list().find(r=>r.id===id);if(!p||p.state!=='ret')return;
  p.state='run';p.text='等待系统处理';closeSheet();render(true);toast('已再次提交，等待系统处理');
}
function openRecord(id,idx=0){
  const p=REC.list().find(r=>r.id===id);if(!p)return;
  const count=p.imgs||1;idx=Math.max(0,Math.min(idx,count-1));
  const editable=p.state==='ret',labels={run:'待系统处理',review:'待老师确认',err:'处理失败',ret:'已退回'};
  openSheet({title:'上传记录详情',body:`<div class="iv" style="${thumbStyle(2,idx)}">${ic('image',40)}<span class="cnt">${idx+1} / ${count}</span>${editable?'<button class="del-img" id="rdDelImg">删除此图</button>':''}</div><div class="d-thumbs">${Array.from({length:count},(_,i)=>`<button class="d-thumb ${i===idx?'on':''}" data-image="${i}" style="${thumbStyle(2,i)}" aria-label="第 ${i+1} 张"></button>`).join('')}</div><div class="d-label">${esc(p.title)} · ${labels[p.state]}</div>${editable?`<div class="note-box warn">退回原因：${esc(p.reason||p.text||'请补拍完整清晰的图片')}</div>`:p.state==='err'?'<div class="note-box bad">图片处理失败，请重新拍照上传。</div>':`<div class="note-box info">${labels[p.state]}，当前不可修改。</div>`}`,foot:editable?'<button class="btn btn-danger-soft" id="rdDel">删除记录</button><button class="btn btn-ghost" id="rdApp">追加图片</button><button class="btn btn-primary" id="rdRe">再次提交</button>':p.state==='err'?'<button class="btn btn-primary btn-block" id="rdRetry">重新上传</button>':''});
  $$('#sheetBody [data-image]').forEach(b=>b.onclick=()=>openRecord(id,+b.dataset.image));
  if(editable){
    $('#rdRe').onclick=()=>k3Resubmit(id);
    $('#rdApp').disabled=count>=9;
    $('#rdApp').onclick=()=>openAppend({title:p.title,imgs:count,max:9,back:()=>openRecord(id,idx),onDone:n=>{p.imgs=count+n;render(true);openRecord(id,idx);}});
    const remove=last=>openConfirm({title:'确认删除',desc:last?'删除最后一张图片会同时删除这条上传记录。':'删除后无法恢复，是否继续？',danger:true,okText:'删除',onCancel:()=>openRecord(id,idx),onOk:()=>{if(last){REC.remove(id);closeSheet();render(true);}else{p.imgs--;render(true);openRecord(id,Math.min(idx,p.imgs-1));}}});
    $('#rdDelImg').onclick=()=>remove(count===1);
    $('#rdDel').onclick=()=>openConfirm({title:'删除上传记录',desc:'删除后无法恢复，是否继续？',danger:true,okText:'删除',onCancel:()=>openRecord(id,idx),onOk:()=>{REC.remove(id);closeSheet();render(true);}});
  }
  const retry=$('#rdRetry');if(retry)retry.onclick=()=>{closeSheet();k3Reupload();};
}
function openAppend({title,imgs,max,back,onDone}){
  let count=0;const room=Math.min(9,Math.max(0,max-imgs));
  openSheet({title:'追加图片',body:`<p class="d-text">${esc(title)} · 已有 ${imgs} 张，本次最多 ${room} 张</p><div class="up-grid" id="apGrid"></div><button class="btn btn-ghost btn-block" id="apAdd">${ic('camera',18)} 模拟拍照</button><p class="f-hint">追加后仍为已退回，请核对图片后再次提交。</p>`,foot:'<button class="btn btn-ghost" id="apBack">返回</button><button class="btn btn-primary" id="apOk" disabled>确认追加</button>'});
  $('#apBack').onclick=back||closeSheet;
  $('#apAdd').disabled=!room;
  $('#apAdd').onclick=()=>{if(count>=room)return;count++;$('#apGrid').insertAdjacentHTML('beforeend',`<div class="up-tile" style="${thumbStyle(2,count)}">${ic('image',22)}</div>`);$('#apOk').disabled=false;$('#apOk').textContent=`追加 ${count} 张`;$('#apAdd').disabled=count>=room;};
  $('#apOk').onclick=()=>{if(!count)return;closeSheet();if(onDone)onDone(count);};
}
// The student site uploads on 错题; the assistant keeps its own 代传 destination.
function k3UploadTab(){ return PORTAL.key==='parent'?'mistake':'upload'; }
// Already on 错题 the hash cannot change, so bring the camera card into view instead.
function k3Reupload(){
  if(state.tab!==k3UploadTab()){go(k3UploadTab());return;}
  const cam=$('#camBig');if(cam){cam.scrollIntoView({block:'center',behavior:'smooth'});cam.focus({preventScroll:true});}
}
function rCapture(){
  const family=PORTAL.key==='parent';
  const hero=`<section class="sec">${family?'':k3StudentChips()}<div class="card up-hero"><button class="up-cam" id="camBig" aria-label="模拟拍照">${ic('camera',30)}</button><div class="up-title">${family?'拍下错题 · 试卷、作业、错题本都可以':`为 ${esc(state.upStu)} 拍错题`}</div><div class="up-sub">每批最多 9 张 · 单张不超过 15 MB</div><div class="up-alt"><button class="btn btn-ghost btn-sm" id="albumBtn">${ic('image',14)} 从相册选择</button></div><input type="file" id="uploadFiles" accept="image/*" multiple hidden></div></section>`;
  // On 错题 the selection appears only once there is something to upload.
  if(family&&!upTiles.length&&!upRunning)return hero;
  return hero+`<section class="sec"><div class="sec-head"><span class="sec-title">已选图片</span><span class="sec-sub">${upTiles.length} / 9</span><button class="sec-more" id="clearTiles" ${upRunning?'disabled':''}>清空</button></div><div class="card" style="padding:16px"><div class="up-grid">${upTiles.map((t,i)=>`<div class="up-tile" style="${thumbStyle(2,i)}">${t.url?`<img src="${t.url}" alt="所选图片" style="width:100%;height:100%;object-fit:cover">`:ic('image',24)}${upRunning?'':`<button class="del" data-del="${t.id}" aria-label="移除图片">✕</button>`}</div>`).join('')}</div><p class="f-hint" id="uploadStatus" aria-live="polite">${upRunning?'图片传输中…':'选择图片后开始上传'}</p><button class="btn btn-primary btn-block" id="startUp" ${upRunning||!upTiles.length?'disabled':''}>${upRunning?'上传中…':'开始上传'}</button></div></section>`;
}
function rProcessing(){
  const list=REC.list();
  return `<section class="sec" id="processingSection"><div class="sec-head"><span class="sec-title">处理中</span><span class="sec-sub">${list.length} 条</span></div>${list.length?`<div class="card">${list.map(procRow).join('')}</div>`:'<p class="f-hint" data-processing-empty>暂无处理中的图片，上传后会显示在这里。</p>'}</section>`;
}
function rUpload(){
  return rCapture()+`<section class="sec"><div class="sec-head"><span class="sec-title">当前学生的上传记录</span><button class="sec-more" data-goto="home">查看记录</button></div><div class="card">${REC.list().map(procRow).join('')}</div></section>`;
}
function bindUpload(root){
  $('#camBig').onclick=()=>{if(upRunning||upTiles.length>=9)return;upTiles.push({id:'t'+(++tileSeq),imgs:1});render(true);};
  $('#albumBtn').onclick=()=>{if(!upRunning)$('#uploadFiles').click();};
  $('#uploadFiles').onchange=async e=>{
    const student=PORTAL.key==='parent'?state.child:state.upStu;
    for(const file of e.target.files){
      if((PORTAL.key==='parent'?state.child:state.upStu)!==student||upRunning)break;
      if(upTiles.length>=9){toast('每批最多 9 张','err');break;}
      if(!file.type.startsWith('image/')||file.size>15*1024*1024){toast('请选择不超过 15 MB 的图片','err');continue;}
      const bytes=await file.arrayBuffer();
      const hash=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',bytes)),n=>n.toString(16).padStart(2,'0')).join('');
      if((PORTAL.key==='parent'?state.child:state.upStu)!==student||upRunning)break;
      if(upTiles.some(t=>t.hash===hash)||k3UploadedHashes.has(student+hash)){toast('已跳过重复图片','err');continue;}
      upTiles.push({id:'t'+(++tileSeq),hash,url:URL.createObjectURL(file)});
    }
    render(true);
  };
  const clear=$('#clearTiles');if(clear)clear.onclick=()=>{if(!upRunning){upTiles=[];render(true);}};
  root.querySelectorAll('[data-del]').forEach(b=>b.onclick=()=>{upTiles=upTiles.filter(t=>t.id!==b.dataset.del);render(true);});
  const start=$('#startUp');if(start)start.onclick=()=>{
    if(upRunning||!upTiles.length)return;upRunning=true;
    const student=PORTAL.key==='parent'?state.child:state.upStu, draft=[...upTiles];render(true);
    setTimeout(()=>{
      const p={id:'upload'+Date.now(),title:`上传图片 · ${draft.length} 张`,imgs:draft.length,state:'run',text:'等待系统处理',time:'刚刚',child:student,stu:student};
      (PORTAL.key==='parent'?DB.processing:DB.records).unshift(p);
      draft.forEach(t=>{if(t.hash)k3UploadedHashes.add(student+t.hash);if(t.url)URL.revokeObjectURL(t.url);});
      upTiles=[];upRunning=false;render(true);toast('上传完成，等待系统处理');
    },650);
  };
}
const k3UploadedHashes=new Set();
