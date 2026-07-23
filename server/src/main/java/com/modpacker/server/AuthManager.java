package com.modpacker.server;

import java.io.FileReader;
import java.io.IOException;
import java.lang.reflect.Type;
import java.util.HashSet;
import java.util.List;
import java.util.Set;

import com.google.gson.Gson;
import com.google.gson.reflect.TypeToken;

public class AuthManager {
    private Set<String> whitelistEntries; // "username:uuid" 小写

    public AuthManager() {
        this.whitelistEntries = new HashSet<>();
    }

    /**
     * 加载 Minecraft 原版 whitelist.json（JSON 数组）
     */
    public void loadWhitelist(String path) throws IOException {
        Gson gson = new Gson();
        try (FileReader reader = new FileReader(path)) {
            Type listType = new TypeToken<List<WhitelistEntry>>(){}.getType();
            List<WhitelistEntry> entries = gson.fromJson(reader, listType);
            if (entries == null) {
                throw new IOException("白名单文件为空或格式无效: " + path);
            }
            whitelistEntries.clear();
            for (WhitelistEntry entry : entries) {
                whitelistEntries.add((entry.name.toLowerCase() + ":" + entry.uuid.toLowerCase()));
            }
            // 额外日志
            System.out.println("[AuthManager] 已加载 " + whitelistEntries.size() + " 条白名单记录。");
        }
    }

    public boolean verifyUser(String username, String uuid) {
        String key = (username.toLowerCase() + ":" + uuid.toLowerCase());
        return whitelistEntries.contains(key);
    }

    private static class WhitelistEntry {
        String name;
        String uuid;
    }
}