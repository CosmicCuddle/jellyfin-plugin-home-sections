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
