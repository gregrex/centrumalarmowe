const fs = require('fs');
const path = require('path');

const W = 1080;
const H = 1920;

function prng(seed) {
  let a = seed >>> 0;
  return function () {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const PRESETS = {
  'scene_city_day': {
    label: 'City Day', state: 'clear',
    skyTop: '#476d91', skyBottom: '#8fb4d0', far: '#3b5875', mid: '#2f4a66',
    road: '#24384d', window: 'rgba(255,255,255,0.30)', glow: 'rgba(255,255,255,0.10)',
    vignette: 'rgba(8,14,22,0.42)', weather: 'none'
  },
  'scene_city_evening': {
    label: 'Evening Amber', state: 'amber',
    skyTop: '#2f2a3f', skyBottom: '#e0913c', far: '#3c2f36', mid: '#2d2229',
    road: '#241c22', window: 'rgba(255,196,120,0.45)', glow: 'rgba(255,168,84,0.16)',
    vignette: 'rgba(20,10,6,0.45)', weather: 'none'
  },
  'scene_city_night': {
    label: 'City Night', state: 'calm',
    skyTop: '#101a2f', skyBottom: '#2a3a5c', far: '#1b2540', mid: '#161f36',
    road: '#111827', window: 'rgba(255,214,120,0.55)', glow: 'rgba(120,160,255,0.10)',
    vignette: 'rgba(4,8,16,0.55)', weather: 'none'
  },
  'scene_city_rain': {
    label: 'Heavy Rain', state: 'heavy',
    skyTop: '#1a2436', skyBottom: '#38495f', far: '#223049', mid: '#1b2740',
    road: '#141d2e', window: 'rgba(210,228,255,0.35)', glow: 'rgba(150,190,240,0.10)',
    vignette: 'rgba(6,12,20,0.50)', weather: 'rain'
  },
  'scene_city_winter': {
    label: 'Winter Fog', state: 'fog',
    skyTop: '#4d5b6b', skyBottom: '#8b98a4', far: '#586675', mid: '#45525f',
    road: '#36414c', window: 'rgba(225,238,250,0.30)', glow: 'rgba(235,244,252,0.14)',
    vignette: 'rgba(16,24,32,0.45)', weather: 'fog'
  },
  'scene_blackout': {
    label: 'Storm Blackout', state: 'storm',
    skyTop: '#070b13', skyBottom: '#16202f', far: '#0c111d', mid: '#090d17',
    road: '#070a11', window: 'rgba(120,140,170,0.12)', glow: 'rgba(210,228,255,0.14)',
    vignette: 'rgba(0,0,0,0.62)', weather: 'storm'
  }
};

function skyline(rnd, baseline, minH, maxH, fill, gapMax) {
  const parts = [];
  let x = -40;
  while (x < W + 40) {
    const w = 60 + Math.floor(rnd() * 120);
    const h = minH + Math.floor(rnd() * (maxH - minH));
    parts.push('<rect x="' + x + '" y="' + (baseline - h) + '" width="' + w + '" height="' + h + '" fill="' + fill + '"/>');
    if (rnd() > 0.72) {
      const mastH = 40 + Math.floor(rnd() * 60);
      parts.push('<rect x="' + (x + Math.floor(w / 2) - 3) + '" y="' + (baseline - h - mastH) + '" width="6" height="' + mastH + '" fill="' + fill + '"/>');
      parts.push('<circle cx="' + (x + Math.floor(w / 2)) + '" cy="' + (baseline - h - mastH) + '" r="5" fill="#ff5a5a" opacity="0.55"/>');
    }
    x += w + (2 + Math.floor(rnd() * gapMax));
  }
  return parts;
}

function windows(rnd, baseline, minH, maxH, fill) {
  const parts = [];
  let x = -40;
  while (x < W + 40) {
    const w = 60 + Math.floor(rnd() * 120);
    const h = minH + Math.floor(rnd() * (maxH - minH));
    for (let cy = baseline - h + 26; cy < baseline - 24; cy += 46) {
      for (let cx = x + 14; cx < x + w - 16; cx += 34) {
        if (rnd() > 0.45) {
          parts.push('<rect x="' + cx + '" y="' + cy + '" width="14" height="20" fill="' + fill + '"/>');
        }
      }
    }
    x += w + (2 + Math.floor(rnd() * 8));
  }
  return parts;
}

function keyBuildings(p) {
  const y = 1330;
  const out = [];
  out.push('<rect x="52" y="' + (y - 210) + '" width="268" height="210" rx="10" fill="#e8eef6" opacity="0.92"/>');
  out.push('<rect x="160" y="' + (y - 168) + '" width="56" height="150" fill="#d23b3b"/>');
  out.push('<rect x="113" y="' + (y - 117) + '" width="150" height="56" fill="#d23b3b"/>');
  out.push('<rect x="420" y="' + (y - 244) + '" width="232" height="244" rx="10" fill="#b8452f" opacity="0.92"/>');
  out.push('<rect x="452" y="' + (y - 196) + '" width="168" height="106" rx="8" fill="#f0f3f7" opacity="0.86"/>');
  out.push('<rect x="470" y="' + (y - 82) + '" width="132" height="82" rx="6" fill="#2b3240"/>');
  out.push('<rect x="752" y="' + (y - 224) + '" width="256" height="224" rx="10" fill="#2f4f7f" opacity="0.94"/>');
  out.push('<rect x="786" y="' + (y - 176) + '" width="188" height="96" rx="8" fill="#dbe6f3" opacity="0.80"/>');
  out.push('<rect x="812" y="' + (y - 72) + '" width="136" height="72" rx="6" fill="#1b2433"/>');
  out.push('<text x="186" y="' + (y - 258) + '" font-family="Arial" font-size="34" fill="' + p.window + '" text-anchor="middle">SHO</text>');
  out.push('<text x="536" y="' + (y - 292) + '" font-family="Arial" font-size="34" fill="' + p.window + '" text-anchor="middle">FIRE</text>');
  out.push('<text x="880" y="' + (y - 272) + '" font-family="Arial" font-size="34" fill="' + p.window + '" text-anchor="middle">POLICE</text>');
  return out;
}

function roads() {
  const out = [];
  out.push('<rect x="0" y="1330" width="1080" height="590" fill="ROAD"/>');
  out.push('<rect x="0" y="1508" width="1080" height="96" fill="rgba(255,255,255,0.10)"/>');
  out.push('<rect x="0" y="1742" width="1080" height="112" fill="rgba(255,255,255,0.08)"/>');
  for (let x = 24; x < W; x += 96) {
    out.push('<rect x="' + x + '" y="1552" width="56" height="8" fill="rgba(255,240,190,0.55)"/>');
    out.push('<rect x="' + x + '" y="1794" width="56" height="8" fill="rgba(255,240,190,0.45)"/>');
  }
  out.push('<rect x="0" y="1330" width="1080" height="10" fill="rgba(0,0,0,0.30)"/>');
  return out;
}

function emergencyLights(rnd) {
  const out = [];
  const rigs = [
    { x: 300, y: 1452 }, { x: 640, y: 1620 }, { x: 880, y: 1810 }, { x: 168, y: 1800 }
  ];
  for (const r of rigs) {
    const jitter = Math.floor(rnd() * 18) - 9;
    out.push('<circle cx="' + (r.x + jitter) + '" cy="' + (r.y + jitter) + '" r="16" fill="#ff4d4d" opacity="0.30"/>');
    out.push('<circle cx="' + (r.x + 34 + jitter) + '" cy="' + (r.y + jitter) + '" r="16" fill="#4da3ff" opacity="0.30"/>');
    out.push('<circle cx="' + (r.x + jitter) + '" cy="' + (r.y + jitter) + '" r="7" fill="#ff6b6b" opacity="0.85"/>');
    out.push('<circle cx="' + (r.x + 34 + jitter) + '" cy="' + (r.y + jitter) + '" r="7" fill="#6cb6ff" opacity="0.85"/>');
  }
  return out;
}

function weatherLayer(p, rnd) {
  const out = [];
  if (p.weather === 'rain') {
    for (let i = 0; i < 320; i++) {
      const x = Math.floor(rnd() * (W + 260)) - 130;
      const y = Math.floor(rnd() * H);
      const len = 34 + Math.floor(rnd() * 46);
      out.push('<line x1="' + x + '" y1="' + y + '" x2="' + (x - 12) + '" y2="' + (y + len) + '" stroke="rgba(206,226,255,0.34)" stroke-width="3"/>');
    }
    for (let i = 0; i < 26; i++) {
      const x = Math.floor(rnd() * W);
      const y = 1380 + Math.floor(rnd() * 500);
      out.push('<ellipse cx="' + x + '" cy="' + y + '" rx="' + (16 + Math.floor(rnd() * 22)) + '" ry="6" fill="rgba(206,226,255,0.16)"/>');
    }
  }
  if (p.weather === 'fog') {
    for (let i = 0; i < 14; i++) {
      const y = 620 + i * 92;
      const h = 56 + Math.floor(rnd() * 70);
      const off = Math.floor(rnd() * 220) - 110;
      out.push('<rect x="' + off + '" y="' + y + '" width="' + (W + 220) + '" height="' + h + '" fill="rgba(232,242,250,' + (0.10 + rnd() * 0.16).toFixed(3) + ')"/>');
    }
  }
  if (p.weather === 'storm') {
    out.push('<polygon points="612,120 520,520 618,520 498,940 720,470 626,470 742,120" fill="rgba(238,246,255,0.62)"/>');
    for (let i = 0; i < 150; i++) {
      const x = Math.floor(rnd() * (W + 200)) - 100;
      const y = Math.floor(rnd() * H);
      const len = 40 + Math.floor(rnd() * 60);
      out.push('<line x1="' + x + '" y1="' + y + '" x2="' + (x - 20) + '" y2="' + (y + len) + '" stroke="rgba(212,230,250,0.26)" stroke-width="3"/>');
    }
  }
  return out;
}

function build(name, p) {
  const rnd = prng(name.split('').reduce((a, c) => (a * 31 + c.charCodeAt(0)) >>> 0, 7));
  let parts = [];
  parts.push('<svg xmlns="http://www.w3.org/2000/svg" width="' + W + '" height="' + H + '" viewBox="0 0 ' + W + ' ' + H + '">');
  parts.push('<defs>');
  parts.push('<linearGradient id="sky" x1="0" y1="0" x2="0" y2="1">' +
    '<stop offset="0" stop-color="' + p.skyTop + '"/>' +
    '<stop offset="0.62" stop-color="' + p.skyBottom + '"/>' +
    '<stop offset="1" stop-color="' + p.road + '"/></linearGradient>');
  parts.push('<radialGradient id="glow" cx="0.5" cy="0.74" r="0.62">' +
    '<stop offset="0" stop-color="' + p.glow + '"/>' +
    '<stop offset="1" stop-color="rgba(0,0,0,0)"/></radialGradient>');
  parts.push('<radialGradient id="vig" cx="0.5" cy="0.5" r="0.72">' +
    '<stop offset="0.55" stop-color="rgba(0,0,0,0)"/>' +
    '<stop offset="1" stop-color="' + p.vignette + '"/></radialGradient>');
  parts.push('</defs>');
  parts.push('<rect width="' + W + '" height="' + H + '" fill="url(#sky)"/>');
  parts.push('<circle cx="760" cy="330" r="120" fill="rgba(255,255,255,0.10)"/>');
  parts.push('<rect width="' + W + '" height="' + H + '" fill="url(#glow)"/>');
  parts = parts.concat(skyline(rnd, 1080, 150, 330, p.far, 14));
  parts = parts.concat(skyline(rnd, 1330, 170, 360, p.mid, 8));
  parts = parts.concat(windows(rnd, 1330, 170, 360, p.window));
  parts = parts.concat(roads().map(x => x.replace('ROAD', p.road)));
  parts = parts.concat(keyBuildings(p));
  parts = parts.concat(emergencyLights(rnd));
  parts = parts.concat(weatherLayer(p, rnd));
  parts.push('<rect width="' + W + '" height="' + H + '" fill="url(#vig)"/>');
  parts.push('<text x="540" y="196" font-family="Arial" font-size="72" fill="rgba(255,255,255,0.92)" text-anchor="middle">' + p.label + '</text>');
  parts.push('<text x="540" y="264" font-family="Arial" font-size="40" fill="rgba(226,236,248,0.72)" text-anchor="middle">preset: ' + p.state + ' | 1080x1920</text>');
  parts.push('</svg>');
  return parts.join('\n');
}

const dir = 'assets/art/placeholders';
for (const [name, p] of Object.entries(PRESETS)) {
  const out = path.join(dir, name + '.svg');
  fs.writeFileSync(out, build(name, p) + '\n');
  console.log('wrote ' + out + ' (' + fs.statSync(out).size + ' B) state=' + p.state);
}