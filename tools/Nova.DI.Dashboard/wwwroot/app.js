(() => {
  'use strict';

  const SERIES = [
    { name: 'Nova Dynamic', label: 'Nova.DI Dynamic (défaut)', color: '--s-dynamic' },
    { name: 'Microsoft', label: 'Microsoft', color: '--s-microsoft' },
    { name: 'Nova Compiled', label: 'Nova.DI Compiled', color: '--s-compiled' },
    { name: 'Nova Runtime', label: 'Nova.DI Runtime', color: '--s-runtime' }
  ];

  const SAFETY_COLUMNS = [
    { name: 'Microsoft', label: 'Microsoft', hint: 'options par défaut (production)' },
    { name: 'Microsoft (validated)', label: 'Microsoft validé', hint: 'ValidateOnBuild + ValidateScopes' },
    { name: 'Nova Dynamic', label: 'Nova.DI', hint: 'options par défaut' },
    { name: 'Nova Strict', label: 'Nova.DI Strict', hint: 'ServiceProviderOptions.Strict' }
  ];

  const OUTCOMES = {
    DetectedAtBuild: { level: 'good', label: 'Détecté au démarrage', score: 2, icon: 'check' },
    Handled: { level: 'good', label: 'Géré correctement', score: 2, icon: 'check' },
    Reported: { level: 'warning', label: 'Signalé par l’analyse', score: 1, icon: 'alert' },
    DetectedAtResolution: { level: 'warning', label: 'Détecté à l’exécution', score: 1, icon: 'alert' },
    NotSupported: { level: 'serious', label: 'Non supporté', score: 0, icon: 'minus' },
    SilentBug: { level: 'critical', label: 'Bug silencieux', score: 0, icon: 'cross' },
    ProcessCrash: { level: 'critical', label: 'Bloqué puis tué', score: 0, icon: 'cross' }
  };

  const LEVELS = [
    { key: 'good', label: 'Détecté ou géré', color: '--good', icon: 'check' },
    { key: 'warning', label: 'Détecté tard ou signalé', color: '--warning', icon: 'alert' },
    { key: 'serious', label: 'Non supporté', color: '--serious', icon: 'minus' },
    { key: 'critical', label: 'Bug silencieux ou crash', color: '--critical', icon: 'cross' }
  ];

  const SEVERITY = {
    Error: { level: 'critical', label: 'Erreur', icon: 'cross' },
    Warning: { level: 'warning', label: 'Avertissement', icon: 'alert' },
    Info: { level: 'info', label: 'Info', icon: 'info' }
  };

  const ICONS = {
    check: '<svg viewBox="0 0 16 16" aria-hidden="true"><circle cx="8" cy="8" r="7" fill="currentColor"/><path d="M4.8 8.2 7 10.4l4.2-4.6" stroke="#fff" stroke-width="1.8" fill="none" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    alert: '<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M8 1.2 15.2 14H.8Z" fill="currentColor"/><path d="M8 6v4" stroke="#0b0b0b" stroke-width="1.7" stroke-linecap="round"/><circle cx="8" cy="12" r="1" fill="#0b0b0b"/></svg>',
    minus: '<svg viewBox="0 0 16 16" aria-hidden="true"><circle cx="8" cy="8" r="7" fill="currentColor"/><path d="M4.5 8h7" stroke="#fff" stroke-width="1.8" stroke-linecap="round"/></svg>',
    cross: '<svg viewBox="0 0 16 16" aria-hidden="true"><circle cx="8" cy="8" r="7" fill="currentColor"/><path d="m5.3 5.3 5.4 5.4m0-5.4-5.4 5.4" stroke="#fff" stroke-width="1.8" stroke-linecap="round"/></svg>',
    info: '<svg viewBox="0 0 16 16" aria-hidden="true"><circle cx="8" cy="8" r="7" fill="currentColor"/><path d="M8 7.2v4" stroke="#fff" stroke-width="1.7" stroke-linecap="round"/><circle cx="8" cy="4.8" r="1" fill="#fff"/></svg>'
  };

  const state = {
    snapshot: window.NOVA_SNAPSHOT || null,
    embedded: Boolean(window.NOVA_SNAPSHOT),
    tab: 'synthese',
    metric: 'time',
    hidden: new Set(['Nova Runtime']),
    xray: 0,
    polling: null,
    mermaid: null
  };

  const app = document.getElementById('app');
  const tooltip = document.getElementById('tooltip');
  const number = new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 1 });
  const number2 = new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 2 });
  const integer = new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 0 });
  const dateFormat = new Intl.DateTimeFormat('fr-FR', { dateStyle: 'long', timeStyle: 'short' });

  const escapeHtml = value => String(value ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
  const cssVar = name => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
  const seriesOf = name => SERIES.find(s => s.name === name);
  const html = (strings, ...values) => strings.reduce((out, s, i) => out + s + (i < values.length ? values[i] : ''), '');

  function formatNs(value) {
    if (value == null || Number.isNaN(value)) return '—';
    if (value >= 1_000_000) return `${number2.format(value / 1_000_000)} ms`;
    if (value >= 1000) return `${number2.format(value / 1000)} µs`;
    return `${number.format(value)} ns`;
  }

  function formatBytes(value) {
    if (value == null || Number.isNaN(value)) return '—';
    if (value >= 1024 * 1024) return `${number2.format(value / 1024 / 1024)} Mo`;
    if (value >= 1024) return `${number.format(value / 1024)} Ko`;
    return `${integer.format(value)} o`;
  }

  function formatSpeedup(speedup) {
    if (!Number.isFinite(speedup)) return '—';
    if (speedup >= 1) return `×${number2.format(speedup)} plus rapide`;
    return `×${number2.format(1 / speedup)} plus lent`;
  }

  function chip(level, icon, label) {
    return `<span class="chip ${level}">${ICONS[icon] || ''}${escapeHtml(label)}</span>`;
  }

  function outcomeChip(kind) {
    const outcome = OUTCOMES[kind] || { level: 'plain', label: kind, icon: '' };
    return chip(outcome.level, outcome.icon, outcome.label);
  }

  function showTip(event, content) {
    tooltip.innerHTML = content;
    tooltip.hidden = false;
    const pad = 14;
    const rect = tooltip.getBoundingClientRect();
    let x = event.clientX + pad;
    let y = event.clientY + pad;
    if (x + rect.width > window.innerWidth - 8) x = event.clientX - rect.width - pad;
    if (y + rect.height > window.innerHeight - 8) y = event.clientY - rect.height - pad;
    tooltip.style.left = `${Math.max(8, x)}px`;
    tooltip.style.top = `${Math.max(8, y)}px`;
  }

  function hideTip() {
    tooltip.hidden = true;
  }

  function bindTips(root) {
    root.querySelectorAll('[data-tip]').forEach(node => {
      const content = node.getAttribute('data-tip');
      const group = node.closest('[data-group]');
      node.addEventListener('pointermove', event => {
        showTip(event, content);
        if (group) {
          group.parentElement.classList.add('dim');
          group.classList.add('hovered');
        }
      });
      node.addEventListener('pointerleave', () => {
        hideTip();
        if (group) {
          group.parentElement.classList.remove('dim');
          group.classList.remove('hovered');
        }
      });
    });
  }

  function tipRows(title, rows) {
    return escapeHtml(`<div class="tt-title">${title}</div>` + rows.map(([k, v]) => `<div class="tt-row"><span>${k}</span><b>${v}</b></div>`).join(''));
  }

  function niceMax(value) {
    if (value <= 0) return 1;
    const exponent = Math.pow(10, Math.floor(Math.log10(value)));
    const fraction = value / exponent;
    const nice = fraction <= 1 ? 1 : fraction <= 2 ? 2 : fraction <= 2.5 ? 2.5 : fraction <= 5 ? 5 : 10;
    return nice * exponent;
  }

  function barPath(x, y, width, height, radius) {
    const r = Math.min(radius, width / 2, height / 2);
    if (width <= 0) return '';
    return `M${x},${y} H${x + width - r} Q${x + width},${y} ${x + width},${y + r} V${y + height - r} Q${x + width},${y + height} ${x + width - r},${y + height} H${x} Z`;
  }

  function horizontalBars({ rows, formatter, unitLabel, reference, referenceLabel, width = 520, labelWidth = 150 }) {
    const barHeight = 18;
    const gap = 10;
    const top = 8;
    const bottom = 26;
    const right = 86;
    const plotWidth = width - labelWidth - right;
    const height = top + rows.length * (barHeight + gap) - gap + bottom;
    const max = niceMax(Math.max(...rows.map(r => r.value), reference || 0) * 1.02);
    const x = value => labelWidth + (value / max) * plotWidth;
    const ticks = [0, max / 2, max];
    let svg = `<svg class="chart" viewBox="0 0 ${width} ${height}" role="img" aria-label="${escapeHtml(unitLabel)}">`;
    ticks.forEach(t => {
      svg += `<line class="gridline" x1="${x(t)}" x2="${x(t)}" y1="${top - 4}" y2="${height - bottom + 4}"/>`;
      svg += `<text class="tick" x="${x(t)}" y="${height - 8}" text-anchor="middle">${escapeHtml(formatter(t))}</text>`;
    });
    svg += '<g>';
    rows.forEach((row, i) => {
      const y = top + i * (barHeight + gap);
      const w = Math.max(2, x(row.value) - labelWidth);
      svg += `<g data-group>`;
      svg += `<text x="${labelWidth - 10}" y="${y + barHeight / 2 + 4}" text-anchor="end">${escapeHtml(row.label)}</text>`;
      svg += `<path class="mark" d="${barPath(labelWidth, y, w, barHeight, 4)}" fill="${row.color}"/>`;
      svg += `<text class="value" x="${labelWidth + w + 6}" y="${y + barHeight / 2 + 4}">${escapeHtml(formatter(row.value))}</text>`;
      svg += `<rect class="hit" x="0" y="${y - gap / 2}" width="${width}" height="${barHeight + gap}" data-tip="${row.tip}"/>`;
      svg += '</g>';
    });
    svg += '</g>';
    svg += `<line class="baseline" x1="${labelWidth}" x2="${labelWidth}" y1="${top - 4}" y2="${height - bottom + 4}"/>`;
    if (reference) {
      svg += `<line class="refline" x1="${x(reference)}" x2="${x(reference)}" y1="${top - 6}" y2="${height - bottom + 2}"/>`;
      if (referenceLabel) svg += `<text class="tick" x="${x(reference) + 4}" y="${top - 0}" dy="-2">${escapeHtml(referenceLabel)}</text>`;
    }
    svg += '</svg>';
    return svg;
  }

  function speedupChart(performance) {
    const rows = performance.map(scenario => {
      const ms = scenario.results.find(r => r.contender === 'Microsoft');
      const dyn = scenario.results.find(r => r.contender === 'Nova Dynamic');
      const comp = scenario.results.find(r => r.contender === 'Nova Compiled');
      return {
        title: scenario.title,
        dynamic: ms && dyn ? ms.medianNs / dyn.medianNs : NaN,
        compiled: ms && comp ? ms.medianNs / comp.medianNs : NaN,
        ms, dyn, comp
      };
    });
    const values = rows.flatMap(r => [r.dynamic, r.compiled]).filter(Number.isFinite);
    const limit = Math.max(4, ...values.map(v => Math.max(v, 1 / v)));
    const domain = Math.pow(2, Math.ceil(Math.log2(limit)));
    const width = 600;
    const labelWidth = 140;
    const right = 64;
    const rowHeight = 34;
    const top = 30;
    const bottom = 34;
    const plot = width - labelWidth - right;
    const height = top + rows.length * rowHeight + bottom;
    const x = v => labelWidth + ((Math.log2(v) + Math.log2(domain)) / (2 * Math.log2(domain))) * plot;
    let svg = `<svg class="chart" viewBox="0 0 ${width} ${height}" role="img" aria-label="Vitesse relative à Microsoft par scénario">`;
    for (let p = -Math.log2(domain); p <= Math.log2(domain); p++) {
      const v = Math.pow(2, p);
      const label = p === 0 ? '= Microsoft' : p > 0 ? `×${v}` : `÷${1 / v}`;
      svg += `<line class="${p === 0 ? 'refline' : 'gridline'}" x1="${x(v)}" x2="${x(v)}" y1="${top - 8}" y2="${height - bottom + 4}"/>`;
      svg += `<text class="tick" x="${x(v)}" y="${height - 10}" text-anchor="middle">${label}</text>`;
    }
    svg += `<text class="tick" x="${x(1 / domain)}" y="${top - 14}">← plus lent</text>`;
    svg += `<text class="tick" x="${x(domain)}" y="${top - 14}" text-anchor="end">plus rapide →</text>`;
    svg += '<g>';
    const surface = cssVar('--surface');
    rows.forEach((row, i) => {
      const cy = top + i * rowHeight + rowHeight / 2;
      const tip = tipRows(row.title, [
        ['Microsoft', formatNs(row.ms?.medianNs)],
        ['Nova Dynamic', `${formatNs(row.dyn?.medianNs)} · ${formatSpeedup(row.dynamic)}`],
        ['Nova Compiled', `${formatNs(row.comp?.medianNs)} · ${formatSpeedup(row.compiled)}`]
      ]);
      svg += '<g data-group>';
      svg += `<text x="${labelWidth - 12}" y="${cy + 4}" text-anchor="end">${escapeHtml(row.title)}</text>`;
      if (Number.isFinite(row.dynamic) && Number.isFinite(row.compiled)) {
        svg += `<line class="mark" x1="${x(row.dynamic)}" x2="${x(row.compiled)}" y1="${cy}" y2="${cy}" stroke="${cssVar('--axis')}" stroke-width="2"/>`;
      }
      if (Number.isFinite(row.compiled)) svg += `<circle class="mark" cx="${x(row.compiled)}" cy="${cy}" r="6" fill="var(--s-compiled)" stroke="${surface}" stroke-width="2"/>`;
      if (Number.isFinite(row.dynamic)) svg += `<circle class="mark" cx="${x(row.dynamic)}" cy="${cy}" r="6" fill="var(--s-dynamic)" stroke="${surface}" stroke-width="2"/>`;
      svg += `<text class="value" x="${width - right + 14}" y="${cy + 4}">${escapeHtml(Number.isFinite(row.dynamic) ? (row.dynamic >= 1 ? `×${number2.format(row.dynamic)}` : `÷${number2.format(1 / row.dynamic)}`) : '—')}</text>`;
      svg += `<rect class="hit" x="0" y="${cy - rowHeight / 2}" width="${width}" height="${rowHeight}" data-tip="${tip}"/>`;
      svg += '</g>';
    });
    svg += '</g></svg>';
    return svg;
  }

  function stackedScore(cells) {
    const counts = LEVELS.map(level => ({ ...level, count: cells.filter(c => (OUTCOMES[c.kind] || {}).level === level.key).length }));
    const total = cells.length || 1;
    return counts.filter(c => c.count > 0).map(c => `<span style="width:${(c.count / total) * 100}%;background:var(${c.color})" data-tip="${tipRows(c.label, [['Scénarios', c.count]])}"></span>`).join('');
  }

  function safetyScores(safety) {
    return SAFETY_COLUMNS.map(column => {
      const cells = safety.map(s => s.cells.find(c => c.contender === column.name)).filter(Boolean);
      const score = cells.reduce((sum, c) => sum + ((OUTCOMES[c.kind] || {}).score || 0), 0);
      const good = cells.filter(c => (OUTCOMES[c.kind] || {}).level === 'good').length;
      return { column, cells, score, max: cells.length * 2, good };
    });
  }

  function scoreCard(safety) {
    const scores = safetyScores(safety);
    const legend = LEVELS.map(l => `<span class="legend-item"><span class="swatch" style="background:var(${l.color})"></span>${escapeHtml(l.label)}</span>`).join('');
    const rows = scores.map(s => `
      <div class="score-row">
        <div><b>${escapeHtml(s.column.label)}</b><div class="scenario-desc">${escapeHtml(s.column.hint)}</div></div>
        <div class="bar">${stackedScore(s.cells)}</div>
        <div class="total">${s.good}/${s.cells.length}</div>
      </div>`).join('');
    return html`
      <div class="card">
        <div class="card-head">
          <div><h3>Bilan de robustesse</h3><p>${safety.length} pièges classiques exécutés réellement contre chaque configuration. Le chiffre : scénarios détectés au démarrage ou correctement gérés.</p></div>
        </div>
        <div class="legend" style="margin-bottom:10px">${legend}</div>
        ${rows}
      </div>`;
  }

  function geomean(values) {
    const finite = values.filter(v => Number.isFinite(v) && v > 0);
    if (!finite.length) return NaN;
    return Math.exp(finite.reduce((s, v) => s + Math.log(v), 0) / finite.length);
  }

  function renderSynthese() {
    const snapshot = state.snapshot;
    const report = snapshot.report;
    if (!report) return emptyState();
    const speedups = report.performance.map(s => {
      const ms = s.results.find(r => r.contender === 'Microsoft');
      const nova = s.results.find(r => r.contender === 'Nova Dynamic');
      return ms && nova ? ms.medianNs / nova.medianNs : NaN;
    });
    const mean = geomean(speedups);
    const wins = speedups.filter(v => v >= 1).length;
    const allocationsOk = report.performance.filter(s => {
      const ms = s.results.find(r => r.contender === 'Microsoft');
      const nova = s.results.find(r => r.contender === 'Nova Dynamic');
      return ms && nova && nova.allocatedBytes <= ms.allocatedBytes + 0.5;
    }).length;
    const scores = safetyScores(report.safety);
    const nova = scores.find(s => s.column.name === 'Nova Dynamic');
    const microsoft = scores.find(s => s.column.name === 'Microsoft');
    const msValidated = report.coldStart.find(c => c.contender === 'Microsoft (validated)');
    const novaCold = report.coldStart.find(c => c.contender === 'Nova Dynamic');
    const coldRatio = msValidated && novaCold ? msValidated.buildAndFirstResolveMs / novaCold.buildAndFirstResolveMs : NaN;
    const spec = (snapshot.tests || []).find(t => t.project.includes('Specification'));
    const unit = (snapshot.tests || []).find(t => t.project === 'Nova.DI.Tests');

    const kpis = html`
      <div class="grid kpis">
        <div class="card kpi">
          <div class="label">Vitesse de résolution</div>
          <div class="value">${Number.isFinite(mean) ? (mean >= 1 ? '×' + number2.format(mean) : '÷' + number2.format(1 / mean)) : '—'}</div>
          <div class="hint">moyenne géométrique face à Microsoft, ${wins}/${speedups.length} scénarios à l’avantage de Nova.DI</div>
        </div>
        <div class="card kpi">
          <div class="label">Allocations mémoire</div>
          <div class="value">${allocationsOk}<small>/ ${report.performance.length}</small></div>
          <div class="hint">scénarios où Nova.DI n’alloue pas plus que Microsoft</div>
        </div>
        <div class="card kpi">
          <div class="label">Pièges détectés ou gérés</div>
          <div class="value">${nova ? nova.good : '—'}<small>/ ${report.safety.length}</small></div>
          <div class="hint">contre <b>${microsoft ? microsoft.good : '—'}</b> pour Microsoft avec ses options par défaut</div>
        </div>
        <div class="card kpi">
          <div class="label">Démarrage validé</div>
          <div class="value">${Number.isFinite(coldRatio) ? (coldRatio >= 1 ? '×' + number2.format(coldRatio) : '÷' + number2.format(1 / coldRatio)) : '—'}</div>
          <div class="hint">construction + 1<sup>re</sup> résolution de ${novaCold ? integer.format(novaCold.registrations) : '—'} services, validation incluse, face à Microsoft validé</div>
        </div>
        <div class="card kpi">
          <div class="label">Conformité Microsoft</div>
          <div class="value">${spec ? `${integer.format(spec.passed)}<small>/ ${integer.format(spec.total)}</small>` : '—'}</div>
          <div class="hint">${spec ? 'tests officiels Microsoft.Extensions.DependencyInjection.Specification.Tests' : 'lancez dotnet test --logger trx pour l’afficher'}${unit ? ` · ${integer.format(unit.passed)} tests unitaires` : ''}</div>
        </div>
      </div>`;

    const legend = html`<div class="legend">
      <span class="legend-item"><span class="swatch" style="background:var(--s-dynamic)"></span>Nova.DI Dynamic (défaut)</span>
      <span class="legend-item"><span class="swatch" style="background:var(--s-compiled)"></span>Nova.DI Compiled</span>
      <span class="legend-item"><span class="swatch line"></span>Microsoft = référence</span>
    </div>`;

    return html`
      <div class="section-head">
        <div>
          <h2>Ce que Nova.DI apporte, mesuré</h2>
          <p>Mêmes graphes d’objets, même machine, mesures entrelacées pour neutraliser les variations du processeur. Les pièges de configuration sont réellement exécutés contre chaque container.</p>
        </div>
      </div>
      <div class="stack">
        ${kpis}
        <div class="grid cols-2">
          <div class="card">
            <div class="card-head"><div><h3>Vitesse relative à Microsoft</h3><p>Échelle logarithmique : chaque graduation double la vitesse. À droite de la ligne pointillée, Nova.DI est plus rapide.</p></div></div>
            ${legend}
            ${speedupChart(report.performance)}
          </div>
          ${scoreCard(report.safety)}
        </div>
        ${environmentCard(report)}
      </div>`;
  }

  function environmentCard(report) {
    const env = report.environment;
    const warning = env.isOptimized ? '' : '<p class="note warn" style="margin-top:12px">Ces mesures ont été prises avec une compilation Debug : relancez le tableau de bord avec <code>-c Release</code> pour des chiffres représentatifs.</p>';
    return html`
      <div class="card">
        <div class="card-head"><div><h3>Conditions de mesure</h3></div></div>
        <dl class="kv">
          <dt>Runtime</dt><dd>${escapeHtml(env.runtime)} · ${escapeHtml(env.architecture)} · ${env.processorCount} cœurs</dd>
          <dt>Système</dt><dd>${escapeHtml(env.operatingSystem)}</dd>
          <dt>Versions</dt><dd>Nova.DI ${escapeHtml(env.novaVersion)} · Microsoft.Extensions.DependencyInjection ${escapeHtml(env.microsoftVersion)}</dd>
          <dt>Profil</dt><dd>${report.profile === 'full' ? 'complet' : 'rapide'} · ${number.format(report.durationSeconds)} s · ${dateFormat.format(new Date(env.generatedAt))}</dd>
        </dl>
        ${warning}
      </div>`;
  }

  function emptyState() {
    if (state.embedded) return '<div class="empty"><h2>Aucune mesure</h2><p>Cet export ne contient pas de résultats.</p></div>';
    return html`
      <div class="empty">
        <h2>Aucune mesure pour l’instant</h2>
        <p>Lancez une série de mesures : environ une minute en profil rapide.</p>
        <button class="btn primary" type="button" data-run="quick">Lancer les mesures</button>
      </div>`;
  }

  function renderPerformance() {
    const report = state.snapshot.report;
    if (!report) return emptyState();
    const time = state.metric === 'time';
    const legend = SERIES.map(s => `<button class="legend-item" type="button" data-series="${escapeHtml(s.name)}" aria-pressed="${!state.hidden.has(s.name)}"><span class="swatch" style="background:var(${s.color})"></span>${escapeHtml(s.label)}</button>`).join('')
      + '<span class="legend-item"><span class="swatch line"></span><code>new</code> écrit à la main</span>';
    const cards = report.performance.map(scenario => {
      const rows = SERIES.filter(s => !state.hidden.has(s.name)).map(s => {
        const result = scenario.results.find(r => r.contender === s.name);
        if (!result) return null;
        const value = time ? result.medianNs : result.allocatedBytes;
        return {
          label: s.label.replace('Nova.DI ', 'Nova ').replace(' (défaut)', ''),
          value,
          color: `var(${s.color})`,
          tip: tipRows(`${s.label} · ${scenario.title}`, [
            ['Médiane', formatNs(result.medianNs)],
            ['Minimum', formatNs(result.minNs)],
            ['Écart-type', formatNs(result.stdDevNs)],
            ['Alloué', formatBytes(result.allocatedBytes)],
            ['Face à Microsoft', s.name === 'Microsoft' ? 'référence' : formatSpeedup(1 / result.ratioToMicrosoft)]
          ])
        };
      }).filter(Boolean);
      const reference = time ? scenario.manualNs : scenario.manualBytes;
      const chart = rows.length ? horizontalBars({
        rows,
        formatter: time ? formatNs : formatBytes,
        unitLabel: scenario.title,
        reference: reference || null,
        referenceLabel: reference ? 'new' : null,
        labelWidth: 112,
        width: 380
      }) : '<p class="scenario-desc">Aucune série sélectionnée.</p>';
      return html`
        <div class="card">
          <div class="card-head"><div><h3>${escapeHtml(scenario.title)}</h3><p>${escapeHtml(scenario.description)}</p></div><span class="chip plain">${scenario.nodes} nœud${scenario.nodes > 1 ? 's' : ''}</span></div>
          ${chart}
        </div>`;
    }).join('');

    const tableRows = report.performance.flatMap(scenario => [
      ...scenario.results.map(r => `<tr><td>${escapeHtml(scenario.title)}</td><td><span class="legend-item"><span class="swatch" style="background:var(${seriesOf(r.contender)?.color || '--muted'})"></span>${escapeHtml(r.contender)}</span></td><td class="num">${formatNs(r.medianNs)}</td><td class="num">${formatNs(r.minNs)}</td><td class="num">${formatNs(r.stdDevNs)}</td><td class="num">${formatBytes(r.allocatedBytes)}</td><td class="num">${r.contender === 'Microsoft' ? 'référence' : formatSpeedup(1 / r.ratioToMicrosoft)}</td></tr>`),
      `<tr><td>${escapeHtml(scenario.title)}</td><td><span class="legend-item"><span class="swatch line"></span><code>new</code> manuel</span></td><td class="num">${formatNs(scenario.manualNs)}</td><td class="num">—</td><td class="num">—</td><td class="num">${formatBytes(scenario.manualBytes)}</td><td class="num">plancher</td></tr>`
    ]).join('');

    return html`
      <div class="section-head">
        <div>
          <h2>Performance de résolution</h2>
          <p>Temps médian par opération, mesuré en lots entrelacés après préchauffage. La ligne pointillée est le coût des <code>new</code> écrits à la main : le plancher incompressible.</p>
        </div>
      </div>
      <div class="toolbar">
        <div class="segmented" role="group" aria-label="Mesure">
          <button type="button" data-metric="time" aria-pressed="${time}">Temps</button>
          <button type="button" data-metric="bytes" aria-pressed="${!time}">Allocations</button>
        </div>
        <div class="legend" role="group" aria-label="Séries">${legend}</div>
      </div>
      <div class="grid cols-3">${cards}</div>
      <div class="card" style="margin-top:20px">
        <div class="card-head"><div><h3>Tableau détaillé</h3><p>Toutes les séries, y compris le mode Runtime (interprété, sans compilation).</p></div></div>
        <div class="table-wrap"><table>
          <thead><tr><th>Scénario</th><th>Container</th><th class="num">Médiane</th><th class="num">Min</th><th class="num">Écart-type</th><th class="num">Alloué / op</th><th class="num">Face à Microsoft</th></tr></thead>
          <tbody>${tableRows}</tbody>
        </table></div>
      </div>
      ${benchmarkDotNetSection()}`;
  }

  function benchmarkDotNetSection() {
    const reports = state.snapshot.benchmarkDotNet || [];
    if (!reports.length) {
      return html`
        <div class="card" style="margin-top:20px">
          <div class="card-head"><div><h3>BenchmarkDotNet</h3><p>Pour une mesure de référence (processus isolés, statistiques complètes), lancez la suite BenchmarkDotNet ; ses résultats apparaîtront ici automatiquement.</p></div></div>
          <pre class="code">dotnet run -c Release --project benchmarks/Nova.DI.Benchmarks -- --filter *</pre>
        </div>`;
    }

    return reports.map(report => html`
      <div class="card" style="margin-top:20px">
        <div class="card-head"><div><h3>BenchmarkDotNet · ${escapeHtml(report.source.replace('-report-full-compressed.json', '').replace('-report-full.json', ''))}</h3><p>${escapeHtml(report.runtime || '')} · ${dateFormat.format(new Date(report.generatedAt))}</p></div></div>
        <div class="table-wrap"><table>
          <thead><tr><th>Paramètres</th><th>Méthode</th><th class="num">Moyenne</th><th class="num">Médiane</th><th class="num">Écart-type</th><th class="num">Alloué</th></tr></thead>
          <tbody>${report.rows.map(r => `<tr><td>${escapeHtml(r.parameters)}</td><td>${escapeHtml(r.method)}</td><td class="num">${formatNs(r.meanNs)}</td><td class="num">${formatNs(r.medianNs)}</td><td class="num">${formatNs(r.stdDevNs)}</td><td class="num">${r.allocatedBytes == null ? '—' : formatBytes(r.allocatedBytes)}</td></tr>`).join('')}</tbody>
        </table></div>
      </div>`).join('');
  }

  function coldColor(row) {
    return row.family === 'Microsoft' ? 'var(--s-microsoft)' : `var(${seriesOf(row.contender)?.color || '--s-dynamic'})`;
  }

  function renderDemarrage() {
    const report = state.snapshot.report;
    if (!report) return emptyState();
    const rows = report.coldStart;
    const label = r => r.contender === 'Microsoft (validated)' ? 'Microsoft validé' : r.contender;
    const chart = (field, formatter, scale) => horizontalBars({
      rows: rows.map(r => ({
        label: label(r),
        value: r[field] * scale,
        color: coldColor(r),
        tip: tipRows(label(r), [
          ['Construction', `${number2.format(r.buildMs)} ms`],
          ['Construction + 1re résolution', `${number2.format(r.buildAndFirstResolveMs)} ms`],
          ['Résolution suivante', `${number2.format(r.secondResolveUs)} µs`],
          ['Validation au Build', r.validates ? 'oui' : 'non']
        ])
      })),
      formatter,
      unitLabel: field,
      labelWidth: 140,
      width: 420
    });
    const ms = v => `${number2.format(v)} ms`;
    const us = v => `${number.format(v)} µs`;
    const count = rows[0] ? integer.format(rows[0].registrations) : '—';
    return html`
      <div class="section-head">
        <div>
          <h2>Démarrage et premier appel</h2>
          <p>${count} enregistrements (singletons et transients sur cinq implémentations), puis résolution de l’<code>IEnumerable</code> complet. Microsoft par défaut ne valide rien au démarrage ; toutes les variantes de Nova.DI valident chaque enregistrement.</p>
        </div>
      </div>
      <div class="grid cols-3">
        <div class="card"><div class="card-head"><div><h3>Construction du container</h3><p>BuildServiceProvider(), validation comprise quand elle est active.</p></div></div>${chart('buildMs', ms, 1)}</div>
        <div class="card"><div class="card-head"><div><h3>Construction + première résolution</h3><p>Le coût réel du démarrage d’une application.</p></div></div>${chart('buildAndFirstResolveMs', ms, 1)}</div>
        <div class="card"><div class="card-head"><div><h3>Résolutions suivantes</h3><p>Une fois chaud : ${count} instances par appel.</p></div></div>${chart('secondResolveUs', us, 1)}</div>
      </div>
      <p class="note" style="margin-top:20px">Le mode <b>Compiled</b> compile tout dès le premier appel : il paie ce coût d’un coup. Le mode <b>Dynamic</b> (défaut) commence interprété et ne compile que les services réellement sollicités, en arrière-plan : il démarre aussi vite que l’interpréteur et rejoint ensuite le code compilé.</p>`;
  }

  function renderRobustesse() {
    const report = state.snapshot.report;
    if (!report) return emptyState();
    const head = SAFETY_COLUMNS.map(c => `<th>${escapeHtml(c.label)}<div class="scenario-desc" style="font-weight:400">${escapeHtml(c.hint)}</div></th>`).join('');
    let lastCategory = null;
    const body = report.safety.map(s => {
      const category = s.category !== lastCategory ? `<tr><td colspan="${SAFETY_COLUMNS.length + 1}" class="category" style="padding-top:18px">${escapeHtml(s.category)}</td></tr>` : '';
      lastCategory = s.category;
      const cells = SAFETY_COLUMNS.map(column => {
        const cell = s.cells.find(c => c.contender === column.name);
        if (!cell) return '<td>—</td>';
        const metric = cell.metric != null && s.metricLabel ? `<div class="metric">${integer.format(cell.metric)} ${escapeHtml(s.metricLabel)}</div>` : '';
        const message = cell.message ? `<details class="message"><summary>${escapeHtml(cell.exceptionType || 'Détail')}</summary><pre>${escapeHtml(cell.message)}</pre></details>` : '';
        return `<td>${outcomeChip(cell.kind)}${metric}<div class="summary">${escapeHtml(cell.summary)}</div>${message}</td>`;
      }).join('');
      return `${category}<tr><td class="scenario"><div class="scenario-title">${escapeHtml(s.title)}</div><div class="scenario-desc">${escapeHtml(s.description)}</div><div class="scenario-desc" style="margin-top:4px"><b>Risque :</b> ${escapeHtml(s.impact)}</div></td>${cells}</tr>`;
    }).join('');
    return html`
      <div class="section-head">
        <div>
          <h2>Robustesse face aux erreurs réelles</h2>
          <p>Chaque scénario est exécuté pour de vrai : construction du container, résolutions, destruction des scopes. Les cycles cachés dans des fabriques tournent dans un processus séparé, pour pouvoir observer un éventuel crash sans emporter ce tableau de bord.</p>
        </div>
      </div>
      <div class="stack">
        ${scoreCard(report.safety)}
        <div class="card">
          <div class="table-wrap"><table class="matrix">
            <thead><tr><th>Scénario</th>${head}</tr></thead>
            <tbody>${body}</tbody>
          </table></div>
        </div>
      </div>`;
  }

  function lifetimeBars(lifetimes) {
    const entries = Object.entries(lifetimes || {}).sort((a, b) => b[1] - a[1]);
    if (!entries.length) return '';
    return horizontalBars({
      rows: entries.map(([name, count]) => ({
        label: name,
        value: count,
        color: 'var(--accent)',
        tip: tipRows(name, [['Enregistrements', integer.format(count)]])
      })),
      formatter: v => integer.format(v),
      unitLabel: 'Durées de vie',
      labelWidth: 100,
      width: 420
    });
  }

  function findingsTable(findings) {
    if (!findings.length) return `<p>${chip('good', 'check', 'Aucun problème détecté')}</p>`;
    const counts = ['Error', 'Warning', 'Info'].map(s => ({ s, n: findings.filter(f => f.severity === s).length })).filter(x => x.n);
    const summary = counts.map(x => chip(SEVERITY[x.s].level, SEVERITY[x.s].icon, `${x.n} ${SEVERITY[x.s].label.toLowerCase()}${x.n > 1 && x.s !== 'Info' ? 's' : ''}`)).join(' ');
    const rows = findings.slice(0, 200).map(f => `<tr><td>${chip(SEVERITY[f.severity].level, SEVERITY[f.severity].icon, SEVERITY[f.severity].label)}</td><td><code>${escapeHtml(f.code)}</code></td><td><code>${escapeHtml(f.service)}</code></td><td class="scenario-desc">${escapeHtml(f.message)}</td></tr>`).join('');
    return html`
      <div style="display:flex;gap:6px;flex-wrap:wrap;margin-bottom:10px">${summary}</div>
      <div class="table-wrap" style="max-height:520px;overflow:auto"><table>
        <thead><tr><th>Gravité</th><th>Code</th><th>Service</th><th>Message</th></tr></thead>
        <tbody>${rows}</tbody>
      </table></div>`;
  }

  function treeNode(node) {
    const key = node.key ? ` <span class="chip plain">clé ${escapeHtml(node.key)}</span>` : '';
    const impl = node.implementation && node.implementation !== node.service ? `<span class="impl">→ ${escapeHtml(node.implementation)}</span>` : '';
    const children = node.dependencies.length ? `<ul>${node.dependencies.map(treeNode).join('')}</ul>` : '';
    return `<li><span class="node"><code>${escapeHtml(node.service)}</code>${impl}<span class="lifetime">${escapeHtml(node.lifetime)}</span>${key}</span>${children}</li>`;
  }

  function renderRadiographie() {
    const xrays = [...(state.snapshot.xRay || [])];
    if (state.snapshot.live) xrays.push(state.snapshot.live);
    if (!xrays.length) return '<div class="empty">Aucune radiographie disponible.</div>';
    state.xray = Math.min(state.xray, xrays.length - 1);
    const current = xrays[state.xray];
    const tabs = xrays.map((x, i) => `<button class="btn small" type="button" data-xray="${i}" aria-pressed="${i === state.xray}">${escapeHtml(x.name)}</button>`).join('');
    const s = current.statistics;
    const stat = (label, value, hint) => `<div class="card kpi"><div class="label">${label}</div><div class="value" style="font-size:28px">${value}</div><div class="hint">${hint}</div></div>`;
    const graph = current.mermaid ? html`
      <div class="card">
        <div class="card-head"><div><h3>Graphe des plans de construction</h3><p>Généré par <code>provider.Diagnostics.ExportMermaid()</code>. Couleurs : bleu singleton, violet scoped, orange transient, vert instance.</p></div></div>
        <div class="mermaid-host" id="mermaid-host"><pre class="code">${escapeHtml(current.mermaid)}</pre></div>
      </div>` : '';
    const tree = current.tree ? html`
      <div class="card">
        <div class="card-head"><div><h3>Arbre de dépendances</h3><p><code>provider.Diagnostics.DescribeDependencyTree(typeof(${escapeHtml(current.tree.service)}))</code> · ${current.tree.count} nœuds, profondeur ${current.tree.depth}.</p></div></div>
        <ul class="tree">${treeNode(current.tree)}</ul>
      </div>` : '';
    return html`
      <div class="section-head">
        <div>
          <h2>Radiographie d’un container</h2>
          <p>Ce que Microsoft ne permet pas de voir : statistiques d’exécution, analyse statique (codes NOVA001 à NOVA010), arbre de dépendances et graphe exportable.</p>
        </div>
      </div>
      <div class="subtabs">${tabs}</div>
      <p class="note" style="margin-bottom:16px">${escapeHtml(current.description)}</p>
      <div class="stack">
        <div class="grid kpis">
          ${stat('Enregistrements', integer.format(s.registrations), 'descripteurs dans le container')}
          ${stat('Plans calculés', integer.format(s.plannedCallSites), 'call sites en cache, réflexion faite une seule fois')}
          ${stat('Services résolus', integer.format(s.resolvedServiceTypes), `dont ${integer.format(s.compiledServiceTypes)} compilés en code natif`)}
          ${stat('Scopes', integer.format(s.scopesCreated), `${integer.format(s.scopesDisposed)} détruits`)}
          ${stat('Fuites racine', integer.format(s.rootDisposableTransients), 'transients jetables gardés par la racine')}
        </div>
        <div class="grid cols-2">
          <div class="card"><div class="card-head"><div><h3>Répartition des enregistrements</h3><p>Par durée de vie.</p></div></div>${lifetimeBars(current.lifetimes)}</div>
          <div class="card"><div class="card-head"><div><h3>Analyse statique</h3><p><code>provider.Diagnostics.Analyze()</code>, sans construire aucune instance.</p></div></div>${findingsTable(current.findings)}</div>
        </div>
        ${graph}
        ${tree}
        <details class="card"><summary style="cursor:pointer;font-weight:600">Enregistrements (${current.registrations.length})</summary><pre class="code" style="margin-top:12px">${escapeHtml(current.registrations.join('\n'))}</pre></details>
      </div>`;
  }

  function renderFonctionnalites() {
    const rows = (state.snapshot.features || []);
    let last = null;
    const body = rows.map(r => {
      const category = r.area !== last ? `<tr><td colspan="3" class="category" style="padding-top:18px">${escapeHtml(r.area)}</td></tr>` : '';
      last = r.area;
      const nova = r.advantage ? `${chip('good', 'check', 'Avantage')} <span style="margin-left:4px">${escapeHtml(r.nova)}</span>` : escapeHtml(r.nova);
      return `${category}<tr><td>${escapeHtml(r.feature)}</td><td class="scenario-desc">${escapeHtml(r.microsoft)}</td><td>${nova}</td></tr>`;
    }).join('');
    const advantages = rows.filter(r => r.advantage).length;
    return html`
      <div class="section-head">
        <div>
          <h2>Fonctionnalités</h2>
          <p>Nova.DI reprend tout le contrat de Microsoft.Extensions.DependencyInjection et ajoute ${advantages} capacités qui demandent ailleurs des bibliothèques tierces ou n’existent pas.</p>
        </div>
      </div>
      <div class="card"><div class="table-wrap"><table>
        <thead><tr><th>Capacité</th><th>Microsoft</th><th>Nova.DI</th></tr></thead>
        <tbody>${body}</tbody>
      </table></div></div>`;
  }

  function renderQualite() {
    const tests = state.snapshot.tests || [];
    if (!tests.length) {
      return html`
        <div class="section-head"><div><h2>Qualité</h2><p>Les résultats de tests apparaissent ici dès qu’ils sont produits au format TRX.</p></div></div>
        <div class="card"><pre class="code">dotnet test --logger trx</pre></div>`;
    }

    const cards = tests.map(t => {
      const status = t.failed ? chip('critical', 'cross', `${t.failed} en échec`) : chip('good', 'check', 'Tous verts');
      return html`
        <div class="card">
          <div class="card-head"><div><h3>${escapeHtml(t.project)}</h3><p>${dateFormat.format(new Date(t.runAt))} · ${number2.format(t.durationSeconds)} s</p></div>${status}</div>
          <div class="kpi"><div class="value">${integer.format(t.passed)}<small>/ ${integer.format(t.total)} réussis</small></div></div>
          ${horizontalBars({
            rows: t.groups.slice(0, 14).map(g => ({ label: g.name.replace('Tests', '').replace('Nova', 'Nova '), value: g.total, color: g.passed === g.total ? 'var(--accent)' : 'var(--critical)', tip: tipRows(g.name, [['Tests', integer.format(g.total)], ['Réussis', integer.format(g.passed)]]) })),
            formatter: v => integer.format(v),
            unitLabel: 'Tests par classe',
            labelWidth: 210,
            width: 560
          })}
        </div>`;
    }).join('');

    return html`
      <div class="section-head">
        <div>
          <h2>Qualité</h2>
          <p>Résultats des dernières exécutions de tests (fichiers TRX). La suite <code>Nova.DI.Specification.Tests</code> exécute les tests officiels écrits par l’équipe de Microsoft contre les trois moteurs de Nova.DI, services à clé compris.</p>
        </div>
      </div>
      <div class="grid cols-2">${cards}</div>`;
  }

  const RENDERERS = {
    synthese: renderSynthese,
    performance: renderPerformance,
    demarrage: renderDemarrage,
    robustesse: renderRobustesse,
    radiographie: renderRadiographie,
    fonctionnalites: renderFonctionnalites,
    qualite: renderQualite
  };

  function render() {
    if (!state.snapshot) return;
    document.querySelectorAll('#tabs a').forEach(a => a.classList.toggle('active', a.dataset.tab === state.tab));
    app.innerHTML = (RENDERERS[state.tab] || renderSynthese)();
    bindTips(app);
    app.querySelectorAll('[data-metric]').forEach(b => b.addEventListener('click', () => { state.metric = b.dataset.metric; render(); }));
    app.querySelectorAll('[data-series]').forEach(b => b.addEventListener('click', () => {
      const name = b.dataset.series;
      if (state.hidden.has(name)) state.hidden.delete(name); else state.hidden.add(name);
      render();
    }));
    app.querySelectorAll('[data-xray]').forEach(b => b.addEventListener('click', () => { state.xray = Number(b.dataset.xray); render(); }));
    app.querySelectorAll('[data-run]').forEach(b => b.addEventListener('click', () => startRun(b.dataset.run)));
    renderMermaid();
    renderFooter();
  }

  function renderFooter() {
    const footer = document.getElementById('footer');
    const report = state.snapshot.report;
    const when = report ? dateFormat.format(new Date(report.environment.generatedAt)) : '—';
    footer.textContent = state.embedded
      ? `Export statique · mesures du ${when}`
      : `Mesures du ${when} · les résultats sont enregistrés dans artifacts/dashboard/latest.json`;
  }

  function loadMermaid() {
    if (state.mermaid) return state.mermaid;
    state.mermaid = new Promise((resolve, reject) => {
      const script = document.createElement('script');
      script.src = 'https://cdn.jsdelivr.net/npm/mermaid@10.9.1/dist/mermaid.min.js';
      script.onload = () => resolve(window.mermaid);
      script.onerror = reject;
      document.head.appendChild(script);
    });
    return state.mermaid;
  }

  async function renderMermaid() {
    const host = document.getElementById('mermaid-host');
    if (!host) return;
    const source = host.textContent;
    try {
      const mermaid = await loadMermaid();
      const dark = document.documentElement.dataset.theme === 'dark'
        || (!document.documentElement.dataset.theme && window.matchMedia('(prefers-color-scheme: dark)').matches);
      mermaid.initialize({
        startOnLoad: false,
        theme: 'base',
        securityLevel: 'strict',
        flowchart: { curve: 'basis', htmlLabels: true },
        themeVariables: {
          fontFamily: 'system-ui, -apple-system, Segoe UI, sans-serif',
          fontSize: '13px',
          lineColor: dark ? '#6b6a66' : '#a8a79f',
          background: cssVar('--surface')
        }
      });
      const { svg } = await mermaid.render(`graph-${Date.now()}`, source);
      if (document.getElementById('mermaid-host') === host) host.innerHTML = svg;
    } catch {
      host.insertAdjacentHTML('afterbegin', '<p class="scenario-desc" style="margin-bottom:8px">Rendu graphique indisponible hors ligne : voici la source Mermaid.</p>');
    }
  }

  function setTab(tab) {
    state.tab = RENDERERS[tab] ? tab : 'synthese';
    try { localStorage.setItem('nova-tab', state.tab); } catch { }
    render();
    window.scrollTo({ top: 0 });
  }

  async function loadSnapshot() {
    const response = await fetch('/api/snapshot', { cache: 'no-store' });
    if (!response.ok) throw new Error(`HTTP ${response.status}`);
    state.snapshot = await response.json();
    render();
  }

  function setRunning(running) {
    document.getElementById('run-quick').disabled = running;
    document.getElementById('run-full').disabled = running;
    document.getElementById('runbar').hidden = !running;
  }

  async function startRun(profile) {
    const response = await fetch(`/api/runs?profile=${profile}`, { method: 'POST' });
    if (response.status !== 202 && response.status !== 409) return;
    setRunning(true);
    poll();
  }

  async function poll() {
    clearTimeout(state.polling);
    try {
      const status = await (await fetch('/api/runs/current', { cache: 'no-store' })).json();
      document.getElementById('run-step').textContent = status.step;
      document.getElementById('run-count').textContent = status.total > 1 ? `${status.completed}/${status.total}` : '';
      document.getElementById('run-progress').style.width = `${Math.round((status.completed / Math.max(status.total, 1)) * 100)}%`;
      if (status.state === 'Running') {
        state.polling = setTimeout(poll, 700);
        return;
      }

      setRunning(false);
      if (status.state === 'Failed') {
        document.getElementById('runbar').hidden = false;
        document.getElementById('run-step').textContent = `Échec : ${status.error}`;
      }

      await loadSnapshot();
    } catch {
      state.polling = setTimeout(poll, 1500);
    }
  }

  function applyTheme(theme) {
    if (theme) document.documentElement.dataset.theme = theme;
    else delete document.documentElement.dataset.theme;
  }

  function initTheme() {
    let saved = null;
    try { saved = localStorage.getItem('nova-theme'); } catch { }
    applyTheme(saved);
    document.getElementById('theme').addEventListener('click', () => {
      const current = document.documentElement.dataset.theme
        || (window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light');
      const next = current === 'dark' ? 'light' : 'dark';
      applyTheme(next);
      try { localStorage.setItem('nova-theme', next); } catch { }
      render();
    });
  }

  function init() {
    initTheme();
    let savedTab = null;
    try { savedTab = localStorage.getItem('nova-tab'); } catch { }
    const hash = location.hash.replace('#', '');
    state.tab = RENDERERS[hash] ? hash : (RENDERERS[savedTab] ? savedTab : 'synthese');
    window.addEventListener('hashchange', () => setTab(location.hash.replace('#', '')));
    document.getElementById('run-quick').addEventListener('click', () => startRun('quick'));
    document.getElementById('run-full').addEventListener('click', () => startRun('full'));
    window.addEventListener('scroll', hideTip, { passive: true });

    if (state.embedded) {
      document.querySelector('.actions').querySelectorAll('#run-quick,#run-full,#export').forEach(n => n.remove());
      render();
      return;
    }

    loadSnapshot().catch(error => {
      app.innerHTML = `<div class="empty"><h2>Impossible de charger les résultats</h2><p>${escapeHtml(error.message)}</p></div>`;
    });
    fetch('/api/runs/current', { cache: 'no-store' }).then(r => r.json()).then(status => {
      if (status.state === 'Running') { setRunning(true); poll(); }
    }).catch(() => { });
  }

  init();
})();
