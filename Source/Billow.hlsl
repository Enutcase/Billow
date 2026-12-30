// Billow: volumetric smoke for KSP, all in compute. One march draws long trails (chains of nodes) and the live fluid box together.
// Box space: metres from the box corner, x = east, y = up, z = north. Without a live box the corner is the camera.
float4 _N;      // cells xyz, cell size (m)
float4 _T;      // dt, time, box brightness fade, swirl
float4 _Grid;   // jets, box on, node count, expansion
float4 _Most;   // most smoke a cell holds: 2.5, less under an engine over open ground
float4 _Low;    // staying low: 0 to 1, weight of cool smoke, weight of cool dust, how hot smoke must be to climb
float4 _Phys;   // lift per heat, weight per smoke, smoke fade per s, cooling per s
float4 _Wind;   // wind xyz, velocity damping per s
float4 _Sun;    // to the sun, extinction per metre at density 1
float4 _Cam;    // camera (m), near
float4 _Ray0; float4 _RayX; float4 _RayY;   // view ray at eye depth 1; _Ray0.w = far
float4 _Img;    // small picture w h, steps, detail
float4 _Qual;   // length of a step against the standard one (below 1 = finer), 1 = count the steps for a report, 1 = the clouds mod gives the distance of its clouds
float4 _Full;   // full picture w h, tiles across, tile angle
float4 _SunCol; float4 _SkyCol; float4 _GndCol; float4 _SkyX, _SkyY, _SkyZ;   // how the light of the sky changes from side to side
float4 _Skew0, _Skew1, _Skew2;   // trails: skewed axes for their detail, w = offset. The noise repeats along its own axes, and a straight trail along one of them would show the same bumps over and over
float3 Skew(float3 v) { return float3(dot(_Skew0.xyz, v), dot(_Skew1.xyz, v), dot(_Skew2.xyz, v)); }
float4 _Noise;  // box metres -> noise metres offset, w = time
float4 _Cloud0; float4 _Cloud1; float4 _Cloud2; float4 _Cloud3;
float4 _Planet; // planet centre in box metres, radius
float4 _PrevAt, _PrevMix; Texture3D<float4> _Prev; SamplerState sampler_Prev;   // the box just before it grew, cross-faded
float4 _Shock0[4], _Shock1[4];   // centre and radius; strength, thickness
float4 _Mov0[8], _Mov1[8], _Mov2[8], _Movers;   // craft and loose parts that move through the cloud: centre, radius | half its length, strength | speed, way in this step
float4 _Push0[4], _Push1[4];   // the same shocks as the smoke feels them: centre and size of the blast; age, how far it is pushed
float4 _Deck;   // cloud deck radii low high, clouds hide smoke, 0
float4 _Old;    // Grow: offset xyz (m), old cell

Texture3D<float4> _Vel : register(t0);    SamplerState sampler_Vel : register(s0);
Texture3D<float4> _Smoke : register(t1);  SamplerState sampler_Smoke : register(s1);
Texture3D<float4> _Aux : register(t2);    SamplerState sampler_Aux : register(s2);
Texture3D<float> _Light : register(t3);   SamplerState sampler_Light : register(s3);
Texture3D<float> _NoiseTex : register(t4);SamplerState sampler_NoiseTex : register(s4);
Texture2D<float> _Depth : register(t5);
Texture2D<float4> _Pic : register(t6);
Texture2D<float4> _Small : register(t7);
Texture3D<float> _CloudVol : register(t8); SamplerState sampler_CloudVol : register(s8);
Texture3D<float> _Ground : register(t9);
Texture2D<float4> _Clouds : register(t10);
StructuredBuffer<float4> _Jets : register(t11);   // 4 each: pos r0 | dir length | speed soot steam dust | light colour, reach
StructuredBuffer<float4> _Nodes : register(t12);  // 3 each: pos radius | extinction glow age link | colour, 0
StructuredBuffer<float4> _NodeL : register(t13);
StructuredBuffer<uint> _Tiles : register(t14);
Texture3D<float4> _Smoke2 : register(t15);   // a second cloud (the one that is leaving), marched together with the first so that depth order is always right
Texture3D<float> _Light2 : register(t16);
float4 _B2;      // its corner xyz, cell (0 = none)
float4 _B2n;     // its noise offset, grain
float4 _B2c;     // its soot colour, erosion
float4 _B2t;     // fade, fire
Texture3D<float4> _FlowA : register(t17);   // how far the air here has carried its detail (m), two copies that take turns to start afresh
Texture3D<float4> _FlowB : register(t18);
Texture3D<float4> _Flow2A : register(t19);
Texture3D<float4> _Flow2B : register(t20);
float4 _Flow;    // share of B, detail size of A, of B, seed of A
float4 _Flow2;   // the same for the second cloud
float4 _Seed;    // seed of B, for both clouds
Texture2D<float4> _SunMap : register(t21); SamplerState sampler_SunMap : register(s9);   // the trails as the sun sees them: depth of smoke, its height along the sun
Texture2D<float4> _CloudAt : register(t23);   // distance of the clouds at each pixel, in hundreds of metres
StructuredBuffer<float4> _Twin : register(t22);   // 3 each: half the way between the two tubes, roll | how far the wind carried this piece, tube size | corkscrew phase, its size, embers, 1 = re-entry
float4 _Wk, _WkA[6], _WkB[6], _WkC[6], _WkD[6], _WkE[6];   // air right behind re-entering craft: count, heat haze | base, size | back, length | long side, how much longer | glow, mist, time, seed | colour of the glow, halo
float4 _MapC;    // centre of that picture, half width
float4 _MapA;    // its axis, first row to redraw
float4 _MapB;    // its other axis, 1 = on
float4 _Glow;    // all engine flames as one big lamp: place, reach
float4 _GlowDir; // where the flame points, its length
float4 _GlowCol; // its light, 1 = on
float4 _Earth;   // colour of the dust this ground gives, how it sinks in thin air
float4 _Dirt;    // a blast: how fast its foot takes up soil, how much of it
float4 _Earth2;  // the same for the second cloud
float4 _Fan;     // no air: where the dust is thrown from (box metres), its speed (0 = there is air)
float4 _FanB;    // ring it starts from, dust per s, gravity, how high it starts
float4 _FanC;    // slope of the ground east and north, time, noise seed
float4 _FilmA[4]; float4 _FilmB[4]; float4 _FilmC[4]; float4 _FilmD[4];   // the dust film behind a shock: centre + how far it can go (0 = none), its axes + front, age, blast size
float4 _FilmE[4]; float4 _FilmF[4];   // colour + strength; lowest and highest ground, depth of the film
float4 _FilmN;   // how many
float4 _Sea;     // camera above the sea, planet radius, 1 = there is a sea, how many splashes
float4 _SeaUp;   // straight up at the camera
float4 _SpA[6], _SpB[6], _SpC[6], _SpD[6], _SpE[6];   // splashes: place, age | up, height | speed sideways, width | gravity, speed of the highest drops, seed, fading out | how far its mist has drifted
Texture2D<float2> _FilmMap; SamplerState sampler_FilmMap;   // ground height, how loose it is
float4 _Air;     // how much the air reddens the sun overhead, its scale height; strength of smoke shadows
RWTexture3D<float4> _Out4 : register(u0);
RWTexture3D<float> _Out1 : register(u0);
RWTexture2D<float4> _OutPic : register(u0);
RWTexture2D<float> _OutFar;   // how far away the smoke of a pixel is
Texture2D<float> _Far;
RWStructuredBuffer<float> _Stats : register(u1);
RWStructuredBuffer<float4> _OutL : register(u2);
RWStructuredBuffer<uint> _Tally : register(u3);   // for a report: rays through smoke, rays that went past the step limit, steps in all
RWStructuredBuffer<uint> _OutTiles : register(u1);
#define TILE ((uint)_Lean.z)   // Budget.Tile
#define OVER 1.7
float4 _Turn;    // Press: which colour of the chessboard
float4 _Lean;    // 1 = Performance mode: simpler shadows; most rays for one point of the picture; room for pieces in a square of the picture
static const float4 _Test = float4(1, 0, 0.0026, 1);   // x detail fade by pixel size, y by step, z least step per metre, w steps tied to the cloud

float3 UV(float3 cell) { return (cell + 0.5) / _N.xyz; }
bool Outside(uint3 id) { return any(id >= (uint3)_N.xyz); }
float H(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }

// ---- noise: tiling, billowy, 64^3 ----
float3 G(int3 c, int per) { c = ((c % per) + per) % per; float3 p = c + 0.37; return normalize(float3(H(p), H(p + 31.7), H(p + 77.3)) * 2 - 1 + 1e-4); }
float Grad(float3 p, int per)
{
    int3 i = floor(p); float3 f = p - i, u = f * f * f * (f * (f * 6 - 15) + 10); float r = 0;
    for (int k = 0; k < 8; k++) { int3 o = int3(k & 1, (k >> 1) & 1, k >> 2); float3 w = lerp(1 - u, u, o); r += w.x * w.y * w.z * dot(G(i + o, per), f - o); }
    return r;
}
[numthreads(4, 4, 4)] void Noise(uint3 id : SV_DispatchThreadID)
{
    float3 p = (id + 0.5) / 64.0; float a = 0, amp = 0.55; int f = 4;
    for (int k = 0; k < 4; k++) { a += amp * abs(Grad(p * f, f)) * 2.1; amp *= 0.52; f *= 2; }
    _Out1[id] = saturate(a);
}
// packed round domes with sharp folds between them, as the skin of real smoke has: distance to the nearest of many scattered points
Texture3D<float> _Lobes : register(t24); SamplerState sampler_Lobes : register(s10);
float Dome(float3 p, int per)
{
    int3 i = floor(p); float best = 9;
    [loop] for (int k = 0; k < 27; k++) { int3 c = i + int3(k % 3, (k / 3) % 3, k / 9) - 1, t = ((c % per) + per) % per; float3 q = t + 0.37, o = float3(H(q + 5.1), H(q + 37.9), H(q + 81.3)), d = c + o - p; float big1 = H(q + 53.3); best = min(best, dot(d, d) * (0.7 + 0.9 * big1) + 0.45 * big1 * big1); }   // large and small ones: domes of one size drew an even net
    return 1 - best;
}
[numthreads(4, 4, 4)] void Lobes(uint3 id : SV_DispatchThreadID) { float3 p = (id + 0.5) / 64.0; float v = 0.72 * Dome(p * 4, 4) + 0.20 * Dome(p * 8, 8) + 0.08 * Dome(p * 16, 16); _Out1[id] = saturate(0.45 + (v - 0.605) * 0.95); }
[numthreads(4, 4, 4)] void Clear(uint3 id : SV_DispatchThreadID) { _Out4[id] = 0; }

// ---- fluid ----
float4 _Ways[16];   // for each blast in _Jets: the way its part flew when it burst (length 1), w = how much that stretches it; below 0: squeezed between two craft along that way
float4 _Open;   // x 1 = this volume hangs in the air: no floor under it
bool Solid(int3 c) { if (c.y < 0) return _Open.x < 0.5; return _Ground[clamp(c, 0, (int3)_N.xyz - 1)] > 0.5; }
float Above(float3 m) { int3 c = m / _N.w; for (int i = 1; i < 5; i++) if (Solid(c - int3(0, i, 0))) return i - 0.5; return 9; }   // cells above whatever is below
float3 V(int3 c) { c = clamp(c, 0, (int3)_N.xyz - 1); return _Vel[c].xyz; }
[numthreads(4, 4, 4)] void Curl(uint3 id : SV_DispatchThreadID)
{
    if (Outside(id)) return; int3 c = id; float h = 0.5 / _N.w;
    float3 x = (V(c + int3(1, 0, 0)) - V(c - int3(1, 0, 0))) * h, y = (V(c + int3(0, 1, 0)) - V(c - int3(0, 1, 0))) * h, z = (V(c + int3(0, 0, 1)) - V(c - int3(0, 0, 1))) * h;
    float3 w = float3(y.z - z.y, z.x - x.z, x.y - y.x); _Out4[id] = float4(w, length(w));
}

// Engine exhaust in the box: push along the jet; what it carries; what it boils or lifts off the ground
float4 _Foot;   // how narrow the patch each jet stirs is, and how much stronger for that
float _Breath;   // 1; less in the cloud of a blast, whose heat is drawn as fire: the breath of an engine nearby would burn there too
float4 _PoolA[4], _PoolB[4], _PoolC[4], _PoolN;   // fuel burning on the ground: middle, half its length | its way (x z), half its width, strength | seed, 1 = a streak, age | how many, how violent
void Blaze(float3 m, inout float3 push, inout float hold, inout float4 add, inout float burst)
{
    float h = Above(m); if (h > 3.6) return;
    [loop] for (int k = 0; k < (int)_PoolN.x; k++)
    {
        float3 d = m - _PoolA[k].xyz; float2 w = _PoolB[k].xy; float s = dot(d.xz, w) / _PoolA[k].w, wide = _PoolB[k].z * lerp(1, 1.2 - 0.35 * (s + 1), _PoolC[k].y), c = (d.z * w.x - d.x * w.y) / wide, e = sqrt(s * s + c * c); if (e > 1.6 || abs(d.y) > _PoolA[k].w * 0.5 + 12) continue; float life = _PoolB[k].w, sd = _PoolC[k].x, t = _PoolC[k].z;
        float a = _NoiseTex.SampleLevel(sampler_NoiseTex, float3(d.xz / (_PoolB[k].z * 5), sd + t * 0.05), 0) - 0.42, b = _NoiseTex.SampleLevel(sampler_NoiseTex, float3(d.xz / (_PoolB[k].z * 1.9 + _N.w * 5) + 7, sd - t * 0.23), 0) - 0.42;   // where fuel lies: ragged, and in patches once it runs short | tongues that come and go
        float on = saturate((1.05 - e + a * 0.8 - pow(1 - life, 2) * 1.3) * 4); if (on <= 0) continue; float puff = 0.5 + 0.5 * sin(6.2832 * 1.5 / sqrt(2 * wide) * t + a * 16 + s * 3);   // a pool fire breathes: 1.5 / root of its width times a second, and not all of a streak at once
        float lay = h < 1 ? 1 : h < 2 ? 0.7 : 0.3, lick = saturate(0.5 + b * 4) * (0.5 + 0.7 * puff), sheet = h < 1 ? 0.85 : h < 2 ? 0.4 : 0, fire = on * max(lay * lick, sheet) * (0.5 + 0.5 * life);   // sheet: the whole surface burns, edge to edge; the tall flames rise out of it
        add.w += fire * 13; add.x += fire * 3.0; burst += fire * 2.8 * _PoolN.y; float pull = on * lay * 0.4; if (pull > hold) { hold = pull; push = float3(b * 22, 5 + 13 * puff * lick, a * 22) * _PoolN.y; push.xz += (w * (s * _PoolA[k].w) + float2(-w.y, w.x) * (c * wide)) / max(wide, 1) * 3.5; }   // the air that rushes in drew all flames together into one thin column over the middle: held apart, the fire stands as wide as its pool
    }
}
void Jets0(float3 m, out float3 push, out float hold, out float4 add, out float burst)   // add = soot, steam, dust, heat per s
{
    push = 0; hold = 0; add = 0; burst = 0; float h = Above(m); float n = _NoiseTex.SampleLevel(sampler_NoiseTex, m / (_N.w * 34) + _T.y * float3(0.31, -0.63, 0.27), 0);
    for (int j = 0; j < (int)_Grid.x; j++)
    {
        float4 way4 = _Ways[j]; float4 a = _Jets[j * 4], b = _Jets[j * 4 + 1], c = _Jets[j * 4 + 2]; float3 d = m - a.xyz;
        if (b.w < 0)   // a blast: c = expansion, soot, heat, dust per s
        {
            // several bursts, not one: tanks open one after another, to different sides and with different force. On the ground they run out sideways, so the fire starts wide, lopsided and low, never as a ball
            float w0 = 0, rich = 1; float code = -b.w - 1; if (c.x > 0) { if (dot(d, d) < 12 * a.w * a.w + 16 * _N.w * _N.w)
            {
                float seed = floor(code / 2), age = code - seed * 2, flat1 = _Open.x > 0.5 ? 0.85 : 0.42; float3 away = 0; float best = 0;
                [loop] for (int g = 0; g < 6; g++)
                {
                    float3 h = float3(H(float3(seed, g, 1.3)), H(float3(seed, g, 5.7)), H(float3(seed, g, 9.1))); float an = 6.2832 * (g / 6.0 + 0.22 * h.x), size1 = g == 0 ? (_Open.x > 0.5 ? 0.50 : 0.64) : lerp(0.26, 0.74, h.y * h.y), late = g == 0 ? 0 : (_Open.x > 0.5 ? 0.5 : 0.34) * h.z, on = saturate((age - late) / (1 - late)); if (on <= 0 && (_Open.x <= 0.5 || abs(way4.w) >= 0.25 || age <= late * 0.35)) continue;
                    float3 way = float3(cos(an), _Open.x > 0.5 ? (h.z * 2 - 1) * 0.9 : 0.02 + 0.58 * h.y * h.z, sin(an)); float reach = lerp(0.42, 0.95, h.x);
                    if (_Open.x > 0.5) { float3 ax = float3(H(float3(seed, 31, 2.3)), H(float3(seed, 37, 4.1)), H(float3(seed, 41, 7.7))) * 2 - 1; ax /= max(length(ax), 0.2); ax = lerp(ax, way4.xyz, saturate(way4.w * 1.15)); ax.y *= 0.8; float3 w3 = h * 2 - 1; way = ax * (g % 3 == 2 ? lerp(-0.7, -0.45, saturate(way4.w)) : 1) + w3 * lerp(0.85, 0.32, saturate(way4.w)); if (way4.w < 0) { float3 s1 = normalize(cross(way4.xyz, abs(way4.y) < 0.8 ? float3(0, 1, 0) : float3(1, 0, 0))), s2 = cross(way4.xyz, s1); float a2 = 6.2832 * (g / 5.0 + 0.16 * h.x + H(float3(seed, 47, 3.9))); way = s1 * cos(a2) + s2 * sin(a2) + w3 * 0.45; size1 = g == 0 ? 0.62 : lerp(0.42, 0.66, h.y); } /* pressed between two craft: it squirts out all round, across the way they came, further on one side than on the other */ way /= max(length(way), 0.2); reach = min(lerp(0.45, 1.55, h.x * h.x), 0.36 + size1 * 0.95) * (1 + 0.45 * max(way4.w, 0)); /* never so far that it hangs loose */
                        float calm = way4.w < 0 ? 0 : 1 - saturate(way4.w / 0.25); if (calm > 0) { float y1 = 1 - (g + 0.5) / 3.0, a1 = g * 2.39996 + 6.2832 * H(float3(seed, 43, 6.1)); float3 all1 = float3(cos(a1) * sqrt(1 - y1 * y1), y1, sin(a1) * sqrt(1 - y1 * y1)) + w3 * 0.28; size1 = lerp(size1, g == 0 ? 0.62 : lerp(0.44, 0.64, h.y), calm); way = lerp(way, all1 / max(length(all1), 0.2), calm); reach = lerp(reach, lerp(0.74, 1.0, h.x), calm); on = lerp(on, saturate((age - late * 0.35) / (1 - late * 0.35)), calm); }   /* nothing flies: it opens to every side, only not equally far (user, 2026-12-24) */ }   // in the air: along one leaning axis, further to one side, some far out; an even ring of bursts gave a ball again
                    else if (way4.w > 0) { way.xz = way.xz * (1 - 0.6 * way4.w * length(way4.xz)) + way4.xz * way4.w * (0.5 + 1.1 * h.y); reach *= 1 + 0.5 * way4.w * length(way4.xz); }   // low over ground or sea: they run on the way the craft came in
                    float3 e2 = d - way * (g == 0 ? 0.12 : reach * lerp(0.45, 1, age)) * a.w; e2.y /= lerp(flat1, 1, 0.45 * h.x + 0.25 * age);
                    float R1 = max(a.w * size1 * lerp(0.55, 1, on), _N.w * 1.2), l1 = length(e2); if (l1 > R1 * 1.9) continue; float dn = _NoiseTex.SampleLevel(sampler_NoiseTex, e2 / max(l1, 0.01) * 0.34 + h * 7, 0), w1 = saturate((1 - l1 / R1 + (n - 0.42) * 0.5 + (dn - 0.42) * 1.3) * 3); /* dn: each burst throws tongues of its own, they grow with it */ if (w1 > best) { best = w1; away = e2 * lerp(0.75, 1.3, h.y); } w0 = max(w0, w1);
                }
                rich = clamp(1 + (_NoiseTex.SampleLevel(sampler_NoiseTex, m / (_N.w * 58) + 0.37, 0) - 0.42) * 3.2, 0.35, 1.7); burst += w0 * c.x * clamp(1 + (rich - 1) * 0.9 + (n - 0.42) * 1.6, 0.1, 2.2); if (w0 * 0.6 > hold) { hold = w0 * 0.6; push = away * (c.x / 3) + d * (c.x / 9) + float3(way4.x, max(way4.y, 0), way4.z) * (max(way4.w, 0) * a.w * c.x * 0.30); }
            } }
            else w0 = saturate((1 - length(d) / a.w + (n - 0.42) * 0.30) * 3);
            add.x += w0 * c.y; add.w += w0 * c.z * rich; /* rich and lean pockets: whole regions burn brighter than others */
            float q1 = length(d.xz), lap = b.x * (0.62 + 0.8 * _NoiseTex.SampleLevel(sampler_NoiseTex, float3(d.xz / max(q1, 0.1) * 0.55, a.x * 0.013), 0)), ring = saturate(1 - abs(q1 - lap) / b.z) * saturate(1.7 - h * 0.45);   // dust stands only where the front is passing: b = how far it has come, its speed, its depth
            add.z += (ring * 2.2 + (c.x > 0 ? w0 * saturate(1.6 - h * 0.5) * 0.8 : 0)) * c.w * saturate(0.25 + n * 1.5); ring *= 1 - w0; if (c.w > 0 && ring * 0.5 > hold) { hold = ring * 0.5; push = float3(d.x / max(q1, 0.1), 0.1, d.z / max(q1, 0.1)) * b.y; } continue;
        }
        float s = dot(d, b.xyz); if (s < -_N.w) continue;
        float wide = max(a.w, _N.w * 0.8) + (c.y < 0 ? 0.15 : 0.085) * max(s, 0), q = length(d - b.xyz * s) / wide, far = saturate(1 - s / b.w); if (far <= 0) continue;
        float w = saturate(1.6 - q * 1.2) * saturate(far * 3); if (c.w < 0) { float U = min(c.x, c.z / max(s, 1)), turn = saturate(1 - h / 5); float3 out1 = d - b.xyz * s; out1.y *= 1 - turn; add.x -= w * U * 0.025; if (w > hold) { hold = w; push = b.xyz * U * (1 - turn) + out1 / wide * U * lerp(0.10, 0.8, turn); } continue; }   /* at the ground it turns and runs out sideways: driven straight into it, it made smoke out of nothing. Its own clear gas takes the place of the smoke it blows away */   /* an engine high above: it blows through the cloud and adds nothing to it; the jet widens by a tenth of its way, the pressure step draws in the sides */
        if (w > hold) { hold = w; push = b.xyz * c.x * (0.35 + 0.65 * far); }
        if (c.y >= 0) add.x += w * c.y; else { float o = w * saturate(1 - 3.5 * max(s, 0) / b.w); add.y -= o * c.y; add.w += o * 0.7; continue; }   // below zero: steam jet out of a flame tunnel
         add.w += w * (c.y * 0.6 + 0.15) * far * _Breath;
        float near = saturate(2.2 - q * _Foot.x) * _Foot.y * saturate(1.6 - abs(h - 1) * 0.45) * saturate(far * 2.5) * saturate(0.2 + n * 1.7);
        add.y += near * c.z; add.z += near * c.w; add.w += near * (c.z * 0.75 + c.w * 0.06) * _Breath;
    }
}
float4 _GustK, _Gust[4], _GustN[4];   // exhaust that has hit the ground runs out along it as a wind: where it hits, speed times metres | the way up there, how far the engine is from it
float3 Gusts(float3 p, float3 v, float dt)
{
    float3 all = 0; float much = 0, rim = 0;
    [loop] for (int j = 0; j < 4; j++)
    {
        if (_Gust[j].w <= 0) continue; float3 d = p - _Gust[j].xyz, n = _GustN[j].xyz; float h = dot(d, n), down = _GustN[j].w; d -= n * h; float far = max(length(d), 0.1), lim = 1 + 0.11 * far + _N.w; if (h > lim || h < -3 * _N.w - 2) continue;
        float u = clamp(_Gust[j].w / (down + far) - 2, 0, _GustK.y) * (1 - max(h, 0) / lim) * saturate(far / (0.3 * down + 1)), now = dot(v, d / far); all += d / far * u; much += u; rim = max(rim, u * saturate(1 - abs(u - 7) / 7)); if (u > 2 && now < u) v += d / far * ((u - now) * (1 - exp(-dt * _GustK.x)));
    }
    if (much > 2)
    {
        float clash = max(much - length(all), 0), amp = 0.12 * much + 0.9 * clash + 0.8 * rim; float3 q = p / 34 + float3(_T.y * 0.13, -_T.y * 0.21, _T.y * 0.09), f = p / 13 + float3(-_T.y * 0.31, -_T.y * 0.45, _T.y * 0.27);
        float3 n = float3(_NoiseTex.SampleLevel(sampler_NoiseTex, q, 0), _NoiseTex.SampleLevel(sampler_NoiseTex, q.zxy + 0.37, 0), _NoiseTex.SampleLevel(sampler_NoiseTex, q.yzx + 0.71, 0)) + 0.6 * float3(_NoiseTex.SampleLevel(sampler_NoiseTex, f, 0), _NoiseTex.SampleLevel(sampler_NoiseTex, f.zxy + 0.37, 0), _NoiseTex.SampleLevel(sampler_NoiseTex, f.yzx + 0.71, 0)) - 0.76;
        v += (n * min(amp, 30) * 14 + float3(0, min(clash, 25) * 1.6, 0)) * dt;
    }
    return v;
}
// a solid that moves through the cloud takes the smoke it touches along; the pressure step then pushes the rest out of its way and closes the gap behind it
void Movers(float3 p, inout float3 v)
{
    [loop] for (int j = 0; j < (int)_Movers.x; j++)
    {
        float3 d = p - _Mov0[j].xyz, a = _Mov1[j].xyz, b = -_Mov2[j].xyz / max(length(_Mov2[j].xyz), 0.1) * _Mov2[j].w; d -= a * clamp(dot(d, a) / max(dot(a, a), 1e-3), -1, 1); d -= b * saturate(dot(d, b) / max(dot(b, b), 1e-4));
        v = lerp(v, _Mov2[j].xyz, _Mov1[j].w * smoothstep(1.35, 0.75, length(d) / _Mov0[j].w));
    }
}
void Jets(float3 m, out float3 push, out float hold, out float4 add, out float burst) { Jets0(m, push, hold, add, burst); [branch] if (_PoolN.x > 0.5) Blaze(m, push, hold, add, burst); }
[numthreads(4, 4, 4)] void MoveVel(uint3 id : SV_DispatchThreadID)
{
    if (Outside(id)) return; int3 c = id; float dt = _T.x; if (Solid(c)) { _Out4[id] = 0; return; }
    float3 v0 = V(c), b = c - v0 * dt / _N.w; float3 v = _Vel.SampleLevel(sampler_Vel, UV(b), 0).xyz;
    float2 s = _Smoke[c].xy; { float warm = lerp(s.y, s.y * s.y / (s.y + _Low.w), _Low.x), cold = saturate(1 - s.y * 1.5); v.y += (warm * _Phys.x - min(s.x, 1.5) * _Phys.y - s.x / (s.x + 0.35) * _Low.y * cold - min(_Smoke[c].w, 1.5) * (_Earth.w * 2.5 + _Low.z * cold)) * dt; }   // only what is really hot climbs; smoke that has cooled is heavier than air and lies down
    int3 m = (int3)_N.xyz - 1;
    float3 g = float3(_Aux[min(c + int3(1, 0, 0), m)].w - _Aux[max(c - int3(1, 0, 0), 0)].w, _Aux[min(c + int3(0, 1, 0), m)].w - _Aux[max(c - int3(0, 1, 0), 0)].w, _Aux[min(c + int3(0, 0, 1), m)].w - _Aux[max(c - int3(0, 0, 1), 0)].w);
    float gl = length(g); if (gl > 1e-4) v += _T.w * _N.w * cross(g / gl, _Aux[c].xyz) * dt * saturate(s.x * 4);
    float3 wind = lerp(_Wind.xyz, float3(_Old.y, 0, _Old.w), saturate(c.y / _N.y / 0.9)); { float3 q = (c + 0.5) * _N.w / 150 + float3(_T.y * 0.011, 0, _T.y * 0.007); float3 g = float3(_NoiseTex.SampleLevel(sampler_NoiseTex, q, 0), _NoiseTex.SampleLevel(sampler_NoiseTex, q.zxy + 0.37, 0), _NoiseTex.SampleLevel(sampler_NoiseTex, q.yzx + 0.71, 0)) - 0.5; float3 w0 = wind; wind = w0 * max(0.1, 1 + g.x * 3) + float3(-w0.z, 0, w0.x) * g.y * 3 + float3(0, length(w0) * g.z, 0); }   // gusts
    v = lerp(v, wind, 1 - exp(-_Wind.w * dt));
    float3 push; float hold; float4 add; float burst; Jets((c + 0.5) * _N.w, push, hold, add, burst); v = Gusts((c + 0.5) * _N.w, v, dt); Movers((c + 0.5) * _N.w, v); v = lerp(v, push, saturate(hold * dt * 25));
    float3 e = min((float3)c, (float3)m - c); float edge = saturate(min(min(e.x, _Open.x > 0.5 ? (float)c.y : 99), min(e.z, (float)(m.y - c.y))) / 4); v = lerp(wind, v, edge);
    if (Solid(c - int3(0, 1, 0))) { v.y = max(v.y, 0); v.xz *= exp(-0.5 * dt); }
    v = clamp(v, -110, 110); _Out4[id] = float4(v, 0);
}
float3 W(int3 c) { return Solid(c) ? 0 : V(c); }
[numthreads(4, 4, 4)] void Div(uint3 id : SV_DispatchThreadID)
{
    if (Outside(id)) return; int3 c = id; if (Solid(c)) { _Out1[id] = 0; return; }
    float3 push; float hold; float4 add; float burst; Jets((c + 0.5) * _N.w, push, hold, add, burst);
    _Out1[id] = 0.5 / _N.w * (W(c + int3(1, 0, 0)).x - W(c - int3(1, 0, 0)).x + W(c + int3(0, 1, 0)).y - W(c - int3(0, 1, 0)).y + W(c + int3(0, 0, 1)).z - W(c - int3(0, 0, 1)).z) - min(add.y + add.z * 0.3, 4) * _Grid.w - burst;
}
// _Light holds the pressure here, _Aux.x the divergence. Solid neighbours push back, the box is open at the sides and the top
float P(int3 c, float own) { if (Solid(c)) return own; if (any(c < 0) || any(c > (int3)_N.xyz - 1)) return 0; return _Light[c]; }
float Pr(int3 c) { return any(c < 0) || any(c >= (int3)_N.xyz) ? 0 : _Out1[c]; }
[numthreads(4, 4, 4)] void Press(uint3 id : SV_DispatchThreadID)   // the ground map says which neighbours are solid (bits 1 to 32); past the sides a read gives 0. In place, one colour of a chessboard at a time with some overshoot: 11 rounds (22 half passes) leave the error of 26 whole passes of the old kind
{
    int3 c = id; c.x = c.x * 2 + ((c.y + c.z + (int)_Turn.x) & 1); if (Outside(c)) return; float o = _Out1[c], g = _Ground[c]; if (g > 0.5) return; uint b = (uint)(g * 255 + 0.5);
    float p = ((b & 1) ? o : Pr(c + int3(1, 0, 0))) + ((b & 2) ? o : Pr(c - int3(1, 0, 0))) + ((b & 4) ? o : Pr(c + int3(0, 1, 0))) + ((b & 8) ? o : Pr(c - int3(0, 1, 0))) + ((b & 16) ? o : Pr(c + int3(0, 0, 1))) + ((b & 32) ? o : Pr(c - int3(0, 0, 1)));
    _Out1[c] = o + OVER * ((p - _Aux[c].x * _N.w * _N.w) / 6 - o);
}
[numthreads(4, 4, 4)] void Project(uint3 id : SV_DispatchThreadID)
{
    if (Outside(id)) return; int3 c = id; if (Solid(c)) { _Out4[id] = 0; return; } float h = 0.5 / _N.w, o = _Light[c];
    float3 v = V(c) - h * float3(P(c + int3(1, 0, 0), o) - P(c - int3(1, 0, 0), o), P(c + int3(0, 1, 0), o) - P(c - int3(0, 1, 0), o), P(c + int3(0, 0, 1), o) - P(c - int3(0, 0, 1), o));
    if (Solid(c - int3(0, 1, 0))) v.y = max(v.y, 0); _Out4[id] = float4(v, 0);
}
[numthreads(4, 4, 4)] void Move1(uint3 id : SV_DispatchThreadID)
{
    if (Outside(id)) return; float3 b = id - V(id) * _T.x / _N.w; _Out4[id] = _Smoke.SampleLevel(sampler_Smoke, UV(b), 0);
}
// ---- dust where there is no air: every grain flies its own arc from a ring under the engine. All grains that pass one place left at the same speed, so the flow is known without a simulation
float Spokes(float2 o, float t) { return _NoiseTex.SampleLevel(sampler_NoiseTex, float3(o * 0.42 + _FanC.w, t), 0) * 0.62 + _NoiseTex.SampleLevel(sampler_NoiseTex, float3(o.yx * 1.3 + 0.3, t * 1.7 + _FanC.w), 0) * 0.38; }
Texture2D<float> _High; SamplerState sampler_High;   // height of the ground in the box, smoothed: the sheet hugs it
float3 Arc(float3 m, out float thin, out float h, out float rho)
{
    float3 d = m - _Fan.xyz; rho = max(length(d.xz), 0.2); float2 o = d.xz / rho; float2 u1 = m.xz / (_N.xz * _N.w); const float e = 1.5 / 64; float g0 = _High.SampleLevel(sampler_High, u1, 0); h = m.y - g0; float tilt = clamp(dot(o, float2(_High.SampleLevel(sampler_High, u1 + float2(e, 0), 0) - _High.SampleLevel(sampler_High, u1 - float2(e, 0), 0), _High.SampleLevel(sampler_High, u1 + float2(0, e), 0) - _High.SampleLevel(sampler_High, u1 - float2(0, e), 0)) / (2 * e * _N.x * _N.w)), -0.8, 0.8); float s = _Fan.w * (0.55 + 1.0 * _NoiseTex.SampleLevel(sampler_NoiseTex, float3(o * 0.35, _FanC.w), 0)), p = max(rho - _FanB.x, 0) + _FanB.w * 6, t = p / s;
    thin = s / rho + s / p; return float3(o.x * s, h / t - 0.5 * _FanB.z * t + tilt * s, o.y * s);
}
[numthreads(4, 4, 4)] void Fan(uint3 id : SV_DispatchThreadID)
{
    if (Outside(id)) return; float a, h, r; _Out4[id] = float4(clamp(Arc((id + 0.5) * _N.w, a, h, r), -110, 110), 0);
}
// second half of MacCormack: sharper than one step. _Aux = result of Move1. Smoke: x all smoke, y heat, z soot part, w dust part
[numthreads(4, 4, 4)] void Move2(uint3 id : SV_DispatchThreadID)
{
    if (Outside(id)) return; int3 c = id, m = (int3)_N.xyz - 1; if (_Fan.w <= 0 && Solid(c)) { float4 skin = 0; if (_Low.y > 0) for (int g = 1; g < 3; g++) if (!Solid(c + int3(0, g, 0))) { skin = _Smoke[min(c + int3(0, g, 0), m)]; break; } _Out4[id] = skin; return; }   // the ground carries on what lies on it, or the cloud thins out just above the grass and seems to hover
    bool low = _Low.y > 0 && _Fan.w <= 0 && Solid(c - int3(0, 1, 0)); float3 v = V(c) * _T.x / _N.w; if (low) v.y = 0; float3 b = c - v; float dt = _T.x;
    float4 hat = _Aux[c], back = _Aux.SampleLevel(sampler_Aux, UV(c + v), 0), r = hat + 0.5 * (_Smoke[c] - back);
    float4 lo = 1e9, hi = -1e9; int3 f = floor(b); for (int k = 0; k < 8; k++) { float4 q = _Smoke[clamp(f + int3(k & 1, (k >> 1) & 1, k >> 2), 0, m)]; lo = min(lo, q); hi = max(hi, q); }
    r = clamp(r, lo, hi); if (low) { float up = clamp(0.5 * V(c + int3(0, 1, 0)).y * dt / _N.w, -1, 1); r += up < 0 ? -up * _Smoke[c + int3(0, 1, 0)] : -up * r; }   // the lowest layer trades with the one above by weight: nothing is lost in the ground and nothing comes out of it
    if (_Fan.w > 0)
    {
        float3 m2 = (c + 0.5) * _N.w; float thin, h2, rho; Arc(m2, thin, h2, rho); r *= exp(-min(thin * dt, 1)); float half1 = _N.x * _N.w * 0.5, out1 = length(m2.xz - half1) / half1; r *= exp(-dt * 7 * _Fan.w / half1 * smoothstep(0.5, 0.96, out1));   // the same grains over a wider ring; gone before the walls of the box
        float ring = saturate(1.6 - abs(rho / _FanB.x - 0.9) * 2.4) * saturate(1.5 - h2 / _FanB.w), sp = Spokes((m2.xz - _Fan.xz) / rho, _FanC.z * 0.9); r += float4(1, 0, 0, 1) * (ring * _FanB.y * saturate(sp * 3.2 - 0.75) * dt); r.xzw = min(r.xzw, 2.5); _Out4[id] = max(float4(r.x, 0, 0, r.w), 0); return;
    }
    float3 push; float hold; float4 add; float burst; Jets((c + 0.5) * _N.w, push, hold, add, burst);
    if (_Open.z > 0) { float3 dp = (c + 0.5) * _N.w; float dn = _NoiseTex.SampleLevel(sampler_NoiseTex, dp / 210 + _T.y * float3(0.004, 0.002, -0.003), 0) * 0.6 + _NoiseTex.SampleLevel(sampler_NoiseTex, dp / 74 - _T.y * 0.006, 0) * 0.4, wet1 = max(r.x - r.z - r.w, 0); r.x -= min(wet1, _Open.z * dt * 2.6 * saturate((dn - 0.28) * 3)); }   /* droplets dry up in the air they mix with: a fixed weight for each metre of air, more in some places. The thick middle hardly notices, the thin rim breaks up */ r.xzw *= exp(-_Phys.z * dt); { float lost = r.w * (1 - exp(-(_Earth.w * 0.07 + _Low.z * 0.035) * dt)); r.x -= lost; r.w -= lost; } r.y *= exp(-_Phys.w * (1 + _Low.x * (1 + 3 * saturate(1.1 - Above((c + 0.5) * _N.w) / 4))) * dt);   // near the ground it mixes with cold air and spray
        if (add.x < 0) { r.xzw *= exp(max(add.x, -3) * dt); add.x = 0; } r += float4(add.x + add.y + add.z, add.w, add.x, add.z) * dt; if (_Dirt.x > 0.01) r.w = max(r.w, lerp(r.w, r.x * _Dirt.y, (1 - exp(-_Dirt.x * dt)) * saturate(1.1 - Above((c + 0.5) * _N.w) / 5)));   /* the foot of an explosion is mixed with the soil it stands on, in the colour landings use there */ { float hot = max(r.y - 0.35, 0); r.y -= min(_Old.x * hot * hot * dt, hot * 0.5); }   // flames lose heat fast, warm smoke slowly
    float3 e = min((float3)c, (float3)m - c); float edge = min(min(e.x, _Open.x > 0.5 ? (float)c.y : 99), min(e.z, (float)(m.y - c.y))) / 9; if (edge < 1) r *= exp(-(1 - edge) * 1.5 * dt);
    float over = max(r.x / _Most.x, 1); if (_Most.x < 2.4) over = lerp(1, over, 1 - exp(-6 * dt)); r.xzw /= over; r.y = min(r.y, 2.5); _Out4[id] = max(r, 0);
}
[numthreads(4, 4, 4)] void Flow(uint3 id : SV_DispatchThreadID)   // detail is carried along: _Aux = how far so far
{
    if (Outside(id)) return; int3 c = id; float3 v = V(c) * 2; for (int k = 0; k < 8; k++) v += _Vel.SampleLevel(sampler_Vel, UV(c + (float3(k & 1, (k >> 1) & 1, k >> 2) * 2 - 1) * 4.5), 0).xyz; v /= 10;   // the roll of the whole billow, not the jet inside it
    float sp = length(v); v *= 14 / (14 + sp); float3 dx = _Aux[min(c + int3(1, 0, 0), (int3)_N.xyz - 1)].xyz - _Aux[max(c - int3(1, 0, 0), 0)].xyz, dy = _Aux[min(c + int3(0, 1, 0), (int3)_N.xyz - 1)].xyz - _Aux[max(c - int3(0, 1, 0), 0)].xyz, dz = _Aux[min(c + int3(0, 0, 1), (int3)_N.xyz - 1)].xyz - _Aux[max(c - int3(0, 0, 1), 0)].xyz;
    _Out4[id] = float4(_Aux.SampleLevel(sampler_Aux, UV(c - v * _T.x / _N.w), 0).xyz + v * _T.x, sqrt(dot(dx, dx) + dot(dy, dy) + dot(dz, dz)) / (2 * _N.w));   // w = how badly it is stretched
}
[numthreads(4, 4, 4)] void Grow(uint3 id : SV_DispatchThreadID)   // same smoke in a larger box. _Smoke = what to copy
{
    if (Outside(id)) return; float3 q = ((id + 0.5) * _N.w - _Old.xyz) / (_N.xyz * _Old.w); _Out4[id] = any(q < 0) || any(q > 1) ? 0 : _Smoke.SampleLevel(sampler_Smoke, q, 0);
}
[numthreads(1, 1, 1)] void Rim(uint3 id : SV_DispatchThreadID)
{
    float rim = 0, all = 0, top = 0, bad = 0; int3 n = _N.xyz; int a, b;
    [loop] for (a = 2; a < n.x; a += 4) [loop] for (b = 1; b < n.y * 3 / 4; b += 4) rim = max(rim, max(max(_Smoke[int3(a, b, 9)].x, _Smoke[int3(a, b, n.z - 10)].x), max(_Smoke[int3(9, b, a)].x, _Smoke[int3(n.x - 10, b, a)].x)));
    [loop] for (a = 4; a < n.x; a += 8) [loop] for (b = 4; b < n.z; b += 8) { top = max(top, _Smoke[int3(a, n.y - 10, b)].x); [loop] for (int c = 1; c < n.y; c += 5) { float s = _Smoke[int3(a, c, b)].x; if (!(s < 1e6)) bad++; else all += s; } }
    _Stats[0] = rim; _Stats[1] = top; _Stats[2] = all * 320 * _N.w * _N.w * _N.w; _Stats[3] = bad; 
    // a coarse map for the trails: how the smoke moves and how much there is, 16 x 8 x 16
    [loop] for (a = 0; a < 16; a++) [loop] for (b = 0; b < 16; b++) [loop] for (int e = 0; e < 8; e++)
    {
        float3 q = (float3(a, e, b) + 0.5) / float3(16, 8, 16); int i = 8 + 4 * (a + 16 * (e + 8 * b)); float3 v = _Vel.SampleLevel(sampler_Vel, q, 0).xyz; _Stats[i] = v.x; _Stats[i + 1] = v.y; _Stats[i + 2] = v.z; _Stats[i + 3] = _Smoke.SampleLevel(sampler_Smoke, q, 0).x;
    }
}
// ---- light ----
float4 _Drawn;  // how much the detail cuts away, as in Cloud
float Cut(float x, float c, float soft) { float t = (x - c) / max(x, 1e-4); return x * 0.5 * (t + sqrt(t * t + soft * soft)); }   // thick smoke gets sharp lobes; where it is thin or old it only grows fainter, it does not break up into dots
float Bite(float x, float erode) { return saturate(1 - x * lerp(1.25, 0.62, saturate((erode - 0.55) / 0.25))); }   // how far into the smoke the folds reach: deep while it is young
float Seen(float x) { if (x > 1.5 || _Drawn.x < 0) return x; float c = _Drawn.x * Bite(x, _Drawn.x), f = lerp(0.5, 0.06, saturate((_Drawn.x - 0.35) / 0.42)), s = (saturate(Cut(x, 0.3 * c, f) * 1.9) + saturate(Cut(x, 0.55 * c, f) * 1.9) + saturate(Cut(x, 0.8 * c, f) * 1.9)) / 3; return min(x, s); }   // thin smoke is mostly cut away in the picture, so it must not shade as if all of it were there
[numthreads(4, 4, 4)] void Shade(uint3 id : SV_DispatchThreadID)   // half as many cells as the smoke
{
    uint3 n = (uint3)_N.xyz / 2; if (any(id >= n)) return; float3 size = _N.xyz * _N.w, p = (id + 0.5) / (float3)n * size; float a = 0, st = _N.w * 1.6;
    p += _Sun.xyz * st * 0.6; [loop] for (int k = 0; k < 22; k++) { if (any(p < 0) || any(p > size)) break; a += Seen(_Smoke.SampleLevel(sampler_Smoke, p / size, 0).x) * st; p += _Sun.xyz * st; st *= 1.06; }
    _Out1[id] = a * _Sun.w;
}
float Cloud(float3 p)   // sunlight left after the clouds (volumetric clouds publish an optical depth volume)
{
    if (_Cloud3.w < 0.5) return 1; float3 c = p - _Planet.xyz; float r = length(c);
    if (r < _Cloud3.x) { float b = dot(c, _Sun.xyz), q = b * b - r * r + _Cloud3.x * _Cloud3.x; p += _Sun.xyz * (-b + sqrt(max(q, 0))); r = _Cloud3.x; }
    float4 h = float4(p, 1); float3 l = normalize(float3(dot(_Cloud0, h), dot(_Cloud1, h), dot(_Cloud2, h))); float2 uv = l.xy / (1 + l.z) * 0.5;
    float z = (r - _Cloud3.x) / (_Cloud3.y - _Cloud3.x); if (length(uv) > 0.5 || z > 1.0001) return 1;
    return exp(-100 * _CloudVol.SampleLevel(sampler_CloudVol, float3(uv + 0.5, lerp(0.008, 0.49, saturate(z))), 0));
}
// sunlight at p after its way through the air: whole high up, red near the horizon, none in the planet's shadow
float3 Dusk(float3 p)
{
    float3 c = p - _Planet.xyz; float r = max(length(c), _Planet.w), mu = dot(c, _Sun.xyz) / r, H = max(_Air.y, 1), low = exp(-(r - _Planet.w) / H), C = sqrt(1.5708 * r / H), way, open = 1; float up = low * C / ((C - 1) * abs(mu) + 1);
    if (mu >= 0) way = up; else { float g = sqrt(max(1 - mu * mu, 0)) * r - _Planet.w; open = saturate(1 + g / max(-mu * r * 0.01, 30)); way = 2 * exp(-max(g, 0) / H) * C - up; }
    return open * exp(-max(way - low, 0) * _Air.x * float3(0.045, 0.115, 0.26));
}
// High smoke at dusk. Its light has come a long way sideways through the air, and what it passed gives the colour: low down thick air takes the blue and leaves orange and red; above that the ozone layer takes orange and red and leaves turquoise and blue (Hulburt 1953; Lange et al. 2023); above both it stays white. Kerbin is small, so a sideways way through its air is 2.8 times shorter against its depth than on Earth: made up for here
float3 High(float3 p)
{
    float3 d0 = Dusk(p), c = p - _Planet.xyz; float r = length(c), H = max(_Air.y, 1), up = (r - _Planet.w) / H, much = smoothstep(1.2, 3, up); if (much <= 0 || _Air.x <= 0) return d0; float mu = dot(c, _Sun.xyz) / r, top = 7 * H, way = max(-mu, 0) * r * 2 + sqrt(2 * _Planet.w * top), st = way / 40, o3 = 0;
    [loop] for (int i = 0; i < 40; i++) { float h = (length(c + _Sun.xyz * (i + 0.5) * st) - _Planet.w) / H; o3 += exp(-pow((h - 2.7) / 0.8, 2) * 0.5) * st; } o3 *= clamp(2.8 * sqrt(6e5 / _Planet.w), 1, 2.8) /* a planet as large as the Earth needs no help */ * _Air.w / (2.5066 * 0.8 * H);
    float open = max(max(d0.r, max(d0.g, d0.b)), 1e-4); float3 far = d0 * pow(max(d0 / open, 1e-3), 1.8) * exp(-o3 * float3(0.040, 0.027, 0.006)); return lerp(d0, far, much);
}
[numthreads(64, 1, 1)] void NodeLight(uint3 id : SV_DispatchThreadID) { if (id.x > (uint)_Grid.z) return; float3 p = _Nodes[id.x * 3].xyz; float3 c = p - _Planet.xyz; float mu = dot(c, _Sun.xyz) / length(c); float cl = lerp(1, Cloud(p), saturate((mu + 0.01) / 0.06)); _OutL[id.x] = float4(cl * High(p), cl); }   // the cloud shadows are only known for a sun above the horizon
[numthreads(8, 8, 1)] void Bin(uint3 id : SV_DispatchThreadID)   // which pieces of trail each 16 x 16 tile can see
{
    uint2 tiles = ((uint2)_Img.xy + 15) / 16; if (any(id.xy >= tiles)) return; uint at = (id.y * tiles.x + id.x) * TILE, n = 0; float2 uv = min((id.xy + 0.5) * 16 / _Img.xy, 1);
    float3 d = normalize(_Ray0.xyz + _RayX.xyz * uv.x + _RayY.xyz * uv.y);
    [loop] for (uint i = 0; i < (uint)_Grid.z && n < TILE - 1; i++)
    {
        float4 e = _Nodes[i * 3 + 1]; if (e.w < 0.5) continue; float4 A = _Nodes[i * 3], B = _Nodes[i * 3 + 3]; float4 e2 = _Nodes[i * 3 + 4]; if (max(e.x * A.w, e2.x * B.w) < (max(A.w, B.w) > 60 ? 0.0002 : 0.002) && max(_Nodes[i * 3 + 2].w * A.w, _Nodes[i * 3 + 5].w * B.w) < 0.002) continue;   // too thin to see
        float3 a = A.xyz - _Cam.xyz, u = B.xyz - A.xyz;
        float ud = dot(u, d), uu = max(dot(u, u), 1e-6), den = uu - ud * ud, s = den > uu * 1e-5 ? saturate((ud * dot(a, d) - dot(u, a)) / den) : 0;
        float3 p = a + u * s; if (dot(p, d) < 0) p = a + u * saturate(-dot(u, a) / uu);   // nearest behind the eye: the end in front counts, as in Span. Without this a dark hole with square edges stood in a trail seen from inside
        float t = max(dot(p, d), 0), g = length(p - d * t), wide = max(A.w, B.w) * 1.25;
        if (g < wide + max(length(p), 0) * _Full.w * 1.25) { n++; _OutTiles[at + n] = i; }
    }
    _OutTiles[at] = n;
}
float HG(float c, float g) { return (1 - g * g) / pow(max(1 + g * g - 2 * g * c, 1e-3), 1.5); }
float Order(uint2 p) { uint a = p.x ^ p.y; return ((a & 1) * 8 + (p.y & 1) * 4 + ((a >> 1) & 1) * 2 + ((p.y >> 1) & 1) + 0.5) / 16; }   // the start of each ray, shifted in a pattern that the smoothing in Lay cancels; the old one left a fine weave in glowing smoke
float IGN(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }
float Eye(float z) { float n = _Cam.w, f = _Ray0.w; return n * f / (z * (f - n) + n); }
static float foot;   // how much of the world one sample stands for; finer detail than that is averaged, or it would flicker
// Dust that a blast throws where there is no air: nothing holds or stirs it, so each grain keeps the speed it left with. The place of a grain, less its fall, divided by the time is that speed: detail counted by it flies with every grain and opens as the cloud does.
// Carried by each puff for itself it was squeezed into dark arcs wherever two puffs that fly apart overlap. xyz: where it all came from, falling along; w: one over the time, 0 = there is none
float4 _Loose;
float TexL(float3 v, float size) { return _NoiseTex.SampleLevel(sampler_NoiseTex, v / size, max(log2(max(foot, 1e-4) * 64 * _Loose.w / size), 0)); }
float Tex(float3 m, float size) { return _NoiseTex.SampleLevel(sampler_NoiseTex, m / size, max(log2(max(foot, 1e-4) * 64 / size), 0)); }
float InSphere(float3 o, float3 d, float R, float end) { float b = dot(o, d), q = b * b - (dot(o, o) - R * R); if (q <= 0) return 0; q = sqrt(q); return max(min(-b + q, end) - max(-b - q, 0), 0); }
float3 Warp(float3 m, float ga) { return float3(Tex(m, ga * 18), Tex(m.yzx + 7, ga * 18), Tex(m.zxy + 13, ga * 18)) - 0.42; }
float Lob(float3 m, float size) { return _Lobes.SampleLevel(sampler_Lobes, m / size, max(log2(max(foot, 1e-4) * 64 / size), 0)) - 0.45; }
static float big;   // the same without the smallest crumbs
float Curls(float3 m, float ga, float k) { big = 0.45 + Lob(m, ga * 26) * sqrt(k) * 0.58 + Lob(m.zxy, ga * 10) * k * k * 0.30; { float all = big; big = 0.45 + Lob(m, ga * 26) * sqrt(k) * 0.80 + Lob(m.zxy, ga * 10) * k * k * 0.14; return all + Lob(m.yzx, ga * 4) * k * k * k * k * 0.14; } }
float Curls2(float3 m, float ga, float k) { return 0.45 + Lob(m, ga * 26) * sqrt(k) * 0.58 + Lob(m.zxy, ga * 10) * k * k * 0.30; }   // k = how little it has been squeezed: small crumbs go first, the big lobes stay
// the detail rides on the smoke (flow), so billows roll and stretch with it instead of boiling in place
static float pale, open;
float4 _FireA, _FireB, _FireC;   // colours of sooty fire: edge, middle, core
float4 _FlameA, _FlameB;   // the glowing stretch behind an engine: orange, white-hot
float4 _Dim;   // what smoke leaves of red, green and blue in its shadow
float3 Fire(float f, float pale) { return lerp(lerp(lerp(_FireA.rgb, _FireB.rgb, saturate(f * 1.6)), _FireC.rgb, saturate(f * 2.2 - 1.3)), lerp(float3(0.34, 0.13, 0.20), float3(0.62, 0.50, 0.62), f), pale) * (1 - 0.88 * pale); }   // sooty flames shine orange; clean ones (methane, hydrogen) burn pale and faint
#define BILLOWS 3.2   // how deep the folds between the billows of a trail cut. 2.2 was still smooth close by, 4.4 tore holes
float Tex(float3 m, float size); float Lob(float3 m, float size); static float billows = 0;
// Billows of a trail: packed domes about as wide as its radius, on another cut through the noise than its fine detail, stronger here and weaker there. They hang in the air and differ all round the trail. The row of eddies (curl) returns at even steps on both sides at once, so more of that gave ribs (user, 2026-12-24 and 25)
float Lump(float3 m, float z, float fr) { m = m.yzx + float3(17.3, 5.9, 41.1); float some = lerp(Tex(m.zxy, z * 2), Tex(m.zxy, z * 4), fr); return (lerp(Lob(m, z), Lob(m, z * 2), fr) + 0.03) * lerp(0.45, 1.5, saturate((some - 0.28) * 2.6)); }
float Deep(float3 off, float R, float3 ax, float3 m, float z, float fr)   // smoke between here and the sun inside this puff, metres
{
    float3 sp = _Sun.xyz - ax * dot(_Sun.xyz, ax); float A2 = max(dot(sp, sp), 0.03), B2 = dot(off, sp), way = (-B2 + sqrt(max(B2 * B2 + A2 * (R * R - dot(off, off)), 0))) / A2; way = min(way, 5 * R);
    float3 ms = m + Skew(_Sun.xyz) * R * 0.3, o2 = off + _Sun.xyz * R * 0.3; o2 -= ax * dot(o2, ax); float n2 = lerp(Tex(ms, z), Tex(ms, z * 2), fr), s2 = (1 - length(o2) / R) * 1.55 + (n2 - 0.5) * 1.7; [branch] if (billows > 0.02) s2 += Lump(ms, z, fr) * BILLOWS * billows; s2 = saturate(s2); return s2 * 0.45 * R + max(way - 0.3 * R, 0) * 0.55;
}
// thick smoke is still opaque at a tenth of its density, so a straight fade at the walls of the volume showed as a wall. Steeper, and round at the corners
float Rim3(float3 eg) { float3 f = saturate((eg - 1.5) / float3(12, 9, 12)); float a = f.x * f.z * f.y; return a * sqrt(a); }
void Cloud(Texture3D<float4> tex, Texture3D<float> light, Texture3D<float4> fa, Texture3D<float4> fb, float4 flow, float seedB, float3 p, float3 size, float cell, float3 nof, float3 sootCol, float3 earth, float erode, float2 fade, bool prev, float3 boxLight, inout float st, inout float inBox, inout float sum, inout float od, inout float3 mix, inout float3 hot, inout float3 sunIn)
{
    float3 q = p / size; float ga = exp2(flow.y), gb = exp2(flow.z), w = flow.x, keep = 1 / sqrt(w * w + (1 - w) * (1 - w)); float3 ma = 0, mb = 0; float4 s0 = tex.SampleLevel(sampler_Smoke, q, 0); bool some = s0.x > 0.003;
    float ka = 1, kb = 1; if (some) { float4 fa4 = fa.SampleLevel(sampler_Smoke, q, 0), fb4 = fb.SampleLevel(sampler_Smoke, q, 0); float2 fray = lerp(float2(4, 0.45), float2(1.2, 0.8), saturate(s0.y * 2.5)); ka = 1 / (1 + fray.x * max(fa4.w - fray.y, 0)); kb = 1 / (1 + fray.x * max(fb4.w - fray.y, 0)); { float2 torn = lerp(float2(1.3, 2.6), float2(2.6, 5.5), smoothstep(6, 22, p.y)); ka *= 1 - smoothstep(torn.x, torn.y, fa4.w); kb *= 1 - smoothstep(torn.x, torn.y, fb4.w); }   // air that rushes along the ground pulls the detail into sheets, seen from the side as thin lines: there it becomes haze
        ma = p + nof - fa4.xyz + flow.w * float3(17.3, 5.1, 29.7); mb = p + nof - fb4.xyz + seedB * float3(17.3, 5.1, 29.7); q += (Warp(ma, ga) * ga * (1 - w) * ka * ka + Warp(mb, gb) * gb * w * kb * kb) * keep * 5 / size; }
    float4 s4 = tex.SampleLevel(sampler_Smoke, q, 0); float3 eg = min(q, 1 - q) * _N.xyz; eg.y = (_Open.x > 0.5 && prev || _Open.y > 0.5 && !prev ? min(q.y, 1 - q.y) : 1 - q.y) * _N.y; s4 *= Rim3(eg);
    if (prev && _PrevMix.x > 0) { float3 qp = (q * size - _PrevAt.xyz) / (_N.xyz * _PrevAt.w); float4 sp = 0; if (all(qp > 0) && all(qp < 1)) { sp = _Prev.SampleLevel(sampler_Prev, qp, 0); eg = min(qp, 1 - qp) * _N.xyz; eg.y = (1 - qp.y) * _N.y; sp *= Rim3(eg); } s4 = lerp(s4, sp, _PrevMix.x); }
    st = min(st, cell * (s4.x > 0.01 ? 0.9 : 1.7) * _Qual.x); inBox = st; if (s4.x <= 0.01) return;
    float n = 0.55, nf = 0.55; if (some) { float a1 = Curls(ma, ga, ka) - 0.45, a2 = big - 0.45, b1 = Curls(mb, gb, kb) - 0.45, b2 = big - 0.45; n = saturate(0.55 - (a1 * (1 - w) + b1 * w) * keep); nf = saturate(0.55 - (a2 * (1 - w) + b2 * w) * keep); }
    float soft = max(lerp(0.5, 0.06, saturate((erode - 0.35) / 0.42)), 0.5 * saturate(foot * 5 / (ga * 26))),   /* where the folds are too far away to be seen singly their mean counts: a hard cut took thin smoke away whole */
        s = saturate(Cut(s4.x, n * erode * Bite(s4.x, erode), soft) * 1.9) * smoothstep(0.015, 0.11, s4.x); if (s <= 0.003) return;   /* the last trace of smoke drew faint curtains */   // detail cuts the edges; the inside stays whole
    float e = s * _Sun.w * fade.x, soot = saturate(s4.z / s4.x), dust = saturate(s4.w / s4.x); float3 c = lerp(lerp(float3(0.93, 0.93, 0.93), sootCol, soot), earth, dust * 0.95);
    if (fade.y > 0) { float b0 = max((s4.y - 0.42) / 1.5, 0), f = b0 / (b0 + 0.55) * 1.12; float fresh = saturate(b0 * 1.4 - 0.3), nq = nf + (n - nf) * 1.6 * fresh; f = saturate(f + (nq - 0.55) * lerp(1.9, 1.5, fresh) * saturate(b0 * 4) * lerp(1, 0.55, saturate(b0))); hot += e * f * f * fade.y * Fire(f, pale); }
    // every lobe shades itself and its neighbours: the last few cells towards the sun are walked with all the detail, the rest of the way comes from the coarse shadow volume
    float way = light.SampleLevel(sampler_Light, q, 0), nook = 1; if (some && way < 14)
    {
        float3 u = _Sun.xyz * cell; float d1 = 1.1, d2 = 3.0, x1 = tex.SampleLevel(sampler_Smoke, q + u * d1 / size, 0).x, x2 = tex.SampleLevel(sampler_Smoke, q + u * d2 / size, 0).x; float2 nn = 0.55;
        if (w < 0.98) nn -= float2(Curls2(ma + u * d1, ga, ka) - 0.45, Lob(ma + u * d2, ga * 26) * sqrt(ka) * 0.58) * (1 - w) * keep; if (w > 0.02) nn -= float2(Curls2(mb + u * d1, gb, kb) - 0.45, Lob(mb + u * d2, gb * 26) * sqrt(kb) * 0.58) * w * keep; nn = saturate(nn);
        float s1 = saturate(Cut(x1, nn.x * erode * Bite(x1, erode), soft) * 1.9), s2 = saturate(Cut(x2, nn.y * erode * Bite(x2, erode), soft) * 1.9);
        way = (s1 * 2.0 + s2 * 2.4) * cell * _Sun.w + light.SampleLevel(sampler_Light, q + u * 4.0 / size, 0);
    }
    nook = 1 - lerp(0.30, 0.78, soot) * smoothstep(0.38, 0.82, n) * saturate(erode * 2);   // little of the sky is seen from inside a fold
    od += e * way; mix += e * c; if (sum < e) sunIn = boxLight; sum += e; open += e * nook * (1 - 0.34 * saturate(tex.SampleLevel(sampler_Smoke, q + float3(0, 3 * cell / size.y, 0), 0).x) - 0.30 * saturate(tex.SampleLevel(sampler_Smoke, q + float3(0, 8 * cell / size.y, 0), 0).x));   // smoke above keeps the sky off: lobes are light on top and dark below
}
// the wake close behind a craft: x in craft sizes. Closes to a neck at 2.1, then opens; before the neck a slow ring of mist turns in the pocket
float Along(float3 u, float3 d, float most) { float c = dot(u, d); c = c * c / max(dot(u, u), 1e-6); return min(1 / sqrt(max(1 - c, 1e-3)), most); }
float Neck(float x) { return x < 2.7 ? lerp(0.98, 0.28, smoothstep(0, 1, x / 2.7)) : 0.28 + 0.18 * pow(x - 2.7, 0.75); }
float NearRamp(float3 p) { float g = 1; for (int j = 0; j < (int)_Wk.x; j++) { float3 q = p - _WkA[j].xyz; float z = dot(q, _WkB[j].xyz); if (z < _WkB[j].w && z > -4 * _WkA[j].w && length(q - _WkB[j].xyz * z) < 4 * _WkA[j].w) g = min(g, smoothstep(0.42, 0.98, z / _WkB[j].w)); } return g; }
void NearWake(int j, float3 p, inout float room, inout float sum, inout float od, inout float3 mix, inout float3 own)
{
    float Rm = _WkA[j].w, L = _WkB[j].w; float3 b = _WkB[j].xyz, q = p - _WkA[j].xyz; float z = dot(q, b); float3 o = q - b * z; float out1 = max(max(-z, z - L), length(o) - Rm * _WkC[j].w * 1.35); if (out1 > 0) { room = min(room, out1 + Rm * 0.04); return; }
    float x = z / Rm, k = lerp(_WkC[j].w, 1, saturate(x / 5)), t = _WkD[j].z; float3 e1 = _WkC[j].xyz, e2 = cross(b, e1); float2 c = float2(dot(o, e1) / k, dot(o, e2) * k) / Rm; float rho = length(c), W = Neck(x), n = rho / W; room = min(room, Rm * (0.045 + 0.012 * x)); if (n > 1.6) { room = min(room, Rm * max(0.06, (n - 1.5) * W * 0.5)); return; }
    float ends = smoothstep(0, 0.35, x) * (1 - smoothstep(0.5, 1, z / L)), S = _WkD[j].w * 3.7;
    // the sheet of hot gas: long threads that run with the flow, with slow ripples across
    float2 rip = float2(Tex(float3(x * 0.5 - t * 9, S, 3), 9), Tex(float3(5, x * 0.5 - t * 9, S), 9)) - 0.42; float3 th = float3((c / W + rip * 0.35) * 5, x * 0.30 - t * 16 + S); float a = Tex(th, 6), f = Tex(th.yxz * float3(2.3, 2.3, 1.2) + 11, 6), threads = saturate((a * 0.62 + f * 0.38 - 0.27) * 3.4); threads *= threads;
    float thick = 0.10 + 0.05 * x, sheet = exp(-pow((n - 0.93) / thick, 2)), fill = smoothstep(1.5, 3.6, x), body = lerp(sheet, saturate(1.15 - n) * 0.75 + sheet * 0.25, fill);
    float knot = exp(-pow((x - 3.0) / 0.8, 2)) * saturate(1.1 - n);   // where the flow meets itself behind the neck it is squeezed and glows again
    // the pocket: mist carried round a ring, two copies that take turns to start afresh, so it never winds up
    float wisps = 0; if (x < 2.6 && n < 1)
    {
        float2 ring = float2(x - 0.95, rho - 0.48); float turn = 0.9 * exp(-dot(ring, ring) * 1.6), per = 6; float2 dirc = c / max(rho, 1e-3);
        for (int i = 0; i < 2; i++) { float ph = frac(t / per + i * 0.5), an = turn * (ph - 0.5) * per, w = 1 - abs(2 * ph - 1); float2 r2 = float2(ring.x * cos(an) - ring.y * sin(an), ring.x * sin(an) + ring.y * cos(an)); float3 m = float3(dirc * (r2.y + 0.48), r2.x) * 3.2 + float3(S, i * 5.3 + t * 0.12, floor(t / per + i * 0.5) * 2.7); m += (float3(Tex(m, 7), Tex(m.yzx + 3, 7), Tex(m.zxy + 6, 7)) - 0.42) * 2.6; float v = Tex(m, 4.2); wisps += w * pow(saturate(1 - abs(v - 0.43) * 7.5), 2.2); }
        wisps *= smoothstep(1, 0.7, n) * smoothstep(2.6, 1.7, x) * smoothstep(0.05, 0.5, x);
    }
    float g = _WkD[j].x * ends / Rm, hot = saturate(knot * 0.8 + sheet * (1 - x / 5) * 0.55); float3 tint = _WkE[j].rgb, tone = lerp(tint * float3(1, 0.36, 0.11), lerp(tint, 1, 0.5) * float3(1, 0.80, 0.55), hot);
    own += g * (tone * (body * (0.12 + 1.25 * threads) * exp(-x * 0.10) * 0.95 + knot * (0.35 + threads) * 0.75) + tint * float3(1, 0.60, 0.36) * wisps * 0.20);
    float e = _WkD[j].y * ends / Rm * (body * (0.35 + 0.65 * threads + 0.5 * saturate(_WkD[j].y / 14)) * 0.10 + wisps * 0.22); sum += e; od += e * e * Rm * W * (0.7 + 0.6 * saturate(dot(o, -_Sun.xyz) / (W * Rm))); mix += e * lerp(float3(0.95, 0.91, 0.87), float3(0.80, 0.79, 0.78), saturate(_WkD[j].y / 14));
}
// where a ray goes through the sea surface, exact although the planet is 600 km across: near = way to it, or 1e9. Seen from below, "from" = where it leaves the water
float SeaAt(float3 d, out float from)
{
    from = 0; if (_Sea.z < 0.5) return 1e9; float b = (_Sea.y + _Sea.x) * dot(_SeaUp.xyz, d), c = _Sea.x * (2 * _Sea.y + _Sea.x), q = b * b - c;
    if (_Sea.x < 0) { from = -b + sqrt(max(q, 0)); return 1e9; } return b >= 0 || q <= 0 ? 1e9 : c / (-b + sqrt(q));
}
float Nz(float3 m, float f, float size) { return _NoiseTex.SampleLevel(sampler_NoiseTex, m / size, max(log2(max(f, 1e-5) * 64 / size), 0)); }
// a place on the water as it would lie in a round splash: ahead everything is drawn out by the way the craft came in, behind it is drawn in a little
float3 Unskid(int j, float3 q) { float k = _SpE[j].w, l = length(_SpC[j].xyz); if (k < 0.02 || l < 0.05) return q; float3 d = _SpC[j].xyz / l; float x = dot(q, d); return q + d * (x * (1 / (x > 0 ? 1 + k : 1 - 0.3 * min(k, 1)) - 1)); }
// Water in the air. Each drop left the surface at the start and flies free, so place and age give its launch speed; how much water left at that speed is a fixed pattern with spikes in it
void Spray(int j, float3 p, inout float room, inout float sum, inout float od, inout float3 mix)
{
    float3 up = _SpB[j].xyz, q = p - _SpA[j].xyz; float t = max(_SpA[j].w, 0.03), H = _SpB[j].w, R = _SpC[j].w, g = _SpD[j].x, V = _SpD[j].y, S = _SpD[j].z, y = dot(q, up), slow = (1 - exp(-t * 0.5)) / 0.5; float3 flat1 = q - up * y;
    float grown = 1 - exp(-t * 0.7), rm = R * 1.5 + H * 0.26 * grown + t * 0.5, top = min(V * t, H) * 1.15 + R, wide = R * 1.6 + min(V * t, H) * 0.95 + t * 0.6 + length(_SpC[j].xyz) * slow * 1.45 + length(_SpE[j].xyz) + (R * 1.6 + H * 0.55) * _SpE[j].w, away = max(max(y - top, -y - 0.5), length(flat1) - wide); if (away > 0) { room = min(room, away + R * 0.05 + 0.02); return; }
    // no drop can be here (too high or too far out for its age, with room to spare for the ragged edge): only mist, which is smooth, so the costly part is left out and the steps are long
    { float vy0 = max(y, 0) / t + 0.5 * g * t, sp0 = vy0 / V, tn0 = max(length(flat1 - _SpC[j].xyz * (slow * min(sp0, 1.45))) - R * 0.55 - length(_SpC[j].xyz) * slow * 0.15, 0) / (t * max(vy0, 0.01)); if (sp0 > 1.42 || tn0 > 1.05 + 0.35 * min(length(_SpC[j].xyz) / V, 1) * step(0, dot(flat1, _SpC[j].xyz)) || sp0 > 1.08 && tn0 > 0.48)
    {
        float3 om = Unskid(j, flat1 - _SpE[j].xyz); float y0 = max(y, 0), r2 = length(om), hm = H * 0.38 * grown + R * 0.4, sk = R + H * 0.42 * (1 - exp(-t * 0.9)), shape = exp(-pow(r2 / rm, 2) * 1.6 - y0 / hm) + 0.8 * exp(-pow((r2 - sk) / (0.28 * sk + 0.3), 2) - y0 / (0.05 * H + 0.4)); room = min(room, max(rm * (shape > 0.02 ? 0.13 : 0.18), max(foot * 3, 0.05))); if (shape <= 0.02) return;
        float3 mm = om + up * (y0 - t * 0.4 - H * 0.12 * grown) + S * 7; float z = max(rm * 1.3, 0.8), bn = Nz(mm, foot, z) * 0.62 + Nz(mm.yzx + 5, foot, z * 0.36) * 0.38, mist = saturate(shape * 1.5 + (bn - 0.55) * 2.4) * shape * 4.6 / rm * saturate(t * 2.5) * exp(-t / (2.5 + H * 0.07)), e = mist * _SpD[j].w; if (e < 1e-5) return;
        float lee = saturate(0.5 + 0.5 * dot(flat1 - _SpC[j].xyz * (slow * min(sp0, 1.45)), -_Sun.xyz) / (R * 0.55 + 0.13 * vy0 * t + R)); sum += e; od += e * mist * rm * (0.2 + 0.4 * lee); mix += e * float3(0.95, 0.965, 0.975); return;
    } }
    float bend = (0.10 * min(V * t, H) + 0.05 * V * t * saturate(t * g / V)); float bs = max(H * 0.22, 0.6); float3 wob = float3(Nz(q - up * t * V * 0.12 + S, foot, bs), Nz((q - up * t * V * 0.12).yzx + S + 3, foot, bs), Nz((q - up * t * V * 0.12).zxy + S + 7, foot, bs)) - 0.42; float3 o = flat1 - _SpC[j].xyz * (slow * min((max(y, 0) / t + 0.5 * g * t) / V, 1.45)); { float3 wf = wob - up * dot(wob, up); o += wf * bend; y = max(y + dot(wob, up) * bend * 0.6, 0); } float rho = length(o), vy = y / t + 0.5 * g * t, vh = max(rho - R * 0.55, 0) / t, sp = vy / V, tn = vh / max(vy, 0.01), late = saturate(t * g / (2 * V)); float3 vel = (o + up * (vy * t)) / (V * t); float vl = max(length(vel), 1e-3); float3 dir = vel / vl;
    float f = foot / (V * t * vl); float3 m = dir * 2.2 + vel * 0.55 + S; float a = Nz(m, f * 2.2, 2.3), b = Nz(m.zxy * 1.07 + 3, f * 2.2, 0.8), c = Nz(m.yzx + 9, f * 2.2, 0.27), n = a * 0.55 + b * 0.30 + c * 0.15, spike = (a - 0.42) * 1.5 + (b - 0.42) * 0.7;
    float w = R * 0.55 + 0.13 * vy * t, col = exp(-pow(tn / 0.15, 2)) * smoothstep(1.0, 0.72, sp - spike * 0.55 + 0.12), fore = length(_SpC[j].xyz) / V, front = dot(o, _SpC[j].xyz) / max(rho * length(_SpC[j].xyz), 1e-3), ring = exp(-pow((tn - 0.62 * (1 + 0.5 * fore * front) - spike * 0.25) / 0.20, 2)) * smoothstep(0.66, 0.40, sp - spike * 0.35 + 0.06 - 0.16 * fore * front) * saturate(1 + 1.1 * fore * front);   // the sheet of water: high in front, low behind
   
    float veil = exp(-pow(tn / 0.55, 2)) * smoothstep(0.75, 0.2, sp - spike * 0.4) * 0.22; float fine = Nz(q - up * t * V * 0.25, foot, max(H * 0.07, 0.25)); n = n * 0.72 + fine * 0.28; float thr = lerp(0.18, 0.46, pow(late, 0.7)), torn = saturate((n - thr) * lerp(5, 6, late)), drops = (col * 10 + ring * 6 + veil * 5) * torn * pow(saturate(R / w), 0.8) / w; drops *= saturate(1.25 - late);
    // fine mist: held up by the air, spreads, drifts and thins out; a skirt of it runs out over the water
    float3 om = Unskid(j, flat1 - _SpE[j].xyz); float r2 = length(om), hm = H * 0.38 * grown + R * 0.4, sk = R + H * 0.42 * (1 - exp(-t * 0.9)); float shape = exp(-pow(r2 / rm, 2) * 1.6 - y / hm) + 0.8 * exp(-pow((r2 - sk) / (0.28 * sk + 0.3), 2) - y / (0.05 * H + 0.4)); float mist = 0;
    if (shape > 0.02) { float3 mm = om + up * (y - t * 0.4 - H * 0.12 * grown) + S * 7; float z = max(rm * 1.3, 0.8), bn = Nz(mm, foot, z) * 0.62 + Nz(mm.yzx + 5, foot, z * 0.36) * 0.38; mist = saturate(shape * 1.5 + (bn - 0.55) * 2.4) * shape; mist *= 4.6 / rm * saturate(t * 2.5) * exp(-t / (2.5 + H * 0.07)); }
    float e = (drops + mist) * _SpD[j].w; room = min(room, max(w * (e < 1e-5 ? 0.30 : 0.22), max(foot * 2, 0.04))); if (e < 1e-5) return; float lee = saturate(0.5 + 0.5 * dot(o, -_Sun.xyz) / (w + R)); sum += e; od += e * (drops * w * (0.25 + 0.75 * lee) + mist * rm * (0.2 + 0.4 * lee)); mix += e * lerp(float3(0.95, 0.965, 0.975), float3(0.80, 0.90, 0.93), saturate(drops * w * 0.12) * saturate(1.3 - y / (H * 0.35)));
}
// foam left on the water: a churned patch and rings running outwards
float Foam(float3 p, float far)
{
    float all = 0; for (int j = 0; j < (int)_Sea.w; j++)
    {
        float3 q = p - _SpA[j].xyz; q -= _SpB[j].xyz * dot(q, _SpB[j].xyz); float t = _SpA[j].w, H = _SpB[j].w, R = _SpC[j].w, r = length(Unskid(j, q - _SpC[j].xyz * min(t, 0.6) * 0.4)), L = R * 1.6 + H * 0.42 * (1 - exp(-t * 0.9)) + 0.15 * t; if (r > L * 2.2) continue; float3 m = lerp(q, Unskid(j, q), 0.6) + _SpD[j].z * 9;
        float n = Nz(m, far, max(L * 0.9, 0.5)) * 0.5 + Nz(m.zxy + 4, far, max(L * 0.27, 0.3)) * 0.32 + Nz(m.yzx, far, max(L * 0.09, 0.2)) * 0.18, edge = 1 - r / L, old = saturate(t / (6 + H * 0.12)); float s = saturate((n - 0.40 - 0.18 * old + edge * 0.45) * 5) * smoothstep(-0.25, 0.15, edge), rim = exp(-pow((r - L) / (0.09 * L + 0.15), 2)) * saturate((n - 0.30) * 4) * (1 - old); all = max(all, saturate(s * 0.9 + rim * 0.6) * (1 - old) * _SpD[j].w * saturate(t * 8));
    }
    return all;
}
// A dust storm has no front: it begins at the camera and goes on behind the smoke. One distance for each pixel then says nothing, and smoke flipped between before and behind it, dot by dot and along the horizon
// (user, Duna, 2026-12-24). So the picture as a whole gets one figure: how much a metre of the dust takes away (x), and how far the camera is inside it (y). It glides, so it cannot flicker
StructuredBuffer<float4> _Label;   // two for each piece: when it left a still nozzle, as a length | how closely those lengths lie here, as a power of two | 0 | 1 = use this; then a direction across the plume
StructuredBuffer<float4> _Mouth;   // two for each piece of trail: a point on the rim of its nozzle, how lumpy it is | which way it blows, radius of the nozzle if the smoke is to be kept behind its rim, or 0
StructuredBuffer<float4> _FogIn; RWStructuredBuffer<float4> _FogOut; float4 _FogT;   // x = share of the new value, y = 1: the clouds mod gives picture and distance
float4 CloudPix(float2 uv) { float2 s = _Deck.w * float2(1, _Full.y / _Full.x); return _Clouds[min((uint2)(max(uv, 0) * s), (uint2)s - 1)]; }
float CloudFar(float2 uv) { uint cw, ch; _CloudAt.GetDimensions(cw, ch); return _CloudAt[min((uint2)(max(uv, 0) * float2(cw, ch)), uint2(cw, ch) - 1)].x * 100; }
float Middle(inout float v[64], int n) { if (n < 1) return 0; for (int i = 1; i < n; i++) { float x = v[i]; int j = i - 1; [loop] while (j >= 0 && v[max(j, 0)] > x) { v[j + 1] = v[j]; j--; } v[j + 1] = x; } return v[n / 2]; }
[numthreads(1, 1, 1)] void Haze()
{
    float g[64], s[64]; int ng = 0, ns = 0, i; float near = 0; for (i = 0; i < 64; i++) g[i] = s[i] = 0;
    if (_FogT.y > 0.5) [loop] for (i = 0; i < 64; i++)
    {
        float2 uv = (float2(i % 8, i / 8) + 0.5) / 8; float ct = clamp(CloudPix(uv).a, 1e-4, 1), cd = CloudFar(uv), raw = _Depth[min((uint2)(uv * _Full.xy), (uint2)_Full.xy - 1)], L = raw <= 0 ? 1e6 : Eye(raw) * length(_Ray0.xyz + _RayX.xyz * uv.x + _RayY.xyz * uv.y);
        float close = cd > 0 ? (1 - ct) * smoothstep(1800, 600, cd) : 0; near += close / 64; if (close < 0.1) continue; if (L < 5e4 && ct > 0.03) g[ng++] = -log(ct) / max(L, 10); else s[ns++] = 1 / max(cd, 5);
    }
    float a = Middle(g, ng), b = Middle(s, ns), k = ng + ns > 0 ? (a * ng + b * ns) / (ng + ns) : _FogOut[0].x, inside = smoothstep(0.10, 0.38, near); float4 was = _FogOut[0]; if (!(was.x >= 0 && was.x < 10)) was = 0; if (was.y < 0.01) was.x = k;
    _FogOut[0] = float4(lerp(was.x, k, _FogT.x), lerp(was.y, inside, _FogT.x), 0, 0); _FogOut[1] = float4(a, b, ng, near);
}
#define LIST 160
#define ACT 44
#define AGREE 0.06   // two rays that differ by less than this are enough
#define LATE 8.0   // past the step limit the steps double every so many
#define ENOUGH 40   // a ray that goes through more pieces than this looks down a trail
#define EARLY 0.4   // it takes longer steps from this share of the limit on
float2 Span(uint i, float3 d)   // from where to where this piece of trail can touch the ray; y below 0 = never
{
    float4 A = _Nodes[i], B = _Nodes[i + 3]; float3 o = A.xyz - _Cam.xyz, u = B.xyz - A.xyz; float ud = dot(u, d), uu = max(dot(u, u), 1e-6), den = uu - ud * ud, od = dot(o, d), s = den > uu * 1e-5 ? saturate((ud * od - dot(u, o)) / den) : 0, wide = max(A.w, B.w) * 1.13;
    float3 c = o + u * s; if (dot(c, d) < 0) c = o + u * saturate(-dot(u, o) / uu); c -= d * max(dot(c, d), 0);   // nearest behind the eye: then the end in front counts, or a trail beside the camera was cut off straight
    if (den > uu * 1e-5 && dot(c, c) > wide * wide) return -1; return float2(max(min(od, od + ud) - wide, 0), max(od, od + ud) + wide);
}
// a passing shock front pushes the smoke outwards a little; it swings back and settles
float3 Nudge(float3 p)
{
    float3 o = 0; [loop] for (int j = 0; j < (int)_PrevMix.z; j++) { float3 v = p - _Push0[j].xyz; float m = length(v), r = _Push0[j].w, t = _Push1[j].x - max(m - r, 0) / 340; if (t <= 0 || t > 2.5) continue; o += v / max(m, 0.01) * (_Push1[j].y * smoothstep(0.25, 1, m / r) * r / max(m, r) * exp(-2.6 * t) * sin(5 * t)); } return o;
}
// smoke that rushes past close by is only a smear: longer steps and no crumbs there. v = metres it moves past the camera in a frame. Smoke that flies along with you keeps its detail
float Rush(float v, float t) { return saturate(v * 1.5 / max(t, 1) - 0.3); }
#define BELLMOST 220   // samples of bells for each ray, for all its pieces together; a long bell gets coarser, not endless
#define MIST 0.09   // from inside a bell gets hardly brighter than this
float4 _Bell;   // x: how much brighter a bell is drawn from close by, 1 at the standard distance of 4 km, up to 8 for a player who set it lower
float4 _Flare;   // a dropped booster that burns again near space: where, strength
// The bell of an engine near space, from afar and from inside (_Open.w = 1, up to 2 with the camera inside). The steps of Trace search all pieces at every step and work out all kinds of smoke: 20 ms a frame from inside (measured 2026-12-26).
// A bell needs no search: its slices are cut by planes that neighbours share (Cuts in Bloom.cs, in _Twin), so each ray crosses them one after the other, without gaps, overlaps or seams. Gas this thin neither shades itself nor hides much.
// Head: a hollow dome with a jet. Tail: older gas drifts in the winds up there and is drawn out into wisps, the tentacles. From inside: a faint mist that shimmers, no shape and no colours (user, 2026-12-26).
void BellNear(uint at, uint tiled, float3 d, float end, float jit, float smoke, inout float first, inout float3 col, inout float tr, inout float farS, inout float farW)
{
    float inside = saturate(_Open.w - 1), cs = dot(d, _Sun.xyz), ph = lerp(HG(cs, 0.55), HG(cs, -0.2), 0.45), thick = 0, away = 0, all = 0; float3 sum3 = 0; int spent = 0;   // spent: samples of this ray so far
    [loop] for (uint q = 1; q <= tiled; q++)
    {
        uint i = _Tiles[at + q] * 3, mi = i / 3 * 2; if (_Mouth[mi].w > -1.9) continue; float2 sp = Span(i, d); if (sp.y <= 0 || sp.x > end) continue; float4 A = _Nodes[i], B = _Nodes[i + 3], ea = _Nodes[i + 1], eb = _Nodes[i + 4]; float3 u = B.xyz - A.xyz; float uu = max(dot(u, u), 1e-3);
        // from plane to plane
        float3 n0 = _Twin[i].xyz, n1 = _Twin[i + 3].xyz; float a0 = dot(_Cam.xyz - A.xyz, n0), b0 = dot(d, n0), a1 = dot(_Cam.xyz - B.xyz, n1), b1 = dot(d, n1); float t0 = max(sp.x, 0.5), t1 = min(sp.y, end);
        if (abs(b0) < 1e-5) { if (a0 < 0) continue; } else if (b0 > 0) t0 = max(t0, -a0 / b0); else t1 = min(t1, -a0 / b0);
        if (abs(b1) < 1e-5) { if (a1 > 0) continue; } else if (b1 > 0) t1 = min(t1, -a1 / b1); else t0 = max(t0, -a1 / b1);
        // and only as far as its widest radius reaches
        float R0 = max(A.w, B.w) * 1.12; float3 un = u / sqrt(uu), oc = _Cam.xyz - A.xyz; oc -= un * dot(oc, un); float3 dp = d - un * dot(d, un); float qa = dot(dp, dp), qb = dot(oc, dp), qc = dot(oc, oc) - R0 * R0; if (qa > 1e-6) { float dis = qb * qb - qa * qc; if (dis <= 0) continue; dis = sqrt(dis); t0 = max(t0, (-qb - dis) / qa); t1 = min(t1, (-qb + dis) / qa); } else if (qc > 0) continue;
        if (t1 <= t0) continue; float least = max(R0 * (_Lean.x > 0.5 ? 0.12 : 0.045), (t0 + t1) * 0.0012); int steps = clamp((int)ceil((t1 - t0) / least), 1, min(_Lean.x > 0.5 ? 16 : 48, max((BELLMOST - spent) / 6, 1))); spent += steps; if (spent > BELLMOST * 2) break;   // never without a limit: a thin bell seen end on, with hundreds of pieces after a few dropped stages, asked for thousands and the graphics driver gave up (2026-12-26)
        float st = (t1 - t0) / steps, tc = qa > 1e-6 ? clamp(-qb / qa, t0, t1) : t0, near1 = R0 * 0.2, u0 = -log((tc - t0) / near1 + sqrt((tc - t0) * (tc - t0) / (near1 * near1) + 1)), u1 = log((t1 - tc) / near1 + sqrt((t1 - tc) * (t1 - tc) / (near1 * near1) + 1)), du = (u1 - u0) / steps; bool dense1 = qa > 0.01;   /* samples lie close together where the ray passes the axis and wider apart outside: evenly spread, the narrow core fell between them and had teeth */ float fan = lerp(1, 0.35 + 0.65 * smoothstep(0, 0.55, sqrt(qa)), inside);   // fan: the streaks all run to one point far down the tail, where they would end in a hard star
        [loop] for (int k = 0; k < steps; k++)
        {
            float t = t0 + st * (k + jit); [flatten] if (dense1) { float uk = u0 + du * (k + jit), ex = exp(uk); t = tc + near1 * 0.5 * (ex - 1 / ex); st = near1 * 0.5 * (ex + 1 / ex) * du; } float3 p = _Cam.xyz + d * t; float f0 = max(dot(p - A.xyz, n0), 0), f1 = max(dot(B.xyz - p, n1), 0), s = f0 / max(f0 + f1, 1e-3), r = lerp(A.w, B.w, s); float3 o = p - A.xyz - u * s, ax = normalize(lerp(n0, n1, s));   /* measured between the two cuts, so that it is the same on both sides of each: by the slice alone, streaks jumped where the path bends */ float l = length(o), coS = 1 - l / r, core = 1.12 - l / r; if (core <= 0) continue; uint tn = i;
            float rough = lerp(_Mouth[mi].w, _Mouth[mi + 2].w, s), rolled = lerp(_Twin[tn + 2].x, _Twin[tn + 5].x, s), ext = lerp(ea.x, eb.x, s); float odo = lerp(_Twin[tn + 2].y, _Twin[tn + 5].y, s); float3 m = o / r * 0.27 + ax * (odo / 12000);   // the pattern belongs to the gas: across by the share of the radius, along by the way the engine had flown when it left
            float n = lerp(_NoiseTex.SampleLevel(sampler_NoiseTex, m, 0), _NoiseTex.SampleLevel(sampler_NoiseTex, m * 0.5 + 0.31, 0), 0.5); n = 0.47 + (n - 0.47) * 1.2;
            float3 seed3 = frac(_Twin[tn + 2].z * float3(3.7, 7.3, 11.9)) * 5; float q0 = saturate(1 - coS), hot0 = exp(-lerp(_Twin[tn + 1].w, _Twin[tn + 4].w, s) * _Bell.z / 0.5);   /* by the age of the gas right here: blended between the ends of a slice, the whole core flared up with every new piece */ float3 r1 = o / max(l, 1e-4); float tail = smoothstep(0.12, 0.55, lerp(_Twin[i + 1].w, _Twin[i + 4].w, s)) * (1 - inside); float3 mw = o / r * 0.22 + ax * (odo / 60000) + 0.17; r1 += tail * 1.3 * (float3(_NoiseTex.SampleLevel(sampler_NoiseTex, mw, 0), _NoiseTex.SampleLevel(sampler_NoiseTex, mw.yzx * 1.3, 0), _NoiseTex.SampleLevel(sampler_NoiseTex, mw.zxy * 1.3, 0)) - 0.47); { float cr = cos(rolled), sr = sin(rolled); r1 = r1 * cr - cross(ax, r1) * sr + ax * (dot(ax, r1) * (1 - cr)); r1 += seed3; }
            float lean = _NoiseTex.SampleLevel(sampler_NoiseTex, r1 * 0.10 + seed3 * 0.37, 0); q0 *= 1 + 0.55 * saturate(lean - 0.36) + 0.22 * (n - 0.45); float ray1 = _NoiseTex.SampleLevel(sampler_NoiseTex, r1 * 0.42 + 0.13, 0), ray2 = _NoiseTex.SampleLevel(sampler_NoiseTex, r1 * 1.05 + float3(0.27, 0.05, 0.63), 0), ray = lerp(saturate((ray1 * 0.6 + ray2 * 0.4 - 0.36) * 4.2), 0.25 + 0.5 * smoothstep(0.15, 0.95, ray1 * 0.75 + ray2 * 0.25), inside);
            // from inside every line of sight goes through all of it: what is even adds up to a grey veil over the sky, so there mostly the streaks stay, and those soft: hard ones looked like searchlights
            // the core: dense gas starts at the nozzle and opens backwards as a cone until it is as wide as before; ahead of the engine there is none, only the thin shell (EUCASS 2023-490, fig. 12)
            float back = lerp(_Mouth[mi].x, _Mouth[mi + 2].x, s), behind = smoothstep(-0.015, 0.045, back / r), Rc = clamp(0.15 * r + 0.75 * back, 0.15 * r, r), qc = q0 * r / Rc, packed = behind * min(r / Rc, 4);
            float ragged = saturate((0.72 - ray1 * 0.75 - n * 0.25) * 2);   // at an open end each streak stops at another place
            float even = 1 - 0.55 * inside; float skin = saturate(core * 4) * exp(-pow((q0 - 0.80) / 0.15, 2)), body = saturate(core * 3) * (0.06 * even + 1.15 * ray * saturate(q0 * 3) * exp(-q0 * 1.5)) * lerp(0.12, 1, behind), jet0 = lerp(_Mouth[mi].y, _Mouth[mi + 2].y, s) * packed * (exp(-pow(qc / 0.11, 2)) * (1.5 + 1.2 * n) * even + exp(-pow(qc / 0.30, 2)) * (0.35 * even + 1.1 * ray) + hot0 * (7 * exp(-pow(qc / 0.16, 2)) * even + 2.2 * ray * ray * exp(-qc * 3.5))); float dense = lerp(0.6, 1.4, saturate((lean - 0.30) * 3.2));
            float e = skin * ((0.18 + 0.15 * n) * even + 2 * ray2 * ray1) * lerp(0.35, 1.75, saturate((lean - 0.30) * 3.2)) + body * dense + jet0; float wisp = smoothstep(0.45, 0.68, ray1 * 0.6 + ray2 * 0.4); e *= lerp(1, 0.05 + 4.5 * wisp * (0.4 + 1.2 * n), tail); e *= ext * fan * smoothstep(ragged * 0.7, ragged * 0.7 + 0.3, lerp(_Twin[i].w, _Twin[i + 3].w, s)) * lerp(1, 1.2 * smoothstep(0.1, 1, t / 900), inside);   // and a clear pocket round the camera: gas next to the lens is no shape, only fog
            if (e <= 0) continue; float3 alb = lerp(_Nodes[i + 2].rgb, _Nodes[i + 5].rgb, s); alb = lerp(alb, float3(0.93, 0.97, 1), saturate(jet0 * 0.35)); alb = lerp(alb, float3(1, 0.95, 0.86), saturate(hot0 * behind * exp(-qc * qc * 12)) * even); alb = lerp(alb, float3(0.90, 0.92, 0.95), inside * 0.8);
            // light: as in Trace for smoke without any depth
            float sun = 0.85 * (ph + 0.5 * lerp(1, ph, 0.35)) + 0.10, to = saturate(cs); float3 sun3 = (0.95 + 0.45 * to * to) * alb * alb; to *= to * to; sun += 2.2 * to * to; float3 up = normalize(p - _Planet.xyz); float3 lm = (_SunCol.rgb * (sun + sun3) * lerp(_NodeL[i / 3].rgb, _NodeL[i / 3 + 1].rgb, s) + lerp(_GndCol.rgb, _SkyCol.rgb, 0.55 + 0.45 * dot(o, up) / r)) * alb; lm /= 1 + max(dot(lm, 0.3333) - 0.75, 0) * 0.7;
            // an eye next to a sunlit hull would hardly see it, but a player can ask to: brighter from close by, never from afar
            float gain = max(_Open.z, 1), far1 = smoothstep(4000, 30000, t); lm *= lerp(min(gain * _Bell.x, 9 + 1.6 * (_Bell.x - 1)), gain, far1); [branch] if (_Flare.w > 0.001) { float3 v2 = p - _Flare.xyz; lm += gain * _Flare.w * float3(2.6, 0.95, 0.22) * exp(-dot(v2, v2) / (900.0 * 900.0)); } float x = 1 - exp(-e * st), seen = t > smoke ? tr : 1; sum3 += seen * x * lm; thick += e * st; away += x * t; all += x;
        }
    }
    float3 flash = 0; if (_Flare.w > 0.001) { float3 C = _Flare.xyz - _Cam.xyz; float tc = dot(C, d); if (tc > 0 && tc < end) { float off1 = length(C - d * tc), px = tc * 0.0011; flash += float3(1, 0.42, 0.10) * _Flare.w * max(_Open.z, 1) * 0.02 * (exp(-pow(off1 / (60 + px), 2)) * 2 + exp(-off1 / 260) * 0.35); } }
    { float lum = dot(flash, 0.3333); flash /= 1 + lum * 0.6; } if (dot(flash, 1) > 1e-5) { col += flash * (smoke < 1e8 ? tr : 1); if (all <= 0) { if (first < 0) first = 1; return; } }
    if (all <= 0) return;
    sum3 /= 1 + dot(sum3, 0.3333) * 0.2 * (_Bell.x - 1);   // the extra light is for faint gas, not for the core
    if (inside > 0)   // a faint mist whatever the size of the engine; ice crystals that stream past make it shimmer
    {
        float3 v = d * 2.2; float w = _Noise.w * 0.05; float sh = _NoiseTex.SampleLevel(sampler_NoiseTex, v + w, 0) * 0.6 + _NoiseTex.SampleLevel(sampler_NoiseTex, v.zxy * 2.7 - w * 1.7, 0) * 0.4; float shine1 = dot(sum3, 0.3333); sum3 *= lerp(1, (0.55 + 0.95 * sh) / (1 + shine1 / MIST), inside);
    } col = col * exp(-thick) + sum3; tr *= exp(-thick); farS += away; farW += all; if (first < 0) first = away / all;
}
RWStructuredBuffer<uint> _Cost;   // for the choice between the two ways: looks at pieces and steps of the whole picture / 16, and of the dearest dot
static uint spent1 = 0;   // looks at pieces and steps of this thread so far
void Trace(uint2 id, float2 uv, float jit, out float4 pic, out float dist)   // one ray
{
    pic = float4(0, 0, 0, 1); dist = 1e9; uint2 tiles = ((uint2)_Img.xy + 15) / 16; uint at = (id.y / 16 * tiles.x + id.x / 16) * TILE, count = _Tiles[at];
    float3 ray = _Ray0.xyz + _RayX.xyz * uv.x + _RayY.xyz * uv.y; float len = length(ray); float3 d = ray / len, size = _N.xyz * _N.w;
    float raw = _Depth[min((uint2)(uv * _Full.xy), (uint2)_Full.xy - 1)], end = raw <= 0 ? 3e5 : Eye(raw) * len; float from, sea = SeaAt(d, from); bool onSea = sea < end + max(3, sea * 0.012); end = min(end, sea); uint wet = 0; for (int js = 0; js < (int)_Sea.w; js++) { float3 q = _SpA[js].xyz + _SpB[js].xyz * _SpB[js].w * 0.5 - _Cam.xyz; float Rb = _SpB[js].w * 1.35 + _SpC[js].w * 3 + _SpA[js].w + length(_SpE[js].xyz) + length(_SpC[js].xyz) * 3 + (_SpC[js].w * 1.6 + _SpB[js].w * 0.55) * 1.5 * _SpE[js].w, al = dot(q, d); if (al > -Rb && dot(q, q) - al * al < Rb * Rb && al - Rb < end) wet |= 1u << js; }
    float3 inv = 1 / (abs(d) < 1e-6 ? 1e-6 : d), a = -_Cam.xyz * inv, b = (size - _Cam.xyz) * inv; float3 lo = min(a, b), hi = max(a, b);
    float g0 = max(max(lo.x, lo.y), max(lo.z, 0)), g1 = min(min(hi.x, hi.y), hi.z); bool box = _Grid.y > 0.5 && g1 > g0 && g0 < end; float3 size2 = _N.xyz * _B2.w, a2 = (_B2.xyz - _Cam.xyz) * inv, b2 = a2 + size2 * inv, lo2 = min(a2, b2), hi2 = max(a2, b2); float h0 = max(max(lo2.x, lo2.y), max(lo2.z, 0)), h1 = min(min(hi2.x, hi2.y), hi2.z); bool two = _B2.w > 0 && h1 > h0 && h0 < end; uint behind = 0; float3 coma = 0; for (int jw = 0; jw < (int)_Wk.x; jw++)
    {
        float3 q = _WkA[jw].xyz + _WkB[jw].xyz * _WkB[jw].w * 0.5 - _Cam.xyz; float Rb = _WkB[jw].w * 0.5 + _WkA[jw].w * _WkC[jw].w * 1.35, al = dot(q, d); if (_WkD[jw].x > 0.005 && al > -Rb && dot(q, q) - al * al < Rb * Rb) behind |= 1u << jw;
        if (_WkE[jw].w > 0.002)   // air too thin for a shock: a wide soft halo, drawn out behind like a comet's
        {
            float Rc = _WkA[jw].w * 5.5 + 5; float3 bk = _WkB[jw].xyz, c0 = _WkA[jw].xyz - bk * _WkA[jw].w * 1.5 - _Cam.xyz; float tc = max(dot(c0, d), 0); float3 v = d * tc - c0; float zz = dot(v, bk), lat = length(v - bk * zz), y = zz < 0 ? zz / (Rc * 0.75) : zz / (Rc * 3.2), wide2 = Rc * (1 + max(zz, 0) / (Rc * 5)); float g = exp(-(y * y + lat * lat / (wide2 * wide2)) * 2.2), g3 = exp(-(y * y * 3 + lat * lat / (wide2 * wide2) * 5) * 2.2);
            float3 fl = v - bk * zz, sm = fl + bk * (zz * 0.14 - _WkD[jw].z * 5.6 * Rc); float mott = 0.35 + 0.9 * _NoiseTex.SampleLevel(sampler_NoiseTex, sm / (Rc * 3.5), 1) + 0.55 * _NoiseTex.SampleLevel(sampler_NoiseTex, sm.zxy / (Rc * 1.4) + 0.3, 1); coma += _WkE[jw].w * mott * saturate((end - tc) / Rc + 0.8) * (g * float3(0.50, 0.22, 0.62) + g3 * float3(0.95, 0.42, 0.66));
        }
    }
    // which pieces this very ray goes through, and from where to where. Looking along a trail puts hundreds of pieces in one tile, but only few of them on a ray at one depth
    uint mine[LIST], act[ACT], hits = 0, acts = 0; float2 span[LIST]; float farthest = 0, until = -1, tIn = 1e9; bool fineOnes = false;   /* fineOnes: something else than a bell is on this ray; */ /* tIn: where the ray enters a bell */ bool every = false; uint met = 0; bool bells = false;   // bells: drawn after everything else, by BellNear
    [loop] for (uint q0 = 1; q0 <= count; q0++)
    {
        uint i = _Tiles[at + q0] * 3; float2 sp = Span(i, d); if (sp.y <= 0 || sp.x > end) continue; if (_Open.w > 0.5 && _Mouth[i / 3 * 2].w < -1.9) { bells = true; continue; } farthest = max(farthest, sp.y); if (_Mouth[i / 3 * 2].w < -1.9) tIn = min(tIn, sp.x); else fineOnes = true; met++;
        if (hits >= LIST) { every = true; continue; } mine[hits] = i; span[hits] = sp; hits++;
    }
    // A ray straight down a trail goes through hundreds of pieces. They are fetched in batches: the list holds all of them up to "wall". Before, such a ray went through the whole tile again at almost every step, and a handful of rays took 100 ms a frame (measured 2026-12-25)
    uint tiled = count; count = every ? count : hits; float wall = every ? -1 : 1e9, batch = every ? farthest * LIST * 0.8 / met : 0;
    float limit = _Img.z * (met > ENOUGH ? EARLY : 1);   // the graphics card waits for its slowest ray: a dozen rays of 300 steps with 20 pieces at each took 60 ms, all the others together 15 (measured 2026-12-25)
    if (!box && !two && count == 0 && behind == 0 && wet == 0 && !(bells = bells || _Flare.w > 0.001)) { if (dot(coma, 1) > 1e-4) pic = float4(coma, 1); return; }
    float pix = length(_RayX.xyz) / _Img.x / len, inBox = 0, mid1 = length(size * 0.5 - _Cam.xyz), tie1 = min(_N.w * 0.9, max(2.2, _N.w * 0.5)), mid2 = length(_B2.xyz + size2 * 0.5 - _Cam.xyz), tie2 = min(max(_B2.w, 0.01) * 0.9, max(2.2, _B2.w * 0.5)); { float need = min(mid1 * _Test.z, _N.w * 1.9); if (tie1 < need) tie1 *= exp2(ceil(log2(need / tie1))); need = min(mid2 * _Test.z, _B2.w * 1.9); if (tie2 < need) tie2 *= exp2(ceil(log2(need / tie2))); } tie1 *= _Qual.x; tie2 *= _Qual.x; int k = 0;
    float wetTo = -1, wetS = 0, wetO = 0; float3 wetM = 0; float wetStep = 0; float3 face = 0; float faceAt = 0; float farS = 0, farW = 0; bool fine = false; float t = from, tr = 1, near = 0, first = -1, cs = dot(d, _Sun.xyz), ph = lerp(HG(cs, 0.55), HG(cs, -0.2), 0.45); float3 col = 0, halo = 0; bool was = false; float3 boxLight = _NodeL[(uint)_Grid.z].rgb; float overcast = saturate(1 - _NodeL[(uint)_Grid.z].a);   // clouds that hide the sun pass its light on from every side
    [loop] for (k = 0; k < (int)_Img.z + 500; k++)   // past the normal limit the steps lengthen, so a ray always reaches the smoke at the back
    {
        if (t > end || tr < 0.012 || !box && !two && behind == 0 && wet == 0 && t > farthest) break; float3 p = _Cam.xyz + d * t; if (_PrevMix.z > 0) p -= Nudge(p); float foot0 = max(t * pix * _Test.x, inBox * _Test.y), hurry = 0, rush = 0, qs = _Qual.x; foot = foot0; float ent = 1e9; bool in1 = box && t >= g0 && t <= g1, in2 = two && t >= h0 && t <= h1; float grow = in1 || in2 ? exp2(max(k - _Img.z, 0) / 50) : exp2(max(k - limit, 0) / LATE); if (box && t < g0) ent = g0 - t; if (two && t < h0) ent = min(ent, h0 - t); float mid = in1 ? mid1 : mid2, tie = (in1 ? tie1 : tie2) * (fine ? 0.5 : 1); bool tied = _Test.w > 0.5 && (in1 || in2) && grow <= 1;
        float4 lab = 0; float labBest = 0; float3 across = 0, labAx = 0, labOff = 0; float shell = 0, lid = 0, rolled = 0, emb = 0; float2 curl = 0; float loose = 0; billows = 0; float ahead = 0 /* detail of the width it will have: Trail.Ahead */, lvS = 0, coS = 0, coX = 0, room = 1e9; float3 slip = 0; float ember = 0; float3 nu = 0; bool bent = false; float next = 1e9, small = 1e9, skip = 1e9, best = 0, R = 1, ext = 0, glow = 0, shine = 0, st = 1e9, ws = 0; float chain = 0, rough = 0, wall1 = 0; float3 sunIn = 1, lit = 0; float3 alb = 0, off = 0, ax = 0;
        if (count > 0 && t >= until)   // the few pieces that matter for the next stretch of the ray
        {
            if (t >= wall)
            {
                bool full = true; [loop] for (uint go1 = 0; go1 < 12 && full; go1++)
                {
                    wall = t + batch; hits = 0; full = false;
                    [loop] for (uint q2 = 1; q2 <= tiled && !full; q2++) { uint i2 = _Tiles[at + q2] * 3; float2 s2 = Span(i2, d); if (_Open.w > 0.5 && _Mouth[i2 / 3 * 2].w < -1.9) continue; if (s2.y < t || s2.x > end || s2.x > wall) continue; if (hits >= LIST) full = true; else { mine[hits] = i2; span[hits] = s2; hits++; } }
                    if (full) batch *= 0.55;
                }
                batch *= 1.4;
            }
            float reach = !every && hits <= 14 ? 1e9 : min(t + 25 + t * 0.12, wall); until = reach; acts = 0;
            [loop] for (uint q1 = 0; q1 < hits; q1++)
            {
                uint i = mine[q1]; float2 sp = span[q1];
                if (sp.y < t || sp.x > reach * 1.02) continue; if (acts < ACT) act[acts++] = i; else until = min(until, max(sp.x, t + 5 + t * 0.01));
            }
        }
        spent1 += acts + 4; if (count > 0) { skip = until - t; near = 0; }
        [loop] for (uint q = 0; q < acts; q++)
        {
            uint i = act[q]; float4 A = _Nodes[i], B = _Nodes[i + 3], ea = _Nodes[i + 1]; float3 u = B.xyz - A.xyz; float s = dot(p - A.xyz, u) / max(dot(u, u), 1e-6), r = lerp(A.w, B.w, saturate(s));
            [branch] if (ea.w < 1.5) { float l0 = length(p - A.xyz - u * saturate(s)); if (l0 >= r * 1.12) { if (l0 - r * 1.12 < skip) { skip = l0 - r * 1.12; near = r; nu = u; bent = false; wall1 = ea.x; } next = min(next, l0 - r * 1.12 + r * 0.12); continue; } }   // a plain piece out of reach (Core marks bells and re-entry ribbons with 2): three reads instead of nine, and most of the pieces looked at are out of reach
            [branch] if (_Mouth[i / 3 * 2].w < -1.9) { float past0 = max(-s, s - 1) * length(u); if (past0 > r * 0.22) { float clear0 = length(p - A.xyz - u * saturate(s)) - r * 1.12; if (clear0 < 0) next = min(next, max(past0 - r * 0.2, max(r * 0.12, 0.05 * max(t - tIn, 0)))); else next = min(next, max(clear0, r * 0.12)); skip = min(skip, max(clear0, r * 0.08)); if (!bent) { bent = true; near = fineOnes ? min(r, 60 + t * 0.001) : r * 0.8; } continue; } }   /* only the slice of a bell that holds this point needs working out */ s = saturate(s); float3 o = p - A.xyz - u * s; 
uint tn = i; float4 twc = lerp(_Twin[tn + 2], _Twin[tn + 5], s); float3 carry = 0; if (twc.w <= 0.5) carry = -lerp(_Twin[tn + 1].xyz, _Twin[tn + 4].xyz, s); else   // re-entry ribbon: two tubes that roll against each other, thin between them; a corkscrew if the air left a wingtip
            {
                float4 tw = lerp(_Twin[tn], _Twin[tn + 3], s), twb = lerp(_Twin[tn + 1], _Twin[tn + 4], s); float apart = length(tw.xyz); float3 un = normalize(u + 1e-5), ta = apart > 1e-3 ? tw.xyz / apart : normalize(cross(un, float3(0.31, 0.92, 0.23))); ta = normalize(ta - un * dot(ta, un) + 1e-5); float side = apart > 1e-3 && dot(o, ta) < 0 ? -1 : 1; r *= twb.w;
                o -= ta * (side * apart); float ph = twc.x * side; o -= (ta * cos(ph) + cross(un, ta) * sin(ph)) * (twc.y * r); float ro = side * tw.w, cs1 = cos(ro), sn = sin(ro); carry = o * (cs1 - 1) + cross(un, o) * sn + un * (dot(un, o) * (1 - cs1)) + ta * (apart > 1e-3 ? side * 3.1 * r : 0) - twb.xyz;
            }
            float l = length(o);
            if (l - r * 1.12 < skip) { skip = l - r * 1.12; near = r; nu = u; wall1 = ea.x; bent = _Mouth[i / 3 * 2].w < 0; if (bent) near = _Mouth[i / 3 * 2].w < -1.9 && !fineOnes ? r * 0.8 : min(near, 60 + t * 0.001); } /* the least step is a share of this: inside a bell of kilometres it went right over the thin spiral */ float core = 1.12 - l / r; uint mi = i / 3 * 2; if (_Mouth[mi + 1].w > 0 && core > 0) { float3 o1 = p - _Mouth[mi].xyz; float z1 = dot(o1, _Mouth[mi + 1].xyz); if (z1 < 0) { core -= 1.3 * (1 - smoothstep(2, 3.4, length(o1 - _Mouth[mi + 1].xyz * z1) / _Mouth[mi + 1].w)); if (core <= 0) { next = min(next, max(-z1, 0.03)); continue; } } }   /* only round the engine itself: exhaust that comes back up from the ground beside it is real */   /* a round piece reached back over the engine */ bool slice = _Mouth[mi].w < -1.9; if (core <= 0) { next = min(next, slice ? max(l - r * 1.12, r * 0.12) + 0.05 * max(t - tIn, 0) : l - r * 1.12 + r * 0.12); continue; } if (!slice) small = min(small, r * (0.17 + 0.5 * saturate(0.35 - core)));   /* slices of one bell are no obstacles to each other: creeping up to every one of them took 435 ms a frame from inside */ float4 eb = _Nodes[i + 4]; float x = lerp(ea.x, eb.x, s), v = core * (x + lerp(_Nodes[i + 2].w, _Nodes[i + 5].w, s) + 1e-6);
            float w3 = v * v; if (_Mouth[mi].w < -1.9) { float along1 = dot(p - A.xyz, u) / max(dot(u, u), 1e-6); float past = max(max(-along1, along1 - 1), 0) * length(u) / r, k1 = exp(-past * past * 60); lid = max(lid, k1); w3 *= max(k1 * k1 * k1, 1e-5); rolled += w3 * twc.x; }   /* a bell is cut into slices: only the slice this point lies in counts. With the round ends of its neighbours mixed in, the jet was a row of beads */ if (twc.w <= 0.5) billows += w3 * twc.w * 2; if (twc.w <= 0.5 && twc.y > 0.01) { float pr = twc.x + 2.6 * saturate(1 - l / r); curl += w3 * twc.y * float2(cos(pr), sin(pr)); }   /* deeper in, an eddy lags behind its crest: so it leans over and curls */ if (_Loose.w > 0 && twc.w <= 0.5) loose += w3 * lerp(_Twin[tn].w, _Twin[tn + 3].w, s); ws += w3; ext += w3 * x; glow += w3 * lerp(ea.y, eb.y, s); shine += w3 * lerp(_Nodes[i + 2].w, _Nodes[i + 5].w, s); alb += w3 * lerp(_Nodes[i + 2].rgb, _Nodes[i + 5].rgb, s); best = max(best, v); rush += w3 * lerp(ea.z, eb.z, s); lvS += w3 * log2(max(r, 0.25)); coS += w3 * (1 - l / r); coX += w3 * (x + 1e-6) * (1 - l / r); slip += w3 * carry; ember += _Mouth[mi].w < -1.9 || twc.w <= 0.5 ? 0 : w3 * twc.z; if (twc.w <= 0.5 && _Mouth[mi].w > -1.9) ahead += w3 * twc.z; if (_Mouth[mi].w < -1.9) emb = twc.z; off += w3 * o / r; ax += w3 * u / max(length(u), 1e-5); rough += w3 * lerp(_Mouth[mi].w, _Mouth[mi + 2].w, s); chain += ea.w > 0.55 && ea.w < 0.65 ? 0 : w3; { float wl = w3 * lerp(_Label[mi].w, _Label[mi + 2].w, s); lab.w += wl; [branch] if (wl > labBest) { labBest = wl; float far1 = clamp(dot(p - A.xyz, u) / max(dot(u, u), 1e-6), -1.5, 2.5); lab.xy = float2(lerp(_Label[mi].x, _Label[mi + 2].x, far1), lerp(_Label[mi].y, _Label[mi + 2].y, s)); across = lerp(_Label[mi + 1].xyz, _Label[mi + 3].xyz, s); labAx = u; labOff = o; } }   /* by the piece it lies in, carried straight on past its ends: averaged over all that overlap, the count changed from the middle of the plume to its edge and bent the pattern into rings like wood grain (user, 2026-12-24) */ lit += w3 * lerp(_NodeL[i / 3].rgb, _NodeL[i / 3 + 1].rgb, s);
        }
        if (ws > 0) { coX /= ext + 1e-6 * ws; curl /= ws; billows /= ws; rolled /= ws; ext /= ws; glow /= ws; shine /= ws; alb /= ws; lvS /= ws; coS /= ws; slip /= ws; ember /= ws; rush /= ws; hurry = Rush(rush, t); qs *= 1 + 1.5 * hurry; foot = max(foot0, rush * 0.12 * hurry); { float g = NearRamp(p); shine *= shine > 0 ? g : 1; if (_Wk.x > 0) ext *= g; } R = exp2(lvS); off *= R / ws; ax /= ws; chain /= ws; lit /= ws; rough /= ws; /* lab keeps its own weights */ if (rough > -1.9) coS = coX;   /* the empty fringe of a booster's plume over a thin one had the density of the first and the shape of the second: a bright line ran along between them (2026-12-27) */ }   // where puffs overlap everything mixes by weight: picking the strongest one drew hard patches where the lead changed
        float sum = 0, od = 0; float3 mix = 0, hot = 0, own = 0;
        if (best > 0)
        {
            float dim = 0, hid = 0;
            float mIn = 0; float4 c5 = 0; float3 q5 = (p - _B2.xyz) / max(size2, 1e-3); if (in2 && _B2t.y > 0)   // the volume that was set aside when the next blast came counts just as much: without it the trails inside lit up at one stroke (user, 2026-12-25)
            {
                c5 = _Smoke2.SampleLevel(sampler_Smoke, q5, 0) * _B2t.x; mIn = smoothstep(0.03, 0.55, c5.x); hid = mIn * _B2.w * 0.9; dim = _Light2.SampleLevel(sampler_Light, q5, 0) * _B2t.x;
                if (mIn > 0) { alb = lerp(alb, lerp(lerp(float3(0.93, 0.93, 0.93), _B2c.rgb, saturate(c5.z / max(c5.x, 1e-4))), _Earth2.rgb, saturate(c5.w / max(c5.x, 1e-4)) * 0.95), mIn); ext *= 1 - 0.85 * mIn; }
            }
            if (in1 && _T.w > 0)   // near a blast a trail is part of its cloud: inside it has the colour of the cloud and gives way to it, around it lies in its shadow
            {
                float3 q = p / size; float4 c4 = _Smoke.SampleLevel(sampler_Smoke, q, 0); float m = smoothstep(0.03, 0.55, c4.x); hid = max(hid, m * _N.w * 0.9); dim += _Light.SampleLevel(sampler_Light, q, 0);
                if (m > 0) { alb = lerp(alb, lerp(lerp(float3(0.93, 0.93, 0.93), _Old.rgb, saturate(c4.z / max(c4.x, 1e-4))), _Earth.rgb, saturate(c4.w / max(c4.x, 1e-4)) * 0.95), m); ext *= 1 - 0.85 * m; }
            }
            // noise that grows with the smoke: two sizes, blended as the radius passes from one to the next
            float lv = lvS + 2 + ahead / max(ws, 1e-20), fl = floor(lv), fr = lv - fl, keep = 1 / sqrt(fr * fr + (1 - fr) * (1 - fr)), z = exp2(fl); float3 m0 = p + _Noise.xyz + slip, m = Skew(p + slip) + float3(_Skew0.w, _Skew1.w, _Skew2.w); float core = coS;
            // The jet of a still engine: its pattern belongs to the smoke, so it streams with it. Counted by when the smoke left the nozzle, and in steps of two finer or coarser as that smoke bunches up or is drawn out: sliding one texture along squeezed it into ribs and folds (user, 2026-12-24)
            float still1 = lab.w > 1e-9 ? saturate(lab.w / ws) : 0, fk = 0; float3 mA = m, mB = m; [branch] if (still1 > 0.01) { float k0 = floor(lab.y); fk = smoothstep(0, 1, lab.y - k0); float3 a1 = normalize(labAx + 1e-5), e1 = across - a1 * dot(across, a1); e1 = normalize(e1 + 1e-5); float3 q3 = float3(dot(labOff, e1), dot(labOff, cross(a1, e1)), 0); mA = Skew(q3 + float3(k0 * 31.7, k0 * 17.3, lab.x * exp2(-k0))); mB = Skew(q3 + float3((k0 + 1) * 31.7, (k0 + 1) * 17.3, lab.x * exp2(-k0 - 1))); }
            float n = lerp(Tex(m, z), Tex(m, z * 2), fr), fine = 0.47, crumbs = rough < -1.9 ? 0 : 1 - saturate(hurry * 2 - 0.6); [branch] if (crumbs > 0) fine = 0.47 + (lerp(Tex(m.zxy, z * 0.25), Tex(m.zxy, z * 0.5), fr) - 0.47) * keep * crumbs; n = 0.47 + (n - 0.47) * keep; n = n * 0.72 + fine * 0.28;
            [branch] if (loose > 0.01 * ws) { float3 v = (p - _Loose.xyz) * _Loose.w; float fast1 = length(v); float3 ray = v / max(fast1, 1e-3) * 14 + fast1 * 0.10; n = lerp(n, 0.47 + (TexL(v + 5.3, 11) * 0.28 + TexL(ray + 13.7, 3.4) * 0.40 + TexL(ray.zxy + 31.1, 1.3) * 0.32 - 0.47) * 1.1, saturate(loose / ws)); }   /* ray: what left in the same direction stays together, so the sheet is combed into fine threads that point away from the blast */
            [branch] if (still1 > 0.01) { float na = lerp(Tex(mA, z), Tex(mA, z * 2), fr), nb = lerp(Tex(mB, z), Tex(mB, z * 2), fr), fa1 = lerp(Tex(mA.zxy, z * 0.25), Tex(mA.zxy, z * 0.5), fr), fb1 = lerp(Tex(mB.zxy, z * 0.25), Tex(mB.zxy, z * 0.5), fr), kk = keep / sqrt(fk * fk + (1 - fk) * (1 - fk)); float n9 = 0.47 + (lerp(na, nb, fk) - 0.47) * kk; n9 = n9 * 0.72 + (0.47 + (lerp(fa1, fb1, fk) - 0.47) * kk) * 0.28; n = lerp(n, n9, still1); m = fk < 0.5 ? mA : mB; }
            float row = 0; [branch] if (dot(curl, curl) > 1e-4) { float j = (Tex(m0 * 0.5 + 11, z * 2) - 0.47) * 16; row = (curl.x * cos(j) - curl.y * sin(j)) * saturate(1.25 - core * 1.5); }   /* the noise breaks the rings into arcs, or the plume looks like a screw */
            float lump = 0; [branch] if (billows > 0.02) lump = Lump(m, z, fr) * BILLOWS * billows * saturate(1.5 - core * 1.6);   // the skin billows, the core stays full
            shell = saturate(-rough); float s = saturate(core * 1.55 + (n - 0.5) * 1.7 * max(rough, 0) + row * 0.42 + lump); s *= s * (3 - 2 * s);
            if (shell > 0) { float e0 = saturate(core * 6) * (0.10 + 1.15 * exp(-core * 6)) + 0.30 * exp(-pow((1 - core) * 4, 2)); float solid = saturate(core * 1.5); e0 = lerp(0.55 * solid * solid * (3 - 2 * solid), e0, saturate(-rough - 1)); /* right behind the engine it is still full, it hollows out as it opens; as shells from the start its nose was a row of domes */ [branch] if (rough > -1.9) { float torn = lerp(Tex(m.yzx, z * 0.5), Tex(m.yzx, z), fr) * 0.6 + lerp(Tex(m.zxy, z * 0.25), Tex(m.zxy, z * 0.5), fr) * 0.4, big = lerp(Tex(m, z), Tex(m, z * 2), fr); float rag = saturate(core * 2.2 - 1.9 * saturate(0.62 - big)); e0 = rag * (0.25 + 0.75 * exp(-core * 3)) * pow(saturate((torn - 0.27) * 2.7), 1.5) * 3.2; s = lerp(s, e0, shell); } else   /* vented and cut-off gas: a ragged, torn cloud. As an even shell it was a ball or a pipe */ s = lerp(s, e0 * (0.35 + 1.3 * n), shell);
            [branch] if (rough < -1.9)   // the bell of an engine near space, by photographs: a skin two to three times brighter than the inside, streaks that run out from the engine, a narrow bright jet down the middle about five times the body
            {
                float3 seed3 = frac(emb * float3(3.7, 7.3, 11.9)) * 5; float q0 = saturate(1 - coS), hot0 = saturate((-rough - 2) / 0.95); float3 r1 = off / max(length(off), 1e-4); { float cr = cos(rolled), sr = sin(rolled); float3 a1 = normalize(ax + 1e-5); r1 = r1 * cr - cross(a1, r1) * sr + a1 * (dot(a1, r1) * (1 - cr)); r1 += seed3; } /* the streaks come from the engine, so they turn with the craft and wind up behind one that rolls */ float lean = _NoiseTex.SampleLevel(sampler_NoiseTex, r1 * 0.10 + seed3 * 0.37, 0), waves = n; q0 *= 1 + 0.55 * saturate(lean - 0.36) + 0.22 * (waves - 0.45); float ray1 = _NoiseTex.SampleLevel(sampler_NoiseTex, r1 * 0.42 + 0.13, 0), ray2 = _NoiseTex.SampleLevel(sampler_NoiseTex, r1 * 1.05 + float3(0.27, 0.05, 0.63), 0), ray = saturate((ray1 * 0.6 + ray2 * 0.4 - 0.36) * 4.2);
                float skin = saturate(core * 4) * exp(-pow((q0 - 0.80) / 0.15, 2)), inside = saturate(core * 3) * (0.06 + 1.15 * ray * saturate(q0 * 3) * exp(-q0 * 1.5)), jet0 = exp(-pow(q0 / 0.11, 2)) * (1.5 + 1.2 * n) + exp(-pow(q0 / 0.30, 2)) * (0.35 + 1.1 * ray) + hot0 * (7 * exp(-pow(q0 / 0.16, 2)) + 2.2 * ray * ray * exp(-q0 * 3.5));
                s = (skin * (0.18 + 1.0 * ray2 * ray1 * 2 + 0.15 * n) * lerp(0.35, 1.75, saturate((lean - 0.30) * 3.2)) + inside * lerp(0.6, 1.4, saturate((lean - 0.30) * 3.2)) + jet0) * lid; alb = lerp(alb, float3(0.93, 0.97, 1), saturate(jet0 * 0.35)); alb = lerp(alb, float3(1, 0.95, 0.86), saturate(hot0 * exp(-q0 * q0 * 12)));
            } }   /* exhaust near space is a hollow bell: the gas piles up in its skin, with a faint core down the middle */
            if (shine > 1e-7)   // hot gas drawn out along the flow; what is left of it later is only embers
            {
                float c2 = max(core, 0); c2 *= c2; float3 th = off * R * 1.6 + ax * (dot(m0, ax) * 0.13); float a = lerp(Tex(th, z * 1.6), Tex(th, z * 3.2), fr), str = saturate((a * 0.7 + n * 0.3 - 0.25) * 2.6), bits = pow(saturate((Tex(th.yzx + 3, z * 0.7) - 0.52) * 4.5), 2) * 5;
                float g2 = shine * c2 * lerp(0.2 + 1.5 * str * str, bits, ember * (1 - saturate(shine * R * 1.1)));   /* while it still burns brightly it is a flame, not sparks: as sparks it looked like glowing sand */
                float top = max(alb.r, max(alb.g, alb.b)), sat = top > 0 ? 1 - min(alb.r, min(alb.g, alb.b)) / top : 0; float3 tone = lerp(float3(1, 0.30, 0.10), float3(1, 0.70, 0.42), saturate(shine * R * 0.55)), dyed = alb / max(top, 1e-3); tone = lerp(tone, dyed * dyed, saturate(sat * 1.35)); own = g2 * tone; st = R * 0.12 * qs;
            }
            if (s > 0.004)
            {
                float deep = 0; [branch] if (rough > -1.9) { deep = Deep(off, R, ax, m, z, fr); if (still1 > 0.01 && fk > 0.02 && fk < 0.98) deep = lerp(Deep(off, R, ax, mA, z, fr), Deep(off, R, ax, mB, z, fr), fk); deep *= 1 - 0.35 * row; }   /* a bell near space is far too thin to shade itself */
                float e = ext * s; sum += e; od += e * (ext * deep + dim); mix += e * alb; if (glow >= 0) { float booster = saturate(-shine * 1e6), white = saturate((glow - 0.6) / 1.0) * booster; hot += e * glow * (1 + 1.4 * white) * lerp(_FlameA.rgb, _FlameB.rgb, white) * lerp(1, 0.3 + 1.3 * saturate(core * 1.6 + n - 0.5), booster * (1 - saturate(glow / 1.5))); /* white-hot, then orange; the edges, which meet the air, turn to smoke first */ } else { float f = saturate(-glow / 9 * 1.2 - (1 - n) * 1.45 + 0.05 + 0.3 * s); hot += e * 6.5 * f * f * Fire(f, saturate(-shine)); } sunIn = lit; st = max(min((rough < -1.9 ? max(R * (coS > 0.6 ? 0.06 : 0.11), 0.05 * max(t - tIn, 0)) /* seen from inside it reaches for kilometres all round: there the steps lengthen on the way */ : R * 0.17) * qs, min(small * qs, next)), hid);   // not past a smaller puff inside or ahead
            }
            else st = max(min(st, min(R * 0.1 * qs, min(small * qs, next))), hid);
        }
        [loop] for (int j2 = 0; j2 < (int)_Wk.x; j2++) if (behind >> j2 & 1) NearWake(j2, p, room, sum, od, mix, own);
        if (wet != 0)   // the spray has steps of its own: inside a cloud of smoke the steps are much shorter, and working it out at each of them cost most of the time of a crash at sea
        {
            if (t >= wetTo) { float rw = 1e9; wetS = 0; wetO = 0; wetM = 0; [loop] for (int j4 = 0; j4 < (int)_Sea.w; j4++) if (wet >> j4 & 1) Spray(j4, p, rw, wetS, wetO, wetM); wetStep = rw; wetTo = t + rw * 0.8; }
            sum += wetS; od += wetO; mix += wetM; room = min(room, wetStep);
        }
        float3 hot0 = hot; float sum0 = sum;   // of the trails alone
        skip = min(skip, ent); open = 0; float hb = Rush(_Qual.w, t); foot = max(foot0, _Qual.w * 0.12 * hb); if (hb > 0.6) tie *= 2;
        pale = _Seed.z; if (in1) Cloud(_Smoke, _Light, _FlowA, _FlowB, _Flow, _Seed.x, p, size, _N.w, _Noise.xyz, _Old.rgb, _Earth.rgb, _PrevMix.y, _T.zw, true, boxLight, st, inBox, sum, od, mix, hot, sunIn);
        pale = _Seed.w; if (in2) Cloud(_Smoke2, _Light2, _Flow2A, _Flow2B, _Flow2, _Seed.y, p - _B2.xyz, size2, _B2.w, _B2n.xyz, _B2c.rgb, _Earth2.rgb, _B2c.w, _B2t.xy, false, boxLight, st, inBox, sum, od, mix, hot, sunIn);
        fine = max(hot.r - hot0.r, hot.g - hot0.g) > 0.002 * (sum - sum0) + 1e-6;   // half steps through flames: they are bright, so a skipped bit of them shows
        // Fresh soot is opaque within a small part of its radius. Longer steps met its edge by chance: grain, and curved stripes where neighbouring rays all jumped in at the same distance (user, 2026-12-26).
        // soot1: longest step inside, hop: longest skip beside it, both a little different for each ray; late: the step limit without its early start, or the middle of a jet seen end on was a dark hole
        float hop = bent || shell > 0 ? 1e9 : max(3 / max(wall1, 1e-6), near * 0.12) * (0.6 + 0.8 * jit), late = exp2(max(k - _Img.z, 0) / LATE), soot1 = best > 0 && shell <= 0 ? max(1.5 / max(ext, 1e-6), R * 0.05) * (0.9 + 0.8 * jit) * max(_Qual.x / 1.5, 1) : 1e9;
        if (sum <= (shell > 0.5 ? 1e-11 : 1e-7)) { float go = max(min(skip, st), max(0.02 + t * 0.0006, best > 0 ? min(min(small, soot1), near * 0.12) : skip < 1e8 ? near * 0.12 : 0) * Along(nu, d, bent ? 1 : 12)); if (best <= 0) go = min(go, max(skip, hop)); go *= soot1 < R * 0.3 || hop < near * 1.4 ? min(grow, late) : grow; if (tied && best <= 0) { float s = tie * 2, o = mid + jit * tie; go = min(max(o + (floor((t - o) / s + 0.001) + 1) * s - t, 0.02), max(skip, max(0.02 + t * 0.0006, near * 0.12))); }   /* not over a thin trail ahead */ if (go > ent) go = max(ent + 0.001, 0.02); if ((in1 || in2) && inBox > 0) go = min(go, inBox * grow); if (in1 && end < 3e4) go = min(go, max((end - t) * 0.5, _N.w * 0.2)); go = min(go, max(room, 0.02 + t * 0.0006)); halo += tr * own * go; t += go; was = false; continue; }
        st = max(st, min(t * _Test.z, best > 0 ? R * 0.4 : 1e9) * qs) * (best > 0 ? lerp(1, Along(ax, d, 8), saturate(chain)) * (0.7 + 0.6 * jit) : 1)   /* only a trail is drawn out along its axis; a puff is round, and the long steps through it left discs with hard edges */
             * grow; if (tied && best <= 0) { was = true; float o = mid + jit * tie; st = max(o + (floor((t - o) / tie + 0.001) + 1) * tie - t, 0.02); } else if (!was) { was = true; st *= 0.3 + 0.7 * jit; } if (best > 0 && (in1 || in2) && inBox > 0) st = min(st, inBox * grow * (0.7 + 0.6 * jit));   /* long steps along a trail are only for the trail: an old wide one round the camera drew a disc of wrong thickness into the cloud behind */ { float ahead = best > 0 ? next : skip; st = min(st, max(ahead, 0.02 + t * 0.0006 + near * 0.06 * (0.5 + jit)) * grow); st = min(st, soot1 * min(grow, late)); }   // never over a small flame ahead: in a big cloud some rays hit it and others jumped it, which showed as dots
        if (in1 && best <= 0 && end < 3e4) st = min(st, max((end - t) * 0.5, _N.w * 0.2));   /* dust that lies flat on the ground is thinner than a step: some rays met it, the next jumped it */ if (st > ent) st = max(ent + 0.001, 0.02); st = min(st, max(room * min(qs, 1), 0.02 + t * 0.0006)); if (first < 0) first = t;
        od /= sum; mix /= sum; float sun = 0, w = 1, g = 1; for (int o3 = 0; o3 < 2; o3++) { sun += w * exp(-od * g) * lerp(1, ph, g); w *= 0.5; g *= 0.35; }
        float white = dot(mix, 0.3333), leak = 16 * (1 - exp(-od / 16)); float bounce = best > 0 ? smoothstep(0.45, 0.80, white) : 0; float3 sun3 = 0.95 * mix * mix / (1 + lerp(0.12, 0.05, bounce) * leak / max(mix * mix, 0.1)); sun = lerp(sun, 0.85 * sun + 0.10, bounce);   /* pale exhaust passes the light on from grain to grain: its shaded folds are mid grey, not charcoal (user, 2026-12-25). Dust, soot and live clouds as before */ { float to = saturate(cs); sun3 += 0.45 * to * to * mix * mix * exp(-leak * 0.06); }   // light that wandered through: strong in white smoke, lost in soot
        { float to = saturate(cs); to *= to * to; sun += 2.2 * to * to * exp(-leak * 1.1); }   // with the sun behind it the thin rim shines, soot too
        if (best > 0) face = off / max(R, 1e-3); else if (in1 && tr > 0.25 && t > faceAt) { float3 q = p / size, h = 3.0 / _N.xyz; face = float3(_Smoke.SampleLevel(sampler_Smoke, q - float3(h.x, 0, 0), 0).x - _Smoke.SampleLevel(sampler_Smoke, q + float3(h.x, 0, 0), 0).x, _Smoke.SampleLevel(sampler_Smoke, q - float3(0, h.y, 0), 0).x - _Smoke.SampleLevel(sampler_Smoke, q + float3(0, h.y, 0), 0).x, _Smoke.SampleLevel(sampler_Smoke, q - float3(0, 0, h.z), 0).x - _Smoke.SampleLevel(sampler_Smoke, q + float3(0, 0, h.z), 0).x); face /= max(length(face), 0.15); faceAt = t + _N.w * 6; }   // which way this lobe looks
        float3 up = normalize(p - _Planet.xyz); float sky = 0.55 + 0.45 * (best > 0 ? dot(off, up) / R : saturate(p.y / size.y * 2 - 0.4)); if (best <= 0) sky *= saturate(open / max(sum, 1e-6)) * 1.25; float3 l = _SunCol.rgb * (sun + sun3) * sunIn + (lerp(_GndCol.rgb * (1 + 1.4 * overcast), _SkyCol.rgb * (1 + 1.4 * overcast + (_SkyCol.w - 1) * (1 - 0.8 * overcast)), saturate(sky)) + max(face.x * _SkyX.rgb + face.y * _SkyY.rgb + face.z * _SkyZ.rgb, -0.6 * _SkyCol.rgb)) * (0.62 + 0.38 * exp(-od * 0.35)) * (1 + 2.0 * saturate(1 - white));   // the shaded side of dark smoke is lit by the whole sky; it is grey and bluish, not black
        float byDay = 1 + 2.2 * dot(_SunCol.rgb, 0.3333) * saturate(dot(up, _Sun.xyz) * 4);   /* sunlight outshines a small fire: every blast turned all the old smoke around it orange for a moment (user, 2026-12-25) */
        [loop] for (int j = 0; j < (int)_Grid.x; j++) { float4 ja = _Jets[j * 4], jb = _Jets[j * 4 + 1], jc = _Jets[j * 4 + 3]; float3 v = p - ja.xyz; if (jb.w < 0) jc.rgb /= byDay; if (jb.w >= 0) v -= jb.xyz * clamp(dot(v, jb.xyz), 0, jc.w * 0.6); float r2 = dot(v, v) / (jc.w * jc.w); l += jc.rgb / (1 + r2 * 14) * exp(-sqrt(r2) * 1.6) * (jb.w < 0 ? lerp(0.3, 1, saturate(white * 1.4)) : 1); if (jb.w < 0 && best > 0) { float a = r2 * 5.8; l += jc.rgb * 1.1 * lerp(0.5, 1, saturate(white * 1.4)) / (1 + a * 1.1) * saturate(1 - r2 / 40) * (0.6 - 0.4 * dot(face, v) / max(sqrt(dot(v, v)), 1e-3)); } }   /* a trail outside the cloud sees the whole fireball: its light falls off with the square of the distance, brighter on the side that faces it */   // soot swallows the light of the fire behind it: dark lobes in front of the flames
        if (_GlowCol.w > 0.5)   // the fire lights the whole cloud from inside; smoke in between holds it back
        {
            // the flame is a glowing column, not a point. Smoke scatters its light onwards, so it reaches deep and fades slowly; only the part of the way that lies in the cloud holds it back, whether this smoke is inside the cloud or not
            float3 v = _Glow.xyz + _GlowDir.xyz * (_GlowDir.w * saturate(dot(p - _Glow.xyz, _GlowDir.xyz) / max(_GlowDir.w, 1e-3))) - p; float far = length(v), a = far / _Glow.w;
            if (a < 2)
            {
                float dim = 0; if (_Grid.y > 0.5) { float3 u = v / max(far, 1e-3), size1 = _N.xyz * _N.w, iu = 1 / (abs(u) < 1e-5 ? 1e-5 : u), ka = -p * iu, kb = (size1 - p) * iu, k0 = min(ka, kb), k1 = max(ka, kb); float s0 = max(max(k0.x, k0.y), max(k0.z, 0)), s1 = min(min(k1.x, k1.y), min(k1.z, far)); if (s1 > s0) { [unroll] for (int k = 0; k < 4; k++) dim += _Smoke.SampleLevel(sampler_Smoke, (p + u * lerp(s0, s1, (k + 0.5) / 4)) / size1, 0).x; dim *= (s1 - s0) / 4 * _Sun.w; } }
                float edge = saturate(1 - a * 0.5); l += _GlowCol.rgb / (1 + lerp(1.2 + 3.5 * saturate((white - 0.4) * 2), 6, smoothstep(0.05, 0.5, a)) /* close to the flame its orange still shows by day, less on white smoke, which it would wash out */ * dot(_SunCol.rgb, 0.3333) * saturate(dot(up, _Sun.xyz) * 4)) /* the sun outshines it by day; at full strength it washed every shadow out of the smoke */ * (1.05 / (1 + dim * 0.07) / (1 + a * a * 22) + 0.16 / (1 + dim * 0.025) / (1 + a * a * 9)) * edge * edge;   // second part: light that has bounced around many times, dim but far-reaching
            }
        }
        if (count > 0 && until > t) st = min(st, max(until - t, 1)) /* a cloud kilometres wide allows long steps: never past the place where the next pieces are looked up */; float x = exp(-sum * st); float3 lm = l * mix; lm /= 1 + max(dot(lm, 0.3333) - 0.75, 0) * 0.7; { float gain = max(_Open.z, 1), far1 = smoothstep(4000, 30000, t), high1 = smoothstep(1.3, 2.6, (length(p - _Planet.xyz) - _Planet.w) / max(_Air.y, 1)); lm *= shell > 0 ? lerp(1, lerp(min(gain, 9), gain, far1), shell) : best > 0 ? lerp(1, clamp(gain * 0.13, 1, 8), high1 * far1) : 1; }   /* the trail lower down, still in the sun, glares against the night as well: in the photographs it is as bright as the bell. Seen from close by neither does */ /* ice near space against a dark sky: see Night in Bloom.cs */ col += tr * (1 - x) * (lm + hot / sum); farS += tr * (1 - x) * t; farW += tr * (1 - x); tr *= x; halo += tr * own * st; t += st;
    }
    if (_Qual.y > 0.5) { InterlockedAdd(_Tally[0], 1); InterlockedAdd(_Tally[2], (uint)k); if (k > (int)_Img.z) InterlockedAdd(_Tally[1], 1); }
    if (wet != 0 && onSea && tr > 0.01) { float a = Foam(_Cam.xyz + d * sea, sea * pix * 2) * 0.85; if (a > 0.002) { float3 l = (_SunCol.rgb * saturate(dot(_SeaUp.xyz, _Sun.xyz) * 0.9 + 0.1) * boxLight * 0.8 + _SkyCol.rgb) * float3(0.86, 0.90, 0.92); col += tr * a * l; farS += tr * a * sea; farW += tr * a; tr *= 1 - a; } }
    [branch] if (bells) BellNear(at, tiled, d, end, jit, farW > 0 ? farS / farW : 1e9, first, col, tr, farS, farW);
    halo /= 1 + max(dot(halo, 0.3333) - 0.35, 0) * 0.9; col += halo + coma;   // looking along a glowing wake adds up; keep its colour
    if (tr > 0.999 && dot(col, 1) < 1e-4) return; if (tr < 0.03) tr = max(0, tr - 0.012) * 1.67;
    if (_Deck.z > 0.5)   // clouds in front: the share of the cloud deck this side of the smoke (after Raymarched Plume Trails)
    {
        float ct = clamp(_Clouds[min((uint2)(uv * _Deck.w * float2(1, _Full.y / _Full.x)), (uint2)(_Deck.w * float2(1, _Full.y / _Full.x)) - 1)].a, 0.001, 1); float3 o = _Cam.xyz - _Planet.xyz; float all = InSphere(o, d, _Deck.y, end) - InSphere(o, d, _Deck.x, end);
        if (_Qual.z > 0.5)   // measured: the clouds cover the smoke where they are nearer than it, with a soft change where both are about as far
        {
            float cd = 0; { float cn = 0; for (int f2 = 0; f2 < 5; f2++) { float x2 = CloudFar(clamp(uv + float2(f2 == 1 ? 1 : f2 == 2 ? -1 : 0, f2 == 3 ? 1 : f2 == 4 ? -1 : 0) * 3 / _Img.xy, 0, 1)); if (x2 > 0) { cd += x2; cn += 1; } } cd /= max(cn, 1); } float sd = farW > 0 ? farS / farW : first, c = 1, inside = _FogIn[0].y; if (ct < 0.995 && cd > 0 && sd > 0) c = lerp(1, ct, smoothstep(-0.5, 0.5, (sd - cd) / max(0.4 * cd, 90))); float3 col1 = col * c; float tr1 = 1 - (1 - tr) * c;
            if (inside > 0.001 && sd > 0)   // in the storm: the dust between here and the smoke covers it by as much as there is of it, in the colour of the dust, whatever stands behind
            {
                float4 f = 0; for (int f1 = 0; f1 < 9; f1++) f += CloudPix(clamp(uv + (float2(f1 % 3, f1 / 3) - 1) * 0.03, 0, 1)) * float4(1, 1, 1, -1) + float4(0, 0, 0, 1); float3 dust = f.rgb / max(f.a, 1e-3); float cf = exp(-_FogIn[0].x * sd); col = lerp(col1, col * cf + dust * (1 - cf) * (1 - tr), inside); tr = lerp(tr1, tr, inside);
            }
            else { col = col1; tr = tr1; }
        }
        else if (ct < 0.995 && all > 1) { float front = InSphere(o, d, _Deck.y, first) - InSphere(o, d, _Deck.x, first), c = pow(ct, saturate(front / all)); col *= c; tr = 1 - (1 - tr) * c; }
    }
    pic = float4(col, tr); dist = farW > 0 ? farS / farW : 1e9;
}
// Far away one point of the picture covers several cells of the cloud. One ray picked one of them, which showed as grain that crawled when the camera turned: there four rays share the point. Far smoke covers few points, so this costs little
// Only rays that meet a cloud: before, one far cloud made all rays of the picture four, those through trails and empty sky as well. If one cloud needs it the other gets it too: with one ray it had dark specks beside its smooth neighbour (user, 2026-12-25)
bool Grainy(float3 corner, float cell, float px) { return px * length(corner + _N.xyz * cell * 0.5 - _Cam.xyz) / cell > 0.45; }
bool Meets(float3 d, float3 corner, float cell, float px)
{
    float3 half1 = _N.xyz * cell * 0.5, c = corner + half1 - _Cam.xyz; half1 += length(c) * px * 3;
    float3 inv = 1 / (abs(d) < 1e-6 ? 1e-6 : d), a = (c - half1) * inv, b = (c + half1) * inv, lo = min(a, b), hi = max(a, b); return min(min(hi.x, hi.y), hi.z) > max(max(lo.x, lo.y), max(lo.z, 0));
}
void Dot(uint2 id, out float4 picOut, out float farOut)   // one dot of the picture of the smoke
{
    float4 sum = 0; float2 far = 0; float px = length(_RayX.xyz) / _Img.x; bool one = _Grid.y > 0.5, two = _B2.w > 0; int n = 1;
    if (one && Grainy(0, _N.w, px) || two && Grainy(_B2.xyz, _B2.w, px))
    {
        float2 uv0 = (id + 0.5) / _Img.xy; float3 d0 = normalize(_Ray0.xyz + _RayX.xyz * uv0.x + _RayY.xyz * uv0.y); if (one && Meets(d0, 0, _N.w, px) || two && Meets(d0, _B2.xyz, _B2.w, px)) n = (int)_Lean.y;
    }
    float jit = Order(id);
    // two rays first; the other two only where those differ: at edges and dark folds, not in smooth smoke or empty air
    float4 pic0 = 0; [loop] for (int turn = 0; turn < n; turn++) { int k = turn == 1 ? 3 : max(turn - 1, 0); /* 0, 3, 1, 2: the first two lie opposite each other */ float2 o = n == 1 ? 0.5 : float2(k & 1 ? 0.625 : 0.125, k == 0 ? 0.375 : k == 1 ? 0.125 : k == 2 ? 0.875 : 0.625) + float2(k == 2 ? 0.25 : k == 3 ? 0.25 : 0, 0); float4 pic; float dist; Trace(id, (id + o) / _Img.xy, frac(jit + k * 0.25), pic, dist); sum += pic; if (turn == 0) pic0 = pic; if (turn == 1 && n > 2) { float4 q = abs(pic - pic0); if (max(max(q.r, q.g), max(q.b, q.a)) < AGREE) n = 2; } if (dist < 1e8) far += float2(dist, 1) * (1.0001 - pic.a); }
    picOut = sum / n; farOut = far.y > 0 ? far.x / far.y : 1e9;
}
[numthreads(8, 8, 1)] void March(uint3 id : SV_DispatchThreadID) { if (any(id.xy >= (uint2)_Img.xy)) return; float4 p; float f; Dot(id.xy, p, f); _OutPic[id.xy] = p; _OutFar[id.xy] = f; if (spent1 > 0 && ((id.x | id.y) & 1) == 0) /* the same dots as in Seed */ { InterlockedAdd(_Cost[0], (spent1 + 2) / 4); InterlockedMax(_Cost[1], spent1); } }
// Smoke is smooth nearly everywhere: with a crash all round the camera 68 % of the dots lie within 0.04 of what their neighbours say, and every ray there costs some 1,500 looks at pieces of trail (240 ms a frame on an RTX 3050, 110 on an RX 7900 XTX, measured 2026-12-26/27).
// So Seed sends a ray through every second dot of every second row, and Fill sends more only where those differ or could have missed something. The rays left over are shared out evenly among the 64 threads, so none waits for another
Texture2D<float4> _SeedPic; Texture2D<float> _SeedFar;
#define ALIKE 0.04   // neighbours that differ by less than this speak for the dots between them
[numthreads(8, 8, 1)] void Seed(uint3 id : SV_DispatchThreadID) { uint2 q = id.xy * 2; if (any(q >= (uint2)_Img.xy)) return; float4 p; float f; Dot(q, p, f); _OutPic[id.xy] = p; _OutFar[id.xy] = f; if (spent1 > 0) { InterlockedAdd(_Cost[0], (spent1 + 2) / 4); InterlockedMax(_Cost[1], spent1); } }
groupshared uint todo[192], todoN, thinHere;
float Raw(uint2 q) { return _Depth[min((uint2)((q + 0.5) / _Img.xy * _Full.xy), (uint2)_Full.xy - 1)]; }
[numthreads(8, 8, 1)] void Fill(uint3 id : SV_DispatchThreadID, uint3 sq : SV_GroupID, uint me : SV_GroupIndex)   // one group for each square of 16 x 16 dots, the same squares as in Bin
{
    if (me == 0) { todoN = 0; thinHere = 0; } GroupMemoryBarrierWithGroupSync();
    uint2 tiles = ((uint2)_Img.xy + 15) / 16; bool there = all(sq.xy < tiles); uint at = (sq.y * tiles.x + sq.x) * TILE, count = there ? _Tiles[at] : 0; float pix = length(_RayX.xyz) / _Img.x;
    [loop] for (uint q0 = 1 + me; q0 <= count; q0 += 64) { uint i = _Tiles[at + q0] * 3; float4 A = _Nodes[i], B = _Nodes[i + 3]; if (min(A.w, B.w) < max(length(A.xyz - _Cam.xyz), length(B.xyz - _Cam.xyz)) * pix * 1.5) InterlockedOr(thinHere, 1); }   // a trail this thin fits between the dots of Seed
    GroupMemoryBarrierWithGroupSync();
    uint2 base = id.xy * 2, most = ((uint2)_Img.xy + 1) / 2 - 1; bool thin = thinHere != 0;
    [branch] if (all(base < (uint2)_Img.xy))
    {
        float4 c[4]; float f[4], r[4]; bool edge = any(id.xy + 1 > most); [unroll] for (uint j = 0; j < 4; j++) { uint2 s = min(id.xy + uint2(j & 1, j >> 1), most); c[j] = _SeedPic[s]; f[j] = _SeedFar[s]; r[j] = Raw(s * 2); }
        _OutPic[base] = c[0]; _OutFar[base] = f[0];
        [unroll] for (uint o = 1; o < 4; o++)
        {
            uint2 q = base + uint2(o & 1, o >> 1); if (any(q >= (uint2)_Img.xy)) continue;
            // between two dots those two decide, in the middle all four
            uint n0 = o == 1 ? 1 : o == 2 ? 2 : 3; float4 lo = min(c[0], c[n0]), hi = max(c[0], c[n0]), mid = (c[0] + c[n0]) * 0.5; float raw = (r[0] + r[n0]) * 0.5, far = 0, fw = 0; if (o == 3) { lo = min(lo, min(c[1], c[2])); hi = max(hi, max(c[1], c[2])); mid = (mid + (c[1] + c[2]) * 0.5) * 0.5; raw = (raw + (r[1] + r[2]) * 0.5) * 0.5; }
            [unroll] for (uint g = 0; g < 4; g++) if ((g == 0 || g == n0 || o == 3) && f[g] < 1e8) { float w = 1.0001 - c[g].a; far += f[g] * w; fw += w; }
            float4 dif = hi - lo; float own = Raw(q); bool ask = edge || thin || max(max(dif.r, dif.g), max(dif.b, dif.a)) > ALIKE || hi.a > 0.98 /* clear air costs next to nothing, and a wisp between the dots would be lost */ || abs(own - raw) > 0.05 * max(own, raw) /* something stands in front here, or does not */;
            if (ask) { uint slot; InterlockedAdd(todoN, 1, slot); todo[slot] = q.y << 16 | q.x; } else { _OutPic[q] = mid; _OutFar[q] = fw > 0 ? far / fw : 1e9; }
        }
    }
    GroupMemoryBarrierWithGroupSync();
    uint left = todoN; [loop] for (uint k = me; k < left; k += 64) { uint2 q = uint2(todo[k] & 0xffff, todo[k] >> 16); float4 p; float d; Dot(q, p, d); _OutPic[q] = p; _OutFar[q] = d; }
}
float Erf(float x) { float a = abs(x), t = 1 / (1 + 0.47047 * a); return sign(x) * (1 - t * (0.3480242 + t * (-0.0958798 + t * 0.7478556)) * exp(-a * a)); }
// Which pieces can reach a square of 8 x 8 dots, one bit for each: the 64 threads of the square share the search, then every dot adds up only those, in the old order. Before, all million dots read all pieces, so the map grew dearer with every longer trail
#define PIECES 8192   // Budget.MostPieces
groupshared uint near1[PIECES / 32];
[numthreads(8, 8, 1)] void SunMap(uint3 id : SV_DispatchThreadID, uint3 sq : SV_GroupID, uint me : SV_GroupIndex)   // the trails seen from the sun, an eighth of the rows each frame
{
    uint2 px = uint2(id.x, id.y + (uint)_MapA.w); float2 at = ((px + 0.5) / 1024 * 2 - 1) * _MapC.w; float sum = 0, high = 0; uint all = min((uint)_Grid.z, PIECES), words = (all + 31) / 32;
    [loop] for (uint clean = me; clean < words; clean += 64) near1[clean] = 0;
    GroupMemoryBarrierWithGroupSync();
    { float2 mid = ((sq.xy * 8 + float2(4, 4 + _MapA.w)) / 1024 * 2 - 1) * _MapC.w; float dot1 = _MapC.w / 512;   // width of a dot
    [loop] for (uint j = me; j < all; j += 64)
    {
        float4 e = _Nodes[j * 3 + 1]; if (e.w < 0.8) continue; float4 A = _Nodes[j * 3], B = _Nodes[j * 3 + 3]; float x2 = _Nodes[j * 3 + 4].x; if (max(e.x * A.w, x2 * B.w) < 0.004) continue;
        float3 a = A.xyz - _MapC.xyz, b = B.xyz - _MapC.xyz; float2 a2 = float2(dot(a, _MapA.xyz), dot(a, _MapB.xyz)), b2 = float2(dot(b, _MapA.xyz), dot(b, _MapB.xyz)), u = b2 - a2, w = mid - a2; float L = max(length(u), 0.01), t = dot(w, u) / L;
        float reach = 3 * (0.53 * max(A.w, B.w) + dot1 * 0.75) + dot1 * 5.2; if (length(w - u * (t / L)) > reach || t < -reach || t > L + reach) continue;   // 5.2: from the middle of the square to its corner dot, and a little
        InterlockedOr(near1[j / 32], 1u << (j & 31));
    } }
    GroupMemoryBarrierWithGroupSync();
    [loop] for (uint word = 0; word < words; word++) { uint bits = near1[word]; [loop] while (bits != 0)
    {
        uint i = word * 32 + firstbitlow(bits); bits &= bits - 1;
        float4 e = _Nodes[i * 3 + 1]; if (e.w < 0.8) continue; float4 A = _Nodes[i * 3], B = _Nodes[i * 3 + 3]; float x2 = _Nodes[i * 3 + 4].x; if (max(e.x * A.w, x2 * B.w) < 0.004) continue;
        float3 a = A.xyz - _MapC.xyz, b = B.xyz - _MapC.xyz; float2 a2 = float2(dot(a, _MapA.xyz), dot(a, _MapB.xyz)), b2 = float2(dot(b, _MapA.xyz), dot(b, _MapB.xyz)), u = b2 - a2, w = at - a2; float L = max(length(u), 0.01), t = dot(w, u) / L, s = saturate(t / L);
        float R = lerp(A.w, B.w, s), S = 0.53 * R + _MapC.w / 1024 * 1.5, off = length(w - u * (t / L)); if (off > 3 * S || t < -3 * S || t > L + 3 * S) continue;
        // smoke smeared along the whole piece with round ends: what one piece lacks at a bend the next one adds, so no gaps and no doubled wedges
        float part = 0.5 * (Erf(t / (S * 1.4142)) - Erf((t - L) / (S * 1.4142))), od = lerp(e.x, x2, s) * 0.583 * R * R / S * exp(-off * off / (2 * S * S)) * part * length(b - a) / L; sum += od; high += od * lerp(dot(a, _Sun.xyz), dot(b, _Sun.xyz), s);
    } }
    _OutPic[px] = float4(sum, high, 0, 0);
}
float Above(Texture3D<float> light, float3 p, float3 size, float cell)   // smoke of a live cloud between p and the sun
{
    float3 inv = 1 / (abs(_Sun.xyz) < 1e-5 ? 1e-5 : _Sun.xyz), a = -p * inv, b = (size - p) * inv, lo = min(a, b), hi = max(a, b); float t0 = max(max(lo.x, lo.y), max(lo.z, 0)), t1 = min(min(hi.x, hi.y), hi.z); if (t1 <= t0) return 0; float3 q = (p + _Sun.xyz * (t0 + 0.5 * cell)) / size; float3 e = min(q, 1 - q) * size / cell; return light.SampleLevel(sampler_Light, saturate(q), 0) * saturate(t1 - t0);
}
float2 SunSoft(float2 uv)   // B-spline over 16 dots, so a coarse picture still gives a round, soft edge
{
    float2 s = uv * 1024 - 0.5, i = floor(s), f = s - i, a = (1 - f) * (1 - f) * (1 - f) / 6, b = (4 - 6 * f * f + 3 * f * f * f) / 6, d = f * f * f / 6, c = 1 - a - b - d, g0 = a + b, g1 = c + d; float2 p0 = (i - 0.5 + b / g0) / 1024, p1 = (i + 1.5 + d / g1) / 1024;
    return (_SunMap.SampleLevel(sampler_SunMap, p0, 0).xy * g0.x + _SunMap.SampleLevel(sampler_SunMap, float2(p1.x, p0.y), 0).xy * g1.x) * g0.y + (_SunMap.SampleLevel(sampler_SunMap, float2(p0.x, p1.y), 0).xy * g0.x + _SunMap.SampleLevel(sampler_SunMap, p1, 0).xy * g1.x) * g1.y;
}
float SunThrough(float2 uv, float high, float thin)   // share of the sun left behind the trails; the light is averaged, not the smoke, or thick smoke would keep a hard edge
{
    float2 c = SunSoft(uv); float lift = c.x > 1e-4 ? c.y / c.x - high : 0, wide = 0, ws = 0; [unroll] for (int j = 0; j < 16; j++) { float a = j * 0.3927; float2 q = _SunMap.SampleLevel(sampler_SunMap, uv + float2(cos(a), sin(a)) * (j & 1 ? 60 : 125) / (2 * _MapC.w), 0).xy; wide += q.y; ws += q.x; }
    if (c.x < 1e-5 && ws < 1e-5) return 1;   // no smoke between here and the sun, nor near that line: most of the ground
    lift = max(max(lift, ws > 1e-4 ? wide / ws - high : 0), 0) /* ground far away on the side of the sun lies tens of kilometres "above" the smoke: exp(-lift / 800) ran over there, and left a black line towards the sun (Earth, 2026-12-28) */; float r = clamp(14 + 0.085 * lift, 14, 125), sum = 0, all = 0;
    int dots = _Lean.x > 0.5 ? 12 : 40; [loop] for (int k = 0; k < dots; k++) { float f = sqrt((k + 0.5) / dots), a = k * 2.39996, g = exp(-f * f * 1.6); float2 q = _SunMap.SampleLevel(sampler_SunMap, uv + float2(cos(a), sin(a)) * f * r / (2 * _MapC.w), 0).xy; sum += g * exp(-0.7 * thin * q.x * q.x / (q.x + 0.3) * saturate((q.y / max(q.x, 1e-5) - high) / 20 - 0.5)); all += g; }
    return lerp(1, sum / all, exp(-lift / 800));   // the higher the smoke, the more light from the sun's rim and the sky fills its shadow: from far up only a faint, wide smudge is left
}
void Film(int k, float3 d, float seen, float mid, float dither, inout float4 back, inout float4 front)   // looked through in two halves, what lies behind the smoke of this pixel and what lies before it
{
    float3 c = _Cam.xyz - _FilmA[k].xyz, o = float3(dot(c, _FilmB[k].xyz), dot(c, _FilmC[k].xyz), dot(c, _FilmD[k].xyz)), v = float3(dot(d, _FilmB[k].xyz), dot(d, _FilmC[k].xyz), dot(d, _FilmD[k].xyz));
    float Ra = min(_FilmB[k].w, _FilmA[k].w), Rg = _FilmF[k].z < 0 ? 0 : min(_FilmF[k].w, _FilmA[k].w), R = max(Ra, Rg), a = max(dot(v.xz, v.xz), 1e-6), b = dot(o.xz, v.xz), q = dot(o.xz, o.xz) - R * R, D = b * b - a * q; if (D <= 0) return; D = sqrt(D); float t0 = max((-b - D) / a, 0), t1 = min((-b + D) / a, seen), top = _FilmF[k].y + (_FilmF[k].z < 0 ? _FilmF[k].w * _FilmF[k].w / (-2 * _FilmF[k].z) * 1.5 + 0.3 : _FilmF[k].z * 7), vy = abs(v.y) < 1e-5 ? 1e-5 : v.y, ya = (_FilmF[k].x - 1 - o.y) / vy, yb = (top - o.y) / vy;
    t0 = max(t0, min(ya, yb)); t1 = min(t1, max(ya, yb)); if (t1 <= t0) return; bool land = seen <= t1 + 0.01; float was = t1; float3 lamp = float3(dot(_Glow.xyz - _FilmA[k].xyz, _FilmB[k].xyz), dot(_Glow.xyz - _FilmA[k].xyz, _FilmC[k].xyz), dot(_Glow.xyz - _FilmA[k].xyz, _FilmD[k].xyz)), base = _SunCol.rgb * 0.5 + lerp(_GndCol.rgb, _SkyCol.rgb, 0.7) * 0.85;
    [loop] for (int i = 1; i <= 20; i++)   // from the far end to the eye, close together where the ray meets the ground
    {
        float u = (i - 0.5 + 0.8 * (dither - 0.5)) / 20, e = i / 20.0; if (land) { u = u * u * u; e = e * e * e; } float t = lerp(t1, t0, u), next = lerp(t1, t0, e), len = was - next; was = next; float3 p = o + v * t; float l = length(p.xz); if (l > R) continue;
        float2 g = _FilmMap.SampleLevel(sampler_FilmMap, float2(((p.x / _FilmA[k].w * 0.5 + 0.5) * 32 + 0.5) / 33 * 0.25 + k * 0.25, ((p.z / _FilmA[k].w * 0.5 + 0.5) * 32 + 0.5) / 33), 0); float h = max(p.y - g.x, 0);
        [branch] if (_FilmF[k].z < 0)   // no air: the shock runs out through the ground, and where it passes the surface throws its dust straight up. A moment, and all of it has fallen back. Nothing blows it along
        {
            float pull = -_FilmF[k].z, since = _FilmC[k].w - max(l - _FilmD[k].w * 0.35, 0) / 95; if (since <= 0 || h > _FilmF[k].w * _FilmF[k].w / pull * 0.5 * 1.7) continue; float2 e2 = p.xz; float a1 = _NoiseTex.SampleLevel(sampler_NoiseTex, float3(e2.x, _FilmD[k].w * 7, e2.y) / 97, 0), a2 = _NoiseTex.SampleLevel(sampler_NoiseTex, float3(e2.y, h * 2.0, e2.x) / 31, 0), a3 = _NoiseTex.SampleLevel(sampler_NoiseTex, float3(e2.x * 0.8 + e2.y * 0.6, h * 1.2, e2.y * 0.8 - e2.x * 0.6) / 11, 0);
            float up0 = _FilmF[k].w * pow(saturate(_FilmD[k].w * 0.6 / max(l, 1)), 0.55) * saturate((_FilmA[k].w - l) / (_FilmA[k].w * 0.5)) * (0.45 + 1.2 * saturate((a1 * 0.5 + a2 * 0.5 - 0.30) * 2.6)), high1 = up0 * since - 0.5 * pull * since * since; if (high1 <= 0.02 || h > high1 * 1.25) continue;
            float s0 = _FilmE[k].w * g.y * 1.7 * smoothstep(0.24, 0.66, a2 * 0.55 + a3 * 0.45) * saturate(up0 / 0.5) * saturate(high1 / 0.35) * smoothstep(1.25, 0.45, h / high1) / max(high1, 0.35), x0 = exp(-s0 * len); float3 col0 = base * _FilmE[k].rgb * 1.35; if (t > mid) { back.rgb = back.rgb * x0 + col0 * (1 - x0); back.a *= x0; } else { front.rgb = front.rgb * x0 + col0 * (1 - x0); front.a *= x0; } continue;
        }
        float tau = max(_FilmC[k].w - max(l - _FilmD[k].w, 0) / 340, 0), deep = _FilmF[k].z * (0.35 + 1.15 * sqrt(tau)) * (1 - 0.5 * l / _FilmA[k].w); if (h > deep * 5) continue;
        float2 out1 = p.xz / max(l, 1); float2 m = p.xz - out1 * 9 * (1 - exp(-tau * 1.2)); float2 m1 = float2(m.x * 0.819 - m.y * 0.574, m.x * 0.574 + m.y * 0.819), m2 = float2(m.x * 0.292 + m.y * 0.956, m.y * 0.292 - m.x * 0.956); float wide = _NoiseTex.SampleLevel(sampler_NoiseTex, float3(m1.x, _FilmD[k].w * 7, m1.y) / 233, 0); m2 += wide * 40; float n = wide * 0.5 + _NoiseTex.SampleLevel(sampler_NoiseTex, float3(m2.x, h * 1.5, m2.y) / 71, 0) * 0.32 + _NoiseTex.SampleLevel(sampler_NoiseTex, float3(m1.y + wide * 25, h * 2 - tau * 1.5, m1.x) / 19, 0) * 0.18;
        float push = pow(saturate(_FilmD[k].w * 0.7 / max(l, 1)), 0.9) * saturate((_FilmA[k].w - l) / (_FilmA[k].w * 0.45)), lip = exp(-max(Ra - l, 0) / (3 + 0.05 * _FilmA[k].w)) * step(_FilmB[k].w, _FilmA[k].w * 1.29);
        float since1 = max(_FilmC[k].w - max(l - _FilmD[k].w * 0.3, 0) / 1500, 0), shoved = 1 - exp(-tau * 5), tall1 = (0.30 + 1.3 * push) * (1 - exp(-since1 * 10)) * (1 + 0.6 * shoved) + 0.05; float2 m3 = p.xz - out1 * (1.5 + 5 * push) * shoved; float b2 = _NoiseTex.SampleLevel(sampler_NoiseTex, float3(m3.y, h * 2, m3.x) / 31, 0), b3 = _NoiseTex.SampleLevel(sampler_NoiseTex, float3(m3.x * 0.8 + m3.y * 0.6, h * 1.2, m3.y * 0.8 - m3.x * 0.6) / 11, 0);
        float hop1 = 1.5 * exp(-since1 * 1.5) * saturate((Rg - l) / 4) * saturate((b2 * 0.55 + b3 * 0.45 - 0.33) * 3.8) * exp(-h / tall1) / (0.3 + tall1) * (0.5 + deep);
        {   // the wind behind the air shock: it tears the loose soil off and rolls it outward, very fast at first and stopped within a second. Its front is torn, its pattern opens with it
            float rr = _FilmD[k].w, ageS = _FilmC[k].w, Rs = rr * (0.45 + 2.7 * (1 - exp(-ageS * 5.5)) + 0.10 * ageS), q1 = l / Rs; if (q1 < 1.7) { float2 m4 = p.xz / Rs * 2.4 + _FilmB[k].xz * 3.1; float c1 = _NoiseTex.SampleLevel(sampler_NoiseTex, float3(m4.x, ageS * 0.03, m4.y) * 0.11, 0), c2 = _NoiseTex.SampleLevel(sampler_NoiseTex, float3(m4.y, h / rr * 0.9 - ageS * 0.10, m4.x) * 0.33 + 0.37, 0), c3 = _NoiseTex.SampleLevel(sampler_NoiseTex, float3(m4.x * 0.8 + m4.y * 0.6, h / rr * 1.6 - ageS * 0.2, m4.y * 0.8 - m4.x * 0.6) * 0.95, 0), rag = c1 * 0.4 + c2 * 0.38 + c3 * 0.22;
            float body1 = smoothstep(1.02, 0.55, q1 + (0.45 - c1 * 0.6 - c2 * 0.4) * 2.2), tall2 = rr * (0.05 + 0.11 * saturate(q1)) * (0.6 + 0.9 * c2) * (1 - exp(-ageS * 14)); hop1 += 0.42 * exp(-ageS * 0.6) * body1 * saturate((rag - 0.34) * 4.5) * exp(-h / max(tall2, 0.1)) / max(tall2, 0.3) * (0.5 + deep) / max(push, 0.08); }
        }
        float s = _FilmE[k].w * g.y * push * (exp(-tau * 0.7) * saturate((Ra - l) / 4) * saturate((n - 0.36) * 3) * exp(-h / deep) * (0.5 + 2.6 * lip) + hop1) / (0.5 + deep);   /* two waves: the one through the soil makes the surface jump, a thin film that falls back at once; the one through the air follows and sweeps up the bulk. Close by the air wave is the faster one (user, 2026-12-24) */ float x = exp(-s * len); float3 light = base; if (_GlowCol.w > 0.5) { float f = length(lamp - p) / _Glow.w; light += _GlowCol.rgb / (1 + f * f * 22) * saturate(1.5 - f); }
        float3 col = light * lerp(_FilmE[k].rgb, dot(_FilmE[k].rgb, 0.3333), 0.35) * 1.5;   // dust in the air is paler than the soil it comes from
        if (t > mid) { back.rgb = back.rgb * x + col * (1 - x); back.a *= x; } else { front.rgb = front.rgb * x + col * (1 - x); front.a *= x; }
    }
}
// what burns lights the ground, plants and craft around it
float3 Glow(float3 p)
{
    float3 l = 0; [loop] for (int j = 0; j < (int)_Grid.x; j++) { float4 jc = _Jets[j * 4 + 3]; if (jc.w <= 0 || jc.r <= 0) continue; float3 v = p - _Jets[j * 4].xyz; float r2 = dot(v, v) / (jc.w * jc.w); if (r2 < 9) l += jc.rgb / (1 + r2 * 14) * exp(-sqrt(r2) * 1.6) * (1 - r2 / 9); } return min(l, 3);
}
// Dust under an engine where there is no air: a flat sheet of grains in free flight. What passes a place now left the ground when it blew r / speed seconds ago, so gusts run outward and the sheet clears from the middle once the engine stops
float4 _RayC, _RayH, _RayE, _RayU, _RayN, _RayCol, _RayS[8], _RayT[8], _RayP[32]; Texture2D<float2> _RayMap; SamplerState sampler_RayMap; Texture2D<float2> _RayRock; SamplerState sampler_RayRock; RWStructuredBuffer<uint> _RockN; StructuredBuffer<uint> _RockIn; RWTexture2D<float2> _OutRock; float4 _RockC, _RockAt; float _RayMix;   // the craft itself is no rock: where it is, how wide
// Rocks have no solid shape in the game except right beside the craft, so they are read from the depth of the picture: how far each point stands above the ground, seen from above on 256 x 256 squares
[numthreads(8, 8, 1)] void Feel(uint3 id : SV_DispatchThreadID)
{
    uint2 at = id.xy * 3 + uint2((uint)_RockAt.w % 3, (uint)_RockAt.w / 3); if (at.x >= (uint)_Full.x || at.y >= (uint)_Full.y) return; float z = Eye(_Depth[at]); if (z > _Ray0.w * 0.9) return; float2 uv = (at + 0.5) / _Full.xy;
    float3 q = _Cam.xyz + (_Ray0.xyz + _RayX.xyz * uv.x + _RayY.xyz * uv.y) * z - _RayC.xyz, p = float3(dot(q, _RayE.xyz), dot(q, _RayU.xyz), dot(q, _RayN.xyz)); float2 m = p.xz / _RayC.w * 0.5 + 0.5; if (any(m < 0.002) || any(m > 0.998) || length(p.xz - _RockAt.xy) < _RockAt.z) return;
    float h = p.y - _RayMap.SampleLevel(sampler_RayMap, (m * 32 + 0.5) / 33, 0).x; if (h < 0.3 || h > 7) return; uint2 c = m * 256; uint was; InterlockedMax(_RockN[c.y * 256 + c.x], (uint)(h * 1000), was);
}
[numthreads(32, 32, 1)] void Fade(uint3 id : SV_DispatchThreadID) { uint k = id.y * 256 + id.x; _RockN[k] = _RockC.x > 0.5 ? 0 : (uint)(_RockN[k] * 0.985); }
// from under each engine outward in 256 directions: what stands in the way casts a lee behind it that closes again further out. x = height of the lee here, y = height of what is right in front
[numthreads(64, 1, 1)] void Lee(uint3 id : SV_DispatchThreadID)
{
    int j = id.y; float a = (id.x + 0.5) / 256 * 6.28319, R = _RayC.w, dr = R / 64; float2 w = float2(cos(a), sin(a)); float lee = 0, back = 0; float top[66]; int i;
    for (i = 0; i < 66; i++) { float2 p = _RayS[j].xy + w * (i + 0.5) * dr; float2 m = p / R * 0.5 + 0.5; float t = 0; if (all(m > 0) && all(m < 1)) { int2 c = m * 256; for (int k = 0; k < 4; k++) { int2 e = min(c + int2(k & 1, k >> 1), 255); t = max(t, _RockIn[e.y * 256 + e.x] * 0.001); } } top[i] = i < 2 ? 0 : t; }
    for (i = 0; i < 64; i++) { lee = max(lee - dr * (0.10 + 0.02 * lee), top[max(i - 1, 0)]); _OutRock[uint2(id.x, j * 64 + i)] = float2(lee, max(max(top[i], top[i + 1]), top[i + 2] * 0.6)); }
}
// x = share that gets by here, y = how much higher it flies, z = how much is squeezed past the sides
float2 LeeAt(int j, float u, float v) { float k = floor(u), f = u - k; float2 a = _RayRock.SampleLevel(sampler_RayRock, float2((fmod(k + 256, 256) + 0.5) / 256, v), 0), b = _RayRock.SampleLevel(sampler_RayRock, float2((fmod(k + 257, 256) + 0.5) / 256, v), 0); return lerp(a, b, f); }
float3 Rock(int j, float turn, float r, float h)
{
    if (_RockC.y > 0.5) return float3(1, 0, 0);
    float u = turn * 256 - 0.5, v = (j * 64 + clamp(r / _RayC.w * 64, 0.5, 63.5)) / 512; float2 own = LeeAt(j, u, v); float side = max(LeeAt(j, u - 3, v).x, LeeAt(j, u + 3, v).x), hidden = saturate(own.x * 2.5) * saturate(1.2 - h / max(own.x * 1.1, 0.1)), pile = saturate(own.y * 1.2) * (1 - saturate(own.x * 2));
    return float3((1 - 0.93 * hidden) * (1 + 1.3 * pile), own.y * 0.55 + own.x * 0.35, saturate((side - own.x) * 1.5));
}
float Blown(int j, float ago) { float x = max(ago - _RayE.w, 0) / 0.1; int i = (int)x; if (i > 14) return _RayP[j * 4 + 3].w * saturate(16 - x); return lerp(_RayP[j * 4 + i / 4][i % 4], _RayP[j * 4 + (i + 1) / 4][(i + 1) % 4], x - i); }
float Star(int j, float2 q, float h, out float deep)
{
    float r = length(q), R = _RayC.w, wide = _RayS[j].z, v = _RayS[j].w; deep = 0.12 + 0.03 * r; float lean = 1 + dot(q / max(r, 0.01), _RayT[j].yw); v *= lerp(1, lean, 0.5); R *= clamp(lean, 0.5, 1.25);   /* a slanted jet sends more gas, faster, the way it points: (1 + cos) against (1 - cos) */ float2 a = q / max(r, 0.01); float ago = r / v, p = Blown(j, ago); if (p < 0.002) return 0;
    // One racing sheet. Its pattern is made of direction and the moment the grains left the ground, never of the place: so all of it flies outward and nothing stands still or repeats. Wide sectors that come and go, streaks in them, fine threads, and gusts that cross the sheet as arcs
    float3 rock = Rock(j, frac(atan2(q.y, q.x) / 6.28319 + 1), r, h); deep += min(rock.y, 0.35 + 0.02 * r);
    float seed = _RayT[j].x, te = _RayH.w - ago + h / v, all = pow(smoothstep(1, 0.05, r / R), 1.5), soft = saturate(_RayMix * 1.5 - 0.5), px = foot / (6.28319 * max(r, 0.5));
    #define NT(A, K, O) saturate((_NoiseTex.SampleLevel(sampler_NoiseTex, float3(a * (A) + seed + (O), te * (K) + (O)), 0) - 0.42) * 3 + 0.5)
    { float sway = saturate(r / (R * 0.35)); a += (float2(NT(0.5, 1.3, 0.21), NT(0.5, 1.3, 0.83)) - 0.5) * lerp(0.22, 0.5, soft) * sway; a += (float2(_NoiseTex.SampleLevel(sampler_NoiseTex, float3(q / 23, h * 0.06), 0), _NoiseTex.SampleLevel(sampler_NoiseTex, float3(q.yx / 23 + 0.4, h * 0.06), 0)) - 0.42) * min(h * 0.3, 0.6); }
    float wideN = NT(0.24, lerp(0.45, 0.9, soft), 0.1), midN = lerp(NT(0.85, lerp(1.1, 2.2, soft), 0.37), 0.5, saturate(px * 40 - 0.4)), fineN = lerp(NT(2.0, lerp(2.2, 4.5, soft), 0.71), 0.5, saturate(px * 110 - 0.4)), arc = NT(0.42, 2.3, 0.53), puff = saturate((_NoiseTex.SampleLevel(sampler_NoiseTex, float3(seed, 0.3, te * 1.1), 0) - 0.42) * 3 + 0.5);
    float dens = (0.10 + 1.0 * wideN) * (0.25 + 1.3 * midN * midN) * lerp(0.7 + 0.6 * fineN, 0.85 + 0.3 * fineN, soft) * lerp(0.35 + 1.2 * arc, 0.6 + 0.8 * arc, soft) * (0.65 + 0.7 * puff);
    return p * lean * rock.x * (1 + rock.z) * smoothstep(0.4, 1.3, r / wide) * dens * 1.7 * all * pow(wide * 3 / (r + wide * 3), 0.5) * exp(-h / deep) * smoothstep(4.5, 1.5, h / deep) / (0.25 + deep);
}
void Streaks(float3 d, float seen, float mid, float dither, inout float4 back, inout float4 front)
{
    float3 c = _Cam.xyz - _RayC.xyz, o = float3(dot(c, _RayE.xyz), dot(c, _RayU.xyz), dot(c, _RayN.xyz)), v = float3(dot(d, _RayE.xyz), dot(d, _RayU.xyz), dot(d, _RayN.xyz));
    float R = _RayC.w, a = max(dot(v.xz, v.xz), 1e-6), b = dot(o.xz, v.xz), D = b * b - a * (dot(o.xz, o.xz) - R * R); if (D <= 0) return; D = sqrt(D); float t0 = max((-b - D) / a, 0), t1 = min((-b + D) / a, seen), top = _RayH.y + 3 + 0.12 * R, vy = abs(v.y) < 1e-5 ? 1e-5 : v.y, ya = (_RayH.x - 1 - o.y) / vy, yb = (top - o.y) / vy;
    t0 = max(t0, min(ya, yb)); t1 = min(t1, max(ya, yb)); if (t1 <= t0) return; bool land = seen <= t1 + 0.01; float was = t1; int n = (int)_RayH.z;
    float up = dot(_RayU.xyz, _Sun.xyz), day = smoothstep(-0.02, 0.05, up), cs = dot(d, _Sun.xyz); float3 base = _SunCol.rgb * day * (0.34 + 0.8 * saturate(up) + 0.45 * pow(saturate(cs * 0.5 + 0.5), 6)); { float3 amb = _GndCol.rgb * 0.5 + _SkyCol.rgb * 0.3; base += lerp(amb, dot(amb, float3(0.3, 0.6, 0.1)), 0.75); }
    [loop] for (int i = 1; i <= 30; i++)
    {
        float u = (i - 0.5 + 0.45 * (dither - 0.5)) / 30, e = i / 30.0; if (land) { u = u * u * u; e = e * e * e; } float t = lerp(t1, t0, u), next = lerp(t1, t0, e), len = was - next; was = next; float3 p = o + v * t; if (dot(p.xz, p.xz) > R * R) continue;
        float2 g = _RayMap.SampleLevel(sampler_RayMap, ((p.xz / R * 0.5 + 0.5) * 32 + 0.5) / 33, 0); float h = max(p.y - g.x, 0); if (h > 1 + 0.2 * R) continue; foot = t * length(_RayY.xyz) / _Full.y;
        int j1 = -1, j2 = -1; float d1 = 1e9, d2 = 1e9; [loop] for (int j = 0; j < n; j++) { float q = length(p.xz - _RayS[j].xy); if (q < d1) { d2 = d1; j2 = j1; d1 = q; j1 = j; } else if (q < d2) { d2 = q; j2 = j; } } if (j1 < 0) continue;
        float crash = 0, boil = 1; if (j2 >= 0) { float gap = length(_RayS[j1].xy - _RayS[j2].xy), side = (d2 - d1) / max(gap * 0.22, 0.3); crash = exp(-side * side * 1.2) * saturate(d1 / gap * 1.5) * saturate(4 - d1 / gap) * _RayMix * _RayMix * saturate(_RayT[j2].z * 20); if (crash > 0.02) { float3 b1 = float3(p.x, h * 0.7 - _RayH.w * 7, p.z) / 17, b2 = float3(p.x, h * 0.8 - _RayH.w * 10, p.z) / 6.5; float n1 = _NoiseTex.SampleLevel(sampler_NoiseTex, b1, 0) - 0.45, n2 = _NoiseTex.SampleLevel(sampler_NoiseTex, b2.zxy + 0.3, 0) - 0.45; p.xz += float2(n1, n2) * crash * gap * 1.3; h /= 1 + crash * clamp(0.8 + 6 * n1, 0, 1.6); boil = lerp(1, clamp(1 + 5 * n1 + 4 * n2, 0.05, 3), crash); } }   // two sheets that meet boil up between the engines
        float deep, s = boil * Star(j1, p.xz - _RayS[j1].xy, h, deep); if (j2 >= 0 && _RayT[j2].z + _RayT[j1].z > 0) { float gap = length(_RayS[j1].xy - _RayS[j2].xy), side = (d2 - d1) / max(gap * 0.22, 0.3), w = saturate(0.5 + 0.5 * side), dp2; if (w < 1) s = lerp(Star(j2, p.xz - _RayS[j2].xy, h, dp2), s, w); s *= 1 + 0.7 * exp(-side * side * 2.5) * saturate(d1 / gap) * saturate(4 - d1 / gap); }   // where two sheets meet neither gets past the other: they rise in a ridge that shoots out between the engines
        s *= _RayCol.w * g.y * 16; if (s < 1e-4) continue; float x = exp(-s * len); float3 sd = float3(dot(_RayE.xyz, _Sun.xyz), up, dot(_RayN.xyz, _Sun.xyz)); float over = s * deep / max(up, 0.12), dd, reach = 0.4 + 0.5 * deep, sTo = _RayCol.w * g.y * 16 * boil * Star(j1, p.xz + sd.xz * reach - _RayS[j1].xy, h + max(sd.y, 0) * reach, dd); float shade = 0.65 + 0.35 * exp(-1.1 * over - 0.9 * sTo * reach); shade *= 1 + 0.35 * clamp((s - sTo) / (s + sTo + 1e-4), -0.6, 0.6);   /* light that has bounced from grain to grain keeps the shaded parts from going black */ float grain = _NoiseTex.SampleLevel(sampler_NoiseTex, float3(p.xz / 31, _RayH.w * 0.06), 0) - 0.45; float3 tone = 1 + grain * float3(0.42, 0.36, 0.28); float3 at = _RayC.xyz + _RayE.xyz * p.x + _RayU.xyz * p.y + _RayN.xyz * p.z, col = _RayCol.rgb * tone * (base * shade * _RayN.w + Glow(at) * 1.2);
        if (t > mid) { back.rgb = back.rgb * x + col * (1 - x); back.a *= x; } else { front.rgb = front.rgb * x + col * (1 - x); front.a *= x; }
    }
}
float4 _SoilAt[16]; Texture2D<float4> _Skin;
// the colour of the ground itself, without its lighting, where the picture shows it: points of the terrain near the engine or the crash, left out where something stands in front
[numthreads(1, 1, 1)] void Soil()
{
    float4 sum = 0; float3 n = cross(_RayX.xyz, _RayY.xyz); for (int i = 0; i < 16; i++)
    {
        if (_SoilAt[i].w <= 0) continue; float3 v = _SoilAt[i].xyz - _Cam.xyz; float z = dot(v, n) / dot(_Ray0.xyz, n); if (z <= 0.1) continue; float3 o = v / z - _Ray0.xyz; float2 uv = float2(dot(o, _RayX.xyz) / dot(_RayX.xyz, _RayX.xyz), dot(o, _RayY.xyz) / dot(_RayY.xyz, _RayY.xyz)); if (any(uv < 0.002) || any(uv > 0.998)) continue;
        uint2 px = uv * _Full.xy; if (abs(Eye(_Depth[px]) - z) > 0.5 + 0.02 * z) continue; float3 c = 0; for (int k = 0; k < 9; k++) c += _Skin[px + uint2(k % 3, k / 3)].rgb / 9; sum += float4(c, 1);
    }
    _Stats[0] = sum.x; _Stats[1] = sum.y; _Stats[2] = sum.z; _Stats[3] = sum.w;
}
// Volumetric clouds leave single pixels at a dark horizon that are no numbers. Smoke laid over one is no number either: black squares in the plume (Earth by night, 2026-12-28). Such a pixel gets the mean of its sound neighbours. Bits are compared because the compiler drops isnan
bool Broken(float4 c) { return any((asuint(c.rgb) & 0x7F800000u) == 0x7F800000u); }
float4 Sound(int2 q)
{
    float4 c = _Pic[q]; [branch] if (!Broken(c)) return c; float4 sum = 0; float n = 0;
    [loop] for (int r = 1; r <= 6 && n < 1; r++) for (int k = 0; k < 8; k++) { int2 o = int2(k == 0 || k == 3 || k == 5 ? -1 : k == 1 || k == 6 ? 0 : 1, k < 3 ? -1 : k < 5 ? 0 : 1) * r; float4 v = _Pic[clamp(q + o, 0, (int2)_Full.xy - 1)]; if (!Broken(v)) { sum += v; n++; } }
    return n > 0 ? sum / n : float4(0, 0, 0, 1);
}
[numthreads(8, 8, 1)] void Lay(uint3 id : SV_DispatchThreadID)   // onto the full picture, following edges in depth
{
    if (any(id.xy >= (uint2)_Full.xy)) return; float2 uv = (id.xy + 0.5) / _Full.xy, bend = 0; int2 src = id.xy;
    if (_Grid.w > 0.5)   // shock waves: a thin shell of squeezed air bends everything behind it, smoke included
    {
        float3 ray = _Ray0.xyz + _RayX.xyz * uv.x + _RayY.xyz * uv.y; float len = length(ray); float3 d = ray / len; float seen = Eye(_Depth[id.xy]) * len;
        for (int j = 0; j < (int)_Grid.w; j++) { float3 v = _Shock0[j].xyz - _Cam.xyz; float R = _Shock0[j].w, along = dot(v, d); float3 miss = d * along - v; float c = length(miss), th = _Shock1[j].y, x = (R - c) / th; if (along < 0 || x < -1 || x > 4 || seen < along - R * 0.5) continue; float a = x < 0 ? (1 + x) * (1 + x) : (1 - 0.55 * x) * exp(-x * 1.3);   // squeezed at the front, thinned right behind it: a fine line that passes, the air inside is at rest again
            float3 n = miss / max(c, 1e-3); bend += float2(dot(n, _RayX.xyz) / dot(_RayX.xyz, _RayX.xyz), dot(n, _RayY.xyz) / dot(_RayY.xyz, _RayY.xyz)) * a * _Shock1[j].x; }
        bend = clamp(bend, -0.01, 0.01) * saturate(min(min(uv.x, 1 - uv.x), min(uv.y, 1 - uv.y)) / 0.06); uv = clamp(uv - bend, 0.001, 0.999); src = uv * _Full.xy;
    }
    if (_Wk.y > 0.001)   // hot air shimmers around the craft and just behind it
    {
        float3 ray = _Ray0.xyz + _RayX.xyz * uv.x + _RayY.xyz * uv.y; float3 d = normalize(ray); float2 sh = 0; float seen2 = Eye(_Depth[src]) * length(ray); for (int j = 0; j < (int)_Wk.x; j++) { float Rm = _WkA[j].w; float3 a = _WkA[j].xyz - _Cam.xyz, u = _WkB[j].xyz * Rm * 7; float ud = dot(u, d), uu = dot(u, u), den = uu - ud * ud, s = den > uu * 1e-4 ? saturate((ud * dot(a, d) - dot(u, a)) / den) : 0.5; float3 p = a + u * s; float al = dot(p, d), n = length(p - d * al) / Rm; float beh = dot(d * al + _Cam.xyz - _WkA[j].xyz, _WkB[j].xyz) / Rm; if (al < 1 || n > 2.4 || beh < 0 || seen2 < al) continue;   /* only behind it: the air ahead has not been heated yet */ float3 m = (d * al) / (Rm * 1.1) - _WkB[j].xyz * _WkD[j].z * 10; float2 w = float2(_NoiseTex.SampleLevel(sampler_NoiseTex, m * 0.23, 0), _NoiseTex.SampleLevel(sampler_NoiseTex, m.yzx * 0.23 + 0.4, 0)) - 0.42; sh += w * smoothstep(2.4, 0.9, n) * smoothstep(0, 1.2, beh) * (1 - s * 0.7) * min(Rm / al, 0.06) * 0.45 * saturate(_WkD[j].x); }
        if (any(sh != 0))   // only things about as far away change places: or pieces of the craft stood beside it in the hot gas, and sky in the craft
        {
            sh *= _Wk.y; float own = Eye(_Depth[src]); bool ok = false; float2 to = uv;
            [loop] for (int h = 0; h < 4 && !ok; h++) { to = clamp(uv + sh, 0.001, 0.999); float other = Eye(_Depth[(uint2)(to * _Full.xy)]); ok = abs(other - own) < 0.06 * min(other, own) + 0.3; sh *= 0.5; }
            if (ok) { uv = to; src = uv * _Full.xy; }
        }
    }
    float2 s = uv * _Img.xy - 0.5; int2 f = floor(s); float2 w = s - f; float z = Eye(_Depth[src]), z0 = z; { float3 ray = _Ray0.xyz + _RayX.xyz * uv.x + _RayY.xyz * uv.y; float len = length(ray), fr; z0 = min(z, SeaAt(ray / len, fr) / len); } float4 sum = 0, even = 0, soft = 0, flat0 = 0; float ws = 1e-5, es = 1e-6, far = 0, wf = 1e-6, zn = z;
    float4 bx = float4((1 - w.x) * (1 - w.x) * (1 - w.x), 4 - 6 * w.x * w.x + 3 * w.x * w.x * w.x, 0, w.x * w.x * w.x) / 6, by = float4((1 - w.y) * (1 - w.y) * (1 - w.y), 4 - 6 * w.y * w.y + 3 * w.y * w.y * w.y, 0, w.y * w.y * w.y) / 6; bx.z = 1 - bx.x - bx.y - bx.w; by.z = 1 - by.x - by.y - by.w;
    for (int k = 0; k < 16; k++) { int2 o = int2(k & 3, k >> 2) - 1, c = clamp(f + o, 0, (int2)_Img.xy - 1); float zz = Eye(_Depth[min((uint2)((c + 0.5) / _Img.xy * _Full.xy), (uint2)_Full.xy - 1)]); float g0 = (1 / (0.03 + abs(z - zz) / z * (zz > z && z > 40 ? saturate((zz - z) / 14) : 1))), g = bx[k & 3] * by[k >> 2] * g0;   // thin things far away that stand just in front of the smoke are half in it; they stood out like cut-outs
        float4 sm = _Small[c]; sum += sm * g; ws += g; even += sm * g0; es += g0; soft += sm * bx[k & 3] * by[k >> 2]; flat0 += sm / 16; zn = min(zn, zz); float gf = g * (1 - sm.a); far += _Far[c] * gf; wf += gf; }
    sum /= ws; even /= es; far = wf > 2e-6 ? far / wf : 1e9;
    { float4 q = abs(even - sum); q.rgb /= max(max(sum.r, max(sum.g, sum.b)), 0.15); float ease = lerp(5, 1, saturate(far / 40)); sum = lerp(even, sum, smoothstep(0.025 * ease, 0.09 * ease, max(max(q.r, q.g), max(q.b, q.a)))); }   // the shifted starts of the rays repeat every 4 x 4: their plain mean has none of that pattern left. Only where the smoke is smooth or right at the camera, edges and folds stay sharp
    // Smoke that lies in front of both sides of an edge does not care about the edge: then all 16 neighbours count. With only those of its own side the pattern of the rays did not cancel there. Where the two sides really differ (smoke behind or around the thing) the edge stays
    { float len1 = length(_Ray0.xyz + _RayX.xyz * uv.x + _RayY.xyz * uv.y), before = smoothstep(1, 0.85, far / max(zn * len1, 1e-3)); [branch] if (before > 0) { float4 q = abs(flat0 - soft); q.rgb /= max(max(soft.r, max(soft.g, soft.b)), 0.15); float ease = lerp(5, 1, saturate(far / 40)); soft = lerp(flat0, soft, smoothstep(0.025 * ease, 0.09 * ease, max(max(q.r, q.g), max(q.b, q.a)))); q = abs(soft - sum); q.rgb /= max(max(sum.r, max(sum.g, sum.b)), 0.15); sum = lerp(sum, soft, before * (1 - smoothstep(0.12, 0.35, max(max(q.r, q.g), max(q.b, q.a))))); } }
    float4 p = Sound(src);
    if (_Air.x > 0 && sum.a < 0.999 && far < 1e8)   // the same bright air that hides far hills lies in front of far smoke; its colour is that of the sky behind
    {
        float3 r = _Ray0.xyz + _RayX.xyz * uv.x + _RayY.xyz * uv.y; float len = length(r), back = z0 * len; float3 o = _Cam.xyz - _Planet.xyz; float up = max(length(o + r / len * far * 0.5) - _Planet.w, 0); float veil0 = (1 - exp(-far * _Air.x * exp(-up / max(_Air.y, 1)) / 28000)) * smoothstep(2, 6, back / max(far, 1)) * (1 - _FogIn[0].y); sum.rgb = lerp(sum.rgb, min(p.rgb, 1) * (1 - sum.a), veil0);
    }
    if ((_Air.z > 0 || _Grid.x > 0) && z0 < _Ray0.w * 0.98)   // the smoke's shadow on what stands behind it
    {
        float3 at = _Cam.xyz + (_Ray0.xyz + _RayX.xyz * uv.x + _RayY.xyz * uv.y) * z0; float od = 0, open = 1; if (_Grid.y > 0.5) od += Above(_Light, at, _N.xyz * _N.w, _N.w) * _T.z; if (_B2.w > 0) od += Above(_Light2, at - _B2.xyz, _N.xyz * _B2.w, _B2.w) * _B2t.x;
        if (_MapB.w > 0.5) { float3 v = at - _MapC.xyz; float2 m = float2(dot(v, _MapA.xyz), dot(v, _MapB.xyz)) / _MapC.w; float3 flat2 = v - _Sun.xyz * dot(v, _Sun.xyz); float n2 = _NoiseTex.SampleLevel(sampler_NoiseTex, flat2 / 170 + _Noise.w * 0.002, 0) * 0.6 + _NoiseTex.SampleLevel(sampler_NoiseTex, flat2.zxy / 53, 0) * 0.4; open = lerp(1, SunThrough(m * 0.5 + 0.5, dot(v, _Sun.xyz), saturate(0.25 + 1.75 * n2)), saturate((1 - max(abs(m.x), abs(m.y))) * 8)); }
        float3 lit = _NodeL[(uint)_Grid.z].rgb; float dusty = lerp(1, exp(-_FogIn[0].x * length(at - _Cam.xyz)), _FogIn[0].y);   /* what the dust in front leaves of light and shadow on the ground */ float3 fl = Glow(at) * dusty; { float top = max(p.r, max(p.g, p.b)); p.rgb += p.rgb / (top + lerp(0.03, 0.45, lit.g)) * lerp(0.6, 0.3, lit.g) * fl / (1 + 0.6 * max(fl.r, max(fl.g, fl.b))); }   /* by day the sun outshines the flames: black paint stays black and a white hull does not burn out */ float dark = dusty * (1 - exp(-od * od / (od + 1.6) * 0.35) * open) / (1 + 9 * fl.r) * _Air.z * lit.g * (1 - smoothstep(0.95, 1.6, max(p.r, max(p.g, p.b)))); p.rgb *= lerp(1, _Dim.rgb, dark);
    }
    float4 veil = float4(0, 0, 0, 1);
    if (_FilmN.x > 0) { float3 ray = _Ray0.xyz + _RayX.xyz * uv.x + _RayY.xyz * uv.y; float len = length(ray); float4 back = veil; float gi = frac(52.9829189 * frac(dot(float2(id.xy), float2(0.06711056, 0.00583715)))); for (int k3 = 0; k3 < (int)_FilmN.x; k3++) Film(k3, ray / len, z0 * len, far, gi, back, veil); p.rgb = p.rgb * back.a + back.rgb; }
    if (_RayH.z > 0) { float3 ray = _Ray0.xyz + _RayX.xyz * uv.x + _RayY.xyz * uv.y; float len = length(ray); float4 back = float4(0, 0, 0, 1); float gi = frac(52.9829189 * frac(dot(float2(id.xy), float2(0.06711056, 0.00583715)))); Streaks(ray / len, z0 * len, far, gi, back, veil); p.rgb = p.rgb * back.a + back.rgb; }
    _OutPic[id.xy] = float4((p.rgb * sum.a + sum.rgb) * veil.a + veil.rgb, p.a);
}

