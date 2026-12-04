import test from 'node:test';
import assert from 'node:assert/strict';
import publisher from '../meter-cloud-publisher.cjs';

const now = Date.parse('2026-11-24T10:00:00Z');
const sample = () => ({ sampleId: 'local-42', meterId: 'test-meter',
  timestamp: new Date(now - 1000).toISOString(), powerW: 0,
  energyImportTotalKwh: 12.5, energyExportTotalKwh: 0,
  quality: { source: 'meter', isSimulated: false, meterDataset: 'complete' } });

test('cloud mirror preserves physical measurement time and genuine zeroes', () => {
  const data = publisher.cloudDocument(sample(), now);
  assert.equal(data.power, 0);
  assert.equal(data.exportKwh, 0);
  assert.equal(data.meterTimestamp.toISOString(), sample().timestamp);
  assert.equal(data.source, 'meter');
  assert.equal(data.localSampleId, 'local-42');
  assert.deepEqual(data.phasePowerW, { l1: null, l2: null, l3: null });
});

test('cloud mirror refuses stale, simulated and invalid readings without writing', async () => {
  for (const data of [
    { ...sample(), timestamp: new Date(now - 31000).toISOString() },
    { ...sample(), timestamp: new Date(now + 10000).toISOString() },
    { ...sample(), quality: { source: 'simulator', isSimulated: true } },
    { ...sample(), energyImportTotalKwh: -1 },
    { ...sample(), powerW: 'bad' },
  ]) {
    let writes = 0;
    const publish = publisher.createPublisher({ loadLatest: async () => data,
      persist: async () => { writes++; }, now: () => now });
    assert.equal((await publish()).status, 'skipped');
    assert.equal(writes, 0);
  }
});

test('publisher retries the same deterministic ID and skips repeated local samples', async () => {
  const ids = [];
  const publish = publisher.createPublisher({ loadLatest: async () => sample(),
    persist: async (id) => {
      ids.push(id);
      if (ids.length === 1) throw new Error('temporary network failure');
      return true;
    }, now: () => now });
  await assert.rejects(publish, /temporary network failure/);
  assert.equal((await publish()).status, 'uploaded');
  assert.equal((await publish()).reason, 'already published');
  assert.equal(ids.length, 2);
  assert.equal(ids[0], ids[1]);
});

test('publisher prevents overlapping uploads', async () => {
  let finish;
  const pending = new Promise((resolve) => { finish = resolve; });
  const publish = publisher.createPublisher({ loadLatest: async () => sample(),
    persist: async () => pending, now: () => now });
  const first = publish();
  await Promise.resolve();
  assert.equal((await publish()).reason, 'busy');
  finish(true);
  assert.equal((await first).status, 'uploaded');
});

test('publisher refuses public URLs and refuses to query a cloud-backed latest endpoint', async () => {
  assert.throws(() => publisher.createLocalLoader('https://smart-meter-bice.vercel.app'));
  const calls = [];
  const load = publisher.createLocalLoader('http://127.0.0.1:3000', async (url) => {
    calls.push(url);
    return { ok: true, json: async () => ({ mode: 'cloud', firebaseEnabled: true }) };
  });
  await assert.rejects(load, /local SQLite API/);
  assert.deepEqual(calls, ['http://127.0.0.1:3000/api/local-status']);
});
