using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace ModPackerClient
{
    public class DatabaseManager
    {
        private Dictionary<string, FileInfo> _records = new();
        private string _modsDir = "";
        private string _dbPath = "";

        /// <summary>
        /// 初始化本地数据库：删除旧文件，扫描目录，只记录文件名和哈希。
        /// 分块信息由服务端提供，在下载成功后写入。
        /// </summary>
        public void Initialize(string modsDir, string dbPath)
        {
            _modsDir = modsDir;
            _dbPath = dbPath;

            // ★ 每次启动删除旧的数据库文件
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
                Console.WriteLine("[DatabaseManager] 已删除旧数据库文件: " + dbPath);
            }

            // 扫描当前 mods 目录
            if (!Directory.Exists(modsDir))
            {
                Directory.CreateDirectory(modsDir);
                _records.Clear();
                Save();
                return;
            }

            var currentFiles = Directory.GetFiles(modsDir)
                .Select(Path.GetFileName)
                .Where(name => !string.IsNullOrEmpty(name))
                .ToHashSet()!;

            _records.Clear();
            foreach (var fileName in currentFiles)
            {
                if (fileName == null) continue;
                var fullPath = Path.Combine(modsDir, fileName);
                var fi = new FileInfo
                {
                    FileName = fileName,
                    Hash = ComputeSHA256(fullPath),
                    // 分块信息暂不填写，等待同步时由服务端提供
                    FileSize = 0,
                    ChunkSize = 0,
                    TotalChunks = 0,
                    LastChunkSize = 0
                };
                _records[fileName] = fi;
            }

            Save();
        }

        public List<FileInfo> GetAllRecords() => _records.Values.ToList();

        public FileInfo? GetRecordByHash(string hash)
            => _records.Values.FirstOrDefault(f => f.Hash == hash);

        public string? GetHashByFileName(string fileName)
            => _records.TryGetValue(fileName, out var fi) ? fi.Hash : null;

        public void AddOrUpdateRecord(FileInfo fi)
        {
            _records[fi.FileName] = fi;
            Save();
        }

        public void DeleteRecord(string fileName)
        {
            _records.Remove(fileName);
            Save();
        }

        public void ClearAll()
        {
            _records.Clear();
            Save();
        }

        private void Save()
        {
            var json = JsonConvert.SerializeObject(_records.Values.ToList(), Formatting.Indented);
            File.WriteAllText(_dbPath, json);
        }

        private static string ComputeSHA256(string filePath)
        {
            using var sha256 = SHA256.Create();
            using var stream = File.OpenRead(filePath);
            var hashBytes = sha256.ComputeHash(stream);
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
        }

        // ---------- 数据类 ----------
        public class FileInfo
        {
            [JsonProperty("fileName")]
            public string FileName { get; set; } = "";

            [JsonProperty("hash")]
            public string Hash { get; set; } = "";

            [JsonProperty("fileSize")]
            public ulong FileSize { get; set; }

            [JsonProperty("chunkSize")]
            public int ChunkSize { get; set; }

            [JsonProperty("totalChunks")]
            public uint TotalChunks { get; set; }

            [JsonProperty("lastChunkSize")]
            public uint LastChunkSize { get; set; }
        }
    }
}