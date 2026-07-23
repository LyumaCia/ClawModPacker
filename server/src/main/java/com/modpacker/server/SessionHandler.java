package com.modpacker.server;

import com.modpacker.protos.PacketProto.*;
import javax.net.ssl.SSLSocket;
import java.io.*;
import java.util.List;

public class SessionHandler implements Runnable {
    private final SSLSocket socket;
    private final Config config;
    private final Logger logger;
    private final AuthManager authManager;
    private final DatabaseManager databaseManager;

    // 错误码
    private static final int ERR_AUTH_FAILED = 0x01;
    private static final int ERR_FILE_NOT_FOUND = 0x02;
    private static final int ERR_INTERNAL = 0x04;

    public SessionHandler(SSLSocket socket, Config config, Logger logger,
                          AuthManager authManager, DatabaseManager databaseManager) {
        this.socket = socket;
        this.config = config;
        this.logger = logger;
        this.authManager = authManager;
        this.databaseManager = databaseManager;
    }

    @Override
    public void run() {
        String clientIp = socket.getInetAddress().getHostAddress();
        long sessionStart = System.currentTimeMillis();
        logger.info("会话开始: " + clientIp);

        try (InputStream in = new BufferedInputStream(socket.getInputStream(), 8192);
             OutputStream out = new BufferedOutputStream(socket.getOutputStream(), 131072)) {

            // ===== 阶段一：认证 =====
            Packet authPkt = NetworkManager.receivePacket(in);
            if (authPkt.getType() != Packet.MessageType.AUTH_REQUEST) {
                sendError(out, ERR_AUTH_FAILED, "期望 AUTH_REQUEST");
                return;
            }
            AuthRequest authReq = authPkt.getAuthRequest();
            String username = authReq.getUsername();
            String uuid = authReq.getUuid();
            logger.info("认证请求: " + username + " / " + uuid + " (" + clientIp + ")");

            if (!authManager.verifyUser(username, uuid)) {
                NetworkManager.sendPacket(out, Packet.createAuthResponse(false, "认证失败：不在白名单中"));
                logger.warn("认证失败: " + username + " (" + clientIp + ")");
                return;
            }
            NetworkManager.sendPacket(out, Packet.createAuthResponse(true, ""));
            logger.info("认证成功: " + username + " (" + clientIp + ")");

            // ===== 阶段二：文件列表 =====
            Packet listReq = NetworkManager.receivePacket(in);
            if (listReq.getType() != Packet.MessageType.LIST_REQUEST) {
                sendError(out, ERR_INTERNAL, "期望 LIST_REQUEST");
                return;
            }

            List<DatabaseManager.FileInfo> allFiles = databaseManager.getAllRecords();
            ListResponse.Builder listBuilder = ListResponse.newBuilder();
            for (DatabaseManager.FileInfo fi : allFiles) {
                listBuilder.addFiles(FileInfo.newBuilder()
                    .setFileName(fi.fileName)
                    .setFileHash(fi.hash)
                    .setFileSize(fi.fileSize)
                    .setChunkSize(fi.chunkSize)
                    .setTotalChunks(fi.totalChunks)
                    .setLastChunkSize(fi.lastChunkSize)
                    .build());
            }
            NetworkManager.sendPacket(out, Packet.createListResponse(listBuilder.build()));
            logger.info("已发送文件列表 (" + allFiles.size() + " 个文件) 给 " + clientIp);

            // ===== 阶段三：逐块传输 =====
            while (true) {
                Packet reqPkt;
                try {
                    reqPkt = NetworkManager.receivePacket(in);
                } catch (java.io.EOFException e) {
                    break; // 客户端正常关闭
                }

                if (reqPkt.getType() == Packet.MessageType.FILE_REQUEST) {
                    FileRequest freq = reqPkt.getFileRequest();
                    String reqHash = freq.getFileHash();
                    int chunkIndex = freq.getChunkIndex();

                    DatabaseManager.FileInfo fi = databaseManager.getFileInfoByHash(reqHash);
                    if (fi == null) {
                        NetworkManager.sendPacket(out, Packet.createErrorNotification(
                            ERR_FILE_NOT_FOUND, "文件不存在 (hash=" + reqHash + ")"));
                        logger.warn("请求的文件不存在: hash=" + reqHash + " (" + clientIp + ")");
                        continue;
                    }

                    if (chunkIndex < 0 || chunkIndex >= fi.totalChunks) {
                        NetworkManager.sendPacket(out, Packet.createErrorNotification(
                            ERR_INTERNAL, "chunk_index 越界: " + chunkIndex));
                        continue;
                    }

                    try {
                        byte[] chunkData = databaseManager.readChunk(reqHash, chunkIndex);
                        long crc32 = FileUtils.computeCRC32(chunkData);

                        Packet chunkPkt = Packet.createFileChunk(reqHash, chunkIndex, chunkData, crc32);
                        NetworkManager.sendPacket(out, chunkPkt);

                        // 日志（每 10 块或最后一块记录一次，避免刷屏）
                        if (chunkIndex % 10 == 0 || chunkIndex == fi.totalChunks - 1) {
                            logger.info("发送块 [" + fi.fileName + "] " +
                                (chunkIndex + 1) + "/" + fi.totalChunks +
                                " (" + chunkData.length + " 字节, CRC=" + Long.toHexString(crc32) + ")");
                        }

                    } catch (IOException e) {
                        NetworkManager.sendPacket(out, Packet.createErrorNotification(
                            ERR_INTERNAL, "读取文件块失败: " + e.getMessage()));
                        logger.error("读取块失败: " + fi.fileName + "[" + chunkIndex + "]: " + e.getMessage());
                    }

                } else if (reqPkt.getType() == Packet.MessageType.ERROR_NOTIFICATION) {
                    ErrorNotification err = reqPkt.getErrorNotification();
                    logger.warn("客户端错误报告 (" + clientIp + "): code=" + err.getCode() + " msg=" + err.getDescription());
                    // 客户端报告校验失败，不特殊处理，等待客户端重发 FILE_REQUEST
                } else {
                    sendError(out, ERR_INTERNAL, "意外消息类型: " + reqPkt.getType());
                    break;
                }
            }

            long elapsed = System.currentTimeMillis() - sessionStart;
            logger.info("会话结束: " + clientIp + ", 耗时 " + elapsed + "ms");

        } catch (Exception e) {
            logger.error("会话异常 (" + clientIp + "): " + e.getMessage());
        } finally {
            try { socket.close(); } catch (IOException ignored) {}
        }
    }

    private void sendError(OutputStream out, int code, String msg) throws IOException {
        NetworkManager.sendPacket(out, Packet.createErrorNotification(code, msg));
        logger.warn("发送错误通知: code=" + code + " msg=" + msg);
    }
}