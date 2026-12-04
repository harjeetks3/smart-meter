import { DatabaseSync } from 'node:sqlite';
import { MAX_HISTORY_LIMIT } from './readings.js';

// Separate storage for the local runner. This module never imports Firebase.
export class LocalReadingsStore {
  constructor(filename) {
    this.database = new DatabaseSync(filename);
    this.database.exec(`
      PRAGMA journal_mode = WAL;
      PRAGMA busy_timeout = 3000;
      CREATE TABLE IF NOT EXISTS local_readings (
        id INTEGER PRIMARY KEY,
        timestamp TEXT NOT NULL,
        payload TEXT NOT NULL
      );
      CREATE INDEX IF NOT EXISTS local_readings_timestamp
        ON local_readings(timestamp, id);
    `);
  }

  append(reading) {
    const time = new Date(reading.timestamp);
    if (!reading.timestamp || Number.isNaN(time.getTime())) {
      throw new Error('A local reading requires a valid timestamp');
    }
    const data = { ...reading, timestamp: time.toISOString() };
    const result = this.database.prepare(
      'INSERT INTO local_readings(timestamp, payload) VALUES (?, ?)',
    ).run(data.timestamp, JSON.stringify(data));
    return `local-${result.lastInsertRowid}`;
  }

  document(row) {
    return row ? { id: `local-${row.id}`, data: JSON.parse(row.payload) } : null;
  }

  latest() {
    return this.document(this.database.prepare(
      'SELECT id, payload FROM local_readings ORDER BY timestamp DESC, id DESC LIMIT 1',
    ).get());
  }

  history({ from, to, limit, order }) {
    if (!Number.isInteger(limit) || limit < 1 || limit > MAX_HISTORY_LIMIT) {
      throw new Error(`Local history limit must be between 1 and ${MAX_HISTORY_LIMIT}`);
    }
    if (order !== 'asc' && order !== 'desc') throw new Error('Invalid history order');
    const conditions = [];
    const values = [];
    if (from) { conditions.push('timestamp >= ?'); values.push(from.toISOString()); }
    if (to) { conditions.push('timestamp <= ?'); values.push(to.toISOString()); }
    values.push(limit);
    const where = conditions.length ? `WHERE ${conditions.join(' AND ')}` : '';
    const direction = order === 'asc' ? 'ASC' : 'DESC';
    return this.database.prepare(`
      SELECT id, payload FROM local_readings ${where}
      ORDER BY timestamp ${direction}, id ${direction} LIMIT ?
    `).all(...values).map((row) => this.document(row));
  }

  close() { this.database.close(); }
}
