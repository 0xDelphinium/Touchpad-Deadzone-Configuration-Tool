using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using PrecisionTouchpadConfigurator.Models;

namespace PrecisionTouchpadConfigurator.Controls;

/// <summary>
/// Interactive OpenTabletDriver-style visual preview of the physical touchpad,
/// cropped deadzones, and draggable edges, corners, and active area.
/// </summary>
public sealed class TouchpadPreviewControl : FrameworkElement
{
    private enum DragMode
    {
        None,
        LeftEdge,
        RightEdge,
        TopEdge,
        BottomEdge,
        TopLeftCorner,
        TopRightCorner,
        BottomLeftCorner,
        BottomRightCorner,
        MoveActiveArea
    }

    public static readonly DependencyProperty PhysicalWidthCmProperty =
        DependencyProperty.Register(nameof(PhysicalWidthCm), typeof(double), typeof(TouchpadPreviewControl),
            new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PhysicalHeightCmProperty =
        DependencyProperty.Register(nameof(PhysicalHeightCm), typeof(double), typeof(TouchpadPreviewControl),
            new FrameworkPropertyMetadata(8.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LeftCmProperty =
        DependencyProperty.Register(nameof(LeftCm), typeof(double), typeof(TouchpadPreviewControl),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RightCmProperty =
        DependencyProperty.Register(nameof(RightCm), typeof(double), typeof(TouchpadPreviewControl),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TopCmProperty =
        DependencyProperty.Register(nameof(TopCm), typeof(double), typeof(TouchpadPreviewControl),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BottomCmProperty =
        DependencyProperty.Register(nameof(BottomCm), typeof(double), typeof(TouchpadPreviewControl),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DisplayUnitProperty =
        DependencyProperty.Register(nameof(DisplayUnit), typeof(LengthUnit), typeof(TouchpadPreviewControl),
            new FrameworkPropertyMetadata(LengthUnit.Cm, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LockAspectRatioProperty =
        DependencyProperty.Register(nameof(LockAspectRatio), typeof(bool), typeof(TouchpadPreviewControl),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LockedAspectRatioProperty =
        DependencyProperty.Register(nameof(LockedAspectRatio), typeof(double), typeof(TouchpadPreviewControl),
            new FrameworkPropertyMetadata(1.5, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Brush ViewportBgBrush = CreateFrozenBrush(Color.FromRgb(13, 16, 23));
    private static readonly Brush TouchpadBaseBrush = CreateFrozenBrush(Color.FromRgb(30, 35, 46));
    private static readonly Brush DisabledFillBrush = CreateFrozenBrush(Color.FromArgb(115, 220, 38, 38));
    private static readonly Brush DisabledGrayTintBrush = CreateFrozenBrush(Color.FromArgb(110, 71, 85, 105));
    private static readonly Brush ActiveFillBrush = CreateFrozenBrush(Color.FromArgb(46, 56, 189, 248));
    private static readonly Brush ActiveBaseBrush = CreateFrozenBrush(Color.FromRgb(18, 28, 45));
    private static readonly Brush LabelPrimaryBrush = CreateFrozenBrush(Color.FromRgb(241, 245, 249));
    private static readonly Brush LabelMutedBrush = CreateFrozenBrush(Color.FromRgb(148, 163, 184));
    private static readonly Brush LabelDangerBrush = CreateFrozenBrush(Color.FromRgb(252, 165, 165));
    private static readonly Brush LabelAccentBrush = CreateFrozenBrush(Color.FromRgb(125, 211, 252));
    private static readonly Brush LabelLockBrush = CreateFrozenBrush(Color.FromRgb(253, 224, 71));
    private static readonly Brush HandleNormalBrush = CreateFrozenBrush(Color.FromRgb(56, 189, 248));
    private static readonly Brush HandleHotBrush = CreateFrozenBrush(Color.FromRgb(186, 230, 253));

    private static readonly Pen TouchpadOutlinePen = CreateFrozenPen(Color.FromRgb(71, 85, 105), 1.5);
    private static readonly Pen ActiveBorderPen = CreateFrozenPen(Color.FromRgb(56, 189, 248), 2.0);
    private static readonly Pen ActiveGridPen = CreateFrozenPen(Color.FromArgb(45, 56, 189, 248), 1.0);
    private static readonly Pen EdgeGuidePen = CreateFrozenPen(Color.FromArgb(140, 148, 163, 184), 1.0);
    private static readonly Pen CornerOutlinePen = CreateFrozenPen(Color.FromRgb(15, 23, 42), 1.5);
    private static readonly Brush DisabledHatchBrush = CreateDisabledHatchBrush();

    private DragMode _dragMode = DragMode.None;
    private DragMode _hoverMode = DragMode.None;
    private Point _dragStartPoint;
    private TouchpadConfig? _dragStartConfig;

    public double PhysicalWidthCm
    {
        get => (double)GetValue(PhysicalWidthCmProperty);
        set => SetValue(PhysicalWidthCmProperty, value);
    }

    public double PhysicalHeightCm
    {
        get => (double)GetValue(PhysicalHeightCmProperty);
        set => SetValue(PhysicalHeightCmProperty, value);
    }

    public double LeftCm
    {
        get => (double)GetValue(LeftCmProperty);
        set => SetValue(LeftCmProperty, value);
    }

    public double RightCm
    {
        get => (double)GetValue(RightCmProperty);
        set => SetValue(RightCmProperty, value);
    }

    public double TopCm
    {
        get => (double)GetValue(TopCmProperty);
        set => SetValue(TopCmProperty, value);
    }

    public double BottomCm
    {
        get => (double)GetValue(BottomCmProperty);
        set => SetValue(BottomCmProperty, value);
    }

    public LengthUnit DisplayUnit
    {
        get => (LengthUnit)GetValue(DisplayUnitProperty);
        set => SetValue(DisplayUnitProperty, value);
    }

    public bool LockAspectRatio
    {
        get => (bool)GetValue(LockAspectRatioProperty);
        set => SetValue(LockAspectRatioProperty, value);
    }

    public double LockedAspectRatio
    {
        get => (double)GetValue(LockedAspectRatioProperty);
        set => SetValue(LockedAspectRatioProperty, value);
    }

    public event Action<double, double, double, double>? MarginsChanged;

    public TouchpadPreviewControl()
    {
        ClipToBounds = true;
        SnapsToDevicePixels = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        Rect bounds = new(0, 0, ActualWidth, ActualHeight);
        if (bounds.Width <= 20 || bounds.Height <= 20)
            return;

        dc.DrawRoundedRectangle(ViewportBgBrush, null, bounds, 8, 8);

        Rect padRect = GetTouchpadRect();
        if (padRect.Width <= 4 || padRect.Height <= 4)
            return;

        double wCm = Math.Max(0.1, PhysicalWidthCm);
        double hCm = Math.Max(0.1, PhysicalHeightCm);

        dc.DrawRoundedRectangle(TouchpadBaseBrush, TouchpadOutlinePen, padRect, 6, 6);

        var padClip = new RectangleGeometry(padRect, 6, 6);
        dc.PushClip(padClip);

        dc.DrawRectangle(DisabledGrayTintBrush, null, padRect);
        dc.DrawRectangle(DisabledFillBrush, null, padRect);
        dc.DrawRectangle(DisabledHatchBrush, null, padRect);

        Rect activeRect = GetActiveRect(padRect, wCm, hCm);

        dc.DrawRectangle(ActiveBaseBrush, null, activeRect);
        dc.DrawRectangle(ActiveFillBrush, null, activeRect);

        DrawActiveGrid(dc, activeRect);
        dc.DrawRectangle(null, ActiveBorderPen, activeRect);
        DrawCroppedStripLabels(dc, padRect, activeRect, wCm, hCm);

        dc.Pop();

        DrawOuterDimensionLabels(dc, padRect, wCm, hCm);
        DrawActiveAreaReadout(dc, activeRect, wCm, hCm);
        DrawEdgeAndCornerHandles(dc, activeRect);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point pos = e.GetPosition(this);

        if (_dragMode != DragMode.None)
        {
            HandleDrag(pos);
            return;
        }

        DragMode hit = HitTest(pos);
        if (hit != _hoverMode)
        {
            _hoverMode = hit;
            Cursor = hit switch
            {
                DragMode.TopLeftCorner or DragMode.BottomRightCorner => Cursors.SizeNWSE,
                DragMode.TopRightCorner or DragMode.BottomLeftCorner => Cursors.SizeNESW,
                DragMode.LeftEdge or DragMode.RightEdge => Cursors.SizeWE,
                DragMode.TopEdge or DragMode.BottomEdge => Cursors.SizeNS,
                DragMode.MoveActiveArea => Cursors.SizeAll,
                _ => Cursors.Arrow
            };
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Point pos = e.GetPosition(this);
        DragMode hit = HitTest(pos);
        if (hit == DragMode.None)
            return;

        _dragMode = hit;
        _dragStartPoint = pos;

        var start = new TouchpadConfig
        {
            PhysicalWidthCm = Math.Max(TouchpadConfig.MinPhysicalDimensionCm, PhysicalWidthCm),
            PhysicalHeightCm = Math.Max(TouchpadConfig.MinPhysicalDimensionCm, PhysicalHeightCm),
            LeftCm = LeftCm,
            RightCm = RightCm,
            TopCm = TopCm,
            BottomCm = BottomCm
        };
        if (LockAspectRatio)
        {
            start.SetAspectRatioLock(true, LockedAspectRatio);
        }

        _dragStartConfig = start;
        CaptureMouse();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragMode != DragMode.None)
        {
            _dragMode = DragMode.None;
            _dragStartConfig = null;
            ReleaseMouseCapture();
            InvalidateVisual();
            e.Handled = true;
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_dragMode == DragMode.None && _hoverMode != DragMode.None)
        {
            _hoverMode = DragMode.None;
            Cursor = Cursors.Arrow;
            InvalidateVisual();
        }
    }

    private void HandleDrag(Point currentPos)
    {
        if (_dragStartConfig is null)
            return;

        Rect padRect = GetTouchpadRect();
        if (padRect.Width <= 1 || padRect.Height <= 1)
            return;

        double wCm = _dragStartConfig.PhysicalWidthCm;
        double hCm = _dragStartConfig.PhysicalHeightCm;

        double dxCm = ((currentPos.X - _dragStartPoint.X) / padRect.Width) * wCm;
        double dyCm = ((currentPos.Y - _dragStartPoint.Y) / padRect.Height) * hCm;

        TouchpadConfig working = _dragStartConfig.Clone();
        working.SetAspectRatioLock(LockAspectRatio);

        switch (_dragMode)
        {
            case DragMode.LeftEdge:
                working.SetEdge(EdgeHandle.Left, SnapCm(_dragStartConfig.LeftCm + dxCm));
                break;
            case DragMode.RightEdge:
                working.SetEdge(EdgeHandle.Right, SnapCm(_dragStartConfig.RightCm - dxCm));
                break;
            case DragMode.TopEdge:
                working.SetEdge(EdgeHandle.Top, SnapCm(_dragStartConfig.TopCm + dyCm));
                break;
            case DragMode.BottomEdge:
                working.SetEdge(EdgeHandle.Bottom, SnapCm(_dragStartConfig.BottomCm - dyCm));
                break;
            case DragMode.TopLeftCorner:
                working.SetCorner(CornerHandle.TopLeft,
                    SnapCm(_dragStartConfig.LeftCm + dxCm),
                    SnapCm(_dragStartConfig.TopCm + dyCm));
                break;
            case DragMode.TopRightCorner:
                working.SetCorner(CornerHandle.TopRight,
                    SnapCm(_dragStartConfig.RightCm - dxCm),
                    SnapCm(_dragStartConfig.TopCm + dyCm));
                break;
            case DragMode.BottomLeftCorner:
                working.SetCorner(CornerHandle.BottomLeft,
                    SnapCm(_dragStartConfig.LeftCm + dxCm),
                    SnapCm(_dragStartConfig.BottomCm - dyCm));
                break;
            case DragMode.BottomRightCorner:
                working.SetCorner(CornerHandle.BottomRight,
                    SnapCm(_dragStartConfig.RightCm - dxCm),
                    SnapCm(_dragStartConfig.BottomCm - dyCm));
                break;
            case DragMode.MoveActiveArea:
                working.MoveActiveArea(
                    SnapCm(_dragStartConfig.LeftCm + dxCm),
                    SnapCm(_dragStartConfig.TopCm + dyCm));
                break;
        }

        MarginsChanged?.Invoke(working.LeftCm, working.RightCm, working.TopCm, working.BottomCm);
    }

    private static double SnapCm(double val) => Math.Round(val, 2, MidpointRounding.AwayFromZero);

    private DragMode HitTest(Point pos)
    {
        Rect padRect = GetTouchpadRect();
        if (padRect.Width <= 4 || padRect.Height <= 4)
            return DragMode.None;

        Rect activeRect = GetActiveRect(padRect, Math.Max(0.1, PhysicalWidthCm), Math.Max(0.1, PhysicalHeightCm));

        // 1. Prioritize corner handles so corners are always easy to grab.
        const double cornerHitRadius = 11.0;
        (DragMode mode, Point corner)[] corners =
        [
            (DragMode.TopLeftCorner, activeRect.TopLeft),
            (DragMode.TopRightCorner, activeRect.TopRight),
            (DragMode.BottomLeftCorner, activeRect.BottomLeft),
            (DragMode.BottomRightCorner, activeRect.BottomRight)
        ];

        DragMode bestCorner = DragMode.None;
        double bestCornerDist = cornerHitRadius;
        foreach ((DragMode mode, Point corner) in corners)
        {
            double dist = (pos - corner).Length;
            if (dist <= bestCornerDist)
            {
                bestCornerDist = dist;
                bestCorner = mode;
            }
        }

        if (bestCorner != DragMode.None)
            return bestCorner;

        // 2. Side edges
        const double edgeTolerance = 9.0;
        bool withinY = pos.Y >= activeRect.Top - edgeTolerance && pos.Y <= activeRect.Bottom + edgeTolerance;
        bool withinX = pos.X >= activeRect.Left - edgeTolerance && pos.X <= activeRect.Right + edgeTolerance;

        double distLeft = Math.Abs(pos.X - activeRect.Left);
        double distRight = Math.Abs(pos.X - activeRect.Right);
        double distTop = Math.Abs(pos.Y - activeRect.Top);
        double distBottom = Math.Abs(pos.Y - activeRect.Bottom);

        double bestDist = edgeTolerance;
        DragMode bestEdge = DragMode.None;

        if (withinY && distLeft <= bestDist)
        {
            bestDist = distLeft;
            bestEdge = DragMode.LeftEdge;
        }

        if (withinY && distRight <= bestDist)
        {
            bestDist = distRight;
            bestEdge = DragMode.RightEdge;
        }

        if (withinX && distTop <= bestDist)
        {
            bestDist = distTop;
            bestEdge = DragMode.TopEdge;
        }

        if (withinX && distBottom <= bestDist)
        {
            bestEdge = DragMode.BottomEdge;
        }

        if (bestEdge != DragMode.None)
            return bestEdge;

        // 3. Inside active area -> move active window
        if (activeRect.Contains(pos))
            return DragMode.MoveActiveArea;

        return DragMode.None;
    }

    private Rect GetTouchpadRect()
    {
        const double padLeft = 72.0;
        const double padRight = 28.0;
        const double padTop = 36.0;
        const double padBottom = 26.0;

        double availW = Math.Max(10.0, ActualWidth - padLeft - padRight);
        double availH = Math.Max(10.0, ActualHeight - padTop - padBottom);

        double wCm = Math.Max(0.1, PhysicalWidthCm);
        double hCm = Math.Max(0.1, PhysicalHeightCm);
        double aspect = wCm / hCm;

        double drawW;
        double drawH;
        if (availW / availH > aspect)
        {
            drawH = availH;
            drawW = drawH * aspect;
        }
        else
        {
            drawW = availW;
            drawH = drawW / aspect;
        }

        double x = padLeft + (availW - drawW) / 2.0;
        double y = padTop + (availH - drawH) / 2.0;
        return new Rect(x, y, drawW, drawH);
    }

    private Rect GetActiveRect(Rect padRect, double wCm, double hCm)
    {
        double leftFrac = Math.Clamp(LeftCm / wCm, 0, 1);
        double rightFrac = Math.Clamp(RightCm / wCm, 0, 1);
        double topFrac = Math.Clamp(TopCm / hCm, 0, 1);
        double bottomFrac = Math.Clamp(BottomCm / hCm, 0, 1);

        double x1 = padRect.Left + leftFrac * padRect.Width;
        double x2 = padRect.Right - rightFrac * padRect.Width;
        double y1 = padRect.Top + topFrac * padRect.Height;
        double y2 = padRect.Bottom - bottomFrac * padRect.Height;

        if (x2 < x1) x2 = x1;
        if (y2 < y1) y2 = y1;

        return new Rect(x1, y1, Math.Max(1, x2 - x1), Math.Max(1, y2 - y1));
    }

    private static void DrawActiveGrid(DrawingContext dc, Rect activeRect)
    {
        if (activeRect.Width < 24 || activeRect.Height < 24)
            return;

        const int divisions = 4;
        for (int i = 1; i < divisions; i++)
        {
            double x = activeRect.Left + (activeRect.Width * i) / divisions;
            dc.DrawLine(ActiveGridPen, new Point(x, activeRect.Top), new Point(x, activeRect.Bottom));

            double y = activeRect.Top + (activeRect.Height * i) / divisions;
            dc.DrawLine(ActiveGridPen, new Point(activeRect.Left, y), new Point(activeRect.Right, y));
        }

        Point center = new(activeRect.Left + activeRect.Width / 2.0, activeRect.Top + activeRect.Height / 2.0);
        dc.DrawEllipse(LabelAccentBrush, null, center, 2.5, 2.5);
    }

    private void DrawOuterDimensionLabels(DrawingContext dc, Rect padRect, double wCm, double hCm)
    {
        double guideY = padRect.Top - 10;
        dc.DrawLine(EdgeGuidePen, new Point(padRect.Left, guideY), new Point(padRect.Right, guideY));
        dc.DrawLine(EdgeGuidePen, new Point(padRect.Left, guideY - 4), new Point(padRect.Left, guideY + 4));
        dc.DrawLine(EdgeGuidePen, new Point(padRect.Right, guideY - 4), new Point(padRect.Right, guideY + 4));

        FormattedText widthText = CreateText(FormatLength(wCm), 11.5, FontWeights.SemiBold, LabelMutedBrush);
        dc.DrawText(widthText, new Point(padRect.Left + (padRect.Width - widthText.Width) / 2.0, guideY - widthText.Height - 2));

        double guideX = padRect.Left - 10;
        dc.DrawLine(EdgeGuidePen, new Point(guideX, padRect.Top), new Point(guideX, padRect.Bottom));
        dc.DrawLine(EdgeGuidePen, new Point(guideX - 4, padRect.Top), new Point(guideX + 4, padRect.Top));
        dc.DrawLine(EdgeGuidePen, new Point(guideX - 4, padRect.Bottom), new Point(guideX + 4, padRect.Bottom));

        FormattedText heightText = CreateText(FormatLength(hCm), 11.5, FontWeights.SemiBold, LabelMutedBrush);
        double textX = Math.Max(4, guideX - heightText.Width - 6);
        double textY = padRect.Top + (padRect.Height - heightText.Height) / 2.0;
        dc.DrawText(heightText, new Point(textX, textY));
    }

    private void DrawActiveAreaReadout(DrawingContext dc, Rect activeRect, double wCm, double hCm)
    {
        if (activeRect.Width < 60 || activeRect.Height < 30)
            return;

        double activeW = Math.Max(0, wCm - LeftCm - RightCm);
        double activeH = Math.Max(0, hCm - TopCm - BottomCm);
        double areaPct = (wCm * hCm) > 0 ? ((activeW * activeH) / (wCm * hCm)) * 100.0 : 0;
        double ratio = activeH > 1e-6 ? activeW / activeH : 1.0;

        string title = LockAspectRatio ? $"ACTIVE AREA • LOCKED {ratio:F2}:1" : "ACTIVE AREA";
        string dims = $"{FormatLengthValue(activeW)} × {FormatLengthValue(activeH)} {UnitSuffix()}";
        string pct = string.Create(CultureInfo.InvariantCulture, $"{areaPct:F1}% active");

        FormattedText tTitle = CreateText(title, 10, FontWeights.Bold, LockAspectRatio ? LabelLockBrush : LabelAccentBrush);
        FormattedText tDims = CreateText(dims, 13, FontWeights.SemiBold, LabelPrimaryBrush);
        FormattedText tPct = CreateText(pct, 11, FontWeights.Normal, LabelMutedBrush);

        double maxW = activeRect.Width - 12;
        if (tDims.Width > maxW)
        {
            tDims = CreateText(dims, 10.5, FontWeights.SemiBold, LabelPrimaryBrush);
            if (tDims.Width > maxW)
                return;
        }

        double cx = activeRect.Left + activeRect.Width / 2.0;
        bool showFullStack = activeRect.Height >= (tTitle.Height + tDims.Height + tPct.Height + 12) &&
                             tTitle.Width <= maxW &&
                             tPct.Width <= maxW;

        if (showFullStack)
        {
            double totalH = tTitle.Height + tDims.Height + tPct.Height + 2;
            double startY = activeRect.Top + (activeRect.Height - totalH) / 2.0;
            dc.DrawText(tTitle, new Point(cx - tTitle.Width / 2.0, startY));
            dc.DrawText(tDims, new Point(cx - tDims.Width / 2.0, startY + tTitle.Height));
            dc.DrawText(tPct, new Point(cx - tPct.Width / 2.0, startY + tTitle.Height + tDims.Height + 2));
        }
        else if (tDims.Height <= activeRect.Height - 6)
        {
            dc.DrawText(tDims, new Point(cx - tDims.Width / 2.0, activeRect.Top + (activeRect.Height - tDims.Height) / 2.0));
        }
    }

    private void DrawCroppedStripLabels(DrawingContext dc, Rect padRect, Rect activeRect, double wCm, double hCm)
    {
        if (LeftCm > 0.005)
        {
            double stripW = activeRect.Left - padRect.Left;
            DrawSideStripLabel(
                dc,
                stripLeft: padRect.Left,
                stripW: stripW,
                bandTop: activeRect.Top,
                bandH: activeRect.Height,
                cropCm: LeftCm,
                percent: (LeftCm / wCm) * 100.0);
        }

        if (RightCm > 0.005)
        {
            double stripW = padRect.Right - activeRect.Right;
            DrawSideStripLabel(
                dc,
                stripLeft: activeRect.Right,
                stripW: stripW,
                bandTop: activeRect.Top,
                bandH: activeRect.Height,
                cropCm: RightCm,
                percent: (RightCm / wCm) * 100.0);
        }

        if (TopCm > 0.005)
        {
            double stripH = activeRect.Top - padRect.Top;
            DrawHorizontalStripLabel(
                dc,
                prefix: "Top",
                stripTop: padRect.Top,
                stripH: stripH,
                padLeft: padRect.Left,
                padW: padRect.Width,
                cropCm: TopCm,
                percent: (TopCm / hCm) * 100.0);
        }

        if (BottomCm > 0.005)
        {
            double stripH = padRect.Bottom - activeRect.Bottom;
            DrawHorizontalStripLabel(
                dc,
                prefix: "Bottom",
                stripTop: activeRect.Bottom,
                stripH: stripH,
                padLeft: padRect.Left,
                padW: padRect.Width,
                cropCm: BottomCm,
                percent: (BottomCm / hCm) * 100.0);
        }
    }

    private void DrawSideStripLabel(
        DrawingContext dc,
        double stripLeft,
        double stripW,
        double bandTop,
        double bandH,
        double cropCm,
        double percent)
    {
        if (stripW < 28 || bandH < 18)
            return;

        string fullText = string.Create(CultureInfo.InvariantCulture, $"-{FormatLengthValue(cropCm)} {UnitSuffix()}\n({percent:F1}%)");
        string compactText = string.Create(CultureInfo.InvariantCulture, $"-{FormatLengthValue(cropCm)} {UnitSuffix()}");
        string percentOnly = string.Create(CultureInfo.InvariantCulture, $"{percent:F1}%");

        FormattedText? chosen = TryFitText(fullText, 10.0, stripW - 8, bandH - 6, TextAlignment.Center)
                             ?? TryFitText(fullText, 8.5, stripW - 8, bandH - 6, TextAlignment.Center)
                             ?? TryFitText(compactText, 8.5, stripW - 6, bandH - 4, TextAlignment.Center)
                             ?? TryFitText(percentOnly, 8.5, stripW - 6, bandH - 4, TextAlignment.Center);

        if (chosen is null)
            return;

        // With TextAlignment.Center, DrawText positions the horizontal center at origin.X.
        double centerX = stripLeft + stripW / 2.0;
        double topY = bandTop + (bandH - chosen.Height) / 2.0;
        dc.DrawText(chosen, new Point(centerX, topY));
    }

    private void DrawHorizontalStripLabel(
        DrawingContext dc,
        string prefix,
        double stripTop,
        double stripH,
        double padLeft,
        double padW,
        double cropCm,
        double percent)
    {
        if (stripH < 14 || padW < 60)
            return;

        string fullText = string.Create(CultureInfo.InvariantCulture, $"{prefix} -{FormatLength(cropCm)} ({percent:F1}%)");
        string compactText = string.Create(CultureInfo.InvariantCulture, $"-{FormatLength(cropCm)} ({percent:F1}%)");

        FormattedText? chosen = TryFitText(fullText, 10.0, padW - 12, stripH - 4, TextAlignment.Left)
                             ?? TryFitText(fullText, 8.5, padW - 12, stripH - 2, TextAlignment.Left)
                             ?? TryFitText(compactText, 8.5, padW - 12, stripH - 2, TextAlignment.Left);

        if (chosen is null)
            return;

        double leftX = padLeft + (padW - chosen.Width) / 2.0;
        double topY = stripTop + (stripH - chosen.Height) / 2.0;
        dc.DrawText(chosen, new Point(leftX, topY));
    }

    private FormattedText? TryFitText(
        string text,
        double fontSize,
        double maxWidth,
        double maxHeight,
        TextAlignment alignment)
    {
        if (maxWidth <= 0 || maxHeight <= 0)
            return null;

        FormattedText ft = CreateText(text, fontSize, FontWeights.Medium, LabelDangerBrush, alignment);
        return ft.Width <= maxWidth && ft.Height <= maxHeight ? ft : null;
    }

    private void DrawEdgeAndCornerHandles(DrawingContext dc, Rect activeRect)
    {
        double cy = activeRect.Top + activeRect.Height / 2.0;
        double cx = activeRect.Left + activeRect.Width / 2.0;

        // Side pill handles (hide if active rect is tiny so they don't overlap corners)
        if (activeRect.Height >= 40)
        {
            DrawPillHandle(dc, new Rect(activeRect.Left - 3, cy - 12, 6, 24),
                _dragMode == DragMode.LeftEdge || _hoverMode == DragMode.LeftEdge);
            DrawPillHandle(dc, new Rect(activeRect.Right - 3, cy - 12, 6, 24),
                _dragMode == DragMode.RightEdge || _hoverMode == DragMode.RightEdge);
        }

        if (activeRect.Width >= 40)
        {
            DrawPillHandle(dc, new Rect(cx - 12, activeRect.Top - 3, 24, 6),
                _dragMode == DragMode.TopEdge || _hoverMode == DragMode.TopEdge);
            DrawPillHandle(dc, new Rect(cx - 12, activeRect.Bottom - 3, 24, 6),
                _dragMode == DragMode.BottomEdge || _hoverMode == DragMode.BottomEdge);
        }

        // Corner handles
        DrawCornerHandle(dc, activeRect.TopLeft,
            _dragMode == DragMode.TopLeftCorner || _hoverMode == DragMode.TopLeftCorner);
        DrawCornerHandle(dc, activeRect.TopRight,
            _dragMode == DragMode.TopRightCorner || _hoverMode == DragMode.TopRightCorner);
        DrawCornerHandle(dc, activeRect.BottomLeft,
            _dragMode == DragMode.BottomLeftCorner || _hoverMode == DragMode.BottomLeftCorner);
        DrawCornerHandle(dc, activeRect.BottomRight,
            _dragMode == DragMode.BottomRightCorner || _hoverMode == DragMode.BottomRightCorner);
    }

    private static void DrawPillHandle(DrawingContext dc, Rect rect, bool isHot)
    {
        Brush fill = isHot ? HandleHotBrush : HandleNormalBrush;
        dc.DrawRoundedRectangle(fill, null, rect, 3, 3);
    }

    private static void DrawCornerHandle(DrawingContext dc, Point corner, bool isHot)
    {
        double size = isHot ? 11.0 : 9.0;
        double half = size / 2.0;
        Brush fill = isHot ? HandleHotBrush : HandleNormalBrush;
        dc.DrawRoundedRectangle(fill, CornerOutlinePen, new Rect(corner.X - half, corner.Y - half, size, size), 2.5, 2.5);
    }

    private string FormatLength(double cm) => $"{FormatLengthValue(cm)} {UnitSuffix()}";

    private string FormatLengthValue(double cm)
    {
        double val = TouchpadConfig.CmToUnit(cm, DisplayUnit);
        return DisplayUnit == LengthUnit.Mm
            ? val.ToString("F1", CultureInfo.InvariantCulture)
            : val.ToString("F2", CultureInfo.InvariantCulture);
    }

    private string UnitSuffix() => DisplayUnit == LengthUnit.Mm ? "mm" : "cm";

    private static readonly FontFamily CanvasFontFamily =
        new(new Uri("pack://application:,,,/"), "./Fonts/#Quicksand Light");

    private FormattedText CreateText(
        string text,
        double size,
        FontWeight weight,
        Brush brush,
        TextAlignment alignment = TextAlignment.Left)
    {
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var ft = new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface(CanvasFontFamily, FontStyles.Normal, weight, FontStretches.Normal),
            size,
            brush,
            dpi);
        ft.TextAlignment = alignment;
        return ft;
    }

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var b = new SolidColorBrush(color);
        b.Freeze();
        return b;
    }

    private static Pen CreateFrozenPen(Color color, double thickness)
    {
        var p = new Pen(CreateFrozenBrush(color), thickness);
        p.Freeze();
        return p;
    }

    private static DrawingBrush CreateDisabledHatchBrush()
    {
        var group = new DrawingGroup();
        var pen = CreateFrozenPen(Color.FromArgb(45, 248, 113, 113), 1.0);
        group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(0, 10), new Point(10, 0))));
        group.Freeze();

        var brush = new DrawingBrush(group)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 10, 10),
            ViewportUnits = BrushMappingMode.Absolute
        };
        brush.Freeze();
        return brush;
    }
}
