import test from 'node:test';
import { createHash } from 'node:crypto';
import { stageRepair } from './sp.mjs';
import { stressResult } from './benchmark.mjs';
import assert from 'node:assert/strict';
import { DatabaseSync } from 'node:sqlite';
import { existsSync, mkdtempSync, mkdirSync, rmSync, writeFileSync, readFileSync, symlinkSync, unlinkSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { validate, reserve, profiles, release, identity, trialPair, compare, validateCapture, needsSetup, inventory, debugInventory, recordGrowth, prepareConsent } from './sp.mjs';
import { coverage, retained, benchmarkResult, verifyRoute, markdown } from './benchmark.mjs';
import { trialSettings, settleTrial } from './sp.mjs';

test('trial checkpoint preserves committed WAL data and refuses busy or persistent saves',t=>{
  const {root}=fixture(t);
  const {dirs,id}=trialPair(root,'vanilla-diag','atlas-diag');
  const dir=join(root,dirs[0]);
  const file=join(dir,'Saves','Seraph Reference.vcdbs');
  const db=new DatabaseSync(file);
  try {
    db.exec('PRAGMA journal_mode=WAL; CREATE TABLE marker(n); INSERT INTO marker VALUES(42); BEGIN IMMEDIATE');
    assert.throws(()=>identity(file),/journal/);
    assert.throws(()=>settleTrial(root,dir),/busy/i);
    db.exec('ROLLBACK');
    settleTrial(root,dir);
    assert.equal(identity(file),id);
    assert.equal(db.prepare('SELECT n FROM marker').get().n,42);
  } finally { db.close(); }
  assert.throws(()=>settleTrial(root,join(root,'vanilla-sp')),/disposable/);
  writeFileSync(file+'-journal','pending');
  assert.throws(()=>settleTrial(root,dir),/journal/);
  assert.equal(readFileSync(file+'-journal','utf8'),'pending');
});

test('trials borrow one signed-in profile, isolate mod paths and remove temporary settings',t=>{
  const {root}=fixture(t);
  const {dirs}=trialPair(root,'vanilla-diag','atlas-diag');
  const source=join(root,'vanilla-sp','clientsettings.json');
  const original=JSON.stringify({stringSettings:{sessionkey:'fake',playeruid:'test'},
    intSettings:{maxFps:75,viewDistance:160},stringListSettings:{modPaths:['Mods',join(root,'vanilla-sp','Mods')]}});
  assert.throws(()=>trialSettings(root,dirs[0]),/Vanilla SP/);
  writeFileSync(source,original);
  assert.throws(()=>trialSettings(root,'mods-sp'));
  for(const name of dirs) {
    const dest=join(root,name,'clientsettings.json');
    const cleanup=trialSettings(root,name,true);
    const settings=JSON.parse(readFileSync(dest,'utf8'));
    assert.equal(settings.stringSettings.sessionkey,'fake');
    assert.equal(settings.intSettings.maxFps,75);
    assert.equal(settings.intSettings.viewDistance,320);
    assert.deepEqual(settings.stringListSettings.modPaths,['Mods',join(root,name,'Mods')]);
    assert.throws(()=>trialSettings(root,name));
    writeFileSync(dest,'changed by client');
    cleanup();
    assert.equal(existsSync(dest),false);
    assert.equal(readFileSync(source,'utf8'),original);
    const restore=trialSettings(root,name);
    assert.equal(JSON.parse(readFileSync(dest,'utf8')).intSettings.viewDistance,160);
    restore();
  }
});

test('route requires the full command sequence, observed openings and both idle windows',()=>{
  const events=[{Source:'game.client',Name:'level.ready.ms',Value:100}];
  let now=30100;
  function step(Name) {
    events.push({Source:'route.client',Name,Milliseconds:now});
    now+=Name==='open'?2000:500;
  }
  function toggle(name) {
    step(name==='close'?'close':'open');
    events.push({Source:'map.client',Name:name});
  }
  toggle('open');
  ['wide','near','wide','panEast','panWest','panNorth','panSouth'].forEach(step);
  for(let i=0;i<10;i++) { toggle('close'); toggle('reopen'); }
  for(let i=0;i<25;i++) { step('zoomIn'); step('zoomOut'); }
  toggle('close');
  now+=59500;
  step('finished');
  assert.equal(verifyRoute(events),145500);
  assert.throws(()=>verifyRoute(events.filter(e=>e.Name!=='zoomIn')));
  assert.throws(()=>verifyRoute(events.filter(e=>e.Name!=='reopen')));
  events.at(-1).Milliseconds-=1000;
  assert.throws(()=>verifyRoute(events));
});

test('reentry checks actual persisted map coordinates beyond JS integer precision',t=>{
  const {root}=fixture(t);
  const path=join(root,'coverage.db');
  const db=new DatabaseSync(path);
  db.exec(`create table mappiece(position integer primary key);
    insert into mappiece values(9007199254740992),(9007199254740993);
    create table chunks(x integer,z integer);
    insert into chunks values(0,67108864),(1,67108864);`);
  db.close();
  const before=coverage(path,false), after=coverage(path,true);
  assert.equal(before.size,2);
  assert.equal(retained(before,after),2);
  assert.throws(()=>retained(before,new Set(['9007199254740992','3'])),/lost/);
  assert.throws(()=>retained(new Set(),after),/empty/);
});

test('automatic comparison pairs only fresh runs and distinguishes reentry',()=>{
  const metrics={median:12,p95:13,p99:18,fps:80,lowFps:40};
  const runs=['atlas-diag','vanilla-diag'].map(profile=>[1,2].map(repetition=>({
    chunks:100,growth:20,session:'test',meta:{schema:1,complete:true,dropped:0,peakResidentBytes:100000,
      run:{game:'1',mods:['game@1'],profile,atlasActive:profile==='atlas-diag',repetition,scenario:'map-v2',
        level:'Basic',initial:'trial-test',setting:'1',graphics:{fps:60},categories:{Map:true}},
      phases:{idle:metrics,navigation:metrics}}})));
  runs[0][0].meta.peakResidentBytes+=20;
  const result=benchmarkResult(runs,compare,validateCapture);
  assert.equal(result.delta.peakResidentBytes,20);
  assert.deepEqual(result.passes.map(p=>p.profile),['atlas-diag','atlas-diag','vanilla-diag','vanilla-diag']);
  assert.equal(result.delta.navigation.median,0);
  assert.match(markdown(result),/atlas-diag/);
  runs[0][0].chunks=0;
  const partial=benchmarkResult(runs,compare,validateCapture);
  assert.equal(partial.coverageVerified,false);
  assert.match(markdown(partial),/sin verificar/);
  assert.equal(partial.delta.navigation.median,0);
  runs[0][0].chunks=100;
  runs[0][1].chunks=0;
  assert.throws(()=>benchmarkResult(runs,compare,validateCapture));
  runs[0][1].chunks=100;
  assert.throws(()=>compare(runs[0][1].meta,runs[1][1].meta),/independent/);
  const second=runs[1][1].meta;
  second.run.repetition=1;
  assert.throws(()=>benchmarkResult(runs,compare,validateCapture));
  second.run.repetition=2;
  second.complete=false;
  assert.throws(()=>benchmarkResult(runs,compare,validateCapture));
});

test('stress stages one damaged record only in a migrated trial and verifies its checksum',t=>{
  const {root}=fixture(t);
  assert.throws(()=>stageRepair(root,join(root,'mods-sp')),/disposable/);
  const dir=join(root,trialPair(root,'atlas-diag','atlas-diag').dirs[0]);
  const owner='AB'.repeat(32);
  const active=join(dir,'ModData/SeraphAtlas/test',owner+'.active');
  mkdirSync(join(active,'staging'),{recursive:true});
  writeFileSync(join(active,owner+'.backup'),'backup');
  writeFileSync(join(dir,'stress.target'),'0,0');
  const path=join(active,'staging/map.db');
  const digest=createHash('sha256').update(Buffer.from(owner,'hex')).update(Buffer.alloc(9)).digest();
  const db=new DatabaseSync(path);
  try {
    db.exec(`CREATE TABLE atlas(owner BLOB); INSERT INTO atlas VALUES(x'${owner}');
      CREATE TABLE chunks(x INTEGER,z INTEGER,payload BLOB,digest BLOB);`);
    db.prepare('INSERT INTO chunks VALUES(0,0,zeroblob(1),?)').run(digest);
  } finally { db.close(); }
  const verify=stageRepair(root,dir);
  assert.equal(verify(),false);
  const repair=new DatabaseSync(path);
  try { repair.prepare('UPDATE chunks SET digest=?').run(digest); }
  finally { repair.close(); }
  assert.equal(verify(),true);
});

test('stress classifies repeated failures independently of isolated ones',()=>{
  const runs=[0,1].map(copy=>[1,2].map(repetition=>({
    chunks:100,pages:copy?129:128,repairs:0,restored:false,
    meta:{run:{game:'1',mods:[],graphics:{},level:'Basic',categories:{},initial:'trial-x',setting:'1',
      profile:'atlas-diag',scenario:'stress-v1',atlasActive:true,repetition},phases:{navigation:{}}}
  })));
  const result=stressResult(runs);
  assert.deepEqual(result.regressions,['repair']);
  assert.deepEqual(result.intermittent,['page-limit']);
  runs[1][1].meta.run.graphics.vsync=1;
  assert.throws(()=>stressResult(runs),/graphics/);
});

function fixture(t) {
  const root = mkdtempSync(join(tmpdir(), 'SP test '));
  t.after(() => rmSync(root, { recursive: true, force: true }));
  for (const dir of ['game/Mods','vanilla-sp/Saves','mods-sp/Saves','vanilla-sp/Mods','mods-sp/Mods'])
    mkdirSync(join(root, dir), {recursive:true});
  for (const dir of ['vanilla-sp','mods-sp'])
    writeFileSync(join(root, dir, 'clientsettings.json'), '{"stringListSettings":{"modPaths":["Mods"]}}');
  const save = dir => join(root, dir, dir === 'vanilla-sp' ? 'Saves/vanilla.vcdbs' : 'Saves/Seraph Reference.vcdbs');
  const db = new DatabaseSync(save('vanilla-sp'));
  db.exec('create table gamedata (savegameid integer primary key, data blob)');
  db.prepare('insert into gamedata values(1,?)').run(Buffer.concat([Buffer.from([8,1,146,2,36]),Buffer.from('12345678-1234-1234-1234-123456789012')]));
  db.close();
  mkdirSync(join(root,'vanilla-sp/Maps'));
  writeFileSync(join(root,'vanilla-sp/Maps',identity(save('vanilla-sp'))+'.db'),'coverage');

  return {root, save};
}

test('growth separates saves, retained terrain, Atlas, backups and control files without IDs',t=>{
  const {root,save} = fixture(t);
  const dir = join(root,'vanilla-sp');
  const before = inventory(dir);
  const atlas = join(dir,'ModData/SeraphAtlas/test/test.active');
  mkdirSync(atlas,{recursive:true});
  writeFileSync(join(atlas,'test.db'),'1234');
  writeFileSync(join(atlas,'test.backup'),'12345678');
  writeFileSync(join(atlas,'flag'),'1');
  writeFileSync(join(dir,'Saves/other.vcdbs'),'unrelated');
  const id = identity(save('vanilla-sp'));
  writeFileSync(join(dir,'Maps',id+'.db'),'abc');
  const file = recordGrowth(root,dir,'atlas-diag',before);
  const text = readFileSync(file,'utf8');
  assert.ok(!text.includes(id) && !text.includes(root));
  const report = JSON.parse(text);
  assert.deepEqual(report.delta,{save:0,vanilla:-5,atlas:4,backups:8,otherAtlas:1,total:8});
  assert.equal(report.before.vanilla,8);
  assert.equal(report.after.save,before.save);
  assert.deepEqual(inventory(dir),report.after);
  symlinkSync(join(root,'vanilla-sp'),join(atlas,'linked'),'junction');
  assert.throws(()=>inventory(dir),/Linked/);
});

test('one client and one replaceable save for all debug launches',t=>{
  const {root,save}=fixture(t);
  rmSync(join(root,'mods-sp'),{recursive:true});
  assert.equal(needsSetup(root),false);
  for (const key of Object.keys(profiles))
    assert.equal(validate(root,key),join(root,'vanilla-sp'));
  assert.equal(existsSync(join(root,'mods-sp')),false);
  assert.equal(existsSync(join(root,'worlds.json')),false);
  unlinkSync(save('vanilla-sp'));
  assert.equal(needsSetup(root),true);
  assert.throws(()=>validate(root,'all-diag'));
  assert.equal(validate(root,'mp-diag'),join(root,'vanilla-sp'));
});

test('F5 leaves pending SQLite recovery to the game; trials still require closed saves',t=>{
  const {root,save}=fixture(t);
  const dir=join(root,'vanilla-sp');
  const file=save('vanilla-sp');
  assert.deepEqual(debugInventory(dir),inventory(dir));
  for(const journal of [file+'-wal',file+'-journal',join(dir,'Maps',identity(file)+'.db-wal')]) {
    writeFileSync(journal,'pending');
    assert.equal(validate(root,'atlas-diag'),dir);
    assert.equal(debugInventory(dir),null);
    assert.throws(()=>trialPair(root,'vanilla-diag','atlas-diag'),/journal/);
    assert.equal(readFileSync(journal,'utf8'),'pending');
    unlinkSync(journal);
  }
});

test('SP and MP share the lock and remove only owned deployments',t=>{
  const {root}=fixture(t);
  const token=reserve(root,'atlas-diag');
  for(const key of Object.keys(profiles)) assert.throws(()=>reserve(root,key),/busy/);
  assert.throws(()=>release(root,'atlas-diag','wrong'));
  const partial=join(root,'vanilla-sp/Mods/seraphatlas-dev');
  mkdirSync(partial);
  assert.throws(()=>release(root,'atlas-diag',token),/Unmanaged/);
  writeFileSync(join(partial,'.sp-owner'),token);
  release(root,'atlas-diag',token);
  assert.equal(existsSync(partial),false);
  validate(root,'mp-diag');
  writeFileSync(join(root,'vanilla-sp/Mods/unknown.zip'),'');
  assert.throws(()=>validate(root,'all-diag'),/Unexpected/);
  rmSync(join(root,'vanilla-sp'),{recursive:true});
  symlinkSync(join(root,'mods-sp'),join(root,'vanilla-sp'),'junction');
  assert.throws(()=>validate(root,'all-diag'),/link/i);
});

test('every panel and Setting string is translated with intact placeholders',()=>{
  for (const locale of ['en','es-es','es-419','ru']) {
    const lang = JSON.parse(readFileSync(`mods/seraph-diagnostics/assets/seraphdiagnostics/lang/${locale}.json`));
    for (const key of ['client','capture','panel','finished','failed',...['level','shortcut','process','map','features'].flatMap(k=>[k,k+'-help'])])
      assert.ok(lang[key]?.trim(),locale+':'+key);
    assert.deepEqual(lang.panel.match(/\{\d\}/g),['{0}','{1}','{2}']);
    for(const key of ['help','progress','done','stopped','edge','failed'])
      assert.ok(lang['terrain-'+key]?.trim(),locale+':'+key);
    assert.deepEqual(lang['terrain-progress'].match(/\{\d\}/g),['{0}','{1}']);
  }
});

test('trials start from one closed world, never reuse either persistent directory',t=>{
  const {root,save} = fixture(t);
  const token = reserve(root,'vanilla-diag');
  assert.throws(()=>trialPair(root,'vanilla-diag','atlas-diag'),/busy|Close/);
  release(root,'vanilla-diag',token);
  const before = readFileSync(save('vanilla-sp'));
  const {dirs} = trialPair(root,'vanilla-diag','atlas-diag');
  assert.equal(dirs.length,2);
  assert.deepEqual(readFileSync(save(dirs[0])),readFileSync(save(dirs[1])));
  writeFileSync(save(dirs[1]),'changed');
  assert.deepEqual(readFileSync(save('vanilla-sp')),before);
  assert.deepEqual(readFileSync(save(dirs[0])),before);
});

test('small benchmark requires the separate reference and clones its explored map twice',t=>{
  const {root,save}=fixture(t);
  const pair=()=>trialPair(root,'atlas-diag','vanilla-diag','small');
  assert.throws(pair,/small reference/i);
  const reference=join(root,'vanilla-sp/Saves/Seraph Reference.vcdbs');
  writeFileSync(reference,readFileSync(save('vanilla-sp')));
  assert.throws(pair,/small reference/i);
  const db=new DatabaseSync(reference);
  db.exec("UPDATE gamedata SET data=CAST(substr(data,1,length(data)-1)||'3' AS BLOB)");
  db.close();
  const id=identity(reference);
  const file=join(root,'vanilla-sp/Maps',id+'.db');
  assert.throws(pair,/map/i);
  const map=new DatabaseSync(file);
  map.exec('CREATE TABLE mappiece(position INTEGER PRIMARY KEY)');
  map.close();
  assert.throws(pair,/empty/i);
  const filled=new DatabaseSync(file);
  filled.exec('PRAGMA journal_mode=WAL; INSERT INTO mappiece VALUES(42),(43)');
  filled.close();
  const original=readFileSync(file);
  const {dirs,sample}=pair();
  assert.deepEqual(sample,{name:'small',chunks:2});
  for (const dir of dirs) {
    assert.equal(identity(save(dir)),id);
    const copy=join(root,dir,'Maps',id+'.db');
    assert.equal(existsSync(copy+'-wal'),false);
    assert.deepEqual(readFileSync(copy),original);
    writeFileSync(copy,'changed');
  }
  assert.deepEqual(readFileSync(file),original);
  assert.equal(trialPair(root,'atlas-diag','vanilla-diag').id,identity(save('vanilla-sp')));
});

test('VS Code launches exactly the registered SP profiles with matching deployment and environment',()=>{
  const load = file=>JSON.parse(readFileSync(file,'utf8'));
  const jobs = load('.vscode/tasks.json').tasks;
  assert.equal(jobs.find(job=>job.label==='SP: Benchmark Vanilla vs Atlas').args.at(-1),'benchmark');
  assert.ok(jobs.some(job=>job.args?.at(-1)==='benchmark-small'));
  const launches = load('.vscode/launch.json').configurations;
  assert.deepEqual(Object.keys(profiles),['vanilla-diag','atlas-diag','qol-diag','traders-diag','all-diag','mp-diag']);
  assert.equal(launches.length,6);
  const runtime = '${env:LOCALAPPDATA}/VintageStoryMods';
  const data = runtime+'/vanilla-sp';
  for (const [key,{mods,label}] of Object.entries(profiles)) {
    const mp=key==='mp-diag';
    const launch=launches.find(x=>x.name===(mp?'MP: ':'SP: ')+label);
    const job=jobs.find(x=>x.label===launch.preLaunchTask);
    assert.deepEqual(job.args.slice(-2),['deploy',key]);
    if(mp) assert.equal(job.dependsOn,'MP: prepare and start local server');
    assert.deepEqual(launch.args,['--dataPath='+data,...(mp?['-c','127.0.0.1:42421']:['--openWorld=vanilla'])]);
    assert.equal(launch.cwd,runtime+'/game');
    assert.equal(launch.program,runtime+'/game/Vintagestory.exe');
    assert.equal(launch.env.SERAPH_DIAGNOSTICS,key);
    assert.ok(mods.includes('seraphdiagnostics'));
    assert.equal(launch.env.SERAPH_ATLAS_SP,!mp && mods.includes('seraphatlas') ? data : undefined);
    assert.equal(launch.env.SERAPH_ATLAS_MP,mp?'127.0.0.1:42421':undefined);
  }
  assert.deepEqual(profiles['vanilla-diag'].mods,['seraphdiagnostics']);
});

test('consent runs preserve the original trial snapshot and never reset a persistent world',t=>{
  const {root,save} = fixture(t);
  const {dirs,id} = trialPair(root,'atlas-diag','vanilla-diag');
  const dir = join(root,dirs[0]);
  assert.throws(()=>prepareConsent(root,join(root,'mods-sp'),id));
  const original = readFileSync(save(dirs[0]));
  const restore = prepareConsent(root,dir,id);
  const db = new DatabaseSync(save(dirs[0]));
  db.exec('create table progress(x)');
  db.close();
  writeFileSync(join(dir,'Maps',id+'.db'),'warmup');
  assert.throws(restore,/consent/);
  const pending = join(dir,'ModData/SeraphAtlas/test/example.pending');
  mkdirSync(pending,{recursive:true});
  writeFileSync(join(pending,'consent'),'example');
  restore();
  assert.deepEqual(readFileSync(save(dirs[0])),original);
  assert.equal(readFileSync(join(dir,'Maps',id+'.db'),'utf8'),'coverage');
  assert.equal(readFileSync(join(pending,'consent'),'utf8'),'example');
  assert.throws(restore);
});

test('comparison refuses partial, changed, missing or unmatched data',()=>{
  const run = {game:'test',profile:'vanilla-diag',setting:'1',graphics:{fps:60},level:'Basic',
    initial:'trial-123',scenario:'map-v1',categories:{Map:true},mods:['game@1']};
  const metrics = {median:10,p95:12,p99:14,fps:100,lowFps:60};
  const a = {schema:1,complete:true,dropped:0,run,phases:{idle:metrics,navigation:{...metrics}}};
  const b = structuredClone(a);
  b.phases.idle.median=12;
  assert.equal(compare(a,b).idle.median,2);
  const atlas = {...run,profile:'atlas-diag',mods:['game@1','seraphatlas@1']};
  assert.throws(()=>compare(a,{...b,run:atlas}),/Atlas/);
  assert.equal(compare(a,{...b,run:{...atlas,atlasActive:true}}).idle.median,2);
  for (const invalid of [{complete:false},{dropped:1},{phases:{}},{run:{...run,changed:true}},
    {run:{...run,initial:'persistent-unverified'}},{run:{...run,graphics:{fps:50}}}])
    assert.throws(()=>compare(a,{...b,...invalid}));
});
