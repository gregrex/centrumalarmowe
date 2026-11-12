import fs from 'node:fs';
import path from 'node:path';
import { Resvg } from '@resvg/resvg-js';

// Rasterize a list of SVG jobs described in a JSON file:
//   [{ "in": "abs/path.svg", "out": "abs/path.png", "width": 1080 }]
// Prints a JSON array of {out,width,height} results on success.
// Exits non-zero when any job fails so the calling PowerShell can abort.
const [jobsFile] = process.argv.slice(2);
if (!jobsFile) {
  console.error('usage: node render-svg.mjs <jobs.json>');
  process.exit(1);
}

// PowerShell 5 Set-Content -Encoding UTF8 prepends a BOM; strip it before parsing.
const jobsRaw = fs.readFileSync(jobsFile, 'utf8').replace(/^\uFEFF/, '');
const jobs = JSON.parse(jobsRaw);
const results = [];
let failed = 0;

for (const job of jobs) {
  try {
    // Read as text and strip XML comments: some placeholder sources contain
    // '--' inside comments (illegal in XML) which strict parsers reject.
    const raw = fs.readFileSync(job.in, 'utf8').replace(/^\uFEFF/, '');
    const svg = raw.replace(/<!--[\s\S]*?-->/g, '');
    const opts = job.width ? { fitTo: { mode: 'width', value: job.width } } : {};
    const rendered = new Resvg(svg, opts).render();
    const png = rendered.asPng();
    fs.mkdirSync(path.dirname(job.out), { recursive: true });
    fs.writeFileSync(job.out, png);
    results.push({ out: job.out, width: rendered.width, height: rendered.height });
  } catch (err) {
    failed += 1;
    console.error('FAIL', job.in, err.message);
  }
}

process.stdout.write(JSON.stringify(results));
process.exit(failed ? 2 : 0);
