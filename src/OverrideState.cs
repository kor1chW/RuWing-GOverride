using System;

namespace GOverride
{
    [Flags]
    internal enum Limits { None = 0, G = 1, AoA = 2, Both = 3 }

    // One instance per pilot. Only a fresh press can widen the current grant.
    internal sealed class OverrideState
    {
        internal Limits Active { get; private set; }
        private string refusal;
        private float expires;

        internal void Reset()
        {
            Active = Limits.None;
            refusal = null;
        }

        internal void Restrict(Limits eligible)
        {
            Active &= eligible;
        }

        internal void Input(bool toggle, bool pressed, bool held, bool lost,
                            Limits selected, Limits supported, Limits allowed, float now)
        {
            bool wasOn = Active != Limits.None;
            Restrict(selected & supported & allowed);
            if ((toggle && (lost || (pressed && wasOn))) || (!toggle && !held))
            {
                Active = Limits.None;
                return;
            }
            if (!pressed || wasOn) return;
            Active = selected & supported & allowed;
            refusal = null;
            if (Active == Limits.None)
            {
                refusal = (selected & supported) == 0 ? "UNAVAILABLE" : "HOST RESTRICTED";
                expires = now + 2f;
            }
        }

        internal string Label(float now)
        {
            switch (Active)
            {
                case Limits.G: return "G LIM OFF";
                case Limits.AoA: return "AOA LIM OFF";
                case Limits.Both: return "G + AOA OFF";
                default: return now < expires ? refusal : null;
            }
        }

        // Keep small inputs precise. At speed the gap between the stock
        // command and full travel is large, so ease into it more gradually.
        // The end point is the airframe's own pitch rate, with no second G cap.
        internal static float PitchRate(float native, float pitch, float maxRate)
        {
            float x = Math.Abs(pitch);
            if (!(x > .30f) || x > 1.001f || !(maxRate > 0) || float.IsInfinity(maxRate)) return native;
            float target = pitch * maxRate;
            if (Math.Abs(target) <= Math.Abs(native)) return native;
            if (x >= 1f) return target;
            float t = (x - .30f) / .70f;
            float gap = 1f - Math.Abs(native / target);
            float blend = t*t*(3f - 2f*t) - gap * 3f*t*t*(1f-t)*(1f-t);
            return native + (target - native) * blend;
        }
    }

    // Slew only the increase above normal input. Never hold a released input
    // or feed the old direction into a reversal. The game still owns its
    // low-speed correction, actuator speed, stability feedback and PID.
    internal sealed class PitchResponse
    {
        private float extra;
        private float lastTick;
        private bool started;

        internal void Reset()
        {
            extra = 0;
            started = false;
        }

        internal float Apply(float native, float pitch, float maxRate, float time, float dt)
        {
            float desired = OverrideState.PitchRate(native, pitch, maxRate);
            float change = desired - native;
            if (change == 0 || !(dt > 0) || float.IsNaN(change) || float.IsInfinity(change))
            {
                Reset();
                return native;
            }
            if (started && (time < lastTick || time - lastTick > dt * 1.6f)) Reset();
            if (change * extra < 0) Reset();
            // A full step at low speed needs little extra command. A fast
            // pull at high speed reaches full travel in at most 0.24 s.
            if (!started || time != lastTick)
            {
                float step = maxRate * (dt / .24f);
                extra += change > 0 ? step : -step;
            }
            if (Math.Abs(extra) >= Math.Abs(change)) extra = change;
            started = true;
            lastTick = time;
            return extra == change ? desired : native + extra;
        }
    }
}
