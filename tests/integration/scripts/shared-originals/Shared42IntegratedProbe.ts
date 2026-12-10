import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { serve } from '@hono/node-server';
import { MockLanguageModelV4 } from 'ai/test';
import { openAgentDatabase } from '../../src/infra/db/agent.database';
import { ConversationRepository } from '../../src/modules/tutoring/conversation.repository';
import { createApp } from '../../src/app';
import type { LanguageModelV4StreamPart } from '@ai-sdk/provider';

const dir = process.env.SHARED42_DIR!;
const png = readFileSync(join(dir, 'image'), 'utf8');
const usage = {inputTokens:{total:1,noCache:1,cacheRead:0,cacheWrite:0},outputTokens:{total:1,text:1,reasoning:0}};
const finish = (unified:'stop'|'tool-calls'):LanguageModelV4StreamPart => ({type:'finish', finishReason:{unified,raw:unified},usage});
let calls = 0;
let issued = false;
const model = new MockLanguageModelV4({doStream: async ({prompt}) => {
  const rendered = JSON.stringify(prompt), parts:LanguageModelV4StreamPart[] = [];
  // The mock only answers if the actual inference input contains the original image.
  if (!rendered.includes(png)) throw new Error('model did not receive the fixture image');
  ++calls;
  const lastUser = JSON.stringify(prompt.filter(m=>m.role==='user').at(-1));
  const save = lastUser?.includes('存入错题本');
  if (save && !issued) {
    issued = true;
    parts.push({type:'tool-call',toolCallId:'probe-save',toolName:'save_mistake',input:'{"imageIndex":0}'},finish('tool-calls'));
  } else {
    if (save && !prompt.some(m => m.role === 'tool' && m.content.some(p => p.type === 'tool-result' && p.toolName === 'save_mistake' && (p.output.type === 'error-text' || p.output.type === 'error-json')))) {
      throw new Error('save_mistake did not return a tool failure');
    }
    const answer = save ? 'probe-save-rejected' : 'probe-image-ok';
    parts.push({type:'text-start',id:'t'},{type:'text-delta',id:'t',delta:answer},{type:'text-end',id:'t'},finish('stop'));
  }
  writeFileSync(join(dir,'model-count'),String(calls));
  return {stream:new ReadableStream({start(controller){for(const part of parts) controller.enqueue(part); controller.close();}})};
}});
const db = openAgentDatabase(join(dir,'agent.sqlite'));
let app:ReturnType<typeof createApp> | undefined;
const server = serve({hostname:'127.0.0.1',port:0,fetch:async request=>{
  app ??= createApp({model,conversations:new ConversationRepository(db),learningUrl:new URL('/api/ai-tutor/learning/',readFileSync(join(dir,'portal-url'),'utf8')).href});
  return app.fetch(request);
}},address=>writeFileSync(join(dir,'node-url'),`http://127.0.0.1:${address.port}/`));
process.on('SIGTERM',()=>server.close(()=>{db.close();process.exit(0);}));
