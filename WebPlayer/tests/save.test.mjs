// حفظ المتصفح: لا يُمسح تقدم بصمت. التشغيل: node --test WebPlayer/tests/
import { test, mock } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

// save.js وحدة متصفح بلا package.json: تُحمَّل كنص
const source = readFileSync(new URL('../wwwroot/save.js', import.meta.url), 'utf8');
const { openSaves } = await import('data:text/javascript;base64,' + Buffer.from(source).toString('base64'));

const journey = (run, seq, at = seq) => `${run}|${seq}|${at}`;
const inspect = text => {
  const [run, seq, at] = text.split('|');
  return at === undefined ? { state: 'unreadable' } : { state: 'ok', run, seq: +seq, at: +at };
};
console.warn = () => {}; // الفشل المتعمد في الاختبارات
const settle = async () => { for (let i = 0; i < 20; i++) await Promise.resolve(); };

// متصفح واحد: تخزين مشترك بين نوافذه. account = وثيقة الحساب المشتركة بين الأجهزة.
function browser({ blocked = false } = {}) {
  const data = new Map();
  return blocked ? null : {
    getItem: key => data.get(key) ?? null,
    setItem: (key, value) => void data.set(key, String(value)),
    removeItem: key => void data.delete(key),
  };
}
const account = (text = null) => ({
  text, sets: 0, loseReply: false, fail: false, hold: null,
  async get() {
    await this.hold;
    const now = this.text;
    return { exists: now !== null, data: () => ({ text: now }), metadata: { fromCache: false } };
  },
  async set({ text }) {
    if (this.fail) throw new Error('offline');
    this.text = text;
    this.sets++;
    if (this.loseReply) { this.loseReply = false; throw new Error('reply lost'); }
  },
});

async function open(storage, doc, onChange = () => {}) {
  Object.defineProperty(globalThis, 'localStorage', {
    configurable: true, get() { if (!storage) throw new Error('blocked'); return storage; },
  });
  globalThis.window = { claude: doc && { use: async name => name === 'user' ? { id: async () => 'me' } : { doc: () => doc } } };
  const saves = openSaves(onChange);
  saves.ready(inspect);
  await settle();
  // كل نافذة ترى تخزين متصفحها حتى بعد فتح غيرها
  return new Proxy(saves, { get(target, key) {
    Object.defineProperty(globalThis, 'localStorage', { configurable: true, get() { if (!storage) throw new Error('blocked'); return storage; } });
    const value = target[key];
    return typeof value === 'function' ? value.bind(target) : value;
  } });
}
const texts = saves => saves.journeys().list.map(j => j.text);
const clock = t => { mock.timers.enable({ apis: ['setTimeout', 'Date'], now: 1e6 }); t.after(() => mock.timers.reset()); };
const later = async ms => { mock.timers.tick(ms); await settle(); };

test('a journey is offered again after reopening', async t => {
  clock(t);
  const disk = browser(), doc = account();
  const a = await open(disk, doc);
  assert.deepEqual(a.journeys(), { list: [], exists: false });
  a.begin(null);
  assert.equal(a.write(journey('r', 1)), true);
  await settle();
  assert.equal(doc.text, journey('r', 1));
  assert.match(a.describe(), /في حسابك وعلى هذا الجهاز/);
  assert.deepEqual(texts(await open(disk, doc)), [journey('r', 1)]);
  assert.deepEqual(texts(await open(browser(), doc)), [journey('r', 1)], 'وعلى جهاز آخر');
});

for (const signedIn of [true, false])
  test(`an older tab never erases a newer tab (account: ${signedIn})`, async t => {
    clock(t);
    const disk = browser(), doc = signedIn ? account() : null;
    const first = await open(disk, doc);
    first.begin(null);
    first.write(journey('r', 3));
    await later(9000);

    const b = await open(disk, doc);
    b.begin(texts(b)[0]);
    b.write(journey('r', 50));
    await later(9000);

    first.write(journey('r', 4));
    first.flush();
    await later(9000);
    assert.match(first.describe(), /نافذة أخرى/);
    if (doc) assert.equal(doc.text, journey('r', 50));
    assert.deepEqual(texts(await open(disk, doc)), [journey('r', 50)]);
  });

test('a menu left open continues what another tab saved meanwhile', async t => {
  clock(t);
  const disk = browser();
  const a = await open(disk), b = await open(disk);
  b.begin(null);
  b.write(journey('r', 9));
  assert.deepEqual(texts(a), [journey('r', 9)]);
});

test('an account journey that arrives behind the confirm box is not erased', async t => {
  clock(t);
  const disk = browser();
  const old = await open(disk);
  old.begin(null);
  old.write(journey('old', 2));

  let answer;
  const doc = account(journey('phone', 80));
  doc.hold = new Promise(done => { answer = done; });
  const saves = await open(disk, doc);
  await later(10001);
  assert.deepEqual(texts(saves), [journey('old', 2)]); // ما رآه اللاعب
  answer();
  await settle();
  saves.begin(null);
  saves.write(journey('new', 1));
  await later(9000);
  assert.equal(doc.text, journey('phone', 80));
});

test('blocked storage and an unseen account journey: says nothing is saved', async t => {
  clock(t);
  let answer;
  const doc = account(journey('phone', 80));
  doc.hold = new Promise(done => { answer = done; });
  const saves = await open(browser({ blocked: true }), doc);
  await later(10001);
  saves.begin(null);
  assert.equal(saves.write(journey('new', 1)), true, 'قد يجيب الحساب بعد');
  answer();
  await settle();
  assert.equal(saves.write(journey('new', 2)), false);
  assert.equal(doc.text, journey('phone', 80));
  assert.doesNotMatch(saves.describe(), /على هذا الجهاز/);
  assert.match(saves.describe(), /تضيع/);
});

test('a write that lands but loses its reply is recognised as ours', async t => {
  clock(t);
  const disk = browser(), doc = account();
  const a = await open(disk, doc);
  a.begin(null);
  doc.loseReply = true;
  a.write(journey('r', 1));
  await settle();
  a.write(journey('r', 2));
  assert.deepEqual(texts(await open(disk, doc)), [journey('r', 2)], 'لا اختيار كاذب عند الفتح');
  await later(21000);
  assert.equal(doc.text, journey('r', 2), 'والحفظ في الحساب يستمر');
});

test('two devices that split are both offered, newest first, and one is kept', async t => {
  clock(t);
  const home = browser(), doc = account();
  const a = await open(home, doc);
  a.begin(null);
  a.write(journey('r', 1));
  await later(9000);
  doc.fail = true;
  a.write(journey('r', 2, 100));
  await later(9000);
  doc.fail = false;
  doc.text = journey('r', 7, 200); // جهاز آخر أكمل من نسخة الحساب
  await later(30000);
  assert.equal(doc.text, journey('r', 7, 200));

  const again = await open(home, doc);
  assert.deepEqual(texts(again), [journey('r', 7, 200), journey('r', 2, 100)]);
  again.begin(journey('r', 2, 100));
  again.write(journey('r', 3, 300));
  await later(9000);
  assert.equal(doc.text, journey('r', 3, 300));
  assert.deepEqual(texts(await open(home, doc)), [journey('r', 3, 300)]);
});

test('an account save this page cannot read is never replaced', async t => {
  clock(t);
  const disk = browser(), old = await open(disk);
  old.begin(null);
  old.write(journey('r', 1));
  const doc = account('from a newer version');
  const saves = await open(disk, doc);
  assert.deepEqual(texts(saves), [journey('r', 1)]);
  saves.begin(null);
  saves.write(journey('n', 1));
  await later(9000);
  assert.equal(doc.text, 'from a newer version');
});
