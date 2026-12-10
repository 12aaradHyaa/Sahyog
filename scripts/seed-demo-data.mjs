// Fills the DOCKER copy of Sahyog with demonstration data (accounts, listings, requests, a Sehat article).
//
// How it works: it uses the app's own API through nginx, exactly like a person using the website.
// So every business rule is applied (validation, quantities, who may do what), and every request
// history entry is real: created by the real status change, with the real time.
//
// Safe to run again: before creating anything it checks whether it already exists, and it only
// moves a request forward along its normal path. Anything changed during a demo (an organisation the
// admin approved, a problem the admin decided, a new request) is left as it is.
//
// It only talks to the Docker web container (it checks the "Server: nginx" header), so it can never
// write to the local .\SQLEXPRESS database used by "dotnet run".
//
// Usage (from the repository root, with "docker compose up -d" running):
//   node scripts/seed-demo-data.mjs
// Options: --env <file> (default .env)   --url <address> (default http://localhost:<WEB_PORT or 8080>)
// Needs in the env file: ADMIN_PHONE, ADMIN_PASSWORD (existing admin) and DEMO_USER_PASSWORD
// (the password given to every demo account).

import { readFileSync } from 'node:fs';

// ---------- Settings ----------

const args = process.argv.slice(2);
const option = (name) => {
  const i = args.indexOf(name);
  return i >= 0 ? args[i + 1] : undefined;
};

const settings = readEnvFile(option('--env') ?? '.env');
const baseUrl = option('--url') ?? `http://localhost:${settings.WEB_PORT || 8080}`;
for (const name of ['ADMIN_PHONE', 'ADMIN_PASSWORD', 'DEMO_USER_PASSWORD']) {
  if (!settings[name]) stop(`${name} is missing in the env file. See .env.example.`);
}
if (settings.DEMO_USER_PASSWORD.length < 8) stop('DEMO_USER_PASSWORD must have at least 8 characters.');
const demoPassword = settings.DEMO_USER_PASSWORD;

// ---------- The demo data ----------
// Phone numbers are made up (9000000xxx) and used only as login names in this demo.

const LUCKNOW = { state: 'Uttar Pradesh', district: 'Lucknow' };
const PUNE = { state: 'Maharashtra', district: 'Pune' };

const accounts = {
  asha: { fullName: 'Asha Devi', phone: '9000000101', place: LUCKNOW, area: 'Aliganj', pinCode: '226024' },
  meera: { fullName: 'Meera Joshi', phone: '9000000102', place: LUCKNOW, area: 'Aliganj', pinCode: '226024',
           addressLine: 'House 21, Sector B, Aliganj', showFullAddress: true },
  john: { fullName: 'John Dsouza', phone: '9000000103', place: LUCKNOW, area: 'Indira Nagar', pinCode: '226016' },
  farah: { fullName: 'Farah Khan', phone: '9000000104', place: LUCKNOW, area: 'Gomti Nagar', pinCode: '226010' },
  kiran: { fullName: 'Kiran Patil', phone: '9000000105', place: PUNE, area: 'Wakad', pinCode: '411057' },
  // Organisation that the admin has already verified (done by this script through the admin API).
  seva: { fullName: 'Ravi Kumar', phone: '9000000201', organisationName: 'Seva Trust', place: LUCKNOW,
          area: 'Charbagh', pinCode: '226004', addressLine: '12 Station Road, Charbagh', showFullAddress: true,
          verify: true },
  // Organisations left waiting, so the admin can verify or reject them during the demo.
  sakhi: { fullName: 'Sunita Rao', phone: '9000000202', organisationName: 'Sakhi Mahila Mandal', place: PUNE,
           area: 'Wakad', pinCode: '411057', addressLine: 'Shop 3, Sai Complex, Wakad Road' },
  annapurna: { fullName: 'Anil Verma', phone: '9000000203', organisationName: 'Annapurna Food Bank', place: LUCKNOW,
               area: 'Hazratganj', pinCode: '226001', addressLine: '14 Ashok Marg, Hazratganj' },
  gyandeep: { fullName: 'Ravi Shinde', phone: '9000000204', organisationName: 'Gyan Deep Education Trust',
              place: LUCKNOW, area: 'Mahanagar', pinCode: '226006', addressLine: 'Second floor, 7 Kapoorthala Road' },
};

// Listings. "quantity" is the amount when the listing is created; approvals then reserve part of it.
// "addressLine" is the exact pickup address, given only where the owner's address is in that area.
const listings = [
  // Kept untouched for the live demo scenarios (see docs/demo-guide.md)
  { key: 'rice', owner: 'meera', category: 'Food', addressLine: 'House 21, Sector B, Aliganj', title: 'Rice, 5 kg bags (unopened)', quantity: 6, unit: 'bags',
    description: 'Unopened 5 kg bags of sona masoori rice. Pickup from Aliganj in the evening.', place: LUCKNOW, area: 'Aliganj', pinCode: '226024' },
  { key: 'ors', owner: 'meera', category: 'Medicines', title: 'ORS sachets, sealed box', quantity: 20, unit: 'sachets',
    description: 'A sealed box of ORS sachets, expiry 2028.', place: LUCKNOW, area: 'Gomti Nagar', pinCode: '226010' },
  { key: 'blankets', owner: 'seva', category: 'Blankets and Bedding', addressLine: '12 Station Road, Charbagh', title: 'Woollen blankets', quantity: 10, unit: 'pieces',
    description: 'New single-bed woollen blankets for the winter.', place: LUCKNOW, area: 'Charbagh', pinCode: '226004' },
  { key: 'atta', owner: 'seva', category: 'Food', addressLine: '12 Station Road, Charbagh', title: 'Atta (wheat flour), 10 kg bags', quantity: 8, unit: 'bags',
    description: 'Sealed 10 kg bags of wheat flour.', place: LUCKNOW, area: 'Charbagh', pinCode: '226004' },
  { key: 'wheelchair', owner: 'seva', category: 'Medical Equipment', addressLine: '12 Station Road, Charbagh', title: 'Folding wheelchair (used, good condition)', quantity: 1, unit: 'piece',
    description: 'Folding wheelchair, cleaned and checked. Collect from our office.', place: LUCKNOW, area: 'Charbagh', pinCode: '226004' },
  // Used by the ready-made requests below
  { key: 'jackets', owner: 'meera', category: 'Clothes', title: 'Winter jackets (adult, washed)', quantity: 5, unit: 'pieces',
    description: 'Adult winter jackets, sizes M and L, washed and folded.', place: LUCKNOW, area: 'Indira Nagar', pinCode: '226016' },
  { key: 'diapers', owner: 'meera', category: 'Baby Care', addressLine: 'House 21, Sector B, Aliganj', title: 'Baby diapers, size M', quantity: 3, unit: 'packs',
    description: 'Unopened packs of size M diapers.', place: LUCKNOW, area: 'Aliganj', pinCode: '226024' },
  { key: 'dal', owner: 'meera', category: 'Food', addressLine: 'House 21, Sector B, Aliganj', title: 'Toor dal, 1 kg packets', quantity: 10, unit: 'packets',
    description: 'Sealed 1 kg packets of toor dal.', place: LUCKNOW, area: 'Aliganj', pinCode: '226024' },
  { key: 'bottles', owner: 'meera', category: 'Household Items', addressLine: 'House 21, Sector B, Aliganj', title: 'Steel water bottles (new)', quantity: 12, unit: 'pieces',
    description: 'New 1 litre steel bottles, still in the box.', place: LUCKNOW, area: 'Aliganj', pinCode: '226024' },
  { key: 'pads', owner: 'seva', category: 'Hygiene and Sanitary Items', addressLine: '12 Station Road, Charbagh', title: 'Sanitary pads, packs of 8', quantity: 15, unit: 'packs',
    description: 'Sealed packs of sanitary pads.', place: LUCKNOW, area: 'Charbagh', pinCode: '226004' },
  { key: 'ncert', owner: 'seva', category: 'Books and Study Material', title: 'Class 8 NCERT book sets', quantity: 4, unit: 'sets',
    description: 'Complete Class 8 NCERT sets (Hindi medium), lightly used.', place: LUCKNOW, area: 'Hazratganj', pinCode: '226001' },
  { key: 'notebooks', owner: 'seva', category: 'Books and Study Material', title: 'Notebooks, single line (new)', quantity: 30, unit: 'pieces',
    description: 'New 172-page single line notebooks.', place: LUCKNOW, area: 'Hazratganj', pinCode: '226001' },
  { key: 'schoolbags', owner: 'kiran', category: 'Books and Study Material', title: 'School bags (good condition)', quantity: 4, unit: 'pieces',
    description: 'Children\'s school bags, cleaned, zips working.', place: PUNE, area: 'Wakad', pinCode: '411057' },
];

// Requests and the status each should reach. The script performs the real steps in order:
// ask -> (giver) approve -> (giver) "I have given it" -> (receiver) "received" or "not received";
// or ask -> (giver) decline.
const requests = [
  // Four problems for the admin to review
  { requester: 'john', listing: 'jackets', quantity: 2, target: 'Disputed',
    message: 'For my parents, the nights are very cold.',
    problemNote: 'I went to the Indira Nagar pickup point twice, but nobody was there.' },
  { requester: 'kiran', listing: 'pads', quantity: 3, target: 'Disputed',
    message: 'For the girls at our tuition class.',
    problemNote: 'I received only one pack, not three.' },
  { requester: 'farah', listing: 'ncert', quantity: 1, target: 'Disputed',
    message: 'For my son, he starts Class 8 next month.',
    problemNote: 'I was given a Class 7 set, not Class 8.' },
  { requester: 'john', listing: 'dal', quantity: 1, target: 'Disputed',
    message: 'Running short this month.',
    problemNote: 'The giver says it was handed over, but I never received it.' },
  // Other states, so every list has something in it
  { requester: 'asha', listing: 'notebooks', quantity: 2, target: 'Completed',
    message: 'For my daughter\'s school.' },
  { requester: 'asha', listing: 'bottles', quantity: 1, target: 'Approved',
    message: 'Ours is broken.' },
  { requester: 'farah', listing: 'diapers', quantity: 2, target: 'Pending',
    message: 'For my baby, size M fits.' },
  { requester: 'kiran', listing: 'wheelchair', quantity: 1, target: 'Rejected',
    message: 'For my grandmother after her surgery.',
    declineNote: 'Sorry, it is kept for a patient here in Charbagh. Please ask a Pune hospital.' },
];

const sehatArticle = {
  category: 'WellnessTips',
  title: 'Staying warm and safe this winter',
  content: [
    'Cold nights are hardest for older people, small children and anyone living alone. A few simple habits help.',
    '',
    'Wear several thin layers instead of one thick one, and cover the head, hands and feet.',
    'Drink warm water, tea or soup through the day, and eat regular meals.',
    'Never keep a coal or wood fire burning in a closed room while sleeping. The smoke can be deadly.',
    'Keep a blanket near the door for anyone who comes in cold.',
    'Check on elderly neighbours once a day, especially those who live alone.',
    '',
    'If you have warm clothes or blankets you no longer use, list them on Sahyog under Give Help. ' +
      'If you need them, look under Find Help. If someone has a high fever, confusion or trouble breathing, see a doctor straight away.',
  ].join('\n'),
};

// ---------- Run ----------

await checkThisIsDocker();
const reference = await loadReferenceData();
const adminToken = await login(settings.ADMIN_PHONE, settings.ADMIN_PASSWORD);
if (!adminToken) stop('Could not log in as the admin with ADMIN_PHONE / ADMIN_PASSWORD from the env file.');

const tokens = {};
for (const [key, account] of Object.entries(accounts)) tokens[key] = await ensureAccount(key, account);
for (const [key, account] of Object.entries(accounts)) if (account.verify) await ensureVerified(key, account);

const listingIds = {};
for (const listing of listings) listingIds[listing.key] = await ensureListing(listing);

for (const request of requests) await ensureRequest(request);

await ensureSehatArticle();

const summary = await api('GET', '/api/admin/summary', { token: adminToken });
log(`\nDone. Admin overview: ${JSON.stringify(summary)}`);

// ---------- Steps ----------

/** Refuse to run against anything except the Docker web container on this computer. */
async function checkThisIsDocker() {
  const url = new URL(baseUrl);
  if (!['localhost', '127.0.0.1'].includes(url.hostname))
    stop(`Only http://localhost is allowed, not ${baseUrl}.`);
  let response;
  try {
    response = await fetch(`${baseUrl}/api/ping`);
  } catch {
    stop(`Nothing answers at ${baseUrl}. Start Sahyog first: docker compose up -d`);
  }
  if (response.headers.get('server') !== 'nginx')
    stop(`${baseUrl} is not the Docker web container (no "Server: nginx" header). Stopped, nothing was changed.`);
  const ping = await response.json();
  if (ping.database !== 'ok') stop('The API cannot reach its database yet. Wait a little and try again.');
  log(`Seeding demo data through ${baseUrl}`);
}

async function loadReferenceData() {
  const states = await api('GET', '/api/states');
  const categories = await api('GET', '/api/categories');
  const places = {};
  for (const place of [LUCKNOW, PUNE]) {
    const state = states.find((s) => s.name === place.state) ?? stop(`State ${place.state} not found.`);
    const districts = await api('GET', `/api/states/${state.id}/districts`);
    const district = districts.find((d) => d.name === place.district) ?? stop(`District ${place.district} not found.`);
    places[place.district] = { stateId: state.id, districtId: district.id };
  }
  const categoryIds = Object.fromEntries(categories.map((c) => [c.name, c.id]));
  return { places, categoryIds };
}

/** Logs in if the account exists, otherwise registers it. Returns the login token. */
async function ensureAccount(key, account) {
  const token = await login(account.phone, demoPassword);
  if (token) {
    log(`  account ${account.fullName} (${key}): already exists`);
    return token;
  }
  const isOrganisation = Boolean(account.organisationName);
  const body = {
    fullName: account.fullName,
    phone: account.phone,
    password: demoPassword,
    accountType: isOrganisation ? 'Organisation' : 'Individual',
    organisationName: account.organisationName ?? null,
    ...reference.places[account.place.district],
    area: account.area,
    pinCode: account.pinCode,
    addressLine: account.addressLine ?? null,
    showFullAddress: account.showFullAddress ?? false,
  };
  const response = await api('POST', '/api/auth/register', { body, allow: [409] });
  if (response.status === 409)
    stop(`An account with phone ${account.phone} exists but DEMO_USER_PASSWORD does not work for it. Nothing more was changed.`);
  log(`  account ${account.fullName} (${key}): created${isOrganisation ? ', organisation waiting for verification' : ''}`);
  return response.token;
}

/** The admin verifies an organisation (only if it is still waiting). */
async function ensureVerified(key, account) {
  const users = await api('GET', `/api/admin/users?search=${account.phone}`, { token: adminToken });
  const user = users.items.find((u) => u.phone.endsWith(account.phone)) ?? stop(`Could not find ${account.organisationName}.`);
  if (user.organisationStatus !== 'Pending') {
    log(`  ${account.organisationName}: already ${user.organisationStatus}`);
    return;
  }
  await api('POST', `/api/admin/users/${user.id}/verify-organisation`, { token: adminToken });
  log(`  ${account.organisationName}: verified by the admin`);
}

/** Creates the listing unless its owner already has one with the same title. Returns its id. */
async function ensureListing(listing) {
  const token = tokens[listing.owner];
  const mine = await api('GET', '/api/resources/mine', { token });
  const existing = mine.find((r) => r.title === listing.title);
  if (existing) {
    log(`  listing "${listing.title}": already exists (#${existing.id})`);
    return existing.id;
  }
  const categoryId = reference.categoryIds[listing.category] ?? stop(`Category ${listing.category} not found.`);
  const created = await api('POST', '/api/resources', {
    token,
    body: {
      categoryId,
      title: listing.title,
      description: listing.description,
      quantity: listing.quantity,
      unit: listing.unit,
      ...reference.places[listing.place.district],
      area: listing.area,
      pinCode: listing.pinCode,
      addressLine: listing.addressLine ?? null, // pickup address; only shown to members who can take part
    },
  });
  log(`  listing "${listing.title}": created (#${created.id}, ${listing.quantity} ${listing.unit})`);
  return created.id;
}

/**
 * Makes sure the requester has a request for the listing and moves it, one real step at a time,
 * to the target status. An existing request that has left the normal path (for example a problem
 * the admin already decided) is left alone.
 */
async function ensureRequest(def) {
  const requesterToken = tokens[def.requester];
  const giverToken = tokens[listings.find((l) => l.key === def.listing).owner];
  const resourceId = listingIds[def.listing];
  const label = `request: ${accounts[def.requester].fullName} -> "${listings.find((l) => l.key === def.listing).title}"`;

  // Path of statuses from "asked" to the target, e.g. Pending, Approved, HandedOver, Disputed
  const path = {
    Pending: ['Pending'],
    Approved: ['Pending', 'Approved'],
    Rejected: ['Pending', 'Rejected'],
    Completed: ['Pending', 'Approved', 'HandedOver', 'Completed'],
    Disputed: ['Pending', 'Approved', 'HandedOver', 'Disputed'],
  }[def.target];

  const mine = await api('GET', '/api/requests/mine?filter=All&pageSize=50', { token: requesterToken });
  let request = mine.items.find((r) => r.resource.id === resourceId);
  if (!request) {
    request = await api('POST', '/api/requests', {
      token: requesterToken,
      body: { resourceId, quantity: def.quantity, message: def.message },
    });
  } else if (!path.includes(request.status)) {
    log(`  ${label}: left as it is (now ${request.status})`);
    return;
  }

  // Each step below is the same call the buttons in the app make.
  while (request.status !== def.target) {
    const next = path[path.indexOf(request.status) + 1];
    const id = request.id;
    if (next === 'Approved') request = await api('POST', `/api/requests/${id}/approve`, { token: giverToken });
    else if (next === 'Rejected')
      request = await api('POST', `/api/requests/${id}/reject`, { token: giverToken, body: { note: def.declineNote } });
    else if (next === 'HandedOver') request = await api('POST', `/api/requests/${id}/handed-over`, { token: giverToken });
    else if (next === 'Completed') request = await api('POST', `/api/requests/${id}/received`, { token: requesterToken });
    else if (next === 'Disputed')
      request = await api('POST', `/api/requests/${id}/not-received`, { token: requesterToken, body: { note: def.problemNote } });
  }
  log(`  ${label}: ${request.status} (#${request.id})`);
}

/** Publishes the demo article, unless a different article is already featured (then it is kept). */
async function ensureSehatArticle() {
  const view = await api('GET', '/api/admin/sehat', { token: adminToken });
  if (view.featured) {
    log(`  Sehat: "${view.featured.title}" is already published, kept`);
    return;
  }
  let draft = view.draft;
  if (draft && draft.title !== sehatArticle.title) {
    log(`  Sehat: a different draft ("${draft.title}") is waiting; not touched`);
    return;
  }
  if (!draft) draft = await api('POST', '/api/admin/sehat', { token: adminToken, body: sehatArticle });
  await api('POST', `/api/admin/sehat/${draft.id}/publish`, { token: adminToken });
  log(`  Sehat: "${sehatArticle.title}" published`);
}

// ---------- Helpers ----------

/** Returns a login token, or null if the phone/password do not work. */
async function login(phone, password) {
  const response = await api('POST', '/api/auth/login', { body: { phone, password }, allow: [400, 401] });
  return response.status ? null : response.token;
}

/**
 * Calls the API. Stops the script with the API's own message on an unexpected error.
 * Status codes listed in "allow" are returned as { status } instead of stopping.
 */
async function api(method, path, { token, body, allow = [] } = {}) {
  const response = await fetch(baseUrl + path, {
    method,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (allow.includes(response.status)) return { status: response.status };
  const text = await response.text();
  const data = text ? JSON.parse(text) : null;
  if (!response.ok) stop(`${method} ${path} failed (${response.status}): ${data?.title ?? text}`);
  return data;
}

function readEnvFile(path) {
  let text;
  try {
    text = readFileSync(path, 'utf8');
  } catch {
    stop(`Could not read ${path}. Run this from the repository root, next to .env.`);
  }
  const values = {};
  for (const line of text.split(/\r?\n/)) {
    const trimmed = line.trim();
    if (!trimmed || trimmed.startsWith('#') || !trimmed.includes('=')) continue;
    const [name, ...rest] = trimmed.split('=');
    values[name.trim()] = rest.join('=').trim();
  }
  return values;
}

function log(message) {
  console.log(message);
}

function stop(message) {
  console.error(`Stopped: ${message}`);
  process.exit(1);
}
