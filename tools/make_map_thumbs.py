# -*- coding: utf-8 -*-
"""从坦克世界客户端 gui-part*.pkg 里提取地图缩略图，生成 data/maps.bin.gz。

用法:
    python tools/make_map_thumbs.py "D:\\World_of_Tanks_CN\\res\\packages" data\\maps.bin.gz

输出文件为 gzip 压缩的自定义二进制:
    magic "WOTM1" + int32 count
    [uint16 codeLen][code utf8][int32 dataLen][image bytes(jpeg)] * count
"""
import gzip
import io
import os
import struct
import sys
import zipfile

try:
    from PIL import Image
except Exception:
    print("需要 Pillow: pip install pillow")
    raise

MAGIC = b"WOTM1"


def main():
    pkg_dir = sys.argv[1] if len(sys.argv) > 1 else r"D:\World_of_Tanks_CN\res\packages"
    out_path = sys.argv[2] if len(sys.argv) > 2 else os.path.join("data", "maps.bin.gz")

    # code -> (priority, bytes)
    chosen = {}
    stats_entries = {}
    loading_entries = {}
    base_entries = {}

    pkgs = sorted(f for f in os.listdir(pkg_dir)
                  if f.startswith("gui-part") and f.endswith(".pkg"))
    for name in pkgs:
        path = os.path.join(pkg_dir, name)
        try:
            z = zipfile.ZipFile(path, "r")
        except Exception as e:
            print("skip", name, e)
            continue
        for info in z.infolist():
            n = info.filename
            lower = n.lower()
            if not lower.endswith(".png"):
                continue
            parts = n.split("/")
            if len(parts) < 6 or parts[0] != "gui" or parts[1] != "maps" or parts[2] != "icons" or parts[3] != "map":
                continue
            rest = parts[4:]
            code = os.path.splitext(rest[-1])[0]
            if len(rest) == 1:
                base_entries.setdefault(code, (name, info))
            elif len(rest) == 2 and rest[0] == "stats":
                stats_entries.setdefault(code, (name, info))
            elif len(rest) == 2 and rest[0] == "battleLoading":
                loading_entries.setdefault(code, (name, info))

    def read_entry(item):
        pkg_name, info = item
        z = zipfile.ZipFile(os.path.join(pkg_dir, pkg_name), "r")
        return z.read(info.filename)

    for code in sorted(set(stats_entries) | set(loading_entries) | set(base_entries)):
        try:
            if code in stats_entries:
                raw = read_entry(stats_entries[code])
                img = Image.open(io.BytesIO(raw)).convert("RGB")
                target_w = 320
            elif code in loading_entries:
                raw = read_entry(loading_entries[code])
                img = Image.open(io.BytesIO(raw)).convert("RGB")
                target_w = 320
            else:
                raw = read_entry(base_entries[code])
                img = Image.open(io.BytesIO(raw)).convert("RGB")
                target_w = 320
                # 俯视图裁成宽屏
                w, h = img.size
                want_h = int(w * 56 / 150)
                if h > want_h:
                    top = (h - want_h) // 2
                    img = img.crop((0, top, w, top + want_h))
            if img.width > target_w:
                target_h = max(1, int(img.height * target_w / img.width))
                img = img.resize((target_w, target_h), Image.LANCZOS)
            buf = io.BytesIO()
            img.save(buf, "JPEG", quality=82)
            chosen[code] = buf.getvalue()
        except Exception as e:
            print("fail", code, e)

    d = os.path.dirname(out_path)
    if d and not os.path.isdir(d):
        os.makedirs(d)
    with open(out_path, "wb") as raw_out:
        with gzip.GzipFile(fileobj=raw_out, mode="wb", compresslevel=9, mtime=0) as gz:
            gz.write(MAGIC)
            gz.write(struct.pack("<i", len(chosen)))
            for code in sorted(chosen):
                data = chosen[code]
                c = code.encode("utf-8")
                gz.write(struct.pack("<H", len(c)))
                gz.write(c)
                gz.write(struct.pack("<i", len(data)))
                gz.write(data)
    print("maps:", len(chosen), "->", out_path, os.path.getsize(out_path), "bytes")
    return 0


if __name__ == "__main__":
    sys.exit(main())
