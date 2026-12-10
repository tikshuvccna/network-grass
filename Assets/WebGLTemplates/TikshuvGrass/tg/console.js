/* A small Cisco IOS CLI: modes, unique-prefix abbreviations, ?, Tab, history and the real error messages.
   Used by the switch console (buying tools), the finale save and the mode-ladder mini-game. */
(function () {
  const IP = /^(25[0-5]|2[0-4]\d|1?\d?\d)(\.(25[0-5]|2[0-4]\d|1?\d?\d)){3}$/;
  const MASKS = ['255.0.0.0', '255.255.0.0', '255.255.255.0', '255.255.255.128', '255.255.255.192', '255.255.255.224', '255.255.255.240', '255.255.255.248', '255.255.255.252', '255.255.128.0', '255.255.192.0', '255.255.224.0', '255.255.240.0', '255.255.248.0', '255.255.252.0', '255.255.254.0', '255.254.0.0', '255.252.0.0', '255.248.0.0', '255.240.0.0'];
  const ARG = {
    '<word>': t => /^\S+$/.test(t), '<num>': t => /^\d+$/.test(t), '<ip>': t => IP.test(t), '<mask>': t => MASKS.includes(t),
    '<port>': t => /^\d+\/\d+(\/\d+)?$/.test(t), '<text>': t => true,
  };
  // [mode, words..., action]; '?' prefix = optional final keyword
  const C = [
    ['user', 'enable', 'enable'], ['user', 'exit', 'logout'], ['user', 'show', 'version', 'showver'],
    ['user', 'ping', '<ip>', 'ping'],
    ['priv', 'disable', 'disable'], ['priv', 'configure', 'terminal', 'conft'], ['priv', 'copy', 'running-config', 'startup-config', 'save'],
    ['priv', 'write', '?memory', 'save'], ['priv', 'show', 'ip', 'interface', 'brief', 'showbrief'], ['priv', 'show', 'running-config', 'showrun'],
    ['priv', 'show', 'startup-config', 'showstart'], ['priv', 'show', 'version', 'showver'], ['priv', 'exit', 'logout'], ['priv', 'reload', 'reload'],
    ['priv', 'ping', '<ip>', 'ping'], ['priv', 'erase', 'startup-config', 'erase'],
    ['config', 'hostname', '<word>', 'hostname'], ['config', 'enable', 'secret', '<word>', 'secret'], ['config', 'enable', 'password', '<word>', 'enpass'],
    ['config', 'interface', 'vlan', '<num>', 'svi'], ['config', 'interface', 'fastethernet', '<port>', 'ifphys'], ['config', 'interface', 'gigabitethernet', '<port>', 'ifphys'],
    ['config', 'line', 'console', '<num>', 'linecon'], ['config', 'line', 'vty', '<num>', '<num>', 'linevty'], ['config', 'banner', 'motd', '<text>', 'banner'],
    ['config', 'service', 'password-encryption', 'encrypt'], ['config', 'ip', 'default-gateway', '<ip>', 'gateway'], ['config', 'exit', 'exitcfg'], ['config', 'end', 'end'],
    ['if', 'ip', 'address', '<ip>', '<mask>', 'ipaddr'], ['if', 'no', 'shutdown', 'noshut'], ['if', 'shutdown', 'shut'], ['if', 'description', '<text>', 'desc'],
    ['if', 'exit', 'exitif'], ['if', 'end', 'end'],
    ['line', 'password', '<word>', 'linepass'], ['line', 'login', 'login'], ['line', 'exit', 'exitif'], ['line', 'end', 'end'],
  ];
  const HELP = { enable: 'Turn on privileged commands', exit: 'Exit from the EXEC', show: 'Show running system information', disable: 'Turn off privileged commands',
    configure: 'Enter configuration mode', copy: 'Copy from one file to another', write: 'Write running configuration to memory', reload: 'Halt and perform a cold restart',
    hostname: 'Set system\'s network name', interface: 'Select an interface to configure', line: 'Configure a terminal line', banner: 'Define a login banner',
    service: 'Modify use of network based services', ip: 'Global IP configuration subcommands', end: 'Exit from configure mode', no: 'Negate a command or set its defaults',
    shutdown: 'Shutdown the selected interface', description: 'Interface specific description', password: 'Set a password', login: 'Enable password checking',
    ping: 'Send echo messages', erase: 'Erase a filesystem', terminal: 'Configure from the terminal', 'running-config': 'Current operating configuration',
    'startup-config': 'Contents of startup configuration', vlan: 'Catalyst Vlans', fastethernet: 'FastEthernet IEEE 802.3', gigabitethernet: 'GigabitEthernet IEEE 802.3z',
    secret: 'Assign the privileged level secret', address: 'Set the IP address of an interface', 'default-gateway': 'Specify default gateway',
    console: 'Primary terminal line', vty: 'Virtual terminal', motd: 'Set Message of the Day banner', 'password-encryption': 'Encrypt system passwords',
    brief: 'Brief summary of IP status and configuration', version: 'System hardware and software status', memory: 'Write to NV memory' };

  function splitTokens(line) {
    const raw = line.trim().split(/\s+/).filter(Boolean);
    const out = [];
    raw.forEach((t, i) => {
      const m = /^([a-z]+)(\d.*)$/i.exec(t);
      if (i > 0 && m && /^int/i.test(raw[0])) out.push(m[1], m[2]);   // interface fa0/1 -> fa 0/1
      else out.push(t);
    });
    return out;
  }

  class IOS {
    constructor(st) {
      this.st = Object.assign({ host: 'Hill', mode: 'user', ifname: '', svi: { ip: '', up: false }, saved: false, secret: '', banner: '' }, st || {});
    }
    prompt() {
      const h = this.st.host;
      return { user: h + '>', priv: h + '#', config: h + '(config)#', if: h + '(config-if)#', line: h + '(config-line)#' }[this.st.mode];
    }
    cands(mode) { return C.filter(c => c[0] === mode); }
    // returns { act, args } or { err }
    parse(line) {
      const toks = splitTokens(line);
      if (!toks.length) return { act: 'none' };
      let list = this.cands(this.st.mode).map(c => ({ c, w: c.slice(1, -1), act: c[c.length - 1] }));
      // 'do' in config modes runs an EXEC command
      if (/^do$/i.test(toks[0]) && this.st.mode !== 'user' && this.st.mode !== 'priv') {
        const save = this.st.mode; this.st.mode = 'priv'; const r = this.parse(toks.slice(1).join(' ')); this.st.mode = save; r.viaDo = true; return r;
      }
      const args = [];
      for (let i = 0; i < toks.length; i++) {
        const t = toks[i].toLowerCase();
        const atI = list.filter(x => i < x.w.length);
        if (!atI.length) return { err: 'invalid', at: i };
        const kw = new Set(), argLike = [];
        atI.forEach(x => { const w = x.w[i].replace('?', ''); if (w[0] === '<') argLike.push(x); else if (w.startsWith(t)) kw.add(w); });
        const exact = [...kw].find(w => w === t);
        let chosen = exact || (kw.size === 1 ? [...kw][0] : null);
        if (!chosen && kw.size > 1) return { err: 'ambiguous', tok: toks[i] };
        if (chosen) { list = atI.filter(x => x.w[i].replace('?', '') === chosen); }
        else {
          const ok = argLike.filter(x => ARG[x.w[i]](toks[i]));
          if (!ok.length) return { err: 'invalid', at: i };
          list = ok;
          if (ok[0].w[i] === '<text>') { args.push(toks.slice(i).join(' ')); return this.finish(list, i + 1, args); }
          args.push(toks[i]);
        }
      }
      return this.finish(list, toks.length, args);
    }
    finish(list, n, args) {
      const done = list.filter(x => x.w.length === n || (x.w.length === n + 1 && x.w[n][0] === '?') || (x.w[n - 1] === '<text>' && x.w.length === n));
      if (!done.length) return { err: 'incomplete' };
      return { act: done[0].act, args };
    }
    help(line) {
      const toks = splitTokens(line); const ends = /\s$/.test(line) || !line.length;
      let list = this.cands(this.st.mode).map(c => c.slice(1, -1));
      const fixed = ends ? toks : toks.slice(0, -1); const part = ends ? '' : (toks[toks.length - 1] || '').toLowerCase();
      for (let i = 0; i < fixed.length; i++) {
        const t = fixed[i].toLowerCase();
        list = list.filter(w => i < w.length && (w[i][0] === '<' ? ARG[w[i]](fixed[i]) : w[i].replace('?', '').startsWith(t)));
      }
      const i = fixed.length; const opts = new Set(); let cr = false;
      list.forEach(w => { if (i >= w.length || w[i][0] === '?') cr = true; if (i < w.length) { const k = w[i].replace('?', ''); if (k[0] === '<' || k.startsWith(part)) opts.add(k); } });
      const rows = [...opts].sort().map(k => '  ' + k.padEnd(20) + (HELP[k] || (k[0] === '<' ? '' : '')));
      if (cr) rows.push('  <cr>');
      return rows.length ? rows : ['% Unrecognized command'];
    }
    complete(line) {
      const toks = splitTokens(line); if (!toks.length || /\s$/.test(line)) return line;
      let list = this.cands(this.st.mode).map(c => c.slice(1, -1));
      for (let i = 0; i < toks.length - 1; i++) { const t = toks[i].toLowerCase(); list = list.filter(w => i < w.length && (w[i][0] === '<' || w[i].replace('?', '').startsWith(t))); }
      const last = toks[toks.length - 1].toLowerCase(); const i = toks.length - 1;
      const m = [...new Set(list.filter(w => i < w.length && w[i][0] !== '<' && w[i].replace('?', '').startsWith(last)).map(w => w[i].replace('?', '')))];
      if (m.length !== 1) return line;
      toks[i] = m[0]; return toks.join(' ') + ' ';
    }
    // run one line: returns { out: [lines], act, cls }
    run(line) {
      const p = this.parse(line);
      if (p.err === 'ambiguous') return { out: ['% Ambiguous command:  "' + line.trim() + '"'], cls: 'err' };
      if (p.err === 'incomplete') return { out: ['% Incomplete command.'], cls: 'err' };
      if (p.err) {
        const toks = splitTokens(line); const bad = p.at != null ? p.at : 0;
        const pre = this.prompt().length + toks.slice(0, bad).join(' ').length + (bad ? 1 : 0);
        if (this.st.mode === 'user' && /^(conf|configure|write|copy|wr)/i.test(line.trim())) return { out: [' '.repeat(this.prompt().length) + '^', "% Invalid input detected at '^' marker.", '(טיפ: הפקודה הזאת עובדת רק במצב מנהל #)'], cls: 'err' };
        if ((this.st.mode === 'config' || this.st.mode === 'if' || this.st.mode === 'line') && /^(wr|write|copy|show|sh)/i.test(line.trim()))
          return { out: [' '.repeat(pre) + '^', "% Invalid input detected at '^' marker.", '(טיפ: זו פקודת #. חזרו עם end, או הוסיפו do לפניה)'], cls: 'err' };
        return { out: [' '.repeat(pre) + '^', "% Invalid input detected at '^' marker."], cls: 'err' };
      }
      const s = this.st, a = p.args || [];
      switch (p.act) {
        case 'none': return { out: [] };
        case 'enable': s.mode = 'priv'; return { out: [], act: 'enable' };
        case 'disable': s.mode = 'user'; return { out: [], act: 'disable' };
        case 'logout': s.mode = 'user'; return { out: [s.host + ' con0 is now available', '', 'Press RETURN to get started.'], act: 'logout', reset: true };
        case 'conft': s.mode = 'config'; return { out: ['Enter configuration commands, one per line.  End with CNTL/Z.'], act: 'conft' };
        case 'save': s.saved = true; return { out: ['Destination filename [startup-config]? ', 'Building configuration...', '[OK]'], act: 'save', cls: 'ok' };
        case 'hostname': s.host = a[0]; return { out: [], act: 'hostname' };
        case 'secret': s.secret = a[0]; return { out: [], act: 'secret' };
        case 'enpass': return { out: [], act: 'enpass' };
        case 'svi': s.mode = 'if'; s.ifname = 'Vlan' + a[0]; return { out: [], act: 'svi', vlan: a[0] };
        case 'ifphys': s.mode = 'if'; s.ifname = 'Fa' + a[0]; return { out: [], act: 'ifphys' };
        case 'linecon': case 'linevty': s.mode = 'line'; return { out: [], act: p.act };
        case 'banner': s.banner = a[0]; return { out: [], act: 'banner' };
        case 'encrypt': case 'gateway': case 'desc': case 'linepass': case 'login': return { out: [], act: p.act };
        case 'exitcfg': s.mode = 'priv'; return { out: [], act: 'exit' };
        case 'exitif': s.mode = 'config'; return { out: [], act: 'exit' };
        case 'end': s.mode = 'priv'; return { out: ['%SYS-5-CONFIG_I: Configured from console by console'], act: 'end', cls: 'sys' };
        case 'ipaddr': if (s.ifname.startsWith('Vlan')) s.svi.ip = a[0]; return { out: [], act: 'ipaddr', ip: a[0], mask: a[1] };
        case 'noshut': if (s.ifname.startsWith('Vlan')) s.svi.up = true;
          return { out: ['%LINK-5-CHANGED: Interface ' + (s.ifname.startsWith('Vlan') ? 'Vlan1' : s.ifname) + ', changed state to up'], act: 'noshut', cls: 'sys' };
        case 'shut': if (s.ifname.startsWith('Vlan')) s.svi.up = false; return { out: ['%LINK-5-CHANGED: Interface ' + s.ifname + ', changed state to administratively down'], act: 'shut', cls: 'sys' };
        case 'reload': return { out: ['(במשחק אין reload: השתמשו בשמירה)'], cls: 'sys' };
        case 'erase': return { out: ['(במשחק לא מוחקים את ההגדרות 🙂)'], cls: 'sys' };
        case 'ping': return { out: ['Type escape sequence to abort.', 'Sending 5, 100-byte ICMP Echos to ' + a[0] + ', timeout is 2 seconds:', '!!!!!', 'Success rate is 100 percent (5/5)'], act: 'ping' };
        case 'showver': return { out: ['Cisco IOS Software, C2960 Software (C2960-LANBASEK9-M), Version 15.0(2)SE4', s.host + ' uptime is 3 weeks, 1 day', 'System image file is "flash:c2960-lanbasek9-mz.150-2.SE4.bin"', '64K bytes of flash-simulated non-volatile configuration memory.'], act: 'showver' };
        case 'showbrief': return { out: ['Interface              IP-Address      OK? Method Status                Protocol',
          'FastEthernet0/1        unassigned      YES manual up                    up',
          'FastEthernet0/2        unassigned      YES manual down                  down',
          'Vlan1                  ' + (s.svi.ip || 'unassigned').padEnd(16) + 'YES manual ' + (s.svi.up ? 'up                    up' : 'administratively down down')], act: 'showbrief' };
        case 'showrun': case 'showstart': return { out: ['Building configuration...', '!', 'hostname ' + s.host, s.secret ? 'enable secret 5 $1$mERr$hx5rVt7rPNoS4wqbXKX7m0' : '!', '!',
          'interface Vlan1', s.svi.ip ? ' ip address ' + s.svi.ip + ' 255.255.255.0' : ' no ip address', s.svi.up ? '!' : ' shutdown', '!', 'end'], act: p.act };
      }
      return { out: [] };
    }
  }
  window.TG_IOS = IOS;
})();
