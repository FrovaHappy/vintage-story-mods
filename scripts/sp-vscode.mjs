import { readFileSync, writeFileSync } from 'node:fs';
import { profiles, client, debugWorld } from './sp.mjs';

const base = '${workspaceFolder}';
const runtime = '${env:LOCALAPPDATA}/VintageStoryMods';
const launch = '.vscode/launch.json';
const tasks = '.vscode/tasks.json';
const load = file => JSON.parse(readFileSync(file,'utf8'));
const save = (file,obj) => writeFileSync(file,JSON.stringify(obj,null,2)+'\n');
const config = load(launch), jobs = load(tasks);
config.configurations = config.configurations.filter(x=>!/^(SP|MP):/.test(x.name));
jobs.tasks = jobs.tasks.filter(x=>!x.label.startsWith('SP:') && x.label!=='MP: All Mods Diagnostics');

function task(label,...args) {
  jobs.tasks.push({label,command:'node',args:[`${base}/scripts/sp.mjs`,...args],
    type:'process',problemMatcher:[]});
  return jobs.tasks.at(-1);
}

task('SP: Prepare world','setup');
task('SP: Recover deployment','recover');
task('SP: Benchmark Vanilla vs Atlas','benchmark');
task('SP: Benchmark Vanilla vs Atlas (Small)','benchmark-small');
task('SP: Atlas Stress','stress');
const data = `${runtime}/${client}`;
const server = '127.0.0.1:42421';
for (const [key,{label,mods}] of Object.entries(profiles)) {
  const mp = key === 'mp-diag';
  const job = task(`${mp?'MP':'SP'}: ${label}`,'deploy',key);
  const env = {VSMODS_DEV_MODE:'1',SERAPH_DIAGNOSTICS:key};
  if (mp) {
    job.dependsOn = 'MP: prepare and start local server';
    env.SERAPH_ATLAS_MP = server;
  } else if (mods.includes('seraphatlas')) env.SERAPH_ATLAS_SP = data;
  config.configurations.push({
    name:job.label,type:'coreclr',preLaunchTask:job.label,
    request:'launch',program:`${runtime}/game/Vintagestory.exe`,
    cwd:`${runtime}/game`,args:[`--dataPath=${data}`,...(mp?['-c',server]:[`--openWorld=${debugWorld}`])],env,
    justMyCode:false,stopAtEntry:false
  });
}
save(launch,config);
save(tasks,jobs);
