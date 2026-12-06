using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using PrecisionTouchpadConfigurator.Models;
using PrecisionTouchpadConfigurator.Services;

namespace PrecisionTouchpadConfigurator;

public partial class MainWindow : Window
{
    private readonly TouchpadConfig _config = new();
    private LengthUnit _currentUnit = LengthUnit.Cm;
    private bool _isUpdatingUi;

    public MainWindow()
    {
        InitializeComponent();

        PreviewControl.MarginsChanged += PreviewControl_MarginsChanged;

        InitializeDimensionsFromFirstRunOrSettings();
        LoadInitialRegistryState();
        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private void InitializeDimensionsFromFirstRunOrSettings()
    {
        AppSettings? existing = AppSettingsService.Load();
        if (existing is { HasCompletedFirstRun: true })
        {
            _currentUnit = existing.PreferredUnit;
            _isUpdatingUi = true;
            try
            {
                UnitMmRadio.IsChecked = _currentUnit == LengthUnit.Mm;
                UnitCmRadio.IsChecked = _currentUnit == LengthUnit.Cm;
                string suffix = _currentUnit == LengthUnit.Mm ? "mm" : "cm";
                WidthLabelText.Text = $"Width ({suffix})";
                HeightLabelText.Text = $"Height ({suffix})";
            }
            finally
            {
                _isUpdatingUi = false;
            }

            _config.PhysicalWidthCm = existing.PhysicalWidthCm;
            _config.PhysicalHeightCm = existing.PhysicalHeightCm;
            return;
        }

        // First run: auto-detect Precision Touchpad physical dimensions via Raw Input / HidP_GetValueCaps.
        TouchpadDetectionResult detection = PrecisionTouchpadHidDetector.TryDetectPhysicalDimensions();
        if (detection.Detected)
        {
            _config.PhysicalWidthCm = detection.WidthCm;
            _config.PhysicalHeightCm = detection.HeightCm;
            ShowStatusBanner(BannerKind.Success, detection.Message);
        }
        else
        {
            ShowStatusBanner(BannerKind.Neutral, detection.Message);
        }

        SaveCurrentSettings();
    }

    private void SaveCurrentSettings()
    {
        AppSettingsService.Save(new AppSettings(
            HasCompletedFirstRun: true,
            PhysicalWidthCm: _config.PhysicalWidthCm,
            PhysicalHeightCm: _config.PhysicalHeightCm,
            PreferredUnit: _currentUnit));
    }

    private void AutoDetectButton_Click(object sender, RoutedEventArgs e)
    {
        TouchpadDetectionResult detection = PrecisionTouchpadHidDetector.TryDetectPhysicalDimensions();
        if (detection.Detected)
        {
            _config.PhysicalWidthCm = detection.WidthCm;
            _config.PhysicalHeightCm = detection.HeightCm;
            SaveCurrentSettings();
            SyncAllUiFromConfig(formatTextBoxes: true);
            ShowStatusBanner(BannerKind.Success, detection.Message);
        }
        else
        {
            ShowStatusBanner(BannerKind.Neutral, detection.Message);
        }
    }

    private void LoadInitialRegistryState()
    {
        try
        {
            RegistryCurtainState state = PrecisionTouchpadRegistryService.ReadCurrentValues();
            if (state.HasAnyValues)
            {
                uint left = state.Left ?? 0;
                uint right = state.Right ?? 0;
                uint top = state.Top ?? 0;
                uint bottom = state.Bottom ?? 0;

                double neededW = TouchpadConfig.HimetricToCm(left) + TouchpadConfig.HimetricToCm(right) + 1.0;
                double neededH = TouchpadConfig.HimetricToCm(top) + TouchpadConfig.HimetricToCm(bottom) + 1.0;
                if (neededW > _config.PhysicalWidthCm) _config.PhysicalWidthCm = Math.Ceiling(neededW);
                if (neededH > _config.PhysicalHeightCm) _config.PhysicalHeightCm = Math.Ceiling(neededH);

                _config.LoadFromHimetric(left, right, top, bottom);
            }
        }
        catch
        {
            // Ignore read errors during startup; default 0 margins remain active.
        }
    }

    private void PreviewControl_MarginsChanged(double leftCm, double rightCm, double topCm, double bottomCm)
    {
        var updated = new TouchpadConfig
        {
            PhysicalWidthCm = _config.PhysicalWidthCm,
            PhysicalHeightCm = _config.PhysicalHeightCm,
            LeftCm = leftCm,
            RightCm = rightCm,
            TopCm = topCm,
            BottomCm = bottomCm
        };
        _config.CopyMarginsFrom(updated);
        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private void LockAspectToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingUi || !IsLoaded) return;

        _config.SetAspectRatioLock(LockAspectToggle.IsChecked == true);
        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private void PresetMatchPad_Click(object sender, RoutedEventArgs e)
    {
        double padRatio = _config.PhysicalWidthCm / Math.Max(0.1, _config.PhysicalHeightCm);
        _config.ApplyPresetAspectRatio(padRatio);
        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private void Preset16x9_Click(object sender, RoutedEventArgs e)
    {
        _config.ApplyPresetAspectRatio(16.0 / 9.0);
        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private void Preset16x10_Click(object sender, RoutedEventArgs e)
    {
        _config.ApplyPresetAspectRatio(16.0 / 10.0);
        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private void Preset4x3_Click(object sender, RoutedEventArgs e)
    {
        _config.ApplyPresetAspectRatio(4.0 / 3.0);
        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private void Preset1x1_Click(object sender, RoutedEventArgs e)
    {
        _config.ApplyPresetAspectRatio(1.0);
        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private void UnitRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;

        _currentUnit = UnitMmRadio.IsChecked == true ? LengthUnit.Mm : LengthUnit.Cm;
        string suffix = _currentUnit == LengthUnit.Mm ? "mm" : "cm";
        WidthLabelText.Text = $"Width ({suffix})";
        HeightLabelText.Text = $"Height ({suffix})";

        SaveCurrentSettings();
        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private void PhysicalDimensionBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdatingUi || !IsLoaded) return;
        if (sender is not TextBox box) return;

        if (!TryParsePositiveDouble(box.Text, out double parsed))
            return;

        double cm = TouchpadConfig.UnitToCm(parsed, _currentUnit);
        if (cm < TouchpadConfig.MinPhysicalDimensionCm || cm > TouchpadConfig.MaxPhysicalDimensionCm)
            return;

        if (ReferenceEquals(box, PhysicalWidthBox))
            _config.PhysicalWidthCm = cm;
        else if (ReferenceEquals(box, PhysicalHeightBox))
            _config.PhysicalHeightCm = cm;

        SyncAllUiFromConfig(formatTextBoxes: false, skipBox: box);
    }

    private void PhysicalDimensionBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingUi) return;
        if (sender is TextBox box && TryParsePositiveDouble(box.Text, out double parsed))
        {
            double cm = TouchpadConfig.UnitToCm(parsed, _currentUnit);
            if (ReferenceEquals(box, PhysicalWidthBox))
                _config.PhysicalWidthCm = cm;
            else if (ReferenceEquals(box, PhysicalHeightBox))
                _config.PhysicalHeightCm = cm;
        }

        SaveCurrentSettings();
        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private void MarginSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isUpdatingUi || !IsLoaded) return;
        if (sender is not Slider slider) return;

        double cm = slider.Value;
        if (ReferenceEquals(slider, LeftSlider))
            _config.SetEdge(EdgeHandle.Left, cm);
        else if (ReferenceEquals(slider, RightSlider))
            _config.SetEdge(EdgeHandle.Right, cm);
        else if (ReferenceEquals(slider, TopSlider))
            _config.SetEdge(EdgeHandle.Top, cm);
        else if (ReferenceEquals(slider, BottomSlider))
            _config.SetEdge(EdgeHandle.Bottom, cm);

        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private void MarginBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdatingUi || !IsLoaded) return;
        if (sender is not TextBox box) return;

        if (!TryParseNonNegativeDouble(box.Text, out double parsed))
            return;

        double cm = TouchpadConfig.UnitToCm(parsed, _currentUnit);
        if (ReferenceEquals(box, LeftBox))
            _config.SetEdge(EdgeHandle.Left, cm);
        else if (ReferenceEquals(box, RightBox))
            _config.SetEdge(EdgeHandle.Right, cm);
        else if (ReferenceEquals(box, TopBox))
            _config.SetEdge(EdgeHandle.Top, cm);
        else if (ReferenceEquals(box, BottomBox))
            _config.SetEdge(EdgeHandle.Bottom, cm);

        SyncAllUiFromConfig(formatTextBoxes: false, skipBox: box);
    }

    private void MarginBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingUi) return;
        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private void DimensionBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Keyboard.ClearFocus();
            SaveCurrentSettings();
            SyncAllUiFromConfig(formatTextBoxes: true);
            e.Handled = true;
        }
    }

    private void ZeroMarginsButton_Click(object sender, RoutedEventArgs e)
    {
        _config.ResetMargins();
        SyncAllUiFromConfig(formatTextBoxes: true);
    }

    private async void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        HimetricCurtainValues values = _config.ToHimetricValues();
        SetBusy(true);
        try
        {
            ShowStatusBanner(BannerKind.Neutral, "Writing SuperCurtain values to registry...");
            RegistryOperationResult result = await PrecisionTouchpadRegistryService.ApplyWithElevationAsync(values);
            if (result.Success)
            {
                ShowStatusBanner(BannerKind.Neutral, "Registry updated. Restarting Precision Touchpad device...");
                TouchpadRestartResult restart = await TouchpadDeviceRestartService.TryRestartPrecisionTouchpadAsync();

                if (restart.RestartedLive)
                {
                    ShowStatusBanner(BannerKind.Success,
                        $"Applied SuperCurtain values and restarted touchpad ({restart.InstanceId}). New active area is live!");
                }
                else
                {
                    ShowStatusBanner(BannerKind.RebootWarning, restart.Message);
                    MessageBox.Show(
                        this,
                        $"Applied active area settings to:\n{PrecisionTouchpadRegistryService.FullRegistryPath}\n\n" +
                        $"SuperCurtainLeft   = {values.Left}\n" +
                        $"SuperCurtainRight  = {values.Right}\n" +
                        $"SuperCurtainTop    = {values.Top}\n" +
                        $"SuperCurtainBottom = {values.Bottom}\n\n" +
                        $"{restart.Message}",
                        "Applied — Windows Restart Required",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            else if (result.CancelledByUser)
            {
                ShowStatusBanner(BannerKind.Neutral, result.Message);
            }
            else
            {
                ShowStatusBanner(BannerKind.Error, result.Message);
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        MessageBoxResult confirm = MessageBox.Show(
            this,
            "Delete SuperCurtainLeft, SuperCurtainRight, SuperCurtainTop, and SuperCurtainBottom from the registry and reset margins to 0?",
            "Reset Touchpad Deadzone",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
            return;

        SetBusy(true);
        try
        {
            ShowStatusBanner(BannerKind.Neutral, "Removing SuperCurtain* registry keys...");
            RegistryOperationResult result = await PrecisionTouchpadRegistryService.ResetWithElevationAsync();
            if (result.Success)
            {
                _config.ResetMargins();
                SyncAllUiFromConfig(formatTextBoxes: true);

                ShowStatusBanner(BannerKind.Neutral, "Registry reset. Restarting Precision Touchpad device...");
                TouchpadRestartResult restart = await TouchpadDeviceRestartService.TryRestartPrecisionTouchpadAsync();

                if (restart.RestartedLive)
                {
                    ShowStatusBanner(BannerKind.Success,
                        $"Reset to default and restarted touchpad ({restart.InstanceId}). Full touchpad area is live!");
                }
                else
                {
                    ShowStatusBanner(BannerKind.RebootWarning, restart.Message);
                    MessageBox.Show(
                        this,
                        "All SuperCurtain* values have been removed from the registry.\n\n" +
                        $"{restart.Message}",
                        "Reset Complete — Windows Restart Required",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            else if (result.CancelledByUser)
            {
                ShowStatusBanner(BannerKind.Neutral, result.Message);
            }
            else
            {
                ShowStatusBanner(BannerKind.Error, result.Message);
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void CopyPsButton_Click(object sender, RoutedEventArgs e)
    {
        HimetricCurtainValues values = _config.ToHimetricValues();
        string cmd = PrecisionTouchpadRegistryService.GeneratePowerShellApplyCommand(values);
        Clipboard.SetText(cmd);
        ShowStatusBanner(BannerKind.Success,
            "Copied PowerShell command to clipboard! Run it in an Administrator PowerShell window, then restart Windows.");
    }

    private void ExportRegButton_Click(object sender, RoutedEventArgs e)
    {
        HimetricCurtainValues values = _config.ToHimetricValues();
        var dialog = new SaveFileDialog
        {
            Title = "Export Precision Touchpad Registry File",
            Filter = "Registry Files (*.reg)|*.reg|All Files (*.*)|*.*",
            DefaultExt = ".reg",
            FileName = "PrecisionTouchpad_ActiveArea.reg"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        string content = PrecisionTouchpadRegistryService.GenerateRegFileContent(values);
        File.WriteAllText(dialog.FileName, content, Encoding.Unicode);

        ShowStatusBanner(BannerKind.Success,
            $"Exported {Path.GetFileName(dialog.FileName)}. Double-click to merge (requires Admin), then restart Windows.");
    }

    private void SyncAllUiFromConfig(bool formatTextBoxes, TextBox? skipBox = null)
    {
        _isUpdatingUi = true;
        try
        {
            PreviewControl.DisplayUnit = _currentUnit;
            PreviewControl.LockAspectRatio = _config.LockAspectRatio;
            PreviewControl.LockedAspectRatio = _config.LockedAspectRatio;
            PreviewControl.PhysicalWidthCm = _config.PhysicalWidthCm;
            PreviewControl.PhysicalHeightCm = _config.PhysicalHeightCm;
            PreviewControl.LeftCm = _config.LeftCm;
            PreviewControl.RightCm = _config.RightCm;
            PreviewControl.TopCm = _config.TopCm;
            PreviewControl.BottomCm = _config.BottomCm;

            LockAspectToggle.IsChecked = _config.LockAspectRatio;
            AspectRatioText.Text = _config.LockAspectRatio
                ? string.Create(CultureInfo.InvariantCulture, $"Locked ratio: {_config.LockedAspectRatio:F2}:1")
                : string.Create(CultureInfo.InvariantCulture, $"Active ratio: {_config.CurrentAspectRatio:F2}:1");
            AspectRatioText.Foreground = _config.LockAspectRatio
                ? new SolidColorBrush(Color.FromRgb(253, 224, 71))
                : new SolidColorBrush(Color.FromRgb(148, 163, 184));

            if (formatTextBoxes || !ReferenceEquals(skipBox, PhysicalWidthBox))
                PhysicalWidthBox.Text = FormatUnitValue(_config.PhysicalWidthCm);
            if (formatTextBoxes || !ReferenceEquals(skipBox, PhysicalHeightBox))
                PhysicalHeightBox.Text = FormatUnitValue(_config.PhysicalHeightCm);

            LeftSlider.Maximum = Math.Max(0, _config.MaxLeftCm);
            LeftSlider.Value = _config.LeftCm;

            RightSlider.Maximum = Math.Max(0, _config.MaxRightCm);
            RightSlider.Value = _config.RightCm;

            TopSlider.Maximum = Math.Max(0, _config.MaxTopCm);
            TopSlider.Value = _config.TopCm;

            BottomSlider.Maximum = Math.Max(0, _config.MaxBottomCm);
            BottomSlider.Value = _config.BottomCm;

            if (formatTextBoxes || !ReferenceEquals(skipBox, LeftBox))
                LeftBox.Text = FormatUnitValue(_config.LeftCm);
            if (formatTextBoxes || !ReferenceEquals(skipBox, RightBox))
                RightBox.Text = FormatUnitValue(_config.RightCm);
            if (formatTextBoxes || !ReferenceEquals(skipBox, TopBox))
                TopBox.Text = FormatUnitValue(_config.TopCm);
            if (formatTextBoxes || !ReferenceEquals(skipBox, BottomBox))
                BottomBox.Text = FormatUnitValue(_config.BottomCm);

            LeftReadoutText.Text = FormatEdgeReadout(_config.LeftCm, _config.LeftPercent);
            RightReadoutText.Text = FormatEdgeReadout(_config.RightCm, _config.RightPercent);
            TopReadoutText.Text = FormatEdgeReadout(_config.TopCm, _config.TopPercent);
            BottomReadoutText.Text = FormatEdgeReadout(_config.BottomCm, _config.BottomPercent);

            ActiveSummaryText.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Active: {_config.ActiveWidthCm:F2} × {_config.ActiveHeightCm:F2} cm ({_config.ActiveWidthCm * 10:F1} × {_config.ActiveHeightCm * 10:F1} mm) — {_config.ActiveAreaPercent:F1}% area");
            DisabledSummaryText.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Disabled: {_config.DisabledAreaPercent:F1}% • Drag corners, sides, or inside active box");

            HimetricCurtainValues himetric = _config.ToHimetricValues();
            DwordLeftText.Text = FormatDword(himetric.Left);
            DwordRightText.Text = FormatDword(himetric.Right);
            DwordTopText.Text = FormatDword(himetric.Top);
            DwordBottomText.Text = FormatDword(himetric.Bottom);
        }
        finally
        {
            _isUpdatingUi = false;
        }
    }

    private void SetBusy(bool busy)
    {
        ApplyButton.IsEnabled = !busy;
        ResetButton.IsEnabled = !busy;
        CopyPsButton.IsEnabled = !busy;
        ExportRegButton.IsEnabled = !busy;
    }

    private enum BannerKind
    {
        Neutral,
        Success,
        RebootWarning,
        Error
    }

    private void ShowStatusBanner(BannerKind kind, string message)
    {
        StatusBannerText.Text = message;
        switch (kind)
        {
            case BannerKind.RebootWarning:
                StatusBannerBorder.Background = new SolidColorBrush(Color.FromRgb(42, 31, 13));
                StatusBannerBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(217, 119, 6));
                StatusIconText.Text = "↻";
                StatusIconText.Foreground = new SolidColorBrush(Color.FromRgb(251, 191, 36));
                StatusBannerText.Foreground = new SolidColorBrush(Color.FromRgb(254, 243, 199));
                break;
            case BannerKind.Success:
                StatusBannerBorder.Background = new SolidColorBrush(Color.FromRgb(12, 38, 28));
                StatusBannerBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(22, 163, 74));
                StatusIconText.Text = "✓";
                StatusIconText.Foreground = new SolidColorBrush(Color.FromRgb(74, 222, 128));
                StatusBannerText.Foreground = new SolidColorBrush(Color.FromRgb(220, 252, 231));
                break;
            case BannerKind.Error:
                StatusBannerBorder.Background = new SolidColorBrush(Color.FromRgb(45, 18, 22));
                StatusBannerBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(220, 38, 38));
                StatusIconText.Text = "!";
                StatusIconText.Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113));
                StatusBannerText.Foreground = new SolidColorBrush(Color.FromRgb(254, 226, 226));
                break;
            default:
                StatusBannerBorder.Background = new SolidColorBrush(Color.FromRgb(19, 23, 34));
                StatusBannerBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(35, 41, 56));
                StatusIconText.Text = "ℹ";
                StatusIconText.Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248));
                StatusBannerText.Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225));
                break;
        }
    }

    private string FormatUnitValue(double cm)
    {
        double val = TouchpadConfig.CmToUnit(cm, _currentUnit);
        return _currentUnit == LengthUnit.Mm
            ? val.ToString("F1", CultureInfo.InvariantCulture)
            : val.ToString("F2", CultureInfo.InvariantCulture);
    }

    private static string FormatEdgeReadout(double cm, double percent) =>
        string.Create(CultureInfo.InvariantCulture, $"{cm:F2} cm ({percent:F1}%)");

    private static string FormatDword(uint value) =>
        string.Create(CultureInfo.InvariantCulture, $"{value} (0x{value:X8})");

    private static bool TryParsePositiveDouble(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value > 0;

    private static bool TryParseNonNegativeDouble(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0;
}
