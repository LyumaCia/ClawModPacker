using Google.Protobuf;
using ModPackerClient.Protos;
using System;
using System.IO;
using System.Linq;

namespace ModPackerClient
{
    public class Packet
    {
        public const int HeaderSize = 9;
        public const uint MagicNumber = 0x4D504B50u; // "MPKP"

        public enum MessageType : byte
        {
            AuthRequest = 0x01,
            AuthResponse = 0x02,
            ListRequest = 0x03,
            ListResponse = 0x04,
            FileRequest = 0x05,
            FileChunk = 0x06,
            ErrorNotification = 0x07
        }

        public MessageType Type { get; }
        public byte[] Payload { get; }

        public Packet(MessageType type, byte[] payload)
        {
            Type = type;
            Payload = payload ?? Array.Empty<byte>();
        }

        public byte[] ToBytes()
        {
            using var ms = new MemoryStream();
            // Magic (大端)
            var magicBytes = BitConverter.GetBytes(MagicNumber);
            Array.Reverse(magicBytes);
            ms.Write(magicBytes, 0, 4);

            // MessageType
            ms.WriteByte((byte)Type);

            // Payload Length (大端)
            var lenBytes = BitConverter.GetBytes(Payload.Length);
            Array.Reverse(lenBytes);
            ms.Write(lenBytes, 0, 4);

            // Payload
            ms.Write(Payload, 0, Payload.Length);
            return ms.ToArray();
        }

        public static Packet FromBytes(byte[] data)
        {
            using var ms = new MemoryStream(data);
            var reader = new BinaryReader(ms);

            var magicBytes = reader.ReadBytes(4);
            Array.Reverse(magicBytes);
            uint magic = BitConverter.ToUInt32(magicBytes);
            if (magic != MagicNumber)
                throw new InvalidDataException($"无效魔数: 0x{magic:X8}");

            var typeByte = reader.ReadByte();
            if (!Enum.IsDefined(typeof(MessageType), typeByte))
                throw new InvalidDataException($"未知消息类型: 0x{typeByte:X2}");
            var type = (MessageType)typeByte;

            var lenBytes = reader.ReadBytes(4);
            Array.Reverse(lenBytes);
            int length = BitConverter.ToInt32(lenBytes);

            var payload = reader.ReadBytes(length);
            if (payload.Length != length)
                throw new EndOfStreamException("Payload 长度不匹配");

            return new Packet(type, payload);
        }

        // ---------- Protobuf 解析 ----------
        public AuthRequest GetAuthRequest() => AuthRequest.Parser.ParseFrom(Payload);
        public AuthResponse GetAuthResponse() => AuthResponse.Parser.ParseFrom(Payload);
        public ListRequest GetListRequest() => ListRequest.Parser.ParseFrom(Payload);
        public ListResponse GetListResponse() => ListResponse.Parser.ParseFrom(Payload);
        public FileRequest GetFileRequest() => FileRequest.Parser.ParseFrom(Payload);
        public FileChunk GetFileChunk() => FileChunk.Parser.ParseFrom(Payload);
        public ErrorNotification GetErrorNotification() => ErrorNotification.Parser.ParseFrom(Payload);

        // ---------- 工厂方法 ----------
        public static Packet CreateAuthRequest(string username, string uuid)
        {
            var req = new AuthRequest { Username = username, Uuid = uuid };
            return new Packet(MessageType.AuthRequest, req.ToByteArray());
        }

        public static Packet CreateAuthResponse(bool success, string? errorMsg)
        {
            var resp = new AuthResponse { Success = success, ErrorMsg = errorMsg ?? "" };
            return new Packet(MessageType.AuthResponse, resp.ToByteArray());
        }

        public static Packet CreateListRequest()
            => new Packet(MessageType.ListRequest, new ListRequest().ToByteArray());

        public static Packet CreateListResponse(ListResponse listResp)
            => new Packet(MessageType.ListResponse, listResp.ToByteArray());

        public static Packet CreateFileRequest(string hash, int chunkIndex)
        {
            var req = new FileRequest { FileHash = hash, ChunkIndex = (uint)chunkIndex };
            return new Packet(MessageType.FileRequest, req.ToByteArray());
        }

        public static Packet CreateFileChunk(string hash, int chunkIndex, byte[] data, uint checksum)
        {
            var chunk = new FileChunk
            {
                FileHash = hash,
                ChunkIndex = (uint)chunkIndex,
                Data = ByteString.CopyFrom(data),
                Checksum = checksum
            };
            return new Packet(MessageType.FileChunk, chunk.ToByteArray());
        }

        public static Packet CreateErrorNotification(int code, string description)
        {
            var err = new ErrorNotification { Code = (uint)code, Description = description };
            return new Packet(MessageType.ErrorNotification, err.ToByteArray());
        }
    }
}