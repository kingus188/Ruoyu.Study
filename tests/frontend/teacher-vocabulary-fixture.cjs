// Isolated browser fixture for the actual Teacher components and catalog composable.
// It serves synthetic BFF responses on a dynamic loopback port and never proxies services.
const fs = require('node:fs')
const os = require('node:os')
const path = require('node:path')
const { pathToFileURL } = require('node:url')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const frontend = path.join(root, 'src/teacher_portal/frontend')
const portalRequire = createRequire(path.join(frontend, 'package.json'))
const temp = fs.mkdtempSync(path.join(os.tmpdir(), 'teacher-vocabulary-fixture-'))
const requests = []
let scenario = 'success'
let plan = { id: 'plan-1', studentId: 'student-1', bookId: 'book-1', unitIds: [], dailyNewWords: 20, controller: 'Teacher', status: 'Active', version: 7 }
const books = [{ id: 'book-1', bookName: 'fixture-book' }, { id: 'book-2', bookName: 'fixture-other-book' }]
const units = [
  { id: 'unit-1', number: 1, title: 'fixture-unit', wordCount: 5, meaningCount: 6 },
  { id: 'unit-2', number: 2, title: null, wordCount: 7, meaningCount: 8 },
  { id: 'unit-3', number: 3, title: '', wordCount: 9, meaningCount: 10 },
  { id: 'unit-4', number: 4, title: '  ', wordCount: 11, meaningCount: 12 },
]
fs.writeFileSync(path.join(temp, 'auth.ts'), `import { ref } from 'vue';
const students = ref([{id:'student-1',name:'Fixture student'}]); const teacherSubjects = ref([3]);
export const useAuth = () => ({students,teacherSubjects,apiFetch:(url,init)=>fetch(url,init)});`)
fs.writeFileSync(path.join(temp, 'enum.ts'), `import { ref } from 'vue'; export const useEnumOptions=()=>({enumOptions:ref({subjects:[]})});`)
fs.writeFileSync(path.join(temp, 'homework.ts'), `export const useHomework=()=>({});`)
fs.writeFileSync(path.join(temp, 'toast.ts'), `export const useToast=()=>({showToast:()=>{}});`)
fs.writeFileSync(path.join(temp, 'App.vue'), `<script setup>
import { ref } from 'vue';
import Create from ${JSON.stringify(path.join(frontend, 'src/components/CreateTaskModal.vue'))};
import Detail from ${JSON.stringify(path.join(frontend, 'src/components/VocabPlanDetailModal.vue'))};
const create=ref(false), detail=ref(false);
</script><template><button @click="create=true">Open create</button><button @click="detail=true">Open detail</button>
<Create :visible="create" @close="create=false"/><Detail :visible="detail" plan-id="plan-1" @close="detail=false"/></template>`)
fs.writeFileSync(path.join(temp, 'main.ts'), `import {createApp} from 'vue'; import App from './App.vue'; import ${JSON.stringify(path.join(frontend,'src/styles/global.css'))}; createApp(App).mount('#app');`)
async function main() {
  const { createServer } = await import(pathToFileURL(portalRequire.resolve('vite')).href)
  const { default: vue } = await import(pathToFileURL(portalRequire.resolve('@vitejs/plugin-vue')).href)
  const fixture = {
    name: 'teacher-vocabulary-fixture',
    configureServer(server) {
      server.middlewares.use(async (req, res, next) => {
        const pathname = new URL(req.url, 'http://fixture').pathname
        const json = data => { res.setHeader('Content-Type','application/json'); res.end(JSON.stringify(data)) }
        if (pathname === '/') {
          res.setHeader('Content-Type','text/html; charset=utf-8')
          res.end(await server.transformIndexHtml('/', `<div id="app"></div><script type="module" src="/@fs${temp}/main.ts"></script>`)); return
        }
        if (pathname === '/__evidence') { json({scenario,requests}); return }
        if (!pathname.startsWith('/api/') && pathname !== '/__control') { next(); return }
        let raw=''; for await(const chunk of req) raw+=chunk
        const body=raw?JSON.parse(raw):undefined
        if(pathname==='/__control') {scenario=body.scenario;json({scenario});return}
        requests.push({path:pathname,method:req.method,body})
        if(pathname.endsWith('/catalog/books')) {json({success:scenario!=='failure',data:{books:scenario==='empty'?[]:books}});return}
        let data
        if(pathname.endsWith('/units')) data={units:scenario==='empty'?[]:units}
        else if(pathname.endsWith('/batch-get')) data={plans:[plan]}
        else if(pathname.endsWith('/plan')) data={active:null,latestFinished:null}
        else if(pathname.endsWith('/assign')) data={operationId:body.operationId,results:[{studentId:'student-1',studentName:'Fixture student',status:'created'}]}
        else {plan={...plan,...body};data=plan}
        json({success:true,data})
      })
    },
  }
  const port = await new Promise(resolve => {
    const probe = require('node:net').createServer();
    probe.listen(0, '127.0.0.1', () => { const port = probe.address().port; probe.close(() => resolve(port)) });
  })
  const server = await createServer({configFile:false,root:frontend,plugins:[fixture,vue()],resolve:{alias:[
    {find:'@/composables/useAuth',replacement:path.join(temp,'auth.ts')},
    {find:'@/composables/useEnumOptions',replacement:path.join(temp,'enum.ts')},
    {find:'@/composables/useHomework',replacement:path.join(temp,'homework.ts')},
    {find:'@shared/composables/useToast',replacement:path.join(temp,'toast.ts')},
    {find:'@',replacement:path.join(frontend,'src')},
    {find:'@shared',replacement:path.join(root,'src/ruoyu.common/frontend/shared')},
    {find:'vue',replacement:portalRequire.resolve('vue/dist/vue.runtime.esm-bundler.js')},
  ]},server:{host:'127.0.0.1',port,strictPort:true,fs:{allow:[root,temp]}}})
  await server.listen()
  console.log(`Fixture: http://127.0.0.1:${server.httpServer.address().port}`)
  const close=async()=>{await server.close();fs.rmSync(temp,{recursive:true,force:true});process.exit(0)}
  process.on('SIGINT',close);process.on('SIGTERM',close)
}
main().catch(error=>{console.error(error.message);fs.rmSync(temp,{recursive:true,force:true});process.exitCode=1})
