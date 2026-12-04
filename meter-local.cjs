const path = require('node:path');
const SmartmeterObis = require('smartmeter-obis');
const { extractMeterReading } = require('./meter-obis.cjs');

function positiveInteger(name, fallback, maximum = Number.MAX_SAFE_INTEGER) {
  const value = process.env[name] === undefined ? fallback : Number(process.env[name]);
  if (!Number.isInteger(value) || value < 1 || value > maximum) {
    throw new Error(`${name} must be a positive integer no greater than ${maximum}`);
  }
  return value;
}

async function main() {
  const { LocalReadingsStore } = await import('./api/local-readings-store.js');
  const { createLocalApp } = await import('./local-server.js');
  const port = positiveInteger('PORT', 3000, 65535);
  const meterId = process.env.METER_ID?.trim() || 'dtz541-demo';
  const serialPort = process.env.METER_SERIAL_PORT || '/dev/ttyUSB0';
  const interval = positiveInteger('METER_POLL_INTERVAL_MS', 10000);
  const store = new LocalReadingsStore(
    process.env.METER_LOCAL_DB || path.join(__dirname, 'meter-local.db'),
  );
  const app = createLocalApp({ store, meterId, staticDirectory: __dirname });
  const server = app.listen(port, '0.0.0.0');
  try {
    await new Promise((resolve, reject) => {
      server.once('listening', resolve);
      server.once('error', reject);
    });
  } catch (error) {
    store.close();
    throw error;
  }

  let stopping = false;
  const transport = SmartmeterObis.init({
    protocol: 'SmlProtocol',
    transport: 'SerialResponseTransport',
    transportSerialPort: serialPort,
    transportSerialBaudrate: positiveInteger('METER_SERIAL_BAUDRATE', 9600),
    transportSerialMessageTimeout: positiveInteger('METER_READ_TIMEOUT_MS', 15000),
    requestInterval: interval / 1000,
    obisNameLanguage: 'en',
    obisFallbackMedium: 6,
  }, (error, result) => {
    if (stopping) return;
    if (error) {
      console.error(`Sensor error: ${error.message || error}`);
      return;
    }
    try {
      const parsed = extractMeterReading(result);
      for (const warning of parsed.warnings) console.warn(warning);
      const measurements = [
        parsed.reading.power, parsed.reading.importKwh, parsed.reading.exportKwh,
        ...Object.values(parsed.reading.phasePowerW),
        ...Object.values(parsed.reading.voltageV),
        ...Object.values(parsed.reading.currentA), parsed.reading.frequencyHz,
      ];
      if (!measurements.some((value) => value !== null)) {
        console.error('No recognized measurements; telegram was not stored.');
        return;
      }
      const timestamp = new Date().toISOString();
      const id = store.append({
        schemaVersion: 1, meterId, source: 'meter',
        meterDataset: parsed.meterDataset, ...parsed.reading,
        timestamp, receivedAt: timestamp,
      });
      console.log(`[${timestamp}] Saved ${id} locally: ${parsed.reading.power ?? 'unavailable'} W`);
    } catch (storageError) {
      console.error(`Local reading error: ${storageError.message}`);
    }
  });

  function stop(signal) {
    if (stopping) return;
    stopping = true;
    console.log(`Stopping local meter after ${signal}.`);
    server.close();
    server.closeAllConnections();
    const finish = () => { store.close(); process.exit(0); };
    transport.stop(finish);
    setTimeout(finish, 1500).unref();
  }
  process.once('SIGINT', () => stop('SIGINT'));
  process.once('SIGTERM', () => stop('SIGTERM'));
  console.log(`LOCAL ONLY: SQLite storage; Firebase disabled. API listening on port ${port}.`);
  console.log(`Reading ${serialPort} every ${interval} ms.`);
  transport.process();
}

main().catch((error) => { console.error(error.message); process.exit(1); });
