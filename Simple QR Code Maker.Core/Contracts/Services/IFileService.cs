using System.Text.Json.Serialization;

namespace Simple_QR_Code_Maker.Core.Contracts.Services;

/// <summary>
/// Reads and writes JSON files. Without a context, only the simple types in CoreJsonContext are
/// supported; pass the source-generated context that registers any other type.
/// </summary>
public interface IFileService
{
    T? Read<T>(string folderPath, string fileName, JsonSerializerContext? context = null);

    void Save<T>(string folderPath, string fileName, T content, JsonSerializerContext? context = null);

    void Delete(string folderPath, string? fileName);
}
