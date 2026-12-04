import test from 'node:test';
import assert from 'node:assert/strict';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { LocalReadingsStore } from '../api/local-readings-store.js';
import { createLocalApp } from '../local-server.js';

function reading(timestamp, power = 0) {
  return { timestamp, receivedAt: timestamp, power, importKwh: 12,
    exportKwh: 0, source: 'meter', meterDataset: 'complete' };
}

test('local readings persist across reopen and query by time, bounds and limit', () => {
  const directory = mkdtempSync(path.join(tmpdir(), 'meter-local-test-'));
  const filename = path.join(directory, 'readings.db');
  let store;
  try {
    store = new LocalReadingsStore(filename);
    store.append(reading('2026-11-24T09:00:20Z', 20));
    store.append(reading('2026-11-24T09:00:00Z', 0));
    store.append(reading('2026-11-24T09:00:10Z', -5));
    store.close();
    store = new LocalReadingsStore(filename);
    assert.equal(store.latest().data.power, 20);
    const rows = store.history({
      from: new Date('2026-11-24T09:00:00Z'), to: new Date('2026-11-24T09:00:10Z'),
      order: 'asc', limit: 2,
    });
    assert.deepEqual(rows.map((row) => row.data.power), [0, -5]);
    assert.equal(store.history({ order: 'desc', limit: 1 }).length, 1);
    assert.throws(() => store.history({ order: 'desc', limit: 21 }));
  } finally {
    store?.close();
    rmSync(directory, { recursive: true, force: true });
  }
});

test('local API works without Firebase configuration, preserves freshness and rejects ingestion', async () => {
  // npm test does not load .env; this app has no Firebase module dependency.
  const store = new LocalReadingsStore(':memory:');
  const server = createLocalApp({ store, meterId: 'physical-local-test' }).listen(0, '127.0.0.1');
  await new Promise((resolve, reject) => {
    server.once('listening', resolve);
    server.once('error', reject);
  });
  const base = `http://127.0.0.1:${server.address().port}`;
  try {
    assert.equal((await fetch(`${base}/api/v1/readings/latest`)).status, 404);
    const id = store.append(reading(new Date().toISOString()));
    const latest = await (await fetch(`${base}/api/v1/readings/latest`)).json();
    assert.equal(latest.sampleId, id);
    assert.equal(latest.powerW, 0);
    assert.equal(latest.phasePowerW.l1, null);
    assert.equal(latest.quality.source, 'meter');
    assert.equal(latest.quality.isSimulated, false);
    assert.equal(latest.freshness.state, 'fresh');
    const history = await (await fetch(`${base}/api/v1/readings?limit=1&order=asc`)).json();
    assert.equal(history.count, 1);
    assert.equal(history.readings[0].sampleId, id);
    assert.equal((await fetch(`${base}/api/v1/readings?limit=21`)).status, 400);
    const capabilities = await (await fetch(`${base}/api/v1/capabilities`)).json();
    assert.equal(capabilities.fields.powerW.available, true);
    assert.equal(capabilities.fields.phasePowerW.available, false);
    assert.equal(capabilities.observation.sampleId, id);
    assert.deepEqual(await (await fetch(`${base}/api/local-status`)).json(), {
      mode: 'local', storage: 'sqlite', firebaseEnabled: false,
    });
    assert.equal((await fetch(`${base}/api/data`, { method: 'POST' })).status, 405);
    assert.equal((await fetch(`${base}/meter-local.db`)).status, 404);
    for (let i = 1; i <= 40; i++) {
      store.append(reading(new Date(Date.now() - i * 10000).toISOString(), i));
    }
    const page = await (await fetch(`${base}/api/v1/readings`)).json();
    assert.equal(page.count, 20);
    const oldest = page.readings.at(-1).timestamp;
    const to = new Date(Date.parse(oldest) - 1).toISOString();
    const next = await (await fetch(`${base}/api/v1/readings?to=${to}`)).json();
    assert.equal(next.count, 20);
    const firstIds = new Set(page.readings.map((row) => row.sampleId));
    assert.ok(next.readings.every((row) => !firstIds.has(row.sampleId)));
    assert.equal((await (await fetch(`${base}/api/data`)).json()).length, 20);
  } finally {
    await new Promise((resolve) => server.close(resolve));
    store.close();
  }
});


test('local dashboard never serves credential files, databases, or project source', async () => {
  const directory = mkdtempSync(path.join(tmpdir(), 'meter-dashboard-test-'));
  const store = new LocalReadingsStore(':memory:');
  const privateFiles = ['service-account.json', 'credentials.json', 'cloud.env',
    '.env', 'meter-local.db', 'database.sqlite', 'meter-local.db-wal', 'meter-local.cjs'];
  writeFileSync(path.join(directory, 'index.html'), '<h1>Meter dashboard</h1>');
  for (const filename of privateFiles) {
    writeFileSync(path.join(directory, filename), 'PRIVATE_TEST_CONTENT');
  }
  const server = createLocalApp({ store, meterId: 'security-test', staticDirectory: directory })
    .listen(0, '127.0.0.1');
  await new Promise((resolve, reject) => {
    server.once('listening', resolve);
    server.once('error', reject);
  });
  const base = `http://127.0.0.1:${server.address().port}`;
  try {
    for (const route of ['/', '/index.html']) {
      const response = await fetch(base + route);
      assert.equal(response.status, 200);
      assert.match(await response.text(), /Meter dashboard/);
    }
    for (const filename of [...privateFiles, 'service-account%2ejson', '%2eenv']) {
      const response = await fetch(`${base}/${filename}`);
      assert.equal(response.status, 404, filename);
      assert.doesNotMatch(await response.text(), /PRIVATE_TEST_CONTENT/, filename);
    }
  } finally {
    await new Promise((resolve) => server.close(resolve));
    store.close();
    rmSync(directory, { recursive: true, force: true });
  }
});
