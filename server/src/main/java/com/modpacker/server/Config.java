package com.modpacker.server;

import java.io.FileReader;
import java.io.FileWriter;
import java.io.IOException;

import com.google.gson.Gson;
import com.google.gson.annotations.SerializedName;

public class Config {
    @SerializedName("listenPort")
    private int listenPort = 33770;

    @SerializedName("whitelistPath")
    private String whitelistPath = "/home/container/whitelist.json";

    @SerializedName("modsDir")
    private String modsDir = "/home/container/modpacker/mods";

    @SerializedName("dbPath")
    private String dbPath = "/home/container/modpacker/mod_db.json";

    @SerializedName("logPath")
    private String logPath = "/home/container/modpacker/logs/";

    @SerializedName("certsDir")
    private String certsDir = "/home/container/modpacker/certs";

    @SerializedName("keystoreFile")
    private String keystoreFile = "server.p12";

    @SerializedName("keystorePassword")
    private String keystorePassword = "changeit";

    @SerializedName("connectionTimeout")
    private int connectionTimeout = 300; // 秒

    @SerializedName("chunkSize")
    private int chunkSize = 131072; // 128 KB

    @SerializedName("maxConnections")
    private int maxConnections = 5;

    // Getters
    public int getListenPort() { return listenPort; }
    public String getWhitelistPath() { return whitelistPath; }
    public String getModsDir() { return modsDir; }
    public String getDbPath() { return dbPath; }
    public String getLogPath() { return logPath; }
    public String getCertsDir() { return certsDir; }
    public String getKeystoreFile() { return keystoreFile; }
    public String getKeystorePassword() { return keystorePassword; }
    public int getConnectionTimeout() { return connectionTimeout; }
    public int getChunkSize() { return chunkSize; }
    public int getMaxConnections() { return maxConnections; }

    public static Config load(String path) throws IOException {
        Gson gson = new Gson();
        try (FileReader reader = new FileReader(path)) {
            return gson.fromJson(reader, Config.class);
        }
    }

    public void save(String path) throws IOException {
        Gson gson = new Gson();
        try (FileWriter writer = new FileWriter(path)) {
            gson.toJson(this, writer);
        }
    }
}