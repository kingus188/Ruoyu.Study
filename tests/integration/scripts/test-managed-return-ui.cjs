const fs=require('fs'), vm=require('vm'), assert=require('node:assert/strict');
const path=require('node:path');
const root=path.resolve(__dirname,'../../..');
const evidence=process.argv[2];
if(!evidence) throw new Error('Usage: node tests/integration/scripts/test-managed-return-ui.cjs <BFF evidence directory> [frontend dependency directory]');
const deps=process.argv[3] ?? path.join(root,'src/teacher_portal/frontend');
const compiler=require(require.resolve('@vue/compiler-sfc',{paths:[deps]}));
const ts=require(require.resolve('typescript',{paths:[deps]}));
const vue=require(require.resolve('vue',{paths:[deps]}));
const descriptor=compiler.parse(fs.readFileSync(root+'/src/ruoyu.common/frontend/shared/components/data/ReviewDetail.vue','utf8')).descriptor;
const compiled=compiler.compileScript(descriptor,{id:'managed-return-regression'}).content;
const code=ts.transpileModule(compiled,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText;
(async()=>{
 for(const completed of [false,true]) {
 const events=[],toasts=[],calls=[]; const response=JSON.parse(fs.readFileSync(path.join(evidence,(completed?'completed':'pending')+'.json'),'utf8'));
 const modules={vue:{...vue,watch:()=>{},onMounted:()=>{},onUnmounted:()=>{}},'@/composables/useAuth':{useAuth:()=>({apiFetch:async(url,opts)=>{calls.push({url,body:JSON.parse(opts.body)});return {json:async()=>response}}})},'@shared/composables/useStudentContext':{useStudentContext:()=>({currentStudentId:vue.ref('student')})},'@/composables/useEnumOptions':{useEnumOptions:()=>({enumOptions:vue.ref({subjects:[],grades:[]})})},'@shared/composables/useToast':{useToast:()=>({showToast:(...args)=>toasts.push(args)})},'@/composables/useReanalyzePolling':{useReanalyzePolling:()=>({onJobDone:()=>()=>{},getStatusForItem:()=>null})},'@/types':{toReanalyzeUiStatus:()=>null},'@shared/utils/record':{},'@shared/utils/url':{resolveImageUrl:p=>p}};
 const context={exports:{},require:n=>modules[n]??{},console,setTimeout,clearTimeout}; vm.runInNewContext(code,context);
 const setup=context.exports.default.setup({visible:true,itemId:'item-1'},{expose:()=>{},emit:(...e)=>events.push(e)});
 setup.detail.value={id:'item-1'};setup.editSubject.value=1;setup.editGrade.value=7;setup.editRootCause.value='Cause';
 await setup.submitReview(3,'Reason');
 assert.equal(calls.length,1);assert.equal(calls[0].url,'/api/mistake/review-item');assert.equal(calls[0].body.returnReason,'Reason');
 assert.equal(setup.isSubmitting.value,false);
 assert.deepEqual(JSON.parse(JSON.stringify(events)),completed?[['reviewed'],['close']]:[]);
 assert.deepEqual(JSON.parse(JSON.stringify(toasts)),completed?[['已退回','success']]:[['退回处理中，请稍后重试','warning']]);
 console.log('Actual compiled ReviewDetail '+(completed?'Completed':'pending')+' passed');
 }
})().catch(e=>{console.error(e);process.exitCode=1});
