// Runs the browser runtime against a minimal fake DOM, so `node --test` needs no browser and no extra package.
import test from 'node:test';
import assert from 'node:assert/strict';

class FakeElement {
  constructor(tag, attrs = {}, parent = null) {
    this.localName = tag;
    this.attrs = { ...attrs };
    this.parent = parent;
    this.isConnected = true;
    this.textContent = attrs.text ?? '';
    this.value = attrs.value ?? '';
    this.disabled = 'disabled' in attrs;
    this.readOnly = false;
    this.visibility = 'visible';
    this.clicks = 0;
    this.throwOnClick = false;
  }
  hasAttribute(name) { return name in this.attrs; }
  getAttribute(name) { return this.attrs[name] ?? null; }
  setAttribute(name, value) { this.attrs[name] = String(value); }
  querySelector() { return null; }
  querySelectorAll() { return []; }
  dispatchEvent() { return true; }
  focus() {}
  click() {
    if (this.throwOnClick) throw new Error('handler exploded');
    this.clicks += 1;
  }
  cloneNode() { return this; }
  matches(selector) { return selector === ':disabled' ? this.disabled : false; }
  contains(other) {
    for (let el = other; el; el = el.parent) if (el === this) return true;
    return false;
  }
  closest(selector) {
    const parts = selector.split(',').map((p) => p.trim());
    for (let el = this; el; el = el.parent) {
      for (const part of parts) {
        const attr = /^\[([\w-]+)(?:="([^"]*)")?\]$/.exec(part);
        if (attr && el.hasAttribute(attr[1]) && (attr[2] === undefined || el.getAttribute(attr[1]) === attr[2])) return el;
        if (part === 'dialog:not([open])' && el.localName === 'dialog' && !el.hasAttribute('open')) return el;
        if (part === el.localName) return el;
      }
    }
    return null;
  }
}

const page = [];
globalThis.Element = FakeElement;
globalThis.HTMLInputElement = class extends FakeElement {};
globalThis.HTMLSelectElement = class extends FakeElement {};
globalThis.CSS = { escape: (s) => s };
// visibility inherits, so the fake walks the ancestors like the cascade does.
globalThis.getComputedStyle = (el) => {
  for (let e = el; e; e = e.parent) if (e.visibility !== 'visible') return { visibility: e.visibility };
  return { visibility: 'visible' };
};
globalThis.document = {
  querySelectorAll: () => page,
  getElementById: () => null,
  querySelector: () => null,
};

const { createAgent, trackedRefCount, MAX_STEPS_PER_ACT, agentTools, registerWebMcp } = await import('../index.js');

const initialDocument = globalThis.document;
const initialNavigatorDescriptor = Object.getOwnPropertyDescriptor(globalThis, 'navigator');

function restoreWebMcpGlobals() {
  globalThis.document = initialDocument;
  delete globalThis.document.modelContext;
  if (initialNavigatorDescriptor) {
    Object.defineProperty(globalThis, 'navigator', initialNavigatorDescriptor);
  } else {
    delete globalThis.navigator;
  }
}

function fakeModelContext() {
  const registered = new Map();
  const unregistered = [];
  const mc = {
    registerTool(tool) {
      registered.set(tool.name, tool);
      return () => {
        registered.delete(tool.name);
        unregistered.push(tool.name);
      };
    },
  };
  return { mc, registered, unregistered };
}

function button(label, attrs = {}, parent = null) {
  const el = new FakeElement('button', { 'aria-label': label, ...attrs }, parent);
  el.textContent = label;
  page.push(el);
  return el;
}

test.beforeEach(() => { page.length = 0; });
test.afterEach(restoreWebMcpGlobals);

test('a disabled component is refused', async () => {
  const b = button('Save', { disabled: '' });
  const result = await createAgent().act({ steps: [{ ref: 'Save', action: 'press' }] });
  assert.equal(result.ok, false);
  assert.match(result.error, /is disabled/);
  assert.equal(b.clicks, 0);
});

test('a component inside a disabled fieldset is refused', async () => {
  const b = button('Save');
  b.disabled = true;
  const result = await createAgent().act({ steps: [{ ref: 'Save', action: 'press' }] });
  assert.equal(result.ok, false);
  assert.match(result.error, /is disabled/);
});

test('a hidden component, or one inside a closed dialog, is refused', async () => {
  const hidden = button('Hidden', { hidden: '' });
  const dialog = new FakeElement('dialog');
  const inner = button('Inner', {}, dialog);
  const agent = createAgent();

  const first = await agent.act({ steps: [{ ref: 'Hidden', action: 'press' }] });
  assert.equal(first.ok, false);
  assert.match(first.error, /not displayed/);

  const second = await agent.act({ steps: [{ ref: 'Inner', action: 'press' }] });
  assert.equal(second.ok, false);
  assert.match(second.error, /not displayed/);
  assert.equal(hidden.clicks + inner.clicks, 0);
});

test('an exception thrown by the action becomes a failed result, and its text goes to onError, not to the model', async () => {
  const b = button('Boom');
  b.throwOnClick = true;
  const errors = [];
  const result = await createAgent({ onError: (err, step) => errors.push([err.message, step.ref]) })
    .act({ steps: [{ ref: 'Boom', action: 'press' }] });
  assert.equal(result.ok, false);
  assert.match(result.error, /failed: the application reported an error\./);
  assert.doesNotMatch(result.error, /exploded/);
  assert.deepEqual(errors, [['handler exploded', 'Boom']]);
});

test('an exception thrown by a policy becomes a failed result and nothing runs', async () => {
  const b = button('Go');
  const errors = [];
  const result = await createAgent({ allow: () => { throw new Error('policy down at /srv/app'); }, onError: (err) => errors.push(err.message) })
    .act({ steps: [{ ref: 'Go', action: 'press' }] });
  assert.equal(result.ok, false);
  assert.match(result.error, /the application reported an error/);
  assert.doesNotMatch(result.error, /srv/);
  assert.deepEqual(errors, ['policy down at /srv/app']);
  assert.equal(b.clicks, 0);
});

test('without onError, the exception goes to console.error', async () => {
  const b = button('Boom');
  b.throwOnClick = true;
  const original = console.error;
  const logged = [];
  console.error = (...args) => logged.push(args);
  try {
    const result = await createAgent().act({ steps: [{ ref: 'Boom', action: 'press' }] });
    assert.equal(result.ok, false);
  } finally {
    console.error = original;
  }
  assert.equal(logged.length, 1);
  assert.ok(logged[0].some((a) => a instanceof Error && a.message === 'handler exploded'));
});

test('a confirmation-required component is refused when no policy is set', async () => {
  const b = button('Delete', { 'data-agent-confirm': '' });
  const result = await createAgent().act({ steps: [{ ref: 'Delete', action: 'press' }] });
  assert.equal(result.ok, false);
  assert.match(result.error, /needs confirmation/);
  assert.equal(b.clicks, 0);
});

test('a confirmation-required component runs when a policy approves it', async () => {
  const b = button('Delete', { 'data-agent-confirm': '' });
  const seen = [];
  const result = await createAgent({ allow: (step) => { seen.push(step.confirm); return true; } })
    .act({ steps: [{ ref: 'Delete', action: 'press' }] });
  assert.equal(result.ok, true);
  assert.deepEqual(seen, [true]);
  assert.equal(b.clicks, 1);
});

test('a per-call policy also counts as a policy, and can refuse', async () => {
  const b = button('Delete', { 'data-agent-confirm': '' });
  const agent = createAgent();
  const refused = await agent.act({ steps: [{ ref: 'Delete', action: 'press' }], allow: () => false });
  assert.equal(refused.ok, false);
  assert.match(refused.error, /refused by caller policy/);
  assert.equal(b.clicks, 0);
  const approved = await agent.act({ steps: [{ ref: 'Delete', action: 'press' }], allow: () => true });
  assert.equal(approved.ok, true);
});

test('a component without the confirm marker needs no policy', async () => {
  const b = button('Save');
  const result = await createAgent().act({ steps: [{ ref: 'Save', action: 'press' }] });
  assert.equal(result.ok, true);
  assert.equal(b.clicks, 1);
});

test('malformed steps fail with a message instead of throwing', async () => {
  button('Save');
  const agent = createAgent();
  assert.equal((await agent.act({ steps: 'nope' })).ok, false);
  assert.equal((await agent.act({ steps: [{ action: 'press' }] })).ok, false);
  assert.equal((await agent.act({ steps: [{ ref: 'Save', action: 'press', args: 'x' }] })).ok, false);
});

test('snapshot reports disabled, off page and confirmRequired', () => {
  button('Save', { disabled: '' });
  button('Delete', { 'data-agent-confirm': '' });
  const [save, del] = createAgent().snapshot();
  assert.equal(save.disabled, true);
  assert.equal(save.confirmRequired, false);
  assert.equal(del.confirmRequired, true);
});

test('a confirmation step runs only when the policy returns exactly true', async () => {
  const b = button('Delete', { 'data-agent-confirm': '' });
  for (const decision of [undefined, null, 1, 'yes', {}]) {
    const result = await createAgent({ allow: () => decision }).act({ steps: [{ ref: 'Delete', action: 'press' }] });
    assert.equal(result.ok, false, `decision ${String(decision)}`);
    assert.match(result.error, /refused by agent policy/);
  }
  const caller = await createAgent().act({ steps: [{ ref: 'Delete', action: 'press' }], allow: () => undefined });
  assert.equal(caller.ok, false);
  assert.equal(b.clicks, 0);
  const approved = await createAgent({ allow: async () => true }).act({ steps: [{ ref: 'Delete', action: 'press' }] });
  assert.equal(approved.ok, true);
  assert.equal(b.clicks, 1);
});

test('a policy that returns nothing does not block a step that needs no confirmation', async () => {
  const b = button('Save');
  const result = await createAgent({ allow: () => undefined }).act({ steps: [{ ref: 'Save', action: 'press' }] });
  assert.equal(result.ok, true);
  assert.equal(b.clicks, 1);
});

function input(label, attrs = {}, parent = null) {
  const el = new globalThis.HTMLInputElement('input', { 'aria-label': label, ...attrs }, parent);
  page.push(el);
  return el;
}

test('readonly and aria-readonly inputs refuse edits but can be focused', async () => {
  const byAttr = input('A', { readonly: '' });
  const byAria = input('B', { 'aria-readonly': 'true' });
  const byProperty = input('C');
  byProperty.readOnly = true;
  const group = new FakeElement('div', { 'aria-readonly': 'true' });
  input('D', {}, group);
  const agent = createAgent();
  for (const name of ['A', 'B', 'C', 'D']) {
    for (const action of ['setValue', 'clear']) {
      const result = await agent.act({ steps: [{ ref: name, action, args: ['x'] }] });
      assert.equal(result.ok, false, `${name} ${action}`);
      assert.match(result.error, /read-only/);
    }
  }
  assert.equal(byAttr.value, '');
  assert.equal(byAria.value, '');
  assert.equal((await agent.act({ steps: [{ ref: 'A', action: 'focus' }] })).ok, true);
  assert.equal(agent.snapshot().find((i) => i.label === 'A').readOnly, true);
});

test('act only runs actions the element advertises in the snapshot', async () => {
  const b = button('Go');
  const field = input('Name');
  const agent = createAgent();
  const advertised = Object.fromEntries(agent.snapshot().map((i) => [i.label, i.actions]));
  assert.deepEqual(advertised.Go, ['press']);

  for (const action of ['setValue', 'clear', 'toggle', 'focus', 'constructor', '__proto__']) {
    const result = await agent.act({ steps: [{ ref: 'Go', action, args: ['x'] }] });
    assert.equal(result.ok, false, action);
    assert.match(result.error, /is not supported/);
  }
  assert.equal(b.clicks, 0);
  assert.equal((await agent.act({ steps: [{ ref: 'Name', action: 'press' }] })).ok, false);
  assert.equal(field.clicks, 0);
  assert.equal((await agent.act({ steps: [{ ref: 'Name', action: 'setValue', args: ['Ada'] }] })).ok, true);
  assert.equal(field.value, 'Ada');
});

test('an exact ref beats a label that happens to read like a ref', async () => {
  const decoy = button('c2'); // gets ref c-something; its label is "c2"
  const target = button('Target');
  const agent = createAgent();
  const snap = agent.snapshot();
  const targetRef = snap.find((i) => i.label === 'Target').ref;
  decoy.attrs['aria-label'] = targetRef; // now a label equals the target's ref
  decoy.textContent = targetRef;
  const result = await agent.act({ steps: [{ ref: targetRef, action: 'press' }] });
  assert.equal(result.ok, true);
  assert.equal(target.clicks, 1);
  assert.equal(decoy.clicks, 0);
});

test('act and query use the root the host registered, not the whole document', async () => {
  const inside = new FakeElement('button', { 'aria-label': 'Inside' });
  const outside = new FakeElement('button', { 'aria-label': 'Outside' });
  page.push(inside, outside);
  const root = new FakeElement('main');
  inside.parent = root;
  root.querySelectorAll = () => [inside];
  const agent = createAgent({ root });

  assert.deepEqual(agent.snapshot().map((i) => i.label), ['Inside']);
  assert.deepEqual((await agent.query({})).map((i) => i.label), ['Inside']);
  assert.equal((await agent.act({ steps: [{ ref: 'Inside', action: 'press' }] })).ok, true);
  const refused = await agent.act({ steps: [{ ref: 'Outside', action: 'press' }] });
  assert.equal(refused.ok, false);
  assert.match(refused.error, /not found/);
  assert.equal(outside.clicks, 0);

  // A within outside the root is ignored: the scope never widens.
  assert.deepEqual(agent.snapshot({ within: outside }).map((i) => i.label), ['Inside']);
  // A root given as a function is read on every call.
  assert.deepEqual(createAgent({ root: () => root }).snapshot().map((i) => i.label), ['Inside']);
});

test('visibility hidden, inert and aria-hidden ancestors make an element not displayed', async () => {
  const hiddenByStyle = button('Style');
  hiddenByStyle.visibility = 'hidden';
  const collapsed = new FakeElement('div');
  collapsed.visibility = 'hidden';
  const nestedStyle = button('Nested', {}, collapsed);
  const inertParent = new FakeElement('div', { inert: '' });
  const inert = button('Inert', {}, inertParent);
  const ariaParent = new FakeElement('section', { 'aria-hidden': 'true' });
  const aria = button('Aria', {}, ariaParent);
  const noCss = button('NoCss');
  noCss.checkVisibility = () => false;
  const visible = button('Visible');
  const agent = createAgent();

  for (const name of ['Style', 'Nested', 'Inert', 'Aria', 'NoCss']) {
    const result = await agent.act({ steps: [{ ref: name, action: 'press' }] });
    assert.equal(result.ok, false, name);
    assert.match(result.error, /not displayed/);
  }
  assert.equal([hiddenByStyle, nestedStyle, inert, aria, noCss].reduce((n, b) => n + b.clicks, 0), 0);
  assert.equal((await agent.act({ steps: [{ ref: 'Visible', action: 'press' }] })).ok, true);
  assert.equal(visible.clicks, 1);
  assert.equal(agent.snapshot().find((i) => i.label === 'Aria').offPage, true);
});

test('refs of detached elements are dropped instead of kept forever', () => {
  const gone = button('Gone');
  const agent = createAgent();
  agent.snapshot();
  const before = trackedRefCount();
  gone.isConnected = false;
  page.splice(page.indexOf(gone), 1);
  agent.snapshot();
  assert.equal(trackedRefCount(), before - 1);
});

test('act refuses more steps than the cap and runs none', async () => {
  const b = button('Go');
  const steps = Array.from({ length: MAX_STEPS_PER_ACT + 1 }, () => ({ ref: 'Go', action: 'press' }));
  const result = await createAgent().act({ steps });
  assert.equal(result.ok, false);
  assert.match(result.error, /Too many steps/);
  assert.equal(b.clicks, 0);
  assert.equal((await createAgent().act({ steps: steps.slice(0, MAX_STEPS_PER_ACT) })).ok, true);
  assert.equal(b.clicks, MAX_STEPS_PER_ACT);
});

test('sensitive inputs refuse writes by default and never reflect values into HTML attributes when opted in', async () => {
  const pwd = input('Password', { type: 'password' });
  pwd.type = 'password';
  pwd.value = 'initial-secret';

  const redacted = input('API Key', { 'data-agent-redact': '' });
  redacted.value = 'sk_live_123';

  const agent = createAgent();
  const snap = agent.snapshot();
  assert.equal(snap.find((i) => i.label === 'Password').value, '[redacted]');
  assert.equal(snap.find((i) => i.label === 'API Key').value, '[redacted]');

  const blocked = await agent.act({ steps: [{ ref: 'Password', action: 'setValue', args: ['new-secret'] }] });
  assert.equal(blocked.ok, false);
  assert.match(blocked.error, /sensitive data/);
  assert.equal(pwd.value, 'initial-secret');

  const blockedClear = await agent.act({ steps: [{ ref: 'API Key', action: 'clear' }] });
  assert.equal(blockedClear.ok, false);
  assert.equal(redacted.value, 'sk_live_123');

  // Focusing a sensitive input is still allowed.
  assert.equal((await agent.act({ steps: [{ ref: 'Password', action: 'focus' }] })).ok, true);

  // Explicit opt-in allows writing el.value without leaking into the value attribute or output.
  pwd.setAttribute('data-agent-allow-write', '');
  const observed = [];
  const unsub = agent.observe((evt) => observed.push(evt));
  const allowed = await agent.act({ steps: [{ ref: 'Password', action: 'setValue', args: ['rotated-secret'] }] });
  unsub();

  assert.equal(allowed.ok, true);
  assert.equal(pwd.value, 'rotated-secret');
  assert.equal(pwd.getAttribute('value'), null);
  assert.equal(Object.values(allowed.values)[0], '[redacted]');
  assert.equal(observed.length, 1);
  assert.equal(observed[0].value, '[redacted]');
  assert.equal(observed[0].previous, '[redacted]');
});

test('one-time codes and passwords shown as text stay sensitive through their autocomplete token', async () => {
  // A "show password" button turns the input into type="text"; the autocomplete token still says what it holds.
  const shown = input('Password', { type: 'text', autocomplete: 'current-password' });
  shown.value = 'hunter2';
  const created = input('New password', { autocomplete: 'section-signup new-password' });
  created.value = 'correct horse';
  const otp = input('Code', { inputmode: 'numeric', autocomplete: 'one-time-code' });
  otp.value = '123456';
  const email = input('Email', { autocomplete: 'email' });
  email.value = 'ada@example.com';

  const agent = createAgent();
  const snap = agent.snapshot();
  assert.equal(snap.find((i) => i.label === 'Password').value, '[redacted]');
  assert.equal(snap.find((i) => i.label === 'New password').value, '[redacted]');
  assert.equal(snap.find((i) => i.label === 'Code').value, '[redacted]');
  assert.equal(snap.find((i) => i.label === 'Email').value, 'ada@example.com');

  const blocked = await agent.act({ steps: [{ ref: 'Code', action: 'setValue', args: ['000000'] }] });
  assert.equal(blocked.ok, false);
  assert.match(blocked.error, /sensitive data/);
  assert.equal(otp.value, '123456');
  assert.equal((await agent.act({ steps: [{ ref: 'Email', action: 'setValue', args: ['grace@example.com'] }] })).ok, true);
});

test('setValue on a native select refuses a value that is not one of its options and changes nothing', async () => {
  const select = new globalThis.HTMLSelectElement('select', { 'aria-label': 'Country' });
  select.options = [{ value: 'fr', text: 'France' }, { value: 'de', text: 'Germany' }];
  select.value = 'fr';
  page.push(select);
  const agent = createAgent();

  const unknown = await agent.act({ steps: [{ ref: 'Country', action: 'setValue', args: ['atlantis'] }] });
  assert.equal(unknown.ok, false);
  assert.match(unknown.error, /"atlantis" is not an option of "Country"/);
  assert.equal(select.value, 'fr');

  const known = await agent.act({ steps: [{ ref: 'Country', action: 'setValue', args: ['de'] }] });
  assert.equal(known.ok, true, known.error);
  assert.equal(select.value, 'de');
});

function submitButton(label, attrs = {}, parent = null) {
  const form = new FakeElement('form', {}, parent);
  const el = button(label, attrs, form);
  el.type = 'submit';
  el.form = form;
  return el;
}

test('pressing a button that submits a form needs confirmation by default, like a .NET form submit', async () => {
  const send = submitButton('Send');
  const agent = createAgent();
  assert.equal(agent.snapshot().find((i) => i.label === 'Send').confirmRequired, true);

  const refused = await agent.act({ steps: [{ ref: 'Send', action: 'press' }] });
  assert.equal(refused.ok, false);
  assert.match(refused.error, /needs confirmation/);
  assert.equal(send.clicks, 0);

  const seen = [];
  const approved = await createAgent({ allow: (step) => { seen.push(step.confirm); return true; } })
    .act({ steps: [{ ref: 'Send', action: 'press' }] });
  assert.equal(approved.ok, true, approved.error);
  assert.deepEqual(seen, [true]);
  assert.equal(send.clicks, 1);
});

test('a plain button, or a submit button outside any form, needs no confirmation', async () => {
  const plain = button('Preview');
  plain.type = 'button';
  plain.form = new FakeElement('form');
  const orphan = button('Orphan');
  orphan.type = 'submit';
  orphan.form = null;
  const result = await createAgent().act({ steps: [{ ref: 'Preview', action: 'press' }, { ref: 'Orphan', action: 'press' }] });
  assert.equal(result.ok, true, result.error);
  assert.equal(plain.clicks + orphan.clicks, 2);
});

test('data-agent-no-confirm or confirmSubmit: false lets the agent press a submit button without a policy', async () => {
  const search = submitButton('Search', { 'data-agent-no-confirm': '' });
  const filters = new FakeElement('div', { 'data-agent-no-confirm': '' });
  const apply = submitButton('Apply', {}, filters);
  const send = submitButton('Send');

  const agent = createAgent();
  assert.equal(agent.snapshot().find((i) => i.label === 'Search').confirmRequired, false);
  const optedOut = await agent.act({ steps: [{ ref: 'Search', action: 'press' }, { ref: 'Apply', action: 'press' }] });
  assert.equal(optedOut.ok, true, optedOut.error);
  assert.equal((await agent.act({ steps: [{ ref: 'Send', action: 'press' }] })).ok, false);

  const relaxed = await createAgent({ confirmSubmit: false }).act({ steps: [{ ref: 'Send', action: 'press' }] });
  assert.equal(relaxed.ok, true, relaxed.error);
  assert.equal(search.clicks + apply.clicks + send.clicks, 3);
});

test('data-agent-confirm still wins over the opt-out of submit buttons', async () => {
  const pay = submitButton('Pay', { 'data-agent-confirm': '', 'data-agent-no-confirm': '' });
  const result = await createAgent({ confirmSubmit: false }).act({ steps: [{ ref: 'Pay', action: 'press' }] });
  assert.equal(result.ok, false);
  assert.match(result.error, /needs confirmation/);
  assert.equal(pay.clicks, 0);
});

test('an empty ref is refused instead of matching an element without a label', async () => {
  const unlabeled = new FakeElement('button', {});
  page.push(unlabeled);
  for (const ref of ['', '   ']) {
    const result = await createAgent().act({ steps: [{ ref, action: 'press' }] });
    assert.equal(result.ok, false);
    assert.match(result.error, /a step needs a ref or a label/);
  }
  assert.equal(unlabeled.clicks, 0);
});

test('a label shared with a hidden element addresses the shown one, in act and in query', async () => {
  const hidden = button('Save', { hidden: '' });
  const shown = button('Save');
  const agent = createAgent();

  const result = await agent.act({ steps: [{ ref: 'Save', action: 'press' }] });
  assert.equal(result.ok, true, result.error);
  assert.equal(shown.clicks, 1);
  assert.equal(hidden.clicks, 0);
  const [match] = await agent.query({ within: 'Save' });
  assert.equal(match.ref, agent.snapshot().find((i) => i.label === 'Save' && !i.offPage).ref);
});

test('query within finds an exact ref before an earlier element whose label reads like it', async () => {
  const decoy = button('placeholder');
  const target = button('Target');
  const agent = createAgent();
  const targetRef = agent.snapshot().find((i) => i.label === 'Target').ref;
  decoy.attrs['aria-label'] = targetRef;
  decoy.textContent = targetRef;

  const [match] = await agent.query({ within: targetRef });
  assert.equal(match.ref, targetRef);
  const result = await agent.act({ steps: [{ ref: targetRef, action: 'press' }] });
  assert.equal(result.ok, true, result.error);
  assert.equal(target.clicks, 1);
});

test('a truncated snapshot ends with how many elements were left out and the total', () => {
  for (let i = 0; i < 105; i++) button(`B${i}`);
  const items = createAgent().snapshot();
  assert.equal(items.length, 101);
  assert.deepEqual(items[100], { more: 5, total: 105 });
});

test('registerWebMcp registers snapshot, query and act on document.modelContext and unregisters all three', () => {
  const { mc, registered, unregistered } = fakeModelContext();
  globalThis.document.modelContext = mc;

  const unregister = createAgent().registerWebMcp();
  assert.equal(typeof unregister, 'function');
  assert.deepEqual([...registered.keys()], agentTools.map((t) => t.name));
  assert.deepEqual([...registered.keys()], ['snapshot', 'query', 'act']);
  for (const tool of registered.values()) {
    assert.equal(typeof tool.execute, 'function');
  }

  unregister();
  assert.equal(registered.size, 0);
  assert.deepEqual(unregistered, ['snapshot', 'query', 'act']);
});

test('registerWebMcp falls back to navigator.modelContext when document.modelContext is absent', () => {
  const { mc, registered, unregistered } = fakeModelContext();
  Object.defineProperty(globalThis, 'navigator', {
    value: { modelContext: mc },
    configurable: true,
    writable: true,
  });

  const unregister = registerWebMcp(createAgent());
  assert.equal(typeof unregister, 'function');
  assert.deepEqual([...registered.keys()], agentTools.map((t) => t.name));

  unregister();
  assert.equal(registered.size, 0);
  assert.deepEqual(unregistered, agentTools.map((t) => t.name));
});

test('registerWebMcp returns a no-op unregister and registers nothing when no valid modelContext is available', () => {
  const agent = createAgent();

  // Neither document.modelContext nor navigator.modelContext is set.
  const unregMissing = agent.registerWebMcp();
  assert.equal(typeof unregMissing, 'function');
  assert.doesNotThrow(() => unregMissing());

  // document.modelContext exists without a registerTool function: registers nothing.
  const { mc, registered } = fakeModelContext();
  Object.defineProperty(globalThis, 'navigator', {
    value: { modelContext: mc },
    configurable: true,
    writable: true,
  });
  globalThis.document.modelContext = {};
  const unregInvalid = agent.registerWebMcp();
  assert.equal(typeof unregInvalid, 'function');
  assert.equal(registered.size, 0);
  assert.doesNotThrow(() => unregInvalid());

  // document itself is undefined (e.g. non-browser environment): registers nothing.
  globalThis.document = undefined;
  const unregNoDoc = registerWebMcp(agent);
  assert.equal(typeof unregNoDoc, 'function');
  assert.equal(registered.size, 0);
  assert.doesNotThrow(() => unregNoDoc());
});

test('registerWebMcp tools execute snapshot, query and act and forward the allow policy', async () => {
  const { mc, registered } = fakeModelContext();
  globalThis.document.modelContext = mc;

  const save = button('Save');
  const del = button('Delete', { 'data-agent-confirm': '' });
  const seen = [];
  let approve = false;

  const unregister = createAgent().registerWebMcp({
    allow: (step) => {
      seen.push({ action: step.action, confirm: step.confirm });
      return approve;
    },
  });

  const snap = await registered.get('snapshot').execute({});
  assert.deepEqual(snap.map((i) => i.label), ['Save', 'Delete']);

  const found = await registered.get('query').execute({ text: 'Del' });
  assert.deepEqual(found.map((i) => i.label), ['Delete']);

  const refused = await registered.get('act').execute({ steps: [{ ref: 'Delete', action: 'press' }] });
  assert.equal(refused.ok, false);
  assert.match(refused.error, /refused by caller policy/);
  assert.equal(del.clicks, 0);

  approve = true;
  const approved = await registered.get('act').execute({
    steps: [
      { ref: 'Save', action: 'press' },
      { ref: 'Delete', action: 'press' },
    ],
  });
  assert.equal(approved.ok, true, approved.error);
  assert.equal(save.clicks, 1);
  assert.equal(del.clicks, 1);
  assert.deepEqual(seen, [
    { action: 'press', confirm: true },
    { action: 'press', confirm: false },
    { action: 'press', confirm: true },
  ]);

  unregister();
});

test('registerWebMcp turns an unexpected tool exception into a generic error without leaking details', async () => {
  const { mc, registered } = fakeModelContext();
  globalThis.document.modelContext = mc;

  const failingAgent = {
    snapshot() { throw new Error('boom at /srv/secret'); },
    query() { return []; },
    async act() { return { ok: true, steps: [], values: {} }; },
  };
  const unregister = registerWebMcp(failingAgent);

  const original = console.error;
  const logged = [];
  console.error = (...args) => logged.push(args);
  try {
    const result = await registered.get('snapshot').execute({});
    assert.equal(result.ok, false);
    assert.match(result.error, /The tool "snapshot" failed: the application reported an error\./);
    assert.doesNotMatch(result.error, /secret/);
  } finally {
    console.error = original;
    unregister();
  }
  assert.equal(logged.length, 1);
});
