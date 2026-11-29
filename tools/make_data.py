# -*- coding: utf-8 -*-
"""把本机已有的 bans.db（旧版挂狗监视器的 SQLite 封号库）转换成
   WoT 封号回放匹配器 使用的内置数据 bans.tsv.gz。

用法:
    python make_data.py <bans.db> <输出 bans.tsv.gz>
"""
import gzip
import os
import sqlite3
import sys
import collections

MOJIBAKE_PATTERNS = [
    ("杩濊", "违规"),
    ("浣跨敤", "使用"),
    ("鑴氭湰", "脚本"),
    ("鎻掍欢", "插件"),
]


def clean_reason(s):
    if not s:
        return ""
    s = s.strip().strip('"').strip("'").strip()
    s = s.strip("\u201c\u201d").strip()
    has = [k for k, _ in MOJIBAKE_PATTERNS if k in s]
    if has:
        if "鑴氭湰" in s and "浣跨敤" in s and "杩濊" in s:
            if s.find("杩濊") < s.find("浣跨敤"):
                return "违规使用脚本"
            return "使用违规脚本"
        if "鎻掍欢" in s and "浣跨敤" in s and "杩濊" in s:
            if s.find("杩濊") < s.find("浣跨敤"):
                return "违规使用插件"
            return "使用违规插件"
    return s


def main():
    if len(sys.argv) < 3:
        print("用法: python make_data.py <bans.db> <bans.tsv.gz>")
        return 2
    db_path = sys.argv[1]
    out_path = sys.argv[2]
    if not os.path.isfile(db_path):
        print("找不到数据库:", db_path)
        return 1

    con = sqlite3.connect("file:%s?mode=ro" % db_path.replace("\\", "/"), uri=True)
    bans = con.execute("SELECT nickname, reason, duration, day, wgid FROM bans").fetchall()
    try:
        wgid_rows = con.execute("SELECT wgid, nickname, reason, duration, day FROM ban_wgid").fetchall()
    except sqlite3.Error:
        wgid_rows = []
    con.close()
    print("读取 bans=%d, ban_wgid=%d" % (len(bans), len(wgid_rows)))

    entries = {}
    counts = {}
    fixed = 0
    dup = 0
    rows = list(bans)
    for wgid, nick, reason, duration, day in wgid_rows:
        rows.append((nick, reason, duration, day, wgid))

    for nick, reason, duration, day, wgid in rows:
        if not nick:
            continue
        nick = nick.replace("\t", " ").replace("\r", " ").replace("\n", " ").strip()
        if not nick:
            continue
        reason2 = clean_reason(reason)
        if reason2 != (reason or "").strip():
            fixed += 1
        key = nick.casefold()
        counts[key] = counts.get(key, 0) + 1
        cand = [nick, reason2, (duration or "").strip(), (day or "").strip(), (wgid or "").strip()]
        cur = entries.get(key)
        if cur is None:
            entries[key] = cand
        else:
            dup += 1
            if (cand[3] > cur[3]) or (cand[3] == cur[3] and not cur[4] and cand[4]):
                entries[key] = cand

    items = sorted(entries.keys(), key=lambda k: (entries[k][0].casefold(), entries[k][0]))
    print("写入唯一昵称 %d（去重 %d，修正乱码 %d）" % (len(items), dup, fixed))
    days = collections.Counter(entries[k][3] for k in items)
    print("最新封禁日期:", max(days) if days else "-", " 覆盖期数:", len(days))
    print("原因分布:", collections.Counter(entries[k][1] for k in items).most_common(6))

    d = os.path.dirname(out_path)
    if d and not os.path.isdir(d):
        os.makedirs(d)
    with open(out_path, "wb") as raw:
        with gzip.GzipFile(fileobj=raw, mode="wb", compresslevel=9, mtime=0) as fh:
            fh.write("nickname\treason\tduration\tday\twgid\tcount\n".encode("utf-8"))
            buf = []
            for key in items:
                it = entries[key]
                line = "\t".join(it) + "\t" + str(counts.get(key, 1)) + "\n"
                buf.append(line)
                if len(buf) >= 4096:
                    fh.write("".join(buf).encode("utf-8"))
                    buf = []
            if buf:
                fh.write("".join(buf).encode("utf-8"))
    print("输出:", out_path, os.path.getsize(out_path), "bytes")
    return 0


if __name__ == "__main__":
    sys.exit(main())
