using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using PrecisionTouchpadConfigurator.Models;

namespace PrecisionTouchpadConfigurator.Services;

public sealed record TouchpadDetectionResult(
    bool Detected,
    double WidthCm,
    double HeightCm,
    string Message);

/// <summary>
/// Detects a Windows Precision Touchpad's physical width and height in centimeters
/// by inspecting its HID Report Descriptor via Windows Raw Input and HidP_GetValueCaps.
/// </summary>
public static class PrecisionTouchpadHidDetector
{
    private const uint RimTypeHid = 2;
    private const uint RidiDeviceInfo = 0x2000000B;
    private const uint RidiPreparsedData = 0x20000005;

    private const ushort HidUsagePageGenericDesktop = 0x01;
    private const ushort HidUsageGenericDesktopX = 0x30;
    private const ushort HidUsageGenericDesktopY = 0x31;

    private const ushort HidUsagePageDigitizer = 0x0D;
    private const ushort HidUsageDigitizerTouchPad = 0x05;

    private const int HidpInput = 0;
    private const int HidpStatusSuccess = 0x00110000;

    public static TouchpadDetectionResult TryDetectPhysicalDimensions()
    {
        try
        {
            uint deviceCount = 0;
            uint listStructSize = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();
            if (GetRawInputDeviceList(null, ref deviceCount, listStructSize) == uint.MaxValue)
            {
                return new TouchpadDetectionResult(false, 0, 0, "Failed to query Raw Input device count.");
            }

            if (deviceCount == 0)
            {
                return new TouchpadDetectionResult(false, 0, 0, "No Raw Input devices found.");
            }

            var devices = new RAWINPUTDEVICELIST[deviceCount];
            if (GetRawInputDeviceList(devices, ref deviceCount, listStructSize) == uint.MaxValue)
            {
                return new TouchpadDetectionResult(false, 0, 0, "Failed to enumerate Raw Input devices.");
            }

            for (int i = 0; i < deviceCount; i++)
            {
                if (devices[i].dwType != RimTypeHid)
                    continue;

                IntPtr hDevice = devices[i].hDevice;
                if (!IsPrecisionTouchpad(hDevice))
                    continue;

                if (TryReadPhysicalSizeFromPreparsedData(hDevice, out double widthCm, out double heightCm))
                {
                    return new TouchpadDetectionResult(
                        true,
                        Math.Round(widthCm, 2, MidpointRounding.AwayFromZero),
                        Math.Round(heightCm, 2, MidpointRounding.AwayFromZero),
                        $"Auto-detected Precision Touchpad dimensions from HID descriptor: {widthCm:F2} × {heightCm:F2} cm.");
                }
            }

            return new TouchpadDetectionResult(
                false,
                0,
                0,
                "No Precision Touchpad with physical HID dimensions detected; using default dimensions.");
        }
        catch (Exception ex)
        {
            return new TouchpadDetectionResult(
                false,
                0,
                0,
                $"HID auto-detection unavailable ({ex.Message}); using default dimensions.");
        }
    }

    private static bool IsPrecisionTouchpad(IntPtr hDevice)
    {
        var info = new RID_DEVICE_INFO
        {
            cbSize = (uint)Marshal.SizeOf<RID_DEVICE_INFO>()
        };
        uint size = info.cbSize;
        uint res = GetRawInputDeviceInfo(hDevice, RidiDeviceInfo, ref info, ref size);
        if (res == uint.MaxValue || info.dwType != RimTypeHid)
            return false;

        return info.hid.usUsagePage == HidUsagePageDigitizer &&
               info.hid.usUsage == HidUsageDigitizerTouchPad;
    }

    private static bool TryReadPhysicalSizeFromPreparsedData(IntPtr hDevice, out double widthCm, out double heightCm)
    {
        widthCm = 0;
        heightCm = 0;

        uint preparsedSize = 0;
        if (GetRawInputDeviceInfo(hDevice, RidiPreparsedData, IntPtr.Zero, ref preparsedSize) == uint.MaxValue ||
            preparsedSize == 0)
        {
            return false;
        }

        IntPtr preparsedPtr = Marshal.AllocHGlobal((int)preparsedSize);
        try
        {
            if (GetRawInputDeviceInfo(hDevice, RidiPreparsedData, preparsedPtr, ref preparsedSize) == uint.MaxValue)
                return false;

            if (HidP_GetCaps(preparsedPtr, out HIDP_CAPS caps) != HidpStatusSuccess)
                return false;

            if (caps.NumberInputValueCaps == 0)
                return false;

            ushort capCount = caps.NumberInputValueCaps;
            var valueCaps = new HIDP_VALUE_CAPS[capCount];
            if (HidP_GetValueCaps(HidpInput, valueCaps, ref capCount, preparsedPtr) != HidpStatusSuccess)
                return false;

            var parsedCaps = new List<HidValueCapSummary>(capCount);
            for (int i = 0; i < capCount; i++)
            {
                HIDP_VALUE_CAPS vc = valueCaps[i];
                ushort usageMin = vc.IsRange != 0 ? vc.Range.UsageMin : vc.NotRange.Usage;
                ushort usageMax = vc.IsRange != 0 ? vc.Range.UsageMax : vc.NotRange.Usage;
                parsedCaps.Add(new HidValueCapSummary(
                    vc.UsagePage,
                    usageMin,
                    usageMax,
                    vc.Units,
                    vc.UnitsExp,
                    vc.LogicalMin,
                    vc.LogicalMax,
                    vc.PhysicalMin,
                    vc.PhysicalMax));
            }

            return TryExtractTouchpadDimensionsCm(parsedCaps, out widthCm, out heightCm);
        }
        finally
        {
            Marshal.FreeHGlobal(preparsedPtr);
        }
    }

    /// <summary>
    /// Extracts physical X (width) and Y (height) dimensions in centimeters from parsed HID value capabilities.
    /// Exposed as internal/public for deterministic unit testing.
    /// </summary>
    public static bool TryExtractTouchpadDimensionsCm(
        IEnumerable<HidValueCapSummary> valueCaps,
        out double widthCm,
        out double heightCm)
    {
        widthCm = 0;
        heightCm = 0;

        double? detectedX = null;
        double? detectedY = null;

        foreach (HidValueCapSummary cap in valueCaps)
        {
            if (cap.UsagePage != HidUsagePageGenericDesktop)
                continue;

            bool containsX = cap.UsageMin <= HidUsageGenericDesktopX && cap.UsageMax >= HidUsageGenericDesktopX;
            bool containsY = cap.UsageMin <= HidUsageGenericDesktopY && cap.UsageMax >= HidUsageGenericDesktopY;
            if (!containsX && !containsY)
                continue;

            if (!TryConvertHidSpanToCm(cap, out double spanCm))
                continue;

            if (spanCm < TouchpadConfig.MinPhysicalDimensionCm || spanCm > TouchpadConfig.MaxPhysicalDimensionCm)
                continue;

            if (containsX && detectedX is null)
                detectedX = spanCm;
            if (containsY && detectedY is null)
                detectedY = spanCm;

            if (detectedX.HasValue && detectedY.HasValue)
            {
                widthCm = detectedX.Value;
                heightCm = detectedY.Value;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Converts a HID value cap's (PhysicalMax - PhysicalMin) into centimeters using HID Units &amp; UnitsExp.
    /// </summary>
    public static bool TryConvertHidSpanToCm(HidValueCapSummary cap, out double cm)
    {
        cm = 0;

        long physicalSpan = (long)cap.PhysicalMax - cap.PhysicalMin;
        if (physicalSpan <= 0)
            return false;

        // USB HID Spec 6.2.2.7:
        // Low nibble (bits 0..3) = System: 1 = SI Linear (cm), 3 = English Linear (inch).
        // Nibble 1 (bits 4..7) = Length exponent: must be 1 for linear length.
        uint system = cap.Units & 0x0Fu;
        uint lengthNibble = (cap.Units >> 4) & 0x0Fu;

        if (lengthNibble != 1)
            return false;

        double unitToCmFactor = system switch
        {
            1 => 1.0,   // SI Linear: centimeters
            3 => 2.54,  // English Linear: inches -> centimeters
            _ => 0.0
        };

        if (unitToCmFactor <= 0)
            return false;

        // UnitsExp low nibble is a 4-bit signed two's complement exponent (-8..+7).
        int rawExp = (int)(cap.UnitsExp & 0x0Fu);
        int exp = rawExp >= 8 ? rawExp - 16 : rawExp;

        double result = physicalSpan * Math.Pow(10.0, exp) * unitToCmFactor;
        if (double.IsNaN(result) || double.IsInfinity(result) || result <= 0)
            return false;

        cm = result;
        return true;
    }

    public readonly record struct HidValueCapSummary(
        ushort UsagePage,
        ushort UsageMin,
        ushort UsageMax,
        uint Units,
        uint UnitsExp,
        int LogicalMin,
        int LogicalMax,
        int PhysicalMin,
        int PhysicalMax);

    #region Win32 Raw Input & HID P/Invoke

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceList(
        [Out] RAWINPUTDEVICELIST[]? pRawInputDeviceList,
        ref uint puiNumDevices,
        uint cbSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceInfo(
        IntPtr hDevice,
        uint uiCommand,
        ref RID_DEVICE_INFO pData,
        ref uint pcbSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceInfo(
        IntPtr hDevice,
        uint uiCommand,
        IntPtr pData,
        ref uint pcbSize);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern int HidP_GetCaps(
        IntPtr preparsedData,
        out HIDP_CAPS capabilities);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern int HidP_GetValueCaps(
        int reportType,
        [Out] HIDP_VALUE_CAPS[] valueCaps,
        ref ushort valueCapsLength,
        IntPtr preparsedData);

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICELIST
    {
        public IntPtr hDevice;
        public uint dwType;
    }

    [StructLayout(LayoutKind.Explicit, Size = 32)]
    private struct RID_DEVICE_INFO
    {
        [FieldOffset(0)]
        public uint cbSize;

        [FieldOffset(4)]
        public uint dwType;

        [FieldOffset(8)]
        public RID_DEVICE_INFO_HID hid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RID_DEVICE_INFO_HID
    {
        public uint dwVendorId;
        public uint dwProductId;
        public uint dwVersionNumber;
        public ushort usUsagePage;
        public ushort usUsage;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HIDP_CAPS
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
        public ushort OutputReportByteLength;
        public ushort FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
        public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes;
        public ushort NumberInputButtonCaps;
        public ushort NumberInputValueCaps;
        public ushort NumberInputDataIndices;
        public ushort NumberOutputButtonCaps;
        public ushort NumberOutputValueCaps;
        public ushort NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps;
        public ushort NumberFeatureValueCaps;
        public ushort NumberFeatureDataIndices;
    }

    [StructLayout(LayoutKind.Explicit, Size = 72)]
    private struct HIDP_VALUE_CAPS
    {
        [FieldOffset(0)] public ushort UsagePage;
        [FieldOffset(2)] public byte ReportID;
        [FieldOffset(3)] public byte IsAlias;
        [FieldOffset(4)] public ushort BitField;
        [FieldOffset(6)] public ushort LinkCollection;
        [FieldOffset(8)] public ushort LinkUsage;
        [FieldOffset(10)] public ushort LinkUsagePage;
        [FieldOffset(12)] public byte IsRange;
        [FieldOffset(13)] public byte IsStringRange;
        [FieldOffset(14)] public byte IsDesignatorRange;
        [FieldOffset(15)] public byte IsAbsolute;
        [FieldOffset(16)] public byte HasNull;
        [FieldOffset(17)] public byte Reserved;
        [FieldOffset(18)] public ushort BitSize;
        [FieldOffset(20)] public ushort ReportCount;
        // 22..31 Reserved2[5]
        [FieldOffset(32)] public uint UnitsExp;
        [FieldOffset(36)] public uint Units;
        [FieldOffset(40)] public int LogicalMin;
        [FieldOffset(44)] public int LogicalMax;
        [FieldOffset(48)] public int PhysicalMin;
        [FieldOffset(52)] public int PhysicalMax;
        [FieldOffset(56)] public HIDP_RANGE Range;
        [FieldOffset(56)] public HIDP_NOT_RANGE NotRange;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HIDP_RANGE
    {
        public ushort UsageMin;
        public ushort UsageMax;
        public ushort StringMin;
        public ushort StringMax;
        public ushort DesignatorMin;
        public ushort DesignatorMax;
        public ushort DataIndexMin;
        public ushort DataIndexMax;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HIDP_NOT_RANGE
    {
        public ushort Usage;
        public ushort Reserved1;
        public ushort StringIndex;
        public ushort Reserved2;
        public ushort DesignatorIndex;
        public ushort Reserved3;
        public ushort DataIndex;
        public ushort Reserved4;
    }

    #endregion
}
