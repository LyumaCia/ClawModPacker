using System;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace ModPackerClient
{
    public class NetworkManager : IDisposable
    {
        private TcpClient? _client;
        private SslStream? _sslStream;
        private string? _caCertPath;

        public void Connect(string address, int port, string caCertPath)
        {
            _caCertPath = caCertPath;

            _client = new TcpClient();
            // ★ 禁用 Nagle 算法
            _client.NoDelay = true;
            // ★ 增大缓冲区
            _client.ReceiveBufferSize = 131072; // 128KB
            _client.SendBufferSize = 131072;
            // ★ 启用 Keepalive
            _client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);

            _client.Connect(address, port);

            _sslStream = new SslStream(
                _client.GetStream(),
                false,
                ValidateServerCertificate,
                null
            )
            {
                // ★ 超时 5 分钟（分块传输中每块很小，5 分钟足够）
                ReadTimeout = 300000,
                WriteTimeout = 300000
            };

            _sslStream.AuthenticateAsClient(address);
        }

        public void Disconnect()
        {
            _sslStream?.Close();
            _client?.Close();
            _sslStream = null;
            _client = null;
        }

        public void SendPacket(Packet packet)
        {
            if (_sslStream == null) throw new InvalidOperationException("未连接到服务器");
            var data = packet.ToBytes();
            _sslStream.Write(data, 0, data.Length);
            _sslStream.Flush();
        }

        public Packet ReceivePacket()
        {
            if (_sslStream == null) throw new InvalidOperationException("未连接到服务器");

            // 读取 9 字节头部
            var header = new byte[Packet.HeaderSize];
            int offset = 0;
            while (offset < Packet.HeaderSize)
            {
                int read = _sslStream.Read(header, offset, Packet.HeaderSize - offset);
                if (read == 0) throw new EndOfStreamException("连接已关闭（读取头部）");
                offset += read;
            }

            // 解析 payload 长度（大端）
            int payloadLen = (header[5] << 24) | (header[6] << 16) | (header[7] << 8) | header[8];

            // 读取 payload
            var fullData = new byte[Packet.HeaderSize + payloadLen];
            Array.Copy(header, fullData, Packet.HeaderSize);
            offset = 0;
            while (offset < payloadLen)
            {
                int read = _sslStream.Read(fullData, Packet.HeaderSize + offset, payloadLen - offset);
                if (read == 0) throw new EndOfStreamException("连接已关闭（读取负载）");
                offset += read;
            }

            return Packet.FromBytes(fullData);
        }

        private bool ValidateServerCertificate(
            object sender,
            X509Certificate? certificate,
            X509Chain? chain,
            SslPolicyErrors sslPolicyErrors)
        {
            if (_caCertPath == null || !File.Exists(_caCertPath))
                throw new FileNotFoundException("未找到 CA 证书文件: " + _caCertPath);

            var caCert = new X509Certificate2(_caCertPath);

            using var x509Chain = new X509Chain();
            x509Chain.ChainPolicy.ExtraStore.Add(caCert);
            x509Chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            x509Chain.ChainPolicy.VerificationFlags = X509VerificationFlags.AllowUnknownCertificateAuthority;

            if (certificate == null) return false;
            var cert = new X509Certificate2(certificate);

            bool isValid = x509Chain.Build(cert);
            bool hasOurCA = false;
            foreach (var element in x509Chain.ChainElements)
            {
                if (element.Certificate.Thumbprint == caCert.Thumbprint)
                {
                    hasOurCA = true;
                    break;
                }
            }
            return isValid && hasOurCA;
        }

        public void Dispose()
        {
            Disconnect();
            _client?.Dispose();
            _sslStream?.Dispose();
        }
    }
}