package com.modpacker.server;

import java.io.FileWriter;
import java.io.IOException;
import java.io.Writer;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.stream.Collectors;

import com.google.gson.Gson;

/**
 * 数据库管理器
 * 职责：
 *  1. 每次启动时清空并重建 mod_db.json
 *  2. 扫描 mods 目录，计算每个文件的分块信息
 *  3. 提供按 hash + chunkIndex 读取文件块的方法
 */
public class DatabaseManager {
    private Map<String, FileInfo> records; // key: fileName
    private String modsDir;
    private String dbPath;
    private int chunkSize;

    public DatabaseManager() {
        this.records = new HashMap<>();
    }

    /**
     * 初始化数据库：删除旧文件 → 扫描 mods 目录 → 重新生成
     *
     * @param modsDir   mods 目录路径
     * @param dbPath    数据库文件路径（mod_db.json）
     * @param chunkSize 分块大小（字节），当前为 96KB = 98304
     */
    public void initialize(String modsDir, String dbPath, int chunkSize, Logger logger) throws IOException {
        this.modsDir = modsDir;
        this.dbPath = dbPath;
        this.chunkSize = chunkSize;

        // ★ 每次启动删除旧的数据库文件，强制完全重建
        Path dbFilePath = Path.of(dbPath);
        if (Files.exists(dbFilePath)) {
            Files.delete(dbFilePath);
            logger.info("[DatabaseManager] 已删除旧数据库文件: " + dbPath);
        }

        Path modsPath = Path.of(modsDir);
        if (!Files.isDirectory(modsPath)) {
            throw new IOException("Mods 目录不存在: " + modsDir);
        }

        // 扫描当前目录中的所有文件
        Set<String> currentFiles = Files.list(modsPath)
                .filter(Files::isRegularFile)
                .map(p -> p.getFileName().toString())
                .collect(Collectors.toSet());

        Map<String, FileInfo> newRecords = new HashMap<>();

        for (String fileName : currentFiles) {
            String fullPath = modsDir + java.io.File.separator + fileName;
            long fileSize = Files.size(Path.of(fullPath));
            String hash = FileUtils.computeSHA256(fullPath);

            // 计算分块信息
            int totalChunks = (int) Math.ceil((double) fileSize / chunkSize);
            int lastChunkSize = (int) (fileSize % chunkSize);
            if (lastChunkSize == 0 && totalChunks > 0) {
                lastChunkSize = chunkSize;
            }

            newRecords.put(fileName, new FileInfo(
                fileName, hash, fileSize, chunkSize, totalChunks, lastChunkSize
            ));

            logger.info(String.format(
                "[DatabaseManager] 扫描文件: %s (%d 字节, %d 块, 最后块 %d 字节)",
                fileName, fileSize, totalChunks, lastChunkSize
            ));
        }

        this.records = newRecords;
        saveToFile(dbPath);
        logger.info("[DatabaseManager] 数据库重建完成，共 " + records.size() + " 个文件。");
    }

    /**
     * 获取所有文件记录
     */
    public List<FileInfo> getAllRecords() {
        return new ArrayList<>(records.values());
    }

    /**
     * 根据 hash 获取文件信息
     */
    public FileInfo getFileInfoByHash(String hash) {
        return records.values().stream()
                .filter(fi -> fi.hash.equals(hash))
                .findFirst().orElse(null);
    }

    /**
     * 根据 hash 获取文件名
     */
    public String getFileNameByHash(String hash) {
        FileInfo fi = getFileInfoByHash(hash);
        return fi != null ? fi.fileName : null;
    }

    /**
     * 读取指定文件的指定块
     *
     * @param hash       文件 SHA-256 哈希
     * @param chunkIndex 块序号（从 0 开始）
     * @return 块数据字节数组
     * @throws IOException 文件不存在、块序号越界或读取失败
     */
    public byte[] readChunk(String hash, int chunkIndex) throws IOException {
        FileInfo fi = getFileInfoByHash(hash);
        if (fi == null) {
            throw new IOException("文件不存在 (hash=" + hash + ")");
        }

        if (chunkIndex < 0 || chunkIndex >= fi.totalChunks) {
            throw new IOException("chunk_index 越界: " + chunkIndex + " / " + fi.totalChunks);
        }

        // 计算偏移量和块大小
        long offset = (long) chunkIndex * chunkSize;
        int size;
        if (chunkIndex == fi.totalChunks - 1) {
            size = fi.lastChunkSize;
        } else {
            size = chunkSize;
        }

        String filePath = modsDir + java.io.File.separator + fi.fileName;
        byte[] buffer = new byte[size];

        // 使用 RandomAccessFile 按偏移读取
        try (java.io.RandomAccessFile raf = new java.io.RandomAccessFile(filePath, "r")) {
            raf.seek(offset);
            int read = 0;
            while (read < size) {
                int r = raf.read(buffer, read, size - read);
                if (r == -1) throw new IOException("文件读取不完整");
                read += r;
            }
        }

        return buffer;
    }

    // ---------- 内部辅助 ----------

    private void saveToFile(String path) throws IOException {
        Gson gson = new Gson();
        try (Writer writer = new FileWriter(path)) {
            gson.toJson(new ArrayList<>(records.values()), writer);
        }
    }

    // ---------- 数据类 ----------
    public static class FileInfo {
        public String fileName;
        public String hash;
        public long fileSize;
        public int chunkSize;
        public int totalChunks;
        public int lastChunkSize;

        public FileInfo() {}

        public FileInfo(String fileName, String hash, long fileSize,
                       int chunkSize, int totalChunks, int lastChunkSize) {
            this.fileName = fileName;
            this.hash = hash;
            this.fileSize = fileSize;
            this.chunkSize = chunkSize;
            this.totalChunks = totalChunks;
            this.lastChunkSize = lastChunkSize;
        }
    }
}