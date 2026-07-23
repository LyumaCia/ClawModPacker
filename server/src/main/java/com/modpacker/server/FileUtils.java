package com.modpacker.server;

import java.io.IOException;
import java.io.InputStream;
import java.nio.file.Files;
import java.nio.file.Path;
import java.security.MessageDigest;
import java.util.zip.CRC32;

public class FileUtils {

    /**
     * 计算文件的 SHA-256 哈希（十六进制小写）
     */
    public static String computeSHA256(String filePath) throws IOException {
        try {
            MessageDigest digest = MessageDigest.getInstance("SHA-256");
            byte[] buffer = new byte[8192];
            int read;
            try (InputStream is = Files.newInputStream(Path.of(filePath))) {
                while ((read = is.read(buffer)) != -1) {
                    digest.update(buffer, 0, read);
                }
            }
            byte[] hashBytes = digest.digest();
            StringBuilder hex = new StringBuilder();
            for (byte b : hashBytes) {
                hex.append(String.format("%02x", b));
            }
            return hex.toString();
        } catch (Exception e) {
            throw new IOException("SHA-256 计算失败: " + filePath, e);
        }
    }

    /**
     * 计算字节数组的 CRC32（返回 uint32 值）
     */
    public static long computeCRC32(byte[] data) {
        CRC32 crc = new CRC32();
        crc.update(data);
        return crc.getValue(); // Java 的 CRC32 返回 long，但实际是 uint32
    }
}