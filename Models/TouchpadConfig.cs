using System;

namespace PrecisionTouchpadConfigurator.Models;

public enum LengthUnit
{
    Cm,
    Mm
}

public enum EdgeHandle
{
    Left,
    Right,
    Top,
    Bottom
}

public enum CornerHandle
{
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight
}

/// <summary>
/// Represents the 4 Himetric DWORD values written to the Windows Precision TouchPad registry key.
/// 1000 Himetric units = 1 cm.
/// </summary>
public readonly record struct HimetricCurtainValues(
    uint Left,
    uint Right,
    uint Top,
    uint Bottom)
{
    public static HimetricCurtainValues Zero => new(0, 0, 0, 0);
}

/// <summary>
/// Snapshot of existing SuperCurtain* values read from the Windows registry.
/// </summary>
public readonly record struct RegistryCurtainState(
    bool KeyExists,
    uint? Left,
    uint? Right,
    uint? Top,
    uint? Bottom)
{
    public bool HasAnyValues =>
        Left.HasValue || Right.HasValue || Top.HasValue || Bottom.HasValue;
}

/// <summary>
/// Holds physical touchpad dimensions and deadzone margins in centimeters,
/// with unit conversion, clamping, aspect-ratio locking, corner resizing,
/// percentage, and Himetric DWORD calculations.
/// </summary>
public sealed class TouchpadConfig
{
    public const double HimetricPerCm = 1000.0;
    public const double DefaultWidthCm = 12.0;
    public const double DefaultHeightCm = 8.0;
    public const double MinPhysicalDimensionCm = 1.0;
    public const double MaxPhysicalDimensionCm = 50.0;
    public const double DefaultMinActiveSpanCm = 0.5;

    private double _physicalWidthCm = DefaultWidthCm;
    private double _physicalHeightCm = DefaultHeightCm;
    private double _leftCm;
    private double _rightCm;
    private double _topCm;
    private double _bottomCm;
    private bool _lockAspectRatio;
    private double _lockedAspectRatio = DefaultWidthCm / DefaultHeightCm;

    public double PhysicalWidthCm
    {
        get => _physicalWidthCm;
        set
        {
            _physicalWidthCm = Math.Clamp(Sanitize(value, DefaultWidthCm), MinPhysicalDimensionCm, MaxPhysicalDimensionCm);
            ClampHorizontalMargins();
            EnsureAspectRatioInvariant();
        }
    }

    public double PhysicalHeightCm
    {
        get => _physicalHeightCm;
        set
        {
            _physicalHeightCm = Math.Clamp(Sanitize(value, DefaultHeightCm), MinPhysicalDimensionCm, MaxPhysicalDimensionCm);
            ClampVerticalMargins();
            EnsureAspectRatioInvariant();
        }
    }

    public double LeftCm
    {
        get => _leftCm;
        set
        {
            double max = Math.Max(0, _physicalWidthCm - MinActiveWidthCm - _rightCm);
            _leftCm = Math.Clamp(Sanitize(value, 0), 0, max);
        }
    }

    public double RightCm
    {
        get => _rightCm;
        set
        {
            double max = Math.Max(0, _physicalWidthCm - MinActiveWidthCm - _leftCm);
            _rightCm = Math.Clamp(Sanitize(value, 0), 0, max);
        }
    }

    public double TopCm
    {
        get => _topCm;
        set
        {
            double max = Math.Max(0, _physicalHeightCm - MinActiveHeightCm - _bottomCm);
            _topCm = Math.Clamp(Sanitize(value, 0), 0, max);
        }
    }

    public double BottomCm
    {
        get => _bottomCm;
        set
        {
            double max = Math.Max(0, _physicalHeightCm - MinActiveHeightCm - _topCm);
            _bottomCm = Math.Clamp(Sanitize(value, 0), 0, max);
        }
    }

    public bool LockAspectRatio => _lockAspectRatio;
    public double LockedAspectRatio => _lockedAspectRatio;
    public double CurrentAspectRatio => ActiveHeightCm > 1e-6 ? ActiveWidthCm / ActiveHeightCm : 1.0;

    public double MinActiveWidthCm => Math.Min(DefaultMinActiveSpanCm, _physicalWidthCm * 0.15);
    public double MinActiveHeightCm => Math.Min(DefaultMinActiveSpanCm, _physicalHeightCm * 0.15);

    public double MaxLeftCm => Math.Max(0, _physicalWidthCm - MinActiveWidthCm - _rightCm);
    public double MaxRightCm => Math.Max(0, _physicalWidthCm - MinActiveWidthCm - _leftCm);
    public double MaxTopCm => Math.Max(0, _physicalHeightCm - MinActiveHeightCm - _bottomCm);
    public double MaxBottomCm => Math.Max(0, _physicalHeightCm - MinActiveHeightCm - _topCm);

    public double ActiveWidthCm => Math.Max(0, _physicalWidthCm - _leftCm - _rightCm);
    public double ActiveHeightCm => Math.Max(0, _physicalHeightCm - _topCm - _bottomCm);

    public double LeftPercent => _physicalWidthCm > 0 ? (_leftCm / _physicalWidthCm) * 100.0 : 0;
    public double RightPercent => _physicalWidthCm > 0 ? (_rightCm / _physicalWidthCm) * 100.0 : 0;
    public double TopPercent => _physicalHeightCm > 0 ? (_topCm / _physicalHeightCm) * 100.0 : 0;
    public double BottomPercent => _physicalHeightCm > 0 ? (_bottomCm / _physicalHeightCm) * 100.0 : 0;

    public double ActiveAreaPercent
    {
        get
        {
            double totalArea = _physicalWidthCm * _physicalHeightCm;
            if (totalArea <= 0) return 0;
            return ((ActiveWidthCm * ActiveHeightCm) / totalArea) * 100.0;
        }
    }

    public double DisabledAreaPercent => Math.Clamp(100.0 - ActiveAreaPercent, 0, 100.0);

    public void SetAspectRatioLock(bool enabled, double? explicitRatio = null)
    {
        if (enabled)
        {
            double target = explicitRatio ?? CurrentAspectRatio;
            _lockedAspectRatio = Math.Clamp(Sanitize(target, 1.0), 0.05, 20.0);
            _lockAspectRatio = true;
        }
        else
        {
            _lockAspectRatio = false;
        }
    }

    /// <summary>
    /// Sets a target active-area aspect ratio (width / height), enables locking,
    /// and fits the active area centered within the current bounds.
    /// </summary>
    public void ApplyPresetAspectRatio(double targetRatio)
    {
        double ratio = Math.Clamp(Sanitize(targetRatio, 1.0), 0.05, 20.0);
        _lockedAspectRatio = ratio;
        _lockAspectRatio = true;

        double centerX = _leftCm + ActiveWidthCm / 2.0;
        double centerY = _topCm + ActiveHeightCm / 2.0;

        double maxW = Math.Min(_physicalWidthCm, _physicalHeightCm * ratio);
        double minW = Math.Min(maxW, Math.Max(MinActiveWidthCm, MinActiveHeightCm * ratio));

        // Fit inside current active area if possible without growing beyond pad
        double desiredW = Math.Min(ActiveWidthCm, ActiveHeightCm * ratio);
        double newW = Math.Clamp(desiredW, minW, maxW);
        double newH = newW / ratio;

        double newLeft = Math.Clamp(centerX - newW / 2.0, 0, Math.Max(0, _physicalWidthCm - newW));
        double newTop = Math.Clamp(centerY - newH / 2.0, 0, Math.Max(0, _physicalHeightCm - newH));

        _leftCm = newLeft;
        _rightCm = Math.Max(0, _physicalWidthCm - newW - newLeft);
        _topCm = newTop;
        _bottomCm = Math.Max(0, _physicalHeightCm - newH - newTop);
    }

    /// <summary>
    /// Adjusts a single edge margin, maintaining the locked aspect ratio if enabled.
    /// </summary>
    public void SetEdge(EdgeHandle edge, double requestedMarginCm)
    {
        double cleanReq = Math.Max(0, Sanitize(requestedMarginCm, 0));
        if (!_lockAspectRatio)
        {
            switch (edge)
            {
                case EdgeHandle.Left: LeftCm = cleanReq; break;
                case EdgeHandle.Right: RightCm = cleanReq; break;
                case EdgeHandle.Top: TopCm = cleanReq; break;
                case EdgeHandle.Bottom: BottomCm = cleanReq; break;
            }
            return;
        }

        double ratio = _lockedAspectRatio;
        if (edge is EdgeHandle.Left or EdgeHandle.Right)
        {
            double fixedOpp = edge == EdgeHandle.Left ? _rightCm : _leftCm;
            double maxW = Math.Min(Math.Max(0, _physicalWidthCm - fixedOpp), _physicalHeightCm * ratio);
            double minW = Math.Min(maxW, Math.Max(MinActiveWidthCm, MinActiveHeightCm * ratio));

            double desiredW = _physicalWidthCm - fixedOpp - cleanReq;
            double newW = Math.Clamp(desiredW, minW, maxW);
            double newH = newW / ratio;

            double newMargin = Math.Max(0, _physicalWidthCm - fixedOpp - newW);
            if (edge == EdgeHandle.Left)
                _leftCm = newMargin;
            else
                _rightCm = newMargin;

            double centerY = _topCm + ActiveHeightCm / 2.0;
            double newTop = Math.Clamp(centerY - newH / 2.0, 0, Math.Max(0, _physicalHeightCm - newH));
            _topCm = newTop;
            _bottomCm = Math.Max(0, _physicalHeightCm - newH - newTop);
        }
        else
        {
            double fixedOpp = edge == EdgeHandle.Top ? _bottomCm : _topCm;
            double maxH = Math.Min(Math.Max(0, _physicalHeightCm - fixedOpp), _physicalWidthCm / ratio);
            double minH = Math.Min(maxH, Math.Max(MinActiveHeightCm, MinActiveWidthCm / ratio));

            double desiredH = _physicalHeightCm - fixedOpp - cleanReq;
            double newH = Math.Clamp(desiredH, minH, maxH);
            double newW = newH * ratio;

            double newMargin = Math.Max(0, _physicalHeightCm - fixedOpp - newH);
            if (edge == EdgeHandle.Top)
                _topCm = newMargin;
            else
                _bottomCm = newMargin;

            double centerX = _leftCm + ActiveWidthCm / 2.0;
            double newLeft = Math.Clamp(centerX - newW / 2.0, 0, Math.Max(0, _physicalWidthCm - newW));
            _leftCm = newLeft;
            _rightCm = Math.Max(0, _physicalWidthCm - newW - newLeft);
        }
    }

    /// <summary>
    /// Adjusts two adjacent edges simultaneously from a corner drag,
    /// pinning the opposite corner and honoring aspect ratio lock when enabled.
    /// </summary>
    public void SetCorner(CornerHandle corner, double requestedHorizMarginCm, double requestedVertMarginCm)
    {
        double cleanHoriz = Math.Max(0, Sanitize(requestedHorizMarginCm, 0));
        double cleanVert = Math.Max(0, Sanitize(requestedVertMarginCm, 0));

        if (!_lockAspectRatio)
        {
            switch (corner)
            {
                case CornerHandle.TopLeft:
                    LeftCm = cleanHoriz;
                    TopCm = cleanVert;
                    break;
                case CornerHandle.TopRight:
                    RightCm = cleanHoriz;
                    TopCm = cleanVert;
                    break;
                case CornerHandle.BottomLeft:
                    LeftCm = cleanHoriz;
                    BottomCm = cleanVert;
                    break;
                case CornerHandle.BottomRight:
                    RightCm = cleanHoriz;
                    BottomCm = cleanVert;
                    break;
            }
            return;
        }

        double ratio = _lockedAspectRatio;
        double fixedHorizOpp = corner is CornerHandle.TopLeft or CornerHandle.BottomLeft ? _rightCm : _leftCm;
        double fixedVertOpp = corner is CornerHandle.TopLeft or CornerHandle.TopRight ? _bottomCm : _topCm;

        double maxW = Math.Max(0, _physicalWidthCm - fixedHorizOpp);
        double maxH = Math.Max(0, _physicalHeightCm - fixedVertOpp);
        double maxAllowedW = Math.Min(maxW, maxH * ratio);
        double minW = Math.Min(maxAllowedW, Math.Max(MinActiveWidthCm, MinActiveHeightCm * ratio));

        double rawW = Math.Max(0, _physicalWidthCm - fixedHorizOpp - cleanHoriz);
        double rawH = Math.Max(0, _physicalHeightCm - fixedVertOpp - cleanVert);
        double desiredW = 0.5 * (rawW + rawH * ratio);

        double newW = Math.Clamp(desiredW, minW, maxAllowedW);
        double newH = newW / ratio;

        double newHoriz = Math.Max(0, _physicalWidthCm - fixedHorizOpp - newW);
        double newVert = Math.Max(0, _physicalHeightCm - fixedVertOpp - newH);

        if (corner is CornerHandle.TopLeft or CornerHandle.BottomLeft)
            _leftCm = newHoriz;
        else
            _rightCm = newHoriz;

        if (corner is CornerHandle.TopLeft or CornerHandle.TopRight)
            _topCm = newVert;
        else
            _bottomCm = newVert;
    }

    /// <summary>
    /// Moves the active rectangle without changing its active width or height.
    /// </summary>
    public void MoveActiveArea(double requestedLeftCm, double requestedTopCm)
    {
        double activeW = ActiveWidthCm;
        double activeH = ActiveHeightCm;
        double maxLeft = Math.Max(0, _physicalWidthCm - activeW);
        double maxTop = Math.Max(0, _physicalHeightCm - activeH);

        _leftCm = Math.Clamp(Sanitize(requestedLeftCm, _leftCm), 0, maxLeft);
        _rightCm = Math.Max(0, _physicalWidthCm - activeW - _leftCm);
        _topCm = Math.Clamp(Sanitize(requestedTopCm, _topCm), 0, maxTop);
        _bottomCm = Math.Max(0, _physicalHeightCm - activeH - _topCm);
    }

    public HimetricCurtainValues ToHimetricValues() =>
        new(
            CmToHimetric(_leftCm),
            CmToHimetric(_rightCm),
            CmToHimetric(_topCm),
            CmToHimetric(_bottomCm));

    public void LoadFromHimetric(uint left, uint right, uint top, uint bottom)
    {
        _leftCm = 0;
        _rightCm = 0;
        _topCm = 0;
        _bottomCm = 0;

        LeftCm = HimetricToCm(left);
        RightCm = HimetricToCm(right);
        TopCm = HimetricToCm(top);
        BottomCm = HimetricToCm(bottom);

        if (_lockAspectRatio)
        {
            _lockedAspectRatio = Math.Clamp(CurrentAspectRatio, 0.05, 20.0);
        }
    }

    public void ResetMargins()
    {
        _leftCm = 0;
        _rightCm = 0;
        _topCm = 0;
        _bottomCm = 0;

        if (_lockAspectRatio)
        {
            _lockedAspectRatio = Math.Clamp(CurrentAspectRatio, 0.05, 20.0);
        }
    }

    public TouchpadConfig Clone()
    {
        var copy = new TouchpadConfig
        {
            _physicalWidthCm = _physicalWidthCm,
            _physicalHeightCm = _physicalHeightCm,
            _leftCm = _leftCm,
            _rightCm = _rightCm,
            _topCm = _topCm,
            _bottomCm = _bottomCm,
            _lockAspectRatio = _lockAspectRatio,
            _lockedAspectRatio = _lockedAspectRatio
        };
        return copy;
    }

    public void CopyMarginsFrom(TouchpadConfig source)
    {
        _leftCm = source._leftCm;
        _rightCm = source._rightCm;
        _topCm = source._topCm;
        _bottomCm = source._bottomCm;
    }

    public static uint CmToHimetric(double cm)
    {
        if (double.IsNaN(cm) || double.IsInfinity(cm) || cm <= 0)
            return 0;

        double scaled = Math.Round(cm * HimetricPerCm, MidpointRounding.AwayFromZero);
        if (scaled >= uint.MaxValue)
            return uint.MaxValue;
        return (uint)scaled;
    }

    public static double HimetricToCm(uint himetric) => himetric / HimetricPerCm;

    public static double CmToUnit(double cm, LengthUnit unit) =>
        unit == LengthUnit.Mm ? cm * 10.0 : cm;

    public static double UnitToCm(double value, LengthUnit unit) =>
        unit == LengthUnit.Mm ? value / 10.0 : value;

    private void ClampHorizontalMargins()
    {
        double maxTotal = Math.Max(0, _physicalWidthCm - MinActiveWidthCm);
        if (_leftCm + _rightCm <= maxTotal) return;

        double total = _leftCm + _rightCm;
        if (total <= 0)
        {
            _leftCm = 0;
            _rightCm = 0;
            return;
        }

        double ratio = maxTotal / total;
        _leftCm *= ratio;
        _rightCm *= ratio;
    }

    private void ClampVerticalMargins()
    {
        double maxTotal = Math.Max(0, _physicalHeightCm - MinActiveHeightCm);
        if (_topCm + _bottomCm <= maxTotal) return;

        double total = _topCm + _bottomCm;
        if (total <= 0)
        {
            _topCm = 0;
            _bottomCm = 0;
            return;
        }

        double ratio = maxTotal / total;
        _topCm *= ratio;
        _bottomCm *= ratio;
    }

    private void EnsureAspectRatioInvariant()
    {
        if (!_lockAspectRatio)
            return;

        double ratio = _lockedAspectRatio;
        double centerX = _leftCm + ActiveWidthCm / 2.0;
        double centerY = _topCm + ActiveHeightCm / 2.0;

        double maxW = Math.Min(_physicalWidthCm, _physicalHeightCm * ratio);
        double minW = Math.Min(maxW, Math.Max(MinActiveWidthCm, MinActiveHeightCm * ratio));

        double newW = Math.Clamp(ActiveWidthCm, minW, maxW);
        double newH = newW / ratio;

        double newLeft = Math.Clamp(centerX - newW / 2.0, 0, Math.Max(0, _physicalWidthCm - newW));
        double newTop = Math.Clamp(centerY - newH / 2.0, 0, Math.Max(0, _physicalHeightCm - newH));

        _leftCm = newLeft;
        _rightCm = Math.Max(0, _physicalWidthCm - newW - newLeft);
        _topCm = newTop;
        _bottomCm = Math.Max(0, _physicalHeightCm - newH - newTop);
    }

    private static double Sanitize(double value, double fallback) =>
        double.IsNaN(value) || double.IsInfinity(value) ? fallback : value;
}
