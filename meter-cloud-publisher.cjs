const { createHash } = require('node:crypto');
const { setTimeout: sleep } = require('node:timers/promises');

function localOrigin(address) {
  const url = new URL(address);
  if (url.protocol !== 'http:' || !['127.0.0.1', 'localhost', '[::1]'].includes(url.hostname)
      || url.username || url.password || url.pathname !== '/' || url.search || url.hash) {
    throw new Error('METER_LOCAL_API_URL must be a loopback HTTP origin');
  }
  return url.origin;
}

function createLocalLoader(address, fetcher = fetch) {
  const origin = localOrigin(address);
  async function json(route) {
    const response = await fetcher(origin + route, { signal: AbortSignal.timeout(5000) });
    if (!response.ok) throw new Error(`Local API returned HTTP ${response.status}`);
    return response.json();
  }
  return async () => {
    // Never query the Firestore-backed API if someone switches the Pi to cloud mode.
    const status = await json('/api/local-status');
    if (status.mode !== 'local' || status.storage !== 'sqlite' || status.firebaseEnabled !== false) {
      throw new Error('Cloud publishing requires the local SQLite API');
    }
    return json('/api/v1/readings/latest');
  };
}

function cloudDocument(sample, nowMs = Date.now()) {
  if (!sample || sample.quality?.source !== 'meter' || sample.quality.isSimulated !== false
      || typeof sample.sampleId !== 'string' || !sample.sampleId.startsWith('local-')
      || typeof sample.meterId !== 'string' || !sample.meterId.trim()) return null;
  const time = Date.parse(sample.timestamp);
  if (!Number.isFinite(time) || nowMs - time > 30000 || time - nowMs > 5000) return null;
  const values = [sample.powerW, sample.energyImportTotalKwh, sample.energyExportTotalKwh];
  if (!values.some((value) => typeof value === 'number' && Number.isFinite(value))) return null;
  if (values.some((value) => value !== null && value !== undefined
      && (typeof value !== 'number' || !Number.isFinite(value)))) return null;
  if ([sample.energyImportTotalKwh, sample.energyExportTotalKwh].some((value) => value < 0)) return null;
  return {
    schemaVersion: 1,
    meterId: sample.meterId,
    source: 'meter',
    meterDataset: sample.quality.meterDataset || 'unknown',
    power: sample.powerW ?? null,
    importKwh: sample.energyImportTotalKwh ?? null,
    exportKwh: sample.energyExportTotalKwh ?? null,
    phasePowerW: sample.phasePowerW ?? { l1: null, l2: null, l3: null },
    voltageV: sample.voltageV ?? { l1: null, l2: null, l3: null },
    currentA: sample.currentA ?? { l1: null, l2: null, l3: null },
    frequencyHz: sample.frequencyHz ?? null,
    rawObis: sample.rawObis ?? null,
    meterTimestamp: new Date(time),
    localSampleId: sample.sampleId,
    uploadTransport: 'local-publisher',
  };
}

function createPublisher({ loadLatest, persist, now = Date.now }) {
  let lastId = null;
  let busy = false;
  return async () => {
    if (busy) return { status: 'skipped', reason: 'busy' };
    busy = true;
    try {
      const sample = await loadLatest();
      const data = cloudDocument(sample, now());
      if (!data) return { status: 'skipped', reason: 'no fresh physical reading' };
      const key = `${data.meterId}\0${data.localSampleId}\0${data.meterTimestamp.toISOString()}`;
      const id = 'local-' + createHash('sha256').update(key).digest('hex');
      if (id === lastId) return { status: 'skipped', reason: 'already published' };
      const created = await persist(id, data);
      lastId = id;
      return created === false
        ? { status: 'skipped', reason: 'already published' }
        : { status: 'uploaded', id, localSampleId: data.localSampleId,
          powerW: data.power, meterTimestamp: data.meterTimestamp.toISOString() };
    } finally {
      busy = false;
    }
  };
}

async function main() {
  const interval = Number(process.env.METER_CLOUD_PUBLISH_INTERVAL_MS || 10000);
  if (!Number.isInteger(interval) || interval < 10000) {
    throw new Error('METER_CLOUD_PUBLISH_INTERVAL_MS must be at least 10000');
  }
  const loadLatest = createLocalLoader(process.env.METER_LOCAL_API_URL || 'http://127.0.0.1:3000');
  const { cert, initializeApp } = require('firebase-admin/app');
  const { FieldValue, getFirestore } = require('firebase-admin/firestore');
  const projectId = process.env.FIREBASE_PROJECT_ID;
  const clientEmail = process.env.FIREBASE_CLIENT_EMAIL;
  const privateKey = process.env.FIREBASE_PRIVATE_KEY;
  if (!projectId || !clientEmail || !privateKey) throw new Error('Firebase credentials are required for the publisher');
  const app = initializeApp({ credential: cert({ projectId, clientEmail,
    privateKey: privateKey.replace(/\\n/g, '\n') }) });
  const db = getFirestore(app);
  const publish = createPublisher({ loadLatest, persist: async (id, data) => {
    try {
      await db.collection('readings').doc(id).create({ ...data,
        timestamp: FieldValue.serverTimestamp(), receivedAt: FieldValue.serverTimestamp() });
      return true;
    } catch (error) {
      if (error.code === 6 || error.code === 'already-exists') return false;
      throw error;
    }
  } });
  const controller = new AbortController();
  let stopping = false;
  for (const signal of ['SIGINT', 'SIGTERM']) process.once(signal, () => {
    stopping = true;
    controller.abort();
  });
  console.log(`Cloud publisher: latest local reading to Firebase every ${interval} ms; no serial device access.`);
  let failures = 0;
  try {
    do {
      try {
        const result = await publish();
        console.log(`[${new Date().toISOString()}] ${JSON.stringify(result)}`);
        failures = 0;
        if (process.argv.includes('--once')) {
          if (result.status !== 'uploaded') process.exitCode = 1;
          break;
        }
      } catch (error) {
        failures++;
        console.error(`Cloud publisher error: ${error.message}`);
        if (process.argv.includes('--once')) { process.exitCode = 1; break; }
      }
      if (!stopping) {
        const delay = Math.min(60000, interval * 2 ** Math.min(failures, 3));
        await sleep(delay, undefined, { signal: controller.signal }).catch((error) => {
          if (error.name !== 'AbortError') throw error;
        });
      }
    } while (!stopping);
  } finally {
    await db.terminate();
  }
}

module.exports = { cloudDocument, createLocalLoader, createPublisher };
if (require.main === module) main().catch((error) => { console.error(error.message); process.exitCode = 1; });
