// analyze-so-16k.mjs - 16 KB page alignment audit for native libraries inside an APK or AAB
// For every lib/<abi>/<name>.so entry the tool reports ELF p_align, the congruence of
// p_offset and p_vaddr modulo the page size, and the alignment of the entry data in the
// archive. The exit code is 0 only when every library is fully 16 KB compliant.
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";

const PAGE = 16384;

function findEocd(buf) {
  const low = Math.max(0, buf.length - 66060);
  for (let i = buf.length - 22; i >= low; i--) {
    if (buf.readUInt32LE(i) === 0x06054b50) {
      return i;
    }
  }
  return -1;
}

function zipEntries(buf) {
  const eocd = findEocd(buf);
  if (eocd < 0) {
    throw new Error("EOCD record not found");
  }
  let count = buf.readUInt16LE(eocd + 10);
  let cdOffset = buf.readUInt32LE(eocd + 16);
  const loc = eocd - 20;
  if (loc >= 0 && buf.readUInt32LE(loc) === 0x07064b50) {
    const z64 = Number(buf.readBigUInt64LE(loc + 8));
    count = Number(buf.readBigUInt64LE(z64 + 32));
    cdOffset = Number(buf.readBigUInt64LE(z64 + 48));
  }
  const out = [];
  let pos = cdOffset;
  for (let n = 0; n < count; n++) {
    if (buf.readUInt32LE(pos) !== 0x02014b50) {
      throw new Error("central directory signature mismatch at " + pos);
    }
    const method = buf.readUInt16LE(pos + 10);
    const csize = buf.readUInt32LE(pos + 20);
    const usize = buf.readUInt32LE(pos + 24);
    const nameLen = buf.readUInt16LE(pos + 28);
    const extraLen = buf.readUInt16LE(pos + 30);
    const commentLen = buf.readUInt16LE(pos + 32);
    const localOffset = buf.readUInt32LE(pos + 42);
    const name = buf.toString("utf8", pos + 46, pos + 46 + nameLen);
    const extra = buf.subarray(pos + 46 + nameLen, pos + 46 + nameLen + extraLen);
    let pad = -1;
    let scan = 0;
    while (scan + 4 <= extra.length) {
      const id = extra.readUInt16LE(scan);
      const size = extra.readUInt16LE(scan + 2);
      if (id === 0xa11e && size >= 4) {
        pad = Number(extra.readBigUInt64LE(scan + 4));
        break;
      }
      scan += 4 + size;
    }
    out.push({ name, method, csize, usize, localOffset, pad });
    pos += 46 + nameLen + extraLen + commentLen;
  }
  return out;
}

function elfSegments(elf) {
  if (elf.length < 64 || elf[0] !== 0x7f || elf[1] !== 0x45 || elf[2] !== 0x4c || elf[3] !== 0x46) {
    return null;
  }
  const clazz = elf[4];
  const segs = [];
  if (clazz === 2) {
    const phoff = Number(elf.readBigUInt64LE(0x20));
    const phentsize = elf.readUInt16LE(0x36);
    const phnum = elf.readUInt16LE(0x38);
    for (let i = 0; i < phnum; i++) {
      const o = phoff + i * phentsize;
      if (o + 56 > elf.length) {
        break;
      }
      if (elf.readUInt32LE(o) !== 1) {
        continue;
      }
      segs.push({ off: Number(elf.readBigUInt64LE(o + 8)), vaddr: Number(elf.readBigUInt64LE(o + 16)), align: Number(elf.readBigUInt64LE(o + 48)), alignPos: o + 48 });
    }
    return { clazz, segs };
  }
  if (clazz === 1) {
    const phoff = elf.readUInt32LE(0x1c);
    const phentsize = elf.readUInt16LE(0x2a);
    const phnum = elf.readUInt16LE(0x2c);
    for (let i = 0; i < phnum; i++) {
      const o = phoff + i * phentsize;
      if (o + 32 > elf.length) {
        break;
      }
      if (elf.readUInt32LE(o) !== 1) {
        continue;
      }
      segs.push({ off: elf.readUInt32LE(o + 4), vaddr: elf.readUInt32LE(o + 8), align: elf.readUInt32LE(o + 28), alignPos: o + 28 });
    }
    return { clazz, segs };
  }
  return null;
}

function evalSegments(row, parsed, elf) {
  if (!parsed || parsed.segs.length === 0) {
    row.status = "unknown";
    row.minAlign = 0;
    row.congruent = false;
    return;
  }
  let minAlign = Number.MAX_SAFE_INTEGER;
  let congruent = true;
  for (const s of parsed.segs) {
    if (s.align < minAlign) {
      minAlign = s.align;
    }
    if (s.off % PAGE !== s.vaddr % PAGE) {
      congruent = false;
    }
  }
  row.minAlign = minAlign;
  row.congruent = congruent;
  row.elfClass = parsed.clazz === 2 ? 64 : 32;
  row.loads = parsed.segs.length;
  row.inPlaceOffsets = row.stored ? parsed.segs.map((s) => row.dataStart + s.alignPos) : [];
  row.segs = parsed.segs.map((s) => s.off + ":" + s.vaddr + ":" + s.align);
  if (minAlign >= PAGE) {
    row.status = row.stored && row.dataMod !== 0 ? "zip-not-aligned" : "ok";
  } else {
    row.status = congruent ? "patchable" : "not-patchable";
  }
  if (row.status !== "ok") {
    row.elfBytes = elf;
  }
}

function analyseElfFile(file) {
  const elf = fs.readFileSync(file);
  const row = { name: path.basename(file), abi: "elf", stored: true, dataStart: 0, dataMod: 0, pad: -1 };
  evalSegments(row, elfSegments(elf), elf);
  return [row];
}


function analyse(file) {
  const buf = fs.readFileSync(file);
  const rows = [];
  for (const entry of zipEntries(buf)) {
    if (!entry.name.endsWith(".so")) {
      continue;
    }
    const dir = path.posix.dirname(entry.name);
    if (!dir.startsWith("lib/") && !dir.startsWith("jni/")) {
      continue;
    }
    const local = entry.localOffset;
    if (buf.readUInt32LE(local) !== 0x04034b50) {
      throw new Error("local header signature mismatch for " + entry.name);
    }
    const nameLen = buf.readUInt16LE(local + 26);
    const extraLen = buf.readUInt16LE(local + 28);
    const dataStart = local + 30 + nameLen + extraLen;
    const raw = buf.subarray(dataStart, dataStart + entry.csize);
    const stored = entry.method === 0;
    const elf = stored ? raw : zlib.inflateRawSync(raw);
    const parsed = elfSegments(elf);
    const row = { name: entry.name, abi: dir.split("/")[1], stored, dataStart, dataMod: dataStart % PAGE, pad: entry.pad };
    evalSegments(row, parsed, elf);
    rows.push(row);
  }
  return rows;
}

const args = process.argv.slice(2);
const file = args.find((a) => !a.startsWith("--"));
const flagValue = (flag) => {
  const i = args.indexOf(flag);
  return i >= 0 && i + 1 < args.length ? args[i + 1] : "";
};
const jsonOut = flagValue("--json");
const extractDir = flagValue("--extract");
if (!file) {
  console.error("usage: node tools/analyze-so-16k.mjs <apk | aab | aar | standalone .so> [--json file.json] [--extract dir]");
  process.exit(2);
}
const head = Buffer.alloc(4);
{
  const fd = fs.openSync(file, "r");
  fs.readSync(fd, head, 0, 4, 0);
  fs.closeSync(fd);
}
const looksElf = head.readUInt32LE(0) === 0x464c457f;
const rows = looksElf ? analyseElfFile(file) : analyse(file);
const bad = rows.filter((r) => r.status !== "ok");
console.log("archive " + file + " bytes " + fs.statSync(file).size);
console.log("soEntries " + rows.length + " pageSize " + PAGE);
const abis = Array.from(new Set(rows.map((r) => r.abi))).sort();
for (const abi of abis) {
  const list = rows.filter((r) => r.abi === abi);
  const okCount = list.filter((r) => r.status === "ok").length;
  const minAlign = Math.min.apply(null, list.map((r) => (r.minAlign > 0 ? r.minAlign : Number.MAX_SAFE_INTEGER)));
  console.log("abi " + abi + " entries " + list.length + " ok " + okCount + " minAlign " + minAlign);
}
for (const r of bad) {
  console.log("bad " + r.status + " align " + r.minAlign + " congruent " + r.congruent + " stored " + r.stored + " dataMod " + r.dataMod + " pad " + r.pad + " offsets " + r.inPlaceOffsets.join(",") + " " + r.name);
}
if (jsonOut) {
  fs.mkdirSync(path.dirname(jsonOut), { recursive: true });
  const clean = rows.map((r) => {
    const copy = Object.assign({}, r);
    delete copy.elfBytes;
    return copy;
  });
  fs.writeFileSync(jsonOut, JSON.stringify({ archive: file, pageSize: PAGE, rows: clean }, null, 2));
}
if (extractDir) {
  fs.mkdirSync(extractDir, { recursive: true });
  for (const r of bad) {
    if (!r.elfBytes) {
      continue;
    }
    const target = path.join(extractDir, r.abi + "-" + path.basename(r.name));
    fs.writeFileSync(target, r.elfBytes);
    console.log("extracted " + target + " bytes " + r.elfBytes.length + " dataStart " + r.dataStart);
  }
}
if (rows.length === 0) {
  console.log("RESULT: FAIL no lib entries found in archive");
  process.exit(1);
}
if (bad.length === 0) {
  console.log("RESULT: PASS all native libraries 16 KB compliant");
  process.exit(0);
}
console.log("RESULT: FAIL nonCompliant " + bad.length + " compliant " + (rows.length - bad.length));
process.exit(1);
