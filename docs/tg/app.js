/* Touch Grass, networks edition: the page around the Unity game.
   Loads Unity full screen, keeps lesson progress (localStorage), runs the switch console, lessons, quizzes,
   mini-games and the session limit. Unity <-> page: WebBridge.cs, TikshuvBridge.jslib. */
(function () {
  const $ = s => document.querySelector(s);
  const esc = s => String(s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const KEY = 'tg.net.v1';
  const S = Object.assign({ lessons: 0, stars: {}, ios: { host: 'Hill', svi: { ip: '', up: false }, secret: '' }, seenConsole: false }, (() => { try { return JSON.parse(localStorage.getItem(KEY) || '{}') || {}; } catch (e) { return {}; } })());
  const save = () => { try { localStorage.setItem(KEY, JSON.stringify(S)); } catch (e) { /* storage blocked: play on without saving */ } };
  const LESSONS = window.TG_LESSONS, TASKS = window.TG_TASKS, GAMES = window.TG_GAMES;
  const PRIZE = [25, 50, 100];
  const SESSION_MS = 12 * 60 * 1000, WARN_MS = 10 * 60 * 1000;

  // touch screen without a mouse (phones, tablets); ?touch=1 forces it for tests
  const TOUCH = /[?&]touch=1/.test(location.search) || (matchMedia('(pointer: coarse)').matches && !matchMedia('(any-pointer: fine)').matches);
  if (S.q == null) S.q = TOUCH ? 0 : 2;          // graphics quality: 0 low, 1 medium, 2 high
  if (!S.view) S.view = 'full';                  // 'full' or 'window'
  let playing = false;
  let unity = null, overlay = false, started = false, playMs = 0, warned = false, consoleCb = null;
  const send = (m, a) => { try { unity && unity.SendMessage('WebBridge', m, String(a == null ? '' : a)); } catch (e) { console.warn(e); } };
  const lessonDone = i => (S.lessons & (1 << i)) !== 0;

  // ---------------------------------------------------------------- toast
  let toastT = 0;
  function toast(msg, ms) { const t = $('#toast'); t.textContent = msg; t.classList.add('on'); clearTimeout(toastT); toastT = setTimeout(() => t.classList.remove('on'), ms || 3200); }

  // ---------------------------------------------------------------- overlay
  function openOv(html) {
    if (!overlay) { overlay = true; send('SetOverlay', 1); if (document.pointerLockElement) document.exitPointerLock(); }
    const box = $('#ov-box'); box.innerHTML = html; $('#ov').classList.remove('hidden'); box.scrollTop = 0; touchUI(); return box;
  }
  function closeOv() {
    $('#ov').classList.add('hidden'); $('#ov-box').innerHTML = '';
    if (overlay) { overlay = false; send('SetOverlay', 0); }
    touchUI();
    setTimeout(() => $('#unity-canvas').focus(), 30);
  }
  const closeBtn = '<button class="ov-close" data-close title="סגירה">✕</button>';
  function wireClose(box, fn) { box.querySelectorAll('[data-close]').forEach(b => b.onclick = fn || closeOv); }

  // ---------------------------------------------------------------- lesson menu
  function lessonMenu() {
    const items = LESSONS.map(L => {
      const st = S.stars['l' + L.n] || [0, 0, 0]; const done = lessonDone(L.id);
      return `<div class="lesson-item ${done ? 'done' : ''}"><div><b>שיעור ${L.n}: ${esc(L.title)}</b>
        <div class="st">פותח: ${esc(L.opens)} · ${done ? '✓ עבר' : 'עוד לא'} · מיני-משחק <span class="stars">${st.map(x => x ? '★' : '☆').join('')}</span></div></div>
        <div class="row"><button class="btn ${done ? '' : 'pri'}" data-l="${L.id}">${done ? 'שוב' : 'התחלה'}</button>
        ${done ? `<button class="btn ghost" data-g="${L.id}">🎮 מיני-משחק</button>` : ''}</div></div>`;
    }).join('');
    const box = openOv(`${closeBtn}<span class="tag">יחידה 7 · ציוד סיסקו ו-IOS</span><h2>שיעורים</h2>
      <p>כל שיעור פותח כלים חדשים במתג. אחרי השיעור: מיני-משחק עם שלוש רמות ופרסים.</p><div class="lesson-list">${items}</div>
      <div class="row" style="margin-top:14px"><button class="btn ghost" id="cr">🙏 קרדיטים ותודה</button></div>`);
    box.querySelector('#cr').onclick = credits;
    wireClose(box);
    box.querySelectorAll('[data-l]').forEach(b => b.onclick = () => openLesson(+b.dataset.l));
    box.querySelectorAll('[data-g]').forEach(b => b.onclick = () => gameMenu(+b.dataset.g));
  }

  // ---------------------------------------------------------------- lesson player
  function openLesson(id) {
    const L = LESSONS[id]; let i = 0;
    const draw = () => {
      const c = L.cards[i]; const pct = Math.round(100 * i / L.cards.length);
      let body = '';
      if (c.t === 'text') body = `<h3>${esc(c.title)}</h3>${c.lines.map(x => `<p>${esc(x)}</p>`).join('')}${c.code ? `<div class="code">${esc(c.code)}</div>` : ''}${(c.after || []).map(x => `<p>${esc(x)}</p>`).join('')}`;
      else body = `<h3>בדיקת הבנה</h3><p>${esc(c.q)}</p><div class="opts">${c.o.map((o, k) => `<button class="opt" data-k="${k}">${esc(o)}</button>`).join('')}</div><div id="ex"></div>`;
      const box = openOv(`${closeBtn}<span class="tag">שיעור ${L.n} · ${i + 1}/${L.cards.length}</span><h2>${esc(L.title)}</h2>
        <div class="progress"><i style="width:${pct}%"></i></div>${body}
        <div class="row" style="margin-top:16px"><button class="btn pri" id="nx" ${c.t === 'check' ? 'disabled' : ''}>${i === L.cards.length - 1 ? 'לבוחן' : 'הבא'}</button>
        ${i > 0 ? '<button class="btn ghost" id="bk">הקודם</button>' : ''}</div>`);
      wireClose(box);
      if (c.t === 'check') box.querySelectorAll('.opt').forEach(b => b.onclick = () => {
        const k = +b.dataset.k; box.querySelectorAll('.opt').forEach(x => x.disabled = true);
        b.classList.add(k === c.c ? 'good' : 'bad'); box.querySelectorAll('.opt')[c.c].classList.add('good');
        box.querySelector('#ex').innerHTML = `<div class="explain">${k === c.c ? '✓ נכון! ' : '✗ לא בדיוק. '}${esc(c.e)}</div>`;
        box.querySelector('#nx').disabled = false;
      });
      box.querySelector('#nx').onclick = () => { if (i < L.cards.length - 1) { i++; draw(); } else quiz(id); };
      const bk = box.querySelector('#bk'); if (bk) bk.onclick = () => { i--; draw(); };
    };
    draw();
  }

  function quiz(id) {
    const L = LESSONS[id]; const need = L.quiz.length - 1; let i = 0, score = 0;
    const draw = () => {
      const q = L.quiz[i];
      const box = openOv(`${closeBtn}<span class="tag">בוחן · שיעור ${L.n} · שאלה ${i + 1}/${L.quiz.length}</span><h2>${esc(L.title)}</h2>
        <div class="progress"><i style="width:${Math.round(100 * i / L.quiz.length)}%"></i></div><p>${esc(q.q)}</p>
        <div class="opts">${q.o.map((o, k) => `<button class="opt" data-k="${k}">${esc(o)}</button>`).join('')}</div><div id="ex"></div>
        <div class="row" style="margin-top:14px"><button class="btn pri" id="nx" disabled>${i === L.quiz.length - 1 ? 'סיום' : 'הבא'}</button><span class="small">כדי לעבור: ${need} מתוך ${L.quiz.length}</span></div>`);
      wireClose(box);
      box.querySelectorAll('.opt').forEach(b => b.onclick = () => {
        const k = +b.dataset.k; box.querySelectorAll('.opt').forEach(x => x.disabled = true);
        if (k === q.c) score++;
        b.classList.add(k === q.c ? 'good' : 'bad'); box.querySelectorAll('.opt')[q.c].classList.add('good');
        box.querySelector('#ex').innerHTML = `<div class="explain">${esc(q.e)}</div>`; box.querySelector('#nx').disabled = false;
      });
      box.querySelector('#nx').onclick = () => { if (i < L.quiz.length - 1) { i++; draw(); } else result(); };
    };
    const result = () => {
      const pass = score >= need;
      if (pass && !lessonDone(id)) { S.lessons |= 1 << id; save(); send('SetLessons', S.lessons); }
      const box = openOv(`${closeBtn}<h2>${pass ? '✓ עברתם!' : 'כמעט...'}</h2><p>ציון: <b>${score} / ${L.quiz.length}</b></p>
        <p>${pass ? `נפתח במתג: <b>${esc(L.opens)}</b>. עכשיו: מיני-משחק עם פרסים, או חזרה לגבעה.` : `צריך ${need} תשובות נכונות. אפשר לנסות שוב, בלי עונש.`}</p>
        <div class="row">${pass ? `<button class="btn pri" id="g">🎮 למיני-משחק</button><button class="btn" data-close>חזרה למשחק</button>`
          : `<button class="btn pri" id="r">בוחן שוב</button><button class="btn" id="rl">לחזור על השיעור</button>`}</div>`);
      wireClose(box);
      const g = box.querySelector('#g'); if (g) g.onclick = () => gameMenu(id);
      const r = box.querySelector('#r'); if (r) r.onclick = () => quiz(id);
      const rl = box.querySelector('#rl'); if (rl) rl.onclick = () => openLesson(id);
    };
    draw();
  }

  // ---------------------------------------------------------------- mini-games
  function gameMenu(id) {
    const L = LESSONS[id]; const G = GAMES[L.game]; const st = S.stars['l' + L.n] || [0, 0, 0];
    const names = ['קל', 'בינוני', 'קשה'];
    const pz = ['פרס: 25% ממחיר הכלי הבא', 'פרס: 50% ממחיר הכלי הבא', 'פרס: 100% ממחיר הכלי הבא + כוכב זהב'];
    const box = openOv(`${closeBtn}<span class="tag">מיני-משחק · שיעור ${L.n}</span><h2>${esc(G.name)}</h2><p>${esc(G.desc)}</p>
      <div class="levels">${[0, 1, 2].map(k => `<div class="lvl"><h4>${names[k]} ${st[k] ? '<span class="stars">★</span>' : ''}</h4>
        <div class="pz">${st[k] ? 'הפרס כבר התקבל. אפשר לשחק שוב.' : pz[k]}</div><button class="btn ${k === 0 ? 'pri' : ''}" data-k="${k}">שחקו</button></div>`).join('')}</div>
      <div class="small">אין חובה לשחק. כל רמה נותנת את הפרס שלה פעם אחת. אפשר לנסות שוב כמה שרוצים.</div>
      <div class="row" style="margin-top:10px"><button class="btn" data-close>חזרה למשחק</button></div>`);
    wireClose(box);
    box.querySelectorAll('[data-k]').forEach(b => b.onclick = () => playGame(id, +b.dataset.k));
  }
  function playGame(id, lv) {
    const L = LESSONS[id]; const G = GAMES[L.game];
    const box = openOv(`${closeBtn}<div id="gm"></div>`); wireClose(box, () => gameMenu(id));
    G.play(box.querySelector('#gm'), lv, (win, note) => {
      const key = 'l' + L.n; const st = S.stars[key] || [0, 0, 0]; let prize = '';
      if (win && !st[lv]) { st[lv] = 1; S.stars[key] = st; save(); send('Bonus', PRIZE[lv]); prize = `<p>🎁 הפרס נכנס לקופה: ${PRIZE[lv]}% ממחיר הכלי הבא.</p>`; }
      const b2 = openOv(`${closeBtn}<h2>${win ? '🏆 ניצחון!' : 'לא הפעם'}</h2>${note ? `<p>${esc(note)}</p>` : ''}${prize}
        <div class="row"><button class="btn pri" id="again">${win ? 'רמה אחרת' : 'עוד פעם'}</button><button class="btn" data-close>חזרה למשחק</button></div>`);
      wireClose(b2);
      b2.querySelector('#again').onclick = () => win ? gameMenu(id) : playGame(id, lv);
    });
  }

  // ---------------------------------------------------------------- switch console
  const MODE_OF = { user: 'user', priv: 'priv', config: 'config', if: 'if' };
  function openConsole(tier, done) {
    const T = TASKS[tier]; if (!T) return;
    const io = new window.TG_IOS({ host: S.ios.host, mode: MODE_OF[T.mode], svi: Object.assign({}, S.ios.svi), secret: S.ios.secret, ifname: T.mode === 'if' ? 'Vlan1' : '' });
    let errors = 0, ok = false;
    const box = openOv(`${closeBtn}<span class="tag">Console · כבל תכלת · 9600 baud</span><h2>${tier === 9 ? 'שמירה אחרונה' : 'קונסול המתג'}</h2>
      <div class="task">🎯 <b>משימה:</b> ${esc(T.goal)}<div class="hint hidden" id="hint">רמז: <span dir="ltr" class="mono">${esc(T.hint)}</span></div></div>
      <div class="term" id="tm"></div><div class="term-in"><span class="pr" id="pr"></span><input id="in" autocomplete="off" autocapitalize="off" autocorrect="off" spellcheck="false" dir="ltr" enterkeyhint="send"></div>
      <div class="row" style="margin-top:10px"><button class="btn ghost" id="hb">💡 רמז</button>${TOUCH
        ? '<button class="btn" id="k-tab" dir="ltr">Tab ⇥</button><button class="btn" id="k-q">? עזרה</button><button class="btn" id="k-up">↑ קודמת</button>'
        : '<span class="small">? = עזרה · Tab = השלמה · ↑ = פקודה קודמת</span>'}</div>`);
    const tm = box.querySelector('#tm'), inp = box.querySelector('#in'), pr = box.querySelector('#pr');
    const log = (t, c) => { const d = document.createElement('div'); if (c) d.className = c; d.textContent = t; tm.appendChild(d); tm.scrollTop = 1e9; };
    const finish = res => { if (consoleCb) { const cb = consoleCb; consoleCb = null; cb(res); } };
    wireClose(box, () => { closeOv(); finish(ok); });
    if (!S.seenConsole) { ['', S.ios.host + ' con0 is now available', '', 'Press RETURN to get started.', ''].forEach(x => log(x, 'sys')); S.seenConsole = true; save(); }
    else log('--- ' + io.prompt(), 'sys');
    pr.textContent = io.prompt();
    box.querySelector('#hb').onclick = () => box.querySelector('#hint').classList.remove('hidden');
    const hist = []; let hp = 0;
    consoleCb = done;
    setTimeout(() => inp.focus(), 60);
    const check = r => {
      const s = io.st;
      switch (T.need) {
        case 'enable': return r.act === 'enable';
        case 'save': return r.act === 'save';
        case 'conft': return r.act === 'conft';
        case 'hostname': return r.act === 'hostname';
        case 'secret': return r.act === 'secret';
        case 'svi': return r.act === 'svi' && r.vlan === '1';
        case 'ipaddr': if (r.act === 'ipaddr' && (r.ip !== '192.168.1.2' || r.mask !== '255.255.255.0')) { log('(המשימה: 192.168.1.2 עם 255.255.255.0)', 'sys'); return false; } return r.act === 'ipaddr' && s.ifname === 'Vlan1';
        case 'noshut': return r.act === 'noshut' && s.ifname === 'Vlan1';
      }
      return false;
    };
    const doTab = () => { inp.value = io.complete(inp.value); };
    const doHelp = v => { log(io.prompt() + v + '?'); io.help(v).forEach(x => log(x, 'sys')); };
    const doUp = () => { if (hist.length) { hp = Math.max(0, hp - 1); inp.value = hist[hp]; } };
    const tap = (id, fn) => { const b = box.querySelector(id); if (b) b.onclick = () => { if (!ok) fn(); inp.focus(); }; };
    tap('#k-tab', doTab); tap('#k-q', () => { doHelp(inp.value.replace(/\?$/, '')); inp.value = inp.value.replace(/\?$/, ''); }); tap('#k-up', doUp);
    inp.addEventListener('keydown', e => {
      e.stopPropagation();
      if (ok) { if (e.key === 'Enter') { closeOv(); finish(true); } return; }
      if (e.key === 'Tab') { e.preventDefault(); doTab(); return; }
      if (e.key === '?') { e.preventDefault(); doHelp(inp.value); return; }
      if (e.key === 'ArrowUp') { e.preventDefault(); doUp(); return; }
      if (e.key === 'ArrowDown') { e.preventDefault(); if (hist.length) { hp = Math.min(hist.length, hp + 1); inp.value = hist[hp] || ''; } return; }
      if (e.key !== 'Enter') return;
      if (/\?$/.test(inp.value)) { const v = inp.value.slice(0, -1); inp.value = v; doHelp(v); return; }
      const line = inp.value; inp.value = ''; if (line.trim()) { hist.push(line); hp = hist.length; }
      log(io.prompt() + line);
      const r = io.run(line); (r.out || []).forEach(x => log(x, r.cls));
      pr.textContent = io.prompt();
      S.ios = { host: io.st.host, svi: io.st.svi, secret: io.st.secret }; save();
      if (r.cls === 'err') { errors++; if (errors >= 2) box.querySelector('#hint').classList.remove('hidden'); }
      if (check(r)) {
        ok = true;
        log(tier === 9 ? '✓ ההגדרות נשמרו ב-NVRAM. עכשיו אפשר לכבות בשקט.' : '✓ הפקודה עברה! הכלי החדש שלכם. (Enter או ✕ לחזרה)', 'ok');
        const b = document.createElement('button'); b.className = 'btn pri'; b.textContent = tier === 9 ? 'לכיבוי המחשב' : 'קחו את הכלי'; b.style.marginTop = '10px';
        b.onclick = () => { closeOv(); finish(true); }; box.appendChild(b); inp.placeholder = 'Enter לחזרה';
      }
    });
  }


  // ---------------------------------------------------------------- credits
  const ORIGINAL_CREATOR = 'Stefan';
  const ORIGINAL_LINK = 'https://www.youtube.com/@stefan_3d_ai';
  function credits() {
    const box = openOv(`${closeBtn}<h2>קרדיטים ותודה</h2>
      <p><b>דשא ברשת (Network Grass)</b> מבוסס על המשחק <b>Touch Grass</b> מאת <b>${esc(ORIGINAL_CREATOR)}</b> (<a href="${ORIGINAL_LINK}" target="_blank" rel="noopener" style="color:var(--cyan)" dir="ltr">@stefan_3d_ai ביוטיוב</a>).
      משחק Unity שלם בגוף ראשון על הגבעה של רקע Windows XP, שנבנה ביומיים בעזרת Claude Code. הגבעה, הדשא, הכלים, הידיים, החנות, הנסיעה והסיום שייכים לו.
      תודה גדולה ל-Stefan שהרשה לנו להשתמש במשחק שלו כדי ללמד רשתות. 🙏</p>
      <p><b>נכסים במשחק המקורי:</b> דגמי תלת-ממד: Tripo P2. ידיים: WebXR Input Profiles (MIT, Amazon). זרועות: MakeHuman (CC0).</p>
      <p><b>מהדורת הרשתות (תקשוב, יחידה 7):</b> קונסול IOS, שיעורים 23-26, בחנים ומיני-משחקים, לפי "שער לרשת" 2.3 ותוכנית הלימודים. פונטים: Fira, Secular One ו-Alef (SIL OFL).</p>
      <div class="row"><button class="btn" data-close>סגירה</button></div>`);
    wireClose(box);
  }

  // ---------------------------------------------------------------- Unity events
  window.TG = {
    onUnityEvent(name, arg) {
      if (name === 'ready') { send('SetLessons', S.lessons); send('SetTouchDevice', TOUCH ? 1 : 0); send('SetQuality', S.q); }
      else if (name === 'start') { started = true; playMs = 0; warned = false; send('SetLessons', S.lessons); }
      else if (name === 'lesson') { const id = +arg; toast(`הכלי הבא נפתח אחרי שיעור ${23 + id}`); openLesson(id); }
      else if (name === 'console') openConsole(+arg, ok => send('ConsoleDone', ok ? 1 : 0));
      else if (name === 'finished') { started = false; setTimeout(() => openConsole(9, ok => { if (!ok) toast('לא שמרתם... ההגדרות ב-RAM נמחקו בכיבוי 😅 בפעם הבאה: write', 6000); }), 2500); }
      else if (name === 'bought') { window.TG.lastBought = +arg; }
      else if (name === 'settings') settings();
      else if (name === 'play') { playing = arg === '1'; touchUI(); }
      else if (name === 'stall') { $('#t-use').classList.toggle('hidden', arg !== '1'); }
      else if (name === 'bonus') toast('🎁 בונוס לקופה: $' + Number(arg).toLocaleString('en-US'));
    }
  };

  // ---------------------------------------------------------------- session limit: the "power cut"
  let last = performance.now();
  setInterval(() => {
    const now = performance.now(), dt = now - last; last = now;
    if (!started || overlay || document.hidden) return;
    playMs += dt;
    const next = LESSONS.find(L => !lessonDone(L.id));
    if (!next) return;
    if (!warned && playMs > WARN_MS) { warned = true; toast('⚡ הרשת לא יציבה... עוד כמה דקות המתג יעשה reload', 5000); }
    if (playMs > SESSION_MS) {
      playMs = 0; warned = false;
      const box = openOv(`<h2>⚡ הפסקת חשמל!</h2><p dir="ltr" class="code">%SYS-5-RELOAD: Reload requested by power cut\nSystem Bootstrap ... POST ... OK</p>
        <p>המתג עשה reload. ההתקדמות שלכם על הגבעה שמורה. בזמן שהוא עולה: שיעור ${next.n}, שפותח את הכלי הבא.</p>
        <div class="row"><button class="btn pri" id="go">לשיעור ${next.n}</button></div>`);
      box.querySelector('#go').onclick = () => openLesson(next.id);
    }
  }, 1000);

  // ---------------------------------------------------------------- quality and display (weak computers, phones)
  const QNAME = ['נמוכה', 'בינונית', 'גבוהה'];
  // render resolution against the screen (CSS pixels). Phone screens are small in CSS pixels, so they get more.
  const DPR = TOUCH ? [1, 1.25, 1.5] : [0.6, 0.8, 1];
  function applyQuality(q, manual) {
    S.q = Math.max(0, Math.min(2, q)); if (manual) S.qManual = true; save();
    send('SetQuality', S.q);
    if (unity && unity.Module) unity.Module.devicePixelRatio = DPR[S.q];
    fpsReset();
  }
  const fullscreen = () => { const d = document.documentElement; if (!document.fullscreenElement && d.requestFullscreen) d.requestFullscreen().catch(() => {}); };
  const leaveFull = () => { if (document.fullscreenElement && document.exitFullscreen) document.exitFullscreen().catch(() => {}); };
  function applyView(v, act) {
    S.view = v; save();
    document.body.classList.toggle('windowed', v === 'window');
    if (act) { if (v === 'window') leaveFull(); else fullscreen(); }
    setTimeout(() => window.dispatchEvent(new Event('resize')), 50);
  }
  // leaving browser full screen with Esc keeps the full-window layout; the ⛶ button switches to the framed window
  $('#btn-full').onclick = () => applyView(S.view === 'window' ? 'full' : 'window', true);
  function settings() {
    const box = openOv(`${closeBtn}<h2>⚙ איכות ותצוגה</h2>
      <h3>איכות גרפיקה</h3><div class="seg" id="sq">${QNAME.map((n, k) => `<button class="btn ${S.q === k ? 'on' : ''}" data-q="${k}">${n}</button>`).join('')}</div>
      <p class="small">נמוכה: לטלפון ולמחשב חלש (רזולוציה נמוכה, פחות דשא רחוק, בלי צללים ואפקטים). גבוהה: למחשב חזק.
      אם המשחק מקרטע, האיכות יורדת לבד (אלא אם בחרתם בעצמכם).</p>
      <h3>תצוגה</h3><div class="seg" id="sv"><button class="btn ${S.view === 'full' ? 'on' : ''}" data-v="full">⛶ מסך מלא</button>
        <button class="btn ${S.view === 'window' ? 'on' : ''}" data-v="window">▭ חלון מוקטן</button></div>
      <div class="row"><button class="btn pri" data-close>סגירה</button></div>`);
    wireClose(box);
    box.querySelectorAll('[data-q]').forEach(b => b.onclick = () => { applyQuality(+b.dataset.q, true); settings(); });
    box.querySelectorAll('[data-v]').forEach(b => b.onclick = () => { applyView(b.dataset.v, true); settings(); });
  }
  $('#btn-settings').onclick = () => settings();
  $('#boot-settings').onclick = () => settings();

  // frame-rate watch: if the game stutters for a few seconds, step the quality down once per level
  let fpsN = 0, fpsT = performance.now();
  const fpsReset = () => { fpsN = 0; fpsT = performance.now(); };
  (function fpsLoop() {
    requestAnimationFrame(fpsLoop);
    if (!playing || overlay || document.hidden) { fpsReset(); return; }
    fpsN++;
    const el = performance.now() - fpsT;
    if (el < 6000) return;
    const fps = fpsN * 1000 / el; fpsReset();
    if (fps < 24 && S.q > 0 && !S.qManual) { applyQuality(S.q - 1); toast(`⚙ הורדנו איכות ל"${QNAME[S.q]}" כדי שירוץ חלק (אפשר לשנות ב-⚙)`, 4500); }
  })();

  // ---------------------------------------------------------------- touch controls
  const T = { mx: 0, my: 0, lx: 0, ly: 0, fire: false, sprint: false, dirty: true };
  let touchHinted = false;
  function touchUI() {
    const on = TOUCH && playing && !overlay && !!unity;
    $('#touch').classList.toggle('hidden', !on);
    if (on && window._tgGap) window._tgGap();
    if (on && !touchHinted) { touchHinted = true; setTimeout(() => toast('🕹 שמאל: הליכה · ימין: מצלמה (או גררו אצבע על המסך) · ✂️ תלישה', 7000), 2500); }
    if (!on) { T.mx = T.my = T.lx = T.ly = 0; T.fire = T.sprint = false; T.dirty = true; $('#knob').style.transform = ''; $('#cknob').style.transform = ''; if (window._tgCam) window._tgCam(); }
  }
  if (TOUCH) {
    document.body.classList.add('is-touch');
    $('#keys-touch').style.display = ''; $('#keys-pc').style.display = 'none';
    const layer = $('#touch'), joy = $('#joy'), knob = $('#knob'), fire = $('#t-fire'), cam = $('#cam'), cknob = $('#cknob');
    const C2 = { x: 0, y: 0 };            // camera stick, -1..1
    const LOOK = 0.3;                      // degrees per pixel of drag
    const ptr = new Map();                 // pointerId -> { kind, x, y, x0, y0, t0 }
    const joyMove = (p, e) => {
      const r = joy.getBoundingClientRect(), R = r.width / 2;
      let dx = e.clientX - (r.left + R), dy = e.clientY - (r.top + R); const d = Math.hypot(dx, dy) || 1;
      const k = Math.min(1, d / R); dx = dx / d * k; dy = dy / d * k;
      knob.style.transform = `translate(${dx * R * 0.7}px,${dy * R * 0.7}px)`;
      T.mx = dx; T.my = -dy; T.sprint = k > 0.92; T.dirty = true;
    };
    const camMove = e => {
      const r = cam.getBoundingClientRect(), R = r.width / 2;
      let dx = e.clientX - (r.left + R), dy = e.clientY - (r.top + R); const d = Math.hypot(dx, dy) || 1;
      const k = Math.min(1, d / R); dx = dx / d * k; dy = dy / d * k;
      cknob.style.transform = `translate(${dx * R * 0.7}px,${dy * R * 0.7}px)`;
      C2.x = dx; C2.y = dy; T.dirty = true;
    };
    window._tgCam = () => { C2.x = C2.y = 0; };
    layer.addEventListener('pointerdown', e => {
      e.preventDefault();
      const kind = joy.contains(e.target) ? 'joy' : cam.contains(e.target) ? 'cam' : e.target === fire || fire.contains(e.target) ? 'fire' : e.target === layer ? 'look' : null;
      if (!kind) return;
      try { layer.setPointerCapture(e.pointerId); } catch (_) {}
      ptr.set(e.pointerId, { kind, x: e.clientX, y: e.clientY, x0: e.clientX, y0: e.clientY, t0: performance.now() });
      if (kind === 'joy') joyMove(null, e);
      if (kind === 'cam') camMove(e);
      if (kind === 'fire') { T.fire = true; T.dirty = true; fire.classList.add('down'); }
    });
    layer.addEventListener('pointermove', e => {
      const p = ptr.get(e.pointerId); if (!p) return; e.preventDefault();
      if (p.kind === 'joy') { joyMove(p, e); return; }
      if (p.kind === 'cam') { camMove(e); return; }
      T.lx += (e.clientX - p.x) * LOOK; T.ly -= (e.clientY - p.y) * LOOK; T.dirty = true;   // fire button drags look too
      p.x = e.clientX; p.y = e.clientY;
    });
    const up = e => {
      const p = ptr.get(e.pointerId); if (!p) return; ptr.delete(e.pointerId);
      if (p.kind === 'joy') { T.mx = T.my = 0; T.sprint = false; T.dirty = true; knob.style.transform = ''; }
      if (p.kind === 'cam') { C2.x = C2.y = 0; cknob.style.transform = ''; }
      if (p.kind === 'fire') { T.fire = false; T.dirty = true; fire.classList.remove('down'); }
      // a quick tap on the open screen = "any key" (skips the opening drive)
      if (p.kind === 'look' && performance.now() - p.t0 < 250 && Math.hypot(e.clientX - p.x0, e.clientY - p.y0) < 12) send('TouchKey', 'any');
    };
    layer.addEventListener('pointerup', up); layer.addEventListener('pointercancel', up);
    const key = (id, k) => $(id).addEventListener('pointerdown', e => { e.preventDefault(); e.stopPropagation(); send('TouchKey', k); });
    key('#t-tool', 'tool'); key('#t-view', 'bliss'); key('#t-pause', 'esc'); key('#t-use', 'use');
    const f = n => (Math.round(n * 1000) / 1000).toString();
    let lastT = performance.now();
    (function touchLoop() {
      requestAnimationFrame(touchLoop);
      const now = performance.now(), dt = Math.min(0.05, (now - lastT) / 1000); lastT = now;
      // camera stick: turns while held, gentle near the centre, fast at the rim
      if (C2.x || C2.y) {
        const sx = Math.sign(C2.x) * Math.pow(Math.abs(C2.x), 1.6), sy = Math.sign(C2.y) * Math.pow(Math.abs(C2.y), 1.6);
        T.lx += sx * 160 * dt; T.ly -= sy * 100 * dt; T.dirty = true;
      }
      // pointer lock freezes the touch positions the browser reports: never keep it on a touch screen
      if (document.pointerLockElement && document.exitPointerLock) document.exitPointerLock();
      if (!unity || !T.dirty) return;
      send('Touch', [f(T.mx), f(T.my), f(T.lx), f(T.ly), T.fire ? 1 : 0, T.sprint ? 1 : 0].join(','));
      T.lx = T.ly = 0; T.dirty = T.fire || T.mx !== 0 || T.my !== 0 || C2.x !== 0 || C2.y !== 0;   // keep streaming while held
    })();
    // phones: landscape only
    // tell the game where the free strip between the joystick and the right-hand buttons is (its tool slot goes there)
    window._tgGap = () => {
      if ($('#touch').classList.contains('hidden')) return;
      const W = innerWidth, l = joy.getBoundingClientRect().right, r = Math.min(...['#t-fire', '#t-tool', '#t-view'].map(s => $(s).getBoundingClientRect().left));
      if (W > 0 && r > l) send('SetTouchGap', (l / W).toFixed(3) + ',' + (r / W).toFixed(3));
    };
    addEventListener('resize', () => setTimeout(window._tgGap, 200));
    const orient = () => $('#rotate').classList.toggle('hidden', !(innerHeight > innerWidth));
    addEventListener('resize', orient); orient();
  }

  // ---------------------------------------------------------------- keys, HUD

  $('#btn-lessons').onclick = () => lessonMenu();
  $('#boot-credits').onclick = () => credits();
  document.addEventListener('keydown', e => {
    if (overlay) { if (e.key === 'Escape') { const c = $('#ov-box [data-close]'); if (c) c.click(); } return; }
    if (e.target && /^(INPUT|TEXTAREA|SELECT)$/.test(e.target.tagName)) return;
    if (!$('#boot').classList.contains('hidden')) return;
    if ((e.key === 'l' || e.key === 'L' || e.key === 'ך') && unity) { e.preventDefault(); lessonMenu(); }
  });
  const hud = () => $('#hud').classList.toggle('hidden', !unity || (!TOUCH && !!document.pointerLockElement) || overlay);
  document.addEventListener('pointerlockchange', hud); setInterval(hud, 500);

  // Unity throws when the browser refuses pointer lock (too soon after Esc, or the window lost focus): not fatal
  const benign = m => /pointer ?lock|WrongDocumentError|requestPointerLock|The user has exited the lock/i.test(String(m));
  window.addEventListener('unhandledrejection', e => { if (benign(e.reason && (e.reason.message || e.reason))) e.preventDefault(); });
  window.addEventListener('error', e => { if (benign(e.message)) { e.preventDefault(); e.stopImmediatePropagation(); } }, true);

  // ---------------------------------------------------------------- boot
  const C = window.TG_UNITY; const canvas = $('#unity-canvas');
  applyView(S.view, false);
  C.config.devicePixelRatio = DPR[S.q];
  C.config.errorHandler = (err) => benign(err && (err.message || err));
  C.config.showBanner = (msg, type) => { if (type === 'error') toast(msg, 8000); };
  const dots = $('#boot-dots'); let dn = 0; const dIv = setInterval(() => { dots.textContent = '.'.repeat(dn++ % 12); }, 250);
  const sc = document.createElement('script'); sc.src = C.loader;
  sc.onload = () => createUnityInstance(canvas, C.config, p => { $('#boot-bar').style.width = Math.round(p * 100) + '%'; })
    .then(inst => {
      unity = inst; window.TG.send = send; window.TG.settings = settings; window.TG.applyQuality = applyQuality;
      send('SetTouchDevice', TOUCH ? 1 : 0); applyQuality(S.q); window.TG.gameMenu = gameMenu; window.TG.playGame = playGame; clearInterval(dIv); dots.textContent = ' [OK]'; send('SetLessons', S.lessons);
      const go = $('#boot-go'); go.disabled = false; go.textContent = 'כניסה לגבעה';
      go.onclick = () => { if (S.view === 'full') fullscreen(); $('#boot').classList.add('hidden'); canvas.focus(); };
    })
    .catch(err => { $('#boot-go').textContent = 'שגיאה בטעינה'; toast(String(err), 10000); });
  document.body.appendChild(sc);
})();
