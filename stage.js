'use strict';
/* The 3D stage: the buds and their case, or a pair of headphones (buds.bin, common.bin and phones.bin, built by model/build.py), lit like a product shoot.
   Plain WebGL2, no library. Everything is in millimetres; every movement is a critically damped spring. */

const TAU = Math.PI * 2, RAD = Math.PI / 180;
const clamp = (x, a = 0, b = 1) => Math.min(b, Math.max(a, x));
const ease = x => { x = clamp(x); return x * x * x * (x * (x * 6 - 15) + 10); };

// ---- small matrix and quaternion kit (column-major) ----
const mul = (a, b) => { const o = new Float32Array(16); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) { let s = 0; for (let k = 0; k < 4; k++) s += a[k * 4 + r] * b[c * 4 + k]; o[c * 4 + r] = s; } return o; };
const move = (x, y, z) => new Float32Array([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, x, y, z, 1]);
const scale = (x, y = x, z = x) => new Float32Array([x, 0, 0, 0, 0, y, 0, 0, 0, 0, z, 0, 0, 0, 0, 1]);
const turnX = a => { const c = Math.cos(a), s = Math.sin(a); return new Float32Array([1, 0, 0, 0, 0, c, s, 0, 0, -s, c, 0, 0, 0, 0, 1]); };
const qmul = (a, b) => [a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1], a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0], a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3], a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2]];
const about = (x, y, z, deg) => { const s = Math.sin(deg * RAD / 2); return [x * s, y * s, z * s, Math.cos(deg * RAD / 2)]; };
const euler = ([x, y, z]) => qmul(qmul(about(0, 1, 0, y), about(1, 0, 0, x)), about(0, 0, 1, z));
const qnorm = q => { const l = Math.hypot(...q) || 1; return q.map(v => v / l); };
const qmix = (a, b, t) => { const s = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3] < 0 ? -1 : 1; return qnorm(a.map((v, i) => v + (b[i] * s - v) * t)); };
const qmat = ([x, y, z, w], p) => new Float32Array([1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w), 0, 2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w), 0, 2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y), 0, p[0], p[1], p[2], 1]);
const matq = m => { // rotation part of a matrix without scale
  const w = Math.sqrt(Math.max(0, 1 + m[0] + m[5] + m[10])) / 2;
  if (w > 1e-3) return qnorm([(m[6] - m[9]) / (4 * w), (m[8] - m[2]) / (4 * w), (m[1] - m[4]) / (4 * w), w]);
  const x = Math.sqrt(Math.max(0, 1 + m[0] - m[5] - m[10])) / 2, y = Math.sqrt(Math.max(0, 1 - m[0] + m[5] - m[10])) / 2, z = Math.sqrt(Math.max(0, 1 - m[0] - m[5] + m[10])) / 2;
  return qnorm([x, y * Math.sign(m[1] + m[4] || 1), z * Math.sign(m[2] + m[8] || 1), 0]);
};
const at = (m, p) => [0, 1, 2].map(r => m[r] * p[0] + m[4 + r] * p[1] + m[8 + r] * p[2] + m[12 + r]);
const lens = (fov, aspect, n, f) => { const t = 1 / Math.tan(fov * RAD / 2); return new Float32Array([t / aspect, 0, 0, 0, 0, t, 0, 0, 0, 0, (f + n) / (n - f), -1, 0, 0, 2 * f * n / (n - f), 0]); };

/** A critically damped spring over a number or a list: fast to answer, never overshoots. */
class Spring {
  constructor(v, speed = 7) { this.many = Array.isArray(v); this.x = [v].flat(); this.to = [...this.x]; this.v = this.x.map(() => 0); this.speed = speed; }
  get value() { return this.many ? this.x : this.x[0]; }
  set(v) { this.to = [v].flat(); return this; }
  jump(v) { this.x = [v].flat(); this.to = [...this.x]; this.v = this.x.map(() => 0); }
  step(dt) {
    const w = this.speed, e = Math.exp(-w * dt);
    let busy = false;
    for (let i = 0; i < this.x.length; i++) {
      const d = this.x[i] - this.to[i], k = this.v[i] + w * d;
      this.x[i] = this.to[i] + (d + k * dt) * e;
      this.v[i] = (this.v[i] - w * k * dt) * e;
      busy ||= Math.abs(d) > 1e-3 || Math.abs(this.v[i]) > 1e-3;
    }
    return busy;
  }
}

// ---- shaders ----
const LIGHT = `
// The studio: a big soft light overhead, a tall key on the left, a slim rim light on the right,
// and dark flags that draw the edges of a pale object on a pale set.
float panel(vec3 d, vec3 c, vec3 u, vec2 s, float soft) {
  float k = dot(d, c); if (k <= 0.02) return 0.;
  vec2 q = abs(vec2(dot(d, u), dot(d, cross(c, u)))) / k;
  vec2 e = smoothstep(s + soft, s - soft * .8, q);
  return e.x * e.y;
}
vec3 studio(vec3 d, float rough) {
  float s = .06 + rough * 1.15;
  float g = smoothstep(-1.1, .9, d.y);
  vec3 c = mix(vec3(.50, .515, .53), vec3(.86, .87, .88), g);
  c *= 1. - .62 * panel(d, normalize(vec3(-1., -.05, -.12)), vec3(0, 0, 1), vec2(.55, 1.6), s) - .55 * panel(d, normalize(vec3(1., -.1, -.05)), vec3(0, 0, 1), vec2(.5, 1.5), s);
  c += 1.18 * panel(d, normalize(vec3(-.12, 1., .30)), vec3(1, 0, 0), vec2(1.15, .62), s) * vec3(1., .995, .985);
  c += 1.05 * panel(d, normalize(vec3(-.92, .42, .62)), normalize(vec3(.62, 0, .92)), vec2(.36, .95), s) * vec3(1., .985, .96);
  c += 1.25 * panel(d, normalize(vec3(.95, .30, -.42)), normalize(vec3(.42, 0, .95)), vec2(.20, 1.1), s) * vec3(.95, .98, 1.);
  c += .22 * panel(d, vec3(0, 0, 1), vec3(1, 0, 0), vec2(.9, .7), s);
  return c;
}`;

const VERT = `#version 300 es
layout(location=0) in vec3 p; layout(location=1) in float ao; layout(location=2) in vec3 n;
uniform mat4 M, VP; uniform float K; out vec3 o, w, on, wn; out float a;
void main() { o = p * K; on = n; vec4 q = M * vec4(o, 1.); w = q.xyz; wn = mat3(M) * n; a = ao; gl_Position = VP * q; }`;

const FRAG = `#version 300 es
precision highp float;
in vec3 o, w, on, wn; in float a; out vec4 c;
uniform int kind; uniform vec3 eye, skin, led, glow, tipDir; uniform vec4 ball0, ball1; uniform mat4 toCase;
uniform float form[7]; uniform bool own; uniform float pearl, sheen, pit, grille, touch, slide, tap, fade, juice, flow, time, sink; uniform vec4 level; uniform vec3 tint; uniform vec2 wave; uniform float lit; uniform sampler2D logo; uniform vec3 paper; uniform float wall; uniform vec4 crop; uniform float cropR;
${LIGHT}
float pill(vec2 q, float l, float r) { q.y -= clamp(q.y, -l, l); return length(q) - r; }
vec2 turn(vec2 q, float t) { float C = cos(t), D = sin(t); return vec2(C * q.x + D * q.y, C * q.y - D * q.x); }
float cover(float d) { float e = fwidth(d) * .75; return smoothstep(e, -e, d); }
float inside(vec3 p) {  // how far a point is inside the case outline at the seam (see build.py)
  float A = form[0], N = form[2], S = pow(form[6] / form[1], N), hw = A * pow(max(1. - S, 0.), 1. / N);
  vec2 e = vec2(p.x - .02, p.x + .02);
  vec2 rr = pow(pow(abs(e) / A, vec2(N)) + S, vec2(1. / N));
  vec2 z = form[3] + form[4] * (1. - pow(min(rr, 1.), vec2(form[5])));
  float m = (z.y - z.x) / .04;
  return max(abs(p.x) - hw, (abs(p.z) - (z.x + z.y) * .5) / sqrt(1. + m * m));
}
float shaded(vec4 b, vec3 n) { vec3 d = b.xyz - w; float l = length(d); return 1. - .8 * max(0., dot(n, d / l)) * min(1., b.w * b.w / (l * l)); }
void main() {
  if (kind == 2 && inside(o) > -1.72) discard;
  if (kind == 3 && inside(o) > -1.0) discard;
  vec3 N = normalize(on), al = skin, add = vec3(0); float rough = .42, f0 = .045, metal = 0., ao = a, coat = pearl, alpha = 1., tap_ = 1.;
  if (kind == 0) {
    float d, m;
    rough = .34;
    if (!own) {              // the common design: one long microphone at the top of the stem, one polished ring near its foot
      if (on.z > .2) { vec2 q = o.xy - vec2(-8.3, 4.2); d = pill(q, 1.35, .40); m = cover(d); N = normalize(N - vec3(normalize(q + 1e-4) * smoothstep(.28, .0, d) * (1. - m) * .5, 0.)); al = mix(al, vec3(.010), m); coat *= 1. - m; f0 = mix(f0, .012, m); ao = mix(ao, .5, m); }
      d = abs(o.y + 18.9) - .36; m = cover(d) * step(o.x, -4.); al = mix(al * (1. - .55 * smoothstep(.16, .02, d) * step(o.x, -4.)), vec3(.90, .885, .86), m); metal = m; rough = mix(rough, .17, m); N = normalize(N + vec3(0., (o.y + 18.9) * 1.1 * m, 0.));
    }
    // the hair-line where the two halves of the shell meet
    d = abs(o.x + 3.3 - o.y * .10 + o.y * o.y * .012); float seamK = smoothstep(.10, .03, d) * smoothstep(-2., 1., o.x + 6.4) * step(-9.6, o.y) * float(own);
    al *= 1. - mix(.45, .15, smoothstep(.0, .3, skin.g)) * seamK;
    if (own && on.z > .2) {
      // the two microphone slots on the side
      vec2 q = turn(o.xy - vec2(.7, -.2), -.44); d = pill(q, 1.15, .52); m = cover(d);
      float lipK = smoothstep(.34, .0, d) * (1. - m); N = normalize(N - vec3(turn(normalize(q + 1e-4), .44) * lipK * .55, 0.));
      vec2 g = turn(q, .78) * 9.; float weave = .5 + .5 * sin(g.x) * sin(g.y);
      al = mix(al, vec3(.012) + .05 * weave * smoothstep(-.1, -.5, d), m); ao = mix(ao, .75 - .5 * smoothstep(-.35, .0, d), m); coat *= 1. - m; f0 = mix(f0, .02, m);
      q = o.xy - vec2(-8.35, -1.6); d = pill(q, .78, .33); m = cover(d);
      lipK = smoothstep(.26, .0, d) * (1. - m); N = normalize(N - vec3(normalize(q + 1e-4) * lipK * .5, 0.));
      al = mix(al, vec3(.006), m); coat *= 1. - m; f0 = mix(f0, .01, m); ao = mix(ao, .4, m);
    }
    if (on.x < -.15) {
      // the touch groove: a shallow pill pressed into the outer face of the stem
      vec2 q = vec2(o.z, o.y + .6); d = pill(q, 4.7, 1.28);
      vec2 dir = normalize(vec2(q.x, q.y - clamp(q.y, -4.7, 4.7)) + 1e-5);
      float wall = smoothstep(.42, .0, abs(d + .1));
      N = normalize(N + vec3(0., dir.y, dir.x) * wall * .62);
      ao *= 1. - .16 * smoothstep(.1, -.5, d); rough = mix(rough, .26, cover(d));
      // it lights up to act out a gesture
      float in_ = smoothstep(.15, -.35, d), run = exp(-pow((q.y - slide * 5.2) / 1.5, 2.));
      float ring = exp(-dot(q, q) / (.7 + tap * tap * 26.)) * pow(1. - tap, 1.3) * step(.001, tap);
      add += glow * (in_ * (touch * .9 + ring * 2.2) + in_ * run * step(-1.5, slide) * 1.8 + smoothstep(2.6, .0, max(d, 0.)) * touch * .16);
    }
    if (own && on.x > .25 && o.y < -17.) {
      // charging contacts and the voice microphone at the foot of the stem
      vec2 q = vec2(abs(o.z) - 1.72, o.y + 21.3); d = length(q) - .74; m = cover(d);
      vec2 b = vec2(q.x * sign(o.z), q.y) / .74; float h = sqrt(max(0., 1. - dot(b, b) * .9));
      N = normalize(mix(N, vec3(h, b.y, b.x), m)); al = mix(al, vec3(.86, .85, .82), m); metal = m; rough = mix(rough, .16, m); ao = mix(ao, .35 + .65 * h, m);
      d = pill(vec2(o.z, o.y + 22.5), .55, .24); m = cover(d); al = mix(al, vec3(.03), m); coat *= 1. - m;
    }
  } else if (kind == 1) {
    rough = .62; f0 = .035; coat = 0.;
    vec3 ex = normalize(cross(vec3(0, 1, 0), tipDir)), ey = cross(tipDir, ex);
    float h = dot(o, tipDir);
    if (h < grille + .06 && dot(N, tipDir) > .8) {
      vec2 q = vec2(dot(o, ex), dot(o, ey)); float row = floor(q.y / .82 + .5), odd = mod(row, 2.);
      vec2 g = vec2(q.x + odd * .62, q.y - row * .82); g.x -= 1.24 * floor(g.x / 1.24 + .5);
      float m = cover(pill(g.yx, .26, .24)) * step(length(q), 2.25);
      al = mix(al * .8, vec3(.012), m); rough = .4; ao = max(ao, .62);
    }
  } else if (kind == 4) {
    rough = .46; coat = pearl * .35;
    if (!own) {              // the pebble wears its shine as a thin band where it opens, instead of a name
      float d = abs(o.y - form[6] + .62) - .34, m = cover(d); al = mix(al * (1. - .5 * smoothstep(.16, .02, d)), vec3(.90, .885, .86), m); metal = m; rough = mix(rough, .17, m); N = normalize(N + vec3(0., (o.y - form[6] + .62) * 1.1 * m, 0.));
    }
    if (on.z > .3) {
      vec2 q = vec2(o.x / 23.4 + .5, .5 - (o.y + .2) / 5.85); vec2 e = fwidth(q);
      if (own && q.x > 0. && q.x < 1. && q.y > 0. && q.y < 1.) {
        float m = texture(logo, q).r, up = texture(logo, q + vec2(0., .035)).r, side = texture(logo, q + vec2(.008, 0.)).r;
        N = normalize(N + vec3(side - m, m - up, 0.) * .35); metal = m; rough = mix(rough, .16, m);
        vec3 R0 = reflect(normalize(w - eye), normalize(wn)); al = mix(al, mix(vec3(.13, .135, .14), vec3(.98), smoothstep(-.10, .26, -R0.x + R0.y * .5 - (q.x - .42) * .55)), m);
      }
      float d = length(o.xy - vec2(0., -16.)); float m = cover(d - .52);
      coat *= 1. - m;
      al = mix(al, vec3(.02), m); add += led * (m * 2.4 + exp(-d * d * .8) * .42);
    }
    if (on.y < -.7) {
      float d = pill(vec2(o.z, o.x), 3.05, 1.45), m = cover(d); al = mix(al, vec3(.02), m); ao = mix(ao, .6, m); coat *= 1. - m;
      m = cover(abs(pill(vec2(o.z, o.x), 2.3, .36)) - .12) * m; al = mix(al, vec3(.35), m * 0.);
      m = smoothstep(.11, .03, abs(pill(vec2(o.z, o.x - 11.), 2.9, 1.7))); al *= 1. - .4 * m;
    }
  } else if (kind == 5) { rough = .46; coat = pearl * .35; }
  else if (kind == 6) {
    // the ear surfaces out of the wall as if out of milk; the wall itself only shows as a shadow
    float h = o.z - sink, flat_ = smoothstep(1.7, .1, o.z) * smoothstep(.45, .92, on.z) * smoothstep(.95, 1.1, length((o.xy - vec2(.5, 1.)) / vec2(10.5, 14.5)));
    vec2 e = (o.xy - vec2(2.5, 2.)) / vec2(27., 39.);
    al = mix(al, vec3(.10, .115, .13), flat_ * flat_ * flat_ * flat_); alpha = smoothstep(-.8, -.1, h) * mix(1., smoothstep(1., .70, length(e)), smoothstep(3., .8, o.z)) * mix(1., clamp((1. - a) * .95, 0., 1.), flat_);
    if (crop.z > 0.) { vec2 e = abs(gl_FragCoord.xy - crop.xy) - crop.zw + cropR; alpha *= smoothstep(.7, -.7, length(max(e, 0.)) + min(max(e.x, e.y), 0.) - cropR); }
    if (alpha < .004) discard;
    rough = .8; f0 = .03; coat = 0.; al *= 1. + .25 * exp(-max(h, 0.) * 1.3) * step(.5, sink);
    float far = length(w - ball0.xyz) - wave.x; add += tint * wave.y * exp(-far * far * .055) * (1. - flat_);   // the sound that spreads when a bud seals
  }
  else if (kind == 10) {
    // headphones: a polished ring let into each cup, and a polished slider between cup and headband
    vec2 e = o.xy - vec2(-18.6, -10.2); vec3 q = vec3(.9925 * e.x - .1219 * e.y, .1219 * e.x + .9925 * e.y, o.z); float r = length(q.yz / vec2(11.6, 9.4)), out_ = step(on.x, -.25);
    rough = .36;
    float d = abs(r - .70) * 10.4 - .30, m = cover(d) * out_; al *= 1. - .5 * smoothstep(.22, .02, d) * out_;
    float d2 = abs(o.y - 5.6) - 2.3, m2 = cover(d2) * step(1.05, r); al *= 1. - .45 * smoothstep(.3, .0, abs(d2)) * step(1.05, r);
    N = normalize(N + vec3(0., q.yz / max(length(q.yz), .1)) * (r - .70) * 9. * m);
    rough = mix(rough, .25, cover((r - .70) * 10.4) * out_);
    if (on.z > .25) { d = pill(vec2(q.y + 6.6, q.x + .3), .75, .27); float s = cover(d); al = mix(al, vec3(.01), s); coat *= 1. - s; }
    al *= mix(1., .55, smoothstep(.16, .04, abs(q.x - 2.35)) * step(r, 1.06) * step(.8, r));      // the seam where the cushion sits
    m = max(m, m2); al = mix(al, vec3(.90, .885, .86), m); metal = m; rough = mix(rough, .17 + .10 * m2, m);
    coat *= 1. - .6 * m; alpha = 1.; tap_ = smoothstep(1.14, 1.05, r);
  } else if (kind == 11) { rough = .85; f0 = .03; coat = 0.; al *= .50 + .03 * sin(o.y * 9.) * sin(o.z * 9. + o.x * 9.); }
  else if (kind >= 7) {
    // the laptop and the phone: the shell of the case again, with dark glass let into it
    rough = .42; coat = pearl * .6;
    if (on.z > .9 && kind == 7) {
      vec2 k = o.xy - vec2(0., 3.7), cell = vec2(2.72, 2.35), g = (fract(k / cell + .5) - .5) * cell;
      float m = cover(length(max(abs(g) - vec2(.82, .66), 0.)) - .26) * step(abs(k.x), cell.x * 6.5) * step(abs(k.y), cell.y * 2.5);
      al = mix(al, al * .30 + .004, m); coat *= 1. - .8 * m;
      al *= 1. - .30 * smoothstep(.16, .05, abs(length(max(abs(o.xy - vec2(0., -8.1)) - vec2(5.9, 2.7), 0.)) - .5));
    } else if (on.z > .9) {
      vec2 h = kind == 8 ? vec2(19.2, 12.2) : vec2(7.05, 14.45); float R = kind == 8 ? .8 : 1.9, m = cover(length(max(abs(o.xy) - h + R, 0.)) - R), env = pow(max(1. - o.x * o.x / (h.x * h.x), 0.), 1.5), ln = 0.;
      for (int i = 0; i < 5; i++) { float j = float(i) - 2., y = o.y + (sin(o.x * .46 + time * 2.9 + j * .5) * 2.1 + sin(o.x * .21 - time * 1.8 + j * .8) * 1.5) * env * (1. - .10 * j * j) + j * .22; ln += exp(-y * y * 9.) * (1. - .22 * abs(j)); }
      al = mix(al, vec3(.007, .009, .011), m); rough = mix(rough, .16, m); f0 = mix(f0, .022, m); coat *= 1. - m;
      if (kind == 9) al = mix(al, vec3(.05), cover(length(o.xy - vec2(0., 12.7)) - .42));
      add += m * lit * glow * (ln * env * .95 + .07 + .10 * exp(-o.y * o.y * .02) * env);
    }
  }
  else if (kind == 3) { float in_ = smoothstep(9.95, 11.2, o.y); rough = mix(.5, .30, in_); f0 = mix(.04, .055, in_); coat = 0.; }
  else { rough = .5; coat = 0.; }

  vec3 n = normalize(wn);
  if (any(greaterThan(abs(N - normalize(on)), vec3(1e-4)))) {  // carry the shader's own relief into world space
    vec3 dN = N - normalize(on); mat3 J = mat3(dFdx(o), dFdy(o), normalize(on)); mat3 W = mat3(dFdx(w), dFdy(w), normalize(wn));
    if (abs(determinant(J)) > 1e-12) n = normalize(n + W * (inverse(J) * dN));
  }
  vec3 v = normalize(eye - w), r = reflect(-v, n);
  float nv = clamp(dot(n, v), 0., 1.);
  if (kind <= 1 && pit > 0.) { float y = (toCase * vec4(w, 1.)).y; ao *= mix(1., mix(.16, 1., smoothstep(2.5, 11.5, y)), pit); }
  if (kind >= 2) ao *= shaded(ball0, n) * shaded(ball1, n);
  if (juice > .002) {
    // the charge: liquid light inside the shell, level with the horizon however the bud is held
    float s = dot(w, level.xyz) - level.w + .10 * sin(w.x * .55 + time * 1.9) + .05 * sin(w.x * 1.15 - time * 1.4 + w.z * .6);
    float e = fwidth(s) * .8 + .03, under = smoothstep(e, -e, s), deep = max(-s, 0.), core = mix(.16, 1., smoothstep(.05, .98, nv));
    float rise = flow * pow(.5 + .5 * sin(w.y * .42 - time * 2.6), 5.);
    vec3 pale = sqrt(tint), body = pow(tint, vec3(mix(.62, 1.45, smoothstep(0., 24., deep) * (1. - .6 * rise))));       // pale at the surface, deep at the foot
    under *= tap_ * juice * (1. - metal) * coat / (kind == 0 || kind == 10 ? pearl : pearl * .35);                                 // slots, pins and lettering are in the shell, not in the liquid
    // look on through the shell: where the line of sight crosses the surface inside, its top shows as a pale ellipse
    float chord = kind == 4 ? 14. : kind == 10 ? 6. : mix(15., 5., smoothstep(-6., -10., o.y)), s2 = s - dot(v, level.xyz) * chord * nv, top = smoothstep(e, -e, min(s, s2)) - smoothstep(e, -e, max(s, s2));
    float focus = pow(max(dot(n, normalize(vec3(.62, -.46, .64))), 0.), 5.);                         // light gathers on the far side, as it does in a glass
    coat *= 1. - .8 * under; al = mix(al, body * .30 + al * .10, under);
    add += under * (body * (.05 + .50 * core + .45 * rise) + pale * (focus * .34 + .16 * core * exp(-deep * .16))) + juice * (mix(pale, vec3(1.), .4) * (exp(-s * s / .02) * .5 * core + top * .34) + tint * exp(-max(s, 0.) * .42) * (1. - smoothstep(e, -e, s)) * .17);
  }
  float fr = pow(1. - nv, 5.);
  f0 *= sheen;
  vec3 F = mix(vec3(f0), al, metal) + (max(vec3(1. - rough), vec3(f0)) - f0) * fr * .8 * mix(.55, 1., sheen);
  vec3 dif = studio(n, 1.) * al * (1. - metal) * mix(ao, 1., .04) * mix(.66, 1.12, smoothstep(.0, .62, nv));  // darker towards the contour, as on a lit set
  float so = clamp(ao * 1.35 - .12, 0., 1.);
  vec3 spec = studio(r, rough) * F * so;
  spec += studio(r, .30) * coat * so * mix(vec3(1.), al, .35) * (.55 + .45 * nv);
  vec3 col = dif + spec + add;
  col = col * (1. + col * .10) / (1. + col * .42);        // a gentle shoulder, so whites never clip
  if (kind != 6) { float h = w.z - wall; alpha = smoothstep(-.5, .3, h); if (alpha < .01) discard; col *= mix(.62, 1., smoothstep(-1., 5., h)); }   // surfacing out of the card
  c = kind == 6 ? vec4(pow(col, vec3(1. / 2.2)), alpha * fade) : vec4(pow(mix(paper, col, fade), vec3(1. / 2.2)), alpha);
}`;

const BACK_V = `#version 300 es
out vec2 q; void main() { q = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2) * 2. - 1.; gl_Position = vec4(q, 1., 1.); }`;

const BACK = `#version 300 es
precision highp float;
in vec2 q; out vec4 c;
uniform vec3 eye, paper, ink; uniform mat4 IVP; uniform vec2 px; uniform float t, floorY, noise, hush, focus, lines; uniform vec2 calm;
uniform vec4 drop[5]; uniform vec4 dropSize[5]; uniform vec4 flow; uniform float stream, beat; uniform vec4 ripple[2];
float wob(vec2 p, float t) {   // the din of a room: several slow waves riding on each other
  return sin(p.x * 3.1 + t * .9 + p.y * 2.3) * .42 + sin(p.x * 7.3 - t * 1.4 + p.y * 5.1) * .27 + sin(p.x * 15.7 + t * 2.3 - p.y * 9.) * .16 + sin(p.x * 31. - t * 3.1 + p.y * 17.) * .10;
}
void main() {
  float asp = px.x / px.y; vec2 p = vec2(q.x * asp, q.y);
  vec4 h = IVP * vec4(q, 1., 1.); vec3 d = normalize(h.xyz / h.w - eye);
  float glowK = exp(-dot(p - calm, p - calm) * .55);
  vec3 col = paper * mix(.90, 1.035, glowK) * mix(1., .955, smoothstep(.1, -1.2, q.y));
  float push = 0.;
  for (int i = 0; i < 2; i++) { vec2 g = p - ripple[i].xy; float r = length(g), k = r - ripple[i].z; push += ripple[i].w * exp(-k * k * 70.) * sin(k * 24.) * g.y / (r + .05); col *= 1. + ripple[i].w * .05 * exp(-k * k * 90.); }
  // fine lines of noise cross the whole set; around the buds they fall flat
  if (lines > .003) {
    float r = length((p - calm) * vec2(.86, 1.12)), quiet = mix(1., smoothstep(hush * .55, hush * 1.25 + .02, r), smoothstep(0., .15, hush));
    float amp = noise * mix(.03, 1., quiet), N = 25.;
    float y = p.y + wob(p, t) * .084 * amp + push * .07;
    float f = abs(fract(y * N * .5) - .5) / (N * .5), e = fwidth(y) * .62;
    float L = smoothstep(e * 1.9, e * .5, f) * lines * mix(.12, .46, quiet * noise) * smoothstep(1.9, .5, abs(p.x) / asp * 1.25);
    vec2 head = (q - vec2(-.78, .66)) / vec2(.42, .26), foot = (q - vec2(0., -.60)) / vec2(.62, .13);   // keep the words readable
    L *= (1. - .92 * exp(-pow(dot(head, head), 2.))) * (1. - .85 * exp(-pow(dot(foot, foot), 2.)));
    col = mix(col, ink, L * smoothstep(1.02, .55, abs(q.y)));
  }
  if (stream > .003) {         // sound on its way from a device into the buds
    vec2 v = flow.zw - flow.xy, r = p - flow.xy; float len = length(v); v /= len; float u = dot(r, v) / len, n = dot(r, vec2(-v.y, v.x));
    float wide = mix(.13, .27, smoothstep(0., .5, u)) * mix(1., .26, smoothstep(.5, 1.05, u));       // as wide as the screen it leaves, then gathered in by the buds
    float w = n / wide + beat * .36 * (sin(u * 10. - t * 4.4 + n * 4.) + .45 * sin(u * 21. - t * 6.8 - n * 6.)) * smoothstep(.02, .35, u) * smoothstep(1.12, .72, u);
    float f = abs(fract(w * 5.5) - .5) / 5.5, e = fwidth(w) * .62, L = smoothstep(e * 1.9, e * .5, f) * smoothstep(1., .80, abs(w)) * smoothstep(.06, .30, u) * smoothstep(1.16, .94, u);
    col = mix(col, ink, L * stream * (.34 + .40 * beat * (.5 + .5 * sin(u * 7. - t * 3.6))));
  }
  if (d.y < -.001) {           // soft shadows where the set turns into a floor
    vec3 g = eye + d * ((floorY - eye.y) / d.y); float s = 1.;
    for (int i = 0; i < 5; i++) {
      vec2 u = g.xz - drop[i].xz; float C = cos(dropSize[i].z), D = sin(dropSize[i].z); u = vec2(C * u.x - D * u.y, D * u.x + C * u.y);
      float up = max(drop[i].y - floorY, 0.), b = 1. + up * .028; vec2 e = u / (dropSize[i].xy * b);
      s *= 1. - drop[i].w * exp(-dot(e, e) * 1.4) / (b * b);
    }
    col *= mix(1., s, smoothstep(0., -.05, d.y));
  }
  float grain = fract(sin(dot(gl_FragCoord.xy, vec2(12.9898, 78.233))) * 43758.5453) - .5;
  c = vec4(pow(col, vec3(1. / 2.2)) + grain / 255. * 1.4, 1.);
}`;

const FINISH = {
  gray: { bud: [.475, .48, .488], tip: [.50, .505, .512], shell: [.645, .648, .655], inner: [.62, .623, .63], pearl: .17, sheen: 1 },
  light: { bud: [.53, .531, .528], tip: [.56, .56, .557], shell: [.605, .606, .604], inner: [.58, .58, .578], pearl: .19, sheen: 1 },          // the common design
  dark: { bud: [.026, .030, .037], tip: [.016, .018, .021], shell: [.022, .026, .032], inner: [.014, .016, .019], pearl: .030, sheen: .5 },
  black: { bud: [.0125, .013, .0142], tip: [.0105, .011, .0115], shell: [.0105, .0112, .0116], inner: [.0095, .010, .0103], pearl: .021, sheen: .34 },
};

/** set, for the pop-up: { frag, springs, feed(gl, uniforms, scene) } draws its own see-through backdrop instead of the studio. */
function Stage(canvas, buffer, set) {
  const gl = canvas.getContext('webgl2', { antialias: true, alpha: !!set });
  if (!gl) throw new Error('no WebGL2');
  const program = (v, f) => {
    const p = gl.createProgram();
    for (const [type, src] of [[gl.VERTEX_SHADER, v], [gl.FRAGMENT_SHADER, f]]) {
      const s = gl.createShader(type); gl.shaderSource(s, src); gl.compileShader(s);
      if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(s));
      gl.attachShader(p, s);
    }
    gl.linkProgram(p);
    if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p));
    const u = {};
    for (let i = gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS); i--;) { const n = gl.getActiveUniform(p, i).name; u[n.replace('[0]', '')] = gl.getUniformLocation(p, n); }
    return { p, u };
  };
  const solid = program(VERT, FRAG), back = program(BACK_V, set ? set.frag : BACK);

  // ---- meshes ----
  const read = buffer => {
  const size = new DataView(buffer).getUint32(0, true), info = JSON.parse(new TextDecoder().decode(new Uint8Array(buffer, 4, size))), mesh = {};
  for (const [name, m] of Object.entries(info.parts)) {
    const vao = gl.createVertexArray(), start = 4 + size + m.at;
    gl.bindVertexArray(vao);
    gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Uint8Array(buffer, start, m.points * 12), gl.STATIC_DRAW);
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint8Array(buffer, start + m.points * 12, m.indices * 2), gl.STATIC_DRAW);
    gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.SHORT, false, 12, 0);
    gl.enableVertexAttribArray(1); gl.vertexAttribPointer(1, 1, gl.UNSIGNED_SHORT, true, 12, 6);
    gl.enableVertexAttribArray(2); gl.vertexAttribPointer(2, 3, gl.BYTE, true, 12, 8);
    mesh[name] = { vao, n: m.indices, k: m.scale };
  }
  gl.bindVertexArray(null);
  return { info, mesh };
  };
  const { info, mesh } = read(buffer), kits = { own: { info, mesh: { ...mesh } } };
  let form = info, kit = 'own';                         // form: whose case it is. kit: own, common or phones
  // a slab with round corners and soft edges, lying in the xy plane: laptops and phones are made of them
  const slab = (w, h, d, r, e) => {
    const P = [], T = [], N = 44, Q = 5, rows = [[0, d / 2, 0, 1]];
    for (const s of [1, -1]) for (let q = 0; q <= Q; q++) { const a = (s > 0 ? q : Q - q) / Q * TAU / 4; rows.push([1, s * (d / 2 - e + e * Math.cos(a)), Math.sin(a), s * Math.cos(a)]); }
    rows.push([0, -d / 2, 0, -1]);
    for (const [k, z, out, nz] of rows) for (let i = 0; i < N; i++) {
      const c = Math.floor(i / N * 4), a = (c + (i - c * N / 4) / (N / 4 - 1)) * TAU / 4, x = Math.cos(a), y = Math.sin(a), R = r - e + e * out;
      P.push(k * ((c === 0 || c === 3 ? 1 : -1) * (w / 2 - r) + x * R), k * ((c < 2 ? 1 : -1) * (h / 2 - r) + y * R), z, x * out, y * out, nz);
    }
    for (let j = 0; j + 1 < rows.length; j++) for (let i = 0; i < N; i++) { const a = j * N + i, b = j * N + (i + 1) % N; T.push(a, a + N, b, b, a + N, b + N); }
    const vao = gl.createVertexArray(); gl.bindVertexArray(vao);
    gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(P), gl.STATIC_DRAW);
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint16Array(T), gl.STATIC_DRAW);
    gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 24, 0);
    gl.enableVertexAttribArray(2); gl.vertexAttribPointer(2, 3, gl.FLOAT, false, 24, 12);
    return { vao, n: T.length, k: 1 };
  };
  gl.vertexAttrib1f(1, 1);                              // nothing shades a slab
  if (!set) Object.assign(mesh, { deck: slab(40, 27, 1.5, 1.9, .55), screen: slab(40, 26, 1.0, 1.6, .4), phone: slab(15.2, 30, 1.9, 2.7, .7) });
  gl.bindVertexArray(null);
  const none = gl.createVertexArray();
  gl.blendFuncSeparate(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA, gl.ONE, gl.ONE_MINUS_SRC_ALPHA);

  // the wordmark on the case, drawn once and used as a mask
  const mark = document.createElement('canvas'); mark.width = 1024; mark.height = 256;
  const g = mark.getContext('2d'); g.fillStyle = '#fff'; g.textAlign = 'center'; g.textBaseline = 'middle';
  g.font = '700 214px "Segoe UI Variable Display", "Segoe UI", sans-serif'; g.letterSpacing = '6px';
  g.save(); g.translate(512, 130); g.scale(Math.min(1, 1000 / g.measureText('ONEPLUS').width), 1); g.fillText('ONEPLUS', 0, 0); g.restore();
  gl.bindTexture(gl.TEXTURE_2D, gl.createTexture());
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, mark); gl.generateMipmap(gl.TEXTURE_2D);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);

  // ---- what is where ----
  // how a left bud sits in a left ear, and the way it comes in; the right side is the mirror image
  const FIT = [0.1084, 0.6267, -0.0331, 0.7709], IN = [.9, -2.6, 11.2], NEAR = [9, -5, 36], STEM = [[-8.7, 8, 0], [-8.7, -23.6, 0]];
  const CUP = [-18.6, -10.2, 0], RIM = [[-17.2, 1.3, 0], [-20, -21.7, 0]];             // the left cup of the headphones, its top and its foot
  const pose = (p, r, speed) => ({ p: new Spring(p, speed), r: new Spring(euler(r), speed) });
  const S = {
    buds: [pose([-17, 4, 0], [0, 0, 0], 5.2), pose([17, 4, 0], [0, 0, 0], 4.7)],
    out: [new Spring(0, 3.6), new Spring(0, 3.3)],       // 0 in the case, 1 free
    seen: [new Spring(1, 6), new Spring(1, 6)],
    case: pose([0, -4, 0], [0, 0, 0], 4.4), size: new Spring(1, 5), zoom: new Spring(1, 6), lid: new Spring(0, 4.6), caseSeen: new Spring(1, 6),
    eye: new Spring([0, 6, 200], 4.4), look: new Spring([0, 0, 0], 4.4),
    noise: new Spring(0, 2.6), hush: new Spring(0, 2.9), lines: new Spring(0, 3.5), calm: new Spring([0, 0], 4),
    skin: new Spring([...FINISH.gray.bud, ...FINISH.gray.tip, ...FINISH.gray.shell, ...FINISH.gray.inner, FINISH.gray.pearl, FINISH.gray.sheen], 5),
    paper: new Spring([.86, .865, .872], 3), ink: new Spring([.20, .26, .32], 3), glow: new Spring([.35, .75, 1.], 6), led: new Spring([0, 0, 0], 6),
    ears: [pose([-22, 0, -10], [0, 0, 0], 5), pose([22, 0, -10], [0, 0, 0], 5)], up: [new Spring(0, 4.2), new Spring(0, 4.2)], fit: [new Spring(0, 5), new Spring(0, 5)],
    level: [0, 1, 2].map(() => new Spring(0, 2.1)), juice: [0, 1, 2].map(() => new Spring(0, 3.2)), tint: [0, 1, 2].map(() => new Spring([.05, .5, .66], 4)), flow: [0, 1, 2].map(() => new Spring(0, 3)),
    tools: [pose([-46, -2, -8], [12, 26, 0], 4.4), pose([46, 0, -4], [6, -26, 0], 4.4)], toolSeen: [new Spring(0, 5), new Spring(0, 5)], lit: [new Spring(0, 4), new Spring(0, 4)],   // a laptop on the left, a phone on the right
    twin: pose([120, 6, 0], [0, 0, 0], 4), twinSeen: new Spring(0, 4),                                             // a second pair, for someone else
    from: new Spring(0, 2.9), stream: new Spring(0, 4), beat: new Spring(0, 3),                                    // where the sound comes from (0 laptop, 1 phone), and how much there is
    turn: new Spring([0, 0], 5), tilt: new Spring([0, 0], 3.5), touch: new Spring(0, 9),
  };
  let floorY = -34, float = 1, time = 0, last = 0, act = null, hold = false, anchors = {}, running = false, awake = true, busy = true, still = 0, after = () => { };
  let worn = 'gray'; const this_ = () => form === info ? worn : { gray: 'light', black: 'dark' }[worn];
  const slosh = [0, 1, 2].map(() => ({ x: 0, v: 0, at: null })), ripples = [9, 9];   // a ripple is just its age in seconds

  const springs = [...S.buds, ...S.ears, ...S.tools, S.case, S.twin].flatMap(o => [o.p, o.r]).concat(Object.values(S).flat().filter(s => s instanceof Spring), set?.springs ?? []);

  function layout() {
    const w = canvas.clientWidth, h = canvas.clientHeight, d = Math.min(devicePixelRatio || 1, 2);
    if (canvas.width !== Math.round(w * d) || canvas.height !== Math.round(h * d)) { canvas.width = Math.round(w * d); canvas.height = Math.round(h * d); }
    return w / Math.max(h, 1);
  }

  function draw() {
    const aspect = layout();
    const [ex, ey, ez] = S.eye.value, look = S.look.value, tilt = S.tilt.value;
    const eye = [ex + tilt[0] * 9, ey - tilt[1] * 6, ez];
    // camera
    const f = qnorm3([eye[0] - look[0], eye[1] - look[1], eye[2] - look[2]]), r = qnorm3([f[2], 0, -f[0]]), u = cross(f, r);
    const view = new Float32Array([r[0], u[0], f[0], 0, r[1], u[1], f[1], 0, r[2], u[2], f[2], 0, -dot(r, eye), -dot(u, eye), -dot(f, eye), 1]);
    const proj = lens(24, aspect, 20, 900), VP = mul(proj, view);

    // the case, its lid, then each bud somewhere between its seat and its free pose
    const spin = qmul(about(1, 0, 0, S.turn.value[1]), about(0, 1, 0, S.turn.value[0]));
    const bob = (k, a) => float * a * Math.sin(time * .9 + k);
    const cp = S.case.p.value, C = mul(qmat(qmul(spin, qnorm(S.case.r.value)), [cp[0], cp[1] + bob(4, .35), cp[2]]), scale(S.size.value));
    const { seat, hinge, seam, outline: [wide, high, square] } = form;
    const L = mul(mul(mul(C, move(...hinge)), turnX(-S.lid.value * 104 * RAD)), move(-hinge[0], -hinge[1], -hinge[2]));
    const over = kit === 'phones', caseQ = qnorm(S.case.r.value), B = [0, 1].map(i => {   // two halves of one pair of headphones move as one
      const j = over ? 0 : i, side = i ? -1 : 1, out = S.out[i].value, up = ease(out / .5), go = ease((out - .32) / .68);
      const from = at(C, [seat[0] * side, seat[1] + up * 25, seat[2]]), b = S.buds[i], p = b.p.value;
      const loose = 1 - S.fit[i].value, own = qmix([0, 0, 0, 1], spin, loose);          // in the ear it holds still
      const to = [p[0], p[1] + bob(j * 1.9, .9) * loose, p[2]], wave = about(0, 0, 1, bob(j * 2.3 + 1, 1.1) * loose);
      const q = qmix(qmul(spin, caseQ), qmul(qmul(own, wave), qnorm(b.r.value)), go);
      const arc = Math.sin(go * Math.PI) * 5, k = S.size.value + (S.zoom.value - S.size.value) * go;
      const c = from.map((v, j) => v + (to[j] - v) * go + (j === 1 ? arc : 0)), m = mul(mul(qmat(q, c), scale(k)), scale(side, 1, 1));
      return { m, c: over ? at(m, CUP) : c, pit: 1 - ease(out / .4), k };
    });

    const twin = S.twinSeen.value, mid = B[0].c.map((v, j) => (v + B[1].c[j]) / 2), wp = S.twin.p.value, W = mul(qmat(qnorm(S.twin.r.value), [wp[0], wp[1] + bob(3.1, .5), wp[2]]), move(-mid[0], -mid[1], -mid[2]));
    const T = S.tools.map((t, i) => { const p = t.p.value, up = S.toolSeen[i].value; return mul(qmat(qmul(spin, qnorm(t.r.value)), [p[0], p[1] + bob(6 + i * 2, .5), p[2] - (1 - up) * 26]), scale(.88 + .12 * up)); });

    // the surface of the charge: a level plane in the world, tipped a little by whatever sloshes
    const project = p => { const h = VP[3] * p[0] + VP[7] * p[1] + VP[11] * p[2] + VP[15]; return [(VP[0] * p[0] + VP[4] * p[1] + VP[8] * p[2] + VP[12]) / h, (VP[1] * p[0] + VP[5] * p[1] + VP[9] * p[2] + VP[13]) / h]; };
    const onScreen = p => { const [x, y] = project(p); return [(1 + x) / 2 * canvas.clientWidth, (1 - y) / 2 * canvas.clientHeight]; };
    const full = S.level.map(l => clamp(l.value)), charge = B.map((b, i) => {
      const [top, foot] = (over ? RIM : STEM).map(p => at(b.m, p)), y = [...(over ? [] : [b.c[1] - 8.8 * b.k, b.c[1] + 8.8 * b.k]), foot[1], top[1]], lo = Math.min(...y), Y = lo + (Math.max(...y) - lo) * full[i] * .86;   // even a full bud keeps a cap of clear shell
      const u = clamp((Y - foot[1]) / ((top[1] - foot[1]) || 1)), s = i ? 1 : -1, mark = b.pit > .5 ? [b.c[0] + s * 11 * b.k, Math.max(Y, b.c[1] + 2), b.c[2]] : foot.map((v, j) => v + (top[j] - v) * u + (j ? 0 : s * (over ? 2.4 : 2.9) * b.k));
      return { c: b.c, Y, mark };
    });
    {                                                          // a low case keeps its charge under the light, so the red shows on bare shell
      const lo = at(C, [0, -high, 0]), hi = at(C, [0, seam, 0]), k = S.size.value, l = full[2] ** 1.35 * .9, Y = lo[1] + (hi[1] - lo[1]) * l, h = Math.abs(l * (high + seam) - high) / high;
      charge.push({ c: cp, Y, mark: [cp[0] + wide * k * (1 - Math.min(h, 1) ** square) ** (1 / square), Y, cp[2]] });
    }
    charge.forEach((c, i) => { slosh[i].now = c.c[0]; const x = slosh[i].x, l = Math.hypot(x, 1); if (i > 1 || B[i].pit < .5) c.mark = [c.mark[0], c.mark[1] - x * (c.mark[0] - c.c[0]), c.mark[2]]; c.plane = [x / l, 1 / l, 0, (x * c.c[0] + c.Y) / l]; });

    gl.viewport(0, 0, canvas.width, canvas.height);
    gl.disable(gl.DEPTH_TEST); gl.depthMask(false); gl.disable(gl.CULL_FACE);
    const paper = S.paper.value;
    gl.useProgram(back.p); let U = back.u;
    gl.uniform3fv(U.eye, eye); gl.uniform3fv(U.paper, paper); gl.uniform3fv(U.ink, S.ink.value); gl.uniformMatrix4fv(U.IVP, false, inverse(VP));
    gl.uniform2f(U.px, canvas.width, canvas.height); gl.uniform1f(U.t, time); gl.uniform1f(U.floorY, floorY);
    gl.uniform1f(U.noise, S.noise.value); gl.uniform1f(U.hush, S.hush.value); gl.uniform1f(U.lines, S.lines.value); gl.uniform2fv(U.calm, S.calm.value);
    const yaw = Math.atan2(C[8], C[10]), seen = S.caseSeen.value;
    gl.uniform4fv(U.drop, [...B.flatMap((b, i) => [b.c[0], b.c[1] - 14, b.c[2], .34 * S.seen[i].value * (1 - b.pit)]), cp[0], cp[1] - 25 * S.size.value, cp[2], .62 * seen * clamp((cp[1] - floorY) / 14), ...T.flatMap((m, i) => i && twin > .004 ? [wp[0], wp[1] - 14, wp[2], .42 * twin] : [m[12], m[13] - (i ? 15 : 9), m[14], .5 * S.toolSeen[i].value])]);
    gl.uniform4fv(U.dropSize, [11, 9, 0, 0, 11, 9, 0, 0, 27 * S.size.value, 11 * S.size.value, yaw, 0, 25, 18, -.45, 0, ...(twin > .004 ? [18, 9, 0, 0] : [10, 6, .45, 0])]);
    if (S.stream.value > .003) {                             // the stream swings over the top of the buds when the sound moves
      const to = project(B[0].c.map((v, j) => (v + B[1].c[j]) / 2)), arm = T.map((m, i) => { const [x, y] = project(at(m, [0, i ? 1 : 5, 0])); return [(x - to[0]) * aspect, y - to[1]]; }), f = S.from.value;
      const [a, b] = arm.map(([x, y]) => (Math.atan2(y, x) + TAU + 1.5) % TAU - 1.5), [ra, rb] = arm.map(v => Math.hypot(...v)), way = a + (b - a) * f, R = (ra + (rb - ra) * f) * (1 - .45 * Math.sin(Math.PI * clamp(f)));
      gl.uniform4f(U.flow, to[0] * aspect + Math.cos(way) * R, to[1] + Math.sin(way) * R, to[0] * aspect, to[1]);
    }
    gl.uniform1f(U.stream, S.stream.value); gl.uniform1f(U.beat, S.beat.value);
    gl.uniform4fv(U.ripple, B.flatMap((b, i) => { const [x, y] = project(b.c), t = ripples[i]; return [x * aspect, y, t * .95, 1.5 * Math.exp(-t * 1.9) * clamp(t * 12)]; }));
    if (set) { gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT); set.feed(gl, U, { onScreen, buds: B, case: at(C, [0, -8, 0]), ripples, time }); }
    gl.bindVertexArray(none); gl.drawArrays(gl.TRIANGLES, 0, 3);

    gl.enable(gl.DEPTH_TEST); gl.depthMask(true); gl.clear(gl.DEPTH_BUFFER_BIT); gl.enable(gl.CULL_FACE);
    gl.useProgram(solid.p); U = solid.u;
    const k = S.skin.value;
    gl.uniformMatrix4fv(U.VP, false, VP); gl.uniform3fv(U.eye, eye); gl.uniform3fv(U.paper, paper); gl.uniform3fv(U.tipDir, info.tip); gl.uniform1f(U.grille, info.grille); gl.uniform1fv(U.form, [...form.outline, form.seam]); gl.uniform1i(U.own, form === info ? 1 : 0);
    gl.uniform1f(U.pearl, k[12]); gl.uniform1f(U.sheen, k[13]); gl.uniform3fv(U.led, S.led.value); gl.uniform3fv(U.glow, S.glow.value); gl.uniformMatrix4fv(U.toCase, false, inverse(C));
    const part = (name, kind, M, color, fade, mirror = false) => {
      if (fade < .004) return;
      const m = mesh[name];
      gl.frontFace(mirror ? gl.CW : gl.CCW);
      gl.uniform1i(U.kind, kind); gl.uniformMatrix4fv(U.M, false, M); gl.uniform1f(U.K, m.k); gl.uniform3fv(U.skin, color); gl.uniform1f(U.fade, fade);
      gl.bindVertexArray(m.vao); gl.drawElements(gl.TRIANGLES, m.n, gl.UNSIGNED_SHORT, 0);
    };
    gl.uniform1f(U.time, time); gl.uniform1f(U.wall, set ? 0 : -1e4);
    if (set) { const [x, y, w, h, r] = set.crop(), d = canvas.width / canvas.clientWidth; gl.uniform4f(U.crop, x * d, canvas.height - y * d, w * d, h * d); gl.uniform1f(U.cropR, r * d); }
    const pour = (i, k) => { gl.uniform1f(U.juice, S.juice[i].value * k); gl.uniform1f(U.flow, S.flow[i].value); gl.uniform3fv(U.tint, S.tint[i].value); gl.uniform4fv(U.level, charge[i].plane); };
    gl.enable(gl.BLEND); gl.uniform1f(U.pit, 0); gl.uniform4f(U.ball1, 0, 0, 0, 0);
    S.ears.forEach((e, i) => {
      const z = S.zoom.value, up = S.up[i].value, sink = (1 - up) * 27, t = ripples[i]; if (up < .01) return;
      pour(i, 0); gl.uniform1f(U.sink, sink); gl.uniform2f(U.wave, 4 + t * 46, .5 * Math.exp(-t * 1.8) * clamp(t * 10)); gl.uniform4f(U.ball0, ...B[i].c, 8 * z * S.fit[i].value);
      part('ear', 6, mul(mul(qmat(qnorm(e.r.value), e.p.value), mul(scale(z), move(0, 0, -sink))), scale(i ? -1 : 1, 1, 1)), [.60, .60, .605], clamp(up * 3), i === 1);
    });
    if (!set) gl.disable(gl.BLEND);
    [U.ball0, U.ball1].forEach((b, i) => gl.uniform4f(b, ...B[i].c, 8.6 * S.size.value * Math.max(B[i].pit, .0) * S.seen[i].value));
    B.forEach((b, i) => {
      const mine = act && act.side === i;
      gl.uniform1f(U.pit, b.pit); gl.uniform1f(U.touch, mine ? S.touch.value : 0); gl.uniform1f(U.slide, mine ? act.slide : -2); gl.uniform1f(U.tap, mine ? act.tap : 0);
      pour(i, 1); part('bud', over ? 10 : 0, b.m, k.slice(0, 3), S.seen[i].value, i === 1); pour(i, 0); part('tip', over ? 11 : 1, b.m, k.slice(3, 6), S.seen[i].value, i === 1);
    });
    gl.uniform1f(U.pit, 0);
    if (twin > .004) {                                       // theirs is the other colour, so nobody mixes them up
      const f = FINISH[{ gray: 'black', black: 'gray', light: 'dark', dark: 'light' }[this_()]]; gl.uniform1f(U.pearl, f.pearl); gl.uniform1f(U.sheen, f.sheen); gl.uniform1f(U.touch, 0); pour(0, 0);
      B.forEach((b, i) => { const m = mul(W, b.m); part('bud', over ? 10 : 0, m, f.bud, twin, i === 1); part('tip', over ? 11 : 1, m, f.tip, twin, i === 1); });
      gl.uniform1f(U.pearl, k[12]); gl.uniform1f(U.sheen, k[13]);
    }
    pour(2, 1); part('base', 4, C, k.slice(6, 9), seen); pour(2, 0); part('tray', 2, C, k.slice(9, 12), seen);
    part('lid', 5, L, k.slice(6, 9), seen); if (S.lid.value > .01) part('roof', 3, L, k.slice(9, 12), seen);
    T.forEach((m, i) => {
      gl.uniform1f(U.lit, S.lit[i].value); gl.uniform1f(U.juice, 0); const seen = S.toolSeen[i].value, skin = k.slice(6, 9);
      if (i) return part('phone', 9, m, skin, seen);
      part('deck', 7, mul(m, mul(move(0, -8, 6), turnX(-90 * RAD))), skin, seen); part('screen', 8, mul(m, mul(move(0, -7.1, -7.4), mul(turnX(-16 * RAD), move(0, 13, 0)))), skin, seen);
    });
    gl.bindVertexArray(null);

    // where things ended up on screen, for labels
    anchors = { pair: onScreen([mid[0], floorY, mid[2]]), twin: onScreen([wp[0], floorY, wp[2]]), heart: onScreen(mid), span: onScreen([mid[0] + 1, mid[1], mid[2]])[0] - onScreen(mid)[0], twinHeart: onScreen(wp), deck: onScreen(at(T[0], [0, 3, 0])), left: onScreen(B[0].c), right: onScreen(B[1].c), case: onScreen([C[12], C[13], C[14]]), marks: charge.map(c => onScreen(c.mark)), full, tools: T.map(m => onScreen([m[12], floorY, m[14]])), tip: B.map(b => onScreen(at(b.m, info.tip.map(v => v * 16.4)))), rim: onScreen(at(B[0].m, [-22, CUP[1], -10])) };
  }

  /** Acts out a gesture in light on the stem: taps, a hold, or a slide. */
  function perform(dt) {
    if (!act || !awake) return;
    act.t += dt; act.tap = 0; act.slide = -2;
    const t = act.t % 2.6;
    if (act.kind === 'hold') S.touch.set(t < 1.5 ? 1 : 0);
    else if (act.kind === 'slide') { S.touch.set(.12); act.slide = t < 2.2 ? -Math.cos(t / 1.1 * Math.PI) : -1; }
    else { const i = Math.floor(t / .34); S.touch.set(.10); if (i < act.kind) act.tap = clamp((t - i * .34) / .52) || .002; }
  }

  const wake = () => { if (!running) { running = true; last = performance.now(); requestAnimationFrame(frame); } };

  function frame(now) {
    if (!running) return;
    if (!busy && now - last < 12) return requestAnimationFrame(frame);   // only floating: 60 to 72 frames a second is plenty
    const dt = Math.min(.05, (now - last) / 1000 || .016); last = now;
    if (float > 0 && awake) time += dt;
    // after a drag the buds drift back to their pose
    if (!hold) S.turn.set([0, 0]);
    perform(dt);
    busy = hold;
    for (const s of springs) busy = s.step(dt) || busy;
    ripples.forEach((t, i) => { if (t < 4) { ripples[i] = t + dt; busy = true; } });
    for (const s of slosh) {                                  // the one thing here that may overshoot
      const push = s.at == null || !dt ? 0 : (s.now - s.at) / dt; s.at = s.now;
      s.v += ((clamp(-push * .006 - S.turn.v[0] * .0012, -.45, .45) - s.x) * 85 - s.v * 2.4) * dt; s.x += s.v * dt;
      busy ||= Math.abs(s.v) > .004;
    }
    draw(); after(anchors, time);
    // in the background, stop drawing as soon as everything has settled
    still = busy || awake ? 0 : still + 1;
    if (still > 3) running = false; else requestAnimationFrame(frame);
  }

  // drag to look around
  let grab = null;
  canvas.addEventListener('pointerdown', e => { grab = [e.clientX, e.clientY, ...S.turn.to]; hold = true; S.turn.speed = 14; canvas.setPointerCapture(e.pointerId); });
  canvas.addEventListener('pointermove', e => { if (grab) S.turn.set([grab[2] + (e.clientX - grab[0]) * .55, clamp(grab[3] + (e.clientY - grab[1]) * .4, -75, 75)]); });
  const drop = () => { if (!grab) return; grab = null; S.turn.x[0] = ((S.turn.x[0] + 180) % 360 + 360) % 360 - 180; S.turn.speed = 2.4; hold = false; };
  canvas.addEventListener('pointerup', drop); canvas.addEventListener('pointercancel', drop);
  addEventListener('pointermove', e => S.tilt.set([(e.clientX / innerWidth - .5) * 2, (e.clientY / innerHeight - .5) * 2]));

  return {
    S, info, euler,
    start(cb) { if (cb) after = cb; wake(); },
    /** True while someone is looking: the buds float. False: they settle and drawing stops. */
    front(on) { awake = on; if (on) this.start(); },
    /** Draws one settled frame: used for still pictures and checks. */
    still() { for (const s of springs) s.jump([...s.to]); draw(); return anchors; },
    /** Puts on another design: own, common or phones. The first time it needs the file. */
    dress(name, buffer) {
      kits[name] ??= read(buffer); kit = name; form = kits[name].info; Object.assign(mesh, kits.own.mesh, kits[name].mesh); this.finish(this.worn ?? 'gray'); S.skin.jump([...S.skin.to]);
      if (name === 'phones') for (const s of [...S.buds.flatMap(b => [b.p, b.r]), ...S.out]) s.jump([...s.to]);   // never seen in two halves
      wake();
    },
    get kit() { return kit; },
    finish(name) { this.worn = worn = name; const f = FINISH[this_()]; S.skin.set([...f.bud, ...f.tip, ...f.shell, ...f.inner, f.pearl, f.sheen]); wake(); },
    place(o) {
      const put = (t, v) => { if (v.p) t.p.set(v.p); if (v.r) { let q = euler(v.r); const now = t.r.x; if (now.reduce((s, x, i) => s + x * q[i], 0) < 0) q = q.map(x => -x); t.r.set(q); } };
      if ('zoom' in o) S.zoom.set(o.zoom);
      (o.ears || []).forEach((e, i) => { if (e.p) { const was = S.up[i].value < .02; put(S.ears[i], e); if (was) for (const k of ['p', 'r']) S.ears[i][k].jump([...S.ears[i][k].to]); } S.up[i].set(e.up); });
      (o.buds || []).forEach((b, i) => {
        S.fit[i].set(b.fit ? 1 : 0); S.buds[i].p.speed = S.buds[i].r.speed = b.fit ? 6.2 : 5;
        if (b.fit) {
          const s = i ? -1 : 1, e = S.ears[i], q = e.r.to, spot = b.fit === 'in' ? IN : NEAR, f = [FIT[0], FIT[1] * s, FIT[2] * s, FIT[3]];
          let t = qmul(q, b.fit === 'in' ? f : qmul(about(.3, s, 0, -16), f)); if (dot4(t, S.buds[i].r.x) < 0) t = t.map(x => -x);
          S.buds[i].p.set(at(qmat(q, e.p.to), [spot[0] * s, spot[1], spot[2]].map(v => v * S.zoom.to[0]))); S.buds[i].r.set(t);
        } else put(S.buds[i], b); if ('out' in b) S.out[i].set(b.out); if ('seen' in b) S.seen[i].set(b.seen);
      });
      (o.charge || []).forEach((c, i) => { if ('level' in c) S.level[i].set(c.level); S.juice[i].set(c.juice); if (c.tint) S.tint[i].set(c.tint); S.flow[i].set(c.flow ? 1 : 0); });
      if (o.case) { put(S.case, o.case); if ('size' in o.case) S.size.set(o.case.size); if ('lid' in o.case) S.lid.set(o.case.lid); if ('seen' in o.case) S.caseSeen.set(o.case.seen); }
      (o.tools || []).forEach((t, i) => { put(S.tools[i], t); S.toolSeen[i].set(t.seen); S.lit[i].set(t.lit); });
      if (o.twin) { put(S.twin, o.twin); S.twinSeen.set(o.twin.seen); }
      for (const k of ['from', 'stream', 'beat', 'eye', 'look', 'noise', 'hush', 'lines', 'calm', 'paper', 'ink', 'glow', 'led']) if (k in o) S[k].set(o[k]);
      wake();
      if ('floor' in o) floorY = o.floor;
      if ('float' in o) float = o.float;
    },
    /** Sends a ripple out from a bud, through the ear and the lines behind it. */
    ripple(i) { ripples[i] = 0; wake(); },
    gesture(side, kind) { act = kind ? { side, kind, t: 0, tap: 0, slide: -2 } : null; if (!kind) S.touch.set(0); wake(); },
  };
}

/** A smooth line through the points y, dx apart from x0 on, that leaves from one place and arrives at another. */
const strand = (y, from, to, x0, dx) => {
  const X = i => x0 + i * dx, n = y.length, d = y.slice(1).map((v, i) => v - y[i]), m = y.map((_, i) => i && i < n - 1 ? (d[i - 1] * d[i] > 0 ? 2 * d[i - 1] * d[i] / (d[i - 1] + d[i]) : 0) : (i ? d[n - 2] : d[0]));
  let p = from ? `M${from[0]} ${from[1]}C${from[0] + (x0 - from[0]) * .42} ${from[1]} ${x0 - (x0 - from[0]) * .42} ${y[0] - m[0]} ${x0} ${y[0]}` : `M${x0} ${y[0]}`;
  for (let i = 0; i < n - 1; i++) p += `C${X(i) + dx / 3} ${y[i] + m[i] / 3} ${X(i + 1) - dx / 3} ${y[i + 1] - m[i + 1] / 3} ${X(i + 1)} ${y[i + 1]}`;
  if (to) { const x = X(n - 1), e = y[n - 1]; p += `C${x + (to[0] - x) * .42} ${e + m[n - 1]} ${to[0] - (to[0] - x) * .42} ${to[1]} ${to[0]} ${to[1]}`; }
  return p;
};

/** Shows the buds' own shape, the common one for models that have none here, or headphones. */
const kits = {};
const dress = async (stage, own, over) => { const kit = over ? 'phones' : own ? 'own' : 'common'; if (stage && stage.kit !== kit) stage.dress(kit, kit === 'own' ? null : await (kits[kit] ??= fetch(kit + '.bin').then(r => r.arrayBuffer()))); };

const dot4 = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const qnorm3 = v => { const l = Math.hypot(...v) || 1; return v.map(x => x / l); };
function inverse(m) { // general 4x4, by cofactors
  const o = new Float32Array(16), a = m, b = [a[0] * a[5] - a[1] * a[4], a[0] * a[6] - a[2] * a[4], a[0] * a[7] - a[3] * a[4], a[1] * a[6] - a[2] * a[5], a[1] * a[7] - a[3] * a[5], a[2] * a[7] - a[3] * a[6], a[8] * a[13] - a[9] * a[12], a[8] * a[14] - a[10] * a[12], a[8] * a[15] - a[11] * a[12], a[9] * a[14] - a[10] * a[13], a[9] * a[15] - a[11] * a[13], a[10] * a[15] - a[11] * a[14]];
  const d = 1 / (b[0] * b[11] - b[1] * b[10] + b[2] * b[9] + b[3] * b[8] - b[4] * b[7] + b[5] * b[6]);
  o[0] = (a[5] * b[11] - a[6] * b[10] + a[7] * b[9]) * d; o[1] = (a[2] * b[10] - a[1] * b[11] - a[3] * b[9]) * d; o[2] = (a[13] * b[5] - a[14] * b[4] + a[15] * b[3]) * d; o[3] = (a[10] * b[4] - a[9] * b[5] - a[11] * b[3]) * d;
  o[4] = (a[6] * b[8] - a[4] * b[11] - a[7] * b[7]) * d; o[5] = (a[0] * b[11] - a[2] * b[8] + a[3] * b[7]) * d; o[6] = (a[14] * b[2] - a[12] * b[5] - a[15] * b[1]) * d; o[7] = (a[8] * b[5] - a[10] * b[2] + a[11] * b[1]) * d;
  o[8] = (a[4] * b[10] - a[5] * b[8] + a[7] * b[6]) * d; o[9] = (a[1] * b[8] - a[0] * b[10] - a[3] * b[6]) * d; o[10] = (a[12] * b[4] - a[13] * b[2] + a[15] * b[0]) * d; o[11] = (a[9] * b[2] - a[8] * b[4] - a[11] * b[0]) * d;
  o[12] = (a[5] * b[7] - a[4] * b[9] - a[6] * b[6]) * d; o[13] = (a[0] * b[9] - a[1] * b[7] + a[2] * b[6]) * d; o[14] = (a[13] * b[1] - a[12] * b[3] - a[14] * b[0]) * d; o[15] = (a[8] * b[3] - a[9] * b[1] + a[10] * b[0]) * d;
  return o;
}
