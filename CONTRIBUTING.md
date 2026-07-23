# 贡献指南

感谢你对 ClawModPacker 的关注！我们欢迎任何形式的贡献，包括但不限于：Bug 报告、功能建议、文档改进、代码提交。

---

## 如何贡献

### 报告 Bug

请在 [Issues](https://github.com/LyumaCia/ClawModPacker/issues) 中提交 Bug 报告，并尽量包含以下信息：

- **操作系统**（如 Windows 11、Ubuntu 22.04）
- **服务端 Java 版本**（`java -version`）
- **客户端 .NET 版本**（`dotnet --version`）
- **ClawModPacker 版本**（服务端 jar 版本 / 客户端 exe 版本）
- **复现步骤**（越详细越好）
- **日志内容**（服务端 `logs/` 目录下的日志文件、客户端 UI 日志区域内容）
- **网络环境**（本地局域网 / 公网，是否有代理或 VPN）

### 功能建议

同样在 [Issues](https://github.com/LyumaCia/ClawModPacker/issues) 中提出，请描述：

- 你希望实现的功能
- 这个功能解决什么问题
- 你设想的使用场景

### 提交代码

1. **Fork** 本仓库到你的 GitHub 账号
2. **Clone** 你的 Fork 到本地
3. 创建新分支：`git checkout -b feature/your-feature-name`
4. 编写代码，**确保编译通过**
5. 提交更改：`git commit -m "描述你的改动"`
6. 推送到你的 Fork：`git push origin feature/your-feature-name`
7. 在 GitHub 上创建 **Pull Request**

### 代码规范

- **服务端（Java）**：遵循 Google Java Style Guide，JDK 17+
- **客户端（C#）**：遵循 Microsoft C# Coding Conventions，.NET 8.0+
- 所有公共类和方法需有中文或英文注释
- Commit Message 使用中文或英文均可，但需清晰描述意图

### Pull Request 要求

- PR 标题简洁明了，描述本次改动的目的
- 在 PR 描述中说明：
  - 改动了哪些文件
  - 为什么做这些改动
  - 如何测试验证
- 确保所有已有功能不受影响
- 如有新功能，请同步更新 README

---

## 行为准则

本项目遵循 [Contributor Covenant 2.1](https://www.contributor-covenant.org/version/2/1/code_of_conduct/) 行为准则。参与贡献即表示你同意遵守该准则。

**核心原则**：尊重每一位参与者，营造包容、友善、专业的社区氛围。

---

## 开发环境搭建

### 服务端

```bash
# 要求：JDK 17+，Maven 3.8+
cd server
mvn clean package
# 产物：target/modpacker-server-2.0.0.jar
```

### 客户端

```bash
# 要求：.NET SDK 8.0+
cd client
dotnet restore
dotnet build
# 产物：bin/Debug/net8.0-windows/ModPackerClient.exe
```

### Protobuf 文件修改

修改 `packets.proto` 后，需同时重新生成服务端 Java 代码和客户端 C# 代码：

```bash
# 服务端（Maven 自动调用 protoc）
cd server && mvn generate-sources

# 客户端（Grpc.Tools 自动生成）
cd client && dotnet build
```

---

## 联系方式

- GitHub Issues：<https://github.com/LyumaCia/ClawModPacker/issues>
- 作者：[@LyumaCia](https://github.com/LyumaCia)
