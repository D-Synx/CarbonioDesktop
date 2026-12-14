import * as ort from './ort.wasm.min.mjs';
import {Tokenizer} from './tokenizers.min.mjs';

const root='https://huggingface.co/meetfranz/franz-models/resolve/f2ae761b30dbbc0d8249d61f099ca7e68db42d5a/email-classifier/';
const cacheName='carbonio-franz-f2ae761-v1';
const files=['model_quantized.onnx','tokenizer.json','tokenizer_config.json'];
let model, tokenizer;
ort.env.wasm.numThreads=1;
ort.env.wasm.wasmPaths=new URL('./',import.meta.url).href;

export async function activate() {
  if(model)return;
  const cache=await caches.open(cacheName);
  const responses=await Promise.all(files.map(name=>cache.match(root+name)));
  if(responses.some(r=>!r))throw Error('Télécharge Franz depuis le catalogue.');
  tokenizer=new Tokenizer(await responses[1].json(),await responses[2].json());
  model=await ort.InferenceSession.create(await responses[0].arrayBuffer(),{executionProviders:['wasm']});
}

export async function install(signal,progress) {
  const cache=await caches.open(cacheName);
  for(const name of files){
    signal.throwIfAborted();
    if(await cache.match(root+name))continue;
    progress('Téléchargement de Franz · '+name);
    const response=await fetch(root+name,{signal,credentials:'omit',referrerPolicy:'no-referrer'});
    if(!response.ok)throw Error('Fichier Franz inaccessible : '+name);
    await cache.put(root+name,response);
  }
  signal.throwIfAborted();
  progress('Vérification du classifieur…');
  await activate();
}

export async function priority(mail) {
  await activate();
  const text=(mail.subject||'')+'\n'+(mail.content||'').slice(0,2000);
  const {ids}=tokenizer.encode(text);
  if(ids.length>512) ids.splice(511,ids.length-512);
  const feeds={};
  for(const name of model.inputNames){
    const values=name==='input_ids'?ids:ids.map(()=>name==='attention_mask'?1:0);
    feeds[name]=new ort.Tensor('int64',BigInt64Array.from(values,BigInt),[1,ids.length]);
  }
  const output=await model.run(feeds);
  const scores=output[model.outputNames[0]].data;
  if(scores.length!==8)throw Error('Sortie du classifieur inattendue.');
  // Sigmoid(logit) >= 0.5 is equivalent to logit >= 0.
  if(scores[0]>=0)return 'À traiter aujourd’hui';
  return scores[1]>=0 || scores[2]>=0 || scores[3]>=0 ? 'Action à prévoir' : 'Pour information';
}

if(typeof DedicatedWorkerGlobalScope!=='undefined' && self instanceof DedicatedWorkerGlobalScope){
  self.onmessage=async({data})=>{
    try{self.postMessage({priority:await priority(data)});}
    catch(e){self.postMessage({error:e.message});}
  };
}
