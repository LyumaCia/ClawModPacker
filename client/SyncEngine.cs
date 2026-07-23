using ModPackerClient.Protos;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ModPackerClient
{
    public class SyncEngine
    {
        private readonly NetworkManager _network;
        private readonly DatabaseManager _db;
        private readonly FileManager _fileManager;
        private readonly string _modsDir;
        private readonly string _dbPath;
        private readonly Action<string> _logCallback;
        private readonly Action<int, string> _progressCallback;
        private CancellationTokenSource? _cts;

        private const int ERR_AUTH_FAILED = 0x01;
        private const int ERR_FILE_NOT_FOUND = 0x02;
        private const int ERR_INTERNAL = 0x04;
        private const int ERR_CHUNK_CHECKSUM_FAIL = 0x03;

        public SyncEngine(
            NetworkManager network,
            DatabaseManager db,
            FileManager fileManager,
            string modsDir,
            string dbPath,
            Action<string> logCallback,
            Action<int, string> progressCallback)
        {
            _network = network;
            _db = db;
            _fileManager = fileManager;
            _modsDir = modsDir;
            _dbPath = dbPath;
            _logCallback = logCallback;
            _progressCallback = progressCallback;
        }

        public async Task ExecuteAsync(string username, string uuid)
        {
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            try
            {
                // ===== 阶段一：初始化本地数据库（CPU 密集，丢到后台线程） =====
                _logCallback("正在扫描本地 mods 目录...");
                await Task.Run(() => _db.Initialize(_modsDir, _dbPath), token).ConfigureAwait(false);
                var localFiles = _db.GetAllRecords();
                _logCallback($"本地数据库：{localFiles.Count} 个文件。");

                // ===== 阶段二：认证 =====
                _logCallback("正在认证...");
                _network.SendPacket(Packet.CreateAuthRequest(username, uuid));
                var authRespPkt = _network.ReceivePacket();
                if (authRespPkt.Type != Packet.MessageType.AuthResponse)
                    throw new Exception("认证期间收到意外响应");
                var authResp = authRespPkt.GetAuthResponse();
                if (!authResp.Success)
                    throw new Exception($"认证失败：{authResp.ErrorMsg}");
                _logCallback("认证成功。");

                // ===== 阶段三：获取文件列表 =====
                _logCallback("正在请求 Mod 列表...");
                _network.SendPacket(Packet.CreateListRequest());
                var listRespPkt = _network.ReceivePacket();
                if (listRespPkt.Type != Packet.MessageType.ListResponse)
                    throw new Exception("请求 Mod 列表时收到意外响应");
                var listResp = listRespPkt.GetListResponse();
                var serverFiles = listResp.Files.ToList();
                _logCallback($"服务器有 {serverFiles.Count} 个 Mod。");

                // ===== 阶段四：对照本地，确定需要下载的文件 =====
                var localDict = localFiles.ToDictionary(f => f.Hash, f => f);
                var serverDict = serverFiles.ToDictionary(f => f.FileHash, f => f);

                // 删除本地多余文件
                foreach (var localFile in localFiles)
                {
                    if (!serverDict.ContainsKey(localFile.Hash))
                    {
                        var path = Path.Combine(_modsDir, localFile.FileName);
                        _fileManager.DeleteFile(path);
                        _db.DeleteRecord(localFile.FileName);
                        _logCallback($"已删除过期文件：{localFile.FileName}");
                    }
                }

                // 确定需要下载的文件
                var filesToDownload = new List<Protos.FileInfo>();
                foreach (var sf in serverFiles)
                {
                    if (!localDict.TryGetValue(sf.FileHash, out var localFI) || localFI.Hash != sf.FileHash)
                    {
                        filesToDownload.Add(sf);
                    }
                }
                _logCallback($"需要下载的文件数：{filesToDownload.Count}");

                // ===== 阶段五：逐文件分块下载 =====
                int fileCompleted = 0;
                int totalFiles = filesToDownload.Count;

                foreach (var serverFile in filesToDownload)
                {
                    token.ThrowIfCancellationRequested();

                    string fileName = serverFile.FileName;
                    string fileHash = serverFile.FileHash;
                    uint totalChunks = serverFile.TotalChunks;
                    uint lastChunkSize = serverFile.LastChunkSize;
                    ulong fileSize = serverFile.FileSize;
                    int chunkSize = (int)serverFile.ChunkSize;

                    _logCallback($"开始下载：{fileName}（{fileSize} 字节，{totalChunks} 块）");

                    string tempPath = Path.Combine(_modsDir, fileName + ".tmp");

                    if (File.Exists(tempPath)) File.Delete(tempPath);

                    // 创建临时文件（预分配空间，IO 密集，丢后台）
                    await Task.Run(() => _fileManager.CreateTempFile(tempPath, fileSize), token).ConfigureAwait(false);

                    bool fileSuccess = false;
                    int fileRetries = 0;

                    while (!fileSuccess && fileRetries < 3)
                    {
                        try
                        {
                            for (int chunkIdx = 0; chunkIdx < totalChunks; chunkIdx++)
                            {
                                token.ThrowIfCancellationRequested();

                                bool chunkSuccess = false;
                                int chunkRetries = 0;

                                while (!chunkSuccess && chunkRetries < 3)
                                {
                                    _network.SendPacket(Packet.CreateFileRequest(fileHash, chunkIdx));
                                    var chunkPkt = _network.ReceivePacket();

                                    if (chunkPkt.Type == Packet.MessageType.ErrorNotification)
                                    {
                                        var err = chunkPkt.GetErrorNotification();
                                        throw new Exception($"服务器错误：{err.Description}");
                                    }

                                    if (chunkPkt.Type != Packet.MessageType.FileChunk)
                                        throw new Exception($"期望 FILE_CHUNK，收到类型 {chunkPkt.Type}");

                                    var chunk = chunkPkt.GetFileChunk();
                                    byte[] chunkData = chunk.Data.ToByteArray();

                                    // 校验 CRC32
                                    uint computedCRC = _fileManager.ComputeCRC32(chunkData);
                                    if (computedCRC != chunk.Checksum)
                                    {
                                        chunkRetries++;
                                        _logCallback($"  [块 {chunkIdx}] CRC32 校验失败（期望 {chunk.Checksum:X8}，实际 {computedCRC:X8}），重试（{chunkRetries}/3）...");
                                        _network.SendPacket(Packet.CreateErrorNotification(
                                            ERR_CHUNK_CHECKSUM_FAIL,
                                            $"chunk {chunkIdx} checksum mismatch"));
                                        continue;
                                    }

                                    // 写入临时文件
                                    long offset = (long)chunkIdx * chunkSize;
                                    await Task.Run(() => _fileManager.WriteChunk(tempPath, chunkData, offset), token)
                                        .ConfigureAwait(false);
                                    chunkSuccess = true;

                                    // 进度
                                    long receivedBytes = (chunkIdx + 1) < totalChunks
                                        ? (long)(chunkIdx + 1) * chunkSize
                                        : (long)fileSize;
                                    int overallPercent = totalFiles > 0
                                        ? (int)((fileCompleted * 100.0 + (receivedBytes * 100.0 / (double)fileSize)) / totalFiles)
                                        : 100;
                                    _progressCallback(overallPercent, $"下载 {fileName} ({chunkIdx + 1}/{totalChunks})...");
                                }

                                if (!chunkSuccess)
                                    throw new Exception($"块 {chunkIdx} 重试 3 次仍失败");
                            }

                            // 整体 SHA-256 校验（CPU 密集，丢后台）
                            string downloadedHash = await Task.Run(() => _fileManager.ComputeSHA256(tempPath), token)
                                .ConfigureAwait(false);

                            if (downloadedHash != fileHash)
                            {
                                fileRetries++;
                                if (File.Exists(tempPath)) File.Delete(tempPath);
                                _logCallback($"文件 {fileName} 整体哈希校验失败（期望 {fileHash}，实际 {downloadedHash}），重试整个文件（{fileRetries}/3）...");
                                continue;
                            }

                            // 重命名（IO 操作，丢后台）
                            string finalPath = Path.Combine(_modsDir, fileName);
                            await Task.Run(() => _fileManager.RenameFile(tempPath, finalPath), token)
                                .ConfigureAwait(false);

                            // 更新本地数据库
                            var newRecord = new DatabaseManager.FileInfo
                            {
                                FileName = fileName,
                                Hash = fileHash,
                                FileSize = fileSize,
                                ChunkSize = chunkSize,
                                TotalChunks = totalChunks,
                                LastChunkSize = lastChunkSize
                            };
                            _db.AddOrUpdateRecord(newRecord);

                            _logCallback($"下载完成：{fileName} ✓");
                            fileSuccess = true;
                        }
                        catch (Exception ex)
                        {
                            fileRetries++;
                            if (File.Exists(tempPath)) File.Delete(tempPath);
                            if (fileRetries >= 3)
                            {
                                _logCallback($"下载 {fileName} 失败（已重试 3 次）：{ex.Message}");
                                break;
                            }
                            _logCallback($"下载 {fileName} 出错：{ex.Message}，重试整个文件（{fileRetries}/3）...");
                        }
                    }

                    fileCompleted++;
                }

                _progressCallback(100, "同步完成！");
                _logCallback("全部完成！连接已关闭。");
            }
            catch (OperationCanceledException)
            {
                _logCallback("同步已被用户取消。");
            }
            catch (Exception ex)
            {
                _logCallback($"同步失败：{ex.Message}");
                throw;
            }
            finally
            {
                _network.Disconnect();
            }
        }

        public void Cancel()
        {
            _cts?.Cancel();
        }
    }
}