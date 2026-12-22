// Sync Pilot – Handy-Oberfläche
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
'use strict';

(function () {
  'use strict';
  var $ = function (id) { return document.getElementById(id); };

  // ---------- Sprache ----------
  // Feste Wahl aus Sync Pilot (SP_LANG_SETTING stellt der Server app.js voran), sonst die Sprache des Browsers
  var LANG = (function () {
    // Code der Sprache („de“, „en“; bis 1.156 „DE“/„EN“) oder „Auto“
    var s = (typeof SP_LANG_SETTING === 'string' ? SP_LANG_SETTING : 'Auto').toLowerCase();
    if (s === 'de') return 'de';
    if (s === 'en') return 'en';
    var l = (navigator.languages && navigator.languages[0]) || navigator.language || '';
    return /^de/i.test(l) ? 'de' : 'en';
  })();
  var LOCALE = LANG === 'en' ? 'en-GB' : 'de-DE';

  // Texte der Seite: [Deutsch, Englisch]; {0}, {1} … werden ersetzt
  var TEXTS = {
    aboutApp: ['Info über Sync Pilot', 'About Sync Pilot'],
    logout: ['Abmelden', 'Sign out'],
    signIn: ['Anmelden', 'Sign in'],
    loginHint: ['Am einfachsten: in Sync Pilot unter „Einstellungen“ den QR-Code anzeigen und mit dem Handy scannen. Oder hier das Kennwort für den Handy-Zugriff eingeben.',
                'Easiest: show the QR code in Sync Pilot under “Settings” and scan it with your phone. Or enter the password for phone access here.'],
    password: ['Kennwort', 'Password'],
    loginHttp: ['Unverschlüsselte Verbindung (HTTP, nur im Heimnetz): Die Anmeldung gilt höchstens 12 Stunden und nur bis zum Schließen des Browsers.',
                'Unencrypted connection (HTTP, home network only): the sign-in lasts at most 12 hours and only until the browser is closed.'],
    jobs: ['Aufgaben', 'Jobs'],
    autoRefresh: ['Automatisch aktualisieren (alle 5 Sekunden)', 'Refresh automatically (every 5 seconds)'],
    refreshNow: ['Jetzt aktualisieren', 'Refresh now'],
    filter: ['Filter', 'Filter'],
    folderAUp: ['ORDNER A', 'FOLDER A'],
    folderBUp: ['ORDNER B', 'FOLDER B'],
    filterActions: ['Aktionen filtern', 'Filter actions'],
    reanalyze: ['Neu analysieren', 'Analyze again'],
    synchronize: ['Synchronisieren', 'Synchronize'],
    cancel: ['Abbrechen', 'Cancel'],
    history: ['Verlauf', 'History'],
    searchLog: ['Datei oder Meldung suchen', 'Search file or message'],
    showAsText: ['Als Text anzeigen', 'Show as text'],
    showClearly: ['Übersichtlich anzeigen', 'Show as list'],
    developer: ['Entwickler', 'Developer'],
    connectedTo: ['Verbunden mit', 'Connected to'],
    close: ['Schließen', 'Close'],
    loginFailed: ['Anmeldung fehlgeschlagen.', 'Sign-in failed.'],
    noConnection: ['Keine Verbindung zu Sync Pilot.', 'No connection to Sync Pilot.'],
    pairFailed: ['Koppeln fehlgeschlagen.', 'Pairing failed.'],
    version: ['Version {0}', 'Version {0}'],
    live: ['Live', 'Live'],
    paused: ['Pausiert', 'Paused'],
    autoOn: ['Automatisch aktualisieren ist an – tippen zum Anhalten', 'Automatic refresh is on – tap to pause'],
    autoOff: ['Automatisch aktualisieren ist aus – tippen zum Einschalten', 'Automatic refresh is off – tap to turn it on'],
    all: ['Alle', 'All'],
    scheduled: ['Mit Zeitplan', 'Scheduled'],
    errorsConflicts: ['Fehler / Konflikte', 'Errors / conflicts'],
    notRunLately: ['Länger nicht gelaufen', 'Not run for a while'],
    groupX: ['Gruppe {0}', 'Group {0}'],
    withErrors: ['{0} mit Fehler', '{0} with errors'],
    withConflicts: ['{0} mit Konflikten', '{0} with conflicts'],
    neverRun: ['{0} noch nie gelaufen', '{0} never run'],
    jobOne: ['{0} Aufgabe', '{0} job'],
    jobMany: ['{0} Aufgaben', '{0} jobs'],
    allCurrent: ['alle aktuell', 'all up to date'],
    syncing: ['Synchronisiert …', 'Syncing …'],
    analyzing: ['Analysiert …', 'Analyzing …'],
    running: ['Läuft …', 'Running …'],
    disabled: ['Deaktiviert', 'Disabled'],
    showProgress: ['Fortschritt ansehen', 'View progress'],
    analyze: ['Analysieren', 'Analyze'],
    lastRun: ['Zuletzt: {0}', 'Last run: {0}'],
    syncX: ['{0} synchronisieren', 'Sync {0}'],
    noJobs: ['Noch keine Aufgaben. Aufgaben werden in Sync Pilot am PC angelegt.', 'No jobs yet. Jobs are created in Sync Pilot on the PC.'],
    noJobMatches: ['Keine Aufgabe passt zu diesem Filter.', 'No job matches this filter.'],
    noGroup: ['Ohne Gruppe', 'No group'],
    syncGroupX: ['Gruppe {0} synchronisieren', 'Sync group {0}'],
    syncGroup: ['Gruppe synchronisieren', 'Sync group'],
    syncGroupAsk: ['Gruppe {0} synchronisieren?', 'Sync group {0}?'],
    syncGroupHint: ['Alle {0} aktiven Aufgaben nacheinander. Konflikte werden übersprungen; bei auffällig vielen Löschungen wird eine Aufgabe zur Sicherheit nicht ausgeführt.',
                    'All {0} active jobs one after the other. Conflicts are skipped; if there are suspiciously many deletions, a job is not run for safety.'],
    syncNow: ['Jetzt synchronisieren', 'Sync now'],
    toB: ['→ Nach B', '→ To B'],
    toA: ['← Nach A', '← To A'],
    toX: ['Nach {0}', 'To {0}'],
    del: ['Löschen', 'Delete'],
    conflictsSkipped: ['Konflikte & Übersprungen', 'Conflicts & skipped'],
    error: ['Fehler', 'Error'],
    notAnalyzed: ['Noch nicht analysiert.', 'Not analyzed yet.'],
    filesX: ['{0} Dateien', '{0} files'],
    moreEntries: ['… und {0} weitere Einträge (nur am PC sichtbar).', '… and {0} more entries (only visible on the PC).'],
    xOfYActions: ['{0} von {1} Aktionen', '{0} of {1} actions'],
    pleaseWait: ['Bitte warten …', 'Please wait …'],
    actionOne: ['{0} Aktion', '{0} action'],
    actionMany: ['{0} Aktionen', '{0} actions'],
    transferred: ['{0} werden übertragen', '{0} to transfer'],
    noActionsSelected: ['Keine Aktionen ausgewählt', 'No actions selected'],
    nothingToDo: ['Alles aktuell – nichts zu tun', 'Everything up to date – nothing to do'],
    deletions: ['{0} Löschungen', '{0} deletions'],
    conflictsHint: ['{0} Konflikte werden übersprungen – Eintrag antippen zum Entscheiden', '{0} conflicts are skipped – tap an entry to decide'],
    attention: ['Achtung: {0}', 'Attention: {0}'],
    noEntries: ['Keine Einträge.', 'No entries.'],
    changedByYou: ['Von dir geändert', 'Changed by you'],
    copyToB: ['→ Nach B kopieren', '→ Copy to B'],
    copyToA: ['← Nach A kopieren', '← Copy to A'],
    deleteInA: ['In A löschen', 'Delete in A'],
    deleteInB: ['In B löschen', 'Delete in B'],
    skip: ['Überspringen', 'Skip'],
    restoreProposal: ['Vorschlag wiederherstellen', 'Restore proposal'],
    syncAnywayAsk: ['Trotzdem synchronisieren?', 'Sync anyway?'],
    syncAnyway: ['Trotzdem synchronisieren', 'Sync anyway'],
    noRuns: ['Noch keine Läufe.', 'No runs yet.'],
    schedule: ['Zeitplan', 'Schedule'],
    manual: ['Manuell', 'Manual'],
    copiedX: ['{0} kopiert', '{0} copied'],
    deletedX: ['{0} gelöscht', '{0} deleted'],
    errorsX: ['{0} Fehler', '{0} errors'],
    deleted: ['Gelöscht', 'Deleted'],
    renamed: ['Umbenannt', 'Renamed'],
    scriptNotes: ['Skript & Hinweise', 'Script & notes'],
    log: ['Protokoll', 'Log'],
    notFound: ['Nicht gefunden.', 'Not found.'],
    copied: ['Kopiert', 'Copied'],
    conflicts: ['Konflikte', 'Conflicts'],
    errors: ['Fehler', 'Errors'],
    renamedX: ['{0} umbenannt', '{0} renamed'],
    skippedX: ['+ {0} übersprungen', '+ {0} skipped'],
    nothingFound: ['Nichts gefunden.', 'Nothing found.'],
    noErrors: ['Keine Fehler – alles in Ordnung.', 'No errors – everything is fine.'],
    showMore: ['Weitere {0} anzeigen (noch {1})', 'Show {0} more ({1} left)'],
    connLocal: ['Lokal', 'Local']
  };

  function t(key) {
    var a = TEXTS[key];
    var s = a ? a[LANG === 'en' ? 1 : 0] : key;
    for (var i = 1; i < arguments.length; i++) s = s.split('{' + (i - 1) + '}').join(String(arguments[i]));
    return s;
  }
  function quote(x) { return LANG === 'en' ? '“' + x + '”' : '„' + x + '“'; }

  // feste Texte der Seite (data-t: Text, data-t-aria, data-t-title, data-t-ph: Hinweis im Eingabefeld)
  (function () {
    document.documentElement.lang = LANG;
    var each = function (attr, fn) {
      Array.prototype.forEach.call(document.querySelectorAll('[' + attr + ']'), function (e) { fn(e, t(e.getAttribute(attr))); });
    };
    each('data-t', function (e, v) { e.textContent = v; });
    each('data-t-aria', function (e, v) { e.setAttribute('aria-label', v); });
    each('data-t-title', function (e, v) { e.title = v; });
    each('data-t-ph', function (e, v) { e.placeholder = v; });
  })();
  var state = { version: '', jobs: [], analysisJob: null, anVersion: -1, filter: 0, timer: null, items: [], gen: 0 };

  // ---------- Hilfen ----------

  // Meldungszeile im Aussehen der Infozeile im Fenster (Regel „Info- und Statuszeilen › Weboberflächen und Handy-Seiten“):
  // Symbol links, Fläche 8 % und Rand 28 % der Statusfarbe, einzeilig (ganzer Text im Tooltip). kind: ok, info, warn, err.
  // Erfolg verschwindet nach 5 s, danach steht fallback (z. B. der aktuelle Stand als Hinweis) bzw. nichts mehr; Warnungen
  // und Fehler bleiben. Wiederholte Aufrufe mit demselben Erfolgstext (Abfrage alle paar Sekunden) zeigen ihn nicht erneut.
  var notes = {};
  function note(id, text, kind, fallback) {
    var e = $(id), n = notes[id] || (notes[id] = { okText: null, okUntil: 0, timer: null });
    if (kind === 'ok' && text) {
      if (n.okText !== text) {
        n.okText = text;
        n.okUntil = Date.now() + 5000;
        if (n.timer) clearTimeout(n.timer);
        n.timer = setTimeout(function () {
          n.timer = null;
          if (n.okText === text && e.getAttribute('data-kind') === 'ok') paintNote(e, fallback || '', 'info');
        }, 5000);
      }
      if (Date.now() >= n.okUntil) { paintNote(e, fallback || '', 'info'); return; }
    } else if (kind !== 'ok') {
      n.okText = null;
      if (n.timer) { clearTimeout(n.timer); n.timer = null; }
    }
    paintNote(e, text || '', kind || 'info');
  }
  function paintNote(e, text, kind) {
    e.textContent = '';
    e.title = text;
    e.setAttribute('data-kind', kind);
    e.className = 'note note-' + kind;
    e.hidden = !text;
    if (text) e.appendChild(el('span', null, text));
  }

  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text !== undefined && text !== null) e.textContent = text;
    return e;
  }

  var ICONS = {
    pc: '<rect x="3" y="4" width="18" height="12" rx="1.5"/><path d="M8 20h8M12 16v4"/>',
    laptop: '<rect x="5" y="5" width="14" height="10" rx="1.5"/><path d="M3 19h18"/>',
    server: '<rect x="5" y="3" width="14" height="7" rx="1.5"/><rect x="5" y="14" width="14" height="7" rx="1.5"/><path d="M9 6.5h.01M9 17.5h.01"/>',
    nas: '<rect x="4" y="4" width="16" height="16" rx="2"/><path d="M8 9h8M8 13h8M8 17h3"/>',
    usb: '<rect x="8" y="9" width="8" height="12" rx="1.5"/><path d="M10 9V4h4v5M11 6h.01M13 6h.01"/>',
    festplatte: '<rect x="3" y="7" width="18" height="10" rx="2"/><path d="M16 12h.01M7 12h5"/>',
    web: '<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/>',
    cloud: '<path d="M7 18h10a4 4 0 0 0 .5-8A6 6 0 0 0 6 9.5 4.3 4.3 0 0 0 7 18z"/>',
    smartphone: '<rect x="7" y="3" width="10" height="18" rx="2"/><path d="M11 18h2"/>',
    ordner: '<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>'
  };

  function icon(name) {
    var span = el('span', 'dev');
    var path = Object.prototype.hasOwnProperty.call(ICONS, name) ? ICONS[name] : ICONS.ordner;
    span.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true">' + path + '</svg>';
    return span;
  }

  function api(method, path, body) {
    var opt = { method: method, credentials: 'same-origin', headers: { 'X-Sprache': LANG } };
    if (method !== 'GET') {
      opt.headers['X-Sync-Pilot'] = '1';
      opt.headers['Content-Type'] = 'application/json';
      opt.body = JSON.stringify(body || {});
    }
    return fetch(path, opt).then(function (r) {
      return r.json().catch(function () { return {}; }).then(function (data) {
        if (r.status === 401 && path !== '/api/login' && path !== '/api/pair') { showLogin(); throw new Error('login'); }
        data._status = r.status;
        return data;
      });
    });
  }

  // Jede Navigation erhöht gen; Antworten älterer Abrufe werden verworfen (keine doppelten Abfrageschleifen)
  function stopTimer() { state.gen++; if (state.timer) { clearTimeout(state.timer); state.timer = null; } }
  function later(fn, ms, g) { if (g === state.gen) state.timer = setTimeout(fn, ms); }

  // ---------- Ansichten ----------

  function show(view) {
    ['login', 'jobs', 'analysis', 'history', 'log'].forEach(function (v) { $('view-' + v).hidden = v !== view; });
    $('tabs').hidden = view === 'login';
    $('logout').hidden = view === 'login';
    var tab = view === 'analysis' ? 'jobs' : view === 'log' ? 'history' : view;
    Array.prototype.forEach.call(document.querySelectorAll('#tabs button'), function (b) {
      b.classList.toggle('active', b.getAttribute('data-go') === tab);
    });
    window.scrollTo(0, 0);
    fadeAllChips();
  }

  function route() {
    stopTimer();
    var h = location.hash.replace(/^#/, '');
    if (h.indexOf('pair=') === 0) { pair(decodeURIComponent(h.substring(5))); return; }
    if (h.indexOf('a/') === 0) openAnalysis(decodeURIComponent(h.substring(2)));
    else if (h.indexOf('log/') === 0) openLog(decodeURIComponent(h.substring(4)));
    else if (h === 'history') loadHistory();
    else loadJobs();
  }

  function go(hash) {
    if (location.hash === '#' + hash) route();
    else location.hash = hash;
  }

  // ---------- Anmeldung ----------

  function showLogin() {
    stopTimer();
    show('login');
    // Hinweis nur über unverschlüsseltes HTTP (Regel „Weboberflächen: HTTP im Heimnetz“)
    $('login-http').hidden = location.protocol !== 'http:';
    $('pw').value = '';
    setTimeout(function () { $('pw').focus(); }, 50);
  }

  $('login-form').addEventListener('submit', function (e) {
    e.preventDefault();
    note('login-error', '');
    api('POST', '/api/login', { password: $('pw').value }).then(function (d) {
      if (d._status !== 200) { note('login-error', d.error || t('loginFailed'), 'err'); return; }
      route();
    }).catch(function () { note('login-error', t('noConnection'), 'err'); });
  });

  // Gekoppelt über den QR-Code aus Sync Pilot: Einmal-Code gegen Anmeldung tauschen, Code aus der Adresse entfernen
  function pair(code) {
    history.replaceState(null, '', location.pathname);
    api('POST', '/api/pair', { code: code }).then(function (d) {
      if (d._status !== 200) {
        showLogin();
        note('login-error', d.error || t('pairFailed'), 'err');
        return;
      }
      route();
    }).catch(function () { showLogin(); note('login-error', t('noConnection'), 'err'); });
  }

  $('logout').addEventListener('click', function () {
    api('POST', '/api/logout').then(showLogin, showLogin);
  });

  // ---------- Aufgaben ----------

  function loadJobs() {
    var g = state.gen;
    api('GET', '/api/state').then(function (d) {
      if (g !== state.gen) return;
      state.version = d.version;
      $('version').textContent = t('version', d.version);
      $('info-version').textContent = t('version', d.version);
      if (d.pc) $('info-pc').textContent = d.pc;
      $('copyright').textContent = '© ' + (d.year || new Date().getFullYear()) + ' Günther Schoder';
      state.jobs = d.jobs || [];
      state.groups = d.groups || [];
      state.groupRun = d.groupRun;
      renderGroupRun(d.groupRun);
      renderJobs();
      // nur beim ersten Anzeigen nach oben – beim Aktualisieren bleibt die Bildlaufposition
      if ($('view-jobs').hidden) show('jobs');
      if (state.auto) later(loadJobs, 5000, g);
    }).catch(function (e) { if (e.message !== 'login' && state.auto) later(loadJobs, 5000, g); });
  }

  // Automatisch aktualisieren (Live) an/aus – wird gemerkt; aus: Knopf zum Aktualisieren von Hand
  state.auto = stored('sp-auto', true);
  function updateAutoButton() {
    var b = $('auto-refresh');
    b.setAttribute('aria-pressed', state.auto ? 'true' : 'false');
    b.querySelector('.live-text').textContent = state.auto ? t('live') : t('paused');
    b.title = state.auto ? t('autoOn') : t('autoOff');
    $('refresh-now').hidden = state.auto;
  }
  $('auto-refresh').addEventListener('click', function () {
    state.auto = !state.auto;
    store('sp-auto', state.auto);
    updateAutoButton();
    stopTimer();
    if (state.auto) loadJobs();
  });
  $('refresh-now').addEventListener('click', function () { loadJobs(); });
  updateAutoButton();

  // Filter wie am PC: alle, mit Zeitplan, Fehler/Konflikte, länger als 7 Tage nicht gelaufen
  var JOB_FILTERS = [
    { label: t('all'), test: function () { return true; } },
    { label: t('scheduled'), test: function (j) { return j.sched; } },
    { label: t('errorsConflicts'), test: function (j) { return j.kind === 'err' || j.kind === 'warn'; } },
    { label: t('notRunLately'), test: function (j) { return !j.disabled && (!j.lastTs || j.lastTs < Date.now() - 7 * 864e5); } }
  ];
  var SVG_SYNC = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2.8 8.55H17.75L14.3 5.1M21.2 15.45H5.75l3.45 3.45"/></svg>';
  var SVG_CHEV = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 6l6 6-6 6"/></svg>';

  function stored(key, def) {
    try { var v = localStorage.getItem(key); return v === null ? def : JSON.parse(v); } catch (e) { return def; }
  }
  function store(key, v) { try { localStorage.setItem(key, JSON.stringify(v)); } catch (e) { } }
  state.jobFilter = stored('sp-filter', 0);
  state.collapsed = stored('sp-collapsed', []);

  function base(p) {
    var s = String(p || '').replace(/[\\\/]+$/, '');
    var i = Math.max(s.lastIndexOf('\\'), s.lastIndexOf('/'));
    return i >= 0 && i < s.length - 1 ? s.substring(i + 1) : s;
  }

  function renderJobChips() {
    var box = $('job-chips');
    var keep = box.scrollLeft;
    box.innerHTML = '';
    JOB_FILTERS.forEach(function (f, n) {
      var b = el('button');
      b.type = 'button';
      b.setAttribute('aria-pressed', n === state.jobFilter ? 'true' : 'false');
      b.appendChild(document.createTextNode(f.label));
      var cnt = state.jobs.filter(f.test).length;
      // "Fehler / Konflikte": Zähler rot bei Fehlern, orange bei nur Konflikten
      var alert = n === 2 && cnt > 0 ? (state.jobs.some(function (j) { return j.kind === 'err'; }) ? ' err' : ' warn') : '';
      b.appendChild(el('span', 'n' + alert, String(cnt)));
      b.addEventListener('click', function () { state.jobFilter = n; store('sp-filter', n); renderJobs(); });
      box.appendChild(b);
    });
    box.scrollLeft = keep;
  }

  function renderGroupRun(gr) {
    var box = $('group-run');
    if (!gr || !gr.status) { box.hidden = true; return; }
    box.hidden = false;
    box.innerHTML = '';
    var gt = el('div', 'grtext');
    gt.appendChild(el('div', 'name', t('groupX', quote(gr.group))));
    gt.appendChild(el('div', 'meta' + (!gr.busy && gr.bad ? ' bad' : ''), gr.status));
    box.appendChild(gt);
    if (gr.busy) {
      var c = el('button', 'btn', t('cancel'));
      c.type = 'button';
      c.addEventListener('click', function () { c.disabled = true; api('POST', '/api/group/cancel').catch(function () {}); });
      box.appendChild(c);
    }
  }

  function groupInfo(js) {
    var err = 0, warn = 0, never = 0;
    js.forEach(function (j) {
      if (j.kind === 'err') err++;
      else if (j.kind === 'warn') warn++;
      if (!j.lastTs && !j.disabled) never++;
    });
    var parts = [];
    if (err) parts.push(t('withErrors', err));
    if (warn) parts.push(t('withConflicts', warn));
    if (never) parts.push(t('neverRun', never));
    return t(js.length === 1 ? 'jobOne' : 'jobMany', js.length) + ' · ' + (parts.length ? parts.join(', ') : t('allCurrent'));
  }

  // Verbindung vorne in der Zeile (wie in der Übersicht am PC): grauer Umriss, verschlüsselt mit Schloss,
  // unverschlüsseltes FTP mit offenem Schloss in Warnfarbe
  var LOCK = '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/></svg>';
  var UNLOCK = '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V8a4 4 0 0 1 7.5-2"/></svg>';
  function connBadge(k) {
    var label = { smb: 'SMB', ftps: 'FTPS', sftp: 'SFTP', ftp: 'FTP' }[k] || t('connLocal');
    var b = el('span', 'conn' + (k === 'ftp' ? ' plain' : ''));
    b.appendChild(document.createTextNode(label));
    // Schloss immer hinter dem Namen: verschlüsselt grau, unverschlüsseltes FTP offen in Warnfarbe
    if (k === 'ftps' || k === 'sftp') { var l = el('span', 'lock'); l.innerHTML = LOCK; b.appendChild(l); }
    if (k === 'ftp') { var u = el('span', 'warnlock'); u.innerHTML = UNLOCK; b.appendChild(u); }
    return b;
  }
  function jobRow(j) {
    var row = el('div', 'jrow' + (j.disabled ? ' off' : ''));
    var main = el('button', 'jmain');
    main.type = 'button';
    var running = j.busy || j.running;
    main.appendChild(el('span', 'dot ' + (running ? 'busy' : j.disabled ? 'none' : j.kind)));
    var txt = el('span', 'jtext');
    txt.appendChild(el('span', 'name', j.name));
    var sides = j.named ? j.nameA + (j.mode === 'Abgleichen' ? ' ⇄ ' : ' → ') + j.nameB
                        : base(j.a) + (j.mode === 'Abgleichen' ? ' ⇄ ' : ' → ') + base(j.b);
    var st = running ? (j.busy ? (j.phase === 'sync' ? t('syncing') : t('analyzing')) : t('running'))
           : j.disabled ? t('disabled') : (j.kind === 'err' || j.kind === 'warn') ? j.status : j.last;
    var sub = el('span', 'sub' + (!running && (j.kind === 'err' || j.kind === 'warn') ? ' ' + j.kind : ''));
    sub.appendChild(connBadge(j.conn));
    sub.appendChild(document.createTextNode(sides + ' · ' + st));
    txt.appendChild(sub);
    main.appendChild(txt);
    main.addEventListener('click', function () {
      var btns = j.busy ? [[t('showProgress'), function () { go('a/' + j.id); }, true]]
        : [[t('analyze'), function () { start(j.id, false); }, true]];
      if (!j.busy && !j.disabled) btns.push([t('synchronize'), function () { start(j.id, true); }]);
      sheet(j.name, j.a + (j.mode === 'Abgleichen' ? '  ⇄  ' : '  →  ') + j.b + '\n' + j.modeText + ' · ' + j.schedule + ' · ' + t('lastRun', j.last), btns);
    });
    row.appendChild(main);
    var s = el('button', 'icon-btn jsync');
    s.type = 'button';
    s.innerHTML = SVG_SYNC;
    s.setAttribute('aria-label', t('syncX', j.name));
    s.title = t('synchronize');
    if (j.busy || j.running || j.disabled) s.disabled = true;
    s.addEventListener('click', function () { start(j.id, true); });
    row.appendChild(s);
    return row;
  }

  // Erst fertig aufbauen, dann auf einmal tauschen – sonst wird die Seite kurz leer und springt nach oben
  function renderJobs() {
    var frag = document.createDocumentFragment();
    buildJobs(frag);
    var list = $('jobs');
    list.textContent = '';
    list.appendChild(frag);
  }

  function buildJobs(box) {
    if (!state.jobs.length) {
      $('job-chips').hidden = true;
      box.appendChild(el('div', 'card empty muted', t('noJobs')));
      return;
    }
    $('job-chips').hidden = false;
    renderJobChips();
    var f = JOB_FILTERS[state.jobFilter] || JOB_FILTERS[0];
    var shown = state.jobs.filter(f.test);
    if (!shown.length) {
      box.appendChild(el('div', 'card empty muted', t('noJobMatches')));
      return;
    }
    // Aufgaben und Gruppen in der eigenen Reihenfolge wie im Programm (die Liste kommt schon so vom Server)
    var grouped = state.jobs.some(function (j) { return j.group; });
    if (!grouped) {
      var all = el('div', 'card group');
      shown.forEach(function (j) { all.appendChild(jobRow(j)); });
      box.appendChild(all);
      return;
    }
    var names = [];
    shown.forEach(function (j) { if (names.indexOf(j.group) < 0) names.push(j.group); });
    var order = state.groups || [];
    names.sort(function (a, b) {
      var ia = order.indexOf(a), ib = order.indexOf(b);
      if (ia >= 0 && ib >= 0) return ia - ib;
      if (ia >= 0) return -1;
      if (ib >= 0) return 1;
      if (!a) return 1;
      if (!b) return -1;
      return a.localeCompare(b, LANG, { sensitivity: 'base' });
    });
    names.forEach(function (g) {
      var js = shown.filter(function (j) { return j.group === g; });
      var label = g || t('noGroup');
      var closed = state.collapsed.indexOf(label) >= 0;
      var card = el('section', 'card group' + (closed ? ' closed' : ''));
      var head = el('div', 'ghead');
      var tog = el('button', 'gtoggle');
      tog.type = 'button';
      tog.setAttribute('aria-expanded', closed ? 'false' : 'true');
      var chev = el('span', 'chev');
      chev.innerHTML = SVG_CHEV;
      tog.appendChild(chev);
      var tt = el('span', 'jtext');
      tt.appendChild(el('span', 'name', label));
      tt.appendChild(el('span', 'sub', groupInfo(state.jobs.filter(function (j) { return j.group === g; }))));
      tog.appendChild(tt);
      tog.addEventListener('click', function () {
        var i = state.collapsed.indexOf(label);
        if (i >= 0) state.collapsed.splice(i, 1); else state.collapsed.push(label);
        store('sp-collapsed', state.collapsed);
        renderJobs();
      });
      head.appendChild(tog);
      var active = state.jobs.filter(function (j) { return j.group === g && !j.disabled; }).length;
      var s = el('button', 'icon-btn gsync');
      s.type = 'button';
      s.innerHTML = SVG_SYNC;
      s.setAttribute('aria-label', t('syncGroupX', label));
      s.title = t('syncGroup');
      if (!active || (state.groupRun && state.groupRun.busy)) s.disabled = true;
      s.addEventListener('click', function () {
        sheet(t('syncGroupAsk', quote(label)),
          t('syncGroupHint', active),
          [[t('syncNow'), function () {
            api('POST', '/api/group/sync', { group: g }).then(function (d) { state.groupRun = d; renderGroupRun(d); renderJobs(); })
              .catch(function () {});
          }, true]]);
      });
      head.appendChild(s);
      card.appendChild(head);
      if (!closed) js.forEach(function (j) { card.appendChild(jobRow(j)); });
      box.appendChild(card);
    });
  }

  function start(id, sync) {
    stopTimer();
    api('POST', '/api/jobs/' + encodeURIComponent(id) + '/analyze', { sync: sync }).then(function () { go('a/' + id); }).catch(function () {});
  }

  // ---------- Analyse ----------

  // eigene Bezeichnungen der Ordner (z. B. "PC" und "NAS") statt A und B
  function sd(text) {
    var na = state.nameA || 'A', nb = state.nameB || 'B';
    return String(text).replace(/(^|[^\w\\:])([AB])(?![\w:])/g, function (m, pre, x) { return pre + (x === 'A' ? na : nb); });
  }

  var FILTERS = [
    { label: t('all'), test: function () { return true; } },
    { label: t('toB'), test: function (i) { return i.chosen === 'NachB'; } },
    { label: t('toA'), test: function (i) { return i.chosen === 'NachA'; } },
    { label: t('del'), test: function (i) { return i.chosen === 'LoeschenA' || i.chosen === 'LoeschenB'; } },
    { label: t('conflictsSkipped'), test: function (i) { return i.chosen === 'Konflikt' || i.chosen === 'Keine'; } }
  ];

  function openAnalysis(id) {
    if (state.analysisJob !== id) {
      state.analysisJob = id; state.anVersion = -1; state.filter = 0; state.items = [];
      ['an-name', 'an-a', 'an-b', 'an-sa', 'an-sb', 'an-sum1', 'an-sum2', 'an-more'].forEach(function (x) { $(x).textContent = ''; });
      note('an-status', '');
      $('an-items').innerHTML = '';
      $('an-filter').innerHTML = '';
    }
    show('analysis');
    pollAnalysis();
  }

  function pollAnalysis() {
    var id = state.analysisJob, g = state.gen;
    api('GET', '/api/jobs/' + encodeURIComponent(id) + '/analysis').then(function (d) {
      if (g !== state.gen) return;
      if (d._status !== 200) { note('an-status', d.error || t('error'), 'err'); return; }
      renderAnalysis(d);
      var busy = d.phase === 'analyse' || d.phase === 'sync';
      later(pollAnalysis, busy ? 800 : 4000, g);
    }).catch(function (e) { if (e.message !== 'login') later(pollAnalysis, 3000, g); });
  }

  function renderAnalysis(d) {
    var busy = d.phase === 'analyse' || d.phase === 'sync';
    $('an-name').textContent = d.name;
    state.nameA = d.nameA || 'A';
    state.nameB = d.nameB || 'B';
    var status = d.error ? d.error : d.status;
    var plain = status || (d.phase === 'leer' ? t('notAnalyzed') : '');
    if (d.error) note('an-status', d.error, 'err');
    else if (d.result && !busy) note('an-status', d.result + (status ? ' · ' + status : ''), d.resultBad ? 'err' : d.stale ? 'warn' : 'ok', plain);
    else note('an-status', plain, d.stale ? 'warn' : 'info');
    $('an-a').textContent = d.a;
    $('an-b').textContent = d.b;
    $('an-mode').textContent = d.modeText;
    $('an-sa').textContent = d.filesA !== undefined ? t('filesX', d.filesA.toLocaleString(LOCALE)) + ' · ' + d.sizeA : '';
    $('an-sb').textContent = d.filesB !== undefined ? t('filesX', d.filesB.toLocaleString(LOCALE)) + ' · ' + d.sizeB : '';

    var prog = $('an-progress');
    prog.hidden = !busy;
    prog.classList.toggle('indet', !(d.phase === 'sync' && d.progN > 0));
    $('an-bar').style.width = d.phase === 'sync' && d.progN > 0 ? Math.round(d.progI * 100 / d.progN) + '%' : '';

    $('an-sync').hidden = busy;
    $('an-reanalyze').hidden = busy;
    $('an-cancel').hidden = !busy;
    $('an-sync').disabled = !d.items || !d.active || !!d.stale; // Aufgabe seit der Analyse geändert: erst neu analysieren

    if (d.items && d.version !== state.anVersion) {
      state.anVersion = d.version;
      state.items = d.items;
      renderFilter();
      renderItems();
      $('an-more').textContent = d.more > 0 ? t('moreEntries', d.more) : '';
    } else if (!d.items) {
      state.items = [];
      $('an-filter').innerHTML = '';
      $('an-items').innerHTML = '';
      $('an-more').textContent = '';
    }

    if (busy) {
      $('an-sum1').textContent = d.phase === 'sync' && d.progN > 0 ? t('xOfYActions', d.progI, d.progN) : t('pleaseWait');
      $('an-sum2').textContent = '';
    } else if (d.items) {
      $('an-sum1').textContent = d.active ? t(d.active === 1 ? 'actionOne' : 'actionMany', d.active) + ' · ' + t('transferred', d.transfer)
                                          : (d.items.length ? t('noActionsSelected') : t('nothingToDo'));
      var hints = [];
      if (d.deletes) hints.push(t('deletions', d.deletes));
      if (d.conflicts) hints.push(t('conflictsHint', d.conflicts));
      if (d.warn) hints.push(t('attention', d.warn));
      $('an-sum2').textContent = hints.join(' · ');
    } else {
      $('an-sum1').textContent = '';
      $('an-sum2').textContent = '';
    }
  }

  function renderFilter() {
    var box = $('an-filter');
    box.innerHTML = '';
    FILTERS.forEach(function (f, n) {
      var b = el('button');
      b.type = 'button';
      b.setAttribute('aria-pressed', n === state.filter ? 'true' : 'false');
      b.appendChild(document.createTextNode(sd(f.label)));
      b.appendChild(el('span', 'n', String(state.items.filter(f.test).length)));
      b.addEventListener('click', function () { state.filter = n; renderFilter(); renderItems(); });
      box.appendChild(b);
    });
  }

  function renderItems() {
    var box = $('an-items');
    box.innerHTML = '';
    var list = state.items.filter(FILTERS[state.filter].test);
    if (!list.length) { box.appendChild(el('div', 'card empty muted', t('noEntries'))); return; }
    list.slice(0, 1500).forEach(function (it) {
      var b = el('button', 'item' + (it.chosen !== it.proposed ? ' changed' : ''));
      b.type = 'button';
      b.appendChild(el('span', 'chip ' + it.chosen, it.label));
      b.appendChild(el('span', 'rel', it.rel));
      b.appendChild(el('span', 'sub', (it.chosen !== it.proposed ? t('changedByYou') + ' · ' : '') + it.reason + ' · ' + it.size + ' · ' + state.nameA + ': ' + it.ta + ' · ' + state.nameB + ': ' + it.tb));
      b.addEventListener('click', function () { chooseSheet(it); });
      box.appendChild(b);
    });
  }

  function chooseSheet(it) {
    var opts = [];
    if (it.hasA) opts.push(['NachB', sd(t('copyToB'))]);
    if (it.hasB) opts.push(['NachA', sd(t('copyToA'))]);
    if (it.hasA && !it.noDelA) opts.push(['LoeschenA', sd(t('deleteInA'))]);
    if (it.hasB && !it.noDelB) opts.push(['LoeschenB', sd(t('deleteInB'))]);
    opts.push(['Keine', t('skip')]);
    if (it.chosen !== it.proposed) opts.push(['Vorschlag', t('restoreProposal')]);
    sheet(it.rel, it.reason, opts.map(function (o) {
      return [o[1], function () {
        api('POST', '/api/jobs/' + encodeURIComponent(state.analysisJob) + '/choose', { items: [it.i], rels: [it.rel], action: o[0], rev: state.anVersion }).then(function (d) {
          if (d._status === 200) { state.anVersion = -1; renderAnalysis(d); }
          else { note('an-status', d.error || t('error'), 'err'); state.anVersion = -1; stopTimer(); pollAnalysis(); }
        }).catch(function () {});
      }, o[0] === it.chosen];
    }));
  }

  $('an-sync').addEventListener('click', function () { sync(false); });
  $('an-reanalyze').addEventListener('click', function () {
    api('POST', '/api/jobs/' + encodeURIComponent(state.analysisJob) + '/analyze', { sync: false }).then(function () { stopTimer(); pollAnalysis(); }).catch(function () {});
  });
  $('an-cancel').addEventListener('click', function () {
    api('POST', '/api/jobs/' + encodeURIComponent(state.analysisJob) + '/cancel').catch(function () {});
  });

  // rev: bei „Trotzdem“ der Stand aus der Warnung – hat sich die Liste inzwischen geändert, fragt der Server neu
  function sync(force, rev) {
    api('POST', '/api/jobs/' + encodeURIComponent(state.analysisJob) + '/sync', { force: !!force, rev: force ? rev : state.anVersion }).then(function (d) {
      if (d._status === 409 && d.confirm) {
        // eigene Rückfrage im Design der Seite statt window.confirm; Vorauswahl ist „Schließen“ (riskante Aktion)
        sheet(t('syncAnywayAsk'), d.confirm, [[t('syncAnyway'), function () { sync(true, d.rev); }, false]]);
        $('sheet-close').textContent = t('cancel');
        $('sheet-close').focus();
        return;
      }
      if (d._status !== 200) { note('an-status', d.error || t('error'), 'err'); stopTimer(); pollAnalysis(); return; }
      stopTimer();
      pollAnalysis();
    }).catch(function () {});
  }

  // ---------- Verlauf ----------

  function loadHistory() {
    var g = state.gen;
    api('GET', '/api/history').then(function (d) {
      if (g !== state.gen) return;
      // in ein Fragment bauen und dann tauschen: die Seite springt beim Aktualisieren nicht nach oben
      var box = document.createDocumentFragment();
      var runs = d.runs || [];
      if (!runs.length) box.appendChild(el('div', 'card empty muted', t('noRuns')));
      runs.forEach(function (r) {
        var b = el('button', 'run');
        b.type = 'button';
        b.appendChild(el('span', 'strong', r.job));
        b.appendChild(el('span', 'chip ' + r.kind, r.result.length > 34 ? r.result.substring(0, 33) + '…' : r.result));
        if (r.sides) b.appendChild(el('span', 'side', r.sides));
        b.appendChild(el('span', 'sub', r.when + ' · ' + (r.scheduled ? t('schedule') : t('manual')) + ' · ' + r.duration));
        b.appendChild(el('span', 'sub', t('copiedX', r.copied) + ' · ' + t('deletedX', r.deleted) + (r.errors ? ' · ' + t('errorsX', r.errors) : '')));
        if (r.hasLog) b.addEventListener('click', function () { state.histScroll = window.scrollY; go('log/' + r.key); });
        else b.disabled = true;
        box.appendChild(b);
      });
      var list = $('history');
      list.innerHTML = '';
      list.appendChild(box);
      if ($('view-history').hidden) {
        show('history');
        // zurück aus dem Protokoll: wieder an die Stelle von vorher
        if (state.histScroll) { window.scrollTo(0, state.histScroll); state.histScroll = 0; }
      }
      later(loadHistory, 15000, g);
    }).catch(function (e) { if (e.message !== 'login') later(loadHistory, 15000, g); });
  }

  // Filter wie in der Desktop-Ansicht; Einträge: [Zeit, Art, Plakette, Text, Details, hatDatei]
  var LOG_FILTERS = [t('all'), t('toB'), t('toA'), t('deleted'), t('renamed'), t('conflictsSkipped'), t('error'), t('scriptNotes')];
  var LOG_PAGE = 300;

  function logIn(e, f) {
    var k = e[1];
    switch (f) {
      case 1: return k === 'ToB';
      case 2: return k === 'ToA';
      case 3: return k === 'Delete';
      case 4: return k === 'Rename';
      case 5: return k === 'Conflict' || k === 'Skip';
      case 6: return k === 'Error';
      case 7: return ['Header', 'Script', 'ScriptOut', 'Warn', 'Info', 'Result'].indexOf(k) >= 0;
      default: return k !== 'ScriptOut';
    }
  }

  function logChipClass(k) {
    switch (k) {
      case 'ToB': return 'NachB';
      case 'ToA': return 'NachA';
      case 'Delete': case 'Error': return 'err';
      case 'Conflict': case 'Warn': return 'warn';
      case 'Rename': case 'Result': return 'ok';
      default: return 'none';
    }
  }

  function openLog(key) {
    var g = state.gen;
    api('GET', '/api/log/' + encodeURIComponent(key)).then(function (d) {
      if (g !== state.gen) return;
      var ok = d._status === 200;
      $('log-title').textContent = ok ? d.job : t('log');
      $('log-sub').textContent = ok ? d.when + ' · ' + (d.scheduled ? t('schedule') : t('manual')) + ' · ' + d.duration +
        (d.sideA ? ' · ' + d.sideA + ' → ' + d.sideB : '') : '';
      $('log-text').textContent = ok ? d.text : (d.error || t('notFound'));
      state.log = ok && d.entries ? d : null;
      state.logFilter = 0;
      state.logShown = LOG_PAGE;
      $('log-search').value = '';
      var parsed = !!state.log;
      $('log-sum').hidden = !parsed;
      $('log-search').hidden = !parsed;
      $('log-raw').hidden = !parsed;
      $('log-text').hidden = parsed;
      $('log-raw').textContent = t('showAsText');
      if (parsed) { renderLogSummary(); renderLogChips(); renderLogList(); }
      else { $('log-chips').innerHTML = ''; $('log-list').innerHTML = ''; $('log-more').hidden = true; }
      show('log');
    }).catch(function () {});
  }

  function renderLogSummary() {
    var d = state.log, box = $('log-sum');
    box.innerHTML = '';
    var res = el('div', 'res');
    res.appendChild(el('span', 'chip ' + d.kind, d.result));
    box.appendChild(res);
    if (d.mode) box.appendChild(el('div', 'mode', d.mode));
    var tiles = el('div', 'tiles');
    [[t('copied'), d.copied, d.size, '', 1 + 0],
     [t('deleted'), d.deleted, d.moved ? t('renamedX', d.moved) : '', '', 3],
     [t('conflicts'), d.conflicts, d.skipped ? t('skippedX', d.skipped) : '', d.conflicts ? 'warn' : '', 5],
     [t('errors'), d.errors, '', d.errors ? 'err' : '', 6]].forEach(function (tl) {
      var b = el('button', 'tile' + (tl[3] ? ' ' + tl[3] : ''));
      b.type = 'button';
      b.appendChild(el('div', 'l', tl[0]));
      b.appendChild(el('div', 'v', String(tl[1])));
      if (tl[2]) b.appendChild(el('div', 's', tl[2]));
      b.addEventListener('click', function () {
        var f = tl[4];
        // "Kopiert": die Richtung mit Einträgen wählen
        if (f === 1 && !state.log.entries.some(function (e) { return logIn(e, 1); })) f = 2;
        if (!state.log.entries.some(function (e) { return logIn(e, f); }) && f !== 6) f = 0;
        setLogFilter(f);
      });
      tiles.appendChild(b);
    });
    box.appendChild(tiles);
  }

  function setLogFilter(f) {
    state.logFilter = f;
    state.logShown = LOG_PAGE;
    renderLogChips();
    renderLogList();
  }

  function renderLogChips() {
    var d = state.log, box = $('log-chips');
    box.innerHTML = '';
    LOG_FILTERS.forEach(function (name, i) {
      var n = 0;
      d.entries.forEach(function (e) { if (logIn(e, i)) n++; });
      if (i !== 0 && i !== 6 && n === 0 && state.logFilter !== i) return;
      if (i === 1) name = '→ ' + t('toX', d.sideB);
      if (i === 2) name = '← ' + t('toX', d.sideA);
      var b = el('button', '', name);
      b.type = 'button';
      b.setAttribute('aria-pressed', state.logFilter === i ? 'true' : 'false');
      b.appendChild(el('span', 'n' + (i === 6 && n ? ' err' : ''), String(n)));
      b.addEventListener('click', function () { setLogFilter(i); });
      box.appendChild(b);
      if (state.logFilter === i && i > 0) setTimeout(function () { try { b.scrollIntoView({ block: 'nearest', inline: 'nearest' }); } catch (x) { } }, 0);
    });
  }

  function renderLogList() {
    var d = state.log, q = $('log-search').value.trim().toLowerCase();
    var list = d.entries.filter(function (e) {
      return logIn(e, state.logFilter) && (!q || (e[3] + ' ' + e[4] + ' ' + e[2]).toLowerCase().indexOf(q) >= 0);
    });
    var frag = document.createDocumentFragment();
    list.slice(0, state.logShown).forEach(function (e) {
      var r = el('div', 'lrow' + (e[1] === 'Error' ? ' err' : ''));
      var top = el('div', 'lhead');
      top.appendChild(el('span', 'time', e[0]));
      top.appendChild(el('span', 'chip ' + logChipClass(e[1]), e[2]));
      r.appendChild(top);
      if (e[3]) r.appendChild(el('div', 'p' + (e[5] ? '' : (e[1] === 'Script' || e[1] === 'ScriptOut' ? ' mono' : ' msg')), e[3]));
      if (e[4]) r.appendChild(el('div', 'd', e[4]));
      frag.appendChild(r);
    });
    var box = $('log-list');
    box.innerHTML = '';
    if (!list.length) box.appendChild(el('div', 'lempty', q ? t('nothingFound') : state.logFilter === 6 ? t('noErrors') : t('noEntries')));
    box.appendChild(frag);
    var rest = list.length - state.logShown;
    $('log-more').hidden = rest <= 0;
    $('log-more').textContent = t('showMore', Math.min(rest, LOG_PAGE), rest);
  }

  $('log-more').addEventListener('click', function () { state.logShown += LOG_PAGE; renderLogList(); });
  var logSearchTimer = null;
  $('log-search').addEventListener('input', function () {
    clearTimeout(logSearchTimer);
    logSearchTimer = setTimeout(function () { if (state.log) { state.logShown = LOG_PAGE; renderLogList(); } }, 250);
  });
  $('log-raw').addEventListener('click', function () {
    var raw = $('log-text').hidden;
    $('log-text').hidden = !raw;
    ['log-sum', 'log-chips', 'log-search', 'log-list'].forEach(function (id) { $(id).hidden = raw; });
    $('log-more').hidden = raw || $('log-more').hidden;
    if (!raw && state.log) renderLogList();
    this.textContent = raw ? t('showClearly') : t('showAsText');
  });

  // ---------- Auswahlblatt ----------

  function sheet(title, sub, buttons) {
    $('sheet-close').textContent = t('close');
    $('sheet-title').textContent = title;
    $('sheet-sub').textContent = sub || '';
    var box = $('sheet-buttons');
    box.innerHTML = '';
    buttons.forEach(function (b) {
      var btn = el('button', 'btn' + (b[2] ? ' soft' : ''), b[0]);
      btn.type = 'button';
      btn.addEventListener('click', function () { closeSheet(); if (b[1]) b[1](); });
      box.appendChild(btn);
    });
    $('sheet').hidden = false;
    var first = box.querySelector('button') || $('sheet-close');
    first.focus();
  }

  function closeSheet() { $('sheet').hidden = true; }
  $('sheet-close').addEventListener('click', closeSheet);
  $('sheet').addEventListener('click', function (e) { if (e.target === $('sheet')) closeSheet(); });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') closeSheet(); });

  // Info wie in Wake on LAN: Logo, Version, Entwickler, Website, verbundener PC, Copyright
  function info(on) { $('info').hidden = !on; }
  $('version').addEventListener('click', function () { info(true); });
  $('info-close').addEventListener('click', function () { info(false); });
  $('info').addEventListener('click', function (e) { if (e.target === $('info')) info(false); });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') info(false); });

  // ---------- Start ----------

  Array.prototype.forEach.call(document.querySelectorAll('[data-go]'), function (b) {
    b.addEventListener('click', function () { go(b.getAttribute('data-go')); });
  });
  // Filterleisten: weicher Rand links bzw. rechts, solange es in diese Richtung weitergeht
  function chipFade(box) {
    var max = box.scrollWidth - box.clientWidth;
    box.classList.toggle('fade-l', max > 1 && box.scrollLeft > 1);
    box.classList.toggle('fade-r', max > 1 && box.scrollLeft < max - 1);
  }
  var chipBars = Array.prototype.slice.call(document.querySelectorAll('.chips'));
  chipBars.forEach(function (box) {
    box.addEventListener('scroll', function () { chipFade(box); }, { passive: true });
    if (window.MutationObserver) new MutationObserver(function () { chipFade(box); }).observe(box, { childList: true, subtree: true, characterData: true });
  });
  window.addEventListener('resize', fadeAllChips);
  function fadeAllChips() { if (chipBars) chipBars.forEach(chipFade); }
  window.addEventListener('hashchange', route);
  document.addEventListener('visibilitychange', function () { if (!document.hidden) route(); else stopTimer(); });
  route();
})();