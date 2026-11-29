# -*- coding: utf-8 -*-
"""从《坦克世界》客户端本地化文件（res/text/lc_messages/*_vehicles.mo）生成
   车辆内部名 -> 官方中文名 的映射表 vehicles.tsv.gz。

用法:
    python make_vehicle_names.py <客户端 res/text/lc_messages 目录> <输出 vehicles.tsv.gz> [--check 回放目录]
"""
import gzip
import glob
import gettext
import json
import os
import re
import sys


SUFFIXES = ("_FL", "_BF", "_Gold", "_IGR", "_7x7", "_P", "_SH", "_LS", "_test",
            "_2", "_3", "_A", "_B", "_C", "_H", "_D", "_M", "_S")
PREFIX_RE = re.compile(r"^[A-Za-z]{1,3}\d{1,4}_(.+)$")


def load_catalog(lc_dir):
    cat = {}
    stats = {}
    for path in sorted(glob.glob(os.path.join(lc_dir, "*_vehicles*.mo"))):
        name = os.path.basename(path)
        try:
            with open(path, "rb") as f:
                tr = gettext.GNUTranslations(f)
            items = dict(tr._catalog)
        except Exception as e:
            print("skip", name, type(e).__name__, str(e)[:80])
            continue
        n = 0
        for k, v in items.items():
            if not isinstance(k, str) or not isinstance(v, str):
                continue
            k = k.strip()
            v = v.strip()
            if not k or not v or k in ("", "?empty?") or v == "?empty?":
                continue
            if "\n" in v or "<" in v or ">" in v or "&" in v:
                continue
            if len(v) > 80 or len(k) > 80:
                continue
            if k.endswith(("_descr", "_short", "_long_special", "_short_special")):
                continue
            cat.setdefault(k, v)
            n += 1
        stats[name] = n
    return cat, stats


def build_map(cat):
    m = dict(cat)
    changed = True
    # 由 Chassis_XXX 补充 XXX 别名（部分车辆只有底盘名存在于本地化文件）
    for k, v in list(cat.items()):
        if k.startswith("Chassis_"):
            alias = k[len("Chassis_"):]
            if alias and alias not in m:
                m[alias] = v
                changed = True
    return m


MANUAL = {
    "R61_Object252": "IS-6",
    "R61_Object252_BF": "IS-6 B",
}


def chassis_of(vt):
    if ":" in vt:
        return vt.split(":", 1)[1]
    if "-" in vt:
        return vt.split("-", 1)[1]
    return vt


def candidates(ch, depth=3):
    """生成可能的别名候选（前缀/后缀/尾字母变换，最多叠加 depth 次）。"""
    seen = set()
    frontier = [ch]
    for _ in range(depth):
        nxt = []
        for c in frontier:
            for cand in _one_step(c):
                if cand and cand not in seen and cand != ch:
                    seen.add(cand)
                    nxt.append(cand)
        frontier = nxt
    return list(seen)


def _one_step(c):
    out = []
    for suf in SUFFIXES:
        if c.endswith(suf) and len(c) > len(suf):
            out.append(c[: -len(suf)])
            break
    m = PREFIX_RE.match(c)
    if m:
        out.append(m.group(1))
    if len(c) >= 3 and c[-1].isupper() and c[-2] != "_":
        out.append(c[:-1])
    return out


def resolve(vt, m):
    ch = chassis_of(vt)
    if ch in m:
        return m[ch], ch
    if vt in m:
        return m[vt], vt
    for cand in candidates(ch):
        if cand in m:
            return m[cand], cand
    for cand in candidates(ch):
        if cand in MANUAL:
            return MANUAL[cand], cand
    if ch in MANUAL:
        return MANUAL[ch], ch
    return None, ch


def parse_replay_vehicles(replay_dir):
    import struct
    types = set()
    for f in glob.glob(os.path.join(replay_dir, "*.wotreplay")):
        try:
            data = open(f, "rb").read()
            j = data.find(b'{"')
            if j < 0:
                continue
            n = struct.unpack("<I", data[j - 4:j])[0]
            o = json.loads(data[j:j + n].decode("utf-8", "replace").rstrip())
            for v in (o.get("vehicles") or {}).values():
                if isinstance(v, dict) and v.get("vehicleType"):
                    types.add(v["vehicleType"])
        except Exception:
            pass
    return types


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return 2
    lc_dir = sys.argv[1]
    out_path = sys.argv[2]
    check_dir = None
    if len(sys.argv) >= 5 and sys.argv[3] == "--check":
        check_dir = sys.argv[4]

    cat, stats = load_catalog(lc_dir)
    print("catalog entries:", len(cat), "files:", len(stats))
    m = build_map(cat)
    m.update(MANUAL)
    print("mapping size:", len(m))

    if check_dir:
        types = parse_replay_vehicles(check_dir)
        ok, miss = 0, []
        for vt in sorted(types):
            name, key = resolve(vt, m)
            if name:
                ok += 1
            else:
                miss.append(vt)
        print("coverage: %d/%d" % (ok, len(types)))
        for vt in miss:
            print("  MISS", vt)
        print("samples:")
        for vt in sorted(types)[:12]:
            name, key = resolve(vt, m)
            print("  %-42s -> %s (key=%s)" % (vt, name, key))
        return 0

    d = os.path.dirname(out_path)
    if d and not os.path.isdir(d):
        os.makedirs(d)
    items = sorted(m.items())
    with open(out_path, "wb") as raw:
        with gzip.GzipFile(fileobj=raw, mode="wb", compresslevel=9, mtime=0) as fh:
            fh.write("key\tname\n".encode("utf-8"))
            buf = []
            for k, v in items:
                buf.append(k + "\t" + v + "\n")
                if len(buf) >= 4096:
                    fh.write("".join(buf).encode("utf-8"))
                    buf = []
            if buf:
                fh.write("".join(buf).encode("utf-8"))
    print("wrote", out_path, os.path.getsize(out_path), "bytes")
    return 0


if __name__ == "__main__":
    sys.exit(main())
