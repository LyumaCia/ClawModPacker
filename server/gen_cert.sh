#!/bin/bash
# 生成 CA 和服务端证书
OUTPUT_DIR="${1:-./certs}"
mkdir -p "$OUTPUT_DIR"
cd "$OUTPUT_DIR"

echo "=== 生成 CA 私钥和证书 ==="
openssl genrsa -out ca.key 4096
openssl req -new -x509 -days 3650 -key ca.key -out ca.crt -subj "/CN=ModPackCA"

echo "=== 生成服务端私钥和 CSR ==="
openssl genrsa -out server.key 2048
openssl req -new -key server.key -out server.csr -subj "/CN=play.simpfun.cn"

echo "=== 使用 CA 签署服务端证书 ==="
openssl x509 -req -days 3650 -in server.csr -CA ca.crt -CAkey ca.key -CAcreateserial -out server.crt

echo "=== 导出 PKCS12 密钥库 ==="
openssl pkcs12 -export -in server.crt -inkey server.key -out server.p12 -password pass:changeit

echo "=== 清理临时文件 ==="
rm -f server.csr server.key server.crt ca.srl

echo "=== 完成 ==="
ls -la