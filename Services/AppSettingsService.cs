using System;
using System.IO;
using System.Text.Json;
using PrecisionTouchpadConfigurator.Models;

namespace PrecisionTouchpadConfigurator.Services;

public sealed record AppSettings(
    bool HasCompletedFirstRun,
    double PhysicalWidthCm,
    double PhysicalHeightCm,
    LengthUnit PreferredUnit);

/// <summary>
/// Persists first-run completion and user-configured physical touchpad dimensions.
/// </summary>
public static class AppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string DefaultSettingsPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PrecisionTouchpadConfiguratorV2",
            "settings.json");

    public static AppSettings? Load(string? filePath = null)
    {
        string path = filePath ?? DefaultSettingsPath;
        try
        {
            if (!File.Exists(path))
                return null;

            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public static bool Save(AppSettings settings, string? filePath = null)
    {
        string path = filePath ?? DefaultSettingsPath;
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(path, json);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
