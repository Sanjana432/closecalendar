const get = (id) => document.getElementById(id);
const form = get('settings');
const load = form.querySelector('button');
const replay = get('replay');
const formatter = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' });
const money = (cents) => formatter.format(cents / 100);
let report;

function make(tag, text, style) {
  const element = document.createElement(tag);
  if (text !== undefined) element.textContent = text;
  if (style) element.className = style;
  return element;
}

async function json(url, options) {
  const response = await fetch(url, options);
  const data = await response.json();
  if (!response.ok) throw new Error(data.error || 'The schedule could not be calculated.');
  return data;
}

function selectClose(close) {
  for (const button of get('months').querySelectorAll('button')) {
    button.setAttribute('aria-pressed', String(button.dataset.month === close.month));
  }
  get('details-title').textContent = close.month + ' close';
  get('cumulative').textContent = money(close.revisedCumulativeCents) + ' recognized through this month.';
  get('contracts').replaceChildren(...close.contracts.map((contract) => {
    const row = make('tr');
    const name = make('th', contract.id);
    name.scope = 'row';
    row.append(name, make('td', money(contract.baselineCents)), make('td', money(contract.revisedCents)),
      make('td', money(contract.changeCents), contract.changeCents < 0 ? 'loss' : ''));
    return row;
  }));
}

function show(data) {
  report = data;
  get('totals').replaceChildren(...Object.entries({ 'Original total': data.baselineCents, 'Current total': data.revisedCents,
    'Revision change': data.changeCents }).map(([label, cents]) => {
    const card = make('article');
    card.append(make('span', label), make('strong', money(cents), cents < 0 ? 'loss' : ''));
    return card;
  }));
  const scale = Math.max(1, ...data.closes.flatMap((period) => [period.baselineCents, period.revisedCents]));
  get('months').replaceChildren(...data.closes.map((close) => {
    const item = make('li');
    const button = make('button', undefined, 'month');
    button.type = 'button';
    button.dataset.month = close.month;
    const lanes = make('span', undefined, 'lanes');
    lanes.setAttribute('aria-hidden', 'true');
    for (const cents of [close.baselineCents, close.revisedCents]) {
      const line = make('span');
      line.style.width = (100 * cents / scale) + '%';
      lanes.append(line);
    }
    button.append(make('strong', close.month), lanes, make('small', money(close.revisedCents)));
    button.addEventListener('click', () => selectClose(close));
    item.append(button);
    return item;
  }));
  selectClose(data.closes.find(({ changeCents }) => changeCents !== 0) || data.closes[0]);
  get('results').hidden = false;
  const balanced = data.closes.reduce((sum, close) => sum + close.revisedCents, 0) === data.revisedCents;
  const summary = data.revision ? data.revision.contractId + ' revision effective ' + data.revision.effective + '. ' : '';
  announce(summary + (balanced ? 'Monthly allocations reconcile.' : 'The monthly amounts do not reconcile.'), !balanced);
}

function announce(message, bad = false) {
  get('status').textContent = message;
  get('status').dataset.error = String(bad);
}

async function compute(useSample) {
  load.disabled = replay.disabled = true;
  announce('Calculating period allocations…');
  try {
    if (useSample) get('input').value = JSON.stringify(await json('/api/sample?scenario=' + encodeURIComponent(get('scenario').value)), null, 2);
    show(await json('/api/schedule', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: get('input').value }));
  } catch (error) {
    announce(error.message + (report ? ' Showing the previous schedule.' : ''), true);
  } finally {
    load.disabled = replay.disabled = false;
  }
}

form.addEventListener('submit', (event) => { event.preventDefault(); compute(true); });
replay.addEventListener('click', () => compute(false));
compute(true);
