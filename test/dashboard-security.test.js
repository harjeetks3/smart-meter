import test from 'node:test';
import assert from 'node:assert/strict';
import { generateKeyPairSync } from 'node:crypto';
import { deleteApp, getApps } from 'firebase-admin/app';

test('cloud-backed web server serves the dashboard without disclosing project files', async () => {
  // An ephemeral format-valid key satisfies SDK initialization. This test never
  // calls Firebase, loads .env, or uses a real service-account credential.
  const { privateKey } = generateKeyPairSync('rsa', {
    modulusLength: 2048,
    privateKeyEncoding: { type: 'pkcs8', format: 'pem' },
    publicKeyEncoding: { type: 'spki', format: 'pem' },
  });
  process.env.FIREBASE_PROJECT_ID = 'security-test';
  process.env.FIREBASE_CLIENT_EMAIL = 'security-test@example.iam.gserviceaccount.com';
  process.env.FIREBASE_PRIVATE_KEY = privateKey;
  const { default: app } = await import('../index.js');
  const server = app.listen(0, '127.0.0.1');
  await new Promise((resolve, reject) => {
    server.once('listening', resolve);
    server.once('error', reject);
  });
  const base = `http://127.0.0.1:${server.address().port}`;
  try {
    for (const route of ['/', '/index.html']) {
      const response = await fetch(base + route);
      assert.equal(response.status, 200);
      assert.match(await response.text(), /<!DOCTYPE html>/i);
    }
    for (const route of ['/package.json', '/meter-obis.cjs', '/.env',
      '/service-account.json', '/meter-local.db', '/database.sqlite',
      '/node_modules/express/package.json']) {
      assert.equal((await fetch(base + route)).status, 404, route);
    }
  } finally {
    await new Promise((resolve) => server.close(resolve));
    await Promise.all(getApps().map(deleteApp));
  }
});
