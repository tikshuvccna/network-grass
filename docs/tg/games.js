/* Mini-games for lessons 23-26, three levels each (0 easy, 1 medium, 2 hard).
   TG_GAMES[name].play(box, level, end) ; end(win:boolean, note:string). */
(function () {
  const shuffle = a => { a = a.slice(); for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [a[i], a[j]] = [a[j], a[i]]; } return a; };
  const esc = s => String(s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));

  // shared frame: title, timer, lives; returns helpers
  function frame(box, title, secs, lives, end) {
    box.innerHTML = `<div class="mg-top"><b>${esc(title)}</b><span>❤️ <span id="mg-l">${lives}</span></span><span class="t" id="mg-t">${secs}</span></div><div id="mg"></div>`;
    let t = secs, over = false;
    const iv = setInterval(() => { if (over) { clearInterval(iv); return; } if (!box.isConnected) { over = true; clearInterval(iv); return; } t--; const el = box.querySelector('#mg-t'); if (el) el.textContent = t; if (t <= 0) stop(false, 'נגמר הזמן'); }, 1000);
    function stop(win, note) { if (over) return; over = true; clearInterval(iv); end(win, note); }
    return {
      root: box.querySelector('#mg'), stop,
      miss() { lives--; const el = box.querySelector('#mg-l'); if (el) el.textContent = lives; if (lives < 0) stop(false, 'יותר מדי טעויות'); return lives >= 0; },
      get over() { return over; },
    };
  }

  // ---------------------------------------------------------------- 23: memory sort
  const MEM = [['POST: בדיקה עצמית', 'ROM'], ['Boot Loader', 'ROM'], ['תוכנת האתחול', 'ROM'], ['הדבר הראשון שרץ בהדלקה', 'ROM'],
    ['IOS: מערכת ההפעלה', 'Flash'], ['c2960-lanbasek9.bin', 'Flash'], ['קובץ התמונה של מערכת ההפעלה', 'Flash'], ['vlan.dat', 'Flash'],
    ['startup-config', 'NVRAM'], ['ההגדרות השמורות', 'NVRAM'], ['copy run start כותב לכאן', 'NVRAM'], ['erase startup-config מוחק מכאן', 'NVRAM'],
    ['running-config', 'RAM'], ['נמחק כשאין חשמל', 'RAM'], ['hostname חדש שעוד לא נשמר', 'RAM'], ['IOS רץ מכאן אחרי ההדלקה', 'RAM']];
  const memory = {
    name: 'זיכרון בורח', desc: 'כל פריט צריך להגיע לזיכרון הנכון: ROM, Flash, NVRAM או RAM.',
    levels: [{ n: 8, s: 70, l: 3 }, { n: 12, s: 60, l: 2 }, { n: 16, s: 55, l: 1 }],
    play(box, lv, end) {
      const L = this.levels[lv]; const f = frame(box, 'מיינו לזיכרון הנכון', L.s, L.l, end);
      const items = shuffle(MEM).slice(0, L.n); let i = 0, lock = false;
      f.root.innerHTML = `<div class="card-item" id="it"></div><div class="bins">${['ROM', 'Flash', 'NVRAM', 'RAM'].map(b =>
        `<button class="bin" data-b="${b}">${b}<small>${{ ROM: 'אתחול', Flash: 'מערכת הפעלה', NVRAM: 'לא נדיף', RAM: 'נדיף' }[b]}</small></button>`).join('')}</div>
        <div class="small" id="cnt"></div>`;
      const it = f.root.querySelector('#it'), cnt = f.root.querySelector('#cnt');
      const show = () => { it.textContent = items[i][0]; cnt.textContent = (i + 1) + ' / ' + items.length; };
      show();
      f.root.querySelectorAll('.bin').forEach(b => b.onclick = () => {
        if (f.over || lock) return;
        const ok = b.dataset.b === items[i][1];
        it.classList.remove('flash-good', 'flash-bad'); void it.offsetWidth; it.classList.add(ok ? 'flash-good' : 'flash-bad');
        if (!ok) { if (!f.miss()) return; it.textContent = items[i][0] + '  ←  ' + items[i][1]; lock = true; setTimeout(() => { lock = false; if (!f.over) { i++; i < items.length ? show() : f.stop(true); } }, 900); return; }
        i++; if (i >= items.length) f.stop(true); else show();
      });
    }
  };

  // ---------------------------------------------------------------- 24: mode ladder (real CLI)
  const P = { user: '>', priv: '#', config: '(config)#', if: '(config-if)#', line: '(config-line)#' };
  const RUNGS = [['user', 'priv'], ['priv', 'config'], ['user', 'config'], ['config', 'if'], ['if', 'priv'], ['if', 'config'], ['priv', 'user'],
    ['config', 'priv'], ['user', 'if'], ['config', 'line'], ['line', 'priv'], ['if', 'line']];
  const ladder = {
    name: 'סולם המצבים', desc: 'מגיעים מהמצב הנוכחי למצב המטרה, בפקודות IOS אמיתיות.',
    levels: [{ n: 4, s: 120, l: 3 }, { n: 6, s: 120, l: 3 }, { n: 8, s: 110, l: 2 }],
    play(box, lv, end) {
      const L = this.levels[lv]; const f = frame(box, 'סולם המצבים', L.s, L.l, end);
      const rounds = shuffle(RUNGS).slice(0, L.n); let r = 0; const io = new window.TG_IOS({ host: 'SW1' });
      f.root.innerHTML = `<div class="task" id="goal"></div><div class="term" id="tm" style="height:200px"></div>
        <div class="term-in"><span class="pr" id="pr"></span><input id="in" dir="ltr" autocomplete="off" autocapitalize="off" autocorrect="off" spellcheck="false"></div>
        <div class="small">רמזים: ? מציג אפשרויות, Tab משלים. ${lv < 2 ? 'enable, configure terminal, interface vlan 1, line console 0, exit, end, disable' : ''}</div>`;
      const tm = f.root.querySelector('#tm'), inp = f.root.querySelector('#in'), pr = f.root.querySelector('#pr'), goal = f.root.querySelector('#goal');
      const log = (t, c) => { const d = document.createElement('div'); if (c) d.className = c; d.textContent = t; tm.appendChild(d); tm.scrollTop = 1e9; };
      const start = () => { io.st.mode = rounds[r][0]; pr.textContent = io.prompt(); goal.innerHTML = `סבב ${r + 1}/${rounds.length}: הגיעו אל <b dir="ltr">SW1${P[rounds[r][1]]}</b>`; log('--- ' + io.prompt(), 'sys'); };
      start(); setTimeout(() => inp.focus(), 50);
      inp.addEventListener('keydown', e => {
        e.stopPropagation();
        if (f.over) return;
        if (e.key === 'Tab') { e.preventDefault(); inp.value = io.complete(inp.value); return; }
        if (e.key === '?') { e.preventDefault(); log(io.prompt() + inp.value + '?'); io.help(inp.value).forEach(x => log(x, 'sys')); return; }
        if (e.key !== 'Enter') return;
        const line = inp.value; inp.value = ''; log(io.prompt() + line);
        const res = io.run(line); (res.out || []).forEach(x => log(x, res.cls)); if (res.cls === 'err') f.miss();
        pr.textContent = io.prompt();
        if (io.st.mode === rounds[r][1]) { log('✓', 'ok'); r++; if (r >= rounds.length) f.stop(true); else start(); }
      });
    }
  };

  // ---------------------------------------------------------------- 25: config order
  const TASKS = [
    { t: 'סיסמה לכניסה בכבל הקונסול', c: ['enable', 'configure terminal', 'line console 0', 'password cisco', 'login', 'end', 'copy running-config startup-config'], x: ['no shutdown', 'line vty 0 4'] },
    { t: 'שם למתג וסיסמה מוצפנת למצב מנהל', c: ['enable', 'configure terminal', 'hostname SW1', 'enable secret class', 'service password-encryption', 'end', 'write'], x: ['enable password 1234', 'disable'] },
    { t: 'סיסמה לכניסה מרחוק (Telnet/SSH)', c: ['configure terminal', 'line vty 0 4', 'password remote1', 'login', 'end'], x: ['line console 0', 'show version'] },
    { t: 'איפוס המתג להגדרות היצרן', c: ['enable', 'erase startup-config', 'delete flash:vlan.dat', 'reload'], x: ['copy running-config startup-config', 'configure terminal'] },
    { t: 'באנר אזהרה ושמירה', c: ['configure terminal', 'banner motd $ Authorized only! $', 'end', 'write'], x: ['hostname banner', 'login'] },
    { t: 'כתובת ניהול למתג (SVI)', c: ['configure terminal', 'interface vlan 1', 'ip address 192.168.1.2 255.255.255.0', 'no shutdown', 'exit', 'ip default-gateway 192.168.1.1'], x: ['ip route 0.0.0.0', 'shutdown'] },
  ];
  const order = {
    name: 'בונה ההגדרות', desc: 'לוחצים על הפקודות בסדר הנכון, כמו בקונסול אמיתי.',
    levels: [{ n: 2, s: 120, l: 3, x: 0 }, { n: 3, s: 120, l: 2, x: 0 }, { n: 4, s: 120, l: 2, x: 1 }],
    play(box, lv, end) {
      const L = this.levels[lv]; const f = frame(box, 'בונה ההגדרות', L.s, L.l, end);
      const tasks = shuffle(TASKS).slice(0, L.n); let k = 0;
      const next = () => {
        const T = tasks[k]; let pos = 0;
        const pool = shuffle(T.c.concat(L.x ? T.x.slice(0, L.x) : []));
        f.root.innerHTML = `<div class="task">משימה ${k + 1}/${tasks.length}: <b>${esc(T.t)}</b>${L.x ? '<div class="hint">זהירות: יש פקודה מיותרת שלא שייכת למשימה.</div>' : ''}</div>
          <div class="order-cols"><div><div class="small">הפקודות</div><div class="order-pool" id="pl"></div></div>
          <div><div class="small">הקונסול (לפי הסדר)</div><div class="order-out" id="ot"></div></div></div>`;
        const pl = f.root.querySelector('#pl'), ot = f.root.querySelector('#ot');
        pool.forEach(cmd => {
          const b = document.createElement('button'); b.className = 'chip'; b.textContent = cmd;
          b.onclick = () => {
            if (f.over) return;
            if (cmd === T.c[pos]) { pos++; b.remove(); const d = document.createElement('div'); d.className = 'chip'; d.textContent = cmd; ot.appendChild(d);
              if (pos >= T.c.length) { k++; setTimeout(() => k >= tasks.length ? f.stop(true) : next(), 500); } }
            else { b.classList.remove('flash-bad'); void b.offsetWidth; b.classList.add('flash-bad'); f.miss(); }
          };
          pl.appendChild(b);
        });
      };
      next();
    }
  };

  // ---------------------------------------------------------------- 26: show detective
  const detective = {
    name: 'בלש ה-show', desc: 'קוראים פלט של show ip interface brief ומוצאים את התקלה.',
    levels: [{ n: 4, s: 100, l: 2 }, { n: 6, s: 100, l: 1 }, { n: 8, s: 100, l: 1 }],
    play(box, lv, end) {
      const L = this.levels[lv]; const f = frame(box, 'בלש ה-show', L.s, L.l, end); let k = 0, locked = false;
      const Q = [
        { q: 'איזה ממשק כובה בפקודה shutdown?', st: 'admin' }, { q: 'לאיזה ממשק אין כתובת IP?', st: 'noip' },
        { q: 'איזה ממשק דלוק, אבל אין לו קישור (בעיית כבל או צד שני)?', st: 'updown' }, { q: 'איזה ממשק עובד תקין, עם כתובת?', st: 'ok' },
        { q: 'ממשק אחד כבוי בפקודה. מה מתקן אותו?', st: 'fix' }];
      const round = () => {
        locked = false;
        const ifs = shuffle(['GigabitEthernet0/0', 'GigabitEthernet0/1', 'FastEthernet0/1', 'FastEthernet0/2', 'Vlan1', 'Serial0/0/0']).slice(0, 4 + (lv > 0 ? 1 : 0));
        const q = Q[Math.floor(Math.random() * Q.length)]; const target = Math.floor(Math.random() * ifs.length);
        const kinds = ifs.map((_, i) => i === target ? (q.st === 'fix' ? 'admin' : q.st) : null);
        const clash = { admin: ['admin'], fix: ['admin'], noip: ['noip', 'noipdown'], updown: ['updown'], ok: ['ok', 'ok2'] }[q.st];
        const others = shuffle(['ok', 'ok2', 'noipdown', 'updown', 'admin', 'noip']).filter(x => !clash.includes(x));
        let oi = 0; for (let i = 0; i < kinds.length; i++) if (!kinds[i]) kinds[i] = others[oi++ % others.length];
        const row = (n, kd, i) => {
          const ip = kd === 'noip' || kd === 'noipdown' ? 'unassigned' : '192.168.' + (i + 1) + '.' + (1 + i);
          const s = { admin: ['administratively down', 'down'], noip: ['up', 'up'], updown: ['up', 'down'], ok: ['up', 'up'], ok2: ['up', 'up'], noipdown: ['administratively down', 'down'] }[kd];
          if (q.st === 'admin' || q.st === 'fix') { if (kd === 'noipdown') { s[0] = 'down'; } }
          return `<tr class="${q.st === 'fix' ? '' : 'pick'}" data-i="${i}"><td>${n}</td><td>${ip}</td><td>YES</td><td>manual</td><td>${s[0]}</td><td>${s[1]}</td></tr>`;
        };
        const rows = ifs.map((n, i) => row(n, kinds[i], i)).filter(Boolean).join('');
        f.root.innerHTML = `<div class="task">שאלה ${k + 1}/${L.n}: <b>${esc(q.q)}</b></div>
          <table class="brief"><tr><th>Interface</th><th>IP-Address</th><th>OK?</th><th>Method</th><th>Status</th><th>Protocol</th></tr>${rows}</table>
          ${q.st === 'fix' ? '<div class="opts" id="fx"></div>' : '<div class="small">לחצו על השורה הנכונה.</div>'}`;
        const good = () => { locked = true; k++; setTimeout(() => k >= L.n ? f.stop(true) : round(), 600); };
        if (q.st === 'fix') {
          const fx = f.root.querySelector('#fx');
          shuffle(['no shutdown', 'reload', 'ip default-gateway 192.168.1.1', 'copy running-config startup-config']).forEach(o => {
            const b = document.createElement('button'); b.className = 'opt'; b.dir = 'ltr'; b.textContent = o;
            b.onclick = () => { if (f.over || locked) return; if (o === 'no shutdown') { b.classList.add('good'); good(); } else { b.classList.add('bad'); f.miss(); } };
            fx.appendChild(b);
          });
        } else f.root.querySelectorAll('tr.pick').forEach(tr => tr.onclick = () => {
          if (f.over || locked) return;
          if (+tr.dataset.i === target) { tr.classList.add('good'); good(); } else { tr.classList.add('bad'); f.miss(); }
        });
      };
      round();
    }
  };

  window.TG_GAMES = { memory, ladder, order, detective };
})();
