// حفظ الرحلة: نسخة على هذا الجهاز فوراً، ونسخة خاصة في حساب اللاعب حين تتاح.
// القاعدة: لا كتابة في الحساب قبل أن يجيب، ولا فوق رحلة لم يرها اللاعب ويقرر بشأنها،
// حتى لو كتبها جهاز آخر بينما هذه الصفحة مفتوحة.
const KEY = 'withered-meadow-save', SYNCED = KEY + '-synced'; // آخر نص اتفق عليه الجهاز والحساب
const ANSWER_WITHIN = 10000, CLOUD_EVERY = 8000, RETRY_AFTER = 20000;

export function openSaves(onChange) {
  const cloud = { status: window.claude?.use ? 'waiting' : 'none', text: null, doc: null };
  let inspect = null, local = null, synced = null, localWorks = false;
  let begun = false, seen = false, latest = null, stored = null, writing = false, failed = false, timer = 0, lastWrite = 0;

  try {
    local = localStorage.getItem(KEY);
    synced = localStorage.getItem(SYNCED);
    localStorage.setItem(KEY + '-test', '1');
    localStorage.removeItem(KEY + '-test');
    localWorks = true;
  } catch { /* إطار العرض يمنع التخزين: يبقى الحساب */ }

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

  const mayReplace = () => cloud.status === 'ready' && (!cloud.text || seen || cloud.text === synced);

  // يعيد false إن سبقنا جهاز آخر، ويرمي إن لم يأتِ جواب حقيقي.
  async function replaceAccountCopy(text) {
    const snap = await cloud.doc.get();
    if (snap.metadata?.fromCache) throw new Error('offline');
    const there = snap.exists ? snap.data().text ?? null : null;
    if (there !== cloud.text) { cloud.text = there; seen = false; }
    if (!mayReplace()) return false;
    await cloud.doc.set({ text });
    cloud.text = stored = synced = text;
    failed = false;
    if (localWorks) try { localStorage.setItem(SYNCED, text); } catch { localWorks = false; }
    return true;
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
      const texts = [local, cloud.status === 'ready' ? cloud.text : null].filter(Boolean);
      let list = texts.map(text => ({ text, ...inspect(text) })).filter(j => j.state === 'ok');
      if (list.length === 2) {
        const [here, there] = list;
        if (here.text === there.text || there.text === synced) list = [here]; // الجهاز تتمة للحساب
        else if (here.text === synced) list = [there];                       // والعكس
        else if (there.at > here.at) list = [there, here];                   // تفرّقتا: اللاعب يختار
      }
      return { list, exists: texts.length > 0 };
    },

    // text = الرحلة المختارة، null = جديدة أكد اللاعب بدأها.
    begin(text) {
      begun = true;
      const blind = text && cloud.text && inspect(cloud.text).state !== 'ok'; // نص لا نفهمه: لا يُمس
      seen = cloud.status === 'ready' && !blind;
    },

    // من اللعبة. false = لا مكان للحفظ إطلاقاً.
    write(text) {
      latest = text;
      if (localWorks) try { localStorage.setItem(KEY, text); local = text; } catch { localWorks = false; }
      pump();
      return localWorks || ['waiting', 'slow', 'ready'].includes(cloud.status);
    },
    flush() { pump(true); },

    describe() {
      if (!begun || !latest) return '';
      if (latest === stored) return localWorks ? 'رحلتك محفوظة في حسابك وعلى هذا الجهاز.' : 'رحلتك محفوظة في حسابك.';
      if (cloud.status === 'ready' && !mayReplace())
        return 'في حسابك رحلة أخرى لم تُمس، وهذه محفوظة على هذا الجهاز فقط. أعد فتح الصفحة لتختار بينهما.';
      if (cloud.status === 'ready')
        return !failed ? 'يجري الحفظ في حسابك…' : localWorks ? 'رحلتك محفوظة على هذا الجهاز. تعذّر حفظها في حسابك الآن، وستُعاد المحاولة.'
          : 'تعذّر حفظ رحلتك في حسابك الآن. ستُعاد المحاولة، فلا تغلق الصفحة.';
      return localWorks ? 'رحلتك محفوظة على هذا الجهاز.' : 'الحفظ غير متاح هنا: تضيع الرحلة عند إغلاق الصفحة.';
    },
  };
}
