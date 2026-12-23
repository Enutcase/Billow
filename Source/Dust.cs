using System; using System.Linq; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // Dust that wheels, sliding wrecks and touchdowns raise. It uses the trails: rolling smoke in air, thrown grains that fall back where there is none
    public partial class Core
    {
        class Foot { public Part part; public ModuleWheelBase wheel; } class Tread { public List<Foot> feet = new List<Foot>(); public int count = -1; public float air, fall, wait; public bool down; public Trail[] lines = new Trail[3]; public Vector3 vel; }
        readonly Dictionary<Vessel, Tread> treads = new Dictionary<Vessel, Tread>(); public static string dustNote = ""; public static int landings;
        // soot = dust per metre of path; jump: thrown up at this speed; g > 0 = no air, it falls
        static Node Grain(Vector3d at, Vector3 vel, float r0, float amount, float life, float spread, float g, Color c, bool link) => new Node { pos = at, from = at, vel = vel, r0 = r0, show = 1, soot = amount * Options.density, sootLife = life, wetLife = 1, cool = 5, lin = g > 0 ? spread : 3, grow = g > 0 ? 1e6f : spread, drag = g > 0 ? 1e6f : 0.7f, fall = g, floor = g > 0 ? (float)(at.magnitude - me.body.Radius) : 0, ash = c, link = link };
        void Treads(float dt)
        {
            if (treads.Count > 0 && Time.frameCount % 300 == 0) foreach (var k in treads.Keys.Where(x => x == null || !x.loaded).ToList()) treads.Remove(k); if (cam == null) return;
            float g = (float)(body.GeeASL * 9.80665), pa = body.atmosphere ? 1 : 0; int busy = 0; dustNote = "";
            foreach (var v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v.packed || v.isEVA || v.parts.Count == 0 || busy > 7 || v.heightFromTerrain > 60 && v.radarAltitude > 60 || (v.transform.position - cam.transform.position).sqrMagnitude > 9e6f) continue; Tread t; if (!treads.TryGetValue(v, out t)) treads[v] = t = new Tread { down = v.LandedOrSplashed };
                if (t.count != v.parts.Count) { t.count = v.parts.Count; t.feet.Clear(); foreach (var p in v.parts) t.feet.Add(new Foot { part = p, wheel = p.FindModuleImplementing<ModuleWheelBase>() }); }
                Vector3 vel = v.srf_velocity, up = (v.transform.position - (Vector3)origin).normalized; float drop = -Vector3.Dot(t.vel, up); bool on = false; Vector3 flat = Vector3.ProjectOnPlane(vel, up); float u = flat.magnitude; Vector3 way = u > 0.5f ? flat / u : Vector3.forward, right = Vector3.Cross(up, way);
                Vector3 mid = v.CoM; Vector3[] sum = new Vector3[3]; int[] n = new int[3]; float[] back = { 1e9f, 1e9f, 1e9f }, wide = new float[3];
                foreach (var f in t.feet)
                {
                    if (f.part == null) { t.count = -1; continue; } bool wheel = f.wheel != null && f.wheel.isGrounded, slide = !wheel && f.part.GroundContact; if (!wheel && !slide) continue; on = true; if (u < 1.5f) continue; Vector3 p = f.part.transform.position, q = p - mid; int k = slide ? 2 : Vector3.Dot(q, right) < 0 ? 0 : 1; float s = Vector3.Dot(q, way);
                    if (k == 2) { sum[2] += p; n[2]++; wide[2] = Mathf.Max(wide[2], Mathf.Abs(Vector3.Dot(q, right))); back[2] = 0; } else if (s < back[k] - 0.3f) { back[k] = s; sum[k] = p; n[k] = 1; }   // the wheels furthest back on each side draw the trail
                }
                RaycastHit hit; double alt = body.GetAltitude(v.CoM); float thick = pa > 0 ? (float)body.GetDensity(body.GetPressure(alt), body.GetTemperature(alt)) / 1.2f : 0; bool air = thick > 0.008f; float load = Mathf.Sqrt(Mathf.Clamp(v.GetTotalMass(), 0.2f, 60));
                for (int k = 0; k < 3; k++)
                {
                    if (n[k] == 0 || trails.Count > 170) continue; Vector3 p = sum[k] / n[k]; if (!Physics.Raycast(p + up * 2, -up, out hit, 6, 1 << 15, QueryTriggerInteraction.Ignore) || body.ocean && body.GetAltitude(hit.point) < 0.2) continue; var soil = Ground.Under(body, hit.point, hit.normal, hit.collider);
                    float power = soil.loose * Mathf.Clamp01((u - 1.5f) / (k == 2 ? 8 : 16) / soil.hold * 40) * Mathf.Clamp(load * 0.55f, 0.35f, k == 2 ? 4 : 1.8f); if (power < 0.03f || soil.loose < 0.12f) continue; if (t.lines[k] == null || !trails.Contains(t.lines[k])) trails.Add(t.lines[k] = new Trail { kind = "dust" });
                    float r = (k == 2 ? 0.5f + 0.5f * wide[k] : 0.28f), rise = air ? 0.5f + u * 0.03f : Mathf.Min(0.6f + u * 0.16f, 5), wob = Mathf.PerlinNoise(Time.time * 6, k * 9.1f + 3); Vector3 off = LocalDir((Vector3d)(up * rise * (0.5f + wob) + (k == 2 ? Vector3.zero : right * ((k == 0 ? -1 : 1) * u * 0.03f)) + flat * (air ? 0.12f : -0.12f)));
                    var q = Grain(Local(hit.point + up * r * 0.6f), off, r, power * (0.7f + 0.6f * wob) * (air ? 2.1f : 0.8f), air ? Mathf.Lerp(3, 11, Mathf.Sqrt(Mathf.Clamp01(thick))) : 2.2f * rise / g * 0.7f, air ? (0.6f + 0.36f * Mathf.Pow(u * load, 1f / 3)) : 0.5f, air ? 0 : g, soil.colour, true); q.lift = air ? 0.25f * Mathf.Clamp01(thick) : 0;
                    t.lines[k].Put(q, true, Mathf.Clamp(u * 0.05f, 0.4f, 6)); fed.Add(t.lines[k]); busy++; dustNote += (k == 2 ? "slide " : "wheel ") + soil.name + " " + power.ToString("0.00") + " at " + u.ToString("0") + " m/s; ";
                }
                // a touchdown: dust pressed out from under it on every side
                if (on && !t.down && t.air > 0.5f && Time.time > t.wait && drop > 0.5f && Physics.Raycast(mid, -up, out hit, 80, 1 << 15, QueryTriggerInteraction.Ignore) && !(body.ocean && body.GetAltitude(hit.point) < 0.2)) { t.wait = Time.time + 1; Puff(hit.point, up, Ground.Under(body, hit.point, hit.normal, hit.collider), drop, load, Girth(v, up), air, thick, g, flat * 0.3f); }
                t.air = on ? 0 : t.air + dt; t.down = on; t.vel = vel;
            }
        }
        static float Girth(Vessel v, Vector3 up) { float r = 0.5f; foreach (var p in v.parts) if (p.GroundContact) r = Mathf.Max(r, Vector3.ProjectOnPlane(p.transform.position - (Vector3)v.CoM, up).magnitude); return Mathf.Min(r, 12); }
        void Puff(Vector3 at, Vector3 up, Soil soil, float drop, float load, float r, bool air, float thick, float g, Vector3 along)
        {
            float power = soil.loose * Mathf.Clamp01(drop / 6 + 0.1f) * Mathf.Clamp(load * 0.6f, 0.4f, 4); if (power < 0.04f || trails.Count > 160) return; landings++; Vector3 a = Vector3.ProjectOnPlane(body.transform.up, up).normalized, b = Vector3.Cross(up, a); int n = r > 3 ? 10 : 7; float push = Mathf.Min(1.5f + drop * 0.9f, 14);
            for (int i = 0; i < n; i++)
            {
                float w = (i + Rnd(-0.3f, 0.3f)) / n * 6.283f, k = Rnd(0.7f, 1.3f); Vector3 d = a * Mathf.Cos(w) + b * Mathf.Sin(w), o = at + d * (r * 0.6f) + up * 0.3f, vel = d * (push * k) + up * (air ? 0.35f * push * 0.3f : Mathf.Min(push * 0.3f, 4)) + along; float tf = air ? 0 : 2 * Mathf.Min(push * 0.3f, 4) / g;
                var p = Grain(Local(o), LocalDir((Vector3d)vel), 0.35f + r * 0.12f, power * k * (air ? 2.2f : 0.7f), air ? Mathf.Lerp(3, 10, Mathf.Sqrt(Mathf.Clamp01(thick))) : tf * 0.6f, air ? 0.7f + 0.5f * Mathf.Pow(push * load, 1f / 3) : 0.8f, air ? 0 : g, soil.colour, true); var q = p; q.pos = q.from = Local(o + d * (0.4f + r * 0.25f)); q.vel *= 1.35f; q.link = false; var t = new Trail { kind = "dust" }; t.n.Add(p); t.n.Add(q); trails.Add(t);
            }
        }
    }
}
