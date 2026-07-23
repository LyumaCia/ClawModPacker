package com.modpacker.server;

import java.io.FileWriter;
import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.format.DateTimeFormatter;
import java.util.concurrent.locks.ReentrantLock;

public class Logger {
    private String logDirectory;
    private FileWriter currentWriter;
    private LocalDate currentDate;
    private final ReentrantLock lock = new ReentrantLock();
    private static final DateTimeFormatter TS_FMT = DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm:ss.SSS");

    public void setLogDirectory(String dir) throws IOException {
        this.logDirectory = dir;
        Path dirPath = Path.of(dir);
        if (!Files.exists(dirPath)) {
            Files.createDirectories(dirPath);
        }
        rotateIfNeeded();
    }

    private void rotateIfNeeded() throws IOException {
        lock.lock();
        try {
            LocalDate today = LocalDate.now();
            if (currentWriter != null && today.equals(currentDate)) return;

            if (currentWriter != null) {
                currentWriter.close();
            }
            currentDate = today;
            String fileName = "modpacker-" + currentDate.format(DateTimeFormatter.ISO_LOCAL_DATE) + ".log";
            Path filePath = Path.of(logDirectory, fileName);
            currentWriter = new FileWriter(filePath.toFile(), true);
        } finally {
            lock.unlock();
        }
    }

    private void log(String level, String msg) {
        try {
            rotateIfNeeded();
            lock.lock();
            try {
                String ts = LocalDateTime.now().format(TS_FMT);
                currentWriter.write(String.format("[%s] [%s] %s%n", ts, level, msg));
                System.out.printf(String.format("[ClawModPacker] [%s] [%s] %s%n", ts, level, msg));
                currentWriter.flush();
            } finally {
                lock.unlock();
            }
        } catch (IOException e) {
            System.err.println("日志错误: " + e.getMessage());
        }
    }

    public void info(String msg) { log("INFO", msg); }
    public void warn(String msg) { log("WARN", msg); }
    public void error(String msg) { log("ERROR", msg); }
}