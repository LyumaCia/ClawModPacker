using Newtonsoft.Json;
using System.IO;

namespace ModPackerClient
{
    public class Config
    {
        [JsonProperty("serverAddress")]
        public string ServerAddress { get; set; } = "play.simpfun.cn";

        [JsonProperty("serverPort")]
        public int ServerPort { get; set; } = 33770;

        [JsonProperty("modsDir")]
        public string ModsDir { get; set; } = "";

        [JsonProperty("certsDir")]
        public string CertsDir { get; set; } = "./certs";

        [JsonProperty("caCertFile")]
        public string CaCertFile { get; set; } = "ca.crt";

        [JsonProperty("username")]
        public string Username { get; set; } = "";

        [JsonProperty("uuid")]
        public string Uuid { get; set; } = "";

        // ★ 移除了 ChunkSize

        public static Config Load(string path)
        {
            if (!File.Exists(path))
            {
                var defaultConfig = new Config();
                defaultConfig.Save(path);
                return defaultConfig;
            }
            var json = File.ReadAllText(path);
            return JsonConvert.DeserializeObject<Config>(json) ?? new Config();
        }

        public void Save(string path)
        {
            var json = JsonConvert.SerializeObject(this, Formatting.Indented);
            File.WriteAllText(path, json);
        }
    }
}