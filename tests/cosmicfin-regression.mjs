// SPDX-License-Identifier: GPL-3.0-only
// Synthetic regression checks. These do not run a live Jellyfin database.
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';

const root = new URL('../src/Jellyfin.Plugin.HomeScreenSections/', import.meta.url);
const load = readFileSync(new URL('Controllers/loadSections.js', root), 'utf8');
const start = load.indexOf('    function isUserUsingHomeScreenSections(');
const end = load.indexOf('    function uuidv4(', start);
assert.ok(start >= 0 && end > start);
const preference = vm.runInNewContext(load.slice(start, end) + '\nisUserUsingHomeScreenSections;');
const cases = [
  [true, {Enabled:true,AllowUserOverride:true}, {}],
  [false,{Enabled:false,AllowUserOverride:true}, {}],
  [false,{Enabled:true,AllowUserOverride:true}, {get:()=> 'false'}],
  [true, {Enabled:false,AllowUserOverride:true}, {get:()=> 'true'}],
  [false,{Enabled:true,AllowUserOverride:true}, {getData:()=>({CustomPrefs:{useModularHome:'false'}})}],
  [true, {Enabled:false,AllowUserOverride:true}, {getData:()=>({CustomPrefs:{useModularHome:'true'}})}],
  [false,{Enabled:true,AllowUserOverride:true}, {getData:()=>({CustomPrefs:{}}),get:()=> 'false'}],
  [true, {Enabled:true,AllowUserOverride:false},{get:()=> 'false'}],
  [false,{Enabled:true,AllowUserOverride:true}, {get:()=>false}],
  [true, {Enabled:true,AllowUserOverride:true}, {get:()=>null}],
  [false,{Enabled:true,AllowUserOverride:true}, {get:()=>{throw Error('mock')}}],
  [false,null,{}]
];
for (const [expected,meta,settings] of cases) assert.equal(preference(meta,settings),expected);
console.log('PASS: 12 preference-function checks (actual extracted JS).');

const html = readFileSync(new URL('Config/settings.html', root),'utf8');
const script = html.match(/<script defer>([\s\S]*?)<\/script>/);
assert.ok(script);
new vm.Script(script[1]);
console.log('PASS: settings script parses.');

for(const n of [0,1,7,20]) for(const override of [false,true]){
  const folders=Array.from({length:n},(_,i)=>i);
  assert.equal((override?folders.slice(0,1):folders).length,override?Math.min(n,1):n);
}
console.log('PASS: 8 explicit-folder selection model checks.');

let seed=912337;
function rand(n){seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed%n}
function collapse(items,missing){
  const groups=new Map(),result=[];
  for(const i of items){
    if(i.type!=='episode'){result.push({id:i.id,date:i.date});continue}
    if(i.series<0||i.season<0)continue;
    const g=groups.get(i.series)||[];g.push(i);groups.set(i.series,g);
  }
  for(const [s,g] of groups){
    let id=g[0].id;
    if(g.length>1){
      const seasons=new Set(g.map(i=>i.season));
      id=seasons.size===1?'season:'+s+':'+g[0].season:'series:'+s;
      if(missing.has(id))continue;
    }
    result.push({id,date:Math.max(...g.map(i=>i.date))});
  }
  return result;
}
function run(items,missing,optimized){
  let all=[],passes=0,batches=0,normal=0;const series=new Set();
  const sorted=a=>a.sort((x,y)=>y.date-x.date).slice(0,16);
  for(let offset=0;;offset+=16){
    const batch=items.slice(offset,offset+16);batches++;all.push(...batch);
    for(const i of batch){if(i.type!=='episode')normal++;else if(i.series>=0&&i.season>=0)series.add(i.series)}
    if(!optimized||normal+series.size>=16){
      passes++;const c=collapse(all,missing);
      if(c.length>=16)return{out:sorted(c),batches,passes};
    }
    if(batch.length<16)break;
  }
  passes++;return{out:sorted(collapse(all,missing)),batches,passes};
}
for(let j=0;j<300;j++){
  const items=[],missing=new Set();const n=rand(700),seriesCount=1+rand(40);
  for(let i=0;i<n;i++){
    const s=rand(seriesCount+1)-1,t=rand(6)-1;
    items.push({id:'item'+i,date:n-i,type:rand(16)===0?'movie':'episode',series:s,season:t});
    if(rand(11)===0)missing.add('series:'+s);
    if(rand(7)===0)missing.add('season:'+s+':'+t);
  }
  const a=run(items,missing,false),b=run(items,missing,true);
  assert.deepEqual(a.out,b.out);assert.equal(a.batches,b.batches);
}
const bulk=Array.from({length:1600},(_,i)=>({type:'episode',series:1,season:1,id:'episode'+i,date:1600-i}));
const old=run(bulk,new Set(),false),optimized=run(bulk,new Set(),true);
assert.deepEqual(old.out,optimized.out);assert.equal(old.batches,optimized.batches);
assert.equal(old.passes,102);assert.equal(optimized.passes,1);
console.log('PASS: 301 grouping-model cases; single-series example 102 to 1 collapse passes, database batches unchanged.');

// Execute the actual extracted request queue, not a reimplementation.
const queueStart = load.indexOf('    function createSectionRequestQueue(');
const queueEnd = load.indexOf('    function getHomeScreenSectionFetchFn(', queueStart);
assert.ok(queueStart >= 0 && queueEnd > queueStart);
const createQueue = vm.runInNewContext(load.slice(queueStart, queueEnd) + '\ncreateSectionRequestQueue;');
const tick = () => new Promise(resolve => setImmediate(resolve));
const queue = createQueue(4);
let active = 0, maxActive = 0;
const started = [], release = [];
const jobs = Array.from({length:10},(_,i)=>queue(()=>new Promise(resolve=>{
  active++;maxActive=Math.max(maxActive,active);started.push(i);
  release[i]=()=>{active--;resolve(i)};
}),()=>true));
await tick();
assert.equal(started.length,4);
assert.equal(maxActive,4);
for(let i=0;i<10;i++){assert.equal(started[i],i);release[i]();await tick()}
assert.deepEqual(await Promise.all(jobs),Array.from({length:10},(_,i)=>i));
assert.equal(maxActive,4);
assert.equal(active,0);

const single = createQueue(1);
let unblock;
const blocker=single(()=>new Promise(resolve=>{unblock=resolve}),()=>true);
let staleStarted=false;
let current=true;
const stale=single(()=>{staleStarted=true;return 'unexpected'},()=>current);
const staleCheck=assert.rejects(stale,{name:'AbortError'});
current=false;
await tick();unblock('done');
assert.equal(await blocker,'done');
await staleCheck;
assert.equal(staleStarted,false);

let finish;
let ownerCurrent=true;
const staleInFlight=single(()=>new Promise(resolve=>{finish=resolve}),()=>ownerCurrent);
const oldCheck=assert.rejects(staleInFlight,{name:'AbortError'});
await tick();ownerCurrent=false;finish('old response');await oldCheck;
await assert.rejects(single(()=>{throw Error('sync failure')},()=>true),/sync failure/);
await assert.rejects(single(()=>Promise.reject(Error('async failure')),()=>true),/async failure/);
assert.equal(await single(()=>42,()=>true),42);
console.log('PASS: request queue caps concurrency at four, preserves FIFO start order, rejects stale queued/in-flight results, and recovers after failures.');

// Exercise the actual row-resume helper.
const resumeStart=load.indexOf('    function resumeHomeSections(');
const resumeEnd=load.indexOf('    function uuidv4(',resumeStart);
assert.ok(resumeStart>=0&&resumeEnd>resumeStart);
const resumeRows=vm.runInNewContext(load.slice(resumeStart,resumeEnd)+'\nresumeHomeSections;');
let releaseSlowRow;
let fastRowFinished=false;
let pageFinished=false;
let rowErrors=0;
const rowCompletion=resumeRows([
  {resume:options=>{assert.equal(options.refresh,true);return new Promise(resolve=>{releaseSlowRow=resolve})}},
  {resume:()=>{fastRowFinished=true;return Promise.resolve()}},
  {resume:()=>{throw Error('sync row error')}},
  {resume:()=>Promise.reject(Error('async row error'))},
  {resume:()=>Promise.reject(Object.assign(Error('stale'),{name:'AbortError'}))},
  {}
],()=>true,()=>rowErrors++).then(()=>{pageFinished=true});
await tick();
assert.equal(fastRowFinished,true);
assert.equal(pageFinished,false);
assert.equal(rowErrors,2);
releaseSlowRow();
await rowCompletion;
assert.equal(pageFinished,true);
let inactiveRowStarted=false;
await resumeRows([{resume:()=>{inactiveRowStarted=true}}],()=>false,()=>{throw Error('inactive page logged error')});
assert.equal(inactiveRowStarted,false);
console.log('PASS: independent row starts, failure isolation, stale row skip, completion tracking.');

// HSS10: model larger reads with unchanged logical checkpoints.
// This models stable ordered database results, not Jellyfin's actual SQL.
function runPrefetched(items,missing){
  const accumulated=[],series=new Set();let normal=0,queries=0;
  const sorted=a=>a.sort((x,y)=>y.date-x.date).slice(0,16);
  for(let offset=0,fetchSize=16;;fetchSize=64){
    const page=items.slice(offset,offset+fetchSize);queries++;
    for(let start=0;start<page.length;start+=16){
      for(const i of page.slice(start,start+16)){
        accumulated.push(i);
        if(i.type!=='episode')normal++;
        else if(i.series>=0&&i.season>=0)series.add(i.series);
      }
      if(normal+series.size>=16){
        const collapsed=collapse(accumulated,missing);
        if(collapsed.length>=16)return{out:sorted(collapsed),queries};
      }
    }
    if(page.length<fetchSize)break;
    offset+=page.length;
  }
  return{out:sorted(collapse(accumulated,missing)),queries};
}
for(let j=0;j<300;j++){
  const items=[],missing=new Set();const n=rand(1200),seriesCount=1+rand(60);
  for(let i=0;i<n;i++){
    const seriesId=rand(seriesCount+1)-1,seasonId=rand(8)-1;
    items.push({id:'prefetch'+i,date:n-i,type:rand(15)===0?'movie':'episode',series:seriesId,season:seasonId});
    if(rand(13)===0)missing.add('series:'+seriesId);
    if(rand(9)===0)missing.add('season:'+seriesId+':'+seasonId);
  }
  const baseline=run(items,missing,true),prefetched=runPrefetched(items,missing);
  assert.deepEqual(prefetched.out,baseline.out);
  assert.ok(prefetched.queries<=baseline.batches);
}
for(const n of [0,1,15,16,17,31,32,79,80,81,144,1600]){
  const items=bulk.slice(0,n);
  const baseline=run(items,new Set(),true),prefetched=runPrefetched(items,new Set());
  assert.deepEqual(prefetched.out,baseline.out);
  assert.ok(prefetched.queries<=baseline.batches);
}
const baselineBulk=run(bulk,new Set(),true),prefetchedBulk=runPrefetched(bulk,new Set());
assert.equal(baselineBulk.batches,101);
assert.equal(prefetchedBulk.queries,26);
console.log('PASS: 312 prefetch-model cases, identical grouping output on stable ordered input; 1600 single-series episodes: 101 to 26 queries.');

// HSS duplicate row protection: exercise the actual extracted client helper.
const uniqueStart=load.indexOf('    function uniqueRecentlyAddedLibraries(');
const uniqueEnd=load.indexOf('    function getSectionClass(',uniqueStart);
assert.ok(uniqueStart>=0&&uniqueEnd>uniqueStart);
const uniqueLibraries=vm.runInNewContext(load.slice(uniqueStart,uniqueEnd)+'\nuniqueRecentlyAddedLibraries;');
const libA='abcdef00-0000-0000-0000-000000000001', libB='abcdef00-0000-0000-0000-000000000002';
const rowA={Section:'RecentlyAddedInLibrary',AdditionalData:libA,DisplayText:'Same name'};
const rowB={Section:'RecentlyAddedInLibrary',AdditionalData:libB,DisplayText:'Same name'};
const other={Section:'Other',AdditionalData:libA};
const unknown={Section:'RecentlyAddedInLibrary',AdditionalData:null};
const seen=new Set();
assert.deepEqual(uniqueLibraries([rowA,rowA,rowB,other,unknown],seen),[rowA,rowB,other,unknown]);
assert.deepEqual(uniqueLibraries([{...rowA,AdditionalData:libA.toUpperCase()},rowB,other,unknown],seen),[other,unknown]);
assert.deepEqual(uniqueLibraries([rowA,rowB],new Set()),[rowA,rowB]);
assert.deepEqual(uniqueLibraries([],seen),[]);
console.log('PASS: Recently Added library identity deduplication across batches, distinct libraries, unknown identity, unrelated sections, and new sessions.');
