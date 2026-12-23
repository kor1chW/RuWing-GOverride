using System;
using System.Collections.Generic;
using UnityEngine;
using BepInEx.Logging;

namespace GOverride
{
    // Only the active local aircraft is observed. No shared aircraft data,
    // part definitions, pilot health or damage callbacks are modified.
    internal sealed class AirframeLoads
    {
        private sealed class Link
        {
            internal Joint joint;
            private float force, torque, lastForce, lastTorque;
            private LoadHistory history;
            private bool changed;

            internal Link(Joint j)
            {
                joint = j;
                force = lastForce = j.breakForce;
                torque = lastTorque = j.breakTorque;
            }

            internal void Restore()
            {
                if (!changed || !joint) return;
                if (joint.breakForce == lastForce) joint.breakForce = force;
                if (joint.breakTorque == lastTorque) joint.breakTorque = torque;
                changed = false;
            }

            internal float Sample(bool fatigue, float dt)
            {
                if (!joint || !joint.connectedBody) return 0f;
                float f = joint.breakForce, m = joint.breakTorque;
                float load = Math.Max(LoadHistory.Ratio(joint.currentForce.magnitude, f),
                                      LoadHistory.Ratio(joint.currentTorque.magnitude, m));
                if (!fatigue || f != lastForce || m != lastTorque) return load;
                if (history.Sample(load, dt))
                {
                    changed = true;
                    if (force > 0 && !float.IsInfinity(force))
                    {
                        joint.breakForce = force * history.Capacity;
                        lastForce = joint.breakForce;
                    }
                    if (torque > 0 && !float.IsInfinity(torque))
                    {
                        joint.breakTorque = torque * history.Capacity;
                        lastTorque = joint.breakTorque;
                    }
                }
                return load;
            }
        }

        private readonly List<Link> links = new List<Link>();
        private readonly LoadCues cues = new LoadCues();
        private Aircraft owner;
        private bool aging, failed;
        private readonly ManualLogSource log;
        internal string Alert { get; private set; }

        internal AirframeLoads(ManualLogSource logger) { log = logger; }

        internal void Clear()
        {
            foreach (Link l in links)
            {
                try { l.Restore(); }
                catch (Exception ex) { log.LogWarning("Unable to restore joint: " + ex.Message); }
            }
            links.Clear();
            owner = null;
            aging = false;
            Alert = null;
            cues.Reset();
        }

        private static bool Wing(string name)
        {
            return name != null && name.IndexOf("wing", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Attach(Aircraft a, bool fatigue)
        {
            Clear();
            owner = a;
            aging = fatigue;
            var seen = new HashSet<int>();
            foreach (UnitPart part in a.GetAllParts())
            {
                AeroPart body = part as AeroPart;
                if (!body || body.IsDetached() || body.Joints == null) continue;
                foreach (PartJoint attachment in body.Joints)
                {
                    Joint joint = attachment.joint;
                    if (!joint || !joint.connectedBody || !seen.Add(joint.GetInstanceID())) continue;
                    if (Wing(body.name) || Wing(joint.connectedBody.name)) links.Add(new Link(joint));
                }
            }
        }

        internal void Tick(Aircraft a, bool active, bool fatigue)
        {
            if (failed) return;
            try
            {
                fatigue = fatigue && GameManager.gameState == GameState.SinglePlayer;
                if ((!active && !fatigue) || !a || !FlightHooks.Manual(a) || !GameManager.IsLocalAircraft(a))
                {
                    if (!ReferenceEquals(owner, null)) Clear();
                    return;
                }
                if (!ReferenceEquals(owner, a) || aging != fatigue) Attach(a, fatigue);
                float peak = 0;
                foreach (Link link in links)
                    peak = Math.Max(peak, link.Sample(fatigue, Time.fixedDeltaTime));
                float pilotG = 0f;
                foreach (Pilot p in a.pilots)
                    if (p != null && p.currentState is PilotPlayerState) pilotG = p.GetAccel().magnitude;
                Alert = cues.Read(pilotG, peak, Time.fixedTime);
            }
            catch (Exception ex)
            {
                failed = true;
                Clear();
                log.LogWarning("Load monitoring unavailable: " + ex.Message);
            }
        }
    }
}
