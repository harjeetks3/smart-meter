using System;
using Newtonsoft.Json.Linq;

namespace MeterLens.Diagnostics
{
    /// <summary>Same pure checks can run in Unity's menu or the standalone .NET harness.</summary>
    public static class MeterRestChecks
    {
        private const string Sample = @"{
          'schemaVersion':1,'meterId':'test-meter','sampleId':'a',
          'timestamp':'2026-09-07T10:00:00.000Z','receivedAt':'2026-09-07T10:00:00Z',
          'powerW':29,'energyImportTotalKwh':0.2204,'energyExportTotalKwh':0,
          'phasePowerW':{'l1':null,'l2':null,'l3':null},
          'quality':{'status':'ok','source':'meter','isSimulated':false,'meterDataset':'complete'},
          'freshness':{'state':'fresh','ageSeconds':2,'staleAfterSeconds':30}}";

        public static int Run(Action<string> log)
        {
            int count = 0;
            Action<bool, string> check = (ok, name) =>
            { if (!ok) throw new Exception("FAIL: " + name); count++; log("PASS: " + name); };
            Func<Action<JObject>, string> json = edit => { var o = JObject.Parse(Sample); edit(o); return o.ToString(); };
            Func<string, MeterReading> read = value =>
            { if (!MeterApiParser.TryReading(value, out var r, out _)) throw new Exception("Fixture did not parse"); return r; };

            var reading = read(Sample);
            check(reading.PowerW == 29 && reading.EnergyImportTotalKwh == 0.2204 && reading.EnergyExportTotalKwh == 0, "Exact base values including zero");
            check(!reading.IsSimulated && reading.Source == "meter", "Meter provenance");
            check(read(json(o => o["powerW"] = 0)).PowerW == 0, "Zero is available");
            var partial = read(json(o => o["powerW"] = null));
            check(!partial.PowerW.HasValue && partial.Quality == "partial", "Null remains unavailable and partial");
            check(!read(json(o => o.Remove("powerW"))).PowerW.HasValue, "Missing remains unavailable");
            check(read(json(o => o["powerW"] = -42)).PowerW == -42, "Signed export power");
            check(!MeterApiParser.TryReading(json(o => o["energyImportTotalKwh"] = -1), out _, out _), "Reject negative cumulative import");
            check(!MeterApiParser.TryReading(json(o => o["powerW"] = "29"), out _, out _), "Reject string measurements");
            check(!MeterApiParser.TryReading(json(o => { o["powerW"] = null; o["energyImportTotalKwh"] = null; o["energyExportTotalKwh"] = null; }), out _, out _), "Reject all-unavailable reading");
            check(!MeterApiParser.TryReading(json(o => o["timestamp"] = null), out _, out _), "Reject null sample time");
            check(!MeterApiParser.TryReading(json(o => o["timestamp"] = "2026-09-07T10:00:00"), out _, out _), "Reject ambiguous timezone");
            check(!MeterApiParser.TryReading(json(o => o["timestamp"] = "not-a-date"), out _, out _), "Reject malformed time");
            check(!MeterApiParser.TryReading(json(o => o["schemaVersion"] = 2), out _, out _), "Reject unknown schema");
            check(!MeterApiParser.TryReading(json(o => o["quality"]["status"] = "invalid"), out _, out _), "Reject invalid quality");
            check(!MeterApiParser.TryReading(json(o => o["freshness"]["state"] = "unknown"), out _, out _), "Unknown freshness cannot be Live");
            check(!MeterApiParser.TryReading(json(o => o["freshness"]["ageSeconds"] = -1), out _, out _), "Reject negative age");
            check(!MeterApiParser.TryReading(json(o => o["freshness"]["staleAfterSeconds"] = 0), out _, out _), "Reject invalid stale threshold");
            check(!MeterApiParser.TryReading("<html>error</html>", out _, out _), "Reject HTML response");
            check(!MeterApiParser.TryReading("[]", out _, out _), "Reject legacy array");
            check(!MeterApiParser.TryReading(Sample + " {}", out _, out _), "Reject trailing JSON");
            check(!MeterApiParser.TryReading(new string('x', MeterApiParser.MaximumResponseCharacters + 1), out _, out _), "Bound response parsing");
            check(read(json(o => o["quality"]["source"] = "simulator")).IsSimulated, "Simulator source cannot hide behind false flag");
            check(read(json(o => o["quality"]["isSimulated"] = true)).IsSimulated, "Simulation flag preserved");

            const string capabilities = "{'schemaVersion':1,'connection':{'mode':'rest-polling','recommendedLatestPollSeconds':3}}";
            check(MeterApiParser.TryPollInterval(capabilities, out var seconds) && seconds == 3, "Server poll recommendation");
            check(MeterApiParser.TryPollInterval(capabilities.Replace(":3", ":0"), out seconds) && !seconds.HasValue, "Zero interval falls back");
            check(!MeterApiParser.TryPollInterval("{}", out _), "Capabilities failure is detectable");

            var session = new MeterReadingSession();
            check(session.Snapshot(0).State == MeterConnectionState.Connecting, "Initial Connecting");
            check(session.Accept(reading, 10), "First valid sample produces event");
            check(session.Snapshot(10).State == MeterConnectionState.Live, "Fresh physical reading is Live");
            check(!session.Accept(reading, 15), "Repeated timestamp produces no event");
            check(session.Snapshot(15).AgeSeconds == 7, "Duplicate cannot rejuvenate sample");
            check(!session.Accept(read(json(o => o["sampleId"] = "changed-id")), 16), "Different ID same timestamp is duplicate");
            check(!session.Accept(read(json(o => o["timestamp"] = "2026-09-07T12:00:00+02:00")), 17), "Timezone-equivalent timestamp deduplicates");
            check(!session.Accept(read(json(o => o["timestamp"] = "2026-09-07T09:59:00Z")), 18), "Out-of-order sample rejected");
            check(session.Snapshot(18).Reading.Timestamp == reading.Timestamp, "Older sample does not overwrite display");
            check(session.Snapshot(38).State == MeterConnectionState.Live, "Inclusive 30-second threshold");
            check(session.Snapshot(39).State == MeterConnectionState.Stale, "Becomes stale without network traffic");
            session.Fail(MeterConnectionState.Offline, "timeout");
            check(session.Snapshot(45).State == MeterConnectionState.Offline && session.Snapshot(45).Reading.PowerW == 29, "Offline retains last-known reading");
            check(session.Snapshot(45).AgeSeconds == 37, "Offline age continues increasing");
            session.Fail(MeterConnectionState.Invalid, "bad JSON");
            check(session.Snapshot(46).State == MeterConnectionState.Invalid && session.Snapshot(46).Reading.PowerW == 29, "Invalid preserves explicitly last-known reading");
            session.Fail(MeterConnectionState.Empty, "404");
            check(session.Snapshot(47).State == MeterConnectionState.Empty, "404 is not Offline");
            check(!session.Accept(reading, 48) && session.Snapshot(48).State == MeterConnectionState.Stale, "Same sample recovery stays stale, no new event");
            var newer = read(json(o => { o["timestamp"] = "2026-09-07T10:00:10Z"; o["powerW"] = 31; }));
            check(session.Accept(newer, 50) && session.Snapshot(50).State == MeterConnectionState.Live, "New timestamp recovers Live");
            check(session.Snapshot(50).Reading.PowerW == 31, "Newest values presented");
            var simulated = read(json(o => o["quality"]["source"] = "simulator"));
            check(session.Accept(simulated, 60) && session.Snapshot(60).State == MeterConnectionState.Simulated, "Server simulator labelled");
            session.Fail(MeterConnectionState.Offline, "timeout");
            check(session.Snapshot(61).Reading.IsSimulated && session.Snapshot(61).State == MeterConnectionState.Offline, "Simulation provenance survives Offline");
            check(!session.Accept(reading, 62), "Source switch does not replay previously seen timestamp");
            var stale = new MeterReadingSession();
            stale.Accept(read(json(o => o["freshness"]["state"] = "stale")), 0);
            check(stale.Snapshot(0).State == MeterConnectionState.Stale, "Server stale flag honoured even with low age");
            log($"{count} REST foundation checks passed.");
            return count;
        }
    }
}
