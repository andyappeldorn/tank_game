'use strict';

const STATUS = {
  idea: 'Idea', planned: 'Planned', in_progress: 'In progress',
  testing: 'Testing', blocked: 'Blocked', done: 'Done',
};
const ACTIVE = ['in_progress', 'testing', 'blocked'];
const FIELDS = ['title', 'status', 'owner', 'milestone', 'notes', 'needs'];
const POLL_MS = 2000;
const STALE_MS = 2 * 60 * 60 * 1000;

const $ = id => document.getElementById(id);
const list = $('list'), editor = $('editor'), form = $('form');

let state = null;      // the last good answer from the server
let dragged = null;    // id of the feature being dragged
let editing = null;    // the feature as it was when the editor opened; {} for a new one
const rows = new Map(); // id -> list row, reused so that updates do not disturb focus or open menus
const groups = new Map(); // major task -> its section of the list, reused for the same reason

// All text goes in through textContent, never as HTML.
function el(tag, props = {}, ...children) {
  const node = Object.assign(document.createElement(tag), props);
  node.append(...children);
  return node;
}

function setText(node, text) {
  if (node.textContent !== text) node.textContent = text;
}

function setOptions(select, options, value) {
  const key = JSON.stringify(options);
  if (select.dataset.key !== key) {
    select.replaceChildren(...options.map(([v, text]) => el('option', { value: v, textContent: text })));
    select.dataset.key = key;
  }
  if (select.value !== value) select.value = value;
}

// ---- Server -----------------------------------------------------------------

async function call(method, path, body) {
  try {
    const response = await fetch(path, {
      method,
      headers: body ? { 'Content-Type': 'application/json' } : {},
      body: body && JSON.stringify(body),
      signal: AbortSignal.timeout(8000),
    });
    const data = await response.json();
    return { ok: response.ok, status: response.status, data, error: data.error };
  } catch {
    return { ok: false, status: 0, error: 'The dashboard program is not answering. Start it again with: dotnet run --project tools/dashboard' };
  }
}

// Reads and saves run one at a time, so an old answer can never replace a newer one.
let queue = Promise.resolve();
const enqueue = job => (queue = queue.then(job));

async function refresh() {
  if (dragged) return;
  const result = await call('GET', '/api/features');
  if (dragged) return; // keep the view, and its version, that the drag started from
  if (result.ok) {
    const changed = !state || state.version !== result.data.version;
    state = result.data;
    if (changed) render();
    showProblem(state.problems.length ? 'The list has mistakes that need fixing:\n' + state.problems.join('\n') : '');
  } else {
    showProblem(result.error + (state ? '\nShowing the last version that could be read. Changes cannot be saved until this is fixed.' : ''));
  }
  renderUpdated();
}

function poll() {
  enqueue(refresh).finally(() => setTimeout(poll, POLL_MS));
}

// build() runs when it is this change's turn, so it sees the latest list. It may return null for "nothing to do".
function save(done, build) {
  return enqueue(async () => {
    const request = build();
    if (!request) return { ok: true };
    showMessage('Saving');
    const result = await call(request.method, request.path, { ...request.body, version: state.version });
    if (result.ok) {
      state = result.data;
      render();
      renderUpdated();
      showMessage(done);
      return result;
    }
    if (result.status === 409) {
      result.error = 'The list was changed by someone else just before this, so your change was not saved. The latest list is now shown. Please try again.';
      await refresh();
    } else {
      result.error = 'Not saved. ' + result.error;
    }
    render(); // put controls back to what is really in the file
    showMessage(result.error, true);
    return result;
  });
}

const featurePath = id => '/api/features/' + encodeURIComponent(id);

// ---- Messages ---------------------------------------------------------------

let messageTimer;
function showMessage(text, failed = false) {
  clearTimeout(messageTimer);
  $('message').className = failed ? 'message failed' : 'message';
  $('message').textContent = text;
  messageTimer = setTimeout(() => { $('message').textContent = ''; }, failed ? 12000 : 3000);
}

function showProblem(text) {
  $('problem').hidden = !text;
  setText($('problem'), text);
}

function renderUpdated() {
  if (!state) return;
  const changed = new Date(state.modified);
  const age = Date.now() - changed;
  const units = [['day', 86400000], ['hour', 3600000], ['minute', 60000]];
  const unit = units.find(([, ms]) => age >= ms);
  const ago = unit ? new Intl.RelativeTimeFormat('en').format(-Math.floor(age / unit[1]), unit[0]) : 'just now';
  const when = changed.toLocaleString('en', { dateStyle: 'medium', timeStyle: 'short' });
  const stale = age > STALE_MS && state.features.some(f => ACTIVE.includes(f.status));
  setText($('updated'), `List last changed ${ago} (${when}).` + (stale ? ' The work shown below may be out of date.' : ''));
  $('updated').classList.toggle('stale', stale);
}

// ---- Page -------------------------------------------------------------------

const find = id => state.features.find(f => f.id === id);
const unmet = f => f.status === 'done' ? [] : f.needs.map(id => find(id) ?? { title: id }).filter(n => n.status !== 'done');
const NO_GROUP = 'Not in a major task';
const details = f => [f.milestone || NO_GROUP, f.owner || 'No owner yet'].join(', ');
const nextUp = () => state.features.find(f => f.status === 'planned' && !unmet(f).length);

function visibleFeatures() {
  const milestone = $('filter-milestone').value, status = $('filter-status').value;
  return state.features.filter(f =>
    (milestone === '' || f.milestone === milestone.slice(1)) &&
    (status === '' || f.status === status) &&
    (f.status !== 'done' || status === 'done' || $('show-done').checked));
}

function render() {
  if (!state) return;
  $('add').disabled = false;
  renderNow();
  renderFilters();
  renderList();
}

function renderNow() {
  const active = state.features.filter(f => ACTIVE.includes(f.status));
  if (active.length) {
    $('now').replaceChildren(...active.map(f => el('article', {},
      el('p', { className: 'state ' + f.status, textContent: STATUS[f.status] }),
      el('h3', { textContent: f.title }),
      el('p', { className: 'muted', textContent: details(f) }),
      ...(f.notes ? [el('p', { className: 'notes', textContent: f.notes })] : []))));
    return;
  }
  const next = nextUp();
  $('now').replaceChildren(el('div', { className: 'calm' },
    el('p', { textContent: 'Nothing is being worked on right now.' }),
    el('p', { className: 'muted', textContent: next ? `Next up: ${next.title} (${details(next)})` : 'No planned feature is ready to start.' })));
}

function renderFilters() {
  const milestones = [...new Set(state.features.map(f => f.milestone))];
  const select = $('filter-milestone');
  // "=" marks a real choice, so that "Not in a major task" differs from "All".
  const options = [['', 'All'], ...milestones.filter(Boolean).map(m => ['=' + m, m])];
  if (milestones.includes('')) options.push(['=', NO_GROUP]);
  setOptions(select, options, options.some(([v]) => v === select.value) ? select.value : '');
  $('milestones').replaceChildren(...milestones.filter(Boolean).map(m => el('option', { value: m })));
}

function renderList() {
  const visible = visibleFeatures();
  const next = nextUp();
  const focused = document.activeElement;
  const hadFocus = list.contains(focused);

  const ids = new Set(visible.map(f => f.id));
  for (const [id, row] of rows) {
    if (!ids.has(id)) { row.remove(); rows.delete(id); }
  }
  const names = groupNames(visible);
  names.forEach((name, position) => {
    if (!groups.has(name)) groups.set(name, createGroup(name));
    const group = groups.get(name);
    updateGroup(group, name, position === 0, position === names.length - 1);
    placeAt(list, group, position);
    const members = visible.filter(f => f.milestone === name);
    members.forEach((feature, index) => {
      if (!rows.has(feature.id)) rows.set(feature.id, createRow(feature.id));
      const row = rows.get(feature.id);
      updateRow(row, feature, feature === next, index === 0, index === members.length - 1);
      placeAt(group.parts.items, row, index);
    });
  });
  for (const [name, group] of groups) {
    if (!names.includes(name)) { group.remove(); groups.delete(name); }
  }

  // Moving, removing or disabling an element drops its focus, so put it back nearby.
  if (hadFocus && document.activeElement !== focused || focused?.disabled) {
    const target = focused.isConnected ? focused : $('list-heading');
    (target.disabled ? target.parentElement.querySelector('button:enabled') : target).focus();
  }

  const total = state.features.length;
  setText($('count'), `Showing ${visible.length} of ${total}`);
  const filtered = $('filter-milestone').value !== '' || $('filter-status').value !== '';
  $('filter-hint').hidden = !filtered || !visible.length;
  $('empty').hidden = visible.length > 0;
}

// Major tasks in the order in which they first appear in the list.
const groupNames = features => [...new Set(features.map(f => f.milestone))];

function placeAt(parent, node, index) {
  if (parent.children[index] !== node) parent.insertBefore(node, parent.children[index] ?? null);
}

function createGroup(name) {
  const label = name || NO_GROUP;
  const title = el('span', { textContent: label });
  const toggle = el('button', { type: 'button', className: 'toggle' }, title);
  toggle.setAttribute('aria-expanded', 'true');
  const progress = el('span', { className: 'muted' });
  const up = el('button', { type: 'button', textContent: '\u2191' });
  const down = el('button', { type: 'button', textContent: '\u2193' });
  up.setAttribute('aria-label', `Move all of ${label} up`);
  down.setAttribute('aria-label', `Move all of ${label} down`);
  const add = el('button', { type: 'button', textContent: 'Add task' });
  add.setAttribute('aria-label', `Add a task to ${label}`);
  const items = el('ol');
  const group = el('section', { className: 'group' },
    el('div', { className: 'group-head' }, el('h3', {}, toggle), progress, el('div', { className: 'buttons' }, add, up, down)), items);
  group.setAttribute('aria-label', label);
  group.parts = { toggle, progress, up, down, items };
  toggle.addEventListener('click', () => setOpen(group, items.hidden));
  add.addEventListener('click', () => openEditor(null, name));
  up.addEventListener('click', () => stepGroup(name, -1));
  down.addEventListener('click', () => stepGroup(name, 1));
  return group;
}

function setOpen(group, open) {
  group.parts.items.hidden = !open;
  group.parts.toggle.setAttribute('aria-expanded', String(open));
}

function updateGroup(group, name, isFirst, isLast) {
  const all = state.features.filter(f => f.milestone === name);
  setText(group.parts.progress, `${all.filter(f => f.status === 'done').length} of ${all.length} done`);
  group.parts.up.disabled = isFirst;
  group.parts.down.disabled = isLast;
}

function createRow(id) {
  const handle = el('span', { className: 'handle', draggable: true, title: 'Drag to reorder' });
  handle.setAttribute('aria-hidden', 'true');
  const ns = 'http://www.w3.org/2000/svg';
  const grip = document.createElementNS(ns, 'svg');
  grip.setAttribute('width', '10');
  grip.setAttribute('height', '16');
  for (const [x, y] of [[2, 2], [8, 2], [2, 8], [8, 8], [2, 14], [8, 14]]) {
    const dot = document.createElementNS(ns, 'circle');
    dot.setAttribute('cx', x);
    dot.setAttribute('cy', y);
    dot.setAttribute('r', '1.5');
    grip.append(dot);
  }
  handle.append(grip);

  const title = el('span');
  const badge = el('span', { className: 'next', textContent: 'Next up' });
  const meta = el('p', { className: 'muted' });
  const waiting = el('p', { className: 'waiting' });
  const notes = el('p', { className: 'notes' });
  const status = el('select');
  const up = el('button', { type: 'button', textContent: '\u2191' });
  const down = el('button', { type: 'button', textContent: '\u2193' });
  const edit = el('button', { type: 'button', textContent: 'Edit' });
  const row = el('li', { className: 'row' }, handle,
    el('div', { className: 'main' }, el('h4', {}, title, badge), meta, waiting, notes),
    status, el('div', { className: 'buttons' }, up, down, edit));
  row.dataset.id = id;
  row.parts = { title, badge, meta, waiting, notes, status, up, down, edit };

  status.addEventListener('change', () => {
    const value = status.value;
    save(`Saved. "${find(id)?.title}" is now ${STATUS[value].toLowerCase()}.`,
      () => ({ method: 'PUT', path: featurePath(id), body: { changes: { status: value } } }));
  });
  up.addEventListener('click', () => step(id, -1));
  down.addEventListener('click', () => step(id, 1));
  edit.addEventListener('click', () => openEditor(find(id)));
  handle.addEventListener('dragstart', event => {
    dragged = id;
    event.dataTransfer.effectAllowed = 'move';
    event.dataTransfer.setData('text/plain', id);
    event.dataTransfer.setDragImage(row, 10, 20);
    row.classList.add('dragging');
  });
  handle.addEventListener('dragend', () => {
    dragged = null;
    row.classList.remove('dragging');
    clearDropMarks();
  });
  return row;
}

function updateRow(row, feature, isNext, isFirst, isLast) {
  const p = row.parts;
  row.classList.toggle('done', feature.status === 'done');
  setText(p.title, feature.title);
  p.badge.hidden = !isNext;
  setText(p.meta, feature.owner || 'No owner yet');
  const needs = unmet(feature);
  p.waiting.hidden = !needs.length;
  setText(p.waiting, 'Waiting for: ' + needs.map(n => n.title).join('; '));
  p.notes.hidden = !feature.notes;
  setText(p.notes, feature.notes);
  const options = Object.entries(STATUS);
  if (!STATUS[feature.status]) options.push([feature.status, `Unknown (${feature.status})`]);
  setOptions(p.status, options, feature.status);
  p.up.disabled = isFirst;
  p.down.disabled = isLast;
  p.status.setAttribute('aria-label', `Status of ${feature.title}`);
  p.up.setAttribute('aria-label', `Move ${feature.title} up`);
  p.down.setAttribute('aria-label', `Move ${feature.title} down`);
  p.edit.setAttribute('aria-label', `Edit ${feature.title}`);
}

// ---- Reordering -------------------------------------------------------------

function move(id, target, side) {
  return save('Order saved.', () => target && target !== id
    ? { method: 'POST', path: featurePath(id) + '/move', body: { [side]: target } } : null);
}

function step(id, direction) {
  return save('Order saved.', () => {
    const visible = visibleFeatures().filter(f => f.milestone === find(id)?.milestone);
    const index = visible.findIndex(f => f.id === id);
    const target = index < 0 ? null : visible[index + direction];
    return target && { method: 'POST', path: featurePath(id) + '/move', body: { [direction < 0 ? 'before' : 'after']: target.id } };
  });
}

// Moves a whole major task past its visible neighbor, one feature at a time.
async function stepGroup(name, direction) {
  const names = groupNames(visibleFeatures());
  const other = names[names.indexOf(name) + direction];
  if (other === undefined) return;
  const [moving, target] = direction < 0 ? [name, other] : [other, name];
  for (const id of state.features.filter(f => f.milestone === moving).map(f => f.id)) {
    const result = await save('Order saved.', () => {
      const first = state.features.find(f => f.milestone === target);
      return first && find(id) && { method: 'POST', path: featurePath(id) + '/move', body: { before: first.id } };
    });
    if (!result.ok) return;
  }
}

// Agents follow the order of the file, so a feature that joins a major task is stored right after its last one.
function joinGroup(id) {
  return save('Saved.', () => {
    const last = state.features.findLast(f => f.id !== id && f.milestone === find(id)?.milestone);
    return last && { method: 'POST', path: featurePath(id) + '/move', body: { after: last.id } };
  });
}

// A drag stays within its major task. The editor moves a feature to another one.
const dragItems = () => rows.get(dragged)?.parentElement;
const inDragGroup = event => dragged && dragItems()?.contains(event.target);

function dropPlace(y) {
  const items = dragItems();
  for (const row of items.children) {
    const box = row.getBoundingClientRect();
    if (y < box.top + box.height / 2) return { row, side: 'before' };
  }
  return { row: items.lastElementChild, side: 'after' };
}

function clearDropMarks() {
  for (const row of rows.values()) row.classList.remove('drop-before', 'drop-after');
}

list.addEventListener('dragover', event => {
  clearDropMarks();
  if (!inDragGroup(event)) return;
  event.preventDefault();
  const { row, side } = dropPlace(event.clientY);
  if (row.dataset.id !== dragged) row.classList.add('drop-' + side);
});
list.addEventListener('drop', event => {
  if (!inDragGroup(event)) return;
  event.preventDefault();
  const { row, side } = dropPlace(event.clientY);
  move(dragged, row.dataset.id, side);
});

// ---- Editor -----------------------------------------------------------------

function readForm() {
  const values = {};
  for (const name of FIELDS) {
    values[name] = name === 'needs'
      ? [...$('needs').querySelectorAll('input:checked')].map(box => box.value)
      : form.elements[name].value.trim();
  }
  return values;
}

// Needs are a set here: their order in the file does not matter.
const same = (a, b) => Array.isArray(a) ? JSON.stringify([...a].sort()) === JSON.stringify([...b].sort()) : a.trim() === b.trim();

function fillForm(values) {
  setOptions(form.elements.status, Object.entries(STATUS), values.status);
  const owners = [...new Set([...state.owners, values.owner].filter(Boolean))];
  setOptions(form.elements.owner, [['', 'Not decided'], ...owners.map(o => [o, o])], values.owner);
  form.elements.title.value = values.title;
  form.elements.milestone.value = values.milestone;
  form.elements.notes.value = values.notes;
  $('needs').replaceChildren(...state.features.filter(f => f.id !== editing.id).map(f => el('label', {},
    el('input', { type: 'checkbox', value: f.id, checked: values.needs.includes(f.id) }),
    f.title + (f.status === 'done' ? ' (done)' : ''))));
}

function openEditor(feature, milestone = '') {
  editing = feature ? { ...feature } : { title: '', status: 'idea', owner: '', milestone, notes: '', needs: [] };
  $('editor-heading').textContent = feature ? 'Edit feature' : 'Add feature';
  $('delete').hidden = !feature;
  formError('');
  fillForm(editing);
  editor.showModal();
  form.elements.title.focus();
}

function formError(text) {
  $('form-error').hidden = !text;
  $('form-error').textContent = text;
}

const changedFields = () => {
  const values = readForm();
  return Object.fromEntries(FIELDS.filter(name => !same(values[name], editing[name])).map(name => [name, values[name]]));
};

function setBusy(busy) {
  for (const button of form.querySelectorAll('button')) button.disabled = busy;
}

form.addEventListener('submit', async event => {
  event.preventDefault();
  formError('');
  const changes = changedFields();
  if (!form.elements.title.value.trim()) {
    formError('Please enter a title.');
    form.elements.title.focus();
    return;
  }
  if (editing.id) await saveEdit(changes);
  else await saveNew({ ...changes, milestone: form.elements.milestone.value.trim() });
});

async function saveEdit(changes) {
  // Only fields changed here are sent, so an agent's edits to the other fields stay.
  // When both sides changed the same field, show the other value and let the user decide.
  const latest = find(editing.id);
  if (!latest) {
    formError('This feature was removed from the list while you were editing. Copy any text you want to keep.');
    return;
  }
  const clashes = Object.keys(changes).filter(name => !same(latest[name], editing[name]) && !same(latest[name], changes[name]));
  if (clashes.length) {
    const show = name => name === 'needs' ? latest.needs.map(id => find(id)?.title ?? id).join('; ')
      : name === 'status' ? STATUS[latest.status] ?? latest.status : latest[name];
    formError('Not saved yet. Someone else changed this feature while you were editing:\n'
      + clashes.map(name => `${name}: ${show(name) || '(empty)'}`).join('\n')
      + '\nSave again to use your version, or cancel to keep theirs.');
    editing = { ...latest };
    fillForm({ ...latest, ...changes });
    return;
  }
  if (!Object.keys(changes).length) { editor.close(); return; }
  setBusy(true);
  const id = editing.id;
  const result = await save('Saved.', () => ({ method: 'PUT', path: featurePath(id), body: { changes } }));
  if (result.ok && 'milestone' in changes) await joinGroup(id);
  setBusy(false);
  if (result.ok) editor.close();
  else formError(result.error);
}

async function saveNew(changes) {
  setBusy(true);
  const before = new Set(state.features.map(f => f.id));
  const result = await save('Added.', () => ({ method: 'POST', path: '/api/features', body: { feature: changes } }));
  const added = result.ok && state.features.find(f => !before.has(f.id));
  if (added) await joinGroup(added.id);
  setBusy(false);
  if (!result.ok) { formError(result.error); return; }
  editor.close();
  if (!added) return;
  if (!rows.has(added.id)) {
    $('filter-milestone').value = $('filter-status').value = '';
    $('show-done').checked ||= added.status === 'done';
    renderList();
  }
  setOpen(groups.get(added.milestone), true);
  rows.get(added.id).parts.edit.focus();
}

$('delete').addEventListener('click', async () => {
  const { id, title } = editing;
  if (!confirm(`Delete "${title}" from the list?`)) return;
  setBusy(true);
  const result = await save('Deleted.', () => ({ method: 'DELETE', path: featurePath(id) }));
  setBusy(false);
  if (result.ok) editor.close();
  else formError(result.error);
});

function cancelEditor() {
  if (!Object.keys(changedFields()).length || confirm('Close without saving your changes?')) editor.close();
}
$('cancel').addEventListener('click', cancelEditor);
editor.addEventListener('cancel', event => { event.preventDefault(); cancelEditor(); });

// ---- Start ------------------------------------------------------------------

$('add').addEventListener('click', () => openEditor(null));
setOptions($('filter-status'), [['', 'All'], ...Object.entries(STATUS)], '');
for (const id of ['filter-milestone', 'filter-status', 'show-done']) $(id).addEventListener('change', render);
poll();
