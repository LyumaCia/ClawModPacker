using System;
using System.IO;
using System.Security.Cryptography;

namespace ModPackerClient
{
    public class FileManager
    {
        /// <summary>
        /// 计算文件的 SHA-256 哈希（十六进制小写）
        /// </summary>
        public string ComputeSHA256(string path)
        {
            using var sha256 = SHA256.Create();
            using var stream = File.OpenRead(path);
            var hashBytes = sha256.ComputeHash(stream);
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>
        /// 计算字节数组的 CRC32
        /// </summary>
        public uint ComputeCRC32(byte[] data)
        {
            using var crc = new Crc32();
            crc.ComputeHash(data);
            var hash = crc.Hash;
            if (hash == null) return 0;
            return BitConverter.ToUInt32(hash, 0);
        }

        /// <summary>
        /// 删除文件
        /// </summary>
        public void DeleteFile(string path)
        {
            if (File.Exists(path)) File.Delete(path);
        }

        /// <summary>
        /// 保存完整文件（非分块场景备用）
        /// </summary>
        public void SaveFile(string path, byte[] data)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllBytes(path, data);
        }

        /// <summary>
        /// 创建临时文件（下载开始时调用）
        /// </summary>
        public void CreateTempFile(string path, ulong fileSize)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            // 创建空文件
            using var fs = File.Create(path);
            // 预分配空间（可选，提升性能）
            if (fileSize > 0)
            {
                try { fs.SetLength((long)fileSize); } catch { /* 空间不足时不预分配 */ }
            }
        }

        /// <summary>
        /// 将一块数据写入临时文件的指定偏移位置
        /// </summary>
        public void WriteChunk(string tempPath, byte[] data, long offset)
        {
            using var fs = new FileStream(tempPath, FileMode.Open, FileAccess.Write, FileShare.None);
            fs.Seek(offset, SeekOrigin.Begin);
            fs.Write(data, 0, data.Length);
        }

        /// <summary>
        /// 重命名文件（下载完成后 .tmp → 正式文件名）
        /// </summary>
        public void RenameFile(string sourcePath, string destPath)
        {
            if (File.Exists(destPath))
                File.Delete(destPath);
            File.Move(sourcePath, destPath);
        }

        public bool FileExists(string path) => File.Exists(path);
    }

    /// <summary>
    /// CRC32 实现（.NET 自带 DeflateStream 不含 CRC32，需自行实现）
    /// </summary>
    public class Crc32 : HashAlgorithm
    {
        private const uint Polynomial = 0xEDB88320u;
        private static readonly uint[] Table = new uint[256];
        private uint _hash;

        static Crc32()
        {
            for (uint i = 0; i < 256; i++)
            {
                uint crc = i;
                for (int j = 0; j < 8; j++)
                {
                    if ((crc & 1) != 0)
                        crc = (crc >> 1) ^ Polynomial;
                    else
                        crc >>= 1;
                }
                Table[i] = crc;
            }
        }

        public Crc32()
        {
            HashSizeValue = 32;
            Reset();
        }

        private void Reset()
        {
            _hash = 0xFFFFFFFFu;
        }

        protected override void HashCore(byte[] array, int ibStart, int cbSize)
        {
            for (int i = ibStart; i < ibStart + cbSize; i++)
            {
                _hash = (_hash >> 8) ^ Table[(_hash ^ array[i]) & 0xFF];
            }
        }

        protected override byte[] HashFinal()
        {
            var finalHash = ~_hash;
            return BitConverter.GetBytes(finalHash);
        }

        public override void Initialize()
        {
            Reset();
        }
    }
}