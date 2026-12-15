#!/usr/bin/env node
// One-time Season 2 archive copy for Season 3 (1.5.0). docs/season-3-board.md.
//
// Copies every Season 2 (and Season 1) row of the shared board, `main` and `power`, into the frozen archive
// `s2_main` / `s2_power`, field for field (updatedAt kept). Run it JUST BEFORE 1.5.0 goes live: from then on a
// player's first Season 3 score replaces their row in `main` / `power`, and the Season 2 best it held is gone from there.
//
//   DRY RUN (the default: reads only, writes nothing, prints what it would copy):
//     node copy-season2-archive.js --project <project id>
//   COPY:
//     node copy-season2-archive.js --project <project id> --apply
//
// Credentials: Application Default Credentials of an account with Firestore access to the project
// (`gcloud auth application-default login`). With FIRESTORE_EMULATOR_HOST set it talks to the emulator instead.
//
// What it does, per source row:
//   * season absent, 1 or 2   copied to the archive (set: an earlier copy of the row is replaced by the current one)
//   * season 3 or above       skipped: the player already played Season 3; their archive row (if an earlier run of this
//                             script copied it) is left as it is
// It never deletes and never touches `main` / `power`. Running it again is safe: it refreshes the rows still in
// Season 2 (a 1.4.x client may still improve them) and keeps what Season 3 rows already replaced.
'use strict';

const SOURCES = [
  { from: 'main', to: 's2_main' },
  { from: 'power', to: 's2_power' },
];
const ARCHIVE_SEASON = 2;   // SeasonConfig.ArchiveSeason
const BATCH = 400;          // under Firestore's 500 writes per batch

// The season that wrote a row (absent = Season 1, as firestore.rules reads it).
function seasonOf(data) {
  return typeof data.season === 'number' ? data.season : 1;
}

// Copies (or, with apply false, counts) one database's archive. `db` is a firebase-admin Firestore. Returns, per
// source, { read, copied, skippedNewer }.
async function copyArchive(db, { apply = false, log = () => {} } = {}) {
  const report = {};
  for (const { from, to } of SOURCES) {
    const snap = await db.collection(from).get();
    const r = { read: 0, copied: 0, skippedNewer: 0 };
    let batch = db.batch();
    let inBatch = 0;
    for (const d of snap.docs) {
      r.read++;
      const data = d.data();
      if (seasonOf(data) > ARCHIVE_SEASON) { r.skippedNewer++; continue; }
      r.copied++;
      if (!apply) continue;
      batch.set(db.collection(to).doc(d.id), data);
      if (++inBatch >= BATCH) { await batch.commit(); batch = db.batch(); inBatch = 0; }
    }
    if (apply && inBatch > 0) await batch.commit();
    report[from] = r;
    log(`${from} -> ${to}: ${r.read} read, ${r.copied} ${apply ? 'copied' : 'to copy'}, ${r.skippedNewer} already Season 3 (skipped)`);
  }
  return report;
}

module.exports = { copyArchive, seasonOf, SOURCES, ARCHIVE_SEASON };

if (require.main === module) {
  const args = process.argv.slice(2);
  const apply = args.includes('--apply');
  const at = args.indexOf('--project');
  const project = at >= 0 ? args[at + 1] : undefined;
  if (!project) {
    console.error('usage: node copy-season2-archive.js --project <project id> [--apply]   (dry run without --apply)');
    process.exit(2);
  }
  const { initializeApp } = require('firebase-admin/app');
  const { getFirestore } = require('firebase-admin/firestore');
  const db = getFirestore(initializeApp({ projectId: project }));
  const where = process.env.FIRESTORE_EMULATOR_HOST ? `emulator ${process.env.FIRESTORE_EMULATOR_HOST}` : `project ${project}`;
  console.log(`${apply ? 'COPY' : 'DRY RUN (nothing is written; add --apply to copy)'}: ${where}`);
  copyArchive(db, { apply, log: (line) => console.log('  ' + line) })
    .then(() => console.log(apply ? 'done.' : 'dry run done: nothing was written.'))
    .catch((e) => { console.error(e); process.exit(1); });
}
