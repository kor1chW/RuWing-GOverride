using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using GOverride;

public static class Tests
{
    private static int checks;
    public static int Main(string[] directories)
    {
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs ev)
        {
            string filename = new AssemblyName(ev.Name).Name + ".dll";
            foreach (var dir in directories)
            {
                string file = Path.Combine(dir, filename);
                if (File.Exists(file)) return Assembly.LoadFrom(file);
            }
            return null;
        };
        try
        {
            Run();
            CheckResponse();
            CheckLoads();
            Console.WriteLine("PASS state, pitch, loads and alerts, " + checks + " checks");
            HostPolicyTests.Run();
            return 0;
        }
        catch (Exception ex) { Console.WriteLine(ex); return 1; }
    }

    private static void Check(bool success, string label)
    {
        if (!success) throw new Exception(label);
        checks++;
    }

    private static void CheckResponse()
    {
        var law = new PitchResponse();
        foreach (float rate in new[] {.7f, .75f, .9f, 1f})
        foreach (float dt in new[] {1f/30f, 1f/60f, 1f/120f})
        foreach (float sign in new[] {-1f, 1f})
        {
            law.Reset();
            float start = sign * .18f;
            float first = law.Apply(start, sign, rate, 0, dt);
            Check(first * sign > .18f && first * sign < rate, "no initial jump");
            Check(law.Apply(start, sign, rate, 0, dt) == first, "duplicate fixed step");
            float last = first;
            for (int i = 1; i < 50; i++)
            {
                float current = law.Apply(start, sign, rate, i * dt, dt);
                Check(current * sign >= last * sign && current * sign <= rate, "bounded increase");
                if ((i+1)*dt > .25f) Check(current == sign * rate, "no added ceiling");
                last = current;
            }
            Check(law.Apply(-start, -sign, rate, 50*dt, dt) == -first, "instant change of sign");
            Check(law.Apply(0f, 0f, rate, 51*dt, dt) == 0f, "release drops extra rate");
            Check(law.Apply(start, sign, rate, 52*dt, dt) == first, "fresh pull");
            law.Apply(start, sign, rate, 53*dt, dt);
            Check(law.Apply(start, sign, rate, 60*dt, dt) == first, "reset after missing ticks");
            law.Reset();
            Check(law.Apply(start, sign, rate, 61*dt, dt) == first, "revocation");
        }
        Check(OverrideState.PitchRate(.2f, float.NaN, 1) == .2f, "invalid stick");
        Check(OverrideState.PitchRate(.2f, 1, float.PositiveInfinity) == .2f, "invalid airframe rate");
        foreach (float native in new[] {.1f,.2f,.4f,.7f,.99f})
        {
            float last = 0f;
            for (int i = 0; i <= 100; ++i)
            {
                float x = i / 100f;
                float y = OverrideState.PitchRate(native*x, x, 1);
                Check(y >= last && y >= native*x && y <= x+.000001f, "continuous partial input");
                last = y;
            }
        }
    }

    private static void CheckLoads()
    {
        var cues = new LoadCues();
        Check(cues.Read(1, .2f, 0) == null, "normal flight");
        Check(cues.Read(17f, .35f, 1) == "PILOT G", "pilot only");
        Check(cues.Read(5, .82f, 1.4f) == "PILOT G / WING", "both peaks visible");
        Check(cues.Read(2, 0, 1.7f) == "WING LOAD", "wing only");
        Check(cues.Read(1, 0, 2) == null, "alerts expire");
        cues.Read(20, 1, 3);
        cues.Reset();
        Check(cues.Read(1, 0, 3) == null, "new aircraft");
        Check(LoadHistory.Ratio(2, 4) == .5f && LoadHistory.Ratio(1, 0) == 0 &&
              LoadHistory.Ratio(1, float.PositiveInfinity) == 0 &&
              LoadHistory.Ratio(float.NaN, 1) == 0, "missing or unbreakable joint");
        foreach (int hz in new[] {30,60,120})
        {
            var link = new LoadHistory();
            float dt = 1f/hz;
            for (int i = 0; i < 8*hz; ++i) link.Sample(.65f, dt);
            Check(link.Capacity == 1, "low load");
            for (int i = 0; i < 2*hz; ++i) link.Sample(.85f, dt);
            Check(link.Capacity == 1, "do not weaken under current peak");
            Check(link.Sample(.4f, dt) && Math.Abs(link.Capacity - .994f) < .00001f, "exposure time");
            Check(!link.Sample(.2f, dt), "do not apply twice");
            for (int i = 0; i < 15*hz; ++i) link.Sample(1f, dt);
            link.Sample(.1f, dt);
            Check(Math.Abs(link.Capacity - .88f) < .00001f, "bounded fatigue");
            Check(new LoadHistory().Capacity == 1f, "independent joint");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        const Limits all = Limits.Both, off = Limits.None;
        var s = new OverrideState();
        foreach (bool toggle in new[]{true, false})
        for (int selected = 1; selected <= 3; ++selected)
        for (int allow = 0; allow <= 3; ++allow)
        for (int supported = 0; supported <= 3; ++supported)
        {
            s.Reset();
            s.Input(toggle, true, true, false, (Limits)selected, (Limits)supported, (Limits)allow, 100f);
            Limits expected = (Limits)(selected & supported & allow);
            Check(s.Active == expected, "No escalation of privileges");
            if (expected == off)
            {
                Check(s.Label(101.99f) == ((selected & supported) == 0 ? "UNAVAILABLE" : "HOST RESTRICTED"),
                      "Refusal reason and duration");
                Check(s.Label(102f) == null, "Refusal not cleared");
            }
            else Check(s.Label(104f) != null, "Active label should persist");
            s.Input(toggle, false, true, false, all, all, all, 105);
            Check(s.Active == expected, "No activation on grant or autorepeat");
            s.Input(toggle, false, false, false, all, all, all, 106);
            Check(s.Active == (toggle ? expected : off), "Release semantics");
            if (toggle && expected != off)
            {
                s.Input(true, true, true, false, all, all, all, 107);
                Check(s.Active == off && s.Label(108) == null, "Second press");
            }
        }
        s.Reset();
        s.Input(true, true, true, false, all, all, all, 0);
        Check(s.Label(1) == "G + AOA OFF", "Combined");
        s.Restrict(Limits.AoA);
        Check(s.Label(2) == "AOA LIM OFF", "Partial revocation");
        s.Restrict(all);
        Check(s.Active == Limits.AoA, "Do not reinstate without reactivation");
        s.Restrict(off);
        Check(s.Label(3) == null, "Disconnected");
        s.Input(true, true, true, false, all, all, off, 4);
        s.Input(true, true, true, false, all, all, Limits.G, 5);
        Check(s.Label(5) == "G LIM OFF", "Immediate recovery from refusal");
        s.Input(true, false, false, true, all, all, all, 5);
        Check(s.Active == off && s.Label(5) == null, "Disconnect clears toggle");
        s.Input(false, true, true, false, all, all, all, 6);
        s.Input(false, true, true, false, all, all, all, 7);
        s.Input(false, false, true, true, all, all, all, 8);
        Check(s.Active == all, "Remaining key");
        s.Input(false, false, false, false, all, all, all, 9);
        Check(s.Active == off, "Last release");
        float last = 0;
        for (int i = 0; i <= 1000; i++)
        {
            float x = i / 1000f;
            float native = .35f * x;
            float rate = OverrideState.PitchRate(native, x, 1);
            Check(rate >= last && rate >= native && rate <= x + 1e-6f, "Monotonic pitch");
            Check(rate == -OverrideState.PitchRate(-native, -x, 1), "Sign symmetry");
            Check(x > .30f || rate == native, "Precision zone");
            last = rate;
        }
        Check(last == 1, "Full authority");
        Check(OverrideState.PitchRate(.7f, 1, .6f) == .7f, "Never reduce native authority");
    }
}
