using System;
using System.IO;
using PrecisionTouchpadConfigurator.Models;
using PrecisionTouchpadConfigurator.Services;

int passed = 0;
int failed = 0;

void Assert(bool condition, string name)
{
    if (condition)
    {
        passed++;
        Console.WriteLine($"[PASS] {name}");
    }
    else
    {
        failed++;
        Console.WriteLine($"[FAIL] {name}");
    }
}

void AssertNear(double actual, double expected, double tol, string name) =>
    Assert(Math.Abs(actual - expected) <= tol, $"{name} (expected {expected}, got {actual})");

// 1. Himetric & unit conversions
Assert(TouchpadConfig.CmToHimetric(1.0) == 1000, "1 cm == 1000 Himetric");
Assert(TouchpadConfig.CmToHimetric(1.255) == 1255, "1.255 cm == 1255 Himetric");
Assert(TouchpadConfig.CmToHimetric(-2.0) == 0, "Negative cm clamps to 0 Himetric");
Assert(TouchpadConfig.CmToHimetric(double.NaN) == 0, "NaN cm clamps to 0 Himetric");
AssertNear(TouchpadConfig.HimetricToCm(1500), 1.5, 1e-6, "1500 Himetric == 1.5 cm");
AssertNear(TouchpadConfig.CmToUnit(12.0, LengthUnit.Mm), 120.0, 1e-6, "12 cm == 120 mm");
AssertNear(TouchpadConfig.UnitToCm(85.0, LengthUnit.Mm), 8.5, 1e-6, "85 mm == 8.5 cm");

// 2. Percentages & active area
var cfg = new TouchpadConfig
{
    PhysicalWidthCm = 12.0,
    PhysicalHeightCm = 8.0,
    LeftCm = 3.0,
    RightCm = 3.0,
    TopCm = 2.0,
    BottomCm = 2.0
};
AssertNear(cfg.ActiveWidthCm, 6.0, 1e-6, "Active width is 6.0 cm");
AssertNear(cfg.ActiveHeightCm, 4.0, 1e-6, "Active height is 4.0 cm");
AssertNear(cfg.ActiveAreaPercent, 25.0, 1e-6, "Active area is 25%");
AssertNear(cfg.DisabledAreaPercent, 75.0, 1e-6, "Disabled area is 75%");

// 3. Corner dragging WITHOUT aspect ratio lock
cfg.ResetMargins();
cfg.SetCorner(CornerHandle.TopLeft, 2.0, 1.5);
AssertNear(cfg.LeftCm, 2.0, 1e-6, "TopLeft unlocked updates LeftCm");
AssertNear(cfg.TopCm, 1.5, 1e-6, "TopLeft unlocked updates TopCm");
AssertNear(cfg.RightCm, 0.0, 1e-6, "TopLeft unlocked pins RightCm");
AssertNear(cfg.BottomCm, 0.0, 1e-6, "TopLeft unlocked pins BottomCm");

cfg.SetCorner(CornerHandle.BottomRight, 1.0, 2.5);
AssertNear(cfg.RightCm, 1.0, 1e-6, "BottomRight unlocked updates RightCm");
AssertNear(cfg.BottomCm, 2.5, 1e-6, "BottomRight unlocked updates BottomCm");
AssertNear(cfg.LeftCm, 2.0, 1e-6, "BottomRight unlocked pins LeftCm");
AssertNear(cfg.TopCm, 1.5, 1e-6, "BottomRight unlocked pins TopCm");

// 4. Aspect ratio presets & lock
cfg.ResetMargins();
cfg.ApplyPresetAspectRatio(1.0); // 1:1 square
Assert(cfg.LockAspectRatio, "ApplyPresetAspectRatio enables lock");
AssertNear(cfg.CurrentAspectRatio, 1.0, 1e-6, "1:1 preset creates square active area");
AssertNear(cfg.ActiveWidthCm, 8.0, 1e-6, "1:1 preset on 12x8 pad gives 8x8 cm");
AssertNear(cfg.ActiveHeightCm, 8.0, 1e-6, "1:1 preset height is 8 cm");
AssertNear(cfg.LeftCm, 2.0, 1e-6, "1:1 preset centers horizontally (Left=2)");
AssertNear(cfg.RightCm, 2.0, 1e-6, "1:1 preset centers horizontally (Right=2)");

// 5. Corner dragging WITH aspect ratio lock
cfg.SetCorner(CornerHandle.TopLeft, 4.0, 2.0);
AssertNear(cfg.RightCm, 2.0, 1e-6, "Locked TopLeft drag pins RightCm");
AssertNear(cfg.BottomCm, 0.0, 1e-6, "Locked TopLeft drag pins BottomCm");
AssertNear(cfg.CurrentAspectRatio, 1.0, 1e-6, "Locked TopLeft drag preserves 1:1 aspect ratio");

cfg.SetCorner(CornerHandle.BottomRight, 3.0, 1.0);
AssertNear(cfg.CurrentAspectRatio, 1.0, 1e-6, "Locked BottomRight drag preserves 1:1 aspect ratio");

// 6. Side edge adjustment WITH aspect ratio lock
cfg.ApplyPresetAspectRatio(16.0 / 9.0);
double expected16x9 = 16.0 / 9.0;
AssertNear(cfg.CurrentAspectRatio, expected16x9, 1e-6, "16:9 preset sets exact aspect ratio");
cfg.SetEdge(EdgeHandle.Left, 3.0);
AssertNear(cfg.LeftCm, 3.0, 1e-6, "Locked Left edge updates LeftCm");
AssertNear(cfg.CurrentAspectRatio, expected16x9, 1e-6, "Locked Left edge maintains 16:9 ratio");

cfg.SetEdge(EdgeHandle.Top, 2.0);
AssertNear(cfg.CurrentAspectRatio, expected16x9, 1e-6, "Locked Top edge maintains 16:9 ratio");

// 7. MoveActiveArea preserves active dimensions & aspect ratio
double prevW = cfg.ActiveWidthCm;
double prevH = cfg.ActiveHeightCm;
cfg.MoveActiveArea(0.5, 0.5);
AssertNear(cfg.ActiveWidthCm, prevW, 1e-6, "MoveActiveArea preserves active width");
AssertNear(cfg.ActiveHeightCm, prevH, 1e-6, "MoveActiveArea preserves active height");
AssertNear(cfg.LeftCm, 0.5, 1e-6, "MoveActiveArea sets requested LeftCm");

// 8. Physical resize while locked maintains aspect ratio
cfg.PhysicalWidthCm = 6.0;
AssertNear(cfg.CurrentAspectRatio, expected16x9, 1e-5, "Shrinking physical width preserves locked aspect ratio");

// 9. Registry export & CLI checks
HimetricCurtainValues him = new(1000, 1500, 500, 2250);
string ps = PrecisionTouchpadRegistryService.GeneratePowerShellApplyCommand(him);
string reg = PrecisionTouchpadRegistryService.GenerateRegFileContent(him);
Assert(ps.Contains("'SuperCurtainLeft' -Value 1000 -Type DWord", StringComparison.Ordinal), "PS sets SuperCurtainLeft");
Assert(reg.Contains("\"SuperCurtainRight\"=dword:000005dc", StringComparison.Ordinal), ".reg formats 1500 as 000005dc");
Assert(PrecisionTouchpadRegistryService.TryHandleCliArgs([]) is null, "Empty CLI args launch GUI");
Assert(PrecisionTouchpadRegistryService.TryHandleCliArgs(["--apply", "bad"]) == 1, "Malformed --apply returns exit code 1");
RegistryCurtainState currentState = PrecisionTouchpadRegistryService.ReadCurrentValues();
Assert(currentState.Left is null || currentState.Left >= 0, "ReadCurrentValues completes safely");

// 10. HID descriptor unit & dimension extraction tests
var siCaps = new[]
{
    new PrecisionTouchpadHidDetector.HidValueCapSummary(0x01, 0x30, 0x30, 0x11, 0x0E, 0, 4000, 0, 1210), // 12.10 cm
    new PrecisionTouchpadHidDetector.HidValueCapSummary(0x01, 0x31, 0x31, 0x11, 0x0E, 0, 2500, 0, 760)   // 7.60 cm
};
Assert(PrecisionTouchpadHidDetector.TryExtractTouchpadDimensionsCm(siCaps, out double wSi, out double hSi), "Extracts SI Linear cm dimensions");
AssertNear(wSi, 12.10, 1e-6, "SI X width is 12.10 cm");
AssertNear(hSi, 7.60, 1e-6, "SI Y height is 7.60 cm");

var inchCaps = new[]
{
    new PrecisionTouchpadHidDetector.HidValueCapSummary(0x01, 0x30, 0x30, 0x13, 0x0D, 0, 4000, 0, 4000), // 4.000 in = 10.16 cm
    new PrecisionTouchpadHidDetector.HidValueCapSummary(0x01, 0x31, 0x31, 0x13, 0x0D, 0, 2500, 0, 2500)  // 2.500 in = 6.35 cm
};
Assert(PrecisionTouchpadHidDetector.TryExtractTouchpadDimensionsCm(inchCaps, out double wIn, out double hIn), "Extracts English Linear inch dimensions");
AssertNear(wIn, 10.16, 1e-6, "Inch X converts to 10.16 cm");
AssertNear(hIn, 6.35, 1e-6, "Inch Y converts to 6.35 cm");

var mixedCaps = new[]
{
    // Invalid zero-span cap first (should be skipped)
    new PrecisionTouchpadHidDetector.HidValueCapSummary(0x01, 0x30, 0x30, 0x11, 0x0E, 0, 1000, 0, 0),
    // Valid centered negative-to-positive range in mm (exp = -1 -> 0x0F)
    new PrecisionTouchpadHidDetector.HidValueCapSummary(0x01, 0x30, 0x30, 0x11, 0x0F, 0, 2000, -55, 55), // 110 mm = 11.0 cm
    new PrecisionTouchpadHidDetector.HidValueCapSummary(0x01, 0x31, 0x31, 0x11, 0x0F, 0, 1500, -35, 35)  // 70 mm = 7.0 cm
};
Assert(PrecisionTouchpadHidDetector.TryExtractTouchpadDimensionsCm(mixedCaps, out double wMix, out double hMix), "Skips zero-span cap and extracts valid signed range");
AssertNear(wMix, 11.0, 1e-6, "Signed mm X converts to 11.0 cm");
AssertNear(hMix, 7.0, 1e-6, "Signed mm Y converts to 7.0 cm");

// Live Raw Input / HidP_GetValueCaps smoke check (safe even when no trackpad attached)
TouchpadDetectionResult liveDetect = PrecisionTouchpadHidDetector.TryDetectPhysicalDimensions();
Assert(!string.IsNullOrWhiteSpace(liveDetect.Message), $"Live HID detection returns status cleanly ({liveDetect.Message})");

// 11. First-run settings persistence round-trip
string tempSettingsPath = Path.Combine(Path.GetTempPath(), $"ptp_v2_test_{Guid.NewGuid():N}.json");
try
{
    Assert(AppSettingsService.Load(tempSettingsPath) is null, "Missing settings file returns null (first run)");
    var toSave = new AppSettings(true, 13.45, 8.25, LengthUnit.Mm);
    Assert(AppSettingsService.Save(toSave, tempSettingsPath), "AppSettingsService.Save succeeds");
    AppSettings? loaded = AppSettingsService.Load(tempSettingsPath);
    Assert(loaded is not null && loaded.HasCompletedFirstRun, "Loaded settings retains HasCompletedFirstRun");
    AssertNear(loaded!.PhysicalWidthCm, 13.45, 1e-6, "Loaded PhysicalWidthCm matches");
    AssertNear(loaded.PhysicalHeightCm, 8.25, 1e-6, "Loaded PhysicalHeightCm matches");
    Assert(loaded.PreferredUnit == LengthUnit.Mm, "Loaded PreferredUnit matches");
}
finally
{
    if (File.Exists(tempSettingsPath))
        File.Delete(tempSettingsPath);
}

// 12. Touchpad device matching & SetupAPI enumeration smoke check
Assert(TouchpadDeviceRestartService.IsTouchpadDeviceName("HID-compliant touch pad", ""), "Matches HID-compliant touch pad");
Assert(TouchpadDeviceRestartService.IsTouchpadDeviceName("", "ASUS Precision Touchpad"), "Matches Touchpad case-insensitively");
Assert(!TouchpadDeviceRestartService.IsTouchpadDeviceName("HID-compliant mouse", "USB Input Device"), "Rejects non-touchpad HID device");

var candidates = new[]
{
    new TouchpadDeviceRestartService.HidDeviceCandidate(@"ACPI\PTP0001\4&0001", "I2C HID Device", "I2C HID Device", true),
    new TouchpadDeviceRestartService.HidDeviceCandidate(@"HID\PTP0001&COL01\5&0001", "HID-compliant mouse", "HID-compliant mouse", true),
    new TouchpadDeviceRestartService.HidDeviceCandidate(@"HID\PTP0001&COL02\5&0001", "HID-compliant touch pad", "HID-compliant touch pad", true),
    new TouchpadDeviceRestartService.HidDeviceCandidate(@"HID\OLD_PAD&COL02\1&0000", "HID-compliant touch pad", "HID-compliant touch pad", false)
};
string? selectedId = TouchpadDeviceRestartService.SelectBestTouchpadInstanceId(candidates);
Assert(selectedId == @"HID\PTP0001&COL02\5&0001", $"Selects started HID touchpad instance (got {selectedId})");

var liveHidDevices = TouchpadDeviceRestartService.EnumeratePresentHidDevices();
Assert(liveHidDevices is not null, $"SetupAPI HIDClass enumeration succeeds ({liveHidDevices!.Count} devices)");

Console.WriteLine($"\nSummary: {passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;
