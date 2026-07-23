package com.modpacker.server;

import java.io.IOException;
import java.net.InetSocketAddress;
import java.nio.ByteBuffer;
import java.security.KeyStore;          // ★ 新增导入
import java.security.SecureRandom;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

import javax.net.ssl.KeyManagerFactory;
import javax.net.ssl.SSLContext;
import javax.net.ssl.SSLServerSocket;
import javax.net.ssl.SSLServerSocketFactory;
import javax.net.ssl.SSLSocket;
import javax.net.ssl.TrustManagerFactory;

public class NetworkManager {
    private SSLServerSocket serverSocket;
    private ExecutorService threadPool;
    private volatile boolean running;

    public NetworkManager() {}

    public void start(Config config, Logger logger, AuthManager authManager,
                      DatabaseManager databaseManager, FileUtils fileUtils) throws Exception {
        this.running = true;

        SSLContext sslContext = createSSLContext(config);

        SSLServerSocketFactory factory = sslContext.getServerSocketFactory();
        serverSocket = (SSLServerSocket) factory.createServerSocket();
        serverSocket.setReuseAddress(true);
        serverSocket.setReceiveBufferSize(65536);
        serverSocket.bind(new InetSocketAddress(config.getListenPort()));
        serverSocket.setNeedClientAuth(false);

        threadPool = Executors.newFixedThreadPool(config.getMaxConnections());

        logger.info("服务器监听端口 " + config.getListenPort() + "，最大并发连接数 " + config.getMaxConnections());

        new Thread(() -> {
            while (running) {
                try {
                    SSLSocket clientSocket = (SSLSocket) serverSocket.accept();
                    clientSocket.setSoTimeout(config.getConnectionTimeout() * 1000);
                    clientSocket.setTcpNoDelay(true);
                    clientSocket.setKeepAlive(true);

                    String clientIp = clientSocket.getInetAddress().getHostAddress();
                    logger.info("新连接来自 " + clientIp);

                    threadPool.submit(new SessionHandler(
                        clientSocket, config, logger, authManager, databaseManager));
                } catch (IOException e) {
                    if (running) {
                        logger.error("接受连接失败: " + e.getMessage());
                    }
                }
            }
        }, "accept-thread").start();
    }

    public void stop() {
        running = false;
        threadPool.shutdownNow();
        try {
            if (serverSocket != null && !serverSocket.isClosed()) {
                serverSocket.close();
            }
        } catch (IOException ignored) {}
    }

    private SSLContext createSSLContext(Config config) throws Exception {
        String keystorePath = config.getCertsDir() + java.io.File.separator + config.getKeystoreFile();
        String password = config.getKeystorePassword();

        KeyStore ks = KeyStore.getInstance("PKCS12");
        try (java.io.FileInputStream fis = new java.io.FileInputStream(keystorePath)) {
            ks.load(fis, password.toCharArray());
        }

        KeyManagerFactory kmf = KeyManagerFactory.getInstance(KeyManagerFactory.getDefaultAlgorithm());
        kmf.init(ks, password.toCharArray());

        TrustManagerFactory tmf = TrustManagerFactory.getInstance(TrustManagerFactory.getDefaultAlgorithm());
        tmf.init(ks);

        SSLContext sslContext = SSLContext.getInstance("TLSv1.3");
        sslContext.init(kmf.getKeyManagers(), tmf.getTrustManagers(), new SecureRandom());
        return sslContext;
    }

    // ---------- 静态工具：收发报文 ----------

    public static Packet receivePacket(java.io.InputStream in) throws IOException {
        byte[] header = new byte[Packet.HEADER_SIZE];
        int read = 0;
        while (read < Packet.HEADER_SIZE) {
            int r = in.read(header, read, Packet.HEADER_SIZE - read);
            if (r == -1) throw new java.io.EOFException("连接关闭（读取头部）");
            read += r;
        }

        ByteBuffer buf = ByteBuffer.wrap(header).order(java.nio.ByteOrder.BIG_ENDIAN);
        int magic = buf.getInt();
        if (magic != Packet.MAGIC) {
            throw new IOException("无效魔数: " + Integer.toHexString(magic));
        }
        byte typeByte = buf.get();
        int payloadLength = buf.getInt();

        byte[] payload = new byte[payloadLength];
        read = 0;
        while (read < payloadLength) {
            int r = in.read(payload, read, payloadLength - read);
            if (r == -1) throw new java.io.EOFException("连接关闭（读取负载）");
            read += r;
        }

        return new Packet(Packet.MessageType.fromByte(typeByte), payload);
    }

    public static void sendPacket(java.io.OutputStream out, Packet packet) throws IOException {
        byte[] data = packet.toBytes();
        out.write(data);
        out.flush();
    }
}