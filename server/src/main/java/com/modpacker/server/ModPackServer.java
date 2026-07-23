package com.modpacker.server;

public class ModPackServer {
    private Config config;
    private Logger logger;
    private NetworkManager networkManager;
    private AuthManager authManager;
    private DatabaseManager databaseManager;
    private FileUtils fileUtils;

    public ModPackServer() {
        this.config = null;
        this.logger = new Logger();
        this.networkManager = new NetworkManager();
        this.authManager = new AuthManager();
        this.databaseManager = new DatabaseManager();
        this.fileUtils = new FileUtils();
    }

    public void start(String configPath) {
        try {
            // 1. 加载配置
            config = Config.load(configPath);
            logger.setLogDirectory(config.getLogPath());
            logger.info("配置已加载。监听端口: " + config.getListenPort());

            // 2. 初始化白名单
            authManager.loadWhitelist(config.getWhitelistPath());
            logger.info("白名单已加载。");

            // 3. 初始化数据库（扫描 mods 目录，计算分块信息）
            databaseManager.initialize(config.getModsDir(), config.getDbPath(), config.getChunkSize(), logger);
            logger.info("Mod 数据库已初始化，共 " + databaseManager.getAllRecords().size() + " 个文件。");

            // 4. 启动网络监听
            networkManager.start(config, logger, authManager, databaseManager, fileUtils);
            logger.info("服务器已启动，等待客户端连接...");

        } catch (Exception e) {
            if (logger != null) {
                logger.error("服务器启动失败: " + e.getMessage());
            } else {
                System.err.println("致命错误: " + e.getMessage());
            }
            System.exit(1);
        }
    }

    public void stop() {
        networkManager.stop();
        logger.info("服务器已停止。");
    }

    public static void main(String[] args) {
        String configPath = args.length > 0 ? args[0] : "config.json";
        ModPackServer server = new ModPackServer();
        Runtime.getRuntime().addShutdownHook(new Thread(server::stop));
        server.start(configPath);
    }
}