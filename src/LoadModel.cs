using System;

namespace GOverride
{
    // One accumulator per structural joint, in game seconds. Damage is
    // committed on unloading. A single spike cannot break a wing twice.
    internal struct LoadHistory
    {
        private float exposure;
        private float reduction;
        internal float Capacity { get { return 1f - reduction; } }

        internal bool Sample(float load, float dt)
        {
            if (!(dt > 0) || dt > .1f || !(load >= 0) || float.IsInfinity(load)) return false;
            if (load > .70f)
            {
                float severity = Math.Min(1f, (load - .70f) / .30f);
                exposure = Math.Min(10f, exposure + severity * severity * dt);
            }
            if (load > .55f) return false;
            // Up to 12 percent after 10 equivalent seconds near rated load.
            float next = exposure * .012f;
            if (next - reduction < .0001f) return false;
            reduction = next;
            return true;
        }

        internal static float Ratio(float value, float limit)
        {
            if (!(limit > 0) || float.IsInfinity(limit) || !(value >= 0) || float.IsInfinity(value))
                return 0;
            return value / limit;
        }
    }

    // Independent indications, kept visible through short peaks. Pilot G
    // uses the same acceleration magnitude as the game's injury check.
    internal sealed class LoadCues
    {
        private float pilotUntil = -1, wingUntil = -1;
        internal void Reset() { pilotUntil = wingUntil = -1; }

        internal string Read(float pilotG, float wing, float now)
        {
            if (pilotG >= 16f && !float.IsInfinity(pilotG)) pilotUntil = now + .55f;
            if (wing >= .80f && !float.IsInfinity(wing)) wingUntil = now + .55f;
            bool p = now < pilotUntil, w = now < wingUntil;
            if (p && w) return "PILOT G / WING";
            if (p) return "PILOT G";
            if (w) return "WING LOAD";
            return null;
        }
    }
}
