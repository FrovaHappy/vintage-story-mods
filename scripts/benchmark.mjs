import { DatabaseSync } from 'node:sqlite';

// A vanilla position is a packed 54-bit integer. Keep it exact even above 2^53.
export function coverage(file,atlas) {
  const db=new DatabaseSync(file,{readOnly:true});
  try {
    const sql=atlas ? 'SELECT CAST((z << 27) | x AS TEXT) AS pos FROM chunks'
      : 'SELECT CAST(position AS TEXT) AS pos FROM mappiece';
    const positions=new Set();
    for (const {pos} of db.prepare(sql).iterate()) positions.add(pos);
    return positions;
  } finally { db.close(); }
}

export function retained(before,after) {
  if (!before.size) throw new Error('Cannot verify reentry: empty map.');
  for (const pos of before) if (!after.has(pos)) throw new Error('Entry lost map coverage.');
  return before.size;
}

export function verifyRoute(events,stress=false) {
  const route=events.filter(e=>e.Source==='route.client');
  const expected=['open','wide','near','wide','panEast','panWest','panNorth','panSouth',
    ...Array(10).fill(['close','open']).flat(),...Array(25).fill(['zoomIn','zoomOut']).flat(),'close','finished'];
  if (stress) expected.splice(3,0,...Array(81).fill('sweep'),'wide',...Array(81).fill('sweep'),'near');
  if (route.length!==expected.length || route.some((e,i)=>e.Name!==expected[i]))
    throw new Error('Incomplete map route.');
  const observed=events.filter(e=>e.Source==='map.client' && ['open','reopen','close'].includes(e.Name));
  if (observed.length!==22 || observed.some((e,i)=>e.Name!==(i%2 ? 'close' : i ? 'reopen' : 'open')))
    throw new Error('Unexpected map openings.');
  const ready=events.find(e=>e.Source==='game.client' && e.Name==='level.ready.ms');
  const start=route[0].Milliseconds-ready?.Value;
  const end=route.at(-1).Milliseconds-route.at(-2).Milliseconds;
  if (!(start>=30000 && end>=59990)) throw new Error('Missing idle windows.');
  return route.at(-1).Milliseconds-ready.Value;
}

export function stressCounters(events) {
  const peak=name=>{
    const samples=events.filter(e=>e.Source==='atlas.client' && e.Name===name);
    if (!samples.length || samples.some(e=>!Number.isSafeInteger(e.Value) || e.Value<0))
      throw new Error(`Missing or invalid Atlas counter: ${name}`);
    return samples.reduce((n,e)=>Math.max(n,e.Value),0);
  };
  return {pages:peak('pages'),repairs:peak('repairs.total')};
}

export function stressResult(runs) {
  const reference={version:'stress-v1',maxPages:128,requireValidDigest:true};
  if (runs.length!==2 || runs.some(pair=>pair.length!==2)) throw new Error('Missing stress runs.');
  const first=runs[0][0].meta.run;
  const passes=[];
  const failures=new Map();
  for (const [index,pair] of runs.entries()) {
    const failed=new Set();
    for (const [i,pass] of pair.entries()) {
      const {meta,pages,repairs,restored,chunks,delta,elapsedMs,session}=pass;
      const run=meta.run;
      if (run.scenario!==reference.version || run.profile!=='atlas-diag' || run.repetition!==i+1 ||
          !run.atlasActive || !chunks || !pages) throw new Error('Incomplete Atlas stress pass.');
      for (const key of ['initial','game','graphics','setting','categories','level','mods'])
        if (first[key]==null || JSON.stringify(first[key])!==JSON.stringify(run[key])) throw new Error(`Stress mismatch: ${key}`);
      if (pages>reference.maxPages) failed.add('page-limit');
      // The initial player-area refresh can rewrite the chunk before the repair scanner sees it.
      if (i && reference.requireValidDigest && !restored) failed.add('repair');
      passes.push({copy:index+1,pass:i+1,session,elapsedMs,chunks,pages,repairs,restored,delta,
        peakResidentBytes:meta.peakResidentBytes,navigation:meta.phases.navigation});
    }
    for (const key of failed) failures.set(key,(failures.get(key) ?? 0)+1);
  }
  return {schema:1,reference,game:first.game,graphics:first.graphics,mods:first.mods,passes,
    regressions:[...failures.keys()].filter(k=>failures.get(k)===2),
    intermittent:[...failures.keys()].filter(k=>failures.get(k)===1)};
}

export function stressMarkdown({reference,passes,regressions,intermittent}) {
  const lines=[`# Atlas · ${reference.version}`,'',
    '| Copia | Entrada | Páginas pico | Reparaciones | Registro recuperado | RAM pico MiB | Mapa p95 ms | Crecimiento MiB |',
    '|---|---|---|---|---|---|---|---|'];
  for (const p of passes)
    lines.push(`| ${p.copy} | ${p.pass} | ${p.pages} | ${p.repairs} | ${p.restored==null?'—':p.restored?'sí':'no'} | ${(p.peakResidentBytes/1048576).toFixed(2)} | ${p.navigation.p95} | ${(p.delta.total/1048576).toFixed(2)} |`);
  lines.push('',`Fallos repetidos en ambas copias: ${regressions.join(', ') || 'ninguno'}.`,
    `Fallos en una copia: ${intermittent.join(', ') || 'ninguno'}.`,
    `Referencia: máximo ${reference.maxPages} páginas muestreadas y recuperación del registro alterado en cada reentrada.`,
    'El refresco inicial puede restaurar el registro antes del escaneo de reparaciones.',
    'La RAM es del proceso completo. El crecimiento incluye partida, respaldo y cartografía.','');
  return lines.join('\n');
}

export function benchmarkResult(runs,compare,validateCapture) {
  const [atlas,vanilla]=runs;
  const passes=[];
  for (const [index,pair] of runs.entries()) {
    if (pair.length!==2) throw new Error('Missing reentry.');
    for (const [i,{meta,session,chunks,growth,elapsedMs}] of pair.entries()) {
      const {profile,repetition,scenario}=meta.run;
      if (profile!==['atlas-diag','vanilla-diag'][index] || repetition!==i+1 || scenario!=='map-v2' ||
          !(meta.peakResidentBytes>0) || !Number.isSafeInteger(chunks) || chunks<0 || (i===1 && chunks<pair[0].chunks))
        throw new Error('Wrong benchmark pass, lost coverage or missing samples.');
      validateCapture(meta);
      passes.push({profile,repetition,session,chunks,growth,elapsedMs,peakResidentBytes:meta.peakResidentBytes,
        idle:meta.phases.idle,navigation:meta.phases.navigation});
    }
    for (const key of ['initial','game','graphics','setting','categories','level','mods'])
      if (JSON.stringify(pair[0].meta.run[key])!==JSON.stringify(pair[1].meta.run[key]))
        throw new Error(`Reentry mismatch: ${key}`);
  }
  // Only the first entries share a snapshot. Reentries may have grown independently.
  const delta=compare(vanilla[0].meta,atlas[0].meta);
  delta.peakResidentBytes=atlas[0].meta.peakResidentBytes-vanilla[0].meta.peakResidentBytes;
  return {schema:1,initial:vanilla[0].meta.run.initial,viewDistance:vanilla[0].meta.run.graphics.distance,
    coverageVerified:passes.every(p=>p.chunks>0),passes,delta};
}

export function markdown({passes,delta,coverageVerified,viewDistance,sample}) {
  const lines=['# Vanilla y Atlas · mapa','',
    ...(sample?[`Muestra pequeña: ${sample.chunks} chunks iniciales.`,'']:[]),
    `Distancia de visión: ${viewDistance} bloques.`,'',
    '| Perfil | Entrada | Reposo p50 ms | Mapa p50 ms | Mapa p95 ms | FPS mapa | RAM pico MiB | Chunks | Crecimiento MiB |',
    '|---|---:|---:|---:|---:|---:|---:|---:|---:|'];
  for (const p of passes) lines.push(`| ${p.profile} | ${p.repetition} | ${p.idle.median} | ${p.navigation.median} | ${p.navigation.p95} | ${p.navigation.fps.toFixed(2)} | ${(p.peakResidentBytes/1048576).toFixed(2)} | ${p.chunks} | ${(p.growth/1048576).toFixed(2)} |`);
  lines.push('',`Atlas menos Vanilla, primera entrada: ${delta.navigation.median.toFixed(2)} ms de mediana en mapa, ${delta.navigation.p95.toFixed(2)} ms en p95 y ${(delta.peakResidentBytes/1048576).toFixed(2)} MiB de RAM pico.`,
    '', coverageVerified ? 'Reentrada: se conservaron las coordenadas de cada mapa. La comprobación no mide igualdad de píxeles.'
      : '**Cobertura sin verificar:** al menos un mapa estaba vacío en disco. Solo se comparan tiempos y RAM.',
    'El crecimiento incluye partida, cartografía y respaldos. Una pareja no basta para establecer una regresión.','');
  return lines.join('\n');
}
