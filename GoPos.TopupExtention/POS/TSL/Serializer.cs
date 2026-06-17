using System.IO;
using System.Text.Json;
using EzTopup.Ecr.Client.Objects;

namespace EzTopup.Ecr.Client.API
{
    public class Serializer
    {
        public void SerializeConfig(string filePath, ConfigObject config)
        {
            var options = new JsonSerializerOptions { WriteIndented = true };
            string jsonString = JsonSerializer.Serialize(config, options);
            File.WriteAllText(filePath, jsonString);
        }

        public ConfigObject DeSerializeConfig(string filePath)
        {
            string jsonString = File.ReadAllText(filePath);
            return JsonSerializer.Deserialize<ConfigObject>(jsonString);
        }
    }
}