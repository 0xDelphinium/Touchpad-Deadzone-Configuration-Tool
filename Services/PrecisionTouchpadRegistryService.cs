using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;
using PrecisionTouchpadConfigurator.Models;

namespace PrecisionTouchpadConfigurator.Services;

public sealed record RegistryOperationResult(
    bool Success,
    bool CancelledByUser,
    string Message);

/// <summary>
/// Reads, writes, resets, and exports Windows Precision TouchPad SuperCurtain* registry settings.
/// </summary>
public static class PrecisionTouchpadRegistryService
{
    public const string RegistrySubKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\PrecisionTouchPad";
    public const string FullRegistryPath = @"HKEY_LOCAL_MACHINE\" + RegistrySubKeyPath;

    public const string LeftValueName = "SuperCurtainLeft";
    public const string RightValueName = "SuperCurtainRight";
    public const string TopValueName = "SuperCurtainTop";
    public const string BottomValueName = "SuperCurtainBottom";

    private static readonly string[] AllValueNames =
    [
        LeftValueName,
        RightValueName,
        TopValueName,
        BottomValueName
    ];

    public static bool IsAdministrator()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        WindowsPrincipal principal = new(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static RegistryCurtainState ReadCurrentValues()
    {
        using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey? subKey = baseKey.OpenSubKey(RegistrySubKeyPath, writable: false);
        if (subKey is null)
        {
            return new RegistryCurtainState(false, null, null, null, null);
        }

        return new RegistryCurtainState(
            KeyExists: true,
            Left: ReadDword(subKey, LeftValueName),
            Right: ReadDword(subKey, RightValueName),
            Top: ReadDword(subKey, TopValueName),
            Bottom: ReadDword(subKey, BottomValueName));
    }

    public static void ApplyDirect(HimetricCurtainValues values)
    {
        using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey subKey = baseKey.CreateSubKey(RegistrySubKeyPath, writable: true)
            ?? throw new InvalidOperationException($"Unable to open or create registry key '{FullRegistryPath}'.");

        subKey.SetValue(LeftValueName, unchecked((int)values.Left), RegistryValueKind.DWord);
        subKey.SetValue(RightValueName, unchecked((int)values.Right), RegistryValueKind.DWord);
        subKey.SetValue(TopValueName, unchecked((int)values.Top), RegistryValueKind.DWord);
        subKey.SetValue(BottomValueName, unchecked((int)values.Bottom), RegistryValueKind.DWord);
    }

    public static void ResetDirect()
    {
        using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey? subKey = baseKey.OpenSubKey(RegistrySubKeyPath, writable: true);
        if (subKey is null)
        {
            return;
        }

        foreach (string name in AllValueNames)
        {
            subKey.DeleteValue(name, throwOnMissingValue: false);
        }
    }

    public static async Task<RegistryOperationResult> ApplyWithElevationAsync(HimetricCurtainValues values)
    {
        if (IsAdministrator())
        {
            try
            {
                ApplyDirect(values);
                return new RegistryOperationResult(
                    true,
                    false,
                    "Applied SuperCurtain DWORD values to HKLM registry. Restart Windows for changes to take effect.");
            }
            catch (Exception ex)
            {
                return new RegistryOperationResult(false, false, $"Failed to write registry: {ex.Message}");
            }
        }

        string args = string.Create(
            CultureInfo.InvariantCulture,
            $"--apply {values.Left} {values.Right} {values.Top} {values.Bottom}");

        return await RunElevatedSelfAsync(
            args,
            successMessage: "Applied SuperCurtain DWORD values to HKLM registry. Restart Windows for changes to take effect.");
    }

    public static async Task<RegistryOperationResult> ResetWithElevationAsync()
    {
        if (IsAdministrator())
        {
            try
            {
                ResetDirect();
                return new RegistryOperationResult(
                    true,
                    false,
                    "Removed SuperCurtain* registry values (restored default area). Restart Windows for changes to take effect.");
            }
            catch (Exception ex)
            {
                return new RegistryOperationResult(false, false, $"Failed to reset registry: {ex.Message}");
            }
        }

        return await RunElevatedSelfAsync(
            "--reset",
            successMessage: "Removed SuperCurtain* registry values (restored default area). Restart Windows for changes to take effect.");
    }

    /// <summary>
    /// Handles headless elevated CLI invocations (--apply L R T B | --reset).
    /// Returns null if arguments are for normal GUI startup, or an exit code if handled.
    /// </summary>
    public static int? TryHandleCliArgs(string[] args)
    {
        if (args.Length == 0)
            return null;

        try
        {
            if (string.Equals(args[0], "--apply", StringComparison.OrdinalIgnoreCase))
            {
                if (args.Length != 5)
                    return 1;

                uint left = uint.Parse(args[1], CultureInfo.InvariantCulture);
                uint right = uint.Parse(args[2], CultureInfo.InvariantCulture);
                uint top = uint.Parse(args[3], CultureInfo.InvariantCulture);
                uint bottom = uint.Parse(args[4], CultureInfo.InvariantCulture);
                ApplyDirect(new HimetricCurtainValues(left, right, top, bottom));
                return 0;
            }

            if (string.Equals(args[0], "--reset", StringComparison.OrdinalIgnoreCase))
            {
                if (args.Length != 1)
                    return 1;

                ResetDirect();
                return 0;
            }

            return null;
        }
        catch
        {
            return 1;
        }
    }

    public static string GeneratePowerShellApplyCommand(HimetricCurtainValues values)
    {
        string psPath = $"HKLM:\\{RegistrySubKeyPath}";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"$p = '{psPath}'; if (-not (Test-Path $p)) {{ New-Item -Path $p -Force | Out-Null }}; " +
            $"Set-ItemProperty -Path $p -Name '{LeftValueName}' -Value {values.Left} -Type DWord; " +
            $"Set-ItemProperty -Path $p -Name '{RightValueName}' -Value {values.Right} -Type DWord; " +
            $"Set-ItemProperty -Path $p -Name '{TopValueName}' -Value {values.Top} -Type DWord; " +
            $"Set-ItemProperty -Path $p -Name '{BottomValueName}' -Value {values.Bottom} -Type DWord");
    }

    public static string GeneratePowerShellResetCommand()
    {
        string psPath = $"HKLM:\\{RegistrySubKeyPath}";
        return $"$p = '{psPath}'; if (Test-Path $p) {{ " +
               $"Remove-ItemProperty -Path $p -Name '{LeftValueName}','{RightValueName}','{TopValueName}','{BottomValueName}' -ErrorAction SilentlyContinue }}";
    }

    public static string GenerateRegFileContent(HimetricCurtainValues values)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Windows Registry Editor Version 5.00");
        sb.AppendLine();
        sb.AppendLine($"; Windows Precision TouchPad Active Area (Himetric: 1000 = 1 cm)");
        sb.AppendLine($"; Restart Windows after importing for changes to take effect.");
        sb.AppendLine($"[{FullRegistryPath}]");
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"\"{LeftValueName}\"=dword:{values.Left:x8}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"\"{RightValueName}\"=dword:{values.Right:x8}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"\"{TopValueName}\"=dword:{values.Top:x8}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"\"{BottomValueName}\"=dword:{values.Bottom:x8}"));
        return sb.ToString();
    }

    private static uint? ReadDword(RegistryKey key, string valueName)
    {
        object? raw = key.GetValue(valueName, defaultValue: null);
        return raw switch
        {
            int signed => unchecked((uint)signed),
            uint unsigned => unsigned,
            long longVal when longVal >= 0 && longVal <= uint.MaxValue => (uint)longVal,
            _ => null
        };
    }

    private static async Task<RegistryOperationResult> RunElevatedSelfAsync(string arguments, string successMessage)
    {
        string? processPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath))
        {
            return new RegistryOperationResult(false, false, "Could not locate application executable for UAC elevation.");
        }

        string fileName = processPath;
        string finalArguments = arguments;

        // If launched via `dotnet run` or `dotnet <dll>`, pass the entry assembly path to dotnet.exe.
        if (string.Equals(Path.GetFileName(processPath), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
        {
            string? entryLocation = Assembly.GetEntryAssembly()?.Location;
            if (!string.IsNullOrWhiteSpace(entryLocation))
            {
                finalArguments = $"\"{entryLocation}\" {arguments}";
            }
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = finalArguments,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden
        };

        try
        {
            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new RegistryOperationResult(false, false, "Failed to start elevated registry helper process.");
            }

            await process.WaitForExitAsync();
            return process.ExitCode == 0
                ? new RegistryOperationResult(true, false, successMessage)
                : new RegistryOperationResult(false, false, $"Elevated helper exited with code {process.ExitCode}.");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return new RegistryOperationResult(false, true, "UAC elevation prompt was canceled. No registry changes were made.");
        }
        catch (Exception ex)
        {
            return new RegistryOperationResult(false, false, $"Elevation failed: {ex.Message}");
        }
    }
}
