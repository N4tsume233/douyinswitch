using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DouyinSwitch
{
    static class DownloadBatch
    {
        const int MaxBytes = 1024 * 1024;
        const int MaxFiles = 32;

        public static bool Supported(string[] paths)
        {
            return paths != null && paths.Length > 0 && paths.Length <= MaxFiles &&
                paths.All(p => !string.IsNullOrEmpty(p) && p.EndsWith(".txt", StringComparison.OrdinalIgnoreCase));
        }

        static string ReadText(string path, ref int remaining)
        {
            byte[] bytes;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                if (stream.Length > remaining)
                    throw new InvalidDataException("本次导入的 TXT 合计超过 1 MB，请拆分后再试。");
                int size = (int)stream.Length;
                remaining -= size;
                bytes = new byte[size];
                for (int offset = 0; offset < size;) {
                    int read = stream.Read(bytes, offset, size - offset);
                    if (read == 0) throw new IOException("读取时文件已改变，请重新导入。");
                    offset += read;
                }
            }
            using (var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true), true)) {
                try { return reader.ReadToEnd(); }
                catch (DecoderFallbackException) {
                    return Encoding.GetEncoding("GB18030").GetString(bytes);
                }
            }
        }

        // Import is a preview. Keep only supported work URLs and do not start a download.
        public static string Import(string[] paths, string existing, int capacity, out int added)
        {
            if (!Supported(paths)) throw new InvalidDataException("请一次选择 1 至 32 个 TXT 文件。");
            var seen = new HashSet<string>(ShareLinks.Extract(existing).Select(u => u.AbsoluteUri));
            var output = new StringBuilder(existing);
            int remaining = MaxBytes;
            added = 0;
            foreach (var path in paths) {
                foreach (var uri in ShareLinks.Extract(ReadText(path, ref remaining))) {
                    if (!seen.Add(uri.AbsoluteUri)) continue;
                    if (output.Length != 0 && output[output.Length - 1] != '\n') output.AppendLine();
                    output.Append(uri.AbsoluteUri);
                    if (output.Length > capacity)
                        throw new InvalidDataException("链接太多，输入框空间不足。请分批导入。");
                    added++;
                }
            }
            return output.ToString();
        }

        public static bool Matches(DownloadItem item, string query)
        {
            if (string.IsNullOrEmpty(query)) return true;
            return item.Url.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (!string.IsNullOrEmpty(item.FileName) &&
                    Path.GetFileName(item.FileName).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public static void WriteLinks(string path, string[] links)
        {
            File.WriteAllLines(path,links,new UTF8Encoding(true));
        }

        public static string[] FailedLinks(IEnumerable<DownloadItem> items)
        {
            return items.Where(i => i.State == DownloadState.Failed)
                .Select(i => ShareLinks.Parse(i.Url)).Where(u => u != null)
                .Select(u => u.AbsoluteUri).Distinct().ToArray();
        }
    }
}
