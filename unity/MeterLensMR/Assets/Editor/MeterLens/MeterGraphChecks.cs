using System;
using MeterLens;

namespace MeterLens.Diagnostics
{
    public static class MeterGraphChecks
    {
        public static int Run(Action<string> log)
        {
            int count = 0;
            Action<bool,string> check = (ok,name) => { if (!ok) throw new Exception("FAIL " + name); count++; log("PASS " + name); };
            Func<int,double?,string,MeterReading> sample = (seconds,power,source) => new MeterReading("test", seconds.ToString(),
                DateTimeOffset.Parse("2026-09-08T00:00:00Z").AddSeconds(seconds), null, power, 5.2, 0,
                source, source == "simulator", power.HasValue ? "ok" : "partial", "complete", 1, 30);
            var b = new MeterGraphBuffer();
            check(b.Points.Count == 0 && b.Nearest(0.5) == -1, "Empty graph and selection");
            check(b.Add(sample(0,0,"meter")), "Accept real zero");
            check(b.Points[0].PowerW == 0 && b.Points[0].BreakBefore, "Single point remains zero, starts segment");
            check(b.Nearest(1) == 0, "Single point selection");
            check(!b.Add(sample(0,32,"meter")), "Duplicate time does not append changed values");
            check(!b.Add(sample(-1,32,"meter")), "Older time rejected");
            check(b.Add(sample(10,29,"meter")), "New timestamp appended");
            check(!b.Points[1].BreakBefore, "Normal cadence connected");
            check(b.Add(sample(11,29,"meter")), "Same wattage new time appended");
            check(b.Nearest(0.85) == 1, "Nearest uses actual timestamps, not array spacing");
            check(b.Add(sample(20,null,"meter")), "Missing power retained as gap");
            check(b.Add(sample(21,50,"meter")) && b.Points[4].BreakBefore, "Line breaks after missing power");
            check(b.Add(sample(52,50,"meter")) && b.Points[5].BreakBefore, "Long gap breaks line");
            check(b.Add(sample(82,-12,"meter")) && !b.Points[6].BreakBefore, "Exact threshold connects signed export");
            check(b.MinimumW < -12 && b.MaximumW > 50, "Scale includes signed power and zero with padding");
            double max = b.MaximumW, min = b.MinimumW;
            b.Add(sample(83,1,"meter"));
            check(b.MaximumW == max && b.MinimumW == min, "Scale does not shrink on quiet sample");
            b.MarkBreak(); b.Add(sample(84,1,"meter"));
            check(b.Points[b.Points.Count-1].BreakBefore, "Transport interruption breaks continuity");
            int before = b.Points.Count;
            check(!b.Add(sample(85,double.NaN,"meter")) && b.Points.Count == before, "Nonfinite input rejected");
            check(!b.Add(sample(85,double.PositiveInfinity,"meter")), "Infinite input rejected");
            b.Add(sample(85,4,"simulator"));
            check(b.Points.Count == 1 && b.Points[0].Reading.IsSimulated, "Source change clears physical samples");
            b.Clear(false);
            for (int i = 0; i < 140; i++) b.Add(sample(i, i, "meter"));
            check(b.Points.Count == 120, "Bounded to 120 samples");
            check(b.Points[0].Reading.PowerW == 20, "Evicts oldest sample");
            var selected = b.Points[50];
            b.Add(sample(140,140,"meter"));
            check(ReferenceEquals(b.Points[49],selected), "Selection identity stable during eviction");
            check(b.Nearest(-1) == 0 && b.Nearest(2) == 119, "Selection clamps to visible range");
            b.Clear(true);
            check(b.IsDemo && b.Points.Count == 0 && b.MinimumW == 0 && b.MaximumW == 1, "Demo clears data and scale");
            var demo = new MeterReading("demo:fixture",null,null,null,42,null,null,"simulator",true,"partial","fixture",0,30);
            check(b.Add(demo,0), "Demo elapsed timeline needs no fabricated timestamp");
            check(!b.Add(demo,0), "Demo duplicate elapsed time ignored");
            check(!b.Add(sample(1,1,"meter"),2), "Physical source cannot enter Demo");
            b.Clear(false);
            check(!b.Add(demo), "Undated demo cannot enter Live graph");
            check(b.Add(sample(1,double.MaxValue,"meter")) && !double.IsInfinity(b.MaximumW), "Extreme finite scale stays finite");
            check(b.Add(sample(2,-double.MaxValue,"meter")) && !double.IsInfinity(b.MinimumW), "Extreme negative scale stays finite");
            log($"{count} graph checks passed."); return count;
        }
    }
}
