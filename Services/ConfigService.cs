using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using MediaSorter.Models;

namespace MediaSorter.Services;

public static class ConfigService
{
    private const string ConfigFileName = "settings.json";

    public static async Task<(bool MissingConfig, List<CategorySortConfig> Configs)> LoadConfigAsync(string directoryPath)
    {
        var configFilePath = Path.Combine(directoryPath, ConfigFileName);
        
        if (!File.Exists(configFilePath))
        {
            return (true, new List<CategorySortConfig>());
        }

        try
        {
            var json = await File.ReadAllTextAsync(configFilePath);
            var result = JsonSerializer.Deserialize<List<CategorySortConfig>>(json);
            return (false, result ?? new List<CategorySortConfig>());
        }
        catch (Exception ex)
        {
            // In a real app we'd log this, but for now we just return empty
            Console.WriteLine($"Error loading config: {ex.Message}");
            return (false, new List<CategorySortConfig>());
        }
    }
}
