using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace DouyinSwitch
{
    static class LoginVault
    {
        const int ChunkSize = 1024 * 1024;
        const int Format = 0x31565344;
        public static readonly object Gate = new object();
        static readonly HashSet<string> tracked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static string Archive(string profile) { return profile + ".dslogin"; }
        public static bool Exists(string profile) { return Directory.Exists(profile) || File.Exists(Archive(profile)); }

        public static void Track(string profile)
        {
            lock (Gate) tracked.Add(profile);
        }

        public static bool ProtectClosedProfiles()
        {
            lock (Gate) {
                if (tracked.Count == 0) return true;
                var running = ClientProfiles.RunningProfiles();
                foreach (var profile in tracked.ToArray()) {
                    if (running.Contains(profile)) continue;
                    Seal(profile);
                    tracked.Remove(profile);
                }
                return tracked.Count == 0;
            }
        }

        public static void Forget(IEnumerable<string> paths)
        {
            lock (Gate) {
                var profiles = paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                var running = ClientProfiles.RunningProfiles();
                if (profiles.Any(running.Contains))
                    throw new InvalidOperationException("请先关闭此账号的抖音和创作者中心窗口，再忘记登录。");
                foreach (var profile in profiles) {
                    DeleteProfile(profile);
                    DeleteProfile(profile + ".restore");
                    DeleteProfile(profile + ".sealed");
                    File.Delete(Archive(profile));
                    File.Delete(Archive(profile) + ".tmp");
                    tracked.Remove(profile);
                }
            }
        }

        public static void Seal(string profile)
        {
            DeleteProfile(profile + ".sealed");
            DeleteProfile(profile + ".restore");
            if (!Directory.Exists(profile)) return;
            var destination = Archive(profile);
            var temporary = destination + ".tmp";
            try {
                using (var output = new BinaryWriter(new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))) {
                    output.Write(Format);
                    var nonce = new byte[16];
                    using (var random = RandomNumberGenerator.Create()) random.GetBytes(nonce);
                    output.Write(nonce);
                    var stream = new ProtectedBlocks(profile, nonce);
                    var buffer = new byte[ChunkSize];
                    foreach (var file in Files(profile)) {
                        using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                            using (var header = new MemoryStream()) {
                                using (var data = new BinaryWriter(header, Encoding.UTF8, true)) {
                                    data.Write(file.Substring(profile.Length + 1));
                                    data.Write(input.Length);
                                }
                                stream.Write(output, header.ToArray());
                            }
                            long remaining = input.Length;
                            while (remaining > 0) {
                                int length = (int)Math.Min(remaining, buffer.Length);
                                ReadExact(input, buffer, length);
                                var chunk = length == buffer.Length ? buffer : buffer.Take(length).ToArray();
                                stream.Write(output, chunk);
                                remaining -= length;
                            }
                        }
                    }
                    stream.Write(output, new byte[0]);
                    output.Flush();
                    ((FileStream)output.BaseStream).Flush(true);
                }
                if (File.Exists(destination)) File.Replace(temporary, destination, null);
                else File.Move(temporary, destination);
                Directory.Move(profile, profile + ".sealed");
                DeleteProfile(profile + ".sealed");
            } finally {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        public static void Restore(string profile)
        {
            if (Directory.Exists(profile) || !File.Exists(Archive(profile))) return;
            var working = profile + ".restore";
            DeleteProfile(working);
            Directory.CreateDirectory(working);
            try {
                using (var input = new BinaryReader(File.OpenRead(Archive(profile)))) {
                    if (input.ReadInt32() != Format) throw new InvalidDataException("无法识别登录存档。");
                    var nonce = input.ReadBytes(16);
                    if (nonce.Length != 16) throw new EndOfStreamException();
                    var stream = new ProtectedBlocks(profile, nonce);
                    while (true) {
                        var header = stream.Read(input);
                        if (header.Length == 0) break;
                        using (var data = new BinaryReader(new MemoryStream(header, false))) {
                            var relative = data.ReadString();
                            var length = data.ReadInt64();
                            var file = Path.GetFullPath(Path.Combine(working, relative));
                            if (Path.IsPathRooted(relative) || !file.StartsWith(working + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                                relative.IndexOf(':') >= 0 || length < 0)
                                throw new InvalidDataException("登录存档包含无效路径。");
                            Directory.CreateDirectory(Path.GetDirectoryName(file));
                            using (var output = new FileStream(file, FileMode.CreateNew)) {
                                while (length > 0) {
                                    var chunk = stream.Read(input);
                                    if (chunk.Length != Math.Min(length, ChunkSize)) throw new InvalidDataException("登录存档数据不完整。");
                                    output.Write(chunk, 0, chunk.Length);
                                    length -= chunk.Length;
                                }
                            }
                        }
                    }
                    if (input.BaseStream.Position != input.BaseStream.Length) throw new InvalidDataException("登录存档包含多余数据。");
                }
                Directory.Move(working, profile);
            } finally { DeleteProfile(working); }
        }

        static void ReadExact(Stream input, byte[] buffer, int count)
        {
            int offset = 0;
            while (offset < count) {
                int read = input.Read(buffer, offset, count - offset);
                if (read == 0) throw new EndOfStreamException();
                offset += read;
            }
        }

        static IEnumerable<string> Files(string directory)
        {
            CheckDirectory(directory);
            foreach (var file in Directory.EnumerateFiles(directory)) {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("登录配置包含链接，无法安全加密。");
                yield return file;
            }
            foreach (var child in Directory.EnumerateDirectories(directory))
                foreach (var file in Files(child)) yield return file;
        }

        static void CheckDirectory(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("登录目录包含重解析点，操作已停止。");
        }

        static void DeleteProfile(string path)
        {
            if (!Directory.Exists(path)) return;
            CheckDirectory(path);
            Directory.Delete(path, true);
        }

        sealed class ProtectedBlocks
        {
            readonly byte[] entropy;
            int index;

            public ProtectedBlocks(string profile, byte[] nonce)
            {
                using (var hash = SHA256.Create()) {
                    entropy = new byte[52];
                    hash.ComputeHash(Encoding.UTF8.GetBytes(profile.ToUpperInvariant())).CopyTo(entropy, 0);
                    nonce.CopyTo(entropy, 32);
                }
            }

            byte[] Next()
            {
                BitConverter.GetBytes(checked(index++)).CopyTo(entropy, 48);
                return entropy;
            }

            public void Write(BinaryWriter output, byte[] bytes)
            {
                var encrypted = ProtectedData.Protect(bytes, Next(), DataProtectionScope.CurrentUser);
                output.Write(encrypted.Length);
                output.Write(encrypted);
            }

            public byte[] Read(BinaryReader input)
            {
                var length = input.ReadInt32();
                if (length <= 0 || length > ChunkSize + 16384) throw new InvalidDataException("登录存档块长度无效。");
                var bytes = input.ReadBytes(length);
                if (bytes.Length != length) throw new EndOfStreamException();
                return ProtectedData.Unprotect(bytes, Next(), DataProtectionScope.CurrentUser);
            }
        }
    }
}
