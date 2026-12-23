import { DatabaseSync } from 'node:sqlite';
import { createHash, randomUUID } from 'node:crypto';
import { execFileSync, spawn } from 'node:child_process';
import { constants, copyFileSync, cpSync, existsSync, lstatSync, mkdirSync, readdirSync,
  readFileSync, realpathSync, renameSync, rmSync, symlinkSync, unlinkSync, writeFileSync } from 'node:fs';
import { basename, dirname, isAbsolute, join, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { coverage, retained, verifyRoute, benchmarkResult, markdown, stressCounters, stressResult, stressMarkdown } from './benchmark.mjs';

const script = fileURLToPath(import.meta.url);
const repo = dirname(dirname(script));
const runtime = join(process.env.LOCALAPPDATA || '', 'VintageStoryMods');
const roots = ['vanilla-sp','mods-sp'];
const world = 'Seraph Reference';
const relative = `Saves/${world}.vcdbs`;
export const client = 'vanilla-sp';
export const debugWorld = 'vanilla';
const save = `Saves/${debugWorld}.vcdbs`;
const projects = {
  seraphatlas: 'seraph-atlas/SeraphAtlas', seraphqol: 'seraph-qol/SeraphQoL',
  tradersoverhaul: 'comerciantes/Comerciantes', seraphdiagnostics: 'seraph-diagnostics/SeraphDiagnostics'
};
export const profiles = {};
for (const [key,label,mods] of [
  ['vanilla','Vanilla',[]], ['atlas','SeraphAtlas',['seraphatlas']], ['qol','SeraphQoL',['seraphqol']],
  ['traders','TradersOverhaul',['tradersoverhaul']], ['all','All Mods',Object.keys(projects).slice(0,3)]
]) {
  profiles[key+'-diag'] = {mods:[...mods,'seraphdiagnostics'], label: label+' Diagnostics'};
}
profiles['mp-diag'] = profiles['all-diag'];

function check(ok,message) { if (!ok) throw new Error(message); }
const json = path => JSON.parse(readFileSync(path,'utf8').replace(/^\uFEFF/,''));
function local(path) {
  const item = lstatSync(path,{throwIfNoEntry:false});
  check(!item || (!item.isSymbolicLink() && (item.isDirectory() || item.nlink === 1)), `Linked path: ${path}`);
  return path;
}

// Vintage Story 1.22.7: gamedata contains the raw protobuf SaveGame, field 34.
class PendingJournal extends Error {}

function closed(path) {
  local(path+'-shm');
  for (const suffix of ['-wal','-journal'])
    if (lstatSync(local(path+suffix),{throwIfNoEntry:false})?.size)
      throw new PendingJournal('Close the game and recover the SQLite journal first.');
  return local(path);
}
export function identity(path) {
  const db = new DatabaseSync(closed(path),{readOnly:true});
  try {
    const {data} = db.prepare('select data from gamedata where savegameid=1').get();
    let pos = 0, id;
    function integer() {
      let value = 0;
      for (let shift=0; shift<70 && pos<data.length; shift+=7) {
        const b = data[pos++];
        value += (b & 127) * 2**shift;
        if (b < 128) return value;
      }
      throw new Error('Invalid SaveGame varint');
    }
    while (pos < data.length) {
      const tag = integer();
      if (tag === 274) {
        check(!id && integer() === 36,'Invalid identity');
        id = Buffer.from(data.subarray(pos,pos+36)).toString();
        pos += 36;
      } else switch (tag % 8) {
        case 0: integer(); break;
        case 1: pos+=8; break;
        case 2: { const size = integer(); pos+=size; break; }
        case 5: pos+=4; break;
        default: throw new Error('Unsupported SaveGame encoding');
      }
    }
    check(pos === data.length && /^[\da-f]{8}(-[\da-f]{4}){3}-[\da-f]{12}$/i.test(id),'Missing identity');
    return id;
  } finally { db.close(); }
}

function inspect(root,name,mods=[]) {
  local(dirname(root));
  local(root);
  const dir = local(join(root,name));
  local(join(dir,'Saves'));
  for (const folder of ['Maps','ModData','ModConfig','Logs','Cache']) local(join(dir,folder));
  const path = local(join(dir,'Mods'));
  for (const entry of readdirSync(path)) {
    const file = local(join(path,entry));
    check(entry === 'Creating_Mods.txt' && lstatSync(file).isFile(),`Unexpected mod: ${entry}. Check SP recovery.`);
  }
  const official = local(join(root,'game','Mods'));
  for (const entry of readdirSync(official))
    check(/^(VS(CreativeMod|SurvivalMod|Essentials)\.(dll|pdb)|do_not_add_mods_here\.txt)$/i.test(entry)
      && lstatSync(local(join(official,entry))).isFile(),`Unexpected installation mod: ${entry}`);
  const settings = local(join(dir,'clientsettings.json'));
  if (existsSync(settings)) {
    const lists = json(settings).stringListSettings;
    for (const p of lists.modPaths ?? []) check(p === 'Mods' || resolve(p).toLowerCase() === path.toLowerCase(),'Remove external mod paths.');
    for (const item of lists.disabledMods ?? [])
      check(![...mods,'game','survival','creative'].includes(item.split('@')[0]),`Enable ${item} first.`);
  }
  return dir;
}

export function validate(root,key) {
  check(Object.hasOwn(profiles,key),'Unknown debug profile.');
  const dir = inspect(root,client,profiles[key].mods);
  check(existsSync(join(dir,'clientsettings.json')),'Complete client setup first.');
  if (key !== 'mp-diag') {
    const file = local(join(dir,save));
    check(lstatSync(file,{throwIfNoEntry:false})?.isFile(),'Missing vanilla.vcdbs.');
    for (const suffix of ['-wal','-shm','-journal']) local(file+suffix);
  }
  return dir;
}

function copyWorld(source,target,sourceSave=relative) {
  const file = join(source,sourceSave);
  const id = identity(file);
  const map = join('Maps',id+'.db');
  for (const folder of ['Saves','Maps']) {
    const dest = local(join(target,folder));
    mkdirSync(dest,{recursive:true});
    check(!readdirSync(dest).length,`Back up and move existing ${folder} aside before initial setup.`);
  }
  if (existsSync(closed(join(source,map))))
    copyFileSync(join(source,map),join(target,map),constants.COPYFILE_EXCL);
  copyFileSync(file,join(target,relative),constants.COPYFILE_EXCL);
  check(identity(join(target,relative)) === id,'Snapshot identity mismatch');
  return id;
}

const lock = dir => local(join(dir,'.sp-session'));
export function reserve(root,key,name=client) {
  const dir = local(join(local(root),name));
  const token = randomUUID();
  try { writeFileSync(lock(dir),JSON.stringify({key,token}),{flag:'wx'}); }
  catch (e) { if (e.code === 'EEXIST') throw new Error('SP busy. Close the game or run SP recovery.'); throw e; }
  return token;
}

export function release(root,key,token,name=client) {
  const dir = local(join(local(root),name));
  const session = json(lock(dir));
  check(session.token === token && session.key === key,'Wrong SP session');
  for (const mod of profiles[key].mods) {
    const path = local(join(local(join(dir,'Mods')),mod+'-dev'));
    if (!existsSync(path)) continue;
    const owner = local(join(path,'.sp-owner'));
    check(existsSync(owner) && readFileSync(owner,'utf8') === token,'Unmanaged deployment; inspect manually.');
    rmSync(path,{recursive:true});
  }
  unlinkSync(lock(dir));
}

export function needsSetup(root,mp=false) {
  const dir = local(join(local(root),client));
  return !existsSync(local(join(dir,'clientsettings.json'))) ||
    (!mp && !existsSync(local(join(local(join(dir,'Saves')),basename(save)))));
}

function setup(mp=false) {
  const dir = local(join(runtime,client));
  for (const sub of ['Saves','Mods']) mkdirSync(local(join(dir,sub)),{recursive:true});
  inspect(runtime,client);
  if (!needsSetup(runtime,mp)) return;
  const key = mp ? 'mp-diag' : 'vanilla-diag';
  const token = reserve(runtime,key);
  try {
    console.log(mp ? 'Sign in and quit.' : 'Sign in, create a world named vanilla with accurate map colors, save and quit.');
    const cwd = join(runtime,'game');
    execFileSync(join(cwd,'Vintagestory.exe'),[`--dataPath=${dir}`],{cwd,stdio:'inherit'});
    check(!needsSetup(runtime,mp),'Finish signing in. SP requires Saves/vanilla.vcdbs.');
  } finally { release(runtime,key,token); }
}

function buildMods(dir,key,token) {
    for (const id of profiles[key].mods) {
      const project = join(repo,'mods',projects[id]+'.csproj');
      execFileSync('dotnet',['build',project,'-c','Debug',`-p:VintageStoryDir=${join(runtime,'game')}`,
        '-p:SeraphInstrumentation=true'],{stdio:'inherit'});
      const source = join(dirname(project),'bin/Debug/net10.0');
      check(json(join(source,'modinfo.json')).modid === id,'Build identity mismatch');
      const dest = join(dir,'Mods',id+'-dev');
      mkdirSync(dest);
      writeFileSync(join(dest,'.sp-owner'),token,{flag:'wx'});
      cpSync(source,dest,{recursive:true});
    }
}

// Closed-file sizes only. Keep profile growth separate from compacted B/chunk.
export function inventory(dir,savePath=save) {
  local(dir);
  local(join(dir,'Saves'));
  const save = join(dir,savePath);
  const map = join(local(join(dir,'Maps')),identity(save)+'.db');
  const sizes = {save:lstatSync(save).size,vanilla:lstatSync(closed(map),{throwIfNoEntry:false})?.size ?? 0,
    atlas:0,backups:0,otherAtlas:0};
  function walk(folder) {
    for (const name of readdirSync(folder)) {
      const path = local(join(folder,name));
      const item = lstatSync(path);
      if (item.isDirectory()) walk(path);
      else if (name.endsWith('.db')) {
        closed(path);
        sizes.atlas += item.size;
      } else if (name.endsWith('.backup')) sizes.backups += item.size;
      else sizes.otherAtlas += item.size;
    }
  }
  const atlas = local(join(local(join(dir,'ModData')),'SeraphAtlas'));
  if (existsSync(atlas)) walk(atlas);
  sizes.total = Object.values(sizes).reduce((a,b)=>a+b,0);
  return sizes;
}

export function recordGrowth(root,dir,profile,before,trial=null) {
  const after = inventory(dir,trial ? relative : save);
  const delta = Object.fromEntries(Object.keys(after).map(k=>[k,after[k]-before[k]]));
  const folder = local(join(root,'growth'));
  mkdirSync(folder,{recursive:true});
  const file = join(folder,`${Date.now()}-${randomUUID()}.json`);
  writeFileSync(file,JSON.stringify({schema:1,profile,trial,unit:'bytes',before,after,delta},null,2),{flag:'wx'});
  return file;
}

// A debugger restart can leave committed data in the WAL. Let the game reopen it.
export function debugInventory(dir) {
  try { return inventory(dir); }
  catch (error) {
    if (!(error instanceof PendingJournal)) throw error;
    console.log('Skipping growth measurement: SQLite recovery pending on game launch.');
    return null;
  }
}

function deploy(key) {
  check(Object.hasOwn(profiles,key),'Unknown SP profile.');
  const mp = key === 'mp-diag';
  setup(mp);
  const dir = validate(runtime,key);
  const token = reserve(runtime,key);
  try {
    buildMods(dir,key,token);
    const before = mp ? null : debugInventory(dir);
    const watcher = spawn(process.execPath,[script,'watch',key,token,JSON.stringify(before)],
      {detached:true,stdio:'ignore',windowsHide:true});
    watcher.unref();
  } catch (e) { release(runtime,key,token); throw e; }
}

export function trialPair(root,left,right,sample='default') {
  const source = validate(root,'vanilla-diag');
  const token = reserve(root,'vanilla-diag');
  try {
    if (sample==='default') return snapshot(root,source,left,right,save);
    check(sample==='small','Unknown trial sample.');
    const file=join(source,relative);
    check(existsSync(file) && identity(file)!==identity(join(source,save)),
      'Missing or mismatched small reference in vanilla-sp/Saves.');
    const id=identity(file);
    check(existsSync(closed(join(source,'Maps',id+'.db'))),'Missing small reference map.');
    const pair=snapshot(root,source,left,right,relative);
    check(pair.id===id,'Small reference changed during copy.');
    const positions=initialCoverage(root,pair);
    const chunks=positions.size;
    check(chunks>0,'Empty small reference map.');
    return {...pair,positions,sample:{name:sample,chunks}};
  }
  finally { release(root,'vanilla-diag',token); }
}

// SQLite may leave a WAL even on a read-only open. Atlas requires a closed source.
function initialCoverage(root,{dirs,initial,id}) {
  const source=closed(join(root,dirs[0],'Maps',id+'.db'));
  if (!existsSync(source)) return new Set();
  const probe=join(root,'trials',initial,'coverage.db');
  copyFileSync(source,probe,constants.COPYFILE_EXCL);
  try { return coverage(probe,false); }
  finally {
    for (const suffix of ['','-wal','-shm'])
      if (existsSync(local(probe+suffix))) unlinkSync(probe+suffix);
  }
}

function snapshot(root,source,left,right,sourceSave) {
  const initial = 'trial-'+randomUUID();
  const base = local(join(root,'trials'));
  mkdirSync(base,{recursive:true});
  mkdirSync(join(base,initial));
  const dirs = [left,right].map((key,i)=>{
    check(Object.hasOwn(profiles,key) && key!=='mp-diag','Unknown trial profile');
    const dir = join('trials',initial,String(i),profiles[key].mods.includes('seraphatlas') ? 'mods-sp' : client);
    mkdirSync(join(root,dir,'Mods'),{recursive:true});
    return dir;
  });
  const id = copyWorld(source,join(root,dirs[0]),sourceSave);
  copyWorld(join(root,dirs[0]),join(root,dirs[1]));
  return {dirs,initial,id};
}

// Give Atlas a normal in-game consent prompt on an expendable copy. Keep
// the original terrain untouched until both profiles can start the same route.
export function prepareConsent(root,dir,id) {
  const parent = dirname(dir);
  const pair = dirname(parent);
  check(dirname(pair) === join(root,'trials') && /^trial-[a-f0-9-]{36}$/.test(basename(pair))
    && [join(pair,'0'),join(pair,'1')].includes(parent) && dir === join(parent,'mods-sp'),'Expected disposable Mods trial.');
  function verify() {
    for (const part of [root,dirname(pair),pair,parent,dir,join(dir,'Saves'),join(dir,'Maps')]) local(part);
    check(identity(join(dir,relative)) === id && existsSync(closed(join(dir,'Maps',id+'.db'))),'Trial snapshot changed.');
  }
  verify();
  const snapshot = join(parent,'original');
  mkdirSync(snapshot);
  check(copyWorld(dir,snapshot) === id,'Trial snapshot changed.');
  return () => {
    verify();
    const test = local(join(local(join(local(join(dir,'ModData')),'SeraphAtlas')),'test'));
    const pending = existsSync(test) ? readdirSync(test).filter(n=>n.endsWith('.pending')) : [];
    check(pending.length === 1 && existsSync(local(join(local(join(test,pending[0])),'consent'))),
      'No Atlas consent recorded. Trial stopped.');
    const archive = join(parent,'consent-run');
    mkdirSync(archive);
    local(snapshot);
    for (const folder of ['Saves','Maps']) local(join(snapshot,folder));
    for (const folder of ['Saves','Maps'])
      renameSync(join(dir,folder),join(archive,folder));
    check(copyWorld(snapshot,dir) === id,'Trial snapshot changed.');
  };
}

function atlasFile(dir) {
  let folder=dir;
  for (const name of ['ModData','SeraphAtlas','test']) folder=local(join(folder,name));
  const active=readdirSync(folder).filter(name=>name.endsWith('.active'));
  check(active.length<=1,'Ambiguous Atlas coverage.');
  if (active.length) folder=local(join(local(join(folder,active[0])),'staging'));
  const db=readdirSync(folder).filter(name=>name.endsWith('.db'));
  check(db.length===1,'Missing or ambiguous Atlas map.');
  return closed(join(folder,db[0]));
}

// Match AtlasStore.Digest, including the owner and little-endian chunk address.
function validChunk(db,owner,{x,z}) {
  const row=db.prepare(`SELECT payload,digest FROM chunks WHERE x=? AND z=?
    AND length(payload) BETWEEN 1 AND 6000 AND length(digest)=32`).get(x,z);
  if (!row) return false;
  const address=Buffer.alloc(8);
  address.writeInt32LE(x,0);
  address.writeInt32LE(z,4);
  return createHash('sha256').update(Buffer.from(owner,'hex')).update(address).update(row.payload)
    .digest().equals(row.digest);
}

// Only between launches, after the first client has exited and the coverage was checked.
export function stageRepair(root,dir) {
  disposable(root,dir);
  check(basename(dir)==='mods-sp','Expected disposable Atlas world.');
  const file=atlasFile(dir);
  const active=dirname(dirname(file));
  const owner=basename(active).slice(0,-7);
  check(/^[a-f0-9]{64}\.active$/i.test(basename(active)) && file===join(active,'staging','map.db') &&
    lstatSync(local(join(active,owner+'.backup'))).isFile(),'Missing migrated Atlas copy.');
  const marker=local(join(dir,'stress.target'));
  const target=readFileSync(marker,'utf8');
  unlinkSync(marker);
  check(/^\d{1,9},\d{1,9}$/.test(target),'Invalid stress target.');
  const [cx,cz]=target.split(',').map(Number);
  const db=new DatabaseSync(file);
  let position;
  try {
    db.exec('BEGIN IMMEDIATE');
    check(db.prepare('SELECT hex(owner) AS id FROM atlas').get()?.id===owner.toUpperCase(),'Wrong Atlas owner.');
    position=db.prepare(`SELECT x,z FROM chunks WHERE x BETWEEN ? AND ? AND z BETWEEN ? AND ?
      AND length(digest)=32 AND digest<>zeroblob(32) ORDER BY abs(x-?)+abs(z-?),x,z LIMIT 1`)
      .get(cx-2,cx+2,cz-2,cz+2,cx,cz);
    check(position && validChunk(db,owner,position),'No intact explored chunk near player for stress test.');
    check(db.prepare('UPDATE chunks SET digest=zeroblob(32) WHERE x=? AND z=?')
      .run(position.x,position.z).changes===1,'Could not stage repair.');
    db.exec('COMMIT');
  } finally { db.close(); }
  return ()=>{
    disposable(root,dir);
    check(atlasFile(dir)===file,'Atlas database changed.');
    const after=new DatabaseSync(file,{readOnly:true});
    try {
      return validChunk(after,owner,position);
    } finally { after.close(); }
  };
}

function disposable(root,dir) {
  const parent=dirname(dir), pair=dirname(parent);
  check(dirname(pair)===join(root,'trials') && /^trial-[a-f0-9-]{36}$/.test(basename(pair))
    && ['0','1'].includes(basename(parent)) && roots.includes(basename(dir)),'Expected disposable trial.');
  for (const part of [root,dirname(pair),pair,parent,dir]) local(part);
}

// Only after the trial client has exited. Persistent profiles remain read-only.
export function settleTrial(root,dir) {
  disposable(root,dir);
  local(join(dir,'Saves'));
  function checkpoint(path) {
    local(path);
    local(path+'-shm');
    check(!lstatSync(local(path+'-journal'),{throwIfNoEntry:false})?.size,'Pending SQLite rollback journal in trial.');
    if (!lstatSync(local(path+'-wal'),{throwIfNoEntry:false})?.size) return;
    check(lstatSync(path).isFile(),'Missing trial database.');
    const db=new DatabaseSync(path);
    try {
      const {busy,log,checkpointed}=db.prepare('PRAGMA wal_checkpoint(TRUNCATE)').get();
      check(!busy && log===0 && checkpointed===0,'Trial database busy or WAL checkpoint incomplete.');
      check(db.prepare('PRAGMA quick_check').get().quick_check==='ok','Trial database failed SQLite quick_check.');
    } finally { db.close(); }
    closed(path);
    console.log(`SQLite: WAL consolidado y verificado en ${basename(dir)} (${path.endsWith('.vcdbs')?'partida':'mapa'}).`);
  }
  function maps(folder) {
    if (!existsSync(local(folder))) return;
    for (const name of readdirSync(folder)) {
      const path=local(join(folder,name));
      if (lstatSync(path).isDirectory()) maps(path);
      else if (name.endsWith('.db')) checkpoint(path);
    }
  }
  checkpoint(join(dir,relative));
  maps(join(dir,'Maps'));
  maps(join(local(join(dir,'ModData')),'SeraphAtlas'));
}

function measurePair(exe,dir,key,id,env,initialPositions) {
  const runs=[];
  const stress=env.SERAPH_ROUTE==='stress';
  let previous=initialPositions,verifyRepair;
  for (const pass of [1,2]) {
    check(identity(join(dir,relative))===id,'Trial identity changed before launch.');
    const session=randomUUID().replaceAll('-','');
    const folder=local(join(local(join(runtime,'diagnostics')),session));
    check(!existsSync(folder),'Duplicate session.');
    const before=inventory(dir,relative);
    console.log(`${key} ${pass}/2: no interactúes con el juego. Se cerrará al terminar la ruta.`);
    execFileSync('pwsh',['-NoProfile','-ExecutionPolicy','Bypass','-File',join(repo,'scripts/run-map-pass.ps1'),
      '-Game',exe,'-DataPath',dir,'-World',world,'-Signal',join(folder,'route.done')],
      {stdio:'inherit',env:{...env,SERAPH_BENCH_SESSION:session,SERAPH_BENCH_PASS:String(pass)}});
    settleTrial(runtime,dir);
    check(identity(join(dir,relative))===id,'Trial identity changed.');
    const {delta}=json(recordGrowth(runtime,dir,key,before,env.SERAPH_TRIAL));
    const meta=json(local(join(folder,'metadata.json')));
    check(meta.run.profile===key && meta.run.initial===env.SERAPH_TRIAL && meta.run.repetition===pass &&
      meta.run.scenario===(stress?'stress-v1':'map-v2') && meta.peakResidentBytes>0,'Wrong benchmark session.');
    validateCapture(meta);
    const events=readFileSync(local(join(folder,'operations.jsonl')),'utf8').trim().split(/\r?\n/).map(line=>JSON.parse(line));
    const elapsedMs=verifyRoute(events,stress);
    const atlas=key==='atlas-diag';
    const positions=coverage(atlas?atlasFile(dir):closed(join(dir,'Maps',id+'.db')),atlas);
    if (previous?.size) retained(previous,positions);
    if (!positions.size) console.warn(`${key}: mapa vacío en disco; cobertura sin verificar. Se conservan los tiempos.`);
    previous=positions;
    const result={session,meta,growth:delta.total,chunks:positions.size,elapsedMs};
    if (stress) {
      Object.assign(result,stressCounters(events),{delta});
      if (pass===1) verifyRepair=stageRepair(runtime,dir);
      else result.restored=verifyRepair();
    }
    runs.push(result);
  }
  return runs;
}

export function trialSettings(root,name,benchmark=false) {
  const dir=join(root,name);
  const file=join(dir,'clientsettings.json');
  function verify() {
    disposable(root,dir);
    local(file);
  }
  verify();
  const source=inspect(root,'vanilla-sp');
  const settings=json(join(source,'clientsettings.json'));
  check(settings.stringSettings?.sessionkey && settings.stringSettings.playeruid,
    'Inicia sesión en Vanilla SP y cierra el juego antes de repetir la prueba.');
  settings.stringListSettings.modPaths=['Mods',join(dir,'Mods')];
  // Vanilla 1.22.7 batches writes above 100 distinct chunks. At 160 blocks
  // a stationary player can see fewer than that during the entire route.
  if (benchmark) {
    settings.intSettings ??= {};
    settings.intSettings.viewDistance=Math.max(320,settings.intSettings.viewDistance ?? 0);
  }
  writeFileSync(file,JSON.stringify(settings),{flag:'wx'});
  return ()=>{
    verify();
    if (existsSync(file)) unlinkSync(file);
  };
}

function trial(left,right,mode='manual') {
  const automatic=mode!=='manual', stress=mode==='stress';
  const pair=trialPair(runtime,left,right,mode==='benchmark-small'?'small':'default');
  const {dirs,initial,id,sample}=pair;
  const positions=automatic ? pair.positions ?? initialCoverage(runtime,pair) : undefined;
  if (stress) check(positions.size>0,
    'Atlas Stress requires an explored Vanilla map.');
  const cwd = join(runtime,'game');
  const deployments=[];
  const exe = join(cwd,'Vintagestory.exe');
  function prepare(i,key) {
    const dir = join(runtime,dirs[i]);
    const {mods} = profiles[key];
    const args = [`--dataPath=${dir}`];
    inspect(runtime,dirs[i],mods);
    const root = dirname(dir);
    const token = reserve(root,key,basename(dir));
    const deployment={root,key,token,name:basename(dir)};
    deployments.push(deployment);
    deployment.cleanup=trialSettings(runtime,dirs[i],automatic);
    inspect(runtime,dirs[i],mods);
    buildMods(dir,key,token);
    check(identity(join(dir,relative)) === id,'Trial identity changed.');
    const env = {...process.env,SERAPH_TRIAL:initial,SERAPH_ROUTE:stress?'stress':'map'};
    delete env.SERAPH_ATLAS_SP;
    delete env.SERAPH_BENCH_SESSION;
    delete env.SERAPH_BENCH_PASS;
    env.VSMODS_DEV_MODE = '1';
    if (mods.includes('seraphatlas')) env.SERAPH_ATLAS_SP = dir;
    env.SERAPH_DIAGNOSTICS = key;
    if (mods.includes('seraphatlas') && existsSync(join(dir,'Maps',id+'.db'))) {
      const restore = prepareConsent(runtime,dir,id);
      console.log('Revisa el consentimiento de Atlas en la copia de ensayo y cierra el juego. Rechazarlo detiene la prueba.');
      execFileSync(exe,[...args,`--openWorld=${world}`],{cwd,stdio:'inherit',
        env:{...env,SERAPH_ROUTE:'',SERAPH_DIAGNOSTICS:''}});
      settleTrial(runtime,dir);
      restore();
    }
    return {key,dir,env,args,mods};
  }
  const runs=[];
  try {
    const prepared=[prepare(0,left),prepare(1,right)];
    for (const {key,dir,env,args} of prepared) {
      if (automatic) {
        runs.push(measurePair(exe,dir,key,id,env,positions));
        continue;
      }
      console.log(`${key}: wait for the route completion message and exit normally.`);
      const before = inventory(dir,relative);
      execFileSync(exe,[...args,`--openWorld=${world}`],{cwd,stdio:'inherit',env});
      settleTrial(runtime,dir);
      check(identity(join(dir,relative)) === id,'Trial identity changed.');
      recordGrowth(runtime,dir,key,before,initial);
    }
  } finally {
    const errors=[];
    for (const {root,key,token,name,cleanup} of deployments) {
      try { cleanup?.(); } catch (error) { errors.push(error); }
      try { release(root,key,token,name); } catch (error) { errors.push(error); }
    }
    if (errors.length) throw new AggregateError(errors,`Check trial cleanup: ${initial}`);
  }
  if (automatic) {
    const result=stress?stressResult(runs):benchmarkResult(runs,compare,validateCapture);
    if (sample) result.sample=sample;
    const folder=join(runtime,'trials',initial);
    const text=stress?stressMarkdown(result):markdown(result);
    const name=stress?'stress':'comparison';
    writeFileSync(join(folder,name+'.json'),JSON.stringify(result,null,2),{flag:'wx'});
    writeFileSync(join(folder,name+'.md'),text,{flag:'wx'});
    console.log(text,join(folder,name+'.md'));
    if (stress && result.regressions.length) process.exitCode=1;
  }
}

export function validateCapture(s) {
    check(s.schema === 1 && s.complete && s.dropped === 0 && !s.run.changed && !s.run.panel,
      'Incomplete capture, changed settings or visible panel.');
    check(s.run.initial?.startsWith('trial-') && ['map-v1','map-v2','stress-v1'].includes(s.run.scenario),'Unverified initial state or route.');
    if (profiles[s.run.profile]?.mods.includes('seraphatlas') || s.run.mods.some(m=>m.startsWith('seraphatlas@')))
      check(s.run.atlasActive === true,'Atlas terrain activation was not confirmed.');
    check(s.phases?.idle && s.phases.navigation,'Missing idle or navigation metrics.');
    for (const phase of ['idle','navigation'])
      for (const metric of ['median','p95','p99','fps','lowFps'])
        check(Number.isFinite(s.phases[phase][metric]),`Missing ${phase}.${metric}`);
}

export function compare(a,b) {
  validateCapture(a);
  validateCapture(b);
  if (a.run.scenario!=='map-v1')
    check(a.run.repetition===1 && b.run.repetition===1,'Reentries are independent snapshots.');
  for (const field of ['initial','game','graphics','setting','level','categories','scenario'])
    check(a.run[field] != null && JSON.stringify(a.run[field]) === JSON.stringify(b.run[field]),`Mismatch: ${field}`);
  for (const mod of a.run.mods)
    if (b.run.mods.some(m=>m.split('@')[0] === mod.split('@')[0])) check(b.run.mods.includes(mod),'Module version mismatch.');
  const delta = {};
  for (const phase of ['idle','navigation']) {
    delta[phase] = {};
    for (const metric of ['median','p95','p99','fps','lowFps']) {
      const x = a.phases[phase][metric], y = b.phases[phase][metric];
      delta[phase][metric] = y-x;
    }
  }
  return delta;
}

if (process.argv[1] && resolve(process.argv[1]) === script) {
  const [action,key,token] = process.argv.slice(2);
  check(isAbsolute(runtime) && !runtime.toLowerCase().startsWith(repo.toLowerCase()+sep),
    'LOCALAPPDATA must point outside the repository.');
  local(dirname(runtime));
  mkdirSync(local(runtime),{recursive:true});
  const game = join(runtime,'game');
  const install = process.env.VINTAGE_STORY || join(process.env.APPDATA,'Vintagestory');
  if (!existsSync(game)) symlinkSync(install,game,'junction');
  check(realpathSync(game) === realpathSync(install),'Incorrect game junction');
  const ps = cmd=>execFileSync('pwsh',['-NoProfile','-Command',cmd],{encoding:'utf8'}).trim();
  const clients = `$ErrorActionPreference='Stop'; Get-CimInstance Win32_Process -Filter "Name='Vintagestory.exe' OR Name='dotnet.exe'" | Where-Object { $_.Name -eq 'Vintagestory.exe' -or $_.CommandLine -match 'Vintagestory\\.dll' }`;
  if (action === 'compare') {
    const sessions = [key,token].map(id=>{
      check(/^[a-f0-9]{32}$/.test(id),'Expected two session folder names.');
      return json(join(runtime,'diagnostics',id,'metadata.json'));
    });
    console.log({reference:key,candidate:token,mods:sessions.map(s=>s.run.mods),delta:compare(...sessions)});
  } else if (action === 'watch') {
    const name = client;
    check(ps(`
      $limit=(Get-Date).AddMinutes(3)
      do {
        $p=& { ${clients} } | Where-Object { $_.CommandLine -match '${name}' }
        if ($p) {
          $p | ForEach-Object { Wait-Process -Id $_.ProcessId -ErrorAction SilentlyContinue }
          'done'
          break
        }
        Start-Sleep -Milliseconds 500
      } while ((Get-Date) -lt $limit)`),'Debug launch timed out; recover manually.');
    try {
      const dir = join(runtime,name);
      check(json(lock(dir)).token === token,'Wrong SP session');
      const before = JSON.parse(process.argv[5]);
      if (before) recordGrowth(runtime,dir,key,before);
    } catch (error) {
      if (!(error instanceof PendingJournal)) throw error;
    } finally { release(runtime,key,token); }
  } else {
    check(!ps(`${clients} | Select-Object -ExpandProperty ProcessId`),'Close Vintage Story first.');
    if (action === 'setup') setup();
    else if (action === 'benchmark' || action === 'benchmark-small') trial('atlas-diag','vanilla-diag',action);
    else if (action === 'stress') trial('atlas-diag','atlas-diag','stress');
    else if (action === 'trial') trial(key,token);
    else if (action === 'deploy') deploy(key);
    else if (action === 'recover') {
      const dir = local(join(runtime,client));
      if (existsSync(lock(dir))) {
        const session = json(lock(dir));
        check(Object.hasOwn(profiles,session.key),'Unknown recovery target');
        release(runtime,session.key,session.token);
      }
    } else throw new Error('Use setup, deploy <profile>, benchmark, trial, compare or recover.');
  }
}
