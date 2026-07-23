package com.modpacker.server;

import com.modpacker.protos.PacketProto.*;
import com.google.protobuf.InvalidProtocolBufferException;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;

public class Packet {
    public static final int HEADER_SIZE = 9;
    public static final int MAGIC = 0x4D504B50; // "MPKP"

    public enum MessageType {
        AUTH_REQUEST(0x01),
        AUTH_RESPONSE(0x02),
        LIST_REQUEST(0x03),
        LIST_RESPONSE(0x04),
        FILE_REQUEST(0x05),
        FILE_CHUNK(0x06),
        ERROR_NOTIFICATION(0x07);

        private final byte code;
        MessageType(int code) { this.code = (byte) code; }
        public byte getCode() { return code; }

        public static MessageType fromByte(byte b) {
            for (MessageType t : values()) {
                if (t.code == b) return t;
            }
            throw new IllegalArgumentException("未知消息类型: " + (b & 0xFF));
        }
    }

    private final MessageType type;
    private final byte[] payload;

    public Packet(MessageType type, byte[] payload) {
        this.type = type;
        this.payload = payload != null ? payload : new byte[0];
    }

    public MessageType getType() { return type; }
    public byte[] getPayload() { return payload; }

    // ---------- 序列化 ----------

    public byte[] toBytes() {
        ByteBuffer buf = ByteBuffer.allocate(HEADER_SIZE + payload.length);
        buf.order(ByteOrder.BIG_ENDIAN);
        buf.putInt(MAGIC);
        buf.put(type.getCode());
        buf.putInt(payload.length);
        buf.put(payload);
        return buf.array();
    }

    public static Packet fromBytes(byte[] data) {
        ByteBuffer buf = ByteBuffer.wrap(data).order(ByteOrder.BIG_ENDIAN);
        int magic = buf.getInt();
        if (magic != MAGIC) throw new IllegalArgumentException("无效魔数: " + Integer.toHexString(magic));
        byte typeByte = buf.get();
        MessageType type = MessageType.fromByte(typeByte);
        int length = buf.getInt();
        byte[] payload = new byte[length];
        buf.get(payload);
        return new Packet(type, payload);
    }

    // ---------- Protobuf 解析 ----------

    public AuthRequest getAuthRequest() {
        try { return AuthRequest.parseFrom(payload); } catch (InvalidProtocolBufferException e) { throw new RuntimeException(e); }
    }
    public AuthResponse getAuthResponse() {
        try { return AuthResponse.parseFrom(payload); } catch (InvalidProtocolBufferException e) { throw new RuntimeException(e); }
    }
    public ListRequest getListRequest() {
        try { return ListRequest.parseFrom(payload); } catch (InvalidProtocolBufferException e) { throw new RuntimeException(e); }
    }
    public ListResponse getListResponse() {
        try { return ListResponse.parseFrom(payload); } catch (InvalidProtocolBufferException e) { throw new RuntimeException(e); }
    }
    public FileRequest getFileRequest() {
        try { return FileRequest.parseFrom(payload); } catch (InvalidProtocolBufferException e) { throw new RuntimeException(e); }
    }
    public FileChunk getFileChunk() {
        try { return FileChunk.parseFrom(payload); } catch (InvalidProtocolBufferException e) { throw new RuntimeException(e); }
    }
    public ErrorNotification getErrorNotification() {
        try { return ErrorNotification.parseFrom(payload); } catch (InvalidProtocolBufferException e) { throw new RuntimeException(e); }
    }

    // ---------- 工厂方法 ----------

    public static Packet createAuthRequest(String username, String uuid) {
        return new Packet(MessageType.AUTH_REQUEST,
            AuthRequest.newBuilder().setUsername(username).setUuid(uuid).build().toByteArray());
    }

    public static Packet createAuthResponse(boolean success, String errorMsg) {
        return new Packet(MessageType.AUTH_RESPONSE,
            AuthResponse.newBuilder().setSuccess(success).setErrorMsg(errorMsg != null ? errorMsg : "").build().toByteArray());
    }

    public static Packet createListRequest() {
        return new Packet(MessageType.LIST_REQUEST, ListRequest.getDefaultInstance().toByteArray());
    }

    public static Packet createListResponse(ListResponse listResp) {
        return new Packet(MessageType.LIST_RESPONSE, listResp.toByteArray());
    }

    public static Packet createFileRequest(String hash, int chunkIndex) {
        return new Packet(MessageType.FILE_REQUEST,
            FileRequest.newBuilder().setFileHash(hash).setChunkIndex(chunkIndex).build().toByteArray());
    }

    public static Packet createFileChunk(String hash, int chunkIndex, byte[] data, long checksum) {
        return new Packet(MessageType.FILE_CHUNK,
            FileChunk.newBuilder()
                .setFileHash(hash)
                .setChunkIndex(chunkIndex)
                .setData(com.google.protobuf.ByteString.copyFrom(data))
                .setChecksum((int) checksum) // CRC32 是 uint32
                .build().toByteArray());
    }

    public static Packet createErrorNotification(int code, String description) {
        return new Packet(MessageType.ERROR_NOTIFICATION,
            ErrorNotification.newBuilder().setCode(code).setDescription(description != null ? description : "").build().toByteArray());
    }
}