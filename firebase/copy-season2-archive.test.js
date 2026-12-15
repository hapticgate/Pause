// copy-season2-archive.js against the Firestore emulator (npm test runs it with the rules tests; the Admin SDK reads
// FIRESTORE_EMULATOR_HOST, which `firebase emulators:exec` sets, and is not bound by the rules).
const { test, before, beforeEach } = require('node:test');
const assert = require('node:assert');
const { initializeApp } = require('firebase-admin/app');
const { getFirestore, Timestamp } = require('firebase-admin/firestore');
const { copyArchive } = require('./copy-season2-archive');

let db;

before(() => {
  if (!process.env.FIRESTORE_EMULATOR_HOST) throw new Error('run through `npm test` (the Firestore emulator)');
  db = getFirestore(initializeApp({ projectId: 'demo-pause-shared' }, 'copy-season2-archive-test'));
});

async function clear() {
  for (const c of ['main', 'power', 's2_main', 's2_power']) {
    const snap = await db.collection(c).get();
    await Promise.all(snap.docs.map((d) => d.ref.delete()));
  }
}

beforeEach(clear);

const run = { ship: 7, hearts: 4, endHearts: 0, pauses: 2, skin: 0, powerUps: 0 };
const row = (extra) => ({ name: 'KANEDA', platform: 'android', score: 1000, dust: 900, worlds: 5, run, updatedAt: Timestamp.fromMillis(1700000000000), ...extra });

test('copy: a dry run counts and writes nothing', async () => {
  await db.collection('main').doc('s2').set(row({ season: 2, rounds: 9 }));
  const report = await copyArchive(db);
  assert.deepStrictEqual(report.main, { read: 1, copied: 1, skippedNewer: 0 });
  assert.strictEqual((await db.collection('s2_main').get()).size, 0);
});

test('copy: Season 2 and Season 1 rows are copied field for field; Season 3 rows are skipped; the source is untouched', async () => {
  await db.collection('main').doc('s2').set(row({ season: 2, rounds: 9 }));
  await db.collection('main').doc('s1').set(row({ score: 50 }));                 // no season: Season 1
  await db.collection('main').doc('s3').set(row({ score: 10, season: 3 }));
  await db.collection('power').doc('p2').set(row({ season: 2, run: { ...run, powerUps: 1 } }));
  const report = await copyArchive(db, { apply: true });
  assert.deepStrictEqual(report.main, { read: 3, copied: 2, skippedNewer: 1 });
  assert.deepStrictEqual(report.power, { read: 1, copied: 1, skippedNewer: 0 });
  const s2 = (await db.collection('s2_main').doc('s2').get()).data();
  assert.strictEqual(s2.score, 1000);
  assert.strictEqual(s2.season, 2);
  assert.strictEqual(s2.rounds, 9);
  assert.strictEqual(s2.updatedAt.toMillis(), 1700000000000);
  assert.ok((await db.collection('s2_main').doc('s1').get()).exists);
  assert.ok(!(await db.collection('s2_main').doc('s3').get()).exists);
  assert.ok((await db.collection('s2_power').doc('p2').get()).exists);
  assert.strictEqual((await db.collection('main').get()).size, 3);
});

test('copy: a second run refreshes Season 2 rows and keeps the archived row of a player who moved on to Season 3', async () => {
  await db.collection('main').doc('a').set(row({ score: 5000, season: 2 }));
  await db.collection('main').doc('b').set(row({ score: 100, season: 2 }));
  await copyArchive(db, { apply: true });
  await db.collection('main').doc('a').set(row({ score: 10, season: 3 }));   // a's first Season 3 score
  await db.collection('main').doc('b').set(row({ score: 200, season: 2 }));  // a 1.4.x client improves b's row
  await copyArchive(db, { apply: true });
  assert.strictEqual((await db.collection('s2_main').doc('a').get()).data().score, 5000);
  assert.strictEqual((await db.collection('s2_main').doc('b').get()).data().score, 200);
});
