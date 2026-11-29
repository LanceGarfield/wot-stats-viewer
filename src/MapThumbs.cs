using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace WotBanMonitor
{
    /// <summary>
    /// 内嵌地图缩略图（从游戏客户端 gui-part*.pkg 的 gui/maps/icons/map/stats/*.png 提取）。
    /// 数据格式：gzip("WOTM1" + count + [codeLen, code, dataLen, jpeg]...)。
    /// </summary>
    public static class MapThumbs
    {
        private static readonly Dictionary<string, byte[]> Data =
            new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Image> Images =
            new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private static readonly object Sync = new object();
        private static bool _loaded;

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                using (Stream s = typeof(MapThumbs).Assembly.GetManifestResourceStream("MapData.maps.bin.gz"))
                {
                    if (s == null)
                    {
                        Program.DiagLog("maps resource missing");
                        return;
                    }
                    using (GZipStream gz = new GZipStream(s, CompressionMode.Decompress))
                    using (BinaryReader br = new BinaryReader(gz))
                    {
                        byte[] magic = br.ReadBytes(5);
                        if (magic.Length != 5 || Encoding.ASCII.GetString(magic) != "WOTM1") return;
                        int n = br.ReadInt32();
                        for (int i = 0; i < n; i++)
                        {
                            int codeLen = br.ReadUInt16();
                            string code = Encoding.UTF8.GetString(br.ReadBytes(codeLen));
                            int len = br.ReadInt32();
                            Data[code] = br.ReadBytes(len);
                        }
                        Program.DiagLog("map thumbnails loaded=" + Data.Count);
                    }
                }
            }
            catch (Exception ex)
            {
                try { Program.Log("MapThumbs: " + ex.Message); }
                catch { }
            }
        }

        /// <summary>按回放里的地图代号取缩略图，取不到返回 null。</summary>
        public static Image Get(string mapCode)
        {
            if (string.IsNullOrEmpty(mapCode)) return null;
            Load();
            string key = Resolve(mapCode);
            if (key == null) return null;
            lock (Sync)
            {
                Image img;
                if (Images.TryGetValue(key, out img)) return img;
            }
            byte[] data;
            if (!Data.TryGetValue(key, out data)) return null;
            try
            {
                // MemoryStream 不做 Dispose：Image.FromStream 需要流保持打开
                MemoryStream ms = new MemoryStream(data);
                Image image = Image.FromStream(ms);
                lock (Sync) { Images[key] = image; }
                return image;
            }
            catch { return null; }
        }

        private static string Resolve(string code)
        {
            code = code.Trim();
            if (Data.ContainsKey(code)) return code;
            string cur = code;
            string[] suffixes = new string[]
            {
                "_comp7_nb", "_fortrush_26", "_ls26_1", "_sm24", "_sm25", "_nom",
                "_scc", "_hd", "_wt", "_big", "_2", "_3", "_v"
            };
            for (int guard = 0; guard < 4; guard++)
            {
                bool changed = false;
                foreach (string s in suffixes)
                {
                    if (cur.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                    {
                        cur = cur.Substring(0, cur.Length - s.Length);
                        changed = true;
                        break;
                    }
                }
                if (!changed) break;
                if (Data.ContainsKey(cur)) return cur;
            }
            return null;
        }
    }
}
