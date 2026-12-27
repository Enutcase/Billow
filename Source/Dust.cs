using System; using System.Linq; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // Dust that wheels, sliding wrecks and touchdowns raise. It uses the trails: rolling smoke in air, thrown grains that fall back where there is none
    public partial class Core
    {
        class Foot
        {
            public Part part; public ModuleWheelBase wheel; public Component hub; public Func<bool> rolls; public Func<Vector3> spot; public Foot[] hubs, along; public Collider[] shell; public float look; public Trail line; public Vector3 at; public float side, back, wide = 0.28f, tyre = 0.35f; public bool slide;
            // Anything that touches the ground and moves raises dust. The game only says that a part touches, not where: the lowest solid point of the part, or the wheel itself where it can be asked (a gear's part sits where its leg is mounted, metres away)
            public Vector3 Touch() { return hub != null ? spot != null ? spot() : hub.transform.position : (wheel.wheelColliderHost != null ? wheel.wheelColliderHost : wheel.wheelTransform != null ? wheel.wheelTransform : part.transform).position; }
            // a part that slides: from the lowest solid point towards one side. The slight lean (about 3 degrees) picks the end of a side that lies flat, but not an end that is up in the air
            Vector3 Low(Vector3 up, Vector3 lean)
            {
                Vector3 from = part.transform.position, d = (lean * 0.05f - up).normalized, best = from; float most = -1e9f; if (shell != null) foreach (var c in shell) { if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue; Vector3 p = c.ClosestPoint(from + d * 200); float m = Vector3.Dot(p - from, d); if (m > most) { most = m; best = p; Vector3 z = c.bounds.size; wide = Mathf.Clamp(Mathf.Min(z.x, Mathf.Min(z.y, z.z)) * 0.6f, 0.28f, 0.9f); } } return best;
            }
            // dust along all of it that lies on the ground: side by side across the way it slides, and from its front end, so that it runs back under the whole length
            public void Drag(Vector3 up, Vector3 right, Vector3 way, List<Foot> to)
            {
                Vector3 l = Low(up, way * 0.6f - right), r = Low(up, way * 0.6f + right); float w = Mathf.Abs(Vector3.Dot(r - l, right)); int n = Mathf.Clamp(Mathf.FloorToInt(w / (2.2f * wide)) + 1, 1, 5); if (along == null) along = new Foot[5]; float gap = n > 1 ? w / (n - 1) : 0;
                for (int i = 0; i < n; i++) { var f = along[i] ?? (along[i] = new Foot { part = part, slide = true }); f.at = Vector3.Lerp(l, r, n > 1 ? i / (n - 1f) : 0.5f); f.wide = Mathf.Max(wide, Mathf.Min(gap * 0.42f, 2)); to.Add(f); }
            }
            // wheels of other mods. KSPWheel (Adjustable Landing Gear, Kerbal Foundries) has its own wheel and only tells the game that the part touches the ground, which looks just like a sliding wreck
            public void Look()
            {
                look = Time.time + 3; var all = new List<Foot>(); var body = new List<Collider>();
                foreach (var c in part.GetComponentsInChildren<Component>(false))
                {
                    if (c == null) continue; var w = c as WheelCollider; bool other = c.GetType().FullName == "KSPWheel.KSPWheelCollider"; var s = c as Collider; if (w == null && !other && (s == null || s.isTrigger || s is MeshCollider && !((MeshCollider)s).convex) || c.GetComponentInParent<Part>() != part) continue; if (w == null && !other) { body.Add(s); continue; }
                    Foot was = hubs == null ? null : Array.Find(hubs, x => x.hub == c); if (was != null) { all.Add(was); continue; } var f = new Foot { part = part, hub = c }; if (w != null) { f.rolls = () => w.enabled && w.isGrounded; f.tyre = w.radius * Mathf.Abs(w.transform.lossyScale.y); }
                    else { var g = c.GetType().GetProperty("isGrounded")?.GetGetMethod(); var h = c.GetType().GetProperty("worldHitPos")?.GetGetMethod(); if (g == null || g.ReturnType != typeof(bool)) continue; f.rolls = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), c, g); if (h != null && h.ReturnType == typeof(Vector3)) f.spot = (Func<Vector3>)Delegate.CreateDelegate(typeof(Func<Vector3>), c, h); } if (other) { var z = c.GetType().GetProperty("radius"); if (z != null && z.PropertyType == typeof(float)) f.tyre = (float)z.GetValue(c, null); } f.tyre = Mathf.Clamp(f.tyre, 0.05f, 3); all.Add(f);
                }
                hubs = all.ToArray(); shell = body.ToArray();
            }
        }
        class Tread { public List<Foot> feet = new List<Foot>(); public int count = -1; public float air, fall, wait; public bool down; public Vector3 vel; }
        readonly Dictionary<Vessel, Tread> treads = new Dictionary<Vessel, Tread>(); readonly List<Foot> touch = new List<Foot>(), lanes = new List<Foot>(); public static string dustNote = ""; public static int landings;
        // soot = dust per metre of path; jump: thrown up at this speed; g > 0 = no air, it falls
        static Node Grain(Vector3d at, Vector3 vel, float r0, float amount, float life, float spread, float g, Color c, bool link) => new Node { pos = at, from = at, vel = vel, r0 = r0, show = 1, soot = amount * Options.density * Tune.dust.v, sootLife = life * Tune.dustLast.v, wetLife = 1, cool = 5, lin = g > 0 ? spread : 3, grow = g > 0 ? 1e6f : spread, drag = g > 0 ? 1e6f : 0.7f, fall = g, floor = g > 0 ? (float)(at.magnitude - me.body.Radius) : 0, ash = c, link = link };
        void Treads(float dt)
        {
            if (treads.Count > 0 && Time.frameCount % 300 == 0) foreach (var k in treads.Keys.Where(x => x == null || !x.loaded).ToList()) treads.Remove(k); if (cam == null) return;
            float g = (float)(body.GeeASL * 9.80665), pa = body.atmosphere ? 1 : 0; int busy = 0; dustNote = "";
            foreach (var v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v.packed || v.isEVA || v.parts.Count == 0 || busy > 15 || v.heightFromTerrain > 60 && v.radarAltitude > 60 || (v.transform.position - cam.transform.position).sqrMagnitude > 9e6f) continue; Tread t; if (!treads.TryGetValue(v, out t)) treads[v] = t = new Tread { down = v.LandedOrSplashed };
                if (t.count != v.parts.Count) { t.count = v.parts.Count; t.feet.Clear(); foreach (var p in v.parts) t.feet.Add(new Foot { part = p, wheel = p.FindModuleImplementing<ModuleWheelBase>() }); foreach (var f in t.feet) if (f.wheel != null) f.tyre = Mathf.Clamp(f.wheel.radius * f.part.rescaleFactor, 0.05f, 3); }
                Vector3 vel = v.srf_velocity, up = (v.transform.position - (Vector3)origin).normalized; float drop = -Vector3.Dot(t.vel, up); bool on = false; Vector3 flat = Vector3.ProjectOnPlane(vel, up); float u = flat.magnitude; Vector3 way = u > 0.5f ? flat / u : Vector3.forward, right = Vector3.Cross(up, way);
                Vector3 mid = v.CoM; touch.Clear(); lanes.Clear(); RaycastHit hit; Vector3 floor = Vector3.zero;
                foreach (var f in t.feet)
                {
                    if (f.part == null) { t.count = -1; continue; } bool wheel = f.wheel != null && f.wheel.isGrounded; f.slide = !wheel && f.part.GroundContact; if (!wheel && !f.slide) continue; on = true; if (u < 1.5f) continue;
                    if (f.slide) { if (Time.time > f.look) f.Look(); int had = touch.Count; if (f.wheel == null) foreach (var h in f.hubs) if (h.hub != null && h.rolls()) touch.Add(h); if (touch.Count == had && floor == Vector3.zero) floor = Physics.Raycast(f.part.transform.position + up * 4, -up, out hit, 40, 1 << 15, QueryTriggerInteraction.Ignore) && Vector3.Dot(hit.normal, up) > 0.5f ? hit.normal : up; if (touch.Count == had) f.Drag(floor, right, way, touch); } else touch.Add(f);
                }
                foreach (var f in touch)
                {
                    if (!f.slide) f.at = f.Touch() - way * (f.tyre * 0.9f + 0.1f);   // a tyre throws dirt off its trailing edge; in front it only presses it down
                    Vector3 q = f.at - mid; f.side = Vector3.Dot(q, right); f.back = Vector3.Dot(q, way) * (f.slide ? -1 : 1) - (f.line != null && f.line.live ? 0.5f : 0);   // the one that draws already keeps drawing unless another is clearly further back
                }
                // one trail for each track: the last wheel in it, or the front of whatever slides in it
                touch.Sort((a, c) => a.back.CompareTo(c.back)); foreach (var f in touch) { bool behind = false; foreach (var o in lanes) if (Mathf.Abs(o.side - f.side) < Mathf.Max(0.7f, (f.slide ? f.wide : 0) + (o.slide ? o.wide : 0))) { behind = true; break; } if (!behind && lanes.Count < 8) lanes.Add(f); }
                double alt = body.GetAltitude(v.CoM); float thick = pa > 0 ? (float)body.GetDensity(body.GetPressure(alt), body.GetTemperature(alt)) / 1.2f : 0; bool air = thick > 0.008f; float load = Mathf.Sqrt(Mathf.Clamp(v.GetTotalMass(), 0.2f, 60)), share = Mathf.Min(1, Mathf.Sqrt(2f / Mathf.Max(lanes.Count, 1)));
                for (int k = 0; k < lanes.Count; k++)
                {
                    var f = lanes[k]; if (trails.Count > Budget.Trails(170)) break; Vector3 p = f.at; if (!Physics.Raycast(p + up * 2, -up, out hit, 6, 1 << 15, QueryTriggerInteraction.Ignore) || body.ocean && body.GetAltitude(hit.point) < 0.2 || f.slide && hit.distance > 2.6f) continue; var soil = Ground.Under(body, hit.point, hit.normal, hit.collider);
                    float power = soil.loose * share * Mathf.Clamp01((u - 1.5f) / (f.slide ? 8 : 16) / soil.hold * 40) * Mathf.Clamp(load * 0.55f, 0.35f, f.slide ? Mathf.Lerp(1.8f, 4, Mathf.InverseLerp(0.28f, 0.9f, f.wide)) : 1.8f); if (power < 0.03f || soil.loose < 0.12f) continue; if (f.line == null || !trails.Contains(f.line)) trails.Add(f.line = new Trail { kind = "dust" });
                    float r = f.slide ? f.wide : 0.28f, rise = air ? 0.5f + u * 0.03f : Mathf.Min(0.6f + u * 0.16f, 5), wob = Mathf.PerlinNoise(Time.time * 6, (f.part.persistentId % 97) * 9.1f + 3); Vector3 off = LocalDir((Vector3d)(up * rise * (0.5f + wob) + (f.slide ? Vector3.zero : right * (Mathf.Clamp(f.side, -1, 1) * u * 0.03f)) + flat * (air ? 0.12f : -0.12f)));
                    var q = Grain(Local(hit.point + up * r * 0.6f), off, r, power * (0.7f + 0.6f * wob) * (air ? 2.1f : 0.8f), air ? Mathf.Lerp(3, 11, Mathf.Sqrt(Mathf.Clamp01(thick))) : 2.2f * rise / g * 0.7f, air ? (0.6f + 0.36f * Mathf.Pow(u * load, 1f / 3)) : 0.5f, air ? 0 : g, soil.colour, true); q.lift = air ? 0.25f * Mathf.Clamp01(thick) : 0;
                    f.line.Put(q, true, Mathf.Clamp(u * 0.05f, 0.4f, 6)); fed.Add(f.line); busy++; dustNote += (f.slide ? "slide " : "wheel ") + soil.name + " " + power.ToString("0.00") + " at " + u.ToString("0") + " m/s; ";
                }
                // a touchdown: dust pressed out from under it on every side
                if (on && !t.down && t.air > 0.5f && Time.time > t.wait && drop > 0.5f && Physics.Raycast(mid, -up, out hit, 80, 1 << 15, QueryTriggerInteraction.Ignore) && !(body.ocean && body.GetAltitude(hit.point) < 0.2)) { t.wait = Time.time + 1; Puff(hit.point, up, Ground.Under(body, hit.point, hit.normal, hit.collider), drop, load, Girth(v, up), air, thick, g, flat * 0.3f); }
                t.air = on ? 0 : t.air + dt; t.down = on; t.vel = vel;
            }
        }
        static float Girth(Vessel v, Vector3 up) { float r = 0.5f; foreach (var p in v.parts) if (p.GroundContact) r = Mathf.Max(r, Vector3.ProjectOnPlane(p.transform.position - (Vector3)v.CoM, up).magnitude); return Mathf.Min(r, 12); }
        void Puff(Vector3 at, Vector3 up, Soil soil, float drop, float load, float r, bool air, float thick, float g, Vector3 along)
        {
            float power = soil.loose * Mathf.Clamp01(drop / 6 + 0.1f) * Mathf.Clamp(load * 0.6f, 0.4f, 4); if (power < 0.04f || trails.Count > Budget.Trails(160)) return; landings++; Vector3 a = Vector3.ProjectOnPlane(body.transform.up, up).normalized, b = Vector3.Cross(up, a); int n = r > 3 ? 10 : 7; float push = Mathf.Min(1.5f + drop * 0.9f, 14);
            for (int i = 0; i < n; i++)
            {
                float w = (i + Rnd(-0.3f, 0.3f)) / n * 6.283f, k = Rnd(0.7f, 1.3f); Vector3 d = a * Mathf.Cos(w) + b * Mathf.Sin(w), o = at + d * (r * 0.6f) + up * 0.3f, vel = d * (push * k) + up * (air ? 0.35f * push * 0.3f : Mathf.Min(push * 0.3f, 4)) + along; float tf = air ? 0 : 2 * Mathf.Min(push * 0.3f, 4) / g;
                var p = Grain(Local(o), LocalDir((Vector3d)vel), 0.35f + r * 0.12f, power * k * (air ? 2.2f : 0.7f), air ? Mathf.Lerp(3, 10, Mathf.Sqrt(Mathf.Clamp01(thick))) : tf * 0.6f, air ? 0.7f + 0.5f * Mathf.Pow(push * load, 1f / 3) : 0.8f, air ? 0 : g, soil.colour, true); var q = p; q.pos = q.from = Local(o + d * (0.4f + r * 0.25f)); q.vel *= 1.35f; q.link = false; var t = new Trail { kind = "dust" }; t.n.Add(p); t.n.Add(q); trails.Add(t);
            }
        }
    }
}
