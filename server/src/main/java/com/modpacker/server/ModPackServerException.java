package com.modpacker.server;

public class ModPackServerException extends Exception {
    public ModPackServerException(String message) { super(message); }
    public ModPackServerException(String message, Throwable cause) { super(message, cause); }
}