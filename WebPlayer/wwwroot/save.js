// حفظ الرحلة: نسخة على هذا الجهاز فوراً، ونسخة خاصة في حساب اللاعب حين تتاح.
// القاعدة: لا كتابة فوق تقدم لم يره اللاعب ويقرر بشأنه، سواء كتبه جهاز آخر أو نافذة أخرى.
const KEY = 'withered-meadow-save';
const ANSWER_WITHIN = 10000, CLOUD_EVERY = 8000, RETRY_AFTER = 20000;

export function openSaves(onChange) {
  const cloud = { status: window.claude?.use ? 'waiting' : 'none', text: null, doc: null };
  let inspect = null, begun = false;
  // سجل الجهاز: text الرحلة، synced آخر نص منها وصل الحساب، trying نص أُرسل ولم يُؤكَّد وصوله.
  // النسب مكتوب مع النص في مفتاح واحد، فلا تخلط نافذة نسب نافذة أخرى.
  let raw = null, mine = {}, disk = 'blocked'; // blocked | ours | taken (كتبت نافذة أخرى بعدنا)
  let latest = null, onDisk = false, stored = null, shown = null, seen = false;
  let writing = false, failed = false, timer = 0, lastWrite = 0;

  function readDisk() {
    try {
      raw = localStorage.getItem(KEY);
      disk = 'ours';
    } catch { disk = 'blocked'; return; } // إطار العرض يمنع التخزين: يبقى الحساب
    try { mine = Object(JSON.parse(raw)); } catch { mine = { text: raw }; }
  }
  readDisk();
  globalThis.addEventListener?.('storage', () => { if (!begun && inspect) onChange(); });

  function writeDisk() {
    if (disk !== 'ours') return false;
    try {
      if (localStorage.getItem(KEY) !== raw) { disk = 'taken'; return false; }
      const next = JSON.stringify(mine);
      localStorage.setItem(KEY, next);
      raw = next;
      return true;
    } catch { disk = 'blocked'; return false; }
  }

  const settle = status => { cloud.status = status; if (inspect) onChange(); pump(); };
  if (cloud.status === 'waiting') {
    setTimeout(() => { if (cloud.status === 'waiting') settle('slow'); }, ANSWER_WITHIN);
    connect().catch(error => { console.warn('save: account copy unavailable', error); settle('failed'); });
  }

  async function connect() {
    const [db, user] = await Promise.all([window.claude.use('db'), window.claude.use('user')]);
    const id = await user?.id();
    if (!db || !id) return settle('none');
    const doc = db.doc(`data/users/${id}/save`);
    // جواب من الذاكرة المؤقتة ليس جواباً: قد يخفي حفظاً أحدث من جهاز آخر
    for (let tries = 0; ; tries++) {
      const snap = await doc.get();
      if (!snap.metadata?.fromCache) {
        cloud.doc = doc;
        cloud.text = snap.exists ? snap.data().text ?? null : null;
        return settle('ready');
      }
      if (tries === 4) return settle('failed');
      await new Promise(next => setTimeout(next, 1500));
    }
  }

  const ancestor = text => !!text && (text === mine.synced || text === mine.trying);
  const mayReplace = () => cloud.status === 'ready' && (!cloud.text || seen || ancestor(cloud.text));

  // لا يكتب إن سبقنا جهاز آخر، ويرمي إن لم يأتِ جواب حقيقي.
  async function replaceAccountCopy(text) {
    const snap = await cloud.doc.get();
    if (snap.metadata?.fromCache) throw new Error('offline');
    const there = snap.exists ? snap.data().text ?? null : null;
    if (there !== cloud.text) { cloud.text = there; seen = false; }
    if (!mayReplace()) return;
    if (ancestor(there)) mine.synced = there;
    mine.trying = text; // قبل الإرسال: قد يصل النص ويضيع الرد
    writeDisk();
    await cloud.doc.set({ text });
    cloud.text = stored = mine.synced = text;
    mine.trying = null;
    failed = false;
    writeDisk();
  }

  function pump(now = false) {
    if (!latest || latest === stored || writing || !mayReplace()) return;
    const wait = now ? 0 : lastWrite + CLOUD_EVERY - Date.now();
    clearTimeout(timer);
    if (wait > 0) { timer = setTimeout(pump, wait); return; }
    writing = true;
    lastWrite = Date.now();
    replaceAccountCopy(latest).then(() => {
      writing = false;
      onChange();
      pump();
    }, error => {
      console.warn('save: account write failed', error);
      writing = false;
      failed = true;
      onChange();
      timer = setTimeout(pump, RETRY_AFTER);
    });
  }

  return {
    ready(inspector) { inspect = inspector; },
    get waiting() { return cloud.status === 'waiting'; },

    // الرحلات المتاحة، الأنسب أولاً؛ و exists = هناك نص محفوظ ولو تعذّرت قراءته.
    journeys() {
      if (!begun) readDisk(); // قد تكون نافذة أخرى تقدمت والقائمة مفتوحة
      const account = cloud.status === 'ready' ? cloud.text : null;
      const texts = [mine.text, account].filter(Boolean);
      let list = texts.map(text => ({ text, ...inspect(text) })).filter(j => j.state === 'ok');
      // ما في الحساب ولا نفهمه لا يُعدّ معروضاً إلا حين تقول القائمة إنه تعذّرت قراءته
      shown = !account || !list.length || list.some(j => j.text === account) ? account : null;
      if (list.length === 2) {
        const [here, there] = list;
        if (here.text === there.text || ancestor(there.text)) list = [here]; // الجهاز تتمة للحساب
        else if (here.text === mine.synced) list = [there];                 // والعكس
        else if (there.at > here.at) list = [there, here];                  // تفرّقتا: اللاعب يختار
      }
      return { list, exists: texts.length > 0 };
    },

    // text = الرحلة المختارة، null = جديدة أكد اللاعب بدأها.
    begin(text) {
      begun = true;
      seen = cloud.status === 'ready' && !!cloud.text && cloud.text === shown;
      if (text !== mine.text) mine = { synced: text };
    },

    // من اللعبة. false = لا مكان للحفظ إطلاقاً.
    write(text) {
      latest = mine.text = text;
      onDisk = writeDisk();
      pump();
      return onDisk || cloud.status === 'waiting' || cloud.status === 'slow' || mayReplace();
    },
    flush() { pump(true); },

    describe() {
      if (!begun || !latest) return '';
      if (latest === stored) return onDisk ? 'رحلتك محفوظة في حسابك وعلى هذا الجهاز.' : 'رحلتك محفوظة في حسابك.';
      if (disk === 'taken')
        return 'اللعبة مفتوحة في نافذة أخرى حفظت بعد هذه، فتوقف الحفظ هنا حتى لا يُمسح تقدمها. أعد فتح الصفحة لتكمل من الأحدث.';
      if (cloud.status === 'ready' && !mayReplace())
        return onDisk ? 'في حسابك رحلة أخرى لم تُمس، وهذه محفوظة على هذا الجهاز فقط. أعد فتح الصفحة لتختار بينهما.'
          : 'في حسابك رحلة أخرى لم تُمس، ولا مكان لحفظ هذه: تضيع عند إغلاق الصفحة.';
      if (cloud.status === 'ready')
        return !failed ? 'يجري الحفظ في حسابك…' : onDisk ? 'رحلتك محفوظة على هذا الجهاز. تعذّر حفظها في حسابك الآن، وستُعاد المحاولة.'
          : 'تعذّر حفظ رحلتك في حسابك الآن. ستُعاد المحاولة، فلا تغلق الصفحة.';
      if (onDisk) return 'رحلتك محفوظة على هذا الجهاز.';
      return cloud.status === 'none' || cloud.status === 'failed' ? 'الحفظ غير متاح هنا: تضيع الرحلة عند إغلاق الصفحة.'
        : 'لم يجب حسابك بعد، ورحلتك لم تُحفظ. لا تغلق الصفحة.';
    },
  };
}
