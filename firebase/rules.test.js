// Firestore rules for the shared leaderboard, run against the emulator:
//   npm test   (firebase emulators:exec starts the emulator, then `node --test`)
// Covers test-vectors.json (also read by the C# mirror, SharedLeaderboardTest) and a few rules-only cases.
const { test, before, after, beforeEach } = require('node:test');
const fs = require('node:fs');
const path = require('node:path');
const { initializeTestEnvironment, assertSucceeds, assertFails } = require('@firebase/rules-unit-testing');
const {
  doc, setDoc, updateDoc, getDoc, getDocs, deleteDoc, collection, query, where, orderBy, limit, serverTimestamp, Timestamp,
} = require('firebase/firestore');

const vectors = JSON.parse(fs.readFileSync(path.join(__dirname, 'test-vectors.json'), 'utf8')).cases;
const OWNER = 'uid-owner';
const PROVIDERS = { android: 'playgames.google.com', ios: 'gc.apple.com' };
const asUser = (uid, provider) => env.authenticatedContext(uid, { firebase: { sign_in_provider: provider, identities: {} } }).firestore();

let env;

before(async () => {
  env = await initializeTestEnvironment({
    projectId: 'demo-pause-shared',
    firestore: { rules: fs.readFileSync(path.join(__dirname, 'firestore.rules'), 'utf8') },
  });
});

after(async () => { await env.cleanup(); });

beforeEach(async () => { await env.clearFirestore(); });

async function seed(table, uid, data, secondsAgo) {
  await env.withSecurityRulesDisabled(async (ctx) => {
    await setDoc(doc(ctx.firestore(), table, uid), {
      ...data,
      updatedAt: Timestamp.fromMillis(Date.now() - secondsAgo * 1000),
    });
  });
}

for (const v of vectors) {
  test(`${v.name} [${v.table} ${v.op}]`, async () => {
    if (v.hasExisting) await seed(v.table, OWNER, v.existing, v.sinceLastSeconds);
    const db = asUser(v.owner ? OWNER : 'uid-other', v.provider || PROVIDERS[v.doc.platform] || 'custom');
    const write = setDoc(doc(db, v.table, OWNER), { ...v.doc, updatedAt: serverTimestamp() });
    if (v.expect === 'allow') await assertSucceeds(write); else await assertFails(write);
  });
}

// Seasons share main / power (SeasonConfig.SharedMain / SharedPower): one row per player, tagged with `season`.
// The vectors above cover the overwrite rule; these check what the vectors cannot hold.
test('seasons: a Season 1 row is replaced by the first Season 2 write, then an old client cannot write over it', async () => {
  const v = vectors[0].doc;
  await seed('main', OWNER, { ...v, score: 50000, dust: 9000, worlds: 12 }, 100);
  const db = asUser(OWNER, 'playgames.google.com');
  await assertSucceeds(setDoc(doc(db, 'main', OWNER), { ...v, score: 10, dust: 1, worlds: 1, season: 2, updatedAt: serverTimestamp() }));
  const row = (await getDoc(doc(env.unauthenticatedContext().firestore(), 'main', OWNER))).data();
  if (row.score !== 10 || row.season !== 2) throw new Error(`row is ${JSON.stringify(row)}`);
  await env.withSecurityRulesDisabled(async (ctx) => {
    await setDoc(doc(ctx.firestore(), 'main', OWNER), { ...row, updatedAt: Timestamp.fromMillis(Date.now() - 100000) });
  });
  // An old 1.1.x client: no season field, every best higher.
  await assertFails(setDoc(doc(db, 'main', OWNER), { ...v, score: 99999, dust: 99999, worlds: 99, updatedAt: serverTimestamp() }));
});

test('seasons: a non-integer season is refused', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  await assertFails(setDoc(doc(db, 'main', OWNER), { ...vectors[0].doc, season: '2', updatedAt: serverTimestamp() }));
  await assertFails(setDoc(doc(db, 'main', OWNER), { ...vectors[0].doc, season: 2.5, updatedAt: serverTimestamp() }));
});

test('seasons: the S2 filter is a public list query on season (limit 25 or less)', async () => {
  await seed('main', 'a', { ...vectors[0].doc, season: 2 }, 100);
  await seed('main', 'b', { ...vectors[0].doc, score: 50 }, 100);
  const anon = env.unauthenticatedContext().firestore();
  for (const field of ['score', 'dust', 'worlds']) {
    const q = field === 'score'
      ? query(collection(anon, 'main'), where('season', '==', 2), orderBy('score', 'desc'), limit(10))
      : query(collection(anon, 'main'), where('season', '==', 2), orderBy(field, 'desc'), orderBy('score', 'desc'), limit(10));
    const snap = await assertSucceeds(getDocs(q));
    if (snap.size !== 1 || snap.docs[0].id !== 'a') throw new Error(`${field}: the S2 filter listed ${snap.size} rows`);
  }
  await assertFails(getDocs(query(collection(anon, 'main'), where('season', '==', 2), orderBy('score', 'desc'), limit(26))));
});

// Season 3 (1.5.0): the live view is `where season == 3` on main / power; Season 2 is the frozen s2_main / s2_power
// archive (copied by copy-season2-archive.js, which the rules do not bind). docs/season-3-board.md.
test('season 3: the S3 view is a public list query on season 3 (limit 25 or less), and a 1.4.x row is not in it', async () => {
  await seed('main', 'a', { ...vectors[0].doc, season: 3 }, 100);
  await seed('main', 'b', { ...vectors[0].doc, score: 99999, season: 2 }, 100);
  const anon = env.unauthenticatedContext().firestore();
  for (const field of ['score', 'dust', 'worlds']) {
    const q = field === 'score'
      ? query(collection(anon, 'main'), where('season', '==', 3), orderBy('score', 'desc'), limit(25))
      : query(collection(anon, 'main'), where('season', '==', 3), orderBy(field, 'desc'), orderBy('score', 'desc'), limit(25));
    const snap = await assertSucceeds(getDocs(q));
    if (snap.size !== 1 || snap.docs[0].id !== 'a') throw new Error(`${field}: the S3 view lists ${snap.size} rows`);
  }
  await assertFails(getDocs(query(collection(anon, 'main'), where('season', '==', 3), orderBy('score', 'desc'), limit(26))));
});

test('season 3: a 1.4.x client (season 2) can not write over a Season 3 row, and the 1.5.0 client takes the Season 2 row once', async () => {
  const v = vectors[0].doc;
  await seed('main', OWNER, { ...v, score: 50000, season: 2, rounds: 40 }, 100);
  const db = asUser(OWNER, 'playgames.google.com');
  await assertSucceeds(setDoc(doc(db, 'main', OWNER), { ...v, score: 10, dust: 1, worlds: 1, season: 3, rounds: 41, updatedAt: serverTimestamp() }));
  const row = (await getDoc(doc(env.unauthenticatedContext().firestore(), 'main', OWNER))).data();
  if (row.score !== 10 || row.season !== 3 || row.rounds !== 41) throw new Error(`row is ${JSON.stringify(row)}`);
  await env.withSecurityRulesDisabled(async (ctx) => {
    await setDoc(doc(ctx.firestore(), 'main', OWNER), { ...row, updatedAt: Timestamp.fromMillis(Date.now() - 100000) });
  });
  await assertFails(setDoc(doc(db, 'main', OWNER), { ...v, score: 99999, season: 2, rounds: 41, updatedAt: serverTimestamp() }));
});

test('season 2 archive: anyone reads it (get, and lists of 25 or less), in every tab order', async () => {
  for (const table of ['s2_main', 's2_power']) {
    const d = table === 's2_power' ? { ...vectors[0].doc, run: { ...vectors[0].doc.run, powerUps: 1 } } : vectors[0].doc;
    await seed(table, OWNER, { ...d, season: 2, rounds: 7 }, 100);
    await seed(table, 'uid-s1', { ...d, score: 50 }, 100);   // a Season 1 row (no season) copied with the rest
    for (const db of [env.unauthenticatedContext().firestore(), asUser('uid-other', 'gc.apple.com')]) {
      await assertSucceeds(getDoc(doc(db, table, OWNER)));
      for (const field of ['score', 'dust', 'worlds']) {
        const q = field === 'score'
          ? query(collection(db, table), orderBy('score', 'desc'), limit(25))
          : query(collection(db, table), orderBy(field, 'desc'), orderBy('score', 'desc'), limit(25));
        const snap = await assertSucceeds(getDocs(q));
        if (snap.size !== 2) throw new Error(`${table} ${field}: lists ${snap.size} rows, expected 2`);
      }
      await assertFails(getDocs(query(collection(db, table), orderBy('score', 'desc'), limit(26))));
      await assertFails(getDocs(query(collection(db, table), orderBy('score', 'desc'))));
    }
  }
});

test('season 2 archive: no client writes it; only the owner deletes their own row (DELETE MY DATA)', async () => {
  for (const table of ['s2_main', 's2_power']) {
    const d = table === 's2_power' ? { ...vectors[0].doc, run: { ...vectors[0].doc.run, powerUps: 1 } } : vectors[0].doc;
    const owner = asUser(OWNER, 'playgames.google.com');
    await assertFails(setDoc(doc(owner, table, 'uid-new'), { ...d, season: 2, updatedAt: serverTimestamp() }));
    await seed(table, OWNER, { ...d, season: 2 }, 100);
    await assertFails(setDoc(doc(owner, table, OWNER), { ...d, score: 99999, season: 2, updatedAt: serverTimestamp() }));
    await assertFails(setDoc(doc(owner, table, OWNER), { ...d, score: 99999, season: 3, updatedAt: serverTimestamp() }));
    await assertFails(setDoc(doc(env.unauthenticatedContext().firestore(), table, OWNER), { ...d, season: 2, updatedAt: serverTimestamp() }));
    await assertFails(deleteDoc(doc(asUser('uid-other', 'playgames.google.com'), table, OWNER)));
    await assertFails(deleteDoc(doc(env.unauthenticatedContext().firestore(), table, OWNER)));
    await assertSucceeds(deleteDoc(doc(owner, table, OWNER)));
  }
});

test('season 2 archive: other s<N>_ names stay closed', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  await assertFails(getDoc(doc(env.unauthenticatedContext().firestore(), 's3_main', OWNER)));
  await assertFails(setDoc(doc(db, 's3_main', OWNER), { ...vectors[0].doc, season: 3, updatedAt: serverTimestamp() }));
});

test('a string or fractional score is refused', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  const withScore = (score) => ({
    ...vectors[0].doc,
    score,
    updatedAt: serverTimestamp(),
  });
  await assertFails(setDoc(doc(db, 'main', OWNER), withScore('1000')));
  await assertFails(setDoc(doc(db, 'main', OWNER), withScore(1000.5)));
});

// Lifetime rounds (`rounds`): an int, never lowered. The vectors cover range, rounds-only, season-up and old clients;
// these check the types the C# vector reader cannot hold, and the full rounds-only round trip.
test('rounds: a string, fractional or null rounds is refused', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  for (const rounds of ['3', 2.5, null, true]) {
    await assertFails(setDoc(doc(db, 'main', OWNER), { ...vectors[0].doc, season: 2, rounds, updatedAt: serverTimestamp() }));
  }
});

test('rounds: a run that improves nothing still bumps rounds, the row keeps its bests', async () => {
  const v = { ...vectors[0].doc, season: 2 };
  await seed('main', OWNER, { ...v, rounds: 9 }, 100);
  const db = asUser(OWNER, 'playgames.google.com');
  await assertSucceeds(setDoc(doc(db, 'main', OWNER), { ...v, rounds: 10, updatedAt: serverTimestamp() }));
  const row = (await getDoc(doc(env.unauthenticatedContext().firestore(), 'main', OWNER))).data();
  if (row.rounds !== 10 || row.score !== v.score) throw new Error(`row is ${JSON.stringify(row)}`);
});

// Last seen (docs/shared-leaderboard.md): a login bump writes ONLY `lastSeen`, as the server time, moving forward, at most hourly.
const HOUR = 3600;
const powerDoc = () => ({ ...vectors[0].doc, run: { ...vectors[0].doc.run, powerUps: 1 } });
const rowOf = async (table) => (await getDoc(doc(env.unauthenticatedContext().firestore(), table, OWNER))).data();

// Highest level (`level`, the HUD's LV any run reached): an int 0..99, never lowered inside a season. The vectors cover range,
// season-up and old clients; these check the types the C# vector reader cannot hold, and that nothing else can move it.
test('level: a string, fractional or null level is refused', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  for (const level of ['12', 2.5, null, true]) {
    await assertFails(setDoc(doc(db, 'main', OWNER), { ...vectors[0].doc, season: 3, level, updatedAt: serverTimestamp() }));
  }
});

test('level: a run that only raises the level is written, an older row without it takes it, and the row keeps its bests', async () => {
  const v = { ...vectors[0].doc, season: 3, rounds: 4 };
  await seed('main', OWNER, v, 100);
  const db = asUser(OWNER, 'playgames.google.com');
  await assertSucceeds(setDoc(doc(db, 'main', OWNER), { ...v, level: 6, updatedAt: serverTimestamp() }));
  const row = await rowOf('main');
  if (row.level !== 6 || row.score !== v.score) throw new Error(`row is ${JSON.stringify(row)}`);
});

test('level: a login bump neither needs nor changes it, and a bump that also touches level is refused', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  await seed('main', OWNER, { ...vectors[0].doc, season: 3, rounds: 12, level: 9 }, 2 * HOUR);
  await assertSucceeds(updateDoc(doc(db, 'main', OWNER), { lastSeen: serverTimestamp() }));
  const after = await rowOf('main');
  if (after.level !== 9) throw new Error('the bump changed level');
  await env.withSecurityRulesDisabled(async (ctx) => {
    await setDoc(doc(ctx.firestore(), 'main', OWNER), { ...after, lastSeen: Timestamp.fromMillis(Date.now() - 2 * HOUR * 1000) });
  });
  await assertFails(updateDoc(doc(db, 'main', OWNER), { lastSeen: serverTimestamp(), level: 99 }));
});

test('level: the public lists still work with the field on rows, in every tab order', async () => {
  await seed('main', 'a', { ...vectors[0].doc, season: 3, level: 14 }, 100);
  const anon = env.unauthenticatedContext().firestore();
  for (const field of ['score', 'dust', 'worlds']) {
    const q = field === 'score'
      ? query(collection(anon, 'main'), orderBy('score', 'desc'), limit(25))
      : query(collection(anon, 'main'), orderBy(field, 'desc'), orderBy('score', 'desc'), limit(25));
    const snap = await assertSucceeds(getDocs(q));
    if (snap.size !== 1 || snap.docs[0].data().level !== 14) throw new Error(field + ': level did not come back');
  }
});

test('last seen: the owner bumps only lastSeen on main and power; score, season, rounds and updatedAt stay', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  for (const table of ['main', 'power']) {
    const d = { ...(table === 'power' ? powerDoc() : vectors[0].doc), season: 3, rounds: 12 };
    await seed(table, OWNER, d, 2 * HOUR);
    const before = await rowOf(table);
    await assertSucceeds(updateDoc(doc(db, table, OWNER), { lastSeen: serverTimestamp() }));
    const after = await rowOf(table);
    if (!after.lastSeen) throw new Error(table + ': no lastSeen written');
    for (const k of ['score', 'dust', 'worlds', 'season', 'rounds', 'name', 'platform']) {
      if (after[k] !== before[k]) throw new Error(table + ': ' + k + ' changed');
    }
    if (after.updatedAt.toMillis() !== before.updatedAt.toMillis()) throw new Error(table + ': updatedAt changed');
  }
});

test('last seen: a second bump inside the hour, or an older one, is refused; a later one works', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  await seed('main', OWNER, { ...vectors[0].doc, lastSeen: Timestamp.fromMillis(Date.now() - 30 * 60 * 1000) }, 5 * HOUR);
  await assertFails(updateDoc(doc(db, 'main', OWNER), { lastSeen: serverTimestamp() }));
  await seed('main', OWNER, { ...vectors[0].doc, lastSeen: Timestamp.fromMillis(Date.now() - 2 * HOUR * 1000) }, 5 * HOUR);
  await assertSucceeds(updateDoc(doc(db, 'main', OWNER), { lastSeen: serverTimestamp() }));
});

test('last seen: a client-chosen time is refused (past, future, wrong type)', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  await seed('main', OWNER, vectors[0].doc, 5 * HOUR);
  for (const lastSeen of [Timestamp.fromMillis(Date.now() - 1000), Timestamp.fromMillis(Date.now() + 86400000), 12345, 'now', null]) {
    await assertFails(updateDoc(doc(db, 'main', OWNER), { lastSeen }));
  }
});

test('last seen: the bump can not carry any other field, and no other path touches the row', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  await seed('main', OWNER, { ...vectors[0].doc, season: 3, rounds: 5 }, 5 * HOUR);
  for (const extra of [{ score: 1 }, { score: 99999 }, { season: 4 }, { rounds: 6 }, { name: 'X' }, { bonus: 1 }]) {
    await assertFails(updateDoc(doc(db, 'main', OWNER), { lastSeen: serverTimestamp(), ...extra }));
  }
  await assertFails(updateDoc(doc(db, 'main', OWNER), { score: 5 }));
  await assertFails(updateDoc(doc(db, 'main', OWNER), { rounds: 6 }));
});

test('last seen: only the signed-in owner, never on a missing row, never on the frozen archive', async () => {
  await seed('main', OWNER, vectors[0].doc, 5 * HOUR);
  await seed('s2_main', OWNER, { ...vectors[0].doc, season: 2 }, 5 * HOUR);
  await assertFails(updateDoc(doc(asUser('uid-other', 'playgames.google.com'), 'main', OWNER), { lastSeen: serverTimestamp() }));
  await assertFails(updateDoc(doc(env.unauthenticatedContext().firestore(), 'main', OWNER), { lastSeen: serverTimestamp() }));
  await assertFails(updateDoc(doc(asUser('uid-new', 'playgames.google.com'), 'main', 'uid-new'), { lastSeen: serverTimestamp() }));
  await assertFails(updateDoc(doc(asUser(OWNER, 'playgames.google.com'), 's2_main', OWNER), { lastSeen: serverTimestamp() }));
});

test('last seen: a full write may carry lastSeen as the server time only; an older build without it still works', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  await assertFails(setDoc(doc(db, 'main', OWNER), { ...vectors[0].doc, lastSeen: Timestamp.fromMillis(Date.now() - 5000), updatedAt: serverTimestamp() }));
  await assertSucceeds(setDoc(doc(db, 'main', OWNER), { ...vectors[0].doc, lastSeen: serverTimestamp(), updatedAt: serverTimestamp() }));
  const row = await rowOf('main');
  if (row.lastSeen.toMillis() !== row.updatedAt.toMillis()) throw new Error('lastSeen is not the write time');
  await seed('power', OWNER, { ...powerDoc(), lastSeen: Timestamp.fromMillis(Date.now() - 3 * HOUR * 1000) }, 100);
  await assertSucceeds(setDoc(doc(db, 'power', OWNER), { ...powerDoc(), score: powerDoc().score + 1, updatedAt: serverTimestamp() }));   // an old build: no lastSeen
});

test('a client-chosen timestamp is refused', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  await assertFails(setDoc(doc(db, 'main', OWNER), { ...vectors[0].doc, updatedAt: Timestamp.fromMillis(Date.now() - 100000) }));
});

test('boards are publicly readable and writes need sign-in', async () => {
  await seed('main', OWNER, vectors[0].doc, 100);
  await seed('power', OWNER, vectors[1].doc, 100);
  const anon = env.unauthenticatedContext().firestore();
  await assertSucceeds(getDoc(doc(anon, 'main', OWNER)));
  await assertSucceeds(getDoc(doc(anon, 'power', OWNER)));
  await assertSucceeds(getDoc(doc(env.authenticatedContext('uid-other').firestore(), 'main', OWNER)));
  await assertFails(setDoc(doc(anon, 'main', OWNER), { ...vectors[0].doc, updatedAt: serverTimestamp() }));
  await assertFails(deleteDoc(doc(anon, 'main', OWNER)));
});

test('a list needs a limit of 25 or less, signed in or not', async () => {
  await seed('main', OWNER, vectors[0].doc, 100);
  await seed('power', OWNER, vectors[1].doc, 100);
  for (const db of [env.unauthenticatedContext().firestore(), env.authenticatedContext('uid-other').firestore()]) {
    for (const table of ['main', 'power']) {
      const top = (n) => query(collection(db, table), orderBy('score', 'desc'), limit(n));
      await assertSucceeds(getDocs(top(10)));
      await assertSucceeds(getDocs(top(25)));
      await assertFails(getDocs(top(26)));
      await assertFails(getDocs(query(collection(db, table), orderBy('score', 'desc'))));
    }
  }
});

test('the owner deletes their doc, others cannot', async () => {
  await seed('main', OWNER, vectors[0].doc, 100);
  await assertFails(deleteDoc(doc(env.authenticatedContext('uid-other').firestore(), 'main', OWNER)));
  await assertSucceeds(deleteDoc(doc(env.authenticatedContext(OWNER).firestore(), 'main', OWNER)));
});

test('other collections are closed', async () => {
  const db = asUser(OWNER, 'playgames.google.com');
  await assertFails(setDoc(doc(db, 'scores', OWNER), { a: 1 }));
  await assertFails(getDoc(doc(db, 'scores', OWNER)));
});

test('every tab orders the same documents: score, dust and worlds are top-level, ties fall back to the score', async () => {
  await seed('main', 'a', { ...vectors[0].doc, worlds: 0 }, 100);
  await seed('main', 'b', { ...vectors[0].doc, score: 50, dust: 0, worlds: 0 }, 100);
  const anon = env.unauthenticatedContext().firestore();
  for (const field of ['score', 'dust', 'worlds']) {
    const q = field === 'score'
      ? query(collection(anon, 'main'), orderBy('score', 'desc'), limit(10))
      : query(collection(anon, 'main'), orderBy(field, 'desc'), orderBy('score', 'desc'), limit(10));
    const snap = await assertSucceeds(getDocs(q));
    if (snap.size !== 2) throw new Error(`${field} tab lists ${snap.size} players, expected both`);
  }
});

test('an old-shape document is readable by anyone', async () => {
  const old = vectors.find((v) => v.name.startsWith('create denied: a new doc in the old per-column shape')).doc;
  await seed('main', OWNER, old, 100);
  await assertSucceeds(getDoc(doc(env.unauthenticatedContext().firestore(), 'main', OWNER)));
});

// The forced-update config (docs/force-update.md): config/app is public to read, closed to every client write.
const APP_CONFIG = {
  minBuild: { ios: 10037, android: 10037 },
  latestBuild: { ios: 10037, android: 10037 },
  iosUrl: 'https://apps.apple.com/app/id6837574460',
  androidUrl: 'https://play.google.com/store/apps/details?id=me.hapticgate.pause',
};

test('config/app: anyone can read it, signed in or not', async () => {
  await env.withSecurityRulesDisabled(async (ctx) => { await setDoc(doc(ctx.firestore(), 'config', 'app'), APP_CONFIG); });
  await assertSucceeds(getDoc(doc(env.unauthenticatedContext().firestore(), 'config', 'app')));
  await assertSucceeds(getDoc(doc(asUser(OWNER, 'playgames.google.com'), 'config', 'app')));
  await assertSucceeds(getDoc(doc(asUser(OWNER, 'gc.apple.com'), 'config', 'app')));
});

test('config/app: a missing document reads as missing (the client then plays normally)', async () => {
  const snap = await assertSucceeds(getDoc(doc(env.unauthenticatedContext().firestore(), 'config', 'app')));
  if (snap.exists()) throw new Error('config/app should not exist in a fresh emulator');
});

test('config/app: no client can create, change or delete it', async () => {
  await env.withSecurityRulesDisabled(async (ctx) => { await setDoc(doc(ctx.firestore(), 'config', 'app'), APP_CONFIG); });
  for (const db of [env.unauthenticatedContext().firestore(), asUser(OWNER, 'playgames.google.com'), asUser(OWNER, 'gc.apple.com')]) {
    await assertFails(setDoc(doc(db, 'config', 'app'), { minBuild: { ios: 1, android: 1 } }));
    await assertFails(setDoc(doc(db, 'config', 'app'), { latestBuild: { android: 99999 } }, { merge: true }));
    await assertFails(deleteDoc(doc(db, 'config', 'app')));
  }
  await env.clearFirestore();
  await assertFails(setDoc(doc(env.unauthenticatedContext().firestore(), 'config', 'app'), APP_CONFIG));
  await assertFails(setDoc(doc(asUser(OWNER, 'playgames.google.com'), 'config', 'app'), APP_CONFIG));
});

test('config: the collection cannot be listed and no other config document is readable', async () => {
  await env.withSecurityRulesDisabled(async (ctx) => {
    await setDoc(doc(ctx.firestore(), 'config', 'app'), APP_CONFIG);
    await setDoc(doc(ctx.firestore(), 'config', 'secret'), { a: 1 });
  });
  const anon = env.unauthenticatedContext().firestore();
  await assertFails(getDocs(query(collection(anon, 'config'), limit(1))));
  await assertFails(getDoc(doc(anon, 'config', 'secret')));
  await assertFails(setDoc(doc(anon, 'config', 'secret'), { a: 2 }));
});
