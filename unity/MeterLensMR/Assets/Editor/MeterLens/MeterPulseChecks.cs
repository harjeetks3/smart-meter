using System;

namespace MeterLens.Diagnostics
{
    public static class MeterPulseChecks
    {
        public static int Run(Action<string> log)
        {
            int count = 0;
            Action<bool,string> check = (ok,name) => { if (!ok) throw new Exception("FAIL " + name); count++; log("PASS " + name); };
            Func<int,double?,MeterReading> sample = (t,w) => new MeterReading("test", t.ToString(),
                DateTimeOffset.Parse("2026-09-08T00:00:00Z").AddSeconds(t), null, w, 5, 0, "meter", false, "ok", "complete", 0,30);
            var p = new MeterPulsePolicy();
            check(!p.WarningEnabled && p.ThresholdW == 2000 && p.Suspended, "Warning off by default");
            check(p.Observe(sample(0,29),0,true) == MeterPulseCue.None, "Startup baseline emits no pulse");
            check(p.Observe(sample(1,29),0,true) == MeterPulseCue.Normal, "Same watts at new timestamp emits pulse");
            check(p.Observe(sample(1,200),0,true) == MeterPulseCue.None, "Duplicate timestamp ignores changed value");
            check(p.Observe(sample(0,9999),0,true) == MeterPulseCue.None, "Older response emits no pulse");
            var tick = new MeterReading("test", "changed id", sample(1,29).Timestamp.Value.AddTicks(1), null, 29,5,0,"meter",false,"ok","complete",0,30);
            check(p.Observe(tick,0,true) == MeterPulseCue.Normal, "Exact timestamp precision preserved");
            p.ConfigureWarning(true,2000);
            check(p.Observe(sample(2,2200),0,true) == MeterPulseCue.None && !p.HighUsage, "Threshold enabling uses new baseline, one high is not alarm");
            check(p.Observe(sample(2,2200),0,true) == MeterPulseCue.None && !p.HighUsage, "Duplicate does not satisfy warning dwell");
            check(p.Observe(sample(3,2200),0,true) == MeterPulseCue.HighUsage && p.HighUsage, "Two distinct high readings enter once");
            check(p.Observe(sample(4,2300),0,true) == MeterPulseCue.Normal, "Sustained high does not repeat stronger transition");
            p.Observe(sample(5,1900),0,true);
            check(p.HighUsage, "Hysteresis band holds high state");
            p.Observe(sample(6,1700),0,true);
            check(p.HighUsage, "One low does not clear warning");
            p.Observe(sample(6,1700),0,true);
            check(p.HighUsage, "Duplicate low does not clear warning");
            p.Observe(sample(7,1700),0,true);
            check(!p.HighUsage, "Two distinct readings below 90% clear warning");
            p.Observe(sample(8,-5000),0,true); p.Observe(sample(9,-5000),0,true);
            check(!p.HighUsage, "Export magnitude never triggers import alarm");
            p.Observe(sample(10,2500),0,true); p.Observe(sample(11,2500),0,true);
            p.Suspend();
            check(p.HighUsage && p.Suspended, "Interruption retains last-known warning, suspends current claim");
            check(p.Observe(sample(11,2500),0,true) == MeterPulseCue.None && p.Suspended, "Repeated reconnect response cannot resume effects");
            check(p.Observe(sample(12,2500),0,true) == MeterPulseCue.None && !p.Suspended, "Fresh recovery establishes nonanimated baseline");
            check(p.Observe(sample(13,null),0,true) == MeterPulseCue.None && p.Suspended, "Missing power suspends effects");
            check(p.Observe(sample(14,double.NaN),0,true) == MeterPulseCue.None, "NaN rejected");
            check(p.Observe(sample(15,double.PositiveInfinity),0,true) == MeterPulseCue.None, "Infinity rejected");
            check(p.Observe(sample(16,3000),0,false) == MeterPulseCue.None && p.Suspended, "Ineligible spatial/transport state cannot emit");
            check(p.Observe(sample(17,3000),0,true) == MeterPulseCue.None, "Return from placement/tracking starts baseline");
            check(p.Observe(sample(18,3000),1,true) == MeterPulseCue.None && !p.HighUsage, "New source session clears warning and baseline");
            p.Observe(sample(19,3000),1,true); p.ConfigureWarning(false,2000);
            check(!p.HighUsage, "Warning off clears warning");
            p.ConfigureWarning(true,3000);
            p.Observe(sample(20,3000),1,true); p.Observe(sample(21,3000),1,true);
            check(!p.HighUsage, "Exact threshold does not exceed threshold");
            p.Observe(sample(22,4000),1,true); p.Observe(sample(23,4000),1,true);
            p.Observe(sample(24,2700),1,true); p.Observe(sample(25,2700),1,true);
            check(p.HighUsage, "Exact 90% boundary holds warning");
            p.ConfigureWarning(true,5000);
            check(!p.HighUsage, "Threshold change clears old warning");
            bool threw = false; try { p.ConfigureWarning(true,double.NaN); } catch (ArgumentOutOfRangeException) { threw = true; }
            check(threw, "Invalid threshold rejected");
            var demo = new MeterReading("demo:fixture",null,null,null,6000,5,0,"simulator",true,"ok","fixture",0,30);
            check(p.Observe(demo,2,true,0) == MeterPulseCue.None, "Local Demo uses elapsed baseline without fake timestamp");
            check(p.Observe(demo,2,true,0) == MeterPulseCue.None, "Demo duplicates ignored");
            check(p.Observe(demo,2,true,2) == MeterPulseCue.HighUsage && p.HighUsage, "Two Demo high samples exercise warning");
            check(p.Observe(sample(30,6000),2,true,4) == MeterPulseCue.None, "Physical reading cannot masquerade as local Demo");
            check(p.Observe(demo,2,true) == MeterPulseCue.None, "Undated reading cannot enter live policy");
            check(p.Observe(demo,2,true,double.NaN) == MeterPulseCue.None, "Invalid Demo clock rejected");
            check(p.Observe(sample(31,1),3,true) == MeterPulseCue.None && !p.HighUsage, "Return to Live clears Demo warning");
            var isolated = new MeterPulsePolicy(); isolated.ConfigureWarning(true,2000);
            isolated.Observe(sample(0,100),0,true); isolated.Observe(sample(1,3000),0,true);
            isolated.Observe(sample(2,100),0,true);
            check(!isolated.HighUsage, "Isolated spike is not a sustained warning");
            isolated.Observe(sample(3,3000),0,true); isolated.Suspend();
            isolated.Observe(sample(4,3000),0,true);
            check(!isolated.HighUsage, "Interruption resets consecutive high count");
            var invalid = new MeterReading("test", "invalid", sample(5,3000).Timestamp, null, 3000,5,0,"meter",false,"invalid","complete",0,30);
            check(isolated.Observe(invalid,0,true) == MeterPulseCue.None && isolated.Suspended, "Invalid quality cannot pulse or alarm");
            check(isolated.Observe(sample(6,0),0,true) == MeterPulseCue.None, "Genuine zero can establish recovered baseline");
            check(isolated.Observe(sample(7,0),0,true) == MeterPulseCue.Normal, "Genuine zero remains a valid new reading");
            isolated.Observe(sample(7,0),0,false);
            check(isolated.Suspended, "Ineligible duplicate still suspends existing effects");
            log($"{count} pulse policy checks passed."); return count;
        }
    }
}
