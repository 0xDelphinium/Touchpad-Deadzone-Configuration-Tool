using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PrecisionTouchpadConfigurator.Services;

public sealed record TouchpadRestartResult(
    bool RestartedLive,
    bool RebootRequired,
    string? InstanceId,
    string Message);

/// <summary>
/// Locates the active Precision Touchpad HID device via Windows SetupAPI
/// and restarts it silently using pnputil /restart-device so SuperCurtain
/// registry changes take effect immediately without rebooting.
/// </summary>
public static partial class TouchpadDeviceRestartService
{
    // GUID_DEVCLASS_HIDCLASS = {745a17a0-74d3-11d0-b6fe-00a0c90f57da}
    private static readonly Guid GuidDevClassHidClass = new("745a17a0-74d3-11d0-b6fe-00a0c90f57da");

    private const uint DigcfPresent = 0x00000002;
    private const uint SpdrpDeviceDesc = 0x00000000;
    private const uint SpdrpFriendlyName = 0x0000000C;

    private const uint CrSuccess = 0x00000000;
    private const uint DnStarted = 0x00000008;
    private const int ErrorSuccessRebootRequired = 3010;

    [GeneratedRegex(@"Touchpad|HID-compliant touch pad", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TouchpadNameRegex();

    public readonly record struct HidDeviceCandidate(
        string InstanceId,
        string FriendlyName,
        string DeviceDesc,
        bool IsStarted);

    public static async Task<TouchpadRestartResult> TryRestartPrecisionTouchpadAsync(CancellationToken cancellationToken = default)
    {
        List<HidDeviceCandidate> candidates = EnumeratePresentHidDevices();
        string? instanceId = SelectBestTouchpadInstanceId(candidates);

        if (string.IsNullOrWhiteSpace(instanceId))
        {
            return new TouchpadRestartResult(
                RestartedLive: false,
                RebootRequired: true,
                InstanceId: null,
                Message: "Registry updated, but no active Precision Touchpad device was found to restart live. Please restart Windows for changes to take effect.");
        }

        return await RestartDeviceWithPnpUtilAsync(instanceId, cancellationToken);
    }

    public static string? SelectBestTouchpadInstanceId(IEnumerable<HidDeviceCandidate> candidates)
    {
        string? fallbackMatch = null;
        string? startedNonHidMatch = null;
        string? startedTouchpadFallback = null;

        foreach (HidDeviceCandidate c in candidates)
        {
            if (string.IsNullOrWhiteSpace(c.InstanceId))
                continue;

            bool nameMatches = IsTouchpadDeviceName(c.FriendlyName, c.DeviceDesc);
            if (!nameMatches)
                continue;

            if (!c.IsStarted)
            {
                fallbackMatch ??= c.InstanceId;
                continue;
            }

            bool isHidInstance = c.InstanceId.StartsWith(@"HID\", StringComparison.OrdinalIgnoreCase);
            bool isHidCompliantTouchpad =
                c.FriendlyName.Contains("HID-compliant touch pad", StringComparison.OrdinalIgnoreCase) ||
                c.DeviceDesc.Contains("HID-compliant touch pad", StringComparison.OrdinalIgnoreCase);

            if (isHidInstance && isHidCompliantTouchpad)
                return c.InstanceId;

            if (isHidInstance)
                startedTouchpadFallback ??= c.InstanceId;
            else
                startedNonHidMatch ??= c.InstanceId;
        }

        return startedTouchpadFallback ?? startedNonHidMatch ?? fallbackMatch;
    }

    public static bool IsTouchpadDeviceName(string? friendlyName, string? deviceDesc)
    {
        if (!string.IsNullOrWhiteSpace(friendlyName) && TouchpadNameRegex().IsMatch(friendlyName))
            return true;
        if (!string.IsNullOrWhiteSpace(deviceDesc) && TouchpadNameRegex().IsMatch(deviceDesc))
            return true;
        return false;
    }

    public static List<HidDeviceCandidate> EnumeratePresentHidDevices()
    {
        var results = new List<HidDeviceCandidate>();
        Guid hidClassGuid = GuidDevClassHidClass;

        IntPtr devInfoSet = SetupDiGetClassDevs(ref hidClassGuid, null, IntPtr.Zero, DigcfPresent);
        if (devInfoSet == IntPtr.Zero || devInfoSet == new IntPtr(-1))
            return results;

        try
        {
            var devInfoData = new SP_DEVINFO_DATA
            {
                cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>()
            };

            for (uint index = 0; SetupDiEnumDeviceInfo(devInfoSet, index, ref devInfoData); index++)
            {
                string instanceId = GetDeviceInstanceId(devInfoSet, ref devInfoData);
                if (string.IsNullOrWhiteSpace(instanceId))
                    continue;

                string friendlyName = GetDeviceStringProperty(devInfoSet, ref devInfoData, SpdrpFriendlyName);
                string deviceDesc = GetDeviceStringProperty(devInfoSet, ref devInfoData, SpdrpDeviceDesc);

                bool isStarted = CM_Get_DevNode_Status(out uint status, out _, devInfoData.DevInst, 0) == CrSuccess &&
                                 (status & DnStarted) != 0;

                results.Add(new HidDeviceCandidate(instanceId, friendlyName, deviceDesc, isStarted));
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(devInfoSet);
        }

        return results;
    }

    private static async Task<TouchpadRestartResult> RestartDeviceWithPnpUtilAsync(
        string instanceId,
        CancellationToken cancellationToken)
    {
        string pnpUtilPath = Path.Combine(Environment.SystemDirectory, "pnputil.exe");
        if (!File.Exists(pnpUtilPath))
            pnpUtilPath = "pnputil.exe";

        var startInfo = new ProcessStartInfo
        {
            FileName = pnpUtilPath,
            Arguments = $"/restart-device \"{instanceId}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        try
        {
            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new TouchpadRestartResult(
                    false,
                    true,
                    instanceId,
                    "Registry updated, but failed to launch pnputil.exe. Please restart Windows for changes to take effect.");
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));

            Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            Task<string> stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);
            await process.WaitForExitAsync(timeoutCts.Token);

            string stdout = await stdoutTask;
            string stderr = await stderrTask;
            string combined = $"{stdout} {stderr}";

            if (process.ExitCode == 0)
            {
                return new TouchpadRestartResult(
                    RestartedLive: true,
                    RebootRequired: false,
                    InstanceId: instanceId,
                    Message: $"Touchpad restarted ({instanceId}) — new active area is live!");
            }

            bool rebootCode = process.ExitCode == ErrorSuccessRebootRequired ||
                              combined.Contains("reboot", StringComparison.OrdinalIgnoreCase);

            string detail = rebootCode
                ? $"pnputil requires a Windows restart (exit code {process.ExitCode}) to apply changes to {instanceId}."
                : $"Could not live-restart touchpad via pnputil (exit code {process.ExitCode}). Please restart Windows for changes to take effect.";

            return new TouchpadRestartResult(false, true, instanceId, detail);
        }
        catch (Exception ex)
        {
            return new TouchpadRestartResult(
                false,
                true,
                instanceId,
                $"Registry updated, but live touchpad restart failed ({ex.Message}). Please restart Windows for changes to take effect.");
        }
    }

    private static string GetDeviceInstanceId(IntPtr devInfoSet, ref SP_DEVINFO_DATA devInfoData)
    {
        var sb = new StringBuilder(512);
        if (SetupDiGetDeviceInstanceId(devInfoSet, ref devInfoData, sb, (uint)sb.Capacity, out _))
            return sb.ToString();

        return string.Empty;
    }

    private static string GetDeviceStringProperty(IntPtr devInfoSet, ref SP_DEVINFO_DATA devInfoData, uint property)
    {
        byte[] buffer = new byte[512];
        if (!SetupDiGetDeviceRegistryProperty(
                devInfoSet,
                ref devInfoData,
                property,
                out _,
                buffer,
                (uint)buffer.Length,
                out uint requiredSize))
        {
            if (requiredSize <= buffer.Length || requiredSize > 4096)
                return string.Empty;

            buffer = new byte[requiredSize];
            if (!SetupDiGetDeviceRegistryProperty(
                    devInfoSet,
                    ref devInfoData,
                    property,
                    out _,
                    buffer,
                    (uint)buffer.Length,
                    out _))
            {
                return string.Empty;
            }
        }

        string text = Encoding.Unicode.GetString(buffer);
        int nullIdx = text.IndexOf('\0');
        return nullIdx >= 0 ? text[..nullIdx] : text;
    }

    #region SetupAPI & CfgMgr32 P/Invoke

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVINFO_DATA
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr SetupDiGetClassDevs(
        ref Guid ClassGuid,
        string? Enumerator,
        IntPtr hwndParent,
        uint Flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiEnumDeviceInfo(
        IntPtr DeviceInfoSet,
        uint MemberIndex,
        ref SP_DEVINFO_DATA DeviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInstanceId(
        IntPtr DeviceInfoSet,
        ref SP_DEVINFO_DATA DeviceInfoData,
        StringBuilder DeviceInstanceId,
        uint DeviceInstanceIdSize,
        out uint RequiredSize);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceRegistryProperty(
        IntPtr DeviceInfoSet,
        ref SP_DEVINFO_DATA DeviceInfoData,
        uint Property,
        out uint PropertyRegDataType,
        [Out] byte[] PropertyBuffer,
        uint PropertyBufferSize,
        out uint RequiredSize);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

    [DllImport("cfgmgr32.dll")]
    private static extern uint CM_Get_DevNode_Status(
        out uint pulStatus,
        out uint pulProblemNumber,
        uint dnDevInst,
        uint ulFlags);

    #endregion
}
