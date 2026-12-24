using Simple_QR_Code_Maker.Core.Contracts.Services;
using Simple_QR_Code_Maker.Core.Helpers;
using System.Text;
using System.Text.Json.Serialization;

namespace Simple_QR_Code_Maker.Core.Services;

public class FileService : IFileService
{
    public T? Read<T>(string folderPath, string fileName, JsonSerializerContext? context = null)
    {
        string path = Path.Combine(folderPath, fileName);
        if (File.Exists(path))
        {
            string json = File.ReadAllText(path);
            return Json.ToObject<T>(json, context ?? CoreJsonContext.Default);
        }

        return default;
    }

    public void Save<T>(string folderPath, string fileName, T content, JsonSerializerContext? context = null)
    {
        if (!Directory.Exists(folderPath))
        {
            Directory.CreateDirectory(folderPath);
        }

        string fileContent = Json.Stringify(content, context ?? CoreJsonContext.Default);
        File.WriteAllText(Path.Combine(folderPath, fileName), fileContent, Encoding.UTF8);
    }

    public void Delete(string folderPath, string? fileName)
    {
        if (fileName != null && File.Exists(Path.Combine(folderPath, fileName)))
        {
            File.Delete(Path.Combine(folderPath, fileName));
        }
    }
}
