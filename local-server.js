import express from 'express';
import path from 'node:path';
import { MAX_HISTORY_LIMIT } from './api/readings.js';
import {
  createCapabilitiesHandler, createHistoryHandler, createLatestHandler,
} from './api/v1-handlers.js';

export function createLocalApp({ store, meterId, staticDirectory }) {
  const app = express();
  const fetchLatestReading = async () => store.latest();
  app.all('/api/v1/readings/latest', createLatestHandler({ fetchLatestReading, meterId }));
  app.all('/api/v1/readings', createHistoryHandler({
    fetchReadingHistory: async (options) => store.history(options), meterId,
  }));
  app.all('/api/v1/capabilities', createCapabilitiesHandler({ fetchLatestReading, meterId }));
  app.get('/api/local-status', (_req, res) => {
    res.setHeader('Cache-Control', 'no-store');
    res.json({ mode: 'local', storage: 'sqlite', firebaseEnabled: false });
  });
  app.get('/api/data', (_req, res) => {
    res.setHeader('Cache-Control', 'no-store');
    res.json(store.history({ limit: MAX_HISTORY_LIMIT, order: 'desc' })
      .map((document) => ({ id: document.id, ...document.data })));
  });
  app.all('/api/data', (_req, res) => {
    res.setHeader('Allow', 'GET');
    res.status(405).json({ error: 'Local mode accepts physical meter readings only' });
  });
  // The HTTP API exposes readings; do not expose the SQLite files themselves.
  app.use((req, res, next) => {
    if (/\.(?:db|sqlite)(?:-wal|-shm)?$/i.test(req.path)) return res.sendStatus(404);
    next();
  });
  // The HTTP API exposes readings; do not expose the SQLite files themselves.
  app.use((req, res, next) => {
    if (/\.(?:db|sqlite)(?:-wal|-shm)?$/i.test(req.path)) return res.sendStatus(404);
    next();
  });
  if (staticDirectory) {
    app.get(['/', '/index.html'], (_req, res) => {
      res.sendFile(path.resolve(staticDirectory, 'index.html'));
    });
  }
  return app;
}
